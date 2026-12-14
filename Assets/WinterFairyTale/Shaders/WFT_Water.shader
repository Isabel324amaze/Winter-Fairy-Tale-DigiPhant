// Winter Fairy Tale - lake water (cinematic grade): the pastel mirror lake with life in it.
// Three layers of drifting value-noise ripples tilt the normal (analytic gradients, no textures), so the mirror
// image of sky and scene (reflection probe) wobbles, the low sun breaks into sparkles instead of one white streak
// (the glint is clamped), and the lamps on the shore leave warm reflections. Deep colour looking down, milky at
// grazing angles. Opaque, receives shadows and fog, does not cast shadows; depth comes from URP Lit's pass.
Shader "WinterFairyTale/Water"
{
    Properties
    {
        _DeepColor ("Deep Colour (looking down)", Color) = (0.40, 0.44, 0.86, 1)
        _ShallowColor ("Shallow Colour (grazing)", Color) = (0.74, 0.76, 1.0, 1)
        _ReflectTint ("Reflection Tint", Color) = (0.92, 0.92, 1.0, 1)
        _Mirror ("Mirror Amount (at any angle)", Range(0, 1)) = 0.5
        _Gloss ("Reflection Sharpness", Range(0, 1)) = 0.9
        _WaveScale ("Ripple Scale (1 / m)", Float) = 0.35
        _WaveStrength ("Ripple Strength", Range(0, 1)) = 0.12
        _WaveSpeed ("Ripple Speed", Float) = 0.5
        _SunGlint ("Sun Glitter", Range(0, 20)) = 6
        _GlintMax ("Sun Glitter Limit", Range(0, 4)) = 1.6
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardWater"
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

            CBUFFER_START(UnityPerMaterial)
                float4 _DeepColor, _ShallowColor, _ReflectTint;
                float _Mirror, _Gloss, _WaveScale, _WaveStrength, _WaveSpeed, _SunGlint, _GlintMax;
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

            // value noise with analytic derivatives, returns (value, d/dx, d/dy)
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
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float camDist = distance(_WorldSpaceCameraPos, i.positionWS);

                // ripples: broad swell + two finer layers drifting in different directions; the finest fades out first
                float2 p = i.positionWS.xz * _WaveScale;
                float t = _Time.y * _WaveSpeed;
                float3 w1 = WftNoiseD(p + float2(t * 0.6, t * 0.25));
                float3 w2 = WftNoiseD(p * 2.3 + float2(-t * 0.5, t * 0.7));
                float3 w3 = WftNoiseD(p * 5.1 + float2(t * 0.9, -t * 0.4));
                float2 slope = w1.yz + w2.yz * 0.6 + w3.yz * 0.35 * saturate(1.0 - camDist / 60.0);
                slope *= _WaveStrength * saturate(1.2 - camDist / 220.0);
                float3 n = normalize(float3(-slope.x, 1.0, -slope.y));

                float ndv = saturate(dot(n, v));
                float fres = 0.04 + 0.96 * pow(1.0 - ndv, 5.0);

                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light light = GetMainLight(shadowCoord);
                float atten = light.shadowAttenuation * light.distanceAttenuation;

                // body colour, lit softly by the sky and (half) by the sun
                float3 body = lerp(_DeepColor.rgb, _ShallowColor.rgb, pow(1.0 - ndv, 2.0));
                float nl = saturate(dot(n, light.direction));
                float3 diffuse = body * (SampleSH(n) + light.color * (nl * 0.5 * lerp(0.6, 1.0, atten)));

                // mirror image of the sky and the scene
                float3 rv = reflect(-v, n);
                float3 refl = GlossyEnvironmentReflection(rv, 1.0 - _Gloss, 1.0) * _ReflectTint.rgb;
                float3 col = lerp(diffuse, refl, saturate(_Mirror + fres * (1.0 - _Mirror)));

                // sun glitter: tight highlight, broken up by the ripples, clamped so it sparkles instead of burning out
                float3 h = normalize(light.direction + v);
                float glint = pow(saturate(dot(n, h)), 600.0) * _SunGlint * atten;
                col += min(glint, _GlintMax) * light.color;

                // lamps and fires on the shore: soft glow on the water and a stretched reflection
                #if defined(_ADDITIONAL_LIGHTS) || defined(_CLUSTER_LIGHT_LOOP)
                {
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                    uint lightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(lightCount)
                        Light al = GetAdditionalLight(lightIndex, i.positionWS);
                        float3 ah = normalize(al.direction + v);
                        float aspec = pow(saturate(dot(n, ah)), 160.0) * 3.0;
                        float adiff = saturate(dot(n, al.direction)) * 0.35;
                        col += al.color * (al.distanceAttenuation * (aspec + adiff)) * _ShallowColor.rgb;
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
