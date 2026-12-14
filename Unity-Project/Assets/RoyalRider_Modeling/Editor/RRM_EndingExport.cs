// export-ending-ref: reference scene for animating the ending in Blender (Play mode, train parked at the castle).
//   RoyalRider_Modeling_Blender/EndingRef/hall.glb     castle party hall area (static, world coordinates)
//   RoyalRider_Modeling_Blender/EndingRef/train.glb    the parked train with giraffes and the seated elephant
//   RoyalRider_Modeling_Blender/EndingRef/friends.glb  the four boss friends (cute forms), each at its own origin
//   RoyalRider_Modeling_Blender/EndingRef/markers.json seats, rider, flames, ring, floor heights (Unity world coords)
// Coordinates: glTF = Unity (x, y, -z), so after Blender's glTF import Blender = (x, z, y) of Unity - the same
// numbers, Unity z becomes Blender y. The camera bridge is not started.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using DigiPhant;
using UnityEditor;
using UnityEngine;
using WinterFairyTale;

namespace RoyalRiderModeling.EditorTools
{
    public static partial class RRM_Tools
    {
        class GlbPart { public string name; public Vector3[] v; public Vector3[] n; public List<int[]> subs = new List<int[]>(); public List<Color> cols = new List<Color>(); public Vector3 offset; }

        static Color BaseColorOf(Material m)
        {
            if (m == null) return Color.gray;
            foreach (var p in new[] { "_BaseColor", "_Color", "_Tint", "_Base" })
                if (m.HasProperty(p)) { var c = m.GetColor(p); return new Color(c.r, c.g, c.b, 1f); }
            return Color.gray;
        }

        // world-baked (or root-relative) mesh of a renderer
        static GlbPart PartOf(Renderer r, Matrix4x4 toSpace, string name)
        {
            Mesh m = null; Matrix4x4 M = toSpace * r.transform.localToWorldMatrix; Mesh tmp = null;
            if (r is SkinnedMeshRenderer smr)
            {
                // useScale:false: with the riders' lossy scale (55) Unity 6.6 bakes world-size vertices already;
                // useScale:true shrinks them 55x (measured: leg 0.47 m vs 0.01 m)
                tmp = new Mesh(); smr.BakeMesh(tmp, false); m = tmp;
                M = toSpace * Matrix4x4.TRS(r.transform.position, r.transform.rotation, Vector3.one);
            }
            else if (r.TryGetComponent<MeshFilter>(out var mf)) m = mf.sharedMesh;
            if (m == null) return null;
            Vector3[] vs; List<int[]> subs = new List<int[]>();
            if (m.isReadable || tmp != null)
            {
                vs = m.vertices;
                for (int s = 0; s < m.subMeshCount; s++) subs.Add(m.GetTriangles(s));
            }
            else
            {
                if (!ReadMesh(m, out vs, out var all)) { if (tmp) UnityEngine.Object.DestroyImmediate(tmp); return null; }
                // submesh split for unreadable meshes: read each submesh range
                subs.Clear();
                using (var arr = Mesh.AcquireReadOnlyMeshData(m))
                {
                    var d = arr[0];
                    for (int s = 0; s < d.subMeshCount; s++)
                    {
                        var idx = new Unity.Collections.NativeArray<int>(d.GetSubMesh(s).indexCount, Unity.Collections.Allocator.Temp);
                        d.GetIndices(idx, s); subs.Add(idx.ToArray()); idx.Dispose();
                    }
                }
            }
            var part = new GlbPart { name = name, v = new Vector3[vs.Length] };
            for (int i = 0; i < vs.Length; i++) part.v[i] = M.MultiplyPoint3x4(vs[i]);
            part.subs = subs;
            var mats = r.sharedMaterials;
            for (int s = 0; s < subs.Count; s++) part.cols.Add(BaseColorOf(s < mats.Length ? mats[s] : null));
            if (tmp) UnityEngine.Object.DestroyImmediate(tmp);
            return part;
        }

