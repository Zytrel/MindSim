// Open stories (Windows version only): now and then something that happens in a life is left open on purpose,
// and many cycles later the same life comes back to it. The local AI writes how it goes on, once with a good and
// once with a bad ending, as soon as the story opens; which of the two the life then lives through is decided, as
// with everything that happens, by its mindset at that time. A life that ends before takes its story along open.
//
// Only a collection that speaks in sentences opens stories (a babbled line has nothing to come back to), and only
// for lines the model wrote. What it writes for one story belongs to that one life: it is kept with the world,
// never goes into the collection, and so never comes a second time.
using System.Collections.Concurrent;
using System.Text.Json;

namespace MindSim;

static partial class LocalAi
{
    /// <summary>How an open story can go on: with a good and with a bad ending.</summary>
    public sealed record Sequel(Txt Good, Txt Bad);

    sealed record Tale(long Id, Txt Line, string Group, int Later, int Tries = 0);

    static readonly List<Tale> threads = new();                              // still to be written (under "gate")
    static readonly ConcurrentDictionary<long, Sequel> sequels = new();        // written and not fetched yet
    static readonly ConcurrentDictionary<long, byte> threadsAsked = new();     // asked for (written, waiting, or given up)
    static bool everyLine;                                                     // only for the test without a model

    /// <summary>A story may be left open: the local AI writes events and its collection speaks in sentences.</summary>
    public static bool OpensStories => everyLine || (Enabled && Events && Speech() >= Speaks);
    /// <summary>A new story may be left open right now: not while the model rests, because it would have to write the two endings at once.</summary>
    public static bool OpensNewStories => OpensStories && !AtRest;
    /// <summary>For the test without a model every line counts as written by the model.</summary>
    internal static bool Opens(Txt line) => everyLine || line.Generated;

    /// <summary>How many stories are waiting for the model to write how they go on.</summary>
    public static int StoriesWaiting { get { lock (gate) return threads.Count; } }

    /// <summary>Asks for the two ways an open story can go on. Asking again for the same story does nothing.</summary>
    public static void AskSequel(long id, Txt line, string group, int later)
    {
        if (!threadsAsked.TryAdd(id, 0)) return;
        lock (gate)
        {
            threads.Add(new(id, line, group, later));
            // Lives that ended meanwhile leave requests nobody waits for: the oldest go first.
            while (threads.Count > 24) { threadsAsked.TryRemove(threads[0].Id, out _); threads.RemoveAt(0); }
        }
    }

    /// <summary>The two ways the story can go on, once the model has written them (the life keeps them from then on).</summary>
    public static Sequel? Fetch(long id) => sequels.TryRemove(id, out var written) ? written : null;

    static void EmptyStories()
    {
        threads.Clear(); sequels.Clear(); threadsAsked.Clear(); endings.Clear();
    }

    const string SequelRules =
        "You continue tiny stories from a human life. You are given a short caption of something that happened earlier in this life and was left open. " +
        "Write what becomes of exactly this thing much later, twice: \"good\" is a pleasant, lucky or comforting way it ends, \"bad\" is an unpleasant, unlucky or painful way it ends. " +
        "Both must name the same thing again, so that the reader recognises the old story, and both must say something new: never repeat the old caption. " +
        "Style: like a note in a diary without a subject, present tense, 3 to 10 words. ";

    static readonly (string De, string En, string GoodDe, string GoodEn, string BadDe, string BadEn)[] sequelExamples =
    {
        ("Der Brief wird nicht gelesen", "The letter is not read",
         "Der alte Brief wird endlich geöffnet", "The old letter is finally opened", "Der ungelesene Brief geht beim Umzug verloren", "The unread letter gets lost in the move"),
        ("Ein Fahrrad verschwindet vom Hof", "A bicycle vanishes from the yard",
         "Das Fahrrad lehnt wieder am Zaun", "The bicycle leans against the fence again", "Das Fahrrad taucht nie wieder auf", "The bicycle never turns up again"),
        ("Die Nachbarin grüßt nicht zurück", "The neighbour does not greet back",
         "Die Nachbarin bringt Kuchen vorbei", "The neighbour brings cake over", "Die Nachbarin zieht ohne ein Wort weg", "The neighbour moves away without a word"),
    };

