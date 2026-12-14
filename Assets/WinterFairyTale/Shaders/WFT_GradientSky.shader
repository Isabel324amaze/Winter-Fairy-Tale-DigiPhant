// Winter Fairy Tale - painterly gradient sky with procedural stars and a crescent moon.
Shader "WinterFairyTale/GradientSky"
{
    Properties
    {
        _TopColor ("Top", Color) = (0.36, 0.42, 0.75, 1)
        _MidColor ("Middle", Color) = (0.74, 0.68, 0.92, 1)
        _HorizonColor ("Horizon", Color) = (0.98, 0.83, 0.89, 1)
        _BottomColor ("Below Horizon", Color) = (0.93, 0.89, 0.95, 1)
        _HorizonHeight ("Horizon Blend", Range(0.01, 0.6)) = 0.16
        _TopHeight ("Top Blend", Range(0.1, 1.0)) = 0.7
        [HDR] _StarColor ("Star Color", Color) = (1.8, 1.6, 1.2, 1)
        _StarDensity ("Star Density", Float) = 110
        _StarAmount ("Star Amount", Range(0, 0.1)) = 0.02
        _StarStart ("Star Start Height", Range(0, 1)) = 0.16
        _MoonDir ("Moon Direction", Vector) = (-0.35, 0.42, 0.84, 0)
        [HDR] _MoonColor ("Moon Color", Color) = (1.6, 1.45, 1.15, 1)
        _MoonSize ("Moon Size (cos)", Range(0.99, 0.99999)) = 0.9994
        _CloudAmount ("Cloud Amount (0 = none)", Range(0, 1)) = 0
        _CloudScale ("Cloud Scale", Float) = 1.6
        _CloudLit ("Cloud Lit Colour", Color) = (1.0, 0.92, 0.95, 1)
        _CloudShade ("Cloud Shade Colour", Color) = (0.86, 0.72, 0.90, 1)
        _SunDir ("Glow Direction", Vector) = (0.0, 0.12, 1.0, 0)
        _SunGlow ("Glow Colour (a = strength)", Color) = (1.0, 0.85, 0.80, 0)
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _TopColor, _MidColor, _HorizonColor, _BottomColor, _StarColor, _MoonDir, _MoonColor;
            float _HorizonHeight, _TopHeight, _StarDensity, _StarAmount, _StarStart, _MoonSize;
            float _WFTGiantCanopy, _WFTForestHorizonHaze;
            float _CloudAmount, _CloudScale;
            float4 _CloudLit, _CloudShade, _SunDir, _SunGlow;

            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            float hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = hash31(float3(i, 1.7)), b = hash31(float3(i + float2(1, 0), 1.7));
                float c = hash31(float3(i + float2(0, 1), 1.7)), e = hash31(float3(i + float2(1, 1), 1.7));
                return lerp(lerp(a, b, u.x), lerp(c, e, u.x), u.y);
            }

            float fbm(float2 p)
            {
                float s = 0.0, a = 0.5;
                for (int k = 0; k < 4; k++) { s += a * vnoise(p); p = p * 2.03 + 11.7; a *= 0.5; }
                return s;
            }

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }


            float4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float y = d.y;
                float3 col;
                if (y > 0)
                {
                    float t1 = smoothstep(0.0, 1.0, saturate(y / _HorizonHeight));
                    float t2 = smoothstep(0.0, 1.0, saturate((y - _HorizonHeight) / max(0.01, _TopHeight - _HorizonHeight)));
                    col = lerp(_HorizonColor.rgb, _MidColor.rgb, t1);
                    col = lerp(col, _TopColor.rgb, t2);
                }
                else
                {
                    col = lerp(_HorizonColor.rgb, _BottomColor.rgb, saturate(-y * 4.0));
                }

                // stars
                float3 sp = d * _StarDensity;
                float3 cell = floor(sp);
                float3 f = sp - cell;
                float h = hash31(cell);
                float3 o = float3(hash31(cell + 17.1), hash31(cell + 31.7), hash31(cell + 47.3));
                float dist = length(f - o);
                float star = step(1.0 - _StarAmount, h) * saturate(1.0 - dist * 6.0);
                star = star * star * (0.5 + 0.9 * frac(h * 137.1));
                star *= saturate((y - _StarStart) * 3.0);
                col += _StarColor.rgb * star;

                // crescent moon
                float3 md = normalize(_MoonDir.xyz);
                float m1 = smoothstep(_MoonSize, _MoonSize + 0.00012, dot(d, md));
                float3 md2 = normalize(md + float3(0.012, 0.009, 0.0));
                float m2 = smoothstep(_MoonSize, _MoonSize + 0.00012, dot(d, md2));
                col += _MoonColor.rgb * saturate(m1 - m2);
                col += _MoonColor.rgb * 0.06 * pow(saturate(dot(d, md)), 250.0);

                // soft glow around the low sun (backlit haze)
                float sg = saturate(dot(d, normalize(_SunDir.xyz)));
                col += _SunGlow.rgb * _SunGlow.a * (pow(sg, 6.0) * 0.6 + pow(sg, 60.0) * 0.8);

                // painterly clouds on a virtual dome: long soft streaks, lit on top, lavender underneath
                if (_CloudAmount > 0.001 && y > -0.02)
                {
                    float2 uv = d.xz / (y + 0.18) * _CloudScale;
                    uv.x *= 0.75; // gently stretched
                    uv += (fbm(uv * 0.5 + 5.2) - 0.5) * 1.2; // domain warp: billowy shapes
                    float n = fbm(uv + float2(3.1, 7.7));
                    float n2 = fbm(uv * 1.9 + float2(n * 1.4, 2.3));
                    float cover = saturate((n * 0.7 + n2 * 0.5 - (0.85 - _CloudAmount * 0.8)) * 4.0);
                    float lit = saturate(0.5 + (fbm(uv + float2(0.0, 0.18)) - n) * 6.0 + sg * 0.6);
                    float3 cc = lerp(_CloudShade.rgb, _CloudLit.rgb, lit);
                    float fade = saturate(y * 8.0) * (1.0 - saturate((y - 0.75) * 3.0));
                    col = lerp(col, cc, cover * fade * 0.8);
                    col += _CloudLit.rgb * cover * (1.0 - cover) * 1.2 * sg * fade; // silver lining toward the sun
                }

                float3 woodland = lerp(float3(.029,.043,.069),float3(.046,.072,.12),saturate(y));
                col = lerp(col, woodland + col * .035, _WFTGiantCanopy);
                // Only long, shallow sight lines look through the fog bank. The canopy gaps reveal daylight.
                float bank = (1.0 - smoothstep(.015,.46,y)) * _WFTForestHorizonHaze;
                col = lerp(col,unity_FogColor.rgb,bank);
                return float4(col, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
