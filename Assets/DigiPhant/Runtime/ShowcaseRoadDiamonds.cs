using System.Collections.Generic;
using UnityEngine;
using WinterFairyTale;

namespace DigiPhant
{
    // The ride places its native six-gem turns at the seated animals' measured reach.
    // Fill the space between alternate pairs on outdoor stretches at that same reach.
    [DefaultExecutionOrder(211)]
    public sealed class ShowcaseRoadDiamonds : MonoBehaviour
    {
        const int TargetCount = 246;
        sealed class Gap
        {
            internal Turn turn;
            internal CollectibleDiamond template;
            internal float start, end;
            internal Vector3 startOffset, endOffset;
            internal int additions;
            internal float Spacing => (end - start) / (1 + additions);
        }
        sealed class Turn
        {
            internal readonly List<CollectibleDiamond> originals = new();
            internal readonly List<CollectibleDiamond> extras = new();
        }
        readonly List<Turn> turns = new();
        readonly List<CollectibleDiamond> blocked = new();
        DigiPhantLocomotion ride;
        DigiPhantController controls;
        readonly GiraffeSeatedIdle[] riders = new GiraffeSeatedIdle[2];
        Vector3 previous;
        int previousPlayer = -1;
        bool built;

        void Awake()
        {
            ride = GetComponent<DigiPhantLocomotion>();
            controls = GetComponent<DigiPhantController>();
        }

        static bool InMine(Vector3 p) => p.x >= 88 && p.x <= 148 && p.z >= 34 && p.z <= 106;

        bool OnPlatform(float s)
        {
            foreach (var section in ride.railTrack.sections)
                if ((section.kind == "station" || section.kind == "stop" || section.kind == "hidden") &&
                    s >= section.start - 5 && s <= section.end + 5) return true;
            return false;
        }

        void Build()
        {
            built = true;
            var gems = new List<CollectibleDiamond>(DiamondCollection.All);
            gems.RemoveAll(g => !g || !g.visual);
            gems.Sort((a,b) => a.trackS.CompareTo(b.trackS));
            var animals = FindObjectsByType<GiraffeSeatedIdle>(FindObjectsSortMode.None);
            System.Array.Sort(animals,(a,b) => (a.Mouth-ride.travelRoot.position).sqrMagnitude.CompareTo((b.Mouth-ride.travelRoot.position).sqrMagnitude));
            if (animals.Length < 2) return;
            bool firstRight = Vector3.Dot(animals[0].Mouth - animals[1].Mouth, ride.travelRoot.right) > 0;
            riders[0] = animals[firstRight ? 0 : 1];
            riders[1] = animals[firstRight ? 1 : 0];
            var track = ride.railTrack;
            var gaps = new List<Gap>();
            float lastS = -1f;
            Vector3 lastOffset = Vector3.zero;
            bool lastSafe = false;
            for (int i = 0; i < gems.Count; i++)
            {
                var gem = gems[i];
                if (i % 6 == 0) turns.Add(new Turn());
                var turn = turns[turns.Count - 1];
                turn.originals.Add(gem);
                Vector3 p = gem.transform.position;
                float s = track.NearestS(p, lastS);
                track.Evaluate(s, out var centre, out var frame);
                bool safe = !OnPlatform(s) && !InMine(p) && !InMine(centre);
                Vector3 offset = Quaternion.Inverse(frame) * (p-centre);
                if (!safe)
                {
                    gem.enabled = false;
                    gem.gameObject.SetActive(false);
                    blocked.Add(gem);
                }
                // Both ends must belong to the same giraffe's turn. Probe the whole arc
                // so interpolation on a bend cannot cut through the mine or a platform.
                if (safe && lastSafe && i % 6 != 0 && s > lastS + .7f && s-lastS < 20f)
                {
                    var gap = new Gap {turn = turn, start = lastS, end = s, startOffset = lastOffset,
                        endOffset = offset, template = gem.value <= gems[i-1].value ? gem : gems[i-1]};
                    bool clear = true;
                    int steps = Mathf.CeilToInt((s-lastS)/.25f);
                    for (int j=1; j<steps && clear; j++) clear = TryPosition(gap,j/(float)steps,out _);
                    if (clear) gaps.Add(gap);
                }
                lastSafe = safe;
                lastS = s;
                lastOffset = offset;
            }
            int needed = TargetCount - gems.Count + blocked.Count;
            for (int i=0; i<needed && gaps.Count>0; i++)
            {
                var widest = gaps[0];
                foreach (var gap in gaps) if (gap.Spacing > widest.Spacing) widest = gap;
                widest.additions++;
            }
            foreach (var gap in gaps)
                for (int j=1; j<=gap.additions; j++)
                {
                    float fraction = j/(gap.additions+1f);
                    if (!TryPosition(gap,fraction,out var position)) continue;
                    var template = gap.template;
                    var extra = Instantiate(template, position, template.transform.rotation, template.transform.parent);
                    extra.name = "Outdoor bonus diamond";
                    extra.value = 1;
                    extra.trackS = Mathf.Lerp(gap.start,gap.end,fraction);
                    extra.collected = false;
                    extra.mouthPickupOnly = true;
                    extra.gameObject.SetActive(false);
                    DiamondCollection.Register(extra);
                    gap.turn.extras.Add(extra);
                }
            DiamondCollection.SetPlayableRouteTotal(DiamondCollection.Total - blocked.Count);
        }

