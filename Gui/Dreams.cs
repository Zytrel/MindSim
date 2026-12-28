using System.Numerics;
using System.Text.Json;
using Raylib_cs;
using static System.MathF;

namespace MindSim;

partial class View
{
    // One point map for both renderers. Only the image clock runs during sleep.
    sealed record Motif(string[] Words, int[][] Paths, int[] Points);
    static readonly Dictionary<string, Motif> motifs = ReadMotifs();
    // Specific phrases win over individual words. Resolve each distinct caption only once.
    static readonly (string Token, Motif Shape)[] cues = motifs.Values
        .SelectMany(m => m.Words.Select(word => (Token: " " + word + " ", Shape: m)))
        .OrderByDescending(c => c.Token.Length).ToArray();
    static readonly Dictionary<string, Motif?> pictures = new();

    static Dictionary<string, Motif> ReadMotifs()
    {
        using var stream = typeof(View).Assembly.GetManifestResourceStream("dreams.json")!;
        using var data = JsonDocument.Parse(stream);
        return data.RootElement.EnumerateObject().ToDictionary(item => item.Name, item =>
            new Motif(item.Value.GetProperty("words").EnumerateArray().Select(w => w.GetString()!)
                .Concat(item.Value.TryGetProperty("glyphs", out var glyphs)
                    ? glyphs.EnumerateArray().Select(w => Cryptic.Of(w.GetString()!))
                    : Enumerable.Empty<string>()).ToArray(),
                item.Value.GetProperty("paths").EnumerateArray().Select(p => p.EnumerateArray().Select(n => n.GetInt32()).ToArray()).ToArray(),
                item.Value.GetProperty("points").EnumerateArray().Select(n => n.GetInt32()).ToArray()));
    }

    // Windows version only: a line written by the local AI shows what the AI itself drew for it (see
    // LocalAiSketch.cs), however clumsy; with a share of 100 % every line does. As long as nobody has drawn its
    // thing, there is a single point of light: no symbol drawn by hand stands in for it.
    static readonly Motif blank = new(Array.Empty<string>(), new[] { new[] { 0, 0 } }, new[] { 0, 0 });
    static readonly Dictionary<LocalAi.Drawing, Motif> sketched = new(ReferenceEqualityComparer.Instance);

    static Motif Sketched(LocalAi.Drawing drawing)
    {
        if (sketched.TryGetValue(drawing, out var motif)) return motif;
        // Where the points of light sit follows the care the drawing was made with (see LocalAiCraft.cs).
        return sketched[drawing] = new Motif(Array.Empty<string>(), drawing.Paths, LocalAi.Lights(drawing));
    }

    // A drawing as a reality with a manner of its own shows it (see Dialects.cs): made once for every manner.
    static readonly Dictionary<(Motif, (int, int, int)), Motif> written = new();

    static Motif Written(Motif drawn, Signs? signs)
    {
        if (signs == null) return drawn;
        var manner = signs.Manner;
        if (manner == (0, 0, 0)) return drawn;
        if (written.TryGetValue((drawn, manner), out var motif)) return motif;
        var (paths, points) = Dialect.Apply(drawn.Paths, drawn.Points, manner.Soft, manner.Slant, manner.Sparse);
        return written[(drawn, manner)] = new Motif(drawn.Words, paths, points);
    }

    // A symbol as the hand of an age draws it (see Ages.cs): made once for every life and step of its hand.
    const int HandSteps = 12;
    static readonly Dictionary<(Motif, int, int), Motif> aged = new();

