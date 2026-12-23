// Constellations from memories (an idea of Ada's): certain combinations of what lives bring home join into a
// constellation of their own. A lost closeness, a letter without an answer and an unexpected reunion become
// "Homecoming". Once it has formed, it stays in the sky of the book for good.
//
// A memory is the strongest experience of a life that has returned to the Mind (what the Afterglow shows of it). Every
// constellation (here: asterism, to tell it from the constellations of the discoveries) asks for its memories in a
// fixed order; a memory that fits the next one takes its place in the sky as a single star, and with the last one the
// stars are joined and the constellation gets its name. Its shape belongs to this sky alone: every star lies where
// the life it came from puts it. Sad memories count like happy ones, nothing is scored, and nothing shows how many
// there could be. The catalogue (asterisms.json) is shared with the web version (js/asterisms.js).
using System.Globalization;
using System.Numerics;
using System.Text.Json;

namespace MindSim;

/// <summary>A memory an asterism asks for: what it is called, whether it was a good or a bad experience, and the symbols it shows.</summary>
sealed record AsterismPart(Txt Title, bool Good, HashSet<string> Motifs)
{
    public bool Fits(string symbol, bool good) => good == Good && Motifs.Contains(symbol);
}

/// <summary>A constellation from memories: its name, its place in the sky and the memories it is made of, in their order.</summary>
sealed record Asterism(string Id, Txt Name, Vector2 At, AsterismPart[] Parts)
{
    /// <summary>
    /// Where the star of a memory lies: around the place of its asterism, turned and moved by the life it came from.
    /// So the same asterism has another shape in every sky.
    /// </summary>
    public Vector2 Place(int part, long seed)
    {
        string key = Id + "#" + part + "#" + seed;
        float angle = (Book.Chance(Id, 1) + (float)part / Parts.Length) * MathF.Tau + (Book.Chance(key, 2) - .5f) * 1.5f;
        float away = .085f + .1f * Book.Chance(key, 3);
        return At + new Vector2(MathF.Cos(angle) * away * 1.15f, MathF.Sin(angle) * away);
    }
}

/// <summary>A memory that has found its place in the sky: of which asterism, as which of its stars, and the life it came from.</summary>
sealed record Remembered(string Asterism, int Part, long Seed, DateTime At, int Cycle, Txt? Who, Txt? Path, Txt? Line);

static class Asterisms
{
    /// <summary>With this chance a memory that fits takes its place: the sky fills over days, not within an evening.</summary>
    public const double Chance = .15;

    public static readonly Asterism[] All = Read();
    public static Asterism? Of(string id) => All.FirstOrDefault(a => a.Id == id);

    static Asterism[] Read()
    {
        using var stream = typeof(Asterisms).Assembly.GetManifestResourceStream("asterisms.json")!;
        using var data = JsonDocument.Parse(stream);
        return data.RootElement.EnumerateObject().Select(a => new Asterism(a.Name, Txt.Pair(a.Value.GetProperty("name").GetString()!),
            new Vector2(a.Value.GetProperty("at")[0].GetSingle(), a.Value.GetProperty("at")[1].GetSingle()),
            a.Value.GetProperty("parts").EnumerateArray().Select(p => new AsterismPart(Txt.Pair(p.GetProperty("title").GetString()!), p.GetProperty("good").GetBoolean(),
                p.GetProperty("motifs").EnumerateArray().Select(m => m.GetString()!).ToHashSet(StringComparer.Ordinal))).ToArray())).ToArray();
    }
}

sealed partial class Book
{
    readonly List<Remembered> remembered = new();

    /// <summary>The memories in the sky, in the order they found their place.</summary>
    public IReadOnlyList<Remembered> Remembered => remembered;
    /// <summary>So many of them you have looked at already.</summary>
    public int RememberedSeen { get; private set; }

    /// <summary>How many of its memories an asterism has.</summary>
    public int Gathered(string asterism) => remembered.Count(r => r.Asterism == asterism);
    public bool Formed(Asterism a) => Gathered(a.Id) >= a.Parts.Length;
    /// <summary>The asterisms that have formed, in the order they did.</summary>
    public IEnumerable<Asterism> FormedAsterisms() =>
        from r in remembered let a = Asterisms.Of(r.Asterism) where a != null && r.Part == a.Parts.Length - 1 && Formed(a) select a;

    /// <summary>A memory takes its place as the next star of this asterism.</summary>
    public Remembered Remember(Asterism a, Reality life, Txt? line, int cycle)
    {
        var r = new Remembered(a.Id, Gathered(a.Id), life.LifeId, DateTime.Now, cycle, life.Name, life.IsThis ? null : life.LifePath, line);
        remembered.Add(r);
        Changes++;
        return r;
    }

