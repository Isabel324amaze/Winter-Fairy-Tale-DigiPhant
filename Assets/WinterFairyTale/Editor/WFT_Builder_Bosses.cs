// Winter Fairy Tale - bosses at the coaster stations (shared scaffolding).
// One file per boss (WFT_Builder_Boss_<Name>.cs) builds its materials and its two forms with the helpers below;
// the prefabs are saved as Generated/Prefabs/Bosses/Boss_<id>.prefab and placed at the stations whose JSON nodes
// carry boss = "<id>". Conventions:
//   boss form: origin at the feet (centre of the footprint on the ground), character faces +Z (toward the track)
//   cute form: origin at the seat point (where it sits), about 1 m tall, faces +Z; hidden until the boss is defeated
//   every part = its own GameObject + mesh (built around the part's pivot), animated by BossPartMotion entries
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace WinterFairyTale.EditorTools
{
    public static partial class WFT_Builder
    {
        struct BossDef
        {
            public string id, title; public int difficulty; public float hp; public Action materials, build;
            /// <summary>Colour of this boss's fire (light, ground glow, embers) and how high it burns (fraction of the boss's height).</summary>
            public Color fire; public float fireHeight;
            /// <summary>False when the boss already has its own pool of light on the ground (the ghost lady).</summary>
            public bool pool;
        }

        /// <summary>The four bosses in ride order (station 1 .. 4), easiest first.</summary>
        static BossDef[] BossDefs
        {
            get
            {
                return new[]
                {
                    new BossDef { id = "coal", title = "Coal Sprite", difficulty = 1, hp = 60f, materials = BossCoalMaterials, build = BuildBossCoal,
                        fire = new Color(1.0f, 0.62f, 0.42f), fireHeight = 0.5f, pool = true },      // ember coral
                    new BossDef { id = "candle", title = "Candle Flame", difficulty = 2, hp = 120f, materials = BossCandleMaterials, build = BuildBossCandle,
                        fire = new Color(1.0f, 0.80f, 0.45f), fireHeight = 0.8f, pool = true },      // candle gold
                    new BossDef { id = "ghost", title = "Ghost Lady", difficulty = 3, hp = 200f, materials = BossGhostMaterials, build = BuildBossGhost,
                        fire = new Color(0.74f, 0.50f, 1.0f), fireHeight = 0.6f, pool = false },     // ghost-fire violet (never blue)
                    new BossDef { id = "giant", title = "Flame Crystal Giant", difficulty = 4, hp = 320f, materials = BossGiantMaterials, build = BuildBossGiant,
                        fire = new Color(0.55f, 0.93f, 1.0f), fireHeight = 0.62f, pool = true },     // crystal-fire ice cyan (the orb in its hands)
                };
            }
        }

        static GameObject bossRoot;      // boss being built
        static BossActor bossActor;
        static string bossId;

        static void BuildBossMaterials()
        {
            foreach (var b in BossDefs) b.materials();
            // the fire rig every boss gets (BossFireRig): a pool of firelight on the floor and rising embers in its fire colour,
            // and one shared steam puff for the moment the water puts the fire out
            foreach (var b in BossDefs)
            {
                Fx("M_Boss_" + b.id + "_FirePool", texs["T_SoftDot"], new Color(b.fire.r, b.fire.g, b.fire.b, 0.4f), true);
                Fx("M_Boss_" + b.id + "_FireEmber", texs["T_SoftDot"], new Color(b.fire.r * 2.6f, b.fire.g * 2.6f, b.fire.b * 2.6f, 1f), true);
            }
            Fx("M_FX_Steam", texs["T_MistPuff"], new Color(1f, 0.96f, 1f, 0.5f), false);
        }

        static void BuildBossPrefabs()
        {
            MakeFolder(Gen + "/Prefabs/Bosses");
            int order = 1;
            foreach (var b in BossDefs)
            {
                bossId = b.id;
                bossRoot = new GameObject("Boss_" + b.id);
                bossActor = bossRoot.AddComponent<BossActor>();
                bossActor.bossId = b.id; bossActor.order = order++; bossActor.difficulty = b.difficulty; bossActor.maxHealth = b.hp;
                bossActor.bossForm = BossGroup(bossRoot.transform, "BossForm", Vector3.zero);
                bossActor.cuteForm = BossGroup(bossRoot.transform, "CuteForm", Vector3.zero);
                try { b.build(); }
                catch (Exception e) { Log("  FAIL boss '" + b.id + "': " + e.Message + " @ " + (e.StackTrace ?? "").Replace("\n", " | ")); }
                try { BossFireRig(b); }
                catch (Exception e) { Log("  WARN boss '" + b.id + "' fire rig: " + e.Message); }
                int tris = 0;
                foreach (var mf in bossRoot.GetComponentsInChildren<MeshFilter>()) if (mf.sharedMesh != null) tris += mf.sharedMesh.triangles.Length / 3;
                bossActor.cuteForm.gameObject.SetActive(false);                           // hidden until the boss is defeated
                var prefab = PrefabUtility.SaveAsPrefabAsset(bossRoot, Gen + "/Prefabs/Bosses/Boss_" + b.id + ".prefab");
                UnityEngine.Object.DestroyImmediate(bossRoot);
                prefabs["Boss_" + b.id] = prefab;
                Log("  boss '" + b.id + "' (" + b.title + "): " + bossActor_partCount + " parts, " + tris + " triangles, " + bossActor_motionCount + " motions");
                bossActor_partCount = 0; bossActor_motionCount = 0;
            }
            bossRoot = null; bossActor = null;
        }
        static int bossActor_partCount, bossActor_motionCount;

        /// <summary>The two form roots of the boss being built.</summary>
        static Transform BossForm { get { return bossActor.bossForm; } }
        static Transform CuteForm { get { return bossActor.cuteForm; } }

        /// <summary>Empty pivot (for grouping parts so they move together).</summary>
        static Transform BossGroup(Transform parent, string name, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        /// <summary>One mesh part of the current boss. The MeshBuilder's vertices are relative to the part's pivot,
        /// which sits at localPos inside 'parent'. Materials: one name per submesh. Returns the part's transform.</summary>
        static Transform BossPart(Transform parent, string name, MeshBuilder mb, Vector3 localPos, params string[] matNames)
        {
            if (mb.SubCount != matNames.Length) throw new Exception("boss part " + name + ": submesh/material count mismatch");
            for (int vi = 0; vi < mb.verts.Count; vi++)
            {
                float sum = mb.verts[vi].x + mb.verts[vi].y + mb.verts[vi].z;
                if (float.IsNaN(sum) || float.IsInfinity(sum))
                    throw new Exception("boss part '" + name + "': vertex " + vi + " of " + mb.verts.Count + " is NaN / infinite (division by zero or a zero-length direction in the mesh code?)");
            }
            var t = BossGroup(parent, name, localPos);
            var mesh = mb.ToMesh("Boss_" + bossId + "_" + name);
            string path = Gen + "/Meshes/Boss_" + bossId + "_" + (parent == CuteForm || parent.IsChildOf(CuteForm) ? "Cute_" : "") + name + ".asset";
            path = AssetDatabase.GenerateUniqueAssetPath(path);
            AssetDatabase.CreateAsset(mesh, path);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = t.gameObject.AddComponent<MeshRenderer>();
            var ms = new Material[matNames.Length];
            bool solid = false;
            for (int i = 0; i < ms.Length; i++) { ms[i] = Mat(matNames[i]); if (ms[i].renderQueue < 2500 && ms[i].shader.name.IndexOf("Unlit", StringComparison.Ordinal) < 0) solid = true; }
            mr.sharedMaterials = ms;
            mr.shadowCastingMode = solid ? ShadowCastingMode.On : ShadowCastingMode.Off;   // glass and glow parts cast no shadow
            bossActor_partCount++;
            return t;
        }

        /// <summary>Bounds of a boss form's body: the fire rig (light pool, embers) does not count, so the preview cameras
        /// keep framing the character.</summary>
        static Bounds BossBodyBounds(Transform form, Vector3 fallbackCentre)
        {
            var bb = new Bounds(fallbackCentre, Vector3.one);
            bool any = false;
            foreach (var r in form.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer || (r.transform.parent != null && r.transform.parent.name == "FireRig")) continue;
                if (any) bb.Encapsulate(r.bounds); else { bb = r.bounds; any = true; }
            }
            return bb;
        }

        /// <summary>Makes the fire of the boss being built light its surroundings. Everything hangs under BossForm/FireRig, so
        /// it squashes, shrinks and disappears with the boss when it is defeated:
        ///   FireLight   one point light in the fire colour, a little in front of the body (it reaches the stage, the track
        ///               and the riders); FireFlicker makes it breathe and flare while the boss taunts. High quality only.
        ///   FirePool    a soft additive disc on the floor (reads from far away, where the point light does not reach)
        ///   FireEmbers  slow sparks rising through the boss
        /// plus DefeatSteam on the prefab root: one puff of steam that BossActor plays when the fire is put out.</summary>
        static void BossFireRig(BossDef b)
        {
            Bounds bb = BossBodyBounds(BossForm, Vector3.up);
            float h = Mathf.Max(1f, bb.max.y);
            if (float.IsNaN(h) || float.IsInfinity(h)) return;
            float k = Mathf.Clamp(h / 2.5f, 0.8f, 2.2f);                                  // size of the effects relative to a 2.5 m boss
            float fy = Mathf.Max(1.3f, h * b.fireHeight);                                 // never closer than 1.3 m to the floor: no white-hot spot
            float fz = Mathf.Clamp(bb.max.z + 0.35f, 0.5f, Mathf.Max(0.8f, h * 0.4f));    // toward the track (+Z)
            var rig = BossGroup(BossForm, "FireRig", Vector3.zero);

            if (HighQuality)
            {
                var lt = BossGroup(rig, "FireLight", new Vector3(0f, fy, fz));
                var l = lt.gameObject.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = b.fire;
                l.range = Mathf.Clamp(5f + h * 1.6f, 7f, 14f);
                l.intensity = Mathf.Clamp(1.1f * fy * fy, 2.5f, 24f);                     // about the sun's strength on the floor right below it
                l.shadows = LightShadows.None;
                var fl = lt.gameObject.AddComponent<FireFlicker>();
                fl.target = l; fl.boss = bossActor; fl.amount = 0.22f; fl.speed = 5f;
            }

            if (b.pool)
            {
                var pool = BossGroup(rig, "FirePool", new Vector3(0f, 0.03f, fz * 0.5f));
                pool.localRotation = Quaternion.Euler(90f, 0f, 0f);
                float d = Mathf.Clamp(3f + h * 2f, 5f, 14f);
                pool.localScale = new Vector3(d, d, 1f);
                pool.gameObject.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                var pr = pool.gameObject.AddComponent<MeshRenderer>();
                pr.sharedMaterial = Mat("M_Boss_" + b.id + "_FirePool");
                pr.shadowCastingMode = ShadowCastingMode.Off;
                pr.receiveShadows = false;
                BossMotion(pool, Vector3.zero, 1f, Vector3.zero, 1f, new Vector3(0.07f, 0.07f, 0f), 5f, 0.6f, true);
            }

            var ps = MakePS("FireEmbers", rig, new Vector3(0f, fy * 0.8f, fz * 0.5f), Mat("M_Boss_" + b.id + "_FireEmber"));
            var main = ps.main;
            main.loop = true; main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.6f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f * k, 0.09f * k);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 1f), new Color(1f, 0.9f, 0.8f, 0.7f));
            main.maxParticles = 90;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = Mathf.Clamp(8f + h * 4f, 10f, 26f);
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = Mathf.Clamp(h * 0.28f, 0.35f, 1.6f);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);
            vel.y = new ParticleSystem.MinMaxCurve(0.35f * k, 1.1f * k);
            vel.z = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);
            var nz = ps.noise; nz.enabled = true; nz.strength = 0.25f; nz.frequency = 0.5f; nz.quality = ParticleSystemNoiseQuality.Low;
            var sol = ps.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(0.15f, 1f), new Keyframe(1f, 0f)));
            ps.GetComponent<ParticleSystemRenderer>().maxParticleSize = 0.05f;

            // the fire goes out: one burst of steam, tinted a little by the fire, drifting up (played by BossActor.Defeat)
            var steam = MakePS("DefeatSteam", bossRoot.transform, new Vector3(0f, Mathf.Max(0.8f, h * 0.45f), 0f), Mat("M_FX_Steam"));
            var sm = steam.main;
            sm.loop = false; sm.playOnAwake = false; sm.duration = 1.2f;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.6f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(0.5f * k, 1.8f * k);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.7f * k, 1.7f * k);
            sm.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            sm.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.9f), Color.Lerp(Color.white, b.fire, 0.35f));
            sm.maxParticles = 40;
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            sm.gravityModifier = -0.12f;                                                   // steam rises
            var se = steam.emission; se.rateOverTime = 0f;
            se.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)30) });
            var ss = steam.shape; ss.shapeType = ParticleSystemShapeType.Sphere; ss.radius = Mathf.Clamp(h * 0.3f, 0.4f, 1.8f);
            var sg = new Gradient();
            sg.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.7f, 0.5f), new GradientAlphaKey(0f, 1f) });
            var sc = steam.colorOverLifetime; sc.enabled = true; sc.color = new ParticleSystem.MinMaxGradient(sg);
            var sz = steam.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(1f, 1.5f)));
            steam.GetComponent<ParticleSystemRenderer>().maxParticleSize = 0.7f;
            bossActor.defeatBurst = steam;
        }

        /// <summary>Animate a part: bob (move), sway (rotate, degrees), squash/stretch (pulse), continuous spin (deg/s);
        /// flicker = smooth noise instead of sine (flames). Speeds are in radians per second.</summary>
        static BossPartMotion BossMotion(Transform part, Vector3 move, float moveSpeed, Vector3 rotate, float rotateSpeed,
            Vector3 pulse = default(Vector3), float pulseSpeed = 2f, float phase = 0f, bool flicker = false, Vector3 spin = default(Vector3))
        {
            var m = new BossPartMotion { part = part, move = move, moveSpeed = moveSpeed, rotate = rotate, rotateSpeed = rotateSpeed,
                pulse = pulse, pulseSpeed = pulseSpeed, phase = phase, flicker = flicker, spin = spin };
            bossActor.motions.Add(m);
            bossActor_motionCount++;
            return m;
        }

        // ------------------------------------------------------------------ placement at the stations
        /// <summary>Puts every boss on its station (stage centre, or the floor spot of a stage-less station), facing the track,
        /// and wires the BossDirector + the placeholder train's seats.</summary>
        static void PlaceBosses(Transform coasterRoot)
        {
            if (coaster == null) return;
            var group = Group("Coaster_Bosses", coasterRoot);
            bossSpots.Clear();
            var director = coasterRoot.gameObject.AddComponent<BossDirector>();
            director.track = coasterRoot.GetComponent<CoasterTrack>();
            int n = 0;
            foreach (var s in coaster.sections)
            {
                if (s.boss.Length == 0) continue;
                GameObject prefab;
                if (!prefabs.TryGetValue("Boss_" + s.boss, out prefab)) { Log("  WARN coaster: unknown boss '" + s.boss + "' at " + s.label); continue; }
                // the track point the boss stands beside (the station middle, shifted by bossAlong like in BuildCoaster)
                int im = Mathf.Clamp(Idx(coaster, (s.first + s.last) / 2 + Mathf.RoundToInt(s.bossAlong / coaster.sp)), 0, coaster.n - 1);
                Vector3 pos = s.hasBossPos ? s.bossPos : s.stageCentre + Vector3.up * 0.02f;
                Vector3 toTrack = coaster.P[im] - pos; toTrack.y = 0f;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group);
                go.transform.position = pos;
                go.transform.rotation = s.hasBossPos ? Quaternion.Euler(0f, s.bossYaw, 0f)
                    : toTrack.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toTrack.normalized) : Quaternion.identity;
                var actor = go.GetComponent<BossActor>();
                actor.friendlyFromStart = s.bossFriendly;
                if (s.bossFriendly)                                   // the saved scene shows it as it starts (BossActor.Init does the same in play mode)
                {
                    if (actor.bossForm != null) actor.bossForm.gameObject.SetActive(false);
                    if (actor.cuteForm != null) actor.cuteForm.gameObject.SetActive(true);
                }
                actor.stationLabel = s.label;
                actor.stationStart = Idx(coaster, s.first) * coaster.sp; actor.stationEnd = Idx(coaster, s.last) * coaster.sp;
                actor.order = n + 1;                                  // ride order (station 1 .. 4), not the BossDefs order: the team's
                                                                      // BossBattle picks the minigame by it (2 maze, 3 mine, 4 puzzle)
                director.bosses.Add(actor);
                bossSpots.Add(new Vector4(pos.x, pos.y, pos.z, actor.order));
                n++;
                if (s.hasBossPos)
                {
                    Log("  boss '" + s.boss + "' at " + s.label + " " + pos.ToString("F1") + " (placed by the track file" + (s.bossFriendly ? ", a friend from the start" : "") + "; the level builder adds its cameras)");
                    continue;
                }
                // preview camera: the riders' view of this boss from the train
                Bounds bb = BossBodyBounds(actor.bossForm, pos);
                float h = Mathf.Max(1f, bb.max.y - pos.y);
                // from the riders' side: on the platform edge for a boss on a stage, from the car for a boss right beside the track
                // (a boss beside the very start of a one-way track, like the coal boss at the foot of the villa stairs, is seen
                // from just behind the parked train's last car, over the far rail, instead of from behind the end of the track;
                // from a seat in the car the car's side would hide a 1.5 m boss's face)
                int back = Mathf.RoundToInt(Mathf.Min(3f, h * 0.5f) / coaster.sp);
                int ie = !coaster.closed && im - back < Idx(coaster, s.first) ? Idx(coaster, s.first) : -1;
                Vector3 eye = toTrack.magnitude > 8f
                    ? coaster.P[im] - toTrack.normalized * 3.2f + Vector3.up * 2.1f
                    : ie >= 0 ? coaster.P[ie] + toTrack.normalized * 0.6f + Vector3.up * 1.7f
                    : coaster.P[im] + Vector3.up * 1.7f - coaster.T[im] * Mathf.Min(3f, h * 0.5f);
                float dist = Vector3.Distance(eye, bb.center);
                if (float.IsNaN(h + dist)) { Log("  FAIL boss '" + s.boss + "': its bounds are NaN (a part has a broken transform or mesh)"); continue; }
                Log("  boss '" + s.boss + "' at " + s.label + " " + pos.ToString("F1") + ": height " + h.ToString("F2") + " m, bounds " + bb.size.ToString("F1") + ", rider camera " + eye.ToString("F1") + " (" + dist.ToString("F1") + " m away)");
                if (camSpecs != null)
                    camSpecs.Add(new CamSpec { name = "Cam" + (17 + actor.order) + "_Boss" + actor.order + "_" + s.boss, pos = eye, target = new Vector3(pos.x, pos.y + h * 0.5f, pos.z),
                        fov = Mathf.Clamp(2f * Mathf.Atan(h * 0.85f / Mathf.Max(1f, dist)) * Mathf.Rad2Deg, 26f, 75f) });
            }
            var ride = coasterRoot.GetComponentInChildren<CoasterPreviewRide>();
            if (ride != null)
            {
                ride.director = director;
                foreach (Transform seat in ride.GetComponentsInChildren<Transform>()) if (seat.name.StartsWith("Seat_")) director.seats.Add(seat);
            }
            Log("  bosses placed: " + n + " (director seats: " + director.seats.Count + ")");
        }
        static readonly List<Vector4> bossSpots = new List<Vector4>();

        // ------------------------------------------------------------------ character sheets (boss form + friendly form)
        /// <summary>Renders every boss prefab in a neutral "studio" spot high above the scene: boss form on the left,
        /// friendly form on the right (2x size inset), posed at a moment of their idle animation.
        /// Files: Previews/BossSheet_<order>_<id>.png</summary>
        static void CaptureBossSheets()
        {
            var studio = new GameObject("_BossStudio");
            try
            {
                studio.transform.position = new Vector3(0f, 400f, -400f);
                var floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                floor.transform.SetParent(studio.transform, false);
                floor.transform.localScale = new Vector3(40f, 0.05f, 40f);
                floor.transform.localPosition = new Vector3(0f, -0.05f, 0f);
                floor.GetComponent<MeshRenderer>().sharedMaterial = Mat("M_Snow");
                var back = GameObject.CreatePrimitive(PrimitiveType.Cube);                 // matte backdrop (hides the bright sky)
                back.transform.SetParent(studio.transform, false);
                back.transform.localScale = new Vector3(140f, 80f, 0.5f);
                back.transform.localPosition = new Vector3(0f, 20f, 22f);
                back.GetComponent<MeshRenderer>().sharedMaterial = Mat("M_StoneLavender");
                var camGo = new GameObject("BossSheetCam");
                camGo.transform.SetParent(studio.transform, false);
                var cam = camGo.AddComponent<Camera>();
                cam.fieldOfView = 30f; cam.nearClipPlane = 0.2f; cam.farClipPlane = 2000f; cam.enabled = false;
                int order = 1;
                foreach (var b in BossDefs)
                {
                    GameObject prefab;
                    if (!prefabs.TryGetValue("Boss_" + b.id, out prefab)) { order++; continue; }
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, studio.transform);
                    go.transform.localPosition = Vector3.zero;
                    go.transform.localRotation = Quaternion.Euler(0f, 180f - 22f, 0f);       // facing the camera, turned a little
                    var actor = go.GetComponent<BossActor>();
                    actor.ApplyMotions(0.9f, 1f);
                    Bounds bb = BossBodyBounds(actor.bossForm, go.transform.position);
                    float h = Mathf.Max(1f, bb.size.y), w = Mathf.Max(bb.size.x, bb.size.z);
                    // friendly form beside it, on a little pedestal, shown at its real size
                    actor.cuteForm.gameObject.SetActive(true);
                    actor.cuteForm.position = bb.center + new Vector3(w * 0.5f + 1.2f, -bb.extents.y + 0.6f, 0f) - (bb.center - go.transform.position) * 0f;
                    actor.cuteForm.position = new Vector3(go.transform.position.x - (w * 0.5f + 1.3f), go.transform.position.y + 0.6f, go.transform.position.z - 0.5f);
                    float span = Mathf.Max(h * 1.25f, (w + 3.2f) * 0.72f);
                    float dist = span * 0.5f / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                    Vector3 target = new Vector3(go.transform.position.x - 0.6f, go.transform.position.y + h * 0.5f, go.transform.position.z);
                    cam.transform.position = target + new Vector3(0f, h * 0.12f, -dist);
                    cam.transform.rotation = Quaternion.LookRotation(target - cam.transform.position);
                    RenderCameraToPng(cam, PreviewDir + "/BossSheet_" + order + "_" + b.id + ".png", 1280, 800);
                    // second pose: a later moment of the taunt animation, seen from the other side (checks the motion)
                    actor.ApplyMotions(2.6f, actor.tauntAmount);
                    go.transform.localRotation = Quaternion.Euler(0f, 180f + 35f, 0f);
                    actor.cuteForm.position = new Vector3(go.transform.position.x - (w * 0.5f + 1.3f), go.transform.position.y + 0.6f, go.transform.position.z - 0.5f);
                    actor.cuteForm.rotation = Quaternion.Euler(0f, 180f + 35f, 0f);
                    RenderCameraToPng(cam, PreviewDir + "/BossSheet_" + order + "_" + b.id + "_taunt.png", 1280, 800);
                    actor.cuteForm.rotation = Quaternion.Euler(0f, 180f - 22f, 0f);
                    // close-up of the friendly form
                    Vector3 ct = actor.cuteForm.position + Vector3.up * 0.45f;
                    cam.transform.position = ct + new Vector3(0.9f, 0.5f, -3.6f);
                    cam.transform.rotation = Quaternion.LookRotation(ct - cam.transform.position);
                    RenderCameraToPng(cam, PreviewDir + "/BossSheet_" + order + "_" + b.id + "_cute.png", 800, 800);
                    UnityEngine.Object.DestroyImmediate(go);
                    order++;
                }
                Log("  boss sheets: " + (order - 1) + " -> " + PreviewDir);
            }
            finally { UnityEngine.Object.DestroyImmediate(studio); }
        }

        /// <summary>Offscreen render of one camera to a PNG (HDR target so bloom sees emissive values).</summary>
        static void RenderCameraToPng(Camera cam, string file, int W, int H)
        {
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            var ldr = new RenderTexture(W, H, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            bool was = cam.enabled, hdr = cam.allowHDR;
            cam.enabled = true; cam.allowHDR = true; cam.targetTexture = rt;
            try { cam.Render(); cam.Render(); } catch (Exception e) { Log("  render error " + file + ": " + e.Message); }
            var prev = RenderTexture.active;   // before the Blit (it makes ldr active): releasing an active texture logs a warning
            Graphics.Blit(rt, ldr);
            RenderTexture.active = ldr;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = prev == rt || prev == ldr ? null : prev;
            cam.allowHDR = hdr; cam.targetTexture = null; cam.enabled = was;
            File.WriteAllBytes(file, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            ldr.Release(); UnityEngine.Object.DestroyImmediate(ldr);
            rt.Release(); UnityEngine.Object.DestroyImmediate(rt);
        }
    }
}
