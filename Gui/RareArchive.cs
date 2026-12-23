// The small archive of the rare realities (see Rare.cs): whoever discovers one can visit it again later. When a rare
// reality has found its result, the book keeps its whole life, the latest few of every kind. In the Afterglow they
// stay in the sky for good, each with a second ring, and a round key leads from one to the next (see RareView.cs).
// Each kind is a discovery in the book the first time one comes home.
using System.Text.Json;

namespace MindSim;

/// <summary>A rare reality the book keeps: when it came home, as the how-manieth life, and its whole life.</summary>
sealed record RareLife(Rarity Kind, DateTime At, long Lives, MemoryStar Star);

sealed partial class Book
{
    /// <summary>So many lives of every kind the archive keeps: the latest ones.</summary>
    public const int RarePerKind = 2;

    readonly List<RareLife> rare = new();
    /// <summary>The rare realities of the archive, the latest first.</summary>
    public IReadOnlyList<RareLife> Rare => rare;

    /// <summary>A rare reality has come home that you have not visited in the Afterglow yet.</summary>
    public bool RareNews { get; private set; }

    /// <summary>You open the Afterglow: the rare realities are visited.</summary>
    public void LookAtRare()
    {
        if (!RareNews) return;
        RareNews = false;
        Changes++;
    }

    /// <summary>A rare reality has come home: the archive keeps its life. The oldest of its kind makes room.</summary>
    public RareLife KeepRare(MemoryStar star)
    {
        var kept = new RareLife(star.Rarity, DateTime.Now, Lives, star);
        rare.Insert(0, kept);
        RareNews = true;
        while (rare.Count(r => r.Kind == star.Rarity) > RarePerKind) rare.RemoveAt(rare.FindLastIndex(r => r.Kind == star.Rarity));
        Changes++;
        return kept;
    }

    void WriteRare(Utf8JsonWriter w)
    {
        if (rare.Count == 0) return;
        w.WriteStartObject("rare");
        if (RareNews) w.WriteBoolean("news", true);
        w.WriteStartArray("all");
        foreach (var r in rare)
        {
            w.WriteStartObject();
            w.WriteString("kind", MindSim.Rare.Id(r.Kind)); w.WriteString("at", Stamp(r.At)); w.WriteNumber("lives", r.Lives);
            w.WritePropertyName("star"); Saved.Star(w, r.Star);
            w.WriteEndObject();
        }
        w.WriteEndArray();
        w.WriteEndObject();
    }

