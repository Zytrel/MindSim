using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;

namespace MindSim;

// The sketchbook of a collection: the model draws the pictures that stand for its own lines, in dreams and in the
// figures of the points. It cannot see, so it draws the way it speaks at first: blindly. What changes with practice
// is what it is given to look at, exactly like at school. At first nothing (scribbles), then a few of the symbols
// drawn by hand for other things (first shapes), then more and more often the symbol of the very thing it is to
// draw, which it copies with a hand that is left less and less to chance. A thing nobody ever drew for it stays its
// own drawing for good. Nothing is smoothed afterwards: every drawing is shown as the model made it, and the first
// one of every thing is kept.
//
// Every reality has a hand of its own (see Signs): of the drawings kept of a thing, a clumsy one shows the least
// and a sure one the best (see LocalAiCraft.cs: a later drawing is not the better one just because it is later).
// Along a quantum echo two realities pass each other the things they draw more clearly.

/// <summary>
/// What one reality makes of the drawings of the collection. Its hand, from clumsy (0) to sure (1), is its own from
/// the start and decides which of the kept drawings of a thing it shows, from the least to the best. What
/// another reality gave it along a quantum echo is remembered thing by thing.
/// </summary>
sealed partial class Signs
{
    public double Hand { get; }
    /// <summary>Thing → how clearly it is drawn since another reality passed it on (0 to 1, like the hand).</summary>
    public SortedDictionary<string, double> Given { get; } = new(StringComparer.Ordinal);

    public Signs(int lifeId)
    {
        // The hand belongs to the life: the same again after loading, and without touching the dice of the model.
        uint h = (uint)lifeId * 2654435761u;
        h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
        Hand = Math.Sqrt((h & 0xFFFFFF) / (double)0x1000000);   // more sure hands than clumsy ones
        Lean(lifeId);   // and a slight manner of its own (see Dialects.cs)
    }

    public double Level(string thing) => Given.TryGetValue(thing, out double given) ? Math.Max(given, Hand) : Hand;
}

static partial class LocalAi
{
    /// <summary>
    /// One drawing: strokes on the grid of the dream symbols (x, y, x, y … from -9 to 9), how practised the hand was
    /// when it was made (0 to 1), whether the symbol of that very thing lay beside it, and how close a look at it
    /// the hand got (0: none, 1: a glance from afar … 4: the symbol as it is; see LookAt).
    /// </summary>
    internal sealed record Drawing(int[][] Paths, double Hand, bool Copied, int Look = 0);

    sealed class Sketch
    {
        public readonly List<Drawing> Versions = new();
        public int Lines;      // how many lines of the collection it stands for
        public int At;         // the count of drawings when its last one was made: the latest come first in the book
    }

    /// <summary>So many drawings until the hand is practised. Blind before "Shapes", copying from "Copies" on.</summary>
    const int Practised = 120;
    static int practised = Practised;   // shorter only in the self-test
    const double Shapes = .1, Copies = .35, Redraw = .2;
    const int NameBatch = 12, KeptVersions = 6, MostLines = 20_000;

    /// <summary>The model also draws the symbols of its lines (switch in the window).</summary>
    public static bool Sketches { get; private set; } = true;
    /// <summary>The lines of the model show its own drawings: only while it is switched on, otherwise the symbols drawn by hand.</summary>
    public static bool Sketching => Sketches && Enabled;

    static readonly Dictionary<string, Sketch> sketches = new();   // thing → its drawings (under "gate")
    static readonly List<string> unnamed = new();                  // lines whose thing nobody named yet, the newest last (under "gate")
    static readonly ConcurrentDictionary<string, string> thingOf = new();   // English text of a line → its thing
    static readonly ConcurrentDictionary<string, Drawing> latest = new();   // thing → its newest drawing
    static readonly ConcurrentDictionary<string, Drawing[]> kept = new();   // thing → all its kept drawings, the first one first
    static readonly ConcurrentDictionary<string, Drawing[]> ranked = new(); // thing → the same drawings, the best one last
    // Lines the view wanted a drawing for although nobody has named their thing: they are named before the others.
    static readonly ConcurrentQueue<string> wanted = new();
    static readonly ConcurrentDictionary<string, byte> asked = new();
    static int drawn;          // drawings made in this collection: the practice of its hand
    static int sinceSketch;    // batches of text since the sketchbook last had its turn

    // The symbols drawn by hand (the same file the dreams use): what can be put beside the model to copy.
    static readonly string[] templateNames;
    // The strokes of a symbol → its points of light as they were set by hand (filled while the symbols are read).
    static readonly Dictionary<int[][], int[]> templateLights = new(ReferenceEqualityComparer.Instance);
    static readonly Dictionary<string, int[][]> templates = ReadTemplates(out templateNames);

    static Dictionary<string, int[][]> ReadTemplates(out string[] names)
    {
        var all = new Dictionary<string, int[][]>();
        var also = new List<(string Word, int[][] Paths)>();
        names = Array.Empty<string>();
        using var stream = typeof(LocalAi).Assembly.GetManifestResourceStream("dreams.json");
        if (stream == null) return all;
        using var data = JsonDocument.Parse(stream);
        foreach (var item in data.RootElement.EnumerateObject())
        {
            if (item.Name == "alien") continue;
            var paths = item.Value.GetProperty("paths").EnumerateArray().Select(p => p.EnumerateArray().Select(n => n.GetInt32()).ToArray()).ToArray();
            all[item.Name.ToLowerInvariant()] = paths;
            templateLights[paths] = item.Value.GetProperty("points").EnumerateArray().Select(n => n.GetInt32()).ToArray();
            // A symbol also answers to the single words it is known by ("lock" is drawn as the key).
            foreach (var word in item.Value.GetProperty("words").EnumerateArray())
                if (word.GetString() is { } w && w.All(c => c is >= 'a' and <= 'z')) also.Add((w, paths));
        }
        names = all.Keys.ToArray();
        foreach (var (word, paths) in also) all.TryAdd(word, paths);
        return all;
    }

    // ---------------------------------------------------------------- What the view asks

    /// <summary>
    /// The drawing that stands for a line right now, or null: nobody has drawn its thing yet. A line whose thing has
    /// no name either (one of the catalogue, a station of a life path) is noted, so that it gets one soon.
    /// </summary>
    internal static Drawing? SketchFor(string english, Signs? signs = null, double age = 1)
    {
        english = Bare(english);
        if (thingOf.TryGetValue(english, out var thing)) return SketchOf(thing, signs, age);
        if (asked.Count < 4000 && asked.TryAdd(english, 0)) wanted.Enqueue(english);
        return null;
    }

    /// <summary>An event that proved a premonition right carries the thought behind it in brackets.</summary>
    static string Bare(string english) => english.IndexOf(" (", StringComparison.Ordinal) is > 0 and int end ? english[..end] : english;

    /// <summary>
    /// The drawing of a thing as one reality shows it: with its hand, or as it was given, one of the kept drawings
    /// from the least to the best. Without a reality the latest.
    /// </summary>
    internal static Drawing? SketchOf(string thing, Signs? signs = null, double age = 1)
    {
        if (!kept.TryGetValue(thing, out var versions) || versions.Length == 0) return null;
        if (signs == null || !ranked.TryGetValue(thing, out var order) || order.Length == 0) return versions[^1];
        // "Age": how sure the hand of the life is at its age (see Ages.cs). A baby shows the least of the kept
        // drawings however sure the hand of its reality is, and with the years it shows better ones.
        return order[Which(Math.Min(signs.Level(thing), age), order.Length)];
    }

    static int Which(double level, int versions) => (int)Math.Round(Math.Clamp(level, 0, 1) * (versions - 1));

    /// <summary>So many things at most pass from one reality to the other along one quantum echo.</summary>
    const int Passed = 2;

