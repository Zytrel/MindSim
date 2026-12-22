// The quiet lights (Ada's "hidden achievements"): a few rare things that can come together in a world, each with a
// poetic name. Nobody is told beforehand what they are: a light is not in the book until it has happened, and then it
// says what it was. When one is reached the sky glows softly once and a quiet chord sounds, nothing more. They are
// stars of the book of discoveries (Book.cs), drawn with rays, and they stand alone, outside the constellations.
//
// What it takes is watched in the model, the same way in both versions (web: js/lights.js):
//   light.spark     a strong impression lets the points of light of a waking reality form a picture for the first time
//   light.sky       two realities are asleep at the same time and dream the same dream (the same strongest experience)
//   light.home      a story runs through four phases of a life
//   light.remains   a premonition comes true after five lives have ended since its echo
//   light.wordless  what an alien reality sent across becomes the strongest experience of a human life
//   light.silence   not a single reality is awake (all asleep or just falling asleep)
//   light.goodday   every waking reality lives through something good at the same moment
//   light.language  a life leaves with a symbol no life has left with for a very long time
//   light.circle    a thought travels across several realities and returns to the one it began in
//   light.again     two lives meet (a premonition of each comes true in the other) whose life paths have met before
// The measures are chosen so that the lights come spread out, from the first minutes to about a night of running
// ("--book-test probe" counts how often each comes in a few long worlds). Ada's list says ten lives for "what
// remains" and all asleep for "the sound of silence": with about ten realities at a time that never happens here.
using System.Text.Json;

namespace MindSim;

sealed partial class Book
{
    /// <summary>So many lives have ended while this book was kept.</summary>
    public long Lives { get; private set; }
    /// <summary>Counts up when the trail changes: it is written down now and then, not with every life.</summary>
    public int TrailChanges { get; private set; }
    // The trail the lights need to look back: with which symbol a life last left (by the count of lives), and which
    // two life paths have met (and when they last did).
    readonly Dictionary<string, long> left = new(StringComparer.Ordinal);
    readonly Dictionary<string, long> touched = new(StringComparer.Ordinal);
    const int MostTouched = 3000;
    /// <summary>How much the trail holds: symbols and pairs of paths (for the self-test).</summary>
    internal (int Symbols, int Paths) Trail => (left.Count, touched.Count);

    /// <summary>A life has ended. With a symbol: how many lives ago a life last left with it (0: never before).</summary>
    public long Leave(string? symbol)
    {
        Lives++; TrailChanges++;
        if (symbol == null) return 0;
        long gap = left.TryGetValue(symbol, out long last) ? Lives - last : 0;
        left[symbol] = Lives;
        return gap;
    }

    /// <summary>Lives of these two paths have met. True if lives of the same two paths had met before.</summary>
    public bool Meet(string path, string other)
    {
        string key = string.CompareOrdinal(path, other) <= 0 ? path + "|" + other : other + "|" + path;
        bool before = touched.ContainsKey(key);
        if (!before && touched.Count >= MostTouched) touched.Remove(touched.MinBy(t => t.Value).Key);
        touched[key] = Lives;
        TrailChanges++;
        return before;
    }

    void WriteMore(Utf8JsonWriter w)
    {
        if (Lives == 0 && left.Count == 0 && touched.Count == 0) return;
        w.WriteStartObject("trail");
        w.WriteNumber("lives", Lives);
        w.WriteStartObject("symbols");
        foreach (var (name, at) in left) w.WriteNumber(name, at);
        w.WriteEndObject();
        w.WriteStartObject("paths");
        foreach (var (pair, at) in touched) w.WriteNumber(pair, at);
        w.WriteEndObject();
        w.WriteEndObject();
    }

    bool ReadMore(string name, JsonElement value)
    {
        if (name != "trail") return false;
        if (value.ValueKind != JsonValueKind.Object) return true;
        if (value.TryGetProperty("lives", out var lives) && lives.TryGetInt64(out long n)) Lives = Math.Max(0, n);
        void Into(string part, Dictionary<string, long> list)
        {
            if (!value.TryGetProperty(part, out var all) || all.ValueKind != JsonValueKind.Object) return;
            foreach (var entry in all.EnumerateObject())
                if (entry.Value.TryGetInt64(out long at) && list.Count < MostTouched) list[entry.Name] = Math.Clamp(at, 0, Lives);
        }
        Into("symbols", left);
        Into("paths", touched);
        return true;
    }
}