    static string SequelAsk(string de, string en, string where, int later) =>
        $"Earlier ({where}): de \"{de}\", en \"{en}\". Now, about {later} years later in the same life: how does it end?";

    static void WriteSequel(CancellationToken token)
    {
        Tale? thread;
        lock (gate) { thread = threads.Count > 0 ? threads[0] : null; if (thread != null) threads.RemoveAt(0); }
        if (thread == null) return;
        string where = thread.Group.Length > 1 && scenes.TryGetValue(thread.Group[..^1], out var scene) ? scene : "everyday life";
        var turns = new List<(string, string)> { ("system", SequelRules + Rules.Replace("Each one is about a different thing. ", "")) };
        // (The same two for a while, so that the engine need not read them again: see Steady.)
        foreach (var (e, later) in Steady("sequels", () => sequelExamples.OrderBy(_ => dice.Next()).Take(2).Select(e => (e, 5 + dice.Next(12))).ToArray()))
        {
            turns.Add(("user", SequelAsk(e.De, e.En, "everyday life", later)));
            turns.Add(("assistant", Json(w =>
            {
                w.WriteStartObject();
                w.WriteString("good_de", e.GoodDe); w.WriteString("good_en", e.GoodEn); w.WriteString("bad_de", e.BadDe); w.WriteString("bad_en", e.BadEn);
                w.WriteEndObject();
            })));
        }
        turns.Add(("user", SequelAsk(thread.Line.De, thread.Line.En, where, thread.Later)));
        string content = Converse(turns, SequelSchema, 140, token, .7);
        string? why;
        try
        {
            using var answer = JsonDocument.Parse(content);
            string Field(string name) => Clean(answer.RootElement.GetProperty(name).GetString() ?? "");
            string goodDe = Field("good_de"), goodEn = Field("good_en"), badDe = Field("bad_de"), badEn = Field("bad_en");
            why = AcceptSequel(thread, goodDe, goodEn, badDe, badEn);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            why = "no valid answer";
            Drop(content.Length > 60 ? content[..60] : content, why);
        }
        // A second try, then the story simply stays open for good.
        if (why != null && thread.Tries < 1) lock (gate) threads.Add(thread with { Tries = thread.Tries + 1 });
    }

    static readonly List<string> endings = new();   // every ending ever written in this collection, letters only (under "gate")

    /// <summary>Takes the two endings the model wrote for a story, or says why not. An ending must be new: not the
    /// old line, not a line of the catalogue or the collection, and not an ending this collection has had before.</summary>
    static string? AcceptSequel(Tale thread, string goodDe, string goodEn, string badDe, string badEn)
    {
        lock (gate)
        {
            ReadKnown();
            bool belief = thread.Group.StartsWith("Belief", StringComparison.Ordinal);
            string? why = Refuse(goodDe, goodEn, false, false, belief) ?? Refuse(badDe, badEn, false, false, belief)
                ?? (Plain(goodDe) == Plain(badDe) || Plain(goodEn) == Plain(badEn) || Plain(goodDe) == Plain(thread.Line.De) || Plain(badDe) == Plain(thread.Line.De)
                    || Plain(goodEn) == Plain(thread.Line.En) || Plain(badEn) == Plain(thread.Line.En) || Repeats("Sequel", goodDe, goodEn) || Repeats("Sequel", badDe, badEn) ? "repeats" : null);
            if (why != null) { Drop($"{goodDe} / {badDe} | {goodEn} / {badEn}", why); return why; }
            foreach (string text in new[] { goodDe, goodEn, badDe, badEn }) { known.Add(Plain(text)); endings.Add(Plain(text)); }
            while (endings.Count > 6000) endings.RemoveAt(0);
            // The thing of the old line is the thing of both endings: its drawing comes back with the story.
            if (thingOf.TryGetValue(thread.Line.En, out var thing)) { thingOf[goodEn] = thing; thingOf[badEn] = thing; }
            sequels[thread.Id] = new Sequel(new Txt(goodDe, goodEn) { Generated = true }, new Txt(badDe, badEn) { Generated = true });
            Noted(Txt.Both(en => en ? $"“{thread.Line.En}” … {goodEn} / {badEn}" : $"„{thread.Line.De}“ … {goodDe} / {badDe}"));
            return null;
        }
    }

