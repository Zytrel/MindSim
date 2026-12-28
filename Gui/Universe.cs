using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;

namespace MindSim;

/// <summary>
/// The personal universe (an idea of Ada's): the whole sky behind the world arises from the history of this Mind.
///   the colours of the nebula   from its experiences: the kinds of experience its lives have come home with more
///                               often than is usual (the tally of the unknown expanses, see Expanses.cs)
///   the constellations          from its discoveries: the stars of its book, joined as they are joined there
///   the distribution of light   from its life paths: every path walked often has a cloud of light at a place of its
///                               own, and the bright, the dark and the turning paths decide how the band lies
/// How far the sky has become the Mind's own grows with the lives that came home: plain in the first hours,
/// unmistakable after weeks. Nothing is counted towards a goal and nothing is shown as a number.
/// This is only what the sky is made of. It is baked into the picture by the shared shader (web/atmosphere.glsl,
/// Atmosphere.cs, UniverseView.cs); the web version computes the same in web/js/universe.js.
/// </summary>
sealed partial record Universe(float Depth, Vector3 TintA, Vector3 TintB, Vector3 TintC, float Tilt, float Width, float Warm,
    Universe.Cloud[] Clouds, Universe.Star[] Stars, (int From, int To)[] Lines)
{
    /// <summary>A cloud of light of a life path: where it lies in the sky (−1…1), how far it reaches, how bright it is.</summary>
    public sealed record Cloud(Txt Path, Vector2 At, float Radius, float Strength, Vector3 Tint)
    {
        /// <summary>Its lives came home markedly bright (otherwise markedly hard).</summary>
        public bool Bright { get; init; }
    }
    /// <summary>A star of a discovery: its place in the picture (0…1 from the upper left), its size and colour.</summary>
    public sealed record Star(Vector2 At, float Size, Vector3 Tint);

    /// <summary>How bright the stars of the discoveries stand in the sky: faint in the first hours, full after a day or two.</summary>
    public float Shine => .3f + .7f * MathF.Min(1, Depth / .45f);

    /// <summary>The two kinds of experience the colours of the nebula come from (constellations of the book); none while it is plain.</summary>
    public Book.Constellation[] Leading { get; init; } = Array.Empty<Book.Constellation>();

    public static readonly Vector3 PlainA = new(.24f, .12f, .43f), PlainB = new(.035f, .38f, .53f), PlainC = new(.21f, .33f, .51f);
    /// <summary>The sky every Mind begins with.</summary>
    public static readonly Universe Plain = new(0, PlainA, PlainB, PlainC, 0, 0, .5f, Array.Empty<Cloud>(), Array.Empty<Star>(), Array.Empty<(int, int)>());

    /// <summary>How far a sky has become the Mind's own, in the four steps the book names (0: still plain).</summary>
    public static int Stage(float depth) => depth < .12f ? 0 : depth < .5f ? 1 : depth < .8f ? 2 : 3;

    // The catalogue (web/universe.json, shared with the web version).
    public static readonly float Grow, Least, Lights, Turns, Calm, CloudLight;
    public static readonly (string Group, float Share)[] Usual;
    public static readonly Vector3 Bright, Hard;
    public static readonly int MostClouds, MostPaths;

    static Universe()
    {
        using var stream = typeof(Universe).Assembly.GetManifestResourceStream("universe.json")!;
        using var doc = JsonDocument.Parse(stream);
        var root = doc.RootElement;
        Grow = root.GetProperty("grow").GetSingle();
        Least = root.GetProperty("least").GetSingle();
        Lights = root.GetProperty("lights").GetSingle();
        Turns = root.GetProperty("turns").GetSingle();
        Calm = root.GetProperty("calm").GetSingle();
        CloudLight = root.GetProperty("cloudLight").GetSingle();
        Usual = root.GetProperty("usual").EnumerateObject().Select(p => (p.Name, p.Value.GetSingle())).ToArray();
        static Vector3 Tint(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle());
        Bright = Tint(root.GetProperty("bright"));
        Hard = Tint(root.GetProperty("hard"));
        MostClouds = root.GetProperty("clouds").GetInt32();
        MostPaths = root.GetProperty("paths").GetInt32();
    }

    /// <summary>HSV (h in degrees, s and v from 0 to 1) as red, green, blue from 0 to 1 (the same as the web's hsv()).</summary>
    public static Vector3 Hsv(float h, float s, float v)
    {
        float F(float n)
        {
            float k = (n + h / 60) % 6;
            return v - v * s * MathF.Max(0, MathF.Min(MathF.Min(k, 4 - k), 1));
        }
        return new(F(5), F(3), F(1));
    }

    /// <summary>The pale colour of a constellation of the book (as BookView.StarTint).</summary>
    public static Vector3 StarTint(Book.Constellation group) =>
        Vector3.Lerp(Hsv(Book.Chance(group.Id, 5) * 360, .42f, 1), new Vector3(235, 235, 245) / 255, .45f);

    /// <summary>The colour a kind of experience gives the nebula: the hue of its constellation, deep and calm.</summary>
    public static Vector3 NebulaTint(string group, float s = .68f, float v = .46f) => Hsv(Book.Chance(group, 5) * 360, s, v);

    /// <summary>
    /// The whole sky as text (JSON): what the bewegte Hintergrund is made from, and what the self-tests of both
    /// versions compare. Every number has four places.
    /// </summary>
    public string Json()
    {
        static string N(float f) => MathF.Round(f, 4).ToString("0.####", CultureInfo.InvariantCulture);
        static string V(Vector3 v) => $"[{N(v.X)},{N(v.Y)},{N(v.Z)}]";
        var s = new StringBuilder();
        s.Append($"{{\"depth\":{N(Depth)},\"tintA\":{V(TintA)},\"tintB\":{V(TintB)},\"tintC\":{V(TintC)},\"tilt\":{N(Tilt)},\"width\":{N(Width)},\"warm\":{N(Warm)},\"shine\":{N(Shine)},\"clouds\":[");
        s.AppendJoin(',', Clouds.Select(c => $"[{N(c.At.X)},{N(c.At.Y)},{N(c.Radius)},{N(c.Strength)},{N(c.Tint.X)},{N(c.Tint.Y)},{N(c.Tint.Z)}]"));
        s.Append("],\"stars\":[");
        s.AppendJoin(',', Stars.Select(c => $"[{N(c.At.X)},{N(c.At.Y)},{N(c.Size)},{N(c.Tint.X)},{N(c.Tint.Y)},{N(c.Tint.Z)}]"));
        s.Append("],\"lines\":[");
        s.AppendJoin(',', Lines.Select(l => $"[{l.From},{l.To}]"));
        s.Append("],\"dots\":[");
        s.AppendJoin(',', Dots.Select(d => $"[{N(d.X)},{N(d.Y)},{N(d.R)},{N(d.Tint.X)},{N(d.Tint.Y)},{N(d.Tint.Z)},{N(d.A)}]"));
        s.Append("],\"threads\":[");
        s.AppendJoin(',', Threads.Select(t => $"[{N(t.X1)},{N(t.Y1)},{N(t.X2)},{N(t.Y2)},{N(t.Tint.X)},{N(t.Tint.Y)},{N(t.Tint.Z)},{N(t.A)}]"));
        return s.Append("]}").ToString();
    }
}

