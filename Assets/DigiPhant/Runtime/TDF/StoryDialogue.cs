using System.Collections.Generic;
using UnityEngine;

namespace DigiPhant
{
    // The story beats that sit between the gameplay: the prologue card after Start, and what each boss says when a
    // fight begins and after it is won. All lines are English, like the rest of the game's text.
    internal static class Story
    {
        internal readonly struct Speaker
        {
            internal readonly string name, portrait;
            internal readonly Color color;
            internal Speaker(string name, Color color, string portrait) { this.name = name; this.color = color; this.portrait = portrait; }
        }

        internal readonly struct Line
        {
            internal readonly Speaker who;
            internal readonly string text;
            internal Line(Speaker who, string text) { this.who = who; this.text = text; }
        }

        // Fire colours follow the party hall's candle order: coal coral, candle gold, ghost violet, giant ice-cyan.
        internal static readonly Speaker Phanny = new("Phanny", new Color(.30f, .43f, .78f), "Phanny");
        static Speaker Big(string id) => id switch
        {
            // Final names (dialogue review, 2026-12-08): the hearth fire Toasty, the candle Candler, the will-o'-the-wisp
            // Wispy and the bonfire Bonbon. Each friend keeps one name in both forms; only the portrait changes.
            "coal" => new("Toasty", new Color(.86f, .38f, .30f), "coal_big"),
            "candle" => new("Candler", new Color(.92f, .62f, .20f), "candle_big"),
            "ghost" => new("Wispy", new Color(.55f, .33f, .84f), "ghost_big"),
            _ => new("Bonbon", new Color(.28f, .66f, .72f), "giant_big"),
        };
        static Speaker Small(string id)
        {
            var b = Big(id);
            return new Speaker(b.name, b.color, id + "_cute");
        }

        /// <summary>A fire friend by boss id (coal, candle, ghost, giant), big or small form. The cutscenes use it too.</summary>
        internal static Speaker Fire(string id, bool big) => big ? Big(id) : Small(id);

        internal const string PrologueTitle = "Phanny just woke up...";
        internal static readonly string[] Prologue =
        {
            "All across the Winter Wonderland, things are getting busy, busy, busy. Today must be a very important day...",
            "And out beyond the house, there are four hidden adventures that need to be found...",
            "So hop aboard the Phantasy Coaster, my friends! Gather as many diamonds as you can. They will be useful later...",
        };

        internal static Line[] BossIntro(string id) => id switch
        {
            "coal" => new[] {
                new Line(Big(id), "Crackle-crack! Yes, I mess it up. So what? What will you do about it, Phanny? Put out my fire?"),
                new Line(Phanny, "We will! Kwang, Soo, come and help! Copy each move picture as it reaches you!") },
            "candle" => new[] {
                new Line(Big(id), "Every candle in town burns for me, and the birthday candles are next!"),
                new Line(Phanny, "Watch the signs, team. When everyone gets the same one, do it together!") },
            "ghost" => new[] {
                new Line(Big(id), "Whooo... my violet flames will haunt your little party forever."),
                new Line(Phanny, "Ghosts don't scare us. Stay in sync and keep splashing!") },
            _ => new[] {
                new Line(Big(id), "Tiny elephant! No bucket in this kingdom can cool a GIANT."),
                new Line(Phanny, "Then we splash all together. The biggest wave ever!") },
        };

        // Wispy points the team through the branch, then receives the stones back at the train.
        internal static readonly Line[] MineDeal =
        {
            new(Big("ghost"), "See the violet tunnel behind me? Mine three amethysts there, and I'll light your way out."),
            new(Phanny, "I'll aim the claw. Soo, lower the rope. Kwang, grab the purple stones!"),
        };
        internal static readonly Line[] MineHandover =
        {
            new(Big("ghost"), "Ooooh... they glow just like my flames! Now I can light the way out. Wait for me, I'm coming too!"),
        };

        internal static Line[] BossDefeat(string id) => id switch
        {
            "coal" => new[] {
                new Line(Small(id), "Sniff... I'm sorry, it was an accident! I got so excited, I forgot what I was doing. Where are you all going?"),
                new Line(Phanny, "It's all right! We're off to the snowy forest. Come along, Toasty, there's always room on the coaster!") },
            "candle" => new[] {
                new Line(Small(id), "Oh! I feel all fizzy and nice now. Can I light the birthday cake instead?"),
                new Line(Phanny, "That's the best job of all. Hop on!") },
            "ghost" => new[] {
                new Line(Small(id), "Nobody ever invited me anywhere before..."),
                new Line(Phanny, "Well, you're invited now!") },
            _ => new[] {
                new Line(Small(id), "You really are strong... together. May a giant come to the party?"),
                new Line(Phanny, "The more friends, the bigger the party!") },
        };
    }

