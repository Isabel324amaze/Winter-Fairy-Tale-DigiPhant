// Winter Fairy Tale - brilliant-cut diamond (collectible gems along the roller coaster).
// Opaque and cheap: light is "refracted" into the stone, bounced off a pseudo-random back facet and refracted
// out again with a slightly different index per colour channel (dispersion -> rainbow "fire"); the outside
// reflects a soft pink-white studio blended with the scene probe; every facet flashes when it mirrors the sun
// or a view-anchored key light. Needs flat-shaded facets (one normal per triangle). Does not cast shadows.
Shader "WinterFairyTale/Diamond"
{
    Properties
    {
        _Tint ("Tint", Color) = (1, 0.88, 0.94, 1)
        _Brightness ("Brightness", Range(0.5, 3)) = 1.2
        _Fire ("Dispersion Fire", Range(0, 2)) = 1
        _Sparkle ("Facet Sparkle", Range(0, 8)) = 4
        _EnvFake ("Studio Environment", Range(0, 1)) = 0.85
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardDiamond"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _Brightness, _Fire, _Sparkle, _EnvFake;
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
                float3 normalOS : TEXCOORD2;
                float fogFactor : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            // jewellery photo studio: dark plum floor, a dark band below the horizon, pearl horizon, cool top and
            // three small hot softboxes - gives the bright / dark facet pattern that makes a stone read as a diamond
            float3 Studio(float3 d)
            {
                float3 c = lerp(float3(0.20, 0.15, 0.26), float3(0.34, 0.27, 0.40), smoothstep(-0.6, -0.1, d.y));
                c = lerp(c, float3(1.0, 0.90, 0.96), smoothstep(-0.08, 0.06, d.y));
                c = lerp(c, float3(0.88, 0.88, 0.97), smoothstep(0.3, 0.9, d.y));
                c *= 0.45 + 0.55 * step(0.0, sin(atan2(d.z, d.x) * 6.0));      // studio panels: alternating light / shade
                c += 6.0 * pow(saturate(dot(d, normalize(float3(-0.4, 0.8, 0.45)))), 40.0);
                c += 5.0 * pow(saturate(dot(d, normalize(float3(0.6, 0.5, -0.6)))), 50.0);
                c += 4.0 * pow(saturate(dot(d, normalize(float3(0.1, 0.35, 0.95)))), 60.0);
                return c;
            }

            float3 Env(float3 d, float rough)
            {
                return lerp(GlossyEnvironmentReflection(d, rough, 1.0), Studio(d), _EnvFake);
            }

            float Hash(float3 p)
            {
                return frac(sin(dot(p, float3(12.9898, 78.233, 37.719))) * 43758.5453);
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
                o.normalOS = i.normalOS;
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 n = normalize(i.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float ndv = saturate(dot(n, v));
                float3 r = reflect(-v, n);
                // one random number per facet (object space, so it stays put while the gem spins)
                float facet = Hash(round(normalize(i.normalOS) * 16.0));
                float3 tilt = float3(Hash(float3(facet, 1.3, 2.7)), Hash(float3(3.1, facet, 5.9)), Hash(float3(7.7, 9.1, facet))) - 0.5;

                // interior bounce with dispersion (diamond IOR ~2.42, spread per channel)
                float3 bn = normalize(-n + tilt * 1.4);
                float3 dR = reflect(refract(-v, n, 1.0 / 2.38), bn);
                float3 dG = reflect(refract(-v, n, 1.0 / 2.42), bn);
                float3 dB = reflect(refract(-v, n, 1.0 / 2.47), bn);
                float3 inner = float3(Env(dR, 0.05).r, Env(dG, 0.05).g, Env(dB, 0.05).b);
                float hue = frac(facet * 3.7 + ndv * 2.0);
                float3 rainbow = saturate(abs(frac(hue + float3(0.0, 0.33, 0.67)) * 6.0 - 3.0) - 1.0);
                // fire only shows in the bright facets (dark facets stay dark)
                float bright = saturate(dot(inner, float3(0.3, 0.5, 0.2)) - 0.55);
                inner = lerp(inner, inner * (0.4 + rainbow * 1.4), saturate(_Fire * 0.5) * bright);

                float fr = 0.17 + 0.83 * pow(1.0 - ndv, 5.0);
                float3 col = (lerp(inner, Env(r, 0.02), fr) + 0.04 * _Tint.rgb) * _Tint.rgb * _Brightness;

                // facet sparkle (sun + view-anchored key), on about half of the facets
                Light light = GetMainLight();
                float3 h = normalize(light.direction + v);
                float3 kv = normalize(mul((float3x3)UNITY_MATRIX_I_V, float3(-0.45, 0.6, 0.65)));
                float3 fn = normalize(n + tilt * 0.35);
                float sun = pow(saturate(dot(fn, h)), 60.0) * 1.5;
                float key = pow(saturate(dot(reflect(-v, fn), kv)), 45.0) * 1.5;
                col += (sun * light.color + key) * _Sparkle * step(0.45, facet) * lerp(float3(1, 1, 1), rainbow, 0.35 * _Fire);

                col = MixFog(col, i.fogFactor);
                return half4(col, 1.0);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
    }
    FallBack "Universal Render Pipeline/Lit"
}
