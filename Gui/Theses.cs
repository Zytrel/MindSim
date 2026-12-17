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
            new("Wenn ich träume, pausiert meine Realität, und ich habe Zugang zum höheren Bewusstsein.",
                "When I dream, my reality pauses and I have access to the higher consciousness."),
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
            proof = false; help = false; autoTheses = true;
            ShowThesis(0);
        }

        void ShowThesis(int k)
        {
            // Turning the page while the theses are shown: the old page fades out over the new one.
            if (thesesFade > 0 && thesesLayer.Id != 0) snapshotPage = true;
            thesis = (k + Theses.Length) % Theses.Length;
            pageTime = thesisTime = beat = swell = 0;
            nextNote = 0;
            audio.BeginChapter();
        }

        // Letters of the current thesis with their places, computed once per thesis, language and font size.
        (int Thesis, bool English, float Ui, float Width, float X, float Y) letterKey;
        readonly List<(string Letter, Vector2 Place)> letters = new();
        int letterLines;

        void LayOutLetters(float width, float middle, float top)
        {
            var key = (thesis, Lang.English, ui, width, middle, top);
            if (letterKey == key && letters.Count > 0) return;
            letterKey = key;
            letters.Clear();
            var lines = Wrap(Theses[thesis], TextSize, width);
            // Use the narrowest measure that retains the line count, so the last line
            // of a long paragraph isn't an isolated word.
            float lo = width / 2, hi = width;
            for (int step = 0; step < 8; step++)
            {
                float probe = (lo + hi) / 2;
                var candidate = Wrap(Theses[thesis], TextSize, probe);
                if (candidate.Count > lines.Count || candidate.Any(l => l.EndsWith('…'))) lo = probe;
                else { hi = probe; lines = candidate; }
            }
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
            var chapter = Chapters[thesis];
            var accent = chapter.Accent;
            Raylib.DrawRectangle(0, 0, w, h, new Color(3, 8, 21, 112));
            uiAreasNew.Add(new Rectangle(0, 0, w, h));
            float cx = w / 2f, cy = h * .14f;
            var middle = new Vector2(cx, h * .41f);
            float width = MathF.Min(950, w - 208);
            LayOutLetters(width, middle.X, middle.Y);
            DrawInterference(w, h, t, middle);
            DrawEntangledPairs(w, h, t);
            var centre = new Vector2(cx, cy);
            Glow(centre, 125, accent, .13f + swell * .11f);
            DrawOrbital(centre, t);
            Ring(centre, 38, 1, Alpha(accent, .33f));
            Arc(centre, 43, 1.6f, t * 19 % 360, t * 19 % 360 + 88, accent);
            Arc(centre, 43, 1.6f, t * 19 % 360 + 180, t * 19 % 360 + 268, accent);
            Dot(centre, 28, Alpha(Ink, .84f));
            Centered($"{thesis + 1:00}", cx, cy - 19, 30, Ivory);
            Centered(chapter.Title, cx, cy + 56, 34, accent);
            float leave = Smooth(Math.Clamp((pageTime - (ThesisDuration - .8f)) / .8f, 0, 1));
            float sweep = (thesisTime % 6f) / 6f * (width + 600) - 300 + (middle.X - width / 2);   // a band of light passing over the settled text
            for (int g = 0; g < letters.Count; g++)
            {
                var (letter, place) = letters[g];
                float start = 0.12f + g * .005f;
                float shown = Math.Clamp((thesisTime - start + 0.5f) / 0.5f, 0, 1);
                if (shown <= 0) continue;
                float u = Smooth(Math.Clamp((thesisTime - start) / 0.9f, 0, 1));
                var scatter = new Vector2(Hash(g, 1) - 0.5f, Hash(g, 2) - 0.5f) * 90;
                var scatter2 = new Vector2(Hash(g, 3) - 0.5f, Hash(g, 4) - 0.5f) * 70;
                float spread = .55f * (1 - u) + leave * .65f;
                var wobble = new Vector2(MathF.Sin(t * 5 + g), MathF.Cos(t * 4.3f + g * 1.7f)) * 6 * (1 - u);
                // Superposition: two faint ghosts at other possible places.
                float ghosts = 0.3f * shown * (1 - u) + 0.25f * leave;
                if (ghosts > 0.01f)
                {
                    Text(letter, place.X + scatter2.X * spread, place.Y + scatter2.Y * spread, TextSize, Alpha(new Color(120, 200, 255, 255), ghosts));
                    Text(letter, place.X - scatter.X * 0.6f * spread, place.Y - scatter.Y * 0.6f * spread, TextSize, Alpha(new Color(200, 140, 255, 255), ghosts * 0.8f));
                }
                float glint = MathF.Max(0, 1 - MathF.Abs(place.X - sweep) / 120) * u * (1 - leave);
                var color = Mix(new Color(240, 236, 228, 255), accent, glint * .72f);
                Text(letter, place.X + scatter.X * spread + wobble.X, place.Y + scatter.Y * spread + wobble.Y, TextSize, Alpha(color, (0.25f + 0.75f * u) * shown * (1 - leave)));
            }

            float textBottom = middle.Y + letterLines * TextSize * .75f;
            float stageWidth = MathF.Min(940, w - 100);
            float top = MathF.Max(textBottom + 18, h * .51f);
            float stageHeight = MathF.Min(stageWidth / 3.08f, h - 102 - top);
            float stageY = (top + h - 102 - stageHeight) / 2;
            float sceneAlpha = Smooth(Math.Clamp((thesisTime - .38f) / .95f, 0, 1)) * (1 - leave);
            Glow(new Vector2(cx, stageY + stageHeight / 2), stageHeight, accent, sceneAlpha * (.075f + .035f * swell));
            DrawThesisScene(thesis, new Rectangle(cx - stageWidth / 2, stageY, stageWidth, stageHeight), thesisTime, sceneAlpha);
            ChapterControls(w, h, accent);
        }

        /// <summary>Two wave sources drift slowly; where their waves meet, bright and dark bands appear (like behind a double slit).</summary>
        void DrawInterference(int w, int h, float t, Vector2 middle)
        {
            // Two travelling waves meet in fine filaments at the edges, leaving
            // the reading area clear. Particles track their interference maxima.
            for (int side = -1; side <= 1; side += 2)
            for (int k = 0; k < 18; k++)
            {
                var old = Vector2.Zero;
                for (int j = 0; j <= 100; j++)
                {
                    float v = j / 100f, q = k / 17f;
                    float wave = MathF.Sin(v * 8 + q * 2 + t * .24f * side) + .55f * MathF.Sin(v * 14 - t * .32f + q);
                    float offset = .044f + .041f * wave + .095f * q;
                    var p = new Vector2(middle.X + side * w * (.5f - offset), h * v);
                    float intensity = MathF.Sin(MathF.PI * v) * (.5f + .5f * MathF.Sin(q * 7 - v * 9 + t * .42f));
                    var tint = Mix(Blue, Chapters[thesis].Accent, q);
                    if (j > 0) Line(old, p, 1, Alpha(tint, .025f + .14f * intensity));
                    if ((j + k * 7) % 37 == 0) Dot(p, 1 + intensity, Alpha(tint, intensity * .7f));
                    old = p;
                }
            }
        }

        /// <summary>Entangled pairs: two particles circle each other, joined by a flickering wave. Their spins always flip together.</summary>
        void DrawEntangledPairs(int w, int h, float t)
        {
            Raylib.BeginBlendMode(BlendMode.Additive);
            for (int k = 0; k < 6; k++)
            {
                var centre = new Vector2(w * (k % 2 == 0 ? .073f : .927f) + MathF.Sin(t * .1f + k) * 18,
                    h * (.22f + .27f * (k / 2)) + MathF.Cos(t * .09f + k) * 35);
                float radius = 19 + 13 * Hash(k, 9), angle = t * (0.4f + 0.3f * Hash(k, 10)) * (k % 2 == 0 ? 1 : -1) + k;
                var off = new Vector2(MathF.Cos(angle), MathF.Sin(angle) * 0.55f) * radius;
                Vector2 a = centre + off, b = centre - off;
                var color = Raylib.ColorFromHSV(185 + 70 * Hash(k, 11), 0.55f, 1f);
                // The connecting wave.
                var across = Vector2.Normalize(new Vector2(-(b - a).Y, (b - a).X) + new Vector2(0.001f, 0));
                Vector2 old = a;
                float breath = 0.5f + 0.5f * MathF.Sin(t * .7f + k * 3);
                for (int s = 1; s <= 24; s++)
                {
                    float u = s / 24f;
                    var p = Vector2.Lerp(a, b, u) + across * MathF.Sin(u * MathF.PI * 2 - t * 1.2f) * 4 * MathF.Sin(u * MathF.PI);
                    Raylib.DrawLineEx(old, p, 1.2f, Alpha(color, 0.07f + 0.1f * breath));
                    old = p;
                }
                // The spin turns over slowly at the end of every period instead of jumping.
                float phase = t * 0.3f + Hash(k, 12) * 5, turn = Smooth(Math.Clamp((phase % 1 - .6f) / .4f, 0, 1));
                float spin = ((int)phase % 2 == 0 ? 1 : -1) * (1 - 2 * turn);
                foreach (var (p, s) in new[] { (a, spin), (b, -spin) })
                {
                    for (int g = 3; g >= 1; g--) Raylib.DrawCircleV(p, 2.5f + g * 3, Alpha(color, 0.08f));
                    Raylib.DrawCircleV(p, 3, Alpha(Color.White, 0.9f));
                    var tip = p + new Vector2(0, -14 * s);
                    Raylib.DrawLineEx(p, tip, 1.5f, Alpha(color, 0.55f));
                    Raylib.DrawLineEx(tip, tip + new Vector2(-4, 5 * s), 1.5f, Alpha(color, 0.55f));
                    Raylib.DrawLineEx(tip, tip + new Vector2(4, 5 * s), 1.5f, Alpha(color, 0.55f));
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
                float rad = 26 + 36 * shape * MathF.Sqrt(Hash(k, 40 + thesis));
                float shimmer = 0.5f + 0.5f * MathF.Sin(t * 3 + k);
                var p = centre + new Vector2(MathF.Cos(theta), MathF.Sin(theta) * 0.8f) * rad;
                Raylib.DrawCircleV(p, 1.3f, Alpha(Raylib.ColorFromHSV(200 + 60 * Hash(k, 5), 0.5f, 1f), 0.15f + 0.35f * shimmer));
            }
            for (int g = 1; g <= 3; g++) Raylib.DrawCircleV(centre, 10 + g * 9, new Color(120, 160, 255, 10));
            Raylib.EndBlendMode();
        }
    }
}
