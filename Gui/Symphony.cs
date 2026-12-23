// The symphony of the Mind (an idea of Ada's): every reality that finds its result leaves a few characteristic tones,
// the three notes of its own voice, coloured by how its life went. Out of them a piece of music grows that is the
// Mind's alone. It is made of movements: the first ones are short, later ones gather the tones of ever more lives, so
// the piece keeps developing over days and weeks. A movement keeps the tones of four of its lives: the first one, the
// one with the deepest insight, the one that ended darkest, and the last one. In the Afterglow the whole musical
// history can be listened to (see SymphonyView.cs). Nothing is scored; a dark life sounds as much as a bright one,
// only lower. The book keeps the piece (the part "symphony"). Shared with the web version (js/symphony.js).
using System.Globalization;
using System.Text.Json;

namespace MindSim;

/// <summary>The tones a life left: its voice, how it ended (mindset −1 to 1), its insight and length, and whose they are.</summary>
sealed record Tones(int Life, int Voice, float Mood, float Insight, int Cycles, Txt? Who, Txt? Path);

sealed class Movement
{
    public int Lives;
    public double MoodSum;
    public DateTime From, To;
    public Tones? First, High, Deep, Last;
    /// <summary>The average mindset its lives ended with: below −0.1 it sounds in minor.</summary>
    public float Mood => Lives > 0 ? (float)(MoodSum / Lives) : 0;
    /// <summary>The tones that sound, in their order: each life only once.</summary>
    public List<Tones> Motifs
    {
        get
        {
            var list = new List<Tones>();
            foreach (var m in new[] { First, High, Deep, Last })
                if (m != null && !list.Any(x => x.Life == m.Life && x.Cycles == m.Cycles && x.Voice == m.Voice)) list.Add(m);
            return list;
        }
    }
}

static class Symphony
{
    /// <summary>The five tones a voice is made of (semitones around the key note), as in Audio.cs.</summary>
    public static readonly int[] Scale = { -5, -3, -1, 2, 4 };
    public const int Most = 1000;
    /// <summary>A life that ended below this mindset sounds an octave lower and slower; above the opposite, its last tone rises.</summary>
    public const float Dark = -.33f, Bright = .33f;

    /// <summary>So many lives the movement with this number (from 0) gathers: 6, 9, 14, 20, 30 … and 500 at most.</summary>
    public static int Length(int number) => (int)Math.Min(500, Math.Round(6 * Math.Pow(1.5, Math.Min(number, 40))));

    /// <summary>The three tones of a voice (places in the scale), the same a star plays in the Afterglow.</summary>
    public static int[] Notes(int voice)
    {
        int a = voice % 5, b = (a + 1 + voice / 5 % 4) % 5, c = (b + 1 + voice / 20) % 5;
        return new[] { a, b, c };
    }

    /// <summary>How fast the tone with this number (0 to 2) of a motif is played, 1 being the key note.</summary>
    public static float Pitch(Tones m, int step)
    {
        int semitones = Scale[Notes(m.Voice)[step]] + (m.Mood < Dark ? -12 : 0) + (m.Mood > Bright && step == 2 ? 12 : 0);
        return MathF.Pow(2, semitones / 12f);
    }
}

sealed partial class Book
{
    readonly List<Movement> movements = new();
    Movement? openMovement;

    /// <summary>The movements that are complete, oldest first.</summary>
    public IReadOnlyList<Movement> Movements => movements;
    /// <summary>The movement that is still gathering tones, or null.</summary>
    public Movement? OpenMovement => openMovement;
    /// <summary>All there is to hear: the complete movements and the one that is growing.</summary>
    public List<Movement> Piece => openMovement is { Lives: > 0 } open ? movements.Append(open).ToList() : movements.ToList();

    /// <summary>A life has found its result: it leaves its tones. Returns the movement if it is complete with them.</summary>
    public Movement? LeaveTones(Reality i)
    {
        var now = DateTime.Now;
        var m = new Tones(i.LifeId, i.Voice, (float)Math.Round(Math.Clamp(i.Mindset, -1, 1), 2), (float)Math.Round(Math.Max(0, i.Insight), 1), i.SubjectiveTime,
            i.Name, i.IsThis || i.Alien ? null : i.LifePath);
        var open = openMovement ??= new Movement { From = now };
        open.Lives++;
        open.MoodSum += m.Mood;
        open.To = now;
        open.First ??= m;
        if (open.High == null || m.Insight > open.High.Insight) open.High = m;
        if (open.Deep == null || m.Mood < open.Deep.Mood) open.Deep = m;
        open.Last = m;
        Changes++;
        if (open.Lives < Symphony.Length(movements.Count)) return null;
        movements.Add(open);
        // The piece stays a piece: after very long, the oldest movement but the first makes room.
        if (movements.Count > Symphony.Most) movements.RemoveAt(1);
        openMovement = null;
        return open;
    }

