using UnityEngine;
using DigiPhant;

namespace RoyalRiderModeling
{
    public partial class EndingSequence
    {
        const float LapSeconds=32f;
        const float WalkToCushion=3.6f;
        const float ReturnToEnding=7.1f;
        const float TitleDelay=10.6f;
        float originalFinalShot;
        static float Blend(float a,float b,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        static readonly Vector3 CushionTop=new Vector3(.10f,30.32f,178f);
        static readonly Vector3 CakeFloor=CakeParadeAisle.Center;
        readonly CompanionStride[] parade=new CompanionStride[6];
        Transform paradeElephant;
        ElephantRig paradeRig;
        static Vector3 LapPoint(float angle, float radius = 3.59f){
            return CakeFloor+new Vector3(-Mathf.Sin(angle),0,-Mathf.Cos(angle))*radius;
        }
        // Slots match the last positions in the entrance film, measured from Phanny.
        static readonly int[] entranceSlots = { 0, -1, 1, -2, 2, -3, 3 };
        static readonly int[] ShoppingParty={0,5,6};
        float friendsExtraAngle;
        const float LapEase=.03f;

        static float LapAngle(float u)
        {
            float e=LapEase;
            float progress=u<e?u*u/(2*e):u>1-e?1-e-(1-u)*(1-u)/(2*e):u-e*.5f;
            return 2*Mathf.PI*progress/(1-e);
        }

        // Walk into two separate places at the counter, decelerate to rest, then leave together.
        static float GiraffeProgress(float u, float arrive)
        {
            if (u<arrive) return .5f*(1-Mathf.Pow(1-u/arrive,1.38f));
            if (u<=.5f) return .5f;
            float v=(u-.5f)*2f;
            return .5f+.5f*v*v*(2-v);
        }
        void WalkOtherFriends(float angle, bool still)
        {
            for(int i=0;i<4;i++)
            {
                float a=angle+friendsExtraAngle+entranceSlots[i+1]*.42f;
                float nearCounter=Mathf.SmoothStep(0f,1f,Mathf.Clamp01((-Mathf.Cos(a)-.48f)/.45f));
                var foot=LapPoint(a,3.59f-.34f*nearCounter);
                parade[i].Place(foot,new Vector3(-Mathf.Cos(a),0,Mathf.Sin(a)),
                    3.59f*(angle+friendsExtraAngle),still);
            }
        }
        void ContinueFriendsAtCounter()
        {
            if (parade[0]==null) return;
            friendsExtraAngle+=Time.deltaTime*speed*2*Mathf.PI/(LapSeconds*(1-LapEase));
            WalkOtherFriends(LapAngle(Mathf.Clamp01((Clock-T_Dance)/LapSeconds)),false);
        }
        void Parade(float time){
            if(!paradeElephant){
                string[] ids={"coal","candle","ghost","giant","giraffe3","giraffe6"};
                for(int i=0;i<ids.Length;i++)parade[i]=new CompanionStride(ids[i],i<4?.70f:.84f,null);
                paradeElephant=Instantiate(standingElephantPrefab).transform;
                paradeElephant.name="Phanny leading the birthday lap";
                paradeElephant.localScale=Vector3.one*elephantScale;
                paradeRig=new ElephantRig(paradeElephant);
                WinterFairyTale.CastleContactShadow.Attach(paradeElephant, paradeElephant, CakeFloor.y, .50f);
                foreach (var walker in parade)
                    WinterFairyTale.CastleContactShadow.Attach(walker.Anchor, walker.Anchor, CakeFloor.y, .43f, true);
                foreach(var rider in FindObjectsByType<GiraffeSeatedIdle>())rider.gameObject.SetActive(false);
                foreach(var f in bakedFriends){f.t.gameObject.SetActive(false);f.walker?.Remove();if(f.gangway)Destroy(f.gangway); }
                Debug.Log("Birthday cake lap: elephant and six walking companions");
            }
            standingRoot.gameObject.SetActive(false);
            float u=Mathf.Clamp01(time/LapSeconds);
            // Ease the first and last second, keeping the rest of the lap at walking speed.
            float angle=LapAngle(u);
            float distance=3.59f*angle;
            bool still=time>=LapSeconds||time<=0;
            WalkOtherFriends(angle,still);
            foreach(int i in ShoppingParty){
                float radius=3.59f;
                float a=angle;
                float gait=distance;
                float waitTurn=0;
                if(i==0)
                    radius+=.48f*Blend(.30f,.48f,u)*(1-Blend(.52f,.68f,u));
                else
                {
                    float arrive=i==5?.395f:.435f;
                    float walk=GiraffeProgress(u,arrive);
                    float beside=Blend(.12f,.45f,walk)*(1-Blend(.55f,.83f,walk));
                    float offset=entranceSlots[i]*.42f;
                    a=LapAngle(walk)+Mathf.Lerp(offset,Mathf.Sign(offset)*.17f,beside);
                    radius+=Blend(.04f,.20f,walk)*(1-Blend(.80f,.97f,walk));
                    gait=LapAngle(walk)/Mathf.PI*24f*(.55f*.84f*2f/1.9f);
                    waitTurn=Blend(arrive-.075f,arrive,u)*(1-Blend(.50f,.57f,u));
                }
                Vector3 foot=LapPoint(a,radius);
                Vector3 tangent=new Vector3(-Mathf.Cos(a),0,Mathf.Sin(a));
                if(i>0){
                    var towardMachine=new Vector3(-1.25f,foot.y,188.75f)-foot;
                    var facing=Vector3.Slerp(tangent,towardMachine.normalized,waitTurn);
                    parade[i-1].Place(foot,facing,gait,still);
                }
                else if(time<LapSeconds){
                    paradeElephant.SetPositionAndRotation(foot+Vector3.up*(paradeRig.FootOffset*elephantScale+.025f),
                        Quaternion.LookRotation(tangent));
                    paradeRig.Apply(time,still?0:.78f,distance*9,0,still&&time>0?1:0,Mathf.Min(.045f,Time.deltaTime));
                }
            }
            if (time >= LapSeconds) { CelebrateOnCushion(time-LapSeconds); return; }
            // A stationary overhead camera gives the clockwise walk a stable frame of reference.
            Vector3 lens = CakeFloor + new Vector3(.1f,14.25f,-3.80f);
            bakedCam.transform.SetPositionAndRotation(lens,Quaternion.LookRotation(CakeFloor+Vector3.up*.65f-lens,Vector3.forward));
            bakedCam.Lens.FieldOfView = 49f;
            if (giftShop && u >= .50f)
                giftShop.WatchApproach(parade[4].Anchor, parade[5].Anchor, paradeElephant);
        }
        Pose giftCameraPose;
        float giftFov;
        bool savedGiftCamera;
        internal void BeginGiftShot()
        {
            if(!bakedCam || savedGiftCamera) return;
            savedGiftCamera=true;
            giftCameraPose=new Pose(bakedCam.transform.position,bakedCam.transform.rotation);
            giftFov=bakedCam.Lens.FieldOfView;
        }
        internal void GiftShot(Vector3 lens,Vector3 focus,float fov,float blend)
        {
            if(!savedGiftCamera || !bakedCam) return;
            bakedCam.transform.SetPositionAndRotation(Vector3.Lerp(giftCameraPose.position,lens,blend),
                Quaternion.Slerp(giftCameraPose.rotation,Quaternion.LookRotation(focus-lens),blend));
            bakedCam.Lens.FieldOfView=Mathf.Lerp(giftFov,fov,blend);
        }
        internal void EndGiftShot()
        {
            if(!savedGiftCamera || !bakedCam) return;
            bakedCam.transform.SetPositionAndRotation(giftCameraPose.position,giftCameraPose.rotation);
            bakedCam.Lens.FieldOfView=giftFov;
            savedGiftCamera=false;
        }
        internal void PoseGiftActors(int player,Vector3 foot,Vector3 facing,float distance,Vector3 receive,float time,Quaternion elephantFacing)
        {
            var walker=parade[player==2?4:5];
            walker.Place(foot,facing,distance,time>=1.4f);
            float offer=Blend(1.35f,1.85f,time)*(1-Blend(3.05f,3.6f,time));
            walker.Anchor.Rotate(Vector3.right,-5f*offer,Space.Self);
            paradeElephant.SetPositionAndRotation(receive+Vector3.up*(paradeRig.FootOffset*elephantScale+.025f),elephantFacing);
            float accept=Blend(1.8f,2.8f,time);
            paradeRig.Apply(time,0,0,.25f*accept,.55f*accept,Mathf.Min(.045f,Time.unscaledDeltaTime));
            paradeRig.RaisePaws(.55f*accept,time);
        }
        void CelebrateOnCushion(float t)
        {
            var start=LapPoint(0);
            float walk=Blend(.28f,WalkToCushion,t);
            Vector3 foot=Vector3.Lerp(start,CushionTop,walk);
            // Rise as the leading foot reaches the upholstered rim, then settle into the top.
            foot.y=Mathf.Lerp(start.y,CushionTop.y,Blend(.21f,.53f,walk));
            float moving=Blend(0,.42f,t)*(1-Blend(WalkToCushion-.5f,WalkToCushion,t));
            float cheer=Blend(WalkToCushion,WalkToCushion+.6f,t);
            float hop=Mathf.Clamp01((t-4.35f)/.56f);
            float encore=Mathf.Clamp01((t-5.20f)/.50f);
            foot.y+=4*(.13f*hop*(1-hop)+.085f*encore*(1-encore));
            var facing=Quaternion.Slerp(Quaternion.LookRotation(Vector3.left),Quaternion.LookRotation(Vector3.back),Blend(0,.85f,t));
            paradeElephant.SetPositionAndRotation(foot+Vector3.up*(paradeRig.FootOffset*elephantScale+.025f),facing);
            float phase=(2*Mathf.PI*3.59f+Vector3.Distance(start,CushionTop)*walk)*9;
            paradeRig.Apply(t,moving*.8f,phase,0,cheer*(.90f+.10f*Mathf.Cos((t-4.35f)*8)),Mathf.Min(.045f,Time.deltaTime));

            paradeRig.RaisePaws(cheer,t);

            Vector3 wide=CakeFloor+new Vector3(.1f,14.25f,-3.80f);
            Quaternion wideRot=Quaternion.LookRotation(CakeFloor+Vector3.up*.65f-wide,Vector3.forward);
            Vector3 close=new Vector3(.32f,31.98f,174.3f);
            Quaternion closeRot=Quaternion.LookRotation(foot+Vector3.up*.77f-close);
            float push=Blend(0,3.15f,t);
            Vector3 lens=Vector3.Lerp(wide,close,push);
            Quaternion rotation=Quaternion.Slerp(wideRot,closeRot,push);
            float fov=Mathf.Lerp(49f,33f,push);

            // Play the original upward camera keys to their original final frame.
            float pull=Blend(ReturnToEnding,TitleDelay+.25f,t);
            float sample=Mathf.Clamp((originalFinalShot+Mathf.Max(0,t-ReturnToEnding))*baked.fps,0,baked.frameCount-1);
            int i=Mathf.Min((int)sample,baked.frameCount-2);float w=sample-i;
            var camera=baked.camera;
            Vector3 endPos=Vector3.Lerp(V3(camera.pos,i),V3(camera.pos,i+1),w);
            Quaternion endRot=Quaternion.LookRotation(Vector3.Lerp(V3(camera.fwd,i),V3(camera.fwd,i+1),w),Vector3.Lerp(V3(camera.up,i),V3(camera.up,i+1),w));
            bakedCam.transform.SetPositionAndRotation(Vector3.Lerp(lens,endPos,pull),Quaternion.Slerp(rotation,endRot,pull));
            bakedCam.Lens.FieldOfView=Mathf.Lerp(fov,Mathf.Lerp(camera.fov[i],camera.fov[i+1],w),pull);
        }
    }
}
