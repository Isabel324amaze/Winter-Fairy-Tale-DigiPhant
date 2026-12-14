// Contact shadows use the same window positions as the villa lighting.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace WinterFairyTale
{
    sealed class WFT_StairLight : IDisposable
    {
        readonly Transform left, right, hips;
        readonly Mesh mesh;
        readonly Material material;
        readonly GameObject receiver;

        static readonly int LeftFoot = Shader.PropertyToID("_LeftFoot");
        static readonly int RightFoot = Shader.PropertyToID("_RightFoot");
        static readonly int Hips = Shader.PropertyToID("_StairHips");
        static readonly int Window = Shader.PropertyToID("_StairWindow");
        static readonly int Strength = Shader.PropertyToID("_StairWeight");
        static readonly Vector3 soleOffset = new Vector3(0f, .031f, .061f);
        public WFT_StairLight(Transform owner, Transform leftToe, Transform rightToe, Transform pelvis, Camera view)
        {
            left = leftToe;
            right = rightToe;
            hips = pelvis;
            var room = GameObject.Find("PalaceHouse_Interior");
            var source = room ? room.GetComponentInChildren<MeshFilter>() : null;
            var surface = source ? source.GetComponent<MeshRenderer>() : null;
            var contact = Resources.Load<Shader>("Cutscenes/StairContact");
            if (!source || !source.sharedMesh || !surface || !contact || !contact.isSupported || !left || !right || !hips) return;
            var parts = new List<CombineInstance>();
            var mats = surface.sharedMaterials;
            for (int i = 0; i < mats.Length && i < source.sharedMesh.subMeshCount; i++)
            {
                if (!mats[i]) continue;
                string n = mats[i].name;
                if (n == "M_In_Carpet" || n == "M_In_Trim" || n == "M_In_Terrazzo" || n.StartsWith("M_In_RB", StringComparison.Ordinal))
                    parts.Add(new CombineInstance { mesh = source.sharedMesh, subMeshIndex = i, transform = source.transform.localToWorldMatrix });
            }
            if (parts.Count == 0) return;
            mesh = new Mesh { name = "Stair shadow receivers", indexFormat = IndexFormat.UInt32 };
            mesh.CombineMeshes(parts.ToArray(), true, true);
            material = new Material(contact);
            receiver = new GameObject("Window shadow on villa stair and runner", typeof(MeshFilter), typeof(MeshRenderer));
            receiver.transform.SetParent(owner, true);
            receiver.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = receiver.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sharedMaterial = material;
        }

        public void Sample(List<WFT_PalaceLegSurface> pads)
        {
            if (!material) return;
            material.SetVector(LeftFoot, pads.Count == 2 ? pads[0].Sole : left.position + soleOffset);
            material.SetVector(RightFoot, pads.Count == 2 ? pads[1].Sole : right.position + soleOffset);
            material.SetVector(Hips, hips.position);
            material.SetVector(Window, Vector3.Lerp(WFT_VillaDaylight.LowerWindow, WFT_VillaDaylight.UpperWindow, Mathf.InverseLerp(2.9f, 7.4f, hips.position.y)));
            material.SetFloat(Strength, 1f);
        }

        public void Dispose()
        {
            if (receiver) UnityEngine.Object.Destroy(receiver);
            if (mesh) UnityEngine.Object.Destroy(mesh);
            if (material) UnityEngine.Object.Destroy(material);
        }
    }
}
