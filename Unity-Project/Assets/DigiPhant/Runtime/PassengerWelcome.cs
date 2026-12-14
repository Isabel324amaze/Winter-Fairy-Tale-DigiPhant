using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using DigiPhant;
using WinterFairyTale;

// Apply after the seated idle drivers and remove exactly the added pose after each captured frame.
public sealed class PassengerWelcome
{
    sealed class Rider {
        public Dictionary<string,Transform> bones;
        public Transform head; public bool elephant; public int index;
        public Transform Get(string n)=>bones.TryGetValue(elephant?"elephant_"+n+"_bone":n,out var b)?b:null;
    }
    readonly List<Rider> riders=new();
    readonly List<(Transform,Quaternion)> original=new();
    readonly Transform train;
    readonly List<BossActor> friends=new();
    public PassengerWelcome(Transform train, IEnumerable<BossActor> actors){
        this.train=train;friends.AddRange(actors);
        void Bind(Transform root,bool elephant){
            var r=new Rider{elephant=elephant,index=riders.Count,bones=root.GetComponentsInChildren<Transform>(true).GroupBy(t=>t.name).ToDictionary(g=>g.Key,g=>g.First())};
            r.head=r.Get("Head");if(r.head)riders.Add(r);
        }
        foreach(var e in UnityEngine.Object.FindObjectsByType<DigiPhantCostumeRig>())Bind(e.transform,true);
        foreach(var g in UnityEngine.Object.FindObjectsByType<GiraffeSeatedIdle>().OrderBy(g=>g.name))Bind(g.transform,false);

    }
    readonly System.Random shuffle=new System.Random();
    int last=-1,remaining,pattern;
    readonly int[] order={0,1,2};
    float tempo;
    bool reactionFramed;
    Vector3 reactionEye;
    Quaternion reactionRotation;
    public void NextGreeting(){
        reactionFramed=false;
        if(remaining==0){
            for(int i=2;i>0;i--){int k=shuffle.Next(i+1);(order[i],order[k])=(order[k],order[i]);}
            if(order[0]==last)(order[0],order[1])=(order[1],order[0]);
            remaining=3;
        }
        pattern=last=order[3-remaining--];tempo=.89f+.22f*(float)shuffle.NextDouble();
        Debug.Log("Passenger greeting "+pattern);
    }
    void Add(Transform bone,Vector3 degrees){
        if(!bone)return; original.Add((bone,bone.localRotation));
        var pose=train.rotation*Quaternion.Euler(degrees)*Quaternion.Inverse(train.rotation);
        bone.rotation=pose*bone.rotation;
    }
    public void Clear(){
        for(int i=original.Count-1;i>=0;i--)if(original[i].Item1)original[i].Item1.localRotation=original[i].Item2;
        original.Clear();
    }
    public void Pose(float t,float approach,Vector3 guest){
        foreach(var r in riders){
            float phase=t*tempo-r.index*(.28f+.13f*pattern);
            float g=Mathf.SmoothStep(0,1,(approach-.19f-r.index*.04f)/.25f);
            var toward=train.InverseTransformDirection(guest-r.head.position);
            float side=toward.x>=0?1:-1;
            float w=Mathf.Sin(phase*(r.elephant?4.4f:r.index==1?3.8f:5.0f));
            float bounce=.5f-.5f*Mathf.Cos(phase*4.4f);
            int gesture=(pattern+r.index)%3;
            if(gesture==1){
                // A leaning salute: both giraffes have their own timing and the elephant leads with one foreleg.
                Add(r.head,new Vector3(6-5*w,side*11,-side*(4+4*bounce))*g);
                if(r.elephant){
                    string arm=side>0?"r_":"l_";
                    Add(r.Get(arm+"Humerus"),new Vector3(-13-7*bounce,0,side*(4+3*w))*g);
                    Add(r.Get(arm+"Ear1"),new Vector3(0,side*10*w,0)*g);
                    for(int j=1;j<=6;j++)Add(r.Get("Trunk"+j),new Vector3(-3,side*(4+2*w),0)*g);
                }else{
                    foreach(string n in new[]{"Neck Base 2","Neck Mid","Neck Mid 3","Neck Upper 2"})
                        Add(r.Get(n),new Vector3(1.8f+1.6f*bounce,side*3,side*(2.6f+w))*g);
                }
                continue;
            }
            if(gesture==2){
                // A double nod with alternating ear fans. Keep the hooves at the lap bar.
                float nod=Mathf.Pow(.5f+.5f*Mathf.Sin(phase*3.8f),2);
                Add(r.head,new Vector3(10*nod-4,side*8,1.8f*w)*g);
                if(r.elephant){
                    for(int j=1;j<=5;j++)Add(r.Get("Trunk"+j),new Vector3(-4-4*nod,side*.8f,0)*g);
                    Add(r.Get("l_Ear1"),new Vector3(0,-15*bounce,0)*g);
                    Add(r.Get("r_Ear1"),new Vector3(0,15*(1-bounce),0)*g);
                }else{
                    foreach(string n in new[]{"Neck Mid","Neck Mid 2","Neck Upper","Neck Upper 3"})
                        Add(r.Get(n),new Vector3(-1+2.8f*nod,side*2,0)*g);
                    Add(r.Get("L Ear"),new Vector3(0,12*w,0)*g);Add(r.Get("R Ear"),new Vector3(0,-12*w,0)*g);
                }
                continue;
            }
            if(r.elephant){
                Add(r.head,new Vector3(-5+4*w,side*15,side*2*w)*g);
                for(int j=1;j<=6;j++)Add(r.Get("Trunk"+j),new Vector3(-11f+.9f*w,side*(2.4f+1.8f*w),1.3f*w)*g);
                foreach(string s in new[]{"l_","r_"}){
                    int sign=s=="l_"?-1:1;
                    Add(r.Get(s+"Ear1"),new Vector3(0,sign*(12+9*w),0)*g);
                    Add(r.Get(s+"Scapula"),new Vector3(-4*bounce,0,sign*2)*g);
                }
            }else{
                foreach(string n in new[]{"Neck Base","Neck Base 2","Neck Mid","Neck Mid 2","Neck Upper","Neck Upper 2"})
                    Add(r.Get(n),new Vector3(-.65f+1.45f*w,side*2.9f,side*1.6f*bounce)*g);
                Add(r.head,new Vector3(3+7*w,side*6,3*w)*g);
                string s=side>0?"R ":"L ";
                Add(r.Get(s+"Shoulder"),new Vector3(-16-9*bounce,0,side*6)*g);
                Add(r.Get(s+"Forearm"),new Vector3(-5-5*w,0,side*4*w)*g);
                Add(r.Get("L Ear"),new Vector3(0,8*w,0)*g);Add(r.Get("R Ear"),new Vector3(0,-8*w,0)*g);
            }
        }
        foreach(var a in friends){
            if(!a.cuteForm.gameObject.activeInHierarchy || !a.cuteForm.IsChildOf(train))continue;
            // Previous recruits greet from their seat with their authored idle and a small nod.
            float g=Mathf.SmoothStep(0,1,(approach-.28f)*3);
            var h=a.cuteForm.GetComponentsInChildren<Transform>().FirstOrDefault(x=>x.name=="Head");
            float beat=Mathf.Sin(t*tempo*(3+.5f*pattern)+a.order);
            Add(h,new Vector3((pattern==1?3:7)*beat,pattern==1?11*beat:6,(pattern==2?7:2)*beat)*g);
            var paw=a.cuteForm.GetComponentsInChildren<Transform>().FirstOrDefault(x=>x.name==(pattern==1?"PawR":"PawL") || x.name==(pattern==1?"ArmR":"ArmL"));
            Add(paw,new Vector3(-8-6*beat,0,4*beat)*g);
        }
    }
    public void ReactionShot(Camera cam,Vector3 guest){
        if(reactionFramed){
            cam.fieldOfView=40;cam.transform.SetPositionAndRotation(reactionEye,reactionRotation);
            return;
        }
        var lead=riders.FirstOrDefault(r=>r.elephant);
        if(lead==null || riders.Count<3)return;
        var a=lead.head.position;
        var others=riders.Where(r=>!r.elephant).Select(r=>r.head.position).ToArray();
        var target=(a+others[0]+others[1])/3f-Vector3.up*.25f;
        var front=Vector3.ProjectOnPlane(a-(others[0]+others[1])*.5f,Vector3.up).normalized;
        var cross=Vector3.Cross(Vector3.up,front);if(Vector3.Dot(cross,guest-target)<0)cross=-cross;
        var eye=target+(front*.62f+cross*.79f)*Mathf.Max(4,Vector3.Distance(a,others[0])*2.22f)+Vector3.up*.74f;
        reactionEye=eye;reactionRotation=Quaternion.LookRotation(target-eye,Vector3.up);
        reactionFramed=true;
        cam.fieldOfView=40;cam.transform.SetPositionAndRotation(reactionEye,reactionRotation);
    }
}