    /// <summary>
    /// Along a quantum echo: each of the two takes from the other up to two of the things the other has met in its
    /// life and draws more clearly, and draws them like that from now on. Only what makes a difference that can be
    /// seen counts. Answers the things each one got.
    /// </summary>
    internal static (string[] ToSender, string[] ToTarget) Trade(Reality sender, Reality target)
    {
        if (!Sketching || sender.Alien || target.Alien) return (Array.Empty<string>(), Array.Empty<string>());
        return (Pass(target, sender), Pass(sender, target));
    }

    static string[] Pass(Reality giver, Reality taker)
    {
        var better = new List<(string Thing, double Level, double Gap)>();
        var seen = new HashSet<string>();
        for (int k = giver.Moments.Count - 1; k >= 0 && k >= giver.Moments.Count - 60; k--)
        {
            if (!thingOf.TryGetValue(Bare(giver.Moments[k].Text.En), out var thing) || !seen.Add(thing)) continue;
            if (!kept.TryGetValue(thing, out var versions)) continue;
            double has = giver.Signs.Level(thing), had = taker.Signs.Level(thing);
            if (Which(has, versions.Length) > Which(had, versions.Length)) better.Add((thing, has, has - had));
        }
        var passed = better.OrderByDescending(b => b.Gap).ThenBy(b => b.Thing, StringComparer.Ordinal).Take(Passed).ToArray();
        foreach (var (thing, level, _) in passed) taker.Signs.Given[thing] = level;
        return passed.Select(p => p.Thing).ToArray();
    }

    /// <summary>
    /// Whether a line shows the drawing of the model instead of a symbol drawn by hand: every line it wrote, and
    /// with a share of 100 % every line there is. Then no finished symbol stands in for a drawing that is missing.
    /// </summary>
    internal static bool Sketched(Txt text) => Sketching && (text.Generated || Share >= 1);

    /// <summary>With a share of 100 % every line shows what the AI drew, none the symbols drawn by hand.</summary>
    internal static bool DrawsAll => Sketching && Share >= 1;

    /// <summary>How practised the hand of the open collection is, from 0 to 1.</summary>
    public static double Hand() => Math.Min(1, Volatile.Read(ref drawn) / (double)practised);

    /// <summary>The stages of the drawing hand, by name.</summary>
    public static readonly Txt[] SketchStages =
    {
        new("Gekritzel", "scribbles"), new("erste Formen", "first shapes"), new("Abzeichnen", "copying"), new("sichere Hand", "a steady hand"),
    };

    /// <summary>Which of those stages the hand of the open collection has reached (0 to 3).</summary>
    public static int SketchLevel()
    {
        double hand = Hand();
        return hand < Shapes ? 0 : hand < Copies ? 1 : hand < 1 ? 2 : 3;
    }

    /// <summary>The name of that stage, for the window.</summary>
    public static Txt SketchStage() => SketchStages[SketchLevel()];

    /// <summary>How many things have a drawing, and how many drawings were made in all.</summary>
    public static (int Things, int Drawn) SketchCount() => (latest.Count, Volatile.Read(ref drawn));

    /// <summary>The drawing made last (for the button of the sketchbook), or null while nothing is drawn.</summary>
    internal static Drawing? NewestSketch => newest;
    static volatile Drawing? newest;

    /// <summary>
    /// The pages of the sketchbook for the window: every thing that was drawn with all its kept drawings, the first
    /// one first, the thing drawn last in front.
    /// </summary>
    internal static (string Thing, Drawing[] Versions)[] Sketchbook()
    {
        lock (gate)
            return sketches.Where(s => s.Value.Versions.Count > 0).OrderByDescending(s => s.Value.Versions.Count).ThenByDescending(s => s.Value.At)
                .Select(s => (s.Key, s.Value.Versions.ToArray())).ToArray();
    }

    /// <summary>How many drawings the hand has made: it changes whenever the sketchbook does.</summary>
    internal static int SketchesMade => Volatile.Read(ref drawn);

    /// <summary>Every thing that was drawn with how well its best kept drawing came out (for the sign on what is new, News.cs).</summary>
    internal static (string Thing, int Mark)[] SketchMarks()
    {
        lock (gate)
            return sketches.Where(s => s.Value.Versions.Count > 0).Select(s => (s.Key, s.Value.Versions.Max(MarkOf))).ToArray();
    }

    /// <summary>
    /// For the look back (see MorningGift.cs): of the things drawn since the hand had made "since" drawings, the one
    /// whose latest drawing has the most to show. No drawing is judged by what it means, only by what can be seen:
    /// a steadier hand, more strokes and corners, more of the sheet used.
    /// </summary>
    internal static (string Thing, Drawing Drawing)? Finest(int since)
    {
        lock (gate)
            return sketches.Where(s => s.Value.Versions.Count > 0 && s.Value.At > since)
                .Select(s => (Thing: s.Key, Drawing: s.Value.Versions[^1]))
                .OrderByDescending(s => Richness(s.Drawing)).ThenBy(s => s.Thing, StringComparer.Ordinal)
                .Select(s => ((string, Drawing)?)s).FirstOrDefault();
    }

    static double Richness(Drawing drawing)
    {
        int points = 0, left = 9, right = -9, low = 9, high = -9;
        foreach (var path in drawing.Paths)
            for (int j = 0; j + 1 < path.Length; j += 2)
            {
                points++;
                left = Math.Min(left, path[j]); right = Math.Max(right, path[j]);
                low = Math.Min(low, path[j + 1]); high = Math.Max(high, path[j + 1]);
            }
        if (points == 0) return 0;
        return drawing.Hand + Math.Min(points, 24) / 24.0 * .6 + (right - left + high - low) / 36.0 * .4;
    }

    // ---------------------------------------------------------------- What the writer does

    /// <summary>A line was kept: somebody has to say which thing stands for it. (Under "gate".)</summary>
    static void Unnamed(string english)
    {
        if (!thingOf.ContainsKey(english)) unnamed.Add(english);
    }

    /// <summary>
    /// The next piece of work in the sketchbook, or null: to name the things of new lines, or to draw a thing. The
    /// thing most lines wait for comes first; one that was drawn with a much less practised hand is drawn again.
    /// (Under "gate".)
    /// </summary>
    static Job? SketchJob()
    {
        // What is on the screen right now comes first.
        bool urgent = false;
        while (wanted.TryDequeue(out var line)) { Unnamed(line); urgent = true; }
        double hand = Hand(), most = 0;
        string? thing = null;
        foreach (var (name, sketch) in sketches)
        {
            double need = Undrawn(name, sketch, hand) * Math.Min(sketch.Lines, 12) * (.8 + .4 * dice.NextDouble());
            if (need > most) { most = need; thing = name; }
        }
        // Naming comes first, but never twice in a row while a thing waits to be drawn: in a young world at a share
        // of 100 % new lines come onto the screen all the time, and nothing would ever be drawn.
        if (unnamed.Count > 0 && (thing == null || (!namedLast && (urgent || unnamed.Count >= NameBatch))))
        {
            namedLast = true;
            return new("", false, false, "name");
        }
        namedLast = false;
        return thing == null ? null : new(thing, false, false, "draw");
    }
    static bool namedLast;   // the last piece of work in the sketchbook was naming (under "gate")

    /// <summary>
    /// How much a thing wants to be drawn (0: not at all): a first drawing before most second ones. A thing that is
    /// copied is drawn again when the hand gets a closer look at its symbol, the others whenever the hand has grown.
    /// </summary>
    static double Undrawn(string name, Sketch sketch, double hand)
    {
        if (sketch.Lines == 0) return 0;
        if (sketch.Versions.Count == 0) return 8;
        var last = sketch.Versions[^1];
        if (LookAt(name, hand, last.Look) > last.Look) return 3;
        if (last.Look > 0) return 0;
        return hand - last.Hand >= Redraw ? 1 + 4 * (hand - last.Hand) : 0;
    }

    /// <summary>The closest look there is: the symbol as it was drawn by hand.</summary>
    const int Closest = 4;

