Shader "WinterFairyTale/RisingSmoke"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Input { float4 vertex:POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            struct Vary { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; float phase:TEXCOORD1; };
            Vary vert(Input v){
                Vary o; o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.uv*2-1;o.color=v.color;
                o.phase=v.color.b*13;return o;
            }
            float hash(float2 p){float3 a=frac(float3(p.xyx)*.1031);a+=dot(a,a.yzx+33.33);return frac((a.x+a.y)*a.z);}
            float noise(float2 p){
                float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
            }
            float clouds(float2 p){
                float2x2 m=float2x2(1.7,1.1,-1.1,1.7);
                float v=noise(p)*.53;p=mul(m,p)+5.1;v+=noise(p)*.27;p=mul(m,p)-2.4;
                v+=noise(p)*.14;return v+noise(mul(m,p))*.06;
            }
            half4 frag(Vary i):SV_Target{
                float2 p=i.uv;
                float2 sampleAt=p*2.1+float2(i.phase,-_Time.y*.24);
                float n=clouds(sampleAt);
                float mass=saturate((1-length(p)+.72*(n-.56))*1.38);
                float density=mass*mass*smoothstep(.16,.75,n)*(1-smoothstep(.82,1,length(p)));
                float light=saturate(.5+.3*p.y-.2*p.x+2.0*(n-clouds(sampleAt+float2(-.17,.24))));
                float3 rgb=lerp(float3(.105,.085,.094),float3(.56,.49,.48),light);
                float alpha=density*i.color.a;
                return half4(rgb*alpha,alpha);
            }
            ENDCG
        }
    }
}