sealed partial class Book
{
    // The life paths the lives have gone: "Deutsch~English" → how often, of which kind the path is, and how many of
    // these lives came home with a good strongest experience. The light of the personal universe comes from the
    // paths whose lives came home markedly bright or markedly hard. Kept in the part "universe" of the book.
    readonly Dictionary<string, (int Times, string Kind, int Good)> walked = new(StringComparer.Ordinal);

    /// <summary>A life has come home from this life path, its strongest experience a good one or a hard one.</summary>
    public void Walk(Txt path, string kind, bool good)
    {
        if (path.De.Length == 0 || path.De.Length + path.En.Length > 200) return;
        string key = path.De + "~" + path.En;
        if (walked.TryGetValue(key, out var w)) walked[key] = (Math.Min(w.Times + 1, 999_999), w.Kind, Math.Min(w.Good + (good ? 1 : 0), 999_999));
        else
        {
            // Only so many paths are kept: a new one takes the place of the one gone least often.
            if (walked.Count >= Universe.MostPaths)
                walked.Remove(walked.OrderBy(p => p.Value.Times).ThenBy(p => p.Key, StringComparer.Ordinal).First().Key);
            walked[key] = (1, kind, good ? 1 : 0);
        }
        TrailChanges++;
    }

    /// <summary>How often lives have gone this life path, and how many of them came home with a good strongest experience.</summary>
    public (int Times, int Good) Walked(Txt path) => walked.TryGetValue(path.De + "~" + path.En, out var w) ? (w.Times, w.Good) : default;