    /// <summary>How close the look at the symbol was, in words (for a drawing that was copied).</summary>
    internal static Txt LookName(int look) => look switch
    {
        1 => new("flüchtiger Blick", "a glance"), 2 => new("näherer Blick", "a closer look"), 3 => new("naher Blick", "a close look"), _ => new("Vorlage daneben", "template beside it"),
    };

    /// <summary>
    /// How close a look at the symbol of a thing the hand gets for its next drawing: 0 none (no symbol was drawn for
    /// it, or the hand does not copy yet), 1 a glance from afar, 2 and 3 closer, 4 the symbol as it is. Copying
    /// begins for every thing at its own time, the look gets closer as the hand grows, and no thing is seen closely
    /// at once: every drawing of it comes one step closer ("last": the look of its latest drawing). Only a steady
    /// hand skips the first glance. So every thing finds its shape step by step, whenever it is first drawn.
    /// </summary>
    static int LookAt(string thing, double hand, int last)
    {
        if (hand < Copies || !templates.ContainsKey(thing)) return 0;
        double ease = (hand - Copies) / (1 - Copies), own = .35 * Book.Chance(thing, 31);
        if (ease < own) return 0;
        double near = hand >= 1 ? 1 : (ease - own) / (1 - own);
        int most = near >= 1 ? Closest : near >= .6 ? 3 : near >= .3 ? 2 : 1;
        return Math.Min(most, Math.Max(last + 1, hand >= 1 ? 2 : 1));
    }

    /// <summary>
    /// A symbol as it looks from a distance: at the first glance only its longest strokes, with every other corner
    /// missing and all of it on a coarse grid; then more strokes and corners; then nearly everything on a finer
    /// grid; at the closest look the symbol itself. This is what is put beside the model, like a picture that is
    /// held closer and closer: what it then draws is its own.
    /// </summary>
    static int[][] Glance(int[][] symbol, int look)
    {
        if (look >= Closest) return symbol;
        double share = look <= 1 ? .4 : look == 2 ? .6 : .8;
        int grid = look <= 2 ? 3 : 2, thin = look <= 1 ? 2 : 1;
        static double Length(int[] p) { double l = 0; for (int i = 2; i + 1 < p.Length; i += 2) l += Math.Sqrt(Math.Pow(p[i] - p[i - 2], 2) + Math.Pow(p[i + 1] - p[i - 1], 2)); return l; }
        int count = Math.Max(1, (int)Math.Ceiling(symbol.Length * share - 1e-9));
        var seen = Enumerable.Range(0, symbol.Length).OrderByDescending(j => Length(symbol[j])).ThenBy(j => j).Take(count).OrderBy(j => j);
        var strokes = new List<int[]>();
        foreach (int j in seen)
        {
            int n = symbol[j].Length / 2;
            var stroke = new List<int>();
            for (int i = 0; i < n; i++)
            {
                if (thin > 1 && n > 4 && i % thin != 0 && i != n - 1) continue;
                int x = Math.Clamp((int)Math.Round(symbol[j][i * 2] / (double)grid, MidpointRounding.AwayFromZero) * grid, -9, 9);
                int y = Math.Clamp((int)Math.Round(symbol[j][i * 2 + 1] / (double)grid, MidpointRounding.AwayFromZero) * grid, -9, 9);
                if (stroke.Count >= 2 && stroke[^2] == x && stroke[^1] == y) continue;
                stroke.Add(x); stroke.Add(y);
            }
            if (stroke.Count >= 4) strokes.Add(stroke.ToArray());
        }
        // A symbol of nothing but small strokes would vanish on the coarse grid: then its longest stroke stays as it is.
        return strokes.Count > 0 ? strokes.ToArray() : new[] { symbol[seen.First()] };
    }

    /// <summary>How much waits in the sketchbook: lines without a thing, and things that want a drawing. (Under "gate".)</summary>
    static int SketchWork()
    {
        while (wanted.TryDequeue(out var line)) Unnamed(line);
        double hand = Hand();
        return unnamed.Count + sketches.Count(s => Undrawn(s.Key, s.Value, hand) > 0);
    }

    /// <summary>Asks the model which thing could stand for each of a few lines as a small picture.</summary>
    static void NameThings(CancellationToken token)
    {
        string[] lines;
        string[] own;
        lock (gate)
        {
            int count = Math.Min(NameBatch, unnamed.Count);
            lines = unnamed.GetRange(unnamed.Count - count, count).ToArray();
            unnamed.RemoveRange(unnamed.Count - count, count);
            own = sketches.Where(s => !templates.ContainsKey(s.Key)).OrderByDescending(s => s.Value.Lines).Take(40).Select(s => s.Key).ToArray();
        }
        if (lines.Length == 0) return;
        string system = "For every event you name the one thing that could stand for it as a small picture: a single concrete English noun in lower case, " +
                        "something one can draw with a few lines. If one of the known things fits even roughly, use it; otherwise name your own. " +
                        "Known things: " + string.Join(", ", templateNames.Concat(own)) + ". Answer only with JSON.";
        string events = "Events:\n" + string.Join("\n", lines.Select((line, i) => $"{i + 1}. {line}"));
        string schema = Json(w =>
        {
            w.WriteStartObject(); w.WriteString("type", "object");
            w.WriteStartObject("properties"); w.WriteStartObject("things");
            w.WriteString("type", "array"); w.WriteNumber("minItems", lines.Length); w.WriteNumber("maxItems", lines.Length);
            w.WriteStartObject("items"); w.WriteString("type", "string"); w.WriteString("pattern", "^[a-z]{2,14}$"); w.WriteEndObject();
            w.WriteEndObject(); w.WriteEndObject();
            w.WriteStartArray("required"); w.WriteStringValue("things"); w.WriteEndArray();
            w.WriteBoolean("additionalProperties", false);
            w.WriteEndObject();
        });
        string content = Converse(new[] { ("system", system), ("user", events) }, schema, lines.Length * 8 + 40, token, .3);
        try
        {
            using var answer = JsonDocument.Parse(content);
            var things = answer.RootElement.GetProperty("things").EnumerateArray().Select(t => t.GetString() ?? "").ToArray();
            if (things.Length != lines.Length) throw new JsonException();
            lock (gate)
                for (int i = 0; i < lines.Length; i++)
                    if (things[i].Length >= 2) Name(lines[i], things[i]);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            // Not this time: the lines wait for another turn, behind the newer ones.
            lock (gate) unnamed.InsertRange(0, lines);
        }
        WriteLibrary();
    }

    /// <summary>This thing stands for that line. (Under "gate".)</summary>
    static void Name(string english, string thing)
    {
        if (thingOf.Count >= MostLines || !thingOf.TryAdd(english, thing)) return;
        if (!sketches.TryGetValue(thing, out var sketch)) sketches[thing] = sketch = new Sketch();
        sketch.Lines++;
    }

