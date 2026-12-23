// Wishes to the Mind (an idea of Ada's): now and then you give the Mind a wish by choosing a small symbol ("I would
// like to see the sea"). The Mind carries one wish at a time. While it does, good events and life paths that fit the
// wish come a little more often (Stories.Event, LifeCourse.Pick), nothing more: when, where and in which form the
// wish comes true stays open, and it may well come true in quite another reality than yours.
//
// A wish comes true when a life returns to the Mind whose strongest experience was a good one, shows a symbol of the
// wish and happened after the wish was given: the life brings the wish home. It is kept in the book of discoveries
// with the line it came true in. The catalogue of the wishes (wishes.json) is shared with the web version
// (js/wishes.js).
using System.Globalization;
using System.Text.Json;

namespace MindSim;

/// <summary>A wish of the catalogue: its sign, its sentence, the symbols it can come true in, and the life paths that fit it.</summary>
sealed record Wish(string Id, string Icon, Txt Text, HashSet<string> Motifs, HashSet<string> Paths, string[] Without)
{
    /// <summary>Whether a line shows a symbol of this wish (and says none of the words that would turn the wish around).</summary>
    public bool Fits(Txt line) => View.SymbolName(line) is { } symbol && Motifs.Contains(symbol)
        && (Without.Length == 0 || !Without.Any(word => line.En.Contains(word, StringComparison.OrdinalIgnoreCase)));
}

/// <summary>The wish the Mind carries: since when, and how many lives had ended when it was given.</summary>
sealed record Carried(string Id, DateTime At, long Lives);

/// <summary>A wish that came true: when it was given, when and in which life it came true, and the line it came true in.</summary>
sealed record Granted(string Id, DateTime At, DateTime Came, int Lives, int Cycle, Txt? Who, Txt? Path, Txt? Line);

static class Wishes
{
    /// <summary>With this chance a good event that fits the wish comes in place of the one drawn, and a bright life takes a path that fits.</summary>
    public const double Lean = .3, PathLean = .35;
    /// <summary>With this chance a life that could bring the wish home does: when, where and in which form it comes true stays open.</summary>
    public const double Chance = .2;

    public static readonly Wish[] All = Read();
    public static Wish? Of(string id) => All.FirstOrDefault(w => w.Id == id);

    static Wish[] Read()
    {
        using var stream = typeof(Wishes).Assembly.GetManifestResourceStream("wishes.json")!;
        using var data = JsonDocument.Parse(stream);
        HashSet<string> Set(JsonElement e, string name) => e.GetProperty(name).EnumerateArray().Select(x => x.GetString()!).ToHashSet(StringComparer.Ordinal);
        return data.RootElement.EnumerateObject().Select(w => new Wish(w.Name, w.Value.GetProperty("icon").GetString()!, Txt.Pair(w.Value.GetProperty("text").GetString()!),
            Set(w.Value, "motifs"), Set(w.Value, "paths"),
            w.Value.TryGetProperty("without", out var no) ? no.EnumerateArray().Select(x => x.GetString()!).ToArray() : Array.Empty<string>())).ToArray();
    }
}

sealed partial class Book
{
    readonly List<Granted> granted = new();
    const int MostGranted = 300;

    /// <summary>The wish the Mind carries, or null.</summary>
    public Carried? Carried { get; private set; }
    /// <summary>The wishes that came true, the first one first.</summary>
    public IReadOnlyList<Granted> Granted => granted;
    /// <summary>How many lives have ended since the wish was given.</summary>
    public int LivesSinceWish => Carried is { } c ? (int)Math.Clamp(Lives - c.Lives, 0, int.MaxValue) : 0;

    /// <summary>You give the Mind a wish. False while it still carries one.</summary>
    public bool Give(string id)
    {
        if (Carried != null || Wishes.Of(id) == null) return false;
        Carried = new Carried(id, DateTime.Now, Lives);
        Changes++;
        return true;
    }

    /// <summary>You take the wish back: the Mind no longer carries it.</summary>
    public void LetGo()
    {
        if (Carried == null) return;
        Carried = null;
        Changes++;
    }

    /// <summary>The wish has come true in this life.</summary>
    public Granted? Come(Reality life, Txt? line, int cycle)
    {
        if (Carried is not { } c) return null;
        var g = new Granted(c.Id, c.At, DateTime.Now, LivesSinceWish, cycle, life.Name, life.IsThis ? null : life.LifePath, line);
        if (granted.Count >= MostGranted) { granted.RemoveAt(0); if (wishesSeen > 0) wishesSeen--; }
        granted.Add(g);
        Carried = null;
        Changes++;
        return g;
    }

