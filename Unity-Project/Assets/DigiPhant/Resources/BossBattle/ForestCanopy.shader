Shader "DigiPhant/ForestCanopy"
{
    Properties
    {
        _BaseColor ("Foliage", Color) = (1,1,1,1)
        _Needles ("Spruce spray", 2D) = "white" {}
        _Cutout ("Needle cutoff", Range(0,1)) = 0
        _SnowCover ("Snow on upper needles", Range(0,1)) = 0
        _Walker ("Elephant", Vector) = (0,0,0,0)
        _Beacon ("Campfire", Vector) = (0,0,0,0)
        [HideInInspector] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest"}
        Cull [_Cull]
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Assets/WinterFairyTale/Shaders/WFT_ForestSkylight.hlsl"
        TEXTURE2D(_Needles);
        SAMPLER(sampler_Needles);
        CBUFFER_START(UnityPerMaterial)
        half4 _BaseColor;
        half _Cutout, _SnowCover;
        float4 _Walker, _Beacon, _SearcherA, _SearcherB;
        CBUFFER_END
        struct A {float4 positionOS:POSITION; float3 normalOS:NORMAL; half4 tint:COLOR; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID};
        struct V {float4 positionCS:SV_POSITION; float3 ws:TEXCOORD0; half3 normal:TEXCOORD1; float2 trunkXZ:TEXCOORD2; half tint:TEXCOORD3; float2 uv:TEXCOORD4; half fog:TEXCOORD5; UNITY_VERTEX_OUTPUT_STEREO};
        float3 SnowProfile(A i)
        {
            float3 position = i.positionOS.xyz;
            float branch = smoothstep(-.12, .70, i.normalOS.y);
            float ridge = 1 - smoothstep(.18, .50, abs(i.uv.y - .50));
            position.y += .095 * _SnowCover * branch * ridge * sin(saturate(i.uv.x) * PI);
            return position;
        }
        V Vert(A i)
        {
            V o;
            UNITY_SETUP_INSTANCE_ID(i);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            o.ws=TransformObjectToWorld(SnowProfile(i));
            o.positionCS=TransformWorldToHClip(o.ws);
            o.fog=ComputeFogFactor(o.positionCS.z);
            o.normal=TransformObjectToWorldNormal(i.normalOS);
            o.tint=i.tint.r;
            o.uv=i.uv;
            o.trunkXZ=TransformObjectToWorld(float3(0,0,0)).xz;
            return o;
        }
        half3 SurfaceColour(float2 uv)
        {
            half4 spray=SAMPLE_TEXTURE2D(_Needles,sampler_Needles,uv);
            // Thicken the packed snow around the existing needle silhouette.
            half packed=smoothstep(.04,.20,uv.x)*(1-smoothstep(.37,.49,abs(uv.y-.5)));
            half spread=SAMPLE_TEXTURE2D(_Needles,sampler_Needles,float2(uv.x,lerp(uv.y,.5,.19))).a;
            clip(max(spray.a, spread * packed * _SnowCover)-_Cutout);
            return spray.rgb*_BaseColor.rgb;
        }
        ENDHLSL
        Pass
        {
            Tags {"LightMode"="UniversalForward"}
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            half4 Frag(V i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 n=normalize(i.normal);
                Light moon=GetMainLight(TransformWorldToShadowCoord(i.ws));
                half light=.27+.72*saturate((dot(n,moon.direction)+.18)/1.18);
                half2 shelter=WFTForestShelter(i.ws);
                half3 shade=half3(.18,.205,.235)*WFTForestAmbient(shelter.x)
                    +moon.color*light*lerp(.65,.16,shelter.x)* (1-moon.shadowAttenuation)
                    +moon.color*light*moon.shadowAttenuation;
                shade*=exp2(-1.33*shelter.y);
                float3 fire=_Beacon.xyz-i.ws;
                shade+=half3(1.0,.37,.10)*saturate(.28+.72*dot(n,normalize(fire+1e-5)))*exp(-dot(fire,fire)*.15);
                half3 needles=SurfaceColour(i.uv);
                if (i.uv.y > 1.5 && _Cutout < .001)
                {
                    float2 bark = (i.ws.xz-i.trunkXZ)*26.0;
                    float fibre = sin(bark.x + .63*bark.y + 1.5*sin(i.ws.y*.92+bark.y*.37));
                    float split = smoothstep(.55,.98,fibre*sin(bark.y*.74-bark.x*.40+.32*i.ws.y));
                    float plate = .5+.5*sin(bark.x*.39-bark.y*.23+i.ws.y*2.9+fibre);
                    needles = lerp(half3(.23,.155,.115),half3(.39,.30,.23),plate)*(1-.46*split);
                }
                half top=lerp(.27,1,smoothstep(-.14,.68,n.y));
                half ridge=1-smoothstep(.24,.49,abs(i.uv.y-.5));
                half snow=_SnowCover*top*lerp(.58,1,ridge)*smoothstep(.015,.16,i.uv.x);
                snow = max(snow, WFTShoreSnow(i.ws,n.y) * lerp(.47,.97,saturate(_Cutout*4)));
                half3 colour=lerp(needles,half3(.89,.94,1.0),snow)*shade*i.tint;
                return half4(MixFog(colour,i.fog),1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags {"LightMode"="DepthOnly"}
            ColorMask 0
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Depth
            #pragma multi_compile_instancing
            half4 Depth(V i):SV_Target { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); SurfaceColour(i.uv); return 0; }
            ENDHLSL
        }
        Pass
        {
            Tags {"LightMode"="ShadowCaster"}
            ColorMask 0
            ZWrite On
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            float3 _LightDirection, _LightPosition;
            struct ShadowV { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; };
            ShadowV ShadowVert(A i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                ShadowV o;
                float3 p=TransformObjectToWorld(SnowProfile(i));
                float3 n=TransformObjectToWorldNormal(i.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 dir=normalize(_LightPosition-p);
                #else
                float3 dir=_LightDirection;
                #endif
                o.positionCS=ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p,n,dir)));
                o.uv=i.uv;
                return o;
            }
            half4 ShadowFrag(ShadowV i):SV_Target { SurfaceColour(i.uv); return 0; }
            ENDHLSL
        }
    }
}
