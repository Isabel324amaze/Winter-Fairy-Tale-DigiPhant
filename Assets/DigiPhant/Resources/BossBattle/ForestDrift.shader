Shader "DigiPhant/ForestDrift"
{
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-14" "RenderType"="Transparent"}
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "ForestFogPockets.hlsl"
            float4 _Walker, _Wake;
            float _DriftTime;
            struct A { float3 p:POSITION; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 world:TEXCOORD1; float phase:TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO};
            V Vert(A i)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 centre=TransformObjectToWorld(float3(0,0,0));
                o.phase=dot(centre.xz,float2(.71,.43));
                o.world=TransformObjectToWorld(i.p);
                float t=_DriftTime;
                o.world.xz+=float2(.92,.43)*sin(t*.24+o.phase);
                o.world.y+=.11*sin(t*.32+o.phase+i.uv.x*3.3);
                o.pos=TransformWorldToHClip(o.world);
                o.uv=i.uv;
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float x=i.uv.x, y=i.uv.y;
                float phase=i.phase-_DriftTime*.36;
                float curl=sin(x*6.4+phase)*.125+.063*sin(x*13+phase*1.47);
                float a=(y-.50-curl)*5.4, b=(y-.55+curl)*8;
                float ribbon=exp(-a*a)+.39*exp(-b*b);
                float taper=smoothstep(0,.30,x)*smoothstep(0,.30,1-x)*smoothstep(0,.16,y)*smoothstep(0,.16,1-y);
                float broken=.45+.55*smoothstep(-.85,.9,sin(x*8+phase*.83)+.43*sin(x*17+phase));
                float2 wake=_Wake.xz-_Walker.xz, d=i.world.xz-_Walker.xz;
                float openness=length(d-wake*saturate(dot(d,wake)/max(.001,dot(wake,wake))));
                float distanceToEye=distance(i.world,GetCameraPositionWS());
                float raw=SampleSceneDepth(GetNormalizedScreenSpaceUV(i.pos));
                float separation=LinearEyeDepth(raw,_ZBufferParams)+TransformWorldToView(i.world).z;
                float alpha=.38*ribbon*broken*taper*smoothstep(1.8,4.8,openness)
                    *smoothstep(.5,2.0,distanceToEye)*(1-smoothstep(7,14,distanceToEye))*saturate(separation/.65);
                return half4(.13,.19,.23,alpha * lerp(.21,1.0,ForestFogWeight(i.world.xz)));
            }
            ENDHLSL
        }
    }
}