sealed partial class Scout
{
    /// <summary>A story has to run through so many phases of a life for "the long way home".</summary>
    public const int HomePhases = 4;
    /// <summary>So many lives must have ended since its echo before a premonition that comes true is "what remains".</summary>
    public const int RemainsAfter = 5;
    /// <summary>So many realities at least must be there for "the sound of silence" and awake for "a good day".</summary>
    public const int SilenceOf = 5, GoodDayOf = 9;
    /// <summary>So many lives no life must have left with a symbol for it to be "the forgotten language".</summary>
    public const int ForgottenAfter = 300;
    /// <summary>A thought must have gone over so many echoes at least when "the circle closes" (three would be two other realities).</summary>
    public const int CircleOf = 6;
    /// <summary>From this strength on an impression lets the points of light form a picture (see Dreams.cs).</summary>
    public const double PictureFrom = .73;

    /// <summary>For trials: counts every time the condition of a light is met, not only the first, and when that first was.</summary>
    internal Dictionary<string, (int Times, long First)>? Probe;

    readonly Mind mind;
    // What the lights need to remember of this session: when an echo was sent, whose thoughts a life carries (and
    // over how many echoes they came), who the lives were, and in which phase a life lived each of its moments.
    readonly Dictionary<(int Life, int Cycle), long> echoSent = new();
    readonly Dictionary<int, Dictionary<int, int>> carried = new();
    readonly Dictionary<int, (Txt Name, Txt Path, bool Alien, bool Yours)> met = new();
    readonly Dictionary<Reality, List<int>> phaseAt = new(ReferenceEqualityComparer.Instance);
    readonly HashSet<(int, int)> sameDream = new();
    readonly List<Reality> sleepers = new();
    readonly HashSet<(int From, int To)> cameTrue = new();
    bool silent, fine;

    void Light(string id, Reality life, Txt? line = null, int cycle = -1)
    {
        Count(id);
        Note(id, life, line, cycle);
    }

    void Light(string id, Txt who, Txt? line = null)
    {
        Count(id);
        Note(id, who, line);
    }

    void Count(string id)
    {
        if (Probe == null) return;
        var p = Probe.GetValueOrDefault(id);
        Probe[id] = (p.Times + 1, p.Times == 0 ? book.Lives : p.First);
    }

    static Txt Two(Txt a, Txt b) => Txt.Both(en => en ? $"{a.En} and {b.En}" : $"{a.De} und {b.De}");

    /// <summary>A quantum echo: remember when it left, and follow the thoughts as they travel on.</summary>
    void LightEcho(Reality sender, Reality target, Premonition hunch)
    {
        met[sender.LifeId] = (sender.Name, sender.LifePath, sender.Alien, sender.IsThis);
        met[target.LifeId] = (target.Name, target.LifePath, target.Alien, target.IsThis);
        echoSent[(sender.LifeId, sender.SubjectiveTime)] = mind.CompletedCount;
        if (!carried.TryGetValue(target.LifeId, out var mine)) carried[target.LifeId] = mine = new();
        if (carried.TryGetValue(sender.LifeId, out var theirs))
            foreach (var (origin, echoes) in theirs)
            {
                if (origin != target.LifeId) mine[origin] = Math.Min(9, Math.Max(mine.GetValueOrDefault(origin), echoes + 1));
                else if (echoes + 1 >= CircleOf) Light("light.circle", target, hunch.Thought);
            }
        mine[sender.LifeId] = Math.Max(mine.GetValueOrDefault(sender.LifeId), 1);
    }

    /// <summary>A premonition that came from another life has come true in this one.</summary>
    void LightFulfilled(Reality i, Moment m, EchoOrigin origin, Txt line)
    {
        if (echoSent.Remove((origin.LifeId, origin.Cycle), out long then) && mind.CompletedCount - then >= RemainsAfter) Light("light.remains", i, line, m.Time);
        if (!met.TryGetValue(origin.LifeId, out var from) || from.Alien || from.Yours || i.IsThis) return;   // your own life has no path that could come again
        // Two lives have met once a premonition of each has come true in the other.
        if (!cameTrue.Add((origin.LifeId, i.LifeId)) || !cameTrue.Contains((i.LifeId, origin.LifeId))) return;
        if (book.Meet(from.Path.En, i.LifePath.En)) Light("light.again", Two(i.Name, from.Name), Txt.Both(en => en ? $"{i.LifePath.En} and {from.Path.En}" : $"{i.LifePath.De} und {from.Path.De}"));
    }