    void WriteSymphony(Utf8JsonWriter w)
    {
        if (movements.Count == 0 && openMovement == null) return;
        void Kept(string name, Tones? m)
        {
            if (m == null) return;
            w.WriteStartObject(name);
            w.WriteNumber("life", m.Life); w.WriteNumber("voice", m.Voice); w.WriteNumber("mood", Math.Round(m.Mood, 2)); w.WriteNumber("insight", Math.Round(m.Insight, 1)); w.WriteNumber("cycles", m.Cycles);
            if (m.Who != null) Saved.Text(w, "who", m.Who);
            if (m.Path != null) Saved.Text(w, "path", m.Path);
            w.WriteEndObject();
        }
        void One(Movement m)
        {
            w.WriteNumber("lives", m.Lives); w.WriteNumber("mood", Math.Round(m.Mood, 3)); w.WriteString("from", Stamp(m.From)); w.WriteString("to", Stamp(m.To));
            Kept("first", m.First); Kept("high", m.High); Kept("deep", m.Deep); Kept("last", m.Last);
        }
        w.WriteStartObject("symphony");
        w.WriteStartArray("movements");
        foreach (var m in movements) { w.WriteStartObject(); One(m); w.WriteEndObject(); }
        w.WriteEndArray();
        if (openMovement is { Lives: > 0 } open) { w.WriteStartObject("open"); One(open); w.WriteEndObject(); }
        w.WriteEndObject();
    }

