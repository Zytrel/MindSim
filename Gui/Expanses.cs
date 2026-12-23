// The unknown expanses (an idea of Ada's): the more varied the experiences of the Mind become, the more the infinity
// changes. Far out new nebulae arise, unusual formations of stars, and groups of minds nobody knew of. Some show
// themselves only once certain combinations of experiences have been gathered. So zooming out stays worth a look.
//
// An experience is what a life brings home: the symbol of its strongest experience, whether that was a good or a hard
// one, and the kind of path it went. The book keeps a tally of them. Every expanse of the catalogue (expanses.json,
// shared with the web version, js/expanses.js) says what it takes: so many different experiences, so many different
// hard ones, kinds of lives, or one experience of each of a few sorts. Once all of it has come home, the expanse
// arises and stays for good. Nothing is scored, nothing shows how many there could be, and the hard experiences count
// like the bright ones (one nebula arises from them alone).
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Raylib_cs;

namespace MindSim;

/// <summary>One sort of experience an expanse asks for: any of these symbols, as a good one, a hard one, or either.</summary>
sealed record ExpanseNeed(HashSet<string> Motifs, bool? Good);

/// <summary>Something that can arise far out: a nebula, a formation of stars ("stars") or a group of minds ("minds").</summary>
sealed record Expanse(string Id, int Index, string Kind, string Shape, int Count, Txt Name, Txt Text, Vector3 At, float Size, Color Tint, Color Tint2,
    int Variety, int Shade, int Depth, int Times, string[] Kinds, ExpanseNeed[] Needs);

/// <summary>An expanse that has arisen: when, and the life that brought the last of what it took (if one did).</summary>
sealed record Arisen(string Id, DateTime At, long Lives, int Cycle, Txt? Who, Txt? Path, Txt? Line)
{
    /// <summary>You have watched it arise out there.</summary>
    public bool Seen { get; set; }
}

static class Expanses
{
    /// <summary>So many lives come home between two expanses at least: the infinity changes slowly.</summary>
    public const int Rest = 20;

    public static readonly Expanse[] All = Read();
    public static Expanse? Of(string id) => All.FirstOrDefault(e => e.Id == id);

    /// <summary>The discovery every kind of life leaves in the book (an older book knows the kinds only from these).</summary>
    public static string? StarOf(string kind) => kind switch { "light" => "life.light", "dark" => "life.dark", "turn" => "life.turn", "alien" => "life.alien", "belief" => "life.belief", _ => null };

    static Expanse[] Read()
    {
        using var stream = typeof(Expanses).Assembly.GetManifestResourceStream("expanses.json")!;
        using var data = JsonDocument.Parse(stream);
        static Color Tint(JsonElement e) => new((byte)e[0].GetInt32(), (byte)e[1].GetInt32(), (byte)e[2].GetInt32(), (byte)255);
        static int Number(JsonElement e, string name) => e.TryGetProperty(name, out var n) ? n.GetInt32() : 0;
        var all = new List<Expanse>();
        foreach (var p in data.RootElement.EnumerateObject())
        {
            var e = p.Value;
            var at = e.GetProperty("at");
            float angle = at[0].GetSingle() * MathF.PI / 180, away = at[1].GetSingle();
            var tint = Tint(e.GetProperty("tint"));
            all.Add(new Expanse(p.Name, all.Count, e.GetProperty("kind").GetString()!, e.TryGetProperty("shape", out var shape) ? shape.GetString()! : "", Number(e, "count"),
                Txt.Pair(e.GetProperty("name").GetString()!), Txt.Pair(e.GetProperty("text").GetString()!),
                new Vector3(away * MathF.Cos(angle), at[2].GetSingle(), away * MathF.Sin(angle)), e.GetProperty("size").GetSingle(),
                tint, e.TryGetProperty("tint2", out var second) ? Tint(second) : tint, Number(e, "variety"), Number(e, "shade"), Math.Max(1, Number(e, "depth")), Math.Max(1, Number(e, "times")),
                e.TryGetProperty("kinds", out var kinds) ? kinds.EnumerateArray().Select(k => k.GetString()!).ToArray() : Array.Empty<string>(),
                e.TryGetProperty("needs", out var needs)
                    ? needs.EnumerateArray().Select(n => new ExpanseNeed(n.GetProperty("motifs").EnumerateArray().Select(m => m.GetString()!).ToHashSet(StringComparer.Ordinal),
                        n.TryGetProperty("good", out var good) ? good.GetBoolean() : null)).ToArray()
                    : Array.Empty<ExpanseNeed>()));
        }
        return all.ToArray();
    }
}