    static void WriteEndings(Utf8JsonWriter w)
    {
        if (endings.Count == 0) return;
        w.WriteStartArray("endings"); foreach (string e in endings) w.WriteStringValue(e); w.WriteEndArray();
    }

    static void ReadEndings(JsonElement root)
    {
        if (!root.TryGetProperty("endings", out var list) || list.ValueKind != JsonValueKind.Array) return;
        foreach (var e in list.EnumerateArray())
            if (e.GetString() is { Length: > 0 } text) { endings.Add(text); known.Add(text); }
    }

    static readonly List<(long Id, Txt Line)> trialStories = new();   // "--ai-test … stories"

    /// <summary>"--ai-stories": without a model. Lives leave stories open and come back to them, the mindset of that
    /// time picks the ending, an unwritten story stays open, and all of it survives being written down.</summary>
    static bool StorySelfTest(Action<string> say)
    {
        bool fine = true;
        void Expect(bool ok, string what) { say($"{(ok ? "ok  " : "FAIL")} {what}"); fine &= ok; }
        // The model's part: every story asked for gets its two endings ("answer"), or none at all.
        void Live(Mind world, int steps, bool answer, Action<Reality>? each = null)
        {
            for (int k = 0; k < steps; k++)
            {
                world.Compute(.24 / 60 * 8); world.Spawn(8 / 60.0);
                if (answer)
                    lock (gate)
                    {
                        foreach (var t in threads) sequels[t.Id] = new(new Txt($"gut {t.Id}: {t.Line.De}", $"good {t.Id}: {t.Line.En}") { Generated = true }, new Txt($"schlecht {t.Id}: {t.Line.De}", $"bad {t.Id}: {t.Line.En}") { Generated = true });
                        threads.Clear();
                    }
                if (each != null) foreach (var life in world.Active) each(life);
            }
        }
        bool was = Enabled, wasEvery = everyLine;
        Enabled = false; everyLine = false;
        EmptyStories();

        var plain = new Mind(7);
        var ended = new List<Reality>();
        plain.Completed += ended.Add;
        plain.Awaken();
        bool opened = false;
        Live(plain, 30000, true, life => opened |= life.Open != null);
        Expect(!opened && ended.Count > 5 && ended.All(l => l.StoriesClosed == 0), $"without the local AI no story is left open ({ended.Count} lives)");

        everyLine = true;
        var world = new Mind(7) { RareChance = 0, WingShare = 0 };   // the plain course of things: no rare reality (see Rare.cs), no small decisions (see Wings.cs)
        ended = new List<Reality>();
        world.Completed += ended.Add;
        world.Awaken();
        var seen = new Dictionary<Reality, Reality.OpenStory>();
        int opens = 0, early = 0;
        Live(world, 120000, true, life =>
        {
            if (life.Open is { } o && (!seen.TryGetValue(life, out var before) || before != o)) { seen[life] = o; opens++; }
        });
        var closings = ended.SelectMany(l => l.Moments.Select((m, at) => (Life: l, Moment: m, At: at))).Where(c => c.Moment.Text.En.Contains("(open since cycle ")).ToList();
        int wrongEnd = closings.Count(c => c.Moment.Good != c.Moment.Text.En.StartsWith("good ", StringComparison.Ordinal));
        int wrongArc = closings.Count(c => c.Moment.StoryStart < 0 || c.Moment.StoryStart >= c.At || !c.Life.Moments[c.Moment.StoryStart].Text.En.EndsWith("(stays open)", StringComparison.Ordinal)
                                           || !c.Moment.Text.En.Contains(c.Life.Moments[c.Moment.StoryStart].Text.En.Replace(" (stays open)", "")));
        foreach (var c in closings) if (c.Moment.Time - c.Life.Moments[Math.Max(0, c.Moment.StoryStart)].Time < 6) early++;
        int leftOpen = ended.Count(l => l.Open != null), alien = ended.Count(l => l.Alien && (l.Open != null || l.StoriesClosed > 0));
        say($"with it: {ended.Count} lives left {opens} stories open, came back to {closings.Count}, {leftOpen} lives ended with one still open");
        Expect(opens > ended.Count / 2 && closings.Count > opens / 2, "lives leave stories open and come back to them");
        Expect(wrongEnd == 0 && closings.Any(c => c.Moment.Good) && closings.Any(c => !c.Moment.Good), "what happens then (good or bad) picks the ending");
        Expect(wrongArc == 0 && early == 0, "the ending names the old line, points back to it, and comes at least six cycles later");
        Expect(leftOpen > 0 && alien == 0 && ended.Sum(l => l.StoriesClosed) == closings.Count, "a life may end with its story open; alien realities have none");
        Expect(closings.Select(c => c.Moment.Text.En).Distinct().Count() == closings.Count, "no ending comes twice");

        // Nobody writes: the stories stay open, the lives go on all the same.
        EmptyStories();
        var silent = new Mind(9);
        var silentEnded = new List<Reality>();
        silent.Completed += silentEnded.Add;
        silent.Awaken();
        Live(silent, 40000, false);
        Expect(silentEnded.Count > 5 && silentEnded.All(l => l.StoriesClosed == 0) && silentEnded.Any(l => l.Open != null), $"an unwritten story stays open, the lives go on ({silentEnded.Count} ended)");
        lock (gate) Expect(threads.Count <= 24, "requests nobody waits for do not pile up");

        // Written down and read again: the same world, with its open stories (written and unwritten).
        static byte[] Write(Mind m)
        {
            using var stream = new MemoryStream();
            using (var w = new Utf8JsonWriter(stream)) m.Write(w);
            return stream.ToArray();
        }
        for (int k = 0; k < 400 && world.Active.Count(l => l.Open != null) < 2; k++) Live(world, 100, k % 2 == 0);
        byte[] first = Write(world);
        using (var doc = JsonDocument.Parse(first))
        {
            var again = Mind.Read(doc.RootElement, 11);
            int written = again.Active.Count(l => l.Open is { Good: not null }), unwritten = again.Active.Count(l => l.Open is { Good: null });
            Expect(first.AsSpan().SequenceEqual(Write(again)) && world.Active.Count(l => l.Open != null) == written + unwritten && written + unwritten > 0,
                $"a world read again has the same open stories ({written} written, {unwritten} not yet)");
            int before = again.Active.Sum(l => l.StoriesClosed);
            Live(again, 20000, true);
            Expect(again.Active.Sum(l => l.StoriesClosed) + ended.Count >= before, "and goes on living");
        }
        // What the model writes for a story is taken only if it is new.
        EmptyStories();
        var tale = new Tale(1, new Txt("Der Brief wird nicht gelesen", "The letter is not read"), "Youth-", 9);
        string? firstTime = AcceptSequel(tale, "Der alte Brief wird endlich geöffnet", "The old letter is finally opened", "Der ungelesene Brief geht verloren", "The unread letter gets lost");
        string? secondTime = AcceptSequel(tale with { Id = 2 }, "Der alte Brief wird endlich geöffnet", "The old letter is finally opened", "Der Brief verbrennt im Ofen", "The letter burns in the stove");
        string? oldLine = AcceptSequel(tale with { Id = 3 }, "Der Brief wird nicht gelesen", "The letter is not read", "Der Brief bleibt für immer zu", "The letter stays closed for good");
        string? sameTwice = AcceptSequel(tale with { Id = 4 }, "Der Brief kommt zurück", "The letter comes back", "Der Brief kommt zurück", "The letter comes back");
        Expect(firstTime == null && Fetch(1) != null && secondTime == "repeats" && sameTwice == "repeats" && Fetch(2) == null,
            "an ending is taken once: the same ending again, or the same for good and bad, is refused");
        using (var stream = new MemoryStream())
        {
            using (var w = new Utf8JsonWriter(stream)) { w.WriteStartObject(); lock (gate) WriteEndings(w); w.WriteEndObject(); }
            lock (gate) { EmptyStories(); known.Clear(); knownRead = false; }
            using var doc = JsonDocument.Parse(stream.ToArray());
            lock (gate) ReadEndings(doc.RootElement);
            string? afterReading = AcceptSequel(tale with { Id = 5 }, "Der alte Brief wird endlich geöffnet", "The old letter is finally opened", "Der Brief wird zu Asche", "The letter turns to ash");
            Expect(afterReading == "repeats" && oldLine == "repeats", "the collection remembers its endings when it is read again, and the old line is no ending");
        }
        lock (gate) { EmptyStories(); known.Clear(); wordsOf.Clear(); knownRead = false; }
        Enabled = was; everyLine = wasEvery;
        return fine;
    }

