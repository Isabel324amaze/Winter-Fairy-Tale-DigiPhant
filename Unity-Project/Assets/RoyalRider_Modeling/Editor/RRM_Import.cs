// Blender -> Unity for the water vending machines (the .blend is the master copy).
// Blender writes Assets/RoyalRider_Modeling/Models/WaterVendingMachines.fbx + _materials.json (export_unity.py).
// "import" here: FBX importer settings, materials remapped by name to Unity materials (colours from the
// Blender table; glow and the front glass keep their tuned Unity values), prefabs rebuilt from the FBX parts,
// then the machines are re-placed beside the Boss 2/3/4 stops with the usual clearance checks.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace RoyalRiderModeling.EditorTools
{
    public static partial class RRM_Tools
    {
        const string FbxPath = Root + "/Models/WaterVendingMachines.fbx";
        const string FbxMatTable = Root + "/Models/WaterVendingMachines_materials.json";

        class BlenderMat { public Color color; public float alpha, roughness, metallic; }

        static Dictionary<string, BlenderMat> ReadMatTable()
        {
            var res = new Dictionary<string, BlenderMat>();
            string json = File.ReadAllText(System.IO.Path.Combine(ProjectDir, FbxMatTable));
            float N(string s) => float.Parse(s, CultureInfo.InvariantCulture);
            foreach (Match m in Regex.Matches(json, "\"(M_[^\"]+)\":\\s*\\{([^}]*)\\}"))
            {
                string body = m.Groups[2].Value;
                var c = Regex.Match(body, "\"color\":\\s*\\[\\s*([-\\d.e]+),\\s*([-\\d.e]+),\\s*([-\\d.e]+)");
                float Get(string key) { var g = Regex.Match(body, "\"" + key + "\":\\s*([-\\d.e]+)"); return g.Success ? N(g.Groups[1].Value) : 0f; }
                res[m.Groups[1].Value] = new BlenderMat
                {
                    color = new Color(N(c.Groups[1].Value), N(c.Groups[2].Value), N(c.Groups[3].Value)),
                    alpha = Get("alpha"), roughness = Get("roughness"), metallic = Get("metallic")
                };
            }
            return res;
        }

        // Unity material for a Blender material name.
        static Material UnityMatFor(string name, BlenderMat b)
        {
            string path = VmMatDir + "/" + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (name.StartsWith("M_VM_Glow"))
                return existing != null ? existing : GlowMat(name, b.color * 1.7f);       // keep the tuned HDR glow
            if (name == "M_VM_Glass")
                return existing != null ? existing : GlassMat(name, new Color(0.88f, 1f, 0.97f, 0.08f));
            if (name.StartsWith("M_VM_Bucket"))
            {
                // translucent jelly plastic in the bucket colour; drawn after the water inside it
                var m = GlassMat(name, new Color(b.color.r, b.color.g, b.color.b, 0.40f));
                m.SetColor("_EdgeColor", Color.Lerp(b.color, Color.white, 0.6f));
                m.SetFloat("_Fresnel", 2.6f);
                m.SetFloat("_Rainbow", 0.12f);
                m.renderQueue = 3002;
                return m;
            }
            if (name == "M_VM_Water")
            {
                // clear, colourless water: only its surface and edges catch the light
                var m = GlassMat(name, new Color(1f, 1f, 1f, 0.07f));
                m.SetColor("_EdgeColor", Color.white);
                m.SetFloat("_Fresnel", 3.5f);
                m.SetFloat("_Rainbow", 0f);
                m.renderQueue = 3000;
                return m;
            }
            if (name == "M_VM_WaterLine")
            {
                var m = GlassMat(name, new Color(1f, 1f, 1f, 0.55f));
                m.SetFloat("_Rainbow", 0f);
                m.renderQueue = 3001;
                return m;
            }
            // opaque satin: colour comes from Blender, the tuned sheen / coat stay if the material exists
            if (existing != null && existing.shader != null && existing.shader.name.Contains("SoftSatin"))
            {
                existing.SetColor("_BaseColor", b.color);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            return Satin(name, b.color, Mathf.Clamp01(1.1f - b.roughness), b.metallic, 0.5f, 0.6f);
        }

        static void ImportFromBlender()
        {
            if (!File.Exists(System.IO.Path.Combine(ProjectDir, FbxPath))) { Log("FAIL import: " + FbxPath + " not found (run export_unity.py in Blender)"); return; }
            var table = ReadMatTable();
            AssetDatabase.ImportAsset(FbxPath, ImportAssetOptions.ForceUpdate);
            var imp = (ModelImporter)AssetImporter.GetAtPath(FbxPath);
            imp.isReadable = true;                       // the clearance checks read the triangles
            imp.importCameras = false; imp.importLights = false; imp.importVisibility = false;
            imp.animationType = ModelImporterAnimationType.None; imp.importAnimation = false;
            imp.importNormals = ModelImporterNormals.Import;
            imp.importBlendShapes = false;
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            imp.globalScale = 1f; imp.useFileScale = true;
            int mapped = 0;
            foreach (var kv in table)
            {
                var um = UnityMatFor(kv.Key, kv.Value);
                imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), um);
                mapped++;
            }
            AssetDatabase.SaveAssets();
            imp.SaveAndReimport();
            Log($"import: {FbxPath}, {mapped} materials remapped by name (colours from Blender)");

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            foreach (var th in Themes)
            {
                Transform src = FindDeep(model.transform, "WaterVendingMachine_" + th.label);
                if (src == null) { Log("FAIL import: no WaterVendingMachine_" + th.label + " in the FBX"); continue; }
                var root = new GameObject("WaterVendingMachine_" + th.label);
                var mdl = UnityEngine.Object.Instantiate(src.gameObject, root.transform);
                mdl.name = "Model";
                mdl.transform.localPosition = Vector3.zero;
                // orientation / scale check against the known layout: front glass at +z, coin column at -x, ~2.4 m tall
                var glass = FindRenderer(mdl, "_Glass"); var body = FindRenderer(mdl, "_Body");
                if (glass == null || body == null) { Log("FAIL import: missing _Glass or _Body in " + th.label); UnityEngine.Object.DestroyImmediate(root); continue; }
                float h = body.bounds.size.y;
                if (h > 20f) { mdl.transform.localScale *= 0.01f; Log("  import " + th.label + ": FBX came in at 100x, scaled by 0.01"); }
                if (glass.bounds.center.z < body.bounds.center.z) { mdl.transform.localRotation = Quaternion.Euler(0, 180, 0) * mdl.transform.localRotation; Log("  import " + th.label + ": turned 180 degrees so the glass faces +Z"); }
                bool mirrored = glass.bounds.center.x < body.bounds.center.x;   // glass sits left of centre (+x) in the original layout
                var bb = new Bounds(root.transform.position, Vector3.zero);
                var parts = new List<string>();
                var lod0 = new List<Renderer>(); var lod1 = new List<Renderer>();
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
                {
                    bb.Encapsulate(r.bounds);
                    string n = r.name;
                    bool isBody = n.EndsWith("_Body");
                    r.shadowCastingMode = isBody ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    r.receiveShadows = isBody;    // the lit display case does not take the machine's own shadow
                    lod0.Add(r);
                    if (isBody || n.EndsWith("_Interior") || n.EndsWith("_Shelves") || n.EndsWith("_Glass") || n.EndsWith("_Glow")) lod1.Add(r);
                    parts.Add(n.Substring(n.IndexOf('_') + 1));
                }
                var lod = root.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(0.08f, lod0.ToArray()), new LOD(0.012f, lod1.ToArray()) });
                lod.RecalculateBounds();
                string prefabPath = PrefabDir + "/WaterVendingMachine_" + th.label + ".prefab";
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                UnityEngine.Object.DestroyImmediate(root);
                Log($"  prefab {prefabPath} from Blender: parts [{string.Join(", ", parts)}], size {V(bb.size)}{(mirrored ? " WARN mirrored (coin column on the wrong side)" : "")}");
            }
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t) { var r = FindDeep(c, name); if (r != null) return r; }
            return null;
        }

        static Renderer FindRenderer(GameObject go, string suffix)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>()) if (r.name.EndsWith(suffix)) return r;
            return null;
        }

        // machine bounds in prefab space (all child transforms applied)
        static Bounds PrefabBounds(GameObject prefab)
        {
            var tmp = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            tmp.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var b = new Bounds(Vector3.zero, Vector3.zero); bool first = true;
            foreach (var r in tmp.GetComponentsInChildren<Renderer>())
            {
                if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
            }
            UnityEngine.Object.DestroyImmediate(tmp);
            return b;
        }

        // re-place the current prefabs (no regeneration)
        static void PlaceVending()
        {
            var t = Track();
            if (t == null) { Log("FAIL place: no CoasterTrack in the scene"); return; }
            var old = GameObject.Find(SceneRootName);
            if (old != null) UnityEngine.Object.DestroyImmediate(old);
            var root = new GameObject(SceneRootName);
            foreach (var th in Themes)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/WaterVendingMachine_" + th.label + ".prefab");
                if (prefab == null) { Log("FAIL place: missing prefab " + th.label); continue; }
                Place(t, th, prefab, root.transform);
            }
            EditorSceneManager.MarkSceneDirty(root.scene);
            EditorSceneManager.SaveScene(root.scene);
            Log("scene saved: " + root.scene.path);
        }
    }
}