sealed partial class Book
{
    readonly SortedDictionary<string, (int Good, int Hard)> tally = new(StringComparer.Ordinal);
    readonly SortedDictionary<string, int> kinds = new(StringComparer.Ordinal);
    readonly List<Arisen> arisen = new();

    /// <summary>The expanses that have arisen, in the order they did.</summary>
    public IReadOnlyList<Arisen> Arisen => arisen;
    public bool HasArisen(string id) => arisen.Any(a => a.Id == id);
    /// <summary>One has arisen that you have not watched yet.</summary>
    public bool ExpanseUnseen => arisen.Any(a => !a.Seen && Expanses.Of(a.Id) != null);

    /// <summary>How often lives have come home with this symbol as their strongest experience: as a good one, as a hard one.</summary>
    public (int Good, int Hard) Brought(string symbol) => tally.TryGetValue(symbol, out var n) ? n : default;

    /// <summary>A life has come home: its strongest experience and the kind of path it went join the tally.</summary>
    public void Experience(string? symbol, bool good, string? kind)
    {
        if (symbol != null) { var n = Brought(symbol); tally[symbol] = good ? (Math.Min(n.Good + 1, 999_999), n.Hard) : (n.Good, Math.Min(n.Hard + 1, 999_999)); }
        if (kind != null) kinds[kind] = Math.Min(kinds.GetValueOrDefault(kind) + 1, 999_999);
        if (symbol != null || kind != null) Changes++;
    }

    /// <summary>
    /// How many different experiences the Mind knows, each from so many lives at least. What the book held before it
    /// kept the tally counts once: every symbol a life once left with is a discovery of its own ("sym.…").
    /// </summary>
    public int Variety(int times = 1) => tally.Count(t => t.Value.Good + t.Value.Hard >= times)
        + (times > 1 ? 0 : found.Count(d => d.Id.StartsWith("sym.", StringComparison.Ordinal) && d.Id != "sym.alien" && !tally.ContainsKey(d.Id[4..])));
    /// <summary>How many different hard experiences it knows.</summary>
    public int Shade(int times = 1) => tally.Count(t => t.Value.Hard >= times);

    bool Knows(ExpanseNeed need, int times) => need.Good switch
    {
        true => need.Motifs.Sum(m => Brought(m).Good) >= times,
        false => need.Motifs.Sum(m => Brought(m).Hard) >= times,
        _ => need.Motifs.Sum(m => Brought(m) is var n && n.Good + n.Hard > 0 ? n.Good + n.Hard : Has("sym." + m) ? 1 : 0) >= times,
    };
    bool Knows(string kind, int times = 1) => Math.Max(kinds.GetValueOrDefault(kind), Expanses.StarOf(kind) is { } star && Has(star) ? 1 : 0) >= times;

    /// <summary>All this expanse takes has come home (every sort of experience as often as it asks for).</summary>
    public bool Met(Expanse e) => Variety(e.Depth) >= e.Variety && Shade(e.Depth) >= e.Shade && e.Kinds.All(k => Knows(k, e.Times)) && e.Needs.All(n => Knows(n, e.Times));

    /// <summary>The next expanse that can arise now, if the infinity has rested long enough since the last one.</summary>
    public Expanse? Due()
    {
        if (arisen.Count > 0 && Lives - arisen[^1].Lives < Expanses.Rest) return null;
        foreach (var e in Expanses.All) if (!HasArisen(e.Id) && Met(e)) return e;
        return null;
    }

    public Arisen Arise(Expanse e, Reality? life, Txt? line, int cycle)
    {
        var a = new Arisen(e.Id, DateTime.Now, Lives, cycle, life?.Name, life == null || life.IsThis ? null : life.LifePath, line);
        arisen.Add(a);
        Changes++;
        return a;
    }

    /// <summary>You have watched this expanse arise.</summary>
    public void Watched(Arisen a)
    {
        if (a.Seen) return;
        a.Seen = true;
        Changes++;
    }