    static readonly string SequelSchema = Json(w =>
    {
        w.WriteStartObject(); w.WriteString("type", "object");
        w.WriteStartObject("properties");
        foreach (string field in new[] { "good_de", "good_en", "bad_de", "bad_en" })
        {
            w.WriteStartObject(field); w.WriteString("type", "string"); w.WriteNumber("minLength", 8); w.WriteNumber("maxLength", 90); w.WriteEndObject();
        }
        w.WriteEndObject();
        w.WriteStartArray("required"); foreach (string field in new[] { "good_de", "good_en", "bad_de", "bad_en" }) w.WriteStringValue(field); w.WriteEndArray();
        w.WriteBoolean("additionalProperties", false);
        w.WriteEndObject();
    });
}

partial class Reality
{
    /// <summary>Something that happened and was left open: the line, when it happened, from when on the life may come
    /// back to it, and (once the local AI has written them) the two ways it can end.</summary>
    public sealed class OpenStory
    {
        public Txt Line = new("", "");
        public string Group = "";
        public int Since, Due, Start;
        public Txt? Good, Bad;
    }

    /// <summary>The story this life has left open (one at a time), null: none.</summary>
    public OpenStory? Open { get; internal set; }
    /// <summary>How many open stories this life has come back to.</summary>
    public int StoriesClosed { get; internal set; }