    /// <summary>You have looked at the sky of the memories: nothing in it is new to you any more.</summary>
    public void LookAtMemories()
    {
        if (RememberedSeen == remembered.Count) return;
        RememberedSeen = remembered.Count;
        Changes++;
    }

    void WriteAsterisms(Utf8JsonWriter w)
    {
        if (remembered.Count == 0) return;
        w.WriteStartObject("asterisms");
        w.WriteNumber("seen", RememberedSeen);
        w.WriteStartArray("stars");
        foreach (var r in remembered)
        {
            w.WriteStartObject();
            w.WriteString("of", r.Asterism); w.WriteNumber("part", r.Part); w.WriteNumber("seed", r.Seed);
            w.WriteString("at", Stamp(r.At)); w.WriteNumber("cycle", r.Cycle);
            if (r.Who != null) Saved.Text(w, "who", r.Who);
            if (r.Path != null) Saved.Text(w, "path", r.Path);
            if (r.Line != null) Saved.Text(w, "line", r.Line);
            w.WriteEndObject();
        }
        w.WriteEndArray();
        w.WriteEndObject();
    }

    bool ReadAsterisms(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object) return true;
        Txt? Text(JsonElement e, string name) => e.TryGetProperty(name, out var t) && t.ValueKind == JsonValueKind.Array && t.GetArrayLength() >= 2 ? Saved.Text(t) : null;
        // A memory of an asterism this version does not know is kept as it is (and not shown), so nothing gets lost.
        if (value.TryGetProperty("stars", out var stars) && stars.ValueKind == JsonValueKind.Array)
            foreach (var e in stars.EnumerateArray())
                try
                {
                    if (e.GetProperty("of").GetString() is not { Length: > 0 } of || remembered.Count >= 2000) continue;
                    int part = e.GetProperty("part").GetInt32();
                    if (part < 0 || remembered.Any(r => r.Asterism == of && r.Part == part)) continue;
                    remembered.Add(new Remembered(of, part, e.TryGetProperty("seed", out var s) && s.TryGetInt64(out long seed) ? seed : 0, Stamp(e, "at"),
                        e.TryGetProperty("cycle", out var c) && c.TryGetInt32(out int cycle) ? Math.Max(0, cycle) : 0, Text(e, "who"), Text(e, "path"), Text(e, "line")));
                }
                catch { /* this one memory is lost, the others stay */ }
        RememberedSeen = value.TryGetProperty("seen", out var n) && n.TryGetInt32(out int seen) ? Math.Clamp(seen, 0, remembered.Count) : 0;
        return true;
    }

    /// <summary>Part of "--book-test": the constellations from memories.</summary>
    internal static string[] AsterismTest()
    {
        var wrong = new List<string>();
        void Expect(bool ok, string what) { if (!ok) wrong.Add(what); }
        var all = Asterisms.All;
        Expect(all.Length == 16 && all.Select(a => a.Id).Distinct().Count() == all.Length
            && all.All(a => a.Parts.Length >= 3 && a.Name.De.Length > 0 && a.Name.En.Length > 0 && a.Parts.All(p => p.Title.De.Length > 0 && p.Title.En.Length > 0 && p.Motifs.Count > 0 && p.Motifs.All(m => View.SymbolPaths(m) != null))),
            "the catalogue has sixteen asterisms, each of three memories with symbols that exist");
        // No two asterisms overlap, whatever lives their stars come from, and all lie inside the sky.
        bool apart = true, inside = true;
        for (int a = 0; a < all.Length; a++)
            for (int k = 0; k < all[a].Parts.Length; k++)
                foreach (long seed in new long[] { 0, 1, 7, 123, 99999 })
                {
                    var p = all[a].Place(k, seed);
                    inside &= MathF.Abs(p.X) <= 1.68f && p.Y >= -.82f && p.Y <= .8f;
                    for (int b = 0; b < a; b++)
                        for (int j = 0; j < all[b].Parts.Length; j++) apart &= Vector2.Distance(p, all[b].Place(j, seed * 3 + 1)) > .1f;
                    for (int j = 0; j < k; j++) apart &= Vector2.Distance(p, all[a].Place(j, seed + 5)) > .05f;
                }
        Expect(apart && inside, "their stars lie inside the sky and never on each other");

        // A world: memories take their places one by one, in the order their asterism asks for, and asterisms form.
        var mind = new Mind(5); mind.Awaken();
        var book = new Book();
        var scout = new Scout(mind, book);
        var formed = new List<Asterism>();
        scout.Formed = a => formed.Add(a);
        for (int k = 0; k < 40_000_000 && formed.Count < 2; k++) { mind.Compute(.5); mind.Spawn(.5); scout.Look(); }
        Expect(formed.Count == 2 && formed.All(book.Formed) && book.FormedAsterisms().SequenceEqual(formed), $"asterisms form after a while (after {book.Lives} lives: {string.Join(", ", formed.Select(a => a.Name.En))})");
        bool ordered = true, fits = true;
        foreach (var group in book.Remembered.GroupBy(r => r.Asterism))
        {
            var a = Asterisms.Of(group.Key)!;
            ordered &= group.Select(r => r.Part).SequenceEqual(Enumerable.Range(0, group.Count())) && group.Count() <= a.Parts.Length;
            fits &= group.All(r => r.Line != null && View.SymbolName(r.Line) is { } symbol && a.Parts[r.Part].Motifs.Contains(symbol) && r.Who != null);
        }
        Expect(ordered && fits, "every memory is the next one its asterism asked for and shows a symbol of it");
        Expect(book.Has("mem.first") && book.Has("mem.sky"), "and the book has its stars for it");
        Expect(book.RememberedSeen == 0, "what was remembered is new until it is looked at");
        book.LookAtMemories();
        using (var doc = JsonDocument.Parse(book.Bytes()))
        {
            var again = Read(doc.RootElement);
            Expect(again.Remembered.Count == book.Remembered.Count && again.RememberedSeen == book.Remembered.Count && again.Remembered.SequenceEqual(book.Remembered, new SameMemory())
                && again.Bytes().AsSpan().SequenceEqual(book.Bytes()), "the memories are written down and read again");
        }
        return wrong.ToArray();
    }

    sealed class SameMemory : IEqualityComparer<Remembered>
    {
        public bool Equals(Remembered? a, Remembered? b) => a!.Asterism == b!.Asterism && a.Part == b.Part && a.Seed == b.Seed && a.Cycle == b.Cycle && a.Line?.En == b.Line?.En && a.Who?.De == b.Who?.De && a.Path?.En == b.Path?.En;
        public int GetHashCode(Remembered r) => r.Asterism.GetHashCode() ^ r.Part;
    }

    /// <summary>"--book-test asterisms [lives]": after how many lives the asterisms form in a few long worlds.</summary>
    internal static void AsterismProbe(int most)
    {
        var after = Asterisms.All.ToDictionary(a => a.Id, _ => new List<long>());
        var firsts = new List<string>();
        foreach (int seed in new[] { 3, 11, 29, 47, 71, 5 })
        {
            var mind = new Mind(seed); mind.Awaken();
            var book = new Book();
            var scout = new Scout(mind, book);
            long firstStar = -1, first = -1;
            scout.Formed = a => { after[a.Id].Add(book.Lives); if (first < 0) first = book.Lives; };
            for (long k = 0; k < 400_000_000 && book.Lives < most; k++)
            {
                mind.Compute(.5); mind.Spawn(.5); scout.Look();
                if (firstStar < 0 && book.Remembered.Count > 0) firstStar = book.Lives;
            }
            firsts.Add($"world {seed}: first memory after {firstStar} lives, first asterism after {first}, {book.FormedAsterisms().Count()} formed and {book.Remembered.Count} memories after {book.Lives}");
        }
        foreach (string line in firsts) Console.WriteLine(line);
        foreach (var a in Asterisms.All)
            Console.WriteLine($"{a.Id,-11} formed in {after[a.Id].Count}/6 worlds, after lives: {string.Join(' ', after[a.Id].OrderBy(x => x))}");
    }
}

