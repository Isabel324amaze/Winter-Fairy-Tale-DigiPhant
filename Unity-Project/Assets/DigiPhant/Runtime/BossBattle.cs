using System.Collections.Generic;
using UnityEngine;
using WinterFairyTale;

namespace DigiPhant
{
internal sealed partial class BossBattle
{
    internal static BossBattle Active { get; private set; }
    const float Window = 1.5f, EarlyPressGrace = .55f;
    // TDF: three battle signs. Bits match bridge.py's bossPoses (3 bits per rider).
    internal const int Fist = 0, Palm = 1, Vee = 2;
    // Large-movement version: the three signs are the left arm, the right arm and both arms.
    static readonly string[] PoseNames = { "Left arm", "Right arm", "Both arms" };
    sealed class Cue
    {
        public int role;
        public float drop;
        public float due;
        public float hitAt = float.NegativeInfinity;
        public bool hit => !float.IsNegativeInfinity(hitAt);
        public int pose;
        public bool together;
    }
    readonly List<Cue> cues = new();
    readonly Queue<float> arrivals = new();
    readonly float[] lastHit = { -100, -100, -100, -100 };
    readonly float[,] released = new float[4, 3];
    readonly int[] heldPoses = new int[4];
    readonly Cue[,] bufferedPresses = new Cue[4, 3];
    readonly List<Object> owned = new();
    readonly List<(int litres, int capacity)> buckets = new();
    System.Random random;
    BossActor enemy;
    RenderTexture screen;
    Texture plate, bucketIcon, medallion;
    readonly Texture[] poseIcons = new Texture[3];
    float queuedShot = float.PositiveInfinity;
    int queuedStrength;
    AudioSource splashAudio;
    AudioClip splash;
    float clock, nextWave, shotAt = -100, finishAt = float.PositiveInfinity;
    int goal, hits, impacts, required, initialWater, waves, lateGroupWaves;
    string title;
    // TDF story beats and the big-to-small change at the end
    Story.Line[] introLines, outroLines;
    float introEnd, transformAt = float.PositiveInfinity, outroStart = float.PositiveInfinity, teamSplashAt = -100;
    bool poseSupport;
    const float TransformTime = 1.25f;
    // WFT: the coal fight is played in the real kitchen (Zone9_Levels/L1_Kitchen, KitchenFight's layout) with the game's own
    // camera, instead of in a copy of the kitchen drawn by a separate camera over the whole screen. The story's kitchen
    // talk (cutscene 1) ends as the coal imp jumps out of the smoke: the fight opens with that pop, the boss warning card
    // (BossRideNotice, moved here from the end of the opening film), then the intro lines. At the end the picture goes to
    // black and the boarding cutscene starts in the same frame (WorldFightOver).
    internal bool World { get; private set; }
    internal static event System.Action<BossActor> WorldFightOver;
    WinterFairyTale.KitchenFight kitchenFx;
    MonoBehaviour host;
    Camera worldCam;
    float savedFov = -1, savedNear;
    const float WorldLead = BossRideNotice.WarningSeconds + .35f, HandoverFade = .45f;
    float Lead => World ? WorldLead : 0f;
    Matrix4x4 hudMatrix = Matrix4x4.identity;

    bool FindWorldKitchen()
    {
        if (enemy.bossId != "coal" || !enemy.bossForm) return false;
        kitchenFx = FindAnyObjectByType<WinterFairyTale.KitchenFight>();
        if (!kitchenFx || !kitchenFx.hasLayout || Vector3.Distance(kitchenFx.coalFoot, enemy.transform.position) > 3f) return false;
        var loco = FindAnyObjectByType<DigiPhantLocomotion>();
        worldCam = loco && loco.followCamera ? loco.followCamera : Camera.main;
        return worldCam;
    }

