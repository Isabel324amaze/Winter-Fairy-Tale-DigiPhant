using System;
using System.Collections.Generic;
using UnityEngine;
using WinterFairyTale;

namespace DigiPhant
{
    [DefaultExecutionOrder(-1000)]
    public sealed partial class RideWaterShop : MonoBehaviour
    {
        enum Phase { Riding, Shopping, Dispensing, Transfer, Encounter, Victory, Departing }
        sealed class Station
        {
            public Transform machine;
            public BossActor boss;
            public float shopS, bossS;
            public int collectionBudget;
            public Bounds bossBounds;
        }

        readonly List<Station> stops = new();
        DigiPhantLocomotion ride;
        WaterShopPanel panel;
        StationBossPerformance performance;
        Phase phase;
        bool explainedShelves;
        int index, candidate;
        float lastSample, dispenseTime;
        readonly PlayerGestureConfirmation[] confirmations = new PlayerGestureConfirmation[3];
        internal int ConfirmedNumber(int player, float now) => confirmations[player].Confirmed(now);
        internal void ResetConfirmation(int player) => confirmations[player] = default;
        // AgreeingPlayers (or everyone, if fewer are here) hold the same shelf move together for HoldSeconds, so one
        // stray movement cannot buy a bucket. Lowering the arms for ReleaseSeconds lets the same shelf be bought again.
        internal const float HoldSeconds = 1f, ReleaseSeconds = .20f, DispenseSeconds = 1.55f;
        // A player the camera briefly loses keeps their place in the hold for this long. Lowering the arms in view
        // still ends the hold after the usual short flicker allowance.
        internal const float LostGrace = 1.5f;
        internal const int AgreeingPlayers = 2;
        int Needed => Mathf.Min(AgreeingPlayers, (expectedPlayers & 1) + ((expectedPlayers >> 1) & 1) + ((expectedPlayers >> 2) & 1));
        int expectedPlayers = 7;
        internal bool AcceptsNumber => !GestureGuide.Active && phase == Phase.Shopping && panelBlend > .70f;
        internal int Candidate => Time.realtimeSinceStartup - lastSample <= .24f ? candidate : 0;
        internal float HoldProgress
        {
            get
            {
                // the group's progress: the holds of the players furthest along on the shelf being chosen, as many as are needed
                var holds = new System.Collections.Generic.List<float>(3);
                for (int player = 0; player < 3; player++)
                    if ((expectedPlayers & (1 << player)) != 0 && (candidate == 0 || confirmations[player].Recent(lastSample, LostGrace) == candidate))
                        holds.Add(confirmations[player].Progress(lastSample, HoldSeconds, LostGrace));
                holds.Sort((a, b) => b.CompareTo(a));
                int needed = Mathf.Max(1, Needed);
                float progress = 0;
                for (int i = 0; i < needed && i < holds.Count; i++) progress += holds[i];
                return progress / needed;
            }
        }
        internal float DispenseProgress => Mathf.Clamp01(dispenseTime / DispenseSeconds);
        internal int RequiredLitres => Current?.boss.waterRequired ?? 0;

        int waitForNewNumber;
        readonly float[] shelfReleasedAt = new float[3];
        float departureAt = float.PositiveInfinity;
        internal bool WaitingForAnotherShelf => !float.IsPositiveInfinity(departureAt);

        void ResetShelfInput()
        {
            candidate = 0;
            lastSample = float.NegativeInfinity;
            System.Array.Clear(confirmations, 0, confirmations.Length);
        }