    void WriteExpanses(Utf8JsonWriter w)
    {
        if (tally.Count == 0 && kinds.Count == 0 && arisen.Count == 0) return;
        w.WriteStartObject("expanses");
        w.WriteStartObject("tally");
        foreach (var (symbol, n) in tally) { w.WriteStartArray(symbol); w.WriteNumberValue(n.Good); w.WriteNumberValue(n.Hard); w.WriteEndArray(); }
        w.WriteEndObject();
        w.WriteStartObject("kinds");
        foreach (var (kind, n) in kinds) w.WriteNumber(kind, n);
        w.WriteEndObject();
        w.WriteStartArray("arisen");
        foreach (var a in arisen)
        {
            w.WriteStartObject();
            w.WriteString("id", a.Id); w.WriteString("at", Stamp(a.At)); w.WriteNumber("lives", a.Lives); w.WriteNumber("cycle", a.Cycle);
            if (a.Seen) w.WriteBoolean("seen", true);
            if (a.Who != null) Saved.Text(w, "who", a.Who);
            if (a.Path != null) Saved.Text(w, "path", a.Path);
            if (a.Line != null) Saved.Text(w, "line", a.Line);
            w.WriteEndObject();
        }
        w.WriteEndArray();
        w.WriteEndObject();
    }

