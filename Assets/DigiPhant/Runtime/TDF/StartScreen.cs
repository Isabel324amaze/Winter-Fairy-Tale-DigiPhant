using System;
using UnityEngine;

namespace DigiPhant
{
    // The title screen shown before anything else. GestureGuide keeps the OK-sign logic; this only draws.
    // Backdrop: Resources/StartScreen/Backdrop (a render of the castle valley); falls back to a lavender gradient.
    internal static class StartScreen
    {
        const float W = 1280, H = 720;
        // The title card art (Resources/StartScreen/Title, drawn from the team's mockup) is laid out in its own
        // 1507 x 1044 canvas; the texture is that art at 2x. The live parts (prompt, bar, seats, status) are erased
        // from the art and drawn here at the mockup's positions, sizes and colours.
        const float TW = 1507, TH = 1044;
        static Texture backdrop, okSign, title, titleBlur;
        static bool loaded;

        static void Load()
        {
            if (loaded) return;
            loaded = true;
            backdrop = Resources.Load<Texture2D>("StartScreen/Backdrop");
            okSign = Resources.Load<Texture2D>("DigiPhantRhythm/Hands/ArmBoth");
            title = FeltUI.LinearArt(Resources.Load<Texture2D>("StartScreen/Title"), "Title card");
            titleBlur = FeltUI.LinearArt(Resources.Load<Texture2D>("StartScreen/TitleBlur"), "Title card blur");
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSession()
        {
            if (title is RenderTexture t) UnityEngine.Object.Destroy(t);
            if (titleBlur is RenderTexture b) UnityEngine.Object.Destroy(b);
            loaded = false; title = titleBlur = null;
        }

        internal static void Background(float time, float dim = 0)
        {
            Load();
            FeltUI.Box(new Rect(0, 0, Screen.width, Screen.height), new Color(.18f, .13f, .24f));
            if (backdrop)
            {
                // slow push-in, always covering the screen
                float zoom = 1.04f + .035f * Mathf.Sin(time * .06f), aspect = backdrop.width / (float)backdrop.height;
                float w = Mathf.Max(Screen.width, Screen.height * aspect) * zoom, h = w / aspect;
                var r = new Rect((Screen.width - w) * .5f + Mathf.Sin(time * .05f) * 10, (Screen.height - h) * .45f, w, h);
                GUI.DrawTexture(r, backdrop, ScaleMode.StretchToFill);
            }
            else
            {
                for (int i = 0; i < 24; i++)
                    FeltUI.Box(new Rect(0, Screen.height * i / 24f, Screen.width, Screen.height / 24f + 1),
                               Color.Lerp(new Color(.98f, .80f, .88f), new Color(.66f, .62f, .90f), i / 23f));
            }
            // soft vignette from layered translucent bands
            for (int i = 0; i < 10; i++)
            {
                float k = i / 10f, a = .05f * (1 - k);
                FeltUI.Box(new Rect(0, Screen.height * (1 - .45f * (1 - k)), Screen.width, Screen.height), new Color(.16f, .08f, .18f, a));
                FeltUI.Box(new Rect(0, 0, Screen.width * .32f * (1 - k), Screen.height), new Color(.16f, .08f, .18f, a * .7f));
                FeltUI.Box(new Rect(Screen.width * (1 - .32f * (1 - k)), 0, Screen.width, Screen.height), new Color(.16f, .08f, .18f, a * .7f));
            }
            if (dim > 0) FeltUI.Box(new Rect(0, 0, Screen.width, Screen.height), new Color(.12f, .07f, .14f, dim));
            Snow(time);
        }

        static void Snow(float time)
        {
            // deterministic flakes; no particle system needed for a menu
            for (int i = 0; i < 90; i++)
            {
                float seed = i * 12.9898f, speed = 18 + 26 * Frac(Mathf.Sin(seed) * 43758.5f);
                float x = Frac(Mathf.Sin(seed * 1.7f) * 24634.6f) * Screen.width + Mathf.Sin(time * .7f + i) * 14;
                float y = Mathf.Repeat(Frac(Mathf.Sin(seed * 3.1f) * 13579.1f) * Screen.height + time * speed, Screen.height + 20) - 10;
                float s = (1.5f + 3.5f * Frac(Mathf.Sin(seed * 5.3f) * 9876.5f)) * Screen.height / 720f;
                FeltUI.Circle(new Rect(x, y, s, s), new Color(1, 1, 1, .45f + .4f * Frac(seed)));
            }
        }

        static float Frac(float v) => v - Mathf.Floor(v);

        /// <summary>Draws the title screen. <paramref name="bound"/> has a bit for each player in place (bit 0 P1, 1 P2, 2 P3);
        /// <paramref name="standing"/> is how long all three have held their places (0..1). With fewer players,
        /// <paramref name="ready"/> of <paramref name="needed"/> have an arm up.</summary>
        internal static void Draw(int ready, int needed, int bound, float standing, float[] locking, string cameraStatus, bool live, out bool start, out bool retry, out bool rebind)
        {
            Load();
            if (title) { DrawCard(ready, needed, bound, standing, locking, cameraStatus, live, out start, out retry, out rebind); return; }
            DrawFelt(ready, needed, bound, standing, locking, cameraStatus, live, out start, out retry, out rebind);
        }

        static readonly Color CardInk = new(118 / 255f, 58 / 255f, 88 / 255f), CardMuted = new(133 / 255f, 80 / 255f, 99 / 255f),
            CardStatus = new(134 / 255f, 76 / 255f, 102 / 255f), CardLive = new(.24f, .50f, .43f),
            BarFill = new(107 / 255f, 46 / 255f, 98 / 255f), BarTrack = new(212 / 255f, 176 / 255f, 205 / 255f),
            SeatCream = new(254 / 255f, 249 / 255f, 248 / 255f), SeatGold = new(1f, .80f, .42f);
        static GUIStyle italic;

        static void DrawCard(int ready, int needed, int bound, float standing, float[] locking, string cameraStatus, bool live, out bool start, out bool retry, out bool rebind)
        {
            float time = Time.unscaledTime;
            // behind the card: the same art blurred, covering the whole screen, with the snowfall over it
            FeltUI.Box(new Rect(0, 0, Screen.width, Screen.height), new Color(.80f, .72f, .90f));
            var fit = FeltUI.Fit(TW, TH, out float fs);
            if (titleBlur)
            {
                // the blurred copy is centred on the card and scaled up just enough to cover the screen, so what
                // shows around the card's soft edge is the same part of the picture
                Vector2 c = new(fit.m03 + TW * fs * .5f, fit.m13 + TH * fs * .5f), half = new(TW * fs * .5f, TH * fs * .5f);
                float k = 1.02f * Mathf.Max(Mathf.Max(c.x / half.x, (Screen.width - c.x) / half.x),
                                            Mathf.Max(c.y / half.y, (Screen.height - c.y) / half.y));
                GUI.DrawTexture(new Rect(c.x - half.x * k, c.y - half.y * k, 2 * half.x * k, 2 * half.y * k), titleBlur, ScaleMode.StretchToFill);
            }
            Snow(time);
            var old = GUI.matrix;
            GUI.matrix = fit;
            GUI.DrawTexture(new Rect(0, 0, TW, TH), title, ScaleMode.StretchToFill, true);
            // a few of the painted sparkles twinkle
            Vector2[] stars = { new(58, 62), new(425, 195), new(1160, 185), new(1447, 203), new(1462, 76), new(162, 404) };
            for (int i = 0; i < stars.Length; i++)
            {
                float tw = Mathf.Pow(.5f + .5f * Mathf.Sin(time * 1.9f + i * 2.1f), 3);
                float s = 5 + 9 * tw;
                FeltUI.Circle(new Rect(stars[i].x - s * .5f, stars[i].y - s * .5f, s, s), new Color(1, 1, 1, .55f * tw));
            }

            // start prompt: text and bar on the painted panel
            needed = Mathf.Max(1, needed);
            int placed = (bound & 1) + ((bound >> 1) & 1) + ((bound >> 2) & 1);
            // sizes are the mockup's text measured in Unity (Unity draws Cormorant about 14% larger than its em size)
            FeltUI.Text(new Rect(442, 603, 820, 58), placed == 3 ? "Everyone is locked in" : "Raise both arms and hold to lock in", 42, CardInk, TextAnchor.MiddleLeft);
            string sub = placed == 3 ? "The story is starting."
                         : placed == 0 ? "Each player stands in their place and holds both arms up for a second."
                         : $"{placed}/3 locked.  Fewer than three? Locked players lower their arms, then raise one.  {ready}/{needed}";
            // the panel's right-hand star sits at x 1278: keep the line inside 442..1262
            FeltUI.Text(new Rect(442, 659, 820, 36), sub, FitSize(sub, 25, 820, false), CardMuted, TextAnchor.MiddleLeft, false, false);
            // flat bar on a pale rim, as painted in the mockup (no felt highlight)
            var bar = new Rect(443, 707, 791, 18);
            FeltUI.Box(new Rect(bar.x - 2, bar.y - 2, bar.width + 4, bar.height + 4), new Color(1f, .97f, .97f, .9f), 11);
            FeltUI.Box(bar, BarTrack, 9);
            float fill = Mathf.Clamp01(placed == 3 ? Mathf.Max(standing, ready / (float)needed) : ready / (float)needed);
            if (fill > 0) FeltUI.Box(new Rect(bar.x, bar.y, Mathf.Max(bar.height, bar.width * fill), bar.height), BarFill, 9);
            start = GUI.Button(new Rect(195, 585, 1120, 175), GUIContent.none, GUIStyle.none);

            // the seats on the glitter strip, in standing order across the mirrored preview
            string[] roles = { "P3 Giraffe · left", "P1 Elephant · drives", "P2 Giraffe · right" };
            float[] centre = { 407, 755, 1112 };
            int[] seatBit = { 4, 1, 2 };
            int[] seatRole = { 3, 1, 2 };
            for (int i = 0; i < 3; i++)
            {
                bool locked = (bound & seatBit[i]) != 0;
                float share = locked ? 1 : locking != null ? locking[seatRole[i] - 1] : 0;
                // the strip has no room for a bar under the names (it would run through the descenders), so a seat
                // warms from cream to gold while its player holds both arms up, and stays gold once locked
                var seatColour = Color.Lerp(SeatCream, SeatGold, Mathf.SmoothStep(0, 1, share));
                FeltUI.Box(new Rect(centre[i]-158,792,316,41), Color.Lerp(FeltUI.Cream,SeatGold,share), 14);
                FeltUI.Text(new Rect(centre[i] - 160, 795, 320, 34), roles[i], 27, seatColour, TextAnchor.MiddleCenter);
            }

            // between the gold leaves in the bottom corners (x 290..1220); a long camera message shrinks to fit
            var status = new Rect(290, 859, 930, 34);
            string statusText = live ? "Webcam connected" : cameraStatus + "  ·  click to retry";
            FeltUI.Text(status, statusText, FitSize(statusText, 26, status.width, false),
                        live ? CardLive : CardStatus, TextAnchor.MiddleCenter, false, false);
            retry = !live && GUI.Button(status, GUIContent.none, GUIStyle.none);
            var again = new Rect(630, 892, 250, 36);
            italic ??= new GUIStyle(FeltUI.Style(25, false, false, TextAnchor.MiddleCenter, false)) { fontStyle = FontStyle.Italic };
            italic.normal.textColor = Color.black;
            var content = GUI.contentColor; GUI.contentColor = Color.white;
            GUI.Label(again, "Bind players again.", italic);
            GUI.contentColor = content;
            rebind = GUI.Button(again, GUIContent.none, GUIStyle.none);
            GUI.matrix = old;
        }

        // Largest size up to `size` at which the line fits in `width` (one line, never wrapped).
        static int FitSize(string s, int size, float width, bool bold)
        {
            float w = FeltUI.Style(size, false, bold, TextAnchor.MiddleLeft, false).CalcSize(new GUIContent(s)).x;
            return w <= width ? size : Mathf.Max(14, Mathf.FloorToInt(size * width / w));
        }

        // The earlier felt title screen, kept for scenes without the title art.
        static void DrawFelt(int ready, int needed, int bound, float standing, float[] locking, string cameraStatus, bool live, out bool start, out bool retry, out bool rebind)
        {
            float time = Time.unscaledTime;
            Background(time);
            var old = GUI.matrix;
            GUI.matrix = FeltUI.Fit(W, H, out _);
            // title plate
            float bob = Mathf.Sin(time * 1.3f) * 4;
            var plate = new Rect(W * .5f - 400, 92 + bob, 800, 190);
            FeltUI.Panel(plate, FeltUI.Berry, 34);
            FeltUI.Text(new Rect(plate.x, plate.y + 22, plate.width, 92), "SOMETHING ABOUT PHANNY", 44, FeltUI.Cream, TextAnchor.MiddleCenter, true, true, true);
            FeltUI.Box(new Rect(plate.x + 120, plate.y + 118, plate.width - 240, 2), new Color(1, .9f, .75f, .6f));
            FeltUI.Text(new Rect(plate.x, plate.y + 124, plate.width, 50), "A Winter Fairy Tale  ·  DigiPhant", 27, FeltUI.Gold, TextAnchor.MiddleCenter, false, true, true);
            // sparkles on the plate corners
            for (int i = 0; i < 4; i++)
            {
                float tw = .5f + .5f * Mathf.Sin(time * 2.4f + i * 1.7f);
                var c = new Vector2(i % 2 == 0 ? plate.x + 28 : plate.xMax - 28, i < 2 ? plate.y + 28 : plate.yMax - 28);
                FeltUI.Circle(new Rect(c.x - 4 * tw, c.y - 4 * tw, 8 * tw, 8 * tw), new Color(1, .9f, .6f, tw));
            }

            // start prompt
            var prompt = new Rect(W * .5f - 390, 440, 780, 112);
            FeltUI.Panel(prompt, FeltUI.Paper, 26);
            float pulse = 1 + .05f * Mathf.Sin(time * 3.2f);
            var badge = new Rect(prompt.x + 22 + (1 - pulse) * 40, prompt.y + 14 + (1 - pulse) * 40, 84 * pulse, 84 * pulse);
            FeltUI.Badge(badge, FeltUI.Mint, okSign);
            needed = Mathf.Max(1, needed);
            int placed = (bound & 1) + ((bound >> 1) & 1) + ((bound >> 2) & 1);
            FeltUI.Text(new Rect(prompt.x + 128, prompt.y + 16, prompt.width - 158, 44), placed == 3 ? "Everyone is locked in" : "Raise both arms and hold to lock in", 30, FeltUI.Ink, TextAnchor.MiddleLeft);
            string promptSub = placed == 3 ? "The story is starting."
                        : placed == 0 ? "Each player stands in their place and holds both arms up for a second."
                        : $"{placed}/3 locked.  Fewer than three? Locked players lower their arms, then raise one.  {ready}/{needed}";
            FeltUI.Text(new Rect(prompt.x + 128, prompt.y + 54, prompt.width - 158, 30), promptSub,
                        FitSize(promptSub, 19, prompt.width - 158, true), FeltUI.Muted, TextAnchor.MiddleLeft);
            FeltUI.Bar(new Rect(prompt.x + 128, prompt.y + 88, prompt.width - 160, 9), placed == 3 ? Mathf.Max(standing, ready / (float)needed) : ready / (float)needed, FeltUI.Gold);
            start = GUI.Button(prompt, GUIContent.none, GUIStyle.none);

            // team row
            var team = new Rect(W * .5f - 390, 580, 780, 54);
            float col = (team.width - 24) / 3;
            FeltUI.Panel(team, new Color(.30f, .16f, .27f, .92f), 20, true);
            // in standing order across the mirrored preview: left giraffe, elephant, right giraffe
            string[] roles = { "P3  Giraffe · left", "P1  Elephant · drives", "P2  Giraffe · right" };
            int[] seatBit = { 4, 1, 2 };
            int[] seatRole = { 3, 1, 2 };
            for (int i = 0; i < 3; i++)
            {
                // a seat fills as its player holds both arms up, and lights up once locked
                float share = (bound & seatBit[i]) != 0 ? 1 : locking != null ? locking[seatRole[i] - 1] : 0;
                if (share > 0)
                    FeltUI.Box(new Rect(team.x + 18 + i * col, team.yMax - 9, (col - 12) * share, 4), FeltUI.Gold);
                FeltUI.Text(new Rect(team.x + 12 + i * col, team.y, col, team.height), roles[i], 18,
                            (bound & seatBit[i]) != 0 ? FeltUI.Gold : FeltUI.Cream * new Color(1, 1, 1, .55f), TextAnchor.MiddleCenter);
            }

            var status = new Rect(W * .5f - 390, 646, 780, 34);
            FeltUI.Text(status, live ? "Webcam connected" : cameraStatus + "   ·   click to retry", 18,
                        live ? new Color(.86f, 1f, .9f) : FeltUI.Gold, TextAnchor.MiddleCenter, false, true, true);
            retry = !live && GUI.Button(status, GUIContent.none, GUIStyle.none);
            var again = new Rect(W * .5f - 120, 682, 240, 28);
            FeltUI.Text(again, "Bind players again", 16, FeltUI.Cream, TextAnchor.MiddleCenter, false, true, true);
            rebind = GUI.Button(again, GUIContent.none, GUIStyle.none);
            GUI.matrix = old;
        }
    }

