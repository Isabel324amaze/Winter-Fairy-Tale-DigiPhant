Shader "WinterFairyTale/StairContact"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-5" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            // Multiply the existing carpet and grain. The receiver uses the actual
            // house mesh and depth buffer, including risers, nosings and the landing.
            Blend DstColor Zero
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _LeftFoot, _RightFoot, _StairHips, _StairWindow;
            float _StairWeight;
            struct Varyings { float4 clip : SV_POSITION; float3 world : TEXCOORD0; float3 n : TEXCOORD1; };
            Varyings vert(float3 vertex : POSITION, float3 normal : NORMAL)
            {
                Varyings o;
                o.world = TransformObjectToWorld(vertex);
                o.clip = TransformWorldToHClip(o.world);
                o.n = TransformObjectToWorldNormal(normal);
                return o;
            }

            float footOcclusion(float3 foot, float3 p)
            {
                float h = foot.y - p.y;
                float softness = saturate(h / .25);
                float2 r = (p.xz - foot.xz) / (float2(.125,.150) + .075 * softness);
                return exp(-1.45 * dot(r,r)) * (1.0 - softness) * smoothstep(-.07, -.015, h);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 p = i.world;
                float3 centre = _StairHips.xyz;
                // Skip the rest of the kitchen, and any floor below this flight.
                clip(1.7 - max(abs(p.x - centre.x), abs(p.z - centre.z)));
                float height = centre.y - p.y;
                clip(1.45 - height);
                // Only the bearing patch darkens the top of its own tread.
                // The room lighting already models the puppet's broad shadow.
                float contact = max(footOcclusion(_LeftFoot.xyz,p), footOcclusion(_RightFoot.xyz,p));
                float shade = .20 * contact * saturate(normalize(i.n).y) * _StairWeight;
                return half4(1.0 - shade * float3(1.0,.97,.91), 1.0);
            }
            ENDHLSL
        }
    }
}