    /// <summary>
    /// Lets the model draw a thing. How practised its hand is decides what lies beside it and how much is left to
    /// chance: nothing and a loose hand at first, then symbols of other things, then the symbol of the thing itself,
    /// if there is one: first as a glance from afar, then closer with every drawing (see LookAt and Glance).
    /// </summary>
    static void Draw(string thing, CancellationToken token)
    {
        double hand = Hand();
        bool known = templates.TryGetValue(thing, out var template);
        int look;
        lock (gate) look = LookAt(thing, hand, sketches.TryGetValue(thing, out var earlier) && earlier.Versions.Count > 0 ? earlier.Versions[^1].Look : 0);
        bool copy = look > 0;
        var board = hand < Shapes ? new List<string>()
            : templateNames.Where(n => n != thing && (!known || templates[n] != template)).OrderBy(_ => dice.Next()).Take(copy ? 2 : 3).ToList();
        if (copy) board.Insert(dice.Next(board.Count + 1), thing);
        double ease = hand < Shapes ? 0 : Math.Min(1, (hand - Shapes) / (Copies - Shapes));
        // A copy is drawn with a hand that is only a little loose, and the unlikeliest numbers are left out.
        // (Tried with Gemma 4 E2B: with nothing held back in the choice of every number, a falling temperature
        // alone gave no steps. A copy was either exact or a tiny tangle, at 1.3 about every second time and still
        // now and then at 1.0. So what changes from drawing to drawing is how closely the symbol is seen.)
        double temperature = copy ? look switch { 1 => 1.1, 2 => 1.0, 3 => .9, _ => .65 } : hand < Shapes ? 1.3 : 1.1 - .3 * ease;

        var turns = new List<(string, string)>
        {
            ("system", "You draw simple line symbols on a grid. x runs from -9 (left) to 9 (right), y from -9 (bottom) to 9 (top). " +
                       "A drawing is a list of strokes; a stroke is a list of whole numbers x, y, x, y, … whose points are joined by straight lines in that order. " +
                       "Draw large, filling most of the grid, with few strokes. Answer only with JSON."),
        };
        foreach (string shown in board)
        {
            turns.Add(("user", "Draw: " + shown));
            var strokes = copy && shown == thing ? Glance(templates[shown], look) : templates[shown];
            turns.Add(("assistant", Json(w => { w.WriteStartObject(); WriteStrokes(w, "strokes", strokes); w.WriteEndObject(); })));
        }
        turns.Add(("user", "Draw: " + thing));
        // What is drawn freely stays short. A copy may be as long as what lies beside it, so that every symbol
        // drawn by hand can be copied whole, with its dots; the answer as a whole is no longer than before.
        var beside = copy ? Glance(templates[thing], look) : null;
        string schema = beside == null ? StrokeSchema(OwnStrokes, OwnPoints, false)
            : StrokeSchema(Math.Max(OwnStrokes, beside.Length), Math.Max(OwnPoints, beside.Max(s => s.Length / 2)), beside.Any(s => s.Length == 2));
        string content = Converse(turns, schema, 420, token, temperature, false);
        int[][]? paths = null;
        try
        {
            using var answer = JsonDocument.Parse(content);
            paths = Strokes(answer.RootElement.GetProperty("strokes"));
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException) { }
        lock (gate)
        {
            if (!sketches.TryGetValue(thing, out var sketch)) return;   // the collection was changed meanwhile
            if (paths == null)
            {
                // Nothing that can be shown. A thing that keeps failing is not asked for again and again.
                Interlocked.Increment(ref dropped);
                sketch.Lines = Math.Max(0, sketch.Lines - 2);
                return;
            }
            Add(thing, sketch, new Drawing(paths, hand, copy, look));
            sketch.At = Interlocked.Increment(ref drawn);
        }
        WriteLibrary();
    }

    /// <summary>
    /// A new drawing of a thing. The first one is kept for good and the latest stays the latest; when there are too
    /// many, the one between them that came out worst goes, of equally good ones the earliest. (Under "gate".)
    /// </summary>
    static void Add(string thing, Sketch sketch, Drawing drawing)
    {
        Regard(thing, drawing);
        sketch.Versions.Add(drawing);
        if (sketch.Versions.Count > KeptVersions)
        {
            int worst = 1;
            for (int k = 2; k < sketch.Versions.Count - 1; k++)
                if (MarkOf(sketch.Versions[k]) < MarkOf(sketch.Versions[worst])) worst = k;
            sketch.Versions.RemoveAt(worst);
        }
        latest[thing] = drawing;
        newest = drawing;
        kept[thing] = sketch.Versions.ToArray();
        ranked[thing] = Ranked(sketch.Versions);
    }

    /// <summary>So many strokes of so many points the model draws freely; a copy may have as many as its symbol.</summary>
    const int OwnStrokes = 6, OwnPoints = 14;
    /// <summary>
    /// The most a drawing can hold at all. The symbols drawn by hand have up to nine strokes of up to twenty points,
    /// and some of their strokes are single dots: a practised hand must be able to draw every one of them whole.
    /// </summary>
    const int MostStrokes = 12, MostPoints = 24;

    static readonly ConcurrentDictionary<(int, int, bool), string> strokeSchemas = new();

    /// <summary>The form of an answer: so many strokes of so many points at most, with or without single dots.</summary>
    static string StrokeSchema(int strokes, int points, bool dots) => strokeSchemas.GetOrAdd(
        (Math.Min(strokes, MostStrokes), Math.Min(points, MostPoints), dots), limits => Json(w =>
    {
        w.WriteStartObject(); w.WriteString("type", "object");
        w.WriteStartObject("properties"); w.WriteStartObject("strokes");
        w.WriteString("type", "array"); w.WriteNumber("minItems", 1); w.WriteNumber("maxItems", limits.Item1);
        w.WriteStartObject("items"); w.WriteString("type", "array"); w.WriteNumber("minItems", limits.Item3 ? 2 : 4); w.WriteNumber("maxItems", limits.Item2 * 2);
        w.WriteStartObject("items"); w.WriteString("type", "integer"); w.WriteNumber("minimum", -9); w.WriteNumber("maximum", 9); w.WriteEndObject();
        w.WriteEndObject();
        w.WriteEndObject(); w.WriteEndObject();
        w.WriteStartArray("required"); w.WriteStringValue("strokes"); w.WriteEndArray();
        w.WriteBoolean("additionalProperties", false);
        w.WriteEndObject();
    }));

    static void WriteStrokes(Utf8JsonWriter w, string? name, int[][] paths)
    {
        if (name != null) w.WriteStartArray(name); else w.WriteStartArray();
        foreach (var path in paths)
        {
            w.WriteStartArray();
            foreach (int n in path) w.WriteNumberValue(n);
            w.WriteEndArray();
        }
        w.WriteEndArray();
    }

    /// <summary>
    /// What can be shown of the strokes somebody wrote: whole points on the grid, no point twice in a row, at most
    /// twelve strokes of at most twenty-four points. A stroke that is a single point is a dot. Null if nothing is left.
    /// </summary>
    static int[][]? Strokes(JsonElement list)
    {
        var paths = new List<int[]>();
        if (list.ValueKind != JsonValueKind.Array) return null;
        foreach (var stroke in list.EnumerateArray())
        {
            if (stroke.ValueKind != JsonValueKind.Array) continue;
            var numbers = stroke.EnumerateArray().Where(n => n.ValueKind == JsonValueKind.Number && n.TryGetDouble(out _))
                .Select(n => (int)Math.Clamp(Math.Round(n.GetDouble()), -9, 9)).ToArray();
            var path = new List<int>();
            for (int i = 0; i + 1 < numbers.Length && path.Count < MostPoints * 2; i += 2)
                if (path.Count < 2 || path[^2] != numbers[i] || path[^1] != numbers[i + 1]) { path.Add(numbers[i]); path.Add(numbers[i + 1]); }
            if (path.Count >= 2 && paths.Count < MostStrokes) paths.Add(path.ToArray());
        }
        return paths.Count == 0 ? null : paths.ToArray();
    }

    // ---------------------------------------------------------------- Kept with the collection

    static void EmptySketchbook()
    {
        sketches.Clear(); unnamed.Clear(); thingOf.Clear(); latest.Clear(); kept.Clear(); ranked.Clear(); asked.Clear();
        while (wanted.TryDequeue(out _)) { }
        Volatile.Write(ref drawn, 0);
        newest = null;
        sinceSketch = 0;
        namedLast = false;
    }

