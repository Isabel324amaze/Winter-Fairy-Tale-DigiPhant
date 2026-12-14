using System.Collections.Generic;
using RoyalRiderModeling;
using UnityEngine;
using UnityEngine.SceneManagement;
using WinterFairyTale;

namespace DigiPhant
{
    [DefaultExecutionOrder(350)]
    internal sealed class ElephantBoarding : MonoBehaviour
    {
        internal bool Complete { get; private set; }
        internal BossActor Passenger { get; private set; }
        internal Transform Standing => standing;   // WFT: the real-kitchen coal fight hides it while its own elephant stands in
        DigiPhantLocomotion ride;
        Transform standing;
        EndingSequence.ElephantRig rig;
        readonly List<Renderer> hidden = new();
        Vector3 start, floor, seat;
        PalaceStationWalk walkPath;
        Quaternion initialFacing;
        float elapsed, previousDistance, fade, savedFov, savedNear;
        const int TurnSteps = 5;
        const float SoleClearance = .0055f;
        int travelSteps;
        PlantedLeg left, right;
        bool follow, passengerSeated;
        float victoryAge;
        bool rideGuideShown;
        CoalBoardingWalk passengerWalk;
        float FinishTime => 2.25f + .76f + passengerWalk.WalkTime + 1.5f;

        internal static void BeginIn(Scene scene)
        {
            var ride = FindAnyObjectByType<DigiPhantLocomotion>();
            var ending = FindAnyObjectByType<EndingSequence>();
            if (!ride || ride.gameObject.scene!=scene || !ride.followCamera || !ride.bossStations ||
                !ending || !ending.standingElephantPrefab || !ride.Initialise() || ride.departure) return;
            var coal = ride.bossStations.bosses.Find(b => b && b.bossId=="coal");
            var rider = ride.travelRoot.Find("Circus Elephant");
            if (!coal || !rider) return;
            if (!KitchenFight.HasBoardingPlatform(scene))
            {
                var station = Resources.Load<GameObject>("PalaceHalt/Station");
                if (station) Instantiate(station);
            }
            var cut = ride.gameObject.AddComponent<ElephantBoarding>();
            ride.departure=cut;
            cut.Passenger=coal;
            cut.ride=ride;
            cut.follow=ride.followElephant;
            cut.savedFov=ride.followCamera.fieldOfView;
            cut.savedNear=ride.followCamera.nearClipPlane;
            ride.followElephant=false;
            ride.StopMotion();
            foreach (var r in rider.GetComponentsInChildren<Renderer>())
                if (r.enabled) { r.enabled=false; cut.hidden.Add(r); }

            cut.standing=Instantiate(ending.standingElephantPrefab).transform;
            cut.standing.name="Elephant walking to the train";
            cut.standing.localScale=Vector3.one*ending.elephantScale;
            cut.standing.rotation=Quaternion.identity;
            cut.rig=new EndingSequence.ElephantRig(cut.standing);
            cut.floor=coal.transform.position;
            cut.seat=rider.position;
            cut.start=cut.floor+new Vector3(.40f,0,2.04f);
            const float lane = -.74f;
            var platformStop = new Vector3(lane, cut.floor.y, PalaceStation.Threshold + .68f);
            var door = new Vector3(lane, cut.floor.y, PalaceStation.Threshold);
            cut.walkPath = new PalaceStationWalk(cut.start, door, platformStop);
            cut.initialFacing=Quaternion.LookRotation((cut.floor-cut.start).normalized);
            cut.travelSteps = Mathf.Max(2, Mathf.CeilToInt(cut.walkPath.Length / .14f));
            cut.left = new PlantedLeg(cut.standing, "l_");
            cut.right = new PlantedLeg(cut.standing, "r_");
            cut.passengerWalk=new CoalBoardingWalk(coal,ride.bossStations.seats[0],
                new Vector3(.94f, cut.floor.y, PalaceStation.Threshold + .75f));
            coal.BeginBoardingWalk();
            cut.Pose(0,.016f);
        }