        bool TryPosition(Gap gap, float fraction, out Vector3 point)
        {
            float s = Mathf.Lerp(gap.start,gap.end,fraction);
            ride.railTrack.Evaluate(s,out var centre,out var frame);
            point = centre + frame * Vector3.Lerp(gap.startOffset,gap.endOffset,fraction);
            return !OnPlatform(s) && !InMine(centre) && !InMine(point);
        }

        void LateUpdate()
        {
            if (!controls || !controls.Collecting || controls.BoundGiraffes == 0) return;
            if (!built) Build();
            foreach (var gem in blocked)
                if (gem && gem.gameObject.activeSelf) gem.gameObject.SetActive(false);
            var collector = controls.DiamondRide;
            string role = collector.CollectorTurn;
            int player = role == null ? -1 : role.StartsWith("P2", System.StringComparison.Ordinal) ? 0 : 1;
            bool visible = player >= 0 && riders[player] && !controls.AtWaterStation;
            bool picking = visible && controls.FreshPalm(player) && controls.Palm(player).sqrMagnitude > .1f;
            Vector3 mouth = visible ? riders[player].Mouth : Vector3.zero;
            Vector3 start = picking && previousPlayer == player ? previous : mouth;
            Vector3 path = mouth - start;
            foreach (var turn in turns)
            {
                bool active = visible && turn.originals.Exists(g => g && g.isActiveAndEnabled);
                foreach (var gem in turn.extras)
                {
                    if (!gem || gem.collected) continue;
                    if (gem.gameObject.activeSelf != active) gem.gameObject.SetActive(active);
                    if (!active || !picking) continue;
                    Vector3 point = gem.visual.position;
                    float t = Mathf.Clamp01(Vector3.Dot(point-start,path)/Mathf.Max(.000001f,path.sqrMagnitude));
                    float radius = Mathf.Abs(gem.visual.lossyScale.x) + collector.pickupMargin;
                    if ((point-start-t*path).sqrMagnitude <= radius*radius) gem.Collect();
                }
            }
            previousPlayer = picking ? player : -1;
            previous = mouth;
        }

        internal void Clear()
        {
            foreach (var turn in turns)
                foreach (var gem in turn.extras)
                    if (gem) { DiamondCollection.Unregister(gem); gem.gameObject.SetActive(false); Destroy(gem.gameObject); }
            foreach (var gem in blocked) if (gem) gem.enabled = true;
            turns.Clear();
            blocked.Clear();
            previousPlayer = -1;
            built = false;
        }
    }
}
