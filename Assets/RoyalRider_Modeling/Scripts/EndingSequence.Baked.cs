using System;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using WinterFairyTale;

namespace RoyalRiderModeling
{
    // Baked playback of the ending animated in Blender (RoyalRider_Modeling_Blender/EndingCutscene.blend, exported by
    // export_ending_unity.py to Animation/EndingAnim.json). Characters and camera follow the Blender keys exactly;
    // the flames, speech bubbles, score, title and Play Again stay in EndingSequence and fire at the Blender markers.
    //  friends  : world position + yaw per frame; on the seat the pose is taken relative to the Unity seat
    //  elephant : world position + rotation of every bone per frame. The StandingElephant prefab is aligned to the
    //             Blender rest pose once (from its bind poses), and each bone gets a constant rest correction, so the
    //             result does not depend on FBX axis conventions. AlignResidual reports how well the rests match.
    //  camera   : one CinemachineCamera, position / forward / up / vertical FOV per frame, hard cuts kept
    //  bridge   : the little carpeted bridge Phanny walks over from the coach to the hall floor. Built here from the
    //             exported triangles (scene SoftSatin shader), scaled per frame as it blooms in.
    //  restraint: the elephant seat's lap bar folds forward-down about its hinge before Phanny stands up and walks out.
    public partial class EndingSequence
    {
        [Serializable] class BMarker { public string name; public float t; }
        [Serializable] class BFriend { public string id; public float[] seat; public float hopT; public float[] pos; }
        [Serializable] class BCheck { public int frame; public float[] min; public float[] max; }
        [Serializable] class BElephant { public int startFrame; public string[] bones; public float[] restPos; public float[] restRot; public float rootScale; public float[] pos; public float[] rot; public BCheck[] checks; }
        [Serializable] class BCamera { public float[] pos, fwd, up, fov; }
        [Serializable] class BBridge { public float[] anchor; public float[] scale; public float[] verts; public float[] normals; public int[] triMat; public float[] colors; public float[] metallic; public string[] materials; }
        [Serializable] class BRestraint { public string[] names; public string parent; public float[] pivot; public float[] rot; }
        [Serializable] class BData { public float fps; public int frameCount; public float duration; public BMarker[] markers; public BFriend[] friends; public BElephant elephant; public BCamera camera; public int[] cuts; public BBridge bridge; public BRestraint restraint; }

        class BakedFriend { public Transform t; public BFriend d; public Vector3 seatOffset; public CompanionStride walker; public GameObject gangway; public float[] travel; }

        BData baked;
        readonly List<BakedFriend> bakedFriends = new List<BakedFriend>();
        Transform[] bakedBones;
        Quaternion[] boneFix;
        CinemachineCamera bakedCam;
        HashSet<int> cutSet;
        Transform bakedBridge;
        readonly List<(Transform t, Vector3 pos, Quaternion rot)> bakedBar = new List<(Transform, Vector3, Quaternion)>();
        Vector3 barPivot;

        /// <summary>Number of lap bar parts found on the coach (2 expected), and whether the bridge was built.</summary>
        public int BakedBarParts => bakedBar.Count;
        public Transform BakedBridge => bakedBridge;

        public bool IsBaked => baked != null;
        /// <summary>RMS distance (m) between the prefab's rest bones and the Blender rest bones after alignment.</summary>
        public float AlignResidual { get; private set; } = -1f;
        /// <summary>Largest distance (m) between a Unity seat and the seat the Blender animation was made for.</summary>
        public float SeatMismatch { get; private set; }
        public int BakedBoneCount { get; private set; }
        public string AlignDetail { get; private set; } = "";
        public int BakedFriendCount => bakedFriends.Count;

