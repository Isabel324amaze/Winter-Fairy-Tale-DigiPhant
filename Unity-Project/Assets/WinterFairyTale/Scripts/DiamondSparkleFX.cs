// Winter Fairy Tale - drives the diamonds' shared star-flare and glow particle systems at runtime.
// The generator bakes both systems from the gem positions so the editor previews show them; in play mode this
// component takes over: the glow is rebuilt every frame from the uncollected gems (following their bob) and
// star flares are emitted on random uncollected gems, so a collected diamond loses its glow and sparkles.
using System.Collections.Generic;
using UnityEngine;

namespace WinterFairyTale
{
    // Correct the collection layout before the giraffe ride switches on the next group.
    [DefaultExecutionOrder(205)]
    public class DiamondSparkleFX : MonoBehaviour
    {
        public ParticleSystem glow, twinkle, twinkleReward;
        [Tooltip("glow billboard size (m), reward gems get 1.6x")] public float glowSize = 2.2f;
        [Tooltip("star flares per second per small gem")] public float twinkleRate = 1.1f;
        [Tooltip("star flares per second per reward gem")] public float rewardTwinkleRate = 2.75f;

        ParticleSystem.Particle[] buf = new ParticleSystem.Particle[0];
        readonly List<CollectibleDiamond> small = new List<CollectibleDiamond>(), reward = new List<CollectibleDiamond>();
        float accSmall, accReward;

        readonly Dictionary<CollectibleDiamond, Vector3> checkedPositions = new();
        readonly HashSet<CollectibleDiamond> mineGems = new();
        int foregroundLayer;
        CoasterTrack track;
        MeshCollider mineRock;
        bool addedMineCollider;
        bool mineQueryOpen;
        const float MineDiamondMaxDiameter = .78f;
        readonly Dictionary<CollectibleDiamond, (float radius, float scale)> mineVisuals = new();
        Bounds mineBounds;
        Camera rideCamera;
        readonly Dictionary<CollectibleDiamond, Renderer> hiddenGems = new();

        static readonly Vector2[] ClearanceOffsets =
        {
            Vector2.zero, Vector2.right, Vector2.left, Vector2.up, Vector2.down,
            new(.707f, .707f), new(-.707f, .707f), new(.707f, -.707f), new(-.707f, -.707f),
        };

        void Start()
        {
            foregroundLayer = LayerMask.NameToLayer("RideForeground");
            track = GetComponentInParent<CoasterTrack>();
            var locomotion = FindAnyObjectByType<DigiPhant.DigiPhantLocomotion>();
            rideCamera = locomotion ? locomotion.followCamera : Camera.main;
            var mountain = GameObject.Find("L3_CaveMountain");
            if (track && mountain && mountain.TryGetComponent<MeshFilter>(out var rock) && rock.sharedMesh)
            {
                mineBounds = mountain.GetComponent<MeshRenderer>().bounds;
                mineRock = mountain.GetComponent<MeshCollider>();
                if (!mineRock)
                {
                    mineRock = mountain.AddComponent<MeshCollider>();
                    mineRock.enabled = false;
                    mineRock.sharedMesh = rock.sharedMesh;
                    addedMineCollider = true;
                }
            }

            foreach (var ps in new[] { glow, twinkle, twinkleReward })
            {
                if (ps == null) continue;
                var em = ps.emission;
                em.enabled = false;                   // baked emission was for the editor previews only
                ps.Clear();
                ps.Play();
            }
        }