    /// <summary>A new moment of a life: the phase it was lived in, a picture from a strong impression, a story that has gone on.</summary>
    void LightMoment(Reality i, int k, int known)
    {
        if (!phaseAt.TryGetValue(i, out var phases)) phaseAt[i] = phases = new();
        while (phases.Count < Math.Min(known, k)) phases.Add(-1);   // lived before anyone looked
        while (phases.Count <= k) phases.Add(i.HasPhases ? i.Phase : -1);
        var m = i.Moments[k];
        if (i.Alien) return;
        if (m.Strength >= PictureFrom && i.State == MindSim.State.Awake && !book.Has("light.spark") && View.SymbolOf(false, m) != null) Light("light.spark", i, Witness.Plain(m.Text), m.Time);
        if (m.StoryStart < 0 || m.StoryStart >= k) return;
        int lived = 1 << (phases[k] + 1);
        for (int at = m.StoryStart, steps = 0; at >= 0 && at < phases.Count && steps < 12; steps++)
        {
            lived |= 1 << (phases[at] + 1);
            int earlier = i.Moments[at].StoryStart;
            if (earlier < 0 || earlier >= at) break;
            at = earlier;
        }
        int count = System.Numerics.BitOperations.PopCount((uint)(lived & ~1));
        if (count >= HomePhases) Light("light.home", i, Witness.Plain(m.Text), m.Time);
    }

    /// <summary>A life has ended: with which symbol it leaves, where its strongest experience came from, and what may be forgotten of it.</summary>
    void LightEnded(Reality i, string? symbol, Txt? core)
    {
        if (book.Leave(symbol) >= ForgottenAfter) Light("light.language", i, core);
        if (!i.Alien && i.Moments.Count > 0 && i.Moments[Math.Clamp(i.Peak, 0, i.Moments.Count - 1)].Origin is { } origin && origin.LifeId != i.LifeId
            && met.TryGetValue(origin.LifeId, out var from) && from.Alien) Light("light.wordless", i, core);
        Forget(i);
        if (book.Lives % 50 != 0) return;
        foreach (var key in echoSent.Where(e => e.Value < mind.CompletedCount - 300).Select(e => e.Key).ToList()) echoSent.Remove(key);
        if (met.Count > 800)
        {
            int oldest = met.Keys.OrderBy(id => id).ElementAt(met.Count - 500);
            foreach (int id in met.Keys.Where(id => id < oldest).ToList()) met.Remove(id);
            cameTrue.RemoveWhere(t => t.From < oldest || t.To < oldest);
        }
    }

    void Forget(Reality i)
    {
        phaseAt.Remove(i); carried.Remove(i.LifeId);
    }

    /// <summary>What a sleeping reality dreams of first: the strongest it has lived through.</summary>
    static Moment? DreamOf(Reality i) => i.Moments.Count > 0 ? i.Moments[Math.Clamp(i.Peak, 0, i.Moments.Count - 1)] : null;

    /// <summary>Part of "--book-test": the lights of the book that was just filled, and worlds made for each of them.</summary>
    internal static string[] LightsTest(Book book, Mind mind, Scout scout)
    {
        var wrong = new List<string>();
        void Expect(bool ok, string what) { if (!ok) wrong.Add(what); }
        var lights = Book.Sky.Single(g => g.Rare).Stars;
        Expect(lights.Length == 10 && lights.All(l => l.Meaning != null && l.Id.StartsWith("light.")) && Book.Stars.Values.Count(s => s.Meaning != null) == 10, "ten lights, each says what it was, and only they do");
        Expect(book.Has("light.spark") && book.Of("light.spark") is { Who: not null, Line: not null }, "the first spark comes with the first picture, with its line and its reality");
        Expect(book.Lives == mind.CompletedCount && book.Lives > 0, $"the book has counted the lives that ended ({book.Lives})");
        using (var doc = JsonDocument.Parse(book.Bytes()))
        {
            var again = Book.Read(doc.RootElement);
            Expect(again.Lives == book.Lives && again.Trail == book.Trail && again.Trail.Symbols > 5, "the trail (lives, symbols, paths) is written down and read again");
        }
        // The trail itself: a symbol that comes back, two paths that meet again.
        var trail = new Book();
        Expect(trail.Leave("fish") == 0 && trail.Leave("bird") == 0 && trail.Leave(null) == 0 && trail.Leave("fish") == 3 && trail.Lives == 4, "a symbol knows how many lives ago a life last left with it");
        Expect(!trail.Meet("Cook", "Gardener") && trail.Meet("Gardener", "Cook") && !trail.Meet("Cook", "Teacher"), "two life paths know whether they have met before, whichever comes first");
        // A long world: every light comes at some time, none of them at once, and all of them name what happened.
        var world = new Mind(29);
        var all = new Scout(world, new Book()) { Probe = new() };
        world.Awaken();
        for (int step = 0; step < 4_000_000 && world.CompletedCount < 2500; step++) { world.Compute(.016); world.Spawn(.016 / .24); all.Look(); }
        foreach (var light in lights)
            Expect(all.Book.Of(light.Id) is { } d && d.Who != null && (d.Line != null || light.Id is "light.silence" or "light.goodday"), $"in a long world the light comes: {light.Id}");
        var early = all.Probe.Where(p => p.Key != "light.spark" && p.Value.First < 3).Select(p => p.Key).ToList();
        Expect(early.Count <= 1, $"the lights do not come all at once ({string.Join(", ", early)} within the first three lives)");
        Expect(all.Probe.Where(p => p.Key != "light.spark").All(p => p.Value.Times < world.CompletedCount / 20), "and each stays rare");
        foreach (var light in lights)
            if (all.Book.Of(light.Id) is { } d) Console.WriteLine($"      {light.Id,-15} after {all.Probe[light.Id].First,4} lives, {all.Probe[light.Id].Times,3} times · {light.Title.En} · {d.Who?.En} · {d.Line?.En}");
        return wrong.ToArray();
    }