    bool ReadExpanses(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object) return true;
        Txt? Text(JsonElement e, string name) => e.TryGetProperty(name, out var t) && t.ValueKind == JsonValueKind.Array && t.GetArrayLength() >= 2 ? Saved.Text(t) : null;
        static int Count(JsonElement n) => n.ValueKind == JsonValueKind.Number && n.TryGetInt32(out int k) ? Math.Clamp(k, 0, 999_999) : 0;
        if (value.TryGetProperty("tally", out var counts) && counts.ValueKind == JsonValueKind.Object)
            foreach (var p in counts.EnumerateObject())
                if (p.Name.Length > 0 && tally.Count < 400 && p.Value.ValueKind == JsonValueKind.Array && p.Value.GetArrayLength() >= 2
                    && (Count(p.Value[0]), Count(p.Value[1])) is var n && n.Item1 + n.Item2 > 0) tally[p.Name] = n;
        if (value.TryGetProperty("kinds", out var paths) && paths.ValueKind == JsonValueKind.Object)
            foreach (var p in paths.EnumerateObject())
                if (p.Name.Length > 0 && kinds.Count < 40 && Count(p.Value) is > 0 and int n) kinds[p.Name] = n;
        // An expanse this version does not know is kept as it is (and not shown), so nothing gets lost.
        if (value.TryGetProperty("arisen", out var list) && list.ValueKind == JsonValueKind.Array)
            foreach (var e in list.EnumerateArray())
                try
                {
                    if (e.GetProperty("id").GetString() is not { Length: > 0 } id || arisen.Count >= 400 || HasArisen(id)) continue;
                    arisen.Add(new Arisen(id, Stamp(e, "at"), e.TryGetProperty("lives", out var l) && l.TryGetInt64(out long lives) ? Math.Max(0, lives) : 0,
                        e.TryGetProperty("cycle", out var c) && c.TryGetInt32(out int cycle) ? Math.Max(0, cycle) : 0, Text(e, "who"), Text(e, "path"), Text(e, "line"))
                    { Seen = e.TryGetProperty("seen", out var s) && s.ValueKind == JsonValueKind.True });
                }
                catch { /* this one is lost, the others stay */ }
        return true;
    }

    /// <summary>Part of "--book-test": the unknown expanses.</summary>
    internal static string[] ExpanseTest()
    {
        var wrong = new List<string>();
        void Expect(bool ok, string what) { if (!ok) wrong.Add(what); }
        var all = Expanses.All;
        Expect(all.Length == 18 && all.Select(e => e.Id).Distinct().Count() == all.Length
            && all.All(e => e.Name.De.Length > 0 && e.Name.En.Length > 0 && e.Text.De.Length > 0 && e.Text.En.Length > 0 && e.Size > 0
                && e.Kind is "nebula" or "stars" or "minds" && (e.Kind == "nebula" || View.ExpanseShapes.Contains(e.Shape)) && (e.Kind != "minds" || e.Count is >= 3 and <= 9)
                && e.Variety + e.Shade + e.Kinds.Length + e.Needs.Length > 0 && e.Depth >= 1 && e.Times >= 1 && e.Kinds.All(k => Expanses.StarOf(k) != null)
                && e.Needs.All(n => n.Motifs.Count > 0 && n.Motifs.All(m => View.SymbolPaths(m) != null))),
            "the catalogue has eighteen expanses: each takes something, with symbols and kinds of lives that exist");
        Expect(all.Count(e => e.Kind == "nebula") == 6 && all.Count(e => e.Kind == "stars") == 6 && all.Count(e => e.Kind == "minds") == 6, "six nebulae, six formations of stars, six groups of minds");
        bool apart = true, far = true;
        for (int a = 0; a < all.Length; a++)
        {
            far &= all[a].At.Length() is > 140 and < 330;
            for (int b = 0; b < a; b++) apart &= Vector3.Distance(all[a].At, all[b].At) > all[a].Size + all[b].Size;
        }
        Expect(apart && far, "they lie far out and never in each other");

        // An empty book knows nothing; one experience of each sort an expanse asks for is enough for it.
        var blank = new Book();
        Expect(all.All(e => !blank.Met(e)) && blank.Due() == null && blank.Variety() == 0, "nothing arises from nothing");
        var wave = Expanses.Of("wave")!;
        for (int k = 0; k < wave.Times; k++) { blank.Experience("boat", true, "light"); blank.Experience(k == 0 ? "fish" : "drop", false, null); blank.Experience("storm", true, null); }
        Expect(!blank.Met(wave), "a storm that was a good experience is not the hard one it asks for");
        for (int k = 1; k < wave.Times; k++) blank.Experience("storm", false, null);
        Expect(!blank.Met(wave), "a combination is not there before its last experience");
        blank.Experience("storm", false, null);
        Expect(blank.Met(wave) && blank.Due() == wave && blank.Variety() == 4 && blank.Shade() == 3 && blank.Variety(wave.Times + 1) == 1 && blank.Brought("storm") == (wave.Times, wave.Times),
            "with the last experience the combination is there");
        blank.Arise(wave, null, null, 0);
        for (int k = 0; k < 30; k++) blank.Experience(View.SymbolNames[k], true, null);
        Expect(blank.Met(Expanses.Of("dawn")!) && blank.Due() == null, "the infinity rests between two expanses");

        // A book from before the tally: its symbols and kinds of lives count.
        using (var doc = JsonDocument.Parse("""{"version":1,"found":[{"id":"sym.moon","at":"2026-12-01T10:00:00"},{"id":"sym.bed","at":"2026-12-01T10:00:00"},{"id":"sym.star","at":"2026-12-01T10:00:00"},{"id":"life.dark","at":"2026-12-01T10:00:00"},{"id":"life.light","at":"2026-12-01T10:00:00"},{"id":"life.turn","at":"2026-12-01T10:00:00"}]}"""))
        {
            var old = Read(doc.RootElement);
            Expect(old.Variety() == 3 && old.Variety(2) == 0 && old.Met(Expanses.Of("wanderers")!) && old.Knows("dark") && !old.Knows("alien") && !old.Met(Expanses.Of("dreamers")!) && old.Arisen.Count == 0, "an older book opens, and what it holds counts");
        }

        // A world: expanses arise one by one, each only once all it takes has come home.
        var mind = new Mind(5); mind.Awaken();
        var book = new Book();
        var scout = new Scout(mind, book);
        var came = new List<(Expanse E, bool Met, long Lives)>();
        scout.Arose = (e, _) => came.Add((e, book.Met(e), book.Lives));
        for (int k = 0; k < 40_000_000 && came.Count < 3; k++) { mind.Compute(.5); mind.Spawn(.5); scout.Look(); }
        Expect(came.Count == 3 && came.All(c => c.Met) && book.Arisen.Select(a => a.Id).SequenceEqual(came.Select(c => c.E.Id)),
            $"expanses arise after a while (after {book.Lives} lives: {string.Join(", ", came.Select(c => c.E.Name.En))})");
        Expect(came.Zip(came.Skip(1), (a, b) => b.Lives - a.Lives >= Expanses.Rest).All(ok => ok), "with a rest between them");
        Expect(book.Has("far.first") && book.ExpanseUnseen, "the book has its star for it, and what arose is new until it is watched");
        book.Watched(book.Arisen[0]);
        using (var doc = JsonDocument.Parse(book.Bytes()))
        {
            var again = Read(doc.RootElement);
            Expect(again.Arisen.Count == book.Arisen.Count && again.Arisen[0].Seen && !again.Arisen[1].Seen && again.Variety() == book.Variety() && again.Shade(3) == book.Shade(3)
                && again.Arisen.Zip(book.Arisen, (a, b) => a.Id == b.Id && a.Lives == b.Lives && a.Cycle == b.Cycle && a.Who?.De == b.Who?.De && a.Line?.En == b.Line?.En).All(ok => ok)
                && again.Bytes().AsSpan().SequenceEqual(book.Bytes()), "tally and expanses are written down and read again");
        }
        return wrong.ToArray();
    }

    /// <summary>"--book-test expanses [lives]": after how many lives the expanses arise in a few long worlds, and how often each symbol comes home.</summary>
    internal static void ExpanseProbe(int most)
    {
        var after = Expanses.All.ToDictionary(e => e.Id, _ => new List<long>());
        var sum = new SortedDictionary<string, (int Good, int Hard)>(StringComparer.Ordinal);
        var paths = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (int seed in new[] { 3, 11, 29, 47, 71, 5 })
        {
            var mind = new Mind(seed); mind.Awaken();
            var book = new Book();
            var scout = new Scout(mind, book);
            scout.Arose = (e, _) => after[e.Id].Add(book.Lives);
            var variety = new List<string>();
            long next = 50;
            for (long k = 0; k < 400_000_000 && book.Lives < most; k++)
            {
                mind.Compute(.5); mind.Spawn(.5); scout.Look();
                if (book.Lives >= next) { variety.Add($"{next}: {book.Variety()}/{book.Shade()}"); next *= 2; }
            }
            Console.WriteLine($"world {seed}: {book.Arisen.Count} arisen after {book.Lives} lives; different experiences/hard ones after lives {string.Join(", ", variety)}");
            foreach (var (symbol, n) in book.tally) { var s = sum.GetValueOrDefault(symbol); sum[symbol] = (s.Good + n.Good, s.Hard + n.Hard); }
            foreach (var (kind, n) in book.kinds) paths[kind] = paths.GetValueOrDefault(kind) + n;
        }
        foreach (var e in Expanses.All)
            Console.WriteLine($"{e.Id,-10} arose in {after[e.Id].Count}/6 worlds, after lives: {string.Join(' ', after[e.Id].OrderBy(x => x))}");
        Console.WriteLine("kinds of lives: " + string.Join("  ", paths.Select(p => $"{p.Key} {p.Value}")));
        Console.WriteLine("symbols (good/hard): " + string.Join("  ", sum.OrderByDescending(s => s.Value.Good + s.Value.Hard).Select(s => $"{s.Key} {s.Value.Good}/{s.Value.Hard}")));
        Console.WriteLine("never: " + string.Join(" ", View.SymbolNames.Where(s => !sum.ContainsKey(s))));
    }
}

