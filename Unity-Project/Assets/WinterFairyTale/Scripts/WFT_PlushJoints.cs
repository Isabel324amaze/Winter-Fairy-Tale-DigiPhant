using System;
using UnityEngine;

namespace WinterFairyTale
{
    // Intermediate joints preserve the stuffing on each side of a flexible seam.
    // The two offsets are taken from the authored bind pose, in each driver's space.
    [DefaultExecutionOrder(450)]
    public sealed class WFT_PlushJoints : MonoBehaviour
    {
        [Serializable]
        public struct Seam
        {
            public Transform joint, first, second;
            [Range(0, 1)] public float blend;
            public Vector3 firstOffset, secondOffset;
            public Quaternion firstRotation, secondRotation;

            public void Pose()
            {
                var position = Vector3.Lerp(first.TransformPoint(firstOffset),
                                            second.TransformPoint(secondOffset), blend);
                var rotation = Quaternion.Slerp(first.rotation * firstRotation,
                                                second.rotation * secondRotation, blend);
                joint.SetPositionAndRotation(position, rotation);
            }
        }

        [SerializeField] Seam[] seams = Array.Empty<Seam>();

        public void ApplyPose()
        {
            for (int i = 0; i < seams.Length; i++) seams[i].Pose();
        }

        void LateUpdate() => ApplyPose();
    }
}
