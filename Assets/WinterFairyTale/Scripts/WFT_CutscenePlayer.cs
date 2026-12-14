// Plays one Blender-baked transition cutscene (BlenderModels/Cutscenes, exported to Resources/Cutscenes/<name>.json) in
// the real scene, with the scene's own lights, materials and post effects:
//   elephant  PalacePhanny for the opening, the team's StandingElephant for the other baked scenes
//             (aligned to the Blender rest pose the way the team's ending does it)
//   walkers   giraffes / friends through the team's CompanionStride (foot point, heading, distance walked); a walker
//             with id "elephant" (L4 castle cutscenes) is the team's standing elephant walked by the ending's own
//             procedural ElephantRig, as in its birthday lap (no baked bones)
//   props     the little carpeted stairs / bridges, rebuilt from the exported mesh, scaled per frame
//   hinge     train parts turning about a hinge (the elephant seat's lap bar)
//   camera    the ride's follow camera, position / direction / field of view per frame, hard cuts
//   lines     the team's dialogue box (Story / DialogueBox), on this player's clock; fades from / to black
//   slow      optional stretches of the clock played slower ({t0, t1, rate}), so a long line can be read before the shot
//             cuts away; a line's typewriter and fades run on real time, so a slow stretch does not slow the typing
// The glue (WFT_CutsceneDirector) decides when a cutscene plays and what happens around it (holding the team's flow,
// hiding the seated riders, seating the friends). Update() only forwards to Tick(dt); tests call Tick directly.
using System;
using System.Collections.Generic;
using DigiPhant;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace WinterFairyTale
{
    [DefaultExecutionOrder(400)]
    public class WFT_CutscenePlayer : MonoBehaviour
    {
        [Serializable] public class CamData { public float[] pos, fwd, up, fov; }
        [Serializable] public class EleData { public string[] bones; public int startFrame, endFrame; public float[] pos, rot, restPos, restRot, hemWeights, kneeWeights; public float rootScale; }
        [Serializable] public class WalkerData { public string id, label; public float scale; public float[] pos, yaw, dist; public int[] still, visible; public GiraffeHop boarding; public WFT_KitchenPass kitchenPass; }
        [Serializable] public class BoardingTimes { public float takeoff, land, seated; }
        [Serializable] public class GiraffeHop : BoardingTimes { public string rider; }
        [Serializable] public class PropData { public string name; public float[] anchor, verts, normals, colors, scale; public int[] triMat; public string[] materials; }
        [Serializable] public class HingeData { public string[] names; public float[] pivot, axis, angle; }
        [Serializable] public class LineData { public float t0, t1; public string speaker, text; }
        [Serializable] public class EventData { public string name; public float t; }
        [Serializable] public class SlowData { public float t0, t1, rate; }
        [Serializable]
        public class Data
        {
            public string name; public int fps, frameCount; public float duration;
            public CamData camera; public int[] cuts; public EleData elephant;
            public BoardingTimes coalHop;
            public WalkerData[] walkers; public PropData[] props; public HingeData hinge;
            public LineData[] lines; public EventData[] events; public SlowData[] slow;
        }

        public Data data;
        [Tooltip("L4: at the end keep the walkers / the standing elephant on their last frame (the camera and the UI go back to the game) until Release()")]
        public bool holdAtEnd;
        /// <summary>Ended with holdAtEnd: the characters still stand where the cutscene left them.</summary>
        public bool Holding { get; private set; }
        public float Clock { get; private set; }
        public bool Playing { get; private set; }
        public bool Finished { get; private set; }
        public string LastEvent { get; private set; } = "";
        public event Action<string> OnEvent;
        public event Action OnEnd;
        /// <summary>The standing elephant of this cutscene (null when it has none).</summary>
        public Transform Elephant => standing;
        public static WFT_CutscenePlayer Current { get; private set; }
        public float AlignResidual { get; private set; }

        DigiPhantLocomotion loco;
        Camera cam;
        bool savedFollow; float savedFov, savedNear; Vector3 savedCamPos; Quaternion savedCamRot;
        Transform standing;
        EventData elephantSeat;
        Transform[] bones; Quaternion[] boneFix;
        // Original palace cloth lattice baked as signed left, right and settling morphs.
        readonly List<(SkinnedMeshRenderer mesh, int shape, int channel)> hemShapes = new();
        static readonly string[] hemChannels = { "PalaceLeft", "PalaceRight", "PalaceSettle" };
        readonly List<(SkinnedMeshRenderer mesh, int shape, int side)> softKnees = new();
        readonly List<WFT_PalaceLegSurface> legSurfaces = new();
        WFT_CoalBoardingPose coalPose;
        readonly Dictionary<CompanionStride, WFT_KitchenFootsteps> kitchenSteps = new();
        readonly Dictionary<CompanionStride, WFT_GiraffeBoardingPose> giraffePoses = new();
        readonly List<CompanionStride> walkers = new List<CompanionStride>();
        readonly List<Transform> props = new List<Transform>();
        readonly List<(Transform t, Vector3 p0, Quaternion r0)> hinged = new List<(Transform, Vector3, Quaternion)>();
        readonly HashSet<int> cutSet = new HashSet<int>();
        readonly HashSet<string> fired = new HashSet<string>();
        readonly List<(DigiPhantController c, bool show)> controls = new List<(DigiPhantController, bool)>();
        readonly List<(DigiPhantCameraPreview p, bool show)> previews = new List<(DigiPhantCameraPreview, bool)>();
        static Texture2D black;
        // The ride draws the train on top of everything with an overlay camera (GiraffeDiamondRide's "Ride foreground
        // camera", RideForeground layer): in a cutscene the characters walk in front of and behind the train, so for its
        // length the overlay is paused and its layer drawn by the follow camera itself, with the scene's depth.
        readonly List<Camera> pausedOverlays = new List<Camera>();
        int savedMask; bool maskSaved;

        void AbsorbOverlays()
        {
            if (cam == null) return;
            int fg = LayerMask.NameToLayer("RideForeground");
            foreach (var o in FindObjectsByType<Camera>(FindObjectsSortMode.None))
            {
                if (o == null || o == cam || !o.enabled || pausedOverlays.Contains(o)) continue;
                var data = o.GetUniversalAdditionalCameraData();
                bool overlay = data != null && data.renderType == CameraRenderType.Overlay;
                if (!overlay && !(fg >= 0 && o.cullingMask == 1 << fg)) continue;
                if (fg >= 0 && (o.cullingMask & (1 << fg)) == 0) continue;
                if (!maskSaved) { savedMask = cam.cullingMask; maskSaved = true; }
                cam.cullingMask |= o.cullingMask;
                o.enabled = false;
                pausedOverlays.Add(o);
                Debug.Log("[WFT cutscene] " + this.data.name + ": paused the ride's foreground camera '" + o.name + "' (its layer drawn by " + cam.name + " with the scene's depth)");
            }
            if (fg >= 0 && maskSaved) cam.cullingMask |= 1 << fg;
        }

        // the ride turns its overlay back on in every LateUpdate (GiraffeDiamondRide): pause it again right before each frame renders
        void PreRender(UnityEngine.Rendering.ScriptableRenderContext context, List<Camera> cameras)
        {
            if (!Playing || cam == null || pausedOverlays.Count == 0) return;
            int fg = LayerMask.NameToLayer("RideForeground");
            foreach (var o in pausedOverlays)
            {
                if (o == null) continue;
                o.enabled = false;
                cam.cullingMask |= o.cullingMask;
            }
            if (fg >= 0) cam.cullingMask |= 1 << fg;
        }

        WFT_StairLight stairLight;
        Renderer doorwayShell;
        MaterialPropertyBlock originalDoorwayBlock;

        void FillStationDoorway()
        {
            var house = GameObject.Find("PalaceHouse");
            if (!house || !house.TryGetComponent(out doorwayShell)) return;
            originalDoorwayBlock = new MaterialPropertyBlock();
            doorwayShell.GetPropertyBlock(originalDoorwayBlock);
            var block = new MaterialPropertyBlock();
            doorwayShell.GetPropertyBlock(block);
            // The two tall jambs sit in hard self-shadow as the lens crosses the vestibule.
            Vector3 centre = house.transform.TransformPoint(new Vector3(0f, 2.65f, 7f));
            block.SetVector("_DoorwayFill", new Vector4(centre.x, centre.y, centre.z, 5f));
            doorwayShell.SetPropertyBlock(block);
        }

        void OnDestroy()
        {
            UnityEngine.Rendering.RenderPipelineManager.beginContextRendering -= PreRender;
            ReleaseStairLight();
            if (doorwayShell && originalDoorwayBlock != null)
                doorwayShell.SetPropertyBlock(originalDoorwayBlock.isEmpty ? null : originalDoorwayBlock);
            foreach (var surface in legSurfaces) surface.Dispose();
        }

        void ReleaseStairLight()
        {
            stairLight?.Dispose();
            stairLight = null;
        }

        void LightStairWindow()
        {
            Transform Joint(string name)
            {
                if (bones == null) return null;
                int i = Array.IndexOf(data.elephant.bones, "elephant_" + name + "_bone");
                return i < 0 ? null : bones[i];
            }
            stairLight = new WFT_StairLight(transform, Joint("l_Toe"), Joint("r_Toe"), Joint("Pelvis"), cam);
        }

        void RestoreOverlays()
        {
            UnityEngine.Rendering.RenderPipelineManager.beginContextRendering -= PreRender;
            foreach (var o in pausedOverlays) if (o != null) o.enabled = true;
            if (cam != null && maskSaved) cam.cullingMask = savedMask;
            pausedOverlays.Clear(); maskSaved = false;
        }

        // Cutscene files are 1-2 MB of JSON: read them ahead (in the background) so starting one never stalls a frame.
        static readonly Dictionary<string, System.Threading.Tasks.Task<Data>> preloads = new Dictionary<string, System.Threading.Tasks.Task<Data>>();

        /// <summary>Start reading Resources/Cutscenes/<name> on a worker thread (Play takes it from there).</summary>
        public static void Preload(string name)
        {
            if (preloads.ContainsKey(name)) return;
            var ta = Resources.Load<TextAsset>("Cutscenes/" + name);
            if (ta == null) return;
            string text = ta.text;
            preloads[name] = System.Threading.Tasks.Task.Run(() => JsonUtility.FromJson<Data>(text));
        }

        static Data Load(string name)
        {
            if (preloads.TryGetValue(name, out var job))
            {
                preloads.Remove(name);
                try { if (job.Wait(5000) && job.Result != null) return job.Result; }
                catch (Exception e) { Debug.LogWarning("[WFT cutscene] background read of " + name + " failed, reading it now: " + e.GetBaseException().Message); }
            }
            var ta = Resources.Load<TextAsset>("Cutscenes/" + name);
            return ta == null ? null : JsonUtility.FromJson<Data>(ta.text);
        }

        /// <summary>Load Resources/Cutscenes/<name> and start it (null if missing).</summary>
        public static WFT_CutscenePlayer Play(string name, Action<string> onEvent = null, Action onEnd = null, bool holdAtEnd = false, float startAt = 0f)
        {
            var d = Load(name);
            if (d == null) { Debug.LogWarning("[WFT cutscene] missing Resources/Cutscenes/" + name); return null; }
            var go = new GameObject("Cutscene " + name);
            var p = go.AddComponent<WFT_CutscenePlayer>();
            p.holdAtEnd = holdAtEnd;
            p.data = d;
            if (onEvent != null) p.OnEvent += onEvent;
            if (onEnd != null) p.OnEnd += onEnd;
            p.Begin(startAt);
            return p;
        }

        float playbackEnd;
        internal void StopBeforeEvent(string name)
        {
            var cue = data.events == null ? null : Array.Find(data.events, e => e.name == name);
            if (cue == null) return;
            // Hand off before the camera turns to the wicks and the friends announce their flames.
            float end = cue.t - .12f;
            if (data.cuts != null)
                foreach (int frame in data.cuts)
                {
                    float cutTime = frame / (float)data.fps;
                    if (cutTime <= cue.t && cue.t - cutTime < 2f) end = Mathf.Min(end,cutTime - .12f);
                }
            playbackEnd = Mathf.Min(playbackEnd,end);
        }
        bool CastleShot => data.name == "Cut5_Castle" || data.name == "Cut6_Hall";

        void Begin(float startAt)
        {
            Current = this;
            playbackEnd = data.duration;
            if (data.name == "Cut5_Castle" && data.lines != null && data.lines.Length > 0)
                playbackEnd = Mathf.Min(data.duration, data.lines[data.lines.Length - 1].t1);
            elephantSeat = data.events == null ? null : Array.Find(data.events, e => e.name == "phannySeated");
            loco = FindAnyObjectByType<DigiPhantLocomotion>();
            cam = loco != null && loco.followCamera != null ? loco.followCamera : Camera.main;
            if (loco != null) { savedFollow = loco.followElephant; loco.followElephant = false; }
            if (cam != null) { savedFov = cam.fieldOfView; savedNear = cam.nearClipPlane; savedCamPos = cam.transform.position; savedCamRot = cam.transform.rotation; cam.nearClipPlane = 0.05f; }
            foreach (var c in FindObjectsByType<DigiPhantController>(FindObjectsSortMode.None)) { controls.Add((c, c.showControls)); c.showControls = false; }
            foreach (var p in FindObjectsByType<DigiPhantCameraPreview>(FindObjectsSortMode.None)) { previews.Add((p, p.showPreview)); p.showPreview = false; }
            if (data.cuts != null) foreach (var c in data.cuts) cutSet.Add(c);
            if (data.elephant != null && data.elephant.bones != null && data.elephant.bones.Length > 0) SetupElephant();
            if (data.walkers != null)
                foreach (var w in data.walkers)
                {
                    if (w.id == "elephant") { walkers.Add(null); SetupElephantWalker(w); continue; }
                    var walker = new CompanionStride(w.id, w.scale, transform);
                    walkers.Add(walker);
                    if (w.kitchenPass != null && w.kitchenPass.sample != null && w.kitchenPass.sample.Length > 0)
                        kitchenSteps.Add(walker, new WFT_KitchenFootsteps(walker, w));
                    if (w.boarding != null && !string.IsNullOrEmpty(w.boarding.rider))
                    {
                        var pose = WFT_GiraffeBoardingPose.Create(walker, w);
                        if (pose != null) giraffePoses.Add(walker, pose);
                    }
                    if (w.id == "coal" && data.coalHop != null && data.coalHop.land > data.coalHop.takeoff)
                    {
                        var director = FindAnyObjectByType<BossDirector>();
                        if (director && director.seats.Count > 0)
                            coalPose = WFT_CoalBoardingPose.Create(walker, director.seats[0], w, data.coalHop);
                    }
                }
            if (data.props != null) foreach (var p in data.props) props.Add(BuildProp(p));
            if (data.hinge != null && data.hinge.names != null) SetupHinge();
            float entryTime = Mathf.Clamp(startAt, 0f, data.duration);
            if (data.events != null)
                foreach (var e in data.events)
                    if (e.t < entryTime) fired.Add(e.name);
            if (CastleShot)
            {
                float floor = data.walkers[0].pos[data.walkers[0].pos.Length - 2];
                if (standing && bones != null)
                    CastleContactShadow.Attach(standing, bones[Array.IndexOf(data.elephant.bones,"elephant_Pelvis_bone")], floor, .50f);
                foreach (var walker in walkers)
                    if (walker != null) CastleContactShadow.Attach(walker.Anchor, walker.Anchor, floor, .43f, true);
            }
            followingMazeCard = data.name == "Cut4_Forest" && Mathf.Approximately(entryTime,ForestBoardingStart);
            Playing = true; Clock = entryTime;
            if (data.name == "Cut1_Stairs") LightStairWindow();
            if (data.name == "Cut2_Station") FillStationDoorway();
            AbsorbOverlays();
            UnityEngine.Rendering.RenderPipelineManager.beginContextRendering += PreRender;
            Evaluate(Clock);
        }

        void Update() { Tick(Time.deltaTime); }

        public void Tick(float dt)
        {
            if (Holding) { HoldPose(); return; }
            if (!Playing) return;
            Clock += Mathf.Min(dt, 1f / 15f) * RateAt(Clock);   // a slow frame (a scene object waking up) does not skip the fade or the action
            if (Time.frameCount % 15 == 0) AbsorbOverlays();   // also one the ride adds while this plays
            Evaluate(Clock);
            bool any = false;
            if (data.events != null)
                foreach (var e in data.events)
                    if (Clock >= e.t && fired.Add(e.name)) { LastEvent = e.name; OnEvent?.Invoke(e.name); any = true; }
            if (Clock >= playbackEnd) { if (holdAtEnd) Hold(); else End(); }
            else if (any) Evaluate(Clock);   // an event may have moved the train / camera (moveTrain): this frame stays ours
        }

        /// <summary>holdAtEnd: the camera, the UI and the train parts go back to the game, the characters stay.</summary>
        void Hold()
        {
            ReleaseStairLight();
            Playing = false; Holding = true;
            endedAt = Time.unscaledTime;
            foreach (var (t, p0, r0) in hinged) if (t) t.SetPositionAndRotation(p0, r0);
            hinged.Clear();
            if (data.name != "Cut6_Hall") RestorePlayerDisplays();
            RestoreOverlays();
            // Both castle cuts hand their last shot to another castle camera owner.
            // Keep the final lens and pose until the puzzle or the birthday sequence takes ownership.
            if (!CastleShot)
            {
                if (cam) { cam.fieldOfView = savedFov; cam.nearClipPlane = savedNear; }
                if (loco) { loco.followElephant = savedFollow; if (savedFollow) loco.UpdateRailCamera(); }
            }
            HoldPose();
            if (Current == this) Current = null;
            OnEnd?.Invoke();
        }

        void RestorePlayerDisplays()
        {
            foreach (var (c, show) in controls) if (c) c.showControls = show;
            foreach (var (p, show) in previews) if (p) p.showPreview = show;
            controls.Clear(); previews.Clear();
        }

        void HoldPose()
        {
            var keepCam = cam; cam = null;
            Evaluate(playbackEnd);
            cam = keepCam;
        }

        /// <summary>Removes the characters a held cutscene left standing.</summary>
        public void Release()
        {
            if (!Holding) { End(); return; }
            Holding = false; Finished = true;
            RestorePlayerDisplays();
            foreach (var w in walkers) if (w != null && w.Anchor) Destroy(w.Anchor.gameObject);
            walkers.Clear();
            if (eleWalker) Destroy(eleWalker.gameObject);
            foreach (var p in props) if (p) Destroy(p.gameObject);
            props.Clear();
            if (standing) Destroy(standing.gameObject);
            Destroy(gameObject);
        }

        /// <summary>World foot point / heading of a walker on the last frame (null when it is not in this cutscene).</summary>
        public Vector3? WalkerEnd(string id, out float yaw)
        {
            yaw = 0f;
            if (data.walkers == null) return null;
            foreach (var w in data.walkers)
            {
                if (w.id != id) continue;
                int n = data.frameCount - 1;
                yaw = w.yaw[n];
                return V3(w.pos, n);
            }
            return null;
        }

        /// <summary>Stops, restores the camera and the UI, removes everything this cutscene made.</summary>
        public void End()
        {
            if (Holding) { Release(); return; }
            if (!Playing) return;
            ReleaseStairLight();
            Playing = false; Finished = true;
            endedAt = Time.unscaledTime;
            foreach (var w in walkers) if (w != null && w.Anchor) Destroy(w.Anchor.gameObject);
            walkers.Clear();
            if (eleWalker) Destroy(eleWalker.gameObject);
            foreach (var p in props) if (p) Destroy(p.gameObject);
            props.Clear();
            foreach (var (t, p0, r0) in hinged) if (t) t.SetPositionAndRotation(p0, r0);
            if (standing) Destroy(standing.gameObject);
            RestoreOverlays();
            foreach (var (c, show) in controls) if (c) c.showControls = show;
            foreach (var (p, show) in previews) if (p) p.showPreview = show;
            if (cam != null) { cam.fieldOfView = savedFov; cam.nearClipPlane = savedNear; }
            if (loco != null) { loco.followElephant = savedFollow; if (savedFollow) loco.UpdateRailCamera(); }
            else if (cam != null) cam.transform.SetPositionAndRotation(savedCamPos, savedCamRot);
            if (Current == this) Current = null;
            OnEnd?.Invoke();
            Destroy(gameObject, 0.5f);       // OnGUI keeps the black for the hand-over frame
        }

        // ---------------------------------------------------------------- evaluation
        static Vector3 V3(float[] a, int i) => new Vector3(a[i * 3], a[i * 3 + 1], a[i * 3 + 2]);
        static Quaternion Q4(float[] a, int i) => new Quaternion(a[i * 4], a[i * 4 + 1], a[i * 4 + 2], a[i * 4 + 3]);

        internal const float ForestBoardingStart = 4.15f;
        bool followingMazeCard;
        internal static bool ForestBoarding => Current && Current.Playing && Current.data.name == "Cut4_Forest";

        static void FrameForestPlatform(Camera view,Data clip)
        {
            int next = clip.cuts[0];
            Vector3 sight = V3(clip.camera.fwd,next);
            // This platform-side lens clears the pine boughs that overhang the track.
            view.transform.SetPositionAndRotation(V3(clip.camera.pos,next),Quaternion.LookRotation(sight,V3(clip.camera.up,next)));
            view.fieldOfView=clip.camera.fov[next];
        }

        public void Evaluate(float t)
        {
            int n = data.frameCount;
            float f = Mathf.Clamp(t * data.fps, 0f, n - 1);
            int i0 = Mathf.Min((int)f, n - 2);
            float w = Mathf.Clamp01(f - i0);
            // camera (never blended across a cut)
            if (cam != null && data.camera != null)
            {
                var cd = data.camera;
                float wc = cutSet.Contains(i0 + 1) ? 0f : w;
                var pos = Vector3.Lerp(V3(cd.pos, i0), V3(cd.pos, i0 + 1), wc);
                var fw = Vector3.Lerp(V3(cd.fwd, i0), V3(cd.fwd, i0 + 1), wc);
                var up = Vector3.Lerp(V3(cd.up, i0), V3(cd.up, i0 + 1), wc);
                float fov = Mathf.Lerp(cd.fov[i0], cd.fov[i0 + 1], wc);
                cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(fw, up));
                cam.fieldOfView = fov;
                if (data.name == "Cut4_Forest" && f < data.cuts[0])
                {
                    FrameForestPlatform(cam,data);
                }
                if (data.name == "Cut6_Hall" && data.cuts.Length > 0 && f < data.cuts[0])
                {
                    float u = Mathf.SmoothStep(0, 1, f / data.cuts[0]);
                    Vector3 eye = Vector3.Lerp(savedCamPos, new Vector3(5.25f, 31.85f, 182.6f), u);
                    Vector3 aim = new Vector3(0f, 32.15f, 183.4f);
                    cam.transform.SetPositionAndRotation(eye, Quaternion.Slerp(savedCamRot, Quaternion.LookRotation(aim-eye), u));
                    cam.fieldOfView = Mathf.Lerp(savedFov, 58f, u);
                }
            }
            // elephant
            if (standing != null)
            {
                var e = data.elephant; int nb = e.bones.Length;
                // The seated renderer becomes visible at the event on this same tick.
                bool on = f >= e.startFrame - 0.001f &&
                    (elephantSeat != null ? t < elephantSeat.t : f <= e.endFrame + 0.001f);
                if (standing.gameObject.activeSelf != on) standing.gameObject.SetActive(on);
                if (on)
                {
                    int frames = e.endFrame - e.startFrame + 1;
                    float fe = Mathf.Clamp(f - e.startFrame, 0f, frames - 1);
                    int j0 = Mathf.Min((int)fe, Mathf.Max(0, frames - 2));
                    float we = frames > 1 ? Mathf.Clamp01(fe - j0) : 0f;
                    int j1 = Mathf.Min(j0 + 1, frames - 1);
                    for (int b = 0; b < nb; b++)
                    {
                        var tr = bones[b];
                        if (tr == null) continue;
                        int a = j0 * nb + b, c = j1 * nb + b;
                        tr.SetPositionAndRotation(Vector3.Lerp(V3(e.pos, a), V3(e.pos, c), we), Quaternion.Slerp(Q4(e.rot, a), Q4(e.rot, c), we) * boneFix[b]);
                    }
                    foreach (var (mesh, shape, side) in softKnees)
                    {
                        float from = e.kneeWeights[2 * j0 + side];
                        float to = e.kneeWeights[2 * j1 + side];
                        mesh.SetBlendShapeWeight(shape, Mathf.LerpUnclamped(from, to, we) * 100f);
                    }
                    foreach (var surface in legSurfaces) surface.Sample();
                    if (hemShapes.Count > 0)
                    {
                        Vector3 hem = Vector3.LerpUnclamped(V3(e.hemWeights, j0), V3(e.hemWeights, j1), we) * 100f;
                        foreach (var (mesh, shape, channel) in hemShapes)
                            mesh.SetBlendShapeWeight(shape, hem[channel]);
                    }
                }
            }
            stairLight?.Sample(legSurfaces);
            // walkers
            for (int k = 0; k < walkers.Count; k++)
            {
                var wd = data.walkers[k]; var st = walkers[k];
                if (st == null) { PlaceElephantWalker(wd, f, i0, w); continue; }
                int a = Mathf.RoundToInt(f);
                bool hopping = coalPose != null && coalPose.Walker == st && coalPose.MovingAt(t);
                bool visible = wd.boarding != null && wd.boarding.seated > 0f
                    ? t < wd.boarding.seated
                    : wd.visible[Mathf.Min(a, n - 1)] != 0;
                if (wd.id == "coal" && data.coalHop != null && data.coalHop.seated > 0f)
                    visible = t < data.coalHop.seated;
                if (!hopping && !visible) { st.Anchor.gameObject.SetActive(false); continue; }
                var p = Vector3.Lerp(V3(wd.pos, i0), V3(wd.pos, i0 + 1), w);
                float yaw = Mathf.LerpAngle(wd.yaw[i0], wd.yaw[i0 + 1], w);
                float d = Mathf.Lerp(wd.dist[i0], wd.dist[i0 + 1], w);
                if (kitchenSteps.TryGetValue(st, out var approach) && wd.kitchenPass.Contains(f))
                    approach.Apply(f, p, yaw);
                else
                    st.Place(p, Quaternion.Euler(0, yaw, 0) * Vector3.forward, d, wd.still[Mathf.Min(a, n - 1)] == 1);
                if (hopping) coalPose.Apply(t);
                if (giraffePoses.TryGetValue(st, out var pose)) pose.Apply(t);
            }
            // props
            for (int k = 0; k < props.Count; k++)
            {
                float s = Mathf.Lerp(data.props[k].scale[i0], data.props[k].scale[i0 + 1], w);
                props[k].gameObject.SetActive(s > 1e-3f);
                props[k].localScale = Vector3.one * Mathf.Max(1e-3f, s);
            }
            // hinge
            if (hinged.Count > 0)
            {
                var h = data.hinge;
                int nf = h.angle.Length;
                float ang = Mathf.Lerp(h.angle[Mathf.Min(i0, nf - 1)], h.angle[Mathf.Min(i0 + 1, nf - 1)], w);
                var pivot = new Vector3(h.pivot[0], h.pivot[1], h.pivot[2]);
                var q = Quaternion.AngleAxis(ang, new Vector3(h.axis[0], h.axis[1], h.axis[2]));
                foreach (var (tr, p0, r0) in hinged) if (tr) tr.SetPositionAndRotation(pivot + q * (p0 - pivot), q * r0);
            }
        }

        // ---------------------------------------------------------------- elephant walker (L4: the ending's procedural rig)
        Transform eleWalker;
        RoyalRiderModeling.EndingSequence.ElephantRig eleRig;
        float eleScale = 0.55f, eleLastDist, eleSpeed, eleClock = -1f;
        /// <summary>The standing elephant a castle cutscene walks (null when it has none).</summary>
        public Transform ElephantWalker => eleWalker;

        void SetupElephantWalker(WalkerData w)
        {
            var ending = FindAnyObjectByType<RoyalRiderModeling.EndingSequence>(FindObjectsInactive.Include);
            if (ending == null || ending.standingElephantPrefab == null) { Debug.LogWarning("[WFT cutscene] no standing elephant prefab for the elephant walker"); return; }
            eleScale = w.scale > 0f ? w.scale : ending.elephantScale;
            eleWalker = Instantiate(ending.standingElephantPrefab, transform).transform;
            eleWalker.name = "Phanny (cutscene " + data.name + ")";
            eleWalker.localScale = Vector3.one * eleScale;
            foreach (var smr in eleWalker.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.updateWhenOffscreen = true;
            eleRig = new RoyalRiderModeling.EndingSequence.ElephantRig(eleWalker);
            eleWalker.gameObject.SetActive(false);
        }

        void PlaceElephantWalker(WalkerData wd, float f, int i0, float w)
        {
            if (eleWalker == null) return;
            int n = data.frameCount, a = Mathf.Min(Mathf.RoundToInt(f), n - 1);
            bool vis = wd.visible[a] == 1;
            if (eleWalker.gameObject.activeSelf != vis) eleWalker.gameObject.SetActive(vis);
            if (!vis) return;
            var p = Vector3.Lerp(V3(wd.pos, i0), V3(wd.pos, i0 + 1), w);
            float yaw = Mathf.LerpAngle(wd.yaw[i0], wd.yaw[i0 + 1], w);
            float d = Mathf.Lerp(wd.dist[i0], wd.dist[i0 + 1], w);
            bool still = wd.still[a] == 1;
            float t = f / data.fps, dt = eleClock < 0f ? 0f : Mathf.Max(0f, t - eleClock);
            if (dt > 1e-4f) eleSpeed = Mathf.Lerp(eleSpeed, Mathf.Abs(d - eleLastDist) / dt, Mathf.Clamp01(dt * 8f));
            eleLastDist = d; eleClock = t;
            eleWalker.SetPositionAndRotation(p + Vector3.up * (eleRig.FootOffset * eleScale + 0.025f), Quaternion.Euler(0f, yaw, 0f));
            // as the ending's lap: walking speed 0.78 while it moves, the phase from the distance walked
            eleRig.Apply(t, still ? 0f : Mathf.Max(0.3f, Mathf.Min(0.9f, eleSpeed)), d * 9f, 0f, 0f, Mathf.Clamp(dt, 0.001f, 0.045f));
        }

        // ---------------------------------------------------------------- elephant (the team's ending alignment)
        void SetupElephant()
        {
            bool stairs = data.name == "Cut1_Stairs";
            var prefab = stairs ? Resources.Load<GameObject>("Cutscenes/PalacePhanny") : null;
            if (stairs && !prefab)
            {
                Debug.LogError("[WFT cutscene] Cut1 needs its original PalacePhanny actor.");
                return;
            }
            if (!stairs)
            {
                var ending = FindAnyObjectByType<RoyalRiderModeling.EndingSequence>(FindObjectsInactive.Include);
                if (!ending || !ending.standingElephantPrefab) { Debug.LogWarning("[WFT cutscene] no standing elephant prefab"); return; }
                prefab = ending.standingElephantPrefab;
            }
            standing = Instantiate(prefab, transform).transform;
            standing.name = "Phanny (cutscene " + data.name + ")";
            standing.localScale = Vector3.one * data.elephant.rootScale;
            var e = data.elephant; int n = e.bones.Length;
            var map = new Dictionary<string, Transform>();
            foreach (var tr in standing.GetComponentsInChildren<Transform>(true)) if (!map.ContainsKey(tr.name)) map[tr.name] = tr;
            standing.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            hemShapes.Clear();
            softKnees.Clear();
            int poseCount = e.endFrame - e.startFrame + 1;
            bool hasCloth = e.hemWeights != null && e.hemWeights.Length == poseCount * 3;
            bool hasKnees = e.kneeWeights != null && e.kneeWeights.Length == poseCount * 2;
            var felt = hasKnees ? Resources.Load<Material>("Cutscenes/PalaceLegFelt") : null;
            var restM = new Dictionary<Transform, Matrix4x4>();
            foreach (var smr in standing.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.updateWhenOffscreen = true;
                if (smr.sharedMesh == null) continue;
                if (hasCloth || hasKnees)
                {
                    for (int shape = 0; shape < smr.sharedMesh.blendShapeCount; shape++)
                    {
                        string name = smr.sharedMesh.GetBlendShapeName(shape);
                        string key = name.Substring(name.LastIndexOf('.') + 1);
                        if (hasKnees && key == "PalaceKneeLeft") softKnees.Add((smr, shape, 0));
                        if (hasKnees && key == "PalaceKneeRight") softKnees.Add((smr, shape, 1));
                        int channel = Array.IndexOf(hemChannels, key);
                        if (hasCloth && channel >= 0) hemShapes.Add((smr, shape, channel));
                    }
                }
                if (hasKnees && (smr.name == "Single padded leg l" || smr.name == "Single padded leg r"))
                    legSurfaces.Add(new WFT_PalaceLegSurface(smr, felt));
                var bp = smr.sharedMesh.bindposes; var bs = smr.bones;
                for (int i = 0; i < bs.Length && i < bp.Length; i++)
                    if (bs[i] != null && !restM.ContainsKey(bs[i])) restM[bs[i]] = smr.transform.localToWorldMatrix * bp[i].inverse;
            }
            bones = new Transform[n]; boneFix = new Quaternion[n];
            var A = new Vector3[n]; var UA = new Quaternion[n]; var B = new Vector3[n]; var QB = new Quaternion[n];
            for (int i = 0; i < n; i++)
            {
                map.TryGetValue(e.bones[i], out bones[i]);
                Matrix4x4 m = bones[i] == null ? Matrix4x4.identity : restM.TryGetValue(bones[i], out var rm) ? rm : bones[i].localToWorldMatrix;
                A[i] = m.GetColumn(3);
                UA[i] = Quaternion.LookRotation(m.GetColumn(2), m.GetColumn(1));
                B[i] = V3(e.restPos, i);
                QB[i] = Q4(e.restRot, i);
            }
            int I(string s) => Array.IndexOf(e.bones, "elephant_" + s + "_bone");
            int ip = I("Pelvis"), ih = I("Head"), il = I("l_Femur"), ir = I("r_Femur");
            if (ip < 0 || ih < 0 || il < 0 || ir < 0 || bones[ip] == null) { Debug.LogWarning("[WFT cutscene] elephant bones not found"); return; }
            Quaternion Frame(Vector3[] P)
            {
                var x = (P[ir] - P[il]).normalized;
                var z = Vector3.Cross(x, P[ih] - P[ip]).normalized;
                return Quaternion.LookRotation(z, Vector3.Cross(z, x));
            }
            var R = Frame(B) * Quaternion.Inverse(Frame(A));
            var torso = new List<int>();
            foreach (var nm in new[] { "Pelvis", "Spine1", "Spine2", "Spine3", "Neck", "Head", "l_Scapula", "r_Scapula", "l_Femur", "r_Femur", "Tail1" })
            { int k = I(nm); if (k >= 0 && bones[k] != null) torso.Add(k); }
            Vector3 ma = Vector3.zero, mb = Vector3.zero;
            foreach (int i in torso) { ma += A[i]; mb += B[i]; }
            ma /= torso.Count; mb /= torso.Count;
            var T = mb - R * ma;
            float sq = 0f;
            foreach (int i in torso) sq += (R * A[i] + T - B[i]).sqrMagnitude;
            AlignResidual = Mathf.Sqrt(sq / torso.Count);
            var swing = new Quaternion[n];
            for (int i = 0; i < n; i++)
            {
                swing[i] = Quaternion.identity;
                if (bones[i] == null) continue;
                int child = -1;
                for (int c = 0; c < n; c++) if (bones[c] != null && bones[c].parent == bones[i]) { child = c; break; }
                if (child >= 0)
                {
                    var dB = B[child] - B[i]; var dU = R * (A[child] - A[i]);
                    if (dB.sqrMagnitude > 1e-8f && dU.sqrMagnitude > 1e-8f) swing[i] = Quaternion.FromToRotation(dB, dU);
                }
                else
                    for (int pIdx = 0; pIdx < n; pIdx++) if (bones[pIdx] != null && bones[i].parent == bones[pIdx]) { swing[i] = swing[pIdx]; break; }
            }
            standing.SetPositionAndRotation(T, R);
            for (int i = 0; i < n; i++) boneFix[i] = Quaternion.Inverse(swing[i] * QB[i]) * (R * UA[i]);
            if (AlignResidual > 0.02f) Debug.LogWarning($"[WFT cutscene] elephant rest pose differs from Blender by {AlignResidual:F3} m RMS");
            standing.gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- props and hinge
        static Material propMat;

        Transform BuildProp(PropData p)
        {
            var go = new GameObject("Cutscene prop " + p.name);
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(p.anchor[0], p.anchor[1], p.anchor[2]);
            int nm = Mathf.Max(1, p.colors.Length / 3);
            var subs = new List<int>[nm];
            for (int s = 0; s < nm; s++) subs[s] = new List<int>();
            int nv = p.verts.Length / 3;
            var vs = new Vector3[nv]; var ns = new Vector3[nv];
            for (int i = 0; i < nv; i++) { vs[i] = V3(p.verts, i); ns[i] = V3(p.normals, i); }
            for (int t = 0; t < p.triMat.Length; t++) { var sl = subs[Mathf.Clamp(p.triMat[t], 0, nm - 1)]; sl.Add(t * 3); sl.Add(t * 3 + 1); sl.Add(t * 3 + 2); }
            var mesh = new Mesh { name = p.name, indexFormat = nv > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.vertices = vs; mesh.normals = ns; mesh.subMeshCount = nm;
            for (int s = 0; s < nm; s++) mesh.SetTriangles(subs[s], s);
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var mats = new Material[nm];
            var shader = Shader.Find("WinterFairyTale/SoftSatin") ?? Shader.Find("Universal Render Pipeline/Lit");
            for (int s = 0; s < nm; s++)
            {
                var m = new Material(shader) { name = "M_Cutscene_" + (p.materials != null && s < p.materials.Length ? p.materials[s] : s.ToString()) };
                var c = new Color(p.colors[s * 3], p.colors[s * 3 + 1], p.colors[s * 3 + 2]);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                if (m.HasProperty("_Color")) m.SetColor("_Color", c);
                mats[s] = m;
            }
            mr.sharedMaterials = mats;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            go.SetActive(false);
            return go.transform;
        }

        void SetupHinge()
        {
            var root = loco != null ? loco.travelRoot : null;
            foreach (var nm in data.hinge.names)
            {
                // every part of that name (the bar has a pivot arm on each side, both named alike)
                int found = 0;
                if (root != null)
                    foreach (var c in root.GetComponentsInChildren<Transform>(true))
                        if (c.name == nm && !hinged.Exists(h => h.t == c)) { hinged.Add((c, c.position, c.rotation)); found++; }
                if (found == 0) Debug.LogWarning("[WFT cutscene] hinge part not found: " + nm);
            }
        }

        // ---------------------------------------------------------------- dialogue + fades
        // A line's speaker: "Phanny", the giraffes "Kwang" (crown) and "Soo" (top hat), or a fire friend by name (Toasty,
        // Bonbon, Wispy, Candler) in its small form; ":big" after the name shows the big form's portrait.
        static Story.Speaker SpeakerOf(string s)
        {
            int colon = s.IndexOf(':');
            string name = colon < 0 ? s : s.Substring(0, colon);
            bool big = colon >= 0 && s.Substring(colon + 1) == "big";
            string fire = name switch { "Toasty" => "coal", "Candler" => "candle", "Wispy" => "ghost", "Bonbon" => "giant", _ => null };
            if (fire != null) return Story.Fire(fire, big);
            return name switch
            {
                "Phanny" => Story.Phanny,
                "Kwang" => new Story.Speaker("Kwang", new Color(.86f, .45f, .62f), "giraffe_rosie"),
                "Soo" => new Story.Speaker("Soo", new Color(.40f, .52f, .80f), "giraffe_pip"),
                _ => new Story.Speaker(name, new Color(.5f, .4f, .7f), ""),
            };
        }

        /// <summary>How fast the clock runs at <paramref name="t"/> (a slow stretch, else 1).</summary>
        float RateAt(float t)
        {
            if (data.slow != null)
                foreach (var s in data.slow)
                    if (t >= s.t0 && t < s.t1 && s.rate > 0.05f) return s.rate;
            return 1f;
        }

        /// <summary>Real seconds the clock takes from <paramref name="a"/> to <paramref name="b"/> (slow stretches count longer).</summary>
        float RealSeconds(float a, float b)
        {
            if (b <= a) return 0f;
            float real = b - a;
            if (data.slow != null)
                foreach (var s in data.slow)
                {
                    if (s.rate <= 0.05f) continue;
                    float overlap = Mathf.Min(b, s.t1) - Mathf.Max(a, s.t0);
                    if (overlap > 0f) real += overlap * (1f / s.rate - 1f);
                }
            return real;
        }

        float FadeAlpha(float t)
        {
            float a = 0f;
            if (data.events == null) return a;
            foreach (var e in data.events)
            {
                if (e.name == "fadeIn" && data.name != "Cut6_Hall" && t >= e.t) a = Mathf.Max(a, 1f - Mathf.Clamp01((t - e.t) / 0.5f));
                if (e.name == "doorTransition")
                {
                    float fromCut = Mathf.InverseLerp(0.06f, 0.48f, Mathf.Abs(t - e.t));
                    a = Mathf.Max(a, 1f - Mathf.SmoothStep(0f, 1f, fromCut));
                }
                if (e.name == "fadeOut" && t >= e.t) a = Mathf.Max(a, Mathf.Clamp01((t - e.t) / 0.5f));
            }
            return a;
        }

        float endedAt;

        void OnGUI()
        {
            if (data == null) return;
            float t = Finished ? data.duration : Clock;
            float cardAge = BossRideNotice.ForestCardSeconds-.36f + t-ForestBoardingStart;
            if (Playing && followingMazeCard && cardAge < BossRideNotice.ForestCardSeconds)
                BossRideNotice.ForestFollowed(cardAge);
            else if (Playing && data.lines != null)
            {
                var m = GUI.matrix;
                GUI.matrix = FeltUI.Fit(1152, 648, out _);
                foreach (var l in data.lines)
                {
                    if (t < l.t0 || t > l.t1) continue;
                    float since = RealSeconds(l.t0, t), until = RealSeconds(t, l.t1);
                    float alpha = Mathf.SmoothStep(0, 1, Mathf.Min(since / 0.22f, until / 0.22f));
                    DialogueBox.DrawLine(new Story.Line(SpeakerOf(l.speaker), l.text), since, new Rect(40, 648 - 172, 700, 112), alpha);
                }
                GUI.matrix = m;
            }
            float fa = FadeAlpha(t);
            if (Finished) fa *= 1f - Mathf.Clamp01((Time.unscaledTime - endedAt) / 0.45f);   // back to the game: fade in
            if (fa > 0.001f)
            {
                if (black == null) { black = new Texture2D(1, 1); black.SetPixel(0, 0, Color.black); black.Apply(); }
                GUI.depth = -1000;
                var c = GUI.color; GUI.color = new Color(1, 1, 1, fa);
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), black);
                GUI.color = c;
            }
        }
    }
}