    // HUD layout point (W x H units) of a world point: through the fight texture, or through the game camera and the HUD's fit.
    Vector2 HudPoint(Vector3 world)
    {
        if (!World)
        {
            var v = cam.WorldToViewportPoint(world);
            return new Vector2(v.x * W, (1 - v.y) * H);
        }
        var sp = cam.WorldToScreenPoint(world);
        var p = hudMatrix.inverse.MultiplyPoint3x4(new Vector3(sp.x, Screen.height - sp.y, 0));
        return new Vector2(p.x, p.y);
    }

    void FinishInWorld()
    {
        // The boss form already shrank away in the fight (its stand-in did): finish its defeat at once, with no second
        // shrink in the room, so the friend form is ready for the boarding cutscene.
        bool on = enemy.enabled;
        enemy.enabled = false;
        enemy.FinishFight(true);
        enemy.enabled = on;
        if (host is ElephantBoarding eb && eb.Standing) eb.Standing.gameObject.SetActive(true);
        if (cam && savedFov > 0) { cam.fieldOfView = savedFov; cam.nearClipPlane = savedNear; savedFov = -1; }
        Destroy(gameObject);
        try { WorldFightOver?.Invoke(enemy); }
        catch (System.Exception e) { Debug.LogException(e); }
    }
    T Own<T>(T item)
        where T : Object
    {
        owned.Add(item);
        return item;
    }

    internal static void Begin(MonoBehaviour owner, BossActor boss)
    {
        if (Active || boss.IsDefeated)
            return;
        var root = new GameObject("Cooperative water battle - " + boss.bossId);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,owner.gameObject.scene);
        var fight = Active = root.AddComponent<BossBattle>();
        fight.enemy = boss;
        fight.host = owner;
        fight.World = fight.FindWorldKitchen();                       // WFT
        fight.random = new System.Random(Random.Range(1, int.MaxValue));
        fight.goal = boss.bossId switch { "coal" => 18, "candle" => 34, "ghost" => 38,
                                          _ => 42 };
        fight.title = boss.bossId switch { "coal" => "Toasty", "candle" => "Candler", "ghost" => "Wispy",
                                           _ => "Bonbon" };
        fight.required = boss.waterRequired;
        if (fight.required == 0)
            fight.buckets.AddRange(new[] { (25,25), (25,25), (25,25), (25,25), (25,25) });
        else
            fight.buckets.AddRange(DiamondCollection.RemainingBuckets);
        fight.initialWater = fight.required == 0 ? 125 : DiamondCollection.StoredLitres;
        if (!fight.World)                                             // WFT: the real-kitchen fight has no picture of its own
        {
            fight.screen = fight.Own(new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear) { name = "Boss fight camera" });
            fight.screen.Create();
        }
        fight.poseIcons[Fist] = Resources.Load<Texture2D>("DigiPhantRhythm/Hands/ArmLeft");
        fight.poseIcons[Palm] = Resources.Load<Texture2D>("DigiPhantRhythm/Hands/ArmRight");
        fight.poseIcons[Vee] = Resources.Load<Texture2D>("DigiPhantRhythm/Hands/ArmBoth");
        fight.medallion = Resources.Load<Texture2D>("BossBattle/Medallion");
        fight.plate = Resources.Load<Texture2D>("BossBattle/Plate");
        fight.bucketIcon = Resources.Load<Texture2D>("BossBattle/Bucket");
        fight.splashAudio = root.AddComponent<AudioSource>();
        fight.splash = Resources.Load<AudioClip>("BossBattle/Splash");
        fight.introLines = Story.BossIntro(boss.bossId);
        fight.outroLines = Story.BossDefeat(boss.bossId);
        fight.introEnd = DialogueBox.Duration(fight.introLines) + .25f + fight.Lead;   // WFT: + the pop and the warning card
        fight.LoadScore();
        for (int r = 0; r < 4; r++) for (int p = 0; p < 3; p++) fight.released[r, p] = -1;
        try
        {
            if (boss.order >= 2 && boss.order <= 4)
                fight.SetupChallenge();
            else
                fight.Setup();
            if (fight.challenge == null && !fight.World)              // WFT: in the real kitchen everything keeps its own layer
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    t.gameObject.layer = 30;
            if (fight.challenge == null) fight.Frame(0);
        }
        catch
        {
            Destroy(root);
            throw;
        }
    }

