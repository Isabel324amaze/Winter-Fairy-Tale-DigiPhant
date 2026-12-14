// TDF: the flames on the new friend models (candle friend, ghost friend). TDF_Friends.cs bakes the flame colour into
// the mesh's vertex colours (gold at the root -> orange at the tip, or the ghost's violets); this shader turns the
// faces that look at the camera towards a pale core (so the edges keep the colour), draws it unlit a little over 1
// so the bloom picks it up, with a slow flicker. The Flame bone already sways the mesh.
Shader "TDF/FriendFlame"
{
    Properties
    {
        _Intensity ("Brightness", Float) = 1.35
        _CoreColor ("Core", Color) = (1, 0.97, 0.78, 1)
        _CoreAmount ("Core amount", Range(0, 1)) = 0.85
        _CorePower ("Core falloff", Float) = 2.2
        _Flicker ("Flicker", Float) = 0.08
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _CoreColor;
                float _Intensity, _Flicker, _CoreAmount, _CorePower;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float4 color : COLOR; float3 normalWS : TEXCOORD0; float3 viewWS : TEXCOORD1; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(i);
                float3 p = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(p);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.viewWS = GetWorldSpaceViewDir(p);
                o.color = i.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float flicker = 1 + _Flicker * (sin(t * 11.0) * .6 + sin(t * 17.3 + 1.7) * .4);
                float facing = abs(dot(normalize(i.normalWS), normalize(i.viewWS)));
                float3 c = lerp(i.color.rgb, _CoreColor.rgb, _CoreAmount * pow(facing, _CorePower));
                return half4(c * _Intensity * flicker, 1);
            }
            ENDHLSL
        }
    }
}