    void WriteUniverse(Utf8JsonWriter w)
    {
        if (walked.Count == 0) return;
        w.WriteStartObject("universe");
        w.WriteStartObject("paths");
        foreach (var p in walked.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            w.WriteStartArray(p.Key);
            w.WriteNumberValue(p.Value.Times);
            w.WriteStringValue(p.Value.Kind);
            w.WriteNumberValue(p.Value.Good);
            w.WriteEndArray();
        }
        w.WriteEndObject();
        w.WriteEndObject();
    }

    bool ReadUniverse(JsonElement e)
    {
        if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty("paths", out var paths) || paths.ValueKind != JsonValueKind.Object) return true;
        foreach (var p in paths.EnumerateObject())
            if (walked.Count < Universe.MostPaths && p.Value.ValueKind == JsonValueKind.Array && p.Value.GetArrayLength() >= 2
                && p.Value[0].TryGetInt32(out int n) && n > 0 && p.Value[1].ValueKind == JsonValueKind.String)
            {
                n = Math.Min(n, 999_999);
                int good = p.Value.GetArrayLength() >= 3 && p.Value[2].TryGetInt32(out int g) ? Math.Clamp(g, 0, n) : 0;
                walked[p.Name] = (n, p.Value[1].GetString()!, good);
            }
        return true;
    }

    /// <summary>The sky of this Mind, as its history has made it so far.</summary>
    public Universe OwnSky()
    {
        float depth = Lives / (Lives + Universe.Grow);

        // The colours of the nebula: of the six kinds of experience, the two this Mind's lives came home with more
        // often than is usual give the nebula their colours, the third its veins.
        var groups = Universe.Usual;
        var counts = new float[groups.Length];
        float good = 0, hard = 0;
        foreach (var (symbol, n) in tally)
        {
            good += n.Good; hard += n.Hard;
            if (!Stars.TryGetValue("sym." + symbol, out var star)) continue;
            int g = Array.FindIndex(groups, u => u.Group == star.Group.Id);
            if (g >= 0) counts[g] += n.Good + n.Hard;
        }
        float all = counts.Sum();
        Vector3 a = Universe.PlainA, b = Universe.PlainB, c = Universe.PlainC;
        var leading = Array.Empty<Constellation>();
        if (all >= Universe.Least)
        {
            float share = groups.Sum(u => u.Share);
            var lean = new float[groups.Length];
            for (int g = 0; g < groups.Length; g++)
            {
                float p = groups[g].Share / share;
                lean[g] = (counts[g] - all * p) / MathF.Sqrt(all * p * (1 - p));
            }
            var order = Enumerable.Range(0, groups.Length).OrderByDescending(g => lean[g]).ThenBy(g => g).ToArray();
            // Two kinds that lie close together share their colours, so nothing leaps when one overtakes the other.
            float blend = .5f * MathF.Exp(-1.5f * (lean[order[0]] - lean[order[1]]));
            Vector3 first = Universe.NebulaTint(groups[order[0]].Group), second = Universe.NebulaTint(groups[order[1]].Group);
            a = Vector3.Lerp(first, second, blend);
            b = Vector3.Lerp(second, first, blend);
            c = Universe.NebulaTint(groups[order[2]].Group, .55f, .55f);
            leading = new[] { order[0], order[1] }.Select(g => Sky.First(k => k.Id == groups[g].Group)).ToArray();
        }

        // The light: bright paths lift the band, dark ones lay it flat, lives that turned make it wide. What counts is
        // how far this Mind leans one way, measured by what chance alone would do (so it settles as the lives grow).
        float light = kinds.GetValueOrDefault("light"), dark = kinds.GetValueOrDefault("dark"), turn = kinds.GetValueOrDefault("turn");
        float lights = Universe.Lights;
        float tilt = light + dark > 0 ? .25f * MathF.Tanh((light - (light + dark) * lights) / MathF.Sqrt((light + dark) * lights * (1 - lights)) / Universe.Calm) : 0;
        float paths = light + dark + turn, turns = Universe.Turns;
        float width = paths > 0 ? -1.1f * MathF.Tanh((turn - paths * turns) / MathF.Sqrt(paths * turns * (1 - turns)) / Universe.Calm) : 0;
        float warm = good + hard > 0 ? .5f + .5f * MathF.Tanh((good - hard) / MathF.Sqrt(good + hard) / Universe.Calm) : .5f;

        // The clouds of light: the life paths whose lives came home markedly bright or markedly hard, measured by the
        // other paths of their kind. A bright path shines warm, a hard one deep blue, and both shine: a sad life is
        // worth as much to the Mind as a happy one. The last cloud is so faint that nothing leaps when another path
        // takes its place.
        var usual = walked.GroupBy(p => p.Value.Kind).ToDictionary(g => g.Key, g => (float)g.Sum(p => p.Value.Good) / g.Sum(p => p.Value.Times));
        var ahead = walked.Select(p =>
            {
                float share = usual[p.Value.Kind], n = p.Value.Times;
                return (Path: p, Lean: (p.Value.Good - n * share) / MathF.Sqrt(MathF.Max(.25f, n * share * (1 - share))));
            })
            .OrderByDescending(p => MathF.Abs(p.Lean)).ThenBy(p => p.Path.Key, StringComparer.Ordinal).Take(Universe.MostClouds + 1).ToArray();
        float least = ahead.Length > Universe.MostClouds ? MathF.Abs(ahead[^1].Lean) : 0;
        var clouds = ahead.Take(Universe.MostClouds).Where(a => MathF.Abs(a.Lean) > least).Select(a =>
        {
            var p = a.Path;
            float part = (MathF.Abs(a.Lean) - least) / (MathF.Abs(ahead[0].Lean) - least);
            var tint = Vector3.Lerp(a.Lean >= 0 ? Universe.Bright : Universe.Hard, Universe.Hsv(Chance(p.Key, 14) * 360, .5f, 1), .25f);
            return new Universe.Cloud(Txt.Pair(p.Key), new(-.88f + 1.76f * Chance(p.Key, 11), -.8f + 1.6f * Chance(p.Key, 12)),
                .2f + .22f * Chance(p.Key, 13), depth * Universe.CloudLight * part, tint) { Bright = a.Lean >= 0 };
        }).ToArray();

        // The constellations: the stars of the book where they stand there, joined as they are joined there.
        var index = new Dictionary<Discovery, int>(ReferenceEqualityComparer.Instance);
        var stars = new List<Universe.Star>();
        foreach (var d in found)
        {
            if (!Stars.TryGetValue(d.Id, out var star)) continue;
            index[d] = stars.Count;
            stars.Add(new(new(.5f + star.Place.X / 3.9f, .5f + star.Place.Y / 2.2f), star.Size, Universe.StarTint(star.Group)));
        }
        var lines = Lines().Where(l => index.ContainsKey(l.From) && index.ContainsKey(l.To)).Select(l => (index[l.From], index[l.To])).ToArray();

        return SkyDetails(new Universe(depth, a, b, c, tilt, width, warm, clouds, stars.ToArray(), lines) { Leading = leading });
    }
}

