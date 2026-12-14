Shader "PhantasyCoaster/Wispy Mine Passage"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Input { float4 position:POSITION; float4 color:COLOR; };
            struct Surface { float4 clip:SV_POSITION; float3 local:TEXCOORD0; float4 color:COLOR; };
            Surface vert(Input i)
            {
                Surface o;
                o.clip=TransformObjectToHClip(i.position.xyz);
                o.local=i.position.xyz;
                o.color=i.color;
                return o;
            }
            float hash(float2 p) { return frac(sin(dot(p,float2(37.2,127.1)))*4375.51); }
            float noise(float2 p)
            {
                float2 k=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(k),hash(k+float2(1,0)),f.x),
                            lerp(hash(k+float2(0,1)),hash(k+1),f.x),f.y);
            }
            half4 frag(Surface i):SV_Target
            {
                if (i.color.a>.5)
                {
                    float3 c=i.color.rgb;
                    float strata=noise(i.local.xy*float2(8,17)+i.local.z*7)*.22+noise(i.local.yz*32+i.local.x*9)*.08;
                    return half4(c*c*(.86+strata),1);
                }
                float3 eye=TransformWorldToObject(GetCameraPositionWS());
                float3 d=normalize(i.local-eye);
                if(d.z<.02) return half4(.016,.009,.031,1);
                // A ray entering the threshold meets the curved walls, floor, or the far bend.
                float2 origin=i.local.xy/float2(2.02,1.75);
                float2 dir=d.xy/float2(2.02,1.75) - float2(.038,.007)*d.z;
                float a=max(dot(dir,dir),.0001), b=dot(origin,dir);
                float wall=(-b+sqrt(max(0,b*b+a*(1-dot(origin,origin)))))/a;
                float floorHit=d.y<-.001 ? (-1.50-i.local.y)/d.y : 500;
                float t=max(0,min(min(wall,floorHit),15/d.z));
                float3 p=i.local+d*t;
                float depth=p.z;
                float2 s=float2(atan2(p.y,p.x-.038*depth)*2.5,depth);
                bool floorFace=floorHit<wall && floorHit<=t+.02;
                if(floorFace) s=float2(p.x,depth)*1.5;
                float grain=noise(s*1.7)*.58+noise(s*5.2)*.28+noise(s*14)*.14;
                float fault=abs(sin(s.x*2.1+s.y*.8+3*noise(s*.7)));
                float3 col=lerp(float3(.012,.009,.029),float3(.092,.053,.15),grain);
                col+=float3(.06,.027,.11)*exp(-fault*13)*smoothstep(.32,.75,grain);
                if(floorFace)
                {
                    float track=abs(abs(p.x-.038*depth)-.52);
                    col+=float3(.18,.11,.18)*(1-smoothstep(.016,.046,track));
                    col*=1-.27*(1-smoothstep(.06,.16,abs(frac(depth*.85)-.5)));
                }
                // Old ribs cross the vault. Small cold lights carry the eye towards the bend.
                float ribs=abs(frac((depth-.9)/2.8)-.5);
                col*=lerp(.82,1.,smoothstep(.035,.081,ribs));
                float3 haze=float3(.08,.052,.17);
                col=lerp(col,haze,1-exp(-depth*.076));
                [unroll] for(int k=0;k<6;k++)
                {
                    float z=1.35+k*2.2;
                    float2 at=i.local.xy+d.xy*z/d.z;
                    float2 lamp=float2((k%2==0?-1:1)*1.54+.038*z,-.72+.14*sin(k*2.));
                    float dist=length(at-lamp);
                    if(z<=depth+.1) col+=float3(.24,.29,.63)*exp(-dist*7)+float3(.35,.50,.66)*exp(-dist*31);
                }
                // The successive timber bents project from fixed depths as the camera passes the mouth.
                [unroll] for(int j=3;j>=0;j--)
                {
                    float z=1.9+3.05*j;
                    float2 xy=i.local.xy+d.xy*z/d.z-float2(.038,.007)*z;
                    float x=abs(xy.x);
                    float post=min(abs(x-1.52),abs(xy.y-1.32));
                    float diagonal=abs((x-.94)+(xy.y-1.24))*.707;
                    if(x>.90 && xy.y>.50) post=min(post,diagonal);
                    if(z<depth && x<1.62 && xy.y<1.42)
                    {
                        float opacity=(1-smoothstep(.045,.085,post))*exp(-z*.032);
                        float3 timber=lerp(float3(.023,.014,.025),float3(.125,.073,.083),noise(xy*float2(35,9)+j));
                        col=lerp(col,timber+.016*j,opacity);
                    }
                }
                float2 farRay=i.local.xy+d.xy*15/d.z-float2(.58,.12);
                col+=float3(.15,.09,.28)*exp(-2.1*dot(farRay,farRay))*smoothstep(7,15,depth);
                // Veils of mineral dust catch the cool light at staggered depths.
                [unroll] for (int h=0;h<3;h++)
                {
                    float z=3.1+h*3.8;
                    float2 q=i.local.xy+d.xy*z/d.z;
                    float cloud=noise(q*float2(1.7,3.8)+float2(_Time.y*.07+h*3.,h));
                    float veil=exp(-4.6*abs(q.y-.31*sin(q.x*2.4+_Time.y*.28+h)-.32*h+.76));
                    if (z<depth) col+=float3(.022,.054,.095)*cloud*veil;
                }
                return half4(col,1);
            }
            ENDHLSL
        }
    }
}