sealed partial class Scout
{
    /// <summary>An asterism has formed (the view lets it be felt, quietly).</summary>
    public Action<Asterism>? Formed;
    /// <summary>A memory has found its place in the sky.</summary>
    public Action<Remembered>? Placed;

    /// <summary>A life has returned to the Mind with its strongest experience: perhaps this memory takes a place in the sky.</summary>
    void AsterismEnded(Reality i, int peak, Txt line)
    {
        if (i.Alien) return;
        var m = i.Moments[peak];
        if (View.SymbolName(m.Text) is not { } symbol) return;
        // Of the asterisms whose next memory this could be, the one that has waited longest takes it. Not every such memory is taken.
        Asterism? takes = null;
        int waited = int.MaxValue;
        foreach (var a in Asterisms.All)
        {
            int have = book.Gathered(a.Id);
            if (have >= a.Parts.Length || !a.Parts[have].Fits(symbol, m.Good)) continue;
            int last = -1;
            for (int k = book.Remembered.Count - 1; k >= 0 && last < 0; k--) if (book.Remembered[k].Asterism == a.Id) last = k;
            if (last < waited) { waited = last; takes = a; }
        }
        if (takes == null || Book.Chance($"{takes.Id}#{i.LifeId}#{m.Time}", 13) >= Asterisms.Chance) return;
        var placed = book.Remember(takes, i, line, m.Time);
        Note("mem.first", i, line, m.Time);
        Placed?.Invoke(placed);
        if (!book.Formed(takes)) return;
        Note("mem.sky", i, line, m.Time);
        Formed?.Invoke(takes);
    }
}
