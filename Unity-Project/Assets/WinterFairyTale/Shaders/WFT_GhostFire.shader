// Winter Fairy Tale - ghost fire (the ghost lady boss: purple will-o'-the-wisp flames, electric violet with a
// lilac-white core, royal purple licking tips and a dark violet outline). No textures, no particles: every flame tongue is a thin strip of triangles that the
// vertex shader turns toward the camera around its own centre line (axial billboard), so a tongue shows its full
// flame silhouette from every side.
//   vertex   uv0 = (along 0..1 root -> tip, across 0..1, opacity (below 1: dimmer, no hot core; above 1: brighter),
//                   random seed of the tongue)
//            uv1 = (centre line point in object space, half width in m)      half width 0 = "plain glow" vertex
//            uv2 = (centre line tangent in object space, length of the tongue in m)
//            the tip sways (travelling wave, grows toward the tip), the tongue stretches and breathes with _Time
//   fragment the visible flame is narrower than the strip: its ridge wanders from side to side (noise along the
//            tongue) and it is eroded by noise streaks that scroll upward; erosion grows toward the tip: ragged,
//            forked, licking ends even in a still frame.
//            colour: a lilac-white core inside a bright lilac inner flame (_InnerColor), lifted a little off the
//            bottom of the tongue -> electric violet body (deeper higher up: x _RiseTint) -> royal purple only in
//            a thin fringe and in the licking tip (beyond _TipStart), with a dark violet outline that keeps the
//            flame readable in front of white snow and of her own lilac body. Premultiplied blending: _Cover /
//            _EdgeCover say how much of the background a flame hides (0 = purely additive glow).
//   fog      premultiplied output: the covering share of a flame fades to the fog colour, its additive share fades
//            to black (fog colour x coverage), so a distant flame melts into the fog instead of glowing brighter than it.
//   plain    vertices with half width 0 are not billboarded: colour = body -> core by uv0.x, alpha = uv0.z (ground glow)
Shader "WinterFairyTale/GhostFire"
{
    Properties
    {
        [HDR] _CoreColor ("Core Colour (lilac-white, HDR)", Color) = (2.6, 1.9, 3.2, 1)
        [HDR] _InnerColor ("Inner Flame Colour (bright lilac, HDR)", Color) = (0.62, 0.24, 2.0, 1)
        [HDR] _MidColor ("Flame Body Colour (HDR)", Color) = (0.42, 0.045, 1.6, 1)
        _RiseTint ("Flame Body: Colour Multiplier Higher Up (rgb)", Vector) = (0.72, 0.7, 0.95, 0)
        [HDR] _TipColor ("Licking Tip Colour (HDR)", Color) = (0.24, 0.018, 0.9, 1)
        [HDR] _EdgeColor ("Outline Colour", Color) = (0.12, 0.012, 0.40, 1)
        _Cover ("Coverage: flame body", Range(0, 1)) = 0.96
        _EdgeCover ("Coverage: outline", Range(0, 1)) = 0.95
        _EdgeWidth ("Outline Width", Range(0.01, 0.6)) = 0.1
        _Erode ("Erosion (grows toward the tip)", Range(0, 2)) = 1.0
        _TipBreak ("Extra Break-up Of The Tip", Range(0, 1)) = 0.15
        _Wobble ("Ridge Wobble (0..1 of the half width)", Range(0, 1.5)) = 0.8
        _NoiseScale ("Noise Cells (x: across the half width, y: per metre along)", Vector) = (1.6, 3.2, 0, 0)
        _Speed ("Upward Scroll (m/s)", Float) = 1.1
        _Sway ("Tip Sway (fraction of the length)", Range(0, 0.5)) = 0.07
        _SwayFreq ("Sway Speed", Float) = 2.6
        _Breath ("Width Pulse", Range(0, 0.5)) = 0.12
        _CoreSize ("Core Length (0..1 of the tongue)", Range(0.05, 1)) = 0.55
        _CoreWidth ("Core Width (0..1 of the half width)", Range(0.05, 1)) = 0.55
        _TipStart ("Tip Colour Starts (0..1 of the tongue)", Range(0.1, 1)) = 0.6
        _PlainCover ("Plain Glow: coverage", Range(0, 1)) = 0.3
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "GhostFire"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _CoreColor, _InnerColor, _MidColor, _RiseTint, _TipColor, _EdgeColor, _NoiseScale;
                float _Cover, _EdgeCover, _EdgeWidth, _Erode, _TipBreak, _Wobble, _Speed, _Sway, _SwayFreq, _Breath, _CoreSize, _CoreWidth, _PlainCover, _TipStart;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 uv : TEXCOORD0;
                float4 centre : TEXCOORD1;
                float4 tangent : TEXCOORD2;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;            // along, across (-1..1), opacity, seed
                float4 mFog : TEXCOORD1;          // xy = metres across / along, z = fog factor, w = 1 flame / 0 plain
                float2 dim : TEXCOORD2;           // half width of the strip here, length of the tongue (m)
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                float u = i.uv.x, c = i.uv.y * 2.0 - 1.0, seed = i.uv.w;
                float hw = i.centre.w, L = i.tangent.w;
                float3 posWS;
                float2 m = 0.0, dim = 1.0;
                if (hw > 0.0)
                {
                    float sc = length(TransformObjectToWorldDir(float3(0.0, 1.0, 0.0), false));
                    float t = _Time.y, ph = seed * 6.2832;
                    float3 cWS = TransformObjectToWorld(i.centre.xyz);
                    float3 tWS = TransformObjectToWorldDir(i.tangent.xyz, false);
                    tWS /= max(length(tWS), 1e-5);
                    float3 side = cross(tWS, _WorldSpaceCameraPos - cWS);
                    float sl = length(side);
                    side = sl > 1e-4 ? side / sl : float3(1.0, 0.0, 0.0);
                    float len = L * sc;
                    float sw = sin(t * _SwayFreq + ph - u * 4.0) + 0.5 * sin(t * _SwayFreq * 2.3 + ph * 1.7 - u * 9.0);
                    cWS += side * (sw * u * sqrt(u) * _Sway * len);                       // the tip licks from side to side
                    cWS += tWS * (u * len * 0.08 * sin(t * 3.1 + ph * 2.0));              // and the tongue stretches
                    float w = hw * sc * (1.0 + _Breath * sin(t * 4.3 + ph * 3.0 + u * 5.0));
                    posWS = cWS + side * (c * w);
                    m = float2(c * w, u * len);
                    dim = float2(w, len);
                }
                else posWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(posWS);
                o.uv = float4(u, c, i.uv.z, seed);
                o.dim = dim;
                o.mFog = float4(m, ComputeFogFactor(o.positionCS.z), hw > 0.0 ? 1.0 : 0.0);
                return o;
            }

            float FireHash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float FireNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = FireHash(i), b = FireHash(i + float2(1.0, 0.0)), c = FireHash(i + float2(0.0, 1.0)), d = FireHash(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float u = saturate(i.uv.x), c = i.uv.y, op = i.uv.z, seed = i.uv.w;
                float boost = max(1.0, op);
                if (i.mFog.w < 0.5)                                                       // plain glow (no flame shape)
                {
                    float a = saturate(op);
                    float3 pc = MixFogColor(lerp(_MidColor.rgb, _CoreColor.rgb, u), unity_FogColor.rgb * _PlainCover, i.mFog.z);
                    return half4(pc * a, a * _PlainCover);
                }
                float t = _Time.y, yy = i.mFog.y;
                // two layers of noise streaks that scroll up the tongue (across = fraction of the width, so the
                // streaks converge toward the tip like stream lines; along = metres)
                float2 q = float2(c * _NoiseScale.x + seed * 37.0, (yy - t * _Speed) * _NoiseScale.y + seed * 91.0);
                float n1 = FireNoise(q);
                float n2 = FireNoise(float2(c * _NoiseScale.x * 2.1 + 3.7 + seed * 11.0, (yy - t * _Speed * 1.6) * _NoiseScale.y * 2.3 + seed * 53.0));
                float n = n1 * 0.62 + n2 * 0.38;
                // the ridge of the flame wanders from side to side inside the strip, more and more toward the tip
                float wob = (FireNoise(float2(seed * 71.0, (yy - t * _Speed * 0.7) * _NoiseScale.y * 0.5)) - 0.5) * _Wobble * u;
                float d = 1.0 - abs(c + wob) / (1.0 - abs(wob));                          // 1 on the ridge, 0 where the flame would touch the edge of the strip
                float T = _Erode * (0.1 + 1.5 * pow(u, 1.2)) + _TipBreak * smoothstep(0.5, 1.0, u);
                float e = d - T * (0.2 + 0.8 * n);                                        // (never right up to the straight edge of the strip)
                // where even the ridge is about to be eaten away the flame fades out (no hair-thin slivers at the tips)
                float2 qr = float2(-wob * _NoiseScale.x + seed * 37.0, q.y);
                float nr = FireNoise(qr) * 0.62 + FireNoise(float2(-wob * _NoiseScale.x * 2.1 + 3.7 + seed * 11.0, (yy - t * _Speed * 1.6) * _NoiseScale.y * 2.3 + seed * 53.0)) * 0.38;
                float er = 1.0 - T * (0.2 + 0.8 * nr);                                    // what is left of the ridge
                float alive = smoothstep(0.02, 0.4, er) * smoothstep(0.005, 0.02, er * i.dim.x / max(i.dim.y, 1e-3));   // (nor needles: slivers thinner than ~1 % of the tongue's length)
                float soft = max(0.09, fwidth(e) * 1.5);
                float mask = smoothstep(0.0, soft, e) * alive * saturate(op) * smoothstep(0.0, 0.05, u) * (1.0 - smoothstep(0.70, 0.96, u));   // (the hair-thin end of a tongue fades out: no needles)
                // colour in nested, ragged layers (every boundary follows the eroded shape, so each layer is itself a
                // little flame): dark violet outline -> royal purple fringe and licking tip -> electric violet body
                // (deeper higher up) -> bright lilac inner flame -> lilac-white core. The bottom rim of the tongue
                // keeps the body colour.
                float heat = saturate(e / 0.85) * (1.0 - 0.45 * u);
                float3 body = lerp(_MidColor.rgb, _MidColor.rgb * _RiseTint.rgb, smoothstep(0.3, 0.9, u));             // deeper higher up
                float tipward = smoothstep(_TipStart, 1.0, u + 0.25 * (n1 - 0.5));
                float3 col = lerp(_TipColor.rgb, body, smoothstep(0.10, 0.25, heat) * (1.0 - 0.8 * tipward));
                col *= 0.8 + 0.45 * n2;                                                   // burning texture inside the flame
                float lift = smoothstep(0.02, 0.14, u) * saturate(op * 2.0 - 1.0);        // dim flames have no hot core
                float inner = smoothstep(0.46, 0.58, heat + 0.2 * (n1 - 0.5)) * saturate(1.3 - u / (_CoreSize * 1.3)) * lift;
                col = lerp(col, _InnerColor.rgb, inner * 0.85);
                float core = smoothstep(1.0 - _CoreWidth, 1.0, heat + 0.3 * (n1 - 0.5)) * saturate(1.25 - 1.25 * u / _CoreSize) * lift;
                col = lerp(col, _CoreColor.rgb, core * 0.9);
                float inside = smoothstep(soft * 0.4, soft * 0.4 + _EdgeWidth, e);
                col = lerp(_EdgeColor.rgb, col * boost, inside);
                float cover = lerp(_EdgeCover, _Cover, inside);
                col = MixFogColor(col, unity_FogColor.rgb * cover, i.mFog.z);
                return half4(col * mask, mask * cover);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