        void LateUpdate()
        {
            if (Complete || !ride || GestureGuide.Active) return;
            float dt=Mathf.Min(.06f,Time.deltaTime);
            if(passengerSeated)
            {
                victoryAge+=Time.deltaTime;
                if(victoryAge>=BossRideNotice.VictorySeconds) Complete=true;
                return;
            }
            elapsed+=dt;
            // Use the existing friend transformation and seat assignment at this story beat.
            if (elapsed>=1.55f && !Passenger.IsDefeated)
            {
                elapsed=1.55f;
                BossBattle.Begin(this, Passenger);
                return;
            }
            if (Passenger.IsDefeated && !rideGuideShown && elapsed>=2.2f)
            {
                rideGuideShown=true;
                GestureGuide.Open(this,GestureGuide.Chapter.Ride);
                return;
            }
            if (Passenger.IsDefeated) passengerWalk.Pose(Mathf.Max(0,elapsed-2.25f));
            Pose(elapsed,dt);
            if (elapsed>=FinishTime && Passenger.IsDefeated)
            {
                passengerWalk.SeatAfterFade();
                passengerSeated=true; fade=0;
                Restore(); ride.UpdateRailCamera();
            }
        }

        void Pose(float t,float dt)
        {
            int total = TurnSteps + travelSteps;
            float cycle = Mathf.Clamp01((t - 2.85f) / (FinishTime - 3.58f)) * (total + 1);
            int step = Mathf.Min(Mathf.FloorToInt(cycle), total);
            float u = Mathf.Clamp01(cycle - step);
            PathPose(cycle, out Vector3 ground, out Quaternion facing);
            float distance = Vector3.Distance(start, ground);
            float speed = Mathf.Abs(distance - previousDistance) / Mathf.Max(.001f, dt);
            previousDistance = distance;
            float lift = Mathf.Sin(u * Mathf.PI);
            standing.SetPositionAndRotation(ground + Vector3.up * (SoleClearance + .007f * lift * lift), facing);
            rig.Apply(t, speed, cycle * Mathf.PI, 0, 0, dt);
            PlaceFoot(left, (step & 1) == 0, step, u);
            PlaceFoot(right, (step & 1) != 0, step, u);

            var cam=ride.followCamera;cam.nearClipPlane=.045f;
            Vector3 coal=t<2.25f?floor:passengerWalk.Position;
            // Let the characters clear the doorway while the camera looks through it from inside.
            float pan=Mathf.SmoothStep(0,1,Mathf.InverseLerp(2.7f,7.7f,t));
            float approach=Mathf.SmoothStep(0,1,Mathf.InverseLerp(5.5f,FinishTime-.7f,t));
            Vector3 first=floor+new Vector3(-1.51f,1.31f,-2.56f);
            Vector3 behind=new Vector3(-4.04f,3.76f,-132.52f);
            Vector3 doorway=new Vector3(.10f,3.92f,-128.15f);
            Vector3 threshold=new Vector3(.08f,4.00f,-127.05f);
            Vector3 last=Vector3.Lerp(doorway,threshold,approach);
            Vector3 lens=Vector3.Lerp(Vector3.Lerp(first,behind,pan),Vector3.Lerp(behind,last,pan),pan);
            Vector3 pair=Vector3.Lerp(coal+Vector3.up*.40f,ground+Vector3.up*.80f,.54f);
            Vector3 throughDoor=Vector3.Lerp(pair,seat+Vector3.up*.39f,.17f+.07f*approach);
            Vector3 aim=Vector3.Lerp(coal+Vector3.up*.67f,throughDoor,pan);
            cam.fieldOfView=Mathf.Lerp(51,59,pan);
            cam.transform.SetPositionAndRotation(lens,Quaternion.LookRotation(aim-lens));
            fade=Mathf.Max(1-Mathf.Clamp01(t/.32f),Mathf.InverseLerp(FinishTime-.55f,FinishTime-.06f,t));
        }