#if UNITY_EDITOR
    internal float TestClock => clock;
    internal string TestState => challenge != null ? challenge.State :
        clock < introEnd ? "intro" : clock >= outroStart ? "outro" : clock >= transformAt ? "transform" :
        cues.Exists(c => c.together && !c.hit && c.due - CueClock < 1.2f && c.due - CueClock > .4f) ? "together" :
        cues.Exists(c => !c.hit && c.due - CueClock < 1.0f && c.due - CueClock > .45f) ? "cue" : "fight";
    // Simulated riders: make each waiting sign as it reaches its rider (all three riders in view).
    internal void TestAutoHit()
    {
        if (challenge != null)
        {
            challenge.TestInput();
            return;
        }
        int poses = 0;
        float now = CueClock;
        foreach (var c in cues)
            if (!c.hit && now >= c.due && now <= c.due + Window)
                poses |= 1 << (3 * (c.role - 1) + c.pose);
        Observe(poses, 7, true);
    }
    // A fight with free water, for screenshots of a later boss without riding there first.
    internal static void TestBegin(MonoBehaviour owner, BossActor boss)
    {
        Begin(owner, boss);
        if (!Active) return;
        Active.required = 0;
        Active.initialWater = 125;
        Active.buckets.Clear();
        Active.buckets.AddRange(new[] { (25, 25), (25, 25), (25, 25), (25, 25), (25, 25) });
    }
