// The book of discoveries (an idea of Ada's): the Mind keeps whatever it brought forth for the first time. Every
// discovery becomes a small star in a sky that is almost empty at first, and over time the stars of one kind join
// into constellations. Nothing is scored and nothing has to be completed: the sky only shows what really happened,
// with the line, the reality and the moment it happened in. A sad life leaves its stars like a happy one.
//
// The catalogue of what can be discovered is shared with the web version (web/book.json, js/book.js). The book
// itself is kept on this computer: with the local AI on, each collection has its own, otherwise the app has one.
using System.Globalization;
using System.Numerics;
using System.Text.Json;

namespace MindSim;

/// <summary>One discovery: what, when, and in which reality (its name, life path, cycle and the line that brought it).</summary>
sealed record Discovery(string Id, DateTime At, int Cycle, Txt? Who, Txt? Path, Txt? Line);

sealed partial class Book
{
    /// <summary>A star of the catalogue with its place in the sky (x from −1.6 to 1.6, y from −0.9 to 0.9, y pointing down).</summary>
    public sealed record Star(string Id, Txt Title, Constellation Group, Vector2 Place, float Size)
    {
        /// <summary>A quiet light (see Lights.cs) says what it was once it is found.</summary>
        public Txt? Meaning { get; init; }
    }
    public sealed record Constellation(string Id, Txt Name, Vector2 At, float Radius)
    {
        /// <summary>The quiet lights: rare stars that stand alone, each at a place of its own, joined by no lines.</summary>
        public bool Rare { get; init; }
        public Star[] Stars { get; internal set; } = Array.Empty<Star>();
    }

    public static readonly Constellation[] Sky;
    public static readonly Dictionary<string, Star> Stars = new(StringComparer.Ordinal);

    /// <summary>A number from 0 to 1 that belongs to a name, the same in both versions.</summary>
    public static float Chance(string name, int salt = 0)
    {
        uint h = 2166136261 + (uint)salt * 97;
        foreach (char c in name) h = (h ^ c) * 16777619;
        h ^= h >> 15; h *= 2246822519; h ^= h >> 13;
        return (h & 0xffff) / 65536f;
    }

    static Book()
    {
        using var stream = typeof(Book).Assembly.GetManifestResourceStream("book.json")!;
        using var data = JsonDocument.Parse(stream);
        var sky = new List<Constellation>();
        foreach (var entry in data.RootElement.EnumerateObject())
        {
            var rows = entry.Value.GetProperty("stars");
            int n = rows.GetArrayLength(), k = 0;
            var at = entry.Value.GetProperty("at");
            var group = new Constellation(entry.Name, Txt.Pair(entry.Value.GetProperty("name").GetString()!),
                                          new Vector2(at[0].GetSingle(), at[1].GetSingle()), .065f * MathF.Sqrt(n))
                { Rare = entry.Value.TryGetProperty("rare", out var rare) && rare.ValueKind == JsonValueKind.True };
            var stars = new List<Star>();
            // The stars of a constellation lie on a sunflower spiral, each a little off its place: no two overlap.
            float turn = Chance(entry.Name) * MathF.Tau;
            foreach (var row in rows.EnumerateArray())
            {
                string id = row[0].GetString()!;
                float radius = group.Radius * MathF.Sqrt((k + .5f) / n), angle = turn + k * 2.39996f;
                var off = new Vector2(Chance(id, 1) - .5f, Chance(id, 2) - .5f) * .03f;
                // A star can have a place of its own (third and fourth entry) and say what it was (fifth).
                bool own = row.GetArrayLength() >= 4;
                var star = new Star(id, Txt.Pair(row[1].GetString()!), group,
                                    own ? new Vector2(row[2].GetSingle(), row[3].GetSingle()) : group.At + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius + off, .7f + .6f * Chance(id, 3))
                    { Meaning = row.GetArrayLength() >= 5 ? Txt.Pair(row[4].GetString()!) : null };
                stars.Add(star);
                Stars[id] = star;
                k++;
            }
            group.Stars = stars.ToArray();
            sky.Add(group);
        }
        Sky = sky.ToArray();
    }

