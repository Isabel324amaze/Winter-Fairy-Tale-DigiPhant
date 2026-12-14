// Exports the three water vending machine prefabs into ONE binary glTF (.glb) for Blender:
//   <project>/RoyalRider_Modeling_Blender/WaterVendingMachines.glb   (outside Assets/, so Unity does not import it)
// The machines stand in a row (Candle, Ghost, Giant), glass fronts toward Blender's Front view (-Y).
// Materials are approximated as glTF PBR: SoftSatin -> base colour / metallic / roughness / clearcoat,
// WFT Glass -> transmission, URP Unlit glow -> emission with KHR_materials_emissive_strength.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace RoyalRiderModeling.EditorTools
{
    public static partial class RRM_Tools
    {
        public static string BlenderDir => System.IO.Path.Combine(ProjectDir, "RoyalRider_Modeling_Blender");

        static void ExportGlb()
        {
            Directory.CreateDirectory(BlenderDir);
            string outPath = System.IO.Path.Combine(BlenderDir, "WaterVendingMachines.glb");
            var bin = new MemoryStream();
            var bufferViews = new List<string>();
            var accessors = new List<string>();
            var meshes = new List<string>();
            var nodes = new List<string>();
            var rootNodes = new List<int>();
            var materials = new List<string>();
            var matIndex = new Dictionary<Material, int>();
            bool usesClearcoat = false, usesTransmission = false, usesEmissive = false;
            string F(float v) => v.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture);
            string Lin(Color c) { var l = c.linear; return $"[{F(l.r)},{F(l.g)},{F(l.b)}"; }

            int AddView(byte[] data, int target)
            {
                while (bin.Length % 4 != 0) bin.WriteByte(0);
                long off = bin.Length;
                bin.Write(data, 0, data.Length);
                bufferViews.Add($"{{\"buffer\":0,\"byteOffset\":{off},\"byteLength\":{data.Length},\"target\":{target}}}");
                return bufferViews.Count - 1;
            }

            int MatOf(Material m)
            {
                if (m == null) return -1;
                if (matIndex.TryGetValue(m, out int idx)) return idx;
                string sh = m.shader != null ? m.shader.name : "";
                var sb = new StringBuilder($"{{\"name\":\"{m.name}\",");
                if (sh.Contains("Unlit"))
                {
                    // glow: emissive colour, strength from the HDR intensity
                    Color c = m.GetColor("_BaseColor");
                    float mx = Mathf.Max(0.001f, Mathf.Max(c.r, Mathf.Max(c.g, c.b)));
                    var n = new Color(c.r / mx, c.g / mx, c.b / mx);
                    sb.Append($"\"pbrMetallicRoughness\":{{\"baseColorFactor\":{Lin(n)},1],\"metallicFactor\":0,\"roughnessFactor\":0.5}},");
                    sb.Append($"\"emissiveFactor\":{Lin(n)}],\"extensions\":{{\"KHR_materials_emissive_strength\":{{\"emissiveStrength\":{F(mx * 2.5f)}}}}}");
                    usesEmissive = true;
                }
                else if (sh.Contains("Glass"))
                {
                    Color c = m.GetColor("_Tint");
                    sb.Append($"\"pbrMetallicRoughness\":{{\"baseColorFactor\":{Lin(c)},1],\"metallicFactor\":0,\"roughnessFactor\":0.04}},");
                    sb.Append("\"extensions\":{\"KHR_materials_transmission\":{\"transmissionFactor\":1.0}},\"doubleSided\":true");
                    usesTransmission = true;
                }
                else
                {
                    Color c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
                    float sheen = m.HasProperty("_Sheen") ? m.GetFloat("_Sheen") : 0.3f;
                    float metal = m.HasProperty("_Metal") ? m.GetFloat("_Metal") : 0f;
                    float coat = m.HasProperty("_Coat") ? m.GetFloat("_Coat") : 0f;
                    float rough = Mathf.Clamp(0.75f - 0.45f * sheen, 0.15f, 0.9f);
                    sb.Append($"\"pbrMetallicRoughness\":{{\"baseColorFactor\":{Lin(c)},1],\"metallicFactor\":{F(metal * 0.8f)},\"roughnessFactor\":{F(rough)}}}");
                    if (coat > 0.05f)
                    {
                        sb.Append($",\"extensions\":{{\"KHR_materials_clearcoat\":{{\"clearcoatFactor\":{F(coat * 0.6f)},\"clearcoatRoughnessFactor\":0.12}}}}");
                        usesClearcoat = true;
                    }
                }
                sb.Append("}");
                materials.Add(sb.ToString());
                matIndex[m] = materials.Count - 1;
                return materials.Count - 1;
            }

            // Unity (left-handed, glass toward +Z) -> glTF (right-handed): mirror X. Combined with glTF's -Z forward
            // this turns the machines so their glass faces Blender's Front view; the mirror needs flipped winding.
            Vector3 Conv(Vector3 v) => new Vector3(-v.x, v.y, v.z);

            int AddMesh(string name, Mesh mesh, Material[] mats, Matrix4x4 local)
            {
                var vs = mesh.vertices; var ns = mesh.normals;
                var pos = new byte[vs.Length * 12]; var nor = new byte[vs.Length * 12];
                Vector3 mn = Vector3.positiveInfinity, mx = Vector3.negativeInfinity;
                var nm = local.inverse.transpose;
                for (int i = 0; i < vs.Length; i++)
                {
                    var p = Conv(local.MultiplyPoint3x4(vs[i]));
                    var n = Conv(nm.MultiplyVector(ns.Length == vs.Length ? ns[i] : Vector3.up).normalized);
                    mn = Vector3.Min(mn, p); mx = Vector3.Max(mx, p);
                    Buffer.BlockCopy(new[] { p.x, p.y, p.z }, 0, pos, i * 12, 12);
                    Buffer.BlockCopy(new[] { n.x, n.y, n.z }, 0, nor, i * 12, 12);
                }
                int vp = AddView(pos, 34962), vn = AddView(nor, 34962);
                accessors.Add($"{{\"bufferView\":{vp},\"componentType\":5126,\"count\":{vs.Length},\"type\":\"VEC3\",\"min\":[{F(mn.x)},{F(mn.y)},{F(mn.z)}],\"max\":[{F(mx.x)},{F(mx.y)},{F(mx.z)}]}}");
                int ap = accessors.Count - 1;
                accessors.Add($"{{\"bufferView\":{vn},\"componentType\":5126,\"count\":{vs.Length},\"type\":\"VEC3\"}}");
                int an = accessors.Count - 1;
                var prims = new List<string>();
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    var tri = mesh.GetTriangles(s);
                    if (tri.Length == 0) continue;
                    var idx = new byte[tri.Length * 4];
                    for (int i = 0; i < tri.Length; i += 3)
                    {
                        // flipped winding (mirror)
                        Buffer.BlockCopy(new[] { (uint)tri[i], (uint)tri[i + 2], (uint)tri[i + 1] }, 0, idx, i * 4, 12);
                    }
                    int vi = AddView(idx, 34963);
                    accessors.Add($"{{\"bufferView\":{vi},\"componentType\":5125,\"count\":{tri.Length},\"type\":\"SCALAR\"}}");
                    int mat = MatOf(s < mats.Length ? mats[s] : null);
                    prims.Add($"{{\"attributes\":{{\"POSITION\":{ap},\"NORMAL\":{an}}},\"indices\":{accessors.Count - 1}" + (mat >= 0 ? $",\"material\":{mat}" : "") + "}");
                }
                meshes.Add($"{{\"name\":\"{name}\",\"primitives\":[{string.Join(",", prims)}]}}");
                return meshes.Count - 1;
            }

            float spacing = 1.9f;
            int count = 0, tris = 0;
            for (int k = 0; k < Themes.Length; k++)
            {
                var th = Themes[k];
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/WaterVendingMachine_" + th.label + ".prefab");
                if (prefab == null) { Log("FAIL export: missing prefab for " + th.label); continue; }
                var children = new List<int>();
                foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>())
                {
                    var r = mf.GetComponent<MeshRenderer>();
                    var local = prefab.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                    int mi = AddMesh("VM_" + th.label + "_" + mf.name, mf.sharedMesh, r.sharedMaterials, local);
                    for (int s = 0; s < mf.sharedMesh.subMeshCount; s++) tris += mf.sharedMesh.GetTriangles(s).Length / 3;
                    nodes.Add($"{{\"name\":\"{th.label}_{mf.name}\",\"mesh\":{mi}}}");
                    children.Add(nodes.Count - 1);
                }
                // row along X, Candle on the left as seen from the Front view
                float x = (k - (Themes.Length - 1) * 0.5f) * spacing;
                nodes.Add($"{{\"name\":\"WaterVendingMachine_{th.label}\",\"translation\":[{F(x)},0,0],\"children\":[{string.Join(",", children)}]}}");
                rootNodes.Add(nodes.Count - 1);
                count++;
            }

            var ext = new List<string>();
            if (usesClearcoat) ext.Add("\"KHR_materials_clearcoat\"");
            if (usesTransmission) ext.Add("\"KHR_materials_transmission\"");
            if (usesEmissive) ext.Add("\"KHR_materials_emissive_strength\"");
            while (bin.Length % 4 != 0) bin.WriteByte(0);
            string json = "{\"asset\":{\"version\":\"2.0\",\"generator\":\"RoyalRider_Modeling RRM_Export\"}," +
                          (ext.Count > 0 ? $"\"extensionsUsed\":[{string.Join(",", ext)}]," : "") +
                          $"\"scene\":0,\"scenes\":[{{\"name\":\"WaterVendingMachines\",\"nodes\":[{string.Join(",", rootNodes)}]}}]," +
                          $"\"nodes\":[{string.Join(",", nodes)}],\"meshes\":[{string.Join(",", meshes)}],\"materials\":[{string.Join(",", materials)}]," +
                          $"\"accessors\":[{string.Join(",", accessors)}],\"bufferViews\":[{string.Join(",", bufferViews)}],\"buffers\":[{{\"byteLength\":{bin.Length}}}]}}";
            var jb = Encoding.UTF8.GetBytes(json);
            int jpad = (4 - jb.Length % 4) % 4;
            using (var fs = new FileStream(outPath, FileMode.Create))
            using (var w = new BinaryWriter(fs))
            {
                int total = 12 + 8 + jb.Length + jpad + 8 + (int)bin.Length;
                w.Write(0x46546C67u); w.Write(2u); w.Write((uint)total);
                w.Write((uint)(jb.Length + jpad)); w.Write(0x4E4F534Au); w.Write(jb); for (int i = 0; i < jpad; i++) w.Write((byte)0x20);
                w.Write((uint)bin.Length); w.Write(0x004E4942u); w.Write(bin.ToArray());
            }
            Log($"export: {count} machines, {meshes.Count} meshes, {materials.Count} materials, {tris} triangles -> {outPath} ({new FileInfo(outPath).Length / 1024} KB)");
        }
    }
}
