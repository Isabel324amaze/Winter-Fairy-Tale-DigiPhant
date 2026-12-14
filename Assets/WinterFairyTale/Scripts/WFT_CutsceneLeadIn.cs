// Winter Fairy Tale - a short fade of the game picture to black before a cutscene that starts from black (its fadeIn at 0).
// Without it the bright game frame is followed straight by a black frame and the cutscene's fade-in: in a recording that
// reads as a one-frame blink (seen before Cut3 and Cut4; Cut1 follows the opening film, which now fades out itself). The overlay is IMGUI over everything, the fight HUD and the
// victory card included (depth -30000; the HUD draws at -20000), and stays fully black for one frame after `then` has
// started the cutscene, whose own black (fadeIn at 0) takes over without a gap.
//   WFT_CutsceneLeadIn.Run(0.35f, () => WFT_CutscenePlayer.Play(...));
using System;
using UnityEngine;

namespace WinterFairyTale
{
    public class WFT_CutsceneLeadIn : MonoBehaviour
    {
        public const float DefaultSeconds = 0.35f;
        float seconds = DefaultSeconds, t;
        Action then;
        int firedFrame = -1;
        static Texture2D black;

        /// <summary>True while a lead-in is fading (before its cutscene has started).</summary>
        public static bool Active { get; private set; }

        public static void Run(float seconds, Action then)
        {
            var f = new GameObject("Cutscene lead-in").AddComponent<WFT_CutsceneLeadIn>();
            f.seconds = Mathf.Max(0.01f, seconds);
            f.then = then;
            Active = true;
        }

        /// <summary>Plain black over everything for the next `frames` frames (a hand-over where whatever starts next begins
        /// from black one frame late, e.g. the opening film -> Cut1). Does not count as a lead-in (Active stays false).</summary>
        public static void HoldBlack(int frames)
        {
            var f = new GameObject("Black hand-over").AddComponent<WFT_CutsceneLeadIn>();
            f.firedFrame = Time.frameCount + Mathf.Max(1, frames) - 1;
        }

        bool forestReveal;
        public static void RevealForest()
        {
            var fade = new GameObject("Forest entrance fade").AddComponent<WFT_CutsceneLeadIn>();
            fade.forestReveal = true;
        }

        void Update()
        {
            if (forestReveal)
            {
                t += Time.deltaTime;
                if (t >= 1.05f) Destroy(gameObject);
                return;
            }
            if (firedFrame >= 0) { if (Time.frameCount > firedFrame + 1) Destroy(gameObject); return; }
            t += Time.deltaTime;
            if (t < seconds) return;
            firedFrame = Time.frameCount;
            Active = false;
            try { then?.Invoke(); }
            catch (Exception e) { Debug.LogException(e); }
        }

        void OnDestroy() { if (!forestReveal && firedFrame < 0) Active = false; }

        void OnGUI()
        {
            GUI.depth = -30000;   // set in every event: IMGUI sorts behaviours by the depth of the Layout pass
            if (Event.current.type != EventType.Repaint) return;
            float a = forestReveal ? 1f - Mathf.SmoothStep(0f, 1f, (t - .25f) / .8f) : firedFrame >= 0 ? 1f : Mathf.SmoothStep(0f, 1f, t / seconds);
            if (a <= 0.001f) return;
            if (black == null) { black = new Texture2D(1, 1); black.SetPixel(0, 0, Color.black); black.Apply(); }
            var c = GUI.color; GUI.color = new Color(1, 1, 1, a);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), black);
            GUI.color = c;
        }
    }
}