        bool LoadBaked()
        {
            try { baked = JsonUtility.FromJson<BData>(bakedAnimation.text); }
            catch (Exception e) { Debug.LogWarning("EndingSequence: baked animation unreadable - " + e.Message); baked = null; return false; }
            if (baked == null || baked.friends == null || baked.camera == null || baked.frameCount < 2) { baked = null; return false; }
            float M(string n, float def) { foreach (var m in baked.markers) if (m.name == n) return m.t; return def; }
            float f1 = M("flame_1", T_Flame0);
            T_FlameStep = M("flame_2", f1 + T_FlameStep) - f1; T_Flame0 = f1;
            T_Cheer = M("cheer", T_Cheer); T_HopOff = M("hop_off", T_HopOff);
            T_Speech0 = M("say_birthday_on", T_Speech0); T_Speech1 = M("say_birthday_off", T_Speech1);
            T_Surprise = M("surprise", T_Surprise); T_Leap = M("leap", T_Leap);
            T_LeapDur = M("walk", T_Leap + T_LeapDur) - T_Leap;             // stand up, lap bar folds, bridge blooms; then Phanny walks out
            T_Walk = M("walk", T_Walk); T_Birthday = M("happy_birthday_on", T_Birthday); T_BirthdayEnd = M("happy_birthday_off", T_BirthdayEnd);
            T_Dance = M("dance", T_Dance); T_Final = M("final_ui", T_Final); T_DanceEnd = T_Final;
            originalFinalShot=T_Final;
            T_Final=T_Dance+LapSeconds+TitleDelay; T_DanceEnd=T_Final;
            Duration=T_Final+3.5f;
            ringCentre = new Vector3(0f, 29.89f, 175.55f);                 // the Blender dance ring (speech bubble anchor)
            cutSet = new HashSet<int>(baked.cuts ?? new int[0]);
            return true;
        }

        void SetupBakedActors()
        {
            CakeParadeAisle.Prepare();
            actors.Clear(); bakedFriends.Clear();
            var director = FindAnyObjectByType<BossDirector>();
            var byId = new Dictionary<string, BossActor>();
            if (director != null)
            {
                var bosses = new List<BossActor>(director.bosses);
                bosses.Sort((a, b) => a.order.CompareTo(b.order));
                for (int i = 0; i < bosses.Count; i++)
                {
                    var b = bosses[i];
                    if (b == null || b.cuteForm == null) continue;
                    if (!b.IsDefeated && forceCompanions) { b.Defeat(); if (i < director.seats.Count) b.SeatCute(director.seats[i]); }
                    if (b.IsDefeated) { b.cuteForm.gameObject.SetActive(true); byId[b.bossId.ToLowerInvariant()] = b; }
                }
            }
            float worst = 0f;
            foreach (var d in baked.friends)
            {
                if (!byId.TryGetValue(d.id, out var b)) continue;
                var t = b.cuteForm;
                var off = t.position - new Vector3(d.seat[0], d.seat[1], d.seat[2]);
                worst = Mathf.Max(worst, off.magnitude);
                t.SetParent(null, true);
                var travel=new float[d.pos.Length/4];
                for(int k=Mathf.RoundToInt(14*baked.fps)+1;k<travel.Length;k++)
                    travel[k]=travel[k-1]+Vector3.ProjectOnPlane(V4xyz(d.pos,k)-V4xyz(d.pos,k-1),Vector3.up).magnitude;
                bakedFriends.Add(new BakedFriend { t=t,d=d,seatOffset=off,travel=travel });
                actors.Add(new Actor { name = d.id, t = t, footOffset = CuteFootOffset(t) });
            }
            SeatMismatch = worst;

            seatedRider = GameObject.Find("Elephant Travel/Circus Elephant");
            if (standingElephantPrefab != null && baked.elephant != null && baked.elephant.bones != null && baked.elephant.bones.Length > 0)
            {
                standingRoot = Instantiate(standingElephantPrefab).transform;
                standingRoot.name = "Ending Standing Elephant";
                standingRoot.localScale = Vector3.one * baked.elephant.rootScale;
                AlignElephant();
                standingRoot.gameObject.SetActive(false);
                elephant = new Actor { name = "Elephant", t = standingRoot, isElephant = true };
                actors.Add(elephant);
            }
            SetupBakedProps();
        }

        void SetupBakedProps()
        {
            if (bakedBridge != null) Destroy(bakedBridge.gameObject);
            bakedBridge = null; bakedBar.Clear();
            PrepareRearExits();
            var rs = baked.restraint;
            if (rs != null && rs.names != null && rs.rot != null && rs.rot.Length >= 8)
            {
                var parent = GameObject.Find(rs.parent);
                barPivot = V3(rs.pivot, 0);
                if (parent != null)
                    foreach (var nm in rs.names)
                    {
                        var tr = parent.transform.Find(nm);
                        if (tr == null) foreach (var c in parent.GetComponentsInChildren<Transform>(true)) if (c.name == nm) { tr = c; break; }
                        if (tr != null) bakedBar.Add((tr, tr.position, tr.rotation));
                    }
                if (bakedBar.Count == 0) Debug.LogWarning("EndingSequence: lap bar not found under " + rs.parent);
            }
        }