#endif

    void Wave(float? beatDrop = null, float? beatDue = null, int beatCount = 0)
    {
        bool scored = beatDue.HasValue;
        if (!scored) cues.Clear();
        waves++;
        int[] roles = { 1, 2, 3 };
        for (int i = 2; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (roles[i], roles[j]) = (roles[j], roles[i]);
        }
        int left = goal - hits;
        bool scoredGroup = scored && beatCount == 3 && left >= 3;
        // After half health, alternate shared gestures with individual gestures on the same beat.
        bool mixedGroup = scoredGroup && impacts * 2 >= goal && lateGroupWaves++ % 2 == 0;
        bool wantsTeam = scored ? scoredGroup && !mixedGroup :
                         left >= 3 && waves >= 3 && random.NextDouble() < .32;
        int count = wantsTeam ? 3 : Mathf.Min(left, scored ? beatCount : random.Next(1, 4));
        float due = beatDue ?? clock + (wantsTeam ? TeamLead : CueLead);
        float drop = beatDrop ?? clock;
        // When windows overlap, use distinct gestures for that rider so an early
        // press for the next beat cannot accidentally match the previous cue.
        int sharedMask = 7;
        if (wantsTeam && scored)
            foreach (int role in roles)
                sharedMask &= AvailablePoses(role, due);
        bool together = wantsTeam && sharedMask != 0;
        int shared = together ? PickPose(sharedMask) : Fist;
        int usedPoses = 0;
        for (int i = 0; i < count; i++)
        {
            int role = roles[i];
            int allowed = scored ? AvailablePoses(role, due) : 7;
            int unused = allowed & ~usedPoses;
            int pose = together ? shared : PickPose(mixedGroup && unused != 0 ? unused : allowed);
            usedPoses |= 1 << pose;
            cues.Add(new Cue { role = role, drop = drop, due = due, pose = pose, together = together });
        }
        nextWave = clock + (together ? 4.1f : 3.55f);
    }

    internal bool RecentlyHit(int role) => clock - lastHit[role] < .55f;

    int AvailablePoses(int role, float due)
    {
        int mask = 7;
        foreach (var cue in cues)
            if (cue.role == role && due - cue.due <= 2 * Window)
                mask &= ~(1 << cue.pose);
        return mask;
    }

    int PickPose(int mask)
    {
        if (!poseSupport) return Fist;
        int start = random.Next(3);
        for (int i = 0; i < 3; i++)
        {
            int pose = (start + i) % 3;
            if ((mask & (1 << pose)) != 0) return pose;
        }
        return start;
    }

    /// <param name="poses">3 bits per rider: bit 0 fist, bit 1 open palm, bit 2 V sign.</param>
    internal void Observe(int poses, int visible, bool reportsPoses = false)
    {
        if (challenge != null)
        {
            if (reportsPoses) challenge.Observe(poses, visible);
            return;
        }
        if (hits >= goal) return;
        if (reportsPoses) poseSupport = true;
        float cueTime = CueClock;
        for (int role = 1; role <= 3; role++)
        {
            int bit = 1 << (role - 1);
            int now = (poses >> (3 * (role - 1))) & 7;
            if ((visible & bit) == 0)
            {
                for (int p = 0; p < 3; p++) released[role, p] = -1;
                continue;
            }
            for (int p = 0; p < 3; p++)
            {
                int pb = 1 << p;
                if ((now & pb) == 0)
                {
                    if (released[role, p] < 0)
                        released[role, p] = clock;
                    if (clock - released[role, p] >= .09f)
                        heldPoses[role] &= ~pb;
                }
                else
                {
                    released[role, p] = -1;
                    if ((heldPoses[role] & pb) == 0)
                    {
                        heldPoses[role] |= pb;
                        // Bind the press to a visible note so a held arm cannot trigger a later note.
                        bufferedPresses[role, p] = cues.Find(c => c.role == role && !c.hit && c.pose == p &&
                            cueTime >= c.drop && cueTime >= c.due - Window - EarlyPressGrace && cueTime <= c.due + Window);
                    }
                }
                var cue = bufferedPresses[role, p];
                if (cue == null || cueTime < cue.due - Window) continue;
                bufferedPresses[role, p] = null;
                if (cue.hit || cueTime > cue.due + Window || !cues.Contains(cue)) continue;
                int cost = Spent(hits + 1) - Spent(hits);
                if (required > 0 && !DiamondCollection.UseWater(cost))
                    continue;
                cue.hitAt = clock;
                hits++;
                lastHit[role] = clock;
                arrivals.Enqueue(ScheduleSpray());
                if (cue.together && cues.TrueForAll(c => c.due != cue.due || c.hit))
                {
                    teamSplashAt = clock;
                    strength = 3;
                }
                if (hits == goal)
                {
                    cues.RemoveAll(c => !c.hit);
                    return;
                }
            }
        }
    }

    float ScheduleSpray()
    {
        // A second player can add pressure to a live stream. Once it has broken,
        // finish the current arc before lifting the trunk for the next volley.
        const float cycle = Spray + Flight + Pulse + .50f;
        if (clock >= shotAt + cycle && float.IsPositiveInfinity(queuedShot))
        {
            shotAt = clock;
            strength = 1;
        }
        else if (clock <= shotAt + Spray + Pulse)
            strength = Mathf.Min(3,strength+1);
        else
        {
            queuedShot = shotAt + cycle;
            queuedStrength = Mathf.Min(3,queuedStrength+1);
            return queuedShot + Spray + Flight;
        }
        return Mathf.Max(clock,shotAt+Spray) + Flight;
    }

    int Spent(int n) => Mathf.RoundToInt((required > 0 ? required : initialWater) * n / (float)goal);

    WinterFairyTale.StoryFlowGlue forestBoarding;

    void Update()
    {
        if (!enemy)
        {
            Destroy(gameObject);
            return;
        }
        FitScreenToDisplay();
        clock += Time.deltaTime;
        if (challenge != null)
        {
            UpdateScore();
            challenge.Tick(Time.deltaTime);
            RecordWorldPose();   // WFT: in-world challenges keep the main camera where they put it
            if (challenge.Finished)
            {
                // The forest's guide is only a light. Keep its old stage model hidden through the return cut.
                if (challenge is ShowcaseMaze && enemy.bossForm)
                    enemy.bossForm.gameObject.SetActive(false);
                ShowcaseLeaderboard.BossCleared(enemy.order, challenge.PlayableSeconds);
                forestBoarding = (challenge as ShowcaseMaze)?.BoardingFlow;
                enemy.FinishFight(true, false, forestBoarding && forestBoarding.WillPlayForestBoarding);
                Destroy(gameObject);
            }
            return;
        }
        if (clock >= queuedShot)
        {
            shotAt = queuedShot;
            strength = queuedStrength;
            queuedShot = float.PositiveInfinity;
            queuedStrength = 0;
        }
        UpdateScore();
        while (arrivals.Count > 0 && arrivals.Peek() <= clock)
        {
            arrivals.Dequeue();
            impacts++;
            if (splash && !splashAudio.isPlaying)
                splashAudio.PlayOneShot(splash, .48f);
            enemy.health = enemy.maxHealth * (1 - impacts / (float)goal);
            if (World) kitchenFx.SetProgress(impacts / (float)goal);   // WFT: the stove fire and the smoke die down with the fight
            if (impacts == goal)
            {
                ShowcaseLeaderboard.BossCleared(enemy.order, clock - introEnd);
                // TDF: the fire shrinks into its little friend form, says sorry, then the fight closes.
                transformAt = clock + .6f;
                outroStart = transformAt + TransformTime;
                finishAt = outroStart + DialogueBox.Duration(outroLines) + .2f;
            }
        }
        Frame(clock);
        if (clock >= finishAt)
        {
            if (World) { FinishInWorld(); return; }                   // WFT
            enemy.FinishFight(true);
            Destroy(gameObject);
        }
    }

    void OnDestroy()
    {
        if (Active == this)
            Active = null;
        if (cam && !PlaysInWorld)
            cam.targetTexture = null;
        if (World && cam && savedFov > 0)                             // WFT: the game camera's lens back
        {
            cam.fieldOfView = savedFov;
            cam.nearClipPlane = savedNear;
        }
        challenge?.Restore();
        if (inWorld) EndWorldChallenge();   // WFT: the ride's camera back to the ride
        EndWorldView();   // WFT
        ReleaseGameCamera();   // WFT: in-world encounters used the game camera
        RestoreAmbient();
        foreach (var item in owned)
            if (item)
                Destroy(item);
        // Release the maze camera before the boarding film takes ownership on this same frame.
        if (forestBoarding) forestBoarding.BoardFromForestExit();
    }

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || !cam)
            return;
        if (World) { WorldGUI(); return; }                            // WFT
        int depth = GUI.depth;
        var matrix = GUI.matrix;
        var color = GUI.color;
        GUI.depth = -20000;
        GUI.color = Color.white;
        // WFT: played in the real scene: no full black screen. The maze's main-camera view keeps black bars round it.
        if (worldView) DrawWorldBars();
        else if (!PlaysInWorld) Fill(new Rect(0, 0, Screen.width, Screen.height), Color.black);
        // The fight fits beside the player-tracking panel when that is open, instead of being covered by it.
        float inset = DigiPhantController.VisibleSidebar;
        float scale = Mathf.Min((Screen.width - inset) / W, Screen.height / (float)H);
        GUI.matrix = Matrix4x4.TRS(new Vector3(inset + (Screen.width - inset - W * scale) / 2, (Screen.height - H * scale) / 2),
                                   Quaternion.identity, new Vector3(scale, scale, 1));
        if (!PlaysInWorld) GUI.DrawTexture(new Rect(0, 0, W, H), screen);   // WFT: in-world play has no stage picture
        if (challenge != null) challenge.Draw();
        else DrawHud();
        GUI.matrix = matrix;
        GUI.color = color;
        GUI.depth = depth;
    }

    // WFT: the HUD straight over the game camera's picture (no black screen, no fight texture), the boss warning card
    // while the coal imp pops out, and the fade to black for the boarding cutscene.
    void WorldGUI()
    {
        int depth = GUI.depth;
        var matrix = GUI.matrix;
        var color = GUI.color;
        GUI.depth = -20000;
        GUI.color = Color.white;
        if (clock < WorldLead) BossRideNotice.Draw(enemy.bossId, false, clock - .3f);
        float inset = DigiPhantController.VisibleSidebar;
        float scale = Mathf.Min((Screen.width - inset) / W, Screen.height / (float)H);
        hudMatrix = Matrix4x4.TRS(new Vector3(inset + (Screen.width - inset - W * scale) / 2, (Screen.height - H * scale) / 2),
                                  Quaternion.identity, new Vector3(scale, scale, 1));
        if (clock >= WorldLead)
        {
            GUI.matrix = hudMatrix;
            DrawHud();
            GUI.matrix = matrix;
        }
        float black = Mathf.InverseLerp(finishAt - HandoverFade, finishAt - .04f, clock);
        if (black > 0) Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, black));
        GUI.color = color;
        GUI.depth = depth;
    }

    // The battle HUD as the team made it (plate, health bar, water and buckets bottom right, medallion cues). TDF only
    // adds what the new features need, drawn the same way: the sign icon inside the medallion, a gold medallion and an
    // "All together!" plate for team waves, and the story lines.
    static readonly Color ink = new(.20f, .12f, .27f, .9f), cream = new(1, .92f, .81f);
    static void Fill(Rect r, Color c)
    {
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = Color.white;
    }
    // Inside the plate picture's stitching (measured on Plate.png: the stitch rows are at 24% and 75% of its height,
    // and its rounded ends reach about 10% in from each side). Words and bars placed here never sit on the stitches.
    static Rect InsidePlate(Rect plate) =>
        new(plate.x + plate.width * .10f, plate.y + plate.height * .27f, plate.width * .80f, plate.height * .46f);

    GUIStyle label;
    void Text(Rect r, string value, int size)
    {
        label.fontSize = size;
        label.wordWrap = true;
        while (label.fontSize > 11 && label.CalcHeight(new GUIContent(value),r.width) > r.height)
            label.fontSize--;
        GUI.DrawTexture(r,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(1,.95f,.85f,.90f),0,8);
        label.normal.textColor = Color.black;
        GUI.Label(r, value, label);
    }

    void DrawHud()
    {
        label ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        GUI.contentColor = Color.white;
        var titlePlate = new Rect(18, 10, 250, 76);
        GUI.DrawTexture(titlePlate, plate);
        // The name and the health bar both sit inside the stitching, the name on top.
        var inside = InsidePlate(titlePlate);
        Text(new Rect(inside.x, inside.y, inside.width, 22), title, 21);
        var bar = new Rect(inside.x + 4, inside.yMax - 8, inside.width - 8, 6);
        Fill(bar, new Color(.34f, .23f, .37f));
        Fill(new Rect(bar.x, bar.y, bar.width * (1 - impacts / (float)goal), bar.height), new Color(.98f, .32f, .37f));
        float cueTime = CueClock;
        bool teamCue = false;
        foreach (var c in cues)
        {
            var v = HudPoint(feet[c.role] + Vector3.up * heights[c.role]);   // WFT: also through the game camera
            float x = v.x, y = v.y - 32;
            float delta = cueTime - c.due;
            if (c.hit && clock - c.hitAt < .35f)
                Text(new Rect(x - 50, y - 25, 100, 32), "Splash!", 22);
            if (c.hit && delta >= .16f) continue;
            if (cueTime < c.drop || delta >= Window + CueFade)
                continue;
            if (delta < .18f) Text(new Rect(x - 28, y + 17, 56, 24), "P" + c.role, 17);
            teamCue |= c.together && !c.hit && delta < .18f;
            float fall = Mathf.InverseLerp(c.drop, c.due, cueTime);
            // Leave room for the team plate without shifting the other notes already on screen.
            float dropFrom = c.together ? 112 : enemy.bossId == "coal" ? 38 : 22;
            // Travel through the target after the beat. The dimmer note still shows the late hit window.
            float past = Mathf.InverseLerp(.16f, Window + CueFade, delta);
            float top = Mathf.Lerp(dropFrom, y, fall * fall) + 82 * past;
            float fade = c.hit && delta < 0 ? .65f : 1 - Mathf.Sqrt(past);
            float size = delta >= 0 ? 1 + .24f * (1 - Mathf.Clamp01(delta / .16f)) - .32f * past : 1;
            GUI.color = c.together ? new Color(1, .86f, .45f, fade) : new Color(1, 1, 1, fade);
            GUI.DrawTexture(new Rect(x - 30 * size, top - 30 * size, 60 * size, 60 * size), medallion);
            GUI.color = new Color(1, 1, 1, fade);
            var icon = poseIcons[c.pose];
            if (icon)
                GUI.DrawTexture(new Rect(x - 25 * size, top - 25 * size, 50 * size, 50 * size), icon, ScaleMode.ScaleToFit);
            GUI.color = Color.white;
        }
        if (teamCue)
        {
            var together = new Rect(W * .5f - 125, 14, 250, 60);
            GUI.DrawTexture(together, plate);   // top centre, clear of the cue medallions
            // The words sit between the stitches; the box is lifted 2 because the letters hang below its centre.
            var words = InsidePlate(together);
            Text(new Rect(words.x, words.y - 2, words.width, words.height + 2), "All together!", 22);
        }
        if (clock - teamSplashAt < 1.4f)
            Text(new Rect(W * .5f - 200, 132, 400, 50), "Team Splash!", 30);
        if (clock >= introEnd && clock < introEnd + 4f && clock < transformAt)
            Text(new Rect(175, H - 55, 570, 42), poseSupport ? "Copy each move picture when it reaches your rider." :
                                                             "Raise an arm when the picture reaches your rider.", 18);
        int water = initialWater - Spent(hits), used = Spent(hits);
        // Water panel: the words and the buckets sit between the plate's stitches, and the plate is as long as they need.
        string waterText = "Water  " + water + " L";
        label.fontSize = 20;
        float textWidth = label.CalcSize(new GUIContent(waterText)).x;
        float slot = 28;
        float width = Mathf.Min(W - 60, (textWidth + 12 + slot * buckets.Count) / .80f);
        slot = Mathf.Min(slot, (width * .80f - textWidth - 12) / Mathf.Max(1, buckets.Count));
        var panel = new Rect(W - width - 15, H - 72, width, 60);
        GUI.DrawTexture(panel, plate);
        var panelInside = InsidePlate(panel);
        Text(new Rect(panelInside.x, panelInside.y - 2, textWidth, panelInside.height + 4), waterText, 20);
        float bucketsFrom = panelInside.x + textWidth + 12;
        for (int b = 0; b < buckets.Count; b++)
        {
            int size = buckets[b].litres;
            float fraction = Mathf.Clamp01((size-used)/(float)buckets[b].capacity);
            used = Mathf.Max(0, used - size);
            // The bucket keeps its own shape (314 x 364), centred in its slot with a small gap to its neighbours,
            // and no taller than the space between the stitches.
            float bh = Mathf.Min(panelInside.height - 2, slot * .88f / .86f), bw = bh * .86f;
            var bucket = new Rect(bucketsFrom + b * slot + (slot - bw) / 2, panelInside.center.y - bh / 2, bw, bh);
            GUI.DrawTexture(bucket, bucketIcon, ScaleMode.StretchToFill);
            for (int q = 0; q < 4; q++)
            {
                // the four window panes of the bucket picture, lower pair first, filled as the water rises
                var cell = new Rect(bucket.x + bucket.width * (q % 2 == 0 ? .24f : .53f),
                                    bucket.y + bucket.height * (q < 2 ? .67f : .47f),
                                    bucket.width * .23f, bucket.height * (q < 2 ? .18f : .14f));
                Fill(cell,
                     Color.Lerp(new Color(.35f, .29f, .41f), new Color(.38f, .85f, 1), Mathf.Clamp01(fraction * 4 - q)));
            }
        }
        // story lines (new): left of the water panel so the two never overlap
        var talk = new Rect(40, H - 172, 700, 112);
        if (clock < introEnd)
            DialogueBox.Draw(introLines, clock - Lead, talk);             // WFT: after the pop and the warning card
        else if (clock >= outroStart)
            DialogueBox.Draw(outroLines, clock - outroStart, talk);
    }
}
}