    public const int Version = 1;
    readonly List<Discovery> found = new();
    readonly Dictionary<string, Discovery> byId = new(StringComparer.Ordinal);

    /// <summary>The discoveries in the order they were made.</summary>
    public IReadOnlyList<Discovery> Found => found;
    /// <summary>So many of them you have looked at already: the ones after that are new to you.</summary>
    public int Seen { get; private set; }
    public int Unseen => found.Count - Seen;
    /// <summary>Counts up with every change, so whoever keeps the book knows when to write it down.</summary>
    public int Changes { get; private set; }

    // What another version of MindSim wrote into this book and this one does not know: stars of a newer catalogue
    // (each with the number of known discoveries that stood before it) and whole parts beside the discoveries.
    // They are kept as they are and written back at their place, so going back to an older version loses nothing.
    readonly List<(int Before, bool Seen, string Raw)> later = new();
    readonly List<(string Name, string Raw)> beside = new();

    public bool Has(string id) => byId.ContainsKey(id);
    public Discovery? Of(string id) => byId.GetValueOrDefault(id);

    /// <summary>Something happened for the first time. False if the book knows it already (or the catalogue does not).</summary>
    public bool Discover(string id, int cycle = 0, Txt? who = null, Txt? path = null, Txt? line = null)
    {
        if (byId.ContainsKey(id) || !Stars.ContainsKey(id)) return false;
        var d = new Discovery(id, DateTime.Now, cycle, who, path, line);
        found.Add(d); byId[id] = d;
        Changes++;
        return true;
    }

    /// <summary>The discovery of a reality: it is told with the name and the life path of that reality.</summary>
    public bool Discover(string id, Reality life, Txt? line = null, int cycle = -1) =>
        Discover(id, cycle >= 0 ? cycle : life.SubjectiveTime, life.Name, life.IsThis ? null : life.LifePath, line);

    /// <summary>You have opened the book: nothing in it is new to you any more.</summary>
    public void Look()
    {
        if (Seen == found.Count) return;
        Seen = found.Count;
        Changes++;
    }

    /// <summary>For every found star the earlier star of its constellation that lies nearest: the lines of the constellations.</summary>
    public IEnumerable<(Discovery From, Discovery To)> Lines()
    {
        var earlier = new Dictionary<Constellation, List<Discovery>>();
        foreach (var d in found)
        {
            var star = Stars[d.Id];
            if (star.Group.Rare) continue;
            if (!earlier.TryGetValue(star.Group, out var list)) earlier[star.Group] = list = new();
            if (list.Count > 0) yield return (list.MinBy(o => Vector2.DistanceSquared(Stars[o.Id].Place, star.Place))!, d);
            list.Add(d);
        }
    }

    public void Write(Utf8JsonWriter w)
    {
        w.WriteStartObject();
        w.WriteNumber("version", Version);
        w.WriteNumber("seen", Seen + later.Count(l => l.Before < Seen || (l.Before == Seen && l.Seen)));
        w.WriteStartArray("found");
        for (int j = 0; j < found.Count; j++)
        {
            var d = found[j];
            foreach (var l in later) if (l.Before == j) w.WriteRawValue(l.Raw);
            w.WriteStartObject();
            w.WriteString("id", d.Id);
            w.WriteString("at", d.At.ToString("s", CultureInfo.InvariantCulture));
            w.WriteNumber("cycle", d.Cycle);
            if (d.Who != null) Saved.Text(w, "who", d.Who);
            if (d.Path != null) Saved.Text(w, "path", d.Path);
            if (d.Line != null) Saved.Text(w, "line", d.Line);
            w.WriteEndObject();
        }
        foreach (var l in later) if (l.Before >= found.Count) w.WriteRawValue(l.Raw);
        w.WriteEndArray();
        WriteMore(w);
        // The parts beside the discoveries: the ones this version knows, then the others.
        foreach (var (name, raw) in beside) { w.WritePropertyName(name); w.WriteRawValue(raw); }
        w.WriteEndObject();
    }


