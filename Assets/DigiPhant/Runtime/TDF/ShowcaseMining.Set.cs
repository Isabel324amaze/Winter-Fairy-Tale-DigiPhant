using System.Collections.Generic;
using System.Linq;
using RoyalRiderModeling;
using WinterFairyTale;
using UnityEngine;
using UnityEngine.Rendering;

namespace DigiPhant
{
internal sealed partial class BossBattle
{
    sealed partial class ShowcaseMining
    {
        Shader surfaceShader;
        Material slate, shale, schist, oak, iron, brass, purple, purpleLight, jade, pyrite, lampGlass, hemp;
        Mesh cobble, shard;
        Material oreBed;
        readonly Vector4[] contactPatches = new Vector4[21];
        Transform claw, spool;
        readonly Transform[] fingers = new Transform[3];
        readonly WinchOperator[] operators = new WinchOperator[3];
        EndingSequence.ElephantRig elephantRig;
        Transform cable;

        Material Finish(Color color, float grain=0, float polish=0)
        {
            var m=host.Own(new Material(surfaceShader));
            m.SetColor("_BaseColor",color);
            m.SetMatrix("_WorldToMine",stage.worldToLocalMatrix);
            m.SetFloat("_Grain",grain);
            m.SetFloat("_Crystal",polish);
            m.SetVector("_Key",stage.TransformDirection(new Vector3(-.48f,.63f,-.60f)));
            return m;
        }

        readonly List<(Light lamp, int mask)> outsideLights = new();
        (AmbientMode mode, Color sky, Color equator, Color ground, float intensity, Light sun) previousLight;
        RideLightDirector rideLights;
        bool lightingActive, outsideFog;

        void LightChamber()
        {
            previousLight=(RenderSettings.ambientMode,RenderSettings.ambientSkyColor,RenderSettings.ambientEquatorColor,
                RenderSettings.ambientGroundColor,RenderSettings.ambientIntensity,RenderSettings.sun);
            lightingActive=true;
            outsideFog=RenderSettings.fog;
            RenderSettings.fog=false;
            rideLights=Object.FindAnyObjectByType<RideLightDirector>();
            if (rideLights && rideLights.enabled) rideLights.enabled=false; else rideLights=null;
            foreach(var l in Object.FindObjectsByType<Light>())
            {
                if(l.transform.IsChildOf(stage) || (l.cullingMask & (1<<30))==0) continue;
                outsideLights.Add((l,l.cullingMask));l.cullingMask &= ~(1<<30);
            }
            RenderSettings.ambientMode=AmbientMode.Flat;
            RenderSettings.ambientLight=new Color(.27f,.23f,.34f);
            RenderSettings.ambientIntensity=.82f;
            var key=Group("Mine key light",stage,Vector3.up*6).gameObject.AddComponent<Light>();
            key.type=LightType.Directional;key.cullingMask=1<<30;
            key.color=new Color(1f,.86f,.76f);key.intensity=.86f;
            key.transform.rotation=Quaternion.LookRotation(stage.TransformDirection(new Vector3(.45f,-.58f,.77f)));
            RenderSettings.sun=key;
        }

        internal override void Restore()
        {
            if (passage) passage.GetComponent<WispyMinePassage>().CloseSightline();
            RestoreRideView();
            base.Restore();
            if(!lightingActive) return;
            RenderSettings.fog=outsideFog;
            RenderSettings.sun=previousLight.sun;
            RenderSettings.ambientMode=previousLight.mode;RenderSettings.ambientSkyColor=previousLight.sky;
            RenderSettings.ambientEquatorColor=previousLight.equator;RenderSettings.ambientGroundColor=previousLight.ground;
            RenderSettings.ambientIntensity=previousLight.intensity;
            foreach(var entry in outsideLights) if(entry.lamp) entry.lamp.cullingMask=entry.mask;
            if(rideLights) rideLights.enabled=true;
        }