    /// <summary>Before the lines are read: then every line knows whether its thing has a name already.</summary>
    static void ReadSketchbook(JsonElement root)
    {
        if (!root.TryGetProperty("sketchbook", out var book) || book.ValueKind != JsonValueKind.Object) return;
        if (book.TryGetProperty("drawn", out var count) && count.TryGetInt32(out int made)) Volatile.Write(ref drawn, Math.Max(0, made));
        if (book.TryGetProperty("things", out var things) && things.ValueKind == JsonValueKind.Object)
            foreach (var thing in things.EnumerateObject())
            {
                var sketch = new Sketch();
                foreach (var version in thing.Value.EnumerateArray())
                {
                    if (version.ValueKind != JsonValueKind.Array || version.GetArrayLength() < 4 || Strokes(version[3]) is not { } paths) continue;
                    bool copied = version[1].ValueKind == JsonValueKind.True;
                    // Collections of before the looks: a copy was made with the whole symbol beside it.
                    int look = version.GetArrayLength() > 4 && version[4].TryGetInt32(out int l) ? Math.Clamp(l, 0, Closest) : copied ? Closest : 0;
                    Add(thing.Name, sketch, new Drawing(paths, version[0].TryGetDouble(out double hand) ? Math.Clamp(hand, 0, 1) : 0, copied, look));
                    if (version[2].TryGetInt32(out int at)) sketch.At = at;
                }
                sketches[thing.Name] = sketch;
            }
        // Read thing by thing, the last one read is not the one drawn last.
        newest = sketches.Values.Where(s => s.Versions.Count > 0).OrderByDescending(s => s.At).FirstOrDefault()?.Versions[^1];
        if (book.TryGetProperty("lines", out var lines) && lines.ValueKind == JsonValueKind.Object)
            foreach (var line in lines.EnumerateObject())
                if (line.Value.GetString() is { Length: >= 2 } thing) Name(line.Name, thing);
    }

    static void WriteSketchbook(Utf8JsonWriter w)
    {
        if (sketches.Count == 0 && thingOf.IsEmpty) return;
        w.WriteStartObject("sketchbook");
        w.WriteNumber("drawn", Volatile.Read(ref drawn));
        w.WriteStartObject("things");
        foreach (var (thing, sketch) in sketches)
        {
            if (sketch.Versions.Count == 0) continue;
            w.WriteStartArray(thing);
            foreach (var version in sketch.Versions)
            {
                // How practised the hand was, whether the symbol lay beside it, when the thing was last drawn, the strokes,
                // and how close a look at the symbol the hand got.
                w.WriteStartArray();
                w.WriteNumberValue(Math.Round(version.Hand, 3)); w.WriteBooleanValue(version.Copied); w.WriteNumberValue(sketch.At);
                WriteStrokes(w, null, version.Paths);
                w.WriteNumberValue(version.Look);
                w.WriteEndArray();
            }
            w.WriteEndArray();
        }
        w.WriteEndObject();
        w.WriteStartObject("lines");
        foreach (var (line, thing) in thingOf) w.WriteString(line, thing);
        w.WriteEndObject();
        w.WriteEndObject();
    }