        void PathPose(float step, out Vector3 position, out Quaternion facing)
        {
            float distance = walkPath.Length * Mathf.Clamp01((step - TurnSteps) / travelSteps);
            position = walkPath.At(distance);
            Quaternion walkFacing = Quaternion.LookRotation(walkPath.Direction(distance));
            facing = Quaternion.Slerp(initialFacing, walkFacing, Mathf.Clamp01(step / TurnSteps));
        }

        void PlaceFoot(PlantedLeg leg, bool swinging, int step, float u)
        {
            PathPose(swinging ? step - 1 : step, out var from, out var fromFacing);
            PathPose(swinging ? step + 1 : step, out var to, out var toFacing);
            float blend = Mathf.SmoothStep(0, 1, u);
            Vector3 target = Vector3.Lerp(from + fromFacing * leg.offset, to + toFacing * leg.offset, blend);
            float arc = swinging ? Mathf.Sin(u * Mathf.PI) : 0f;
            target.y = PalaceStation.Ground(target) + SoleClearance + .047f * arc * arc;
            leg.Solve(target, Quaternion.Slerp(fromFacing, toFacing, blend), standing.rotation);
        }

        sealed class PlantedLeg
        {
            readonly Transform hip, knee, foot;
            readonly Vector3 kneePole;
            readonly Quaternion footRest;
            readonly float thigh, shin;
            public readonly Vector3 offset;

            public PlantedLeg(Transform root, string side)
            {
                foreach (var bone in root.GetComponentsInChildren<Transform>(true))
                {
                    if (bone.name == "elephant_" + side + "Femur_bone") hip = bone;
                    if (bone.name == "elephant_" + side + "Tibia_bone") knee = bone;
                    if (bone.name == "elephant_" + side + "Toe_bone") foot = bone;
                }
                offset = Quaternion.Inverse(root.rotation) * (foot.position - root.position);
                footRest = Quaternion.Inverse(root.rotation) * foot.rotation;
                thigh = Vector3.Distance(hip.position, knee.position);
                shin = Vector3.Distance(knee.position, foot.position);
                kneePole = root.InverseTransformDirection(Vector3.ProjectOnPlane(knee.position - hip.position, foot.position - hip.position).normalized);
            }

            public void Solve(Vector3 target, Quaternion soleFacing, Quaternion bodyFacing)
            {
                Vector3 reach = target - hip.position;
                Vector3 axis = reach.normalized;
                float length = Mathf.Clamp(reach.magnitude, Mathf.Abs(thigh - shin) + .0001f, thigh + shin - .0001f);
                float along = (thigh * thigh - shin * shin + length * length) / (2 * length);
                Vector3 bend = Vector3.ProjectOnPlane(bodyFacing * kneePole, axis).normalized;
                Vector3 upper = axis * along + bend * Mathf.Sqrt(Mathf.Max(0, thigh * thigh - along * along));
                hip.rotation = Quaternion.FromToRotation(knee.position - hip.position, upper) * hip.rotation;
                knee.rotation = Quaternion.FromToRotation(foot.position - knee.position, target - knee.position) * knee.rotation;
                foot.rotation = soleFacing * footRest;
            }
        }

        void OnGUI()
        {
            if (Complete) return;
            if(passengerSeated){BossRideNotice.Draw(Passenger.bossId,true,victoryAge);return;}
            if(fade<=0)return;
            int oldDepth=GUI.depth; Color old=GUI.color;
            GUI.depth=-200;GUI.color=new Color(1,1,1,fade);
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.blackTexture);
            GUI.color=old;GUI.depth=oldDepth;
        }

        void Restore()
        {
            foreach(var r in hidden) if(r) r.enabled=true;
            hidden.Clear();
            if (standing) Destroy(standing.gameObject);
            if (!ride || !ride.followCamera) return;
            ride.followElephant=follow;
            ride.followCamera.fieldOfView=savedFov;ride.followCamera.nearClipPlane=savedNear;
            if (Complete) ride.UpdateRailCamera();
        }
        void OnDestroy(){if (!Complete && !passengerSeated){passengerWalk?.Remove();Restore();}}
    }
}