        void BuildMine()
        {
            surfaceShader=Resources.Load<Shader>("BossBattle/GhostMineSurface");
            if (World)
            {
                var entry=WispyMinePassage.At(host.enemy);
                passage=entry.transform;
                entry.OpenSightline(host.enemy.transform);
                stage.position = passage.position + Vector3.down * 95f;
                stage.localScale = Vector3.one;
                flashGlow = host.Own(SceneKit.Glow(new Color(.78f,.50f,1f),1.6f));
            }
            slate=Finish(new Color(.29f,.205f,.33f));
            shale=Finish(new Color(.18f,.155f,.23f));
            schist=Finish(new Color(.40f,.29f,.35f));
            oak=Finish(new Color(.48f,.265f,.15f),1);
            iron=Finish(new Color(.24f,.21f,.24f),0,.22f);
            brass=Finish(new Color(.79f,.48f,.21f),0,.46f);
            hemp=Finish(new Color(.76f,.58f,.38f));
            purple=Finish(new Color(.405f,.15f,.69f),0,1);
            purpleLight=Finish(new Color(.67f,.42f,.89f),0,1);
            jade=Finish(new Color(.30f,.48f,.40f),0,.28f);
            pyrite=Finish(new Color(.64f,.46f,.25f),0,.32f);
            lampGlass=Material(new Color(1f,.63f,.25f),true);
            lampGlass.SetColor("_BaseColor",new Color(1.65f,.91f,.38f));
            cobble=StoneMesh(false);
            shard=StoneMesh(true);
            if (World) SetMineCamera(GalleryEye, GalleryFocus, GalleryFov);
            else View(GalleryEyeLocal, GalleryFocusLocal, GalleryFov);
            PrepareGalleryFinishes();
            BuildCut();
            BuildGallery();
            BatchScenery();
            BuildCrew();
            foreach (var d in deposits) BuildDeposit(d);
            MakeClaw();
            if (World)
            {
                stage.gameObject.SetActive(false);
                WorldStep(0f);
                return;
            }
            host.cam.cullingMask=1<<30;
            host.cam.clearFlags=CameraClearFlags.SolidColor;
            host.cam.backgroundColor=new Color(.036f,.020f,.055f);
            host.cam.farClipPlane=70f;
            LightChamber();
            GradeMine();
        }

        Transform Group(string name, Transform owner, Vector3 p)
        {
            var t=new GameObject(name).transform;
            t.gameObject.layer=30;
            t.SetParent(owner,false);
            t.localPosition=p;
            return t;
        }

        Transform MeshPart(string name, Transform parent, Mesh mesh, Material mat, Vector3 p, Vector3 scale)
        {
            var t=Group(name,parent,p);
            t.localScale=scale;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial=mat;
            r.shadowCastingMode=ShadowCastingMode.Off;
            return t;
        }

        // Closed, flat-shaded stones with asymmetrical rings; long hexagonal points grow on a shared matrix.
        Mesh StoneMesh(bool crystal)
        {
            int sides=crystal?6:8;
            var points=new List<Vector3>();
            var triangles=new List<int>();
            var rings=new Vector3[3,sides];
            float[] widths=crystal?new[]{.66f,.93f,.86f}:new[]{.60f,1f,.76f};
            float[] levels=crystal?new[]{-.43f,-.29f,.33f}:new[]{-.4f,-.08f,.32f};
            var rand=new System.Random(crystal?824:311);
            for(int row=0;row<3;row++) for(int k=0;k<sides;k++)
            {
                float a=2*Mathf.PI*k/sides+(crystal?.12f:row*.14f);
                float r=widths[row]*(.89f+.17f*(float)rand.NextDouble());
                rings[row,k]=new Vector3(r*Mathf.Cos(a),levels[row]+(float)rand.NextDouble()*(crystal?.09f:.13f),r*Mathf.Sin(a));
            }
            void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                if(Vector3.Dot(Vector3.Cross(b-a,c-a),a+b+c)<0) (b,c)=(c,b);
                int n=points.Count;
                points.Add(a);points.Add(b);points.Add(c);
                triangles.Add(n);triangles.Add(n+1);triangles.Add(n+2);
            }
            for(int k=0;k<sides;k++)
            {
                int j=(k+1)%sides;
                Tri(new Vector3(0,-.52f,0),rings[0,k],rings[0,j]);
                for(int row=0;row<2;row++)
                {
                    Tri(rings[row,k],rings[row,j],rings[row+1,j]);
                    Tri(rings[row,k],rings[row+1,j],rings[row+1,k]);
                }
                Tri(rings[2,k],rings[2,j], crystal?new Vector3(.14f,.79f,-.09f):new Vector3(.18f,.51f,.06f));
            }
            var m=host.Own(new Mesh {name=crystal?"Terminated hexagonal crystal":"Broken schist"});
            m.SetVertices(points);m.SetTriangles(triangles,0);m.RecalculateNormals();m.RecalculateBounds();
            return m;
        }

