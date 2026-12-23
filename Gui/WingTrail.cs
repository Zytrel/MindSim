// What the book of discoveries notes about the small decisions (see Wings.cs), their trial and their measuring.
using System.Text.Json;

namespace MindSim;

sealed partial class Scout
{
    /// <summary>A decision by the hand of whoever watches has had an effect (the view lets the sky glow, quietly). The flag says: in another reality.</summary>
    public Action<Reality, Moment, bool>? Rippled;

    /// <summary>A moment has happened: if it belongs to a decision made by hand, the book notes what is new about it.</summary>
    void WingLived(Reality i, Moment m, Txt line)
    {
        if (m.Wing is not { ByHand: true } wing) return;
        if (!wing.After) { Note("wing.first", i, line, m.Time); return; }
        bool far = m.Origin is { } origin && origin.LifeId != i.LifeId;
        Note(far ? "wing.far" : "wing.after", i, line, m.Time);
        Rippled?.Invoke(i, m, far);
    }
}

partial class Book
{
    internal static string[] WingTest()
    {
        var wrong = new List<string>();
        void Expect(bool ok, string what) { if (!ok) wrong.Add(what); }
        static bool Said(Txt t) => t.De.Length > 3 && t.En.Length > 3 && t.De != t.En;
        Expect(Wings.All.Length == 10 && Wings.All.All(c => View.SymbolNames.Contains(c.Motif) && Said(c.Text) && Said(c.Name)
                && new[] { c.A, c.B }.All(o => Said(o.Label) && Said(o.Done) && Said(o.Bright) && Said(o.Hard) && Said(o.Far)))
            && Wings.Patience > 0 && Wings.Soonest >= 10 && Wings.Latest > Wings.Soonest && Wings.From < Wings.To,
            "the catalogue has ten decisions, each with its two ways, in both languages and with a symbol that exists");

        var plain = new Mind(21) { WingShare = 0, RareChance = 0 }; plain.Awaken();
        for (int k = 0; k < 4_000_000 && plain.CompletedCount < 12; k++) { plain.Compute(.5); plain.Spawn(.5); }
        Expect(plain.Archive.All(a => a.Events.All(e => e.Wing == null)) && plain.Active.All(a => a.Fork == null && a.Turn == null), "without their share no decision comes up");

        var mind = new Mind(21) { RareChance = 0 }; mind.Awaken();
        var book = new Book();
        var scout = new Scout(mind, book);
        int near = 0, far = 0;
        scout.Rippled = (_, _, away) => { if (away) far++; else near++; };
        void Run(Func<bool> until) { for (int k = 0; k < 40_000_000 && !until(); k++) { mind.Compute(.5); mind.Spawn(.5); scout.Look(); } }

        // The first one that comes up is left alone: the reality decides by itself, and nothing waits.
        Run(() => mind.Active.Any(a => a.Fork != null));
        var first = mind.Active.FirstOrDefault(a => a.Fork != null);
        Expect(first is { Fork: { } f } && first.History.Any(e => e.Kind == Kind.Signal && e.Text.En == f.Choice.Text.En) && first.Turn == null && f.Until == first.SubjectiveTime + Wings.Patience,
            "a decision comes up with its line in the log and stays open for a few cycles");
        if (first != null)
        {
            int since = first.SubjectiveTime;
            Run(() => first.Fork == null);
            Expect(first.Turn is { ByHand: false, After: false } && first.SubjectiveTime - since <= Wings.Patience + 1 && Reality.TurnOf(first.Moments) >= 0 && !mind.Decide(first, 0),
                "left alone, the reality decides by itself after those cycles, and then it is decided");
        }
        Expect(!book.Has("wing.first"), "what a reality decides by itself is no discovery");

        // One by hand, kept in the middle: the world gives the open decision back, and the hand can still make it.
        Run(() => mind.Active.Any(a => a.Fork != null && a.Physics.Lifespan - a.SubjectiveTime > Wings.Latest + 4));
        var life = mind.Active.FirstOrDefault(a => a.Fork != null && a.Physics.Lifespan - a.SubjectiveTime > Wings.Latest + 4);
        if (life == null) { Expect(false, "a decision comes up in a life with decades ahead"); return wrong.ToArray(); }
        byte[] Kept() { using var stream = new MemoryStream(); using (var w = new Utf8JsonWriter(stream)) mind.Write(w); return stream.ToArray(); }
        using (var doc = JsonDocument.Parse(Kept()))
        {
            var again = Mind.Read(doc.RootElement, 3);
            var b = again.Active.FirstOrDefault(a => a.LifeId == life.LifeId);
            Expect(b is { Fork: { } open } && open.Choice == life.Fork!.Choice && open.Until == life.Fork.Until && again.Decide(b, 1) && b.Turn is { ByHand: true, Option: 1 }, "a kept world gives the open decision back");
        }
        var choice = life.Fork!.Choice;
        int at = life.SubjectiveTime, before = life.Moments.Count;
        Expect(mind.Decide(life, 0) && life.Fork == null && life.Turn is { ByHand: true, Option: 0, After: false } turn && turn.Choice == choice.Id
            && life.Moments.Count == before + 1 && life.Moments[^1].Wing == life.Turn && life.Moments[^1].Text.En == choice.Decided(0).En && life.Moments[^1].Text.Motif == choice.Motif
            && life.History[^1].Text.En.StartsWith("A wingbeat from outside") && !mind.Decide(life, 1),
            "a hand decides it: the moment stays in the life, and it cannot be decided twice");
        Run(() => book.Has("wing.first") || life.State is State.Completed or State.Aborted || life.SubjectiveTime > at + 2);
        Expect(book.Has("wing.first"), "the book has its star for the first wingbeat");
        // In the middle of the wait for the effect: a kept world brings it all the same.
        using (var doc = JsonDocument.Parse(Kept()))
        {
            var again = Mind.Read(doc.RootElement, 3);
            var b = again.Active.FirstOrDefault(a => a.LifeId == life.LifeId);
            for (int k = 0; k < 4_000_000 && b is { State: not (State.Completed or State.Aborted) } && !b.Moments.Any(m => m.Wing is { After: true }); k++) again.Compute(.5);
            Expect(b != null && b.Turn == life.Turn && (b.State == State.Aborted || b.Moments.Any(m => m.Wing is { After: true, ByHand: true } w && w.Choice == choice.Id)), "a kept world brings the late effect all the same");
        }
        Run(() => life.State is State.Completed or State.Aborted || life.Moments.Any(m => m.Wing is { After: true }));
        var late = life.Moments.FirstOrDefault(m => m.Wing is { After: true });
        if (life.State != State.Aborted)
            Expect(late is { Origin: null, Strength: >= .55 } && late.Time - at >= Wings.Soonest && late.Time - at <= Wings.Latest && late.Text.Motif == choice.Motif
                && late.Text.En == (late.Good ? choice.A.Bright : choice.A.Hard).En && near == 1 && book.Has("wing.after"),
                "decades later its effect arrives in the same life, bright or hard, and the book has its star");

        // From now on a hand decides every one of them: sooner or later an effect reaches another reality.
        Run(() => { foreach (var a in mind.Active) if (a.Fork != null) mind.Decide(a, a.LifeId % 2); return far > 0 || mind.CompletedCount > 400; });
        Expect(far > 0 && book.Has("wing.far"), "now and then an effect reaches another reality, and the book has its star");
        Run(() => mind.CompletedCount > 120);
        // Every effect in another reality knows where it came from: the life and the cycle of the decision.
        var lives = mind.Archive.ToDictionary(a => a.LifeId);
        int traced = 0, lost = 0, twice = 0;
        foreach (var a in mind.Archive)
        {
            if (a.Events.Count(e => e.Wing is { After: false }) > 1 || a.Events.Count(e => e.Wing is { After: true, } && e.Origin == null) > 1) twice++;
            foreach (var e in a.Events)
            {
                if (e.Wing is not { After: true } w || e.Origin is not { } origin) continue;
                if (!lives.TryGetValue(origin.LifeId, out var source)) continue;   // still under way, or ended without a result
                if (source.Events.Any(s => s.Wing is { After: false } d && d.Choice == w.Choice && d.Option == w.Option && d.ByHand == w.ByHand && s.Time == origin.Cycle)
                    && e.Good == Wings.Of(w.Choice)!.Of(w.Option).FarGood && e.Text.En == Wings.Of(w.Choice)!.Of(w.Option).Far.En) traced++;
                else lost++;
            }
        }
        Expect(traced > 0 && lost == 0 && twice == 0, $"an effect in another reality leads back to its decision, and a life has one decision ({traced} traced, {lost} lost, {twice} lives with two)");
        Expect(mind.Archive.Where(a => !a.Alien).Count(a => a.Events.Any(e => e.Wing is { After: false })) * 10 >= mind.Archive.Count(a => !a.Alien) * 8, "nearly every life that can be read has had its decision");
        // The lives of the Afterglow are written down with what their moments have to do with a decision.
        var star = mind.Archive.First(a => a.Events.Any(e => e.Wing is { After: true }));
        using (var stream = new MemoryStream())
        {
            using (var w = new Utf8JsonWriter(stream)) Saved.Star(w, star);
            using var doc = JsonDocument.Parse(stream.ToArray());
            var again = Saved.Star(doc.RootElement);
            Expect(again != null && again.Events.Count == star.Events.Count && again.Events.Zip(star.Events).All(p => p.First.Wing == p.Second.Wing), "a life is written down with its decision and read again");
        }
        return wrong.ToArray();
    }