        void LateUpdate()
        {
            small.Clear(); reward.Clear();
            UseWorldLayer(glow);
            UseWorldLayer(twinkle);
            UseWorldLayer(twinkleReward);
            foreach (var d in DiamondCollection.All)
            {
                if (!d) continue;
                if (d.collected)
                {
                    SetGemVisible(d, true);
                    continue;
                }
                if (d.visual && d.visual.gameObject.layer == foregroundLayer)
                    d.visual.gameObject.layer = d.gameObject.layer;
                KeepMineDiamondClear(d);
                bool visible = !d.isActiveAndEnabled || MineGemVisible(d);
                SetGemVisible(d, visible);
                // Wall glints already light the bore. Leave the pickup mesh as the only moving diamond effect.
                if (visible && d.isActiveAndEnabled && !mineGems.Contains(d))
                    (d.value > 1 ? reward : small).Add(d);
            }

            if (mineQueryOpen && mineRock) mineRock.enabled = false;
            mineQueryOpen = false;

            if (glow != null)
            {
                int n = small.Count + reward.Count;
                if (buf.Length < n) buf = new ParticleSystem.Particle[n + 16];
                for (int i = 0; i < n; i++)
                {
                    var d = i < small.Count ? small[i] : reward[i - small.Count];
                    buf[i].position = d.FxPosition;
                    buf[i].startSize = glowSize * (d.value > 1 ? 1.6f : 1f);
                    buf[i].startColor = Color.white;
                    buf[i].startLifetime = 100f;
                    buf[i].remainingLifetime = 100f;
                    buf[i].rotation = 0f;
                }
                glow.SetParticles(buf, n);
            }
            Emit(twinkle, small, twinkleRate, ref accSmall);
            Emit(twinkleReward != null ? twinkleReward : twinkle, reward, rewardTwinkleRate, ref accReward);
        }

        void UseWorldLayer(ParticleSystem ps)
        {
            if (ps && ps.gameObject.layer == foregroundLayer) ps.gameObject.layer = gameObject.layer;
        }

        void OpenMineQuery()
        {
            if (!addedMineCollider || mineQueryOpen) return;
            mineRock.enabled = true;
            mineQueryOpen = true;
        }

        float LimitMineDiamond(CollectibleDiamond gem)
        {
            var mesh = gem.visual.GetComponent<MeshFilter>();
            var size = mesh && mesh.sharedMesh ? mesh.sharedMesh.bounds.size : Vector3.one;
            var scale = gem.visual.lossyScale;
            var width = Mathf.Max(Mathf.Abs(size.x * scale.x), Mathf.Abs(size.y * scale.y), Mathf.Abs(size.z * scale.z));
            if (width > MineDiamondMaxDiameter) gem.SetDisplayScale(MineDiamondMaxDiameter / width);
            return GemRadius(gem);
        }

        void KeepMineDiamondClear(CollectibleDiamond gem)
        {
            if (!mineRock || !gem.visual) return;
            var placed = gem.transform.position;
            if (checkedPositions.TryGetValue(gem, out var previous) && placed == previous)
            {
                if (gem.isActiveAndEnabled && mineVisuals.TryGetValue(gem, out var visual) &&
                    gem.DisplayScale != visual.scale) gem.SetDisplayScale(visual.scale);
                return;
            }
            checkedPositions[gem] = placed;
            if (mineGems.Remove(gem)) gem.SetDisplayScale(1f);
            mineVisuals.Remove(gem);
            if (!mineBounds.Contains(placed)) return;

            float s = track.NearestS(placed);
            track.Evaluate(s, out var rail, out var frame);
            Vector3 air = rail + frame * Vector3.up * 1.65f;
            Vector3 offset = placed - air;
            float length = offset.magnitude;
            if (length < .1f || length > 6f) return;

            // Sweep the diamond's full rotating bounds along parallel rays from the open bore.
            Vector3 direction = offset / length;
            float radius = GemRadius(gem) + Mathf.Abs(gem.bobHeight) + .16f;
            Vector3 right = Vector3.Cross(Vector3.up, direction).normalized;
            if (right.sqrMagnitude < .01f) right = frame * Vector3.right;
            Vector3 up = Vector3.Cross(direction, right).normalized;
            float allowed = length + radius + 1.6f;
            bool found = false;
            OpenMineQuery();
            foreach (var side in ClearanceOffsets)
            {
                Vector3 origin = air + radius * (right * side.x + up * side.y);
                float front = radius * Mathf.Sqrt(Mathf.Max(0f, 1f - side.sqrMagnitude));
                if (!mineRock.Raycast(new Ray(origin, direction), out var hit, allowed + front)) continue;
                allowed = Mathf.Min(allowed, hit.distance - front);
                found = true;
            }
            if (found)
            {
                mineGems.Add(gem);
                float mineRadius = LimitMineDiamond(gem);
                mineVisuals[gem] = (mineRadius, gem.DisplayScale);
            }
            if (!found || length <= allowed) return;

            gem.transform.position = air + direction * Mathf.Max(.65f, allowed);
            checkedPositions[gem] = gem.transform.position;
        }

