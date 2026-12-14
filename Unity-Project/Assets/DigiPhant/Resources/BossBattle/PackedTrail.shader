Shader "DigiPhant/PackedTrail"
{
    Properties
    {
        _Beacon ("Guide light", Vector) = (0,-10000,0,0)
        _Feet ("Elephant position", Vector) = (10000,0,10000,0)
        _HoovesA ("First giraffe position", Vector) = (10000,0,10000,0)
        _HoovesB ("Second giraffe position", Vector) = (10000,0,10000,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-30" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite On
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Beacon, _Feet, _HoovesA, _HoovesB;
            CBUFFER_END
            struct A { float3 normal:NORMAL; float4 pos:POSITION; half4 tint:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos:SV_POSITION; half4 tint:COLOR; half fog:TEXCOORD0; float3 world:TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            V Vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = TransformObjectToHClip(i.pos.xyz);
                o.world = TransformObjectToWorld(i.pos.xyz);
                float3 n = TransformObjectToWorldNormal(i.normal);
                o.tint = i.tint;
                o.tint.rgb *= .70 + .30 * saturate(dot(n, normalize(float3(-.65,.72,.20)))); o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float grain = frac(sin(dot(floor(i.world.xz*27),float2(37.17,19.83)))*4837.12);
                float nearWeight = 1-smoothstep(3,10,distance(i.world,GetCameraPositionWS()));
                clip(i.tint.a-.015);
                float3 toLight = _Beacon.xyz-i.world;
                float2 foot = (i.world.xz-_Feet.xz)*float2(1.5,1.65);
                float2 a = (i.world.xz-_HoovesA.xz)*1.9, b = (i.world.xz-_HoovesB.xz)*1.9;
                float contact = min(dot(foot,foot),min(dot(a,a),dot(b,b)));
                half shade = GetMainLight(TransformWorldToShadowCoord(i.world)).shadowAttenuation;
                half3 lit = i.tint.rgb*(.72+.28*shade)*(1-.31*(1-smoothstep(.02,.94,contact))) + half3(.32,.15,.039)*exp(-dot(toLight,toLight)*.26);
                return half4(MixFog(lit*(1+(grain-.5)*.045*nearWeight), i.fog), i.tint.a);
            }
            ENDHLSL
        }
    }
}
