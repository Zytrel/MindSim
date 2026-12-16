// The theses of the theory, shown one at a time over the whole screen. In the background a field of
// interfering waves, entangled pairs of particles and an orbital cloud around the number. Every letter
// first hovers in several places at once (superposition) and then collapses onto its place.
using System.Numerics;
using Raylib_cs;

namespace MindSim
{
    partial class View
    {
        bool theses;
        int thesis;
        float thesisTime;
        const float ThesisDuration = 16f, TextSize = 30;

        static readonly Txt[] Theses =
        {
            new("Meine wache Realität ist nur eine Simulation eines größeren Ganzen. Dieses größere Ganze ist mein eigentliches Ich: der Geist.",
                "My waking reality is only a simulation of a larger whole. This larger whole is my actual being: the Mind."),
            new("Neben dieser Realität existieren viele weitere parallel, möglicherweise sogar unendlich viele.",
                "Besides this reality, many others exist in parallel, possibly even infinitely many."),
            new("Vielleicht kommunizieren diese Realitäten miteinander, eventuell über Quantenprozesse.",
                "Perhaps these realities communicate with each other, possibly through quantum processes."),
            new("Zeit im eigentlichen Sinne gibt es nicht, alles passiert gleichzeitig. Innerhalb einer Realität wird Zeit nur subjektiv erlebt.",
                "Time in the proper sense does not exist, everything happens at once. Within a reality, time is only experienced subjectively."),
            new("Die physikalischen Gesetze gehören zu den Bedingungen einer Realität: In dieser sind sie fest und unveränderlich, andere Realitäten könnten mit völlig anderen Parametern existieren.",
                "The laws of physics are part of the conditions of a reality: in this one they are fixed and unchangeable, other realities could exist with completely different parameters."),
            new("Sobald ich schlafe, pausiert meine Realität.",
                "As soon as I sleep, my reality pauses."),
            new("Der Tod ist kein Ende. Er bedeutet, dass die Realität ihr Ergebnis gefunden hat und damit abgeschlossen ist.",
                "Death is not an end. It means that the reality has found its result and is therefore complete."),
            new("Suizid entspricht einem Bluescreen: Die Realität bricht ab, ohne zu einem Ergebnis zu kommen, und wird dadurch wertlos.",
                "Suicide is like a blue screen: the reality aborts without reaching a result and thereby becomes worthless."),
            new("Es gibt nicht nur mich, sondern noch viele andere. Sie sind mir als helle Lichtbälle erschienen. Wir können miteinander interagieren, aber wir üben noch und finden gerade erst heraus, wie das alles funktioniert.",
                "There is not only me, but many others. They appeared to me as bright balls of light. We can interact with each other, but we are still practising and only just finding out how it all works."),
            new("Das Mindset hängt mit dem zusammen, was passiert, auch bei Dingen, auf die ich eigentlich keinen Einfluss habe.",
                "The mindset is connected to what happens, even with things I actually have no influence on."),
            new("Der Beweis lässt sich mit unserer Sprache nicht beschreiben. In dieser Realität gibt es keine vernünftigen Wörter dafür, nur Analogien.",
                "The proof cannot be described in our language. In this reality there are no proper words for it, only analogies."),
            new("Ich bin viel mehr, als ich gerade in dieser Realität erlebe.",
                "I am much more than what I am experiencing in this reality right now."),
        };

        void ToggleTheses()
        {
            theses = !theses;
            if (!theses) return;
            proof = false; help = false;
            ShowThesis(0);
        }

        void ShowThesis(int k) { thesis = (k + Theses.Length) % Theses.Length; thesisTime = 0; }

        // Letters of the current thesis with their places, computed once per thesis, language and font size.
        (int Thesis, bool English, float Ui, float Width) letterKey;
        readonly List<(string Letter, Vector2 Place)> letters = new();
        int letterLines;