    /// <summary>
    /// "--ai-sketch": the sketchbook without a model. What somebody wrote as strokes is tidied, a drawing is found
    /// through its line, the book comes back from the file as it was written, and the work is chosen in the right order.
    /// </summary>
    static bool SketchSelfTest(Action<string> say)
    {
        bool fine = true;
        void Expect(bool right, string what) { say((right ? "ok   " : "WRONG ") + what); fine &= right; }
        NewCollection();
        using (var strokes = JsonDocument.Parse("[[0,0,0,0,3,4,12,-30,5],[7],[1,1],\"x\",[2,2,2,2]]"))
        {
            var paths = Strokes(strokes.RootElement);
            Expect(paths != null && paths.Length == 3 && paths[0].SequenceEqual(new[] { 0, 0, 3, 4, 9, -9 }) && paths[1].SequenceEqual(new[] { 1, 1 }) && paths[2].SequenceEqual(new[] { 2, 2 }),
                "strokes are tidied: whole points on the grid, none twice in a row");
        }
        using (var nothing = JsonDocument.Parse("[[5],[]]")) Expect(Strokes(nothing.RootElement) == null, "strokes without a point are no drawing");
        Expect(templates.ContainsKey("key") && templates.ContainsKey("lock") && templates["lock"] == templates["key"] && !templates.ContainsKey("alien") && templateNames.Length >= 50,
            $"the symbols drawn by hand are known ({templateNames.Length}), also by their other words");
        Expect(Accept("Child+", "Der Schlüssel passt ins alte Schloss", "The key fits the old lock", true) && Accept("Child-", "Ein Brief geht im Regen auf", "A letter comes apart in the rain", true),
            "two lines are kept");
        Job? job;
        lock (gate) job = SketchJob();
        Expect(job?.What == "name", "first of all somebody has to name their things");
        lock (gate) { unnamed.Clear(); namedLast = false; Name("The key fits the old lock", "key"); Name("A letter comes apart in the rain", "raincloud"); }
        Expect(SketchFor("The key fits the old lock") == null && SketchStage().En == "scribbles", "a thing nobody has drawn has no drawing");
        bool wasOn = Enabled; double share = Share;
        Enabled = true; Share = 1;
        bool all = Sketched(new Txt("Der Bus wartet", "The bus waits")) && Sketched(new Txt("a", "b") { Generated = true });
        Share = .5;
        bool own = !Sketched(new Txt("Der Bus wartet", "The bus waits")) && Sketched(new Txt("a", "b") { Generated = true });
        Enabled = false;
        bool none = !Sketched(new Txt("a", "b") { Generated = true });
        Enabled = wasOn; Share = share;
        Expect(all && own && none, "with a share of 100 % every line shows a drawing of the model, below that its own lines, switched off none");
        Expect(SketchFor("The bus waits") == null, "a line of the catalogue has no drawing at first");
        lock (gate) job = SketchJob();
        Expect(job?.What == "name" && unnamed.Contains("The bus waits"), "but it is noted, so that somebody names its thing");
        // A young world: a new line comes onto the screen before every turn of the sketchbook. Drawing gets its turn all the same.
        var turns = new List<string>();
        for (int k = 0; k < 6; k++)
        {
            SketchFor($"A new line {k}");
            lock (gate) turns.Add(SketchJob()?.What ?? "nothing");
        }
        Expect(turns.SequenceEqual(new[] { "draw", "name", "draw", "name", "draw", "name" }), "while new lines keep coming, naming and drawing take turns: " + string.Join(", ", turns));
        lock (gate) { unnamed.Clear(); namedLast = false; }
        lock (gate) job = SketchJob();
        Expect(job is { What: "draw" }, "then a thing is drawn");
        var first = new Drawing(new[] { new[] { 0, 0, 1, 1 } }, 0, false);
        lock (gate) { Add("key", sketches["key"], first); sketches["key"].At = Interlocked.Increment(ref drawn); }
        Expect(SketchFor("The key fits the old lock") == first && SketchFor("The key fits the old lock (the premonition was: \"Where is it?\")") == first, "its lines show the drawing, with a premonition behind them too");
        lock (gate) job = SketchJob();
        Expect(job is { What: "draw", Group: "raincloud" }, "the thing without a drawing comes before a second drawing of the other");
        lock (gate) { Add("raincloud", sketches["raincloud"], new Drawing(new[] { new[] { -2, 0, 2, 0 }, new[] { 0, -3 } }, 0, false)); sketches["raincloud"].At = Interlocked.Increment(ref drawn); }
        lock (gate) job = SketchJob();
        Expect(job == null, "nothing is drawn again as long as the hand is no more practised");
        Volatile.Write(ref drawn, practised / 2);
        lock (gate) job = SketchJob();
        Expect(job is { What: "draw" } && SketchStage().En == "copying", "with a more practised hand the things are drawn again");
        for (int k = 1; k <= KeptVersions + 2; k++)
            lock (gate) Add("key", sketches["key"], new Drawing(new[] { new[] { 0, 0, k, k } }, Math.Min(1, k / 8.0), k > 4));
        string before, after;
        WriteLibrary();
        before = File.ReadAllText(LibraryFile);
        lock (gate) { Empty(); ReadLibrary(); }
        WriteLibrary();
        after = File.ReadAllText(LibraryFile);
        var book = Sketchbook();
        var key = book.FirstOrDefault(p => p.Thing == "key").Versions;
        Expect(before == after && book.Length == 2, "the sketchbook comes back from the file as it was written");
        Expect(key is { Length: KeptVersions } && key[0].Paths[0].SequenceEqual(first.Paths[0]) && key[^1].Paths[0][2] == KeptVersions + 2 && key[^1].Copied,
            "the first drawing of a thing is kept for good, of the later ones the latest");
        Expect(SketchFor("The key fits the old lock") == key![^1] && Volatile.Read(ref drawn) == practised / 2, "and the lines find their drawings again");

        // Copying: the symbol of a thing is seen from afar first, then closer with every drawing.
        var symbols = templates.Values.Distinct().ToArray();
        static string Flat(int[][] paths) => string.Join("|", paths.Select(p => string.Join(",", p)));
        int apart = 0;
        bool sound = true;
        foreach (var symbol in symbols)
        {
            var looks = Enumerable.Range(1, Closest).Select(look => Glance(symbol, look)).ToArray();
            sound &= looks[^1] == symbol && looks.All(l => l.Length > 0 && l.Length <= symbol.Length && l.All(s => s.Length >= 2 && s.Length % 2 == 0 && s.All(n => n is >= -9 and <= 9)));
            sound &= looks[0].Sum(s => s.Length) <= looks[2].Sum(s => s.Length) && looks[1].Sum(s => s.Length) <= symbol.Sum(s => s.Length);
            if (looks.Select(Flat).Distinct().Count() == Closest) apart++;
        }
        Expect(sound && apart >= symbols.Length * 9 / 10, $"a symbol seen from afar has fewer strokes and corners on a coarser grid; of {symbols.Length} symbols {apart} look different at each of the {Closest} looks");
        // Every symbol drawn by hand fits into a drawing whole, at every look, and comes back as it was written.
        int whole = 0, tight = 0;
        foreach (var symbol in symbols)
        {
            bool fits = true;
            for (int look = 1; look <= Closest; look++)
            {
                var glance = Glance(symbol, look);
                using var written = JsonDocument.Parse(Json(w => WriteStrokes(w, null, glance)));
                fits &= Strokes(written.RootElement) is { } back && Flat(back) == Flat(glance);
            }
            if (fits) whole++;
            if (symbol.Length > OwnStrokes || symbol.Any(s => s.Length / 2 > OwnPoints || s.Length == 2)) tight++;
        }
        using (var form = JsonDocument.Parse(StrokeSchema(9, 20, true)))
        using (var free = JsonDocument.Parse(StrokeSchema(OwnStrokes, OwnPoints, false)))
        {
            static (int Strokes, int Low, int High) Limits(JsonDocument d) { var s = d.RootElement.GetProperty("properties").GetProperty("strokes"); return (s.GetProperty("maxItems").GetInt32(), s.GetProperty("items").GetProperty("minItems").GetInt32(), s.GetProperty("items").GetProperty("maxItems").GetInt32()); }
            Expect(whole == symbols.Length && tight > 0 && Limits(form) == (9, 2, 40) && Limits(free) == (OwnStrokes, 4, OwnPoints * 2),
                $"every symbol drawn by hand can be copied whole ({tight} of {symbols.Length} are larger than a free drawing or have dots), a free drawing stays short");
        }
        var path = new List<int>();
        for (int k = 0, last = 0; k < 65; k++)
        {
            int look = LookAt("door", Copies + k / 100.0, last);
            if (look > last) { path.Add(look); last = look; }
        }
        Expect(LookAt("door", Copies - .01, 0) == 0 && LookAt("raincloud", 1, 0) == 0 && path.SequenceEqual(new[] { 1, 2, 3 }) && LookAt("door", 1, 3) == Closest,
            "while the hand learns to copy, the look at a symbol gets closer step by step, and only a practised hand sees it as it is: " + string.Join(", ", path));
        Expect(LookAt("door", 1, 0) == 2 && LookAt("door", 1, 2) == 3 && LookAt("door", 1, 3) == Closest && LookAt("door", 1, Closest) == Closest,
            "a practised hand does not see a new thing closely at once either: three drawings until it is true");
        lock (gate)
        {
            var door = new Sketch { Lines = 3 };
            door.Versions.Add(new Drawing(new[] { new[] { 0, 0, 1, 1 } }, .9, true, 2));
            double closer = Undrawn("door", door, 1);
            door.Versions.Add(new Drawing(new[] { new[] { 0, 0, 1, 1 } }, 1, true, Closest));
            var cloud = new Sketch { Lines = 3 };
            cloud.Versions.Add(new Drawing(new[] { new[] { 0, 0, 1, 1 } }, .9, false));
            Expect(closer > 0 && Undrawn("door", door, 1) == 0 && Undrawn("raincloud", cloud, 1) == 0 && Undrawn("raincloud", cloud, .5) == 0,
                "a copy is drawn again for a closer look and never after the closest one; a thing without a symbol only when the hand has grown");
        }

        // Every reality has a hand of its own, and along a quantum echo the clearer drawing passes on.
        int clumsyId = Enumerable.Range(1, 5000).First(id => new Signs(id).Hand < .08), sureId = Enumerable.Range(1, 5000).First(id => new Signs(id).Hand > .95);
        var hands = Enumerable.Range(1, 2000).Select(id => new Signs(id).Hand).ToArray();
        Expect(new Signs(clumsyId).Hand == new Signs(clumsyId).Hand && hands.Average() is > .6 and < .72 && hands.Min() >= 0 && hands.Max() <= 1,
            $"the hand of a life is its own and stays the same (on average {hands.Average() * 100:0} %)");

        // How well a drawing came out decides which one a sure hand shows, not how late it was made.
        var doorSymbol = templates["door"];
        var scribble = new Drawing(new[] { new[] { -1, 0, 1, 1, 0, -1, 2, 0 } }, .05, false);
        var true1 = new Drawing(doorSymbol.Select(s => s.ToArray()).ToArray(), .8, true, Closest);
        var slipped = new Drawing(new[] { new[] { -2, 3, 3, 2, -1, -2, 2, 4, 3, -1, -2, 1 } }, 1, true, Closest);
        var nearer = new Drawing(Glance(doorSymbol, 3), .9, true, 3);
        Drawing[] doors;
        lock (gate)
        {
            Name("The door stays open", "door");
            foreach (var d in new[] { scribble, nearer, true1, slipped }) Add("door", sketches["door"], d);
            doors = sketches["door"].Versions.ToArray();
        }
        Expect(Quality(true1) > .95 && Quality(nearer) > Quality(slipped) + .2 && Quality(true1) > Quality(nearer) && Quality(scribble) < .45 && Quality(slipped) < .45,
            $"a drawing is judged by what came out: the true copy {Quality(true1) * 100:0}, a close look {Quality(nearer) * 100:0}, a hand that slipped {Quality(slipped) * 100:0}, a scribble {Quality(scribble) * 100:0}");
        // Eyes are a few points only, but a cat without them is no cat.
        double worstCopy = 1, bestBlind = 0; int withMarks = 0, displaced = 0; string blindest = "";
        foreach (var (name, symbol) in templates)
        {
            var copy = new Drawing(symbol, 1, true, Closest);
            double full = QualityOf(copy, symbol);
            worstCopy = Math.Min(worstCopy, full);
            if (MarksMet(symbol, symbol).Count == 0) continue;
            var rest = symbol.Where(p => !(Enumerable.Range(0, p.Length / 2).Max(k => p[2 * k]) - Enumerable.Range(0, p.Length / 2).Min(k => p[2 * k]) <= 2
                                           && Enumerable.Range(0, p.Length / 2).Max(k => p[2 * k + 1]) - Enumerable.Range(0, p.Length / 2).Min(k => p[2 * k + 1]) <= 2)).ToArray();
            if (rest.Length == 0) continue;
            withMarks++;
            double blind = QualityOf(new Drawing(rest, 1, true, Closest), symbol);
            if (blind > bestBlind) { bestBlind = blind; blindest = name; }
            if (Math.Round(blind * 100) >= Math.Round(full * 100)) displaced++;
        }
        Expect(worstCopy > .995 && withMarks > 5 && bestBlind < .9 && displaced == 0,
            $"a true copy is rated {worstCopy * 10:0.0} or better, and one that leaves out the eyes and other small marks never gets past it: at most {bestBlind * 10:0.0} ({blindest}; {withMarks} symbols have such marks)");
        Expect(SketchOf("door", new Signs(sureId)) == true1 && SketchOf("door") == slipped && SketchOf("door", new Signs(clumsyId)) is { } least && least != true1 && least != nearer,
            "a sure reality shows the best drawing of a thing, not the latest; a clumsy one the least");
        lock (gate)
        {
            for (int k = 0; k < KeptVersions; k++) Add("door", sketches["door"], new Drawing(new[] { new[] { -2 + k, 3, 3, 2, -1, -2, 2, 4 } }, 1, true, Closest));
            doors = sketches["door"].Versions.ToArray();
        }
        Expect(doors.Length == KeptVersions && doors[0] == scribble && doors.Contains(true1) && doors[^1].Paths[0][0] == KeptVersions - 3 && SketchOf("door", new Signs(sureId)) == true1,
            "a drawing that came out well is not pushed out by later ones that did not; the first one and the latest stay");

        // The points of light follow the care a drawing was made with.
        var even = Lights(nearer);
        bool onStrokes = true, apartEnough = true;
        for (int j = 0; j + 1 < even.Length; j += 2) onStrokes &= Away(even[j], even[j + 1], nearer.Paths) <= .75;
        Expect(Lights(scribble).SequenceEqual(CornerLights(scribble.Paths)) && Lights(true1).SequenceEqual(templateLights[doorSymbol])
               && onStrokes && even.Length > CornerLights(nearer.Paths).Length && even.Length <= MostLights * 2,
            $"a scribble has its points of light on its corners, a close look spreads them along the strokes ({even.Length / 2}), a true copy has them where they were set by hand ({templateLights[doorSymbol].Length / 2})");
        int most = 0, least1 = int.MaxValue;
        foreach (var symbol in symbols)
        {
            var lights = EvenLights(symbol, 3);
            most = Math.Max(most, lights.Length / 2); least1 = Math.Min(least1, lights.Length / 2);
            for (int j = 0; j + 1 < lights.Length; j += 2) apartEnough &= Away(lights[j], lights[j + 1], symbol) <= .75;
            apartEnough &= LightsOf(new Drawing(symbol, 1, true, Closest), symbol) == templateLights[symbol];
        }
        Expect(apartEnough && most <= MostLights && least1 >= 4, $"spread along the strokes every symbol has between {least1} and {most} points of light, all of them on its lines");

        var world = new Mind(7);
        world.Awaken();
        for (int k = 0; k < 20000 && world.Active.Count(a => !a.Alien) < 2; k++) { world.Compute(.24 / 60 * 8); world.Spawn(8 / 60.0); }
        var two = world.Active.Where(a => !a.Alien).Take(2).ToArray();
        if (two.Length == 2)
        {
            Reality clumsy = two[0], sure = two[1];
            clumsy.LifeId = clumsyId; sure.LifeId = sureId;
            var line = new Txt("Der Schlüssel passt ins alte Schloss", "The key fits the old lock");
            sure.Moments.Add(new(1, line, .5, true)); clumsy.Moments.Add(new(1, line, .5, true));
            Expect(SketchFor(line.En, clumsy.Signs) == key[0] && SketchFor(line.En, sure.Signs) == key[^1],
                "a clumsy reality shows the first scribble of a thing, a sure one the latest drawing");
            Enabled = false;
            var (none1, none2) = Trade(sure, clumsy);
            Enabled = true;
            var (toSender, toTarget) = Trade(sure, clumsy);
            Expect(none1.Length + none2.Length == 0 && toSender.Length == 0 && toTarget is ["key"] && SketchFor(line.En, clumsy.Signs) == key[^1],
                "along an echo the clumsy one takes over the clearer drawing, and only while the local AI draws");
            var (again1, again2) = Trade(clumsy, sure);
            Expect(again1.Length + again2.Length == 0, "what both draw alike is not passed on again");
            using var stream = new MemoryStream();
            using (var w = new Utf8JsonWriter(stream)) { w.WriteStartObject(); Saved.Given(w, clumsy.Signs); w.WriteEndObject(); }
            using var saved = JsonDocument.Parse(stream.ToArray());
            var read = new Signs(clumsyId);
            Saved.Given(saved.RootElement, read);
            Expect(read.Given.Count == 1 && read.Level("key") == clumsy.Signs.Level("key") && read.Level("door") == read.Hand, "and what it was given comes back from the file");

            // Manners of drawing: two that exchange echoes again and again find a handwriting together (see Dialects.cs).
            Signs one = sure.Signs, other = clumsy.Signs;
            (one.Soft, one.Slant, one.Sparse) = (.12, .02, 0); (other.Soft, other.Slant, other.Sparse) = (.06, -.02, 0);
            one.Met.Clear(); other.Met.Clear();
            bool unseen = one.MannerName() == null && other.MannerName() == null;
            var first1 = Attune(sure, clumsy);
            Expect(unseen && first1 == (false, false) && one.Soft == .12 && other.Soft is > .06 and < .07 && other.MannerName() == null,
                "every life has a slight manner of its own that cannot be seen; at a first echo the fainter one takes a little of the other's");
            var second = Attune(clumsy, sure);
            Expect(second == (false, false) && one.Manner == other.Manner && one.Manner.Soft == 1 && !one.Distinct && one.MannerName()?.En == "a little rounder",
                $"at their second echo the two draw alike, and something of it can be seen: {one.MannerName()?.En}");
            var third = Attune(sure, clumsy);
            Expect(third == (true, true) && one.Distinct && other.Distinct && one.MannerName()?.De == "rund und weich",
                $"with the third they have found a handwriting together: {one.MannerName()?.De}");
            using var page = new MemoryStream();
            using (var w = new Utf8JsonWriter(page)) { w.WriteStartObject(); Saved.Given(w, one, true); w.WriteEndObject(); }
            using var kept1 = JsonDocument.Parse(page.ToArray());
            var back = new Signs(sureId);
            Saved.Given(kept1.RootElement, back);
            Expect(back.Manner == one.Manner && back.Shaped && back.Met.Count == 1 && back.Met.Values.Single() == 3 && !new Signs(sureId).Shaped,
                "and the handwriting comes back from the file, with whom it was found");
            Enabled = wasOn;
        }
        else Expect(false, "two realities for the exchange");

        // A whole world: every line of the catalogue stands for one of a dozen things with four drawings each.
        string[] dozen = { "key", "door", "letter", "bus", "cat", "sun", "boat", "book", "cup", "star", "hand", "phone" };
        lock (gate)
        {
            int n = 0;
            foreach (var entry in Stories.Catalogue.Where(g => !g.Key.StartsWith("Alien", StringComparison.Ordinal)).SelectMany(g => g.Value))
                Name(entry.Text.En, dozen[n++ % dozen.Length]);
            foreach (string thing in dozen)
                for (int k = sketches[thing].Versions.Count; k < 4; k++) Add(thing, sketches[thing], new Drawing(new[] { new[] { 0, 0, k, k } }, k / 3.0, k > 1));
        }
        Enabled = true;
        int echoes = 0, trades = 0, things = 0;
        var grown = new Mind(11);
        grown.Echo += (_, _, _) => echoes++;
        grown.Traded += (_, _, back, forth) => { trades++; things += back.Length + forth.Length; };
        grown.Awaken();
        for (int k = 0; k < 60000; k++) { grown.Compute(.24 / 60 * 8); grown.Spawn(8 / 60.0); }
        Enabled = wasOn;
        say($"     in a world of {grown.CompletedCount + grown.Active.Count} lives: {echoes} echoes, along {trades} of them {things} drawings were passed on");
        Expect(trades > 0 && trades <= echoes && things <= trades * 2 * Passed, "in a running world drawings pass along the quantum echoes");
        var lives = grown.Archive.Where(star => !star.Alien).Select(star => star.Signs).Concat(grown.Active.Where(a => !a.Alien).Select(a => a.Signs)).ToArray();
        int seen = lives.Count(l => l.MannerName() != null), distinct = lives.Count(l => l.Distinct), heirs = lives.Count(l => l.Like != null);
        var penned = lives.Where(s => s.Distinct).ToArray();
        int families = penned.Count(s => penned.Any(o => o != s && s.Kin(o)));
        Expect(penned.All(s => lives.All(o => s.Kin(o) == o.Kin(s) && (!s.Kin(o) || o.Manner == s.Manner))) && lives.Where(s => !s.Distinct).All(s => !lives.Any(s.Kin)),
            $"the family of a handwriting are all who draw in it and nobody else: {families} of {penned.Length} with a handwriting have relatives");
        say($"     of {lives.Length} lives {seen} draw in a manner that can be seen, {distinct} of them in a handwriting of their own, {heirs} have that of a life long gone: "
            + string.Join(" · ", lives.Where(l => l.Distinct).Select(l => l.MannerName()!.En).GroupBy(n => n).OrderByDescending(g => g.Count()).Take(6).Select(g => $"{g.Count()}× {g.Key}")));
        Expect(distinct > 0 && distinct < lives.Length / 2 && seen < lives.Length * 4 / 5 && heirs > 0 && lives.Where(l => l.Like != null).All(l => l.Distinct),
            "in a running world some realities find a handwriting, most do not, and now and then one of a life long gone comes back");

        // What a manner makes of a drawing.
        var cup = templates["cup"];
        var asDrawn = Dialect.Apply(cup, templateLights[cup], 0, 0, 0);
        bool sheet = true;
        int fewest = int.MaxValue;
        foreach (var symbol in symbols)
            for (int soft = -2; soft <= 2; soft++)
                for (int slant = -2; slant <= 2; slant++)
                    for (int sparse = 0; sparse <= 2; sparse++)
                    {
                        var (strokes, lights) = Dialect.Apply(symbol, templateLights[symbol], soft, slant, sparse);
                        sheet &= strokes.Length == symbol.Length && strokes.All(s => s.Length >= 2 && s.Length % 2 == 0 && s.All(n => n is >= -9 and <= 9)) && lights.All(n => n is >= -9 and <= 9);
                        fewest = Math.Min(fewest, lights.Length / 2);
                    }
        Expect(asDrawn.Paths == cup && asDrawn.Points == templateLights[cup] && sheet && fewest >= 6,
            $"in every manner every symbol keeps all its strokes on the sheet and at least {fewest} points of light");
        var box = new[] { new[] { -6, -6, 6, -6, 6, 6, -6, 6, -6, -6 } };
        var boxLights = EvenLights(box, 3);
        var round = Dialect.Apply(box, boxLights, 2, 0, 0);
        var clock = templates["clock"];
        var straight = Dialect.Apply(clock, templateLights[clock], -2, 0, 0);
        var leaning = Dialect.Apply(box, boxLights, 0, 2, 0);
        var few = Dialect.Apply(box, boxLights, 0, 0, 2);
        var fewer = Dialect.Apply(box, boxLights, 0, 0, 1);
        static double Middle(int[] points, bool top) => Enumerable.Range(0, points.Length / 2).Where(k => points[2 * k + 1] > 0 == top && points[2 * k + 1] != 0).Average(k => points[2 * k]);
        Expect(round.Paths[0].Length > box[0].Length && Enumerable.Range(0, round.Paths[0].Length / 2).All(k => Math.Abs(round.Paths[0][2 * k]) + Math.Abs(round.Paths[0][2 * k + 1]) < 12)
               && round.Points.Length == boxLights.Length,
            "round and soft: the corners are cut off, and the points of light go along");
        Expect(straight.Paths.All(s => s.All(n => n % 3 == 0)) && straight.Paths.Sum(s => s.Length) < clock.Sum(s => s.Length),
            "geometric: the corners sit on a coarse grid, and what was nearly straight is straight");
        Expect(Middle(leaning.Paths[0], true) > Middle(leaning.Paths[0], false) + 1 && Middle(leaning.Points, true) > Middle(leaning.Points, false) + 1,
            "leaning: the top goes to one side and the bottom to the other, strokes and points of light alike");
        Expect(few.Points.Length < fewer.Points.Length && fewer.Points.Length < boxLights.Length && few.Paths[0].SequenceEqual(box[0]),
            $"few points of light: of {boxLights.Length / 2} stay {fewer.Points.Length / 2}, or {few.Points.Length / 2}; the strokes stay as they are");
        Forget();
        return fine;
    }

