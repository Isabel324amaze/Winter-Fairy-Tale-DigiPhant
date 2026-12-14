// Winter Fairy Tale - boss "coal" (station 1): a grumpy fluffy soot cloud on four stubby legs.
//   boss form   round cluster of faceted plum-black puffs, big cream eyes under heavy slanted lids and brow puffs,
//               tiny frown, a thin glowing ember crescent on its left cheek, golden 4-point sparks circling above
//               its head / near the floor and swaying around its sides (never parked in front of the face)
//   cute form   Little Coal (BlenderModels/XiaoMeiQiu), the friend it turns into after the fight: rigged model
//               ExternalModels/XiaoMeiQiu.fbx - glossy coal bubbles around a smooth face, glowing golden closed eyes,
//               pink blush, one fang. A tall egg of coal bubbles (1.35x taller than the original ball, the face and
//               bubbles keep their size) with long arms that reach the lap bar, golden ember crack under the face,
//               golden toes - close to the other friends' height (~1 m) but no wider than the seat (0.58 m).
//               Skeleton Root > Body > Arm_L/R > Hand_L/R, Root > Leg_L/R > Foot_L/R. It sits in the coaster seat
//               with the "Sit" clip (paws on the lap bar, breathing, kicking
//               feet, a pat on the bar, a cheer with both arms up), played by an Animator in play mode and sampled by
//               BossRig in the editor (previews, ride-test). Without the FBX the older procedural friend is built.
// All helpers / constants are prefixed "Coal" / "BossCoal" (three other boss files share this partial class).
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace WinterFairyTale.EditorTools
{
    public static partial class WFT_Builder
    {
        const string CoalBody = "M_Boss_Coal_Body", CoalBody2 = "M_Boss_Coal_Body2", CoalEye = "M_Boss_Coal_Eye", CoalInk = "M_Boss_Coal_Ink",
            CoalEmber = "M_Boss_Coal_Ember", CoalEmberCore = "M_Boss_Coal_EmberCore", CoalEmberDim = "M_Boss_Coal_EmberDim", CoalPad = "M_Boss_Coal_Pad";
        // rigged friendly form (Little Coal)
        const string CoalSkin = "M_Boss_Coal_Skin", CoalSkin2 = "M_Boss_Coal_Skin2", CoalGold = "M_Boss_Coal_Gold", CoalBlush = "M_Boss_Coal_Blush",
            CoalBlushLine = "M_Boss_Coal_BlushLine", CoalFang = "M_Boss_Coal_Fang";
        const string CoalRigFbx = WFT_ModelImport_XiaoMeiQiu.ModelPath;
        const float CoalRigScale = 0.30f;                              // must match SEAT_SCALE in build_coalball.py (the Sit clip aims the paws at the lap bar for it)
        static readonly Vector3 CoalRigPaw = new Vector3(0.22f, 0.40f, 0.31f);   // paw centre on the lap bar (bar y 0.35, z 0.32, radius 0.04) = SEAT_PAW

        static void BossCoalMaterials()
        {
            // "black" = very dark plum with a soft lavender rim so the puffs read as fluffy against the pastel world
            var b = Satin(CoalBody, C(0.17f, 0.115f, 0.175f), 0.06f, 0f, 0.65f, 0f, 0.65f);
            b.SetColor("_ShadowTint", new Color(0.76f, 0.60f, 0.86f)); b.SetColor("_RimColor", new Color(0.80f, 0.66f, 1.0f)); b.SetFloat("_RimPower", 2.5f); b.SetFloat("_ShadowLift", 0.3f);
            var b2 = Satin(CoalBody2, C(0.225f, 0.155f, 0.23f), 0.06f, 0f, 0.65f, 0f, 0.65f);
            b2.SetColor("_ShadowTint", new Color(0.76f, 0.60f, 0.86f)); b2.SetColor("_RimColor", new Color(0.85f, 0.68f, 0.98f)); b2.SetFloat("_RimPower", 2.5f); b2.SetFloat("_ShadowLift", 0.3f);
            var e = Satin(CoalEye, C(1.0f, 0.95f, 0.84f), 0.5f, 0f, 0.15f, 0.7f, 0.6f);
            e.SetColor("_ShadowTint", new Color(0.92f, 0.86f, 0.95f));
            Glow(CoalInk, new Color(0.035f, 0.018f, 0.045f));               // pupils, mouth (unlit, stays dark)
            Glow(CoalEmber, new Color(1.8f, 0.80f, 0.10f));                  // ember crack, sparks, sleepy eyes
            Glow(CoalEmberCore, new Color(2.6f, 2.0f, 0.7f));               // hot core of the crack
            Glow(CoalEmberDim, new Color(0.70f, 0.22f, 0.04f));             // cooling orange edge around the crack (fake glow halo)
            var pad = Satin(CoalPad, C(1.0f, 0.74f, 0.16f), 0.5f, 0.1f, 0.2f, 0.4f, 0.8f);  // golden toe pads
            pad.SetColor("_ShadowTint", new Color(1.0f, 0.82f, 0.62f)); pad.SetColor("_RimColor", new Color(1.0f, 0.9f, 0.6f));
            // Little Coal: glossy coal-grey bubbles (clear coat gives the bright highlight on every bubble), lavender shade and rim
            var sk = Satin(CoalSkin, C(0.165f, 0.152f, 0.19f), 0.35f, 0f, 0.45f, 0.9f, 0.35f);
            sk.SetColor("_ShadowTint", new Color(0.74f, 0.66f, 0.88f)); sk.SetColor("_RimColor", new Color(0.80f, 0.70f, 1.0f)); sk.SetFloat("_RimPower", 2.8f); sk.SetFloat("_ShadowLift", 0.25f);
            var sk2 = Satin(CoalSkin2, C(0.145f, 0.133f, 0.17f), 0.35f, 0f, 0.45f, 0.9f, 0.35f);
            sk2.SetColor("_ShadowTint", new Color(0.74f, 0.66f, 0.88f)); sk2.SetColor("_RimColor", new Color(0.80f, 0.70f, 1.0f)); sk2.SetFloat("_RimPower", 2.8f); sk2.SetFloat("_ShadowLift", 0.25f);
            Glow(CoalGold, new Color(1.7f, 1.12f, 0.2f));                    // glowing closed eyes + ember crack (max channel ~1.7, see CLAUDE.md)
            var bl = Satin(CoalBlush, C(0.93f, 0.56f, 0.68f), 0.3f, 0f, 0.3f, 0.2f, 0.6f);
            bl.SetColor("_ShadowTint", new Color(0.95f, 0.80f, 0.90f));
            Satin(CoalBlushLine, C(0.70f, 0.33f, 0.48f), 0.2f, 0f, 0.1f, 0f, 0.5f);
            Satin(CoalFang, C(0.97f, 0.95f, 0.98f), 0.5f, 0f, 0.2f, 0.6f, 0.6f);
        }

        // ------------------------------------------------------------------ mesh helpers
        static readonly Dictionary<int, Vector3[]> CoalIcoPos = new Dictionary<int, Vector3[]>();
        static readonly Dictionary<int, int[]> CoalIcoTri = new Dictionary<int, int[]>();

        static void CoalIco(int subdiv, out Vector3[] pos, out int[] tri)
        {
            if (CoalIcoPos.TryGetValue(subdiv, out pos) && CoalIcoTri.TryGetValue(subdiv, out tri)) return;
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            var p = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1)
            };
            for (int i = 0; i < p.Count; i++) p[i] = p[i].normalized;
            var f = new List<int>
            {
                0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1
            };
            for (int sd = 0; sd < subdiv; sd++)
            {
                var cache = new Dictionary<long, int>();
                var nf = new List<int>(f.Count * 4);
                for (int k = 0; k < f.Count; k += 3)
                {
                    int a = f[k], b = f[k + 1], c = f[k + 2];
                    int ab = CoalMid(p, cache, a, b), bc = CoalMid(p, cache, b, c), ca = CoalMid(p, cache, c, a);
                    nf.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                f = nf;
            }
            pos = p.ToArray(); tri = f.ToArray();
            CoalIcoPos[subdiv] = pos; CoalIcoTri[subdiv] = tri;
        }

        static int CoalMid(List<Vector3> pos, Dictionary<long, int> cache, int a, int b)
        {
            long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
            int r;
            if (cache.TryGetValue(key, out r)) return r;
            pos.Add(((pos[a] + pos[b]) * 0.5f).normalized);
            r = pos.Count - 1;
            cache[key] = r;
            return r;
        }

        /// <summary>Faceted (flat-shaded) lumpy puff: noisy icosphere with its own vertices per triangle.</summary>
        static void CoalPuff(MeshBuilder mb, int s, Vector3 c, Vector3 radii, int subdiv, float amp, int seed, float freq = 2.3f)
        {
            Vector3[] pos; int[] tri;
            CoalIco(subdiv, out pos, out tri);
            var off = new Vector3(seed * 1.37f, seed * 2.11f, seed * 0.73f);
            var p = new Vector3[pos.Length];
            for (int i = 0; i < pos.Length; i++)
            {
                float d = 1f + amp * WNoise.Fbm(pos[i] * freq + off, 2, seed);
                p[i] = c + Vector3.Scale(pos[i] * d, radii);
            }
            Vector3 wc = mb.M.MultiplyPoint3x4(c);
            for (int k = 0; k < tri.Length; k += 3)
            {
                int a = mb.V(p[tri[k]]), b = mb.V(p[tri[k + 1]]), cc = mb.V(p[tri[k + 2]]);
                mb.TriOutward(s, a, b, cc, wc);
            }
        }
        static void CoalPuff(MeshBuilder mb, int s, Vector3 c, float r, int subdiv, float amp, int seed) { CoalPuff(mb, s, c, Vector3.one * r, subdiv, amp, seed); }

        /// <summary>Heavy eyelid: the part of an ellipsoid above the plane dot(p - c, n) = d (flat underside, faceted).</summary>
        static void CoalCap(MeshBuilder mb, int s, Vector3 c, Vector3 radii, int subdiv, Vector3 n, float d)
        {
            Vector3[] pos; int[] tri;
            CoalIco(subdiv, out pos, out tri);
            n.Normalize();
            var p = new Vector3[pos.Length];
            for (int i = 0; i < pos.Length; i++)
            {
                Vector3 q = Vector3.Scale(pos[i], radii);
                float k = Vector3.Dot(q, n) - d;
                if (k < 0f) q -= n * k;
                p[i] = c + q;
            }
            Vector3 wc = mb.M.MultiplyPoint3x4(c + n * (d + Mathf.Min(radii.x, Mathf.Min(radii.y, radii.z)) * 0.3f));
            for (int k = 0; k < tri.Length; k += 3)
            {
                Vector3 pa = p[tri[k]], pb = p[tri[k + 1]], pc = p[tri[k + 2]];
                if (Vector3.Cross(pb - pa, pc - pa).sqrMagnitude < 1e-12f) continue;
                int a = mb.V(pa), b = mb.V(pb), cc = mb.V(pc);
                mb.TriOutward(s, a, b, cc, wc);
            }
        }

        /// <summary>Crescent ribbon lying on a sphere of radius R. Built in the frame of a part whose pivot sits on the
        /// sphere surface and whose local +Z points out of it. The centre line is a circle arc in the tangent plane
        /// (tangent units: 1 = R): centre cen, radius rho, angles a0..a1 (degrees); the width tapers to the tips.</summary>
        static void CoalCrescent(MeshBuilder mb, int s, float R, Vector2 cen, float rho, float a0, float a1, float halfW, float lift, float ridge, int seg, float jag = 0f)
        {
            Vector3 pi = Vector3.zero, pm = Vector3.zero, po = Vector3.zero;
            for (int i = 0; i <= seg; i++)
            {
                float t = i / (float)seg, a = Mathf.Lerp(a0, a1, t) * Mathf.Deg2Rad;
                float w = halfW * Mathf.Pow(Mathf.Sin(Mathf.PI * t), 0.75f);
                float rr = rho + jag * Mathf.Sin(i * 2.4f) * Mathf.Sin(Mathf.PI * t);
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Vector3 qi = CoalOnSphere(cen + dir * (rr - w), R * lift, R), qm = CoalOnSphere(cen + dir * rr, R * ridge, R), qo = CoalOnSphere(cen + dir * (rr + w), R * lift, R);
                if (i > 0)
                {
                    mb.QuadFacing(s, pi, pm, qm, qi, Vector3.forward);
                    mb.QuadFacing(s, pm, po, qo, qm, Vector3.forward);
                }
                pi = qi; pm = qm; po = qo;
            }
        }
        static Vector3 CoalOnSphere(Vector2 q, float rad, float R) { return new Vector3(q.x, q.y, 1f).normalized * rad - new Vector3(0f, 0f, R); }

        /// <summary>Little ridge-shaped arc drawn on a face (closed eye, mouth): built around the origin facing +Z.
        /// sag > 0: the middle hangs down (smile / sleepy eye); sag < 0: frown. zR = radius of the surface it wraps.</summary>
        static void CoalFaceArc(MeshBuilder mb, int s, float halfW, float sag, float thick, float zR, int seg)
        {
            Vector3 pt = Vector3.zero, pm = Vector3.zero, pb = Vector3.zero;
            for (int i = 0; i <= seg; i++)
            {
                float u = -1f + 2f * i / seg, x = u * halfW, k = 1f - u * u;
                float y = -sag * k, th = thick * (0.3f + 0.7f * k), z = -(x * x) / (2f * zR);
                Vector3 qt = new Vector3(x, y + th, z), qm = new Vector3(x, y, z + th * 0.8f), qb = new Vector3(x, y - th, z);
                if (i > 0)
                {
                    mb.QuadFacing(s, pt, pm, qm, qt, new Vector3(0f, 0.5f, 1f));
                    mb.QuadFacing(s, pm, pb, qb, qm, new Vector3(0f, -0.5f, 1f));
                }
                pt = qt; pm = qm; pb = qb;
            }
        }

        /// <summary>Point on the front (+Z) side of an ellipsoid at the given x / y, with the surface normal.</summary>
        static Vector3 CoalOnFront(Vector3 c, Vector3 r, float x, float y, out Vector3 n)
        {
            float dx = (x - c.x) / r.x, dy = (y - c.y) / r.y, dz = Mathf.Sqrt(Mathf.Max(0.0001f, 1f - dx * dx - dy * dy));
            n = new Vector3(dx / r.x, dy / r.y, dz / r.z).normalized;
            return new Vector3(x, y, c.z + r.z * dz);
        }

        /// <summary>Golden ember spark: two crossed 4-point stars (reads as a star from every side).</summary>
        static MeshBuilder CoalSpark(float R)
        {
            var mb = new MeshBuilder(1);
            mb.Push(Vector3.zero, Quaternion.identity, new Vector3(0.8f, 1.25f, 0.8f));
            mb.Star(0, Vector3.zero, Vector3.right, Vector3.up, Vector3.forward, 4, R, R * 0.27f, R * 0.2f);
            mb.Star(0, Vector3.zero, Vector3.forward, Vector3.up, Vector3.right, 4, R, R * 0.27f, R * 0.2f);
            mb.Pop();
            return mb;
        }

        // ------------------------------------------------------------------ the boss
        static void BuildBossCoal()
        {
            BuildBossCoalBoss();
            BuildBossCoalCute();
            // the team's walk skin is for the procedural friend's legs (FootL/R, PawL/R); the rigged XiaoMeiQiu FBX has its own Walk clip
            if (CuteForm.Find("FootL") != null && CuteForm.Find("PawL") != null) CoalWalkSkin.Bind(CuteForm);
        }

        /// <summary>Material of the rigged model for one of its FBX material slots.</summary>
        static string CoalRigMat(string slot)
        {
            switch (slot.Replace(" (Instance)", "").Trim())
            {
                case "CoalB": return CoalSkin2;
                case "GoldGlow": case "Ember": return CoalGold;
                case "GoldPad": return CoalPad;
                case "Blush": return CoalBlush;
                case "BlushLine": return CoalBlushLine;
                case "Ink": return CoalInk;
                case "Fang": return CoalFang;
                default: return CoalSkin;
            }
        }

        /// <summary>Animator for the rigged friendly form: one looping state, Sit.</summary>
        static RuntimeAnimatorController CoalRigController(Dictionary<string, AnimationClip> clips)
        {
            MakeFolder(Gen + "/Animation");
            var ac = AnimatorController.CreateAnimatorControllerAtPath(Gen + "/Animation/Boss_coal_Cute.controller");
            var sm = ac.layers[0].stateMachine;
            var sit = sm.AddState("Sit"); sit.motion = clips["Sit"];
            sm.defaultState = sit;
            return ac;
        }

        // ------------------------------------------------------------------ the friendly form (origin = seat point)
        static void BuildBossCoalCute()
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(CoalRigFbx);
            var clips = new Dictionary<string, AnimationClip>();
            foreach (var c in AssetDatabase.LoadAllAssetsAtPath(CoalRigFbx).OfType<AnimationClip>())
                if (!c.name.StartsWith("__preview__")) clips[c.name] = c;
            if (fbx == null || !clips.ContainsKey("Sit"))
            {
                Log("  WARN boss 'coal': " + CoalRigFbx + (fbx == null ? " is missing" : " has no Sit clip (found: " + string.Join(", ", clips.Keys) + ")") + " - building the procedural friendly form");
                BuildBossCoalCuteProcedural();
                return;
            }
            var model = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            model.name = "XiaoMeiQiu";
            model.transform.SetParent(CuteForm, false);
            model.transform.localScale = Vector3.one * CoalRigScale;
            model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // the FBX faces -Z; the friend faces +Z (forward in the seat)
            int tris = 0;
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var src = smr.sharedMaterials;
                var ms = new Material[src.Length];
                for (int i = 0; i < ms.Length; i++) ms[i] = Mat(CoalRigMat(src[i] != null ? src[i].name : ""));
                smr.sharedMaterials = ms;
                smr.shadowCastingMode = ShadowCastingMode.On;
                if (smr.sharedMesh != null) tris += smr.sharedMesh.triangles.Length / 3;
                bossActor_partCount++;
            }
            var anim = model.GetComponent<Animator>();
            if (anim == null) anim = model.AddComponent<Animator>();
            anim.runtimeAnimatorController = CoalRigController(clips);
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            var rig = bossRoot.AddComponent<BossRig>();
            rig.animator = anim; rig.idle = clips["Sit"];
            AnimationClip walk; if (clips.TryGetValue("Walk", out walk)) rig.walk = walk;
            bossActor.rig = rig;
            // check that the clip really moves the bones (wrong bone paths would leave the model standing in its rest pose)
            Transform armL = model.GetComponentsInChildren<Transform>().FirstOrDefault(x => x.name == "Arm_L");
            float sitLen = clips["Sit"].length;
            if (armL != null)
            {
                rig.Pose(0f, false); Quaternion a0 = armL.localRotation;
                rig.Pose(sitLen * 0.675f, false); Quaternion a1 = armL.localRotation;   // top of the cheer
                float moved = Quaternion.Angle(a0, a1);
                Log((moved > 60f ? "  " : "  FAIL ") + "boss 'coal' friend rig: Arm_L turns " + moved.ToString("F0") + " deg in the cheer (expect ~110)");
            }
            else Log("  FAIL boss 'coal' friend rig: no Arm_L bone in " + CoalRigFbx);
            // seat fit over the whole loop (sampled skinned mesh, in the friend form's space) and the paws on the lap bar
            Vector3 lo = Vector3.one * 1e9f, hi = -Vector3.one * 1e9f;
            var bones = model.GetComponentsInChildren<Transform>();
            Transform handL = bones.FirstOrDefault(x => x.name == "Hand_L"), handR = bones.FirstOrDefault(x => x.name == "Hand_R");
            float pawOff = 0f; int pawN = 0;
            var baked = new Mesh();
            for (int k = 0; k < 12; k++)
            {
                float u = k / 12f;
                rig.Pose(sitLen * u, false);
                if (handL != null && handR != null && (u < 0.5f || u > 0.86f))          // outside the cheer
                {
                    Vector3 pl = CuteForm.InverseTransformPoint(handL.position), pr = CuteForm.InverseTransformPoint(handR.position);
                    // the rig's left is the friend's right after the 180 degree turn: compare each paw with its own side
                    pawOff = Mathf.Max(pawOff, Vector3.Distance(pl, new Vector3(Mathf.Sign(pl.x) * CoalRigPaw.x, CoalRigPaw.y, CoalRigPaw.z)),
                        Vector3.Distance(pr, new Vector3(Mathf.Sign(pr.x) * CoalRigPaw.x, CoalRigPaw.y, CoalRigPaw.z)));
                    pawN++;
                }
                foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    smr.BakeMesh(baked, true);                       // unscaled vertices here (the 0.335 is on the model root, not this transform)
                    foreach (var v in baked.vertices)
                    {
                        Vector3 q = CuteForm.InverseTransformPoint(smr.transform.TransformPoint(v));
                        lo = Vector3.Min(lo, q); hi = Vector3.Max(hi, q);
                    }
                }
            }
            UnityEngine.Object.DestroyImmediate(baked);
            rig.Pose(0f, false);
            float width = hi.x - lo.x;
            Log((width <= 0.6f ? "  " : "  FAIL ") + "boss 'coal' friend rig: " + CoalRigFbx + " x" + CoalRigScale + ", " + tris + " skinned triangles, clips " + string.Join(" / ", clips.Keys)
                + "; seated over the loop x " + lo.x.ToString("F2") + ".." + hi.x.ToString("F2") + " y " + lo.y.ToString("F2") + ".." + hi.y.ToString("F2") + " z " + lo.z.ToString("F2") + ".." + hi.z.ToString("F2")
                + " (width limit 0.58 m, the other friends are ~1 m tall)");
            if (pawN == 0) Log("  WARN boss 'coal' friend rig: no Hand_L / Hand_R bones - paws on the lap bar not checked (re-export with rig_coalball.py)");
            else Log((pawOff <= 0.05f ? "  " : "  WARN ") + "boss 'coal' friend rig: paws on the lap bar within " + (pawOff * 100f).ToString("F1") + " cm of " + CoalRigPaw.ToString("F3") + " (outside the cheer, limit 5 cm)");
        }

        static void BuildBossCoalBoss()
        {
            const float BY = 0.67f;                                    // body centre height
            var body = BossGroup(BossForm, "Body", new Vector3(0f, BY, 0f));
            body.localRotation = Quaternion.Euler(-10f, 0f, 0f);      // chin up: the riders look down at it from the train (about 30 degrees)
            BossMotion(body, new Vector3(0f, 0.024f, 0f), 2.2f, new Vector3(1.5f, 3.5f, 2.8f), 1.3f, new Vector3(0.032f, -0.038f, 0.032f), 2.2f);

            // ---- static core of the cloud (positions relative to the body centre): a round ball of similar-sized puffs
            Vector3 faceC = new Vector3(0f, -0.06f, 0.20f), faceR = new Vector3(0.40f, 0.30f, 0.34f);
            var core = new MeshBuilder(2);
            CoalPuff(core, 0, Vector3.zero, new Vector3(0.60f, 0.40f, 0.45f), 2, 0.10f, 11);
            CoalPuff(core, 0, faceC, faceR, 2, 0.04f, 12);
            var still = new[]
            {
                new Vector4(0.49f, 0.03f, 0.24f, 0.22f),                                              // temple beside the left eye
                new Vector4(0.34f, 0.25f, -0.20f, 0.24f), new Vector4(-0.34f, 0.25f, -0.20f, 0.24f),   // upper back
                new Vector4(0.46f, 0.00f, -0.27f, 0.25f), new Vector4(-0.46f, 0.00f, -0.27f, 0.25f), new Vector4(0f, 0f, -0.42f, 0.26f),
                new Vector4(0.00f, -0.36f, 0.22f, 0.19f),                                             // chin
                new Vector4(0.47f, -0.22f, -0.06f, 0.23f), new Vector4(-0.47f, -0.22f, -0.06f, 0.23f),
                new Vector4(0.26f, -0.20f, -0.30f, 0.25f), new Vector4(-0.26f, -0.20f, -0.30f, 0.25f),
            };
            for (int i = 0; i < still.Length; i++)
                CoalPuff(core, i % 3 == 1 ? 1 : 0, new Vector3(still[i].x, still[i].y, still[i].z), still[i].w, 2, 0.18f, 13 + i);
            var fill = new[]                                                                          // small lumps in the dimples between the big puffs
            {
                new Vector4(0.23f, 0.40f, 0.10f, 0.14f), new Vector4(-0.23f, 0.40f, 0.08f, 0.14f), new Vector4(0.60f, 0.20f, 0.15f, 0.12f),
                new Vector4(-0.60f, 0.19f, 0.14f, 0.13f), new Vector4(0.64f, -0.15f, 0.10f, 0.13f), new Vector4(-0.63f, -0.15f, 0.12f, 0.14f),
                new Vector4(-0.20f, -0.40f, 0.20f, 0.14f), new Vector4(0.19f, 0.42f, -0.22f, 0.14f), new Vector4(-0.20f, 0.40f, -0.24f, 0.14f),
                new Vector4(0.62f, 0.02f, 0.22f, 0.11f),
            };
            for (int i = 0; i < fill.Length; i++)
                CoalPuff(core, i % 2, new Vector3(fill[i].x, fill[i].y, fill[i].z), fill[i].w, 1, 0.16f, 30 + i);
            BossPart(body, "Core", core, Vector3.zero, CoalBody, CoalBody2);

            // ---- puffs that bob on their own (x, y, z, radius)
            var puffs = new[]
            {
                new Vector4(0.00f, 0.37f, -0.03f, 0.25f), new Vector4(0.03f, 0.31f, 0.28f, 0.20f), new Vector4(0.20f, 0.19f, 0.37f, 0.195f),
                new Vector4(-0.19f, 0.20f, 0.37f, 0.19f), new Vector4(0.43f, 0.24f, 0.08f, 0.24f), new Vector4(-0.43f, 0.24f, 0.08f, 0.24f),
                new Vector4(0.00f, 0.24f, -0.33f, 0.25f), new Vector4(0.58f, 0.02f, -0.02f, 0.23f), new Vector4(-0.58f, 0.00f, 0.00f, 0.24f),
                new Vector4(-0.49f, 0.00f, 0.25f, 0.23f), new Vector4(-0.36f, -0.24f, 0.24f, 0.23f),
            };
            string[] puffNames = { "PuffTop", "Forelock", "BrowL", "BrowR", "PuffUpL", "PuffUpR", "PuffBack", "PuffSideL", "PuffSideR", "PuffTempleR", "PuffJowlR" };
            for (int i = 0; i < puffs.Length; i++)
            {
                Vector3 pc = new Vector3(puffs[i].x, puffs[i].y, puffs[i].z);
                float r = puffs[i].w;
                bool brow = i == 2 || i == 3;
                var mb = new MeshBuilder(1);
                CoalPuff(mb, 0, Vector3.zero, r, 2, brow ? 0.10f : 0.18f, 50 + i);
                Vector3 outDir = pc.normalized;
                if (!brow && i != 1)
                {
                    Vector3 bd = (outDir + new Vector3(Mathf.Sin(i * 2.1f), Mathf.Cos(i * 1.3f), Mathf.Sin(i * 0.7f + 1f)) * 0.6f).normalized;
                    CoalPuff(mb, 0, bd * r * 0.62f, r * 0.52f, 1, 0.16f, 70 + i);
                }
                var part = BossPart(body, puffNames[i], mb, pc, i % 3 == 1 ? CoalBody2 : CoalBody);
                BossMotion(part, outDir * 0.026f, 1.7f + 0.23f * (i % 4), new Vector3(0f, 0f, (i % 2 == 0 ? 4f : -4f)), 1.1f + 0.17f * (i % 3),
                    Vector3.one * 0.06f, 2.0f + 0.3f * (i % 3), i * 1.9f);
            }

            // ---- eyes: big cream ellipsoids close together, dark pupils glaring sideways, heavy slanted lids
            Vector3 eyeR = new Vector3(0.17f, 0.17f, 0.10f), eyeC = new Vector3(0f, -0.03f, 0.46f);
            const float eyeX = 0.185f;
            {
                var eb = new MeshBuilder(1);
                eb.Sphere(0, new Vector3(eyeX, 0f, 0f), eyeR, 2);
                eb.Sphere(0, new Vector3(-eyeX, 0f, 0f), eyeR, 2);
                var eyes = BossPart(body, "Eyes", eb, eyeC, CoalEye);

                // both pupils look toward -X and down (sideways glare); they drift a little as it looks around
                Vector3 pd = new Vector3(-0.30f, -0.42f, 0.86f).normalized;
                Vector3 pp = Vector3.Scale(pd, eyeR);
                Vector3 pn = new Vector3(pp.x / (eyeR.x * eyeR.x), pp.y / (eyeR.y * eyeR.y), pp.z / (eyeR.z * eyeR.z)).normalized;
                var pb = new MeshBuilder(1);
                foreach (float sx in new[] { 1f, -1f })
                {
                    pb.Push(new Vector3(sx * eyeX, 0f, 0f), Quaternion.LookRotation(pn, Vector3.up), Vector3.one);
                    pb.Sphere(0, Vector3.zero, new Vector3(0.076f, 0.086f, 0.03f), 2);
                    pb.Pop();
                }
                var pupils = BossPart(eyes, "Pupils", pb, pp * 0.97f, CoalInk);
                BossMotion(pupils, new Vector3(0.02f, 0.005f, 0f), 0.9f, Vector3.zero, 1f, new Vector3(0f, 0.07f, 0f), 1.8f, 0.6f);
            }
            foreach (float sx in new[] { 1f, -1f })
            {
                float sl = 18f * Mathf.Deg2Rad;
                var lb = new MeshBuilder(1);
                CoalCap(lb, 0, Vector3.zero, new Vector3(eyeR.x * 1.14f, eyeR.y * 1.14f, eyeR.z * 1.22f), 2, new Vector3(-sx * Mathf.Sin(sl), Mathf.Cos(sl), 0.06f), 0.036f);
                var lid = BossPart(body, sx > 0f ? "LidL" : "LidR", lb, eyeC + new Vector3(sx * eyeX, 0f, 0f), CoalBody);
                BossMotion(lid, Vector3.zero, 1f, new Vector3(9f, 0f, sx * 5f), 0.85f, Vector3.zero, 2f, 0.4f);
            }

            // ---- tiny frown under the eyes
            {
                Vector3 n;
                Vector3 mp = CoalOnFront(faceC, faceR, -0.02f, -0.265f, out n);
                var mm = new MeshBuilder(1);
                CoalFaceArc(mm, 0, 0.07f, -0.032f, 0.018f, 0.4f, 8);
                var mouth = BossPart(body, "Mouth", mm, mp + n * 0.016f, CoalInk);
                mouth.localRotation = Quaternion.LookRotation(n, Vector3.up);
                BossMotion(mouth, Vector3.zero, 1f, new Vector3(0f, 0f, 5f), 1.1f, new Vector3(0.12f, 0.14f, 0f), 1.6f, 1.1f);
            }

            // ---- left cheek puff with the glowing ember crescent
            {
                Vector3 cc = new Vector3(0.38f, -0.25f, 0.24f); float cr = 0.28f;
                var chb = new MeshBuilder(1);
                CoalPuff(chb, 0, Vector3.zero, cr, 2, 0.05f, 41);
                CoalPuff(chb, 0, new Vector3(0.21f, -0.10f, 0.02f), 0.13f, 1, 0.16f, 42);      // lumps on the rim so it blends into the cluster
                CoalPuff(chb, 0, new Vector3(0.02f, -0.20f, 0.10f), 0.12f, 1, 0.16f, 43);
                CoalPuff(chb, 0, new Vector3(0.19f, 0.12f, 0.06f), 0.11f, 1, 0.16f, 44);
                var cheek = BossPart(body, "CheekL", chb, cc, CoalBody);
                BossMotion(cheek, new Vector3(0.012f, 0f, 0.012f), 1.9f, Vector3.zero, 1f, Vector3.one * 0.03f, 2.3f, 2.2f);
                Vector3 cd = new Vector3(0.12f, -0.02f, 0.99f).normalized;
                float rho = 0.92f; const float mid = -52f;
                var cen = new Vector2(-rho * Mathf.Cos(mid * Mathf.Deg2Rad), -rho * Mathf.Sin(mid * Mathf.Deg2Rad));   // arc mid point at the pivot
                var kb = new MeshBuilder(3);
                // a long thin crescent: from the high outer tip (toward +X) down and round to the inner tip under the eye
                CoalCrescent(kb, 2, cr, cen, rho, 8f, -112f, 0.145f, 1.022f, 1.03f, 18, 0.012f);
                CoalCrescent(kb, 0, cr, cen, rho, 5f, -109f, 0.098f, 1.04f, 1.085f, 18, 0.008f);
                CoalCrescent(kb, 1, cr, cen, rho, -8f, -96f, 0.044f, 1.088f, 1.105f, 14, 0.006f);
                var crack = BossPart(cheek, "Crack", kb, cd * cr, CoalEmber, CoalEmberCore, CoalEmberDim);
                crack.localRotation = Quaternion.LookRotation(cd, Vector3.up);
                BossMotion(crack, Vector3.zero, 1f, Vector3.zero, 1f, new Vector3(0.07f, 0.07f, 0f), 5f, 0.3f, true);
            }

            // ---- four stubby legs (pivot at the hip, inside the body)
            float[] lx = { 0.26f, -0.26f, 0.28f, -0.28f }, lz = { 0.20f, 0.20f, -0.24f, -0.24f };
            string[] ln = { "LegFL", "LegFR", "LegBL", "LegBR" };
            for (int i = 0; i < 4; i++)
            {
                const float len = 0.245f, lr = 0.14f;
                var mb = new MeshBuilder(1);
                var prof = new List<Vector2> { V2(0.001f, -len), V2(lr * 0.72f, -len), V2(lr * 1.06f, -len + 0.045f), V2(lr * 1.02f, -len * 0.5f), V2(lr * 0.92f, 0.12f) };
                mb.Lathe(0, prof, 9, false, false, null, true, i * 0.4f);
                var leg = BossPart(BossForm, ln[i], mb, new Vector3(lx[i], len + 0.042f, lz[i]), CoalBody);
                float ph = (i == 0 || i == 3) ? 0f : Mathf.PI;
                BossMotion(leg, new Vector3(0f, 0.025f, 0f), 4.4f, new Vector3(8f, 0f, 0f), 4.4f, Vector3.zero, 2f, ph);
            }

            BuildBossCoalSparks(BY);
        }

        /// <summary>Golden ember sparks around a boss form whose body centre is BY above the floor.</summary>
        static void BuildBossCoalSparks(float BY)
        {
            // ---- golden ember sparks. Three pivots so a spark never hangs in front of the face (the riders look down
            // at it): a ring circling above the head, a low ring circling the other way near the floor, and two
            // mid-height sparks that only sway back and forth around the sides. Heights avoid the widest band of the
            // body so nothing cuts through a puff; radius + spark size stays inside the 2 m footprint.
            var orbitA = BossGroup(BossForm, "SparkOrbitA", new Vector3(0f, BY, 0f));
            BossMotion(orbitA, Vector3.zero, 1f, Vector3.zero, 1f, Vector3.zero, 2f, 0f, false, new Vector3(0f, 16f, 0f));
            var orbitB = BossGroup(BossForm, "SparkOrbitB", new Vector3(0f, BY, 0f));
            orbitB.localRotation = Quaternion.Euler(3f, 0f, -2f);
            BossMotion(orbitB, Vector3.zero, 1f, Vector3.zero, 1f, Vector3.zero, 2f, 0f, false, new Vector3(0f, -11f, 0f));
            var orbitC = BossGroup(BossForm, "SparkSway", new Vector3(0f, BY, 0f));
            BossMotion(orbitC, new Vector3(0f, 0.03f, 0f), 0.8f, new Vector3(0f, 32f, 0f), 0.5f);
            Transform[] sPivot = { orbitA, orbitA, orbitA, orbitB, orbitB, orbitC, orbitC };
            float[] sAng = { 40f, 170f, 280f, 200f, 20f, 105f, 250f }, sRad = { 0.60f, 0.50f, 0.68f, 0.88f, 0.86f, 0.86f, 0.86f },
                sY = { 0.66f, 0.75f, 0.64f, -0.38f, -0.36f, 0.33f, 0.37f }, sSize = { 0.10f, 0.075f, 0.12f, 0.085f, 0.085f, 0.10f, 0.11f };
            for (int i = 0; i < sAng.Length; i++)
            {
                float a = sAng[i] * Mathf.Deg2Rad;
                bool low = sPivot[i] == orbitB;
                var sp = BossPart(sPivot[i], "Spark" + i, CoalSpark(sSize[i]), new Vector3(Mathf.Sin(a) * sRad[i], sY[i], Mathf.Cos(a) * sRad[i]), CoalEmber);
                BossMotion(sp, new Vector3(0f, low ? 0.03f : 0.05f, 0f), 1.3f + 0.2f * i, new Vector3(0f, 0f, 12f), 2.1f, Vector3.one * (low ? 0.25f : 0.30f), 4.5f + 0.6f * i, i * 2.7f, true);
            }
        }

        /// <summary>The older procedural friendly form (used when the rigged FBX is missing).</summary>
        static void BuildBossCoalCuteProcedural()
        {
            var body = BossGroup(CuteForm, "Body", Vector3.zero);
            BossMotion(body, new Vector3(0f, 0.008f, 0f), 2.4f, new Vector3(0f, 0f, 0.8f), 1.2f, new Vector3(0.02f, 0.026f, 0.02f), 2.4f);

            // one fluffy lump: a round belly with small puffs hiding the waist
            var lower = new MeshBuilder(2);
            CoalPuff(lower, 0, new Vector3(0f, 0.27f, -0.03f), new Vector3(0.25f, 0.27f, 0.27f), 1, 0.10f, 61);
            CoalPuff(lower, 1, new Vector3(0.165f, 0.42f, -0.05f), 0.09f, 1, 0.15f, 62);
            CoalPuff(lower, 0, new Vector3(-0.165f, 0.41f, -0.06f), 0.09f, 1, 0.15f, 63);
            CoalPuff(lower, 1, new Vector3(0f, 0.44f, -0.25f), 0.12f, 1, 0.15f, 64);
            CoalPuff(lower, 0, new Vector3(0.16f, 0.20f, 0.05f), 0.105f, 1, 0.15f, 65);     // belly lumps (cluster look, inside the 0.58 m width)
            CoalPuff(lower, 1, new Vector3(-0.16f, 0.22f, 0.04f), 0.105f, 1, 0.15f, 77);
            CoalPuff(lower, 0, new Vector3(0.0f, 0.17f, 0.20f), 0.11f, 1, 0.15f, 79);
            CoalPuff(lower, 0, new Vector3(0.16f, 0.26f, -0.17f), 0.11f, 1, 0.15f, 85);
            CoalPuff(lower, 0, new Vector3(-0.16f, 0.25f, -0.17f), 0.11f, 1, 0.15f, 86);
            BossPart(body, "Lower", lower, Vector3.zero, CoalBody, CoalBody2);

            // head sways on the neck; everything on it follows
            Vector3 neck = new Vector3(0f, 0.45f, 0f);
            var head = BossGroup(body, "Head", neck);
            BossMotion(head, Vector3.zero, 1f, new Vector3(1.5f, 0f, 2.4f), 1.5f, Vector3.zero, 2f, 0.5f);
            Vector3 hc = new Vector3(0f, 0.13f, 0f), hr = new Vector3(0.255f, 0.25f, 0.265f);
            var hm = new MeshBuilder(2);
            CoalPuff(hm, 0, hc, hr, 2, 0.04f, 66);
            CoalPuff(hm, 1, new Vector3(0f, 0.27f, -0.19f), 0.13f, 1, 0.15f, 67);
            CoalPuff(hm, 0, new Vector3(0.065f, 0.325f, 0.155f), 0.09f, 1, 0.15f, 68);       // forelock curls
            CoalPuff(hm, 1, new Vector3(-0.07f, 0.315f, 0.15f), 0.085f, 1, 0.15f, 76);
            CoalPuff(hm, 0, new Vector3(0.17f, 0.22f, -0.07f), 0.08f, 1, 0.15f, 69);        // side fluff
            CoalPuff(hm, 0, new Vector3(-0.17f, 0.23f, -0.08f), 0.08f, 1, 0.15f, 75);
            CoalPuff(hm, 1, new Vector3(-0.17f, 0.30f, 0.06f), 0.08f, 1, 0.15f, 74);
            CoalPuff(hm, 0, new Vector3(0.17f, 0.31f, 0.05f), 0.08f, 1, 0.15f, 78);
            CoalPuff(hm, 0, new Vector3(-0.185f, 0.10f, 0.08f), 0.07f, 1, 0.15f, 87);       // cheek fluff framing the face
            CoalPuff(hm, 1, new Vector3(0.185f, 0.19f, 0.09f), 0.07f, 1, 0.15f, 88);
            BossPart(head, "HeadPuff", hm, Vector3.zero, CoalBody, CoalBody2);

            // big curly mop on top
            Vector3[] tp = { new Vector3(0.0f, 0.37f, -0.02f), new Vector3(0.125f, 0.33f, -0.01f), new Vector3(-0.125f, 0.32f, 0.01f) };
            float[] tr = { 0.14f, 0.115f, 0.115f };
            string[] tn = { "TuftTop", "TuftL", "TuftR" };
            for (int i = 0; i < 3; i++)
            {
                var mb = new MeshBuilder(1);
                CoalPuff(mb, 0, Vector3.zero, tr[i], i == 0 ? 2 : 1, 0.18f, 70 + i);
                if (i > 0) CoalPuff(mb, 0, new Vector3(0f, 0.035f, -0.10f), tr[i] * 0.85f, 1, 0.18f, 80 + i);
                var tuft = BossPart(head, tn[i], mb, tp[i], i == 1 ? CoalBody2 : CoalBody);
                BossMotion(tuft, new Vector3(0f, 0.012f, 0f), 2.4f + 0.3f * i, new Vector3(0f, 0f, i == 0 ? 5f : -4f), 1.6f + 0.2f * i, Vector3.one * 0.05f, 2.4f, i * 2.1f);
            }

            // face: two golden sleepy arcs and a small content smile
            {
                var fm = new MeshBuilder(2);
                Vector3 n;
                foreach (float sx in new[] { 1f, -1f })
                {
                    Vector3 p = CoalOnFront(hc, hr, sx * 0.105f, hc.y + 0.045f, out n);
                    fm.Push(p + n * 0.012f, Quaternion.LookRotation(n, Vector3.up) * Quaternion.Euler(0f, 0f, -sx * 5f), Vector3.one);
                    CoalFaceArc(fm, 0, 0.07f, 0.04f, 0.02f, 0.27f, 8);
                    fm.Pop();
                }
                Vector3 mp = CoalOnFront(hc, hr, 0f, hc.y - 0.05f, out n);
                fm.Push(mp + n * 0.012f, Quaternion.LookRotation(n, Vector3.up), Vector3.one);
                CoalFaceArc(fm, 1, 0.048f, 0.024f, 0.013f, 0.27f, 6);
                fm.Pop();
                BossPart(head, "Face", fm, Vector3.zero, CoalEmber, CoalInk);
            }

            // ember crescent low on its left cheek
            {
                float R = 0.262f, rho = 0.36f;
                Vector3 cd = new Vector3(0.74f, -0.24f, 0.63f).normalized;
                var cen = new Vector2(-rho * Mathf.Cos(-40f * Mathf.Deg2Rad), -rho * Mathf.Sin(-40f * Mathf.Deg2Rad));
                var kb = new MeshBuilder(2);
                CoalCrescent(kb, 0, R, cen, rho, 18f, -92f, 0.07f, 1.035f, 1.08f, 10, 0.008f);
                CoalCrescent(kb, 1, R, cen, rho, 6f, -80f, 0.028f, 1.083f, 1.10f, 8, 0.008f);
                var crack = BossPart(head, "Crack", kb, hc + cd * R, CoalEmber, CoalEmberCore);
                crack.localRotation = Quaternion.LookRotation(cd, Vector3.up);
                BossMotion(crack, Vector3.zero, 1f, Vector3.zero, 1f, new Vector3(0.06f, 0.06f, 0f), 4f, 0.7f, true);
            }

            // paws resting on the lap bar (bar: y = 0.35, z = 0.32, radius 0.04) - they stay on the bar while the body breathes;
            // a short arm runs back into the fluff
            foreach (float sx in new[] { 1f, -1f })
            {
                var mb = new MeshBuilder(1);
                mb.Sphere(0, Vector3.zero, new Vector3(0.075f, 0.06f, 0.085f), 1, 0.06f, 2f, 81);
                mb.Sphere(0, new Vector3(sx * 0.015f, 0.02f, -0.10f), new Vector3(0.062f, 0.062f, 0.11f), 1, 0.06f, 2f, 82);
                var paw = BossPart(CuteForm, sx > 0f ? "PawL" : "PawR", mb, new Vector3(sx * 0.135f, 0.42f, 0.31f), CoalBody);
                BossMotion(paw, new Vector3(0f, 0.008f, 0f), 2.4f, new Vector3(4f, 0f, 0f), 2.4f, Vector3.zero, 2f, sx > 0f ? 0f : 1.6f);
            }

            // legs pointing forward under the bar, golden toe pads on the soles
            foreach (float sx in new[] { 1f, -1f })
            {
                var mb = new MeshBuilder(2);
                mb.Sphere(0, new Vector3(0f, 0f, 0.15f), new Vector3(0.09f, 0.085f, 0.17f), 1, 0.05f, 2f, 83);
                Vector3 fc = new Vector3(0f, 0.03f, 0.33f), fr = new Vector3(0.105f, 0.12f, 0.075f);
                mb.Sphere(0, fc, fr, 1);
                Vector3 n;
                Vector3 pad = CoalOnFront(fc, fr, 0f, fc.y - 0.02f, out n);
                mb.Sphere(1, pad, new Vector3(0.055f, 0.046f, 0.014f), 1);
                for (int k = -1; k <= 1; k++)
                {
                    Vector3 toe = CoalOnFront(fc, fr, k * 0.055f, fc.y + (k == 0 ? 0.068f : 0.052f), out n);
                    mb.Sphere(1, toe, new Vector3(0.023f, 0.023f, 0.011f), 0);
                }
                var foot = BossPart(CuteForm, sx > 0f ? "FootL" : "FootR", mb, new Vector3(sx * 0.14f, 0.12f, 0.10f), CoalBody, CoalPad);
                BossMotion(foot, Vector3.zero, 1f, new Vector3(4f, 0f, 0f), 2.0f, Vector3.zero, 2f, sx > 0f ? 0.3f : 2.4f);
            }
        }
    }
}
