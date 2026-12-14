// Winter Fairy Tale - low-poly audit: which meshes in the team's game scene are curved surfaces built with too few faces,
// so their facets show (a balloon that reads as a polygon, a candle that reads as a hexagon prism).
//   Unity -batchmode -projectPath . -executeMethod WinterFairyTale.EditorTools.WFT_LowPolyAudit.RunAndQuit -quit
// Writes WFT_LOWPOLY_AUDIT.txt (tab separated, worst first). Changes nothing.
//
// For every mesh used by an active MeshRenderer / SkinnedMeshRenderer in WinterFairyTale_RoyalRider_Modeling.unity:
//   * vertices are welded by position, and for every edge shared by two triangles the angle between their face normals
//     (the dihedral) is measured;
//   * edges sharper than 70 deg are treated as intended corners (a box, a step) and left out; edges under 2 deg are flat;
//   * "facet" = the area-weighted mean dihedral of the remaining, curved edges. A sphere of N segments has about 360/N:
//     12 segments = 30 deg (clearly faceted), 24 = 15 deg (just visible up close), 48 = 7.5 deg (smooth).
//   * "smooth normals" = whether the mesh shares normals across those edges (smooth shading hides facets inside the
//     silhouette, flat shading shows every face: the deliberately faceted 'low-poly look' models are flat shaded).
// A mesh is listed when its facet angle is >= 14 deg over at least 25 % of its surface. Size = the largest world extent of
// its biggest instance (a big faceted balloon matters more than a faceted rivet).
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace WinterFairyTale.EditorTools
{
    public static class WFT_LowPolyAudit
    {
        const string Scene = "Assets/WinterFairyTale/Scenes/WinterFairyTale_RoyalRider_Modeling.unity";
        const string Out = "WFT_LOWPOLY_AUDIT.txt";

        class Stat { public Mesh mesh; public int tris; public float facet, curvedShare, sagMm; public bool smooth; public float size, scale; public int uses; public string example; }

        [MenuItem("Tools/Winter Fairy Tale/Audit: low-poly meshes")]
        public static void Run() { Audit(); }

        public static void RunAndQuit()
        {
            try { Audit(); }
            catch (System.Exception e) { File.WriteAllText(Out, "FAILED " + e); }
            EditorApplication.Exit(0);
        }

        static void Audit()
        {
            EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
            var stats = new Dictionary<Mesh, Stat>();
            // inactive objects too: the ending's party props and the level stages are switched on at run time
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
                Mesh m = null;
                if (r is MeshRenderer) { var f = r.GetComponent<MeshFilter>(); m = f ? f.sharedMesh : null; }
                else if (r is SkinnedMeshRenderer s) m = s.sharedMesh;
                if (m == null || m.vertexCount < 3) continue;
                if (!stats.TryGetValue(m, out var st)) { st = Measure(m); if (st == null) continue; stats[m] = st; }
                st.uses++;
                float size = r.bounds.size.magnitude;
                if (size > st.size) { st.size = size; st.example = Path(r.transform); st.scale = r.transform.lossyScale.magnitude / 1.7320508f; }
            }
            // LOD1/LOD2 are meant to be coarse (seen from far): only LOD0 or meshes without LODs. The visible error is the
            // sagitta (how far the flat facets sit from the curve they stand for), in world millimetres.
            var flagged = stats.Values.Where(s => !System.Text.RegularExpressions.Regex.IsMatch(s.mesh.name, "_LOD[1-9]$") &&
                                                  s.curvedShare >= 0.2f && s.sagMm * Mathf.Max(0.01f, s.scale) >= 6f && s.size >= 0.1f)
                                      .OrderByDescending(s => s.sagMm * s.scale).ToList();
            var sb = new StringBuilder();
            sb.AppendLine("low-poly audit " + System.DateTime.Now + ", scene " + Scene + ", " + stats.Count + " meshes measured, " + flagged.Count + " flagged");
            sb.AppendLine("sag_mm\tfacet_deg\tcurved_share\tshading\ttris\tsize_m\tuses\tasset\tmesh\texample_object");
            foreach (var s in flagged)
                sb.AppendLine((s.sagMm * s.scale).ToString("F1") + "\t" + s.facet.ToString("F1") + "\t" + s.curvedShare.ToString("F2") + "\t" + (s.smooth ? "smooth" : "flat") + "\t" + s.tris + "\t" +
                              s.size.ToString("F2") + "\t" + s.uses + "\t" + AssetDatabase.GetAssetPath(s.mesh) + "\t" + s.mesh.name + "\t" + s.example);
            File.WriteAllText(Out, sb.ToString());
            Debug.Log("[WFT low-poly audit] " + flagged.Count + " flagged of " + stats.Count + " -> " + Out);
        }

        static Stat Measure(Mesh m)
        {
            Vector3[] v; Vector3[] n; int[] t;
            try { v = m.vertices; n = m.normals; t = m.triangles; } catch { return null; }
            if (t.Length < 3) return null;
            // weld by position (1 mm)
            var key = new Dictionary<Vector3Int, int>(); var weld = new int[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                var k = new Vector3Int(Mathf.RoundToInt(v[i].x * 1000f), Mathf.RoundToInt(v[i].y * 1000f), Mathf.RoundToInt(v[i].z * 1000f));
                if (!key.TryGetValue(k, out int w)) { w = key.Count; key[k] = w; }
                weld[i] = w;
            }
            int nt = t.Length / 3;
            var fn = new Vector3[nt]; var area = new float[nt];
            for (int i = 0; i < nt; i++)
            {
                var c = Vector3.Cross(v[t[3 * i + 1]] - v[t[3 * i]], v[t[3 * i + 2]] - v[t[3 * i]]);
                area[i] = c.magnitude * 0.5f; fn[i] = area[i] > 1e-12f ? c.normalized : Vector3.zero;
            }
            var edges = new Dictionary<long, (int tri, int va, int vb)>();
            float curvedW = 0, curvedSum = 0, totalW = 0, sagSum = 0; int smoothEdges = 0, curvedEdges = 0;
            for (int i = 0; i < nt; i++)
            {
                if (area[i] <= 1e-12f) continue;
                totalW += area[i];
                for (int e = 0; e < 3; e++)
                {
                    int ia = t[3 * i + e], ib = t[3 * i + (e + 1) % 3];
                    int a = weld[ia], b = weld[ib]; if (a == b) continue;
                    long k = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (edges.TryGetValue(k, out var other))
                    {
                        float ang = Vector3.Angle(fn[i], fn[other.tri]);
                        if (ang > 2f && ang < 70f)
                        {
                            float w = area[i] + area[other.tri];
                            curvedSum += ang * w; curvedW += w; curvedEdges++;
                            // sagitta of a facet across this edge: s = c/2 * tan(theta/4), c = the narrower triangle's
                            // height over the edge (the facet's width across the curve)
                            float el = Vector3.Distance(v[ia], v[ib]);
                            float c = el > 1e-6f ? Mathf.Min(2f * area[i] / el, 2f * area[other.tri] / el) : 0f;
                            sagSum += 0.5f * c * Mathf.Tan(ang * Mathf.Deg2Rad * 0.25f) * w;
                            // shared normal across the edge = smooth shading
                            if (n != null && n.Length == v.Length && Vector3.Angle(n[ia], n[weld[other.va] == a ? other.va : other.vb]) < 1f) smoothEdges++;
                        }
                        edges.Remove(k);
                    }
                    else edges[k] = (i, ia, ib);
                }
            }
            if (totalW <= 0) return null;
            return new Stat
            {
                mesh = m, tris = nt,
                facet = curvedW > 0 ? curvedSum / curvedW : 0f,
                curvedShare = Mathf.Clamp01(curvedW / (2f * totalW)),
                sagMm = curvedW > 0 ? sagSum / curvedW * 1000f : 0f,
                smooth = curvedEdges > 0 && smoothEdges > curvedEdges / 2
            };
        }

        static string Path(Transform t)
        {
            var s = t.name;
            while (t.parent != null) { t = t.parent; s = t.name + "/" + s; }
            return s;
        }
    }
}
