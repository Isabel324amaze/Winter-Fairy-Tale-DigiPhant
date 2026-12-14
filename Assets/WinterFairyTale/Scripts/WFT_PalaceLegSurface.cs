using System.Collections.Generic;
using UnityEngine;

namespace WinterFairyTale
{
    // The standing plush pads are driven from the native seated bind. Between
    // the hip and the sole, skinning is exact for vertex positions, but blending
    // the two bind-space normals introduces moving bands. Recover the normals
    // of the actual posed cloth, including the soft-knee morph, each sample.
    internal sealed class WFT_PalaceLegSurface
    {
        readonly SkinnedMeshRenderer skin;
        readonly Mesh surface;
        readonly List<Vector3> vertices;
        readonly Vector3[] normalSums, normals;
        readonly int[] group, triangles;
        public Vector3 Sole { get; private set; }

        public WFT_PalaceLegSurface(SkinnedMeshRenderer source, Material felt)
        {
            skin = source;
            var mesh = source.sharedMesh;
            int count = mesh.vertexCount;
            vertices = new List<Vector3>(count);
            group = new int[count];
            var shared = new Dictionary<Vector3, int>();
            // FBX duplicates positions at the woven UV seam. The shading is
            // continuous across that seam while the UVs remain independent.
            var bindVertices = mesh.vertices;
            for (int i = 0; i < count; ++i)
            {
                if (!shared.TryGetValue(bindVertices[i], out int index))
                {
                    index = shared.Count;
                    shared.Add(bindVertices[i], index);
                }
                group[i] = index;
            }
            normalSums = new Vector3[shared.Count];
            normals = new Vector3[count];
            triangles = mesh.triangles;
            surface = new Mesh { name = source.name + " posed felt" };
            surface.MarkDynamic();

            var host = new GameObject("Posed felt surface");
            host.layer = source.gameObject.layer;
            host.transform.SetParent(source.transform, false);
            host.AddComponent<MeshFilter>().sharedMesh = surface;
            var renderer = host.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = felt ? felt : source.sharedMaterial;
            renderer.shadowCastingMode = source.shadowCastingMode;
            renderer.receiveShadows = source.receiveShadows;
            renderer.lightProbeUsage = source.lightProbeUsage;
            renderer.reflectionProbeUsage = source.reflectionProbeUsage;
            renderer.renderingLayerMask = source.renderingLayerMask;
            source.forceRenderingOff = true;
        }

        public void Sample()
        {
            skin.BakeMesh(surface, true);
            surface.GetVertices(vertices);
            System.Array.Clear(normalSums, 0, normalSums.Length);
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                var normal = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
                normalSums[group[a]] += normal;
                normalSums[group[b]] += normal;
                normalSums[group[c]] += normal;
            }
            for (int i = 0; i < normalSums.Length; ++i)
                normalSums[i].Normalize();
            var localToWorld = skin.localToWorldMatrix;
            var vertical = new Vector3(localToWorld.m10, localToWorld.m11, localToWorld.m12);
            float bottom = float.PositiveInfinity;
            for (int i = 0; i < normals.Length; ++i)
            {
                normals[i] = normalSums[group[i]];
                bottom = Mathf.Min(bottom, Vector3.Dot(vertical, vertices[i]));
            }
            // Locate the actual bearing patch, including a foot just rolling off
            // the edge. The toe bone sits inside the padding and turns with the leg.
            float total = 0f;
            Vector3 patch = Vector3.zero;
            foreach (var v in vertices)
            {
                float w = Mathf.Clamp01(1f - (Vector3.Dot(vertical, v) - bottom) / .015f);
                patch += w * v;
                total += w;
            }
            var centre = localToWorld.MultiplyPoint3x4(patch / total);
            Sole = new Vector3(centre.x, bottom + localToWorld.m13, centre.z);
            surface.normals = normals;
        }

        public void Dispose()
        {
            if (skin) skin.forceRenderingOff = false;
            if (surface) Object.Destroy(surface);
        }
    }
}