    public byte[] Bytes()
    {
        using var stream = new MemoryStream();
        using (var w = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true })) Write(w);
        return stream.ToArray();
    }

    /// <summary>The parts of the book beside the discoveries: the trail of the lights (Lights.cs) and the gallery (Gallery.cs).</summary>
    void WriteMore(Utf8JsonWriter w)
    {
        WriteTrail(w);
        WriteGallery(w);
        WriteWishes(w);
        WriteAsterisms(w);
        WriteExpanses(w);
        WriteHeirlooms(w);
        WriteSymphony(w);
        WriteRare(w);
        WriteAbilities(w);
        WriteUniverse(w);
        WriteLooked(w);
        WriteHelp(w);
    }

    /// <summary>Reads such a part. False: this version does not know it, so it is kept as it is.</summary>
    bool ReadMore(string name, JsonElement value) => name switch { "abilities" => ReadAbilities(value), "universe" => ReadUniverse(value), "looked" => ReadLooked(value), "help" => ReadHelp(value), "trail" => ReadTrail(value), "gallery" => ReadGallery(value), "wishes" => ReadWishes(value), "asterisms" => ReadAsterisms(value), "rare" => ReadRare(value), "symphony" => ReadSymphony(value), "expanses" => ReadExpanses(value), "heirlooms" => ReadHeirlooms(value), _ => false };

    /// <summary>
    /// Reads a book. An entry that cannot be read is skipped. Whatever a newer version wrote that this one does not
    /// know (other stars, other parts) is kept as it is and written back: a book always opens, and nothing gets lost.
    /// </summary>
    public static Book Read(JsonElement e)
    {
        var book = new Book();
        if (e.ValueKind != JsonValueKind.Object) return book;
        int seenFull = e.TryGetProperty("seen", out var seen) && seen.TryGetInt32(out int n) ? Math.Max(n, 0) : 0, at0 = -1, seenKnown = 0;
        if (e.TryGetProperty("found", out var list) && list.ValueKind == JsonValueKind.Array)
            foreach (var entry in list.EnumerateArray())
                try
                {
                    at0++;
                    string id = entry.GetProperty("id").GetString() ?? "";
                    if (id.Length == 0 || book.byId.ContainsKey(id)) continue;
                    if (!Stars.ContainsKey(id)) { if (book.later.Count < 2000) book.later.Add((book.found.Count, at0 < seenFull, entry.GetRawText())); continue; }
                    if (at0 < seenFull) seenKnown++;
                    if (!DateTime.TryParse(entry.GetProperty("at").GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var at)) at = DateTime.Now;
                    Txt? Text(string name) => entry.TryGetProperty(name, out var t) && t.ValueKind == JsonValueKind.Array && t.GetArrayLength() >= 2 ? Saved.Text(t) : null;
                    var d = new Discovery(id, at, entry.TryGetProperty("cycle", out var c) && c.TryGetInt32(out int cycle) ? cycle : 0, Text("who"), Text("path"), Text("line"));
                    book.found.Add(d); book.byId[id] = d;
                }
                catch { /* this one entry is lost, the others stay */ }
        book.Seen = Math.Clamp(seenKnown, 0, book.found.Count);
        foreach (var part in e.EnumerateObject())
            if (part.Name is not ("version" or "seen" or "found") && !book.ReadMore(part.Name, part.Value) && book.beside.Count < 64)
                book.beside.Add((part.Name, part.Value.GetRawText()));
        book.SettleLooked();
        book.SettleHelp();
        return book;
    }

    /// <summary>The book kept in a file, or a new one if there is none that can be read.</summary>
    public static Book Open(string file)
    {
        try
        {
            if (!File.Exists(file)) return new Book();
            using var doc = JsonDocument.Parse(File.ReadAllBytes(file));
            return Read(doc.RootElement);
        }
        catch
        {
            // A book that cannot be read is put aside before a new one is written in its place: nothing is thrown away.
            try { File.Copy(file, Path.ChangeExtension(file, ".unreadable.json"), true); } catch { /* then it cannot be helped */ }
            return new Book();
        }
    }

    /// <summary>"--book-test": the book without a window. A Mind lives for a while, a scout fills the book, and it is kept and read again.</summary>
    public static int SelfTest(string[]? args = null)
    {
        if (args != null && args.Contains("probe")) return Scout.ProbeRun(args);
        if (args != null && args.Contains("asterisms")) { AsterismProbe(args.Select(a => int.TryParse(a, out int n) ? n : 0).FirstOrDefault(n => n > 0) is > 0 and int lives ? lives : 3000); return 0; }
        if (args != null && args.Contains("figures")) { View.FigureProbe(); return 0; }
        if (args != null && args.Contains("universe")) { UniverseProbe(args); return 0; }
        if (args != null && args.Contains("abilities")) { AbilityProbe(args.Select(a => int.TryParse(a, out int n) ? n : 0).FirstOrDefault(n => n > 0) is > 0 and int lives ? lives : 1500); return 0; }
        if (args != null && args.Contains("wings")) { WingProbe(args.Select(a => int.TryParse(a, out int n) ? n : 0).FirstOrDefault(n => n > 0) is > 0 and int lives ? lives : 600); return 0; }
        if (args != null && args.Contains("rare")) { RareProbe(args.Select(a => int.TryParse(a, out int n) ? n : 0).FirstOrDefault(n => n > 0) is > 0 and int many ? many : 3000); return 0; }
        if (args != null && args.Contains("symphony")) { SymphonyProbe(args.Select(a => int.TryParse(a, out int n) ? n : 0).FirstOrDefault(n => n > 0) is > 0 and int far ? far : 3000); return 0; }
        if (args != null && args.Contains("heirlooms")) { HeirloomProbe(args.Select(a => int.TryParse(a, out int n) ? n : 0).FirstOrDefault(n => n > 0) is > 0 and int reach ? reach : 3000); return 0; }
        if (args != null && args.Contains("expanses")) { ExpanseProbe(args.Select(a => int.TryParse(a, out int n) ? n : 0).FirstOrDefault(n => n > 0) is > 0 and int span ? span : 3000); return 0; }
        if (args != null && args.Contains("wishes")) { WishProbe(args.Select(a => int.TryParse(a, out int n) ? n : 0).FirstOrDefault(n => n > 0) is > 0 and int most ? most : 600); return 0; }
        int failed = 0;
        void Expect(bool ok, string what) { Console.WriteLine((ok ? "ok    " : "FAILED ") + what); if (!ok) failed++; }

        Expect(Sky.Length == 14 && Stars.Count == 177 && Stars.Count == Sky.Sum(g => g.Stars.Length), $"the catalogue has {Sky.Length} constellations and {Stars.Count} stars, each id once");
        var titles = Stars.Values.SelectMany(s => new[] { s.Title.De, s.Title.En }).Concat(Sky.SelectMany(g => new[] { g.Name.De, g.Name.En })).ToList();
        Expect(titles.All(t => t.Length > 2 && !t.Contains("Selbst") && !t.Contains(" self") && !t.Contains('~')), "every title has both languages, within the word rules");
        float nearest = float.MaxValue;
        var all = Stars.Values.ToArray();
        for (int a = 0; a < all.Length; a++)
            for (int b = a + 1; b < all.Length; b++) nearest = MathF.Min(nearest, Vector2.Distance(all[a].Place, all[b].Place));
        Expect(nearest > .035f && all.All(s => MathF.Abs(s.Place.X) < 1.7f && MathF.Abs(s.Place.Y) < .92f), $"no two stars lie on top of each other, all lie in the sky (nearest pair {nearest:0.000})");
        var symbols = Stars.Keys.Where(id => id.StartsWith("sym.")).Select(id => id[4..]).ToHashSet();
        Expect(symbols.SetEquals(View.Symbols), $"every symbol of the dreams has its star ({symbols.Count})");

        var mind = new Mind(11);
        var book = new Book();
        var scout = new Scout(mind, book);
        mind.Awaken();
        for (int step = 0; step < 60_000 && mind.CompletedCount < 60; step++) { mind.Compute(.5); mind.Spawn(.5); scout.Look(); }
        int symbolStars = book.Found.Count(d => d.Id.StartsWith("sym."));
        Expect(book.Found.Count >= 40 && symbolStars is >= 12 and <= 50, $"after {mind.CompletedCount} lives the book holds {book.Found.Count} discoveries, {symbolStars} of them symbols");
        Expect(book.Found.Where(d => d.Id.StartsWith("sym.")).All(d => d.Line != null && d.Who != null && d.Cycle >= 30), "a symbol becomes a star when a life leaves with it as its strongest experience");
        foreach (string id in new[] { "life.first", "life.own", "life.child", "life.evening", "life.light", "life.dark", "life.feedback", "dream.first", "story.two", "echo.first", "echo.true" })
            Expect(book.Has(id), $"found: {id} ({Stars[id].Title.En})");
        Expect(!book.Found.Any(d => d.Id.StartsWith("ai.") || d.Id is "story.open" or "story.closed" or "trade.first" or "life.belief"), "without the local AI nothing of the local AI is discovered");
        Expect(book.Found.Select(d => d.Id).Distinct().Count() == book.Found.Count, "every discovery is made once");
        var readable = book.Found.Where(d => d.Line != null && !d.Id.StartsWith("sym.") && d.Id != "life.alien").ToList();
        Expect(readable.Count > 8 && readable.All(d => !d.Line!.De.Contains(" (") && !d.Line.En.Contains(" (")), "the lines are told plainly, without what the log adds in brackets");
        Expect(book.Found.Where(d => d.Id.StartsWith("life.") || d.Id.StartsWith("place.")).All(d => d.Who != null), "a discovery of a life names its reality");
        var first = book.Of("life.first")!;
        Expect(first.Path != null && first.Cycle > 30 && first.Line != null, $"the first result: {first.Who!.En} · {first.Path!.En} · cycle {first.Cycle} · \"{first.Line!.En}\"");
        var joined = book.Found.Where(d => !Stars[d.Id].Group.Rare).ToList();
        Expect(book.Lines().Count() == joined.Count - joined.Select(d => Stars[d.Id].Group).Distinct().Count(), "every star but the first of its constellation is joined to an earlier one");
        if (Scout.LightsTest(book, mind, scout) is { Length: > 0 } wrong) { foreach (string w in wrong) Expect(false, w); }
        else Expect(true, "the quiet lights: hidden until found, each says what it was, the trail is kept");
        if (GalleryTest(book) is { Length: > 0 } off) { foreach (string w in off) Expect(false, w); }
        else Expect(true, "the gallery: sheets from the first crooked lines to the symbol as it is, favourites, kept with the book");
        if (WishTest() is { Length: > 0 } unmet) { foreach (string w in unmet) Expect(false, w); }
        if (AsterismTest() is { Length: > 0 } amiss) { foreach (string w in amiss) Expect(false, w); }
        if (ExpanseTest() is { Length: > 0 } astray) { foreach (string w in astray) Expect(false, w); }
        if (HeirloomTest() is { Length: > 0 } lost) { foreach (string w in lost) Expect(false, w); }
        if (SymphonyTest() is { Length: > 0 } silent) { foreach (string w in silent) Expect(false, w); }
        if (RareTest() is { Length: > 0 } common) { foreach (string w in common) Expect(false, w); }
        if (WingTest() is { Length: > 0 } wings) { foreach (string w in wings) Expect(false, w); }
        if (UniverseTest() is { Length: > 0 } unlike) { foreach (string w in unlike) Expect(false, w); }
        else Expect(true, "the personal universe: plain at first, colours from the experiences, stars from the discoveries, light from the life paths");
        if (AbilityTest() is { Length: > 0 } unable) { foreach (string w in unable) Expect(false, w); }
        else Expect(true, "the wishes: one at a time, it leans the chances, comes true after a while, is kept with the book");
        if (NewsTest(book) is { Length: > 0 } stale) { foreach (string w in stale) Expect(false, w); }
        else Expect(true, "the news of the book's parts: a new symbol, a wish come true, kept with the book until looked at");
        if (HelpTest(book) is { Length: > 0 } dumb) { foreach (string w in dumb) Expect(false, w); }
        else Expect(true, "the help explains only what has happened, and an old book counts as having seen it all");
        Expect(book.Unseen == book.Found.Count, "all of it is new until the book is opened");
        book.Look();
        Expect(book.Unseen == 0 && !book.Discover("life.first") && !book.Discover("no.such.star"), "looked at, nothing is new; a known or unknown star is not found again");

        byte[] written = book.Bytes();
        using (var doc = JsonDocument.Parse(written))
            Expect(Read(doc.RootElement).Bytes().AsSpan().SequenceEqual(written), "a book written down and read again is the same");
        using (var doc = JsonDocument.Parse("{\"version\":9,\"later\":{\"x\":1},\"found\":[{\"id\":\"life.first\",\"at\":\"2026-12-22T23:50:00\"},{\"id\":\"gone.star\",\"at\":\"x\"},{\"oops\":1},7],\"seen\":5}"))
        {
            var old = Read(doc.RootElement);
            Expect(old.Found.Count == 1 && old.Seen == 1 && old.Found[0].Who == null && old.Found[0].At.Day == 22, "a book with gaps, unknown stars and things of another version still opens");
        }
        using (var doc = JsonDocument.Parse("[1,2]")) Expect(Read(doc.RootElement).Found.Count == 0, "what is no book at all is an empty book");
        string file = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"mindsim-book-test-{Environment.ProcessId}.json");
        try
        {
            Expect(Open(file).Found.Count == 0, "no file: an empty book");
            File.WriteAllBytes(file, written);
            Expect(Open(file).Found.Count == book.Found.Count, "the file brings the book back");
            File.WriteAllText(file, "{ broken");
            Expect(Open(file).Found.Count == 0, "a broken file: an empty book");
        }
        finally { try { File.Delete(file); } catch { } }

        // A book that a newer version wrote: its stars and parts are unknown here, and they stay in it.
        using (var newer = JsonDocument.Parse("""{"version":7,"seen":3,"found":[{"id":"life.first","at":"2026-12-01T10:00:00","cycle":3},{"id":"star.of.tomorrow","at":"2026-12-02T10:00:00","cycle":4,"more":[1,2]},{"id":"echo.first","at":"2026-12-03T10:00:00","cycle":5},{"id":"another.one","at":"2026-12-04T10:00:00"}],"hopes":{"sea":1},"tomorrow":[1,2,3]}"""))
        {
            var kept = Read(newer.RootElement);
            Expect(kept.Found.Count == 2 && kept.Seen == 2, "a book of a newer version: the known stars are read, and what was looked at stays looked at");
            kept.Discover("life.own", 9);
            using var back = JsonDocument.Parse(kept.Bytes());
            var ids = back.RootElement.GetProperty("found").EnumerateArray().Select(x => x.GetProperty("id").GetString()).ToArray();
            Expect(string.Join(" ", ids) == "life.first star.of.tomorrow echo.first life.own another.one" || string.Join(" ", ids) == "life.first star.of.tomorrow echo.first another.one life.own",
                $"its unknown stars are written back at their place ({string.Join(" ", ids)})");
            Expect(back.RootElement.GetProperty("found")[1].GetProperty("more").GetArrayLength() == 2 && back.RootElement.GetProperty("hopes").GetProperty("sea").GetInt32() == 1
                && back.RootElement.GetProperty("tomorrow").GetArrayLength() == 3 && back.RootElement.GetProperty("seen").GetInt32() == 3, "and so are its unknown parts, untouched");
            var again = Read(back.RootElement);
            Expect(again.Found.Count == 3 && again.Seen == 2 && again.Unseen == 1, "read once more it is the same book");
        }

        foreach (var d in book.Found.Take(400))
            Console.WriteLine($"      {d.Id,-16} {Stars[d.Id].Title.En,-44} {d.Who?.En} · {d.Path?.En} · {d.Cycle} · {d.Line?.En}");
        Console.WriteLine(failed == 0 ? "book: all checks passed" : $"book: {failed} checks FAILED");
        return failed == 0 ? 0 : 1;
    }
}