    // The prologue card between the title screen and the opening film. Advances by itself; a raised arm from every
    // present player, a click, Space or Enter skips to the next page.
    internal sealed class StoryCard : MonoBehaviour
    {
        const float PageSeconds = 5.4f;
        static StoryCard current;
        Action done;
        int page;
        float pageStart;
        int votes;                                   // players who have shown a fresh OK on this page (bits)
        int expected = 7;                            // players whose OK is needed: bound and in view (bits)
        readonly float[] lastOk = new float[3];      // when each player's OK was last seen, to require a release

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSession() => current = null;
        internal static bool Active => current;

        internal static void Show(MonoBehaviour owner, Action done)
        {
            if (current) return;
            current = owner.gameObject.AddComponent<StoryCard>();
            current.done = done;
            current.pageStart = Time.unscaledTime;
            // The OK that started the story is still up; it must come down before it counts here.
            for (int i = 0; i < 3; i++) current.lastOk[i] = Time.realtimeSinceStartup;
        }

        /// <param name="okRoles">Players showing OK right now: bit 0 P1, bit 1 P2, bit 2 P3.</param>
        /// <param name="present">Players whose OK is needed, as the same bits.</param>
        internal static void Observe(int okRoles, float now, int present)
        {
            var card = current;
            if (!card) return;
            card.expected = present;
            for (int i = 0; i < 3; i++)
            {
                if ((okRoles & (1 << i)) == 0) continue;
                if (now - card.lastOk[i] > .25f) card.votes |= 1 << i;   // a new OK, not one still held
                card.lastOk[i] = now;
            }
            if (present != 0 && (card.votes & present) == present) card.Next();   // may close the card on its last page
        }