        // Minimal glTF writer: one node + mesh per part, flat colours (unlit-looking base colour), Unity -> glTF = (x, y, -z)
        static void WriteGlb(string path, List<GlbPart> parts)
        {
            var bin = new MemoryStream(); var views = new List<string>(); var acc = new List<string>(); var meshes = new List<string>(); var nodes = new List<string>();
            var mats = new List<string>(); var matIdx = new Dictionary<string, int>();
            string F(float x) => x.ToString("0.#####", System.Globalization.CultureInfo.InvariantCulture);
            int View(byte[] data, int target)
            {
                while (bin.Length % 4 != 0) bin.WriteByte(0);
                long off = bin.Length; bin.Write(data, 0, data.Length);
                views.Add($"{{\"buffer\":0,\"byteOffset\":{off},\"byteLength\":{data.Length},\"target\":{target}}}");
                return views.Count - 1;
            }
            int Mat(Color c)
            {
                var l = c.linear; string key = $"{l.r:F3},{l.g:F3},{l.b:F3}";
                if (matIdx.TryGetValue(key, out int i)) return i;
                mats.Add($"{{\"name\":\"ref_{mats.Count}\",\"pbrMetallicRoughness\":{{\"baseColorFactor\":[{F(l.r)},{F(l.g)},{F(l.b)},1],\"metallicFactor\":0,\"roughnessFactor\":0.8}}}}");
                matIdx[key] = mats.Count - 1; return mats.Count - 1;
            }
            foreach (var p in parts)
            {
                var pos = new byte[p.v.Length * 12];
                Vector3 mn = Vector3.positiveInfinity, mx = Vector3.negativeInfinity;
                for (int i = 0; i < p.v.Length; i++)
                {
                    var g = new Vector3(p.v[i].x, p.v[i].y, -p.v[i].z);
                    mn = Vector3.Min(mn, g); mx = Vector3.Max(mx, g);
                    Buffer.BlockCopy(new[] { g.x, g.y, g.z }, 0, pos, i * 12, 12);
                }
                int vp = View(pos, 34962);
                acc.Add($"{{\"bufferView\":{vp},\"componentType\":5126,\"count\":{p.v.Length},\"type\":\"VEC3\",\"min\":[{F(mn.x)},{F(mn.y)},{F(mn.z)}],\"max\":[{F(mx.x)},{F(mx.y)},{F(mx.z)}]}}");
                int ap = acc.Count - 1;
                var prims = new List<string>();
                for (int s = 0; s < p.subs.Count; s++)
                {
                    var tri = p.subs[s]; if (tri.Length < 3) continue;
                    var idx = new byte[tri.Length * 4];
                    for (int i = 0; i + 2 < tri.Length; i += 3) Buffer.BlockCopy(new[] { (uint)tri[i], (uint)tri[i + 2], (uint)tri[i + 1] }, 0, idx, i * 4, 12);
                    int vi = View(idx, 34963);
                    acc.Add($"{{\"bufferView\":{vi},\"componentType\":5125,\"count\":{tri.Length - tri.Length % 3},\"type\":\"SCALAR\"}}");
                    prims.Add($"{{\"attributes\":{{\"POSITION\":{ap}}},\"indices\":{acc.Count - 1},\"material\":{Mat(p.cols[s])}}}");
                }
                if (prims.Count == 0) continue;
                meshes.Add($"{{\"name\":\"{Esc(p.name)}\",\"primitives\":[{string.Join(",", prims)}]}}");
                nodes.Add($"{{\"name\":\"{Esc(p.name)}\",\"mesh\":{meshes.Count - 1}}}");
            }
            while (bin.Length % 4 != 0) bin.WriteByte(0);
            var rootNodes = new List<string>(); for (int i = 0; i < nodes.Count; i++) rootNodes.Add(i.ToString());
            string json = "{\"asset\":{\"version\":\"2.0\",\"generator\":\"RRM_EndingExport\"},\"scene\":0,\"scenes\":[{\"nodes\":[" + string.Join(",", rootNodes) + "]}]," +
                          $"\"nodes\":[{string.Join(",", nodes)}],\"meshes\":[{string.Join(",", meshes)}],\"materials\":[{string.Join(",", mats)}],\"accessors\":[{string.Join(",", acc)}]," +
                          $"\"bufferViews\":[{string.Join(",", views)}],\"buffers\":[{{\"byteLength\":{bin.Length}}}]}}";
            var jb = Encoding.UTF8.GetBytes(json); int pad = (4 - jb.Length % 4) % 4;
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            using (var fs = new FileStream(path, FileMode.Create))
            using (var w = new BinaryWriter(fs))
            {
                w.Write(0x46546C67u); w.Write(2u); w.Write((uint)(12 + 8 + jb.Length + pad + 8 + bin.Length));
                w.Write((uint)(jb.Length + pad)); w.Write(0x4E4F534Au); w.Write(jb); for (int i = 0; i < pad; i++) w.Write((byte)0x20);
                w.Write((uint)bin.Length); w.Write(0x004E4942u); w.Write(bin.ToArray());
            }
        }

