Shader "DigiPhant/Mine Gallery Cloth"
{
    Properties {
        _BaseColor("Dye",Color)=(1,1,1,1)
        _BaseMap("Cloth",2D)="white" {}
        [Normal] _BumpMap("Weave",2D)="bump" {}
        _BumpScale("Weave relief",Float)=1
        _Smoothness("Smoothness",Range(0,1))=.2
        _Metallic("Metal",Range(0,1))=0
        _KeyDirection("Lamp direction",Vector)=(-.6,.57,-.55,0)
    }
    SubShader {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
        Pass {
            Tags {"LightMode"="SRPDefaultUnlit"}
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor,_BaseMap_ST,_KeyDirection;
            half _Smoothness,_Metallic,_BumpScale;
            CBUFFER_END
            struct Attributes {float4 p:POSITION; float3 n:NORMAL;float4 t:TANGENT;float2 uv:TEXCOORD0;};
            struct Varyings {float4 p:SV_POSITION;float3 world:TEXCOORD0;float3 n:TEXCOORD1;float4 t:TEXCOORD2;float2 uv:TEXCOORD3;};
            Varyings vert(Attributes v) {
                Varyings o;o.world=TransformObjectToWorld(v.p.xyz);o.p=TransformWorldToHClip(o.world);
                o.n=TransformObjectToWorldNormal(v.n);o.t=float4(TransformObjectToWorldDir(v.t.xyz,false),v.t.w*GetOddNegativeScale());
                o.uv=TRANSFORM_TEX(v.uv,_BaseMap);return o;
            }
            half4 frag(Varyings i):SV_Target {
                float3 n=normalize(i.n);
                if(dot(i.t.xyz,i.t.xyz)>.001) {
                    float3 t=normalize(i.t.xyz),b=cross(n,t)*i.t.w;
                    float3 yarn=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,i.uv),_BumpScale*.6);
                    n=normalize(t*yarn.x+b*yarn.y+n*yarn.z);
                }
                float3 v=GetWorldSpaceNormalizeViewDir(i.world),l=normalize(_KeyDirection.xyz);
                float lit=smoothstep(-.36,.91,dot(n,l));
                float3 cloth=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb*_BaseColor.rgb;
                float rim=pow(1-saturate(dot(n,v)),3.8);
                float gloss=pow(saturate(dot(n,normalize(l+v))),lerp(20.,88.,_Smoothness));
                float3 light=lerp(float3(.31,.26,.36),float3(1.17,.99,.80),lit);
                float3 colour=cloth*light+cloth*rim*.16;
                colour+=(.012+.24*_Smoothness+.22*_Metallic)*gloss*lerp(float3(1,.89,.70),cloth,_Metallic);
                return half4(colour,1);
            }
            ENDHLSL
        }
    }
}
