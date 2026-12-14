// TDF pixel fire for the boss fights (BossBattle.Fire.cs). A camera-facing quad drawn as pixel art:
// the UVs snap to a coarse grid (_Pixels cells), the flame is a classic teardrop with a swaying tongue and rising
// noise, cut into four hard colour bands (outer -> core), animated at a stepped retro frame rate (_Fps), with a few
// ember pixels popping above it. Alpha-tested (hard edges, writes depth), unlit, no shadows.
Shader "TDF/PixelFire"
{
    Properties
    {
        _C0 ("Outer", Color) = (0.78, 0.16, 0.10, 1)
        _C1 ("Middle", Color) = (1.0, 0.42, 0.12, 1)
        _C2 ("Bright", Color) = (1.0, 0.76, 0.22, 1)
        _C3 ("Core", Color) = (1.0, 0.97, 0.80, 1)
        _Pixels ("Pixel grid (x, y)", Vector) = (18, 28, 0, 0)
        _Fps ("Frames per second", Float) = 10
        _Seed ("Seed", Float) = 0
        _Glow ("Brightness", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" "RenderType" = "TransparentCutout" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _C0, _C1, _C2, _C3, _Pixels;
                float _Fps, _Seed, _Glow;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.uv = i.uv;
                return o;
            }

            float h21(float2 q) { return frac(sin(dot(q, float2(127.1, 311.7))) * 43758.5453); }
            float n2(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(h21(i), h21(i + float2(1, 0)), f.x), lerp(h21(i + float2(0, 1)), h21(i + 1), f.x), f.y);
            }
            float fbm(float2 p) { return .55 * n2(p) + .30 * n2(p * 2.03 + 5.1) + .15 * n2(p * 4.1 - 3.7); }

            half4 frag(Varyings i) : SV_Target
            {
                float2 px = max(_Pixels.xy, 4);
                float2 cell = floor(i.uv * px);
                float2 uv = (cell + .5) / px;                       // every fragment of a cell gets the same value
                float t = floor(_Time.y * _Fps) / _Fps + _Seed * 7.3;
                float x = (uv.x - .5) * 2, y = uv.y;

                // body: a full rounded bulb at the bottom that splits into two or three swaying tongues near the top
                float sway = (fbm(float2(_Seed * 3.1, t * 1.4)) - .5) * .6 * y * y;
                float xs = x - sway;
                float width = lerp(.96, .12, pow(saturate(y), 1.45)) * (1 - .30 * smoothstep(.12, 0, y));
                float body = 1 - abs(xs) / max(width, .001);
                float forks = .5 + .5 * cos((xs + _Seed) * 7.5 + t * 2.0);           // gaps between the tongues
                body -= smoothstep(.45, .95, y) * (1 - forks) * .55;
                float n = fbm(float2(x * 2.0 + _Seed, y * 2.6 - t * 3.2));
                float v = body * 1.2 + (n - .5) * .85 - y * .38;

                // embers: single pixels that hop upward above the flame
                float ember = step(.982, h21(cell * float2(1.7, .9) + floor(t * 3) + _Seed)) * step(.40, y);
                if (v < .10 && ember < .5) discard;

                float3 c = v > .80 ? _C3.rgb : v > .56 ? _C2.rgb : v > .32 ? _C1.rgb : _C0.rgb;
                if (v < .10) c = _C2.rgb;
                return half4(c * _Glow, 1);
            }
            ENDHLSL
        }
    }
}