        Transform Box(string name, Vector3 center, Vector3 size, Material m) =>
            Shape(name,PrimitiveType.Cube,stage,center,size,m);

        Transform Beam(string name, Vector3 a, Vector3 b,float width,float depth,Material m)
        {
            var t=Box(name,(a+b)*.5f,new Vector3(width,(b-a).magnitude,depth),m);
            t.localRotation=Quaternion.FromToRotation(Vector3.up,(b-a).normalized);
            return t;
        }

        Transform Rod(string name,Transform owner,Vector3 a,Vector3 b,float radius,Material m)
        {
            var t=Shape(name,PrimitiveType.Cylinder,owner,(a+b)*.5f,
                new Vector3(radius*2,(b-a).magnitude*.5f,radius*2),m);
            t.localRotation=Quaternion.FromToRotation(Vector3.up,(b-a).normalized);
            return t;
        }

        void BuildCut()
        {
            BuildOreFace();
            BuildDistantChamber();
        }

        void UpdateContactShadows()
        {
            for(int i=0;i<deposits.Count;i++)
            {
                var d=deposits[i];
                var center=stage.TransformPoint(OnFace(d.position,-.60f));
                contactPatches[i]=new Vector4(center.x,center.y,center.z,d.spent||cargo==d ? 0f : .86f);
            }
            if (oreBed) oreBed.SetVectorArray("_Pockets",contactPatches);   // WFT: no ore bed mesh in the real hall
        }

        void BuildGallery()
        {
            BuildArcade();
            spool=Group("Winding drum",stage,Pivot+new Vector3(0,.08f,-.025f));
            Rod("Drum",spool,Vector3.left*.27f,Vector3.right*.27f,.21f,hemp);
            BuildSheave();
            foreach(int s in new[]{-1,1})
            {
                Rod("Flange",spool,Vector3.right*(s*.28f),Vector3.right*(s*.34f),.28f,brass);
                Rod("Spindle",spool,Vector3.right*(s*.34f),Vector3.right*(s*.39f),.09f,iron);
                Beam("Winch support",Pivot+new Vector3(s*.37f,.1f,.06f),Pivot+new Vector3(s*.37f,.37f,.49f),.12f,.13f,iron);
            }
        }

        void Lantern(Vector3 p, float size=1, bool lightActors=true)
        {
            var t=Group("Suspended oil lantern",stage,p);
            t.localScale=Vector3.one*size;
            Rod("Chain",t,Vector3.up*.53f,Vector3.up*.12f,.018f,bronze);
            Rod("Finial",t,Vector3.up*.14f,Vector3.up*.043f,.060f,brass);
            Shape("Burnished hood",PrimitiveType.Sphere,t,Vector3.zero,new Vector3(.43f,.16f,.43f),bronze);
            Rod("Hood lip",t,Vector3.down*.085f,Vector3.down*.048f,.225f,brass);
            var lens=Shape("Honey glass",PrimitiveType.Sphere,t,Vector3.down*.270f,new Vector3(.31f,.43f,.31f),lampGlass);
            for(int i=0;i<6;i++)
            {
                var radial=Quaternion.Euler(0,30+60*i,0)*Vector3.forward;
                Rod("Lantern rib",t,radial*.164f-Vector3.up*.08f,radial*.183f-Vector3.up*.34f,.014f,bronze);
                Rod("Foot taper",t,radial*.183f-Vector3.up*.34f,radial*.098f-Vector3.up*.48f,.015f,bronze);
            }
            Rod("Burner",t,Vector3.down*.489f,Vector3.down*.444f,.123f,bronze);
            Shape("Drop finial",PrimitiveType.Sphere,t,Vector3.down*.519f,Vector3.one*.089f,brass);
            if(!lightActors) return;
            var l=lens.gameObject.AddComponent<Light>();l.type=LightType.Point;l.cullingMask=1<<30;
            l.color=new Color(1,.64f,.30f);l.range=4.3f;l.intensity=.94f;
        }