    /// <summary>"--book-test probe [lives] [rate]": how often the lights come, counted over a few long worlds (for choosing their measures).</summary>
    internal static int ProbeRun(string[] args)
    {
        int at = Array.IndexOf(args, "probe");
        long lives = args.Length > at + 1 && long.TryParse(args[at + 1], out long n) ? n : 1500;
        double rate = args.Length > at + 2 && double.TryParse(args[at + 2], System.Globalization.CultureInfo.InvariantCulture, out double given) ? given : .24 / 60 * 4;
        foreach (int seed in new[] { 3, 11, 29 })
        {
            var mind = new Mind(seed);
            var scout = new Scout(mind, new Book()) { Probe = new() };
            mind.Awaken();
            long steps = 0;
            double most = 0, sum = 0;
            for (; mind.CompletedCount < lives && steps < 40_000_000; steps++) { mind.Compute(rate); mind.Spawn(rate / .24); scout.Look(); most = Math.Max(most, mind.Active.Count); sum += mind.Active.Count; }
            Console.WriteLine($"seed {seed}: {mind.CompletedCount} lives in {steps} steps, {sum / steps:0.0} realities on average, at most {most}; book {scout.Book.Found.Count}");
            foreach (var (id, p) in scout.Probe.OrderBy(p => p.Key)) Console.WriteLine($"   {id,-16} {p.Times,6} times, first after {p.First} lives");
        }
        return 0;
    }

    /// <summary>A look at all realities together, after the Mind has computed: who sleeps, who dreams of what, how the day is.</summary>
    public void Look()
    {
        int awake = 0, good = 0;
        sleepers.Clear();
        foreach (var i in mind.Active)
        {
            if (i.State == MindSim.State.Sleeping) { if (!i.Alien) sleepers.Add(i); }
            else if (i.State == MindSim.State.Awake)
            {
                awake++;
                if (i.Moments.Count > 0 && i.Moments[^1] is { Good: true } last && last.Time == i.SubjectiveTime) good++;
            }
        }
        int all = mind.Active.Count;
        bool nowSilent = all >= SilenceOf && awake == 0;
        if (nowSilent && !silent) Light("light.silence", Txt.Both(en => en ? $"{all} realities" : $"{all} Realitäten"));
        silent = nowSilent;
        bool nowFine = awake >= GoodDayOf && good == awake;
        if (nowFine && !fine) Light("light.goodday", Txt.Both(en => en ? $"{awake} realities" : $"{awake} Realitäten"));
        fine = nowFine;

        if (sleepers.Count < 2) { sameDream.Clear(); return; }
        for (int a = 0; a < sleepers.Count; a++)
            for (int b = a + 1; b < sleepers.Count; b++)
            {
                var pair = (Math.Min(sleepers[a].LifeId, sleepers[b].LifeId), Math.Max(sleepers[a].LifeId, sleepers[b].LifeId));
                if (DreamOf(sleepers[a]) is { } dream && DreamOf(sleepers[b]) is { } other && dream.Text.En == other.Text.En)
                {
                    if (sameDream.Add(pair)) Light("light.sky", Two(sleepers[a].Name, sleepers[b].Name), Witness.Plain(dream.Text));
                }
                else sameDream.Remove(pair);
            }
        if (sameDream.Count > 40) sameDream.Clear();
    }
}
