// The gift of the morning (an idea of Ada's): when you come back, the Mind tells in a few lines what happened
// meanwhile, with a drawing and one small story. It is a present, not a table of numbers: nothing is scored, nothing
// has to be done, a click puts it away. And it only tells what really happened.
//
// It comes on two occasions. When the app has run for a long while with nobody at the mouse (over night, say),
// the first movement of the mouse brings it. And, Windows only, with the local AI switched on: the world of a
// collection is kept like a saved game (see Worlds.cs), so at the next start it tells what happened there since the
// last look back. If too little happened it stays away and goes on gathering; once told, it begins anew, so the
// same look back never comes twice.
using System.Numerics;
using System.Text.Json;
using Raylib_cs;

namespace MindSim;

/// <summary>
/// Something worth telling from one life: a line, and for a story the line it ended with, so many cycles later.
/// A life that found its result leaves its strongest experience (no ending).
/// </summary>
sealed record Tale(Txt Reality, Txt Path, Txt Line, Txt? Ending, int Cycles, double Weight)
{
    public void Write(Utf8JsonWriter w, string name)
    {
        w.WriteStartObject(name);
        Saved.Text(w, "reality", Reality); Saved.Text(w, "path", Path); Saved.Text(w, "line", Line);
        if (Ending != null) Saved.Text(w, "ending", Ending);
        w.WriteNumber("cycles", Cycles); w.WriteNumber("weight", Math.Round(Weight, 3));
        w.WriteEndObject();
    }

    public static Tale Read(JsonElement e) =>
        new(Saved.Text(e.GetProperty("reality")), Saved.Text(e.GetProperty("path")), Saved.Text(e.GetProperty("line")),
            e.TryGetProperty("ending", out var ending) ? Saved.Text(ending) : null, e.GetProperty("cycles").GetInt32(), e.GetProperty("weight").GetDouble());
}

/// <summary>How far the open collection of the local AI is: drawings made, things drawn, the stages of speech and hand.</summary>
readonly record struct Marks(int Drawn, int Things, int Speech, int Hand)
{
    /// <summary>Null while the local AI is switched off (and always in the web version, which has none).</summary>
    public static Marks? Now()
    {
        if (!LocalAi.Enabled) return null;
        var (things, drawn) = LocalAi.SketchCount();
        return new(drawn, things, LocalAi.SpeechLevel(), LocalAi.SketchLevel());
    }
}

/// <summary>What happened in a world since a certain moment: a few counts, and the best to tell.</summary>
sealed class Journal
{
    public DateTime Since = DateTime.Now;
    /// <summary>How long the world has been running since then, in seconds (a pause does not count).</summary>
    public double Seconds;
    public int Lives, Own, Texts, Trades, Opened, Closed, Freed, Fulfilled;
    /// <summary>How far the collection was at that moment (null: the local AI was off).</summary>
    public Marks? From;
    public Tale? Story, Moment;

    /// <summary>Begins anew at this moment, or takes over what another journal holds.</summary>
    public void Begin(Marks? from, Journal? kept = null)
    {
        kept ??= new Journal { From = from };
        (Since, Seconds, From, Story, Moment) = (kept.Since, kept.Seconds, kept.From, kept.Story, kept.Moment);
        (Lives, Own, Texts, Trades) = (kept.Lives, kept.Own, kept.Texts, kept.Trades);
        (Opened, Closed, Freed, Fulfilled) = (kept.Opened, kept.Closed, kept.Freed, kept.Fulfilled);
    }

    /// <summary>Of the stories the longest and of the strongest experiences that of the richest life are kept.</summary>
    public void Offer(Tale tale)
    {
        if (tale.Ending != null) { if (Story == null || tale.Weight > Story.Weight) Story = tale; }
        else if (Moment == null || tale.Weight > Moment.Weight) Moment = tale;
    }

    /// <summary>The local AI was switched on or off, or its collection was emptied: what it learns counts from now on.</summary>
    public void Mark(Marks? now)
    {
        if (now == null || From == null || now.Value.Drawn < From.Value.Drawn) From = now;
    }

    public bool Empty => Lives + Texts + Trades + Opened + Closed + Freed + Fulfilled == 0 && Story == null && Moment == null;