        sealed class WinchOperator
        {
            readonly int role;
            readonly Transform control;
            readonly GiraffeSeatedIdle.Joint chest, head, leftEar, rightEar;
            readonly GiraffeSeatedIdle.Joint[] neck;
            readonly GripArm leftArm, rightArm;
            float effort;

            // Save the stuffed pad's offset from its grip. The forelimb follows the
            // moving control from the shoulder, with its original elbow bend.
            readonly struct GripArm
            {
                readonly Transform shoulder, paw;
                readonly Quaternion rest;
                readonly Vector3 gripPoint;

                internal GripArm(Transform shoulder, Transform paw, Transform control)
                {
                    this.shoulder=shoulder;
                    this.paw=paw;
                    rest=shoulder.localRotation;
                    gripPoint=control.InverseTransformPoint(paw.position);
                }

                internal void Follow(Transform control)
                {
                    shoulder.localRotation=rest;
                    var from=paw.position-shoulder.position;
                    var to=control.TransformPoint(gripPoint)-shoulder.position;
                    shoulder.rotation=Quaternion.FromToRotation(from,to)*shoulder.rotation;
                }
            }

            internal WinchOperator(int role,Transform control,Quaternion frame,System.Func<string,Transform> joint,
                Transform leftShoulder,Transform leftPaw,Transform rightShoulder,Transform rightPaw)
            {
                this.role=role;
                this.control=control;
                bool middle=role==1;
                GiraffeSeatedIdle.Joint Bind(string name) => new(joint(name),frame);
                chest=Bind(middle?"elephant_Spine1_bone":"Body");
                head=Bind(middle?"elephant_Head_bone":"Head");
                leftEar=Bind(middle?"elephant_l_Ear1_bone":"L Ear");
                rightEar=Bind(middle?"elephant_r_Ear1_bone":"R Ear");
                neck=middle?System.Array.Empty<GiraffeSeatedIdle.Joint>():
                    new[]{Bind("Neck Base 2"),Bind("Neck Mid 2"),Bind("Neck Upper 2")};
                leftArm=new GripArm(leftShoulder,leftPaw,control);
                rightArm=new GripArm(rightShoulder,rightPaw,control);
            }

            internal void Pose(float time,float dt,float work,float aim)
            {
                // The brake takes pressure gradually and releases over a slightly longer interval.
                effort=Mathf.Lerp(effort,work,1f-Mathf.Exp(-dt*(work>effort?4.2f:3.1f)));
                float t=time*(1.38f+.13f*role)+role*2.17f;
                float breath=Mathf.Sin(t);
                float glance=Mathf.Sin(.62f*t+.50f*Mathf.Sin(.23f*t));
                float side=role==2?-1f:1f;
                chest.Set(new Vector3(1.8f*breath+1.9f*effort,.9f*glance,.65f*Mathf.Sin(.81f*t)));
                for(int i=0;i<neck.Length;i++)
                {
                    float delayed=t-.13f*i;
                    neck[i].Set(new Vector3(.95f*Mathf.Sin(delayed)+.85f*effort,
                        .9f*Mathf.Sin(.61f*delayed)+.30f*side*effort,.38f*Mathf.Sin(.76f*delayed)));
                }
                head.Set(new Vector3(1.3f*Mathf.Sin(t-.32f)+2.1f*effort,
                    2.5f*glance+side*effort+aim*2f,.72f*Mathf.Sin(.76f*t-.24f)));
                float flick=6f*Mathf.Pow(Mathf.Max(0f,Mathf.Sin(t*.83f)),8f);
                leftEar.Set(new Vector3(1.9f*breath,1.5f*glance,flick));
                rightEar.Set(new Vector3(1.4f*Mathf.Sin(t-.28f),-1.3f*glance,-.68f*flick));
                float turn=role==1?aim*7f:side*effort*12f;
                control.localRotation=Quaternion.AngleAxis(turn,Vector3.forward);
                leftArm.Follow(control);
                rightArm.Follow(control);
            }
        }

