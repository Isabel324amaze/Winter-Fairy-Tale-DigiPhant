Shader "DigiPhant/ForestMist"
{
    Properties
    {
        _Walker("Walker's clearing", Vector) = (0,0,0,0)
        _Wake("Trailing clearing", Vector) = (0,0,0,0)
        _Beacon("Light scattering", Vector) = (0,0,0,0)
        // WFT: the mist's colours (defaults = the stage's moonlit navy; the in-world maze sets the scene's lilac)
        _MistDeep("Mist deep (linear)", Vector) = (.012,.023,.045,1)
        _MistLit("Mist lit (linear)", Vector) = (.073,.118,.160,1)
        _MistSilverLow("Mist silver low (linear)", Vector) = (.071,.108,.148,1)
        _MistSilverHigh("Mist silver high (linear)", Vector) = (.184,.245,.305,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            ZTest Always
            ZWrite Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "ForestFogPockets.hlsl"
            float4 _Walker, _Wake, _Beacon;
            float4 _MistDeep, _MistLit, _MistSilverLow, _MistSilverHigh;   // WFT
            float _DriftTime;
            struct Attributes { float3 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = float4(input.positionOS.xy * 2.0, UNITY_NEAR_CLIP_VALUE, 1);
                return output;
            }

            float Hash21(float2 p)
            {
                float3 q = frac(float3(p.xyx) * .1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }
            float Field(float2 p)
            {
                float2 cell = floor(p), f = frac(p);
                f = f*f*(3.0-2.0*f);
                return lerp(lerp(Hash21(cell), Hash21(cell+float2(1,0)),f.x),
                            lerp(Hash21(cell+float2(0,1)), Hash21(cell+1),f.x), f.y);
            }
            float Lobe(float3 p, float3 centre, float3 inverseSize)
            {
                float3 local=(p-centre)*inverseSize;
                return 1.0-smoothstep(.16,1.0,dot(local,local));
            }

            // Detached volumes with overlapping, scalloped edges. The two groves
            // have different phases, but each volume advects slowly through world space.
            float FogClumps(float3 p, float4 grove, float height, float clock)
            {
                float2 q=(p.xz-grove.xy)*sqrt(grove.z);
                float phase=dot(grove.xy,float2(.38,.57));
                q-=float2(.21*sin(clock*.21+phase),.14*sin(clock*.16+phase*.73));
                // Shear the layers at different heights as they drift. Break holes
                // through each bank so the trunks remain visible through its thinner edges.
                float2 windSpace = p.xz - float2(.19,.082)*clock;
                float billow = Field(windSpace*.46 + float2(height*.62,-height*.53))-.5;
                float ruffle = Field(windSpace*1.18 + float2(height*1.35+billow*.8,-height*.76))-.5;
                float lace = Field(windSpace*2.25 + float2(height*2.3+ruffle, height*1.44))-.5;
                float3 v=float3(q.x+ruffle*.15, height-1.02*billow-.52*ruffle-.13*lace, q.y+billow*.25);
                float low=Lobe(v,float3(-.44,.85,-.22),float3(2.55,1.72,3.40));
                low=max(low,.90*Lobe(v,float3(-.24,1.03,-.23),float3(3.15,1.75,4.80)));
                float middle=Lobe(v,float3(.22,1.26,.05),float3(3.25,1.37,2.95));
                middle=max(middle,.85*Lobe(v,float3(.40,1.10,.14),float3(3.70,1.90,4.30)));
                float far=Lobe(v,float3(-.14,.68,.56),float3(2.31,1.80,4.45));
                float coverage = saturate(max(max(low,middle),far)*.76 + billow*.35 + ruffle*.22);
                float vapour = smoothstep(.15,.80,.48+billow*.94+ruffle*.71+lace*.34);
                return coverage*(.12+.88*vapour);
            }
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                if (distance(GetCameraPositionWS(),TransformObjectToWorld(float3(0,0,0)))>1.1) discard;
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float raw = SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                    raw = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, raw);
                #endif
                float3 eye = GetCameraPositionWS();
                float3 hit = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
                float3 ray = hit - eye;
                float rayLength = max(length(ray), .001);
                // Short rays across the walking surface need fewer samples than distant banks.
                float reach = min(rayLength, 31.0);
                int steps = clamp((int)ceil(reach * .7), 4, 22);
                float stride = reach / steps;
                float3 rayStep = ray * (stride / rayLength);
                float3 p = eye + rayStep * .5;
                float2 wake = _Wake.xz - _Walker.xz;
                float invWake = rcp(max(dot(wake,wake), .001));
                float t = _DriftTime;
                float transmittance = 1.0;
                float3 scattered = 0;
                [loop] for (int i = 0; i < steps; ++i, p += rayStep)
                {
                    float2 d = p.xz - _Walker.xz;
                    float segment = saturate(dot(d, wake) * invWake);
                    float clearance = length(d - segment * wake);
                    // The wind carries overlapping banks between stationary trunks. Only the elephant
                    // pushes a pocket into them. Campfire scattering does not clear the distant fog.
                    float height = p.y-_Walker.y;
                    float2 wind = float2(.29,.11)*t;
                    float2 q = (p.xz-wind)*float2(.21,.32);
                    float slow = Field(q*.59+float2(8,15));
                    float curls = Field(q*1.75+float2(height*.38+slow*1.6,-t*.027));
                    float sheet = .85 + 1.04*sin(p.z*.37 + slow*4.9 + t*.15);
                    float veil = exp(-abs(height-sheet)*1.72);
                    float cloud = smoothstep(.24,.77,slow*.54+curls*.46);
                    float pocket = ForestFogWeight(p.xz);
                    float reveal = smoothstep(lerp(3.4,1.6,pocket),lerp(6.3,4.8,pocket),
                                              clearance+(curls-.5)*.64+segment*.48);
                    // The rear lens sees through the same opening as the walker.
                    // Banks beside that sightline keep moving while the party stands still.
                    float2 sight = eye.xz-_Walker.xz;
                    float sightDistance = length(d-sight*saturate(dot(d,sight)/max(.001,dot(sight,sight))));
                    reveal *= smoothstep(.5,1.65,sightDistance);
                    float baseDensity = .002+reveal*lerp(.20,.58,pocket)*(.082+.22*cloud+(.10+.67*cloud)*veil);
                    float clumpDensity=0;
                    if (pocket>.001)
                    {
                        float4 grove=ForestPocket(p.xz,_FogPocketA)>ForestPocket(p.xz,_FogPocketB) ? _FogPocketA : _FogPocketB;
                        float nearby=smoothstep(1.45,3.0,clearance+segment*.65);
                        clumpDensity=1.18*FogClumps(p,grove,height,t)*pocket*nearby*smoothstep(.40,1.05,distance(p,eye));
                    }
                    float density = baseDensity+clumpDensity;
                    float absorbed = 1.0-exp(-density*stride);
                    float3 c = lerp(_MistDeep.rgb,_MistLit.rgb,
                                    saturate(.10+cloud*.61+veil*.31));
                    float3 silver = lerp(_MistSilverLow.rgb,_MistSilverHigh.rgb,saturate(.12+height*.31+curls*.4));
                    c = lerp(c,silver,clumpDensity/max(.001,density));
                    float3 toFire = p-_Beacon.xyz;
                    c += float3(.56,.205,.032)*exp(-dot(toFire,toFire)*.32);
                    scattered += transmittance * absorbed * c;
                    transmittance *= 1.0-absorbed;
                    if (transmittance < .015) break;
                }
                return half4(scattered, 1.0-transmittance);
            }
            ENDHLSL
        }
    }
}
