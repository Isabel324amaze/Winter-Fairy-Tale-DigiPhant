using UnityEngine;

namespace WinterFairyTale
{
    // The flight path is baked in Blender. Pose the walking rig into the same Sit
    // frame the passenger will take over, at the actual third-row seat.
    sealed class WFT_CoalBoardingPose
    {
        public readonly CompanionStride Walker;
        readonly Transform seat, body, leftArm, rightArm;
        readonly Transform[] bones;
        readonly Pose[] standing, sitting;
        readonly Vector3[] standScales, sitScales;
        readonly Vector3 bakedLanding;
        readonly float takeoff, land, seated;

        public static WFT_CoalBoardingPose Create(CompanionStride walker, Transform seat,
            WFT_CutscenePlayer.WalkerData track, WFT_CutscenePlayer.BoardingTimes times)
        {
            if (!seat || walker.Anchor.childCount == 0) return null;
            var model = walker.Anchor.GetChild(0).gameObject;
            var anim = model.GetComponent<Animation>();
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (!anim || !skin || !anim.GetClip("Sit") || !anim.GetClip("Walk")) return null;
            return new WFT_CoalBoardingPose(walker, seat, model, skin.bones, anim, track, times);
        }

        WFT_CoalBoardingPose(CompanionStride walker, Transform seat, GameObject model, Transform[] bones,
            Animation anim, WFT_CutscenePlayer.WalkerData track, WFT_CutscenePlayer.BoardingTimes times)
        {
            Walker = walker;
            this.seat = seat;
            this.bones = bones;
            takeoff = times.takeoff; land = times.land; seated = times.seated;
            int end = track.pos.Length - 3;
            bakedLanding = new Vector3(track.pos[end], track.pos[end + 1], track.pos[end + 2]);
            standing = new Pose[bones.Length]; sitting = new Pose[bones.Length];
            standScales = new Vector3[bones.Length]; sitScales = new Vector3[bones.Length];
            void Sample(string clip, Pose[] poses, Vector3[] scales)
            {
                anim.GetClip(clip).SampleAnimation(model, 0f);
                for (int i = 0; i < bones.Length; i++)
                {
                    var b = bones[i];
                    poses[i] = new Pose(b.localPosition, b.localRotation);
                    scales[i] = b.localScale;
                }
            }
            Sample("Sit", sitting, sitScales);
            Sample("Walk", standing, standScales);
            foreach (var b in bones)
            {
                if (b.name == "Body") body = b;
                if (b.name == "Arm_L") leftArm = b;
                if (b.name == "Arm_R") rightArm = b;
            }
        }

        public bool MovingAt(float t) => t >= takeoff - 0.28f && t < seated;

        public void Apply(float t)
        {
            var anchor = Walker.Anchor;
            float windup = Mathf.InverseLerp(takeoff - 0.28f, takeoff, t);
            float gather = Mathf.Pow(Mathf.Sin(Mathf.PI * windup), 2);
            float flight = Mathf.InverseLerp(takeoff, land, t);
            float fold = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.16f, 0.90f, flight));
            float settle = Mathf.InverseLerp(land, seated, t);
            float cushion = Mathf.Sin(Mathf.PI * Mathf.Sqrt(settle)) * (1f - settle);
            anchor.position += (seat.position - bakedLanding) * fold;
            anchor.rotation = Quaternion.Slerp(anchor.rotation, seat.rotation * Quaternion.Euler(0, 180, 0), fold);
            for (int i = 0; i < bones.Length; i++)
            {
                bones[i].SetLocalPositionAndRotation(Vector3.Lerp(standing[i].position, sitting[i].position, fold),
                    Quaternion.Slerp(standing[i].rotation, sitting[i].rotation, fold));
                bones[i].localScale = Vector3.Lerp(standScales[i], sitScales[i], fold);
            }
            // Bend at the body above the planted legs. The arms sweep back to
            // push off, then the Sit pose brings both feet forward over the rim.
            var right = -anchor.right;
            if (body)
            {
                body.position -= anchor.up * (0.042f * gather + 0.034f * cushion);
                body.rotation = Quaternion.AngleAxis(9f * gather + 4f * cushion, right) * body.rotation;
            }
            float sweep = 16f * gather - 12f * Mathf.Sin(Mathf.PI * flight);
            var swing = Quaternion.AngleAxis(sweep, right);
            if (leftArm) leftArm.rotation = swing * leftArm.rotation;
            if (rightArm) rightArm.rotation = swing * rightArm.rotation;
        }
    }
}