        void BuildCrew()
        {
            var prefab=Resources.Load<GameObject>("BossBattle/Mine Operators");
            var crew=Object.Instantiate(prefab,stage,false);
            SceneKit.SetLayer(crew,30);
            foreach(var animator in crew.GetComponentsInChildren<Animator>(true)) animator.enabled=false;
            foreach(var animation in crew.GetComponentsInChildren<Animation>(true)) animation.enabled=false;
            var shader=Resources.Load<Shader>("BossBattle/GalleryCloth");
            var finishes=new Dictionary<Material,Material>();
            foreach(var renderer in crew.GetComponentsInChildren<Renderer>(true))
            {
                renderer.lightProbeUsage=LightProbeUsage.Off;
                renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
                var materials=renderer.sharedMaterials;
                for(int i=0;i<materials.Length;i++)
                {
                    var mat=materials[i];
                    if(!mat||!mat.HasProperty("_BaseColor")||mat.renderQueue>=2450)continue;
                    if(!finishes.TryGetValue(mat,out var finish))
                    {
                        finish=host.Own(new Material(shader));
                        finish.CopyPropertiesFromMaterial(mat);
                        finish.SetVector("_KeyDirection",stage.TransformDirection(new Vector3(-.62f,.65f,-.49f)));
                        finishes.Add(mat,finish);
                    }
                    materials[i]=finish;
                }
                renderer.sharedMaterials=materials;
                if(renderer is SkinnedMeshRenderer skin) skin.updateWhenOffscreen=true;
            }
            PlaceOperator(crew.transform.Find("Circus Giraffe 6"),0,416,257,69);
            PlaceOperator(crew.transform.Find("Circus Elephant"),1,795,260,64);
            PlaceOperator(crew.transform.Find("Circus Giraffe 3"),2,1188,257,66);
            var key=Group("Warm light at the winch",stage,new Vector3(-2,6.84f,-2.7f)).gameObject.AddComponent<Light>();
            key.type=LightType.Point;key.cullingMask=1<<30;key.range=12;key.color=new Color(1,.83f,.70f);key.intensity=1.65f;
        }