    public void Write(Utf8JsonWriter w)
    {
        w.WriteStartObject();
        w.WriteString("since", Since.ToString("s", System.Globalization.CultureInfo.InvariantCulture));
        w.WriteNumber("seconds", Math.Round(Seconds));
        w.WriteStartArray("counts");
        foreach (int n in new[] { Lives, Own, Texts, Trades, Opened, Closed, Freed, Fulfilled }) w.WriteNumberValue(n);
        w.WriteEndArray();
        if (From is { } from)
        {
            w.WriteStartArray("from");
            foreach (int n in new[] { from.Drawn, from.Things, from.Speech, from.Hand }) w.WriteNumberValue(n);
            w.WriteEndArray();
        }
        Story?.Write(w, "story");
        Moment?.Write(w, "moment");
        w.WriteEndObject();
    }

    /// <summary>A journal that cannot be read is simply a new one.</summary>
    public static Journal Read(JsonElement e)
    {
        try
        {
            var j = new Journal { Seconds = e.GetProperty("seconds").GetDouble() };
            if (DateTime.TryParse(e.GetProperty("since").GetString(), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var since)) j.Since = since;
            var c = e.GetProperty("counts");
            (j.Lives, j.Own, j.Texts, j.Trades) = (c[0].GetInt32(), c[1].GetInt32(), c[2].GetInt32(), c[3].GetInt32());
            (j.Opened, j.Closed, j.Freed, j.Fulfilled) = (c[4].GetInt32(), c[5].GetInt32(), c[6].GetInt32(), c[7].GetInt32());
            if (e.TryGetProperty("from", out var f)) j.From = new Marks(f[0].GetInt32(), f[1].GetInt32(), f[2].GetInt32(), f[3].GetInt32());
            if (e.TryGetProperty("story", out var story)) j.Story = Tale.Read(story);
            if (e.TryGetProperty("moment", out var moment)) j.Moment = Tale.Read(moment);
            return j;
        }
        catch { return new Journal(); }
    }
}

/// <summary>Watches a Mind and writes what happens into the journals it was given.</summary>
sealed class Witness
{
    readonly Journal[] journals;
    readonly Dictionary<Reality, (int Moments, int Closed, int Open, bool Freed)> lived = new(ReferenceEqualityComparer.Instance);

    public Witness(Mind mind, params Journal[] journals)
    {
        this.journals = journals;
        // What the lives of a world that was kept had lived before is not news.
        foreach (var i in mind.Active) lived[i] = State(i);
        mind.Computed += Lived;
        mind.Completed += i =>
        {
            lived.Remove(i);
            Tale? core = !i.Alien && i.Moments.Count > 0
                ? new Tale(i.Name, i.LifePath, Plain(i.Moments[Math.Clamp(i.Peak, 0, i.Moments.Count - 1)].Text), null, 0, i.Insight) : null;
            Note(j => { j.Lives++; if (i.IsThis) j.Own++; if (core != null) j.Offer(core); });
        };
        mind.Aborted += i => lived.Remove(i);
        mind.Traded += (_, _, _, _) => Note(j => j.Trades++);
    }

    public void Note(Action<Journal> what) { foreach (var j in journals) what(j); }

    static (int Moments, int Closed, int Open, bool Freed) State(Reality i) => (i.Moments.Count, i.StoriesClosed, i.Open?.Since ?? -1, i.Freed);

    /// <summary>A reality has just lived through a cycle: what is new in it since the last look.</summary>
    void Lived(Reality i)
    {
        if (!lived.TryGetValue(i, out var was)) was = (0, 0, -1, false);
        var now = State(i);
        lived[i] = now;
        if (i.Alien) return;   // nobody can read what happens there
        var moments = i.Moments;
        for (int k = Math.Min(was.Moments, moments.Count); k < moments.Count; k++)
        {
            var m = moments[k];
            if (m.Origin is { } origin && origin.LifeId != i.LifeId && m.Wing == null && !m.Handed) Note(j => j.Fulfilled++);
            if (m.StoryStart < 0 || m.StoryStart >= k) continue;
            // A story has gone on: told from its very first part to this one.
            int first = m.StoryStart;
            for (int guard = 0; guard < 8 && moments[first].StoryStart is >= 0 and int earlier && earlier < first; guard++) first = earlier;
            var tale = new Tale(i.Name, i.LifePath, Plain(moments[first].Text), Plain(m.Text), Math.Max(1, m.Time - moments[first].Time),
                                (m.Text.Generated ? 1000 : 0) + m.Time - moments[first].Time + m.Strength);
            Note(j => j.Offer(tale));
        }
        if (now.Closed > was.Closed) Note(j => j.Closed += now.Closed - was.Closed);
        if (now.Open >= 0 && now.Open != was.Open) Note(j => j.Opened++);
        if (now.Freed && !was.Freed) Note(j => j.Freed++);
    }