    long StoryId(OpenStory o) => ((long)LifeId << 20) | (uint)o.Since;

    /// <summary>About every eighth line of the model opens a story, if none is open and enough of the life is left for it.</summary>
    const double OpenChance = .125;

    /// <summary>Something has just happened ("line", from the group of the catalogue "group"): perhaps it is left open.
    /// Returns the line as the log shows it.</summary>
    Txt PerhapsOpen(Txt line, string? group, Random r)
    {
        // Only a life that speaks in sentences leaves a story open: babble and first words have no story to go on with.
        if (Open != null || Alien || group == null || line.Early > 0 || SpeechStage < Ages.Sentences || !LocalAi.OpensNewStories || !LocalAi.Opens(line)) return line;
        if (Setting == Setting.Belief || Physics.Lifespan - SubjectiveTime < 10 || r.NextDouble() >= OpenChance) return line;
        int due = SubjectiveTime + r.Next(6, 19);
        Open = new OpenStory { Line = line, Group = group, Since = SubjectiveTime, Due = Math.Min(due, Physics.Lifespan - 2), Start = Moments.Count };
        LocalAi.AskSequel(StoryId(Open), line, group, Open.Due - Open.Since);
        return Txt.Both(en => en ? $"{line.En} (stays open)" : $"{line.De} (bleibt offen)") with { Motif = line.Motif, Generated = line.Generated };
    }

    /// <summary>Something good or bad is about to happen: if the open story is due and written, this is how it ends.</summary>
    (Txt Text, int Start)? Closing(bool good)
    {
        if (Open is not { } o) return null;
        if (o.Good == null)
        {
            if (LocalAi.Fetch(StoryId(o)) is { } written) (o.Good, o.Bad) = (written.Good, written.Bad);
            // A world that was closed before the model got to this story asks for it again.
            else if (LocalAi.OpensStories) LocalAi.AskSequel(StoryId(o), o.Line, o.Group, o.Due - o.Since);
        }
        if (SubjectiveTime < o.Due || o.Good == null || o.Bad == null) return null;
        var end = good ? o.Good : o.Bad;
        Open = null;
        StoriesClosed++;
        return (Txt.Both(en => en ? $"{end.En} (open since cycle {o.Since}: \"{o.Line.En}\")" : $"{end.De} (offen seit Zyklus {o.Since}: \"{o.Line.De}\")") with { Generated = true }, o.Start);
    }
}