        void PlaceOperator(Transform actor,int role,float px,float handY,float hatY)
        {
            bool middle=role==1;
            var skeleton=actor.GetComponentsInChildren<Transform>(true);
            Transform Joint(string name)=>System.Array.Find(skeleton,t=>t.name==name);
            var a=Joint(middle?"elephant_l_Paw_bone":"L Fore hoof");
            var b=Joint(middle?"elephant_r_Paw_bone":"R Fore hoof");
            var baseBone=Joint(middle?"elephant_Tail1_bone":"Body");
            var front=middle?Joint("elephant_Trunk1_bone").position:(a.position+b.position)*.5f;
            Vector3 up=middle?stage.up:(Joint("Neck Base").position-baseBone.position).normalized;
            var natural=Quaternion.LookRotation(Vector3.ProjectOnPlane(front-baseBone.position,up),up);
            var facing=stage.TransformDirection(new Vector3(role==0?.55f:role==1?.31f:-.52f,0,-1));
            actor.rotation=Quaternion.LookRotation(facing,stage.up)*Quaternion.Inverse(natural)*actor.rotation;
            var skull=Joint(middle?"elephant_Head_bone":"Head");
            var crownAxis=skull.InverseTransformDirection(stage.up);
            if(!middle)
            {
                var pitch=Vector3.Cross(stage.up,facing).normalized;
                int segment=0;
                foreach(var section in new[]{"Neck Base","Neck Base 2","Neck Base 3","Neck Mid","Neck Mid 2","Neck Mid 3","Neck Upper","Neck Upper 2","Neck Upper 3"})
                {
                    var joint=Joint(section);
                    float bend=segment==0?24f:segment<4?7.8f:segment<7?3f:-2.5f;
                    if(role==2) bend*=.72f;
                    joint.rotation=Quaternion.AngleAxis(bend,pitch)*joint.rotation;
                    segment++;
                }
                var head=Joint("Head");
                head.rotation=Quaternion.AngleAxis(role==2?-25f:-35f,pitch)*head.rotation;
            }
            float z=middle?.82f:.90f;
            var target=Mark(px,handY,z);
            float headroom=Mark(px,hatY,z).y-target.y;
            // A crest landmark stays on its head bone even where the importer exposes
            // different skin bounds for the crown and top-hat variants.
            float crestHeight=middle?1.00f:role==0?.73f:.85f;
            Vector3 crest=actor.InverseTransformPoint(skull.position+skull.TransformDirection(crownAxis)*crestHeight);
            var centre=(a.position+b.position)*.5f;
            float rise=actor.TransformPoint(crest).y-centre.y;
            actor.localScale*=headroom/Mathf.Max(.01f,rise);
            for(int pass=0;pass<3;pass++)
            {
                actor.position+=stage.TransformPoint(target)-(a.position+b.position)*.5f;
                float actualTop=host.cam.WorldToViewportPoint(actor.TransformPoint(crest)).y;
                float handV=1-handY/941f;
                if(pass<2)actor.localScale*=((1-hatY/941f)-handV)/Mathf.Max(.04f,actualTop-handV);
            }
            // Fit the portrait from the relaxed pose, then pose each arm to clear the raised counter.
            var leftShoulder=Joint(middle?"elephant_l_Humerus_bone":"L Shoulder");
            var rightShoulder=Joint(middle?"elephant_r_Humerus_bone":"R Shoulder");
            float gripHeight=Mark(px,GalleryRailTop-29f,z).y;
            void LiftPaw(Transform shoulder,Transform paw)
            {
                var arm=paw.position-shoulder.position;
                var flat=Vector3.ProjectOnPlane(arm,stage.up);
                if(flat.sqrMagnitude<.00001f) flat=facing;
                float shoulderHeight=stage.InverseTransformPoint(shoulder.position).y;
                float rise=Mathf.Clamp(gripHeight-shoulderHeight,-.8f*arm.magnitude,.75f*arm.magnitude);
                float extension=Mathf.Sqrt(arm.sqrMagnitude-rise*rise);
                var lifted=stage.up*rise+flat.normalized*extension;
                shoulder.rotation=Quaternion.FromToRotation(arm,lifted)*shoulder.rotation;
            }
            LiftPaw(leftShoulder,a);
            LiftPaw(rightShoulder,b);
            // Support the seated pose from below, leaving a clear gap between the counter and costume.
            var bottom=stage.TransformPoint(target).y-(middle?.70f:.45f)*Mathf.Abs(actor.lossyScale.x);
            float seatY=stage.InverseTransformPoint(new Vector3(actor.position.x,bottom,actor.position.z)).y;
            var hip=stage.InverseTransformPoint(baseBone.position);
            Shape("Upholstered operator stool",PrimitiveType.Cylinder,stage,new Vector3(hip.x,seatY-.055f,hip.z),
                new Vector3(middle?1.29f:.94f,.055f,middle?1.17f:.82f)*Mathf.Abs(actor.localScale.x),walnut);
            if(seatY>2.73f) Rod("Stool pedestal",stage,new Vector3(hip.x,2.61f,hip.z),new Vector3(hip.x,seatY-.09f,hip.z),.15f,oak);
            // The hoof joint is inside the stuffing. Place the grip just under its pad.
            var left=stage.InverseTransformPoint(a.position)+new Vector3(0,-.082f,-.073f);
            var right=stage.InverseTransformPoint(b.position)+new Vector3(0,-.082f,-.073f);
            if(left.x>right.x)(left,right)=(right,left);
            var pivot=(left+right)*.5f+new Vector3(0,-.27f,.028f);
            var lever=Group(middle?"Elephant steering yoke":"Giraffe brake",stage,pivot);
            Vector3 l=left-pivot,r=right-pivot;
            if(middle)
            {
                elephantRig=new EndingSequence.ElephantRig(actor);
                Vector3 former=l;
                for(int k=1;k<=12;k++)
                {
                    float u=k/12f;
                    var at=Vector3.Lerp(l,r,u)+new Vector3(0,-.24f,-.08f)*Mathf.Sin(Mathf.PI*u);
                    Rod("Curved yoke",lever,former,at,.047f,brass);
                    former=at;
                }
            }
            else
            {
                float radius=Mathf.Max(.18f,Mathf.Abs(r.x-l.x)*.46f);
                var hub=new Vector3(0,-.02f,.02f);
                Arch(lever,hub,radius,radius,.061f,.087f,bronze);
                var low=Arch(lever,hub,radius,radius,.061f,.087f,bronze);
                low.localRotation=Quaternion.Euler(0,0,180);
                for(int j=0;j<6;j++)
                    Rod("Bronze spoke",lever,hub,hub+Quaternion.Euler(0,0,j*60)*Vector3.up*radius,.024f,brass);
                Rod("Cross handle",lever,l,r,.041f,bronze);
            }
            Rod("Padded grip",lever,l-Vector3.right*.085f,l+Vector3.right*.085f,.076f,hemp);
            Rod("Padded grip",lever,r-Vector3.right*.085f,r+Vector3.right*.085f,.076f,hemp);
            operators[role]=new WinchOperator(role,lever,Quaternion.LookRotation(facing,stage.up),Joint,
                leftShoulder,a,rightShoulder,b);
            float shelf=Mark(836,GalleryRailTop,.12f).y;
            Beam("Control standard",new Vector3(pivot.x,shelf-.20f,.34f),pivot,.13f,.18f,cutOak);
            Rod("Axle cap",lever,Vector3.back*.098f,Vector3.forward*.055f,.095f,brass);
        }