sealed partial class Scout
{
    /// <summary>A life has come home: the path it went joins the light of the personal universe.</summary>
    void UniverseEnded(Reality i)
    {
        if (i.IsThis) return;
        string? kind = i.Course.Kind switch { PathKind.Light => "light", PathKind.Dark => "dark", PathKind.Turn => "turn", PathKind.Alien => "alien", PathKind.Belief => "belief", _ => null };
        if (kind != null) book.Walk(i.LifePath, kind, i.Moments.Count > 0 && i.Moments[Math.Clamp(i.Peak, 0, i.Moments.Count - 1)].Good);
    }
}

sealed partial class Book
{
    /// <summary>
    /// For "--book-test universe [lives] [file]": lets three Minds live so many lives and says what their skies are
    /// made of (the shares of the kinds of experience are what web/universe.json calls usual). With a file the book
    /// of the first Mind is written there. With "json" and a book file, only the sky of that book is printed.
    /// </summary>
    internal static void UniverseProbe(string[] args)
    {
        if (args.Contains("json") && args.FirstOrDefault(File.Exists) is { } given) { Console.WriteLine(Open(given).OwnSky().Json()); return; }
        int most = args.Select(a => int.TryParse(a, out int n) ? n : 0).FirstOrDefault(n => n > 0) is > 0 and int lives ? lives : 1500;
        string? file = args.FirstOrDefault(a => a.EndsWith(".json", StringComparison.Ordinal));
        foreach (int seed in new[] { 41, 42, 43 })
        {
            var mind = new Mind(seed); mind.Awaken();
            var book = new Book();
            var scout = new Scout(mind, book);
            for (long k = 0; k < 400_000_000 && mind.CompletedCount < most; k++) { mind.Compute(.5); mind.Spawn(.5); scout.Look(); }
            var u = book.OwnSky();
            if (file != null) File.WriteAllBytes(seed == 41 ? file : file[..^5] + $"-{seed}.json", book.Bytes());
            var counts = Universe.Usual.Select(g => book.tally.Where(t => Stars.TryGetValue("sym." + t.Key, out var s) && s.Group.Id == g.Group).Sum(t => t.Value.Good + t.Value.Hard)).ToArray();
            float all = Math.Max(1, counts.Sum());
            Console.WriteLine($"seed {seed}, {book.Lives} lives: depth {u.Depth:0.00}, warm {u.Warm:0.00}, tilt {u.Tilt:0.00}, width {u.Width:0.00}, colours from {string.Join(" + ", u.Leading.Select(g => g.Id))}");
            Console.WriteLine("  shares: " + string.Join(", ", Universe.Usual.Select((g, k) => $"{g.Group} {counts[k] / all:0.000}")));
            Console.WriteLine("  kinds: " + string.Join(", ", book.kinds.OrderBy(k => k.Key).Select(k => $"{k.Key} {k.Value}")) + $"; {book.walked.Count} paths; turns {book.kinds.GetValueOrDefault("turn") / (float)Math.Max(1, book.kinds.GetValueOrDefault("turn") + book.kinds.GetValueOrDefault("light") + book.kinds.GetValueOrDefault("dark")):0.000}");
            Console.WriteLine("  clouds: " + string.Join("; ", u.Clouds.Select(c => $"{c.Path.En} {book.Walked(c.Path).Good}/{book.Walked(c.Path).Times} {(c.Bright ? "bright" : "hard")} ({c.Strength:0.00})")));
            Console.WriteLine($"  {u.Stars.Length} stars, {u.Lines.Length} lines");
        }
    }
}

