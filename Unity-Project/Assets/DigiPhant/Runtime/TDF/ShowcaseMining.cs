using System.Collections.Generic;
using UnityEngine.Rendering;
using UnityEngine;

namespace DigiPhant
{
internal sealed partial class BossBattle
{
    sealed partial class ShowcaseMining : ShowcaseChallenge
    {
        enum Phase { Aim, Lower, Return }
        enum Ore { Amethyst, Pyrite, Jade, Stone }
        sealed class Deposit
        {
            internal Vector2 position;
            internal Ore kind;
            internal bool spent;
            internal float radius;
            internal Transform model;
        }

        const int Goal = 3;
        const float Reach = 8.85f, AngleLimit = 64f, TurnSpeed = 42f;
        const float HomeLength = .42f, CloseWindow = 2.4f, GrabBufferTime = .85f, LowerSpeed = 2.10f;
        // Down the sloping ore face towards the player. Its normal points out of the rock.
        static readonly Vector3 Pivot = new(0, 3.12f, .05f);
        static readonly Vector3 DownFace = new(0, -.76f, -.6499231f);
        static readonly Vector3 FaceNormal = Vector3.Cross(Vector3.right, DownFace);
        readonly List<Deposit> deposits = new();
        readonly DigiPhantController controller;
        readonly BoneControl elephantLean;
        Phase phase;
        float length = HomeLength, angle, feedbackUntil, lineLimit, contactTime, closing;
        bool lowerReady, grabReady, centerVisible;
        float lastCenterSeen = float.NegativeInfinity, grabUntil = -1f;
        int collected;
        Deposit cargo, firstContact;
        string feedback = "";

        internal ShowcaseMining(BossBattle host, Transform stage, ShowcaseStageLayout layout) : base(host, stage, layout)
        {
            controller = FindAnyObjectByType<DigiPhantLocomotion>()?.GetComponent<DigiPhantController>();
            if (controller && controller.controls != null)
                elephantLean = System.Array.Find(controller.controls, b => b != null && b.movement == Movement.Lean);
            Add(1.98f, 4.12f, Ore.Amethyst);
            Add(1.17f, 2.44f, Ore.Pyrite);     // This one masks only the eastern seam.
            Add(-2.66f, 3.26f, Ore.Amethyst);
            Add(-.73f, 5.20f, Ore.Amethyst);
            Add(4.15f, 4.45f, Ore.Amethyst);
            Add(-1.60f, 2.91f, Ore.Jade);
            Add(2.72f, 1.71f, Ore.Stone);
            Add(-4.06f, 2.60f, Ore.Pyrite);
            Add(1.10f, 5.35f, Ore.Jade);
            Add(-3.0f, 5.05f, Ore.Stone);
            Add(-5.46f, 4.75f, Ore.Amethyst);
            Add(5.55f, 3.90f, Ore.Pyrite);
            Add(-2.75f, 1.62f, Ore.Jade);
            Add(.52f, 3.75f, Ore.Pyrite);
            Add(3.22f, 5.30f, Ore.Jade);
            Add(-6.98f, 3.59f, Ore.Pyrite);
            Add(-6.89f, 5.18f, Ore.Jade);
            Add(-4.64f, 5.28f, Ore.Stone);
            Add(-1.85f, 4.33f, Ore.Pyrite);
            Add(6.98f, 3.70f, Ore.Jade);
            Add(6.50f, 5.20f, Ore.Pyrite);
            ApplyLayout(layout);
            BuildMine();
            PoseMine(0f);
        }

        void Add(float x, float depth, Ore kind) => deposits.Add(new Deposit {
            position = new Vector2(x, depth), kind = kind, radius = kind == Ore.Amethyst ? .36f : .31f
        });

        static Vector3 OnFace(Vector2 p, float lift = 0) =>
            Pivot + Vector3.right * p.x + DownFace * p.y + FaceNormal * lift;