    static readonly string[] Notes =
    {
        " (bleibt offen)", " (stays open)", " (offen seit Zyklus ", " (open since cycle ", " (Vorahnung war: ", " (the premonition was: ",
        " (lange vorher geahnt, ", " (foreseen long ago, ",
    };

    /// <summary>A line as it happened, without what the log adds in brackets (stays open, the premonition was …).</summary>
    public static Txt Plain(Txt text)
    {
        static string Cut(string s)
        {
            foreach (string note in Notes)
                if (s.IndexOf(note, StringComparison.Ordinal) is > 0 and int at) s = s[..at];
            return s.Trim();
        }
        return new Txt(Cut(text.De), Cut(text.En)) { Motif = text.Motif, Generated = text.Generated };
    }
}

/// <summary>The look back as it is shown: a few lines, perhaps a drawing, perhaps a story. Both languages, so it follows the language button.</summary>
sealed record Gift(bool Away, IReadOnlyList<Txt> Lines, Tale? Tale, (string Thing, LocalAi.Drawing Drawing)? Drawing)
{
    public const int MostLines = 4;

    /// <summary>One line alone is no present: there has to be something to tell, and a second thing beside it.</summary>
    public bool Worth => Lines.Count > 0 && Lines.Count + (Tale != null ? 1 : 0) + (Drawing != null ? 1 : 0) >= 2;

    public Txt Heading => Away ? new("Während du fort warst …", "While you were away …") : new("Was zuletzt geschah …", "What happened lately …");

    static Txt Count(int n, string oneDe, string manyDe, string oneEn, string manyEn) =>
        n == 1 ? new(oneDe, oneEn) : new(manyDe.Replace("{n}", n.ToString()), manyEn.Replace("{n}", n.ToString()));