    bool ReadSymphony(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object) return true;
        Txt? Text(JsonElement e, string name) => e.TryGetProperty(name, out var t) && t.ValueKind == JsonValueKind.Array && t.GetArrayLength() >= 2 ? Saved.Text(t) : null;
        float Number(JsonElement e, string name, float low, float high) => e.TryGetProperty(name, out var n) && n.TryGetDouble(out double d) && !double.IsNaN(d) ? (float)Math.Clamp(d, low, high) : 0;
        Tones? Kept(JsonElement e, string name) =>
            e.TryGetProperty(name, out var t) && t.ValueKind == JsonValueKind.Object && t.TryGetProperty("voice", out var voice) && voice.TryGetInt32(out int v)
                ? new Tones((int)Number(t, "life", 0, int.MaxValue), Math.Clamp(v, 0, 9999), Number(t, "mood", -1, 1), Number(t, "insight", 0, 1e6f), (int)Number(t, "cycles", 0, 1e6f), Text(t, "who"), Text(t, "path"))
                : null;
        Movement? One(JsonElement e)
        {
            if (e.ValueKind != JsonValueKind.Object) return null;
            int lives = (int)Number(e, "lives", 0, 1e7f);
            var m = new Movement { Lives = lives, MoodSum = Number(e, "mood", -1, 1) * (double)lives, From = Stamp(e, "from"), To = Stamp(e, "to"),
                First = Kept(e, "first"), High = Kept(e, "high"), Deep = Kept(e, "deep"), Last = Kept(e, "last") };
            return lives > 0 && m.Motifs.Count > 0 ? m : null;
        }
        if (value.TryGetProperty("movements", out var all) && all.ValueKind == JsonValueKind.Array)
            foreach (var e in all.EnumerateArray())
                if (movements.Count < Symphony.Most && One(e) is { } m) movements.Add(m);
        if (value.TryGetProperty("open", out var open)) openMovement = One(open);
        return true;
    }

    internal static string[] SymphonyTest()
    {
        var wrong = new List<string>();
        void Expect(bool ok, string what) { if (!ok) wrong.Add(what); }
        Expect(Symphony.Length(0) == 6 && Symphony.Length(1) == 9 && Symphony.Length(4) == 30 && Symphony.Length(30) == 500, "the movements grow from 6 lives to 500");
        Expect(Enumerable.Range(0, 80).All(v => Symphony.Notes(v) is { Length: 3 } n && n.All(k => k is >= 0 and < 5) && n[0] != n[1] && n[1] != n[2]), "every voice has three tones of the scale, no tone twice in a row");
        var mind = new Mind(9); mind.Awaken();
        var book = new Book();
        var scout = new Scout(mind, book);
        var composed = new List<long>();
        scout.Composed = (_, _) => composed.Add(book.Lives);
        for (int k = 0; k < 40_000_000 && book.Movements.Count < 3; k++) { mind.Compute(.5); mind.Spawn(.5); scout.Look(); }
        Expect(book.Movements.Count == 3 && book.Movements[0].Lives == 6 && book.Movements[1].Lives == 9 && book.Movements[2].Lives == 14, "three movements are complete after 6, 9 and 14 lives");
        Expect(composed.Count == 3 && composed[0] == 6 && composed[1] == 15 && composed[2] == 29, "the view hears of each of them when it is complete");
        Expect(book.Has("tune.first"), "the book has its star for the first movement");
        foreach (var m in book.Movements)
        {
            var tones = m.Motifs;
            Expect(tones.Count is >= 1 and <= 4 && m.First != null && m.Last != null && m.High != null && m.Deep != null, "a movement keeps the tones of up to four lives");
            Expect(m.High!.Insight >= tones.Max(t => t.Insight) && m.Deep!.Mood <= tones.Min(t => t.Mood), "among them the deepest insight and the darkest end");
            Expect(m.To >= m.From && Math.Abs(m.Mood) <= 1, "it knows when it grew and how its lives ended");
        }
        var dark = new Tones(1, 7, -.8f, 3, 40, null, null);
        var bright = dark with { Mood = .8f };
        var calm = dark with { Mood = 0 };
        Expect(Math.Abs(Symphony.Pitch(dark, 0) * 2 - Symphony.Pitch(calm, 0)) < 1e-4 && Math.Abs(Symphony.Pitch(bright, 2) - 2 * Symphony.Pitch(calm, 2)) < 1e-4 && Symphony.Pitch(bright, 0) == Symphony.Pitch(calm, 0),
            "a dark life sounds an octave lower, a bright one lets its last tone rise");
        // Written and read: the same piece, the growing movement included.
        for (int k = 0; k < 40_000_000 && (book.OpenMovement?.Lives ?? 0) < 2; k++) { mind.Compute(.5); mind.Spawn(.5); scout.Look(); }
        using (var doc = JsonDocument.Parse(book.Bytes()))
        {
            var kept = Read(doc.RootElement);
            Expect(kept.Movements.Count == 3 && kept.OpenMovement?.Lives == book.OpenMovement?.Lives && kept.Piece.Count == 4
                && kept.Bytes().AsSpan().SequenceEqual(book.Bytes()), "the piece is written down and read again, the growing movement included");
        }
        return wrong.ToArray();
    }

    /// <summary>"--book-test symphony [lives]": how the piece grows in a long world.</summary>
    internal static void SymphonyProbe(int most)
    {
        var mind = new Mind(3); mind.Awaken();
        var book = new Book();
        var scout = new Scout(mind, book);
        scout.Composed = (m, _) => Console.WriteLine($"movement {book.Movements.Count,3} after {book.Lives,6} lives: {m.Lives,3} lives, mood {m.Mood,5:0.00} ({(m.Mood < -.1f ? "minor" : "major")}), tones of " +
            string.Join(" | ", m.Motifs.Select(t => $"{t.Who?.En} [{string.Join(' ', Symphony.Notes(t.Voice))}] {(t.Mood < Symphony.Dark ? "low" : t.Mood > Symphony.Bright ? "rising" : "plain")}")));
        for (int k = 0; k < 400_000_000 && book.Lives < most; k++) { mind.Compute(.5); mind.Spawn(.5); scout.Look(); }
        var ends = mind.Archive.Select(a => a.Life.MindsetAtEnd).ToList();
        Console.WriteLine($"how the lives ended: {ends.Count(e => e < Symphony.Dark) * 100 / Math.Max(1, ends.Count)} % dark (low), {ends.Count(e => e > Symphony.Bright) * 100 / Math.Max(1, ends.Count)} % bright (rising), below -0.6: {ends.Count(e => e < -.6) * 100 / Math.Max(1, ends.Count)} %, above 0.6: {ends.Count(e => e > .6) * 100 / Math.Max(1, ends.Count)} %");
        Console.WriteLine($"{book.Movements.Count} movements after {book.Lives} lives, the piece is kept in {book.Bytes().Length} bytes altogether");
    }
}

sealed partial class Scout
{
    /// <summary>A movement of the symphony is complete (the view may let it be heard, quietly).</summary>
    public Action<Movement, Reality>? Composed;

    /// <summary>A life has come home: it leaves its tones in the Mind's symphony.</summary>
    void SymphonyEnded(Reality i)
    {
        if (book.LeaveTones(i) is not { } done) return;
        i.Tell(new("vollendet einen Satz in der Symphonie des Geistes", "completes a movement of the Mind’s symphony"));
        Note("tune.first", i);
        Composed?.Invoke(done, i);
    }
}
