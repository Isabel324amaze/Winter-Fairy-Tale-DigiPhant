// Winter Fairy Tale - the surprise birthday hall on the ground floor of the castle keep (the end of the coaster).
// Story (team sheet): it is the elephant's birthday; it wakes in an empty house and thinks everyone forgot, while the whole
// snow kingdom secretly prepares a surprise party. The four fires are ONE birthday candle split into four lights:
//   cookfire / warmth / cooking the dinner (coal)      candlelight / blessing / baking the cake (candle)
//   campfire / company / singing in a circle (giant)   will-o'-the-wisp / wishes / carried up to the sky (ghost)
// At the end of the ride the four fires flow back into the same candle, whose flame has four colour layers.
//
// Three prefabs, all placed at the keep's origin (castle local (0, 9, 2)). They are modelled in METRES in the "hall frame"
// (origin = the keep's origin = courtyard floor on the keep axis, world = PartyOrigin + p); the root matrix scales by
// 1 / CastleScale because the castle prefab is scaled by CastleScale.
//   Castle_PartyHall     room shell: inward walls (lavender wainscot, blush walls, cream pilasters, gold rails, cornice),
//                        terrazzo floor with chips in the four fire colours, octagonal dome (lavender dusk to night velvet)
//                        with gold ribs, stars and a skylight, the four-petal halo window, threshold, steps, rose carpet.
//                        No LOD: the keep's outer shell is single-sided, culling the room would let far views look through.
//   Castle_BirthdayCake  three-tier cake (pleats, drips, pearls, garlands, roses, strawberries, sugar snowflakes), the big
//                        candle with its four-colour flame and the wish spark; four softly glowing ribbons (the four fires)
//                        spiral up the cake and wind round the candle.
//   Castle_PartyProps    story corners as seen from the train (left to right = boss order): dinner fireplace and cart
//                        (cookfire), the cake (candlelight), wish orbs rising to the skylight (wisp), crystal campfire,
//                        golden singing ring and gramophone (campfire); the elephant's seat and hat, four macaron cushions
//                        with little hats for the friends, gifts, bunting with fairy lights, balloons, opened door leaves.
// Everything: no shadows, materials with the interior shadow lift, one point light (WarmLight_PartyHall, in the scene).
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;

namespace WinterFairyTale.EditorTools
{
    public static partial class WFT_Builder
    {
        /// <summary>The hall exists only on the procedural Pastel castle (the imported FBX castle has no keep to open).</summary>
        public static bool PartyHallOn { get { return PastelLook && !UseExternalCastle; } }

        // keep-local units (shared with BuildGrandTower): hall floor, inner wall apothem and height, door hole
        const float HallFloorL = 0.9f, HallInApL = 5.21f, HallWallTopL = 12f;
        const float HallDoorHalfL = 1.8f, HallDoorSpringL = 5.4f;

        /// <summary>L4 (Snow Ridge story levels): the ride enters the castle through a gate in the east curtain wall and stops
        /// at a small puzzle room against the keep's east face; the keep's east facet (k = 7) gets a second doorway from that
        /// room into the birthday hall. Off: the classic layout (the ride comes through the main gate, one doorway, k = 5).</summary>
        static bool CastleSideEntry { get { return LevelsOn && PartyHallOn; } }
        /// <summary>Castle-local z of the east gate / the puzzle room axis / the keep's east doorway (world z = 180 + 1.3 x 2 = 182.6).</summary>
        const float L4SideGateZ = 2f;
        const int HallEastFacet = 7;
        /// <summary>Facets of the keep / hall octagon with a doorway.</summary>
        static bool HallDoorFacet(int k) { return k == 5 || (k == HallEastFacet && CastleSideEntry); }

        /// <summary>World position of the keep's origin (the hall frame's origin).</summary>
        static Vector3 PartyOrigin { get { return new Vector3(CastleC.x, CastleY + 9f * CastleScale, CastleC.y + 2f * CastleScale); } }
        /// <summary>Ride-test picture "Play_Final_party": behind the train, looking over the friends into the hall.</summary>
        public static Vector3 PartyFinalCamPos { get { return PartyOrigin + new Vector3(1.8f, 3.7f, -13.8f); } }
        public static Vector3 PartyFinalCamTarget { get { return PartyOrigin + new Vector3(-0.2f, 5.9f, 0.8f); } }

        // hall frame (metres)
        static float HF { get { return HallFloorL * CastleScale; } }        // floor 1.17
        static float HAp { get { return HallInApL * CastleScale; } }        // inner wall apothem 6.77
        static float HTop { get { return HallWallTopL * CastleScale; } }    // wall top 15.6
        static Vector3 CakeC { get { return new Vector3(0f, HF, 0.8f); } }  // cake centre on the floor
        const float HallA0 = Mathf.PI / 8f;                                 // octagon angle offset: facet 5 faces -Z

        static int partyTris, partyMats;
        static bool partyFlameOk;     // WinterFairyTale/CandleFlame compiled: the flame is its own vertex-coloured mesh
        const float FlameH = 1.84f;   // four-colour flame height (base 6.55 m above the hall floor)

        // ------------------------------------------------------------------ materials
        static void BuildPartyHallMaterials()
        {
            if (!PartyHallOn) return;
            var made = new List<Material>
            {
                Lit("M_Party_Floor", C(0.98f, 0.94f, 0.91f), 0.5f),
                Lit("M_Party_Dais", C(0.82f, 0.74f, 0.96f), 0.4f),
                Lit("M_Party_Dome", C(0.80f, 0.74f, 0.95f), 0.3f),
                Lit("M_Party_Wall", C(0.98f, 0.84f, 0.87f), 0.2f),
                Lit("M_Party_FrostPink", C(0.97f, 0.79f, 0.86f), 0.45f),
                Lit("M_Party_FrostLilac", C(0.84f, 0.78f, 0.98f), 0.45f),
                Lit("M_Party_FrostCream", C(1.0f, 0.95f, 0.87f), 0.45f),
                Lit("M_Party_Wax", C(1.0f, 0.95f, 0.86f), 0.5f),
                Lit("M_Party_Berry", C(0.95f, 0.50f, 0.58f), 0.7f),
                Lit("M_Party_Velvet", C(0.93f, 0.62f, 0.74f), 0.25f),
                Lit("M_Party_Tile", C(0.97f, 0.80f, 0.84f), 0.6f),
                Lit("M_Party_Coal", C(0.22f, 0.13f, 0.22f), 0.6f),
                Lit("M_Party_Macaron_Coral", C(0.98f, 0.72f, 0.66f), 0.45f),
                Lit("M_Party_Macaron_Butter", C(1.0f, 0.90f, 0.70f), 0.45f),
                Lit("M_Party_Macaron_Lilac", C(0.85f, 0.76f, 0.98f), 0.45f),
                Lit("M_Party_Macaron_Gold", C(0.96f, 0.87f, 0.66f), 0.45f),
                Lit("M_Party_Macaron_Ice", C(0.78f, 0.93f, 0.96f), 0.45f),
            };
            Glass("M_Party_Crystal", new Color(0.80f, 0.95f, 1.0f, 0.4f));
            // Glow colours go through SetColor's gamma -> linear conversion (x^2.2) and the Neutral tonemapper, which turns
            // anything much brighter than ~2.5 linear into white: the flame layers stay saturated at a max channel of ~1.5
            Glow("M_Party_Flame_Coal", new Color(1.72f, 0.68f, 0.40f, 1f));     // root:  cookfire / warmth (coal) - coral orange
            Glow("M_Party_Flame_Candle", new Color(1.70f, 1.26f, 0.46f, 1f));   // belly: candlelight / blessing (candle) - gold
            Glow("M_Party_Flame_Giant", new Color(0.96f, 1.52f, 1.68f, 1f));    // upper: campfire / company (giant) - ice cyan
            Glow("M_Party_Flame_Ghost", new Color(1.15f, 0.52f, 1.75f, 1f));    // tip:   wisp / wishes (ghost) - violet, never blue
            Glow("M_Party_Wisp", new Color(1.5f, 1.32f, 1.62f, 1f));
            Glow("M_Party_WishViolet", new Color(1.0f, 0.55f, 1.6f, 1f));
            Glow("M_Party_WishLilac", new Color(1.38f, 1.12f, 1.58f, 1f));
            Glow("M_Party_Ember", new Color(1.6f, 0.62f, 0.36f, 1f));
            Glow("M_Party_CrystalCore", new Color(0.95f, 1.42f, 1.55f, 1f));
            // the four fires as soft ribbons / halo petals: self-lit but below the bloom threshold
            // pastel light threads, lighter than the lit icing round them (darker ones read as brown cables); linear ~1.6 max
            Glow("M_Party_Ribbon_Coal", new Color(1.24f, 0.96f, 0.88f, 1f));
            Glow("M_Party_Ribbon_Candle", new Color(1.24f, 1.12f, 0.84f, 1f));
            Glow("M_Party_Ribbon_Giant", new Color(0.94f, 1.15f, 1.23f, 1f));
            Glow("M_Party_Ribbon_Ghost", new Color(1.12f, 0.92f, 1.25f, 1f));
            Glow("M_Party_Halo_Center", new Color(1.12f, 1.02f, 1.24f, 1f));   // pale lilac: the yellow flame layer reads against it
            Glow("M_Party_HaloGlass", new Color(0.96f, 0.86f, 1.12f, 1f));
            Glow("M_Party_Skylight", new Color(1.3f, 1.2f, 1.6f, 1f));
            Glow("M_Party_Star", new Color(1.45f, 1.22f, 0.86f, 1f));
            // the candle flame itself: one mesh with vertex colours, soft glowing edge, hot core and halo (WFT_CandleFlame)
            var flameSh = Shader.Find("WinterFairyTale/CandleFlame");
            partyFlameOk = flameSh != null && !ShaderUtil.ShaderHasError(flameSh);
            if (partyFlameOk)
            {
                var fm = new Material(flameSh) { name = "M_Party_CandleFlame" };
                fm.SetFloat("_Intensity", 1.45f);
                fm.SetColor("_CoreColor", new Color(2.3f, 2.1f, 1.85f, 1f));
                fm.SetFloat("_CoreAmount", 0.2f);
                fm.SetFloat("_EdgeSoft", 0.5f);
                fm.SetFloat("_HaloAmount", 0.2f);
                fm.SetFloat("_HaloPower", 3f);
                fm.SetFloat("_Sway", 0.045f);
                fm.SetFloat("_Breath", 0.04f);
                fm.renderQueue = 3000;
                AssetDatabase.CreateAsset(fm, Gen + "/Materials/M_Party_CandleFlame.mat");
                mats["M_Party_CandleFlame"] = fm;
                // L4's four small candle flames: each is ONE fire colour, so they get their own material. With the hero
                // flame's x1.45 brightness and 20 % white core, Neutral tonemapping + bloom washed them out to cream
                // (the coal's coral read as white in the Cut6 close-up). Less brightness, a faint core, a stronger halo.
                var ff = new Material(flameSh) { name = "M_Party_CandleFlame_Four" };
                ff.SetFloat("_Intensity", 0.95f);
                ff.SetColor("_CoreColor", new Color(1.6f, 1.45f, 1.25f, 1f));
                ff.SetFloat("_CoreAmount", 0.07f);
                ff.SetFloat("_EdgeSoft", 0.5f);
                ff.SetFloat("_HaloAmount", 0.32f);
                ff.SetFloat("_HaloPower", 2.5f);
                ff.SetFloat("_Sway", 0.045f);
                ff.SetFloat("_Breath", 0.04f);
                ff.renderQueue = 3000;
                AssetDatabase.CreateAsset(ff, Gen + "/Materials/M_Party_CandleFlame_Four.mat");
                mats["M_Party_CandleFlame_Four"] = ff;
            }
            else Log("  WARN party hall: CandleFlame shader missing/error, the flame falls back to four Glow layers");
            // soft additive aura behind the candle flame (a textured quad, see PartyFlameAura)
            // cinematic: the hall is dimmer, so the aura can be stronger and warmer without washing the wall out
            Fx("M_Party_FlameAura", texs["T_SoftDot"], Cinematic ? new Color(1.0f, 0.82f, 0.72f, 0.75f) : new Color(1.0f, 0.8f, 0.82f, 0.5f), true);
            foreach (var m in made)
            {
                if (m == null || !m.HasProperty("_ShadowLift")) continue;
                // like the villa rooms: lit softly by the sky light and the hall lamp, never by the keep's shadow
                m.SetFloat("_ShadowLift", 1f);
                m.SetColor("_ShadowTint", new Color(0.96f, 0.93f, 1.0f));
                m.SetFloat("_RimStrength", 0.12f);
                // cinematic: a candle-lit hall - only a quarter of the sun, the candle / hearth / crystal-fire lamps do the rest
                if (Cinematic) m.SetFloat("_SunAmount", 0.25f);
                if (m.name == "M_Party_Floor")
                {
                    m.SetFloat("_Speckle", 0.8f); m.SetFloat("_SpeckleDensity", 20f);
                    m.SetColor("_Chip1", new Color(0.97f, 0.62f, 0.52f)); m.SetColor("_Chip2", new Color(0.98f, 0.80f, 0.45f));   // coral, butter
                    m.SetColor("_Chip3", new Color(0.66f, 0.88f, 0.96f)); m.SetColor("_Chip4", new Color(0.74f, 0.62f, 0.96f));   // ice, violet
                }
                if (m.name == "M_Party_Wall")
                {
                    // blush low down, fading to lavender dusk toward the dome (world heights of the hall)
                    float f0 = PartyOrigin.y + HallFloorL * CastleScale;
                    m.SetColor("_TopTint", new Color(0.80f, 0.74f, 0.95f));
                    m.SetFloat("_TopStart", f0 + 5f); m.SetFloat("_TopEnd", f0 + 14f); m.SetFloat("_TopAmount", 0.85f);
                }
                if (m.name == "M_Party_Wall" || m.name == "M_Party_Dome")
                {
                    // the high walls and the dome keep part of the keep's shade: the hall is brightest round the cake and
                    // the hall lamp (point lights ignore shadows), dusk-lavender higher up - a candle-lit room, not a flat box
                    m.SetFloat("_ShadowLift", 0.55f);
                    m.SetColor("_ShadowTint", new Color(0.90f, 0.84f, 1.0f));
                }
                if (m.name == "M_Party_FrostPink" || m.name == "M_Party_FrostLilac" || m.name == "M_Party_FrostCream" || m.name == "M_Party_Berry")
                    m.SetFloat("_Coat", 0.45f);   // glossy icing
            }
        }

        /// <summary>Mesh builder whose submeshes are created on demand, one per material name.</summary>
        sealed class PartyMB
        {
            public readonly MeshBuilder mb = new MeshBuilder(0);
            public readonly List<string> names = new List<string>();
            public int S(string mat)
            {
                int i = names.IndexOf(mat);
                if (i < 0) { names.Add(mat); i = names.Count - 1; mb.EnsureSubs(names.Count); }
                return i;
            }
            public PartyMB() { mb.Push(Matrix4x4.Scale(Vector3.one / CastleScale)); }   // metres -> keep-local units
        }

        /// <summary>When set, PartySave only rewrites the existing LOD0 mesh asset of this prefab (same GUID, so scenes and
        /// prefabs that use it keep their references) instead of saving new assets. Used by RebuildPartyPropsMeshInPlace.</summary>
        static string partyPatchOnly;
        static string partyPatchResult;

