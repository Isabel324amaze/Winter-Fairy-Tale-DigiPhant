// Winter Fairy Tale - ghost veil (the ghost lady boss: organza hair sheets, glitter glass body, ribbon veils).
// One transparent forward pass (alpha blended, no depth write, two-sided by default):
//   colour      root colour -> tip colour along uv.x (per-vertex gradient), soft wrap light with a lavender shadow tint
//   opacity     root opacity -> tip opacity, times uv.z (per-vertex), plus a fresnel rim that is brighter and denser
//   sheets      uv.y runs across a sheet (0 and 1 = its edges): soft edge fade, a fine light edge line, hair strand lines
//   glitter     two layers of tiny round specks hashed in OBJECT space (they stay on the surface); every speck has its
//               own facet tilt and phase, so it flashes when the view changes and twinkles with _Time; values above 1
//               feed the bloom. A still frame shows a fixed sprinkle (the phases differ), so offline renders look right.
// Optional depth-only pass ("SRPDefaultUnlit", material float _ZPass = 1): a second material on the body parts
// writes the depth of the whole figure first, so the translucent body shows only its nearest surface (no back faces,
// no doubled joints) while the opaque glowing skeleton drawn earlier stays visible through it.
//   fire        _Fire > 0: the far end of a sheet (uv.x beyond _FireStart) is on purple ghost fire: streaks of royal
//               purple, then electric violet flame with bright lilac hot streaks run up the strands (noise that
//               scrolls toward the tip with _Time) and the very end burns away in ragged licks.
// Vertex data: uv0 = (along 0..1, across 0..1, opacity multiplier, shade offset). No textures.
Shader "WinterFairyTale/GhostVeil"
{
    Properties
    {
        _BaseColor ("Root Colour (a = opacity)", Color) = (0.80, 0.60, 0.90, 0.40)
        _TipColor ("Tip Colour (a = opacity)", Color) = (0.90, 0.80, 1.0, 0.20)
        _GradPower ("Gradient Power", Range(0.2, 4)) = 1
        _ShadowTint ("Shadow Tint", Color) = (0.76, 0.68, 0.96, 1)
        _Wrap ("Wrap Lighting", Range(0, 1)) = 0.6
        _Glow ("Self Glow", Range(0, 3)) = 0
        _RimColor ("Rim Colour", Color) = (1.0, 0.86, 0.98, 1)
        _RimPower ("Rim Power", Range(0.5, 8)) = 2.5
        _RimStrength ("Rim Tint Amount", Range(0, 4)) = 1
        _RimHot ("Rim Hot Line (HDR)", Range(0, 4)) = 0
        _RimAlpha ("Rim Opacity", Range(0, 1)) = 0.5
        _Gloss ("Glass Highlights", Range(0, 3)) = 0
        _InnerColor ("Inner Light Colour", Color) = (1.0, 0.84, 0.70, 1)
        _InnerGlow ("Inner Light", Range(0, 3)) = 0
        _EdgeColor ("Edge / Strand Line Colour", Color) = (1.0, 0.94, 0.90, 1)
        _EdgeLine ("Edge Line Strength", Range(0, 3)) = 0
        _EdgeWidth ("Edge Line Width (uv)", Range(0, 0.5)) = 0.03
        _EdgeSoft ("Edge Fade (uv)", Range(0, 1)) = 0.05
        _EdgeRootFade ("Edge Line Only Toward Tips", Range(0, 1)) = 0
        _EdgeBand ("Edge Band Width (0..1 of the half width)", Range(0.01, 1)) = 0.5
        _EdgeTint ("Edge Band: Blend To Tip Colour", Range(0, 1)) = 0
        _EdgeAlpha ("Edge Band: Opacity Multiplier", Range(0, 1)) = 1
        _StrandWave ("Strand Waviness", Range(0, 3)) = 0
        _Sheen ("Silk Sheen Bands", Range(0, 2)) = 0
        _GlitterStar ("Glitter Star Rays (big specks)", Range(0, 4)) = 0
        _Strands ("Strand Count (0 = off)", Float) = 0
        _StrandLight ("Strand Highlights", Range(0, 1)) = 0.3
        _StrandVar ("Strand Opacity Variation", Range(0, 1)) = 0.2
        _GlitterColor ("Glitter Colour", Color) = (1.0, 0.90, 0.74, 1)
        _Glitter ("Glitter Brightness", Range(0, 8)) = 0
        _GlitterDensity ("Glitter Cells per Metre", Float) = 30
        _GlitterAmount ("Glitter Coverage", Range(0, 1)) = 0.5
        _GlitterSize ("Glitter Speck Size", Range(0.05, 0.5)) = 0.24
        _Twinkle ("Twinkle Speed", Float) = 2.5
        _Fire ("Burning Tips (0 = off)", Range(0, 1)) = 0
        _FireStart ("Burning Tips: Start (uv.x)", Range(0, 1)) = 0.75
        _FireNoise ("Burning Tips: Noise Cells (across, along)", Vector) = (5, 9, 0, 0)
        [HDR] _FireColor ("Burning Tips: Flame Colour", Color) = (0.42, 0.045, 1.6, 1)
        [HDR] _FireTipColor ("Burning Tips: Outer Colour", Color) = (0.24, 0.018, 0.9, 1)
        [HDR] _FireHotColor ("Burning Tips: Hot Streak Colour", Color) = (0.62, 0.24, 2.0, 1)
        _FireAlpha ("Burning Tips: Flame Opacity", Range(0, 1)) = 0.85
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
        _ZPass ("Depth-only material (0 / 1)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor, _TipColor, _ShadowTint, _RimColor, _InnerColor, _EdgeColor, _GlitterColor;
            float _GradPower, _Wrap, _Glow, _RimPower, _RimStrength, _RimHot, _RimAlpha, _InnerGlow, _Gloss;
            float _EdgeLine, _EdgeWidth, _EdgeSoft, _EdgeRootFade, _Strands, _StrandLight, _StrandVar;
            float _Glitter, _GlitterDensity, _GlitterAmount, _GlitterSize, _Twinkle, _Cull, _ZPass;
            float _EdgeBand, _EdgeTint, _EdgeAlpha, _StrandWave, _Sheen, _GlitterStar;
            float4 _FireColor, _FireTipColor, _FireHotColor, _FireNoise;
            float _Fire, _FireStart, _FireAlpha;
        CBUFFER_END
        ENDHLSL

        // ---- depth only (used by the "body depth" material: _ZPass = 1)
        Pass
        {
            Name "GhostDepth"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex vertZ
            #pragma fragment fragZ
            #pragma multi_compile_instancing

            struct AttributesZ { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct VaryingsZ { float4 positionCS : SV_POSITION; };

            VaryingsZ vertZ(AttributesZ i)
            {
                VaryingsZ o;
                UNITY_SETUP_INSTANCE_ID(i);
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS;
                if (_ZPass < 0.5) o.positionCS = float4(2.0, 2.0, 2.0, 1.0);      // not a depth material: clip everything
                return o;
            }

            half4 fragZ(VaryingsZ i) : SV_Target { return 0; }
            ENDHLSL
        }

        // ---- colour
        Pass
        {
            Name "GhostForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 uv : TEXCOORD2;
                float4 posOSFog : TEXCOORD3;      // xyz = object-space position (glitter), w = fog factor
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
                o.uv = i.uv;
                o.posOSFog = float4(i.positionOS.xyz, ComputeFogFactor(p.positionCS.z));
                if (_ZPass > 0.5) o.positionCS = float4(2.0, 2.0, 2.0, 1.0);      // depth material: no colour
                return o;
            }

            float GhostNoise2(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = frac(sin(dot(i, float2(127.1, 311.7))) * 43758.5453), b = frac(sin(dot(i + float2(1.0, 0.0), float2(127.1, 311.7))) * 43758.5453);
                float c = frac(sin(dot(i + float2(0.0, 1.0), float2(127.1, 311.7))) * 43758.5453), d = frac(sin(dot(i + float2(1.0, 1.0), float2(127.1, 311.7))) * 43758.5453);
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float GhostHash(float3 c)
            {
                return frac(sin(dot(c, float3(12.9898, 78.233, 37.719))) * 43758.5453);
            }

            // one layer of specks: returns brightness (can exceed 1), 'hue' = a second random number of the speck
            float GhostSpecks(float3 pOS, float density, float coverage, float size, float star, float3 n, float3 v, float3 h, float3 kv, out float hue)
            {
                float3 gp = pOS * density + 31.7;
                float3 cell = floor(gp);
                float3 cm = cell - 289.0 * floor(cell / 289.0);
                float rnd = GhostHash(cm);
                hue = frac(rnd * 7.31 + 0.13);
                float3 jit = frac(sin(cm * float3(91.3, 47.1, 23.9) + rnd * 6.1) * 43758.5453) - 0.5;
                float3 off = frac(gp) - (0.5 + jit * 0.4);
                float d = length(off);
                float fw = length(fwidth(gp)) * 0.6;                       // about one pixel, in cell units
                float sz = size * (0.55 + 0.9 * frac(rnd * 13.7));
                float szE = max(sz, fw * 0.9);                             // never smaller than a pixel ...
                float energy = sz / szE;                                   // ... but then dimmer
                float speck = saturate((szE - d) / max(szE * 0.6, fw));
                speck *= speck;
                if (star > 0.001)                                          // four fine rays, aligned with the screen
                {
                    float3 ov = mul((float3x3)UNITY_MATRIX_V, mul((float3x3)UNITY_MATRIX_M, off));
                    ov *= d / max(length(ov), 1e-5);                       // back to cell units whatever the object scale
                    float2 a = abs(ov.xy);
                    float arm = min(szE * star, 0.3);
                    float thin = max(szE * 0.2, fw * 0.75);
                    float rays = saturate(1.0 - max(a.x, a.y) / arm) * saturate(1.0 - min(a.x, a.y) / thin);
                    speck = max(speck, rays * rays * 0.85);
                }
                float fade = saturate(1.6 - fw * 1.6);                     // cells smaller than a pixel: fade the layer out
                float3 fn = normalize(n + jit * 1.5);
                float flash = pow(saturate(dot(fn, v)), 10.0) + pow(saturate(dot(fn, h)), 24.0) + pow(saturate(dot(reflect(-v, fn), kv)), 16.0);
                float tw = 0.5 + 0.5 * sin(_Time.y * _Twinkle * (0.6 + rnd) + rnd * 40.0);
                tw *= tw;
                float on = step(1.0 - coverage, frac(rnd * 3.77 + 0.31));
                return on * speck * energy * fade * (0.22 + 0.55 * tw + 1.6 * flash * (0.35 + 0.65 * tw));
            }

            half4 frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 n = normalize(i.normalWS);
                n = IS_FRONT_VFACE(face, n, -n);
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float ndv = saturate(abs(dot(n, v)));
                float fres = pow(1.0 - ndv, _RimPower);

                float u = saturate(i.uv.x), across = i.uv.y, opac = i.uv.z, shade = i.uv.w;
                float g = saturate(pow(u, _GradPower) + shade);
                float3 base = lerp(_BaseColor.rgb, _TipColor.rgb, g);
                float alpha = lerp(_BaseColor.a, _TipColor.a, g) * opac;

                // soft wrap light: the shaded side goes lavender, never dark
                Light light = GetMainLight();
                float nl = saturate((dot(n, light.direction) + _Wrap) / (1.0 + _Wrap));
                float3 col = base * lerp(_ShadowTint.rgb, float3(1.0, 1.0, 1.0), nl) * (1.0 + _Glow);

                // hair strands: fine lines running along the sheet, every band a little more or less dense
                if (_Strands > 0.5)
                {
                    // the strand bundles drift across the sheet as they run along it (never ruler-straight)
                    float wav = sin(u * 8.3 + shade * 50.0 + i.uv.z * 3.0) * 0.45 + sin(u * 3.7 + shade * 23.0) * 0.55;
                    float s = across * _Strands + wav * _StrandWave + shade * 37.0;
                    float fs = fwidth(across * _Strands);
                    float sid = floor(s);
                    float h1 = frac(sin(sid * 12.9898 + 4.1) * 43758.5453);
                    float h2 = frac(h1 * 7.31 + 0.17);
                    float aaS = saturate(1.5 - fs * 1.8);                   // strands thinner than a pixel melt away
                    float tri = abs(frac(s) - 0.5) * 2.0;                   // 0 in the middle of a strand, 1 between strands
                    float ln = (1.0 - smoothstep(0.16, 0.16 + max(fs * 2.0, 0.06), tri)) * step(0.55, h1);
                    ln *= 0.55 + 0.45 * sin(u * (7.0 + h2 * 9.0) + h1 * 31.0);   // the lines come and go along the lock
                    ln = saturate(ln) * aaS;
                    // soft folds: each band a little denser or thinner, smoothly blended into its neighbours
                    float hN = frac(sin((sid + 1.0) * 12.9898 + 4.1) * 43758.5453);
                    float fold = lerp(h2, frac(hN * 7.31 + 0.17), smoothstep(0.0, 1.0, frac(s)));
                    alpha *= 1.0 - _StrandVar * fold * aaS;
                    col *= 1.0 + (fold - 0.5) * 0.22 * _StrandVar * aaS;
                    col = lerp(col, _EdgeColor.rgb, ln * _StrandLight);
                    alpha = saturate(alpha + ln * _StrandLight * 0.35 * opac);
                    // silk sheen: two soft light bands across the lock, where it turns over
                    float sh = pow(saturate(sin(u * 9.4 + shade * 19.0 + across * 1.7) * 0.5 + 0.5), 6.0) * (0.35 + 0.65 * fold);
                    col += _EdgeColor.rgb * (sh * _Sheen * 0.35);
                }

                // inner light (warm, where the surface faces the viewer = over the glowing bones) and fresnel rim
                col += _InnerColor.rgb * (_InnerGlow * ndv * ndv);
                col = lerp(col, _RimColor.rgb, saturate(fres * _RimStrength));          // denser, more saturated toward the silhouette
                float hot = fres * fres;
                hot *= hot;
                col += (_RimColor.rgb * 0.6 + 0.5 * hot) * (hot * _RimHot);             // white-hot line on the very edge
                alpha = saturate(alpha + fres * _RimAlpha * saturate(opac));
                if (_Gloss > 0.001)                                                      // glass sheen: sun glint + a view-anchored softbox
                {
                    float3 hh = normalize(light.direction + v);
                    float3 kvg = normalize(mul((float3x3)UNITY_MATRIX_I_V, float3(-0.45, 0.6, 0.65)));
                    float sp = pow(saturate(dot(n, hh)), 90.0) * 1.2 + pow(saturate(dot(reflect(-v, n), kvg)), 28.0) * 0.8;
                    col += sp * _Gloss;
                    alpha = saturate(alpha + sp * _Gloss * 0.6);
                }

                // sheet edges: soft fade to nothing, then a fine light line right on the edge
                float ev = min(across, 1.0 - across) * 2.0;                 // 0 on an edge, 1 on the centre line
                float fe = max(fwidth(ev), 1e-4);
                float eb = 1.0 - smoothstep(0.0, _EdgeBand, ev);            // organza: paler and thinner toward the edge of a sheet
                col = lerp(col, _TipColor.rgb * lerp(_ShadowTint.rgb, float3(1.0, 1.0, 1.0), nl), eb * _EdgeTint);
                alpha *= lerp(1.0, _EdgeAlpha, eb);
                float edgeFade = smoothstep(0.0, max(_EdgeSoft, fe), ev);
                alpha *= edgeFade;
                if (_EdgeLine > 0.001)
                {
                    float lw = max(_EdgeWidth, fe * 1.5);
                    float el = (1.0 - smoothstep(lw, lw + fe * 1.5, ev)) * saturate(ev / fe);
                    el *= lerp(1.0, smoothstep(0.12, 0.6, u), _EdgeRootFade);          // no hard lines inside the dense root mass
                    col = lerp(col, _EdgeColor.rgb * max(1.0, _EdgeLine), saturate(el * _EdgeLine));
                    alpha = saturate(alpha + el * _EdgeLine * 0.6 * saturate(opac));
                }

                // glitter dust: a fine dense layer and a sparse layer of bigger, brighter specks
                if (_Glitter > 0.001)
                {
                    float3 h = normalize(light.direction + v);
                    float3 kv = normalize(mul((float3x3)UNITY_MATRIX_I_V, float3(-0.45, 0.6, 0.65)));
                    float hue1, hue2;
                    float g1 = GhostSpecks(i.posOSFog.xyz, _GlitterDensity, _GlitterAmount, _GlitterSize, 0.0, n, v, h, kv, hue1);
                    float g2 = GhostSpecks(i.posOSFog.xyz + 7.3, _GlitterDensity * 0.37, _GlitterAmount * 0.3, _GlitterSize * lerp(1.15, 0.6, saturate(_GlitterStar)),
                        _GlitterStar, n, v, h, kv, hue2) * 2.2;
                    float3 c1 = lerp(_GlitterColor.rgb, float3(1.0, 0.86, 0.96), hue1 * 0.8);
                    float3 c2 = lerp(_GlitterColor.rgb, float3(1.0, 0.97, 0.90), hue2 * 0.7);
                    float3 glit = (c1 * g1 + c2 * g2) * _Glitter;
                    col += min(glit, float3(6.0, 6.0, 6.0));
                    alpha = saturate(alpha + (g1 + g2) * saturate(_Glitter) * saturate(opac));
                }

                // burning tips: ghost fire eats into the far end of the sheet
                if (_Fire > 0.001)
                {
                    float2 q = float2(across * _FireNoise.x + shade * 57.0 + opac * 13.0, u * _FireNoise.y - _Time.y * 1.2 + shade * 31.0);
                    float f1 = GhostNoise2(q), f2 = GhostNoise2(q * float2(2.3, 2.1) + 7.1);
                    float fn = f1 * 0.65 + f2 * 0.35;
                    float b = saturate((u - _FireStart) / max(1.0 - _FireStart, 0.01));               // 0 = not burning yet, 1 = the very end
                    float heat = saturate(b * 1.5 + (fn - 0.5) * 1.2) * smoothstep(0.0, 0.15, b);     // licks run up the strands ahead of the glow
                    float fa = heat * _Fire;
                    float3 fc = lerp(_FireTipColor.rgb, _FireColor.rgb, smoothstep(0.4, 0.85, heat)); // royal purple where it starts, electric violet where it burns
                    fc = lerp(fc, _FireHotColor.rgb, smoothstep(0.78, 1.0, heat * (0.55 + 0.9 * f1)));  // bright lilac streaks in the hottest licks
                    fc *= 0.8 + 0.5 * f2;
                    col = lerp(col, fc, smoothstep(0.0, 0.55, fa));
                    float licks = 1.0 - smoothstep(0.6, 1.0, b + (f2 - 0.5) * 0.6 - 0.2 * ev);        // the end burns away, edges first
                    alpha = lerp(alpha, max(alpha, _FireAlpha * edgeFade * saturate(opac)), fa) * lerp(1.0, licks, _Fire);
                }

                col = MixFog(col, i.posOSFog.w);
                return half4(col, saturate(alpha));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