        void AlignElephant()
        {
            var e = baked.elephant; int n = e.bones.Length;
            var map = new Dictionary<string, Transform>();
            foreach (var tr in standingRoot.GetComponentsInChildren<Transform>(true)) if (!map.ContainsKey(tr.name)) map[tr.name] = tr;
            standingRoot.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            // rest (bind) pose of every bone with the instance at the origin
            var restM = new Dictionary<Transform, Matrix4x4>();
            foreach (var smr in standingRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.updateWhenOffscreen = true;
                if (smr.sharedMesh == null) continue;
                var bp = smr.sharedMesh.bindposes; var bs = smr.bones;
                for (int i = 0; i < bs.Length && i < bp.Length; i++)
                    if (bs[i] != null && !restM.ContainsKey(bs[i])) restM[bs[i]] = smr.transform.localToWorldMatrix * bp[i].inverse;
            }
            bakedBones = new Transform[n]; boneFix = new Quaternion[n];
            var A = new Vector3[n]; var UA = new Quaternion[n]; var B = new Vector3[n]; var QB = new Quaternion[n];
            BakedBoneCount = 0;
            for (int i = 0; i < n; i++)
            {
                map.TryGetValue(e.bones[i], out bakedBones[i]);
                if (bakedBones[i] != null) BakedBoneCount++;
                Matrix4x4 m = bakedBones[i] == null ? Matrix4x4.identity : restM.TryGetValue(bakedBones[i], out var rm) ? rm : bakedBones[i].localToWorldMatrix;
                A[i] = m.GetColumn(3);
                UA[i] = Quaternion.LookRotation(m.GetColumn(2), m.GetColumn(1));
                B[i] = V3(e.restPos, i);
                QB[i] = Q4(e.restRot, i);
            }
            int I(string s) => Array.IndexOf(e.bones, "elephant_" + s + "_bone");
            int ip = I("Pelvis"), ih = I("Head"), il = I("l_Femur"), ir = I("r_Femur");
            if (ip < 0 || ih < 0 || il < 0 || ir < 0 || bakedBones[ip] == null) { Debug.LogWarning("EndingSequence: elephant bones not found"); return; }
            Quaternion Frame(Vector3[] P)
            {
                var x = (P[ir] - P[il]).normalized;
                var z = Vector3.Cross(x, P[ih] - P[ip]).normalized;
                return Quaternion.LookRotation(z, Vector3.Cross(z, x));
            }
            // The teammates' FBX was bound with the limbs in a different pose than the .blend rest pose (measured: toes
            // 38 cm apart, torso identical), so only the torso is used to place the prefab.
            var R = Frame(B) * Quaternion.Inverse(Frame(A));
            var torso = new List<int>();
            foreach (var nm in new[] { "Pelvis", "Spine1", "Spine2", "Spine3", "Neck", "Head", "l_Scapula", "r_Scapula", "l_Femur", "r_Femur", "Tail1" })
            { int k = I(nm); if (k >= 0 && bakedBones[k] != null) torso.Add(k); }
            Vector3 ma = Vector3.zero, mb = Vector3.zero;
            foreach (int i in torso) { ma += A[i]; mb += B[i]; }
            ma /= torso.Count; mb /= torso.Count;
            var T = mb - R * ma;
            float sq = 0f;
            foreach (int i in torso) sq += (R * A[i] + T - B[i]).sqrMagnitude;
            AlignResidual = Mathf.Sqrt(sq / torso.Count);
            // per-bone correction. Where the Unity bind pose bends a limb differently from the Blender rest, the Blender
            // rest rotation is first swung onto the Unity bone direction (towards its child); a leaf bone takes its
            // parent's swing. Matching bones get no swing.
            var swing = new Quaternion[n];
            float maxSwing = 0f;
            for (int i = 0; i < n; i++)
            {
                swing[i] = Quaternion.identity;
                if (bakedBones[i] == null) continue;
                int child = -1;
                for (int c = 0; c < n; c++) if (bakedBones[c] != null && bakedBones[c].parent == bakedBones[i]) { child = c; break; }
                if (child >= 0)
                {
                    var dB = B[child] - B[i]; var dU = R * (A[child] - A[i]);
                    if (dB.sqrMagnitude > 1e-8f && dU.sqrMagnitude > 1e-8f) swing[i] = Quaternion.FromToRotation(dB, dU);
                }
                else
                {
                    for (int pIdx = 0; pIdx < n; pIdx++) if (bakedBones[pIdx] != null && bakedBones[i].parent == bakedBones[pIdx]) { swing[i] = swing[pIdx]; break; }
                }
                maxSwing = Mathf.Max(maxSwing, Quaternion.Angle(Quaternion.identity, swing[i]));
            }
            float spread = maxSwing;
            {
                var sbd = new System.Text.StringBuilder();
                for (int i = 0; i < n; i++)
                {
                    if (bakedBones[i] == null || torso.Contains(i)) continue;
                    float r = (R * A[i] + T - B[i]).magnitude;
                    if (r > 0.03f) sbd.Append($" {e.bones[i].Replace("elephant_", "").Replace("_bone", "")} {r * 100f:F0}cm");
                }
                AlignDetail = $"torso {torso.Count} bones RMS {AlignResidual * 100f:F2} cm, largest limb swing {spread:F1} deg; limbs bound in another pose:{sbd}";
            }
            standingRoot.SetPositionAndRotation(T, R);
            for (int i = 0; i < n; i++) boneFix[i] = Quaternion.Inverse(swing[i] * QB[i]) * (R * UA[i]);
            if (AlignResidual > 0.02f) Debug.LogWarning($"EndingSequence: elephant rest pose differs from Blender by {AlignResidual:F3} m RMS");
        }

