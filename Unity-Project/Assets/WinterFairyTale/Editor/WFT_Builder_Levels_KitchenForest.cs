// Winter Fairy Tale - story levels 1 (villa kitchen) and 2 (forest maze). See WFT_Builder_Levels.cs.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace WinterFairyTale.EditorTools
{
    public static partial class WFT_Builder
    {
        // on-foot sizes of the party for the reserved space (the game scales its walking characters to these)
        const float ElephantH = 1.5f, ElephantR = 0.62f, GiraffeH = 2.3f, GiraffeR = 0.45f;

        static float LookYaw(Vector3 from, Vector3 to) { return Mathf.Atan2(to.x - from.x, to.z - from.z) * Mathf.Rad2Deg; }

        // ================================================================== L1 kitchen
        static void BuildLevel1(Transform root)
        {
            var marks = Group("Marks", root);
            float fy = KitchenFloorY;
            Func<float, float, Vector3> K = (x, z) => OnFloor(new Vector3(HouseO.x + x, fy + 0.3f, HouseO.z + z), 0.6f);

            // ---- the stove fire: four burners on the cooktop, each its own small flame cluster
            var fxRoot = Group("L1_KitchenFX", levelsDyn);
            float topY = HouseO.y + 1.562f;
            var burners = new[] { new Vector2(-4.35f, -4.90f), new Vector2(-3.85f, -4.90f), new Vector2(-4.35f, -4.66f), new Vector2(-3.85f, -4.66f) };
            float[] bh = { 0.34f, 0.28f, 0.45f, 0.36f };   // back row under the wall units (0.61 m above the worktop) stays lower
            var flames = new List<Transform>();
            for (int i = 0; i < burners.Length; i++)
                flames.Add(FlameCluster("L1_StoveFlame_" + (i + 1), fxRoot, new Vector3(HouseO.x + burners[i].x, topY + 0.005f, HouseO.z + burners[i].y), bh[i], 0.085f, 5, 31 + i).transform);
            var halo = HaloQuad("L1_StoveHalo", fxRoot, new Vector3(HouseO.x - 4.1f, topY + 0.24f, HouseO.z - 4.97f), Quaternion.identity, new Vector2(1.3f, 0.75f), "M_L_StoveHalo");
            var stove = fxRoot.gameObject.AddComponent<StageFX>();
            stove.kind = StageFX.Kind.Fire; stove.flames = flames.ToArray(); stove.glows = new Renderer[] { halo }; stove.fadeSeconds = 0.8f;

            // ---- a little soot smoke drifting out from under the wall cabinets into the room
            var smokeGo = new GameObject("L1_StoveSmoke");
            smokeGo.transform.SetParent(levelsDyn, false);
            var smokePs = MakePS("Smoke", smokeGo.transform, new Vector3(HouseO.x - 4.1f, topY + 0.35f, HouseO.z - 4.75f), Mat("M_L_Smoke"));
            {
                var main = smokePs.main;
                main.loop = true; main.prewarm = true;
                main.startLifetime = new ParticleSystem.MinMaxCurve(3.2f, 4.6f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.36f, 0.62f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.75f, 0.68f, 0.82f, 0.9f), new Color(0.58f, 0.52f, 0.66f, 0.8f));
                main.maxParticles = 40;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                var em = smokePs.emission; em.rateOverTime = 4.2f;
                var sh = smokePs.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(0.8f, 0.05f, 0.3f);
                var vel = smokePs.velocityOverLifetime;
                vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
                vel.x = new ParticleSystem.MinMaxCurve(-0.05f, 0.08f);
                vel.y = new ParticleSystem.MinMaxCurve(0.1f, 0.2f);
                vel.z = new ParticleSystem.MinMaxCurve(0.22f, 0.36f);
                var sz = smokePs.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.6f));
                var col = smokePs.colorOverLifetime; col.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
                col.color = g;
                var nz = smokePs.noise; nz.enabled = true; nz.strength = 0.12f; nz.frequency = 0.4f;
                var rot = smokePs.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
            }
            var smoke = smokeGo.AddComponent<StageFX>();
            smoke.kind = StageFX.Kind.Smoke; smoke.particles = smokePs; smoke.fadeSeconds = 1.5f;

            // ---- the coal imp's own embers (sparks rising round it + a warm glow), on the boss so they go where it goes
            var coalRoot = GameObject.Find("Coaster_Bosses/Boss_coal");
            Vector3 coalPos = coalRoot != null ? coalRoot.transform.position : K(-2.8f, -3.2f);
            var embersGo = new GameObject("L1_CoalEmbers");
            embersGo.transform.SetParent(coalRoot != null ? coalRoot.transform : levelsDyn, false);
            embersGo.transform.position = coalPos;
            var sparks = MakePS("Sparks", embersGo.transform, coalPos + Vector3.up * 0.75f, Mat("M_L_Sparks"));
            {
                var main = sparks.main;
                main.loop = true; main.prewarm = true;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.8f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.2f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.3f, 1f), new Color(1f, 0.8f, 0.45f, 1f));
                main.maxParticles = 60;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                var em = sparks.emission; em.rateOverTime = 14f;
                var sh = sparks.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.55f; sh.radiusThickness = 0.3f;
                var vel = sparks.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
                vel.x = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f); vel.y = new ParticleSystem.MinMaxCurve(0.35f, 0.75f); vel.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
                var nz = sparks.noise; nz.enabled = true; nz.strength = 0.25f; nz.frequency = 1.2f;
                var col = sparks.colorOverLifetime; col.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.5f, 0.4f), 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
                col.color = g;
            }
            Vector3 fightCamPos = HL(-2.05f, 3.57f, 4.9f), fightCamTgt = HL(-3.28f, 1.48f, -1.4f);
            Vector3 toCam = fightCamPos - coalPos; toCam.y = 0f;
            var coalHalo = HaloQuad("CoalGlow", embersGo.transform, coalPos + Vector3.up * 0.7f + toCam.normalized * -0.25f, Quaternion.LookRotation(-toCam.normalized), new Vector2(2.0f, 1.8f), "M_L_StoveHalo");
            var embers = embersGo.AddComponent<StageFX>();
            embers.kind = StageFX.Kind.Embers; embers.particles = sparks; embers.glows = new Renderer[] { coalHalo }; embers.fadeSeconds = 1.2f;

            var fightGo = new GameObject("L1_KitchenFight");
            fightGo.transform.SetParent(levelsDyn, false);
            kitchenFight = fightGo.AddComponent<KitchenFight>();
            kitchenFight.stoveFire = stove; kitchenFight.smoke = smoke; kitchenFight.coalEmbers = embers;

            // ---- marks: the party in the kitchen (facing the coal imp), their head icons, the coal imp and the stove
            Vector3 coalFoot = K(-2.8f, -3.2f);
            var coalM = Mark(marks, "L1_Mark_Coal", 1, StageMark.Kind.Character, coalFoot, 24f, 0.6f, "coal imp (boss form, 1.5 m) on the free floor beside the stove; the boss object stands here");
            Mark(coalM.transform, "L1_Icon_Coal", 1, StageMark.Kind.HeadIcon, coalFoot + Vector3.up * 1.95f, 24f, 0.25f, "boss hit / health icon");
            var stoveM = Mark(marks, "L1_Mark_Stove", 1, StageMark.Kind.Target, new Vector3(HouseO.x - 4.1f, topY + 0.12f, HouseO.z - 4.79f), 0f, 0.5f, "the burning cooktop: second spray target (StageFX L1_KitchenFX)");
            var party = new[]
            {
                // From the fight camera, Phanny stands ahead of the two giraffes, with the group clear of the stairs.
                // Phanny and the coal imp are offset in the frame so the spray has a clear line to the boss.
                ("Elephant", new Vector2(-3.35f, 0.56f), ElephantH, ElephantR, new Color(0.78f, 0.74f, 0.92f)),
                ("GiraffeL", new Vector2(-1.62f, 1.62f), GiraffeH, GiraffeR, new Color(1.0f, 0.86f, 0.55f)),
                ("GiraffeR", new Vector2(-4.58f, 1.75f), GiraffeH, GiraffeR, new Color(1.0f, 0.80f, 0.62f)),
            };
            Vector3 eleFoot = Vector3.zero; float eleYaw = 0f;
            var partyFeet = new Dictionary<string, Vector3>();
            foreach (var p in party)
            {
                Vector3 foot = K(p.Item2.x, p.Item2.y);
                partyFeet[p.Item1] = foot;
                float yaw = LookYaw(foot, coalFoot);
                var m = Mark(marks, "L1_Mark_" + p.Item1, 1, StageMark.Kind.Character, foot, yaw, p.Item4,
                    p.Item1 == "Elephant" ? "elephant (sprays the water): front, left of centre, facing the coal imp, clear of the camera's view of the coal imp and the stove" : "giraffe: beside / behind the elephant so the coal imp, the spray and every head icon stay visible from the fight camera");
                Vector3 icon = foot + Vector3.up * (p.Item3 + 0.4f);
                Mark(m.transform, "L1_Icon_" + p.Item1, 1, StageMark.Kind.HeadIcon, icon, yaw, 0.25f, "gesture prompt above the head (move with the character mark)");
                StandIn(p.Item1, foot, yaw, p.Item3, p.Item4 * 2f, p.Item5, icon);
                if (p.Item1 == "Elephant") { eleFoot = foot; eleYaw = yaw; }
                CheckMark(m, p.Item3);
            }
            CheckMark(coalM, 1.5f);
            if (coalRoot == null) StandIn("Coal", coalFoot, 24f, 1.5f, 1.1f, new Color(0.3f, 0.28f, 0.34f), coalFoot + Vector3.up * 1.95f);

            // ---- spray paths: from the elephant's trunk to the coal imp and to the stove
            Vector3 fwd = Quaternion.Euler(0f, eleYaw, 0f) * Vector3.forward;
            Vector3 trunk = eleFoot + fwd * 0.75f + Vector3.up * 1.05f;
            var sprayCoal = MakePath(marks, "L1_Path_SprayCoal", 1, Arc(trunk, coalFoot + Vector3.up * 0.75f, 0.55f, 10), 0.3f, 7f, false, "water arc trunk -> coal imp (the game draws the spray along it)");
            var sprayStove = MakePath(marks, "L1_Path_SprayStove", 1, Arc(trunk, stoveM.transform.position + Vector3.up * 0.1f, 0.85f, 12), 0.3f, 7f, false, "water arc trunk -> burning stove");
            PreviewTube("SprayCoal", sprayCoal.points, 0.035f, "M_L_LanternLilac");
            PreviewTube("SprayStove", sprayStove.points, 0.035f, "M_L_LanternLilac");

            // ---- victory: through the hall, out of the open front door, across the portico and down to the parked train
            var walk = new List<Vector3>();
            foreach (var q in new[] { new Vector2(-1.5f, 0.4f), new Vector2(-1.1f, 2.6f), new Vector2(-0.2f, 4.3f), new Vector2(0f, 5.9f), new Vector2(0f, 6.9f),
                                      new Vector2(0f, 8.7f), new Vector2(0f, 9.9f), new Vector2(-1.4f, 10.9f), new Vector2(-2.6f, 11.9f), new Vector2(-3.4f, 13.2f) })   // left of the platform's middle lamp post
                walk.Add(K(q.x, q.y) + Vector3.up * 0.02f);
            var walkPath = MakePath(marks, "L1_Path_VictoryWalk", 1, walk, 1.3f, 1.1f, false, "after the win: the party walks in single file (Evaluate(d - k * 1.6)) out of the open front door to the platform; the train waits at the villa station");
            PathClearance(walkPath, GiraffeH, GiraffeR);
            // boarding spots beside the parked coaches (front coach = elephant, second = giraffes)
            Vector3 b0 = OnFloor(new Vector3(-2.4f, walk[walk.Count - 1].y + 0.5f, -118.8f), 0.8f);
            Mark(marks, "L1_Mark_Board_Elephant", 1, StageMark.Kind.Character, b0, 0f, ElephantR, "boarding: beside the elephant coach (front); adjust to the coach at run time if the start position changes");
            Mark(marks, "L1_Mark_Board_GiraffeL", 1, StageMark.Kind.Character, OnFloor(new Vector3(-3.8f, b0.y + 0.5f, -118.8f), 0.8f), 0f, GiraffeR, "boarding: second coach");
            Mark(marks, "L1_Mark_Board_GiraffeR", 1, StageMark.Kind.Character, OnFloor(new Vector3(-4.7f, b0.y + 0.5f, -118.8f), 0.8f), 0f, GiraffeR, "boarding: second coach");
            Note("L1: KitchenFight.SetProgress(hits / hitsNeeded) turns the stove fire, the smoke and the coal embers down separately; KitchenFight.Victory() puts all out. The coal imp is the boss object Coaster_Bosses/Boss_coal (its embers are its child L1_CoalEmbers).");

            // ---- the fight in the real kitchen (BossBattle uses these instead of building its own copy of the kitchen):
            //      the same places as the marks, Cam30 as the fight camera; cutscene 1 ends and cutscene 2 starts on them
            kitchenFight.hasLayout = true;
            kitchenFight.coalFoot = coalRoot != null ? coalRoot.transform.position : coalFoot;
            kitchenFight.elephantFoot = partyFeet["Elephant"];
            kitchenFight.giraffeLFoot = partyFeet["GiraffeL"];
            kitchenFight.giraffeRFoot = partyFeet["GiraffeR"];
            kitchenFight.cameraPos = fightCamPos; kitchenFight.cameraTarget = fightCamTgt; kitchenFight.cameraFov = KitchenFightFov;
            Log("  levels L1 fight layout: coal " + kitchenFight.coalFoot.ToString("F2") + ", elephant " + kitchenFight.elephantFoot.ToString("F2") + ", giraffes " + kitchenFight.giraffeLFoot.ToString("F2") + " / " + kitchenFight.giraffeRFoot.ToString("F2") + ", camera " + fightCamPos.ToString("F2") + " fov " + KitchenFightFov);

            // ---- continuous boarding gangway from the porch to the coach
            BuildL1StationSteps(root);

            camLevelSpecs.Add(new CamSpec { name = "Cam30_L1_KitchenFight", pos = fightCamPos, target = fightCamTgt, fov = KitchenFightFov, near = 0.1f });
            camLevelSpecs.Add(new CamSpec { name = "Cam31_L1_DoorToTrain", pos = HL(0.5f, 2.55f, 3.6f), target = new Vector3(-3.6f, b0.y + 0.8f, -117.6f), fov = 64f, near = 0.1f });
        }

        static readonly List<CamSpec> camLevelSpecs = new List<CamSpec>();
        const float KitchenFightFov = 58f;

        // The door opens onto a level terrace. One lateral flight leads up to the boarding deck.
        const float PorchTop = 2.68f, WalkTop = 2.98f;
        const float PlatformEdgeZ = -118.40f;

        static void BuildL1StationSteps(Transform root)
        {
            var mb = MakeL1StationSteps();
            var go = LevelMesh("L1_BoardingSteps", root, mb, true, "M_In_Trim", "M_In_Carpet", "M_In_Gold");
            AddTrisUnder(go.transform);
        }

        static MeshBuilder MakeL1StationSteps()
        {
            var mb = new MeshBuilder(3); // ivory stone, rose runner, brass
            const float left = -0.96f, right = 6.55f, front = -118.46f, back = -120.12f;
            const float porch = -122.60f, nosing = 1.28f, tread = 0.52f;
            const int count = 3;
            const float rise = (WalkTop - PorchTop) / count;
            const float apron = 0.17f, finish = 0.012f;
            const float completed = nosing + count * tread;

            void Box(int mat, float x0, float x1, float y0, float y1, float z0, float z1)
            {
                Vector3 lo = new Vector3(x0, y0, z0), hi = new Vector3(x1, y1, z1);
                mb.Box(mat, (lo + hi) * 0.5f, hi - lo);
            }

            // Give the turning terrace a flush entrance and keep the stair wholly outside the door.
            void Deck(float x0, float x1, float z0, float z1, float top, bool treadNose = false)
            {
                const float edge = 0.09f;
                Box(0, x0, x1, PorchTop - apron, top - finish, z0, z1);
                Box(0, x0, x1, top - finish, top, z0, z0 + edge);
                Box(0, x0, x1, top - finish, top, z1 - edge, z1);
                Box(1, x0, x1, top - finish, top, z0 + edge, z1 - edge);
                if (treadNose)
                    Box(2, x0 - 0.008f, x0 + 0.018f, top - 0.024f, top + 0.001f, z0 + 0.025f, z1 - 0.025f);
            }

            // The native porch ends here. Join its edge at the same height, then
            // rise outside the villa before the level turn towards the coaches.
            float ApproachHeight(float z) =>
                Mathf.SmoothStep(2.15f, PorchTop, Mathf.InverseLerp(porch, back, z));

            const int spans = 12;
            for (int i = 0; i < spans; i++)
            {
                float z0 = Mathf.Lerp(porch, back, (float)i / spans);
                float z1 = Mathf.Lerp(porch, back, (float)(i + 1) / spans);
                Vector3 A(float x) => new Vector3(x, ApproachHeight(z0), z0);
                Vector3 B(float x) => new Vector3(x, ApproachHeight(z1), z1);
                void Top(int material, float x0, float x1) =>
                    mb.QuadFacing(material, A(x0), B(x0), B(x1), A(x1), Vector3.up);

                Top(0, left, left + 0.09f);
                Top(1, left + 0.09f, nosing - 0.09f);
                Top(0, nosing - 0.09f, nosing);
                Vector3 lower = Vector3.down * apron;
                mb.QuadFacing(0, A(left), A(left) + lower, B(left) + lower, B(left), Vector3.left);
                mb.QuadFacing(0, A(nosing), B(nosing), B(nosing) + lower, A(nosing) + lower, Vector3.right);
                mb.QuadFacing(0, A(left) + lower, A(nosing) + lower, B(nosing) + lower, B(left) + lower, Vector3.down);
            }
            Deck(left, nosing, back, front, PorchTop);
            for (int i = 0; i < count; i++)
                Deck(nosing + i * tread, nosing + (i + 1) * tread, back, front, PorchTop + (i + 1) * rise, true);
            Deck(completed, right, back, front, WalkTop);

            // The material below the raised deck reads as an arcade, with plinths and a continuous cornice.
            foreach (float x in new[] { left + 0.15f, nosing - 0.14f, completed + 0.04f, 4.61f, right - 0.15f })
            {
                float innerZ = x < nosing ? porch + 0.20f : back + 0.18f;
                foreach (float z in new[] { innerZ, front - 0.18f })
                {
                    float floor = PlazaDeckTop - 0.01f, beam = ApproachHeight(z) - apron;
                    Box(0, x - 0.12f, x + 0.12f, floor, floor + 0.095f, z - 0.12f, z + 0.12f);
                    Box(0, x - 0.081f, x + 0.081f, floor + 0.095f, beam, z - 0.081f, z + 0.081f);
                    Box(0, x - 0.125f, x + 0.125f, beam - 0.10f, beam, z - 0.125f, z + 0.125f);
                    Box(2, x - 0.09f, x + 0.09f, beam - 0.119f, beam - 0.099f, z - 0.09f, z + 0.09f);
                }
            }
            Box(2, left + 0.008f, right - 0.008f, PorchTop - apron + 0.037f, PorchTop - apron + 0.054f, front, front + 0.004f);

            const float railH = 0.54f, railInset = 0.070f;
            const float nearRail = back + railInset, farRail = front - railInset;
            float FootHeight(float x)
            {
                if (x < nosing) return PorchTop;
                return PorchTop + rise * Mathf.Min(count, 1 + Mathf.FloorToInt((x - nosing) / tread));
            }
            // The handrail pitches continuously while each baluster stands on the tread directly below it.
            float RailBase(float x) => PorchTop + (WalkTop - PorchTop) * Mathf.Clamp01((x - (nosing - 0.5f * tread)) / (count * tread));
            void Rod(Vector3 a, Vector3 b, float radius) =>
                mb.Tube(2, new List<Vector3> { a, b }, radius, 10);
            void Rail(params Vector2[] line)
            {
                var posts = new List<Vector2> { line[0] };
                for (int k = 1; k < line.Length; k++)
                {
                    int bays = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(line[k - 1], line[k]) / 0.78f));
                    for (int b = 1; b <= bays; b++)
                        posts.Add(Vector2.Lerp(line[k - 1], line[k], (float)b / bays));
                }
                var caps = new List<Vector3>();
                var sills = new List<Vector3>();
                Vector3 At(Vector2 p, float h) => new Vector3(p.x, (p.y < back ? ApproachHeight(p.y) : RailBase(p.x)) + h, p.y);
                for (int k = 0; k < posts.Count; k++)
                {
                    var p = posts[k];
                    var foot = new Vector3(p.x, (p.y < back ? ApproachHeight(p.y) : FootHeight(p.x)), p.y);
                    var cap = At(p, railH);
                    Box(0, p.x - 0.049f, p.x + 0.049f, foot.y - 0.006f, foot.y + 0.064f, p.y - 0.049f, p.y + 0.049f);
                    Rod(foot + Vector3.up * 0.056f, cap, 0.028f);
                    mb.Sphere(0, cap + Vector3.up * 0.025f, Vector3.one * 0.044f, 2);
                    caps.Add(cap); sills.Add(At(p, 0.13f));
                    if (k == 0) continue;
                    for (int n = 1; n <= 2; n++)
                    {
                        var picket = Vector2.Lerp(posts[k - 1], p, n / 3f);
                        Rod(At(picket, 0.13f), At(picket, railH), 0.012f);
                    }
                }
                mb.Tube(2, caps, 0.031f, 10);
                mb.Tube(2, sills, 0.018f, 8);
            }

            Rail(new Vector2(left + railInset, -122.26f), new Vector2(left + railInset, farRail),
                new Vector2(nosing - tread * 0.5f, farRail), new Vector2(nosing + (count - 0.5f) * tread, farRail));
            Rail(new Vector2(nosing - tread * 0.5f, -122.26f), new Vector2(nosing - tread * 0.5f, nearRail),
                new Vector2(nosing + (count - 0.5f) * tread, nearRail), new Vector2(right - railInset, nearRail));
            return mb;
        }

        // Refresh the shared mesh without rebuilding the house, encounter or track.
        public static void RefreshL1BoardingMesh()
        {
            const string meshName = "L1_BoardingSteps";
            var asset = AssetDatabase.LoadAssetAtPath<Mesh>(Root + "/Generated_SnowRidge/Meshes/" + meshName + ".asset");
            if (!asset) throw new InvalidOperationException("Cannot find the boarding mesh");
            var mesh = MakeL1StationSteps().ToMesh(meshName);
            if (mesh.bounds.max.z > PlatformEdgeZ)
                throw new InvalidOperationException("Boarding mesh reaches into the train envelope");
            EditorUtility.CopySerialized(mesh, asset);
            UnityEngine.Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
            Debug.Log("Level 1 station boarding mesh updated: " + asset.bounds);
        }

        /// <summary>A small cluster of flame tongues (WinterFairyTale/CandleFlame: uv0.x height, uv2 offset from the root,
        /// colour a = 1 flame / 0 halo shell). The object's origin is the flames' root, so scaling it shrinks them in place.</summary>
        static GameObject FlameCluster(string name, Transform parent, Vector3 root, float height, float radius, int tongues, int seed)
        {
            var rnd = new System.Random(seed);
            var verts = new List<Vector3>(); var cols = new List<Color>(); var uv0 = new List<Vector2>(); var offs = new List<Vector3>(); var tris = new List<int>();
            // vertex colours are linear (no gamma conversion like SetColor): these read coral -> orange -> warm gold on screen
            Color c0 = new Color(1.0f, 0.18f, 0.05f), c1 = new Color(1.0f, 0.34f, 0.07f), c2 = new Color(1.0f, 0.58f, 0.2f);
            void Tongue(Vector3 b, float h, float r, bool halo)
            {
                int seg = halo ? 10 : 12, rings = halo ? 8 : 12, start = verts.Count;
                for (int i = 0; i <= rings; i++)
                {
                    float t = i / (float)rings;
                    float rr = (t < 0.3f ? 0.45f + 0.55f * Mathf.Sin(t / 0.3f * Mathf.PI * 0.5f) : Mathf.Pow(1f - (t - 0.3f) / 0.7f, 1.2f)) * r;
                    if (halo) rr = rr * 1.8f + 0.02f;
                    for (int j = 0; j < seg; j++)
                    {
                        float th = j * Mathf.PI * 2f / seg;
                        var p = b + new Vector3(Mathf.Cos(th) * rr, t * h * (halo ? 1.15f : 1f), Mathf.Sin(th) * rr);
                        verts.Add(p); offs.Add(p); uv0.Add(new Vector2(t, 0f));
                        var c = t < 0.45f ? Color.Lerp(c0, c1, t / 0.45f) : Color.Lerp(c1, c2, (t - 0.45f) / 0.55f);
                        c.a = halo ? 0f : 1f;
                        cols.Add(c);
                    }
                }
                for (int i = 0; i < rings; i++)
                    for (int j = 0; j < seg; j++)
                    {
                        int a = start + i * seg + j, bb = start + i * seg + (j + 1) % seg, cc = start + (i + 1) * seg + (j + 1) % seg, d = start + (i + 1) * seg + j;
                        tris.Add(a); tris.Add(d); tris.Add(cc); tris.Add(a); tris.Add(cc); tris.Add(bb);
                    }
            }
            Tongue(Vector3.zero, height, radius * 0.9f, false);
            for (int k = 0; k < tongues; k++)
            {
                float a = k * Mathf.PI * 2f / tongues + (float)rnd.NextDouble() * 0.5f;
                Vector3 b = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
                Tongue(b, height * (0.45f + 0.35f * (float)rnd.NextDouble()), radius * 0.55f, false);
            }
            Tongue(Vector3.zero, height, radius * 1.1f, true);
            var m = new Mesh { name = name };
            m.SetVertices(verts); m.SetColors(cols); m.SetUVs(0, uv0); m.SetUVs(2, offs);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            if (Vector3.Dot(m.normals[3], new Vector3(verts[3].x, 0f, verts[3].z)) < 0f)
            {
                for (int i = 0; i < tris.Count; i += 3) { int tmp = tris[i + 1]; tris[i + 1] = tris[i + 2]; tris[i + 2] = tmp; }
                m.SetTriangles(tris, 0); m.RecalculateNormals();
            }
            m.bounds = new Bounds(new Vector3(0f, height * 0.5f, 0f), new Vector3(radius * 6f, height * 1.8f, radius * 6f));
            AssetDatabase.CreateAsset(m, Gen + "/Meshes/" + name + ".asset");
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = root;
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Mat("M_L_StoveFlame");
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        /// <summary>Soft glow quad (white vertex colours so static batching never blackens it), facing rot's +Z... -Z side.</summary>
        static Renderer HaloQuad(string name, Transform parent, Vector3 pos, Quaternion rot, Vector2 size, string mat)
        {
            var q = new Mesh { name = name };
            q.SetVertices(new List<Vector3> { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) });
            q.SetUVs(0, new List<Vector2> { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) });
            q.SetColors(new List<Color> { Color.white, Color.white, Color.white, Color.white });
            q.SetTriangles(new[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 }, 0);   // both sides
            q.RecalculateNormals(); q.RecalculateBounds();
            AssetDatabase.CreateAsset(q, Gen + "/Meshes/" + name + ".asset");
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = q;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Mat(mat);
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mr;
        }

        // ================================================================== L2 forest
        // ================================================================== L2 v2: the mist stop
        // Isabel's campfire game is played on its own stage (BossBattle -> ShowcaseMaze), so the world only needs the stop,
        // the closed track, the giant (big form) in front of the misty forest, the sign, the mist itself and the walk lines
        // (drop-off -> mist, mist -> pickup). No lamps here: the forest is lit by the sky only.
        static void BuildLevel2(Transform root, Transform envRoot)
        {
            var marks = Group("Marks", root);

            // ---- the track is closed beyond the stop: buffer barrier across the rails
            int stubEnd = -1;
            for (int i = 0; i < coaster.n; i++) if (CoasterHidden(coaster, i)) { stubEnd = i - 1; break; }
            Vector3 railEnd = stubEnd >= 0 ? coaster.P[stubEnd] : new Vector3(ForestBarrierXZ.x, H(ForestBarrierXZ.x, ForestBarrierXZ.y) + 1f, ForestBarrierXZ.y);
            Vector3 tdir = stubEnd > 0 ? coaster.T[stubEnd] : Vector3.right; tdir.y = 0f; tdir.Normalize();
            Vector3 side = new Vector3(tdir.z, 0f, -tdir.x);   // right of travel
            {
                var mb = new MeshBuilder(3);
                Vector3 c = railEnd + tdir * 1.1f;
                float gy = H(c.x, c.z);
                float top = railEnd.y + 1.45f;
                foreach (float s in new[] { -1f, 1f })
                {
                    Vector3 p = c + side * s * 1.7f;
                    mb.Tube(0, new[] { new Vector3(p.x, gy - 0.3f, p.z), new Vector3(p.x, top + 0.25f, p.z) }, 0.1f, 8);
                    mb.Sphere(0, new Vector3(p.x, top + 0.32f, p.z), Vector3.one * 0.13f, 1);   // plain iron knobs (no warning lamps)
                }
                for (int k = 0; k < 8; k++)
                {
                    float a = -1.7f + k * 3.4f / 8f, b = a + 3.4f / 8f;
                    mb.Tube(k % 2 == 0 ? 1 : 2, new[] { c + side * a + Vector3.up * (top - c.y), c + side * b + Vector3.up * (top - c.y) }, 0.075f, 8);
                }
                Vector3 xc = new Vector3(c.x, railEnd.y + 0.7f, c.z);
                foreach (float s in new[] { -1f, 1f })
                {
                    mb.Push(xc, Quaternion.LookRotation(tdir, Vector3.up) * Quaternion.Euler(0f, 0f, s * 30f), Vector3.one);
                    mb.Box(1, Vector3.zero, new Vector3(2.2f, 0.26f, 0.06f));
                    mb.Box(2, new Vector3(0f, 0f, -0.035f), new Vector3(0.5f, 0.27f, 0.02f));
                    mb.Pop();
                }
                LevelMesh("L2_TrackBarrier", root, mb, true, "M_L_Iron", "M_L_BarrierRed", "M_L_BarrierWhite");
                Mark(marks, "L2_Mark_TrackClosed", 2, StageMark.Kind.Obstacle, xc, Quaternion.LookRotation(-tdir), 1.8f, "closed track: the train stops at the mist stop; after the campfire game it is moved to the forest pickup station (the closed track beyond is built but never driven)", Vector2.zero);
            }

            // ---- the sign, right of the platform's far end, turned to the parked riders
            Vector3 eye = Vector3.zero;
            {
                foreach (var sct in coaster.sections) if (sct.label == "Station_MistDrop") { int im = Idx(coaster, sct.last) - Mathf.RoundToInt(3f / coaster.sp); eye = coaster.P[Mathf.Max(0, im)] + Vector3.up * 1.55f; }
                if (eye == Vector3.zero) eye = railEnd - tdir * 4f + Vector3.up * 1.55f;
                float gy = H(ForestSignXZ.x, ForestSignXZ.y);
                Vector3 c = new Vector3(ForestSignXZ.x, gy, ForestSignXZ.y);
                float yaw = LookYaw(c, eye);
                var mb = new MeshBuilder(2);
                mb.Push(c, Quaternion.Euler(0f, yaw, 0f), Vector3.one);
                foreach (float sx in new[] { -1.25f, 1.25f }) mb.Tube(0, new[] { new Vector3(sx, -0.3f, -0.27f), new Vector3(sx, 3.15f, -0.27f) }, 0.09f, 8);
                mb.Box(0, new Vector3(0f, 2.0f, -0.12f), new Vector3(2.85f, 1.65f, 0.1f));
                mb.Box(1, new Vector3(0f, 2.88f, -0.12f), new Vector3(3.0f, 0.1f, 0.18f));
                mb.Pop();
                LevelMesh("L2_Sign_Posts", root, mb, true, "M_L_Timber", "M_L_VendTrim");
                var tex = SignTexture("L2_SignText", new[] { "TRACK CLOSED", "Next station: walk on" }, "Walk through the misty forest to the next station", 1024, 576);
                var face = SignFace("L2_Sign_Face", root, c + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 2.0f, -0.06f), Quaternion.Euler(0f, yaw, 0f), new Vector2(2.67f, 1.5f), tex);
                Mark(marks, "L2_Mark_Sign", 2, StageMark.Kind.UIPanel, face.transform.position, face.transform.rotation, 0.3f,
                    "the closed-track sign (text baked into " + Gen + "/Textures/L2_SignText.png)", new Vector2(2.67f, 1.5f));
            }

            // ---- the mist: slow lilac banks along the closed track, over the mist stop and the whole misty forest
            var hidden = new List<Vector3>();
            for (int i = 0; i < coaster.n; i++) if (CoasterHidden(coaster, i)) hidden.Add(coaster.P[i]);
            {
                var mistRoot = Group("L2_Mist", root);
                int banks = 0, total = 0;
                // one emitter every ~9 m along the closed track (plus two at the giant's back), each a low box of mist
                var spots = new List<Vector3>();
                if (hidden.Count > 0)
                {
                    float acc = 9f; Vector3 prev = hidden[0];
                    foreach (var p in hidden) { acc += Vector3.Distance(prev, p); prev = p; if (acc >= 9f) { spots.Add(p); acc = 0f; } }
                }
                spots.Add(railEnd + tdir * 3f + side * 4.5f); spots.Add(railEnd + tdir * 3f - side * 5f);
                int alongSpan = spots.Count;
                // and a grid over the whole misty forest, so it reads as one big fog bank from the stop and from above
                for (float x = MistMin.x + 4f; x < MistMax.x - 1f; x += 8f)
                    for (float z = MistMin.y + 4f; z < MistMax.y - 1f; z += 8f)
                    {
                        var q = new Vector3(x, 0f, z);
                        if (spots.Any(o => new Vector2(o.x - x, o.z - z).sqrMagnitude < 16f)) continue;
                        spots.Add(q);
                    }
                foreach (var sp in spots)
                {
                    float gy = H(sp.x, sp.z);
                    var ps = MakePS("L2_MistBank_" + banks, mistRoot, new Vector3(sp.x, gy + 1.8f, sp.z), Mat("M_L_ForestMist"));
                    var mm = ps.main;
                    mm.loop = true; mm.prewarm = true;
                    mm.startLifetime = new ParticleSystem.MinMaxCurve(16f, 24f);
                    mm.startSpeed = 0f;
                    mm.startSize = new ParticleSystem.MinMaxCurve(7f, 12f);
                    mm.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
                    mm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.98f, 0.94f, 1f, 0.95f), new Color(0.88f, 0.84f, 0.99f, 0.8f));
                    mm.maxParticles = 14;
                    mm.simulationSpace = ParticleSystemSimulationSpace.World;
                    var me = ps.emission; me.rateOverTime = 0.75f;
                    var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(12f, 2.8f, 12f);
                    var mv = ps.velocityOverLifetime; mv.enabled = true; mv.space = ParticleSystemSimulationSpace.World;
                    mv.x = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f); mv.y = new ParticleSystem.MinMaxCurve(0f, 0.04f); mv.z = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);
                    var col = ps.colorOverLifetime; col.enabled = true;
                    var grad = new Gradient();
                    grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                        new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
                    col.color = new ParticleSystem.MinMaxGradient(grad);
                    ps.GetComponent<ParticleSystemRenderer>().maxParticleSize = 0.9f;
                    banks++; total += mm.maxParticles;
                }
                Log("  levels L2: mist " + banks + " banks (" + alongSpan + " along the closed track, " + (banks - alongSpan) + " over the mist stop and the misty forest; " + total + " particles max), no lamps in the forest");
                // L2 v3: and a fog that thickens round any camera inside the misty forest (the mist stop's seats included)
                var zf = mistRoot.gameObject.AddComponent<MistZoneFog>();
                zf.approach = new Vector4(16f, -99f, 98f, -31f);
                zf.daylight = GameObject.Find("Sun_WarmKey")?.GetComponent<Light>();
                zf.fogColor = new Color(0.48f, 0.49f, 0.64f);
                zf.edgeDensity = 0.024f;
                zf.zone = new Vector4(MistMin.x - 2f, MistMin.y - 2f, MistMax.x + 2f, MistMax.y + 2f);
                zf.deep = new Vector4(84f, -54f, 126f, -8f);
                Log("  levels L2: mist zone fog " + zf.zone + " (deep " + zf.deep + "), exp2 " + zf.edgeDensity + " .. " + zf.deepDensity);
            }

            // ---- the campfire maze in the misty forest (Isabel's game plays here, in the world: ShowcaseStageLayout)
            List<Vector3> solution, exitWalk;
            var layout = BuildMistMaze(root, out solution, out exitWalk);

            // ---- marks and paths
            Vector3 dropSpot = OnFloor(new Vector3(WalkInXZ[0].x, railEnd.y + 0.6f, WalkInXZ[0].y), 1.2f);
            Mark(marks, "L2_Mark_DropOff", 2, StageMark.Kind.Spot, dropSpot, 90f, 1.2f, "the party steps off here (mist stop platform, north deck: the giant's side)");
            var gpos = GameObject.Find("Coaster_Bosses/Boss_giant");
            if (gpos != null)
                Mark(marks, "L2_Mark_GiantBig", 2, StageMark.Kind.Character, gpos.transform.position, gpos.transform.eulerAngles.y, 1.5f, "the giant's big form stands here, in front of the misty forest (Coaster_Bosses/Boss_giant); talk to him, then the campfire game starts");
            Vector3 mistIn = solution[0], mistOut = solution[solution.Count - 1];
            ClearBladesNear(new List<Vector3> { mistIn, mistOut }, 1.75f);         // the gathering spots at both ends of the maze
            var inM = Mark(marks, "L2_Mark_MistEntrance", 2, StageMark.Kind.Exit, mistIn, 90f, 1.2f, "the campfire maze's entry (Isabel's 'S'): the campfire game starts here (L2_MazeLayout)");
            var outM = Mark(marks, "L2_Mark_MistExit", 2, StageMark.Kind.Exit, mistOut, 90f, 1.2f, "the maze's exit (Isabel's 'E'), at the foot of the steps up to the forest pickup deck");
            Vector3 pickSpot = exitWalk[exitWalk.Count - 1];
            var pickM = Mark(marks, "L2_Mark_Pickup", 2, StageMark.Kind.Spot, pickSpot, 0f, 1.2f,
                "forest pickup (west deck): the game's boarding spot at the end of the maze; the friends, the giraffes and the elephant board the train here");
            foreach (var m in new[] { inM, outM }) CheckMark(m, GiraffeH);

            var walkIn = WalkInXZ.Select(p => new Vector3(p.x, H(p.x, p.y) + 0.02f, p.y)).ToList();
            walkIn.RemoveAt(0);                         // the party steps down off the deck at the drop-off (a game-side animation)
            walkIn.Add(mistIn);
            var pIn = MakePath(marks, "L2_Path_WalkIn", 2, walkIn, 2.0f, 1.1f, false, "below the mist stop's north deck -> past the giant's east side -> the maze entry");
            var pMist = MakePath(marks, "L2_Path_ThroughMist", 2, solution, 1.8f, 1.0f, false, "the campfire's route through the maze: entry -> the light's six clearings -> the final meeting -> the exit (Isabel's rows in L2_MazeLayout)");
            var walkOut = new List<Vector3> { mistOut };
            walkOut.AddRange(exitWalk);
            var pOut = MakePath(marks, "L2_Path_ToPickup", 2, walkOut, 2.0f, 1.0f, false, "the maze exit -> the steps -> the forest pickup's west deck (the boarding spot)");
            int mown = ClearBladesAlong(new[] { pIn, pMist, pOut }, GiraffeR + 0.45f);
            Log("  levels L2: " + mown + " frost-grass triangles cleared along the walk paths");
            PathClearance(pIn, GiraffeH, GiraffeR + 0.3f);
            Note("L2: the mist stop (Station_MistDrop). The giant's big form waits in front of the misty forest (L2_Mark_GiantBig); after the talk Isabel's campfire game runs IN the world (L2_MazeLayout: ShowcaseStageLayout station 2, playInWorld) with the main camera, from the maze entry (L2_Mark_MistEntrance) to the boarding spot on the forest pickup's deck (L2_Mark_Pickup). The closed track (built, never driven) runs round the maze to Station_ForestPickup; the train is moved there (StoryFlowGlue / Cut4_Forest in the team scene, DigiPhantTrackBridge.SkipWalk in the generated scene). Paths L2_Path_WalkIn / L2_Path_ThroughMist / L2_Path_ToPickup.");

            camLevelSpecs.Add(new CamSpec { name = "Cam32_L2_MistStop", pos = eye + new Vector3(-6.5f, 1.2f, -3.2f), target = railEnd + tdir * 6f + Vector3.up * 1.6f, fov = 58f });
            camLevelSpecs.Add(new CamSpec { name = "Cam33_L2_GiantAtTheMist", pos = eye + new Vector3(-0.5f, 0.1f, -0.9f), target = (gpos != null ? gpos.transform.position : railEnd) + Vector3.up * 2.2f, fov = 60f });
            camLevelSpecs.Add(new CamSpec { name = "Cam34_L2_ForestOverview", pos = new Vector3(18f, H(18f, -132f) + 30f, -138f), target = new Vector3(55f, H(55f, -70f), -70f), fov = 58f });
            camLevelSpecs.Add(new CamSpec { name = "Cam42_L2_MistForest_TopDown", pos = new Vector3(101f, 105f, -29.5f), target = new Vector3(101f, 0f, -29f), fov = 40f });
            // L2 v3: inside the maze (eye height of the game's follow camera), the maze exit onto the pickup deck, the closed track
            Vector2 m3 = MazeCellXZ(MazeFind('3')), mE = MazeCellXZ(MazeFind('E'));
            camLevelSpecs.Add(new CamSpec { name = "Cam43_L2_InsideMaze", pos = new Vector3(m3.x - 0.3f, H(m3.x, m3.y) + 2.1f, m3.y + 4.6f), target = new Vector3(m3.x + 2.9f, H(m3.x, m3.y) + 1.1f, m3.y - 2.5f), fov = 56f, near = 0.1f });
            camLevelSpecs.Add(new CamSpec { name = "Cam44_L2_MazeExitToPickup", pos = new Vector3(mE.x - 4.2f, H(mE.x, mE.y) + 2.2f, mE.y - 1.2f), target = new Vector3(mazeDeckInnerX + 1f, mazeDeckTop + 1.2f, mE.y + 1.5f), fov = 60f, near = 0.1f });
            camLevelSpecs.Add(new CamSpec { name = "Cam45_L2_ClosedTrackIntoForest", pos = eye + new Vector3(-3.0f, 2.6f, -6.5f), target = new Vector3(110f, H(110f, -48f) + 1.5f, -46f), fov = 55f });
        }

        // ================================================================== the big forest along the run to the mist stop
        /// <summary>Dense Snow Ridge firs over the flat between the villa and the mist stop (and thick round the mist), off the
        /// track by the train's clearance, off the walk lines and the hidden span by a footpath's width.</summary>
        static int ScatterStoryForest(Dictionary<string, GameObject> firPrefab, Dictionary<string, float> firHeight, Transform treesRoot, ref float minTreeGap)
        {
            if (!LevelsOn || firPrefab.Count == 0) return 0;
            var names = firPrefab.Keys.ToList();
            var rnd = new System.Random(2612);
            var hidden = new List<Vector2>();
            for (int i = 0; i < coaster.n; i++) if (CoasterHidden(coaster, i)) hidden.Add(new Vector2(coaster.P[i].x, coaster.P[i].z));
            var placed = new List<Vector3>();   // x, z, radius
            foreach (var t in treesRoot.GetComponentsInChildren<LODGroup>()) placed.Add(new Vector3(t.transform.position.x, t.transform.position.z, 1.6f));
            int n = 0, tries = 0;
            Rect area = new Rect(4f, -126f, 104f, 116f);
            while (tries++ < 9000 && n < 420)
            {
                float x = area.xMin + (float)rnd.NextDouble() * area.width, z = area.yMin + (float)rnd.NextDouble() * area.height;
                var q = new Vector2(x, z);
                if (Vector2.Distance(q, PlazaC) < 30f) continue;                 // the villa's plaza
                if (LakeSDF(x, z) < 6f) continue;
                // L2 v3: the tall misty forest round the mist stop, the maze and the pickup is Isabel's tall spruces (planted
                // with the maze); the rest of the forest run grows a little taller than before (7-12 m)
                if (TallForest(q) || x > 108f) continue;
                float hgt = 7.0f + 5.0f * (float)rnd.NextDouble();
                float r0 = 0.36f * hgt;
                float spacing = 3.4f;
                bool tooClose = false;
                foreach (var p in placed) if ((p.x - x) * (p.x - x) + (p.y - z) * (p.y - z) < (spacing + 0.3f * (r0 + p.z)) * (spacing + 0.3f * (r0 + p.z))) { tooClose = true; break; }
                if (tooClose) continue;
                if (hidden.Count > 1)
                {
                    float dh = float.MaxValue;
                    for (int i = 1; i < hidden.Count; i++) dh = Mathf.Min(dh, DistSeg(q, hidden[i - 1], hidden[i]));
                    if (dh < 2.2f + r0 * 0.6f) continue;                       // the closed track through the misty forest stays open
                }
                Vector3 pos = new Vector3(x, H(x, z) - 0.05f, z);
                float gap = TreeTrackGap(pos, hgt, r0);
                if (gap < 0.9f) continue;
                if (LevelsKeepOut(pos, r0)) continue;
                string nm = names[rnd.Next(names.Count)];
                float s = hgt / firHeight[nm];
                var t = (GameObject)PrefabUtility.InstantiatePrefab(firPrefab[nm], treesRoot);
                t.transform.position = pos;
                t.transform.rotation = Quaternion.Euler(((float)rnd.NextDouble() - 0.5f) * 3f, (float)rnd.NextDouble() * 360f, ((float)rnd.NextDouble() - 0.5f) * 3f);
                t.transform.localScale = new Vector3(s, s * (0.92f + 0.16f * (float)rnd.NextDouble()), s);
                placed.Add(new Vector3(x, z, r0));
                minTreeGap = Mathf.Min(minTreeGap, gap);
                n++;
            }
            return n;
        }

        /// <summary>The misty forest: a band round the hidden span from the barrier to the pickup station.</summary>
        static bool MistBox(Vector2 q, float margin)
        {
            return q.x > MistMin.x - margin && q.x < MistMax.x + margin && q.y > MistMin.y - margin && q.y < MistMax.y + margin;
        }

        // ================================================================== sign text texture (OS font, rendered once)
        static Texture2D SignTexture(string name, string[] lines, string small, int W, int Hh)
        {
            string path = Gen + "/Textures/" + name + ".png";
            var font = Font.CreateDynamicFontFromOSFont(new[] { "PingFang SC", "Hiragino Sans GB", "STHeiti", "Arial Unicode MS", "Arial" }, 96);
            var holder = new GameObject("_SignRender");
            holder.transform.position = new Vector3(0f, -900f, 0f);
            const int layer = 31;
            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.transform.SetParent(holder.transform, false);
            cam.transform.localPosition = new Vector3(0f, 0f, -5f);
            cam.orthographic = true; cam.orthographicSize = 0.5f * Hh / W * 10f; cam.aspect = (float)W / Hh;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(1.0f, 0.95f, 0.93f);
            cam.cullingMask = 1 << layer; cam.nearClipPlane = 0.1f; cam.farClipPlane = 20f;
            cam.enabled = false;
            var cd = cam.GetUniversalAdditionalCameraData(); cd.renderPostProcessing = false; cd.antialiasing = AntialiasingMode.None;
            float halfH = cam.orthographicSize;
            int nl = lines.Length;
            for (int i = 0; i < nl + (small != null ? 1 : 0); i++)
            {
                bool sm = i == nl;
                var go = new GameObject("Line" + i);
                go.layer = layer;
                go.transform.SetParent(holder.transform, false);
                float y = sm ? -halfH * 0.68f : halfH * (nl == 1 ? 0.12f : 0.42f - i * 0.62f);
                go.transform.localPosition = new Vector3(0f, y, 0f);
                var tm = go.AddComponent<TextMesh>();
                tm.font = font; tm.text = sm ? small : lines[i];
                tm.fontSize = sm ? 44 : 96;
                tm.characterSize = sm ? 0.075f : (nl == 1 ? 0.11f : 0.085f);
                tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center;
                tm.color = sm ? new Color(0.45f, 0.30f, 0.50f) : new Color(0.62f, 0.18f, 0.36f);
                go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            }
            // a rounded frame line just inside the edge
            var rt = new RenderTexture(W, Hh, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            cam.targetTexture = rt;
            foreach (var tm in holder.GetComponentsInChildren<TextMesh>()) font.RequestCharactersInTexture(tm.text, tm.fontSize);
            try { cam.Render(); cam.Render(); } catch (Exception e) { Log("  WARN levels: sign render " + e.Message); }
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(W, Hh, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, Hh), 0, 0);
            Color frame = new Color(0.86f, 0.62f, 0.72f);
            for (int x = 0; x < W; x++) for (int t = 10; t < 18; t++) { tex.SetPixel(x, t, frame); tex.SetPixel(x, Hh - 1 - t, frame); }
            for (int y = 10; y < Hh - 10; y++) for (int t = 10; t < 18; t++) { tex.SetPixel(t, y, frame); tex.SetPixel(W - 1 - t, y, frame); }
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            rt.Release(); UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(holder);
            File.WriteAllBytes(Path.Combine(ProjectRoot, path), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null) { imp.wrapMode = TextureWrapMode.Clamp; imp.mipmapEnabled = true; imp.anisoLevel = 4; imp.SaveAndReimport(); }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>A textured quad (URP Lit) for signs and photos; its readable side faces rot's -Z... i.e. toward a viewer
        /// standing in front of the object along -forward.</summary>
        static GameObject SignFace(string name, Transform parent, Vector3 pos, Quaternion rot, Vector2 size, Texture2D tex)
        {
            var m = new Material(litShader) { name = "M_" + name };
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.25f);
            AssetDatabase.CreateAsset(m, Gen + "/Materials/M_" + name + ".mat");
            mats["M_" + name] = m;
            var q = new Mesh { name = name };
            float hx = size.x * 0.5f, hy = size.y * 0.5f;
            // readable from +Z (the viewer stands on the +Z side of the face)
            q.SetVertices(new List<Vector3> { new Vector3(hx, -hy, 0f), new Vector3(-hx, -hy, 0f), new Vector3(-hx, hy, 0f), new Vector3(hx, hy, 0f) });
            q.SetUVs(0, new List<Vector2> { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) });
            q.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            q.RecalculateNormals(); q.RecalculateBounds();
            if (Vector3.Dot(q.normals[0], Vector3.forward) < 0f) { q.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0); q.RecalculateNormals(); }
            q.RecalculateTangents();
            AssetDatabase.CreateAsset(q, Gen + "/Meshes/" + name + ".asset");
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            go.AddComponent<MeshFilter>().sharedMesh = q;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }
    }
}