        void BuildDeposit(Deposit d)
        {
            d.model=Group(d.kind.ToString(),stage,OnFace(d.position));
            var m=d.model;
            m.localRotation=Quaternion.LookRotation(-DownFace,FaceNormal);
            if(d.kind==Ore.Amethyst)
            {
                m.localPosition=OnFace(d.position,RockHeight(d.position)+.125f);
                float hand=Mathf.Sin(d.position.x*3.1f);
                float lean=13f*hand;
                void Point(float x,float forward,float radius,float height,float pitch,float roll,Material finish)
                {
                    var p=MeshPart("Amethyst prism",m,shard,finish,new Vector3(x,.073f,forward),
                        new Vector3(radius,height,radius*.95f));
                    p.localRotation=Quaternion.Euler(pitch+3*hand,roll*.52f+lean,roll-6*hand);
                }
                Point(-.046f,.01f,.181f,1.10f,37+lean,8+lean,purple);
                Point(-.23f,.063f,.126f,.70f,42,34+lean,purpleLight);
                Point(.17f,-.045f,.144f,.78f,34+lean,-24+lean,purple);
                Point(.08f,.16f,.091f,.48f,67,-12,purpleLight);
                Point(-.33f,-.026f,.076f,.39f,23,42,purple);
            }
            else
            {
                Material mat=d.kind==Ore.Jade?jade:d.kind==Ore.Pyrite?pyrite:schist;
                if(d.kind==Ore.Jade || d.kind==Ore.Pyrite)
                {
                    var pocket=MeshPart("Quartz pocket",m,cobble,schist,new Vector3(0,-.18f,0),new Vector3(.36f,.40f,.30f));
                    pocket.localRotation=Quaternion.Euler(5,20,6);
                    for(int i=0;i<3;i++)
                    {
                        float dx=(i-1)*.17f;
                        var gem=MeshPart("Ore crystal",m,shard,mat,new Vector3(dx,-.015f,.035f*i),new Vector3(.15f,i==1?.48f:.30f,.16f));
                        gem.localRotation=Quaternion.Euler(45f,20*i,dx*-95f);
                    }
                }
                else
                {
                    var lump=MeshPart("Ore nodule",m,cobble,mat,new Vector3(0,-.12f,0),new Vector3(.40f,.52f,.30f));
                    lump.localRotation=Quaternion.Euler(13,d.position.x*31,8);
                }
            }
        }

