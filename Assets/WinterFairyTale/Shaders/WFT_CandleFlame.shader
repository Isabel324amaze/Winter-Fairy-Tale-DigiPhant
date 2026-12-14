// Winter Fairy Tale - the four-colour birthday candle flame in the castle's party hall (WFT_Builder_PartyHall.cs).
// One closed lathe mesh with VERTEX COLOURS (linear, not converted): the four fires as soft layers with tongue-shaped
// seams (coal coral -> candle gold -> giant ice cyan -> ghost violet), each seam lit by a thin pale band of light.
//   vertex   uv0.x = height fraction 0 (root) .. 1 (tip); uv2 (mesh channel 2) = offset from the root (m); colour.a = 1 flame / 0 halo shell
//            the flame sways a little (grows toward the tip), breathes (+-4 %) and stretches with _Time - no script
//   fragment flame: colour x _Intensity, a pale hot core where the surface faces the camera (lower half of the flame),
//            the silhouette fades out into pure additive light (premultiplied: rgb stays, alpha drops) = soft glowing edge
//            halo:  a larger shell drawn purely additively, strongest in the middle, nothing at its outline = soft glow
//                   around the flame from every side (no camera-facing quad needed)
// Transparent, no depth write, no shadows, no lighting.
Shader "WinterFairyTale/CandleFlame"
{
    Properties
    {
        _Intensity ("Flame Brightness (x vertex colour)", Float) = 1.6
        [HDR] _CoreColor ("Hot Core Colour (HDR)", Color) = (2.2, 2.0, 1.75, 1)
        _CoreAmount ("Hot Core Amount", Range(0, 1)) = 0.5
        _EdgeSoft ("Soft Edge Width", Range(0.01, 1)) = 0.45
        _HaloAmount ("Halo Strength", Range(0, 2)) = 0.35
        _HaloPower ("Halo Falloff", Range(0.5, 8)) = 2.5
        _Sway ("Sway (m at the tip)", Float) = 0.04
        _Breath ("Breathing (fraction)", Range(0, 0.2)) = 0.04
        _Speed ("Animation Speed", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "CandleFlame"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _CoreColor;
                float _Intensity, _CoreAmount, _EdgeSoft, _HaloAmount, _HaloPower, _Sway, _Breath, _Speed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                float3 offset : TEXCOORD2;     // this vertex relative to the flame's root on its axis, in metres (survives static batching)
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color : COLOR;
                float3 normalWS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float2 tf : TEXCOORD2;          // x = height fraction, y = fog factor
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                float t = saturate(i.uv.x);
                float T = _Time.y * _Speed;
                // the mesh is modelled in metres at world scale 1 without rotation; static batching bakes it into world
                // space, so the animation works on the offset from the root instead of on object space
                float3 rootWS = TransformObjectToWorld(i.positionOS.xyz) - i.offset;
                float3 p = i.offset;
                // breathing: the body swells and the tip stretches, phase running up the flame
                float br = 1.0 + _Breath * sin(T * 2.6 - t * 3.0);
                p.xz *= br;
                p.y *= 1.0 + _Breath * 0.6 * sin(T * 1.9 + 0.7);
                // sway: a gentle lean that grows toward the tip
                float w = t * sqrt(t);
                p.x += w * _Sway * (sin(T * 2.1) + 0.45 * sin(T * 4.7 + 1.3));
                p.z += w * _Sway * 0.6 * (sin(T * 1.7 + 2.0) + 0.4 * sin(T * 3.9));
                o.positionWS = rootWS + p;
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.color = i.color;
                o.tf = float2(t, ComputeFogFactor(o.positionCS.z));
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 v = normalize(_WorldSpaceCameraPos - i.positionWS);
                float ndv = saturate(dot(n, v));
                float t = i.tf.x;
                float3 col = i.color.rgb * _Intensity;
                if (i.color.a < 0.5)
                {
                    // halo shell: additive only, fades to nothing at its outline and toward the tip
                    float g = pow(ndv, _HaloPower) * _HaloAmount * (1.0 - 0.6 * smoothstep(0.5, 1.0, t));
                    return half4(MixFogColor(col * g, 0, i.tf.y), 0);
                }
                // pale hot core facing the camera, in the lower and middle part of the flame
                float coreMask = smoothstep(0.0, 0.12, t) * (1.0 - smoothstep(0.35, 0.8, t));
                col = lerp(col, _CoreColor.rgb, pow(ndv, 3.0) * coreMask * _CoreAmount);
                // the silhouette turns into pure light: alpha falls off, the colour stays (premultiplied)
                float a = smoothstep(0.0, _EdgeSoft, ndv);
                col = MixFogColor(col, unity_FogColor.rgb * a, i.tf.y);
                return half4(col, a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
