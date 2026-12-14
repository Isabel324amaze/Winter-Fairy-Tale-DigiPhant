Shader "Phantasy/Cake hall contact"{
SubShader{Tags{"Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
Pass{Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
HLSLPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
struct A{float4 p:POSITION;half4 color:COLOR;};struct V{float4 p:SV_POSITION;half alpha:TEXCOORD0;};
V vert(A v){V o;o.p=TransformObjectToHClip(v.p.xyz);o.alpha=v.color.a;return o;}
half4 frag(V i):SV_Target{return half4(.09,.038,.065,i.alpha);}
ENDHLSL}}}