        /// <summary>Rebuild only the Castle_PartyProps mesh and write it into the existing mesh asset (for projects that hold
        /// copies of the generated castle, e.g. the teammates' DigiPhant project). Materials must match the saved prefab.</summary>
        public static string RebuildPartyPropsMeshInPlace()
        {
            var flameSh = Shader.Find("WinterFairyTale/CandleFlame");
            partyFlameOk = flameSh != null && !ShaderUtil.ShaderHasError(flameSh);   // as in the full build (wish-orb fallback)
            partyPatchOnly = "Castle_PartyProps"; partyPatchResult = "not built";
            try { BuildPartyProps(); }
            finally { partyPatchOnly = null; }
            return partyPatchResult;
        }

        static void PartySave(string name, PartyMB P, bool lod)
        {
            if (partyPatchOnly != null)
            {
                if (name != partyPatchOnly) return;
                string path = Gen + "/Meshes/" + name + (lod ? "_LOD0" : "") + ".asset";
                var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>(Gen + "/Prefabs/Castle/" + name + ".prefab");
                var pmr = pf != null ? pf.GetComponentInChildren<MeshRenderer>() : null;
                if (old == null || pmr == null) { partyPatchResult = "FAIL missing " + path; return; }
                var have = pmr.sharedMaterials.Select(m => m != null ? m.name : "").ToArray();
                if (!have.SequenceEqual(P.names)) { partyPatchResult = "FAIL materials differ: " + string.Join(",", have) + " vs " + string.Join(",", P.names); return; }
                var pmesh = P.mb.ToMesh(old.name);
                EditorUtility.CopySerialized(pmesh, old);
                Object.DestroyImmediate(pmesh);
                EditorUtility.SetDirty(old);
                AssetDatabase.SaveAssets();
                partyPatchResult = "OK " + path + " " + P.mb.TriCount + " triangles";
                return;
            }
            Log("  party hall: " + name + " " + P.mb.TriCount + " triangles, " + P.names.Count + " materials");
            partyTris += P.mb.TriCount;
            partyMats += P.names.Count;
            if (lod)
            {
                // a single LOD, culled when it is tiny on screen; never casts shadows
                SaveLODPrefab("Castle", name, P.mb, P.names.ToArray(), null, null, 0f, 0.03f, false);
                return;
            }
            var mesh = P.mb.ToMesh(name);
            AssetDatabase.CreateAsset(mesh, Gen + "/Meshes/" + name + ".asset");
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var ms = new Material[P.names.Count];
            for (int i = 0; i < ms.Length; i++) ms[i] = Mat(P.names[i]);
            mr.sharedMaterials = ms;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            prefabs[name] = PrefabUtility.SaveAsPrefabAsset(go, Gen + "/Prefabs/Castle/" + name + ".prefab");
            Object.DestroyImmediate(go);
        }

        static void BuildPartyHallPrefabs()
        {
            partyTris = 0; partyMats = 0;
            BuildCastlePartyHall();
            BuildBirthdayCake();
            BuildPartyProps();
            Log("  party hall: OK tris=" + partyTris + " mats=" + partyMats + " (shell + cake + props)");
        }

        // ------------------------------------------------------------------ octagon helpers (unit agnostic)
        static Vector3 HallOctN(int k, float a0) { float a = a0 + (k + 0.5f) * Mathf.PI / 4f; return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); }
        static Vector3 HallOctCorner(int c, float apothem, float a0)
        {
            float a = a0 + c * Mathf.PI / 4f;
            return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (apothem / Mathf.Cos(Mathf.PI / 8f));
        }

        /// <summary>Flat wall face (plane through o, spanned by right and up, facing n) over [-halfW, halfW] x [y0, y1], with an
        /// optional round-arched hole of half width hh from hy0 (springing at 'spring', crown = spring + hh). y values absolute.</summary>
        static void HallArchFace(MeshBuilder mb, int sub, Vector3 o, Vector3 right, Vector3 n, float halfW, float y0, float y1,
            float hh, float hy0, float spring, int seg = 12)
        {
            Vector3 P(float u, float y) { return o + right * u + Vector3.up * y; }
            if (hh <= 0f) { mb.QuadFacing(sub, P(-halfW, y0), P(halfW, y0), P(halfW, y1), P(-halfW, y1), n); return; }
            float crown = spring + hh, pt = Mathf.Min(crown, y1);
            if (pt > y0)
            {
                mb.QuadFacing(sub, P(-halfW, y0), P(-hh, y0), P(-hh, pt), P(-halfW, pt), n);
                mb.QuadFacing(sub, P(hh, y0), P(halfW, y0), P(halfW, pt), P(hh, pt), n);
            }
            if (hy0 > y0) mb.QuadFacing(sub, P(-hh, y0), P(hh, y0), P(hh, Mathf.Min(hy0, y1)), P(-hh, Mathf.Min(hy0, y1)), n);
            if (y1 > crown) { float yb = Mathf.Max(crown, y0); mb.QuadFacing(sub, P(-halfW, yb), P(halfW, yb), P(halfW, y1), P(-halfW, y1), n); }
            if (y0 <= spring && y1 >= crown)
                for (int i = 0; i < seg; i++)
                {
                    float a0 = Mathf.PI * i / seg, a1 = Mathf.PI * (i + 1) / seg;
                    float x0 = Mathf.Cos(a0) * hh, x1 = Mathf.Cos(a1) * hh;
                    mb.QuadFacing(sub, P(x0, spring + Mathf.Sin(a0) * hh), P(x1, spring + Mathf.Sin(a1) * hh), P(x1, crown), P(x0, crown), n);
                }
        }

        /// <summary>Facet k of an octagonal wall (apothem, angle offset a0), optionally with an arched hole; outward or inward.</summary>
        static void HallOctFacet(MeshBuilder mb, int sub, int k, float apothem, float y0, float y1, float hh, float hy0, float spring, bool facingIn, float a0)
        {
            Vector3 n = HallOctN(k, a0), right = new Vector3(-n.z, 0f, n.x);
            HallArchFace(mb, sub, n * apothem, right, facingIn ? -n : n, apothem * Mathf.Tan(Mathf.PI / 8f), y0, y1, hh, hy0, spring);
        }

