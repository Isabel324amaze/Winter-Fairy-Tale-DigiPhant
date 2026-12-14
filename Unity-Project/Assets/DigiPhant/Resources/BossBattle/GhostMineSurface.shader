Shader "DigiPhant/Ghost Mine Surfaces"
{
    Properties
    {
        _Gallery("Stone and inlay samples", 2D) = "gray" {}
        _Inlay("Carved fascia",Float)=0
        _BaseColor("Rock or timber", Color) = (.32,.23,.35,1)
        _Grain("Timber grain", Float) = 0
        _Bed("Ore face contacts", Float) = 0
        _Vault("Hewn drift wall", Float) = 0
        _Crystal("Polished crystal", Float) = 0
        _Key("Key light direction", Vector) = (-.4,.75,-.55,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Gallery); SAMPLER(sampler_Gallery);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor, _Key;
            float _Grain, _Crystal, _Bed, _Inlay, _Vault;
            float4x4 _WorldToMine;
            float4 _Pockets[21];
            CBUFFER_END
            float4 _DigiPhantDriftLights[9];
            struct Attributes {float4 p:POSITION; float3 n:NORMAL; float2 uv:TEXCOORD0;};
            struct Varyings {float4 p:SV_POSITION; float3 world:TEXCOORD0; float3 n:TEXCOORD1; float3 local:TEXCOORD2; float2 uv:TEXCOORD3; float3 shape:TEXCOORD4; float lamplight:TEXCOORD5;};
            Varyings vert(Attributes v)
            {
                Varyings o; o.world=TransformObjectToWorld(v.p.xyz); o.p=TransformWorldToHClip(o.world);
                o.n=TransformObjectToWorldNormal(v.n); o.local=mul(_WorldToMine,float4(o.world,1)).xyz; o.uv=v.uv; o.shape=v.p.xyz;
                o.lamplight=0.;
                [unroll] for(int j=0;j<9;j++)
                {
                    float3 offset=o.local-_DigiPhantDriftLights[j].xyz;
                    o.lamplight+=saturate(_DigiPhantDriftLights[j].w)/(1.+.70*dot(offset,offset));
                }
                return o;
            }
            float hash(float3 p) { p=frac(p*.1031); p+=dot(p,p.yzx+33.33); return frac((p.x+p.y)*p.z); }
            float grainNoise(float3 p)
            {
                float3 i=floor(p),f=frac(p); f=f*f*(3.-2.*f);
                return lerp(lerp(lerp(hash(i),hash(i+float3(1,0,0)),f.x),lerp(hash(i+float3(0,1,0)),hash(i+float3(1,1,0)),f.x),f.y),
                            lerp(lerp(hash(i+float3(0,0,1)),hash(i+float3(1,0,1)),f.x),lerp(hash(i+float3(0,1,1)),hash(i+1.),f.x),f.y),f.z);
            }
            half4 frag(Varyings i):SV_Target
            {
                float3 n=normalize(i.n), l=normalize(_Key.xyz), v=GetWorldSpaceNormalizeViewDir(i.world);
                float3 p=i.world*.92;
                float broad=grainNoise(p*1.3), fine=grainNoise(p*22.);
                float strata=sin(5.*p.y + 3.*broad + sin(.9*p.x + p.z));
                float fold=grainNoise(p*3.8+2.3*broad);
                float stone=.50+.40*broad+.20*fine+.33*fold+.15*strata+.36*pow(saturate(strata),18.);
                if(_Bed>.5)
                {
                    float occlusion=0;
                    [unroll] for(int j=0;j<21;j++)
                    {
                        float distanceToStone=length(i.world-_Pockets[j].xyz);
                        occlusion=max(occlusion, saturate(1.-distanceToStone/max(.001,_Pockets[j].w)));
                    }
                    stone*=1.-.76*smoothstep(0.,.91,occlusion);
                }
                float3 chamber=i.local;
                float rings=sin(16.*chamber.y + 19.*chamber.z + grainNoise(chamber*float3(.7,2.,3.))*9.);
                float wood=.81+.20*grainNoise(chamber*float3(2.0,27,13))+.09*rings;
                float diffuse=saturate(dot(n,l)*.58+.45);
                float3 illumination=lerp(float3(.37,.40,.59),float3(1.36,1.15,.98),diffuse);
                // Amber pools and cooler light inside the recessed drift. Both track the 3D surfaces.
                float distant=smoothstep(3.,38.,chamber.z);
                illumination*=lerp(1.,.53,smoothstep(1.,6.,chamber.z));
                illumination+=float3(1.35,.58,.20)*saturate(i.lamplight);
                float3 surface=_BaseColor.rgb*illumination*lerp(stone,wood,_Grain);
                if(_Vault>.5)
                {
                    float2 cut=float2(chamber.x*.071+chamber.z*.095, chamber.y*.155+chamber.z*.022);
                    float2 uv=1.-abs(frac(cut*.5)*2.-1.);
                    float3 layer=SAMPLE_TEXTURE2D(_Gallery,sampler_Gallery,float2(.16,.10)+uv*float2(.51,.29)).rgb;
                    float sediment=sin(chamber.y*5.+1.4*fold+.42*chamber.z);
                    float patina=.64+.53*grainNoise(chamber*float3(1.8,4.7,1.9))+.12*sediment;
                    float lamplight=saturate(i.lamplight);
                    surface=(.64*surface+layer*illumination*float3(.38,.31,.43))*patina;
                    surface*=lerp(float3(.39,.40,.51),float3(1.32,.94,.68),sqrt(lamplight));
                }
                if(_Grain>.5 && _Inlay<.5)
                {
                    float2 tile=chamber.xy*float2(.30,.29)+chamber.z*float2(.20,.08);
                    float2 mirrorUV=1.-abs(frac(tile*.5)*2.-1.);
                    float3 timber=SAMPLE_TEXTURE2D(_Gallery,sampler_Gallery,float2(.134,.635)+mirrorUV*float2(.18,.04)).rgb;
                    float detail=clamp(dot(timber,float3(.28,.56,.16))*5.1,.48,1.48);
                    surface*=float3(.51,.35,.38)*(.59+.65*detail);
                }
                if(_Bed>.5 || _Inlay>.5)
                {
                    float3 art=SAMPLE_TEXTURE2D(_Gallery,sampler_Gallery,i.uv).rgb;
                    float3 bedShade=lerp(float3(.40,.34,.58),float3(1.15,1.0,1.20),diffuse);
                    if(_Bed>.5)
                    {
                        // Slivers of mica embedded flush with the bedding. Lifted clusters are the grabbable ore.
                        float seam=sin(chamber.y*7.2+chamber.x*.53+fold*3.7);
                        float mica=smoothstep(.88,.99,seam)*smoothstep(.61,.77,fine)*smoothstep(.32,.70,broad);
                        surface=((art*float3(.86,.81,.94)+_BaseColor.rgb*.025)*stone
                                 +mica*float3(.092,.060,.105))*bedShade;
                    }
                    else surface=art*(.68+.52*diffuse)*float3(1.17,1.03,.87);
                }
                surface=lerp(surface,surface*.44+float3(.004,.005,.014),distant);
                float facing=saturate(dot(n,v));
                float fres=pow(1.-facing,3.);
                float3 refl=reflect(-v,n);
                float blade=smoothstep(.53,.93,dot(refl,normalize(l+float3(.24,.19,.16))));
                float halfLight=saturate(dot(n,normalize(l+v)));
                float3 gem=_BaseColor.rgb*(.28+1.27*diffuse+.57*blade)
                          +float3(.80,.63,.96)*pow(halfLight,40.)*.43
                          +(.30*_BaseColor.rgb+float3(.048,.027,.063))*fres;
                if(_Crystal>.95)
                {
                    float height=saturate((i.shape.y+.35)*.91);
                    float veil=grainNoise(i.shape*4.+refl*.65);
                    float core=saturate(.22+height*.66+.17*veil);
                    float faceGlint=pow(saturate(dot(refl,normalize(float3(-.32,.83,.46)))),17.);
                    gem=gem*lerp(float3(.37,.28,.52),float3(1.02,.90,1.15),core)+float3(.19,.13,.25)*faceGlint;
                    gem+=float3(.28,.15,.33)*smoothstep(.59,.99,height)*(.22+.78*diffuse);
                }
                return half4(lerp(surface,gem,_Crystal),1);
            }
            ENDHLSL
        }
    }
}