    /// <summary>
    /// What a journal has to tell. "now": how far the collection is at this moment, "stillOpen": the stories that are
    /// open in the running lives, "finest": the drawing to show (see LocalAi.Finest).
    /// </summary>
    public static Gift Of(Journal j, Marks? now, int stillOpen, bool away, (string, LocalAi.Drawing)? finest = null)
    {
        var lines = new List<Txt>();
        if (j.Lives > 0 && j.Lives == j.Own)
            lines.Add(new("Deine eigene Realität hat ihr Ergebnis gefunden und neu begonnen.", "Your own reality has found its result and begun anew."));
        else if (j.Lives > 0)
        {
            var found = Count(j.Lives, "Ein Leben hat sein Ergebnis gefunden", "{n} Leben haben ihr Ergebnis gefunden", "One life has found its result", "{n} lives have found their result");
            lines.Add(j.Own > 0 ? new(found.De + ", darunter dein eigenes.", found.En + ", your own among them.") : new(found.De + ".", found.En + "."));
        }

        // What the local AI has learned and made, as far as the marks of the collection tell.
        bool spoke = false;
        Txt? steadier = null;
        if (now is { } to && j.From is { } from)
        {
            if (to.Speech > from.Speech && to.Speech < LocalAi.SpeechStages.Length)
            {
                spoke = true;
                Txt a = LocalAi.SpeechStages[Math.Clamp(from.Speech, 0, to.Speech)], b = LocalAi.SpeechStages[to.Speech];
                lines.Add(new($"Die Realitäten haben sprechen geübt. Vorher: {a.De}. Jetzt: {b.De}.", $"The realities have practised speaking. Before: {a.En}. Now: {b.En}."));
            }
            int drawn = to.Drawn - from.Drawn, things = Math.Clamp(to.Things - from.Things, 0, Math.Max(0, drawn));
            if (drawn > 0)
            {
                var made = Count(drawn, "Eine neue Zeichnung ist entstanden", "{n} neue Zeichnungen sind entstanden", "One new drawing has been made", "{n} new drawings have been made");
                var first = things == 0 ? new Txt(".", ".") : Count(things, ", ein Ding zum ersten Mal.", ", {n} Dinge zum ersten Mal.", ", one thing for the first time.", ", {n} things for the first time.");
                lines.Add(new(made.De + first.De, made.En + first.En));
            }
            if (to.Hand > from.Hand && to.Hand < LocalAi.SketchStages.Length)
            {
                Txt a = LocalAi.SketchStages[Math.Clamp(from.Hand, 0, to.Hand)], b = LocalAi.SketchStages[to.Hand];
                steadier = new($"Die Zeichenhand ist sicherer geworden. Vorher: {a.De}. Jetzt: {b.De}.", $"The drawing hand has grown steadier. Before: {a.En}. Now: {b.En}.");
            }
        }
        if (j.Closed > 0)
            lines.Add(Count(j.Closed, "Eine offene Geschichte hat ihr Ende gefunden.", "{n} offene Geschichten haben ihr Ende gefunden.",
                                      "An open story has found its ending.", "{n} open stories have found their ending."));
        if (Math.Min(j.Opened, stillOpen) is > 0 and int open)
            lines.Add(Count(open, "Eine Geschichte ist offen geblieben.", "{n} Geschichten sind offen geblieben.", "One story has been left open.", "{n} stories have been left open."));
        if (j.Trades > 0)
            lines.Add(Count(j.Trades, "Zwei Realitäten haben einander Zeichnungen weitergegeben.", "{n}-mal haben zwei Realitäten einander Zeichnungen weitergegeben.",
                                      "Two realities have passed drawings on to each other.", "{n} times, two realities have passed drawings on to each other."));
        if (j.Fulfilled > 0)
            lines.Add(Count(j.Fulfilled, "Eine Vorahnung aus einer anderen Realität hat sich erfüllt.", "{n} Vorahnungen aus anderen Realitäten haben sich erfüllt.",
                                         "A premonition from another reality has come true.", "{n} premonitions from other realities have come true."));
        if (steadier != null) lines.Add(steadier);
        if (j.Freed > 0)
            lines.Add(Count(j.Freed, "Ein Leben hat die eine Frage losgelassen und sieht sich um.", "{n} Leben haben die eine Frage losgelassen.",
                                     "One life has let go of the one question and looks around.", "{n} lives have let go of the one question."));
        if (j.Texts > 0 && !spoke && now != null)
            lines.Add(Count(j.Texts, "Eine neue Zeile ist geschrieben worden.", "{n} neue Zeilen sind geschrieben worden.", "One new line has been written.", "{n} new lines have been written."));
        // A few sentences, not a table: the first four, in this order.
        if (lines.Count > MostLines) lines.RemoveRange(MostLines, lines.Count - MostLines);
        return new Gift(away, lines, j.Story ?? j.Moment, finest);
    }

