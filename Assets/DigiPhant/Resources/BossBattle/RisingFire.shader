Shader "DigiPhant/RisingFire" {
Properties { _Clock("Time",Float)=0 _Seed("Offset",Float)=0 }
SubShader {Tags {"Queue"="Transparent" "RenderType"="Transparent"} Pass {
Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
CGPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "UnityCG.cginc"
float _Clock,_Seed;
struct v2 {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;};
v2 vert(appdata_base v){v2 o;o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.texcoord.xy;return o;}
float hash(float2 q){return frac(sin(dot(q,float2(127.1,311.7)))*43758.5);}
float noise(float2 p){float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);}
float fb(float2 p){return .56*noise(p)+.29*noise(p*2.1+7.3)+.15*noise(p*4.4-2.3);}
float4 frag(v2 v):SV_Target{
float y=v.uv.y,x=(v.uv.x-.5)*2,t=_Clock;
float2 p=float2(x*2.3+_Seed,y*3.3-t*2.15);
float eddy=fb(p*.77+float2(1.3,0));x+=y*(eddy-.5)*1.20;
float n=fb(p+float2(eddy*2,0));float h=1-y;
float f=h*.98-abs(x)*.93+(n-.5)*1.32-.10;
float a=smoothstep(-.035,.14,f)*smoothstep(0,.14,y-.085*x*x)*smoothstep(0,.12,1-abs((v.uv.x-.5)*2));
float heat=saturate(f*1.15+.09*(1-y));
float3 col=lerp(float3(.76,.075,.015),float3(1,.28,.012),smoothstep(.02,.35,heat));
col=lerp(col,float3(1,.77,.19),smoothstep(.32,.74,heat));col=lerp(col,float3(1,.98,.79),smoothstep(.64,.96,heat));
return float4(col,a*.94);}
ENDCG
}}}
