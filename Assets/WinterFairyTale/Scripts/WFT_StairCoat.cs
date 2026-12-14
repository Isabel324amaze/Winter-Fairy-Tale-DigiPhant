// The source puppet's jacket hem was partly weighted to both calves. On steep
// stairs that pulls the piping out behind the toy. Fit only the costume of the
// standing story instance. The source FBX, the skin of its legs and other actors
// keep their imported weights.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace WinterFairyTale
{
    sealed class WFT_StairCoat : MonoBehaviour
    {
        readonly List<Mesh> fittedMeshes = new List<Mesh>();

        public static void Fit(Transform actor)
        {
            var fit = actor.gameObject.AddComponent<WFT_StairCoat>();
            var rig = actor.GetComponentsInChildren<Transform>(true);
            var hip = Array.Find(rig, t => t.name == "elephant_Pelvis_bone");
            var head = Array.Find(rig, t => t.name == "elephant_Head_bone");
            if (!hip || !head) return;
            var hipLocal = actor.InverseTransformPoint(hip.position);
            float ease = .045f * Vector3.Distance(hipLocal, actor.InverseTransformPoint(head.position));
            foreach (var part in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                string label = part.name;
                if (label.IndexOf("Indigo circus bib", StringComparison.OrdinalIgnoreCase) < 0 &&
                    label.IndexOf("Wine velvet bib piping", StringComparison.OrdinalIgnoreCase) < 0) continue;
                fit.FitPanel(part, actor, hipLocal, ease);
            }
        }

        void FitPanel(SkinnedMeshRenderer part, Transform actor, Vector3 hipLocal, float ease)
        {
            var source = part.sharedMesh;
            if (!source || !source.isReadable) return;
            var bones = part.bones;
            var retained = new float[bones.Length];
            bool followsLeg = false;
            for (int i = 0; i < bones.Length; i++)
            {
                string n = bones[i] ? bones[i].name : "";
                retained[i] = n == "elephant_l_Femur_bone" || n == "elephant_r_Femur_bone" ? .22f
                    : n == "elephant_l_Tibia_bone" || n == "elephant_r_Tibia_bone" ||
                      n == "elephant_l_Toe_bone" || n == "elephant_r_Toe_bone" ? 0f : 1f;
                if (retained[i] < 1f) followsLeg = true;
            }
            if (!followsLeg) return;
            // This imported FBX uses up to four weights. Keep their original trunk
            // proportions, and keep one fifth of the thigh influence for cloth drag.
            var skin = source.boneWeights;
            var points = source.vertices;
            var toActor = actor.worldToLocalMatrix * part.transform.localToWorldMatrix;
            var toMesh = toActor.inverse;
            bool edited = false;
            var joint = new int[4];
            var weight = new float[4];
            for (int i = 0; i < skin.Length; i++)
            {
                var src = skin[i];
                joint[0] = src.boneIndex0; joint[1] = src.boneIndex1; joint[2] = src.boneIndex2; joint[3] = src.boneIndex3;
                weight[0] = src.weight0; weight[1] = src.weight1; weight[2] = src.weight2; weight[3] = src.weight3;
                float trunk = 0f, transfer = 0f;
                for (int j = 0; j < 4; j++)
                {
                    if (weight[j] <= 0f) continue;
                    float keep = retained[joint[j]];
                    if (keep == 1f) trunk += weight[j];
                    else
                    {
                        transfer += weight[j] * (1f - keep);
                        weight[j] *= keep;
                    }
                }
                // Every affected vertex of the authored coat already has torso
                // influences. Leave a wholly unrelated future mesh untouched.
                if (transfer <= .00001f || trunk <= .00001f) continue;
                edited = true;
                // Add tailoring ease only where the raised thigh can contact the cloth.
                // Offset both faces and the separate stitched piping in the same radial
                // direction. Offsetting mesh normals would split the inner and outer cloth.
                float u = Mathf.InverseLerp(.06f, .48f, 1f - trunk);
                var radial = toActor.MultiplyPoint3x4(points[i]) - hipLocal;
                radial.y = 0f;
                points[i] += toMesh.MultiplyVector(radial.normalized * (ease * Mathf.SmoothStep(0f, 1f, u)));
                for (int j = 0; j < 4; j++)
                    if (weight[j] > 0f && retained[joint[j]] == 1f) weight[j] += transfer * weight[j] / trunk;
                for (int j = 1; j < 4; j++)
                {
                    int k = j;
                    while (k > 0 && weight[k] > weight[k-1])
                    {
                        (weight[k],weight[k-1]) = (weight[k-1],weight[k]);
                        (joint[k],joint[k-1]) = (joint[k-1],joint[k]);
                        k--;
                    }
                }
                skin[i] = new BoneWeight {
                    boneIndex0=joint[0], boneIndex1=joint[1], boneIndex2=joint[2], boneIndex3=joint[3],
                    weight0=weight[0], weight1=weight[1], weight2=weight[2], weight3=weight[3]
                };
            }
            if (!edited) return;
            var fitted = Instantiate(source);
            fitted.name = source.name + " (stair coat)";
            fitted.vertices = points;
            fitted.boneWeights = skin;
            fitted.RecalculateBounds();
            part.sharedMesh = fitted;
            fittedMeshes.Add(fitted);
        }

        void OnDestroy()
        {
            foreach (var fitted in fittedMeshes) if (fitted) Destroy(fitted);
        }
    }
}
