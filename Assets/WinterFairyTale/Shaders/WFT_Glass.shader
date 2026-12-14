// Winter Fairy Tale - clear glass / crystal (pastel dream look).
// Transparent (premultiplied): faint tint in the middle, bright reflective fresnel edges, a thin rainbow rim
// and a sharp sun glint. No refraction texture needed, so it is cheap.
Shader "WinterFairyTale/Glass"
{
    Properties
    {
        _Tint ("Tint (a = body opacity)", Color) = (0.92, 0.90, 1.0, 0.12)
        _EdgeColor ("Edge Reflection Tint", Color) = (1.0, 0.92, 0.98, 1)
        _Fresnel ("Fresnel Power", Range(0.5, 8)) = 2.2
        _Rainbow ("Rainbow Rim", Range(0, 1)) = 0.2
        _EnvFake ("Pastel Environment", Range(0, 1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }

        Pass
        {
            Name "ForwardGlass"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint, _EdgeColor;
                float _Fresnel, _Rainbow, _EnvFake;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float fogFactor : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float3 EnvFake(float3 d)
            {
                float3 e = lerp(float3(0.80, 0.72, 0.92), float3(1.0, 0.84, 0.90), smoothstep(-0.03, 0.03, d.y));
                return lerp(e, float3(0.62, 0.66, 0.95), smoothstep(0.25, 0.85, d.y));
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
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float3 r = reflect(-v, n);
                float ndv = saturate(dot(n, v));
                float fres = pow(1.0 - ndv, _Fresnel);

                float3 refl = lerp(GlossyEnvironmentReflection(r, 0.05, 1.0), EnvFake(r), _EnvFake) * _EdgeColor.rgb;
                // fake refraction: the world seen through the ball, upside down (no grab pass needed)
                float3 rd = refract(-v, n, 0.7); rd.y = -rd.y;
                float3 refr = lerp(GlossyEnvironmentReflection(rd, 0.1, 1.0), EnvFake(rd), 0.3);

                float t = frac(ndv * 2.2 + r.y * 0.3) * 3.0;
                float3 rainbow = lerp(float3(0.55, 0.95, 0.90), float3(0.75, 0.62, 1.0), saturate(t));
                rainbow = lerp(rainbow, float3(1.0, 0.62, 0.86), saturate(t - 1.0));
                rainbow = lerp(rainbow, float3(0.55, 0.95, 0.90), saturate(t - 2.0));

                Light light = GetMainLight();
                float3 h = normalize(light.direction + v);
                float glint = pow(saturate(dot(n, h)), 300.0) * 4.0;
                float caust = pow(saturate(dot(n, -light.direction)), 3.0) * sqrt(ndv) * 0.6;
                float3 kv = normalize(mul((float3x3)UNITY_MATRIX_I_V, float3(-0.45, 0.6, 0.65)));
                float key = pow(saturate(dot(r, kv)), 180.0) * 3.0;

                float alpha = saturate(_Tint.a + fres * 0.85 + key);
                float3 col = refr * _Tint.rgb * _Tint.a + refl * (0.04 + 0.96 * fres) + rainbow * fres * _Rainbow
                           + caust * _EdgeColor.rgb + key + glint * light.color;
                col = MixFog(col, i.fogFactor);
                return half4(col, saturate(alpha + glint));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