        bool MineGemVisible(CollectibleDiamond gem)
        {
            if (!mineRock || !rideCamera || !mineGems.Contains(gem)) return true;
            Vector3 eye = rideCamera.transform.position;
            Vector3 center = GemCenter(gem);
            Vector3 view = center - eye;
            float radius = mineVisuals[gem].radius;
            if (view.sqrMagnitude > 45f * 45f) return true;
            // Close to the lens, the near plane would otherwise leave floating slices of a spinning gem.
            if (Vector3.Dot(view, rideCamera.transform.forward) <= rideCamera.nearClipPlane + radius)
                return false;

            Vector3 viewport = rideCamera.WorldToViewportPoint(center);
            float border = radius / Mathf.Max(.1f, viewport.z) + .08f;
            if (viewport.x < -border || viewport.x > 1f + border ||
                viewport.y < -border || viewport.y > 1f + border) return true;

            // Hide a partially blocked diamond as a whole. Keep its gameplay position and pickup intact.
            OpenMineQuery();
            bool visible = true;
            foreach (var side in ClearanceOffsets)
            {
                Vector3 line = view + radius * (rideCamera.transform.right * side.x + rideCamera.transform.up * side.y);
                if (!mineRock.Raycast(new Ray(eye, line.normalized), out _, line.magnitude)) continue;
                visible = false;
                break;
            }
            return visible;
        }

        void SetGemVisible(CollectibleDiamond gem, bool visible)
        {
            if (visible)
            {
                if (hiddenGems.Remove(gem, out var renderer) && renderer) renderer.enabled = true;
                return;
            }
            if (hiddenGems.ContainsKey(gem) || !gem.visual ||
                !gem.visual.TryGetComponent<Renderer>(out var visual) || !visual.enabled) return;
            visual.enabled = false;
            hiddenGems.Add(gem, visual);
        }

        static float GemRadius(CollectibleDiamond gem)
        {
            if (!gem.visual || !gem.visual.TryGetComponent<MeshFilter>(out var mesh) || !mesh.sharedMesh) return .25f;
            var scale = gem.visual.lossyScale;
            var bounds = mesh.sharedMesh.bounds;
            return Vector3.Scale(bounds.extents + new Vector3(Mathf.Abs(bounds.center.x), Mathf.Abs(bounds.center.y), Mathf.Abs(bounds.center.z)),
                new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z))).magnitude;
        }

        static Vector3 GemCenter(CollectibleDiamond gem) =>
            gem.visual ? gem.visual.position : gem.transform.position;

        void OnDestroy()
        {
            foreach (var renderer in hiddenGems.Values)
                if (renderer) renderer.enabled = true;
            if (addedMineCollider && mineRock) Destroy(mineRock);
        }

        static void Emit(ParticleSystem ps, List<CollectibleDiamond> gems, float rate, ref float acc)
        {
            if (ps == null || gems.Count == 0) return;
            acc += gems.Count * rate * Time.deltaTime;
            while (acc >= 1f)
            {
                acc -= 1f;
                var gem = gems[Random.Range(0, gems.Count)];
                var ep = new ParticleSystem.EmitParams
                {
                    applyShapeToPosition = false,
                    position = gem.FxPosition,
                };
                ps.Emit(ep, 1);
            }
        }
    }
}