/// <summary>Watches a Mind and writes into the book what happens there for the first time.</summary>
sealed partial class Scout
{
    /// <summary>The book that is written into: it can be exchanged while the Mind stays the same (see View.KeepBook).</summary>
    public Book Book { get; set; }
    Book book => Book;
    readonly Dictionary<Reality, (int Moments, int Phase, bool Night, bool Freed, int Open, int Closed, Setting Setting)> lived = new(ReferenceEqualityComparer.Instance);

    /// <summary>Called for every new discovery (the view lets it glow).</summary>
    public Action<Discovery>? Made;

    public Scout(Mind mind, Book book)
    {
        this.mind = mind;
        Book = book;
        // What the lives of a world that was kept had lived before is not new.
        foreach (var i in mind.Active) lived[i] = State(i);
        CarryWish();
        // What a life that is not running any more carried is with the Mind again; from now on the Mind asks here.
        book.ComeHome(id => mind.Active.Any(a => a.LifeId == id));
        mind.Gift = PassOn;
        AnswerAbilities();
        mind.Computed += Lived;
        mind.Completed += Ended;
        mind.Aborted += i => { lived.Remove(i); Forget(i); book.ComeHome(i.LifeId); };
        mind.ReportedBack += f =>
        {
            Note("life.feedback", f.Sender);
            // Whoever falls asleep with something on its mind dreams of it: of the strongest it has lived through.
            if (!f.Sender.Alien && f.Sender.Moments.Count > 0)
                Note("dream.first", f.Sender, Witness.Plain(f.Sender.Moments[Math.Clamp(f.Sender.Peak, 0, f.Sender.Moments.Count - 1)].Text));
        };
        mind.Echo += (sender, target, hunch) =>
        {
            this.book.Gather(Ability.Empathy);   // a thought has found its way from one reality to another
            Note("echo.first", target, hunch.Thought);
            if (target.IsThis) Note("echo.you", target, hunch.Thought);
            if (sender.IsThis) Note("echo.yours", target, hunch.Thought);
            LightEcho(sender, target, hunch);
        };
        mind.Traded += (sender, target, _, _) => Note("trade.first", target);
    }