    /// <summary>"--book-test wings [lives]": how the small decisions and their effects spread over a long world that nobody touches.</summary>
    internal static void WingProbe(int most)
    {
        var mind = new Mind(5); mind.Awaken();
        var book = new Book();
        var scout = new Scout(mind, book);
        long steps = 0, open = 0;
        for (int k = 0; k < 400_000_000 && book.Lives < most; k++) { mind.Compute(.5); mind.Spawn(.5); scout.Look(); steps++; if (mind.Active.Any(a => a.Fork != null)) open++; }
        var read = mind.Archive.Where(a => !a.Alien && a.Rarity == Rarity.None).ToList();
        int decided = read.Count(a => a.Events.Any(e => e.Wing is { After: false }));
        var near = read.SelectMany(a => a.Events.Where(e => e.Wing is { After: true } && e.Origin == null)).ToList();
        var away = read.SelectMany(a => a.Events.Where(e => e.Wing is { After: true } && e.Origin != null)).ToList();
        int core = read.Count(a => a.Events.Count > 0 && a.Events[Math.Clamp(a.Peak, 0, a.Events.Count - 1)].Wing is { After: true });
        Console.WriteLine($"{read.Count} lives that can be read: {decided} with a decision, {near.Count} late effects in the same life ({near.Count(e => e.Good)} bright), {away.Count} in another reality; "
            + $"{core} lives found their result in a late effect; a decision was open in {100.0 * open / steps:0.0} % of the steps");
        foreach (var c in Wings.All)
            Console.WriteLine($"  {c.Id,-9} {read.Count(a => a.Events.Any(e => e.Wing is { After: false } w && w.Choice == c.Id)),4} times, A {read.Count(a => a.Events.Any(e => e.Wing is { After: false, Option: 0 } w && w.Choice == c.Id)),4}");
        foreach (var a in read.Where(a => a.Events.Any(e => e.Wing is { After: true })).Take(4))
            foreach (var e in a.Events.Where(e => e.Wing != null))
                Console.WriteLine($"  life {a.LifeId,4} cycle {e.Time,3} {(e.Wing!.Value.After ? e.Origin != null ? "far  " : "late " : "turn ")} {(e.Good ? '+' : '-')} {e.Strength:0.00} {e.Text.En}");
    }
}
