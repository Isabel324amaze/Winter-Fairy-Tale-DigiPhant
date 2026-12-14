Shader "Phantasy/Castle puzzle print"{
Properties{_MainTex("Cake",2D)="white"{} _Guide("Transfer guide",Range(0,1))=0 _Surface("Surface",Float)=0 _Tint("Tint",Vector)=(1,1,1,1)}
SubShader{Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
Pass{HLSLPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
CBUFFER_START(UnityPerMaterial)
float _Guide,_Surface; float4 _Tint;
CBUFFER_END
struct A{float4 p:POSITION;float2 uv:TEXCOORD0;};
struct V{float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float2 xy:TEXCOORD1;};
V vert(A i){V o;o.pos=TransformObjectToHClip(i.p.xyz);o.uv=i.uv;o.xy=i.p.xz;return o;}
half4 frag(V i):SV_Target{if(_Surface>.5){
float2 p=i.xy;
float shading=1;
if(_Surface>2.5){
float2 cells=float2(p.x+p.y,p.y-p.x)/1.86; float2 cell=floor(cells);
float2 border=min(frac(cells),1-frac(cells));float groove=min(border.x,border.y);
float marble=.021*sin(14*p.x+4*p.y+1.2*sin(2.1*p.y))+ .019*cos(5*p.y-.9*p.x);
shading=1+.095*fmod(abs(cell.x+cell.y),2)+marble-.24*(1-smoothstep(.001,.012,groove));
}else if(_Surface>1.5){
float row=floor((p.y+.29)/.74);float cx=p.x+frac(sin(row*27.11)*137.7)*2.7;
float grain=sin(p.y*71+1.8*sin(cx*1.4+row)+sin(p.y*29.0+cx*.7))*.025+sin(p.y*12+.8*sin(cx*1.7))*.035;
float seam=min(min(frac((p.y+.29)/.74),1-frac((p.y+.29)/.74))*.74,min(frac(cx/3.65),1-frac(cx/3.65))*3.65);
shading=.99+grain-.16*(1-smoothstep(.001,.010,seam))+.035*sin(32*row+floor(cx/3.65));
}else{
float broad=.022*sin(5*p.x+2*sin(3*p.y))+.013*sin(p.y*17+p.x);
float aa=1-smoothstep(.26,1.25,max(fwidth(p.x),fwidth(p.y))*51);
float thread=(sin(154*p.x+sin(142*p.y))*.032+sin(159*p.y)*.024)*aa;
shading=1+broad+thread;}
return half4(_Tint.rgb*shading,1);}
half3 col=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).rgb;
half lum=dot(col,half3(.22,.69,.09));half3 paper=half3(.57,.405,.275);
return half4(lerp(col,lerp(paper*.63,paper*1.35,lum)+.08*col,_Guide),1);}
ENDHLSL}}}