sealed partial class Scout
{
    /// <summary>An expanse has arisen far out (the view lets it be noticed, quietly).</summary>
    public Action<Expanse, Arisen>? Arose;

    /// <summary>A life has come home: what it brings joins the tally, and perhaps something arises far out from it.</summary>
    void ExpanseEnded(Reality i, string? symbol, Txt? core)
    {
        bool alien = i.Alien || symbol == "alien";
        var m = i.Moments.Count > 0 ? i.Moments[Math.Clamp(i.Peak, 0, i.Moments.Count - 1)] : null;
        string? kind = i.IsThis ? null : i.Course.Kind switch { PathKind.Light => "light", PathKind.Dark => "dark", PathKind.Turn => "turn", PathKind.Alien => "alien", PathKind.Belief => "belief", _ => null };
        if (alien) symbol = null;
        book.Experience(symbol, m?.Good == true, kind);
        if (book.Due() is not { } e) return;
        // The life is named with it if it brought some of what the expanse took: one of its experiences, or its kind of path.
        bool brought = (symbol != null && m != null && e.Needs.Any(n => n.Motifs.Contains(symbol) && (n.Good == null || n.Good == m.Good)))
            || (kind != null && e.Kinds.Contains(kind)) || (symbol != null && e.Needs.Length == 0 && e.Kinds.Length == 0);
        var arose = book.Arise(e, brought ? i : null, brought && !alien ? core : null, brought && m != null ? m.Time : 0);
        if (brought) i.Tell(new("lässt in der Ferne etwas Neues entstehen", "lets something new arise in the distance"));
        Note("far.first", i, alien ? null : core, m?.Time ?? -1);
        if (e.Kind == "minds") Note("far.minds", i, alien ? null : core, m?.Time ?? -1);
        Arose?.Invoke(e, arose);
    }
}