    bool ReadRare(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object || !value.TryGetProperty("all", out var all) || all.ValueKind != JsonValueKind.Array) return true;
        RareNews = value.TryGetProperty("news", out var news) && news.ValueKind == JsonValueKind.True;
        foreach (var e in all.EnumerateArray())
        {
            if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty("kind", out var id) || MindSim.Rare.Of(id.GetString()) is not { } kind) continue;
            if (!e.TryGetProperty("star", out var s) || s.ValueKind != JsonValueKind.Object) continue;
            MemoryStar? star;
            try { star = Saved.Star(s); } catch (Exception x) when (x is KeyNotFoundException or InvalidOperationException or FormatException or IndexOutOfRangeException) { continue; }
            if (star == null || rare.Count(r => r.Kind == kind.Rarity) >= RarePerKind) continue;
            rare.Add(new(kind.Rarity, Stamp(e, "at"), e.TryGetProperty("lives", out var n) && n.TryGetInt64(out long lives) ? Math.Max(0, lives) : 0, star with { Rarity = kind.Rarity }));
        }
        return true;
    }

    internal static string[] RareTest()
    {
        var wrong = new List<string>();
        void Expect(bool ok, string what) { if (!ok) wrong.Add(what); }
        Expect(MindSim.Rare.Kinds.Length == 6 && MindSim.Rare.Kinds.Select((k, n) => (int)k.Rarity == n + 1).All(ok => ok) && MindSim.Rare.Chance is > 0 and < .1, "the catalogue has the six kinds, and they are rare");
        var mind = new Mind(21) { RareChance = 0 }; mind.Awaken();
        var book = new Book();
        var scout = new Scout(mind, book);
        var came = new List<Rarity>();
        scout.Visited = r => came.Add(r.Kind);
        void Run(Func<bool> until) { for (int k = 0; k < 40_000_000 && !until(); k++) { mind.Compute(.5); mind.Spawn(.5); scout.Look(); } }
        Run(() => mind.CompletedCount >= 8);
        Expect(mind.Archive.All(a => a.Rarity == Rarity.None) && mind.Active.All(a => a.Rarity == Rarity.None) && book.Rare.Count == 0, "without the chance no rare reality arises");
        // Each kind once, asked for: it arises with its line in the log, lives by its rule, and the archive keeps it.
        foreach (var kind in MindSim.Rare.Kinds)
        {
            mind.NextRare = kind.Rarity;
            Reality? life = null;
            var said = new List<Entry>();
            Run(() =>
            {
                life ??= mind.Active.FirstOrDefault(a => a.Rarity == kind.Rarity);
                if (life != null) foreach (var e in life.History) if (!said.Contains(e)) said.Add(e);
                return life is { State: State.Completed };
            });
            if (life == null) { Expect(false, $"{kind.Id}: it arises when asked for"); continue; }
            var star = mind.Archive.FirstOrDefault(a => a.LifeId == life.LifeId);
            Expect(star is { Rarity: var r } && r == kind.Rarity && book.Rare.Count > 0 && book.Rare[0].Star == star && book.Has("rare." + kind.Id), $"{kind.Id}: it comes home, the archive keeps its life, the book has its star");
            Expect(said.Any(e => e.Kind == Kind.System && e.Text.En == kind.Arises.En), $"{kind.Id}: the log says what it is when it arises");
            var texts = life.Moments.Select(m => m.Text.En).ToList();
            switch (kind.Rarity)
            {
                case Rarity.Dreamer:
                    Expect(life.Moments.Count > 5 && life.Moments.All(m => m.Text.Motif != null && m.Origin == null) && !said.Any(e => e.Kind is Kind.Sleep or Kind.Wake), "the dreamer dreams every moment and never wakes");
                    break;
                case Rarity.Music:
                    Expect(life.Moments.Count > 5 && life.Moments.All(m => m.Text.Motif is "melody" or "voice" or "guitar" or "wave" or "cradle" or "storm"), "the sounding one lives every moment as music");
                    break;
                case Rarity.Backwards:
                    var stages = said.Where(e => e.Kind == Kind.System && e.Text.En.StartsWith("grows younger")).Select(e => e.Text.En).ToList();
                    Expect(stages.Count == 4 && stages[0].Contains("Adult") && stages[^1].Contains("Baby") && life.Phase == 0, $"the one living backwards goes from the evening of life to the baby ({string.Join(" / ", stages)})");
                    break;
                case Rarity.Colourless:
                    int found = said.Count(e => e.Kind == Kind.Signal && e.Text.En.StartsWith("discovers a colour"));
                    Expect(found == MindSim.Rare.Colours.Length && life.Colour == 1, $"the finder of colours discovers all of them ({found})");
                    break;
                case Rarity.Returner:
                    var memories = life.Moments.Where(m => m.Text.En.StartsWith("Remembers an earlier life")).ToList();
                    Expect(life.Earlier != null && memories.Count > 0 && memories.All(m => m.Origin?.LifeId == life.Earlier!.LifeId && life.Earlier.Events.Any(e => e.Time == m.Origin?.Cycle && m.Text.En.Contains(e.Text.En))),
                        $"the one who remembers has moments of an earlier life ({memories.Count})");
                    break;
                case Rarity.Moment:
                    Expect(life.Moments.Count == 1 && life.SubjectiveTime == 1 && life.Moments[0].Strength == 1 && !said.Any(e => e.Kind is Kind.Sleep or Kind.Wake), $"the single moment has one moment and no days ({life.Moments.Count} moments, cycle {life.SubjectiveTime})");
                    break;
            }
        }
        Expect(came.Count == 6 && came.Distinct().Count() == 6, "the view hears of each one that comes home");
        // The archive keeps the latest few of a kind.
        for (int n = 0; n < RarePerKind + 1; n++) { mind.NextRare = Rarity.Dreamer; long before = book.Lives; Run(() => book.Rare.Count(r => r.Kind == Rarity.Dreamer) > Math.Min(n + 1, RarePerKind - 1) || mind.CompletedCount > before + 40); }
        Expect(book.Rare.Count(r => r.Kind == Rarity.Dreamer) == RarePerKind && book.Rare[0].Kind == Rarity.Dreamer && book.Rare.Count == 5 + RarePerKind && book.RareNews, $"the archive keeps the latest {RarePerKind} of a kind ({book.Rare.Count(r => r.Kind == Rarity.Dreamer)} of {book.Rare.Count})");
        using (var doc = JsonDocument.Parse(book.Bytes()))
        {
            var kept = Read(doc.RootElement);
            Expect(kept.Rare.Count == book.Rare.Count && kept.Rare.Zip(book.Rare).All(p => p.First.Kind == p.Second.Kind && p.First.Star.LifeId == p.Second.Star.LifeId && p.First.Star.Rarity == p.Second.Star.Rarity
                    && p.First.Star.Events.Count == p.Second.Star.Events.Count && p.First.Star.Events[0].Text.En == p.Second.Star.Events[0].Text.En)
                && kept.Bytes().AsSpan().SequenceEqual(book.Bytes()), "the archive is written down and read again");
        }
        // A world that is kept in the middle of a rare life: the life goes on by its rule when the world is read again.
        foreach (var kind in new[] { Rarity.Colourless, Rarity.Returner, Rarity.Moment })
        {
            mind.NextRare = kind;
            Run(() => mind.Active.Any(a => a.Rarity == kind && (kind == Rarity.Moment ? a.Moments.Count == 1 : a.SubjectiveTime * 2 > a.Physics.Lifespan)));
            var life = mind.Active.First(a => a.Rarity == kind);
            using var stream = new MemoryStream();
            using (var w = new Utf8JsonWriter(stream)) mind.Write(w);
            using var doc = JsonDocument.Parse(stream.ToArray());
            var again = Mind.Read(doc.RootElement, 3).Active.FirstOrDefault(a => a.LifeId == life.LifeId);
            Expect(again is { } b && b.Rarity == kind && b.Colour == life.Colour && (b.Earlier?.LifeId ?? b.EarlierId) == (life.Earlier?.LifeId ?? 0) && b.HasPhases == life.HasPhases && b.SubjectiveTime == life.SubjectiveTime,
                $"{MindSim.Rare.Id(kind)}: a kept world gives it back as it was");
            Run(() => life.State == State.Completed);
        }
        return wrong.ToArray();
    }

    /// <summary>"--book-test rare [lives]": how often rare realities arise in a long world, and what they are like.</summary>
    internal static void RareProbe(int most)
    {
        var mind = new Mind(5); mind.Awaken();
        var book = new Book();
        var scout = new Scout(mind, book);
        scout.Visited = r => Console.WriteLine($"after {book.Lives,6} lives: {MindSim.Rare.Of(r.Kind).Name.En,-26} {r.Star.Life.Reality.En,-13} {r.Star.Life.LifePath.En,-30} {r.Star.Events.Count,3} moments in {r.Star.Life.SubjectiveTime,3} cycles, "
            + $"mindset {r.Star.Life.MindsetAtEnd,5:0.00}, strongest: {r.Star.Life.CoreExperience.En}");
        for (int k = 0; k < 400_000_000 && book.Lives < most; k++) { mind.Compute(.5); mind.Spawn(.5); scout.Look(); }
        Console.WriteLine($"{book.Rare.Count} lives in the archive after {book.Lives} lives, kinds found: {string.Join(' ', MindSim.Rare.Kinds.Where(k => book.Has("rare." + k.Id)).Select(k => k.Id))}; the book has {book.Bytes().Length} bytes");
    }
}

sealed partial class Scout
{
    /// <summary>A rare reality has come home and stays in the archive (the view lets the sky glow, quietly).</summary>
    public Action<RareLife>? Visited;

    /// <summary>A life has come home: if it was a rare one, the book has its discovery and keeps its life.</summary>
    void RareEnded(Reality i)
    {
        if (i.Rarity == Rarity.None || mind.Archive.FirstOrDefault(a => a.LifeId == i.LifeId) is not { } star) return;
        var kind = MindSim.Rare.Of(i.Rarity);
        Note("rare." + kind.Id, i, i.Moments.Count > 0 ? Witness.Plain(i.Moments[Math.Clamp(i.Peak, 0, i.Moments.Count - 1)].Text) : null);
        var kept = book.KeepRare(star);
        Visited?.Invoke(kept);
    }
}