        void SetupBakedCamera()
        {
            foreach (var c in shotCams) if (c != null) Destroy(c.gameObject);
            shotCams.Clear();
            var go = new GameObject("Ending Camera (baked)");
            go.transform.SetParent(transform, false);
            bakedCam = go.AddComponent<CinemachineCamera>();
            bakedCam.Lens.NearClipPlane = 0.05f;
            bakedCam.Priority.Value = 20;
            shotCams.Add(bakedCam);
            var brain = handoff != null && handoff.GameCamera != null ? handoff.GameCamera.GetComponent<CinemachineBrain>() : null;
            if (brain != null) brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);
        }

        void EvaluateBaked(float t)
        {
            if(t>=T_Dance){Parade(t-T_Dance);return;}
            float f = Mathf.Clamp(t * baked.fps, 0f, baked.frameCount - 1);
            int i0 = Mathf.Min((int)f, baked.frameCount - 2);
            float w = Mathf.Clamp01(f - i0);
            float opened=Blend(T_HopOff-1.4f,T_HopOff-.65f,t);
            foreach(var side in dropSides)side.part.localScale=new Vector3(side.scale.x,side.scale.y*Mathf.Lerp(1,.035f,opened),side.scale.z);
            foreach (var bf in bakedFriends)
            {
                var p = Vector3.Lerp(V4xyz(bf.d.pos, i0), V4xyz(bf.d.pos, i0 + 1), w);
                float yaw = Mathf.LerpAngle(bf.d.pos[i0 * 4 + 3], bf.d.pos[(i0 + 1) * 4 + 3], w);
                BossExit(bf,t,p,yaw);
            }
            if (standingRoot != null && bakedBones != null && t >= T_Leap)
            {
                var e = baked.elephant; int n = e.bones.Length;
                int frames = e.pos.Length / (n * 3);
                float fe = Mathf.Clamp(JumpPoseTime(t)*baked.fps - e.startFrame, 0f, frames - 1);
                int j0 = Mathf.Min((int)fe, frames - 2);
                float we = Mathf.Clamp01(fe - j0);
                var offset=JumpOffset(t,Vector3.Lerp(V3(e.pos,j0*n),V3(e.pos,(j0+1)*n),we));
                for (int b = 0; b < n; b++)
                {
                    var tr = bakedBones[b];
                    if (tr == null) continue;
                    int a = j0 * n + b, c = (j0 + 1) * n + b;
                    tr.SetPositionAndRotation(offset+Vector3.Lerp(V3(e.pos, a), V3(e.pos, c), we), Quaternion.Slerp(Q4(e.rot, a), Q4(e.rot, c), we) * boneFix[b]);
                }
            }
            if (bakedBar.Count > 0)
            {
                var r = baked.restraint.rot;
                int nf = r.Length / 4;
                var q = Quaternion.Slerp(Q4(r, Mathf.Min(i0, nf - 1)), Q4(r, Mathf.Min(i0 + 1, nf - 1)), w);
                foreach (var (tr, p0, r0) in bakedBar) tr.SetPositionAndRotation(barPivot + q * (p0 - barPivot), q * r0);
            }
            if (bakedCam != null)
            {
                var cd = baked.camera;
                float wc = cutSet.Contains(i0 + 1) ? 0f : w;                   // hard cut: never blend across shots
                var pos = Vector3.Lerp(V3(cd.pos, i0), V3(cd.pos, i0 + 1), wc);
                var fwd = Vector3.Lerp(V3(cd.fwd, i0), V3(cd.fwd, i0 + 1), wc);
                var up = Vector3.Lerp(V3(cd.up, i0), V3(cd.up, i0 + 1), wc);
                float follow=Blend(12.65f,Launch,t)*(1-Blend(Touchdown+.45f,18.1f,t));
                Vector3 jumpLens=new Vector3(1.32f,32.35f,178.05f);
                var aim=Vector3.Lerp(new Vector3(0,31.12f,171.25f),new Vector3(0,30.7f,175.0f),Blend(Launch,Touchdown,t));
                aim.y+=.86f*Mathf.Sin(Mathf.PI*Mathf.InverseLerp(Launch,Touchdown,t));
                bakedCam.transform.SetPositionAndRotation(Vector3.Lerp(pos,jumpLens,follow),Quaternion.Slerp(Quaternion.LookRotation(fwd,up),Quaternion.LookRotation(aim-jumpLens),follow));
                bakedCam.Lens.FieldOfView = Mathf.Lerp(Mathf.Lerp(cd.fov[i0], cd.fov[i0 + 1], wc),46f,follow);
            }
        }