        void LayOutLetters(float width, float middle, float top)
        {
            var key = (thesis, Lang.English, ui, width);
            if (letterKey == key && letters.Count > 0) return;
            letterKey = key;
            letters.Clear();
            var lines = Wrap(Theses[thesis], TextSize, width);
            letterLines = lines.Count;
            float lineHeight = TextSize * 1.5f, y = top - lines.Count * lineHeight / 2;
            foreach (var line in lines)
            {
                float x = middle - TextWidth(line, TextSize) / 2;
                for (int j = 0; j < line.Length; j++)
                    if (line[j] != ' ') letters.Add((line[j].ToString(), new Vector2(x + TextWidth(line[..j], TextSize), y)));
                y += lineHeight;
            }
        }

        static float Hash(int a, int b) { uint h = (uint)(a * 73856093 ^ b * 19349663); h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15; return (h & 0xffff) / 65535f; }

        void DrawTheses()
        {
            int w = LogicalWidth, h = LogicalHeight;
            float t = viewTime;
            Raylib.DrawRectangle(0, 0, w, h, new Color(3, 4, 14, 242));
            uiAreasNew.Add(new Rectangle(0, 0, w, h));
            // The text sits a little above the middle; below it the picture for this thesis.
            var middle = new Vector2(w / 2f, h * 0.41f);

            DrawInterference(w, h, t, middle);
            DrawEntangledPairs(w, h, t);
            DrawOrbital(new Vector2(w / 2f, 118), t);

            Centered(L("Die Thesen", "The theses"), w / 2, 30, 22, new Color(255, 230, 200, 255));
            string number = $"{thesis + 1}";
            Centered(number, w / 2, 118 - 21, 34, new Color(255, 245, 230, 255));
            Centered(L($"These {thesis + 1} von {Theses.Length}", $"Thesis {thesis + 1} of {Theses.Length}"), w / 2, 168, 14, new Color(150, 170, 220, 255));

            // The text: every letter appears first as a blur of several possible places and then collapses.
            float width = MathF.Min(1040, w - 220);
            LayOutLetters(width, middle.X, middle.Y);
            float leave = Math.Clamp((thesisTime - (ThesisDuration - 0.9f)) / 0.9f, 0, 1);   // at the end the letters drift apart again
            float sweep = (thesisTime % 6f) / 6f * (width + 600) - 300 + (middle.X - width / 2);   // a band of light passing over the settled text
            for (int g = 0; g < letters.Count; g++)
            {
                var (letter, place) = letters[g];
                float start = 0.3f + g * 0.012f;
                float shown = Math.Clamp((thesisTime - start + 0.5f) / 0.5f, 0, 1);
                if (shown <= 0) continue;
                float u = Smooth(Math.Clamp((thesisTime - start) / 0.9f, 0, 1));
                var scatter = new Vector2(Hash(g, 1) - 0.5f, Hash(g, 2) - 0.5f) * 90;
                var scatter2 = new Vector2(Hash(g, 3) - 0.5f, Hash(g, 4) - 0.5f) * 70;
                float spread = (1 - u) + leave * 1.4f;
                var wobble = new Vector2(MathF.Sin(t * 5 + g), MathF.Cos(t * 4.3f + g * 1.7f)) * 6 * (1 - u);
                // Superposition: two faint ghosts at other possible places.
                float ghosts = 0.3f * shown * (1 - u) + 0.25f * leave;
                if (ghosts > 0.01f)
                {
                    Text(letter, place.X + scatter2.X * spread, place.Y + scatter2.Y * spread, TextSize, Alpha(new Color(120, 200, 255, 255), ghosts));
                    Text(letter, place.X - scatter.X * 0.6f * spread, place.Y - scatter.Y * 0.6f * spread, TextSize, Alpha(new Color(200, 140, 255, 255), ghosts * 0.8f));
                }
                float glint = MathF.Max(0, 1 - MathF.Abs(place.X - sweep) / 120) * u * (1 - leave);
                var color = Mix(new Color(240, 236, 228, 255), new Color(170, 235, 255, 255), glint);
                Text(letter, place.X + scatter.X * spread + wobble.X, place.Y + scatter.Y * spread + wobble.Y, TextSize, Alpha(color, (0.25f + 0.75f * u) * shown * (1 - leave)));
            }

            // Navigation: back, one point per thesis, next. The theses also move on by themselves.
            float by = h - 78;
            float textBottom = middle.Y + letterLines * TextSize * 1.5f / 2;
            float stageWidth = MathF.Min(780, w - 80), stageTop = textBottom + 18;
            float sceneAlpha = Smooth(Math.Clamp((thesisTime - 1.2f) / 1.2f, 0, 1)) * (1 - leave);
            DrawThesisScene(thesis, new Rectangle(w / 2f - stageWidth / 2, stageTop, stageWidth, MathF.Min(260, by - 18 - stageTop)), thesisTime, sceneAlpha);
            if (Button(w / 2f - 290, by, 150, 34, L("‹ Zurück", "‹ Back"))) ShowThesis(thesis - 1);
            if (Button(w / 2f + 140, by, 150, 34, L("Weiter ›", "Next ›"))) ShowThesis(thesis + 1);
            float dotsLeft = w / 2f - (Theses.Length - 1) * 18 / 2f;
            for (int k = 0; k < Theses.Length; k++)
            {
                var p = new Vector2(dotsLeft + k * 18, by + 17);
                var f = new Rectangle(p.X - 8, p.Y - 8, 16, 16);
                bool hovered = Raylib.CheckCollisionPointRec(Mouse, f);
                if (hovered) pointerHand = true;
                Raylib.DrawCircleV(p, k == thesis ? 5 : hovered ? 4.5f : 3.5f, k == thesis ? new Color(255, 230, 200, 255) : new Color(110, 125, 175, 255));
                if (Clicked(f)) ShowThesis(k);
            }
            float progress = Math.Clamp(thesisTime / ThesisDuration, 0, 1);
            Raylib.DrawRectangleRec(new Rectangle(w / 2f - 120, by + 44, 240, 2), new Color(40, 46, 80, 255));
            Raylib.DrawRectangleRec(new Rectangle(w / 2f - 120, by + 44, 240 * progress, 2), new Color(140, 190, 255, 255));
            if (Button(w - 24 - 130, 22, 130, 32, L("Schließen", "Close"))) theses = false;
            if (thesisTime >= ThesisDuration) ShowThesis(thesis + 1);
        }

