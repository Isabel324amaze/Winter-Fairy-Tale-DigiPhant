// Winter Fairy Tale - optional imported castle model (Assets/WinterFairyTale/ExternalModels/castle.fbx).
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace WinterFairyTale.EditorTools
{
    public static partial class WFT_Builder
    {
        const string ExternalCastlePath = Root + "/ExternalModels/castle.fbx";
        const string ExternalCastlePref = "WinterFairyTale.UseExternalCastle";
        /// <summary>Width (metres) the imported castle is scaled to, and its yaw so the entrance faces the stairs.</summary>
        const float ExternalCastleWidth = 52f;
        const float ExternalCastleYaw = 0f;
        static Material ExternalCastleMat;
        /// <summary>World bounds of the placed imported castle (size 0 when the procedural castle is used).</summary>
        static Bounds ExternalCastleBounds;

        /// <summary>Use the imported castle.fbx (when present) instead of the procedural castle. Menu: Tools › Winter Fairy Tale › Castle.</summary>
        public static bool UseExternalCastle
        {
            get { return EditorPrefs.GetBool(ExternalCastlePref, false) && File.Exists(Path.Combine(ProjectRoot, ExternalCastlePath)); }
            set { EditorPrefs.SetBool(ExternalCastlePref, value); }
        }
        const string MCastleFbx = "Tools/Winter Fairy Tale/Castle: Imported FBX";
        const string MCastleProc = "Tools/Winter Fairy Tale/Castle: Procedural";
        [MenuItem(MCastleFbx, false, 40)] static void MenuCastleFbx() { UseExternalCastle = true; MenuBuild(); }
        [MenuItem(MCastleFbx, true)] static bool MenuCastleFbxCheck() { Menu.SetChecked(MCastleFbx, UseExternalCastle); return true; }
        [MenuItem(MCastleProc, false, 41)] static void MenuCastleProc() { UseExternalCastle = false; MenuBuild(); }
        [MenuItem(MCastleProc, true)] static bool MenuCastleProcCheck() { Menu.SetChecked(MCastleProc, !UseExternalCastle); return true; }

        static void EnsureExternalImportSettings()
        {
            var imp = AssetImporter.GetAtPath(ExternalCastlePath) as ModelImporter;
            if (imp == null) return;
            bool dirty = false;
            if (imp.importCameras) { imp.importCameras = false; dirty = true; }   // the file contains a camera
            if (imp.importLights) { imp.importLights = false; dirty = true; }
            if (imp.materialImportMode != ModelImporterMaterialImportMode.None) { imp.materialImportMode = ModelImporterMaterialImportMode.None; dirty = true; }
            if (imp.importAnimation) { imp.importAnimation = false; dirty = true; }
            if (dirty) imp.SaveAndReimport();
        }

        /// <summary>Castle base (platform + grand stairs, kept for the coaster end station) with the imported castle on top.</summary>
        static void BuildExternalCastle(Transform parent)
        {
            EnsureExternalImportSettings();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ExternalCastlePath);
            if (model == null) { Log("  WARN external castle not loaded, using procedural castle"); Place("FairyCastle", parent, new Vector3(CastleC.x, CastleY, CastleC.y), 0f, CastleScale); return; }
            Place("Castle_Base", parent, new Vector3(CastleC.x, CastleY, CastleC.y), 0f, CastleScale);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model, parent);
            go.name = "ImportedCastle";
            go.transform.rotation = Quaternion.Euler(0f, ExternalCastleYaw, 0f);
            go.transform.localScale = Vector3.one;
            go.transform.position = Vector3.zero;
            var rs = go.GetComponentsInChildren<Renderer>();
            Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            float s = ExternalCastleWidth / Mathf.Max(0.001f, Mathf.Max(b.size.x, b.size.z));
            go.transform.localScale = Vector3.one * s;
            b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            float baseTop = CastleY + 9f * CastleScale; // top of the castle base's upper tier
            go.transform.position += new Vector3(CastleC.x - b.center.x, baseTop - b.min.y - 0.3f, CastleC.y - b.center.z);
            foreach (var r in rs)
            {
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = ExternalCastleMat;
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            foreach (var cam in go.GetComponentsInChildren<Camera>()) Object.DestroyImmediate(cam.gameObject);
            b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            ExternalCastleBounds = b;
            if (ExternalCastleMat != null && ExternalCastleMat.HasProperty("_TopStart"))
            {
                // walls stay champagne, spires/roofs blend to rose gold
                ExternalCastleMat.SetFloat("_TopStart", b.min.y + b.size.y * 0.25f);
                ExternalCastleMat.SetFloat("_TopEnd", b.min.y + b.size.y * 0.70f);
                EditorUtility.SetDirty(ExternalCastleMat);
            }
            Log("  imported castle: scale " + s.ToString("F1") + ", size " + b.size.ToString("F0") + ", top y " + b.max.y.ToString("F0"));
        }

        /// <summary>Writes size, orientation, mesh and material info of the imported castle to the build log.</summary>
        public static void InspectExternalCastle()
        {
            var sb = new StringBuilder();
            sb.AppendLine("External castle inspection @ " + System.DateTime.Now);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ExternalCastlePath);
            if (model == null) { sb.AppendLine("  not found / not imported: " + ExternalCastlePath); File.WriteAllText(Path.Combine(ProjectRoot, "WFT_BUILD_LOG.txt"), sb.ToString()); return; }
            var imp = AssetImporter.GetAtPath(ExternalCastlePath) as ModelImporter;
            if (imp != null) sb.AppendLine("  importer: globalScale " + imp.globalScale + ", useFileScale " + imp.useFileScale + ", fileScale " + imp.fileScale + ", bakeAxisConversion " + imp.bakeAxisConversion);
            var go = (GameObject)Object.Instantiate(model);
            go.transform.position = Vector3.zero; go.transform.rotation = Quaternion.identity; go.transform.localScale = Vector3.one;
            var rs = go.GetComponentsInChildren<Renderer>();
            Bounds b = new Bounds(Vector3.zero, Vector3.zero); bool first = true;
            long tris = 0; int meshes = 0;
            var matNames = new System.Collections.Generic.Dictionary<string, int>();
            foreach (var r in rs)
            {
                if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
                var mf = r.GetComponent<MeshFilter>();
                Mesh m = mf != null ? mf.sharedMesh : (r is SkinnedMeshRenderer smr ? smr.sharedMesh : null);
                if (m != null) { meshes++; for (int i = 0; i < m.subMeshCount; i++) tris += m.GetIndexCount(i) / 3; }
                foreach (var mat in r.sharedMaterials)
                {
                    string key = mat == null ? "(none)" : mat.name + " [" + (mat.shader != null ? mat.shader.name : "?") + "] tex:" + (mat.mainTexture != null ? mat.mainTexture.name : "-") + " col:" + (mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor").ToString("F2") : mat.HasProperty("_Color") ? mat.GetColor("_Color").ToString("F2") : "-");
                    matNames[key] = matNames.ContainsKey(key) ? matNames[key] + 1 : 1;
                }
            }
            sb.AppendLine("  renderers " + rs.Length + ", meshes " + meshes + ", triangles " + tris);
            foreach (var r in rs)
            {
                var mf = r.GetComponent<MeshFilter>();
                long t = 0; if (mf != null && mf.sharedMesh != null) for (int i = 0; i < mf.sharedMesh.subMeshCount; i++) t += mf.sharedMesh.GetIndexCount(i) / 3;
                sb.AppendLine("    renderer " + r.name + " (parent " + (r.transform.parent != null ? r.transform.parent.name : "-") + "): tris " + t + ", submeshes " + (mf != null && mf.sharedMesh != null ? mf.sharedMesh.subMeshCount : 0) + ", bounds centre " + r.bounds.center.ToString("F3") + " size " + r.bounds.size.ToString("F3"));
            }
            sb.AppendLine("  bounds centre " + b.center.ToString("F2") + " size " + b.size.ToString("F2") + " min " + b.min.ToString("F2") + " max " + b.max.ToString("F2"));
            sb.AppendLine("  root children: " + go.transform.childCount + ", root rotation in file " + model.transform.rotation.eulerAngles.ToString("F0"));
            int shown = 0;
            foreach (Transform t in go.GetComponentsInChildren<Transform>()) { if (shown++ > 25) break; sb.AppendLine("    node " + t.name + " localPos " + t.localPosition.ToString("F1") + " rot " + t.localEulerAngles.ToString("F0") + " scale " + t.localScale.ToString("F2")); }
            sb.AppendLine("  materials (" + matNames.Count + "):");
            foreach (var kv in matNames) sb.AppendLine("    " + kv.Value + " x " + kv.Key);
            Object.DestroyImmediate(go);
            File.WriteAllText(Path.Combine(ProjectRoot, "WFT_BUILD_LOG.txt"), sb.ToString());
        }
    }
}