    /// <summary>
    /// A picture as a life of this age shows it: a baby only scribbles (the longest strokes, off their place and
    /// wobbly), a child draws clumsily, in youth the hand is nearly sure, and from adulthood on the picture is as
    /// it is. The hand is the one of the gallery (see Book.Draft), and every life has its own.
    /// </summary>
    static Motif Aged(Motif drawn, double hand, int life)
    {
        int step = (int)Math.Round(Math.Clamp(hand, 0, 1) * HandSteps);
        if (step >= HandSteps || drawn == blank) return drawn;
        if (aged.TryGetValue((drawn, life, step), out var known)) return known;
        if (aged.Count > 6000) aged.Clear();
        var strokes = new List<int[]>();
        foreach (var (points, ink) in Book.Draft(drawn.Paths, symbolNames.TryGetValue(drawn, out var name) ? name : "", life, step / (double)HandSteps))
        {
            if (ink < .5f) continue;
            var stroke = new List<int>();
            foreach (var p in points)
            {
                int x = (int)MathF.Round(Math.Clamp(p.X, -9, 9)), y = (int)MathF.Round(Math.Clamp(p.Y, -9, 9));
                if (stroke.Count >= 2 && stroke[^2] == x && stroke[^1] == y) continue;
                stroke.Add(x); stroke.Add(y);
            }
            strokes.Add(stroke.ToArray());
        }
        var paths = strokes.ToArray();
        // The points of light sit where an unpractised hand puts them: on the corners and the middles of long lines.
        return aged[(drawn, life, step)] = new Motif(drawn.Words, paths, LocalAi.CornerLights(paths));
    }

    /// <summary>
    /// The picture of a moment. "Hand" and "life": how sure the hand of the one who shows it is at its age, and
    /// whose it is (see Aged); without them the picture is as it is, as the Afterglow and the book show it.
    /// </summary>
    static Motif Picture(bool alien, Moment e, Signs? signs = null, double hand = 1, int life = 0)
    {
        // Every reality shows a thing the way its own hand draws it, or the way another reality passed it on,
        // and in its own manner. A young life shows no more of the kept drawings than its age lets it.
        if (!alien && LocalAi.Sketched(e.Text))
            return LocalAi.SketchFor(e.Text.En, signs, hand) is { } drawing ? Aged(Written(Sketched(drawing), signs), hand, life) : blank;
        // The model draws nothing for an alien life, whose events nobody can read. While all the others show only what the
        // open collection has learned to draw, its signs are no clearer than that hand either.
        if (alien && LocalAi.DrawsAll) hand = Math.Min(hand, LocalAi.Hand());
        return Aged(Symbol(alien, e) ?? motifs[alien ? "alien" : e.Good ? "bloom" : "moon"], hand, life);
    }