    /// <summary>"--gift-test": the look back without a window. A Mind lives for a while, the journal is kept and read again, and what it tells is checked.</summary>
    public static int SelfTest()
    {
        int failed = 0;
        void Expect(bool ok, string what) { Console.WriteLine((ok ? "ok    " : "FAILED ") + what); if (!ok) failed++; }

        var mind = new Mind(7);
        var journal = new Journal();
        var witness = new Witness(mind, journal);
        mind.Awaken();
        for (int step = 0; step < 40_000 && mind.CompletedCount < 30; step++) { mind.Compute(.5); mind.Spawn(.5); }
        Expect(journal.Lives == mind.CompletedCount && journal.Lives >= 30, $"every life that found its result is counted ({journal.Lives})");
        Expect(journal.Moment is { Ending: null } && journal.Moment.Line.De.Length > 0, "the strongest experience of a finished life is kept");
        Expect(journal.Story is { Ending: not null, Cycles: > 0 }, "a story of several parts is kept from its first part to its last");
        Expect(journal.Fulfilled > 0, $"premonitions from other realities that came true are counted ({journal.Fulfilled})");
        foreach (var tale in new[] { journal.Story, journal.Moment })
            Expect(tale != null && !new[] { tale.Line, tale.Ending ?? tale.Line }.Any(t => t.De.Contains(" (") || t.En.Contains(" (") || Cryptic.Ensure(t) == t), "what is told is a plain line that can be read");

        byte[] Bytes(Journal j)
        {
            using var stream = new MemoryStream();
            using (var w = new Utf8JsonWriter(stream)) j.Write(w);
            return stream.ToArray();
        }
        journal.From = new Marks(12, 5, 1, 0);
        journal.Seconds = 4321; journal.Texts = 40; journal.Trades = 3; journal.Opened = 2; journal.Closed = 1; journal.Freed = 1;
        byte[] written = Bytes(journal);
        using (var doc = JsonDocument.Parse(written))
            Expect(Bytes(Journal.Read(doc.RootElement)).AsSpan().SequenceEqual(written), "a journal written down and read again is the same");
        using (var doc = JsonDocument.Parse("{\"seconds\":\"?\"}"))
            Expect(Journal.Read(doc.RootElement).Empty, "a journal that cannot be read is a new one");

        var plain = Witness.Plain(new("Der Schlüssel passt (offen seit Zyklus 12: \"Ein Schlüssel liegt im Gras (bleibt offen)\")", "The key fits (open since cycle 12: \"A key lies in the grass (stays open)\")"));
        Expect(plain.De == "Der Schlüssel passt" && plain.En == "The key fits", "what the log adds in brackets is left out");

        Expect(!Of(new Journal(), null, 0, false).Worth, "nothing happened: no look back");
        Expect(!Of(new Journal { Texts = 9 }, new Marks(0, 0, 0, 0), 0, false).Worth, "one line alone is no look back");
        var small = Of(new Journal { Lives = 1, Fulfilled = 1 }, null, 0, true);
        Expect(small.Worth && small.Lines[0].De.StartsWith("Ein Leben hat") && small.Lines[0].En.StartsWith("One life has") && small.Heading.En.Contains("away"), "one of a kind is told in the singular");
        var own = Of(new Journal { Lives = 3, Own = 1 }, null, 0, false);
        Expect(own.Lines.Count == 1 && own.Lines[0].De == "3 Leben haben ihr Ergebnis gefunden, darunter dein eigenes." && own.Lines[0].En == "3 lives have found their result, your own among them.", "your own life is named among the others");
        Expect(Of(new Journal { Lives = 1, Own = 1, Fulfilled = 2 }, null, 0, false).Lines[0].De.StartsWith("Deine eigene Realität"), "and alone if it was the only one");
        var full = Of(journal, new Marks(40, 11, 2, 1), 1, false);
        Expect(full.Worth && full.Lines.Count == MostLines && full.Tale == journal.Story, "a full journal tells its four best lines and the story");
        Expect(full.Lines.Any(l => l.De.Contains("Vorher: Gebrabbel. Jetzt: erste Worte.") && l.En.Contains("Before: babble. Now: first words.")), "a step in learning to speak is told with both stages");
        Expect(full.Lines.Any(l => l.De.StartsWith("28 neue Zeichnungen sind entstanden, 6 Dinge zum ersten Mal.")), "new drawings and new things are counted from the marks");
        Expect(Of(journal, null, 1, false).Lines.All(l => !l.De.Contains("neue Zeichnung") && !l.De.Contains("Zeile") && !l.De.Contains("Vorher")), "with the local AI off nothing is told of what it writes, draws and learns");
        var every = new Journal { Lives = 5, Own = 2, Texts = 7, Trades = 2, Opened = 3, Closed = 2, Freed = 2, Fulfilled = 2, From = new Marks(0, 0, 0, 0) };
        var all = new List<Txt>();
        for (int k = 0; k < 2; k++)
        {
            var one = k == 0 ? every : new Journal { Lives = 2, Own = 1, Texts = 1, Trades = 1, Opened = 1, Closed = 1, Freed = 1, Fulfilled = 1, From = new Marks(0, 0, 0, 0) };
            foreach (var to in new[] { new Marks(3, 2, 3, 2), new Marks(1, 1, 0, 0) })
                for (int cut = 0; cut < 8; cut++)
                {
                    // Leave out one kind after the other, so that every line is seen in spite of the limit of four.
                    var part = new Journal { Lives = one.Lives, Own = one.Own, Texts = one.Texts, Trades = one.Trades, Opened = one.Opened, Closed = one.Closed, Freed = one.Freed, Fulfilled = one.Fulfilled, From = one.From };
                    if (cut % 4 == 1) part.Lives = part.Own = 0;
                    if (cut % 4 == 2) part.Closed = part.Opened = 0;
                    if (cut % 4 == 3) { part.Lives = part.Own = part.Closed = part.Opened = part.Trades = part.Fulfilled = 0; }
                    if (cut == 2) part.From = to;   // nothing learned or drawn: the lines further down get their turn
                    if (cut == 3) part.From = to with { Hand = 0 };
                    all.AddRange(Of(part, cut < 4 ? to : null, 2, false).Lines);
                }
        }
        var texts = all.SelectMany(l => new[] { l.De, l.En }).Distinct().ToList();
        Expect(texts.Count >= 24 && texts.All(t => !t.Contains("Selbst") && !t.Contains(" self") && !t.Contains("{n}") && t.EndsWith('.')), $"every line is a whole sentence within the word rules ({texts.Count} lines)");
        foreach (string t in texts.OrderBy(t => t, StringComparer.Ordinal)) Console.WriteLine("      " + t);
        Console.WriteLine(failed == 0 ? "gift: all checks passed" : $"gift: {failed} checks FAILED");
        return failed == 0 ? 0 : 1;
    }
}