        /// <param name="expected">TDF: the players whose agreement is needed (bound and in view), as bits.</param>
        internal void ObserveNumbers(int[] digits, int tracked, int expected, float now)
        {
            if (!AcceptsNumber || digits == null || digits.Length != 3) return;
            candidate = 0;
            expectedPlayers = expected;
            bool allReleased = true;
            for (int player = 0; player < 3; player++)
            {
                int digit = digits[player];
                bool present = (tracked & (1 << player)) != 0;
                bool released = waitForNewNumber == 0;
                if (!released)
                {
                    if (shelfReleasedAt[player] < 0 || now - shelfReleasedAt[player] < ReleaseSeconds)
                    {
                        if (!present || digit == waitForNewNumber) shelfReleasedAt[player] = -1;
                        else if (shelfReleasedAt[player] < 0) shelfReleasedAt[player] = now;
                    }
                    released = shelfReleasedAt[player] >= 0 && now - shelfReleasedAt[player] >= ReleaseSeconds;
                    if ((expected & (1 << player)) != 0) allReleased &= released;
                }
                if (present && digit >= 1 && digit <= 4 && (digit != waitForNewNumber || released))
                    confirmations[player].Observe(digit, now, HoldSeconds, LostGrace);
                else if (present && digit == 0)
                    confirmations[player].Lowered(now);
                // not in view this frame: their hold carries on for LostGrace
            }
            lastSample = now;
            if (allReleased) waitForNewNumber = 0;
            // Enough players agree: at least AgreeingPlayers (or everyone here) have held the most-shown shelf and still show it.
            int chosen = GroupChoice.Decide(confirmations, expected, Needed, now, LostGrace, out candidate);
            if (chosen != 0 && chosen != waitForNewNumber)
                Exchange(chosen - 1);
        }
        Vector3 lens, returnLens;
        Quaternion returnRotation;
        float returnTime;
        Quaternion rotation;
        bool framing;
        float panelBlend;
        bool warned;
        float warningAge = BossRideNotice.WarningSeconds, victoryAge, exitS;
        Vector3 encounterView;
        readonly RaycastHit[] obstacles = new RaycastHit[40];

        Station Current => index < stops.Count ? stops[index] : null;
        public bool HandlingStop => phase != Phase.Riding;
        internal float PassengerMotionWeight { get; private set; } = 1f;
        internal bool Transferring => phase == Phase.Transfer || phase == Phase.Departing;
        internal float NextLimit => Current == null ? float.PositiveInfinity :
            phase == Phase.Departing ? exitS : phase == Phase.Riding || phase == Phase.Shopping ? Current.shopS : Current.bossS;

        internal void Bind(DigiPhantLocomotion locomotion, Transform machines)
        {
            ride = locomotion;
            foreach (var boss in ride.bossStations.bosses)
            {
                if (!boss) continue;
                Transform machine = null;
                foreach (Transform child in machines)
                    if (string.Equals(child.name, "RRM_VendingMachine_" + boss.bossId, StringComparison.OrdinalIgnoreCase))
                        machine = child;
                if (!machine) continue;
                float bossS = StationProjection(boss.transform.position, boss);
                float shopS = Mathf.Min(StationProjection(machine.position, boss) - 1.4f, bossS - 3.0f);
                stops.Add(new Station { machine = machine, boss = boss, shopS = shopS, bossS = bossS });
                boss.vendingEncounterStop = bossS;
            }
            stops.Sort((a,b) => a.shopS.CompareTo(b.shopS));
            for (int i = 0; i < stops.Count; i++) stops[i].boss.waterRequired = Mathf.Min(50, 30 + 10 * i);
            performance=gameObject.AddComponent<StationBossPerformance>();
            performance.Bind(ride);
            foreach(var stop in stops){
                stop.boss.PresentStationDefeat=StartPresentation;
                stop.boss.CancelStationDefeat=performance.Cancel;
            }
            panel = new WaterShopPanel();
            ResetStops(ride.RailDistance);
        }

        bool StartPresentation(BossActor boss){
            if(Current?.boss!=boss || (phase!=Phase.Encounter && phase!=Phase.Transfer))return false;
            return performance.Begin(boss);
        }

        internal void GetCollectionLanes(float first, float last, List<Vector2> lanes)
        {
            const float clear = 5f;
            foreach (var boss in ride.bossStations.bosses)
                if (boss && boss.bossId == "coal") first = Mathf.Max(first, boss.stationEnd + clear);
            foreach (var stop in stops)
            {
                float end = Mathf.Min(stop.shopS, stop.boss.stationStart) - clear;
                if (end > first) lanes.Add(new Vector2(first, Mathf.Min(end, last)));
                first = Mathf.Max(first, Mathf.Max(stop.boss.stationEnd, stop.bossS + 5f) + clear);
            }
            if (first < last) lanes.Add(new Vector2(first, last));
        }