    static string Stamp(DateTime t) => t.ToString("s", CultureInfo.InvariantCulture);
    static DateTime Stamp(JsonElement e, string name) =>
        e.TryGetProperty(name, out var a) && DateTime.TryParse(a.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var at) ? at : DateTime.Now;

    void WriteWishes(Utf8JsonWriter w)
    {
        if (Carried == null && granted.Count == 0) return;
        w.WriteStartObject("wishes");
        if (Carried is { } c)
        {
            w.WriteStartObject("open");
            w.WriteString("id", c.Id); w.WriteString("at", Stamp(c.At)); w.WriteNumber("lives", c.Lives);
            w.WriteEndObject();
        }
        w.WriteStartArray("came");
        foreach (var g in granted)
        {
            w.WriteStartObject();
            w.WriteString("id", g.Id); w.WriteString("at", Stamp(g.At)); w.WriteString("came", Stamp(g.Came));
            w.WriteNumber("lives", g.Lives); w.WriteNumber("cycle", g.Cycle);
            if (g.Who != null) Saved.Text(w, "who", g.Who);
            if (g.Path != null) Saved.Text(w, "path", g.Path);
            if (g.Line != null) Saved.Text(w, "line", g.Line);
            w.WriteEndObject();
        }
        w.WriteEndArray();
        w.WriteEndObject();
    }

    bool ReadWishes(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object) return true;
        Txt? Text(JsonElement e, string name) => e.TryGetProperty(name, out var t) && t.ValueKind == JsonValueKind.Array && t.GetArrayLength() >= 2 ? Saved.Text(t) : null;
        int Number(JsonElement e, string name) => e.TryGetProperty(name, out var n) && n.TryGetInt32(out int v) ? Math.Max(0, v) : 0;
        // A wish of a newer version that this one does not know stays what it is: it is wishNow, shown by its name, and can be let go.
        if (value.TryGetProperty("open", out var open) && open.ValueKind == JsonValueKind.Object && open.TryGetProperty("id", out var id) && id.GetString() is { Length: > 0 } wish)
            Carried = new Carried(wish, Stamp(open, "at"), Math.Clamp(open.TryGetProperty("lives", out var n) && n.TryGetInt64(out long lives) ? lives : 0, 0, Lives));
        if (value.TryGetProperty("came", out var came) && came.ValueKind == JsonValueKind.Array)
            foreach (var e in came.EnumerateArray())
                try
                {
                    if (e.GetProperty("id").GetString() is not { Length: > 0 } which || granted.Count >= MostGranted) continue;
                    granted.Add(new Granted(which, Stamp(e, "at"), Stamp(e, "came"), Number(e, "lives"), Number(e, "cycle"), Text(e, "who"), Text(e, "path"), Text(e, "line")));
                }
                catch { /* this one wish is lost, the others stay */ }
        return true;
    }

    /// <summary>Part of "--book-test": the wishes.</summary>
    internal static string[] WishTest()
    {
        var wrong = new List<string>();
        void Expect(bool ok, string what) { if (!ok) wrong.Add(what); }
        Expect(Wishes.All.Length == 12 && Wishes.All.All(w => View.SymbolPaths(w.Icon) != null && w.Motifs.All(m => View.SymbolPaths(m) != null) && w.Text.De.Length > 0 && w.Text.En.Length > 0)
            && Wishes.All.Select(w => w.Id).Distinct().Count() == 12, "the catalogue has twelve wishes, each with a sign and symbols that exist");
        var bright = LifeCourse.Catalogue(PathKind.Light).Select(c => c.Name.En).ToHashSet();
        Expect(Wishes.All.All(w => w.Paths.All(bright.Contains)), "the life paths the wishes lean to exist");

        // A world with a wish: it comes true after a while, in a life and with a line that fit it, and the next can be given.
        var mind = new Mind(7); mind.Awaken();
        var book = new Book();
        var scout = new Scout(mind, book);
        Granted? came = null;
        scout.Came = g => came = g;
        Expect(book.Give("sea") && !book.Give("home") && book.Carried is { Id: "sea" }, "the Mind carries one wish at a time");
        for (int k = 0; k < 4_000_000 && came == null; k++) { mind.Compute(.5); mind.Spawn(.5); scout.Look(); }
        var sea = Wishes.Of("sea")!;
        Expect(came is { Id: "sea", Line: not null, Who: not null, Lives: >= 1 } && book.Carried == null && book.Granted.Count == 1 && mind.Wish == null,
            $"the wish comes true after a while (after {came?.Lives} lives: {came?.Line?.En})");
        Expect(book.Has("wish.first"), "and the book has its star for it");
        Expect(book.Give("stars") && book.Carried is { Id: "stars" }, "then the next wish can be given");
        scout.Look();
        Expect(mind.Wish?.Id == "stars", "the Mind leans to the wish it carries");
        using (var doc = JsonDocument.Parse(book.Bytes()))
        {
            var again = Read(doc.RootElement);
            Expect(again.Carried is { Id: "stars" } && again.Granted.Count == 1 && again.Granted[0].Line?.En == came?.Line?.En && again.Bytes().AsSpan().SequenceEqual(book.Bytes()), "the wishes are written down and read again");
        }
        book.LetGo();
        scout.Look();
        Expect(book.Carried == null && mind.Wish == null && book.Give("home"), "a wish can be taken back");

        // The lean: with a wish, the events that fit it come clearly more often, and without one nothing changes.
        int Fitting(string? wish, out int lives)
        {
            var m = new Mind(11); m.Awaken();
            if (wish != null) m.Wish = Wishes.Of(wish);
            int fits = 0, ended = 0;
            m.Completed += i => { ended++; fits += i.Moments.Count(e => !i.Alien && e.Good && sea.Fits(e.Text)); };
            for (int k = 0; k < 4_000_000 && ended < 300; k++) { m.Compute(.5); m.Spawn(.5); }
            lives = ended;
            return fits;
        }
        int without = Fitting(null, out _), with = Fitting("sea", out _), again2 = Fitting(null, out _);
        Expect(with > without * 1.5 && without == again2, $"with the wish its events come more often ({with} instead of {without} in 300 lives), without it nothing changes");
        return wrong.ToArray();
    }

    /// <summary>"--book-test wishes [lives]": how long each wish takes to come true in a few worlds (in lives that end meanwhile).</summary>
    internal static void WishProbe(int most)
    {
        foreach (var wish in Wishes.All)
        {
            var took = new List<int>();
            foreach (int seed in new[] { 3, 11, 29, 47, 71, 5, 13, 31 })
            {
                var mind = new Mind(seed); mind.Awaken();
                var book = new Book();
                var scout = new Scout(mind, book);
                // The world runs for a while before the wish is given.
                for (int k = 0; k < 4_000_000 && book.Lives < 20; k++) { mind.Compute(.5); mind.Spawn(.5); scout.Look(); }
                book.Give(wish.Id);
                for (int k = 0; k < 40_000_000 && book.Carried != null && book.LivesSinceWish < most; k++) { mind.Compute(.5); mind.Spawn(.5); scout.Look(); }
                took.Add(book.Carried == null ? book.Granted[^1].Lives : -1);
            }
            var came = took.Where(t => t >= 0).OrderBy(t => t).ToList();
            Console.WriteLine($"{wish.Id,-8} came {came.Count}/{took.Count}  lives: {string.Join(' ', took)}  median {(came.Count > 0 ? came[came.Count / 2] : -1)}");
        }
    }
}

