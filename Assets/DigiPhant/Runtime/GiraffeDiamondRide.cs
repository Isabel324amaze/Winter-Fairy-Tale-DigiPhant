using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using WinterFairyTale;

namespace DigiPhant
{
    // Sample after train motion (controller) and after the two riders' final neck poses.
    [DefaultExecutionOrder(210)]
    public sealed class GiraffeDiamondRide : MonoBehaviour
    {
        [Min(.02f)] public float pickupMargin = .43f;
        public bool Playing { get; private set; }
        readonly GiraffeSeatedIdle[] riders = new GiraffeSeatedIdle[2];
        readonly Vector3[] previousMouth = new Vector3[2];
        readonly bool[] hadPalm = new bool[2];
        readonly Dictionary<CollectibleDiamond, Vector3> original = new();
        readonly Dictionary<CollectibleDiamond, float> radii = new();
        DigiPhantController controls;
        DigiPhantLocomotion ride;
        const int GemsPerTurn = 6;
        readonly List<CollectibleDiamond> sequence = new();
        readonly Dictionary<GameObject, int> originalLayers = new();
        Camera overlay;
        int baseMask, activeTurn = -1;
        readonly List<Vector2> lanes = new();
        readonly List<float> turnStarts = new();
        float seatOffset;
        DiamondSparkleFX sparkle;
        bool ending;
        int enrolled;
        int PlayerIndex(int turn)
        {
            int bound = enrolled;
            if (bound == 2) return 0;
            if (bound == 4) return 1;
            return turn % 2;
        }

        internal void Begin(DigiPhantController controller, DigiPhantLocomotion locomotion,
                            GiraffeSeatedIdle first, GiraffeSeatedIdle second)
        {
            if (Playing || !locomotion.Initialise()) return;
            controls = controller;
            ride = locomotion;
            enrolled = controls.BoundGiraffes;
            ride.ResetPosition();
            bool firstOnRight = Vector3.Dot(first.Mouth - second.Mouth, ride.travelRoot.right) > 0;
            riders[0] = firstOnRight ? first : second;
            riders[1] = firstOnRight ? second : first;
            seatOffset = Vector3.Dot((first.Mouth + second.Mouth) * .5f - ride.travelRoot.position,
                                     ride.travelRoot.forward);
            PlaceDiamonds();
            Playing = true;
            ride.CollectionCamera = true;
            EnableForeground();
            ride.UpdateRailCamera();
            if (controls.GiraffeOnlyTest)
                ride.StartManualRailDrive();
            else
            {
                ride.Rhythm.SetKeyboard(false);
                ride.Rhythm.StartRound();
            }
        }

        void PlaceDiamonds()
        {
            var track = ride.railTrack;
            var reaches = new Vector3[2];
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? 1 : -1;
                Vector3 point = riders[i].SampleReach(side);
                float s = track.NearestS(point, ride.RailDistance);
                track.Evaluate(s, out var center, out var rotation);
                reaches[i] = Quaternion.Inverse(rotation) * (point-center);
                hadPalm[i] = false;
            }
            foreach (var gem in DiamondCollection.All)
                if (gem && gem.visual) sequence.Add(gem);
            sequence.Sort((a,b) => a.trackS.CompareTo(b.trackS));
            float first = ride.RailDistance + 3f, last = track.SampledLength - 3f;
            if (ride.Shop) ride.Shop.GetCollectionLanes(first, last, lanes);
            else lanes.Add(new Vector2(first, last));
            float[] distances = LayOutPickups();
            int laneIndex = 0;
            for (int i = 0; i < sequence.Count; i++)
            {
                var gem = sequence[i];
                original.Add(gem, gem.transform.position);
                gem.mouthPickupOnly = true;
                gem.gameObject.SetActive(false);
                if (enrolled == 0 || lanes.Count == 0) continue;
                float s = distances[i];
                while (laneIndex + 1 < lanes.Count && s > lanes[laneIndex].y) laneIndex++;
                float difficulty = Mathf.Clamp01(laneIndex / (float)Mathf.Max(1, lanes.Count - 2));
                float radius = Mathf.Abs(gem.visual.lossyScale.x) + pickupMargin * Mathf.Lerp(1.30f, .95f, difficulty);
                radii.Add(gem, radius);
                int turn = i / GemsPerTurn;
                int player = PlayerIndex(turn);
                if (i % GemsPerTurn == 0) turnStarts.Add(i == 0 ? s - 2f : (distances[i - 1] + s) * .5f);
                track.Evaluate(s, out var center, out var rotation);
                Vector3 reach = reaches[player];
                reach.x += (player == 0 ? 1 : -1) * radius * Mathf.Lerp(.32f, .52f, difficulty);
                reach.y += Mathf.Lerp(.025f, .085f, difficulty) * Mathf.Sin(s);
                reach.z = 0;
                gem.transform.position = center + rotation * reach;
            }
            sparkle = FindAnyObjectByType<DiamondSparkleFX>();

        }