        void ApplyLayout(ShowcaseStageLayout configured)
        {
            if (!configured || configured.mineralPositions == null) return;
            // Keep the four legacy shallow anchor roles. Reject a layout that obstructs the direct amethyst seams.
            int[] slots = {2,7,5,6};
            var original = deposits.ConvertAll(d => d.position);
            int i = 0;
            foreach (var anchor in configured.mineralPositions)
            {
                if (i == slots.Length) break;
                if (!anchor) continue;
                Vector3 local = stage.InverseTransformPoint(anchor.position);
                var p = new Vector2(local.x, local.z+3.35f);
                if (p.y < 1.45f || p.y > 5.7f || Mathf.Abs(p.x)>4.85f || Vector2.Angle(p,Vector2.up)>AngleLimit-3f) continue;
                deposits[slots[i++]].position = p;
            }
            bool valid = true;
            for (int j=0;j<deposits.Count;j++)
            {
                var d=deposits[j];
                for (int k=0;k<j;k++)
                    if (Vector2.Distance(d.position,deposits[k].position)<.85f) valid=false;
                var first=FirstOnLine(d.position.normalized,out _);
                if (d==deposits[0] ? first!=deposits[1] : d.kind==Ore.Amethyst && first!=d) valid=false;
            }
            if (!valid)
                for(int j=0;j<deposits.Count;j++) deposits[j].position=original[j];
        }

        static bool Raised(ref bool ready, int pose, bool visible, int required)
        {
            if (!visible) { ready = false; return false; }
            if (pose == 0) { ready = true; return false; }
            bool edge = ready && pose == required;
            ready = false;
            return edge;
        }

        internal override void Observe(int poses, int visible)
        {
            centerVisible = (visible & 1) != 0;
            if (centerVisible) lastCenterSeen = Time.realtimeSinceStartup;
            bool lower = Raised(ref lowerReady, (poses >> 3) & 7, (visible & 2) != 0, Right);
            bool grab = Raised(ref grabReady, (poses >> 6) & 7, (visible & 4) != 0, Left);
            if (!AcceptInput) return;
            if (phase == Phase.Aim && lower)
            {
                firstContact = FirstOnLine(Direction,out lineLimit);
                contactTime = 0f;
                phase = Phase.Lower;
                grabUntil = -1f;
                feedbackUntil = 0;
            }
            else if (phase == Phase.Lower && grab && firstContact != null &&
                     lineLimit - length <= LowerSpeed * GrabBufferTime)
                grabUntil = age + GrabBufferTime;
        }

        void Grab(Deposit deposit)
        {
            cargo = deposit;
            pickupOffset = cargo.model.localPosition - OnFace(Tip);
            UpdateContactShadows();
            phase = Phase.Return;
            feedback = cargo.kind == Ore.Amethyst ? "Stone caught!" : "Common ore";
            feedbackUntil = age + 1.3f;
        }

        float ReadSteer()
        {
#if UNITY_EDITOR
            if (testSteering) return testAxis;
#endif
            if (!controller || !centerVisible) return 0f;
            float now = Time.realtimeSinceStartup;
            if (now - lastCenterSeen > .35f || !controller.IsMovementVisible(1, Movement.Lean, now)) return 0f;
            // In a bound trio the controller drives its existing lean bone channel from P1's calibrated shoulders.
            float lean;
            if (controller.RolesActive && elephantLean != null) lean = elephantLean.current;
            else if (!controller.TryReadMovement(1, Movement.Lean, now, out lean)) return 0f;
            // A lowered left shoulder is positive in the webcam's body-relative coordinates.
            return -Mathf.Sign(lean) * Mathf.InverseLerp(.075f, .32f, Mathf.Abs(lean));
        }

        Vector2 Direction => new(Mathf.Sin(angle * Mathf.Deg2Rad), Mathf.Cos(angle * Mathf.Deg2Rad));
        Vector2 Tip => Direction * length;
        Vector3 pickupOffset;

        Deposit FirstOnLine(Vector2 dir, out float limit)
        {
            limit = Mathf.Min(Reach, 7.35f/Mathf.Max(.001f,Mathf.Abs(dir.x)), 6.30f/dir.y);
            Deposit first = null;
            foreach (var d in deposits)
            {
                if (d.spent) continue;
                float along = Vector2.Dot(d.position, dir);
                float missSq = (d.position-dir*along).sqrMagnitude;
                // Test the swept jaw against each ore's volume, then seat the tips at the near face.
                float radius = d.radius + .10f;
                if (along <= HomeLength || missSq > radius*radius) continue;
                float entry = along - Mathf.Sqrt(Mathf.Max(0f,radius*radius-missSq))*.60f;
                if (entry >= limit) continue;
                first=d;
                limit=entry;
            }
            return first;
        }

