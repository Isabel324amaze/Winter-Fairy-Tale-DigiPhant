// Winter Fairy Tale - story v2, level 4: the double door between the castle foyer (the candle boss's room, where the train
// stops) and the dark birthday hall behind it. Built by WFT_Builder_Levels (BuildLevel4): each leaf's pivot is its hinge.
//   doors.Open(2.5f)   both leaves swing into the hall over 2.5 s (eased); Opened turns true at the end
//   doors.Close()      shut at once (ride reset)
// Update only calls Tick(Time.deltaTime) so editor tools can step it.
using UnityEngine;

namespace WinterFairyTale
{
    public class StoryDoors : MonoBehaviour
    {
        [Tooltip("Left and right leaf (pivot = hinge, closed = local rotation identity)")] public Transform left, right;
        [Tooltip("Open angle (degrees, into the hall)")] public float openAngle = 95f;
        public float defaultSeconds = 2.5f;

        public float Amount { get; private set; }
        public bool Opened { get { return Amount >= 1f; } }
        public bool Opening { get { return speed > 0f && Amount < 1f; } }

        float speed;
        Quaternion leftClosed = Quaternion.identity, rightClosed = Quaternion.identity;
        bool inited;

        void Awake() { Init(); }

        public void Init()
        {
            if (inited) return;
            inited = true;
            if (left != null) leftClosed = left.localRotation;
            if (right != null) rightClosed = right.localRotation;
            Apply();
        }

        public void Open(float seconds = -1f)
        {
            Init();
            if (seconds < 0f) seconds = defaultSeconds;
            if (seconds <= 0f) { Amount = 1f; speed = 0f; Apply(); return; }
            speed = 1f / seconds;
        }

        public void Close() { Init(); speed = 0f; Amount = 0f; Apply(); }

        void Update() { Tick(Time.deltaTime); }

        public void Tick(float dt)
        {
            if (speed <= 0f || Amount >= 1f) return;
            Amount = Mathf.Min(1f, Amount + dt * speed);
            Apply();
        }

        void Apply()
        {
            float a = Amount * Amount * (3f - 2f * Amount) * openAngle;
            // the left leaf (hinge at -x) turns clockwise seen from above, the right one anticlockwise: both into +Z
            if (left != null) left.localRotation = leftClosed * Quaternion.Euler(0f, -a, 0f);
            if (right != null) right.localRotation = rightClosed * Quaternion.Euler(0f, a, 0f);
        }
    }
}
