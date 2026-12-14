using System.Collections.Generic;
using DigiPhant;
using UnityEngine;

namespace WinterFairyTale
{
    // The walking FBX uses the bones of the seated giraffe. Fold those same
    // joints into the live passenger's pose as the feet clear the coach rim.
    sealed class WFT_GiraffeBoardingPose
    {
        readonly Transform anchor;
        readonly List<(Transform walking, Transform seated)> joints = new();
        readonly Pose[] from;
        readonly Vector3 bakedLanding, baseScale;
        readonly float scaleRatio;
        readonly WFT_CutscenePlayer.GiraffeHop hop;

        public static WFT_GiraffeBoardingPose Create(CompanionStride walker, WFT_CutscenePlayer.WalkerData track)
        {
            foreach (var idle in Object.FindObjectsByType<GiraffeSeatedIdle>(FindObjectsSortMode.None))
                if (idle.name == track.boarding.rider)
                    return new WFT_GiraffeBoardingPose(walker.Anchor, idle.transform, track);
            return null;
        }

        WFT_GiraffeBoardingPose(Transform anchor, Transform rider, WFT_CutscenePlayer.WalkerData track)
        {
            this.anchor = anchor;
            hop = track.boarding;
            baseScale = anchor.localScale;
            int last = track.pos.Length - 3;
            bakedLanding = new Vector3(track.pos[last], track.pos[last + 1], track.pos[last + 2]);

            var targets = new Dictionary<string, Transform>();
            foreach (var skin in rider.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                foreach (var bone in skin.bones)
                    if (bone) targets.TryAdd(bone.name, bone);

            // Hierarchy order matters when writing world-space bone poses.
            scaleRatio = 1f;
            foreach (var bone in anchor.GetComponentsInChildren<Transform>(true))
                if (targets.TryGetValue(bone.name, out var dst))
                {
                    joints.Add((bone, dst));
                    if (bone.name == "Neck Mid" && bone.parent && dst.parent && bone.localPosition.sqrMagnitude > 0.000001f)
                    {
                        float length = Vector3.Distance(bone.position, bone.parent.position);
                        if (length > 0.0001f)
                            scaleRatio = Mathf.Clamp(Vector3.Distance(dst.position, dst.parent.position) / length, 0.8f, 1.4f);
                    }
                }
            from = new Pose[joints.Count];
        }

        public void Apply(float t)
        {
            if (t < hop.takeoff) return;
            float flight = Mathf.InverseLerp(hop.takeoff, hop.land, t);
            float blend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.10f, 0.94f, flight));
            anchor.localScale = baseScale * Mathf.Lerp(1f, scaleRatio, blend);
            var offset = anchor.position - bakedLanding;
            float settle = Mathf.InverseLerp(hop.land, hop.seated, t);
            offset.y -= 0.025f * Mathf.Sin(Mathf.PI * settle);
            for (int i = 0; i < joints.Count; i++)
                from[i] = new Pose(joints[i].walking.position, joints[i].walking.rotation);
            for (int i = 0; i < joints.Count; i++)
            {
                var (walking, seatBone) = joints[i];
                walking.SetPositionAndRotation(Vector3.Lerp(from[i].position, seatBone.position + offset, blend),
                    Quaternion.Slerp(from[i].rotation, seatBone.rotation, blend));
            }
        }
    }
}