        /// <summary>Jambs and barrel vault of an arched hole through facet k, joining the inner (apIn) and outer (apOut) faces.</summary>
        static void HallDoorReveal(MeshBuilder mb, int sub, int k, float apIn, float apOut, float hh, float hy0, float spring, float a0, int seg = 12)
        {
            Vector3 n = HallOctN(k, a0), right = new Vector3(-n.z, 0f, n.x), up = Vector3.up;
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 u = right * (s * hh);
                mb.QuadFacing(sub, n * apIn + u + up * hy0, n * apOut + u + up * hy0, n * apOut + u + up * spring, n * apIn + u + up * spring, -s * right);
            }
            for (int i = 0; i < seg; i++)
            {
                float b0 = Mathf.PI * i / seg, b1 = Mathf.PI * (i + 1) / seg;
                Vector3 p0 = right * (Mathf.Cos(b0) * hh) + up * (spring + Mathf.Sin(b0) * hh);
                Vector3 p1 = right * (Mathf.Cos(b1) * hh) + up * (spring + Mathf.Sin(b1) * hh);
                Vector3 nIn = up * spring - (p0 + p1) * 0.5f;
                mb.QuadFacing(sub, n * apIn + p0, n * apOut + p0, n * apOut + p1, n * apIn + p1, nIn.normalized);
            }
        }

        /// <summary>Tube around an octagon (apothem, height y); with gapHalf > 0 it leaves the door of facet 5 open.</summary>
        static void HallOctRail(MeshBuilder mb, int sub, float apothem, float y, float r, float gapHalf, int sides = 5)
        {
            var pts = new List<Vector3>();
            Vector3 up = Vector3.up * y;
            if (gapHalf > 0f)
            {
                // one run per stretch between doorways (facet 5, and with the L4 side entry also facet 7)
                for (int d = 0; d < 8; d++)
                {
                    if (!HallDoorFacet(d)) continue;
                    int e = d + 1;
                    while (!HallDoorFacet(e % 8)) e++;
                    Vector3 n0 = HallOctN(d, HallA0), r0 = new Vector3(-n0.z, 0f, n0.x);
                    Vector3 n1 = HallOctN(e % 8, HallA0), r1 = new Vector3(-n1.z, 0f, n1.x);
                    pts.Clear();
                    pts.Add(n0 * apothem + r0 * gapHalf + up);
                    for (int c = d + 1; c <= e; c++) pts.Add(HallOctCorner(c % 8, apothem, HallA0) + up);
                    pts.Add(n1 * apothem - r1 * gapHalf + up);
                    mb.Tube(sub, new List<Vector3>(pts), r, sides);
                }
                return;
            }
            for (int c = 0; c <= 8; c++) pts.Add(HallOctCorner(c % 8, apothem, HallA0) + up);
            mb.Tube(sub, pts, r, sides);
        }

        static List<Vector3> HallCircle(Vector3 c, float r, float y, int n)
        {
            var l = new List<Vector3>();
            for (int i = 0; i <= n; i++) { float a = i * Mathf.PI * 2f / n; l.Add(new Vector3(c.x + Mathf.Cos(a) * r, y, c.z + Mathf.Sin(a) * r)); }
            return l;
        }

        /// <summary>Hanging icing / wax drip: neck from 'top' down to a round bulb whose lowest point is 'length' below.</summary>
        static void PartyDrip(MeshBuilder mb, int s, Vector3 top, float length, float rNeck, float rBulb, int sides)
        {
            length = Mathf.Max(length, rBulb * 1.9f);
            float yb = -length + rBulb;
            var prof = new List<Vector2>();
            for (int i = 0; i <= 2; i++)
            {
                float a = Mathf.Lerp(-90f, 30f, i / 2f) * Mathf.Deg2Rad;
                prof.Add(V2(Mathf.Max(0.001f, rBulb * Mathf.Cos(a)), yb + rBulb * Mathf.Sin(a)));
            }
            prof.Add(V2(rNeck, Mathf.Min(yb + rBulb * 1.8f, -0.01f)));
            prof.Add(V2(rNeck, 0f));
            prof.Add(V2(rNeck * 0.4f, 0.04f));
            mb.Push(top, Quaternion.identity, Vector3.one);
            mb.Lathe(s, prof, sides);
            mb.Pop();
        }

        /// <summary>Point on a circle around the cake axis; phi measured from -Z (toward the train), positive toward +X.</summary>
        static Vector3 CakeDir(float phiDeg) { float p = phiDeg * Mathf.Deg2Rad; return new Vector3(Mathf.Sin(p), 0f, -Mathf.Cos(p)); }

        // ================================================================== room shell
        static void BuildCastlePartyHall()
        {
            var P = new PartyMB();
            var mb = P.mb;
            float F = HF, ap = HAp, top = HTop;
            float hh = HallDoorHalfL * CastleScale, spring = HallDoorSpringL * CastleScale;
            float wa = F + 1.4f;
            int sWains = P.S("M_In_Wainscot"), sWall = P.S("M_Party_Wall"), sTrim = P.S("M_In_Trim"), sGold = P.S("M_In_Gold");

            // ---- walls: lavender wainscot, blush above; the front facet has the doorway
            for (int k = 0; k < 8; k++)
            {
                float hole = HallDoorFacet(k) ? hh : 0f;
                HallOctFacet(mb, sWains, k, ap, F, wa, hole, F, spring, true, HallA0);
                HallOctFacet(mb, sWall, k, ap, wa, top, hole, F, spring, true, HallA0);
            }
            // cream baseboard, gold chair rail, a thin gold line at F + 9 (the bunting hangs from it)
            HallOctRail(mb, sTrim, ap - 0.03f, F + 0.08f, 0.08f, hh + 0.02f, 4);
            HallOctRail(mb, sGold, ap - 0.04f, wa, 0.05f, hh + 0.02f);
            HallOctRail(mb, sGold, ap - 0.03f, F + 9.0f, 0.03f, 0f, 4);
            // pilasters in the eight corners
            float rc = ap / Mathf.Cos(Mathf.PI / 8f);
            float pilTop = top - 0.36f;
            for (int c = 0; c < 8; c++)
            {
                float a = HallA0 + c * Mathf.PI / 4f;
                Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                mb.Push(d * (rc - 0.05f), Quaternion.LookRotation(d), Vector3.one);
                mb.Box(sTrim, new Vector3(0f, (F + pilTop) * 0.5f, 0f), new Vector3(0.4f, pilTop - F, 0.3f));
                mb.Box(sTrim, new Vector3(0f, F + 0.18f, -0.03f), new Vector3(0.52f, 0.36f, 0.36f));
                mb.Box(sGold, new Vector3(0f, wa, -0.02f), new Vector3(0.46f, 0.1f, 0.36f));
                mb.Box(sGold, new Vector3(0f, pilTop - 0.12f, -0.04f), new Vector3(0.56f, 0.2f, 0.4f));
                mb.Pop();
            }
            // cornice: cream frieze band and a gold roll
            for (int k = 0; k < 8; k++) HallOctFacet(mb, sTrim, k, ap - 0.04f, top - 0.3f, top + 0.02f, 0f, 0f, 0f, true, HallA0);
            HallOctRail(mb, sGold, ap - 0.14f, top - 0.32f, 0.12f, 0f, 6);
            HallOctRail(mb, sGold, ap - 0.08f, top - 0.02f, 0.06f, 0f, 5);

            // ---- floor (stays inside the outer wall face: apothem 5.50 < 5.543 keep units)
            var fl = new List<Vector3>();
            for (int c = 0; c < 8; c++) fl.Add(HallOctCorner(c, 5.5f * CastleScale, HallA0) + Vector3.up * F);
            mb.Fan(P.S("M_Party_Floor"), new Vector3(0f, F, 0f), fl, Vector3.up);

            // ---- dome: lavender dusk below, night velvet above, gold ribs, stars, skylight
            var dp = new[] { V2(5.64f, 12f), V2(5.30f, 13.4f), V2(4.40f, 14.7f), V2(3.00f, 15.7f), V2(1.20f, 16.4f) };
            for (int i = 0; i < dp.Length; i++) dp[i] *= CastleScale;
            mb.LatheHard(P.S("M_Party_Dome"), new[] { dp[2], dp[1], dp[0] }, 8, false, false, null, HallA0);   // reversed: faces inward
            mb.LatheHard(P.S("M_In_NightVelvet"), new[] { dp[4], dp[3], dp[2] }, 8, false, false, null, HallA0);
            for (int c = 0; c < 8; c++)
            {
                float a = HallA0 + c * Mathf.PI / 4f;
                Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var rib = new List<Vector3> { d * (rc - 0.2f) + Vector3.up * (top - 0.3f) };
                foreach (var q in dp) rib.Add(d * (q.x - 0.08f) + Vector3.up * (q.y - 0.02f));
                mb.Tube(sGold, rib, 0.075f, 5);
            }
            {
                var sky = new List<Vector3>();
                for (int c = 0; c < 8; c++) sky.Add(HallOctCorner(c, dp[4].x * Mathf.Cos(Mathf.PI / 8f), HallA0) + Vector3.up * (dp[4].y - 0.01f));
                mb.Fan(P.S("M_Party_Skylight"), new Vector3(0f, dp[4].y - 0.01f, 0f), sky, Vector3.down);
                var ring = new List<Vector3>(sky); ring.Add(sky[0]);
                for (int i = 0; i < ring.Count; i++) ring[i] = ring[i] * 0.97f + Vector3.up * (dp[4].y - 0.04f) * 0.03f;
                mb.Tube(sGold, ring, 0.07f, 5);
                // a gold star burst in the skylight: where the wishes go
                mb.Star(P.S("M_Party_Star"), new Vector3(0f, dp[4].y - 0.06f, 0f), Vector3.right, Vector3.forward, Vector3.down, 8, 0.55f, 0.16f, 0.03f);
            }
            {
                var rnd = new System.Random(1203);
                int sStar = P.S("M_Party_Star");
                for (int i = 0; i < 28; i++)
                {
                    int k = rnd.Next(8);
                    float t = (float)rnd.NextDouble();
                    Vector2 qa = t < 0.6f ? dp[2] : dp[3], qb = t < 0.6f ? dp[3] : dp[4];
                    float tt = t < 0.6f ? t / 0.6f : (t - 0.6f) / 0.4f;
                    tt = Mathf.Lerp(0.12f, 0.88f, tt);
                    Vector2 q = Vector2.Lerp(qa, qb, tt);
                    Vector3 n = HallOctN(k, HallA0), right = new Vector3(-n.z, 0f, n.x);
                    float apq = q.x * Mathf.Cos(Mathf.PI / 8f), hw = q.x * Mathf.Sin(Mathf.PI / 8f);
                    float u = ((float)rnd.NextDouble() * 2f - 1f) * hw * 0.75f;
                    Vector2 dd = (qb - qa).normalized;
                    Vector3 nIn = (-n * dd.y + Vector3.up * dd.x).normalized;   // inward-down normal of this facet
                    Vector3 pos = n * apq + right * u + Vector3.up * q.y + nIn * 0.05f;
                    float R = 0.12f + 0.08f * (float)rnd.NextDouble();
                    mb.Star(sStar, pos, right, Vector3.Cross(nIn, right).normalized, nIn, 5, R, R * 0.42f, 0.025f);
                }
            }

            // ---- the four-petal halo window on the back wall (k = 1): background of the last picture of the game
            {
                Vector3 c = new Vector3(0f, 11.5f, 6.70f);
                Vector3 r = Vector3.right, u = Vector3.up, n = Vector3.back;   // faces the room
                const float R = 2.4f;
                var disc = new List<Vector3>();
                for (int i = 0; i < 40; i++) { float a = i * Mathf.PI * 2f / 40f; disc.Add(c + (r * Mathf.Cos(a) + u * Mathf.Sin(a)) * R + Vector3.forward * 0.02f); }
                mb.Fan(P.S("M_Party_HaloGlass"), c + Vector3.forward * 0.02f, disc, n);
                var cen = new List<Vector3>();
                for (int i = 0; i < 28; i++) { float a = i * Mathf.PI * 2f / 28f; cen.Add(c + (r * Mathf.Cos(a) + u * Mathf.Sin(a)) * 0.7f - Vector3.forward * 0.02f); }
                mb.Fan(P.S("M_Party_Halo_Center"), c - Vector3.forward * 0.02f, cen, n);
                // petals: down = coal, left = candle, right = giant, up = ghost
                var petals = new[] { ("M_Party_Ribbon_Coal", -u), ("M_Party_Ribbon_Candle", -r), ("M_Party_Ribbon_Giant", r), ("M_Party_Ribbon_Ghost", u) };
                foreach (var pe in petals)
                {
                    Vector3 dir = pe.Item2, side = Vector3.Cross(n, dir).normalized;
                    Vector3 pc = c + dir * 1.32f - Vector3.forward * 0.01f;
                    var o = new List<Vector3>();
                    for (int i = 0; i < 24; i++)
                    {
                        float a = i * Mathf.PI * 2f / 24f;
                        float w = 0.34f * (1f - 0.25f * Mathf.Cos(a));   // a little wider toward the rim (petal)
                        o.Add(pc + dir * (Mathf.Cos(a) * 0.55f) + side * (Mathf.Sin(a) * w));
                    }
                    mb.Fan(P.S(pe.Item1), pc, o, n);
                    var outline = new List<Vector3>(o); outline.Add(o[0]);
                    for (int i = 0; i < outline.Count; i++) outline[i] -= Vector3.forward * 0.02f;
                    mb.Tube(sGold, outline, 0.025f, 4);
                }
                var frame = new List<Vector3>();
                for (int i = 0; i <= 48; i++) { float a = i * Mathf.PI * 2f / 48f; frame.Add(c + (r * Mathf.Cos(a) + u * Mathf.Sin(a)) * R - Vector3.forward * 0.03f); }
                mb.Tube(sGold, frame, 0.08f, 6);
                var inner = new List<Vector3>();
                for (int i = 0; i <= 28; i++) { float a = i * Mathf.PI * 2f / 28f; inner.Add(c + (r * Mathf.Cos(a) + u * Mathf.Sin(a)) * 0.72f - Vector3.forward * 0.03f); }
                mb.Tube(sGold, inner, 0.04f, 5);
                for (int i = 0; i < 4; i++)
                {
                    float a = Mathf.PI * 0.25f + i * Mathf.PI * 0.5f;
                    Vector3 dd = r * Mathf.Cos(a) + u * Mathf.Sin(a);
                    mb.Tube(sGold, new List<Vector3> { c + dd * 0.72f - Vector3.forward * 0.03f, c + dd * R - Vector3.forward * 0.03f }, 0.05f, 5);
                }
                // little gold pearls round the frame
                for (int i = 0; i < 24; i++) { float a = (i + 0.5f) * Mathf.PI * 2f / 24f; mb.Sphere(sGold, c + (r * Mathf.Cos(a) + u * Mathf.Sin(a)) * (R + 0.16f) - Vector3.forward * 0.03f, Vector3.one * 0.06f, 0); }
            }

            // ---- threshold and steps out to the courtyard (cream stone; the threshold top is 2 cm above the hall floor)
            {
                int sStone = P.S("M_StoneCream");
                Vector3 o = -PartyOrigin;   // world -> hall frame
                void Slab(float x, float z0, float z1, float y0, float y1) { mb.Box(sStone, new Vector3(0f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f), new Vector3(x * 2f, y1 - y0, z1 - z0)); }
                Slab(2.6f, 174.40f + o.z, 175.85f + o.z, 29.40f + o.y, 29.89f + o.y);
                Slab(2.6f, 173.95f + o.z, 174.45f + o.z, 28.68f + o.y, 29.48f + o.y);
                Slab(2.6f, 173.50f + o.z, 174.00f + o.z, 28.68f + o.y, 29.09f + o.y);
                mb.Tube(sGold, new List<Vector3> { new Vector3(-2.6f, 29.89f + o.y, 174.40f + o.z), new Vector3(2.6f, 29.89f + o.y, 174.40f + o.z) }, 0.04f, 5);
            }

            // ---- rose carpet from the doorway to the elephant's seat (echoes the villa's runner)
            {
                float z0 = 175.85f - PartyOrigin.z, z1 = 177.3f - PartyOrigin.z, y = F + 0.01f;
                mb.QuadFacing(P.S("M_In_Carpet"), new Vector3(-0.9f, y, z0), new Vector3(0.9f, y, z0), new Vector3(0.9f, y, z1), new Vector3(-0.9f, y, z1), Vector3.up);
                foreach (float x in new[] { -0.9f, 0.9f })
                    mb.Tube(sGold, new List<Vector3> { new Vector3(x, y + 0.01f, z0), new Vector3(x, y + 0.01f, z1) }, 0.025f, 4);
            }
            PartySave("Castle_PartyHall", P, false);
        }

        // ================================================================== birthday cake
        static void CakeTier(PartyMB P, string body, string icing, float y0, float y1, float r, int pleats, float pleatAmp,
            int drips, float dMin, float dMax, int seed, int pearls, float pearlD, float dripR)
        {
            var mb = P.mb;
            var rnd = new System.Random(seed);
            int sBody = P.S(body), sIce = P.S(icing);
            MeshBuilder.Disp pl = (ring, th, p) => { float k = 1f + (pleats > 0 ? pleatAmp / r * Mathf.Cos(pleats * th) : 0f); return new Vector3(p.x * k, p.y, p.z * k); };
            var prof = new List<Vector2>();
            for (int i = 0; i <= 3; i++) prof.Add(V2(r, Mathf.Lerp(y0, y1 - 0.06f, i / 3f)));
            int segB = pleats > 0 ? pleats * 4 : Mathf.Max(32, Mathf.RoundToInt(r * 28f));
            mb.Lathe(sBody, prof, segB, false, false, pl);

            // icing drape over the top edge; its hem runs down into every drip
            var dth = new float[drips]; var dl = new float[drips];
            for (int i = 0; i < drips; i++)
            {
                dth[i] = (i + 0.5f + 0.35f * ((float)rnd.NextDouble() - 0.5f)) * 360f / drips;
                dl[i] = Mathf.Lerp(dMin, dMax, (float)rnd.NextDouble());
            }
            float rd = r + Mathf.Max(pleatAmp, 0f) + 0.015f;
            float wDeg = 0.12f / r * Mathf.Rad2Deg;
            float Dip(float thRad)
            {
                float sc = 0f;
                for (int i = 0; i < drips; i++)
                {
                    float d = Mathf.DeltaAngle(thRad * Mathf.Rad2Deg, dth[i]) / wDeg;
                    sc = Mathf.Max(sc, Mathf.Exp(-d * d) * 0.3f * (dl[i] - 0.1f));   // the hem runs down into the drip
                }
                return sc + 0.012f * Mathf.Sin(13f * thRad);
            }
            MeshBuilder.Disp dr = (ring, th, p) =>
            {
                float sc = ring <= 1 ? Dip(th) * (ring == 1 ? 0.45f : 1f) : 0f;
                return new Vector3(p.x, p.y - sc, p.z);
            };
            // walks up the skirt and in over the top, so the outside faces out (ring 0 = the hem)
            var drape = new[] { V2(rd, y1 - 0.13f), V2(rd, y1 - 0.05f), V2(rd - 0.008f, y1 + 0.006f), V2(r - 0.05f, y1 + 0.036f), V2(r * 0.55f, y1 + 0.042f), V2(0.001f, y1 + 0.035f) };
            mb.Lathe(sIce, drape, Mathf.RoundToInt(Mathf.PI * 2f * r / 0.105f), false, false, dr);
            for (int i = 0; i < drips; i++)
            {
                float th = dth[i] * Mathf.Deg2Rad;
                float hem = y1 - 0.13f - 0.3f * (dl[i] - 0.1f) * 0.85f;
                Vector3 at = new Vector3(Mathf.Cos(th) * (rd - 0.012f), hem, Mathf.Sin(th) * (rd - 0.012f));
                PartyDrip(mb, sIce, at, hem - (y1 - dl[i]), dripR * 0.78f, dripR, 5);
            }
            // pearl string along the foot of the tier
            int sPearl = P.S("M_In_Pearl");
            float pr = pearlD * 0.5f;
            for (int i = 0; i < pearls; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / pearls;
                mb.Sphere(sPearl, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (r + Mathf.Max(pleatAmp, 0f) * 0.5f + pr * 0.55f) + Vector3.up * (y0 + pr + 0.03f), Vector3.one * pr, 0);
            }
        }

        static void CakeRose(PartyMB P, string mat, Vector3 pos, float d, float yaw)
        {
            var mb = P.mb;
            int s = P.S(mat);
            mb.Push(pos, Quaternion.Euler(0f, yaw, 0f), Vector3.one);
            mb.Sphere(s, new Vector3(0f, d * 0.22f, 0f), new Vector3(d * 0.5f, d * 0.3f, d * 0.5f), 1);
            mb.Sphere(s, new Vector3(d * 0.04f, d * 0.42f, 0f), new Vector3(d * 0.3f, d * 0.22f, d * 0.27f), 0);
            mb.Pop();
        }

        static void BuildBirthdayCake()
        {
            var P = new PartyMB();
            var mb = P.mb;
            mb.Push(CakeC, Quaternion.identity, Vector3.one);   // cake frame: y = height above the hall floor
            int sGold = P.S("M_In_Gold"), sPearl = P.S("M_In_Pearl");

            // ---- lilac dais with a gold rim, pearl cake board with a gold scalloped edge
            mb.Lathe(P.S("M_Party_Dais"), new[] { V2(3.8f, 0f), V2(3.8f, 0.24f), V2(3.77f, 0.29f), V2(3.7f, 0.3f), V2(0.001f, 0.3f) }, 64);
            mb.Tube(sGold, HallCircle(Vector3.zero, 3.79f, 0.29f, 64), 0.05f, 5);
            mb.Lathe(sPearl, new[] { V2(2.9f, 0.3f), V2(2.95f, 0.38f), V2(2.93f, 0.58f), V2(2.86f, 0.64f), V2(2.75f, 0.65f), V2(0.001f, 0.65f) }, 64);
            {
                var sc = new List<Vector3>();
                for (int i = 0; i <= 128; i++)
                {
                    float a = i * Mathf.PI * 2f / 128f;
                    float y = 0.6f - 0.1f * Mathf.Abs(Mathf.Sin(8f * a));
                    sc.Add(new Vector3(Mathf.Cos(a) * 2.97f, y, Mathf.Sin(a) * 2.97f));   // 10 points per scallop
                }
                mb.Tube(sGold, sc, 0.035f, 4);
                // a pearl hanging under every scallop point
                for (int k = 0; k < 16; k++)
                {
                    float a = (k + 0.5f) * Mathf.PI * 2f / 16f;
                    mb.Sphere(sPearl, new Vector3(Mathf.Cos(a) * 2.99f, 0.44f, Mathf.Sin(a) * 2.99f), Vector3.one * 0.05f, 0);
                }
            }

            // ---- three tiers
            CakeTier(P, "M_Party_FrostPink", "M_Party_FrostCream", 0.65f, 2.25f, 2.5f, 24, 0.04f, 28, 0.2f, 0.55f, 31, 44, 0.12f, 0.06f);
            CakeTier(P, "M_Party_FrostLilac", "M_Party_FrostCream", 2.25f, 3.65f, 1.85f, 0, 0f, 22, 0.18f, 0.45f, 32, 32, 0.10f, 0.052f);
            CakeTier(P, "M_Party_FrostCream", "M_Party_FrostPink", 3.65f, 4.85f, 1.25f, 0, 0f, 16, 0.15f, 0.35f, 33, 24, 0.09f, 0.045f);

            // tier 2: cream garlands with a pink rose at every hook
            {
                int sCream = P.S("M_Party_FrostCream");
                const int n = 10; float r = 1.85f + 0.05f, yh = 3.4f;
                for (int k = 0; k < n; k++)
                {
                    float a0 = (k + 0.5f) * Mathf.PI * 2f / n, a1 = (k + 1.5f) * Mathf.PI * 2f / n;
                    var sw = new List<Vector3>();
                    for (int j = 0; j <= 8; j++)
                    {
                        float t = j / 8f, a = Mathf.Lerp(a0, a1, t);
                        float sag = 0.25f * 4f * t * (1f - t);
                        sw.Add(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (r + 0.03f + 0.04f * 4f * t * (1f - t)) + Vector3.up * (yh - sag));
                    }
                    mb.Tube(sCream, sw, 0.06f, 6);
                    Vector3 hook = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * (r + 0.07f) + Vector3.up * (yh - 0.08f);
                    mb.Push(hook, Quaternion.LookRotation(new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0))) * Quaternion.Euler(-80f, 0f, 0f), Vector3.one);
                    CakeRose(P, "M_Party_FrostPink", Vector3.zero, 0.2f, k * 37f);
                    mb.Pop();
                }
            }
            // tier 3: ice-blue sugar snowflakes
            {
                int sIce = P.S("M_Party_Macaron_Ice");
                for (int k = 0; k < 6; k++)
                {
                    float phi = -20f + k * 60f;
                    Vector3 d = CakeDir(phi), right = Vector3.Cross(Vector3.up, d).normalized;
                    Vector3 c = d * (1.25f + 0.035f) + Vector3.up * 4.22f;
                    // six arms with little V branches, piped flat onto the icing
                    for (int arm = 0; arm < 6; arm++)
                    {
                        float a = arm * Mathf.PI / 3f + Mathf.PI * 0.5f;
                        Vector3 ad = right * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a), side = right * Mathf.Cos(a + Mathf.PI * 0.5f) + Vector3.up * Mathf.Sin(a + Mathf.PI * 0.5f);
                        mb.Tube(sIce, new List<Vector3> { c, c + ad * 0.25f }, 0.016f, 4);
                        foreach (float br in new[] { 0.11f, 0.18f })
                            foreach (float sg in new[] { -1f, 1f })
                                mb.Tube(sIce, new List<Vector3> { c + ad * br, c + ad * (br + 0.06f) + side * (sg * 0.055f) }, 0.011f, 3);
                        mb.Sphere(sIce, c + ad * 0.26f, Vector3.one * 0.022f, 0);
                    }
                    mb.Sphere(sIce, c, new Vector3(0.04f, 0.04f, 0.04f), 0);
                }
            }
            // crown: pink buttercream roses alternating with strawberries (gold leaves)
            {
                int sBerry = P.S("M_Party_Berry");
                for (int k = 0; k < 16; k++)
                {
                    if (LevelsOn && k >= 13) continue;   // story levels: the candle friend stands in this gap (front-left, -67..0 deg)
                    float phi = k * 22.5f + 11.25f;
                    Vector3 d = CakeDir(phi);
                    Vector3 p = d * 1.0f + Vector3.up * 4.86f;
                    if (k % 2 == 0) CakeRose(P, "M_Party_FrostPink", p, 0.32f, k * 41f);
                    else
                    {
                        mb.Push(p + Vector3.up * 0.25f, Quaternion.AngleAxis(12f, Vector3.Cross(Vector3.up, d)), Vector3.one * 1.3f);
                        mb.Lathe(sBerry, new[] { V2(0.001f, -0.2f), V2(0.05f, -0.16f), V2(0.085f, -0.1f), V2(0.09f, -0.05f), V2(0.065f, -0.01f), V2(0.001f, 0f) }, 7);
                        for (int l = 0; l < 4; l++)
                        {
                            float a = l * Mathf.PI * 0.5f + 0.4f;
                            mb.Sphere(sGold, new Vector3(Mathf.Cos(a) * 0.05f, 0.005f, Mathf.Sin(a) * 0.05f), new Vector3(0.05f, 0.012f, 0.05f), 0);
                        }
                        mb.Pop();
                    }
                }
            }

            int sWax = P.S("M_Party_Wax");
            MeshBuilder.Disp lump = (ring, th, p) => { float k = 1f + 0.015f * Mathf.Sin(3f * th + p.y * 4f); return new Vector3(p.x * k, p.y, p.z * k); };
            if (CastleSideEntry)
            {
                // ---- L4: four real candles (one per fire, each wound with its fire's ribbon); the ending lights them one by
                //      one in ride order coal -> giant -> ghost -> candle (CakeCandles, flames = PartyFourFlames)
                for (int j = 0; j < 4; j++)
                {
                    Vector3 c = CakeDir(PartyCandleAng[j]) * PartyCandleR;
                    mb.Push(c, Quaternion.identity, Vector3.one);
                    mb.Lathe(sGold, new[] { V2(0.17f, 4.84f), V2(0.17f, 4.95f), V2(0.195f, 5.0f), V2(0.13f, 5.005f) }, 32);   // WFT: 16 -> 32, Cut6 films it from 1 m
                    mb.Lathe(sWax, new[] { V2(0.13f, 5.0f), V2(0.13f, 5.5f), V2(0.13f, PartyCandleTop - 0.05f), V2(0.122f, PartyCandleTop - 0.01f), V2(0.1f, PartyCandleTop), V2(0.001f, PartyCandleTop - 0.02f) }, 32, false, false, lump);   // WFT: 16 -> 32 (read as a hexagon prism up close)
                    for (int k = 0; k < 3; k++)
                    {
                        float a = (k * 120f + 25f + j * 37f) * Mathf.Deg2Rad;
                        PartyDrip(mb, sWax, new Vector3(Mathf.Cos(a) * 0.126f, PartyCandleTop - 0.02f, Mathf.Sin(a) * 0.126f), 0.08f + 0.02f * ((k + j) % 3), 0.018f, 0.026f, 6);
                    }
                    mb.Push(new Vector3(0f, PartyCandleTop - 0.02f, 0f), Quaternion.identity, Vector3.one);
                    mb.Lathe(sGold, new[] { V2(0.018f, 0f), V2(0.015f, 0.1f), V2(0.001f, 0.115f) }, 6);
                    mb.Pop();
                    mb.Pop();
                }
            }
            else
            {
            // ---- gold cup with a little crown, the big candle, wax tears, wick
            mb.Lathe(sGold, new[] { V2(0.31f, 4.84f), V2(0.31f, 4.95f), V2(0.345f, 5.0f), V2(0.24f, 5.005f) }, 24);
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4f;
                mb.Push(new Vector3(Mathf.Cos(a) * 0.33f, 4.98f, Mathf.Sin(a) * 0.33f), Quaternion.identity, Vector3.one);
                mb.Lathe(sGold, new[] { V2(0.035f, 0f), V2(0.001f, 0.1f) }, 5);
                mb.Pop();
                mb.Sphere(sGold, new Vector3(Mathf.Cos(a) * 0.33f, 5.09f, Mathf.Sin(a) * 0.33f), Vector3.one * 0.02f, 0);
            }
            mb.Lathe(sWax, new[] { V2(0.25f, 5.0f), V2(0.25f, 5.7f), V2(0.25f, 6.38f), V2(0.238f, 6.44f), V2(0.2f, 6.45f), V2(0.001f, 6.43f) }, 24, false, false, lump);
            for (int k = 0; k < 6; k++)
            {
                float a = (k * 60f + 17f) * Mathf.Deg2Rad;
                PartyDrip(mb, sWax, new Vector3(Mathf.Cos(a) * 0.245f, 6.43f, Mathf.Sin(a) * 0.245f), 0.12f + 0.025f * ((k * 7) % 5), 0.028f, 0.038f, 6);
            }
            mb.Push(new Vector3(0f, 6.43f, 0f), Quaternion.identity, Vector3.one);
            mb.Lathe(sGold, new[] { V2(0.03f, 0f), V2(0.025f, 0.14f), V2(0.001f, 0.16f) }, 6);
            mb.Pop();
            }

            // ---- the four fires as glowing ribbons: from the four friends' cushions up the cake into the candle
            string[] ribbon = { "M_Party_Ribbon_Coal", "M_Party_Ribbon_Candle", "M_Party_Ribbon_Ghost", "M_Party_Ribbon_Giant" };
            float[] phi0 = { -70f, -35f, 35f, 70f };
            float[] candleStart = { -15f, 75f, 165f, 255f };
            var tiers = new[] { new Vector3(0.65f, 2.25f, 2.5f), new Vector3(2.25f, 3.65f, 1.85f), new Vector3(3.65f, 4.85f, 1.25f) };
            float[] hug = { 0.1f, 0.062f, 0.06f };   // ribbon centre off the icing (tier 1 has pleats): it lies on the cake, never floats
            for (int j = 0; j < 4; j++)
            {
                float phi = phi0[j];
                // from the dais (pointing at the friend's cushion) over the cake board onto the first tier
                // starts at the foot of the first tier in a little glowing bead (facing that friend's cushion)
                Vector3 bead = CakeDir(phi) * 2.74f + Vector3.up * 0.78f;
                mb.Sphere(P.S(ribbon[j]), bead, Vector3.one * 0.1f, 1);
                mb.Tube(sGold, HallCircleV(bead, 0.115f, 12, Vector3.Cross(Vector3.up, CakeDir(phi)), Vector3.up), 0.02f, 4);
                var pts = new List<Vector3> { bead + Vector3.up * 0.04f, CakeDir(phi + 2f) * 2.64f + Vector3.up * 0.82f };
                for (int t = 0; t < 3; t++)
                {
                    float y0 = tiers[t].x, y1 = tiers[t].y, rr = tiers[t].z + hug[t];
                    float yS = t == 0 ? y0 + 0.2f : y0 + 0.1f;
                    for (int i = 0; i <= 7; i++)
                    {
                        float s = i / 7f;
                        pts.Add(CakeDir(phi + 40f * s) * rr + Vector3.up * Mathf.Lerp(yS, y1 + 0.02f, s));
                    }
                    phi += 40f;
                    pts.Add(CakeDir(phi + 3f) * (rr - 0.05f) + Vector3.up * (y1 + 0.09f));
                    if (t < 2)
                    {
                        // across the tier top, still turning, to the foot of the next tier
                        float rn = tiers[t + 1].z + hug[t + 1];
                        for (int i = 1; i <= 3; i++) pts.Add(CakeDir(phi + 3f + 9f * i / 3f) * Mathf.Lerp(rr - 0.05f, rn + 0.02f, i / 3f) + Vector3.up * (y1 + 0.1f));
                        phi += 12f;
                    }
                }
                // across the top tier, curling into the candle cup
                float yTop = 4.85f + 0.1f;
                for (int i = 1; i <= 7; i++)
                {
                    float s = i / 7f, e = s * s * (3f - 2f * s);
                    float rEnd = CastleSideEntry ? PartyCandleR + 0.2f : 0.4f;   // L4: into that fire's own candle cup
                    pts.Add(CakeDir(Mathf.LerpAngle(phi + 3f, candleStart[j], e)) * Mathf.Lerp(1.25f + 0.07f, rEnd, s) + Vector3.up * Mathf.Lerp(yTop, 4.97f, s * s));
                }
                pts = PartyChaikin(PartyChaikin(pts));   // two passes: the bends over the tier edges stay round
                mb.Tube(P.S(ribbon[j]), pts, 0.042f, 6);
                // the same colour winds round the candle: 1.25 turns to the top
                var sp = new List<Vector3>();
                for (int i = 0; i <= 30; i++)
                {
                    float s = i / 30f;
                    if (CastleSideEntry)
                    {
                        int cj = PartyCandleOfRibbon(j);
                        sp.Add(CakeDir(PartyCandleAng[cj]) * PartyCandleR + CakeDir(candleStart[j] + 450f * s) * 0.142f + Vector3.up * Mathf.Lerp(5.02f, PartyCandleTop - 0.08f, s));
                    }
                    else sp.Add(CakeDir(candleStart[j] + 450f * s) * 0.262f + Vector3.up * Mathf.Lerp(5.02f, 6.38f, s));
                }
                mb.Tube(P.S(ribbon[j]), sp, CastleSideEntry ? 0.022f : 0.03f, 5);
            }

            // ---- the four-colour flame: one teardrop split into four overlapping layers with tongue-shaped seams
            {
                string[] layer = { "M_Party_Flame_Coal", "M_Party_Flame_Candle", "M_Party_Flame_Giant", "M_Party_Flame_Ghost" };
                float[] cut = { 0f, 0.24f, 0.50f, 0.75f, 1f };
                const float yF = 6.55f, H = FlameH, FS = FlameH / 1.6f;   // the hero: 15 % larger than the 1.6 m sketch
                float Rad(float t)
                {
                    if (t <= 0f) return 0.12f * FS;
                    if (t < 0.3f) return (0.12f + 0.2f * Mathf.Sin(t / 0.3f * Mathf.PI * 0.5f)) * FS;
                    float u = (t - 0.3f) / 0.7f;
                    return 0.32f * FS * Mathf.Pow(1f - u, 1.15f) * (1f + 0.55f * u * (1f - u));   // long, slightly concave tip
                }
                for (int b = 0; b < (partyFlameOk || CastleSideEntry ? 0 : 4); b++)   // fallback only: the real flame is PartyCandleFlame
                {
                    float tA = cut[b], tB = cut[b + 1];
                    int rings = b == 3 ? 7 : 5;
                    var prof = new List<Vector2>();
                    if (b == 0) { prof.Add(V2(0.001f, -0.08f)); prof.Add(V2(0.085f, -0.055f)); }
                    for (int i = 0; i <= rings; i++) prof.Add(V2(1f, Mathf.Lerp(tA, tB, i / (float)rings)));   // x = 1 placeholder, y = t
                    int first = b == 0 ? 2 : 0;
                    int lastRing = prof.Count - 1;
                    float scale = Mathf.Pow(1.03f, b);
                    float phase = b * 1.3f, phaseTop = (b + 1) * 1.3f;
                    int bb = b;
                    MeshBuilder.Disp fd = (ring, th, p) =>
                    {
                        if (ring < first) return new Vector3(p.x, p.y + yF, p.z);   // rounded bottom of the root layer
                        float t = p.y;
                        float y = t * H;
                        if (ring == first && bb > 0) y += -0.05f + 0.06f * Mathf.Sin(4f * th + phase);            // tongue seam, overlapping the layer below
                        if (ring == lastRing && bb < 3) y += 0.06f * Mathf.Sin(4f * th + phaseTop) + 0.012f;      // reaches under the next layer
                        float rr = Rad(Mathf.Clamp01(y / H)) * scale;
                        if (bb == 3 && ring == lastRing) rr = 0f;
                        return new Vector3(Mathf.Cos(th) * rr, yF + y, Mathf.Sin(th) * rr);
                    };
                    mb.Lathe(P.S(layer[b]), prof, 24, false, false, fd);
                }
                // the wish spark above the tip (L4: no hero flame there, the four candles have their own)
                if (!CastleSideEntry) mb.Sphere(P.S("M_Party_Wisp"), new Vector3(0f, yF + H + 0.4f, 0f), Vector3.one * 0.08f, 1);
                // four little sparks, one per fire, spiralling back into the flame (left/right alternating on the way up)
                var sparks = new[] { (-55f, 0.15f, 0.62f), (50f, 0.38f, 0.58f), (-40f, 0.66f, 0.5f), (35f, 0.92f, 0.42f) };
                for (int i = 0; i < (CastleSideEntry ? 0 : 4); i++)
                {
                    Vector3 sp = CakeDir(sparks[i].Item1) * sparks[i].Item3 + Vector3.up * (yF + H * sparks[i].Item2);
                    mb.Sphere(P.S(layer[i]), sp, Vector3.one * (0.065f - i * 0.006f), 1);
                    // a short fading tail curving in toward the flame
                    Vector3 tail = CakeDir(sparks[i].Item1 + (sparks[i].Item1 < 0f ? -28f : 28f)) * (sparks[i].Item3 + 0.14f) + Vector3.up * (yF + H * sparks[i].Item2 - 0.12f);
                    mb.Sphere(P.S(layer[i]), Vector3.Lerp(sp, tail, 0.55f), Vector3.one * 0.035f, 0);
                    mb.Sphere(P.S(layer[i]), tail, Vector3.one * 0.02f, 0);
                }
            }
            mb.Pop();
            PartySave("Castle_BirthdayCake", P, true);
        }

        // ================================================================== story props
        static void PartyHat(PartyMB P, Vector3 basePos, Quaternion rot, float h, float r, string body, string stripe, string pom, string brim)
        {
            var mb = P.mb;
            mb.Push(basePos, rot, Vector3.one);
            mb.Lathe(P.S(body), new[] { V2(r, 0f), V2(r * 0.5f, h * 0.5f), V2(0.001f, h) }, 24);   // WFT: 16 -> 24
            int sS = P.S(stripe);
            for (int i = 0; i < 3; i++)
            {
                var ring = new List<Vector3>();
                float yc = h * (0.2f + i * 0.24f);
                for (int q = 0; q <= 12; q++)
                {
                    float a = q * Mathf.PI * 2f / 12f;
                    float y = yc + Mathf.Cos(a) * h * 0.07f;
                    float rr = r * (1f - y / h) + 0.012f;
                    ring.Add(new Vector3(Mathf.Cos(a) * rr, y, Mathf.Sin(a) * rr));
                }
                mb.Tube(sS, ring, r * 0.055f + 0.008f, 4);
            }
            mb.Sphere(P.S(pom), new Vector3(0f, h + r * 0.22f, 0f), Vector3.one * (r * 0.3f + 0.01f), 1);
            mb.Tube(P.S(brim), HallCircle(Vector3.zero, r + 0.01f, 0.02f, 28), r * 0.07f + 0.01f, 6);   // WFT: 18 -> 28
            mb.Pop();
        }

        static void PartyMacaron(PartyMB P, Vector3 pos, string shell, string fill)
        {
            var mb = P.mb;
            mb.Push(pos, Quaternion.identity, Vector3.one);
            MeshBuilder.Disp ruff = (ring, th, p) => { float k = 1f + (ring >= 1 && ring <= 2 ? 0.02f * Mathf.Sin(22f * th) : 0f); return new Vector3(p.x * k, p.y, p.z * k); };
            mb.Lathe(P.S(shell), new[] { V2(0.001f, 0f), V2(0.36f, 0.01f), V2(0.45f, 0.07f), V2(0.45f, 0.15f), V2(0.42f, 0.17f) }, 22, false, false, ruff);
            mb.Lathe(P.S(fill), new[] { V2(0.405f, 0.165f), V2(0.415f, 0.22f), V2(0.405f, 0.28f) }, 22);
            mb.Lathe(P.S(shell), new[] { V2(0.42f, 0.27f), V2(0.45f, 0.29f), V2(0.45f, 0.36f), V2(0.38f, 0.43f), V2(0.2f, 0.45f), V2(0.001f, 0.455f) }, 22, false, false, ruff);
            mb.Pop();
        }

        static void PartyGift(PartyMB P, Vector3 pos, Vector3 size, float yaw, string box, string ribbon)
        {
            var mb = P.mb;
            mb.Push(pos, Quaternion.Euler(0f, yaw, 0f), Vector3.one);
            int sB = P.S(box), sR = P.S(ribbon);
            mb.Box(sB, new Vector3(0f, size.y * 0.5f, 0f), size);
            mb.Box(sR, new Vector3(0f, size.y * 0.5f, 0f), new Vector3(size.x + 0.02f, size.y + 0.02f, 0.08f));
            mb.Box(sR, new Vector3(0f, size.y * 0.5f, 0f), new Vector3(0.08f, size.y + 0.02f, size.z + 0.02f));
            float b = Mathf.Min(size.x, size.z) * 0.22f;
            foreach (float s in new[] { -1f, 1f })
            {
                mb.Push(new Vector3(s * b * 0.8f, size.y + b * 0.35f, 0f), Quaternion.Euler(0f, 0f, s * 30f), Vector3.one);
                mb.Sphere(sR, Vector3.zero, new Vector3(b, b * 0.45f, b * 0.5f), 0);
                mb.Pop();
            }
            mb.Sphere(sR, new Vector3(0f, size.y + 0.03f, 0f), Vector3.one * b * 0.35f, 0);
            mb.Pop();
        }

        static void BuildPartyProps()
        {
            var P = new PartyMB();
            var mb = P.mb;
            float F = HF;
            int sGold = P.S("M_In_Gold"), sTrim = P.S("M_In_Trim"), sPearl = P.S("M_In_Pearl");

            // ============ cookfire (coal): the dinner fireplace on the north-west wall (k = 2)
            {
                Vector3 n = HallOctN(2, HallA0);
                mb.Push(n * HAp + Vector3.up * F, Quaternion.LookRotation(-n), Vector3.one);   // local: x along the wall, z into the room
                int sTile = P.S("M_Party_Tile"), sPlum = P.S("M_In_Plum");
                const float hw = 1.4f, d = 0.8f, h = 2.6f, ho = 0.65f, hb = 0.3f, sp = 0.65f;
                HallArchFace(mb, sTile, new Vector3(0f, 0f, d), Vector3.right, Vector3.forward, hw, 0f, 2.0f, ho, hb, sp);
                mb.QuadFacing(sTrim, new Vector3(-hw, 2.0f, d), new Vector3(hw, 2.0f, d), new Vector3(hw, h, d), new Vector3(-hw, h, d), Vector3.forward);
                foreach (float s in new[] { -1f, 1f })
                    mb.QuadFacing(sTrim, new Vector3(s * hw, 0f, 0f), new Vector3(s * hw, 0f, d), new Vector3(s * hw, h, d), new Vector3(s * hw, h, 0f), Vector3.right * s);
                mb.QuadFacing(sTrim, new Vector3(-hw, h, 0f), new Vector3(hw, h, 0f), new Vector3(hw, h, d), new Vector3(-hw, h, d), Vector3.up);
                // cream pilasters framing the tiles, gold arch round the opening
                foreach (float s in new[] { -1f, 1f }) mb.Box(sTrim, new Vector3(s * (hw - 0.12f), 1.0f, d + 0.04f), new Vector3(0.24f, 2.0f, 0.08f));
                {
                    var arch = new List<Vector3> { new Vector3(-ho - 0.06f, hb, d + 0.03f) };
                    for (int i = 0; i <= 12; i++) { float a = Mathf.PI - Mathf.PI * i / 12f; arch.Add(new Vector3(Mathf.Cos(a) * (ho + 0.06f), sp + Mathf.Sin(a) * (ho + 0.06f), d + 0.03f)); }
                    arch.Add(new Vector3(ho + 0.06f, hb, d + 0.03f));
                    mb.Tube(sGold, arch, 0.04f, 5);
                }
                // firebox
                mb.QuadFacing(sPlum, new Vector3(-ho, hb, 0.12f), new Vector3(ho, hb, 0.12f), new Vector3(ho, sp + ho, 0.12f), new Vector3(-ho, sp + ho, 0.12f), Vector3.forward);
                mb.QuadFacing(sPlum, new Vector3(-ho, hb, 0.12f), new Vector3(ho, hb, 0.12f), new Vector3(ho, hb, d), new Vector3(-ho, hb, d), Vector3.up);
                foreach (float s in new[] { -1f, 1f })
                    mb.QuadFacing(sPlum, new Vector3(s * ho, hb, 0.12f), new Vector3(s * ho, hb, d), new Vector3(s * ho, sp, d), new Vector3(s * ho, sp, 0.12f), Vector3.left * s);
                for (int i = 0; i < 10; i++)
                {
                    float a0 = Mathf.PI * i / 10f, a1 = Mathf.PI * (i + 1) / 10f;
                    Vector3 p0 = new Vector3(Mathf.Cos(a0) * ho, sp + Mathf.Sin(a0) * ho, 0f), p1 = new Vector3(Mathf.Cos(a1) * ho, sp + Mathf.Sin(a1) * ho, 0f);
                    mb.QuadFacing(sPlum, p0 + Vector3.forward * 0.12f, p1 + Vector3.forward * 0.12f, p1 + Vector3.forward * d, p0 + Vector3.forward * d, (new Vector3(0f, sp, 0f) - (p0 + p1) * 0.5f).normalized);
                }
                mb.Box(sTrim, new Vector3(0f, 0.04f, d + 0.25f), new Vector3(2.5f, 0.08f, 0.5f));    // hearth
                mb.Box(sGold, new Vector3(0f, 2.06f, d * 0.5f + 0.13f), new Vector3(3.1f, 0.12f, d + 0.26f));   // mantel shelf
                // embers and coal, a gold soup pot with a pink lid
                var rnd = new System.Random(4401);
                int sEmber = P.S("M_Party_Ember"), sCoal = P.S("M_Party_Coal");
                for (int i = 0; i < 14; i++)
                {
                    float x = ((float)rnd.NextDouble() * 2f - 1f) * 0.48f, z = 0.28f + (float)rnd.NextDouble() * 0.4f;
                    bool coal = i % 3 == 2;
                    float r = coal ? 0.09f + 0.035f * (float)rnd.NextDouble() : 0.06f + 0.04f * (float)rnd.NextDouble();
                    if (coal) mb.Sphere(sCoal, new Vector3(x, hb + r * 0.7f, z), new Vector3(r, r * 0.8f, r), 1, 0.3f, 2.2f, 4401 + i);
                    else mb.Sphere(sEmber, new Vector3(x, hb + r * 0.75f, z), Vector3.one * r, r > 0.08f ? 1 : 0);
                }
                // little cookfire flames licking up round the pot
                int sFl = P.S("M_Party_Flame_Coal"), sFl2 = P.S("M_Party_Flame_Candle");
                float[] fx = { -0.42f, -0.2f, 0.22f, 0.43f, 0f }, fh = { 0.32f, 0.42f, 0.4f, 0.3f, 0.5f };
                for (int i = 0; i < fx.Length; i++)
                {
                    mb.Push(new Vector3(fx[i], hb + 0.05f, i == 4 ? 0.22f : 0.36f), Quaternion.Euler(0f, 0f, -fx[i] * 25f), Vector3.one);
                    float fhi = fh[i];
                    mb.Lathe(i % 2 == 0 ? sFl : sFl2, new[] { V2(0.001f, 0f), V2(0.07f, fhi * 0.15f), V2(0.085f, fhi * 0.35f), V2(0.05f, fhi * 0.7f), V2(0.001f, fhi) }, 8);
                    mb.Pop();
                }
                mb.Push(new Vector3(0f, hb + 0.14f, 0.46f), Quaternion.identity, Vector3.one);
                mb.Lathe(sGold, new[] { V2(0.16f, 0f), V2(0.3f, 0.06f), V2(0.35f, 0.22f), V2(0.31f, 0.43f), V2(0.34f, 0.46f), V2(0.32f, 0.48f) }, 20);
                mb.Lathe(P.S("M_Party_FrostPink"), new[] { V2(0.33f, 0.47f), V2(0.22f, 0.55f), V2(0.06f, 0.59f), V2(0.001f, 0.59f) }, 20);
                mb.Sphere(sGold, new Vector3(0f, 0.62f, 0f), Vector3.one * 0.045f, 1);
                foreach (float s in new[] { -1f, 1f }) mb.Sphere(sGold, new Vector3(s * 0.36f, 0.36f, 0f), new Vector3(0.06f, 0.03f, 0.03f), 0);
                mb.Pop();
                // mantel: gold cloche, pink teapot, a stack of pearl plates
                float ym = 2.12f;
                mb.Push(new Vector3(-0.95f, ym, 0.5f), Quaternion.identity, Vector3.one);
                mb.Lathe(sGold, new[] { V2(0.25f, 0f), V2(0.24f, 0.03f), V2(0.22f, 0.13f), V2(0.14f, 0.24f), V2(0.001f, 0.27f) }, 18);
                mb.Sphere(sGold, new Vector3(0f, 0.3f, 0f), Vector3.one * 0.035f, 1);
                mb.Pop();
                int sPink = P.S("M_Party_FrostPink");
                mb.Push(new Vector3(0.15f, ym, 0.5f), Quaternion.Euler(0f, 25f, 0f), Vector3.one);
                mb.Sphere(sPink, new Vector3(0f, 0.15f, 0f), new Vector3(0.17f, 0.15f, 0.17f), 1);
                mb.Tube(sPink, new List<Vector3> { new Vector3(0.12f, 0.1f, 0f), new Vector3(0.22f, 0.18f, 0f), new Vector3(0.28f, 0.27f, 0f) }, 0.025f, 5);
                mb.Tube(sGold, new List<Vector3> { new Vector3(-0.13f, 0.24f, 0f), new Vector3(-0.24f, 0.2f, 0f), new Vector3(-0.24f, 0.1f, 0f), new Vector3(-0.15f, 0.07f, 0f) }, 0.018f, 4);
                mb.Sphere(sGold, new Vector3(0f, 0.31f, 0f), Vector3.one * 0.035f, 0);
                mb.Pop();
                for (int i = 0; i < 4; i++)
                {
                    mb.Push(new Vector3(0.95f, ym + i * 0.035f, 0.5f), Quaternion.identity, Vector3.one);
                    mb.Lathe(sPearl, new[] { V2(0.16f, 0f), V2(0.17f, 0.02f), V2(0.1f, 0.03f), V2(0.001f, 0.03f) }, 16, true);
                    mb.Pop();
                }
                // chimney breast up to the bunting line, gold edges and a gold medallion with the coral cookfire
                mb.Box(P.S("M_In_Wall"), new Vector3(0f, (h + 9.0f) * 0.5f, 0.15f), new Vector3(1.8f, 9.0f - h, 0.3f));
                foreach (float s in new[] { -1f, 1f }) mb.Tube(sGold, new List<Vector3> { new Vector3(s * 0.9f, h, 0.31f), new Vector3(s * 0.9f, 9.0f, 0.31f) }, 0.025f, 4);
                mb.Tube(sGold, HallCircleV(new Vector3(0f, 4.3f, 0.32f), 0.42f, 28), 0.045f, 5);
                PartyEmblemFlame(P, "M_Party_Ribbon_Coal", new Vector3(0f, 4.3f, 0.33f), Vector3.right, Vector3.up, Vector3.forward, 0.55f);
                mb.Pop();
            }
            // dinner cart beside the fireplace, facing the cake (pushed back towards the wall: the ending parade passes in front)
            {
                Vector3 pos = new Vector3(-5.49f, F, 2.07f), toCake = (CakeC - pos); toCake.y = 0f;
                mb.Push(pos, Quaternion.LookRotation(Vector3.Cross(toCake.normalized, Vector3.up)), Vector3.one);   // local x faces the cake
                int sCar = P.S("M_In_Caramel"), sBerry = P.S("M_Party_Berry");
                foreach (float y in new[] { 0.45f, 0.92f }) mb.Box(sPearl, new Vector3(0f, y - 0.025f, 0f), new Vector3(0.75f, 0.05f, 1.5f));
                foreach (float x in new[] { -0.34f, 0.34f })
                    foreach (float z in new[] { -0.7f, 0.7f })
                    {
                        mb.Tube(sGold, new List<Vector3> { new Vector3(x, 0.12f, z), new Vector3(x, 0.98f, z) }, 0.025f, 5);
                        mb.Sphere(sGold, new Vector3(x, 0.07f, z), new Vector3(0.03f, 0.07f, 0.07f), 1);
                    }
                mb.Tube(sGold, new List<Vector3> { new Vector3(-0.34f, 0.98f, 0.7f), new Vector3(-0.3f, 1.1f, 0.85f), new Vector3(0.3f, 1.1f, 0.85f), new Vector3(0.34f, 0.98f, 0.7f) }, 0.025f, 5);
                // elephant-size apple pie with a lattice
                mb.Push(new Vector3(0f, 0.92f, -0.36f), Quaternion.identity, Vector3.one);
                mb.Lathe(sCar, new[] { V2(0.3f, 0f), V2(0.36f, 0.1f), V2(0.37f, 0.13f), V2(0.001f, 0.13f) }, 22);
                for (int i = -2; i <= 2; i++)
                {
                    float o = i * 0.12f, w = Mathf.Sqrt(Mathf.Max(0.01f, 0.33f * 0.33f - o * o));
                    mb.Tube(sCar, new List<Vector3> { new Vector3(o, 0.145f, -w), new Vector3(o, 0.145f, w) }, 0.022f, 4);
                    mb.Tube(sCar, new List<Vector3> { new Vector3(-w, 0.15f, o), new Vector3(w, 0.15f, o) }, 0.022f, 4);
                }
                mb.Pop();
                // gold bowl of peanuts and apples
                mb.Push(new Vector3(0f, 0.92f, 0.38f), Quaternion.identity, Vector3.one);
                mb.Lathe(sGold, new[] { V2(0.12f, 0f), V2(0.28f, 0.06f), V2(0.35f, 0.2f), V2(0.33f, 0.21f) }, 22);
                var rnd = new System.Random(4402);
                for (int i = 0; i < 20; i++)
                {
                    float a = (float)rnd.NextDouble() * Mathf.PI * 2f, rr = 0.25f * Mathf.Sqrt((float)rnd.NextDouble());
                    mb.Push(new Vector3(Mathf.Cos(a) * rr, 0.17f + 0.06f * (1f - rr / 0.25f), Mathf.Sin(a) * rr), Quaternion.Euler(0f, (float)rnd.NextDouble() * 180f, 20f), Vector3.one);
                    mb.Sphere(sCar, Vector3.zero, new Vector3(0.05f, 0.03f, 0.03f), 0);
                    mb.Pop();
                }
                for (int i = 0; i < 6; i++)
                {
                    float a = i * Mathf.PI / 3f + 0.3f;
                    Vector3 ap = new Vector3(Mathf.Cos(a) * (i == 5 ? 0f : 0.15f), i == 5 ? 0.3f : 0.24f, Mathf.Sin(a) * (i == 5 ? 0f : 0.15f));
                    mb.Sphere(sBerry, ap, new Vector3(0.075f, 0.07f, 0.075f), 0);
                    mb.Tube(sCar, new List<Vector3> { ap + Vector3.up * 0.06f, ap + new Vector3(0.01f, 0.1f, 0f) }, 0.008f, 3);
                }
                mb.Pop();
                // gold cloche on the lower shelf
                mb.Push(new Vector3(0f, 0.45f, 0f), Quaternion.identity, Vector3.one);
                mb.Lathe(sGold, new[] { V2(0.3f, 0f), V2(0.29f, 0.04f), V2(0.26f, 0.17f), V2(0.15f, 0.3f), V2(0.001f, 0.33f) }, 20);
                mb.Sphere(sGold, new Vector3(0f, 0.36f, 0f), Vector3.one * 0.04f, 1);
                mb.Pop();
                mb.Pop();
            }

            // ============ will-o'-the-wisp (ghost): wish orbs spiralling up from the candle to the skylight
            // (with the CandleFlame shader they are soft glowing orbs of their own mesh, see PartyWishOrbs)
            if (!partyFlameOk)
            {
                var rnd = new System.Random(1129);
                for (int i = 0; i < 14; i++)
                {
                    float t = i / 13f;
                    float a = (t * 1.5f * 360f + 10f) + ((float)rnd.NextDouble() - 0.5f) * 14f;
                    float rr = Mathf.Lerp(0.5f, 2.2f, t) + ((float)rnd.NextDouble() - 0.5f) * 0.2f;
                    float y = Mathf.Lerp(38.9f, 47.5f, t) - PartyOrigin.y + ((float)rnd.NextDouble() - 0.5f) * 0.25f;
                    float s = Mathf.Lerp(0.18f, 0.08f, t);
                    Vector3 p = new Vector3(CakeC.x, y, CakeC.z) + CakeDir(a) * rr;
                    mb.Sphere(P.S(i % 2 == 0 ? "M_Party_WishViolet" : "M_Party_WishLilac"), p, Vector3.one * s, i < 3 ? 2 : 1);
                }
            }

            // ============ campfire (giant): crystal campfire in front of the north-east wall (k = 0)
            {
                // right of the spec spot so the cake does not hide it from the train, tucked into the north-east corner with a
                // compact stone ring: the ending parade walks round the cake between the cake's plinth and the campfire
                // (Phanny's ears are 1.24 m wide), so its nearest stone is 1.0 m from the plinth (planned with the walkers)
                Vector3 c = new Vector3(4.99f, F, 3.45f);
                var rnd = new System.Random(4403);
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI / 4f + 0.2f;
                    mb.Push(c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.5f, Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f), Vector3.one);
                    mb.Sphere(sPearl, new Vector3(0f, 0.09f, 0f), new Vector3(0.15f, 0.12f, 0.19f), 1);
                    mb.Pop();
                }
                for (int i = 0; i < 4; i++)
                {
                    float a = i * Mathf.PI / 4f + 0.35f;
                    Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.36f;
                    mb.Tube(sGold, new List<Vector3> { c - d + Vector3.up * (0.08f + i * 0.05f), c + d + Vector3.up * (0.08f + i * 0.05f) }, 0.08f, 6);
                }
                int sCry = P.S("M_Party_Ribbon_Giant");   // crystal flames glow ice cyan (the giant's crystal fire)
                float[] hs = { 1.9f, 1.3f, 1.05f, 1.5f, 0.95f };
                for (int i = 0; i < 5; i++)
                {
                    float a = i * Mathf.PI * 2f / 5f + 0.5f;
                    Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    float h = hs[i];
                    mb.Push(c + d * (i == 0 ? 0.04f : 0.09f) + Vector3.up * 0.18f, Quaternion.AngleAxis(i == 0 ? 4f : 12f, Vector3.Cross(Vector3.up, d)) * Quaternion.Euler(0f, i * 23f, 0f), Vector3.one);
                    mb.Lathe(sCry, new[] { V2(0.07f, 0f), V2(0.11f, h * 0.72f), V2(0.001f, h) }, 6, false, false, null, true);
                    mb.Pop();
                }
                mb.Sphere(P.S("M_Party_CrystalCore"), c + Vector3.up * 0.55f, Vector3.one * 0.3f, 0);
                // gold embers glowing under the crystals, where the logs cross
                for (int i = 0; i < 6; i++)
                {
                    float a = i * Mathf.PI / 3f + 0.4f;
                    mb.Sphere(P.S("M_Party_Flame_Candle"), c + new Vector3(Mathf.Cos(a) * 0.2f, 0.2f, Mathf.Sin(a) * 0.2f), Vector3.one * 0.07f, 0);
                }
                int sCoral = P.S("M_Party_Ribbon_Coal");
                for (int i = 0; i < 3; i++)
                {
                    float a = i * Mathf.PI * 2f / 3f + 1.2f;
                    Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    mb.Push(c + d * 0.28f + Vector3.up * 0.16f, Quaternion.AngleAxis(20f, Vector3.Cross(Vector3.up, d)), Vector3.one);
                    mb.Lathe(sCoral, new[] { V2(0.1f, 0f), V2(0.001f, 0.6f) }, 3, false, false, null, true, (float)rnd.NextDouble());
                    mb.Pop();
                }
                // gold music notes floating on the wall: singing together
                Vector3 n = HallOctN(0, HallA0), right = new Vector3(-n.z, 0f, n.x);
                Vector3 w0 = n * (HAp - 0.12f);
                float[] nu = { -1.7f, -0.9f, 0f, 0.85f, 1.7f }, ny = { 3.3f, 4.5f, 3.8f, 4.9f, 3.5f };
                for (int i = 0; i < 5; i++)
                {
                    Vector3 hp = w0 + right * nu[i] + Vector3.up * (F + ny[i]);
                    mb.Push(hp, Quaternion.LookRotation(-n) * Quaternion.Euler(0f, 0f, 20f), Vector3.one);
                    mb.Sphere(sGold, Vector3.zero, new Vector3(0.15f, 0.11f, 0.05f), 0);
                    mb.Tube(sGold, new List<Vector3> { new Vector3(0.13f, 0.02f, 0f), new Vector3(0.13f, 0.62f, 0f) }, 0.025f, 4);
                    mb.Tube(sGold, new List<Vector3> { new Vector3(0.13f, 0.62f, 0f), new Vector3(0.24f, 0.5f, 0f), new Vector3(0.3f, 0.36f, 0f) }, 0.03f, 4);
                    mb.Pop();
                }
                // ice-blue crystal medallion on the wall above the notes (the giant's emblem)
                Vector3 med = n * (HAp - 0.06f) + Vector3.up * (F + 6.6f);
                mb.Tube(sGold, HallCircleV(med, 0.42f, 28, right, Vector3.up), 0.045f, 5);
                PartyEmblemFlame(P, "M_Party_Ribbon_Giant", med - n * 0.01f, right, Vector3.up, -n, 0.55f);
            }
            // the golden singing ring: everyone sits in one circle round the cake
            {
                float y = F + 0.008f;
                mb.Push(new Vector3(CakeC.x, y, CakeC.z), Quaternion.identity, Vector3.one);
                mb.Lathe(sGold, new[] { V2(4.96f, 0f), V2(4.84f, 0f) }, 96);   // flat band, faces up (the profile walks inward)
                int sCry = P.S("M_Party_Crystal");
                for (int i = 0; i < 8; i++)
                {
                    float a = (i * 45f + 22.5f);
                    Vector3 p = CakeDir(a) * 4.9f;
                    mb.Push(p, Quaternion.Euler(0f, a, 0f), Vector3.one);
                    mb.LatheHard(sCry, new[] { V2(0.001f, -0.02f), V2(0.07f, 0.04f), V2(0.001f, 0.16f) }, 6);
                    mb.Pop();
                }
                mb.Pop();
            }
            // gramophone beside the campfire, its pink horn raised high (box 1.0 m off the plinth for the ending parade, the
            // The castle story uses this doorway for the entire party.
            P.S("M_Party_Velvet");
            P.S("M_In_NightVelvet");
            P.S("M_Party_FrostPink");
            if (!CastleSideEntry)
            {
                Vector3 pos = new Vector3(5.5f, F, 1.8f);
                Vector3 toCake = CakeC - pos; toCake.y = 0f; toCake.Normalize();
                int sVel = P.S("M_Party_Velvet");
                mb.Box(sVel, pos + Vector3.up * 0.35f, new Vector3(0.9f, 0.7f, 0.9f));
                mb.Box(sGold, pos + Vector3.up * 0.72f, new Vector3(0.96f, 0.05f, 0.96f));
                mb.Box(sGold, pos + Vector3.up * 0.03f, new Vector3(0.96f, 0.06f, 0.96f));
                mb.Push(pos + Vector3.up * 0.75f, Quaternion.identity, Vector3.one);
                mb.Lathe(P.S("M_In_NightVelvet"), new[] { V2(0.36f, 0f), V2(0.36f, 0.025f), V2(0.001f, 0.03f) }, 24);
                mb.Pop();
                var arm = new List<Vector3> { pos + new Vector3(0.3f, 0.75f, 0.3f), pos + new Vector3(0.3f, 1.05f, 0.3f), pos + Vector3.up * 1.25f - toCake * 0.05f };
                mb.Tube(sGold, arm, 0.045f, 6);
                mb.Push(pos + Vector3.up * 1.25f, Quaternion.LookRotation(toCake) * Quaternion.Euler(-20f, 0f, 0f), Vector3.one);   // local y = horn axis
                var horn = new List<Vector2>();
                for (int i = 0; i <= 10; i++) { float t = i / 10f; horn.Add(V2(0.05f + 0.75f * Mathf.Pow(t, 2.6f), t * 1.2f)); }
                MeshBuilder.Disp petal = (ring, th, p) => { float k = 1f + (ring >= 6 ? 0.07f * Mathf.Cos(8f * th) * (ring - 5) / 5f : 0f); return new Vector3(p.x * k, p.y, p.z * k); };
                mb.Lathe(P.S("M_Party_FrostPink"), horn, 24, false, false, petal);
                var inner = new List<Vector2>(); for (int i = horn.Count - 1; i >= 0; i--) inner.Add(V2(horn[i].x - 0.015f, horn[i].y));
                mb.Lathe(sGold, inner, 24, false, false, petal);
                mb.Pop();
            }

            // ============ the elephant's seat with its party hat (offset so it never hides the cake)
            // (story levels: the seat, the singing-ring cushions and the gifts on the dais make way for the walk round the
            // cake; the elephant receives its gifts standing, see WFT_Builder_Levels L5)
            if (!LevelsOn)
            {
                Vector3 c = new Vector3(0f, F, 178.0f - PartyOrigin.z);
                int sVel = P.S("M_Party_Velvet");
                mb.Push(c, Quaternion.identity, Vector3.one);
                MeshBuilder.Disp tuft = (ring, th, p) => { float k = 1f + (ring == 3 ? 0.015f * Mathf.Cos(8f * th) : 0f); return new Vector3(p.x * k, p.y, p.z * k); };
                mb.Lathe(sVel, new[] { V2(1.08f, 0f), V2(1.18f, 0.06f), V2(1.2f, 0.26f), V2(1.12f, 0.4f), V2(0.8f, 0.45f), V2(0.001f, 0.44f) }, 40, false, false, tuft);
                mb.Tube(sGold, HallCircle(Vector3.zero, 1.17f, 0.36f, 40), 0.035f, 5);
                mb.Tube(sGold, HallCircle(Vector3.zero, 1.16f, 0.07f, 40), 0.03f, 5);
                for (int i = 0; i < 8; i++)
                {
                    float a = (i + 0.5f) * Mathf.PI / 4f;
                    Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    mb.Sphere(sGold, d * 1.2f + Vector3.up * 0.34f, Vector3.one * 0.04f, 0);
                    mb.Push(d * 1.21f + Vector3.up * 0.3f, Quaternion.identity, Vector3.one);
                    mb.Lathe(sGold, new[] { V2(0.001f, -0.17f), V2(0.05f, -0.16f), V2(0.012f, 0f) }, 6);
                    mb.Pop();
                }
                mb.Sphere(sGold, new Vector3(0f, 0.445f, 0f), new Vector3(0.12f, 0.03f, 0.12f), 1);   // centre button
                mb.Pop();
                // smaller and further left than the sketch: from the train's eye (1.1 m above the floor) it no longer covers the cake's first tier
                PartyHat(P, c + new Vector3(-0.85f, 0.43f, 0.15f), Quaternion.Euler(0f, 0f, 16f), 0.85f, 0.36f, "M_Party_FrostPink", "M_Party_FrostLilac", "M_Party_FrostCream", "M_In_Pearl");
            }
            // four macaron cushions on the singing ring, each with a little hat in its friend's colours
            if (!LevelsOn)
            {
                var seats = new[]
                {
                    (new Vector3(-4.60f, F, 181.72f - PartyOrigin.z), "M_Party_Macaron_Coral", "M_In_Plum"),
                    (new Vector3(-2.81f, F, 179.39f - PartyOrigin.z), "M_Party_Macaron_Butter", "M_Party_FrostPink"),
                    (new Vector3(2.81f, F, 179.39f - PartyOrigin.z), "M_Party_Macaron_Lilac", "M_Party_FrostCream"),
                    (new Vector3(4.60f, F, 181.72f - PartyOrigin.z), "M_Party_Macaron_Gold", "M_Party_Macaron_Ice"),
                };
                foreach (var s in seats)
                {
                    PartyMacaron(P, s.Item1, s.Item2, s.Item3);
                    PartyHat(P, s.Item1 + new Vector3(0.12f, 0.44f, 0.12f), Quaternion.Euler(-6f, 0f, 8f), 0.55f, 0.2f, s.Item2, s.Item3, "M_Party_FrostCream", "M_In_Gold");
                }
            }
            // gifts on the dais round the cake board
            if (!LevelsOn)
            {
                var g = new[]
                {
                    (-110f, 3.3f, new Vector3(0.6f, 0.5f, 0.6f), "M_Party_FrostCream", "M_Party_Macaron_Coral"),
                    (110f, 3.25f, new Vector3(0.55f, 0.62f, 0.55f), "M_Party_Macaron_Ice", "M_Party_Macaron_Lilac"),
                    (-140f, 3.4f, new Vector3(0.7f, 0.45f, 0.5f), "M_Party_FrostLilac", "M_Party_Macaron_Butter"),
                    (140f, 3.35f, new Vector3(0.45f, 0.4f, 0.45f), "M_Party_FrostPink", "M_Party_Macaron_Gold"),
                    (-165f, 3.3f, new Vector3(0.5f, 0.7f, 0.5f), "M_Party_Macaron_Ice", "M_Party_FrostPink"),
                    (165f, 3.4f, new Vector3(0.62f, 0.5f, 0.62f), "M_Party_FrostCream", "M_Party_Macaron_Ice"),
                };
                foreach (var gi in g) PartyGift(P, CakeC + CakeDir(gi.Item1) * gi.Item2 + Vector3.up * 0.3f, gi.Item3, gi.Item1 * 0.7f + 12f, gi.Item4, gi.Item5);
            }
            // bunting with fairy lights between the pilasters (not over the halo window or the door)
            {
                string[] flag = { "M_Party_Macaron_Coral", "M_Party_Macaron_Butter", "M_Party_Macaron_Ice", "M_Party_Macaron_Lilac", "M_Party_FrostCream" };
                float rc = HAp / Mathf.Cos(Mathf.PI / 8f) - 0.3f, y = F + 9.0f;
                int fi = 0;
                for (int k = 0; k < 8; k++)
                {
                    if (k == 1) continue;
                    Vector3 a = HallOctCorner(k, rc * Mathf.Cos(Mathf.PI / 8f), HallA0) + Vector3.up * y;
                    Vector3 b = HallOctCorner(k + 1, rc * Mathf.Cos(Mathf.PI / 8f), HallA0) + Vector3.up * y;
                    StringLights(mb, P.S("M_GlowWarm"), sGold, a, b, 0.9f, 0.6f, 0.06f);
                    Vector3 along = (b - a).normalized, nIn = -HallOctN(k, HallA0);
                    for (int i = 0; i < 9; i++)
                    {
                        float t = (i + 0.5f) / 9f;
                        Vector3 p = Vector3.Lerp(a, b, t) + Vector3.down * 0.9f * 4f * t * (1f - t);
                        float slope = 0.9f * 4f * (1f - 2f * t) / Vector3.Distance(a, b);
                        Vector3 l = p - along * 0.19f + Vector3.up * slope * 0.19f, r = p + along * 0.19f - Vector3.up * slope * 0.19f;
                        Vector3 tip = p + Vector3.down * 0.45f;
                        int s = P.S(flag[fi++ % flag.Length]);
                        int i0 = mb.V(l), i1 = mb.V(r), i2 = mb.V(tip);
                        mb.TriFacing(s, i0, i1, i2, nIn);
                        int j0 = mb.V(l), j1 = mb.V(r), j2 = mb.V(tip);
                        mb.TriFacing(s, j0, j1, j2, -nIn);
                    }
                }
            }
            // balloon bunches in the two back corners
            {
                string[] col = { "M_Party_FrostPink", "M_Party_FrostLilac", "M_Party_Macaron_Ice", "M_Party_FrostCream", "M_In_Gold" };
                var rnd = new System.Random(4404);
                foreach (float sx in new[] { -1f, 1f })
                {
                    // (L4: the east doorway would be half covered: that bunch moves into the north-east corner, behind the campfire)
                    Vector3 anchor = CastleSideEntry && sx > 0f ? new Vector3(3.6f, F, 5.4f) : new Vector3(sx * 5.8f, F, 2.6f);
                    Vector3 knot = anchor + Vector3.up * 1.3f;
                    mb.Box(sGold, anchor + Vector3.up * 0.1f, new Vector3(0.22f, 0.2f, 0.22f));   // little gold weight
                    mb.Tube(sGold, new List<Vector3> { anchor + Vector3.up * 0.2f, knot }, 0.012f, 3);
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i * Mathf.PI * 2f / 5f + (float)rnd.NextDouble() * 0.6f;
                        float rr = 0.45f + 0.25f * (float)rnd.NextDouble();
                        Vector3 bc = anchor + new Vector3(Mathf.Cos(a) * rr - sx * 0.25f, 4.4f + 2.4f * (float)rnd.NextDouble(), Mathf.Sin(a) * rr);
                        mb.Push(bc, Quaternion.Euler(((float)rnd.NextDouble() - 0.5f) * 20f, 0f, ((float)rnd.NextDouble() - 0.5f) * 20f), Vector3.one);
                        int s = P.S(col[(i + (sx > 0 ? 2 : 0)) % col.Length]);
                        mb.Sphere(s, Vector3.zero, new Vector3(0.42f, 0.52f, 0.42f), 3);   // WFT: subdivision 2 -> 3 (facets showed in the candle close-up)
                        mb.Push(new Vector3(0f, -0.52f, 0f), Quaternion.identity, Vector3.one);
                        mb.Lathe(s, new[] { V2(0.001f, -0.08f), V2(0.06f, -0.06f), V2(0.001f, 0.02f) }, 10);
                        mb.Pop();
                        mb.Pop();
                        mb.Tube(sGold, new List<Vector3> { bc + Vector3.down * 0.58f, Vector3.Lerp(bc, knot, 0.5f) + new Vector3(0.1f * sx, 0f, 0f), knot }, 0.01f, 3);
                    }
                }
            }
            // the two door leaves, swung fully open against the front diagonal walls (k = 4, k = 6)
            {
                float hh = HallDoorHalfL * CastleScale, sp = HallDoorSpringL * CastleScale;
                int sDoor = P.S("M_In_Door");
                foreach (int k in new[] { 4, 6 })
                {
                    Vector3 n = HallOctN(k, HallA0), right = new Vector3(-n.z, 0f, n.x);
                    float hinge = k == 4 ? 1f : -1f;   // shift toward the doorway corner
                    Vector3 o = n * (HAp - 0.1f) + right * (hinge * 1.0f);
                    // leaf outline: a rectangle with a quarter-circle top
                    var outline = new List<Vector3>();
                    float w = hh, x0 = -w * 0.5f, x1 = w * 0.5f;
                    float hingeX = hinge > 0 ? x1 : x0, freeX = hinge > 0 ? x0 : x1;
                    outline.Add(o + right * freeX + Vector3.up * F);
                    outline.Add(o + right * hingeX + Vector3.up * F);
                    for (int i = 0; i <= 8; i++)
                    {
                        float a = Mathf.PI * 0.5f * i / 8f;
                        float x = hingeX + (freeX - hingeX) * Mathf.Sin(a);
                        outline.Add(o + right * x + Vector3.up * (sp + Mathf.Cos(a) * w));
                    }
                    var cen = Vector3.zero; foreach (var q in outline) cen += q; cen /= outline.Count;
                    mb.Fan(sDoor, cen, outline, -n);
                    for (int b = 0; b < 3; b++)
                    {
                        float yb = F + 1.0f + b * 2.6f;
                        mb.Tube(sGold, new List<Vector3> { o + right * x0 + Vector3.up * yb - n * 0.03f, o + right * x1 + Vector3.up * yb - n * 0.03f }, 0.05f, 5);
                    }
                    mb.Sphere(sGold, o + right * (freeX * 0.8f) + Vector3.up * (F + 3.6f) - n * 0.06f, Vector3.one * 0.09f, 1);
                }
            }
            PartySave("Castle_PartyProps", P, true);
        }

        /// <summary>Soft glow behind the four-colour flame: an additive soft-dot quad just behind it, facing the train
        /// (all the key views - the rider, Cam22, Cam24 - look at the cake from -Z). Child of the castle root.</summary>
        static void PartyFlameAura(Transform castle, Vector3 keepLocal)
        {
            if (CastleSideEntry)
            {
                // L4: four candles, four flames (lit one by one by CakeCandles); no hero flame, so no aura quad behind it
                if (partyFlameOk) { PartyFourFlames(castle, keepLocal); PartyWishOrbs(castle, keepLocal); }
                return;
            }
            if (partyFlameOk) { PartyCandleFlame(castle, keepLocal); PartyWishOrbs(castle, keepLocal); }
            var go = new GameObject("Castle_PartyFlameAura");
            go.transform.SetParent(castle, false);
            // flame centre: cake axis, 7.35 m above the hall floor (metres -> castle local units), just behind the flame
            Vector3 hall = CakeC + new Vector3(0f, 6.55f + FlameH * 0.45f, 0.5f);
            go.transform.localPosition = keepLocal + hall / CastleScale;
            go.transform.localRotation = Quaternion.identity;                   // the quad faces -Z, toward the train
            go.transform.localScale = new Vector3(2.8f, 3.6f, 1f) / CastleScale;
            // own quad with white vertex colours: the soft-particle shader multiplies by them, and static batching
            // would fill the built-in quad's missing colours with black
            var q = new Mesh { name = "Castle_PartyFlameAura" };
            q.SetVertices(new List<Vector3> { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) });
            q.SetUVs(0, new List<Vector2> { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) });
            q.SetColors(new List<Color> { Color.white, Color.white, Color.white, Color.white });
            q.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            q.RecalculateNormals(); q.RecalculateBounds();
            AssetDatabase.CreateAsset(q, Gen + "/Meshes/Castle_PartyFlameAura.asset");
            go.AddComponent<MeshFilter>().sharedMesh = q;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Mat("M_Party_FlameAura");
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        /// <summary>Flame radius (m) at height fraction t: rounded root, widest at 30 %, long slightly concave tip.</summary>
        static float PartyFlameRad(float t)
        {
            const float FS = FlameH / 1.6f;
            if (t <= 0f) return 0.12f * FS;
            if (t < 0.3f) return (0.12f + 0.2f * Mathf.Sin(t / 0.3f * Mathf.PI * 0.5f)) * FS;
            float u = (t - 0.3f) / 0.7f;
            return 0.32f * FS * Mathf.Pow(1f - u, 1.15f) * (1f + 0.55f * u * (1f - u));
        }

        /// <summary>Colour of the four fires at height fraction t and angle th (linear, raw vertex colour): coal coral at the
        /// root, candle gold, giant ice cyan, ghost violet at the tip; tongue-shaped seams, each lit by a pale thin band.</summary>
        static Color PartyFlameColour(float t, float th)
        {
            var c = new[] { new Color(1.0f, 0.34f, 0.13f), new Color(1.0f, 0.70f, 0.17f), new Color(0.36f, 0.84f, 1.0f), new Color(0.68f, 0.2f, 1.0f) };
            float[] cut = { 0.24f, 0.50f, 0.75f };
            Color col = c[0];
            float seamLight = 0f;
            for (int k = 0; k < 3; k++)
            {
                float s = cut[k] + 0.045f * Mathf.Sin(4f * th + k * 1.3f);
                float w = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(s - 0.02f, s + 0.02f, t));
                col = Color.Lerp(col, c[k + 1], w);
                float d = (t - s) / 0.024f;
                seamLight = Mathf.Max(seamLight, Mathf.Exp(-d * d));
            }
            col = Color.Lerp(col, new Color(1.0f, 0.96f, 0.92f), 0.35f * seamLight);   // gold -> cyan never passes through green
            col.a = 1f;
            return col;
        }

        /// <summary>The four-colour candle flame as its own mesh (vertex colours + WFT_CandleFlame): the flame itself and a
        /// larger halo shell around it. Modelled in metres, child of the castle root (scale 1 / CastleScale = world metres).</summary>
        static void PartyCandleFlame(Transform castle, Vector3 keepLocal)
        {
            const int rings = 60;
            float H = FlameH;
            var verts = new List<Vector3>(); var cols = new List<Color>(); var uv0 = new List<Vector2>(); var offs = new List<Vector3>();
            var tris = new List<int>();
            void Shell(bool halo)
            {
                int start = verts.Count;
                int seg = halo ? 24 : 40, nRing = halo ? 28 : rings;   // the soft halo needs far fewer triangles
                // bottom pole, rings (rounded root below t = 0, then up to the tip), top pole
                var ts = new List<float>();
                for (int i = 1; i <= 5; i++) ts.Add(-0.045f * Mathf.Cos(i / 6f * Mathf.PI * 0.5f));
                for (int i = 0; i < nRing; i++) { float u = i / (float)nRing; ts.Add(u * u * (3f - 2f * u) * 0.35f + u * 0.65f); }   // denser near root and tip
                float yC = 0.4f * H;
                Vector3 Pos(float t, float th)
                {
                    float r = t < 0f ? 0.12f * FlameH / 1.6f * Mathf.Sqrt(Mathf.Max(0f, 1f - (t / 0.045f) * (t / 0.045f))) : PartyFlameRad(t);
                    float y = t * H;
                    if (halo) { r = r * 1.9f + 0.1f; y = yC + (y - yC) * 1.22f; }
                    return new Vector3(Mathf.Cos(th) * r, y, Mathf.Sin(th) * r);
                }
                void Add(Vector3 p, float t, float th)
                {
                    verts.Add(p); offs.Add(p); uv0.Add(new Vector2(Mathf.Clamp01(t), 0f));
                    var c = PartyFlameColour(Mathf.Clamp01(t), th); if (halo) c.a = 0f; cols.Add(c);
                }
                Add(new Vector3(0f, Pos(-0.045f, 0f).y - (halo ? 0.08f : 0f), 0f), 0f, 0f);
                foreach (float t in ts)
                    for (int j = 0; j < seg; j++) { float th = j * Mathf.PI * 2f / seg; Add(Pos(t, th), t, th); }
                Add(halo ? new Vector3(0f, yC + (H - yC) * 1.22f, 0f) : new Vector3(0f, H, 0f), 1f, 0f);
                int nR = ts.Count, top = verts.Count - 1;
                int R(int ring, int j) { return start + 1 + ring * seg + ((j % seg) + seg) % seg; }
                for (int j = 0; j < seg; j++) { tris.Add(start); tris.Add(R(0, j)); tris.Add(R(0, j + 1)); }
                for (int ring = 0; ring < nR - 1; ring++)
                    for (int j = 0; j < seg; j++)
                    {
                        int a = R(ring, j), b = R(ring, j + 1), c2 = R(ring + 1, j + 1), d = R(ring + 1, j);
                        tris.Add(a); tris.Add(d); tris.Add(c2); tris.Add(a); tris.Add(c2); tris.Add(b);
                    }
                for (int j = 0; j < seg; j++) { tris.Add(R(nR - 1, j)); tris.Add(top); tris.Add(R(nR - 1, j + 1)); }
            }
            Shell(false);
            Shell(true);
            var m = new Mesh { name = "Castle_PartyCandleFlame" };
            m.SetVertices(verts); m.SetColors(cols); m.SetUVs(0, uv0); m.SetUVs(2, offs);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            // check the winding once: the normal at the widest ring must point away from the axis
            int probe = 1 + (5 + rings / 3) * 40;
            if (Vector3.Dot(m.normals[probe], new Vector3(verts[probe].x, 0f, verts[probe].z)) < 0f)
            {
                for (int i = 0; i < tris.Count; i += 3) { int tmp = tris[i + 1]; tris[i + 1] = tris[i + 2]; tris[i + 2] = tmp; }
                m.SetTriangles(tris, 0); m.RecalculateNormals();
            }
            m.bounds = new Bounds(new Vector3(0f, H * 0.5f, 0f), new Vector3(2f, H * 1.6f, 2f));   // room for the sway
            AssetDatabase.CreateAsset(m, Gen + "/Meshes/Castle_PartyCandleFlame.asset");
            var go = new GameObject("Castle_PartyCandleFlame");
            go.transform.SetParent(castle, false);
            go.transform.localPosition = keepLocal + (CakeC + new Vector3(0f, 6.55f, 0f)) / CastleScale;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one / CastleScale;   // metres
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Mat("M_Party_CandleFlame");
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            Log("  party hall: candle flame mesh " + tris.Count / 3 + " triangles (flame + halo shell, WFT_CandleFlame)");
        }

        // ---- L4 four candles (hall frame, metres): angle round the cake axis (CakeDir), radius, wax top; the fire of each
        //      candle by ribbon index (Coal, Candle, Ghost, Giant ribbons), and the order they are lit (ride order)
        static readonly float[] PartyCandleAng = { -15f, 75f, 165f, 255f };
        const float PartyCandleR = 0.62f, PartyCandleTop = 6.0f, PartyFireFlameH = 0.82f;
        static readonly string[] PartyCandleFire = { "coal", "candle", "ghost", "giant" };
        public static readonly string[] PartyLightOrder = { "coal", "giant", "ghost", "candle" };
        static int PartyCandleOfRibbon(int j) { return j; }
        static readonly Dictionary<string, Mesh> partyFireFlames = new Dictionary<string, Mesh>();
        const int PartyFourFlameSeg = 40;   // segments round each of the four candle flames
        /// <summary>World position of a candle's wick (hall frame -> world: the castle is unrotated, the keep at PartyOrigin).</summary>
        static Vector3 PartyWickWorld(string id) { int j = System.Array.IndexOf(PartyCandleFire, id); return PartyOrigin + CakeC + CakeDir(PartyCandleAng[j]) * PartyCandleR + Vector3.up * (PartyCandleTop + 0.07f); }
        /// <summary>Raw (linear) vertex colour of each fire's flame: coal coral, candle gold, giant ice cyan, ghost violet (never blue).</summary>
        static Color PartyFireColour(string id)
        {
            switch (id)
            {
                case "coal": return new Color(1.0f, 0.22f, 0.07f);     // WFT: a little deeper, so it reads coral, not cream
                case "candle": return new Color(1.0f, 0.58f, 0.08f);
                case "giant": return new Color(0.20f, 0.72f, 1.0f);
                default: return new Color(0.62f, 0.12f, 1.0f);
            }
        }

        /// <summary>L4: one flame mesh per candle (same shape as the hero flame, scaled to PartyFireFlameH, one colour with a
        /// pale tip), each its own object Castle_PartyCandleFlame_&lt;fire&gt; under the castle root; CakeCandles (on the
        /// L4 group) grows them from the wick one by one.</summary>
        static void PartyFourFlames(Transform castle, Vector3 keepLocal)
        {
            float k = PartyFireFlameH / FlameH;
            int total = 0;
            partyFireFlames.Clear();
            for (int j = 0; j < 4; j++)
            {
                string id = PartyCandleFire[j];
                Color fire = PartyFireColour(id);
                var verts = new List<Vector3>(); var cols = new List<Color>(); var uv0 = new List<Vector2>(); var offs = new List<Vector3>();
                var tris = new List<int>();
                void Shell(bool halo)
                {
                    int start = verts.Count;
                    int seg = halo ? 20 : PartyFourFlameSeg, nRing = halo ? 16 : 30;   // WFT: 24 -> 40 round the flame (Cut6 fills the screen with it)
                    var ts = new List<float>();
                    for (int i = 1; i <= 4; i++) ts.Add(-0.045f * Mathf.Cos(i / 5f * Mathf.PI * 0.5f));
                    for (int i = 0; i < nRing; i++) { float u = i / (float)nRing; ts.Add(u * u * (3f - 2f * u) * 0.35f + u * 0.65f); }
                    float H = PartyFireFlameH, yC = 0.4f * H;
                    Vector3 Pos(float t, float th)
                    {
                        float r = (t < 0f ? 0.12f * FlameH / 1.6f * Mathf.Sqrt(Mathf.Max(0f, 1f - (t / 0.045f) * (t / 0.045f))) : PartyFlameRad(t)) * k;
                        float y = t * H;
                        if (halo) { r = r * 1.9f + 0.05f; y = yC + (y - yC) * 1.22f; }
                        return new Vector3(Mathf.Cos(th) * r, y, Mathf.Sin(th) * r);
                    }
                    void Add(Vector3 p, float t)
                    {
                        verts.Add(p); offs.Add(p); uv0.Add(new Vector2(Mathf.Clamp01(t), 0f));
                        // WFT: a smaller pale tip
                        var c = Color.Lerp(fire, new Color(1f, 0.95f, 0.9f), 0.15f * Mathf.SmoothStep(0.8f, 1f, t)); c.a = halo ? 0f : 1f; cols.Add(c);
                    }
                    Add(new Vector3(0f, Pos(-0.045f, 0f).y - (halo ? 0.04f : 0f), 0f), 0f);
                    foreach (float t in ts)
                        for (int q = 0; q < seg; q++) { float th = q * Mathf.PI * 2f / seg; Add(Pos(t, th), t); }
                    Add(halo ? new Vector3(0f, yC + (H - yC) * 1.22f, 0f) : new Vector3(0f, H, 0f), 1f);
                    int nR = ts.Count, top = verts.Count - 1;
                    int R(int ring, int q) { return start + 1 + ring * seg + ((q % seg) + seg) % seg; }
                    for (int q = 0; q < seg; q++) { tris.Add(start); tris.Add(R(0, q)); tris.Add(R(0, q + 1)); }
                    for (int ring = 0; ring < nR - 1; ring++)
                        for (int q = 0; q < seg; q++)
                        {
                            int a = R(ring, q), b = R(ring, q + 1), c2 = R(ring + 1, q + 1), d = R(ring + 1, q);
                            tris.Add(a); tris.Add(d); tris.Add(c2); tris.Add(a); tris.Add(c2); tris.Add(b);
                        }
                    for (int q = 0; q < seg; q++) { tris.Add(R(nR - 1, q)); tris.Add(top); tris.Add(R(nR - 1, q + 1)); }
                }
                Shell(false);
                Shell(true);
                var m = new Mesh { name = "Castle_PartyCandleFlame_" + id };
                m.SetVertices(verts); m.SetColors(cols); m.SetUVs(0, uv0); m.SetUVs(2, offs);
                m.SetTriangles(tris, 0);
                m.RecalculateNormals();
                int probe = 1 + (4 + 10) * PartyFourFlameSeg;
                if (Vector3.Dot(m.normals[probe], new Vector3(verts[probe].x, 0f, verts[probe].z)) < 0f)
                {
                    for (int i = 0; i < tris.Count; i += 3) { int tmp = tris[i + 1]; tris[i + 1] = tris[i + 2]; tris[i + 2] = tmp; }
                    m.SetTriangles(tris, 0); m.RecalculateNormals();
                }
                m.bounds = new Bounds(new Vector3(0f, PartyFireFlameH * 0.5f, 0f), new Vector3(1f, PartyFireFlameH * 1.6f, 1f));
                AssetDatabase.CreateAsset(m, Gen + "/Meshes/Castle_PartyCandleFlame_" + id + ".asset");
                partyFireFlames[id] = m;     // the flame objects are made by BuildL4Room (dynamic: they grow at run time)
                total += tris.Count / 3;
            }
            Log("  party hall: four candle flames " + total + " triangles (coal / candle / ghost / giant, WFT_CandleFlame)");
        }

        /// <summary>The ghost's wishes: 14 soft glowing orbs (violet / lilac, CandleFlame shader: pale core, edge melting
        /// into light, a faint halo, slow breathing) spiralling up from the flame to the skylight. Own random numbers.</summary>
        static void PartyWishOrbs(Transform castle, Vector3 keepLocal)
        {
            var verts = new List<Vector3>(); var cols = new List<Color>(); var uv0 = new List<Vector2>(); var offs = new List<Vector3>();
            var tris = new List<int>();
            Vector3 root = CakeC + new Vector3(0f, 6.55f, 0f);   // the object's origin (hall frame, metres)
            void Ball(Vector3 c, float r, Color col, bool halo, int seg, int stacks)
            {
                int start = verts.Count;
                for (int i = 0; i <= stacks; i++)
                {
                    float v = i / (float)stacks, ph = v * Mathf.PI;
                    for (int j = 0; j < seg; j++)
                    {
                        float th = j * Mathf.PI * 2f / seg;
                        var d = new Vector3(Mathf.Sin(ph) * Mathf.Cos(th), -Mathf.Cos(ph), Mathf.Sin(ph) * Mathf.Sin(th));
                        Vector3 p = c - root + d * r;
                        verts.Add(p); offs.Add(d * r);                    // breathes round its own centre
                        uv0.Add(new Vector2(0.3f, 0f));                   // "lower flame": gets the pale core, sways very little
                        var cc = col; cc.a = halo ? 0f : 1f; cols.Add(cc);
                    }
                }
                for (int i = 0; i < stacks; i++)
                    for (int j = 0; j < seg; j++)
                    {
                        int a = start + i * seg + j, b = start + i * seg + (j + 1) % seg, c2 = start + (i + 1) * seg + (j + 1) % seg, d = start + (i + 1) * seg + j;
                        tris.Add(a); tris.Add(c2); tris.Add(d); tris.Add(a); tris.Add(b); tris.Add(c2);
                    }
            }
            var rnd = new System.Random(1129);
            var violet = new Color(0.66f, 0.26f, 1.0f); var lilac = new Color(0.86f, 0.74f, 1.0f);
            for (int i = 0; i < 14; i++)
            {
                float t = i / 13f;
                float a = (t * 1.5f * 360f + 10f) + ((float)rnd.NextDouble() - 0.5f) * 14f;
                float rr = Mathf.Lerp(0.5f, 2.2f, t) + ((float)rnd.NextDouble() - 0.5f) * 0.2f;
                float y = Mathf.Lerp(38.9f, 47.5f, t) - PartyOrigin.y + ((float)rnd.NextDouble() - 0.5f) * 0.25f;
                float sz = Mathf.Lerp(0.18f, 0.08f, t);
                Vector3 p = new Vector3(CakeC.x, y, CakeC.z) + CakeDir(a) * rr;
                var col = i % 2 == 0 ? violet : lilac;
                Ball(p, sz, col, false, 14, 9);
                Ball(p, sz * 1.9f, col, true, 10, 6);
            }
            var m = new Mesh { name = "Castle_PartyWishOrbs" };
            m.SetVertices(verts); m.SetColors(cols); m.SetUVs(0, uv0); m.SetUVs(2, offs);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            if (Vector3.Dot(m.normals[20], offs[20]) < 0f)
            {
                for (int i = 0; i < tris.Count; i += 3) { int tmp = tris[i + 1]; tris[i + 1] = tris[i + 2]; tris[i + 2] = tmp; }
                m.SetTriangles(tris, 0); m.RecalculateNormals();
            }
            m.RecalculateBounds();
            AssetDatabase.CreateAsset(m, Gen + "/Meshes/Castle_PartyWishOrbs.asset");
            var go = new GameObject("Castle_PartyWishOrbs");
            go.transform.SetParent(castle, false);
            go.transform.localPosition = keepLocal + root / CastleScale;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one / CastleScale;
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Mat("M_Party_CandleFlame");
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            Log("  party hall: wish orbs " + tris.Count / 3 + " triangles (WFT_CandleFlame)");
        }

        /// <summary>One Chaikin corner-cutting pass (keeps the end points).</summary>
        static List<Vector3> PartyChaikin(List<Vector3> p)
        {
            var o = new List<Vector3> { p[0] };
            for (int i = 0; i < p.Count - 1; i++)
            {
                o.Add(Vector3.Lerp(p[i], p[i + 1], 0.25f));
                o.Add(Vector3.Lerp(p[i], p[i + 1], 0.75f));
            }
            o.Add(p[p.Count - 1]);
            return o;
        }

        static List<Vector3> HallCircleV(Vector3 c, float r, int n) { return HallCircleV(c, r, n, Vector3.right, Vector3.up); }
        static List<Vector3> HallCircleV(Vector3 c, float r, int n, Vector3 right, Vector3 up)
        {
            var l = new List<Vector3>();
            for (int i = 0; i <= n; i++) { float a = i * Mathf.PI * 2f / n; l.Add(c + (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * r); }
            return l;
        }

        /// <summary>Flat flame emblem (teardrop with a tongue) in the plane right/up, facing normal; h = height.</summary>
        static void PartyEmblemFlame(PartyMB P, string mat, Vector3 c, Vector3 right, Vector3 up, Vector3 normal, float h)
        {
            var o = new List<Vector3>();
            for (int i = 0; i < 24; i++)
            {
                float a = i * Mathf.PI * 2f / 24f;
                float x = Mathf.Sin(a), y = -Mathf.Cos(a);
                float w = y < 0f ? 0.32f : 0.32f * Mathf.Pow(1f - y, 0.9f);
                float yy = y < 0f ? y * 0.32f : y * 0.68f;
                o.Add(c + right * (x * w * h) + up * (yy * h + 0.02f * h * Mathf.Sin(3f * a)));
            }
            P.mb.Fan(P.S(mat), c, o, normal);
        }
    }
}