        static string Esc(string s) => s.Replace("\\", "/").Replace("\"", "'");

        // ---------------------------------------------------------------------------------------- Play-mode capture
        static int erPhase = -1; static double erT; static float erSavedStart;

        static void StartEndingRefExport()
        {
            var loco = UnityEngine.Object.FindAnyObjectByType<DigiPhantLocomotion>();
            if (loco == null) { Log("FAIL export-ending-ref: no DigiPhantLocomotion"); return; }
            erSavedStart = loco.railStartDistance;
            loco.railStartDistance = loco.railTrack.length - 0.2f;
            var seq = UnityEngine.Object.FindAnyObjectByType<EndingSequence>(); if (seq != null) seq.autoStart = false;
            SuspendCameraBridge();
            erPhase = 0; erT = EditorApplication.timeSinceStartup;
            EditorApplication.update -= EndingRefTick; EditorApplication.update += EndingRefTick;
            EditorApplication.isPlaying = true;
            Log("export-ending-ref: entering Play mode (result in RRM_ENDING_REF.txt)");
        }

        static void EndingRefTick()
        {
            if (erPhase < 0) return;
            if (erPhase == 2)
            {
                if (EditorApplication.isPlaying) return;
                var loco = UnityEngine.Object.FindAnyObjectByType<DigiPhantLocomotion>(); if (loco != null) loco.railStartDistance = erSavedStart;
                var seq = UnityEngine.Object.FindAnyObjectByType<EndingSequence>(); if (seq != null) seq.autoStart = true;
                erPhase = -1; EditorApplication.update -= EndingRefTick; return;
            }
            if (!EditorApplication.isPlaying) { if (EditorApplication.timeSinceStartup - erT > 90) { erPhase = -1; EditorApplication.update -= EndingRefTick; } return; }
            if (EditorApplication.timeSinceStartup - erT < 3.0) return;
            string report;
            try { report = ExportEndingRef(); } catch (Exception e) { report = "FAIL " + e; }
            File.WriteAllText(System.IO.Path.Combine(ProjectDir, "RRM_ENDING_REF.txt"), report);
            erPhase = 2; EditorApplication.isPlaying = false;
        }

