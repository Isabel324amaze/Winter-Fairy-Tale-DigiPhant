// Winter Fairy Tale - iridescent / holographic chrome (Y2K "millennium" look).
// Hue shifts with the viewing angle (thin-film style: mint -> lavender -> pink), with a chrome reflection,
// main-light diffuse + shadows, a sharp specular glint and fog. Cheap: one forward pass, no textures.
// Shadow casting and depth come from URP Lit's passes.
Shader "WinterFairyTale/Iridescent"
{
    Properties
    {
        _Base ("Pearl Base", Color) = (0.93, 0.92, 0.98, 1)
        _ColorA ("Film Mint", Color) = (0.38, 0.98, 0.80, 1)
        _ColorB ("Film Lavender", Color) = (0.66, 0.52, 1.0, 1)
        _ColorC ("Film Pink", Color) = (1.0, 0.46, 0.80, 1)
        _FilmAmount ("Film Amount", Range(0, 1)) = 0.6
        _HueScale ("Hue Bands", Range(0.2, 4)) = 1.6
        _Fresnel ("Fresnel Power", Range(0.5, 8)) = 2.5
        _Chrome ("Chrome Reflection", Range(0, 2)) = 0.9
        _Smooth ("Smoothness", Range(0, 1)) = 0.85
        _Glow ("Rim Glow", Range(0, 2)) = 0.35
        _EnvFake ("Studio Environment", Range(0, 1)) = 0.8
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardIridescent"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Base, _ColorA, _ColorB, _ColorC;
                float _FilmAmount, _HueScale, _Fresnel, _Chrome, _Smooth, _Glow, _EnvFake;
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

            float3 Film(float t)
            {
                t = frac(t) * 3.0;
                float3 c = lerp(_ColorA.rgb, _ColorB.rgb, saturate(t));
                c = lerp(c, _ColorC.rgb, saturate(t - 1.0));
                c = lerp(c, _ColorA.rgb, saturate(t - 2.0));
                return c;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 n = normalize(i.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float3 r = reflect(-v, n);
                float ndv = saturate(dot(n, v));
                float fres = pow(1.0 - ndv, _Fresnel);
                // thin-film-like hue: viewing angle + reflection direction + a slow world-space drift,
                // so the colour bands move across a face instead of one flat hue per face
                float3 film = Film(ndv * _HueScale + r.y * 0.5 + dot(i.positionWS, float3(0.031, 0.047, 0.023)));

                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light light = GetMainLight(shadowCoord);
                float atten = light.shadowAttenuation * light.distanceAttenuation;
                float nl = saturate(dot(n, light.direction) * 0.5 + 0.5); // wrap lighting keeps chrome readable in shade

                float3 baseCol = lerp(_Base.rgb, film, _FilmAmount * (0.7 + 0.3 * fres));
                float3 ambient = SampleSH(n);
                float3 diffuse = baseCol * (ambient + light.color * nl * atten * 0.85) * 0.5;

                // fake "studio" environment (dark mint below, pearl horizon, magenta top) blended with the probe:
                // gives the Y2K chrome look even when the real sky is plain
                float3 env = lerp(float3(0.16, 0.40, 0.38), float3(1.0, 0.97, 1.0), smoothstep(-0.08, 0.12, r.y));
                env = lerp(env, float3(0.95, 0.45, 0.85), smoothstep(0.45, 0.95, r.y) * 0.6);
                float3 refl = lerp(GlossyEnvironmentReflection(r, 1.0 - _Smooth, 1.0), env, _EnvFake);
                float3 chrome = refl * _Chrome * (0.45 + 0.55 * fres) * lerp(float3(1, 1, 1), film, 0.75);

                float3 h = normalize(light.direction + v);
                float spec = pow(saturate(dot(n, h)), 128.0) * lerp(0.5, 1.0, atten) * 4.0;
                // a second, view-anchored key highlight so every pearl/rail gets a sharp glint
                float3 kv = normalize(mul((float3x3)UNITY_MATRIX_I_V, float3(-0.45, 0.6, 0.65)));
                float key = pow(saturate(dot(r, kv)), 220.0) * 4.0;

                float3 col = diffuse + chrome + (spec * light.color + key) + film * fres * _Glow;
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