        float[] LayOutPickups()
        {
            var distances = new float[sequence.Count];
            int totalValue = 0;
            foreach (var gem in sequence) totalValue += gem.value;
            // Give successive approaches larger budgets. Reserve a small final
            // stretch after the last boss for the end-of-ride collection score.
            int approaches = lanes.Count - 1;
            float totalWeight = approaches + .16f * approaches * (approaches - 1) + .24f;
            float weight = 0;
            int placedValue = 0, first = 0;
            for (int lane = 0; lane < lanes.Count; lane++)
            {
                weight += lane == approaches ? .24f : 1f + .32f * lane;
                int target = lane == approaches ? totalValue : Mathf.RoundToInt(totalValue * weight / totalWeight);
                int end = first, previousValue = placedValue;
                // Switch sides between complete groups, never halfway through a station stop.
                while (end < sequence.Count && placedValue < target)
                {
                    int nextGroup = Mathf.Min(end + GemsPerTurn, sequence.Count);
                    int groupValue = 0;
                    for (int i = end; i < nextGroup; i++) groupValue += sequence[i].value;
                    if (end > first && placedValue + groupValue - target > target - placedValue) break;
                    placedValue += groupValue;
                    end = nextGroup;
                }
                if (ride.Shop) ride.Shop.SetCollectionBudget(lanes[lane], placedValue - previousValue);
                float difficulty = Mathf.Clamp01(lane / (float)Mathf.Max(1, approaches - 1));
                for (int i = first; i < end; i++)
                {
                    // Tight clusters in the first stretch reward one sustained lean.
                    float groupCentre = .5f - (i % GemsPerTurn) / (GemsPerTurn - 1f);
                    float rank = i - first + .5f + groupCentre * Mathf.Lerp(3.8f, .65f, difficulty);
                    distances[i] = Mathf.Lerp(lanes[lane].x, lanes[lane].y, rank / (end - first));
                }
                first = end;
            }
            return distances;
        }

        int CollectionTurn(float distance)
        {
            if (turnStarts.Count == 0 || controls.AtWaterStation) return -1;
            foreach (var lane in lanes)
            {
                if (distance < lane.x) break;
                if (distance > lane.y) continue;
                int index = turnStarts.BinarySearch(distance);
                return index >= 0 ? index : Mathf.Max(0, ~index - 1);
            }
            return -1;
        }

        void ShowTurn(int turn)
        {
            if (activeTurn == turn) return;
            if (sparkle)
            {
                sparkle.glow?.Clear();
                sparkle.twinkle?.Clear();
                sparkle.twinkleReward?.Clear();
            }
            if (activeTurn >= 0) SetGroupVisible(activeTurn, false);
            activeTurn = turn;
            if (turn >= 0) SetGroupVisible(turn, true);
        }

        void SetGroupVisible(int turn, bool visible)
        {
            int end = Mathf.Min((turn+1)*GemsPerTurn, sequence.Count);
            for (int i=turn*GemsPerTurn; i<end; i++)
                sequence[i].gameObject.SetActive(visible && !sequence[i].collected);
        }

        void Foreground(Transform root, int layer)
        {
            if (!root) return;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                if (originalLayers.TryAdd(renderer.gameObject, renderer.gameObject.layer))
                    renderer.gameObject.layer = layer;
        }

        void EnableForeground()
        {
            var camera = ride.followCamera;
            int layer = LayerMask.NameToLayer("RideForeground");
            var stack = camera.GetUniversalAdditionalCameraData().cameraStack;
            if (layer < 0 || stack == null) return;
            Foreground(ride.travelRoot, layer);
            foreach (var rider in riders) Foreground(rider.transform, layer);
            foreach (var gem in sequence) Foreground(gem.transform, layer);
            if (sparkle) Foreground(sparkle.transform, layer);
            foreach (var boss in ride.bossStations.bosses)
                if (boss) Foreground(boss.cuteForm, layer);
            baseMask = camera.cullingMask;
            overlay = new GameObject("Ride foreground camera").AddComponent<Camera>();
            overlay.transform.SetParent(camera.transform, false);
            overlay.CopyFrom(camera);
            overlay.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            overlay.GetUniversalAdditionalCameraData().renderType = CameraRenderType.Overlay;
            overlay.cullingMask = 1 << layer;
            overlay.useOcclusionCulling = false;
            camera.cullingMask &= ~overlay.cullingMask;
            stack.Add(overlay);
        }