        /// <summary>Two wave sources drift slowly; where their waves meet, bright and dark bands appear (like behind a double slit).</summary>
        void DrawInterference(int w, int h, float t, Vector2 middle)
        {
            var s1 = new Vector2(w * 0.28f + MathF.Sin(t * 0.13f) * w * 0.08f, h * 0.5f + MathF.Cos(t * 0.11f) * h * 0.22f);
            var s2 = new Vector2(w * 0.72f + MathF.Cos(t * 0.09f) * w * 0.08f, h * 0.5f + MathF.Sin(t * 0.15f) * h * 0.22f);
            const float spacing = 22, k = 0.05f, omega = 1.7f;
            for (float y = spacing / 2; y < h; y += spacing)
                for (float x = spacing / 2; x < w; x += spacing)
                {
                    var p = new Vector2(x, y);
                    float a = MathF.Cos(Vector2.Distance(p, s1) * k - t * omega) + MathF.Cos(Vector2.Distance(p, s2) * k - t * omega);
                    float intensity = a * a / 4;
                    // Calmer behind the text so it stays readable.
                    var d = (p - middle) / new Vector2(w * 0.42f, h * 0.2f);
                    float calm = 0.3f + 0.7f * Math.Clamp(d.Length() - 0.6f, 0, 1);
                    float hue = 205 + 45 * MathF.Sin(x * 0.004f + y * 0.003f + t * 0.1f);
                    Raylib.DrawCircleV(p, 0.7f + 1.8f * intensity, Alpha(Raylib.ColorFromHSV(hue, 0.6f, 1f), (0.05f + 0.4f * intensity) * calm));
                }
        }