        internal void SetCollectionBudget(Vector2 lane, int value)
        {
            // A lane ends at the five-metre boundary before its own shop.
            foreach (var stop in stops)
                if (Mathf.Abs(Mathf.Min(stop.shopS, stop.boss.stationStart) - 5f - lane.y) < .1f)
                    stop.collectionBudget = value;
        }

        float StationProjection(Vector3 point, BossActor boss)
        {
            var track = ride.railTrack;
            float best = float.PositiveInfinity, result = boss.StopS;
            int lo = Mathf.Clamp(Mathf.FloorToInt((boss.stationStart - 12) / track.spacing),0,track.points.Count-2);
            int hi = Mathf.Clamp(Mathf.CeilToInt((boss.stationEnd + 5) / track.spacing),lo,track.points.Count-2);
            for (int i=lo; i<=hi; i++)
            {
                Vector3 a=track.points[i], edge=track.points[i+1]-a;
                float t=Mathf.Clamp01(Vector3.Dot(point-a, edge)/Mathf.Max(.00001f, edge.sqrMagnitude));
                float error=(point-a-edge*t).sqrMagnitude;
                if (error < best) { best=error; result=(i+t)*track.spacing; }
            }
            return result;
        }

        internal void ResetStops(float s)
        {
            DiamondCollection.BeginCollectionLeg();
            PassengerMotionWeight = 1f;
            departureAt = float.PositiveInfinity;
            phase=Phase.Riding; framing=false; panelBlend=0; index=0; waitForNewNumber=0; warned=false; warningAge=BossRideNotice.WarningSeconds;
            while (Current!=null && Current.shopS < s-.04f) index++;
        }

        internal void Arrive(float from, float s)
        {
            if (Current==null) return;
            if (phase==Phase.Riding && !warned && s>=Current.shopS-33f) BossRideNotice.Prepare(Current.boss.bossId);
            if (phase==Phase.Riding && !warned && s>from && s>=Current.shopS-22f && s<Current.shopS-.012f)
            {
                warned=true;
                warningAge=0;
            }
            if (phase==Phase.Riding && from <= Current.shopS && s>=Current.shopS-.012f && s>from)
            {
                float budgetShare = Mathf.Lerp(.68f, .82f, index / (float)Mathf.Max(1, stops.Count - 1));
                int threshold = Mathf.CeilToInt(Current.collectionBudget * budgetShare);
                // Direct track rides can reach a machine without the giraffe layout.
                if (Current.collectionBudget == 0) threshold = 60 + 20 * index;
                DiamondCollection.OpenStation(threshold);
                departureAt = float.PositiveInfinity;
                phase=Phase.Shopping;
                ride.ParkRhythmAtShop();
                Current.bossBounds = new Bounds(Current.boss.transform.position + Vector3.up, Vector3.one);
                if (Current.boss.bossForm)
                    foreach (var renderer in Current.boss.bossForm.GetComponentsInChildren<Renderer>())
                        if (renderer is MeshRenderer || renderer is SkinnedMeshRenderer) Current.bossBounds.Encapsulate(renderer.bounds);
                if (Current.boss.StageFire) Current.bossBounds.Encapsulate(Current.boss.StageFire.StageBounds);
                encounterView=Vector3.zero;
                ResetShelfInput();
                panel.Open();
                if (!explainedShelves)
                {
                    explainedShelves=true;
                    GestureGuide.Open(this,GestureGuide.Chapter.Shop);
                }
            }
            else if (phase==Phase.Transfer && s>=Current.bossS-.012f)
            {
                phase=Phase.Encounter;
                BossBattle.Begin(this, Current.boss);
            }
            else if (phase==Phase.Encounter && Current.boss.IsSettled)
            {
                phase=Phase.Victory;
                victoryAge=0;
            }
            else if (phase==Phase.Departing && s>=exitS-.03f)
            {
                DiamondCollection.BeginCollectionLeg();
                phase=Phase.Riding; index++; warned=false; waitForNewNumber=0;
                warningAge=BossRideNotice.WarningSeconds;
            }
        }