        static string ExportEndingRef()
        {
            var sb = new StringBuilder("ending reference export " + DateTime.Now.ToString("HH:mm:ss") + "\n");
            string dir = System.IO.Path.Combine(ProjectDir, "RoyalRider_Modeling_Blender/EndingRef");
            var region = new Bounds(new Vector3(0f, 34f, 177f), new Vector3(17f, 22f, 30f));
            // hall: static renderers in the region
            var hall = new List<GlbPart>(); int hallTris = 0;
            foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>())
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy || IsMoving(r.transform) || !r.bounds.Intersects(region)) continue;
                if (r.sharedMaterial != null && (r.sharedMaterial.shader.name.Contains("Particle") || r.sharedMaterial.shader.name.Contains("Sky"))) continue;
                if (r.bounds.size.magnitude > 400f) continue;
                var p = PartOf(r, Matrix4x4.identity, PathOf(r.transform));
                if (p == null) continue;
                hall.Add(p); foreach (var s in p.subs) hallTris += s.Length / 3;
            }
            WriteGlb(System.IO.Path.Combine(dir, "hall.glb"), hall);
            sb.AppendLine($"  hall.glb: {hall.Count} objects, {hallTris} triangles");
            // train: everything under Elephant Travel that renders, except the hidden helper rigs
            var train = new List<GlbPart>(); int trainTris = 0;
            var tr = GameObject.Find("Elephant Travel");
            if (tr != null)
                foreach (var r in tr.GetComponentsInChildren<Renderer>())
                {
                    if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                    string path = PathOf(r.transform);
                    if (path.Contains("collective puppet") || path.Contains("Seated Elephant Preview") || path.Contains("Six Seat Coaster Car")) continue;
                    var p = PartOf(r, Matrix4x4.identity, path);
                    if (p == null) continue;
                    train.Add(p); foreach (var s in p.subs) trainTris += s.Length / 3;
                }
            WriteGlb(System.IO.Path.Combine(dir, "train.glb"), train);
            sb.AppendLine($"  train.glb: {train.Count} objects, {trainTris} triangles");
            // friends (cute forms) at their own origin, in boss order
            var friends = new List<GlbPart>();
            var director = UnityEngine.Object.FindAnyObjectByType<BossDirector>();
            var markers = new StringBuilder("{\n");
            string Vj(Vector3 v) => $"[{v.x.ToString(System.Globalization.CultureInfo.InvariantCulture)},{v.y.ToString(System.Globalization.CultureInfo.InvariantCulture)},{v.z.ToString(System.Globalization.CultureInfo.InvariantCulture)}]";
            if (director != null)
            {
                var bosses = new List<BossActor>(director.bosses); bosses.Sort((a, b) => a.order.CompareTo(b.order));
                markers.Append("  \"friends\": [\n");
                for (int i = 0; i < bosses.Count; i++)
                {
                    var b = bosses[i]; if (b.cuteForm == null) continue;
                    bool was = b.cuteForm.gameObject.activeSelf; b.cuteForm.gameObject.SetActive(true);
                    var toLocal = b.cuteForm.worldToLocalMatrix;
                    var bb = new Bounds(); bool first = true;
                    foreach (var r in b.cuteForm.GetComponentsInChildren<Renderer>(true))
                    {
                        var p = PartOf(r, toLocal, "Friend_" + b.bossId + "/" + r.name);
                        if (p == null) continue;
                        friends.Add(p);
                        foreach (var v in p.v) { if (first) { bb = new Bounds(v, Vector3.zero); first = false; } else bb.Encapsulate(v); }
                    }
                    b.cuteForm.gameObject.SetActive(was);
                    var seat = i < director.seats.Count ? director.seats[i] : null;
                    markers.Append($"    {{\"id\":\"{b.bossId}\",\"seat\":{Vj(seat ? seat.position : Vector3.zero)},\"seatYaw\":{(seat ? seat.eulerAngles.y : 0f).ToString(System.Globalization.CultureInfo.InvariantCulture)},\"localMin\":{Vj(bb.min)},\"localMax\":{Vj(bb.max)}}}{(i < bosses.Count - 1 ? "," : "")}\n");
                }
                markers.Append("  ],\n");
            }
            WriteGlb(System.IO.Path.Combine(dir, "friends.glb"), friends);
            sb.AppendLine($"  friends.glb: {friends.Count} parts");
            var rider = GameObject.Find("Elephant Travel/Circus Elephant");
            var flame = GameObject.Find("Castle_PartyCandleFlame");
            var seq = UnityEngine.Object.FindAnyObjectByType<EndingSequence>();
            float coachTop = 0f;
            var wct = GameObject.Find("Elephant Travel/Winter Circus Train");
            if (wct != null && rider != null)
                foreach (var r in wct.GetComponentsInChildren<Renderer>())
                    if (r.transform.parent == wct.transform && Vector3.Distance(r.bounds.center, rider.transform.position) < 1.2f) coachTop = Mathf.Max(coachTop, r.bounds.max.y);
            markers.Append($"  \"rider\": {Vj(rider ? rider.transform.position : Vector3.zero)},\n");
            markers.Append($"  \"riderYaw\": {(rider ? rider.transform.eulerAngles.y : 0f).ToString(System.Globalization.CultureInfo.InvariantCulture)},\n");
            markers.Append($"  \"coachTopNearRider\": {coachTop.ToString(System.Globalization.CultureInfo.InvariantCulture)},\n");
            markers.Append($"  \"elephantScale\": 0.55,\n");
            markers.Append($"  \"flames\": {Vj(flame ? flame.transform.position : Vector3.zero)},\n");
            if (seq != null) markers.Append($"  \"ringCentre\": {Vj(seq.ringCentre)},\n  \"ringRadius\": {seq.ringHalfX.ToString(System.Globalization.CultureInfo.InvariantCulture)},\n");
            markers.Append("  \"floors\": {\"platform\": 29.38, \"walkway\": 28.70, \"step1\": 29.09, \"step2\": 29.48, \"hall\": 29.89, \"stepFrontsZ\": [173.45, 173.95, 174.45], \"platformEndZ\": 172.0}\n}\n");
            File.WriteAllText(System.IO.Path.Combine(dir, "markers.json"), markers.ToString());
            sb.AppendLine("  markers.json written");
            return sb.ToString();
        }
    }
}
