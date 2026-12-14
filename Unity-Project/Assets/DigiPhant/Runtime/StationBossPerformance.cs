using UnityEngine;
using WinterFairyTale;

namespace DigiPhant
{
    // Run after the camera and the passengers' seated idle drivers.
    [DefaultExecutionOrder(30000)]
    internal sealed class StationBossPerformance : MonoBehaviour
    {
        DigiPhantLocomotion ride;
        PassengerWelcome audience;
        StationBossApproach act;
        BossActor performer;
        Material water;
        float elapsed;

        internal void Bind(DigiPhantLocomotion locomotion) => ride=locomotion;
        internal bool Begin(BossActor boss)
        {
            var director=ride.bossStations;
            int i=director.bosses.IndexOf(boss);
            if(act!=null || i<0 || i>=director.seats.Count || !director.seats[i] || !ride.followCamera)return false;
            var stage=GameObject.Find("Coaster_Boss_"+boss.order);
            if(!stage || !stage.TryGetComponent<MeshFilter>(out var floor))return false;
            if(!stage.TryGetComponent<MeshCollider>(out var deck)){
                deck=stage.AddComponent<MeshCollider>();
                deck.sharedMesh=floor.sharedMesh;
            }
            if(!water){
                water=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="Station water spray",color=new Color(.22f,.79f,.98f)};
                water.SetFloat("_Smoothness",.93f);
            }
            Physics.SyncTransforms();
            audience??=new PassengerWelcome(ride.travelRoot,director.bosses);
            act=new StationBossApproach(boss,deck,director.seats[i].position,water);
            performer=boss;elapsed=0;
            audience.NextGreeting();
            return true;
        }

        internal void ClearGreeting() => audience?.Clear();
        void LateUpdate()
        {
            if(act==null)return;
            var cam=ride.followCamera;
            act.Sample(elapsed,cam);
            audience.Pose(elapsed,act.Approach(elapsed),act.GuestPosition);
            if(act.ShowWelcome(elapsed))audience.ReactionShot(cam,act.GuestPosition);
            elapsed+=Time.deltaTime;
            if(elapsed<act.Duration)return;
            var boss=performer;
            Cancel();
            boss.FinishStationDefeat();
        }

        internal void Cancel()
        {
            ClearGreeting();
            act?.End();act=null;performer=null;
        }
        void OnDestroy(){Cancel();if(water)Destroy(water);}
    }
}