partial class View
{
    readonly Journal sinceGift = new(), sinceSeen = new();   // since the last look back (kept with the world) · since you last moved the mouse
    Witness? witness;
    Gift? gift;                 // what the card shows (it keeps it while it fades out)
    bool giftOpen, giftOnPress;
    float giftFade, giftWait;
    enum GiftCall { None, Start, Away }
    GiftCall giftCall;
    bool giftsAllowed;          // never in pictures for checking or in measuring runs
    Marks? marksNow;
    double marksAt = -100;

    /// <summary>
    /// So long nobody has to have touched the mouse before the look back comes at the first movement, and so long the
    /// world has to have been running since the last one (in seconds). "MINDSIM_GIFT=40" shortens both for a trial:
    /// away after 40 seconds, and 20 seconds of running are enough.
    /// </summary>
    static readonly double GiftAway = double.TryParse(Environment.GetEnvironmentVariable("MINDSIM_GIFT"), System.Globalization.CultureInfo.InvariantCulture, out double trial) && trial > 0 ? trial : 30 * 60;
    static readonly double GiftRun = GiftAway < 30 * 60 ? GiftAway / 2 : 10 * 60;

    /// <summary>A new Mind (or the one of a kept world) is watched from now on.</summary>
    void WatchMind() => witness = new Witness(mind, sinceGift, sinceSeen);

    /// <summary>A world begins or comes back: its journal (a new one unless it was kept with it), and nobody has been away from it yet.</summary>
    void NewJournals(Journal? kept = null)
    {
        var now = Marks.Now();
        sinceGift.Begin(now, kept);
        sinceSeen.Begin(now);
        giftCall = GiftCall.None;
    }

    /// <summary>Once a frame: the journals count the time the world runs and the lines the local AI writes.</summary>
    void KeepGift(int newTexts)
    {
        float dt = Math.Min(Raylib.GetFrameTime(), .1f);
        if (IntroDone && !paused) { sinceGift.Seconds += dt; sinceSeen.Seconds += dt; }
        if (newTexts > 0) witness?.Note(j => j.Texts += newTexts);
        // How far the collection is, looked up only now and then (the writer may be holding it at this very moment).
        if (Raylib.GetTime() - marksAt > 5)
        {
            marksAt = Raylib.GetTime();
            marksNow = Marks.Now();
            sinceGift.Mark(marksNow); sinceSeen.Mark(marksNow);
        }
        if (giftCall == GiftCall.None || !giftsAllowed || !IntroDone || giftOpen || theses || proof || bookOpen || help || ai || inMemory || memoryFade > 0) return;
        if ((giftWait -= dt) > 0) return;
        bool away = giftCall == GiftCall.Away;
        giftCall = GiftCall.None;
        var journal = away ? sinceSeen : sinceGift;
        if (journal.Seconds < GiftRun) return;
        var made = Compose(journal, away);
        if (!made.Worth) return;
        gift = made;
        giftOpen = true;
        audio.Play(Sfx.Chime, .5f);
        // Told once: both journals begin anew, and the world is kept at once so that it is not told again.
        NewJournals();
        if (WorldKept) SaveWorld(later: true);
    }

