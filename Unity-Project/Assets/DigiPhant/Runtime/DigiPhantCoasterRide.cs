using UnityEngine;

namespace DigiPhant
{
    public sealed class DigiPhantCoasterRide : MonoBehaviour
    {
        public Transform hipAnchor;
        public Transform leftFootrest, rightFootrest;
        public Transform pelvis, leftFrontLeg, rightFrontLeg;
        public Transform leftThigh, rightThigh, leftShin, rightShin, leftFoot, rightFoot;
        Transform head;
        bool headResolved;

        public bool IsPlantedRearLeg(Transform bone) => bone == leftThigh || bone == rightThigh;

        public void Pose(Transform body, Transform travelRoot)
        {
            Vector3 axis = travelRoot.right;
            Vector3 shoulders = (leftFrontLeg.position + rightFrontLeg.position) * .5f;
            Vector3 torso = shoulders - pelvis.position;
            float torsoPitch = Mathf.Atan2(Vector3.Dot(torso, travelRoot.forward),
                Vector3.Dot(torso, travelRoot.up)) * Mathf.Rad2Deg;
            const float seatedLeanForward = 9f;
            float pitchCorrection = Mathf.DeltaAngle(torsoPitch, seatedLeanForward);
            body.rotation = Quaternion.AngleAxis(pitchCorrection, axis) * body.rotation;
            body.position += hipAnchor.position - pelvis.position;
            if (!headResolved)
            {
                foreach (var bone in body.GetComponentsInChildren<Transform>())
                {
                    if (bone.name != "elephant_Head_bone") continue;
                    head = bone;
                    break;
                }
                headResolved = true;
            }
            if (head) head.rotation = Quaternion.AngleAxis(-pitchCorrection * .58f, axis) * head.rotation;

            // Keep the forelegs reaching forward and downward as the torso sits up.
            Quaternion reach = Quaternion.AngleAxis(-61f - pitchCorrection, axis);
            leftFrontLeg.rotation = reach * leftFrontLeg.rotation;
            rightFrontLeg.rotation = reach * rightFrontLeg.rotation;
            BendLeg(leftThigh, leftShin, leftFoot, leftFootrest, travelRoot.forward);
            BendLeg(rightThigh, rightShin, rightFoot, rightFootrest, travelRoot.forward);
        }

        static void BendLeg(Transform hip, Transform knee, Transform foot, Transform footrest, Vector3 forward)
        {
            Vector3 upper = knee.position - hip.position;
            float thigh = upper.magnitude;
            float shin = Vector3.Distance(knee.position, foot.position);
            Vector3 offset = footrest.position - hip.position;
            if (thigh < .001f || shin < .001f || offset.sqrMagnitude < .000001f) return;

            Vector3 direction = offset.normalized;
            Vector3 bend = Vector3.ProjectOnPlane(forward, direction).normalized;
            float reach = Mathf.Clamp(offset.magnitude, Mathf.Abs(thigh - shin) + .0001f, thigh + shin - .0001f);
            float along = (thigh * thigh + reach * reach - shin * shin) / (2 * reach);
            float across = Mathf.Sqrt(Mathf.Max(0, thigh * thigh - along * along));
            hip.rotation = Quaternion.FromToRotation(upper, direction * along + bend * across) * hip.rotation;
            Vector3 ankle = hip.position + direction * reach;
            knee.rotation = Quaternion.FromToRotation(foot.position - knee.position, ankle - knee.position) * knee.rotation;
            foot.rotation = footrest.rotation;
        }
    }
}
