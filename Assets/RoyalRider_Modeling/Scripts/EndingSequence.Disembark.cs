using System.Collections.Generic;
using UnityEngine;

namespace RoyalRiderModeling
{
    public partial class EndingSequence
    {
        // Only the upper trim on the two rear cars retracts. Wheels, deck, seats and pivots stay on the rails.
        readonly List<(Transform part, Vector3 scale)> dropSides=new();
        void PrepareRearExits()
        {
            var train=GameObject.Find("Elephant Travel/Winter Circus Train");
            if(!train)return;
            foreach(int row in new[]{3,4}){
                var pivot=train.transform.Find($"Coach {row} Track Pivot");if(!pivot)continue;
                foreach(var r in pivot.GetComponentsInChildren<MeshRenderer>()){
                    string n=r.name;
                    if(!(n.StartsWith("Sculpted coach shell")||n.StartsWith("Coach edge trim")||n.StartsWith("Champagne stripe")||
                        n.StartsWith("Gilded side")||n.StartsWith("Ivory armrest")||n.StartsWith("Ivory medallion")||
                        n.StartsWith("Snowflake")||n.StartsWith("Sweep")||n.Contains("lap restraint")))continue;
                    var p=r.transform;
                    // An unscaled world-aligned parent allows vertical retraction regardless of the FBX mesh axes.
                    var slide=new GameObject("Station slide "+n).transform;
                    slide.SetPositionAndRotation(new Vector3(p.position.x,platformY-.15f,p.position.z),Quaternion.identity);
                    slide.SetParent(p.parent,true);p.SetParent(slide,true);
                    dropSides.Add((slide,slide.localScale));
                }
            }
        }

        GameObject MakeGangway(Vector3 start,Vector3 end)
        {
            var delta=end-start;var g=GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name="Side boarding plate";Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(transform,true);
            var rot=Quaternion.LookRotation(delta,Vector3.up);
            g.transform.SetPositionAndRotation((start+end)*.5f-rot*Vector3.up*.035f,rot);
            g.transform.localScale=new Vector3(.53f,.07f,delta.magnitude);
            var r=g.GetComponent<Renderer>();
            if(boardingMat==null){boardingMat=new Material(Shader.Find("Universal Render Pipeline/Lit"));boardingMat.color=new Color(.43f,.36f,.54f);}
            r.sharedMaterial=boardingMat;g.SetActive(false);return g;
        }
        Material boardingMat;

        void BossExit(BakedFriend bf,float t,Vector3 authored,float yaw)
        {
            float age=t-bf.d.hopT;
            var seat=V3(bf.d.seat,0)+bf.seatOffset;
            float side=Mathf.Sign(seat.x);
            Vector3 top=seat+Vector3.up*.04f,land=new Vector3(side*1.83f,platformY+.01f,seat.z);
            if(bf.walker==null || !bf.walker.Anchor){
                bf.walker=new CompanionStride(bf.d.id,.63f,null);
                bf.gangway=MakeGangway(top,land);
            }
            bf.gangway.SetActive(t>T_HopOff-.65f && t<T_HopOff+4.1f);
            if(age<0){bf.walker.Anchor.gameObject.SetActive(false);bf.t.gameObject.SetActive(true);bf.t.SetPositionAndRotation(authored+bf.seatOffset,Quaternion.Euler(0,yaw,0));return;}
            bf.t.gameObject.SetActive(false);
            float u=Blend(0,2.15f,age);
            Vector3 foot=Vector3.Lerp(top,land,u),dir=Vector3.right*side;
            float distance=Vector3.Distance(top,land)*u;
            bool still=false;
            if(age>=2.15f){
                var join=V4xyz(bf.d.pos,Mathf.RoundToInt(14*baked.fps));
                float v=Blend(bf.d.hopT+2.15f,14f,t);
                foot=Vector3.Lerp(land,new Vector3(join.x,land.y,join.z),v);
                distance+=Vector3.Distance(land,new Vector3(join.x,land.y,join.z))*v;
                dir=Vector3.Slerp(dir,Vector3.forward,Blend(2.1f,2.65f,age));still=t>=14 && t<15;
                if(t>=14){
                    int i=Mathf.Clamp((int)(t*baked.fps),0,bf.travel.Length-2);
                    distance+=Mathf.Lerp(bf.travel[i],bf.travel[i+1],t*baked.fps-i);
                    var ahead=V4xyz(bf.d.pos,Mathf.Min(i+4,bf.travel.Length-1))-V4xyz(bf.d.pos,Mathf.Max(0,i-4));
                    ahead.y=0;
                    if(ahead.sqrMagnitude>.00002f)dir=ahead.normalized;
                    else{dir=Vector3.back;still=true;}
                    foot=new Vector3(authored.x,BossFloor(authored.z),authored.z);
                }
            }
            bf.walker.Place(foot,dir,distance,still);
        }
        float BossFloor(float z)
        {
            float y=Mathf.Lerp(platformY,walkwayY,Blend(172.35f,172.77f,z));
            for(int i=0;i<stepFrontZ.Length;i++)y=Mathf.Lerp(y,stepY[i],Blend(stepFrontZ[i]-.15f,stepFrontZ[i]+.07f,z));
            return y+.012f;
        }

        const float Launch=14.35f,Touchdown=15.94f,GroundPose=20.5f;
        // Keep the original joint poses, but carry the pelvis on a single ballistic arc from the open car to the hall.
        float JumpPoseTime(float t)
        {
            if(t<=Launch)return t;
            if(t<Touchdown)return Mathf.Lerp(Launch,GroundPose,Blend(Launch,Touchdown,t));
            if(t<22.4f)return Mathf.Lerp(GroundPose,22.4f,Blend(Touchdown,22.4f,t));
            return t;
        }
        Vector3 JumpOffset(float t,Vector3 pelvis)
        {
            if(t<=Launch||t>=Touchdown+.28f)return Vector3.zero;
            if(t>=Touchdown)return Vector3.down*(.055f*Mathf.Sin(Mathf.PI*(t-Touchdown)/.28f));
            var e=baked.elephant;
            Vector3 At(float sec)=>V3(e.pos,(Mathf.RoundToInt(sec*baked.fps)-e.startFrame)*e.bones.Length);
            float u=Mathf.InverseLerp(Launch,Touchdown,t);
            Vector3 from=At(Launch),to=At(GroundPose);
            var path=Vector3.Lerp(from,to,Blend(.09f,.99f,u));
            path.y=Mathf.Lerp(from.y,to.y,u)+4*1.56f*u*(1-u);
            return path-pelvis;
        }
    }
}