        internal bool Exchange(int colour)
        {
            if (GestureGuide.Active || phase != Phase.Shopping || (uint)colour >= 4) return false;
            int previousLitres = DiamondCollection.StoredLitres;
            if (!DiamondCollection.TryBuyWater(colour)) return false;
            departureAt = float.PositiveInfinity;
            phase = Phase.Dispensing;
            dispenseTime = 0;
            panel.Sold(colour, DiamondCollection.StoredLitres - previousLitres);
            waitForNewNumber = colour + 1;
            for (int player = 0; player < 3; player++) shelfReleasedAt[player] = -1;
            return true;
        }

        internal void LeaveShop()
        {
            if (phase != Phase.Shopping || DiamondCollection.StoredLitres < RequiredLitres) return;
            DepartForBoss();
        }

        void DepartForBoss()
        {
            departureAt = float.PositiveInfinity;
            DiamondCollection.CloseStation();
            phase = Phase.Transfer;
        }

        internal void FrameCamera(Camera cam)
        {
            Vector3 targetLens=cam.transform.position;
            Quaternion targetRotation=cam.transform.rotation;
            // The shop overlay fades over the regular moving-train view. At the stop
            // the encounter camera eases out from this pose to frame both subjects.
            if (phase == Phase.Transfer)
            {
                lens = targetLens;
                rotation = targetRotation;
                return;
            }
            bool stageCamera=HandlingStop && phase!=Phase.Departing;
            if (!stageCamera && !framing)
            {
                lens=targetLens;rotation=targetRotation;
                return;
            }
            if (stageCamera)
            {
                framing=true;
                Vector3 aim;
                if (phase==Phase.Shopping || phase==Phase.Dispensing)
                {
                    var machine=Current.machine;
                    Vector3 face=machine.position+Vector3.up*1.05f;
                    Vector3 forward=Vector3.ProjectOnPlane(machine.forward,Vector3.up).normalized;
                    Vector3 right=Vector3.Cross(Vector3.up,-forward);
                    aim=face+right*1.9f;
                    targetLens=aim+forward*3.4f+Vector3.up*.25f;
                }
                else
                {
                    var train=ride.travelRoot;
                    Vector3 front=train.position+train.up*1.2f;
                    Vector3 rear=ride.railCameraRearAnchor ? ride.railCameraRearAnchor.position+train.up : front-train.forward*4.6f;
                    var bounds=Current.bossBounds;
                    aim=(Vector3.Lerp(front,rear,.48f)+bounds.center)*.5f;
                    Vector3 side=Vector3.ProjectOnPlane(bounds.center-front,Vector3.up).normalized;
                    Vector3 towards=Vector3.ProjectOnPlane(train.forward,Vector3.up).normalized-side*.48f+Vector3.up*.48f;
                    float span=Mathf.Max(Vector3.Distance(front,rear)+2f,Vector3.Distance(rear,bounds.center)+bounds.extents.magnitude+1.8f);
                    float tan=Mathf.Tan(cam.fieldOfView*Mathf.Deg2Rad*.5f);
                    float distance=Mathf.Max(6.5f, span*.70f/(tan*Mathf.Min(cam.aspect,1.65f)));
                    if(encounterView==Vector3.zero)
                        encounterView=SelectView(aim,towards,distance,front,rear,bounds.center);
                    targetLens=aim+encounterView*distance;
                }

                targetRotation=Quaternion.LookRotation(aim-targetLens,Vector3.up);
            }
            else
            {
                returnTime += Time.unscaledDeltaTime;
                float t=Mathf.SmoothStep(0,1,returnTime/.75f);
                cam.transform.SetPositionAndRotation(Vector3.Lerp(returnLens,targetLens,t),Quaternion.Slerp(returnRotation,targetRotation,t));
                if (returnTime>=.75f) framing=false;
                return;
            }
            float blend=1-Mathf.Exp(-4.5f*Mathf.Min(.1f,Time.unscaledDeltaTime));
            lens=Vector3.Lerp(lens,targetLens,blend);
            rotation=Quaternion.Slerp(rotation,targetRotation,blend);
            cam.transform.SetPositionAndRotation(lens,rotation);
        }