        Deposit AtClaw() => firstContact != null && length >= lineLimit-.13f ? firstContact : null;

        protected override void Step(float dt)
        {
            if (AcceptInput)
            {
                if (phase == Phase.Aim)
                    angle = Mathf.Clamp(angle + ReadSteer()*TurnSpeed*dt, -AngleLimit, AngleLimit);
                else if (phase == Phase.Lower)
                {
                    length = Mathf.MoveTowards(length, lineLimit, dt * LowerSpeed);
                    var deposit = age <= grabUntil ? AtClaw() : null;
                    if (deposit != null)
                        Grab(deposit);
                    else if (length >= lineLimit)
                    {
                        contactTime += dt;
                        if (firstContact == null || contactTime >= CloseWindow)
                        {
                            phase = Phase.Return;
                            feedback = firstContact == null ? "End of line" : "Missed the grab";
                            feedbackUntil = age+1.2f;
                        }
                    }
                }
                else
                {
                    length = Mathf.MoveTowards(length, HomeLength, dt*(cargo==null?4.2f:3.10f));
                    if (length <= HomeLength) Unload();
                }
            }
            PoseMine(dt);
            if (World) WorldStep(dt);   // WFT: the ride camera's shots, the boss's lines, the hand-over
        }

        void Unload()
        {
            if (cargo != null)
            {
                cargo.spent = true;
                cargo.model.gameObject.SetActive(false);
                if (cargo.kind == Ore.Amethyst)
                {
                    collected++;
                    if (World) delivered.Add(cargo.model);   // WFT: handed to the ghost at the end
                    feedback = "Purple Stone delivered";
                    if (collected >= Goal) Complete();
                }
                else feedback = "Common ore  ·  Not a purple stone";
            }
            else feedback = "Nothing caught  ·  Aim again";
            firstContact = cargo = null;
            feedbackUntil = age + 1.5f;
            phase = Phase.Aim;
        }

        protected override string Instructions => phase switch
        {
            Phase.Aim => "P1 lean to aim   ·   P2 raise right arm to lower",
            Phase.Lower => "P3 raise left arm to grab the ore at the claw",
            _ => "Reeling in"
        };
        protected override string Status => Completed ? "Three purple stones delivered!" :
            age < feedbackUntil ? feedback : Instructions;
        protected override void Act(int gesture) {} // Roles must remain distinct. Observe handles the per-seat packet.

        internal override void Draw()
        {
            host.label ??= new GUIStyle(GUI.skin.label) { alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold };
            if (World && !WorldDrawBar()) return;   // WFT: in the real scene the bar shows only while the claw is played
            Fill(new Rect(0,H-42,W,42),new Color(.085f,.055f,.105f,.92f));
            host.Text(new Rect(18,H-41,180,39),$"Stone   {collected} / {Goal}",19);
            host.Text(new Rect(201,H-41,W-219,39),Status,19);
        }

#if UNITY_EDITOR
        bool testSteering, testMiss, testJunk;
        float testAxis;
        Deposit testTarget;
        protected override int SolveNext() => 0;
        internal override void TestInput()
        {
            if (!testSteering || !AcceptInput)
            {
                testSteering = true;
                Observe(0, 7);
                return;
            }
            int poses = 0;
            if (phase == Phase.Aim)
            {
                if (testMiss && testTarget == null)
                    testTarget = deposits.Find(d => !d.spent && (testJunk ? d.kind == Ore.Amethyst : d.kind == Ore.Pyrite));
                Vector2 offset = testTarget != null ? testTarget.position : Vector2.down;
                float wanted = testTarget == null ? 0 : Mathf.Atan2(offset.x,offset.y)*Mathf.Rad2Deg;
                float delta = wanted - angle;
                testAxis = Mathf.Clamp(delta * .5f,-1,1);
                if (Mathf.Abs(delta) < .65f) poses = Right << 3;
            }
            else if (phase == Phase.Lower && testTarget != null && AtClaw() == testTarget)
                poses = Left << 6;
            else if (phase == Phase.Return)
            {
                testMiss = true;
                if (cargo != null && cargo.kind != Ore.Amethyst) testJunk = true;
                testTarget = null;
            }
            Observe(poses, 7);
        }
#endif
    }
}
}
