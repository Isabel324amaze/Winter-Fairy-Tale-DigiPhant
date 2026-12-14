using System.Collections.Generic;
using UnityEngine;

namespace DigiPhant
{
    [DefaultExecutionOrder(100)]
    public sealed class DigiPhantCostumeRig : MonoBehaviour
    {
        [SerializeField] Transform sourceSkeleton;
        [SerializeField] Transform rideSpace;
        [SerializeField] DigiPhantLocomotion locomotion;
        [Tooltip("Leave at zero for a new shuffle each session. Set a nonzero seed to replay the same order.")]
        [SerializeField] int idleSeed;

        struct Joint
        {
            public Transform source, target;
            public Quaternion inverseSourceRest, targetRest;
        }

        readonly List<Joint> joints = new List<Joint>();
        public int JointCount => joints.Count;

        ElephantSeatedIdle seatedIdle;

        void OnEnable()
        {
            joints.Clear();
            seatedIdle = null;
        }

        void OnDisable() => seatedIdle?.Restore();

        void LateUpdate()
        {
            seatedIdle?.Restore();
            // The circus plush is authored sitting. The source rig switches from its
            // walking bind pose to procedural seating after the boarding cutscene.
            if (!Application.isPlaying || !locomotion || !locomotion.UsesRail)
            {
                FollowSource();
                return;
            }
            if (!rideSpace) return;
            seatedIdle ??= new ElephantSeatedIdle(transform, rideSpace, locomotion, idleSeed);
            seatedIdle.Update(Time.deltaTime);
        }

        public void FollowSource()
        {
            if (!sourceSkeleton || !rideSpace) return;
            Quaternion worldToRide = Quaternion.Inverse(rideSpace.rotation);
            if (joints.Count == 0)
            {
                var sources = new Dictionary<string, Transform>();
                foreach (var source in sourceSkeleton.GetComponentsInChildren<Transform>(true))
                    sources.TryAdd(source.name, source);
                // The imported model already has its seated leg pose.
                foreach (var target in GetComponentsInChildren<Transform>(true))
                {
                    if (!sources.TryGetValue(target.name, out Transform source) ||
                        target.name.Contains("_Femur_") || target.name.Contains("_Tibia_") || target.name.Contains("_Toe_"))
                        continue;
                    joints.Add(new Joint
                    {
                        source = source,
                        target = target,
                        inverseSourceRest = Quaternion.Inverse(worldToRide * source.rotation),
                        targetRest = worldToRide * target.rotation
                    });
                }
            }

            foreach (var joint in joints)
            {
                Quaternion sourceInRide = worldToRide * joint.source.rotation;
                joint.target.rotation = rideSpace.rotation * sourceInRide * joint.inverseSourceRest * joint.targetRest;
            }
        }
    }
}