        Vector3 SelectView(Vector3 aim,Vector3 preferred,float distance,Vector3 front,Vector3 rear,Vector3 boss)
        {
            Vector3 best=preferred.normalized; int bestScore=-1;
            foreach (float angle in CameraAngles)
            {
                var dir=Quaternion.AngleAxis(angle,Vector3.up)*preferred.normalized;
                var eye=aim+dir*distance;
                int score=Visible(eye,front)+Visible(eye,rear)+Visible(eye,boss);
                if(score>bestScore){bestScore=score;best=dir;}
                if(score==3)break;
            }
            return best;
        }

        static readonly float[] CameraAngles={0,24,-24,48,-48,80,-80};
        int Visible(Vector3 eye,Vector3 target)
        {
            var ray=target-eye;
            int n=Physics.SphereCastNonAlloc(eye,.12f,ray.normalized,obstacles,Mathf.Max(0f,ray.magnitude-.3f),~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++){
                var t=obstacles[i].transform;
                if(!t.IsChildOf(ride.travelRoot) && !t.IsChildOf(Current.boss.transform))return 0;
            }
            return 1;
        }

        void Update()
        {
            if(performance)performance.ClearGreeting();
            // Settle the riders while the shop camera opens. Restore their response
            // as the camera returns to the track after the victory card.
            bool returning = phase == Phase.Riding || phase == Phase.Departing;
            PassengerMotionWeight = Mathf.MoveTowards(PassengerMotionWeight,
                returning ? 1f : 0f, Time.deltaTime / .35f);
            foreach (var boss in ride.bossStations.bosses)
                if (boss) boss.SeatedMotionWeight = phase==Phase.Encounter ? 0f : Mathf.Lerp(.30f, 1f, ride.PassengerMotionWeight);
            warningAge+=Time.deltaTime;
            if(phase==Phase.Victory && (victoryAge+=Time.deltaTime)>=BossRideNotice.VictorySeconds)
            {
                exitS=Mathf.Min(Current.bossS+5f,ride.railTrack.SampledLength);
                if(index+1<stops.Count)exitS=Mathf.Min(exitS,stops[index+1].shopS-.2f);
                phase=Phase.Departing;returnTime=0;returnLens=lens;returnRotation=rotation;
            }
            if (phase == Phase.Shopping && Time.unscaledTime >= departureAt)
            {
                // Let a gesture already in progress finish its hold before leaving.
                bool finishingHold = Candidate > 0 && DiamondCollection.Available >= DiamondCollection.ShelfPrice(Candidate - 1)
                    && Time.unscaledTime < departureAt + PlayerGestureConfirmation.Window;
                if (!finishingHold) DepartForBoss();
            }
            if (phase == Phase.Dispensing && (dispenseTime += Time.unscaledDeltaTime) >= DispenseSeconds)
            {
                if (DiamondCollection.CanContinueShopping)
                {
                    ResetShelfInput();
                    panel.Open();
                    phase = Phase.Shopping;
                    departureAt = Time.unscaledTime + 1.8f;
                }
                else DepartForBoss();
            }
            panel.UpdateDelivery(DispenseProgress, phase == Phase.Dispensing);
            panelBlend=Mathf.MoveTowards(panelBlend,(phase==Phase.Shopping || phase==Phase.Dispensing)?1f:0f,Time.unscaledDeltaTime/.65f);
        }

        void OnGUI()
        {
            if(GestureGuide.Active || BossBattle.Active)return;
            if(phase==Phase.Riding && Current!=null)BossRideNotice.Draw(Current.boss.bossId,false,warningAge);
            if(phase==Phase.Victory)BossRideNotice.Draw(Current.boss.bossId,true,victoryAge);
            if (panelBlend>0) panel.Draw(this,Mathf.SmoothStep(0,1,panelBlend),phase==Phase.Shopping && panelBlend>.70f);
            else if (phase==Phase.Transfer || phase==Phase.Encounter)
                WaterShopPanel.DrawInventory(RequiredLitres);
        }

        void OnDestroy()
        {
            if(performance)performance.Cancel();
            panel?.Dispose();
            foreach (var station in stops) if (station.boss) { station.boss.PresentStationDefeat=null; station.boss.CancelStationDefeat=null; station.boss.vendingEncounterStop=null; station.boss.waterRequired=0; }
        }
    }
}