        void MakeClaw()
        {
            claw=Group("Three-tine brass grab",stage,Pivot);
            Rod("Shank",claw,Vector3.up*.23f,Vector3.up*.46f,.092f,iron);
            Rod("Crown",claw,Vector3.up*.19f,Vector3.up*.28f,.18f,brass);
            cable=Rod("Haul cable",stage,Pivot,Pivot+Vector3.down*.1f,.029f,hemp);
            var fingerMesh=TineMesh();
            for(int i=0;i<3;i++)
            {
                var axle=Group("Swivel",claw,Vector3.up*.21f);
                axle.localRotation=Quaternion.Euler(0,24+120*i,0);
                var knuckle=Group("Jaw hinge",axle,Vector3.right*.135f);
                fingers[i]=knuckle;
                Rod("Hinge pin",knuckle,-Vector3.forward*.07f,Vector3.forward*.07f,.063f,iron);
                MeshPart("Forged jaw",knuckle,fingerMesh,brass,Vector3.zero,Vector3.one);
            }
        }

        Mesh TineMesh()
        {
            Vector2[] centers={new(0,0),new(.12f,-.045f),new(.215f,-.17f),new(.225f,-.29f),new(.19f,-.39f),new(.11f,-.46f)};
            float[] widths={.061f,.067f,.057f,.048f,.031f,.004f};
            var v=new List<Vector3>();var t=new List<int>();
            for(int i=0;i<centers.Length;i++)
            {
                Vector2 tangent=(centers[Mathf.Min(i+1,centers.Length-1)]-centers[Mathf.Max(i-1,0)]).normalized;
                var normal=new Vector2(-tangent.y,tangent.x)*widths[i];
                for(int j=0;j<4;j++)
                {
                    var p=centers[i]+(j==0||j==3?normal:-normal);
                    v.Add(new Vector3(p.x,p.y,(j<2?-1:1)*widths[i]*.72f));
                }
                if(i==0) continue;
                for(int k=0;k<4;k++)
                {
                    int a=(i-1)*4+k,b=(i-1)*4+(k+1)%4;
                    t.AddRange(new[]{a,b+4,b,a,a+4,b+4});
                }
            }
            t.AddRange(new[]{0,2,1,0,3,2,20,21,22,20,22,23});
            var m=host.Own(new Mesh{name="Curved tapered grab tine"});
            m.SetVertices(v);m.SetTriangles(t,0);m.RecalculateNormals();m.RecalculateBounds();return m;
        }

        void PoseMine(float dt)
        {
            var point=OnFace(Tip);
            var dir=(point-Pivot).normalized;
            claw.SetLocalPositionAndRotation(point,Quaternion.LookRotation(-FaceNormal,-dir));
            float targetClose=phase==Phase.Return?(cargo==null?1f:.70f):0f;
            closing=Mathf.MoveTowards(closing,targetClose,dt*6);
            foreach(var f in fingers) f.localRotation=Quaternion.Euler(0,0,-closing*48f);
            var end=point-dir*.45f;
            if(length<HomeLength+.05f) end=Pivot+dir*.014f;
            cable.localPosition=(Pivot+end)*.5f;
            cable.localRotation=Quaternion.FromToRotation(Vector3.up,dir);
            cable.localScale=new Vector3(.053f,Vector3.Distance(Pivot,end)*.5f,.053f);
            spool.localRotation=Quaternion.Euler(length/.21f*Mathf.Rad2Deg,0,0);
            sheave.localRotation=Quaternion.Euler(0,0,length/.26f*Mathf.Rad2Deg);
            if(cargo!=null)
            {
                pickupOffset=Vector3.MoveTowards(pickupOffset,FaceNormal*.045f,dt*.95f);
                cargo.model.localPosition=point+pickupOffset;
            }
            elephantRig.Apply(age,0,0,0,0,Mathf.Min(dt,.04f));
            operators[0].Pose(age,dt,closing,0f);
            operators[1].Pose(age,dt,Mathf.Abs(angle)/AngleLimit,angle/AngleLimit);
            operators[2].Pose(age,dt,phase==Phase.Lower?1f:0f,0f);
        }
    }
}
}
