// Winter Fairy Tale - "Snow Ridge" scene variant: the original generated scene combined with the exterior of the
// Blender scene "Phanny Natural Snow Ridge" (layered snow firs, ice-blue hoarfrost trees, pink frost grass, the
// wind-packed rose-frost terrain colour, the snow ridge with the mine-ride tunnel and its amber lanterns, peach
// sunset light) and its re-routed track (TrackData/CoasterTrack_SnowRidge.json, Tools/snowridge_track.py) with
// champagne rails, mulberry ties and rosewood two-post trestles.
//
// Switch: Tools > Winter Fairy Tale > Scene: Snow Ridge / Classic, or a request file with scene=snowridge /
// scene=classic. The variant builds Scenes/WinterFairyTale_SnowRidge.unity from Generated_SnowRidge/ and writes
// previews to Previews/SnowRidge/, so the classic scene and its assets are never touched.
//
// Inputs (ExternalModels/SnowRidge/, written by BlenderModels/SnowRidge/export_snowridge.py from the .blend):
// snowridge.json + firs / hoarfrost / grass / ridge .wftm meshes (Unity coordinates) + terrain_color / lake_color.png.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace WinterFairyTale.EditorTools
{
    public static partial class WFT_Builder
    {
        const string SnowRidgePref = "WinterFairyTale.SnowRidge";
        const string SnowRidgeDir = Root + "/ExternalModels/SnowRidge";
        const string SnowRidgeTreesName = "SnowRidge_Trees";
        static bool? snowRidgeCache;

        /// <summary>Build the Snow Ridge variant instead of the classic scene (EditorPrefs, per machine).</summary>
        public static bool SnowRidge
        {
            get { if (snowRidgeCache == null) snowRidgeCache = EditorPrefs.GetBool(SnowRidgePref, false); return snowRidgeCache.Value; }
            set { snowRidgeCache = value; EditorPrefs.SetBool(SnowRidgePref, value); }
        }

        const string MSceneClassic = "Tools/Winter Fairy Tale/Scene: Classic";
        const string MSceneSnow = "Tools/Winter Fairy Tale/Scene: Snow Ridge";
        [MenuItem(MSceneClassic, false, 30)] static void MenuSceneClassic() { SnowRidge = false; MenuBuild(); }
        [MenuItem(MSceneClassic, true)] static bool MenuSceneClassicCheck() { Menu.SetChecked(MSceneClassic, !SnowRidge); return true; }
        [MenuItem(MSceneSnow, false, 31)] static void MenuSceneSnow() { SnowRidge = true; MenuBuild(); }
        [MenuItem(MSceneSnow, true)] static bool MenuSceneSnowCheck() { Menu.SetChecked(MSceneSnow, SnowRidge); return true; }

        // ------------------------------------------------------------------ data
#pragma warning disable 0649
        [Serializable] class SRFirInst { public string mesh; public float[] pos; public float yaw, tiltX, tiltY; public float[] scale; }
        [Serializable] class SRUnityTree { public string prefab; public float[] pos; public float yaw, scale; }
        [Serializable] class SRFirMesh { public string name; public int sourceTris; public int[] lodTris; public float height; }
        [Serializable] class SRPart { public string mesh; public int lod, tris; }
        [Serializable] class SRHoar { public string name; public SRPart[] parts; public float[] pos; }
        [Serializable] class SRChunk { public string mesh; public int verts, tris; }
        [Serializable] class SRMap { public string file; public float[] rectXZ; public float y; }
        [Serializable] class SRLantern { public float[] pos; public float radius; }
        [Serializable] class SRLight { public string name, type; public float energy; public float[] color, pos, dir; public bool shadow; }
        [Serializable] class SRCam { public string name; public float[] pos, forward, up; public float vfov; }
        [Serializable] class SRMat { public string name; public float[] color; public float rough, metal, coat; }
        [Serializable] class SRHaze { public float[] color; public float density; }
        [Serializable]
        class SRFile
        {
            public string source;
            public SRFirInst[] firInstances; public SRUnityTree[] unityTrees; public SRFirMesh[] firMeshes;
            public SRHoar[] hoarfrost; public SRChunk[] grassChunks; public SRMap terrainMap, lakeMap;
            public SRLantern[] lanterns; public SRLight[] lights; public SRCam[] cameras; public SRMat[] materialList; public SRHaze haze;
        }
#pragma warning restore 0649

        class WftMesh { public string name; public string[] mats; public Vector3[] v, n; public Color[] col; public int[][] subs; }

        static SRFile srData;
        static List<Vector3> srRidgeTris;                     // world-space triangles of the snow ridge (ground for supports)
        static Dictionary<long, List<int>> srRidgeGrid;
        const float SRCell = 2f;

        static void ResetSnowRidge() { srData = null; srRidgeTris = null; srRidgeGrid = null; }

        static Vector3 V3(float[] a) { return new Vector3(a[0], a[1], a[2]); }
        static Color Col(float[] a) { return new Color(a[0], a[1], a[2], 1f); }

        static SRFile LoadSnowRidge()
        {
            if (srData != null) return srData;
            string full = Path.Combine(ProjectRoot, SnowRidgeDir, "snowridge.json");
            if (!File.Exists(full)) throw new Exception("Snow Ridge data missing: " + SnowRidgeDir + "/snowridge.json (run BlenderModels/SnowRidge/export_snowridge.py)");
            srData = JsonUtility.FromJson<SRFile>(File.ReadAllText(full));
            if (srData == null || srData.firInstances == null || srData.materialList == null) throw new Exception("snowridge.json could not be read");
            return srData;
        }

        /// <summary>Reads a .wftm container (see export_snowridge.py): named meshes in Unity coordinates.</summary>
        static Dictionary<string, WftMesh> LoadWftm(string file)
        {
            var res = new Dictionary<string, WftMesh>();
            using (var br = new BinaryReader(File.OpenRead(Path.Combine(ProjectRoot, SnowRidgeDir, file))))
            {
                if (new string(br.ReadChars(4)) != "WFTM") throw new Exception(file + ": not a WFTM file");
                int version = br.ReadInt32(), count = br.ReadInt32();
                if (version != 1) throw new Exception(file + ": unknown WFTM version " + version);
                Func<string> str = () => Encoding.UTF8.GetString(br.ReadBytes(br.ReadInt32()));
                for (int m = 0; m < count; m++)
                {
                    var w = new WftMesh { name = str() };
                    int nv = br.ReadInt32(), ns = br.ReadInt32(), hasCol = br.ReadInt32();
                    w.mats = new string[ns];
                    for (int i = 0; i < ns; i++) w.mats[i] = str();
                    w.v = new Vector3[nv]; w.n = new Vector3[nv];
                    for (int i = 0; i < nv; i++) w.v[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                    for (int i = 0; i < nv; i++) w.n[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                    if (hasCol != 0)
                    {
                        w.col = new Color[nv];
                        // sRGB bytes -> linear (vertex colours reach the shader as they are)
                        for (int i = 0; i < nv; i++) { var b = br.ReadBytes(4); w.col[i] = new Color(b[0] / 255f, b[1] / 255f, b[2] / 255f, 1f).linear; }
                    }
                    w.subs = new int[ns][];
                    for (int s = 0; s < ns; s++)
                    {
                        int k = br.ReadInt32();
                        var idx = new int[k];
                        for (int i = 0; i < k; i++) idx[i] = br.ReadInt32();
                        w.subs[s] = idx;
                    }
                    res[w.name] = w;
                }
            }
            return res;
        }

        static string SRSafe(string s)
        {
            var sb = new StringBuilder();
            foreach (char ch in s) sb.Append(char.IsLetterOrDigit(ch) ? ch : '_');
            return System.Text.RegularExpressions.Regex.Replace(sb.ToString(), "_+", "_").Trim('_');
        }

        static string SRMatName(string blenderName) { return "M_SR_" + SRSafe(blenderName); }

        /// <summary>Saves a .wftm mesh as an asset (Generated_SnowRidge/Meshes/SR_name). Pivot shifted by -origin.</summary>
        static Mesh SRMeshAsset(WftMesh w, Vector3 origin, out string[] matNames)
        {
            var mesh = new Mesh { name = "SR_" + SRSafe(w.name) };
            if (w.v.Length > 65000) mesh.indexFormat = IndexFormat.UInt32;
            var v = origin == Vector3.zero ? w.v : w.v.Select(p => p - origin).ToArray();
            mesh.SetVertices(v);
            mesh.SetNormals(w.n);
            if (w.col != null) mesh.SetColors(w.col);
            // drop empty submeshes (a decimated LOD can lose a whole material)
            var subs = new List<int[]>(); var names = new List<string>();
            for (int s = 0; s < w.subs.Length; s++) if (w.subs[s].Length > 0) { subs.Add(w.subs[s]); names.Add(SRMatName(w.mats[s])); }
            mesh.subMeshCount = subs.Count;
            for (int s = 0; s < subs.Count; s++) mesh.SetTriangles(subs[s], s, false);
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, Gen + "/Meshes/" + mesh.name + ".asset");
            matNames = names.ToArray();
            return mesh;
        }

        static MeshRenderer SRRenderer(Transform parent, string name, Mesh mesh, string[] matNames, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = matNames.Select(Mat).ToArray();
            mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return mr;
        }

        // ------------------------------------------------------------------ materials
        static Texture2D SRTexture(string file, int maxSize)
        {
            string path = SnowRidgeDir + "/" + file;
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) { AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport); imp = AssetImporter.GetAtPath(path) as TextureImporter; }
            if (imp == null) throw new Exception("texture missing: " + path);
            bool dirty = false;
            if (imp.wrapMode != TextureWrapMode.Clamp) { imp.wrapMode = TextureWrapMode.Clamp; dirty = true; }
            if (imp.maxTextureSize != maxSize) { imp.maxTextureSize = maxSize; dirty = true; }
            if (!imp.sRGBTexture) { imp.sRGBTexture = true; dirty = true; }
            if (!imp.mipmapEnabled) { imp.mipmapEnabled = true; dirty = true; }
            if (imp.anisoLevel != 4) { imp.anisoLevel = 4; dirty = true; }
            if (dirty) imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static void SetIf(Material m, string prop, float v) { if (m != null && m.HasProperty(prop)) m.SetFloat(prop, v); }
        static void SetIf(Material m, string prop, Color c) { if (m != null && m.HasProperty(prop)) m.SetColor(prop, c); }

        static void SnowRidgeMaterials()
        {
            var d = LoadSnowRidge();
            if (satinShader == null) throw new Exception("Snow Ridge needs the SoftSatin shader");
            foreach (var bm in d.materialList)
            {
                string nm = SRMatName(bm.name);
                if (mats.ContainsKey(nm)) continue;
                var c = Col(bm.color);
                bool foliage = bm.name.StartsWith("Fir needles") || bm.name.StartsWith("Snow ·") || bm.name.StartsWith("Hoarfrost") || bm.name.StartsWith("Frost grass");
                float sheen = Mathf.Clamp((1f - bm.rough) * 0.9f, 0.06f, 0.7f);
                var m = Satin(nm, c, sheen, bm.metal, foliage ? 0.55f : 0.35f, bm.coat, foliage ? 0.55f : 0.3f);
                if (foliage)
                {
                    m.SetFloat("_RimPower", 1.8f);
                    m.SetColor("_RimColor", new Color(1.0f, 0.82f, 0.74f));    // peach sunset rim on the silhouettes
                    m.SetColor("_ShadowTint", new Color(0.80f, 0.80f, 1.0f));   // blue-lavender shade like the Blender firs
                    m.SetFloat("_ShadowLift", 0.45f);
                }
                if (bm.name.StartsWith("Snow ·") || bm.name.StartsWith("Hoarfrost")) { m.SetFloat("_Glitter", 0.7f); m.SetFloat("_GlitterDensity", 4f); }
                if (bm.name.StartsWith("Rails")) { m.SetFloat("_Coat", 0.7f); m.SetColor("_RimColor", new Color(1.0f, 0.84f, 0.76f)); }
            }
            // terrain: the baked wind-packed snow / rose frost colour, projected from above
            var tex = SRTexture(d.terrainMap.file, 2048);
            var tm = Satin("M_SR_Terrain", Color.white, 0.25f, 0f, 0f, 0.12f, 0.3f);
            tm.SetTexture("_BaseMap", tex);
            tm.SetVector("_MapRect", new Vector4(d.terrainMap.rectXZ[0], d.terrainMap.rectXZ[1], d.terrainMap.rectXZ[2], d.terrainMap.rectXZ[3]));
            tm.SetFloat("_MapAmount", 1f);
            tm.SetColor("_ShadowTint", new Color(0.82f, 0.77f, 0.97f));
            tm.SetFloat("_Glitter", 0.5f);
            // lake: rose sky on lavender glacial water (glossy, a little metallic so it picks up the probe)
            var lt = SRTexture(d.lakeMap.file, 1024);
            var lm = Satin("M_SR_Lake", Color.white, 0.75f, 0.35f, 0.3f, 0.45f, 0.2f);
            lm.SetTexture("_BaseMap", lt);
            lm.SetVector("_MapRect", new Vector4(d.lakeMap.rectXZ[0], d.lakeMap.rectXZ[1], d.lakeMap.rectXZ[2], d.lakeMap.rectXZ[3]));
            lm.SetFloat("_MapAmount", 1f);
            // snow ridge: colours baked per vertex in Blender (white wind-packed snow, slate on the steep faces / in the tunnel)
            foreach (var nm in new[] { "M_SR_RidgeSnow", "M_SR_TunnelRock" })
            {
                var rm = Satin(nm, Color.white, nm == "M_SR_RidgeSnow" ? 0.2f : 0.1f, 0f, nm == "M_SR_RidgeSnow" ? 0.25f : 0.1f, 0f, 0.35f);
                rm.SetFloat("_VColAmount", 1f);
                rm.SetColor("_ShadowTint", new Color(0.72f, 0.70f, 0.95f));
                if (nm == "M_SR_RidgeSnow") { rm.SetFloat("_Glitter", 0.6f); rm.SetFloat("_GlitterDensity", 4f); }
            }
            Glow("M_SR_Lantern", new Color(3.2f, 1.9f, 0.85f));   // amber mine lanterns (HDR, blooms; no point lights - budget is full)
            // track restyle: champagne-pink rails, blue-lilac spine, mulberry ties, rosewood trestles (Blender ride colours)
            Func<string, Color> bcol = n => { var bm = d.materialList.FirstOrDefault(x => x.name == n); return bm != null ? Col(bm.color) : Color.white; };
            Material mm;
            if (mats.TryGetValue("M_TrackRail", out mm)) { SetIf(mm, "_BaseColor", bcol("Rails | champagne pink")); SetIf(mm, "_Metal", 0.48f); SetIf(mm, "_Sheen", 0.7f); SetIf(mm, "_RimColor", new Color(1.0f, 0.84f, 0.76f)); }
            if (mats.TryGetValue("M_TrackSpine", out mm)) { SetIf(mm, "_BaseColor", bcol("Track spine | blue lilac")); SetIf(mm, "_Sheen", 0.55f); SetIf(mm, "_Coat", 0.5f); }
            if (mats.TryGetValue("M_TrackTie", out mm)) { SetIf(mm, "_BaseColor", bcol("Sleepers | mulberry timber")); SetIf(mm, "_Sheen", 0.25f); SetIf(mm, "_Coat", 0f); }
            if (mats.TryGetValue("M_Support", out mm)) { SetIf(mm, "_BaseColor", bcol("Mine trestles | rosewood")); SetIf(mm, "_Sheen", 0.2f); SetIf(mm, "_Coat", 0f); SetIf(mm, "_Glitter", 0f); }
            Log("  snow ridge materials: " + d.materialList.Length + " from " + d.source + " + terrain / lake / ridge / lantern");
        }

        // ------------------------------------------------------------------ exterior
        static void BuildSnowRidgeExterior(Transform envRoot)
        {
            var d = LoadSnowRidge();
            int removed = RemoveGeneratedTrees(envRoot);
            var root = Group("Zone8_SnowRidge", envRoot);
            var treesRoot = Group(SnowRidgeTreesName, envRoot);   // not static: instanced LOD trees (static batching would copy every mesh)
            MakeFolder(Gen + "/Prefabs/SnowRidge");

            // --- layered snow firs: 8 variants x 3 LODs, instanced at the Blender positions
            var firs = LoadWftm("firs.wftm");
            var firPrefab = new Dictionary<string, GameObject>();
            var firHeight = new Dictionary<string, float>();
            foreach (var fm in d.firMeshes)
            {
                var go = new GameObject("SR_" + SRSafe(fm.name));
                var lods = new List<LOD>();
                float[] screen = { 0.30f, 0.075f, 0.012f };
                for (int li = 0; li < 3; li++)
                {
                    WftMesh w;
                    if (!firs.TryGetValue(fm.name + "_LOD" + li, out w)) throw new Exception("firs.wftm lacks " + fm.name + "_LOD" + li);
                    string[] mn;
                    var mesh = SRMeshAsset(w, Vector3.zero, out mn);
                    var r = SRRenderer(go.transform, go.name + "_LOD" + li, mesh, mn, li < 2);
                    lods.Add(new LOD(screen[li], new Renderer[] { r }));
                }
                var lg = go.AddComponent<LODGroup>();
                lg.SetLODs(lods.ToArray());
                lg.RecalculateBounds();
                var prefab = PrefabUtility.SaveAsPrefabAsset(go, Gen + "/Prefabs/SnowRidge/" + go.name + ".prefab");
                UnityEngine.Object.DestroyImmediate(go);
                firPrefab[fm.name] = prefab;
                firHeight[fm.name] = fm.height;
            }
            int firPlaced = 0, firSkipped = 0, treePlaced = 0, treeSkipped = 0, firLevels = 0;
            float minTreeGap = float.MaxValue;
            foreach (var fi in d.firInstances)
            {
                Vector3 pos = V3(fi.pos), sc = V3(fi.scale);
                float h = firHeight[fi.mesh] * sc.y, r0 = 0.36f * h;   // layered fir: crown radius at the base ~0.36 x height
                if (TallForest(new Vector2(pos.x, pos.z))) { firLevels++; continue; }   // L2 v3: the misty forest is Isabel's tall spruces
                float gap = TreeTrackGap(pos, h, r0);
                if (gap < 0.6f) { firSkipped++; continue; }
                if (LevelsKeepOut(pos, r0)) { firLevels++; continue; }   // story levels: maze, walk lines, cave mountain
                minTreeGap = Mathf.Min(minTreeGap, gap);
                var t = (GameObject)PrefabUtility.InstantiatePrefab(firPrefab[fi.mesh], treesRoot);
                t.transform.position = pos;
                t.transform.rotation = Quaternion.Euler(fi.tiltX, fi.yaw, fi.tiltY);
                t.transform.localScale = sc;
                firPlaced++;
            }
            // story v2: a big fir forest over the flat the track now crosses to the mist stop, and thick round the mist
            int forestAdded = ScatterStoryForest(firPrefab, firHeight, treesRoot, ref minTreeGap);
            if (forestAdded > 0) Log("  snow ridge: story forest " + forestAdded + " extra firs along the forest run and round the mist");
            // the original blossom / golden trees the Blender scene kept (and moved) - the generator's own prefabs
            foreach (var ut in d.unityTrees)
            {
                if (!prefabs.ContainsKey(ut.prefab)) { treeSkipped++; continue; }
                Vector3 pos = V3(ut.pos);
                float h = (ut.prefab == "Tree_PinkSmall" ? 5f : 8.5f) * ut.scale;
                float gap = TreeTrackGap(pos, h, 0.4f * h);
                if (gap < 0.6f) { treeSkipped++; continue; }
                if (LevelsKeepOut(pos, 0.4f * h)) { firLevels++; continue; }
                minTreeGap = Mathf.Min(minTreeGap, gap);
                Place(ut.prefab, treesRoot, pos, ut.yaw, ut.scale);
                treePlaced++;
            }

            // --- ice-blue hoarfrost trees (world-space meshes, bark + frost sprays, 2 LODs)
            var hf = LoadWftm("hoarfrost.wftm");
            int hfTris = 0;
            var nudges = new List<string>();
            foreach (var h in d.hoarfrost)
            {
                Vector3 origin = V3(h.pos);
                if (LevelsKeepOut(origin, 2.5f)) { firLevels++; continue; }
                // a branch reaching into the train's space: move the whole tree straight away from the track
                var lod0 = new List<Vector3>();
                foreach (var p in h.parts) if (p.lod == 0) lod0.AddRange(hf[p.mesh].v);
                Vector3 shift = SRNudgeFromTrack(lod0, origin);
                if (shift != Vector3.zero) nudges.Add(h.name + " " + shift.magnitude.ToString("F1") + " m");
                var go = new GameObject("SR_" + SRSafe(h.name));
                go.transform.SetParent(treesRoot, false);
                go.transform.position = origin + shift;
                go.transform.position = new Vector3(go.transform.position.x, H(go.transform.position.x, go.transform.position.z) + (origin.y - H(origin.x, origin.z)), go.transform.position.z);
                var byLod = new List<Renderer>[2] { new List<Renderer>(), new List<Renderer>() };
                foreach (var p in h.parts)
                {
                    string[] mn;
                    var mesh = SRMeshAsset(hf[p.mesh], origin, out mn);
                    byLod[p.lod].Add(SRRenderer(go.transform, SRSafe(p.mesh), mesh, mn, p.lod == 0));
                    if (p.lod == 0) hfTris += p.tris;
                }
                var lg = go.AddComponent<LODGroup>();
                lg.SetLODs(new[] { new LOD(0.09f, byLod[0].ToArray()), new LOD(0.012f, byLod[1].ToArray()) });
                lg.RecalculateBounds();
            }

            // --- pink frost grass: chunks of hand-scattered blades (no shadows, culled when small on screen)
            var grass = LoadWftm("grass.wftm");
            var grassRoot = Group("FrostGrass_Pink", root);
            int grassTris = 0, grassCutMine = 0;
            foreach (var ch in d.grassChunks)
            {
                string[] mn;
                var w = grass[ch.mesh];
                if (LevelsOn) { int cut; w = LevelsCutUnderMine(w, out cut); grassCutMine += cut; }   // WFT: L3 v3 - the mine is dug through the ground
                Vector3 centre = Vector3.zero;
                foreach (var p in w.v) centre += p;
                centre /= Mathf.Max(1, w.v.Length);
                if (LevelsOn && centre.x > MineX0 && centre.x < MineX1 && centre.z > MineZ0 && centre.z < MineCliffZ && MineHeight(centre.x, centre.z) > H(centre.x, centre.z) + 1f) continue;   // under the cave mountain
                var mesh = SRMeshAsset(w, centre, out mn);
                var go = new GameObject("SR_" + ch.mesh);
                go.transform.SetParent(grassRoot, false);
                go.transform.position = centre;
                var r = SRRenderer(go.transform, "Blades", mesh, mn, false);
                var lg = go.AddComponent<LODGroup>();
                lg.SetLODs(new[] { new LOD(0.02f, new Renderer[] { r }) });
                lg.RecalculateBounds();
                grassTris += ch.tris;
            }

            if (grassCutMine > 0) Log("  snow ridge: " + grassCutMine + " frost-grass triangles under the cave mountain dropped (the mine is dug through the ground)");
            // --- snow ridge with the tunnel (vertex colours), and its triangles as extra ground for the supports
            var rm = LoadWftm("ridge.wftm")["SnowRidge"];
            int ridgeCut;
            rm = LevelsCutRidge(rm, out ridgeCut);   // story levels: the mine's own rock and air take over north of the mine gate
            if (ridgeCut > 0) Log("  snow ridge: " + ridgeCut + " ridge triangles inside the mine dropped");
            var rmDraw = SRDoubleSided(rm);   // Blender draws both sides of every face; parts of the ridge face inward
            string[] rmn;
            var ridgeMesh = SRMeshAsset(rmDraw, Vector3.zero, out rmn);
            for (int i = 0; i < rmn.Length; i++) rmn[i] = rmn[i].Contains("Tunnel") ? "M_SR_TunnelRock" : "M_SR_RidgeSnow";
            SRRenderer(root, "SnowRidge_Tunnel", ridgeMesh, rmn, true);
            srRidgeTris = new List<Vector3>();
            srRidgeGrid = new Dictionary<long, List<int>>();
            foreach (var sub in rm.subs)
                for (int t = 0; t + 2 < sub.Length; t += 3)
                {
                    int id = srRidgeTris.Count / 3;
                    Vector3 a = rm.v[sub[t]], b = rm.v[sub[t + 1]], c = rm.v[sub[t + 2]];
                    srRidgeTris.Add(a); srRidgeTris.Add(b); srRidgeTris.Add(c);
                    int x0 = Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x)) / SRCell), x1 = Mathf.FloorToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x)) / SRCell);
                    int z0 = Mathf.FloorToInt(Mathf.Min(a.z, Mathf.Min(b.z, c.z)) / SRCell), z1 = Mathf.FloorToInt(Mathf.Max(a.z, Mathf.Max(b.z, c.z)) / SRCell);
                    for (int x = x0; x <= x1; x++)
                        for (int z = z0; z <= z1; z++)
                        {
                            long key = ((long)x << 32) ^ (uint)z;
                            List<int> l;
                            if (!srRidgeGrid.TryGetValue(key, out l)) srRidgeGrid[key] = l = new List<int>();
                            l.Add(id);
                        }
                }

            // --- amber mine lanterns in the tunnel (glowing glass globes with a small cap; no point lights)
            var lmb = new MeshBuilder(2);
            foreach (var l in d.lanterns)
            {
                Vector3 p = V3(l.pos);
                if (LevelsOn && p.z > MineSouthFace - 0.5f && p.x > MineX0 && p.x < MineX1) continue;   // past the mine gate: the mine's own lanterns
                lmb.Sphere(0, p, Vector3.one * l.radius, 1);
                lmb.Box(1, p + Vector3.up * (l.radius + 0.05f), new Vector3(l.radius * 0.9f, 0.1f, l.radius * 0.9f));
            }
            var lan = SceneMesh("SnowRidge_Lanterns", root, lmb, "M_SR_Lantern", "M_SR_Tunnel_rock_icy_slate");
            lan.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            Log("  snow ridge: removed " + removed + " generated trees; firs " + firPlaced + " placed (" + firSkipped + " too close to the track), kept trees " + treePlaced +
                (treeSkipped > 0 ? " (" + treeSkipped + " skipped)" : "") + (firLevels > 0 ? "; " + firLevels + " trees made way for the story levels" : "") + "; min tree-track gap " + (minTreeGap < float.MaxValue ? minTreeGap.ToString("F2") : "-") + " m");
            if (nudges.Count > 0) Log("  snow ridge: moved away from the track (branches in the train's space): " + string.Join(", ", nudges));
            Log("  snow ridge: fir LOD tris " + string.Join(" / ", d.firMeshes[0].lodTris) + ", hoarfrost " + d.hoarfrost.Length + " trees (" + hfTris + " LOD0 tris), frost grass " +
                d.grassChunks.Length + " chunks (" + grassTris + " tris), ridge " + ridgeMesh.triangles.Length / 3 + " tris, lanterns " + d.lanterns.Length);
        }

        /// <summary>Horizontal shift (0.5 m steps, up to 10 m) that takes every vertex out of the train's space around the
        /// track (1.6 m each side of the centre line, from 0.9 m below to 3.2 m above it, with a margin over the real
        /// coaches / riders the clearance sweep tests); zero when nothing is in the way.</summary>
        static Vector3 SRNudgeFromTrack(List<Vector3> verts, Vector3 origin)
        {
            if (coaster == null || verts.Count == 0) return Vector3.zero;
            Vector3 mn = verts[0], mx = verts[0];
            foreach (var v in verts) { mn = Vector3.Min(mn, v); mx = Vector3.Max(mx, v); }
            var near = new List<int>();
            for (int i = 0; i < coaster.n; i++)
            {
                // (the closed walk span counts too: its rails are built, the trees keep clear of them)
                Vector3 p = coaster.P[i];
                if (p.x > mn.x - 14f && p.x < mx.x + 14f && p.z > mn.z - 14f && p.z < mx.z + 14f && p.y > mn.y - 5f && p.y < mx.y + 5f) near.Add(i);
            }
            if (near.Count == 0) return Vector3.zero;
            Func<Vector3, bool> hits = off =>
            {
                for (int vi = 0; vi < verts.Count; vi += 2)
                {
                    Vector3 v = verts[vi] + off;
                    foreach (int i in near)
                    {
                        Vector3 q = v - coaster.P[i];
                        if (Mathf.Abs(Vector3.Dot(q, coaster.T[i])) > coaster.sp * 0.6f) continue;
                        float ln = Vector3.Dot(q, coaster.N[i]), lr = Vector3.Dot(q, coaster.Rt[i]);
                        if (ln > -0.9f && ln < 3.2f && Mathf.Abs(lr) < 1.6f) return true;
                    }
                }
                return false;
            };
            if (!hits(Vector3.zero)) return Vector3.zero;
            int best = near[0];
            foreach (int i in near) if ((new Vector2(coaster.P[i].x - origin.x, coaster.P[i].z - origin.z)).sqrMagnitude < (new Vector2(coaster.P[best].x - origin.x, coaster.P[best].z - origin.z)).sqrMagnitude) best = i;
            Vector3 away = new Vector3(origin.x - coaster.P[best].x, 0f, origin.z - coaster.P[best].z);
            away = away.sqrMagnitude > 1e-4f ? away.normalized : new Vector3(coaster.Rt[best].x, 0f, coaster.Rt[best].z).normalized;
            for (float d = 0.5f; d <= 10f; d += 0.5f) if (!hits(away * d)) return away * d;
            return away * 10f;
        }

        /// <summary>Copy of a mesh with every triangle also present back to front (reversed winding, flipped normals).</summary>
        static WftMesh SRDoubleSided(WftMesh w)
        {
            int nv = w.v.Length;
            var d = new WftMesh { name = w.name, mats = w.mats, v = new Vector3[nv * 2], n = new Vector3[nv * 2], col = w.col != null ? new Color[nv * 2] : null, subs = new int[w.subs.Length][] };
            for (int i = 0; i < nv; i++)
            {
                d.v[i] = d.v[i + nv] = w.v[i];
                d.n[i] = w.n[i]; d.n[i + nv] = -w.n[i];
                if (d.col != null) d.col[i] = d.col[i + nv] = w.col[i];
            }
            for (int s = 0; s < w.subs.Length; s++)
            {
                var a = w.subs[s];
                var b = new int[a.Length * 2];
                Array.Copy(a, b, a.Length);
                for (int t = 0; t + 2 < a.Length; t += 3) { b[a.Length + t] = a[t] + nv; b[a.Length + t + 1] = a[t + 2] + nv; b[a.Length + t + 2] = a[t + 1] + nv; }
                d.subs[s] = b;
            }
            return d;
        }

        /// <summary>Deletes the generator's own pines and blossom trees: the Blender scene re-places (and thinned) them.</summary>
        static int RemoveGeneratedTrees(Transform envRoot)
        {
            var kill = new List<GameObject>();
            foreach (var t in envRoot.GetComponentsInChildren<Transform>(true))
            {
                var go = t.gameObject;
                if (!PrefabUtility.IsOutermostPrefabInstanceRoot(go)) continue;
                var src = PrefabUtility.GetCorrespondingObjectFromSource(go);
                if (src != null && (src.name.StartsWith("Pine_") || src.name.StartsWith("Tree_"))) kill.Add(go);
            }
            foreach (var go in kill) UnityEngine.Object.DestroyImmediate(go);
            return kill.Count;
        }

        /// <summary>Horizontal gap between a cone-shaped crown (base radius r0, height h at pos) and the train's
        /// space around the track (0.95 m each side of the centre line, 2.4 m above it, spine 0.8 m below).</summary>
        static float TreeTrackGap(Vector3 pos, float h, float r0)
        {
            if (coaster == null) return float.MaxValue;
            float best = float.MaxValue;
            for (int i = 0; i < coaster.n; i += 2)
            {
                // (the closed walk span counts too: its rails are built, the trees keep clear of them)
                Vector3 p = coaster.P[i];
                float dx = p.x - pos.x, dz = p.z - pos.z;
                float d2 = dx * dx + dz * dz;
                if (d2 > (r0 + 6f) * (r0 + 6f)) continue;
                float lo = p.y - 0.8f - pos.y, hi = p.y + 2.4f - pos.y;   // the train's vertical extent relative to the tree base
                if (hi < 0f || lo > h) continue;
                float yy = Mathf.Clamp(lo, 0f, h);                        // widest part of the crown inside that extent
                float rr = Mathf.Max(0.25f, r0 * (1f - yy / h));
                best = Mathf.Min(best, Mathf.Sqrt(d2) - rr - 0.95f);
            }
            return best;
        }

        /// <summary>Highest snow-ridge surface under (x, z) at or below fromY (tunnel floor inside the tunnel); -inf if none.</summary>
        static float SnowRidgeGround(float x, float z, float fromY)
        {
            if (srRidgeGrid == null) return float.NegativeInfinity;
            List<int> l;
            long key = ((long)Mathf.FloorToInt(x / SRCell) << 32) ^ (uint)Mathf.FloorToInt(z / SRCell);
            if (!srRidgeGrid.TryGetValue(key, out l)) return float.NegativeInfinity;
            float best = float.NegativeInfinity;
            foreach (int id in l)
            {
                Vector3 a = srRidgeTris[id * 3], b = srRidgeTris[id * 3 + 1], c = srRidgeTris[id * 3 + 2];
                float det = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                if (Mathf.Abs(det) < 1e-8f) continue;
                float l1 = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / det;
                float l2 = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / det;
                float l3 = 1f - l1 - l2;
                if (l1 < -1e-4f || l2 < -1e-4f || l3 < -1e-4f) continue;
                float y = l1 * a.y + l2 * b.y + l3 * c.y;
                if (y <= fromY + 0.01f && y > best) best = y;
            }
            return best;
        }

        /// <summary>Snow Ridge support: two timber posts leaning in slightly, a cap beam under the spine and X braces on
        /// tall bents (the Blender mine ride's trestles). False when a post would stand somewhere it must not.</summary>
        static bool BuildTrestle(MeshBuilder mb, CoasterData c, int k, Vector3 top, float gy, int guardSamples)
        {
            Vector3 side = new Vector3(c.Rt[k].x, 0f, c.Rt[k].z);
            if (side.sqrMagnitude < 1e-4f) return false;
            side.Normalize();
            float h = top.y - gy;
            // posts stay just outside the rails / spine / wheel zone (LegHitsTrainEnvelope's structure band, 0.9 m)
            const float halfTop = 0.97f, halfFoot = 1.25f, postR = 0.14f, braceR = 0.075f;
            float capY = top.y - SpineR - 0.11f;
            Vector3 capC = new Vector3(top.x, capY, top.z);
            var feet = new Vector3[2]; var tops = new Vector3[2];
            for (int s = 0; s < 2; s++)
            {
                float sg = s == 0 ? -1f : 1f;
                Vector3 fxz = capC + side * sg * halfFoot;
                if (OverWater(fxz.x, fxz.z, 0.6f) || SupportKeepOut(new Vector2(fxz.x, fxz.z), 0.4f)) return false;
                float fg = CoasterGround(fxz.x, fxz.z, capY);
                feet[s] = new Vector3(fxz.x, fg - 0.3f, fxz.z);
                tops[s] = capC + side * sg * halfTop;
                if (tops[s].y - fg < 0.2f) return false;
                if (LegHitsTrack(c, k, feet[s], tops[s], guardSamples)) return false;
                if (LegHitsTrainEnvelope(c, feet[s], tops[s], postR, true, false)) return false;
            }
            // X braces between the posts: one pair on mid-height bents, two stacked pairs on tall ones; a brace must not cross
            // another stretch of track or its train's space either (the mine's turn passes under its own entry)
            var braces = new List<Vector3[]>();
            if (h > 4.5f)
            {
                int levels = h > 13f ? 2 : 1;
                for (int lv = 0; lv < levels; lv++)
                {
                    float a = levels == 1 ? 0.15f : lv == 0 ? 0.08f : 0.5f, b = levels == 1 ? 0.78f : lv == 0 ? 0.47f : 0.86f;
                    Vector3 l0 = Vector3.Lerp(feet[0], tops[0], a), l1 = Vector3.Lerp(feet[0], tops[0], b);
                    Vector3 r0 = Vector3.Lerp(feet[1], tops[1], a), r1 = Vector3.Lerp(feet[1], tops[1], b);
                    braces.Add(new[] { l0, r1 }); braces.Add(new[] { r0, l1 });
                }
            }
            foreach (var br in braces)
                if (LegHitsTrack(c, k, br[0], br[1], guardSamples) || LegHitsTrainEnvelope(c, br[0], br[1], braceR, true, false)) return false;
            for (int s = 0; s < 2; s++) mb.Tube(0, new[] { feet[s], tops[s] }, postR, 6);
            mb.Tube(0, new[] { capC - side * (halfTop + 0.2f), capC + side * (halfTop + 0.2f) }, 0.12f, 6);
            foreach (var br in braces) mb.Tube(0, br, braceR, 5);
            return true;
        }

        // ------------------------------------------------------------------ light, sky, cameras
        static void SnowRidgeLighting()
        {
            var d = LoadSnowRidge();
            var key = d.lights.FirstOrDefault(l => l.type == "SUN" && l.shadow);
            var sunGo = GameObject.Find("Sun_WarmKey");
            if (key != null && sunGo != null)
            {
                Vector3 dir = V3(key.dir).normalized;
                sunGo.transform.rotation = Quaternion.LookRotation(dir);
                var sun = sunGo.GetComponent<Light>();
                sun.color = Col(key.color);              // peach sunset rim light
                sun.intensity = 1.5f;
                sun.shadowStrength = 0.65f;
            }
            // lavender snow bounce (the Blender scene's second, shadowless sun) as the sky part of the ambient light
            var bounce = d.lights.FirstOrDefault(l => l.type == "SUN" && !l.shadow);
            Color bc = bounce != null ? Col(bounce.color) : new Color(0.77f, 0.83f, 1f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            // (kept pinker than the bounce colour itself: the Blender render's sunlit snow reads blush-white, not lavender)
            RenderSettings.ambientSkyColor = Color.Lerp(bc, new Color(0.94f, 0.84f, 0.92f), 0.6f);
            RenderSettings.ambientEquatorColor = new Color(0.99f, 0.87f, 0.88f);
            RenderSettings.ambientGroundColor = new Color(0.93f, 0.85f, 0.90f);
            // mountain foothill haze, a little warmer toward the peach sunset
            if (d.haze != null && d.haze.color != null) RenderSettings.fogColor = Color.Lerp(Col(d.haze.color), new Color(1.0f, 0.88f, 0.88f), 0.35f);
            RenderSettings.fogDensity = 0.0016f;
            // lavender sky (Blender world ramp, sRGB): peach horizon -> rose -> lavender -> blue-lavender zenith, sun glow low in the north-east
            var sky = Mat("M_Sky");
            SetIf(sky, "_HorizonColor", new Color(1.0f, 0.74f, 0.69f));
            SetIf(sky, "_MidColor", new Color(0.88f, 0.64f, 0.72f));
            SetIf(sky, "_TopColor", new Color(0.58f, 0.52f, 0.78f));
            SetIf(sky, "_BottomColor", new Color(0.96f, 0.82f, 0.84f));
            SetIf(sky, "_HorizonHeight", 0.14f);
            SetIf(sky, "_TopHeight", 0.62f);
            SetIf(sky, "_CloudLit", new Color(1.0f, 0.86f, 0.80f));
            SetIf(sky, "_CloudShade", new Color(0.74f, 0.62f, 0.86f));
            if (key != null && sky.HasProperty("_SunDir"))
            {
                Vector3 toSun = -V3(key.dir); toSun.y = 0.1f;
                sky.SetVector("_SunDir", new Vector4(toSun.x, toSun.y, toSun.z, 0f).normalized);
                sky.SetColor("_SunGlow", new Color(1.0f, 0.70f, 0.52f, 1.6f));
            }
            EditorUtility.SetDirty(sky);
            // the Blender render's AgX view transform washes colour out toward white: a little less saturation and a
            // touch more exposure in the pastel grade get Unity's Neutral tonemapping close to it
            var vol = UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsInactive.Include).FirstOrDefault(v => v.name == "Global_Volume_Pastel");
            if (vol != null && vol.sharedProfile != null && vol.sharedProfile.TryGet(out UnityEngine.Rendering.Universal.ColorAdjustments ca))
            {
                ca.saturation.Override(-16f);
                ca.postExposure.Override(0.12f);
                EditorUtility.SetDirty(vol.sharedProfile);
            }
            Log("  snow ridge light: sun " + (key != null ? V3(key.dir).ToString("F2") : "-") + " peach, ambient lavender bounce, haze fog " + RenderSettings.fogColor);
        }

        static void AddSnowRidgeCameras()
        {
            var d = LoadSnowRidge();
            var root = GameObject.Find("_PreviewCameras");
            if (root == null || d.cameras == null) return;
            int n = 27;
            foreach (var bc in d.cameras)
            {
                string label = bc.name.Contains("valley") ? "PeachSunset_Valley" : bc.name.Contains("entrance") ? "SnowMine_Entrance" : SRSafe(bc.name);
                Vector3 pos = V3(bc.pos), fwd = V3(bc.forward), up = V3(bc.up);
                var cam = Cam(root.transform, "Cam" + n + "_" + label, pos, pos + fwd, bc.vfov, false);
                cam.transform.rotation = Quaternion.LookRotation(fwd, up);
                n++;
            }
            // the ride through the tunnel, looking out of the portal from just inside
            if (coaster != null && srRidgeGrid != null)
            {
                int best = -1;
                for (int i = 0; i < coaster.n; i++)
                {
                    Vector3 p = coaster.P[i];
                    if (SnowRidgeGround(p.x, p.z, float.MaxValue) > p.y + 2f) { best = i; break; }   // first sample under the ridge
                }
                if (best > 0)
                {
                    int i0 = Mathf.Max(0, best - Mathf.RoundToInt(14f / coaster.sp));
                    Vector3 p = coaster.P[i0] + coaster.N[i0] * 2.1f;
                    Vector3 tgt = coaster.P[Mathf.Min(coaster.n - 1, best + Mathf.RoundToInt(6f / coaster.sp))] + Vector3.up * 0.6f;
                    Cam(root.transform, "Cam" + n + "_SnowMine_RideIntoTunnel", p, tgt, 62f, false);
                }
            }
        }
    }
}
