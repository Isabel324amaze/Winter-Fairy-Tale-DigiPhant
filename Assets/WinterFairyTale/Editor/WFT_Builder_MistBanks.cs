using System;
using DigiPhant;
using UnityEngine;
using UnityEngine.Rendering;

namespace WinterFairyTale.EditorTools
{
    public static partial class WFT_Builder
    {
        static int PlantMistGateTrees(Transform parent, MistwoodBanks paths, Func<Vector2,float> ground,
            Mesh[] spruces, Mesh[] distantSpruces, Material[] canopy)
        {
            foreach (var tree in paths.Trees)
            {
                var q = MazeToWorld(tree.centre);
                var trunk = new GameObject("L2_PathSpruce_" + tree.seed);
                trunk.transform.SetParent(parent, false);
                trunk.transform.SetPositionAndRotation(new Vector3(q.x, ground(q) - .09f, q.y),
                    Quaternion.Euler(0, MHash(tree.seed) * 360f, 0));
                trunk.transform.localScale = new Vector3(1.22f, .72f + .12f * MHash(tree.seed + 1), 1.22f);
                var collider = trunk.AddComponent<CapsuleCollider>();
                collider.radius = tree.radius / trunk.transform.localScale.x;
                collider.height = 3f;
                collider.center = Vector3.up * 1.4f;
                int k = tree.seed % spruces.Length;
                Renderer Foliage(Mesh mesh, string name)
                {
                    var foliage = new GameObject(name);
                    foliage.transform.SetParent(trunk.transform, false);
                    foliage.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = foliage.AddComponent<MeshRenderer>();
                    renderer.sharedMaterials = canopy;
                    renderer.shadowCastingMode = ShadowCastingMode.On;
                    return renderer;
                }
                var lod = trunk.AddComponent<LODGroup>();
                lod.SetLODs(new[] {
                    new LOD(.22f, new[] { Foliage(spruces[k], "LOD0") }),
                    new LOD(.015f, new[] { Foliage(distantSpruces[k], "LOD1") })
                });
                lod.RecalculateBounds();
            }
            return paths.Trees.Count;
        }
    }
}