    Gift Compose(Journal journal, bool away)
    {
        var now = Marks.Now();
        var finest = now != null && journal.From is { } from && LocalAi.Sketching ? LocalAi.Finest(from.Drawn) : null;
        return Gift.Of(journal, now, mind.Active.Count(i => i.Open != null), away, finest);
    }

    /// <summary>The mouse moved or clicked after "idle" seconds of rest: you are here, or you have just come back.</summary>
    void GiftActivity(double idle)
    {
        if (giftsAllowed && IntroDone && idle >= GiftAway && giftCall == GiftCall.None) { giftCall = GiftCall.Away; giftWait = .5f; }
        else if (giftCall != GiftCall.Away) sinceSeen.Begin(marksNow);
    }

    /// <summary>The world of the open collection has just come back at the start of the app: perhaps there is something to tell.</summary>
    void GiftAtStart()
    {
        if (!giftsAllowed) return;
        giftCall = GiftCall.Start;
        giftWait = 2.2f;   // first the world is there, then the card
    }

    void DrawGift(int viewWidth)
    {
        if (gift is not { } g) return;
        float w = MathF.Min(540, viewWidth - 2 * Margin), pad = 28, inner = w - 2 * pad;
        var lines = g.Lines.Select(l => Wrap(l, 16, inner)).ToList();
        // The picture: the finest new drawing of the collection, or else the symbol of the story that is told.
        (int[][] Paths, Color Ink, string? Caption)? picture = null;
        if (g.Drawing is var (thing, drawing))
            picture = (drawing.Paths, drawing.Copied ? new Color(255, 220, 155, 255) : new Color(155, 205, 255, 255),
                       L($"Die schönste neue Zeichnung: {thing}", $"The finest new drawing: {thing}"));
        else if (g.Tale is { } told && Picture(false, new Moment(0, told.Ending ?? told.Line, 1, true)) is { } symbol && symbol != blank)
            picture = (symbol.Paths, new Color(190, 232, 236, 255), null);
        const float Sheet = 92;
        var first = g.Tale is { } t1 ? Wrap(L($"„{t1.Line.De}“", $"“{t1.Line.En}”"), 16, inner, 3) : new List<string>();
        var last = g.Tale?.Ending is { } e1 ? Wrap(L($"„{e1.De}“", $"“{e1.En}”"), 16, inner, 3) : new List<string>();
        float h = 20 + 22 + 40 + lines.Sum(l => l.Count * 22 + 7)
                + (picture != null ? 6 + Sheet + 14 + (picture.Value.Caption != null ? 26 : 0) : 0)
                + (g.Tale != null ? 12 + 26 + first.Count * 22 + (last.Count > 0 ? 24 + last.Count * 22 : 0) + 26 : 0)
                + 18 + 20 + 18;
        float hx = (viewWidth - w) / 2, hy = MathF.Max(Margin, (LogicalHeight - h) / 2);
        Raylib.DrawRectangle(0, 0, LogicalWidth, LogicalHeight, Alpha(Ink, .32f * drawFade));
        uiAreasNew.Add(new Rectangle(0, 0, LogicalWidth, LogicalHeight));
        Panel(hx, hy, w, h, HelpSeeThrough);
        float x = hx + pad, y = hy + 20;
        Text(Caps(L("Das Geschenk des Morgens", "The gift of the morning")), x, y, 13, Gold);
        y += 22;
        Text(g.Heading, x, y, 22, Ivory);
        y += 40;
        foreach (var wrapped in lines)
        {
            foreach (string line in wrapped) { Text(line, x, y, 16, Ivory); y += 22; }
            y += 7;
        }

        void Sketch()
        {
            if (picture is not var (paths, ink, caption)) return;
            y += 6;
            var center = new Vector2(hx + w / 2, y + Sheet / 2);
            float unit = Sheet / 20f;
            Raylib.DrawCircleV(center, Sheet * .62f, Faded(new Color(60, 110, 150, 26)));
            foreach (var path in paths)
            {
                for (int k = 2; k + 1 < path.Length; k += 2)
                    Raylib.DrawLineEx(center + new Vector2(path[k - 2], -path[k - 1]) * unit, center + new Vector2(path[k], -path[k + 1]) * unit, 2, Faded(ink));
                if (path.Length == 2) Raylib.DrawCircleV(center + new Vector2(path[0], -path[1]) * unit, 2.6f, Faded(ink));
            }
            y += Sheet + 14;
            if (caption == null) return;
            caption = Shorten(caption, 13, inner);
            Text(caption, hx + (w - TextWidth(caption, 13)) / 2, y - 6, 13, Gray);
            y += 26;
        }

        Sketch();
        if (g.Tale is { } tale)
        {
            y += 12;
            Text(L("Und irgendwo …", "And somewhere …"), x, y, 16, Aqua);
            y += 26;
            foreach (string line in first) { Text(line, x, y, 16, Ivory); y += 22; }
            if (last.Count > 0)
            {
                Text(tale.Cycles == 1 ? L("Einen Zyklus später:", "One cycle later:") : L($"{tale.Cycles} Zyklen später:", $"{tale.Cycles} cycles later:"), x, y + 3, 14, Gray);
                y += 24;
                foreach (string line in last) { Text(line, x, y, 16, Ivory); y += 22; }
            }
            string who = $"{tale.Reality} · {tale.Path}" + (tale.Ending == null ? L(" · das stärkste Erlebnis dieses Lebens", " · the strongest experience of this life") : "");
            Text(Shorten(who, 13, inner), x, y + 4, 13, Gray);
            y += 26;
        }
        y += 18;
        Text(L("Ein Klick irgendwo schließt den Rückblick.", "Click anywhere to close this look back."), x, y, 14, Blue);
        if (Raylib.CheckCollisionPointRec(Mouse, new Rectangle(hx, hy, w, h))) pointerHand = true;
        if (!inputOff && Raylib.IsMouseButtonReleased(MouseButton.Left) && giftOnPress) giftOpen = false;
    }