    /// <summary>
    /// For "--ages-test sheet": a few symbols as lives of different ages show them, with how each age speaks and
    /// what it makes of some lines of the catalogue (an SVG picture).
    /// </summary>
    internal static string AgesSheet(bool german)
    {
        (Txt Name, double Lived)[] ages =
        {
            (new("Baby, gerade da", "Baby, just arrived"), .012), (new("Baby", "Baby"), .055), (new("Kind, früh", "Child, early"), .085), (new("Kind, spät", "Child, late"), .18),
            (new("Jugend, früh", "Youth, early"), .22), (new("Jugend, spät", "Youth, late"), .30), (new("Erwachsen", "Grown up"), .5),
        };
        string[] names = new[] { "sun", "cat", "house", "heart", "key", "boat", "tree", "bird", "star", "letter" }.Where(motifs.ContainsKey).Take(5).ToArray();
        var lines = new[] { "Child+", "Child-", "Youth+" }.Select((g, k) => Stories.Catalogue[g][k * 3 % Stories.Catalogue[g].Length].Text).ToArray();
        const int cell = 150, left = 20, top = 46;
        int width = left * 2 + ages.Length * cell, height = top + names.Length * cell + 30 + lines.Length * 24 + 16;
        var svg = new System.Text.StringBuilder();
        svg.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{width}\" height=\"{height}\" style=\"background:#0a1224\">\n");
        string T(Txt t) => System.Net.WebUtility.HtmlEncode(german ? t.De : t.En);
        for (int k = 0; k < ages.Length; k++)
        {
            double x = left + k * cell + 8;
            svg.Append($"<text x=\"{x}\" y=\"18\" fill=\"#c8d4ec\" font-family=\"sans-serif\" font-size=\"14\">{T(ages[k].Name)}</text>\n");
            svg.Append($"<text x=\"{x}\" y=\"36\" fill=\"#8496b8\" font-family=\"sans-serif\" font-size=\"12\">{T(Ages.Stages[Ages.Stage(ages[k].Lived)])}</text>\n");
            for (int row = 0; row < names.Length; row++)
            {
                var shape = Aged(motifs[names[row]], Ages.Hand(ages[k].Lived), 7 + row);
                double cx = left + k * cell + cell / 2.0, cy = top + row * cell + cell / 2.0, unit = cell / 24.0;
                foreach (var path in shape.Paths)
                    if (path.Length >= 4)
                        svg.Append("<polyline points=\"" + string.Join(" ", Enumerable.Range(0, path.Length / 2).Select(i => FormattableString.Invariant($"{cx + path[2 * i] * unit:0.#},{cy - path[2 * i + 1] * unit:0.#}")))
                                   + "\" fill=\"none\" stroke=\"#ffdc9b\" stroke-opacity=\".5\" stroke-width=\"1.4\" stroke-linejoin=\"round\" stroke-linecap=\"round\"/>\n");
                for (int i = 0; i + 1 < shape.Points.Length; i += 2)
                    svg.Append(FormattableString.Invariant($"<circle cx=\"{cx + shape.Points[i] * unit:0.#}\" cy=\"{cy - shape.Points[i + 1] * unit:0.#}\" r=\"2.2\" fill=\"#ffffff\"/>\n"));
            }
            for (int row = 0; row < lines.Length; row++)
            {
                var said = Ages.Say(lines[row], Ages.Stage(ages[k].Lived), $"{k}#{row}");
                string text = T(said);
                if (text.Length > 22) text = text[..21] + "…";
                svg.Append($"<text x=\"{x}\" y=\"{top + names.Length * cell + 34 + row * 24}\" fill=\"#ffdc9b\" font-family=\"sans-serif\" font-size=\"12\">{text}</text>\n");
            }
        }
        svg.Append("</svg>\n");
        return svg.ToString();
    }

    /// <summary>The picture of a moment as a living reality shows it at its age.</summary>
    static Motif Picture(Reality life, Moment e) => Picture(life.Alien, e, life.Signs, life.DrawingHand, life.LifeId);

    /// <summary>The symbol that belongs to a line: the one it names, or the one its words point to. Null if it has none of its own.</summary>
    static Motif? Symbol(bool alien, Moment e) => Symbol(alien, e.Text);

    /// <summary>The name of the symbol a line of a human reality points to, whoever wrote it and whatever is drawn for it (for the wishes, see Wishes.cs).</summary>
    internal static string? SymbolName(Txt line) => Symbol(false, line) is { } shape ? NameOf(shape, line) : null;

    /// <summary>The name of a shape. A picture imagined from two symbols counts as its first (the one the moment itself had); a figure of a new kind has none.</summary>
    static string? NameOf(Motif shape, Txt line) =>
        symbolNames.TryGetValue(shape, out var name) ? name
        : line.Motif is { } id && id.IndexOf('+') is > 0 and int plus && motifs.ContainsKey(id[..plus]) ? id[..plus] : null;

    // Abilities of the Mind (see Abilities.cs): pictures imagined from two symbols, and figures of a new kind.
    static readonly Dictionary<string, Motif?> composed = new(StringComparer.Ordinal);

    static Motif? Composed(string id)
    {
        if (composed.TryGetValue(id, out var known)) return known;
        Motif? made = null;
        int plus = id.IndexOf('+');
        if (plus > 0 && motifs.TryGetValue(id[..plus], out var a) && motifs.TryGetValue(id[(plus + 1)..], out var b))
        {
            // Both symbols, smaller, leaning on each other: the first up on the left, the second down on the right.
            static int[] Place(int[] p, int dx, int dy)
            {
                var q = new int[p.Length];
                for (int k = 0; k + 1 < p.Length; k += 2) { q[k] = (int)MathF.Round(p[k] * .62f) + dx; q[k + 1] = (int)MathF.Round(p[k + 1] * .62f) + dy; }
                return q;
            }
            static IEnumerable<int> Thin(int[] p) => Enumerable.Range(0, p.Length / 2).Where(k => k % 2 == 0).Take(18).SelectMany(k => new[] { p[k * 2], p[k * 2 + 1] });
            made = new Motif(Array.Empty<string>(),
                a.Paths.Select(p => Place(p, -3, 3)).Concat(b.Paths.Select(p => Place(p, 3, -3))).ToArray(),
                Thin(Place(a.Points, -3, 3)).Concat(Thin(Place(b.Points, 3, -3))).ToArray());
        }
        else if (id.StartsWith("made:", StringComparison.Ordinal) && int.TryParse(id[5..], out int seed))
            made = Sketched(new LocalAi.Drawing(Abilities.MadePaths(seed), 1, false));
        return composed[id] = made;
    }

    static Motif? Symbol(bool alien, Txt caption)
    {
        if (caption.Motif is { Length: >0 } id && motifs.TryGetValue(id,out var chosen)) return chosen;
        if (caption.Motif is { Length: > 0 } own && (own.Contains('+') || own.StartsWith("made:", StringComparison.Ordinal)) && Composed(own) is { } joined) return joined;
        string text = caption.En;
        if (!pictures.TryGetValue(text, out var shape))
        {
            // Only match the outcome, not the quoted premonition that follows it.
            int end = text.IndexOf(" (", StringComparison.Ordinal);
            string outcome = alien ? text : (end < 0 ? text : text[..end]).ToLowerInvariant();
            string line = " " + outcome + " ";
            shape = cues.FirstOrDefault(c => line.Contains(c.Token, StringComparison.Ordinal)).Shape;
            pictures[text] = shape;
        }
        return shape;
    }

    static readonly Dictionary<Motif, string> symbolNames = new(motifs.Select(m => KeyValuePair.Create(m.Value, m.Key)), ReferenceEqualityComparer.Instance);
    /// <summary>The names of all symbols (see dreams.json).</summary>
    internal static IEnumerable<string> Symbols => motifs.Keys;

    /// <summary>
    /// The name of the symbol a line shows, for the book of discoveries. Null where the line has no symbol of its
    /// own (it then shows a bloom or a moon) or shows what the local AI drew for it.
    /// </summary>
    internal static string? SymbolOf(bool alien, Moment e) =>
        !alien && LocalAi.Sketched(e.Text) ? null : Symbol(alien, e) is { } shape ? NameOf(shape, e.Text) : null;

    /// <summary>The strokes of a symbol by its name (a 20 by 20 sheet, y pointing up), or null.</summary>
    /// <summary>The names of all symbols, in the order of the catalogue.</summary>
    internal static readonly string[] SymbolNames = motifs.Keys.ToArray();
    internal static int[][]? SymbolPaths(string name) => motifs.TryGetValue(name, out var shape) ? shape.Paths : null;

    // One short gesture for a strong new event, even when several arrive in a single frame.
    static void UpdateFigure(Bubble b, float dt)
    {
        var life = b.Reality;
        b.FigureAge += dt;
        if (b.FigureAge >= 4.4f) b.FigureFade = 0;
        if (life.State != State.Awake) b.FigureFade = Max(0, b.FigureFade - dt * 2);
        if (b.SeenMoments == life.Moments.Count) return;
        var strongest = life.Moments[b.SeenMoments];
        for (int j = b.SeenMoments + 1; j < life.Moments.Count; j++)
            if (life.Moments[j].Strength > strongest.Strength) strongest = life.Moments[j];
        b.SeenMoments = life.Moments.Count;
        if (life.State != State.Awake || b.FigureAge < 12f || strongest.Strength < .73) return;
        b.Figure = Picture(life, strongest).Points;
        b.FigureAge = 0;
        b.FigureFade = 1;
    }

    readonly List<(Vector3 Center, float Diameter, Color Tint)> particleGlows = new(), particleDots = new();

    /// <summary>All particles of all realities: first their glows (added like light), then trails and cores.</summary>
    void DrawParticleLights()
    {
        Rlgl.DisableDepthMask();
        Raylib.BeginBlendMode(BlendMode.Additive);
        foreach (var (center, diameter, tint) in particleGlows) SoftDot(center, diameter, tint);
        Raylib.EndBlendMode();
        foreach (var (center, diameter, tint) in particleDots) Disc(center, diameter, tint);
        DepthMaskOn();
        particleGlows.Clear(); particleDots.Clear();
    }

    // Blend only the displayed positions. Gravity, collisions and velocities continue underneath.
    void DrawParticles(Bubble b, Vector3 front, Vector3 right, Vector3 up)
    {
        float dot = b.Reality.AgePhase == 0 ? .045f : .06f;
        float age = b.FigureAge;
        bool active = age < 4.4f && b.FigureFade > 0;
        // The same points that closed the previous life briefly gather
        // once more as its successor clears the Mind. Physics runs throughout.
        var life = b.Reality;
        var last = b.Returning && !b.Bluescreen && life.Moments.Count > 0
            ? Picture(life, life.Moments[life.Peak]) : null;
        float gather = last == null ? 0 : Ramp(b.ReturnT/.17f);
        if (!b.Returning && b.Heirloom is { } memory && b.Rebirth > 4)
        {
            last = Picture(false, memory, life.Signs, life.DrawingHand, life.LifeId);
            gather = Ramp((b.Rebirth-4)/.94f) * Ramp((7-b.Rebirth)/1.28f);
        }
        if (last != null && gather > .5f)
        {
            var ink = Alpha(Ivory,.48f * (2*gather-1) * b.Size);
            Vector3 At(int x,int y) => b.Position + (.118f*(right*x+up*y) + front*.34f)*b.Size;
            foreach (var path in last.Paths)
                for (int j=2;j<path.Length;j+=2)
                    Raylib.DrawLine3D(At(path[j-2],path[j-1]),At(path[j],path[j+1]),ink);
        }
        // A shared sway keeps the silhouette intact. A smaller wave travels across it.
        float beat = active ? age * 2.85f + b.Phase : 0;
        float angle = .12f * Sin(beat);
        float c = Cos(angle), s = Sin(angle);
        float drift = .085f * Sin(beat * .75f);
        float lift = .24f + .06f * Cos(beat * 1.5f);
        float spacing = .088f + .003f * Sin(beat);
        for (int k = 0; k < b.Particles.Length; k++)
        {
            float scale = ParticleScale(b, k);
            if (scale <= .02f) continue;
            var p = b.Particles[k];
            var tint = ParticleColor(b, k);
            if (scale < 1) tint = Mix(tint, Ivory, .6f * (1 - scale));   // a point that is just appearing glows pale
            if (active && k * 2 < b.Figure.Length)
            {
                float t = age - .045f * (k % 5);
                float blend = Smooth(Math.Clamp(t / 1.08f, 0, 1)) * Smooth(Math.Clamp((4.2f - t) / 1.28f, 0, 1)) * b.FigureFade;
                float x = spacing * b.Figure[k*2], y = spacing * b.Figure[k*2+1];
                float wave = beat * 1.55f - 3.1f*x + .75f*y;
                float z = .34f - .22f*(x*x+y*y) + .09f*Cos(wave);
                var target = right*(drift + c*x - s*y) + up*(lift + s*x + c*y + .058f*Sin(wave)) + front*z;
                p = Vector3.Lerp(p, target, blend);
                tint = Mix(tint, Ivory, .28f * blend * b.Light);
            }
            if (last != null)
            {
                if (k*2 < last.Points.Length)
                {
                    var q = .118f*(right*last.Points[2*k] + up*last.Points[2*k+1]) + front*.34f;
                    p = Vector3.Lerp(p, q, gather);
                    tint = Mix(tint,Gold,.68f*gather);
                    scale *= 1+.28f*gather;
                }
                else scale *= 1-gather;
            }
            if (scale <= .02f) continue;
            var center = b.Position + p * b.Size * Swell;
            float diameter = 2 * dot * b.Size * scale;
            // Like the particles in the thesis pictures: a pale, bright core, a soft glow in its own color and a short
            // fading trail behind it along its way (no trail while it sleeps or forms a picture).
            particleGlows.Add((center, diameter * 5.5f, Alpha(tint, .3f * (.45f + .55f * b.Light))));
            float trail = (active && k * 2 < b.Figure.Length) || b.Returning ? 0 : (1 - b.Sleep)*(1-gather);
            if (trail > .05f)
                for (int j = 7; j >= 1; j--)
                    particleDots.Add((center - b.Velocity[k] * (j * .022f * b.Size), diameter * (1 - j * .09f), Alpha(tint, trail * (.35f - j * .04f))));
            float top = Max(tint.R, Max(tint.G, tint.B));
            var pale = new Color((byte)(tint.R + (top - tint.R) * .62f), (byte)(tint.G + (top - tint.G) * .62f), (byte)(tint.B + (top - tint.B) * .62f), (byte)255);
            particleDots.Add((center, diameter, pale));
        }
    }

    static Moment DreamAt(Bubble b, int step)
    {
        var i=b.Reality;
        int n=i.Moments.Count;
        // Memory, an ability of the Mind: the first dream of this sleep is of an earlier life (see Abilities.cs).
        if (i.Recalled is { } earlier && (step == 0 || n == 0)) return earlier;
        return i.Moments[step==0 ? i.Peak : (n-1-(step-1)%n)];
    }

    static void UpdateDream(Bubble b, float dt)
    {
        // Offset the quiet intervals by the bubble's phase so sleepers do not pulse together.
        b.DreamTime = b.Sleep > 0 ? b.DreamTime + dt : 0;
        float elapsed = b.DreamTime - (.7f + .65f * b.Phase);
        float at = elapsed % 11;
        b.DreamLight = Smooth(Math.Clamp(MathF.Min(at, 5 - at) / 1.25f, 0, 1));
        b.Dream = b.DreamLight > 0 && (b.Reality.Moments.Count > 0 || b.Reality.Recalled != null) ? DreamAt(b, (int)(elapsed / 11)) : null;
    }

    void DrawDream(Bubble b, float radius)
    {
        if (b.Dream is not { } e || Remote > 90 || b.Returning) return;
        float alpha = .46f * b.DreamLight * b.Sleep * Smooth(Math.Clamp((90 - distance) / 55, 0, 1));
        if (alpha < .01f) return;
        float t = b.DreamTime;
        var forward = Vector3.Normalize(camera.Target - camera.Position);
        var right = Vector3.Normalize(Vector3.Cross(forward, camera.Up));
        var up = Vector3.Cross(right, forward);
        var center = b.Position + radius * (up * (.21f + .035f * Sin(t * 1.3f)) - forward * .24f);
        var shape = Picture(b.Reality, e);
        var tint=e.Good ? new Color(255,220,155,255) : new Color(155,205,255,255);
        float scale=.76f*radius*(.061f+.009f*(float)e.Strength)*(1+.045f*Sin(t+b.Phase));
        foreach(var path in shape.Paths)
        {
            var prev=center;
            for(int j=0;j<path.Length;j+=2)
            {
                float x=path[j],y=path[j+1];
                var p=center+scale*(right*(x+.24f*Sin(.94f*t+y*.38f))+up*(y+.22f*Cos(t+x*.41f)));
                if(j>0) Raylib.DrawLine3D(prev,p,Alpha(tint,.88f*alpha));
                if(j==0 || x!=path[0] || y!=path[1])
                {
                    float size=scale*(1.9f+.48f*Sin(2*t+x+y));
                    Radiance(pearl,p,size,Alpha(tint,alpha));
                }
                prev=p;
            }
        }
    }
}