    static (int Moments, int Phase, bool Night, bool Freed, int Open, int Closed, Setting Setting) State(Reality i) => (i.Moments.Count, i.Phase, i.NightMode > 0, i.Freed, i.Open?.Since ?? -1, i.StoriesClosed, i.Setting);

    public void Note(string id, Reality life, Txt? line = null, int cycle = -1)
    {
        if (book.Discover(id, life, line, cycle)) Made?.Invoke(book.Found[^1]);
    }

    /// <summary>Something that does not belong to a reality (the Minds in the distance, what the local AI learns).</summary>
    public void Note(string id, Txt? who = null, Txt? line = null)
    {
        if (book.Discover(id, 0, who, null, line)) Made?.Invoke(book.Found[^1]);
    }

    static readonly string[] Phases = { "", "life.child", "life.youth", "life.adult", "life.evening" };

    /// <summary>A reality has just lived through a cycle: what is new in it since the last look.</summary>
    void Lived(Reality i)
    {
        if (!lived.TryGetValue(i, out var was)) was = (0, 0, false, false, -1, 0, Setting.Settled);
        var now = State(i);
        lived[i] = now;
        var moments = i.Moments;
        for (int k = Math.Min(was.Moments, moments.Count); k < moments.Count; k++)
        {
            var m = moments[k];
            LightMoment(i, k, was.Moments);
            HeirloomLived(i, m);
            if (i.Alien) continue;   // nobody can read what happens there
            var line = Witness.Plain(m.Text);
            WingLived(i, m, line);
            AbilityLived(i, m);
            if (m.Text.Generated) Note("ai.line", i, line, m.Time);
            if (m.Origin is { } origin && origin.LifeId != i.LifeId && m.Wing == null && !m.Handed)
            {
                Note("echo.true", i, line, m.Time);
                if (m.Text.Motif is { Length: > 0 }) Note("echo.shared", i, line, m.Time);
                LightFulfilled(i, m, origin, line);
            }
            if (m.StoryStart < 0 || m.StoryStart >= k) continue;
            // A story has gone on: count its parts back to the very first one.
            int first = m.StoryStart, parts = 2;
            for (; parts < 9 && moments[first].StoryStart is >= 0 and int earlier && earlier < first; parts++) first = earlier;
            Note("story.two", i, line, m.Time);
            if (parts >= 3) Note("story.three", i, line, m.Time);
            if (parts >= 4) Note("story.four", i, line, m.Time);
            if (!moments[first].Good && m.Good) Note("story.mend", i, line, m.Time);
            if (m.Time - moments[first].Time >= 20) Note("story.long", i, line, m.Time);
        }
        if (now.Phase != was.Phase && i.HasPhases && !i.Alien && now.Phase is >= 1 and <= 4) Note(Phases[now.Phase], i, i.Stage);
        if (now.Night && !was.Night) Note("life.night", i);
        if (now.Freed && !was.Freed) Note("life.freed", i);
        if (now.Open >= 0 && now.Open != was.Open && i.Open is { } open) Note("story.open", i, Witness.Plain(open.Line));
        if (now.Closed > was.Closed && moments.Count > 0) Note("story.closed", i, Witness.Plain(moments[^1].Text));
        if (now.Setting != was.Setting)
        {
            string? place = now.Setting switch
            {
                Setting.Street => "place.street", Setting.Prison => "place.prison", Setting.Seclusion => "place.seclusion", Setting.Power => "place.power",
                Setting.Addiction => "place.addiction", Setting.Criminal => "place.criminal", Setting.Belief => "life.belief", _ => null,
            };
            if (place != null) Note(place, i, i.Stage);
        }
    }