    /// <summary>
    /// Only for the preview images "gift", "gift-away" and "gift-ai": the card as it looks. The first two tell what
    /// really happened while the picture was prepared. "gift-ai" is made up, to show the lines the local AI adds
    /// (it takes its drawing from the sketchbook of the collection in the folder of the local AI, if there is one).
    /// </summary>
    void PreviewGift(string focus)
    {
        if (focus == "gift-ai")
        {
            var made = new Journal { From = new Marks(0, 0, 1, 0), Lives = 23, Trades = 2, Opened = 3, Closed = 2, Fulfilled = 4 };
            made.Offer(new Tale(new("Realität 14", "Reality 14"), new("Leuchtturmwärterin", "Lighthouse keeper"),
                new("Im Sand liegt ein verlorenes Kuscheltier", "A lost cuddly toy lies in the sand") { Generated = true },
                new("Das Kuscheltier findet zu seinem Kind zurück", "The cuddly toy finds its way back to its child") { Generated = true }, 14, 1));
            var (things, drawn) = LocalAi.SketchCount();
            gift = Gift.Of(made, new Marks(Math.Max(drawn, 14), Math.Max(things, 9), 2, 1), 1, false, LocalAi.Finest(0));
        }
        else gift = Compose(sinceGift, focus == "gift-away");
        Console.WriteLine($"gift: {gift.Lines.Count} lines, tale {(gift.Tale == null ? "none" : gift.Tale.Ending == null ? "moment" : "story")}, drawing {gift.Drawing?.Thing ?? "none"}, worth telling: {gift.Worth}");
        giftOpen = true;
        selected = null;
    }
}