sealed partial class Book
{
    /// <summary>What is wrong with the personal universe (nothing, if all is well). Part of the self-test of the book.</summary>
    internal static string[] UniverseTest()
    {
        var wrong = new List<string>();
        void Expect(bool ok, string what) { if (!ok) wrong.Add("universe: " + what); }
        static Book Again(Book b) { using var doc = JsonDocument.Parse(b.Bytes()); return Read(doc.RootElement); }

        // An empty book has the sky every Mind begins with.
        var plain = new Book().OwnSky();
        Expect(plain.Json() == "{\"depth\":0,\"tintA\":[0.24,0.12,0.43],\"tintB\":[0.035,0.38,0.53],\"tintC\":[0.21,0.33,0.51],\"tilt\":0,\"width\":0,\"warm\":0.5,\"shine\":0.3,\"clouds\":[],\"stars\":[],\"lines\":[],\"dots\":[],\"threads\":[]}"
            && plain.Json() == Universe.Plain.Json(), "an empty book has the plain sky: " + plain.Json());

        // A book from before this part (discoveries only) keeps its plain colours and shows its discoveries as stars.
        var old = new Book();
        foreach (string id in new[] { "life.first", "life.light", "life.dark" }.Concat(Sky.First(g => g.Id == "home").Stars.Take(2).Select(s => s.Id))) old.Discover(id);
        var early = Again(old).OwnSky();
        Expect(early.Depth == 0 && early.TintA == Universe.PlainA && early.Clouds.Length == 0, "a book with discoveries only has the colours of the beginning");
        Expect(early.Stars.Length == 5 && early.Lines.Length == old.Lines().Count() && early.Lines.Length >= 2, $"its discoveries stand in the sky as stars, joined as in the book ({early.Stars.Length} stars, {early.Lines.Length} lines)");
        Expect(early.Stars.All(s => s.At.X is > 0.02f and < .98f && s.At.Y is > 0.02f and < .98f), "every star of a discovery lies inside the picture");
        Expect(Stars.Values.All(s => MathF.Abs(s.Place.X / 3.9f) < .48f && MathF.Abs(s.Place.Y / 2.2f) < .48f), "every star of the catalogue would lie inside the picture");

        // The sky becomes the Mind's own with the lives that come home, never all at once and never finished.
        var book = new Book();
        float before = 0;
        bool grows = true;
        for (int k = 1; k <= 20000; k++)
        {
            book.Leave(null);
            if (k is 100 or 300 or 2000 or 20000) { float d = book.OwnSky().Depth; grows &= d > before && d < 1; before = d; }
            if (k == 100) Expect(book.OwnSky() is { Depth: < .12f, Shine: < .5f }, "in the first hour the sky is still plain");
        }
        Expect(grows && before > .8f, $"the sky becomes its own with the lives that come home ({before:0.00} after 20000)");

        // The colours of the nebula: from the kinds of experience that came home more often than is usual.
        string home = Sky.First(g => g.Id == "home").Stars.First(s => s.Id.StartsWith("sym.", StringComparison.Ordinal)).Id[4..];
        string journey = Sky.First(g => g.Id == "journeys").Stars.First(s => s.Id.StartsWith("sym.", StringComparison.Ordinal)).Id[4..];
        for (int k = 0; k < 10; k++) book.Experience(home, true, "light");
        Expect(book.OwnSky().Leading.Length == 0 && book.OwnSky().TintA == Universe.PlainA, "a handful of experiences does not colour the nebula yet");
        for (int k = 0; k < 300; k++) { book.Experience(home, k % 3 > 0, "light"); if (k % 2 == 0) book.Experience(journey, false, "dark"); }
        var coloured = book.OwnSky();
        Expect(coloured.Leading.Select(g => g.Id).SequenceEqual(new[] { "home", "journeys" }), "the nebula takes its colours from the experiences that came home most: " + string.Join(", ", coloured.Leading.Select(g => g.Id)));
        Expect(coloured.TintA != Universe.PlainA && coloured.TintB != Universe.PlainB && coloured.TintA != coloured.TintB, "these colours are its own");
        Expect(coloured.Tilt > 0 && coloured.Warm is > 0 and < 1, $"bright paths lift the band ({coloured.Tilt:0.00})");

        // The light: the paths whose lives came home markedly bright or markedly hard have their clouds.
        Txt doctor = new("Ärztin", "Doctor"), thief = new("Dieb", "Thief");
        for (int k = 0; k < 40; k++)
        {
            book.Walk(doctor, "light", true);
            book.Walk(thief, "light", false);
            for (int p = 0; p < 12; p++) book.Walk(new($"Weg {p}", $"Path {p}"), "light", (k + p) % 2 == 0);
        }
        var lit = book.OwnSky();
        Expect(lit.Clouds.Length is >= 2 and <= 8 && lit.Clouds.Take(2).Select(c => c.Path.En).Order().SequenceEqual(new[] { "Doctor", "Thief" }),
            "the paths that came home markedly bright or hard shine strongest: " + string.Join(", ", lit.Clouds.Select(c => c.Path.En)));
        Expect(lit.Clouds.First(c => c.Path.En == "Doctor").Bright && !lit.Clouds.First(c => c.Path.En == "Thief").Bright
            && lit.Clouds.First(c => c.Path.En == "Doctor").Tint.X > lit.Clouds.First(c => c.Path.En == "Thief").Tint.X, "a bright path shines warm, a hard one blue, and both shine");
        Expect(lit.Clouds.All(c => c.Strength > 0 && c.Strength <= Universe.CloudLight && MathF.Abs(c.At.X) < .9f && MathF.Abs(c.At.Y) < .9f), "every cloud lies in the sky and none is glaring");
        Expect(book.Walked(doctor) == (40, 40) && book.Walked(thief) == (40, 0), "the book knows how often a path was gone and how it came home");
        for (int p = 0; p < 200; p++) book.Walk(new($"Pfad {p}", $"Trail {p}"), "dark", false);
        Expect(book.walked.Count == Universe.MostPaths && book.Walked(doctor).Times == 40, "only so many paths are kept, and those gone often stay");

        // Written down and read again it is the same sky.
        var again = Again(book);
        Expect(again.OwnSky().Json() == book.OwnSky().Json(), "the sky is the same after the book was written down and read again");
        return wrong.ToArray();
    }
}