        void Next()
        {
            if (Time.unscaledTime - pageStart < .5f) return;
            page++;
            pageStart = Time.unscaledTime;
            votes = 0;
            if (page < Story.Prologue.Length) return;
            var callback = done;
            current = null;
            Destroy(this);
            callback?.Invoke();
        }

        void Update()
        {
            if (Time.unscaledTime - pageStart >= PageSeconds) Next();
        }

        void OnDestroy() { if (current == this) current = null; }

        static int Count(int bits) => (bits & 1) + ((bits >> 1) & 1) + ((bits >> 2) & 1);
        int Votes => Count(votes & expected);

        void OnGUI()
        {
            if (current != this) return;
            var e = Event.current;
            if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.Space || e.keyCode == KeyCode.Return)) { Next(); e.Use(); return; }
            if (e.type == EventType.MouseDown) { Next(); e.Use(); return; }
            int depth = GUI.depth; GUI.depth = -31000;
            float age = Time.unscaledTime - pageStart;
            StartScreen.Background(Time.unscaledTime, .38f);
            var old = GUI.matrix;
            GUI.matrix = FeltUI.Fit(1280, 720, out _);
            var card = new Rect(250, 150, 780, 400);
            FeltUI.Panel(card, FeltUI.Paper, 30);
            var ribbon = new Rect(card.x + 190, card.y - 30, 400, 62);
            FeltUI.Panel(ribbon, FeltUI.Berry, 20);
            FeltUI.Text(ribbon, Story.PrologueTitle.ToUpperInvariant(), 24, FeltUI.Cream, TextAnchor.MiddleCenter, true);
            var text = new Rect(card.x + 70, card.y + 70, card.width - 140, card.height - 150);
            FeltUI.Text(text, Story.Prologue[Mathf.Min(page, Story.Prologue.Length - 1)], 34, FeltUI.Ink,
                        TextAnchor.MiddleCenter, false, true, false, true);
            for (int i = 0; i < Story.Prologue.Length; i++)
                FeltUI.Circle(new Rect(card.center.x - 36 + i * 28, card.yMax - 62, 14, 14), i == page ? FeltUI.Berry : new Color(.8f, .68f, .66f));
            FeltUI.Bar(new Rect(card.x + 70, card.yMax - 30, card.width - 140, 6), age / PageSeconds, FeltUI.Gold, new Color(.86f, .78f, .72f));
            FeltUI.Box(new Rect(card.x,card.yMax+17,card.width,42),FeltUI.Paper,15);
            FeltUI.Text(new Rect(card.x, card.yMax + 20, card.width, 34), $"Raise an arm to continue   ·   {Votes}/{Mathf.Max(1, Count(expected))}", 20, FeltUI.Cream, TextAnchor.MiddleCenter, false, true, true);
            GUI.matrix = old; GUI.depth = depth;
        }
    }
}