    // A timed dialogue box: typewriter text, a round portrait and a coloured name tag. It runs on a clock the caller
    // owns, so it never blocks gestures and needs no button. Draw it inside a virtual canvas (FeltUI.Fit).
    internal static class DialogueBox
    {
        const float CharsPerSecond = 40f, BaseHold = 1.25f, HoldPerChar = .028f, Fade = .22f;
        static readonly Dictionary<string, Texture> portraits = new();

        static float Length(Story.Line l) => l.text.Length / CharsPerSecond + BaseHold + HoldPerChar * l.text.Length;

        internal static float Duration(Story.Line[] lines)
        {
            float t = 0;
            foreach (var l in lines) t += Length(l);
            return t;
        }

        internal static Texture Portrait(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (!portraits.TryGetValue(key, out var tex) || !tex)
                portraits[key] = tex = Resources.Load<Texture2D>("StoryPortraits/" + key);
            return tex;
        }

        /// <summary>Draws the line that is current at <paramref name="age"/> seconds. Returns false once all are done.</summary>
        internal static bool Draw(Story.Line[] lines, float age, Rect area)
        {
            if (lines == null || age < 0) return false;
            float total = Duration(lines), start = 0;
            if (age >= total) return false;
            // The box fades in once and out once; between lines only the text restarts.
            float alpha = Mathf.SmoothStep(0, 1, Mathf.Min(age / Fade, (total - age) / Fade));
            foreach (var line in lines)
            {
                float length = Length(line);
                if (age < start + length)
                {
                    DrawLine(line, age - start, area, alpha);
                    return true;
                }
                start += length;
            }
            return false;
        }

        internal static void DrawLine(Story.Line line, float local, Rect area, float alpha)
        {
            var a = new Color(1, 1, 1, alpha);
            float rise = (1 - alpha) * 12;
            var box = new Rect(area.x + 64, area.y + rise, area.width - 64, area.height);
            float size = area.height + 18;
            float bodyWidth = Mathf.Max(1, box.width - size + 20);
            float needed = FeltUI.Height(line.text, bodyWidth, 25) + 36;
            if (box.height < needed) { box.y -= needed - box.height; box.height = needed; }
            FeltUI.Panel(box, FeltUI.Paper, 22, true, alpha);
            // portrait badge overlapping the left edge
            var badge = new Rect(area.x - 6, box.center.y - size * .5f - 4, size, size);
            var tex = Portrait(line.who.portrait);
            FeltUI.Circle(new Rect(badge.x + 2, badge.y + 5, badge.width, badge.height), FeltUI.Shade * a);
            FeltUI.Circle(badge, FeltUI.Cream * a);
            FeltUI.Circle(FeltUI.Inset(badge, 6), Color.Lerp(line.who.color, Color.white, .55f) * a);
            if (tex) GUI.DrawTexture(FeltUI.Inset(badge, 9), tex, ScaleMode.ScaleAndCrop, true, 0, a, 0, (size - 18) * .5f);
            else FeltUI.Text(badge, line.who.name.Substring(0, 1), 48, line.who.color * a, TextAnchor.MiddleCenter, true);
            FeltUI.Outline(FeltUI.Inset(badge, 6), line.who.color * a, 3, (size - 12) * .5f);
            // name tag on the top edge
            var tagStyle = FeltUI.Style(16, true, false, TextAnchor.MiddleCenter, false);
            float tagW = tagStyle.CalcSize(new GUIContent(line.who.name.ToUpperInvariant())).x + 36;
            var tag = new Rect(box.x + size - 40, box.y - 22, tagW + 8, 42);   // tall enough that the stitches clear the letters
            FeltUI.Panel(tag, line.who.color, 12, true, alpha);
            FeltUI.Text(tag, line.who.name.ToUpperInvariant(), 16, FeltUI.Cream * a, TextAnchor.MiddleCenter, true);
            // typewriter body
            int shown = Mathf.Clamp(Mathf.FloorToInt(local * CharsPerSecond), 0, line.text.Length);
            var body = new Rect(box.x + size - 40, box.y + 22, box.width - size + 20, box.height - 30);
            FeltUI.Text(body, line.text.Substring(0, shown), 25, FeltUI.Ink * a, TextAnchor.MiddleLeft, false, true, false, true);
            if (shown == line.text.Length && Mathf.Repeat(local, .9f) < .6f)
                FeltUI.Text(new Rect(box.xMax - 44, box.yMax - 34, 24, 24), "»", 22, FeltUI.Berry * a);
        }
    }
}
