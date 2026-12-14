// TDF: the fights' flames, drawn by BossBattle.Set.cs (BlendFire) on the camera-facing quads that BossBattle.Fire.cs
// places. A storybook flame: a rounded base that rises into one tall tongue and two shorter side tongues, each
// swaying and flickering on its own; a middle layer and a core nested inside it; and small sparks that break off
// the tip and rise. _Pixelate 1 snaps it to a coarse grid with hard colour bands and a stepped frame rate (pixel
// art), 0 draws it smoothly. It reads the same per-pile properties as TDF/PixelFire (_Pixels, _Seed).
Shader "TDF/StoryFire"
{
    Properties
    {
        _C0 ("Rim", Color) = (0.93, 0.36, 0.40, 1)
        _C1 ("Outer", Color) = (1.0, 0.56, 0.38, 1)
        _C2 ("Middle", Color) = (1.0, 0.80, 0.52, 1)
        _C3 ("Core", Color) = (1.0, 0.95, 0.82, 1)
        _Pixels ("Pixel grid (x, y)", Vector) = (18, 28, 0, 0)
        _Fps ("Frames per second (pixel mode)", Float) = 10
        _Seed ("Seed", Float) = 0
        _Glow ("Brightness", Float) = 1
        _Pixelate ("Pixel art (1) or smooth (0)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _C0, _C1, _C2, _C3, _Pixels;
                float _Fps, _Seed, _Glow, _Pixelate;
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

            float h11(float q) { return frac(sin(q * 127.1) * 43758.5453); }
            float h21(float2 q) { return frac(sin(dot(q, float2(127.1, 311.7))) * 43758.5453); }
            float n2(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(h21(i), h21(i + float2(1, 0)), f.x), lerp(h21(i + float2(0, 1)), h21(i + 1), f.x), f.y);
            }
            float fbm(float2 p) { return .55 * n2(p) + .30 * n2(p * 2.03 + 5.1) + .15 * n2(p * 4.1 - 3.7); }

            // One tongue: a round bottom of radius r that tapers, with concave sides, to a point at height h; the tip
            // leans by `lean` (the lean grows with height, so the base stays put). p.x runs -1..1 across the quad,
            // p.y 0..1 up it. Returns 1 on the centre line, 0 on the edge and below 0 outside.
            float Tongue(float2 p, float x0, float y0, float h, float r, float lean)
            {
                float y = p.y - y0;
                float k = saturate(y / h);
                float x = p.x - x0 - lean * k * k;
                float d = y - r;
                float round = sqrt(max(r * r - d * d, 0));
                float taper = r * pow(saturate((h - y) / max(h - r, 1e-3)), 1.5);
                float w = y < r ? round : taper;
                float inside = 1 - abs(x) / max(w, 1e-4);
                return (y < 0 || y > h) ? -1 : inside;
            }

            // The whole fire at one size: a tall middle tongue and two shorter ones that lean outwards.
            // `s` scales every tongue towards the base, which gives the nested middle and core layers.
            float Fire(float2 p, float t, float s, float y0)
            {
                float f1 = .86 + .22 * n2(float2(_Seed * 1.7, t * 2.6));
                float f2 = .80 + .30 * n2(float2(_Seed * 2.9 + 4, t * 3.1));
                float f3 = .80 + .30 * n2(float2(_Seed * 4.3 + 9, t * 2.8));
                float l1 = .20 * sin(t * 1.9 + _Seed) + .16 * (n2(float2(t * 1.3, _Seed)) - .5);
                float l2 = -.16 + .12 * sin(t * 2.4 + _Seed * 2.1);
                float l3 = .18 + .12 * sin(t * 2.2 + _Seed * 3.3 + 1);
                float v = Tongue(p, 0, y0, .94 * f1 * s, .42 * s, l1);
                v = max(v, Tongue(p, -.40 * s, y0, .60 * f2 * s, .30 * s, l2));
                v = max(v, Tongue(p, .42 * s, y0, .66 * f3 * s, .28 * s, l3));
                return v;
            }

            half4 frag(Varyings i) : SV_Target
            {
                bool pixel = _Pixelate > .5;
                float2 uv = i.uv;
                float clock = _Time.y;
                if (pixel)
                {
                    float2 px = max(_Pixels.xy, 6);
                    uv = (floor(uv * px) + .5) / px;            // one value per cell
                    clock = floor(clock * _Fps) / _Fps;          // retro stepped animation
                }
                float t = clock + _Seed * 7.3;
                float2 p = float2((uv.x - .5) * 2, uv.y);
                if (h11(_Seed) > .5) p.x = -p.x;                 // mirror half the piles so they do not all lean alike

                // heat shimmer: the edges ripple more the higher they are
                float wobble = (fbm(float2(p.x * 2.2 + _Seed, p.y * 3.4 - t * 2.4)) - .5);
                float2 q = float2(p.x + wobble * .26 * p.y, p.y + wobble * .05);

                float outer = Fire(q, t, 1, 0);
                // sparks: two small drops that leave the tip, rise and shrink
                for (int k = 0; k < 2; k++)
                {
                    float life = frac(t * .55 + k * .5 + _Seed * .37);
                    float r = .085 * (1 - life);
                    float x0 = (k == 0 ? -.10 : .14) + .10 * sin(t * 2.7 + k * 2.3);
                    outer = max(outer, Tongue(q, x0, .66 + life * .32, r * 3.4, r, .05 * sin(t * 4 + k)));
                }
                float middle = Fire(q, t, .58, .03);
                float core = Fire(q, t, .34, .05);

                float edge = pixel ? 0 : max(fwidth(outer), 1e-3) * 1.5;
                float alpha = pixel ? step(0, outer) : smoothstep(0, edge, outer);
                clip(alpha - .01);

                float3 c;
                if (pixel)
                {
                    c = outer < .22 ? _C0.rgb : _C1.rgb;
                    if (middle > 0) c = _C2.rgb;
                    if (core > 0) c = _C3.rgb;
                }
                else
                {
                    c = lerp(_C0.rgb, _C1.rgb, smoothstep(.04, .26, outer));
                    c = lerp(c, _C2.rgb, smoothstep(.0, .14, middle));
                    c = lerp(c, _C3.rgb, smoothstep(.02, .20, core));
                    alpha *= smoothstep(0, .06, p.y);                 // the base melts into the glow on the snow
                }
                return half4(c * _Glow, alpha);
            }
            ENDHLSL
        }
    }
}
