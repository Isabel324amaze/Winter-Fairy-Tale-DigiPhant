// Winter Fairy Tale - boss "candle" (station 2): an angry little flame sitting in a melted candle stump,
// and its friendly form that rides in a coaster seat: candle companion, the rigged wax candle from Blender
// (BlenderModels/CandleFriend: build_candle.py + rig_candle.py -> ExternalModels/CandleFriend.fbx, clips Sit / Idle / Walk;
// the Sit clip rests its round hands on the lap bar). Without the FBX the older procedural flame droplet is built.
// Layout tables are written in VIEW coordinates (vx = the viewer's right when the boss faces the camera);
// the character faces +Z, so model x = -vx (see CandleV).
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
        const string CandleWax = "M_Boss_Candle_Wax", CandleWaxBase = "M_Boss_Candle_WaxBase", CandlePink = "M_Boss_Candle_Pink",
            CandleYellow = "M_Boss_Candle_Yellow", CandleOrange = "M_Boss_Candle_Orange", CandleCoral = "M_Boss_Candle_Coral",
            CandleDark = "M_Boss_Candle_Dark", CandlePeach = "M_Boss_Candle_Peach";
        // rigged friendly form (candle companion)
        const string CandleFWax = "M_Boss_Candle_FWax", CandleFWaxTop = "M_Boss_Candle_FWaxTop", CandleFNub = "M_Boss_Candle_FNub",
            CandleFWick = "M_Boss_Candle_FWick", CandleFEye = "M_Boss_Candle_FEye", CandleFEyeHi = "M_Boss_Candle_FEyeHi",
            CandleFBlush = "M_Boss_Candle_FBlush", CandleFBlushLine = "M_Boss_Candle_FBlushLine", CandleFMouth = "M_Boss_Candle_FMouth",
            CandleFTongue = "M_Boss_Candle_FTongue", CandleFFlame = "M_Boss_Candle_FFlame";
        const string CandleRigFbx = WFT_ModelImport_CandleFriend.ModelPath;
        static readonly Vector3 CandleRigHand = new Vector3(0.17f, 0.42f, 0.31f);   // hand centre on the lap bar (bar y 0.35, z 0.32, r 0.04) = SEAT_HAND in rig_candle.py

        /// <summary>Soft satin material with every property set BEFORE the asset is created (properties set after
        /// CreateAsset were sometimes missing in the character-sheet renders: the shade tint fell back to the shader default).</summary>
        static Material CandleSatin(string name, Color c, float sheen, float rim, float coat, float wrap, Color shadow, Color rimCol, float lift = 0f)
        {
            if (satinShader == null) return Lit(name, c, 0.35f);
            var m = new Material(satinShader) { name = name };
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Sheen", sheen);
            m.SetFloat("_Metal", 0f);
            m.SetFloat("_RimStrength", rim);
            m.SetFloat("_Coat", coat);
            m.SetFloat("_Wrap", wrap);
            m.SetColor("_ShadowTint", shadow);
            m.SetColor("_RimColor", rimCol);
            m.SetFloat("_ShadowLift", lift);
            m.enableInstancing = true;
            AssetDatabase.CreateAsset(m, Gen + "/Materials/" + name + ".mat");
            mats[name] = m;
            return m;
        }

        static void BossCandleMaterials()
        {
            Color warmRim = new Color(1.0f, 0.93f, 0.70f), pinkRim = new Color(1.0f, 0.86f, 0.90f);
            // The sheet / scene sun is strong (about 2x on lit faces, no tone mapping), so the albedos are kept below the colour
            // they should read as, and the shade tints go above 1 on the flame colours: a flame is self-lit, its shade stays warm.
            CandleSatin(CandleWax, C(0.91f, 0.83f, 0.70f), 0.45f, 0.35f, 0.3f, 0.5f, new Color(1.12f, 1.02f, 1.06f), pinkRim, 0.4f);
            CandleSatin(CandleWaxBase, C(0.93f, 0.80f, 0.69f), 0.3f, 0.3f, 0.12f, 0.4f, new Color(0.90f, 0.80f, 0.88f), pinkRim);
            CandleSatin(CandlePink, C(0.92f, 0.52f, 0.58f), 0.5f, 0.4f, 0.35f, 0.5f, new Color(1.12f, 0.90f, 0.92f), pinkRim, 0.6f);
            CandleSatin(CandleYellow, C(1.0f, 0.72f, 0.50f), 0.35f, 0.5f, 0.15f, 0.8f, new Color(1.28f, 1.30f, 1.0f), warmRim, 0.7f);
            CandleSatin(CandleOrange, C(1.0f, 0.56f, 0.20f), 0.3f, 0.5f, 0.1f, 0.6f, new Color(1.30f, 1.05f, 0.75f), warmRim, 0.4f);
            CandleSatin(CandleCoral, C(0.97f, 0.42f, 0.33f), 0.3f, 0.5f, 0.1f, 0.6f, new Color(1.25f, 0.95f, 0.85f), warmRim, 0.4f);
            CandleSatin(CandleDark, C(0.20f, 0.10f, 0.19f), 0.6f, 0.25f, 0.4f, 0.3f, new Color(0.70f, 0.60f, 0.85f), pinkRim);
            CandleSatin(CandlePeach, C(1.0f, 0.76f, 0.64f), 0.4f, 0.4f, 0.2f, 0.6f, new Color(1.15f, 0.92f, 0.78f), pinkRim, 0.5f);
            // candle companion: cream wax (lavender shade, pink rim like the turnaround), whiter melted top and drips
            Color lavShade = new Color(0.98f, 0.90f, 1.04f);
            CandleSatin(CandleFWax, C(0.93f, 0.86f, 0.77f), 0.4f, 0.35f, 0.3f, 0.55f, lavShade, pinkRim, 0.45f);
            CandleSatin(CandleFWaxTop, C(0.97f, 0.93f, 0.87f), 0.5f, 0.3f, 0.45f, 0.55f, lavShade, pinkRim, 0.5f);
            CandleSatin(CandleFNub, C(0.95f, 0.87f, 0.78f), 0.45f, 0.35f, 0.4f, 0.55f, lavShade, pinkRim, 0.45f);
            CandleSatin(CandleFWick, C(0.36f, 0.20f, 0.16f), 0.2f, 0.2f, 0.1f, 0.3f, new Color(0.85f, 0.75f, 0.85f), warmRim);
            CandleSatin(CandleFEye, C(0.24f, 0.11f, 0.15f), 0.6f, 0.2f, 0.6f, 0.3f, new Color(0.75f, 0.65f, 0.85f), pinkRim);
            Glow(CandleFEyeHi, new Color(1.25f, 1.22f, 1.18f));
            CandleSatin(CandleFBlush, C(0.95f, 0.58f, 0.68f), 0.3f, 0.2f, 0.2f, 0.4f, new Color(1.0f, 0.86f, 0.92f), pinkRim, 0.5f);
            CandleSatin(CandleFBlushLine, C(0.85f, 0.42f, 0.54f), 0.2f, 0.1f, 0.1f, 0.3f, new Color(1.0f, 0.85f, 0.9f), pinkRim, 0.4f);
            CandleSatin(CandleFMouth, C(0.52f, 0.20f, 0.23f), 0.3f, 0.1f, 0.2f, 0.3f, new Color(0.9f, 0.75f, 0.85f), pinkRim);
            CandleSatin(CandleFTongue, C(1.0f, 0.55f, 0.62f), 0.3f, 0.2f, 0.2f, 0.4f, new Color(1.05f, 0.88f, 0.92f), pinkRim, 0.5f);
            // the flame: vertex colours (gold -> orange), pale hot core facing the camera, soft glowing edge (WFT_CandleFlame)
            var flameSh = Shader.Find("WinterFairyTale/CandleFlame");
            if (flameSh != null && !ShaderUtil.ShaderHasError(flameSh))
            {
                var fm = new Material(flameSh) { name = CandleFFlame };
                fm.SetFloat("_Intensity", 1.15f);
                fm.SetColor("_CoreColor", new Color(1.8f, 1.55f, 0.9f, 1f));
                fm.SetFloat("_CoreAmount", 0.4f);
                fm.SetFloat("_EdgeSoft", 0.15f);
                fm.SetFloat("_HaloAmount", 0.25f);
                fm.SetFloat("_HaloPower", 3f);
                fm.SetFloat("_Sway", 0f);                      // the Flame bone sways it (the shader's sway assumes an unrotated mesh)
                fm.SetFloat("_Breath", 0.03f);
                fm.renderQueue = 3000;
                AssetDatabase.CreateAsset(fm, Gen + "/Materials/" + CandleFFlame + ".mat");
                mats[CandleFFlame] = fm;
            }
            else Glow(CandleFFlame, new Color(1.7f, 0.9f, 0.3f));
        }

        static void BuildBossCandle()
        {
            CandleBuildBoss();
            CandleBuildCute();
            Log("  candle: boss form " + CandleTris(BossForm) + " triangles, friendly form " + CandleTris(CuteForm) + " triangles (+ skinned, see the friend rig line)");
        }

        // ------------------------------------------------------------------ small helpers
        static int CandleTris(Transform root)
        {
            int n = 0;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true)) if (mf.sharedMesh != null) n += mf.sharedMesh.triangles.Length / 3;
            return n;
        }

        /// <summary>Tapered stroke on the ellipsoid surface (angry brows: thin outer end, thick inner end).</summary>
        static void CandleSurfTaper(MeshBuilder mb, int s, Vector3 c, Vector3 r, IList<Vector2> xy, float lift, float r0, float r1, int sides, Vector3 origin)
        {
            var pts = new List<Vector3>();
            foreach (var q in xy) { Vector3 n; pts.Add(CandleSurf(c, r, q.x, q.y, out n) + n * lift - origin); }
            CandleTaperTube(mb, s, pts, r0, r1, sides);
            mb.Sphere(s, pts[0], Vector3.one * r0, 1);
            mb.Sphere(s, pts[pts.Count - 1], Vector3.one * r1, 1);
        }

        static Vector3 CandleV(float vx, float y, float z) { return new Vector3(-vx, y, z); }

        static float CandleHash(int a, int b)
        {
            float v = Mathf.Sin(a * 12.9898f + b * 78.233f) * 43758.5453f;
            return v - Mathf.Floor(v);
        }

        static float CandleSmooth(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        /// <summary>Half-width of a flame tongue along its length (0 = base, 1 = tip).</summary>
        static float CandleFlameProfile(float s, float taper = 0.7f)
        {
            return (0.62f + 0.38f * CandleSmooth(s / 0.25f)) * Mathf.Pow(Mathf.Max(0f, 1f - s), taper);
        }

        static void CandleFlat(MeshBuilder mb, int s, Vector3 a, Vector3 b, Vector3 c, Vector3 inside)
        {
            int ia = mb.V(a), ib = mb.V(b), ic = mb.V(c);
            mb.TriOutward(s, ia, ib, ic, mb.M.MultiplyPoint3x4(inside));
        }

        static int CandleFlameSub(float t, float cA, float cB) { return t < cA ? 0 : t < cB ? 1 : 2; }

        /// <summary>Faceted flame tongue lying in its local XY plane, base at the origin, growing along +Y.
        /// Angles in degrees: 0 = up, positive = toward the viewer's right (model -X). heading(s) = a0 + lean*s + curl*s^3.
        /// Submeshes: 0 yellow (s &lt; cA), 1 orange (s &lt; cB), 2 coral. Only spine segments i0..i1 are emitted
        /// (relative to spine point i0) so a tongue can be split into a root and a whipping tip.</summary>
        static MeshBuilder CandleTongueMesh(float a0, float lean, float curl, float len, float w, float thick, float cA, float cB,
            int seed, int seg, int i0, int i1, out Vector3 endPoint, float taper = 0.7f)
        {
            var mb = new MeshBuilder(3);
            CandleTongueInto(mb, a0, lean, curl, len, w, thick, cA, cB, seed, seg, i0, i1, out endPoint, taper);
            return mb;
        }

        /// <summary>Same, appended to an existing 3-submesh builder (inside its current Push transform).</summary>
        static void CandleTongueInto(MeshBuilder mb, float a0, float lean, float curl, float len, float w, float thick, float cA, float cB,
            int seed, int seg, int i0, int i1, out Vector3 endPoint, float taper = 0.7f)
        {
            var c = new Vector3[seg + 1]; var d = new Vector3[seg + 1]; var n = new Vector3[seg + 1];
            Vector3 p = Vector3.zero;
            for (int i = 0; i <= seg; i++)
            {
                float s = (float)i / seg;
                float h = (a0 + lean * s + curl * s * s * s) * Mathf.Deg2Rad;
                c[i] = p; d[i] = new Vector3(-Mathf.Sin(h), Mathf.Cos(h), 0f); n[i] = new Vector3(Mathf.Cos(h), Mathf.Sin(h), 0f);
                float sm = (i + 0.5f) / seg;
                float hm = (a0 + lean * sm + curl * sm * sm * sm) * Mathf.Deg2Rad;
                p += new Vector3(-Mathf.Sin(hm), Mathf.Cos(hm), 0f) * (len / seg);
            }
            Vector3 o = c[i0];
            endPoint = c[i1] - o;
            var ring = new Vector3[seg + 1][];
            for (int i = 0; i <= seg; i++)
            {
                float wi = w * CandleFlameProfile((float)i / seg, taper);
                float di = wi * thick;
                float zig = ((i & 1) == 0 ? 0.18f : -0.18f) + (CandleHash(seed, i) - 0.5f) * 0.22f;
                float zag = ((i & 1) == 0 ? -0.18f : 0.18f) + (CandleHash(seed + 31, i) - 0.5f) * 0.22f;
                float jw = 1f + (CandleHash(seed + 57, i) - 0.5f) * 0.10f;
                Vector3 cc = c[i] - o;
                ring[i] = new[] { cc + n[i] * (wi * jw), cc + n[i] * (wi * zig) + Vector3.forward * di, cc - n[i] * (wi * (2f - jw)), cc + n[i] * (wi * zag) - Vector3.forward * di };
            }
            // closed base (hidden inside the head / the root part)
            Vector3 c0 = c[i0] - o;
            Vector3 apex = c0 - d[i0] * (w * CandleFlameProfile((float)i0 / seg, taper) * 0.55f);
            int sub0 = CandleFlameSub((float)i0 / seg, cA, cB);
            for (int k = 0; k < 4; k++) CandleFlat(mb, sub0, ring[i0][k], ring[i0][(k + 1) % 4], apex, c0);
            for (int i = i0; i < i1; i++)
            {
                Vector3 cen = (c[i] + c[i + 1]) * 0.5f - o;
                for (int k = 0; k < 4; k++)
                {
                    int k1 = (k + 1) % 4;
                    Vector3 a = ring[i][k], b = ring[i][k1], a2 = ring[i + 1][k], b2 = ring[i + 1][k1];
                    float t = (i + 0.5f) / seg;
                    float j1 = (CandleHash(seed + 7 * k, i + 40) - 0.5f) * 0.09f, j2 = (CandleHash(seed + 7 * k + 3, i + 80) - 0.5f) * 0.09f;
                    int sa = CandleFlameSub(t - 0.25f / seg + j1, cA, cB), sb = CandleFlameSub(t + 0.25f / seg + j2, cA, cB);
                    if (i + 1 == seg) { CandleFlat(mb, sb, a, b, a2, cen); continue; }
                    if (((i + k) & 1) == 0) { CandleFlat(mb, sa, a, b, b2, cen); CandleFlat(mb, sb, a, b2, a2, cen); }
                    else { CandleFlat(mb, sa, a, b, a2, cen); CandleFlat(mb, sb, b, b2, a2, cen); }
                }
            }
            if (i1 < seg)
            {
                // inner plug that fills the joint when the tip part bends
                Vector3 c1 = c[i1 + 1] - o, cen = (c[i1] + c[i1 + 1]) * 0.5f - o;
                var plug = new Vector3[4];
                for (int k = 0; k < 4; k++) plug[k] = c1 + (ring[i1 + 1][k] - c1) * 0.72f;
                int sp = CandleFlameSub((i1 + 0.5f) / seg, cA, cB);
                Vector3 tip = c1 + d[i1 + 1] * (w * CandleFlameProfile((float)(i1 + 1) / seg, taper) * 0.4f);
                for (int k = 0; k < 4; k++)
                {
                    int k1 = (k + 1) % 4;
                    CandleFlat(mb, sp, ring[i1][k], ring[i1][k1], plug[k1], cen);
                    CandleFlat(mb, sp, ring[i1][k], plug[k1], plug[k], cen);
                    CandleFlat(mb, sp, plug[k], plug[k1], tip, c1);
                }
            }
        }

        /// <summary>Faceted flame hood around the face (built around the head centre): a low-poly shell a little bigger than the
        /// head, open at the front. Its edge frames the face (zigzag, with a V dipping between the brows), yellow near the
        /// face and orange / coral toward the back. Submeshes: 0 yellow, 1 orange, 2 coral.</summary>
        static MeshBuilder CandleHoodMesh(Vector3 hr)
        {
            var mb = new MeshBuilder(3);
            const int na = 24;
            float[] fromTop = { 0f, 15f, 30f, 50f, 70f, 90f, 110f, 130f, 150f, 180f };   // angle around the face axis, from straight up
            float[] psi0 = { 26f, 41f, 56f, 63f, 66f, 68f, 72f, 79f, 88f, 92f };         // where the hood edge is (degrees away from the face axis)
            float[] fk = { 0f, 0.22f, 0.48f, 0.74f };
            float[] lift = { 0.045f, 0.10f, 0.11f, 0.10f };
            var ring = new Vector3[fk.Length][];
            var lip = new Vector3[na];
            for (int k = 0; k < fk.Length; k++) ring[k] = new Vector3[na];
            for (int j = 0; j < na; j++)
            {
                float alpha = j * 360f / na;
                float ft = Mathf.Abs(Mathf.DeltaAngle(alpha, 90f));
                float p0 = psi0[psi0.Length - 1];
                for (int q = 0; q < fromTop.Length - 1; q++)
                    if (ft <= fromTop[q + 1]) { p0 = Mathf.Lerp(psi0[q], psi0[q + 1], (ft - fromTop[q]) / (fromTop[q + 1] - fromTop[q])); break; }
                if (ft > 1f) p0 += (j & 1) == 0 ? 3f : -4f;       // flame-like zigzag edge
                for (int k = 0; k < fk.Length; k++)
                {
                    float psi = Mathf.Lerp(p0, 180f, fk[k]) * Mathf.Deg2Rad, a = alpha * Mathf.Deg2Rad;
                    Vector3 dir = new Vector3(Mathf.Sin(psi) * Mathf.Cos(a), Mathf.Sin(psi) * Mathf.Sin(a), Mathf.Cos(psi));
                    float m = 1f + lift[k] + (k == 0 ? 0.02f * CandleHash(j + 300, k) : 0.07f * (CandleHash(j + 300, k) - 0.5f));
                    ring[k][j] = Vector3.Scale(dir, hr) * m;
                    if (k == 0) lip[j] = Vector3.Scale(dir, hr) * 0.98f;
                }
            }
            Vector3 pole = new Vector3(0f, 0f, -hr.z * 1.09f);
            for (int j = 0; j < na; j++)
            {
                int j1 = (j + 1) % na;
                Vector3 back = (ring[1][j] + ring[1][j1]) * 0.5f;        // the lip faces away from the hood, toward the face
                CandleFlat(mb, 0, ring[0][j], ring[0][j1], lip[j1], back);
                CandleFlat(mb, 0, ring[0][j], lip[j1], lip[j], back);
                for (int k = 0; k < fk.Length - 1; k++)
                {
                    Vector3 a = ring[k][j], b = ring[k][j1], a2 = ring[k + 1][j], b2 = ring[k + 1][j1];
                    float h1 = CandleHash(j * 3 + 11, k + 20), h2 = CandleHash(j * 3 + 12, k + 50);
                    int s1 = k == 0 ? 0 : k == 1 ? (h1 < 0.15f ? 0 : 1) : (h1 < 0.35f ? 2 : 1);
                    int s2 = k == 0 ? (h2 < 0.45f ? 1 : 0) : k == 1 ? 1 : (h2 < 0.5f ? 2 : 1);
                    if (((j + k) & 1) == 0) { CandleFlat(mb, s1, a, b, b2, Vector3.zero); CandleFlat(mb, s2, a, b2, a2, Vector3.zero); }
                    else { CandleFlat(mb, s1, a, b, a2, Vector3.zero); CandleFlat(mb, s2, b, b2, a2, Vector3.zero); }
                }
                CandleFlat(mb, CandleHash(j + 90, 7) < 0.5f ? 2 : 1, ring[fk.Length - 1][j], ring[fk.Length - 1][j1], pole, Vector3.zero);
            }
            return mb;
        }

        /// <summary>One flame tongue part (pivot at its base) with its own flicker.</summary>
        static Transform CandleTongue(Transform parent, Vector3 parentAbs, string name, float vx, float y, float z, float yaw, float tilt,
            float a0, float lean, float curl, float len, float w, float thick, float cA, float cB, int seed, float rotAmp, float speed, int seg = 8)
        {
            Vector3 e;
            var mb = CandleTongueMesh(a0, lean, curl, len, w, thick, cA, cB, seed, seg, 0, seg, out e);
            var t = BossPart(parent, name, mb, CandleV(vx, y, z) - parentAbs, CandleYellow, CandleOrange, CandleCoral);
            t.localRotation = Quaternion.Euler(tilt, -yaw, 0f);
            BossMotion(t, Vector3.zero, 0f, new Vector3(0f, 0f, rotAmp), speed, new Vector3(0.05f, 0.13f, 0.05f), speed * 1.3f, seed * 1.37f + 0.21f, true);
            return t;
        }

        /// <summary>Point on the front (+Z) side of an ellipsoid at offset (x, y) from its centre, and its normal.</summary>
        static Vector3 CandleSurf(Vector3 c, Vector3 r, float x, float y, out Vector3 nrm)
        {
            float k = 1f - (x * x) / (r.x * r.x) - (y * y) / (r.y * r.y);
            float z = r.z * Mathf.Sqrt(Mathf.Max(0.0004f, k));
            nrm = new Vector3(x / (r.x * r.x), y / (r.y * r.y), z / (r.z * r.z)).normalized;
            return c + new Vector3(x, y, z);
        }

        /// <summary>Flattened blob sitting on the ellipsoid surface (eyes, cheeks).</summary>
        static void CandleBlob(MeshBuilder mb, int s, Vector3 c, Vector3 r, float x, float y, Vector3 radii, float lift, int subdiv, Vector3 origin, float roll = 0f)
        {
            Vector3 n; Vector3 p = CandleSurf(c, r, x, y, out n);
            mb.Push(p + n * lift - origin, Quaternion.LookRotation(n, Vector3.up) * Quaternion.Euler(0f, 0f, roll), Vector3.one);
            mb.Sphere(s, Vector3.zero, radii, subdiv);
            mb.Pop();
        }

        /// <summary>Round stroke drawn on the ellipsoid surface (brows, mouth, smiling eyes).</summary>
        static void CandleSurfTube(MeshBuilder mb, int s, Vector3 c, Vector3 r, IList<Vector2> xy, float lift, float radius, int sides, Vector3 origin, int capSubdiv)
        {
            var pts = new List<Vector3>();
            foreach (var q in xy) { Vector3 n; pts.Add(CandleSurf(c, r, q.x, q.y, out n) + n * lift - origin); }
            mb.Tube(s, pts, radius, sides);
            mb.Sphere(s, pts[0], Vector3.one * radius, capSubdiv);
            mb.Sphere(s, pts[pts.Count - 1], Vector3.one * radius, capSubdiv);
        }

        static List<Vector2> CandleLine(Vector2 a, Vector2 b, int n)
        {
            var l = new List<Vector2>();
            for (int i = 0; i <= n; i++) l.Add(Vector2.Lerp(a, b, (float)i / n));
            return l;
        }

        /// <summary>Hanging wax drip: a neck from 'top' down to a rounded bulb whose lowest point is 'length' below.</summary>
        static void CandleDrip(MeshBuilder mb, int s, Vector3 top, float length, float rNeck, float rBulb, int sides)
        {
            var prof = new List<Vector2>();
            float yb = -length + rBulb;
            for (int i = 0; i <= 5; i++)
            {
                float a = Mathf.Lerp(-90f, 40f, i / 5f) * Mathf.Deg2Rad;
                prof.Add(V2(Mathf.Max(0.001f, rBulb * Mathf.Cos(a)), yb + rBulb * Mathf.Sin(a)));
            }
            prof.Add(V2(rNeck, Mathf.Min(yb + rBulb * 1.9f, -0.01f)));
            prof.Add(V2(rNeck, 0f));
            prof.Add(V2(rNeck * 0.5f, 0.04f));
            mb.Push(top, Quaternion.identity, Vector3.one);
            mb.Lathe(s, prof, sides);
            mb.Pop();
        }

        static float CandleLump(float th) { return 1f + 0.02f * Mathf.Sin(3f * th + 0.7f) + 0.013f * Mathf.Sin(5f * th + 2.1f); }

        /// <summary>Melted layer draped over a sector of a round shape (the pink icing / scarf). rr = radius per row from the
        /// inner top edge to the tucked-in hem; yy = heights of the upper rows; the remaining rows go down to the wavy hem
        /// (ff = how far, 0..1). The two side edges sink into the surface underneath and the hem rises there (rounded corners).</summary>
        static void CandleDrape(MeshBuilder mb, int s, float th0, float th1, int nu, float[] rr, float[] yy, float[] ff,
            float hemY, float hemWave, float edgeIn, float edgeLift, Vector3 inside, bool lump)
        {
            int nv = rr.Length, nt = yy.Length;
            var idx = new int[nu + 1, nv];
            for (int iu = 0; iu <= nu; iu++)
            {
                float u = (float)iu / nu;
                float th = Mathf.Lerp(th0, th1, u) * Mathf.Deg2Rad;
                // clean rolled side edges: the outermost column is tucked under the surface, the next one is nearly up
                float e = (iu == 0 || iu == nu) ? 0f : (iu == 1 || iu == nu - 1) ? 0.8f : 1f;
                float e2 = CandleSmooth(Mathf.Min(u, 1f - u) / 0.22f);
                float hem = hemY + hemWave * Mathf.Sin(u * 7f + 0.8f) + (1f - e2) * edgeLift;
                float k = lump ? CandleLump(th) : 1f;
                for (int v = 0; v < nv; v++)
                {
                    float r = k * (rr[v] - edgeIn * (1f - e));
                    float y = v < nt ? yy[v] - 0.6f * edgeIn * (1f - e) : Mathf.Lerp(yy[nt - 1], Mathf.Min(hem, yy[nt - 1]), ff[v - nt]);
                    idx[iu, v] = mb.V(new Vector3(Mathf.Cos(th) * r, y, Mathf.Sin(th) * r));
                }
            }
            for (int iu = 0; iu < nu; iu++)
                for (int v = 0; v < nv - 1; v++)
                {
                    mb.TriOutward(s, idx[iu, v], idx[iu + 1, v], idx[iu + 1, v + 1], mb.M.MultiplyPoint3x4(inside));
                    mb.TriOutward(s, idx[iu, v], idx[iu + 1, v + 1], idx[iu, v + 1], mb.M.MultiplyPoint3x4(inside));
                }
        }

        /// <summary>Round tube whose radius goes from r0 to r1 (same frames / winding as MeshBuilder.Tube).</summary>
        static void CandleTaperTube(MeshBuilder mb, int s, IList<Vector3> pts, float r0, float r1, int sides)
        {
            int n = pts.Count;
            int[] start = new int[n];
            Vector3 prevN = Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                Vector3 t = (i == 0 ? pts[1] - pts[0] : i == n - 1 ? pts[n - 1] - pts[n - 2] : pts[i + 1] - pts[i - 1]).normalized;
                Vector3 N;
                if (i == 0)
                {
                    Vector3 up = Mathf.Abs(Vector3.Dot(t, Vector3.up)) > 0.95f ? Vector3.right : Vector3.up;
                    N = Vector3.Cross(up, t).normalized;
                }
                else
                {
                    N = prevN - t * Vector3.Dot(prevN, t);
                    if (N.sqrMagnitude < 1e-8f) N = prevN; else N.Normalize();
                }
                prevN = N;
                Vector3 B = Vector3.Cross(N, t);
                float r = Mathf.Lerp(r0, r1, (float)i / (n - 1));
                start[i] = mb.verts.Count;
                for (int j = 0; j < sides; j++)
                {
                    float a = j * Mathf.PI * 2f / sides;
                    mb.V(pts[i] + (Mathf.Cos(a) * N + Mathf.Sin(a) * B) * r);
                }
            }
            for (int i = 0; i < n - 1; i++)
                for (int j = 0; j < sides; j++)
                {
                    int j1 = (j + 1) % sides;
                    mb.Quad(s, start[i] + j, start[i] + j1, start[i + 1] + j1, start[i + 1] + j);
                }
        }

        // ------------------------------------------------------------------ boss form
        static void CandleBuildBoss()
        {
            // ---- melted candle stump: beige body, cream top layer with a scalloped hem and thick drips, pink icing on the viewer's right
            var st = new MeshBuilder(3);
            float[] dripTh = { -132f, -108f, -84f, -58f, -33f, -8f, 16f, 40f, 63f, 85f };
            float[] dripLen = { 0.40f, 0.52f, 0.34f, 0.48f, 0.38f, 0.53f, 0.36f, 0.50f, 0.33f, 0.46f };
            // soft melted foot (a wavy puddle) instead of a hard bevel
            MeshBuilder.Disp lumpD = (ring, th, p) =>
            {
                float k = CandleLump(th);
                if (ring <= 3) k *= 1f + (ring == 3 ? 0.3f : ring == 2 ? 0.7f : 1f) * (0.035f * Mathf.Sin(5f * th + 0.4f) + 0.022f * Mathf.Sin(9f * th + 1.9f));
                return new Vector3(p.x * k, p.y, p.z * k);
            };
            st.Lathe(0, new[] { V2(0.835f, 0f), V2(0.84f, 0.03f), V2(0.805f, 0.07f), V2(0.75f, 0.12f), V2(0.72f, 0.26f), V2(0.705f, 0.66f) }, 36, false, false, lumpD);
            // cream top layer: its hem runs down into every drip
            MeshBuilder.Disp topD = (ring, th, p) =>
            {
                float k = CandleLump(th), sc = 0f;
                if (ring <= 2)
                {
                    for (int i = 0; i < dripTh.Length; i++)
                    {
                        float d = Mathf.DeltaAngle(th * Mathf.Rad2Deg, dripTh[i]) / 9f;
                        sc = Mathf.Max(sc, Mathf.Exp(-d * d) * (0.07f + 0.12f * (dripLen[i] - 0.3f)));
                    }
                    sc = (sc + 0.012f * Mathf.Sin(11f * th)) * (ring == 2 ? 0.5f : 1f);
                }
                return new Vector3(p.x * k, p.y - sc, p.z * k);
            };
            st.Lathe(1, new[] { V2(0.70f, 0.52f), V2(0.752f, 0.535f), V2(0.778f, 0.60f), V2(0.782f, 0.74f), V2(0.757f, 0.83f), V2(0.69f, 0.872f),
                V2(0.55f, 0.866f), V2(0.30f, 0.85f), V2(0.001f, 0.85f) }, 48, false, false, topD);
            // thick rounded drips running down the side, half sunk into the wax (they read as melted ridges)
            for (int i = 0; i < dripTh.Length; i++)
            {
                float th = dripTh[i] * Mathf.Deg2Rad, rad = 0.675f * CandleLump(th);
                CandleDrip(st, 1, new Vector3(Mathf.Cos(th) * rad, 0.60f, Mathf.Sin(th) * rad), dripLen[i], 0.105f + 0.012f * Mathf.Sin(i * 2.4f), 0.13f + 0.014f * Mathf.Sin(i * 1.7f + 1f), 10);
            }
            CandleDrape(st, 2, 98f, 218f, 24,
                new[] { 0.38f, 0.57f, 0.705f, 0.79f, 0.822f, 0.826f, 0.82f, 0.775f },
                new[] { 0.88f, 0.888f, 0.903f, 0.855f, 0.74f }, new[] { 0.5f, 0.93f, 1f },
                0.45f, 0.05f, 0.075f, 0.22f, new Vector3(0f, 0.4f, 0f), true);
            BossPart(BossForm, "Stump", st, Vector3.zero, CandleWaxBase, CandleWax, CandlePink);

            // pink drips (stretch and sway a little)
            var pd = new MeshBuilder(1);
            float[] pTh = { 117f, 146f, 176f, 204f }; float[] pLen = { 0.32f, 0.44f, 0.28f, 0.37f };
            for (int i = 0; i < pTh.Length; i++)
            {
                float th = pTh[i] * Mathf.Deg2Rad;
                CandleDrip(pd, 0, new Vector3(Mathf.Cos(th) * 0.705f, -0.02f, Mathf.Sin(th) * 0.705f), pLen[i], 0.105f, 0.13f, 10);
            }
            var pinkDrips = BossPart(BossForm, "PinkDrips", pd, new Vector3(0f, 0.5f, 0f), CandlePink);
            BossMotion(pinkDrips, Vector3.zero, 0f, new Vector3(0f, 1.6f, 0f), 1.1f, new Vector3(0f, 0.07f, 0f), 1.7f, 0.6f);

            // ---- the flame creature: everything that bobs / squashes together hangs under Core (pivot at the stump top)
            Vector3 cp = new Vector3(0f, 0.87f, 0f);
            var core = BossGroup(BossForm, "Core", cp);
            BossMotion(core, new Vector3(0f, 0.03f, 0f), 2.2f, new Vector3(0f, 0f, 2.5f), 1.3f, new Vector3(0.035f, -0.045f, 0.035f), 2.2f);

            Vector3 hc = new Vector3(0f, 1.18f, 0f) - cp, hr = new Vector3(0.57f, 0.49f, 0.53f);
            float ey = 0.05f;                                    // eye height above the head centre
            var bm = new MeshBuilder(3);
            bm.Sphere(0, hc, hr, 3);
            foreach (float sx in new[] { -1f, 1f }) CandleBlob(bm, 1, hc, hr, sx * 0.39f, ey - 0.15f, new Vector3(0.10f, 0.06f, 0.014f), 0.002f, 1, Vector3.zero);
            CandleSurfTube(bm, 2, hc, hr, CandleLine(V2(-0.045f, ey - 0.10f), V2(0.045f, ey - 0.175f), 2), 0.012f, 0.017f, 6, Vector3.zero, 0);
            CandleSurfTube(bm, 2, hc, hr, CandleLine(V2(0.045f, ey - 0.10f), V2(-0.045f, ey - 0.175f), 2), 0.012f, 0.017f, 6, Vector3.zero, 0);
            BossPart(core, "Body", bm, Vector3.zero, CandleYellow, CandlePink, CandleDark);

            // eyes (big dark ovals, squint slowly) and short thick angry brows (twitch)
            Vector3 eyePivot = hc + new Vector3(0f, ey, 0f);
            var em = new MeshBuilder(2);
            foreach (float sx in new[] { -1f, 1f })
            {
                CandleBlob(em, 0, hc, hr, sx * 0.215f, ey, new Vector3(0.086f, 0.118f, 0.035f), 0f, 2, eyePivot);
                CandleBlob(em, 1, hc, hr, sx * 0.215f + 0.028f, ey + 0.005f, Vector3.one * 0.024f, 0.032f, 1, eyePivot);
            }
            var eyes = BossPart(core, "Eyes", em, eyePivot, CandleDark, "M_Pearl");
            BossMotion(eyes, Vector3.zero, 0f, Vector3.zero, 0f, new Vector3(0f, -0.09f, 0f), 1.3f, 0.5f);
            foreach (float sx in new[] { -1f, 1f })
            {
                Vector3 nrm;
                Vector3 pivot = CandleSurf(hc, hr, sx * 0.21f, ey + 0.12f, out nrm) + nrm * 0.04f;
                var bw = new MeshBuilder(1);
                CandleSurfTaper(bw, 0, hc, hr, CandleLine(V2(sx * 0.325f, ey + 0.188f), V2(sx * 0.09f, ey + 0.07f), 5), 0.04f, 0.037f, 0.055f, 8, pivot);
                var brow = BossPart(core, sx < 0f ? "BrowR" : "BrowL", bw, pivot, CandleDark);
                BossMotion(brow, new Vector3(0f, 0.012f, 0f), 3.3f, new Vector3(0f, 0f, 5f * sx), 3.3f, default(Vector3), 2f, sx < 0f ? 0.4f : 2.1f);
            }

            // ---- flame tongues (view coords; yaw turns a tongue's face toward the viewer's right, tilt < 0 leans it back)
            var flames = BossGroup(core, "Flames", Vector3.zero);
            // hood: the faceted flame shell that frames the face (breathes a little)
            var hood = BossPart(flames, "Hood", CandleHoodMesh(hr), hc, CandleYellow, CandleOrange, CandleCoral);
            BossMotion(hood, Vector3.zero, 0f, Vector3.zero, 0f, new Vector3(0.015f, 0.02f, 0.015f), 3.6f, 1.9f, true);
            // main tongue: a ribbon in an S curve (root + whipping tip): straight up, sweeping to the upper right, tip curling up again
            {
                const float mA = -5f, mLean = 135f, mCurl = -125f, mLen = 1.17f, mW = 0.31f, mTaper = 0.62f;
                Vector3 mid, quarter, dummy;
                CandleTongueMesh(mA, mLean, mCurl, mLen, mW, 0.36f, 0.2f, 0.62f, 101, 10, 0, 3, out quarter, mTaper);
                var lo = CandleTongueMesh(mA, mLean, mCurl, mLen, mW, 0.36f, 0.2f, 0.62f, 101, 10, 0, 5, out mid, mTaper);
                var tLo = BossPart(flames, "MainTongue", lo, CandleV(0.05f, 1.46f, -0.15f) - cp, CandleYellow, CandleOrange, CandleCoral);
                tLo.localRotation = Quaternion.Euler(-5f, -6f, 0f);
                BossMotion(tLo, Vector3.zero, 0f, new Vector3(0f, 0f, 6f), 2.4f, new Vector3(0.04f, 0.06f, 0.04f), 3.1f, 0f);
                var hi = CandleTongueMesh(mA, mLean, mCurl, mLen, mW, 0.36f, 0.2f, 0.62f, 101, 10, 5, 10, out dummy, mTaper);
                var tHi = BossPart(tLo, "MainTongueTip", hi, mid, CandleYellow, CandleOrange, CandleCoral);
                BossMotion(tHi, Vector3.zero, 0f, new Vector3(0f, 0f, 14f), 2.4f, new Vector3(0.03f, 0.07f, 0.03f), 3.1f, -1.0f);
                // second lobe splitting off under the main ribbon: runs right, its tip curls up
                Vector3 e2;
                var lobe = CandleTongueMesh(85f, -5f, -85f, 0.86f, 0.22f, 0.36f, 0.25f, 0.62f, 5, 6, 0, 6, out e2);
                var tLobe = BossPart(tLo, "MainLobe", lobe, quarter + new Vector3(0f, 0f, 0.04f), CandleYellow, CandleOrange, CandleCoral);
                BossMotion(tLobe, Vector3.zero, 0f, new Vector3(0f, 0f, 12f), 3.3f, new Vector3(0.05f, 0.12f, 0.05f), 4.2f, 5.1f, true);
            }
            // outer layer: big orange / coral tongues with hooked tips, framing the face (all clearly lower than the main tongue)
            CandleTongue(flames, cp, "T_UpL", -0.22f, 1.55f, -0.20f, -5f, -8f, -20f, -20f, 80f, 0.52f, 0.29f, 0.34f, 0.28f, 0.66f, 2, 16f, 3.1f, 6);
            CandleTongue(flames, cp, "T_HookL", -0.47f, 1.24f, 0.08f, -10f, -4f, -102f, 62f, 125f, 1.04f, 0.29f, 0.34f, 0.26f, 0.64f, 3, 13f, 2.7f, 7);
            CandleTongue(flames, cp, "T_HookR", 0.49f, 1.27f, 0.08f, 10f, -4f, 98f, -58f, -128f, 1.02f, 0.28f, 0.34f, 0.26f, 0.64f, 4, 13f, 2.9f, 7);
            CandleTongue(flames, cp, "T_UpL2", -0.43f, 1.42f, -0.04f, -8f, -8f, -68f, 15f, 120f, 0.78f, 0.28f, 0.34f, 0.28f, 0.66f, 6, 15f, 2.8f, 6);
            CandleTongue(flames, cp, "T_LowL", -0.51f, 1.11f, 0.12f, -15f, -4f, -100f, 45f, 115f, 0.54f, 0.19f, 0.4f, 0.32f, 0.72f, 7, 16f, 3.6f, 5);
            CandleTongue(flames, cp, "T_LowR", 0.53f, 1.13f, 0.12f, 15f, -4f, 98f, -42f, -115f, 0.52f, 0.19f, 0.4f, 0.32f, 0.72f, 8, 16f, 3.4f, 5);
            // middle layer: broad yellow tongues parting over the forehead, orange at the tips (few, large facets)
            CandleTongue(flames, cp, "T_MidC", -0.08f, 1.56f, 0.12f, 0f, -8f, -14f, 25f, -70f, 0.46f, 0.26f, 0.30f, 0.5f, 0.86f, 9, 14f, 3.8f, 5);
            CandleTongue(flames, cp, "T_MidL", -0.30f, 1.50f, 0.12f, -12f, -8f, -42f, 15f, 70f, 0.56f, 0.27f, 0.30f, 0.5f, 0.86f, 10, 14f, 3.5f, 5);
            CandleTongue(flames, cp, "T_MidR", 0.27f, 1.52f, 0.12f, 12f, -8f, 34f, -10f, -70f, 0.54f, 0.26f, 0.30f, 0.5f, 0.86f, 11, 14f, 4.0f, 5);
            // back of the head (volume when seen from the side)
            CandleTongue(flames, cp, "T_BackC", -0.05f, 1.50f, -0.37f, 0f, -30f, -5f, -20f, 60f, 0.50f, 0.30f, 0.36f, 0.24f, 0.62f, 17, 13f, 3.0f, 5);
            CandleTongue(flames, cp, "T_BackL", -0.32f, 1.31f, -0.33f, -45f, -22f, -55f, 0f, 90f, 0.70f, 0.28f, 0.36f, 0.24f, 0.62f, 18, 13f, 3.2f, 5);
            CandleTongue(flames, cp, "T_BackR", 0.32f, 1.31f, -0.33f, 45f, -22f, 55f, 0f, -90f, 0.70f, 0.28f, 0.36f, 0.24f, 0.62f, 19, 13f, 2.9f, 5);

            // ---- hands gripping the rim (they stay on the stump while the body bobs; fingers tap)
            foreach (float sv in new[] { -1f, 1f })               // view side: +1 = the viewer's right (rests on the pink icing)
            {
                var hm = new MeshBuilder(1);
                hm.Sphere(0, new Vector3(0f, 0f, -0.10f), new Vector3(0.075f, 0.065f, 0.17f), 1);
                hm.Sphere(0, new Vector3(0f, 0.03f, 0.10f), new Vector3(0.125f, 0.085f, 0.115f), 2);
                foreach (float dx in new[] { -0.08f, 0f, 0.08f }) hm.Sphere(0, new Vector3(dx, -0.03f, 0.2f), new Vector3(0.045f, 0.07f, 0.045f), 1);
                Vector3 hp = CandleV(sv * 0.33f, sv > 0f ? 0.93f : 0.90f, sv > 0f ? 0.585f : 0.555f);
                var hand = BossPart(BossForm, sv > 0f ? "HandR" : "HandL", hm, hp, CandleYellow);
                hand.localRotation = Quaternion.Euler(-4f, Mathf.Atan2(hp.x, hp.z) * Mathf.Rad2Deg, 0f);
                BossMotion(hand, Vector3.zero, 0f, new Vector3(7f, 0f, 0f), 5.2f, default(Vector3), 2f, sv > 0f ? 0f : 1.7f);
            }

            // ---- loose sparks floating around
            float[][] sparks =
            {
                // vx, y, z, a0, curl, size
                new[] { -0.80f, 2.02f, 0.10f, -20f, 80f, 1.0f },
                new[] { 1.00f, 1.25f, 0.20f, 25f, -90f, 0.85f },
                new[] { -1.05f, 1.55f, 0.00f, -30f, 70f, 0.8f },
                new[] { 0.98f, 1.90f, 0.10f, 15f, -80f, 1.1f },
            };
            for (int i = 0; i < sparks.Length; i++)
            {
                var sp = sparks[i]; Vector3 e;
                var sm = CandleTongueMesh(sp[3], 0f, sp[4], 0.32f * sp[5], 0.10f * sp[5], 0.6f, 0.3f, 0.65f, 200 + i, 5, 0, 5, out e);
                var spark = BossPart(BossForm, "Spark" + (i + 1), sm, CandleV(sp[0], sp[1], sp[2]), CandleYellow, CandleOrange, CandleCoral);
                BossMotion(spark, new Vector3(0.04f, 0.14f, 0f), 2.1f + i * 0.23f, new Vector3(0f, 0f, 28f), 3.0f + i * 0.3f, new Vector3(0.15f, 0.2f, 0.15f), 4f, i * 2.3f + 0.4f, true);
            }
        }

        // ------------------------------------------------------------------ friendly form: the rigged candle companion (origin = seat point)
        /// <summary>Material of the rigged model for one of its FBX material slots.</summary>
        static string CandleRigMat(string slot)
        {
            switch (slot.Replace(" (Instance)", "").Trim())
            {
                case "WaxTop": case "WaxDrip": return CandleFWaxTop;
                case "WaxNub": return CandleFNub;
                case "Wick": return CandleFWick;
                case "Eye": return CandleFEye;
                case "EyeHi": return CandleFEyeHi;
                case "Blush": return CandleFBlush;
                case "BlushLine": return CandleFBlushLine;
                case "Mouth": return CandleFMouth;
                case "Tongue": return CandleFTongue;
                case "Flame": return CandleFFlame;
                default: return CandleFWax;
            }
        }

        static Color CandleRigFlameColour(float t)
        {
            Color gold = new Color(1.0f, 0.55f, 0.10f), orange = new Color(1.0f, 0.32f, 0.06f), tip = new Color(0.95f, 0.21f, 0.06f);
            return t < 0.55f ? Color.Lerp(gold, orange, Mathf.SmoothStep(0f, 1f, t / 0.55f)) : Color.Lerp(orange, tip, Mathf.SmoothStep(0f, 1f, (t - 0.55f) / 0.45f));
        }

        /// <summary>The flame for the CandleFlame shader: a copy of the skinned flame mesh with vertex colours, height fraction
        /// (uv0.x), offset from the flame root (uv2) and a smooth halo egg (alpha 0) around it, all on the Flame bone.</summary>
        static int CandleRigFlame(SkinnedMeshRenderer smr)
        {
            var src = smr.sharedMesh;
            Vector3[] v = src.vertices, n = src.normals;
            var bw = src.boneWeights;
            int[] tri = src.triangles;
            float minY = v.Min(p => p.y), maxY = v.Max(p => p.y), H = Mathf.Max(0.01f, maxY - minY);
            var low = v.Where(p => p.y < minY + 0.12f * H).ToArray();
            var root = new Vector3(low.Average(p => p.x), minY, low.Average(p => p.z));
            var V = new List<Vector3>(); var N = new List<Vector3>(); var Cols = new List<Color>(); var U0 = new List<Vector2>();
            var U2 = new List<Vector3>(); var W = new List<BoneWeight>(); var T = new List<int>();
            for (int i = 0; i < v.Length; i++)
            {
                float t = Mathf.Clamp01((v[i].y - minY) / H);
                V.Add(v[i]); N.Add(n[i]); U0.Add(new Vector2(t, 0f)); U2.Add(v[i] - root); W.Add(bw[i]);
                var c = CandleRigFlameColour(t); c.a = 1f; Cols.Add(c);
            }
            T.AddRange(tri);
            // halo: a smooth egg round the flame (alpha 0 = additive glow shell), on the same bone as the flame
            {
                int o = V.Count, seg = 20, rings = 12;
                Vector3 hc = root + Vector3.up * (0.42f * H);
                Vector3 hr = new Vector3(0.20f, 0.30f, 0.20f);
                BoneWeight hw = bw[0];
                for (int r = 0; r <= rings; r++)
                    for (int k = 0; k <= seg; k++)
                    {
                        float th = Mathf.PI * r / rings, ph = 2f * Mathf.PI * k / seg;
                        Vector3 d = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), -Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                        Vector3 p = hc + Vector3.Scale(d, hr);
                        float t = Mathf.Clamp01((p.y - minY) / H);
                        V.Add(p); N.Add(new Vector3(d.x / hr.x, d.y / hr.y, d.z / hr.z).normalized); U0.Add(new Vector2(t, 0f)); U2.Add(p - root); W.Add(hw);
                        var c = CandleRigFlameColour(0.25f); c.a = 0f; Cols.Add(c);
                    }
                for (int r = 0; r < rings; r++)
                    for (int k = 0; k < seg; k++)
                    {
                        int a = o + r * (seg + 1) + k, a2 = a + seg + 1;
                        T.Add(a); T.Add(a2); T.Add(a + 1); T.Add(a2); T.Add(a2 + 1); T.Add(a + 1);   // front = Cross(b-a, c-a) outward
                    }
            }
            var m = new Mesh { name = "Boss_candle_FriendFlame" };
            m.SetVertices(V); m.SetNormals(N); m.SetColors(Cols); m.SetUVs(0, U0); m.SetUVs(2, U2);
            m.boneWeights = W.ToArray(); m.bindposes = src.bindposes;
            m.SetTriangles(T, 0);
            m.RecalculateBounds();
            AssetDatabase.CreateAsset(m, Gen + "/Meshes/Boss_candle_FriendFlame.asset");
            smr.sharedMesh = m;
            smr.sharedMaterials = new[] { Mat(CandleFFlame) };
            smr.shadowCastingMode = ShadowCastingMode.Off;
            smr.receiveShadows = false;
            var b = smr.localBounds; b.Expand(0.25f); smr.localBounds = b;
            return T.Count / 3;
        }

        static RuntimeAnimatorController CandleRigController(Dictionary<string, AnimationClip> clips)
        {
            MakeFolder(Gen + "/Animation");
            var ac = AnimatorController.CreateAnimatorControllerAtPath(Gen + "/Animation/Boss_candle_Cute.controller");
            var sm = ac.layers[0].stateMachine;
            var sit = sm.AddState("Sit"); sit.motion = clips["Sit"];
            sm.defaultState = sit;
            return ac;
        }

        static void CandleBuildCute()
        {
            var imp = AssetImporter.GetAtPath(CandleRigFbx) as ModelImporter;
            if (imp != null && (imp.animationType != ModelImporterAnimationType.Generic || !imp.isReadable))
            {
                AssetDatabase.ImportAsset(CandleRigFbx, ImportAssetOptions.ForceUpdate);   // imported before its postprocessor existed
                Log("  boss 'candle': re-imported " + CandleRigFbx + " with its import settings");
            }
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(CandleRigFbx);
            var clips = new Dictionary<string, AnimationClip>();
            foreach (var c in AssetDatabase.LoadAllAssetsAtPath(CandleRigFbx).OfType<AnimationClip>())
                if (!c.name.StartsWith("__preview__")) clips[c.name] = c;
            if (fbx == null || !clips.ContainsKey("Sit"))
            {
                Log("  WARN boss 'candle': " + CandleRigFbx + (fbx == null ? " is missing" : " has no Sit clip (found: " + string.Join(", ", clips.Keys) + ")") + " - building the procedural friendly form");
                CandleBuildCuteProcedural();
                return;
            }
            var model = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);   // the flame mesh is replaced
            model.name = "CandleFriend";
            model.transform.SetParent(CuteForm, false);
            model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // the FBX faces -Z; the friend faces +Z (forward in the seat)
            int tris = 0, flameTris = 0;
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (smr.name.Contains("Flame")) { flameTris = CandleRigFlame(smr); bossActor_partCount++; continue; }
                var src = smr.sharedMaterials;
                var ms = new Material[src.Length];
                for (int i = 0; i < ms.Length; i++) ms[i] = Mat(CandleRigMat(src[i] != null ? src[i].name : ""));
                smr.sharedMaterials = ms;
                smr.shadowCastingMode = ShadowCastingMode.On;
                if (smr.sharedMesh != null) tris += smr.sharedMesh.triangles.Length / 3;
                bossActor_partCount++;
            }
            var anim = model.GetComponent<Animator>();
            if (anim == null) anim = model.AddComponent<Animator>();
            anim.runtimeAnimatorController = CandleRigController(clips);
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            var rig = bossRoot.AddComponent<BossRig>();
            rig.animator = anim; rig.idle = clips["Sit"];
            AnimationClip walk; if (clips.TryGetValue("Walk", out walk)) rig.walk = walk;
            bossActor.rig = rig;
            // the clip must really move the bones (wrong bone paths would leave the model in its rest pose)
            var bones = model.GetComponentsInChildren<Transform>();
            Transform armL = bones.FirstOrDefault(x => x.name == "Arm_L");
            float sitLen = clips["Sit"].length;
            if (armL != null)
            {
                rig.Pose(0f, false); Vector3 s0 = armL.localScale;
                rig.Pose(sitLen * 0.675f, false); Vector3 s1 = armL.localScale;   // top of the cheer
                float k0 = Mathf.Max(s0.x, s0.y, s0.z), k1 = Mathf.Max(s1.x, s1.y, s1.z);
                Log((k0 > 2.5f && k1 > 2.5f ? "  " : "  FAIL ") + "boss 'candle' friend rig: wax arm stretch x" + k0.ToString("F1") + " on the bar, x" + k1.ToString("F1") + " in the cheer (expect ~4-6)");
            }
            else Log("  FAIL boss 'candle' friend rig: no Arm_L bone in " + CandleRigFbx);
            // seat fit over the whole loop (baked skinned mesh, in the friend form's space) and the hands on the lap bar
            Vector3 lo = Vector3.one * 1e9f, hi = -Vector3.one * 1e9f;
            Transform handL = bones.FirstOrDefault(x => x.name == "Hand_L"), handR = bones.FirstOrDefault(x => x.name == "Hand_R");
            float handOff = 0f; int handN = 0;
            var baked = new Mesh();
            for (int k = 0; k < 24; k++)
            {
                float u = k / 24f;
                rig.Pose(sitLen * u, false);
                if (handL != null && handR != null && (u < 0.5f || u > 0.86f))          // outside the cheer
                {
                    foreach (var h in new[] { handL, handR })
                    {
                        Vector3 p = CuteForm.InverseTransformPoint(h.position);
                        handOff = Mathf.Max(handOff, Vector3.Distance(p, new Vector3(Mathf.Sign(p.x) * CandleRigHand.x, CandleRigHand.y, CandleRigHand.z)));
                    }
                    handN++;
                }
                foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (smr.name.Contains("Flame")) continue;
                    smr.BakeMesh(baked, true);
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
            Log((width <= 0.58f ? "  " : "  FAIL ") + "boss 'candle' friend rig: " + CandleRigFbx + ", " + tris + " + " + flameTris + " (flame + halo) skinned triangles, clips " + string.Join(" / ", clips.Keys)
                + "; seated over the loop x " + lo.x.ToString("F2") + ".." + hi.x.ToString("F2") + " y " + lo.y.ToString("F2") + ".." + hi.y.ToString("F2") + " z " + lo.z.ToString("F2") + ".." + hi.z.ToString("F2")
                + " (width limit 0.58 m)");
            if (handN == 0) Log("  WARN boss 'candle' friend rig: no Hand_L / Hand_R bones - hands on the lap bar not checked");
            else Log((handOff <= 0.05f ? "  " : "  WARN ") + "boss 'candle' friend rig: hands on the lap bar within " + (handOff * 100f).ToString("F1") + " cm of " + CandleRigHand.ToString("F3") + " (outside the cheer, limit 5 cm)");
        }

        // ------------------------------------------------------------------ older procedural friendly form (fallback without the FBX)
        static void CandleBuildCuteProcedural()
        {
            const float bz = -0.05f;                              // the body sits a little back from the seat point
            // tummy + legs (peach); legs lie forward on the cushion, under the lap bar, and kick up and down
            var lb = new MeshBuilder(1);
            lb.Sphere(0, new Vector3(0f, 0.17f, bz), new Vector3(0.175f, 0.20f, 0.165f), 2);
            BossPart(CuteForm, "Tummy", lb, Vector3.zero, CandlePeach);
            foreach (float sx in new[] { -1f, 1f })
            {
                var lm = new MeshBuilder(1);
                lm.Push(Vector3.zero, Quaternion.Euler(82f, sx * 10f, 0f), Vector3.one);
                lm.Lathe(0, new[] { V2(0.001f, -0.05f), V2(0.045f, -0.04f), V2(0.062f, 0f), V2(0.06f, 0.17f), V2(0.062f, 0.25f), V2(0.078f, 0.30f),
                    V2(0.082f, 0.34f), V2(0.066f, 0.385f), V2(0.032f, 0.405f), V2(0.001f, 0.41f) }, 12);
                lm.Pop();
                var leg = BossPart(CuteForm, sx < 0f ? "LegR" : "LegL", lm, new Vector3(sx * 0.095f, 0.09f, 0.05f), CandlePeach);
                BossMotion(leg, Vector3.zero, 0f, new Vector3(5f, 0f, 0f), 3.2f, default(Vector3), 2f, sx < 0f ? 0f : Mathf.PI);
            }

            // everything above the lap sways together
            Vector3 up = new Vector3(0f, 0.28f, bz);
            var upper = BossGroup(CuteForm, "Upper", up);
            BossMotion(upper, new Vector3(0f, 0.01f, 0f), 2.6f, new Vector3(0f, 0f, 3.5f), 1.6f, new Vector3(0.02f, -0.025f, 0.02f), 2.6f);

            // wax collar with small drips and the pink scarf on the viewer's right (mesh in absolute heights around the body axis)
            const float cy = 0.035f;                              // collar lift
            var cm = new MeshBuilder(2);
            MeshBuilder.Disp hemD = (ring, th, p) =>
            {
                float sc = ring <= 2 ? 0.03f * (0.5f + 0.5f * Mathf.Sin(7f * th + 0.5f)) * (ring == 2 ? 0.4f : 1f) : 0f;
                return new Vector3(p.x, p.y - sc, p.z);
            };
            cm.Lathe(0, new[] { V2(0.10f, 0.27f + cy), V2(0.215f, 0.262f + cy), V2(0.252f, 0.29f + cy), V2(0.262f, 0.335f + cy), V2(0.243f, 0.385f + cy),
                V2(0.16f, 0.415f + cy), V2(0.05f, 0.415f + cy) }, 20, false, false, hemD);
            float[] cTh = { 30f, 72f, 250f, 300f, 345f }; float[] cLen = { 0.10f, 0.13f, 0.11f, 0.10f, 0.12f };
            for (int i = 0; i < cTh.Length; i++)
            {
                float th = cTh[i] * Mathf.Deg2Rad;
                CandleDrip(cm, 0, new Vector3(Mathf.Cos(th) * 0.222f, 0.275f + cy, Mathf.Sin(th) * 0.222f), cLen[i], 0.03f, 0.037f, 6);
            }
            CandleDrape(cm, 1, 95f, 215f, 18, new[] { 0.15f, 0.232f, 0.272f, 0.282f, 0.278f, 0.245f },
                new[] { 0.432f + cy, 0.414f + cy, 0.372f + cy, 0.325f + cy }, new[] { 0.85f, 1f },
                0.25f + cy, 0.02f, 0.04f, 0.08f, new Vector3(0f, 0.3f, 0f), false);
            CandleDrip(cm, 1, new Vector3(Mathf.Cos(125f * Mathf.Deg2Rad) * 0.243f, 0.25f + cy, Mathf.Sin(125f * Mathf.Deg2Rad) * 0.243f), 0.11f, 0.032f, 0.04f, 6);
            CandleDrip(cm, 1, new Vector3(Mathf.Cos(165f * Mathf.Deg2Rad) * 0.243f, 0.25f + cy, Mathf.Sin(165f * Mathf.Deg2Rad) * 0.243f), 0.15f, 0.032f, 0.04f, 6);
            BossPart(upper, "Collar", cm, new Vector3(0f, -up.y, 0f), CandleWax, CandlePink);

            // droplet head (pivot at its centre): round below, onion shoulders, thin neck. Its chin stays above the lap bar.
            float R = 0.25f, headY = 0.66f, tipY = 0.275f;
            var prof = new List<Vector2>();
            for (int i = 0; i <= 8; i++)
            {
                float a = Mathf.Lerp(-90f, 28f, i / 8f) * Mathf.Deg2Rad;
                prof.Add(V2(Mathf.Max(0.001f, R * Mathf.Cos(a)), R * Mathf.Sin(a)));
            }
            Vector2 p0 = prof[prof.Count - 1], t0 = V2(-Mathf.Sin(28f * Mathf.Deg2Rad), Mathf.Cos(28f * Mathf.Deg2Rad));
            Vector2 p1 = p0 + t0 * 0.09f, p2 = V2(0.042f, 0.185f), p3 = V2(0.028f, tipY);
            for (int i = 1; i <= 7; i++)
            {
                float t = i / 7f, u = 1f - t;
                prof.Add(u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3);
            }
            var hm = new MeshBuilder(3);
            hm.Lathe(0, prof, 20);
            Vector3 hc = Vector3.zero, hr = Vector3.one * R;
            foreach (float sx in new[] { -1f, 1f })
            {
                var arc = new List<Vector2>();
                for (int k = 0; k <= 6; k++)
                {
                    float a = Mathf.Lerp(160f, 20f, k / 6f) * Mathf.Deg2Rad;
                    arc.Add(V2(sx * 0.104f + 0.054f * Mathf.Cos(a), 0.024f + 0.047f * Mathf.Sin(a)));
                }
                CandleSurfTube(hm, 2, hc, hr, arc, 0.006f, 0.019f, 6, Vector3.zero, 0);
                CandleBlob(hm, 1, hc, hr, sx * 0.17f, -0.04f, new Vector3(0.05f, 0.033f, 0.008f), 0.001f, 1, Vector3.zero);
            }
            // open smiling mouth (flat top, round bottom) + tongue
            {
                Vector3 n;
                var outline = new List<Vector3>();
                for (int k = 0; k <= 8; k++)
                {
                    float a = Mathf.Lerp(180f, 360f, k / 8f) * Mathf.Deg2Rad;
                    outline.Add(CandleSurf(hc, hr, 0.06f * Mathf.Cos(a), -0.022f + 0.07f * Mathf.Sin(a), out n) + n * 0.004f);
                }
                Vector3 mc = CandleSurf(hc, hr, 0f, -0.05f, out n) + n * 0.004f;
                hm.Fan(2, mc, outline, Vector3.forward);
                CandleBlob(hm, 1, hc, hr, 0f, -0.074f, new Vector3(0.031f, 0.016f, 0.006f), 0.004f, 1, Vector3.zero);
            }
            var head = BossPart(upper, "Head", hm, new Vector3(0f, headY - up.y, 0f), CandleYellow, CandlePink, CandleDark);
            BossMotion(head, Vector3.zero, 0f, new Vector3(2.5f, 0f, 2.5f), 2.1f, default(Vector3), 2f, 0.8f);

            // curly hook on top (a slim cream soft-serve tip / wick), wobbles
            var km = new MeshBuilder(1);
            var hook = new List<Vector3>();
            Vector3 q = new Vector3(0f, -0.02f, 0f);
            int hn = 14; float hl = 0.27f;
            for (int i = 0; i <= hn; i++)
            {
                hook.Add(q);
                float s = (i + 0.5f) / hn;
                float h = 300f * Mathf.Pow(s, 1.4f) * Mathf.Deg2Rad;
                q += new Vector3(-Mathf.Sin(h), Mathf.Cos(h), 0f) * (hl / hn) * Mathf.Lerp(1.3f, 0.7f, s);
            }
            CandleTaperTube(km, 0, hook, 0.03f, 0.017f, 7);
            km.Sphere(0, hook[hook.Count - 1], Vector3.one * 0.024f, 1);
            var hookT = BossPart(head, "Hook", km, new Vector3(0f, tipY, 0f), CandleWax);
            BossMotion(hookT, Vector3.zero, 0f, new Vector3(0f, 0f, 11f), 3.4f, new Vector3(0f, 0.05f, 0f), 3.4f, 1.2f);

            // arms: mitten hands rest on the lap bar (y = 0.35, z = 0.32, radius 0.04), they stay there while the body sways
            foreach (float sx in new[] { -1f, 1f })
            {
                Vector3 sh = new Vector3(sx * 0.16f, 0.385f, 0.05f), hd = new Vector3(sx * 0.12f, 0.436f, 0.32f) - sh;
                var am = new MeshBuilder(1);
                CandleTaperTube(am, 0, new[] { Vector3.zero, hd * 0.5f + new Vector3(0f, 0.02f, 0f), hd }, 0.044f, 0.038f, 7);
                am.Sphere(0, hd + new Vector3(0f, 0f, 0.01f), new Vector3(0.063f, 0.045f, 0.066f), 1);
                var arm = BossPart(CuteForm, sx < 0f ? "ArmR" : "ArmL", am, sh, CandleYellow);
                BossMotion(arm, Vector3.zero, 0f, new Vector3(3f, 0f, 0f), 3.2f, default(Vector3), 2f, sx < 0f ? 0.6f : 2.4f);
            }
        }
    }
}