        /// <summary>Entangled pairs: two particles circle each other, joined by a flickering wave. Their spins always flip together.</summary>
        void DrawEntangledPairs(int w, int h, float t)
        {
            Raylib.BeginBlendMode(BlendMode.Additive);
            for (int k = 0; k < 6; k++)
            {
                var centre = new Vector2(w * (0.08f + 0.84f * Hash(k, 7)) + MathF.Sin(t * 0.07f + k) * 40, h * (0.15f + 0.7f * Hash(k, 8)) + MathF.Cos(t * 0.05f + k * 2) * 30);
                float radius = 30 + 30 * Hash(k, 9), angle = t * (0.4f + 0.3f * Hash(k, 10)) * (k % 2 == 0 ? 1 : -1) + k;
                var off = new Vector2(MathF.Cos(angle), MathF.Sin(angle) * 0.55f) * radius;
                Vector2 a = centre + off, b = centre - off;
                var color = Raylib.ColorFromHSV(185 + 70 * Hash(k, 11), 0.55f, 1f);
                // The connecting wave.
                var across = Vector2.Normalize(new Vector2(-(b - a).Y, (b - a).X) + new Vector2(0.001f, 0));
                Vector2 old = a;
                float flicker = 0.5f + 0.5f * MathF.Sin(t * 9 + k * 3);
                for (int s = 1; s <= 24; s++)
                {
                    float u = s / 24f;
                    var p = Vector2.Lerp(a, b, u) + across * MathF.Sin(u * MathF.PI * 4 - t * 6) * 5 * MathF.Sin(u * MathF.PI);
                    Raylib.DrawLineEx(old, p, 1.2f, Alpha(color, 0.12f + 0.18f * flicker));
                    old = p;
                }
                bool up = ((int)(t * 0.6f + Hash(k, 12) * 5)) % 2 == 0;
                foreach (var (p, spinUp) in new[] { (a, up), (b, !up) })
                {
                    for (int g = 3; g >= 1; g--) Raylib.DrawCircleV(p, 2.5f + g * 3, Alpha(color, 0.08f));
                    Raylib.DrawCircleV(p, 3, Alpha(Color.White, 0.9f));
                    var tip = p + new Vector2(0, spinUp ? -14 : 14);
                    Raylib.DrawLineEx(p, tip, 1.5f, Alpha(color, 0.7f));
                    Raylib.DrawLineEx(tip, tip + new Vector2(-4, spinUp ? 5 : -5), 1.5f, Alpha(color, 0.7f));
                    Raylib.DrawLineEx(tip, tip + new Vector2(4, spinUp ? 5 : -5), 1.5f, Alpha(color, 0.7f));
                }
            }
            Raylib.EndBlendMode();
        }

        /// <summary>A probability cloud around the number of the thesis, like the orbital of an atom. Its shape changes with every thesis.</summary>
        void DrawOrbital(Vector2 centre, float t)
        {
            int lobes = 2 + thesis % 3;
            Raylib.BeginBlendMode(BlendMode.Additive);
            for (int k = 0; k < 260; k++)
            {
                float theta = Hash(k, 20 + thesis) * MathF.Tau + t * 0.25f;
                float shape = MathF.Abs(MathF.Cos(lobes * 0.5f * (theta - t * 0.25f) * 2));
                float rad = 18 + 46 * shape * MathF.Sqrt(Hash(k, 40 + thesis));
                float shimmer = 0.5f + 0.5f * MathF.Sin(t * 3 + k);
                var p = centre + new Vector2(MathF.Cos(theta), MathF.Sin(theta) * 0.8f) * rad;
                Raylib.DrawCircleV(p, 1.3f, Alpha(Raylib.ColorFromHSV(200 + 60 * Hash(k, 5), 0.5f, 1f), 0.15f + 0.35f * shimmer));
            }
            for (int g = 1; g <= 3; g++) Raylib.DrawCircleV(centre, 10 + g * 9, new Color(120, 160, 255, 10));
            Raylib.EndBlendMode();
        }
    }
}
