// Winter Fairy Tale - snow ground: WFT_SoftSatin plus procedural relief, so the snow field is not one flat plane.
// The normal of up-facing surfaces is tilted by the gradient of two layers of value noise: broad wind-blown drifts
// and fine ripples stretched across the wind (the ripples fade with distance, so nothing shimmers). The low sun
// rakes across them, which gives soft light / shade bands and breaks up the big flat colour. No textures, no
// extra geometry; the silhouette and the cast shadows stay those of the real terrain mesh.
// Everything below the "snow relief" blocks is identical to WFT_SoftSatin - keep the two files in step.
Shader "WinterFairyTale/SnowSatin"
{
    Properties
    {
        _BaseColor ("Base Colour", Color) = (0.95, 0.92, 0.97, 1)
        _ShadowTint ("Shadow Tint", Color) = (0.66, 0.58, 0.94, 1)
        _RimColor ("Rim Colour", Color) = (1.0, 0.86, 0.94, 1)
        _RimPower ("Rim Power", Range(0.5, 8)) = 3.0
        _RimStrength ("Rim Strength", Range(0, 2)) = 0.55
        _Wrap ("Wrap Lighting", Range(0, 1)) = 0.3
        _Sheen ("Sheen (gloss)", Range(0, 1)) = 0.3
        _Metal ("Metallic Tint", Range(0, 1)) = 0
        _Coat ("Clearcoat", Range(0, 1)) = 0
        _TopTint ("Height Tint (top)", Color) = (0.92, 0.66, 0.66, 1)
        _TopStart ("Height Tint Start (world y)", Float) = 0
        _TopEnd ("Height Tint End (world y)", Float) = 1
        _TopAmount ("Height Tint Amount", Range(0, 1)) = 0
        _ShadowLift ("Shadow Lift (soften cast shadows)", Range(0, 1)) = 0
        _SunAmount ("Sun Amount (rooms: below 1)", Range(0, 1)) = 1
        _Drift ("Snow Relief Amount", Range(0, 2)) = 1
        _DriftScale ("Drift Size (m)", Float) = 9
        _DriftFine ("Fine Ripple Amount", Range(0, 1)) = 0.5
        _Glitter ("Opal Glitter", Range(0, 2)) = 0
        _GlitterDensity ("Glitter Cells per Metre", Float) = 6
        _Speckle ("Terrazzo Chips", Range(0, 1)) = 0
        _SpeckleDensity ("Terrazzo Chips per Metre", Float) = 14
        _Chip1 ("Chip Colour 1", Color) = (0.92, 0.72, 0.38, 1)
        _Chip2 ("Chip Colour 2", Color) = (0.55, 0.38, 0.30, 1)
        _Chip3 ("Chip Colour 3", Color) = (0.68, 0.56, 0.86, 1)
        _Chip4 ("Chip Colour 4", Color) = (1.0, 0.97, 0.92, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardSatin"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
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
                float4 _BaseColor, _ShadowTint, _RimColor, _TopTint, _Chip1, _Chip2, _Chip3, _Chip4;
                float _TopStart, _TopEnd, _TopAmount, _ShadowLift, _Glitter, _GlitterDensity, _Speckle, _SpeckleDensity;
                float _RimPower, _RimStrength, _Wrap, _Sheen, _Metal, _Coat, _SunAmount;
                float _Drift, _DriftScale, _DriftFine;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float fogFactor : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            // ---- snow relief: value noise with analytic derivatives, returns (value, d/dx, d/dy)
            float WftHash(float2 p) { return frac(sin(dot(fmod(p, 289.0), float2(127.1, 311.7))) * 43758.5453); }
            float3 WftNoiseD(float2 x)
            {
                float2 c = floor(x);
                float2 f = frac(x);
                float2 u = f * f * (3.0 - 2.0 * f);
                float2 du = 6.0 * f * (1.0 - f);
                float h00 = WftHash(c), h10 = WftHash(c + float2(1.0, 0.0)), h01 = WftHash(c + float2(0.0, 1.0)), h11 = WftHash(c + float2(1.0, 1.0));
                float k = h00 - h10 - h01 + h11;
                float value = h00 + (h10 - h00) * u.x + (h01 - h00) * u.y + k * u.x * u.y;
                float2 grad = du * (float2(h10 - h00, h01 - h00) + k * u.yx);
                return float3(value, grad);
            }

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
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 n = normalize(i.normalWS);
                // ---- snow relief: tilt the normal of flat ground along the noise gradients
                float driftValue = 0.5;
                float flatness = saturate(n.y * 2.0 - 1.0);
                if (_Drift > 0.001 && flatness > 0.0)
                {
                    float2 p = i.positionWS.xz;
                    float camDist = distance(_WorldSpaceCameraPos, i.positionWS);
                    float invSize = 1.0 / max(_DriftScale, 0.5);
                    float3 big = WftNoiseD(p * invSize);
                    // ripples: the same noise six times finer, stretched to a third across the wind (wind blows along +x, a little +z)
                    float fineScale = invSize * 6.0;
                    float2 q = float2(p.x * 0.9 + p.y * 0.45, (p.y * 0.9 - p.x * 0.45) * 0.3) * fineScale;
                    float3 fine = WftNoiseD(q);
                    float2 fineGrad = float2(0.9 * fine.y - 0.135 * fine.z, 0.45 * fine.y + 0.27 * fine.z);
                    float2 tilt = big.yz * 0.2 * saturate(1.4 - camDist / 200.0)
                                + fineGrad * 0.12 * _DriftFine * saturate(1.0 - camDist / 70.0);
                    n = normalize(n + float3(-tilt.x, 0.0, -tilt.y) * (_Drift * flatness));
                    driftValue = big.x;
                }
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float ndv = saturate(dot(n, v));
                float fres = pow(1.0 - ndv, _RimPower);

                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light light = GetMainLight(shadowCoord);
                // _SunAmount < 1: rooms that ignore the shell's shadow take only part of the sun, their lamps do the rest
                float atten = lerp(light.shadowAttenuation, 1.0, _ShadowLift) * light.distanceAttenuation * _SunAmount;
                float nl = saturate((dot(n, light.direction) + _Wrap) / (1.0 + _Wrap));
                float2 shelter = WFTForestShelter(i.positionWS);
                // Only the mist attenuates an exposed sunbeam. The actual branch shadow map supplies the dapple.
                atten *= exp2(-1.33 * shelter.y);
                float lit = nl * atten;

                // optional gradient with height (e.g. champagne walls fading to rose-gold roofs on a single-material model)
                float3 base = lerp(_BaseColor.rgb, _TopTint.rgb, smoothstep(_TopStart, _TopEnd, i.positionWS.y) * _TopAmount);
                base *= 1.0 + (driftValue - 0.5) * 0.06 * _Drift;      // snow relief: crests a touch lighter than hollows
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
                float3 ambient = SampleSH(n) * WFTForestAmbient(shelter.x);
                float3 diffuse = base * (ambient + light.color * lit);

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
                    col += min(g * _Glitter * aa, 3.0) * opal;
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
