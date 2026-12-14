using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DigiPhant
{
internal sealed partial class BossBattle
{
    sealed partial class ShowcasePuzzle
    {
        const float EntranceEnd=IntroTime, FloorY=-.053f, GuardianHeight=1.82f;
        const float DoorZ=4.65f, DoorHalf=1.70f, DoorHeight=3.30f;
        static readonly Vector3 CakePlace=new(0,.46f,11.45f);
        static readonly Vector3 Lens=new(0,6.30f,-6.35f), Aim=new(0,.53f,.60f);
        static readonly float[] PatrolStops={-2.70f,1.48f,-1.13f,2.68f,-2.18f,1.72f};
        readonly Transform[] hinges=new Transform[2];
        readonly Transform contact,leftGlove,rightGlove;
        readonly Vector3 leftRest,rightRest;
        float paceFrom=1.74f, paceX=1.74f, paceTime, stride, lastYaw=178, exitSide;
        int nextStop;
        protected override float OutroDuration=>8.8f;

        Transform HallGroup(string name,Transform parent,Vector3 p){
            var g=new GameObject(name).transform;g.SetParent(parent,false);g.localPosition=p;return g;
        }
        Transform BuildShell(){
            var group=HallGroup("Cake hall architecture",stage,Vector3.zero);
            var blush=Solid("AC7B84");
            var sandstone=Solid("D5B696");var edge=Solid("8A5B67");var gilt=Solid("BE8D53");
            var ivory=Solid("F0D9AE");var wood=Solid("674C64");var shadow=Solid("423750");
            var glass=Solid("76939F");var lightGlass=Solid("B6C9BF");var rose=Solid("A96D83");
            var blue=Solid("465771");
            void Box(Transform parent,string n,Vector3 p,Vector3 size,Material m){
                Shape(n,PrimitiveType.Cube,parent,p,size,m);
            }
            void Rod(Transform p,Vector3 a,Vector3 b,float diameter,Material m){
                var d=b-a;var r=Shape("Moulding",PrimitiveType.Cylinder,p,(a+b)/2,
                    new Vector3(diameter,d.magnitude*.5f,diameter),m);
                r.localRotation=Quaternion.FromToRotation(Vector3.up,d);
            }
            void Fan(Transform p,string name,List<Vector2> pts,Vector2 center,float z,Material m){
                var v=new List<Vector3>{new(center.x,center.y,z)};var tri=new List<int>();
                foreach(var pt in pts)v.Add(new Vector3(pt.x,pt.y,z));
                for(int i=0;i<pts.Count;i++)tri.AddRange(new[]{0,1+(i+1)%pts.Count,1+i});
                var mesh=host.Own(new Mesh{name=name});mesh.SetVertices(v);mesh.SetTriangles(tri,0);mesh.RecalculateNormals();
                MeshObject(name,p,mesh,m);
            }
            List<Vector2> Arch(float r,float sill,float spring){
                var pts=new List<Vector2>{new(-r,sill),new(r,sill)};
                for(int i=0;i<=28;i++){float a=Mathf.PI*i/28;pts.Add(new Vector2(r*Mathf.Cos(a),spring+r*Mathf.Sin(a)));}
                return pts;
            }
            void Bay(Transform wall,float x,bool door){
                var p=HallGroup(door?"Arched double door":"Leaded palace window",wall,new(x,0,0));
                float r=door?1.46f:1.07f, sill=door?0:1.02f, spring=door?2.92f:2.80f;
                Fan(p,"Dressed stone arch",Arch(r+.23f,sill-.12f,spring),new(0,2.2f),-.15f,sandstone);
                Fan(p,"Shadow reveal",Arch(r+.087f,sill-.02f,spring),new(0,2.2f),-.165f,shadow);
                Fan(p,door?"Painted double door":"Glass field",Arch(r,sill,spring),new(0,2.2f),-.176f,door?blue:glass);
                if(door){
                    Box(p,"Meeting stile",new(0,1.67f,-.20f),new(.038f,3.34f,.026f),gilt);
                    for(int sign=-1;sign<=1;sign+=2){
                        for(int row=0;row<2;row++){
                            var v=new Vector3(sign*.70f,.64f+row*1.39f,-.202f);
                            Box(p,"Raised panel beading",v,new(.99f,1.07f,.055f),gilt);
                            Box(p,"Raised panel face",v+Vector3.back*.043f,new(.91f,.99f,.045f),blue);
                        }
                        Shape("Brass handle",PrimitiveType.Sphere,p,new(sign*.13f,1.32f,-.25f),Vector3.one*.10f,gilt);
                    }
                }else{
                    Box(p,"Sill",new(0,sill-.07f,-.22f),new(2*r+.42f,.15f,.27f),ivory);
                    Box(p,"Transom",new(0,spring-.12f,-.20f),new(2*r,.055f,.04f),ivory);
                    for(int i=-1;i<=1;i++){
                        float xPane=i*.48f;
                        float cap=spring+Mathf.Sqrt(r*r-xPane*xPane);
                        Box(p,"Mullion",new(xPane,(cap+sill)/2,-.20f),new(.038f,cap-sill,.035f),sandstone);
                    }
                    for(int k=0;k<2;k++){
                        float y=1.51f+k*.86f;
                        Fan(p,"Lozenge",new List<Vector2>{new(-.40f,y),new(0,y-.44f),new(.40f,y),new(0,y+.44f)},new(0,y),-.224f,k==0?lightGlass:rose);
                    }
                }
                // The splayed stone blocks and keystone catch the warm light above each arch.
                for(int i=0;i<=10;i++){
                    float a=i*Mathf.PI/10;
                    Rod(p,new Vector3(r*Mathf.Cos(a),spring+r*Mathf.Sin(a),-.202f),
                        new Vector3((r+.23f)*Mathf.Cos(a),spring+(r+.23f)*Mathf.Sin(a),-.202f),.028f,edge);
                }
                Box(p,"Keystone",new(0,spring+r+.13f,-.23f),new(.20f,.30f,.13f),ivory);
            }
            void Wall(string name,Vector3 pos,float yaw,float length,bool rear){
                var wall=HallGroup(name,group,pos);wall.localRotation=Quaternion.Euler(0,yaw,0);
                Box(wall,"Plastered wall",new(0,3.08f,.22f),new(length,6.16f,.35f),blush);
                Box(wall,"Wainscot",new(0,.54f,-.034f),new(length,1.08f,.13f),wood);
                Box(wall,"Dado rail",new(0,1.10f,-.094f),new(length,.12f,.19f),gilt);
                Box(wall,"Skirting",new(0,.14f,-.12f),new(length,.25f,.20f),sandstone);
                Box(wall,"Cornice",new(0,4.70f,-.15f),new(length,.16f,.28f),sandstone);
                for(int i=-1;i<=1;i++)Bay(wall,i*(length/3.62f),rear && i==0);
                for(int i=-2;i<=1;i++){
                    float x=(i+.5f)*(length/3.62f);
                    Box(wall,"Pilaster",new(x,2.40f,-.16f),new(.33f,4.8f,.30f),sandstone);
                    Box(wall,"Capital",new(x,4.61f,-.23f),new(.65f,.23f,.41f),ivory);
                    Box(wall,"Pedestal",new(x,.47f,-.22f),new(.57f,.94f,.39f),sandstone);
                    if(!rear||Mathf.Abs(x)>3)continue;
                    Box(wall,"Sconce bracket",new(x,2.02f,-.41f),new(.10f,.13f,.45f),gilt);
                    Shape("Sconce stem",PrimitiveType.Cylinder,wall,new(x,2.24f,-.58f),new(.12f,.19f,.12f),gilt);
                    Shape("Warm opal globe",PrimitiveType.Sphere,wall,new(x,2.59f,-.58f),new(.30f,.45f,.30f),ivory);
                }
            }
            void Skin(GameObject prefab,Vector3 origin){
                var instance=Object.Instantiate(prefab,group,false);
                instance.transform.localPosition=origin;
                SceneKit.SetLayer(instance,30);
            }
            if(layout && layout.cakeHallPrefab)Skin(layout.cakeHallPrefab,Vector3.zero);
            else{
                Wall("West foyer",new(-7.60f,0,-1.50f),-90,12.4f,false);
                Wall("East foyer",new(7.60f,0,-1.50f),90,12.4f,false);
            }
            if(layout && layout.cakeRoomPrefab)Skin(layout.cakeRoomPrefab,new(0,0,DoorZ));
            else{
                Wall("Birthday chamber backdrop",new(0,0,14.83f),0,13.70f,false);
                Wall("West chamber windows",new(-6.8f,0,9.75f),-90,10.2f,false);
                Wall("East chamber windows",new(6.8f,0,9.75f),90,10.2f,false);
                Box(group,"Chamber ceiling",new(0,5.90f,9.75f),new(14,.20f,10.2f),sandstone);
                Slab("Birthday runner binding",new(0,-.055f,8.15f),2.9f,6.85f,.18f,.023f,gilt,edge);
                Slab("Birthday runner",new(0,-.032f,8.15f),2.79f,6.74f,.16f,.019f,rose,edge);
            }
            var threshold=HallGroup("Birthday chamber entrance",group,new(0,0,DoorZ));
            const float halfRoom=7.82f;
            float wing=halfRoom-DoorHalf;
            for(int i=0;i<2;i++){
                int sign=i==0?-1:1;
                float middle=sign*(DoorHalf+wing*.5f);
                Box(threshold,"Partition",new(middle,3.15f,.05f),new(wing,6.30f,.32f),blush);
                Box(threshold,"Panelled base",new(middle,.54f,-.13f),new(wing,1.08f,.12f),wood);
                Box(threshold,"Dado",new(middle,1.1f,-.19f),new(wing,.11f,.12f),gilt);
                Box(threshold,"Skirting",new(middle,.13f,-.18f),new(wing,.25f,.17f),sandstone);
                Bay(threshold,sign*4.36f,false);
                Box(threshold,"Stone jamb",new(sign*(DoorHalf+.12f),DoorHeight*.5f,-.15f),new(.24f,DoorHeight,.30f),sandstone);
                Box(threshold,"Foot of jamb",new(sign*(DoorHalf+.16f),.18f,-.18f),new(.32f,.36f,.37f),ivory);
                var hinge=hinges[i]=HallGroup(i==0?"West door hinge":"East door hinge",threshold,new(sign*DoorHalf,0,0));
                float center=-sign*DoorHalf*.5f;
                Box(hinge,"Lacquered oak",new(center,DoorHeight*.5f,0),new(DoorHalf,DoorHeight,.13f),blue);
                foreach(float side in new[]{-.10f,.10f}){
                    foreach(float y in new[]{.82f,2.43f}){
                        Box(hinge,"Gilded leaf panel",new(center,y,side),new(1.34f,1.24f,.05f),gilt);
                        Box(hinge,"Bevelled panel",new(center,y,side*1.40f),new(1.24f,1.14f,.04f),wood);
                    }
                    Shape("Brass knob",PrimitiveType.Sphere,hinge,new(-sign*(DoorHalf-.19f),1.53f,side*1.80f),Vector3.one*.15f,gilt);
                }
            }
            Box(threshold,"Overdoor wall",new(0,(6.30f+DoorHeight)*.5f,.05f),new(2*DoorHalf,6.30f-DoorHeight,.32f),blush);
            Box(threshold,"Door crown",new(0,DoorHeight+.09f,-.16f),new(3.98f,.18f,.34f),sandstone);
            var fan=Arch(DoorHalf,DoorHeight+.18f,DoorHeight+.19f);
            Fan(threshold,"Fanlight",fan,new(0,DoorHeight+.54f),-.19f,glass);
            for(int j=0;j<=8;j++){
                float a=j*Mathf.PI/8;
                Rod(threshold,new(0,DoorHeight+.19f,-.21f),new(DoorHalf*Mathf.Cos(a),DoorHeight+.19f+DoorHalf*Mathf.Sin(a),-.21f),.036f,gilt);
            }
            return group;
        }

        void BuildCakeDais(){
            var foot=Solid("745262");var stone=Solid("D8BCB1");var brass=Solid("BD8C55");
            Slab("Cake dais foot",new(CakePlace.x,-.056f,CakePlace.z),3.88f,3.28f,.42f,.15f,foot,foot);
            Slab("Cake dais gilding",new(CakePlace.x,.094f,CakePlace.z),3.80f,3.20f,.40f,.065f,brass,brass);
            Slab("Cake dais top",new(CakePlace.x,.159f,CakePlace.z),3.68f,3.11f,.40f,.30f,stone,foot);
        }
        // A soft contact shadow grounds the guardian against the parquet.
        Transform MakeContact(){
            var vertex=new List<Vector3>{Vector3.zero};var color=new List<Color>{new(1,1,1,.36f)};var tri=new List<int>();
            for(int i=0;i<40;i++){
                float a=i*2*Mathf.PI/40;vertex.Add(new(Mathf.Cos(a),0,Mathf.Sin(a)));color.Add(new(1,1,1,0));
                tri.AddRange(new[]{0,1+(i+1)%40,i+1});
            }
            var mesh=host.Own(new Mesh{name="Candle penumbra"});mesh.SetVertices(vertex);mesh.SetColors(color);mesh.SetTriangles(tri,0);
            var ink=host.Own(new Material(Resources.Load<Shader>("BossBattle/CakeHallShadow")));
            return MeshObject("Guardian shadow",stage,mesh,ink);
        }
        void FrameRooms(){
            float fov=inWorld && layout.cameraFov>0?layout.cameraFov:36.5f;   // WFT:
            if(!Completed){View(Lens,Aim,fov);return;}
            float time=age-completeAt;
            if(inWorld){
                // WFT: the real hall doors open (the castle glue); the camera eases to look through them at the cake
                float ease=S(Mathf.InverseLerp(.9f,6.2f,time));
                Vector3 e0=layout.cameraPosition?layout.cameraPosition.position:stage.TransformPoint(Lens);
                Vector3 a0=layout.cameraTarget?layout.cameraTarget.position:stage.TransformPoint(Aim);
                Vector3 e1=layout.outroPosition?layout.outroPosition.position:e0, a1=layout.outroTarget?layout.outroTarget.position:a0;
                Vector3 wLens=Vector3.Lerp(e0,e1,ease), wAim=Vector3.Lerp(a0,a1,ease);
                host.cam.transform.SetPositionAndRotation(wLens,Quaternion.LookRotation(wAim-wLens,Vector3.up));
                host.cam.fieldOfView=Mathf.Lerp(fov,fov-6f,ease);
                return;
            }
            float open=S(Mathf.InverseLerp(.68f,2.74f,time));
            for(int i=0;i<hinges.Length;i++)
                hinges[i].localRotation=Quaternion.Euler(0,(i==0?-1:1)*101f*open,0);
            var eye=layout && layout.cameraPosition?stage.InverseTransformPoint(layout.cameraPosition.position):Lens;
            var at=layout && layout.cameraTarget?stage.InverseTransformPoint(layout.cameraTarget.position):Aim;
            float forward=S(Mathf.InverseLerp(1.25f,6.45f,time));
            Vector3 end=new(0,2.24f,5.70f);
            Vector3 pos=Vector3.Lerp(eye,end,forward);
            pos.y=Mathf.Lerp(eye.y,end.y,S(Mathf.InverseLerp(1.22f,4.85f,time)));
            Vector3 target=Vector3.Lerp(at,CakePlace+Vector3.up*1.48f,S(Mathf.InverseLerp(1.23f,5.83f,time)));
            host.cam.transform.SetPositionAndRotation(stage.TransformPoint(pos),Quaternion.LookRotation(stage.TransformPoint(target)-stage.TransformPoint(pos),Vector3.up));
            host.cam.fieldOfView=Mathf.Lerp(36.5f,48.5f,forward);
        }
        void MoveGuardian(float dt){
            FrameRooms();
            float previous=paceX;
            if(Completed){
                if(exitSide==0)exitSide=paceX<0?-1:1;
                paceX=Mathf.MoveTowards(paceX,exitSide*2.9f,dt*1.8f);
            }else{
                float goal=PatrolStops[nextStop];
                float duration=Mathf.Abs(goal-paceFrom)/1.36f;
                float pause=.68f+.15f*(nextStop%3);
                paceTime+=dt;
                paceX=Mathf.Lerp(paceFrom,goal,S(Mathf.Clamp01((paceTime-pause)/duration)));
                if(paceTime>=pause+duration){
                    paceTime-=pause+duration;paceFrom=goal;nextStop=(nextStop+1)%PatrolStops.Length;
                }
            }
            float speed=dt>0?(paceX-previous)/dt:0;
            float walking=Mathf.Clamp01(Mathf.Abs(speed)/1.12f);
            stride+=Mathf.Abs(paceX-previous)*7.3f;
            float sway=walking*Mathf.Sin(stride);
            float sinceFit=age-snappedAt;
            float cheer=sinceFit>=0 && sinceFit<.68f?Mathf.Sin(Mathf.PI*sinceFit/.68f):0;
            float idle=(1-walking)*Mathf.Sin(age*4.2f);
            float facing=Mathf.LerpAngle(180+paceX*6, speed>=0?105:255,walking);
            lastYaw=Mathf.LerpAngle(lastYaw,facing,1-Mathf.Exp(-7*dt));
            Vector3 p=new(paceX,inWorld?-.025f:FloorY,3.34f+.13f*Mathf.Cos(paceX*.86f));   // WFT: in-world, on the room floor
            candle.localPosition=p;candle.localRotation=Quaternion.Euler(1.6f*sway+1.1f*idle,lastYaw,2.9f*sway+1.4f*idle);
            void Glove(Transform glove,Vector3 rest,float sign){
                if(!glove)return;
                var lift=new Vector3(sign*.036f*idle,.065f*sign*sway+(sign>0?.11f:0)*(cheer+Mathf.Abs(idle)),.052f*sign*sway);
                glove.localPosition=rest+glove.parent.InverseTransformVector(candle.TransformVector(lift));
            }
            Glove(leftGlove,leftRest,-1);Glove(rightGlove,rightRest,1);
            contact.localPosition=p+Vector3.up*.009f;
            contact.localScale=new Vector3(.93f,1,.54f);
        }
    }
}
}