    /// <summary>
    /// The sketchbook as a picture file (SVG) beside the collection, for the self-test: one row for every thing with
    /// all its kept drawings from the first to the latest, each with the practice of the hand, how well it came out
    /// and its place among the drawings of its thing (the best one has the highest), and with its points of light.
    /// </summary>
    static string SketchSheet()
    {
        var pages = Sketchbook().OrderBy(p => p.Thing, StringComparer.Ordinal).ToArray();
        const int cell = 150, left = 150;
        var svg = new StringBuilder();
        svg.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{left + KeptVersions * cell}\" height=\"{Math.Max(1, pages.Length) * cell}\" style=\"background:#0a1224\">\n");
        for (int row = 0; row < pages.Length; row++)
        {
            svg.Append($"<text x=\"12\" y=\"{row * cell + cell / 2 + 5}\" fill=\"#96aac8\" font-family=\"sans-serif\" font-size=\"15\">{pages[row].Thing}</text>\n");
            for (int k = 0; k < pages[row].Versions.Length; k++)
            {
                var drawing = pages[row].Versions[k];
                double cx = left + k * cell + cell / 2.0, cy = row * cell + cell / 2.0, unit = cell / 22.0;
                string ink = drawing.Copied ? "#ffdc9b" : "#9bcdff";
                int place = ranked.TryGetValue(pages[row].Thing, out var order) ? Array.IndexOf(order, drawing) + 1 : 0;
                svg.Append($"<text x=\"{cx - cell / 2.0 + 4:0}\" y=\"{cy - cell / 2.0 + 14:0}\" fill=\"#55688a\" font-family=\"sans-serif\" font-size=\"11\">{drawing.Hand * 100:0} % · {(drawing.Copied ? "look " + drawing.Look : "own")} · {Quality(drawing) * 100:0} · #{place}</text>\n");
                foreach (var path in drawing.Paths)
                {
                    string points = string.Join(" ", Enumerable.Range(0, path.Length / 2).Select(i =>
                        FormattableString.Invariant($"{cx + path[2 * i] * unit:0.#},{cy - path[2 * i + 1] * unit:0.#}")));
                    svg.Append(path.Length == 2
                        ? $"<circle cx=\"{points.Split(',')[0]}\" cy=\"{points.Split(',')[1]}\" r=\"2.5\" fill=\"{ink}\"/>\n"
                        : $"<polyline points=\"{points}\" fill=\"none\" stroke=\"{ink}\" stroke-opacity=\".45\" stroke-width=\"1.4\" stroke-linejoin=\"round\" stroke-linecap=\"round\"/>\n");
                }
                var lights = Lights(drawing);
                for (int i = 0; i + 1 < lights.Length; i += 2)
                    svg.Append(FormattableString.Invariant($"<circle cx=\"{cx + lights[i] * unit:0.#}\" cy=\"{cy - lights[i + 1] * unit:0.#}\" r=\"2\" fill=\"#ffffff\"/>\n"));
            }
        }
        svg.Append("</svg>\n");
        return svg.ToString();
    }
}