        void LateUpdate()
        {
            if (!Playing) return;
            if (ending && ride.CurrentSpeed == 0) { EndRide(); return; }
            int turn = CollectionTurn(ride.RailDistance + seatOffset);
            if (enrolled != 0) ShowTurn(turn);
            if (overlay)
            {
                // Station cameras show the wheels and rails together, with the same lens and depth buffer.
                bool rideView=!controls.AtWaterStation;
                if(overlay.enabled!=rideView){
                    overlay.enabled=rideView;
                    if(rideView)ride.followCamera.cullingMask &= ~overlay.cullingMask;
                    else ride.followCamera.cullingMask |= overlay.cullingMask;
                }
                overlay.fieldOfView = ride.followCamera.fieldOfView;
                overlay.nearClipPlane = ride.followCamera.nearClipPlane;
            }
            for (int i=0; i<2; i++)
            {
                if ((enrolled & (2 << i)) == 0) continue;
                Vector2 palm = controls.AtWaterStation ? Vector2.zero : controls.Palm(i);
                float sign = i == 0 ? 1f : -1f;
                // 0.1 of full lean keeps both muzzles on their side, even with idle motion.
                riders[i].PalmTarget = new Vector2(sign * Mathf.Max(-.10f, sign*palm.x), palm.y);
                Vector3 mouth = riders[i].Mouth;
                bool canPickUp = controls.FreshPalm(i) && palm.sqrMagnitude > .1f;
                if (turn >= 0 && i == PlayerIndex(turn) && canPickUp)
                {
                    Vector3 from = hadPalm[i] ? previousMouth[i] : mouth;
                    for (int g=turn*GemsPerTurn; g<Mathf.Min(sequence.Count,(turn+1)*GemsPerTurn); g++)
                    {
                        var gem = sequence[g];
                        if (gem.collected || !gem.isActiveAndEnabled) continue;
                        Vector3 point = gem.visual.position;
                        Vector3 travel = mouth-from;
                        float t = travel.sqrMagnitude > .000001f
                            ? Mathf.Clamp01(Vector3.Dot(point-from, travel)/travel.sqrMagnitude) : 0f;
                        if ((point-(from+travel*t)).sqrMagnitude <= radii[gem]*radii[gem]) gem.Collect();
                    }
                }
                hadPalm[i] = canPickUp;
                previousMouth[i] = mouth;
            }
        }

        internal string CollectorTurn => Playing && enrolled!=0 && activeTurn>=0
            ? (PlayerIndex(activeTurn)==0 ? "P2 · Right" : "P3 · Left") : null;

        void OnGUI()
        {
            if (!Playing || controls.AtWaterStation || (ride.Rhythm && ride.Rhythm.Playing) || Event.current.type!=EventType.Repaint) return;
            Rect safe=Screen.safeArea;
            float h=GestureBeatLane.Height,w=Mathf.Min(122*h/102,safe.width*.30f);
            var box=new Rect(safe.xMax-w-10,Screen.height-safe.yMax+7,w,h);
            var colour=GUI.color;
            GUI.color=new Color(.18f,.12f,.21f,.48f);GUI.DrawTexture(box,Texture2D.whiteTexture);
            GUI.color=colour;RidePickupCounter.Draw(box,CollectorTurn);
        }

        internal void BrakeAndEnd()
        {
            ending = true;
            ride.RequestRailStop();
            if (ride.CurrentSpeed == 0) EndRide();
        }

        internal void EndRide()
        {
            if (!Playing) return;
            ending = false;
            Playing = false;
            foreach (var entry in original)
                if (entry.Key)
                {
                    entry.Key.transform.position = entry.Value;
                    entry.Key.mouthPickupOnly = false;
                }
            ride.CollectionCamera = false;
            if (overlay)
            {
                ride.followCamera.GetUniversalAdditionalCameraData().cameraStack.Remove(overlay);
                ride.followCamera.cullingMask = baseMask;
                overlay.enabled = false;
                Destroy(overlay.gameObject);
            }
            foreach (var item in originalLayers) if (item.Key) item.Key.layer = item.Value;
            originalLayers.Clear();
            sequence.Clear();
            lanes.Clear();
            turnStarts.Clear();
            activeTurn = -1;
            original.Clear();
            radii.Clear();
            foreach (var rider in riders) if (rider) rider.PalmTarget = Vector2.zero;
            if (ride && controls && controls.isActiveAndEnabled)
            {
                ride.ResetPosition();

            }
        }

        void OnDisable() => EndRide();
    }
}
