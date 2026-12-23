// The most precious gift (an idea of Ada's): now and then you choose a memory the Mind is to pass on to a future
// life. Many lives later a child hums exactly that melody, draws the same picture or tells that story, without knowing
// where it has it from. When that life has come home, the memory wanders on to a child of a later generation.
//
// The memory is chosen in the Afterglow: a moment of a life that has returned. The book keeps it with its journey
// (the part "heirlooms"): the life it came from and every life that carried it since. In the Afterglow the stars of
// a journey are joined by golden arcs that can be followed like the quantum echoes. One memory at a time is on its
// first way; nothing is scored. Shared with the web version (js/heirlooms.js).
using System.Globalization;
using System.Text.Json;

namespace MindSim;

/// <summary>One station of a journey: the life, the cycle of the moment, and the moment's line as that life lived it.</summary>
sealed record HeirloomStep(int LifeId, int Cycle, DateTime At, long Lives, Txt? Who, Txt? Path, Txt Line);

/// <summary>A memory that was given to the Mind to pass on, and the way it has gone since. The first step is the memory itself.</summary>
sealed class Heirloom
{
    public string? Symbol;
    public bool Good;
    public readonly List<HeirloomStep> Journey = new();
    /// <summary>The life that carries it right now (0: it is with the Mind and waits for a child).</summary>
    public int Held;
    public HeirloomStep Source => Journey[0];
    /// <summary>It has not reached a first child yet.</summary>
    public bool Waiting => Journey.Count == 1;
}

static class Heirlooms
{
    /// <summary>So many lives come home at least before a memory is passed on (again): "many lives later".</summary>
    public const int Rest = 60;
    /// <summary>With this chance a good moment of a childhood becomes the memory (once the rest is over).</summary>
    public const double Chance = .0025;
    /// <summary>So many memories wander on at the same time; older ones have come to rest.</summary>
    public const int Wandering = 6;
    public const int MostSteps = 200, Most = 60;

    static readonly HashSet<string> Sounds = new(StringComparer.Ordinal) { "melody", "guitar", "voice", "wave", "phone" };

    /// <summary>What the child does with it: hum it, draw it, or tell it, depending on what the memory shows.</summary>
    public static Txt Line(Heirloom h)
    {
        var line = h.Source.Line;
        var text = h.Symbol != null && Sounds.Contains(h.Symbol)
            ? new Txt($"Summt eine Melodie, die es nie gehört hat: ‚{line.De}‘", $"Hums a melody it has never heard: ‘{line.En}’")
            : h.Symbol != null
                ? new Txt($"Zeichnet ein Bild, das es nie gesehen hat: ‚{line.De}‘", $"Draws a picture it has never seen: ‘{line.En}’")
                : new Txt($"Erzählt eine Geschichte, die es nie erlebt hat: ‚{line.De}‘", $"Tells a story it never lived: ‘{line.En}’");
        // It shows the very picture of the memory it comes from.
        return h.Symbol != null ? text with { Motif = h.Symbol } : text;
    }
}

sealed partial class Book
{
    readonly List<Heirloom> heirlooms = new();

    /// <summary>The memories that were given to the Mind, oldest first.</summary>
    public IReadOnlyList<Heirloom> Heirlooms => heirlooms;
    /// <summary>The memory that is on its first way, or null: only then another one can be given.</summary>
    public Heirloom? HeirloomWaiting => heirlooms.Count > 0 && heirlooms[^1].Waiting ? heirlooms[^1] : null;
    /// <summary>A memory has been passed on since you last looked at the Afterglow.</summary>
    public bool HeirloomNews { get; private set; }

    /// <summary>True if this moment of the life a step names is that step (the first one may still carry what the log added to it).</summary>
    public static bool IsStation(HeirloomStep s, int k, Moment m) => s.Cycle == m.Time && (s.Line.En == m.Text.En || (k == 0 && s.Line.En == Witness.Plain(m.Text).En));

    /// <summary>The memory this moment is a station of, and which station.</summary>
    public (Heirloom Of, int Step)? HeirloomAt(int lifeId, Moment m)
    {
        foreach (var h in heirlooms)
            for (int k = 0; k < h.Journey.Count; k++)
                if (h.Journey[k].LifeId == lifeId && IsStation(h.Journey[k], k, m)) return (h, k);
        return null;
    }

