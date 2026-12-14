// Winter Fairy Tale - frozen lake ice. Procedural, no textures.
//  - clear black ice: dark and deep looking straight down, paler toward the horizon (Fresnel, F0 about 2 %)
//  - cracks: big plates (Voronoi edges, slightly wobbly) and a finer web in places; white where air got in
//  - depth: a second crack layer and tiny trapped air bubbles drawn a little BELOW the surface (parallax),
//    so the ice reads as a thick transparent slab rather than paint
//  - frost: soft white patches and a frosted rim along the big cracks; frost is rough and catches tiny sparkles
//  - each plate is tilted a fraction of a degree, so the sky reflection breaks up plate by plate
// Lit by the sun (with shadows), sky light, lamps and fog. Opaque; depth from URP Lit's pass.
Shader "WinterFairyTale/Ice"
{
    Properties
    {
        _DeepColor ("Clear Ice, looking down", Color) = (0.31, 0.36, 0.69, 1)
        _IceColor ("Clear Ice, grazing", Color) = (0.70, 0.76, 0.98, 1)
        _FrostColor ("Frost", Color) = (0.93, 0.93, 1.0, 1)
        _CrackColor ("Cracks and bubbles", Color) = (0.97, 0.98, 1.0, 1)
        _ReflectTint ("Reflection Tint", Color) = (0.92, 0.93, 1.0, 1)
        _PlateScale ("Plate frequency (1 / m)", Float) = 0.085
        _CrackWidth ("Crack width", Range(0.002, 0.12)) = 0.010
        _FineCracks ("Fine cracks", Range(0, 1)) = 0.6
        _InnerDepth ("Depth of the inner layer (m)", Range(0, 1.5)) = 0.45
        _Bubbles ("Air bubbles", Range(0, 1)) = 0.5
        _Frost ("Frost cover", Range(0, 1)) = 0.44
        _Gloss ("Clear ice gloss", Range(0, 1)) = 0.94
        _Mirror ("Reflection at any angle", Range(0, 1)) = 0.10
        _PlateTilt ("Plate tilt", Range(0, 0.1)) = 0.025
        _Sparkle ("Frost sparkle", Range(0, 4)) = 1.2
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardIce"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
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

            CBUFFER_START(UnityPerMaterial)
                float4 _DeepColor, _IceColor, _FrostColor, _CrackColor, _ReflectTint;
                float _PlateScale, _CrackWidth, _FineCracks, _InnerDepth, _Bubbles, _Frost, _Gloss, _Mirror, _PlateTilt, _Sparkle;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float fogFactor : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float IceHash(float2 p) { p = frac(p * float2(0.1031, 0.1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }
            float2 IceHash2(float2 p)
            {
                float3 q = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.xx + q.yz) * q.zy);
            }
            float IceNoise(float2 x)
            {
                float2 c = floor(x), f = frac(x);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(IceHash(c), IceHash(c + float2(1, 0)), u.x), lerp(IceHash(c + float2(0, 1)), IceHash(c + 1.0), u.x), u.y);
            }
            float IceFbm(float2 x) { return 0.55 * IceNoise(x) + 0.30 * IceNoise(x * 2.07 + 5.3) + 0.15 * IceNoise(x * 4.13 - 2.1); }

            // Voronoi with the true distance to the nearest cell border (two passes). Returns (border distance, cell id).
            float2 IceCells(float2 x)
            {
                float2 n = floor(x), f = frac(x);
                float2 mg = 0, mr = 0;
                float md = 8.0;
                [unroll] for (int j = -1; j <= 1; j++)
                [unroll] for (int i = -1; i <= 1; i++)
                {
                    float2 g = float2(i, j);
                    float2 r = g + 0.1 + 0.8 * IceHash2(n + g) - f;
                    float d = dot(r, r);
                    if (d < md) { md = d; mr = r; mg = g; }
                }
                md = 8.0;
                [unroll] for (int jj = -2; jj <= 2; jj++)
                [unroll] for (int ii = -2; ii <= 2; ii++)
                {
                    float2 g = mg + float2(ii, jj);
                    float2 r = g + 0.1 + 0.8 * IceHash2(n + g) - f;
                    float2 dr = r - mr;
                    if (dot(dr, dr) > 1e-5) md = min(md, dot(0.5 * (mr + r), normalize(dr)));
                }
                return float2(md, IceHash(n + mg));
            }

            // A crisp, anti-aliased line along cell borders; sub-pixel lines fade out instead of flickering.
            float IceLine(float border, float width)
            {
                float fw = max(fwidth(border), 1e-4);
                float l = 1.0 - smoothstep(width - fw, width + fw, border);
                return l * saturate(1.5 - fw / max(width, 1e-3) * 0.6);
            }

            Varyings vert(Attributes i)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_TRANSFER_INSTANCE_ID(i, o);
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float2 p = i.positionWS.xz;

                // big plates: Voronoi on a warped grid, so the cracks wander instead of running straight.
                // A crack follows only part of the borders: long cracks with gaps, not a tiled pattern.
                float2 warp = float2(IceNoise(p * 0.13), IceNoise(p * 0.13 + 7.7)) - 0.5;
                float2 big = IceCells((p + warp * 4.0) * _PlateScale);
                float run = smoothstep(0.40, 0.60, IceNoise(p * _PlateScale * 2.3 + 4.0));
                float crackBig = IceLine(big.x, _CrackWidth) * run;
                float halo = (1.0 - smoothstep(0.0, _CrackWidth * 9.0, big.x)) * run;       // white feathering inside the ice

                // finer web of cracks, only in some places
                float fineMask = smoothstep(0.52, 0.78, IceFbm(p * 0.06 + 3.1)) * _FineCracks;
                float2 fine = IceCells((p + warp * 1.4) * _PlateScale * 3.6 + 11.0);
                float runFine = smoothstep(0.42, 0.62, IceNoise(p * _PlateScale * 7.0 + 9.0));
                float crackFine = IceLine(fine.x, _CrackWidth * 0.6) * fineMask * runFine * 0.7;

                // the inner layer: seen through the surface, shifted by the view direction (parallax)
                float2 inner = p - v.xz / max(v.y, 0.18) * _InnerDepth;
                float2 deep = IceCells((inner + warp * 3.0) * _PlateScale * 1.6 + 23.0);
                float runInner = smoothstep(0.40, 0.62, IceNoise(inner * _PlateScale * 2.0 + 2.0));
                float crackInner = (1.0 - smoothstep(0.0, _CrackWidth * 2.5, deep.x)) * runInner * 0.5;   // softer: out of focus
                float2 bc = inner * 5.0;                                                    // air bubbles, about 20 cm apart
                float2 bcell = floor(bc);
                float2 bpos = 0.2 + 0.6 * IceHash2(bcell + 41.0);
                float bsize = lerp(0.04, 0.12, IceHash(bcell + 9.0));
                float bubble = (1.0 - smoothstep(bsize * 0.6, bsize, length(frac(bc) - bpos)))
                             * step(1.0 - _Bubbles * 0.55, IceHash(bcell + 3.0))
                             * smoothstep(0.35, 0.7, IceFbm(inner * 0.11 + 1.3));                 // bubbles gather in streaks
                bubble *= saturate(1.5 - fwidth(bc.x) * 2.0);                                  // far away they would only shimmer
                float innerLight = saturate(crackInner + bubble * 0.8 + halo * 0.22);

                // frost: soft patches, thicker in places
                float f = IceFbm(p * 0.04) * 0.75 + IceFbm(p * 0.45 + 9.0) * 0.25;
                float frost = smoothstep(0.80 - _Frost * 0.42, 1.0 - _Frost * 0.42, f);

                // surface normal: each plate tilted a little, plus a faint frozen-ripple texture on the clear ice
                float2 tilt = (IceHash2(float2(big.y * 97.0, big.y * 41.0)) - 0.5) * 2.0 * _PlateTilt;
                float2 ripple = float2(IceNoise(p * 1.7) - IceNoise(p * 1.7 + float2(0.05, 0)), IceNoise(p * 1.7) - IceNoise(p * 1.7 + float2(0, 0.05))) * 0.35;
                float3 n = normalize(float3(tilt.x + ripple.x * (1.0 - frost), 1.0, tilt.y + ripple.y * (1.0 - frost)));

                float ndv = saturate(dot(n, v));
                float fres = 0.02 + 0.98 * pow(1.0 - ndv, 5.0);

                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light light = GetMainLight(shadowCoord);
                float atten = light.shadowAttenuation * light.distanceAttenuation;
                float nl = saturate(dot(n, light.direction));
                float3 sky = SampleSH(n);
                float3 sun = light.color * nl * atten;

                // clear ice: dark body that lets little light back out; what is inside it glows faintly
                float3 body = lerp(_DeepColor.rgb, _IceColor.rgb, pow(1.0 - ndv, 2.0));
                body *= lerp(0.80, 1.15, IceFbm(p * 0.03 + 5.0));                            // darker and lighter stretches
                float cloudy = smoothstep(0.50, 0.85, IceFbm(float2(p.x * 0.02, p.y * 0.07) + 2.0));
                body = lerp(body, _IceColor.rgb * 0.9, cloudy * 0.35);                          // milky streaks of snow ice
                float3 clear = body * (sky * 0.75 + sun * 0.30) + _CrackColor.rgb * innerLight * (sky * 0.55 + sun * 0.35);
                // frost and cracks scatter light like snow
                float3 frosted = _FrostColor.rgb * (sky + sun * 0.95);
                float3 col = lerp(clear, frosted, frost);
                float crack = saturate(crackBig + crackFine);
                col = lerp(col, _CrackColor.rgb * (sky + sun), crack * 0.85);

                // reflection: sharp on clear ice, blurred on frost
                float rough = lerp(1.0 - _Gloss, 0.6, frost);
                float3 rv = reflect(-v, n);
                float3 refl = GlossyEnvironmentReflection(rv, rough, 1.0) * _ReflectTint.rgb;
                float reflAmount = saturate(_Mirror + fres) * (1.0 - frost * 0.75) * (1.0 - crack * 0.6);
                col = lerp(col, refl, reflAmount);

                // sun: a tight glint on clear ice, tiny sparkles in the frost
                float3 h = normalize(light.direction + v);
                float nh = saturate(dot(n, h));
                col += light.color * atten * min(pow(nh, 1200.0) * 4.0, 0.9) * (1.0 - frost);
                float2 sc = floor(p * 38.0);
                float glitter = step(0.992, IceHash(sc + floor(v.xz * 6.0)));               // twinkles as the viewer moves
                col += light.color * atten * glitter * frost * _Sparkle * pow(nh, 6.0) * saturate(1.5 - fwidth(p.x * 38.0));

                // lamps and fires on the shore
                #if defined(_ADDITIONAL_LIGHTS) || defined(_CLUSTER_LIGHT_LOOP)
                {
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                    uint lightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(lightCount)
                        Light al = GetAdditionalLight(lightIndex, i.positionWS);
                        float3 ah = normalize(al.direction + v);
                        float aspec = pow(saturate(dot(n, ah)), lerp(220.0, 24.0, frost)) * lerp(2.5, 0.6, frost);
                        float adiff = saturate(dot(n, al.direction)) * lerp(0.25, 0.9, frost);
                        col += al.color * al.distanceAttenuation * (aspec + adiff * lerp(body, _FrostColor.rgb, frost));
                    LIGHT_LOOP_END
                }
                #endif

                col = MixFog(col, i.fogFactor);
                return half4(col, 1.0);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
    }
    FallBack "Universal Render Pipeline/Lit"
}
