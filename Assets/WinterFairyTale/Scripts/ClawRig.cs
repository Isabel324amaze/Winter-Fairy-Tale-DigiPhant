// Winter Fairy Tale - level 3 (mine): the gold-miner style claw over the mining strip (built by WFT_Builder_Levels).
// The pivot hangs from the gantry; the claw swings left / right in the plane facing the train (the pivot's local Y-Z
// plane, axis = local +X) and the cable shoots out and reels back along the swing direction.
//   claw.angle   swing angle in degrees (0 = straight down, +/- maxAngle to the sides)
//   claw.length  cable length in metres (minLength .. maxLength)
//   claw.open    prongs 0 closed .. 1 open
//   claw.TipPosition   world position of the claw's grab point (test it against StageMark targets: kind Target / Obstacle)
// demoSwing: swings by itself (preview; the game turns it off and drives angle / length).
// Update only calls Tick(Time.deltaTime) so editor tools can step it.
using UnityEngine;

namespace WinterFairyTale
{
    public class ClawRig : MonoBehaviour
    {
        [Header("State (driven by the game)")]
        [Range(-80f, 80f)] public float angle;
        public float length = 1.2f;
        [Range(0f, 1f)] public float open = 0.6f;

        [Header("Limits (the free space the builder checked)")]
        public float maxAngle = 65f;
        public float minLength = 1.2f;
        public float maxLength = 9f;

        [Header("Parts (filled by the builder)")]
        public Transform swing;      // rotates about local X at the pivot
        public Transform cable;      // unit-length cable along -Y, scaled in Y
        public Transform head;       // claw head at the cable end
        public Transform[] prongs;   // rotate about their local X to open

        [Header("Preview")]
        public bool demoSwing = true;
        public float demoPeriod = 3.2f;

        float clock;

        public Vector3 TipPosition { get { return head != null ? head.position + head.up * -0.35f : transform.position; } }

        void Update() { Tick(Time.deltaTime); }

        public void Tick(float dt)
        {
            clock += dt;
            if (demoSwing)
            {
                angle = Mathf.Sin(clock * Mathf.PI * 2f / demoPeriod) * maxAngle;
                float shoot = Mathf.Clamp01(Mathf.Sin(clock * 0.9f) * 2f - 1.2f);
                length = Mathf.Lerp(minLength, maxLength * 0.85f, shoot);
                open = 0.35f + 0.5f * Mathf.Clamp01(1f - shoot * 2f);
            }
            Apply();
        }

        public void Apply()
        {
            angle = Mathf.Clamp(angle, -maxAngle, maxAngle);
            length = Mathf.Clamp(length, minLength, maxLength);
            if (swing != null) swing.localRotation = Quaternion.Euler(angle, 0f, 0f);
            if (cable != null) cable.localScale = new Vector3(1f, length, 1f);
            if (head != null) head.localPosition = new Vector3(0f, -length, 0f);
            if (prongs != null)
                for (int i = 0; i < prongs.Length; i++)
                    if (prongs[i] != null) prongs[i].localRotation = Quaternion.Euler(-10f - open * 32f, i * 360f / prongs.Length, 0f);
        }
    }
}