    /// <summary>A moment of a life that has returned is given to the Mind to pass on. Null: not now (one is still on its first way) or not this one.</summary>
    public Heirloom? Entrust(MemoryStar life, int moment)
    {
        if (HeirloomWaiting != null || life.Alien || moment < 0 || moment >= life.Events.Count || heirlooms.Count >= MindSim.Heirlooms.Most) return null;
        var m = life.Events[moment];
        if (HeirloomAt(life.LifeId, m) != null) return null;
        var h = new Heirloom { Symbol = View.SymbolName(m.Text), Good = m.Good };
        // Only the memory itself is passed on, not what the log added to it (the premonition it fulfilled).
        var plain = Witness.Plain(m.Text);
        h.Journey.Add(new(life.LifeId, m.Time, DateTime.Now, Lives, life.Life.Reality, life.IsThis ? null : life.Life.LifePath, new Txt(plain.De, plain.En) { Motif = h.Symbol }));
        heirlooms.Add(h);
        Changes++;
        return h;
    }

    /// <summary>The memory on its first way is taken back, as if it had never been given.</summary>
    public bool TakeBack()
    {
        if (HeirloomWaiting is not { } h) return false;
        heirlooms.Remove(h);
        Changes++;
        return true;
    }

    /// <summary>
    /// A child lives through a good moment: perhaps it is the moment a memory comes up in it. Then this is the
    /// line of that moment, and the child is the next station of the journey.
    /// </summary>
    public (Heirloom Of, Txt Line)? PassOn(Reality child)
    {
        if (heirlooms.Count == 0 || heirlooms.Any(h => h.Held == child.LifeId)) return null;
        for (int k = heirlooms.Count - 1; k >= 0 && k >= heirlooms.Count - MindSim.Heirlooms.Wandering; k--)
        {
            var h = heirlooms[k];
            if (h.Held != 0 || Lives - h.Journey[^1].Lives < MindSim.Heirlooms.Rest || h.Journey.Count >= MindSim.Heirlooms.MostSteps) continue;
            if (Chance($"{k}#{child.LifeId}#{child.SubjectiveTime}#{child.Moments.Count}", 17) >= MindSim.Heirlooms.Chance) continue;
            var line = MindSim.Heirlooms.Line(h);
            h.Journey.Add(new(child.LifeId, child.SubjectiveTime, DateTime.Now, Lives, child.Name, child.LifePath, line));
            h.Held = child.LifeId;
            HeirloomNews = true;
            Changes++;
            return (h, line);
        }
        return null;
    }

    /// <summary>A life has ended: what it carried is with the Mind again.</summary>
    public void ComeHome(int lifeId)
    {
        foreach (var h in heirlooms) if (h.Held == lifeId) { h.Held = 0; Changes++; }
    }

    /// <summary>None of these lives is running (a new world, or one that was kept without them): what they carried is with the Mind.</summary>
    public void ComeHome(Func<int, bool> running)
    {
        foreach (var h in heirlooms) if (h.Held != 0 && !running(h.Held)) { h.Held = 0; Changes++; }
    }

    /// <summary>You have looked at the Afterglow: what was passed on is not new to you any more.</summary>
    public void LookAtHeirlooms()
    {
        if (!HeirloomNews) return;
        HeirloomNews = false;
        Changes++;
    }

