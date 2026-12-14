// Winter Fairy Tale - soft satin (pastel "3D render" look).
// Wrap lighting, lavender-tinted shadows, a pink/white fresnel rim (reads as backlight glow), a soft sheen
// highlight and a touch of environment reflection. One forward pass, no textures; receives shadows and fog.
// Shadow casting and depth come from URP Lit's passes.
Shader "WinterFairyTale/SoftSatin"
{
    Properties
    {
        _BaseColor ("Base Colour", Color) = (0.95, 0.92, 0.97, 1)
        _ShoreTreeSnow ("Shore tree snow", Range(0,1)) = 0
        _ShadowTint ("Shadow Tint", Color) = (0.66, 0.58, 0.94, 1)
        _RimColor ("Rim Colour", Color) = (1.0, 0.86, 0.94, 1)
        _RimPower ("Rim Power", Range(0.5, 8)) = 3.0
        _RimStrength ("Rim Strength", Range(0, 2)) = 0.55
        _RoomBounce ("Diffuse window bounce", Range(0, 0.3)) = 0
        _Wrap ("Wrap Lighting", Range(0, 1)) = 0.3
        _Sheen ("Sheen (gloss)", Range(0, 1)) = 0.3
        _Metal ("Metallic Tint", Range(0, 1)) = 0
        _Coat ("Clearcoat", Range(0, 1)) = 0
        _TopTint ("Height Tint (top)", Color) = (0.92, 0.66, 0.66, 1)
        _TopStart ("Height Tint Start (world y)", Float) = 0
        _TopEnd ("Height Tint End (world y)", Float) = 1
        _TopAmount ("Height Tint Amount", Range(0, 1)) = 0
        [HideInInspector] _DoorwayFill ("Doorway fill centre and radius", Vector) = (0,0,0,0)
        _ShadowLift ("Shadow Lift (soften cast shadows)", Range(0, 1)) = 0
        _SunAmount ("Sun Amount (rooms: below 1)", Range(0, 1)) = 1
        _Glitter ("Opal Glitter", Range(0, 2)) = 0
        _GlitterDensity ("Glitter Cells per Metre", Float) = 6
        _Speckle ("Terrazzo Chips", Range(0, 1)) = 0
        _SpeckleDensity ("Terrazzo Chips per Metre", Float) = 14
        _Chip1 ("Chip Colour 1", Color) = (0.92, 0.72, 0.38, 1)
        _Chip2 ("Chip Colour 2", Color) = (0.55, 0.38, 0.30, 1)
        _Chip3 ("Chip Colour 3", Color) = (0.68, 0.56, 0.86, 1)
        _Chip4 ("Chip Colour 4", Color) = (1.0, 0.97, 0.92, 1)
        // optional colour detail (both off by default, so existing materials are unchanged):
        // a top-down world-space map (terrain / lake colour baked in Blender) and the mesh's vertex colours
        [NoScaleOffset] _BaseMap ("World Map (top-down XZ)", 2D) = "white" {}
        _MapRect ("World Map Rect (x0, z0, width, depth)", Vector) = (0, 0, 1, 1)
        _MapAmount ("World Map Amount", Range(0, 1)) = 0
        _VColAmount ("Vertex Colour Amount", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardSatin"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            // A changed room shader must finish compiling before the first visible stair frame.
            #pragma editor_sync_compilation
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "WFT_ForestSkylight.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _DoorwayFill;
                float4 _BaseColor, _ShadowTint, _RimColor, _TopTint, _Chip1, _Chip2, _Chip3, _Chip4, _MapRect;
                float _ShoreTreeSnow, _MapAmount, _VColAmount, _RoomBounce;
                float _TopStart, _TopEnd, _TopAmount, _ShadowLift, _Glitter, _GlitterDensity, _Speckle, _SpeckleDensity;
                float _RimPower, _RimStrength, _Wrap, _Sheen, _Metal, _Coat, _SunAmount;
                float4 _FishOpening;
            CBUFFER_END
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float fogFactor : TEXCOORD2;
                float3 vcol : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_TRANSFER_INSTANCE_ID(i, o);
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                o.vcol = lerp(float3(1, 1, 1), i.color.rgb, _VColAmount);   // meshes without colours never set the amount
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 n = normalize(i.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float ndv = saturate(dot(n, v));
                float fres = pow(1.0 - ndv, _RimPower);

                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light light = GetMainLight(shadowCoord);
                // _SunAmount < 1: rooms that ignore the shell's shadow take only part of the sun, their lamps do the rest
                float shadowLift = _ShadowLift;
                if (_DoorwayFill.w > 0.0)
                {
                    float d = distance(i.positionWS, _DoorwayFill.xyz);
                    shadowLift = max(shadowLift, 1.0 - smoothstep(_DoorwayFill.w * 0.8, _DoorwayFill.w, d));
                }
                float atten = lerp(light.shadowAttenuation, 1.0, shadowLift) * light.distanceAttenuation * _SunAmount;
                float nl = saturate((dot(n, light.direction) + _Wrap) / (1.0 + _Wrap));
                float2 shelter = WFTForestShelter(i.positionWS);
                // Only the mist attenuates an exposed sunbeam. The actual branch shadow map supplies the dapple.
                atten *= exp2(-1.33 * shelter.y);
                float lit = nl * atten;

                // optional gradient with height (e.g. champagne walls fading to rose-gold roofs on a single-material model)
                float3 base = lerp(_BaseColor.rgb, _TopTint.rgb, smoothstep(_TopStart, _TopEnd, i.positionWS.y) * _TopAmount);
                base *= i.vcol;
                if (_MapAmount > 0.001)
                {
                    float2 muv = (i.positionWS.xz - _MapRect.xy) / _MapRect.zw;
                    base = lerp(base, base * SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, muv).rgb, _MapAmount);
                }
                // terrazzo: static coloured chips (four material colours) in world-space cells
                if (_Speckle > 0.001)
                {
                    float3 sp = i.positionWS * _SpeckleDensity;
                    float3 sc = fmod(floor(sp), 289.0);
                    float h1 = frac(sin(dot(sc, float3(27.17, 61.3, 19.71))) * 43758.5453);
                    float3 off = frac(sin(sc * float3(17.3, 59.1, 33.7) + h1) * 43758.5453);
                    float chip = smoothstep(0.26, 0.15, length(frac(sp) - (0.25 + off * 0.5))) * step(0.5, h1);
                    float hc = frac(h1 * 5.3);
                    float3 chipCol = hc < 0.25 ? _Chip1.rgb : hc < 0.5 ? _Chip2.rgb : hc < 0.75 ? _Chip3.rgb : _Chip4.rgb;
                    base = lerp(base, chipCol, chip * _Speckle);
                }
                if (_ShoreTreeSnow > 0)
                    base = lerp(base,float3(.87,.92,.99),WFTShoreSnow(i.positionWS,n.y)*_ShoreTreeSnow);
                float3 ambient = SampleSH(n) * WFTForestAmbient(shelter.x);
                float3 diffuse = base * (ambient + light.color * lit + _RoomBounce * float3(1.0, .91, .84));

                // point lights (lamps, lit rooms): soft wrapped diffuse, no shadows (added after the shadow tint below)
                float3 addl = 0;
                #if defined(_ADDITIONAL_LIGHTS) || defined(_CLUSTER_LIGHT_LOOP)
                {
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                    uint lightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(lightCount)
                        Light al = GetAdditionalLight(lightIndex, i.positionWS);
                        float an = saturate((dot(n, al.direction) + _Wrap) / (1.0 + _Wrap));
                        addl += al.color * (al.distanceAttenuation * an);
                    LIGHT_LOOP_END
                }
                #endif
                // shade toward a lavender tint instead of grey
                diffuse = lerp(diffuse * _ShadowTint.rgb, diffuse, saturate(lit));
                diffuse += base * addl;

                // rim: strongest on the side facing away from the sun, which reads as backlight
                // rim only on silhouettes (not on flat ground) and mostly on the backlit side
                float back = saturate(dot(-v, light.direction) * 0.5 + 0.5);
                float side = saturate(1.0 - abs(n.y) * 0.85);
                float3 rim = _RimColor.rgb * fres * _RimStrength * (0.15 + 1.2 * back * back) * (0.6 + 0.4 * atten) * side;

                float3 h = normalize(light.direction + v);
                float spec = pow(saturate(dot(n, h)), lerp(12.0, 96.0, _Sheen)) * _Sheen * atten;
                float3 specCol = lerp(light.color, light.color * base * 1.4, _Metal);
                float fc = 0.04 + 0.96 * pow(1.0 - ndv, 5.0);
                float3 rv = reflect(-v, n);
                float3 refl = GlossyEnvironmentReflection(rv, 1.0 - _Sheen * 0.85, 1.0);
                float envW = lerp(fc * (_Sheen + 0.3) * lerp(0.25, 1.0, side), 0.7 + 0.3 * fc, _Metal);
                float3 env = refl * envW * lerp(float3(1, 1, 1), base, _Metal);

                // clearcoat: glossy lacquer layer with a sharp sun glint and a view-anchored softbox highlight
                float coatSpec = pow(saturate(dot(n, h)), 512.0) * 4.0 * atten;
                float3 kv = normalize(mul((float3x3)UNITY_MATRIX_I_V, float3(-0.45, 0.6, 0.65)));
                float key = pow(saturate(dot(rv, kv)), 160.0) * 1.5;
                float3 coat = _Coat * (GlossyEnvironmentReflection(rv, 0.08, 1.0) * fc + coatSpec * light.color + key);

                // baked vertex colours carry ambient occlusion (dark tunnel bore, crevices): keep the sky reflection,
                // rim and highlights out of them too, or grazing views down a tunnel pick up the bright sky
                float occ = lerp(1.0, saturate(max(i.vcol.r, max(i.vcol.g, i.vcol.b)) * 1.4), _VColAmount);
                occ *= occ;
                rim *= occ; spec *= occ; env *= occ; coat *= occ;
                float3 col = diffuse * (1.0 - _Metal * 0.75) + rim + spec * specCol * 1.2 + env + coat;

                // opal glitter: each small world-space cell holds one tiny facet with a random tilt; it flashes in a
                // pastel rainbow colour when it mirrors the sun or the view-anchored key (twinkles as the camera moves)
                if (_Glitter > 0.001)
                {
                    float3 gp = i.positionWS * _GlitterDensity;
                    float3 cell = floor(gp);
                    float3 cm = fmod(cell, 289.0);                       // keep the sin hash precise far from the origin
                    float rnd = frac(sin(dot(cm, float3(12.9898, 78.233, 37.719))) * 43758.5453);
                    float hue = frac(rnd * 7.31 + 0.13);                 // separate hash for the colour
                    float3 tilt = frac(sin(cm * float3(91.3, 47.1, 23.9) + rnd) * 43758.5453) - 0.5;
                    // only a small round speck around a random point of the cell lights up (not the whole cell)
                    float speck = smoothstep(0.32, 0.10, length(frac(gp) - (0.5 + tilt * 0.5)));
                    float aa = saturate(1.0 - length(fwidth(gp)) * 4.0); // fade out where specks get smaller than a pixel
                    float3 fn = normalize(n + tilt * 1.2);
                    float flashSun = pow(saturate(dot(fn, h)), 36.0) * (0.4 + 0.6 * atten);
                    float flashKey = pow(saturate(dot(reflect(-v, fn), kv)), 36.0);
                    float3 opal = lerp(float3(0.45, 1.0, 0.85), float3(0.75, 0.60, 1.0), saturate(hue * 2.0));
                    opal = lerp(opal, float3(1.0, 0.60, 0.85), saturate(hue * 2.0 - 1.0));
                    float g = step(0.5, rnd) * speck * (flashSun + flashKey) * 5.0 + step(0.85, rnd) * speck * 0.35;
                    col += min(g * _Glitter * aa, 3.0) * opal * occ;
                }
                // The lake instance supplies an opening in world space. Preserve the surrounding ice lighting.
                if (_FishOpening.z > 0)
                {
                    float2 q = (i.positionWS.xz - _FishOpening.xy) / max(_FishOpening.zw,.01);
                    float a = atan2(q.y,q.x);
                    float r = length(q) + .075*sin(3*a+.4) + .048*sin(7*a) + .026*cos(11*a);
                    float frost = (1-smoothstep(.0,.14,abs(r-1))) * .58;
                    float fissure = (1-smoothstep(.008,.04,abs(sin(3*a+.34*sin(r*9))))) * smoothstep(.98,1.04,r)*(1-smoothstep(1.06,1.55,r));
                    col = lerp(col,col*.52,fissure);
                    col = lerp(col,col*.7+float3(.32,.39,.44),frost);
                    float2 ripple = q + .04*sin(q.yx*8+_Time.y);
                    float reflection = .5+.5*sin(length(ripple)*18-_Time.y*2);
                    float3 water = col * lerp(float3(.17,.26,.35),float3(.47,.64,.73),smoothstep(.45,1,r));
                    water += reflection*.025 + pow(reflection,12)*.045;
                    col = lerp(water,col,smoothstep(.92,1.0,r));
                }
                col = MixFog(col, i.fogFactor);
                return half4(col, 1.0);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/SHADOWCASTER"
        UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
    }
    FallBack "Universal Render Pipeline/Lit"
}
