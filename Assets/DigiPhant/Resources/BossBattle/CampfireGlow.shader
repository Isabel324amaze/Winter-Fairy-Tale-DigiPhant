Shader "DigiPhant/CampfireGlow"
{
    Properties
    {
        _Smoke ("Smoke layer", Float) = 0
        _Clock ("Animation time", Float) = 0
        _Phase ("Variation", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+4" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Smoke, _Clock, _Phase;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
                return output;
            }

            float Hash(float2 coordinates)
            {
                return frac(sin(dot(coordinates, float2(127.1, 311.7))) * 43758.5453);
            }

            float Noise(float2 coordinates)
            {
                float2 baseCell = floor(coordinates), fraction = frac(coordinates);
                fraction *= fraction * (3.0 - 2.0 * fraction);
                return lerp(lerp(Hash(baseCell), Hash(baseCell + float2(1, 0)), fraction.x),
                    lerp(Hash(baseCell + float2(0, 1)), Hash(baseCell + 1.0), fraction.x), fraction.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv * 2.0 - 1.0;
                float spread = saturate(1.0 - dot(p, p));
                if (_Smoke > .5)
                {
                    float2 drift = p * float2(2.7, 3.1) + float2(_Phase - _Clock * .33, _Clock * .49);
                    float cloud = Noise(drift) * .71 + Noise(drift * 2.05 + 19.3) * .29;
                    float distanceToEye = distance(GetCameraPositionWS(), TransformObjectToWorld(float3(0,0,0)));
                    float nearby = 1.0 - smoothstep(4.0, 10.0, distanceToEye);
                    float opacity = spread * spread * smoothstep(.24, .72, cloud) * lerp(.072,.60,nearby);
                    half3 colour = lerp(half3(.30, .34, .52), half3(.73, .51, .39), saturate(.40 - .6 * p.y));
                    return half4(colour * opacity, opacity);
                }

                float bend = Noise(float2(p.y * 3.8 + _Clock * .65, _Clock * .49)) - .5;
                p.x += bend * (.13 + .22 * saturate(p.y));
                float radius = length(p * float2(1.23, 1.0) - float2(0, -.12));
                float softHalo = exp(-radius * radius * 4.3) * spread;
                float hotLight = exp(-radius * radius * 15.5) * spread;
                float rise = exp(-abs(p.x) * 10.0) * exp(-abs(p.y - .28) * 5.0) * spread;
                float pulse = .93 + .06 * sin(_Clock * 4.3) + .04 * sin(_Clock * 9.8);
                half3 colour = half3(1.15, .31, .08) * softHalo * .39 +
                    half3(1.52, 1.12, .53) * hotLight * .91 + half3(1.05, .55, .17) * rise * .18;
                return half4(colour * pulse, saturate(softHalo * .15 + hotLight * .48));
            }
            ENDHLSL
        }
    }
}