        /// <summary>Fidelity check: the elephant's deformed mesh bounds in Unity vs the Blender bounds at the same frames.
        /// Leaves the cutscene at the last checked frame.</summary>
        public float BakedBoundsError(out string detail)
        {
            detail = "";
            if (baked?.elephant?.checks == null || standingRoot == null) return float.MaxValue;
            float worst = 0f; var sb = new System.Text.StringBuilder(); var tmp = new Mesh();
            bool wasActive = standingRoot.gameObject.activeSelf;
            standingRoot.gameObject.SetActive(true);
            int skipped = 0;
            foreach (var c in baked.elephant.checks)
            {
                float t = c.frame / baked.fps;
                if (t < 22.4f || t >= T_Dance) continue;
                EvaluateBaked(t);
                Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity;
                foreach (var r in standingRoot.GetComponentsInChildren<Renderer>())
                {
                    if (!r.enabled) continue;
                    if (r is SkinnedMeshRenderer smr)
                    {
                        smr.BakeMesh(tmp, false);
                        var M = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                        foreach (var v in tmp.vertices) { var p = M.MultiplyPoint3x4(v); lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p); }
                    }
                    else if (r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null && mf.sharedMesh.isReadable)
                    {
                        var M = r.transform.localToWorldMatrix;
                        foreach (var v in mf.sharedMesh.vertices) { var p = M.MultiplyPoint3x4(v); lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p); }
                    }
                    else skipped++;
                }
                var bl = new Vector3(c.min[0], c.min[1], c.min[2]); var bh = new Vector3(c.max[0], c.max[1], c.max[2]);
                float err = Mathf.Max((lo - bl).magnitude, (hi - bh).magnitude);
                worst = Mathf.Max(worst, err);
                sb.Append($" {t:F1}s {err * 100f:F1}cm");
            }
            standingRoot.gameObject.SetActive(wasActive);
            Destroy(tmp);
            detail = sb.ToString() + (skipped > 0 ? $" ({skipped} unreadable mesh renderers left out)" : "");
            return sb.Length > 0 ? worst : float.MaxValue;
        }

        static Vector3 V3(float[] a, int i) => new Vector3(a[i * 3], a[i * 3 + 1], a[i * 3 + 2]);
        static Vector3 V4xyz(float[] a, int i) => new Vector3(a[i * 4], a[i * 4 + 1], a[i * 4 + 2]);
        static Quaternion Q4(float[] a, int i) => new Quaternion(a[i * 4], a[i * 4 + 1], a[i * 4 + 2], a[i * 4 + 3]);
    }
}