    /// <summary>A life has found its result.</summary>
    void Ended(Reality i)
    {
        lived.Remove(i);
        book.ComeHome(i.LifeId);
        Txt? core = i.Moments.Count > 0 ? Witness.Plain(i.Moments[Math.Clamp(i.Peak, 0, i.Moments.Count - 1)].Text) : null;
        Note("life.first", i, core);
        // The symbol of its strongest experience, the one its points of light gather into as it returns to the Mind:
        // every symbol becomes a star the first time a life leaves with it.
        string? symbol = core != null ? View.SymbolOf(i.Alien, i.Moments[Math.Clamp(i.Peak, 0, i.Moments.Count - 1)]) : null;
        if (symbol != null) Note("sym." + symbol, i, core);
        if (symbol != null) book.Draw(symbol, i, core);   // the gallery: the Mind draws the symbol once more
        LightEnded(i, i.Alien ? null : symbol, core);
        if (core != null) WishEnded(i, Math.Clamp(i.Peak, 0, i.Moments.Count - 1), core);
        if (core != null) AsterismEnded(i, Math.Clamp(i.Peak, 0, i.Moments.Count - 1), core);
        ExpanseEnded(i, symbol, core);
        SymphonyEnded(i);
        RareEnded(i);
        AbilityEnded(i, core);
        UniverseEnded(i);
        if (i.IsThis) { Note("life.own", i, core); return; }
        string? kind = i.Course.Kind switch { PathKind.Light => "life.light", PathKind.Dark => "life.dark", PathKind.Turn => "life.turn", PathKind.Alien => "life.alien", _ => null };
        if (kind != null) Note(kind, i, core);
        if (i.SubjectiveTime >= 85) Note("life.long", i, core);
    }
}