sealed partial class Scout
{
    /// <summary>A wish has come true (the view lets it be felt, quietly).</summary>
    public Action<Granted>? Came;

    Carried? wishNow;
    /// <summary>How many moments every life had lived through when the wish was given: only what comes after can let it come true.</summary>
    readonly Dictionary<Reality, int> before = new(ReferenceEqualityComparer.Instance);

    /// <summary>A life has returned to the Mind with its strongest experience: perhaps it brings the wish home.</summary>
    void WishEnded(Reality i, int peak, Txt? line)
    {
        before.Remove(i, out int since);
        if (book.Carried is not { } c || Wishes.Of(c.Id) is not { } wish || i.Alien || line == null) return;
        var m = i.Moments[peak];
        if (!m.Good || peak < since || !wish.Fits(m.Text)) return;
        // Not every such life is the one.
        if (Wishes.Chance < 1 && Book.Chance($"{c.Id}#{i.LifeId}#{m.Time}", 11) >= Wishes.Chance) return;
        if (book.Come(i, line, m.Time) is not { } came) return;
        i.Tell(new($"bringt dem Geist einen Wunsch nach Hause: „{wish.Text.De}“", $"brings a wish home to the Mind: “{wish.Text.En}”"));
        Note("wish.first", i, line, m.Time);
        if (i.IsThis) Note("wish.own", i, line, m.Time);
        Came?.Invoke(came);
    }

    /// <summary>The Mind leans to the wish of the book it is watched with. A wish that is new counts from now on.</summary>
    void CarryWish()
    {
        if (!ReferenceEquals(wishNow, book.Carried))
        {
            wishNow = book.Carried;
            before.Clear();
            if (wishNow != null) foreach (var i in mind.Active) before[i] = i.Moments.Count;
        }
        var wish = wishNow != null ? Wishes.Of(wishNow.Id) : null;
        if (mind.Wish != wish) mind.Wish = wish;
    }
}