    void WriteHeirlooms(Utf8JsonWriter w)
    {
        if (heirlooms.Count == 0) return;
        w.WriteStartObject("heirlooms");
        if (HeirloomNews) w.WriteBoolean("news", true);
        w.WriteStartArray("all");
        foreach (var h in heirlooms)
        {
            w.WriteStartObject();
            if (h.Symbol != null) w.WriteString("symbol", h.Symbol);
            w.WriteBoolean("good", h.Good);
            if (h.Held != 0) w.WriteNumber("held", h.Held);
            w.WriteStartArray("steps");
            foreach (var s in h.Journey)
            {
                w.WriteStartObject();
                w.WriteNumber("life", s.LifeId); w.WriteNumber("cycle", s.Cycle); w.WriteString("at", Stamp(s.At)); w.WriteNumber("lives", s.Lives);
                if (s.Who != null) Saved.Text(w, "who", s.Who);
                if (s.Path != null) Saved.Text(w, "path", s.Path);
                Saved.Text(w, "line", s.Line);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        w.WriteEndArray();
        w.WriteEndObject();
    }

    bool ReadHeirlooms(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object || !value.TryGetProperty("all", out var all) || all.ValueKind != JsonValueKind.Array) return true;
        HeirloomNews = value.TryGetProperty("news", out var news) && news.ValueKind == JsonValueKind.True;
        Txt? Text(JsonElement e, string name) => e.TryGetProperty(name, out var t) && t.ValueKind == JsonValueKind.Array && t.GetArrayLength() >= 2 ? Saved.Text(t) : null;
        foreach (var e in all.EnumerateArray())
            try
            {
                if (heirlooms.Count >= MindSim.Heirlooms.Most) break;
                var h = new Heirloom
                {
                    Symbol = e.TryGetProperty("symbol", out var symbol) && symbol.ValueKind == JsonValueKind.String ? symbol.GetString() : null,
                    Good = e.TryGetProperty("good", out var good) && good.ValueKind == JsonValueKind.True,
                    Held = e.TryGetProperty("held", out var held) && held.TryGetInt32(out int life) ? Math.Max(0, life) : 0,
                };
                foreach (var s in e.GetProperty("steps").EnumerateArray())
                    if (h.Journey.Count < MindSim.Heirlooms.MostSteps && Text(s, "line") is { } line)
                        h.Journey.Add(new(s.GetProperty("life").GetInt32(), s.GetProperty("cycle").GetInt32(), Stamp(s, "at"),
                            s.TryGetProperty("lives", out var l) && l.TryGetInt64(out long lives) ? Math.Max(0, lives) : 0, Text(s, "who"), Text(s, "path"), line));
                if (h.Journey.Count > 0) heirlooms.Add(h);
            }
            catch { /* this one memory is lost, the others stay */ }
        return true;
    }

    /// <summary>Part of "--book-test": the memories that are passed on.</summary>
    internal static string[] HeirloomTest()
    {
        var wrong = new List<string>();
        void Expect(bool ok, string what) { if (!ok) wrong.Add(what); }
        var mind = new Mind(5); mind.Awaken();
        var book = new Book();
        var scout = new Scout(mind, book);
        for (int k = 0; k < 40_000_000 && mind.Archive.Count(a => !a.Alien) < 3; k++) { mind.Compute(.5); mind.Spawn(.5); scout.Look(); }
        var from = mind.Archive.First(a => !a.Alien);
        var given = book.Entrust(from, from.Peak);
        Expect(given != null && book.HeirloomWaiting == given && given.Journey.Count == 1 && given.Source.LifeId == from.LifeId && given.Source.Line.En == Witness.Plain(from.Events[from.Peak].Text).En && book.HeirloomAt(from.LifeId, from.Events[from.Peak]) is { Step: 0 },
            "a moment of a life that has returned can be given to the Mind");
        Expect(book.Entrust(mind.Archive.Last(a => !a.Alien), 0) == null, "only one memory at a time is on its first way");
        Expect(book.TakeBack() && book.Heirlooms.Count == 0 && scout.Entrust(from, from.Peak) is { } again && (given = again) != null, "it can be taken back and given again");
        Expect(mind.Archive.FirstOrDefault(a => a.Alien) is not { } alien || book.Entrust(alien, 0) == null, "what nobody can read cannot be given");

        // Many lives later a child has it, and when that life has come home, a later one.
        var passed = new List<(HeirloomStep Step, long Lives, int Phase, bool Alien, string Text, string? Symbol)>();
        long gave = book.Lives;
        scout.Passed = (h, child, m) =>
        {
            passed.Add((h.Journey[^1], book.Lives, child.Phase, child.Alien, m.Text.En, View.SymbolName(m.Text)));
        };
        for (int k = 0; k < 80_000_000 && passed.Count < 3; k++) { mind.Compute(.5); mind.Spawn(.5); scout.Look(); }
        Expect(passed.Count == 3 && given!.Journey.Count >= 4, $"the memory is passed on from life to life (after {book.Lives - gave} lives: {given!.Journey.Count - 1} times)");
        Expect(passed.All(p => p.Phase == 1 && !p.Alien && p.Text == p.Step.Line.En && p.Text.Contains(given.Source.Line.En) && p.Symbol == given.Symbol), "to a child, who hums, draws or tells it, with the picture of the memory");
        Expect(passed.Count > 0 && passed[0].Lives - gave >= MindSim.Heirlooms.Rest && passed.Zip(passed.Skip(1), (a, b) => b.Lives - a.Lives >= MindSim.Heirlooms.Rest && b.Step.LifeId != a.Step.LifeId).All(ok => ok),
            "many lives later, and never before the life that had it has come home");
        Expect(book.Has("heir.given") && book.Has("heir.child") && book.Has("heir.on") && book.HeirloomNews, "the book has its stars for it, and the Afterglow has news");
        var station = given.Journey[1];
        Expect(mind.Archive.FirstOrDefault(a => a.LifeId == station.LifeId) is not { } carrier || carrier.Events.Any(e => book.HeirloomAt(carrier.LifeId, e) is { Step: 1 } at && at.Of == given),
            "the moment is found again in the life that carried it");
        Expect(book.HeirloomWaiting == null && book.Entrust(mind.Archive.First(a => !a.Alien && a.LifeId != from.LifeId), 0) is { } second && book.Heirlooms.Count == 2 && second.Waiting,
            "once it has reached a child, another memory can be given");
        book.LookAtHeirlooms();
        using (var doc = JsonDocument.Parse(book.Bytes()))
        {
            var kept = Read(doc.RootElement);
            Expect(kept.Heirlooms.Count == 2 && kept.Heirlooms[0].Journey.Count == given.Journey.Count && kept.Heirlooms[0].Held == given.Held && kept.Heirlooms[0].Symbol == given.Symbol
                && kept.Heirlooms[0].Journey.Zip(given.Journey, (a, b) => a.LifeId == b.LifeId && a.Cycle == b.Cycle && a.Lives == b.Lives && a.Line.En == b.Line.En && a.Line.Motif == b.Line.Motif && a.Who?.De == b.Who?.De).All(ok => ok)
                && kept.Bytes().AsSpan().SequenceEqual(book.Bytes()), "the memories and their journeys are written down and read again");
            // In a new world nobody carries it any more: it is with the Mind and wanders on.
            kept.Heirlooms[0].Held = 12345;
            kept.ComeHome(id => false);
            Expect(kept.Heirlooms[0].Held == 0, "what a life of an earlier world carried is with the Mind again");
        }
        return wrong.ToArray();
    }

    /// <summary>"--book-test heirlooms [lives]": after how many lives a memory reaches its first child and the next ones, in a few worlds.</summary>
    internal static void HeirloomProbe(int most)
    {
        foreach (int seed in new[] { 3, 11, 29, 47, 71, 5 })
        {
            var mind = new Mind(seed); mind.Awaken();
            var book = new Book();
            var scout = new Scout(mind, book);
            for (int k = 0; k < 40_000_000 && mind.Archive.Count(a => !a.Alien) < 2; k++) { mind.Compute(.5); mind.Spawn(.5); scout.Look(); }
            var from = mind.Archive.First(a => !a.Alien);
            var h = book.Entrust(from, from.Peak)!;
            long gave = book.Lives;
            var at = new List<long>();
            string? first = null;
            scout.Passed = (_, _, m) => { at.Add(book.Lives - gave); first ??= m.Text.En; };
            for (long k = 0; k < 400_000_000 && book.Lives - gave < most; k++) { mind.Compute(.5); mind.Spawn(.5); scout.Look(); }
            Console.WriteLine($"world {seed}: \"{from.Events[from.Peak].Text.En}\" ({h.Symbol ?? "no symbol"}) passed on after lives {string.Join(' ', at.Take(14))} … {at.Count} times in {most}");
            Console.WriteLine($"   {first}");
        }
    }
}

sealed partial class Scout
{
    /// <summary>A memory has been passed on to a child (the view lets it be noticed, quietly).</summary>
    public Action<Heirloom, Reality, Moment>? Passed;
    Heirloom? passing;

    /// <summary>The Mind asks whether this good moment of a childhood is the one in which a memory comes up.</summary>
    Txt? PassOn(Reality child)
    {
        // A memory whose carrier is gone (the book came from another world) is free again.
        book.ComeHome(id => mind.Active.Any(a => a.LifeId == id));
        if (book.PassOn(child) is not { } gift) return null;
        passing = gift.Of;
        return gift.Line;
    }

    /// <summary>The moment has happened: the book notes what is new about it.</summary>
    void HeirloomLived(Reality i, Moment m)
    {
        if (passing is not { } h || h.Held != i.LifeId || h.Journey[^1].Cycle != m.Time || h.Journey[^1].Line.En != m.Text.En) return;
        passing = null;
        var line = Witness.Plain(m.Text);
        Note("heir.child", i, line, m.Time);
        if (h.Journey.Count >= 4) Note("heir.on", i, line, m.Time);
        Passed?.Invoke(h, i, m);
    }

    /// <summary>You have given a memory to the Mind (the view calls this).</summary>
    public Heirloom? Entrust(MemoryStar life, int moment)
    {
        if (book.Entrust(life, moment) is not { } h) return null;
        Note("heir.given", h.Source.Who, h.Source.Line);
        return h;
    }
}
