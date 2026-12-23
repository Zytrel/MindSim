// Rare realities (an idea of Ada's): very seldom a reality arises that follows rules of its own. One only ever dreams,
// one lives its time backwards, one knows no colours at first and discovers them one by one, one perceives everything
// as music alone, one remembers an earlier life of the Mind, and one consists of a single, very long moment.
//
// They are lives like all others: they find their result, they come home, and a sad one is worth as much as a happy
// one. Only their rules differ. At most one is under way at a time, none among the very first lives of a world, and
// the six take turns, so that sooner or later each has been there. The catalogue (rare.json, shared with the web
// version, js/rare.js) holds their names, the sentence that says their rule, and the lines of the dreamer and of the
// sounding one. Whoever discovers one can visit it again: the book keeps it (see RareArchive.cs).
using System.Text.Json;

namespace MindSim;

enum Rarity { None, Dreamer, Backwards, Colourless, Music, Returner, Moment }

/// <summary>One kind of rare reality: its name, the sentence that says its rule, the line of the log when one arises, and its discovery in the book.</summary>
sealed record RareKind(Rarity Rarity, string Id, Txt Name, Txt Rule, Txt Arises, Txt Star);

static class Rare
{
    /// <summary>The chance that a new reality is a rare one, and so many lives come home before the first can arise.</summary>
    public static readonly double Chance;
    public static readonly int Youth;
    public static readonly RareKind[] Kinds;
    static readonly Dictionary<bool, Txt[]> dreams = new(), music = new();
    public static readonly Txt[] Colours;

    public static RareKind Of(Rarity kind) => Kinds[(int)kind - 1];
    public static RareKind? Of(string? id) => Kinds.FirstOrDefault(k => k.Id == id);
    public static string? Id(Rarity kind) => kind == Rarity.None ? null : Of(kind).Id;

    static Rare()
    {
        using var stream = typeof(Rare).Assembly.GetManifestResourceStream("rare.json")!;
        using var data = JsonDocument.Parse(stream);
        var root = data.RootElement;
        Chance = root.GetProperty("chance").GetDouble();
        Youth = root.GetProperty("youth").GetInt32();
        var kinds = new List<RareKind>();
        foreach (var k in root.GetProperty("kinds").EnumerateObject())
        {
            Txt T(string name) => Txt.Pair(k.Value.GetProperty(name).GetString()!);
            kinds.Add(new(Enum.Parse<Rarity>(k.Name, true), k.Name, T("name"), T("rule"), T("arises"), T("star")));
        }
        Kinds = kinds.OrderBy(k => k.Rarity).ToArray();
        // A line names the symbol it shows after a bar: "German~English|symbol".
        static Txt[] Lines(JsonElement list) => list.EnumerateArray().Select(l =>
        {
            string s = l.GetString()!;
            int bar = s.LastIndexOf('|');
            return bar < 0 ? Txt.Pair(s) : Txt.Pair(s[..bar]) with { Motif = s[(bar + 1)..] };
        }).ToArray();
        foreach (bool good in new[] { true, false })
        {
            dreams[good] = Lines(root.GetProperty("dreams").GetProperty(good ? "good" : "bad"));
            music[good] = Lines(root.GetProperty("music").GetProperty(good ? "good" : "bad"));
        }
        Colours = root.GetProperty("colours").EnumerateArray().Select(c => Txt.Pair(c.GetString()!)).ToArray();
    }

    /// <summary>What a dreamer dreams, or what the sounding one hears: a line it has not had yet, as long as there is one.</summary>
    public static Txt Line(Rarity kind, bool good, Random r, HashSet<Txt> had)
    {
        var pool = (kind == Rarity.Music ? music : dreams)[good];
        var fresh = pool.Where(l => !had.Contains(l)).ToArray();
        if (fresh.Length == 0) { had.ExceptWith(pool); fresh = pool; }
        var line = fresh[r.Next(fresh.Length)];
        had.Add(line);
        return line;
    }
}

partial class Reality
{
    /// <summary>A rare reality follows rules of its own (see Rare.cs). Most realities are none.</summary>
    public Rarity Rarity { get; internal set; }
    /// <summary>The earlier life of the Mind this reality remembers (only the one who remembers has one).</summary>
    public MemoryStar? Earlier { get; internal set; }
    /// <summary>The life it remembers, by its id: all that a saved world keeps of it.</summary>
    internal int EarlierId;

    readonly HashSet<Txt> rareLines = new(ReferenceEqualityComparer.Instance);
    int remembered, held, coloursFound;

    /// <summary>Lives in a world of its own: no thought of another reality reaches it, and its lines need no catalogue.</summary>
    public bool Apart => Alien || Rarity is Rarity.Dreamer or Rarity.Music or Rarity.Moment;
    /// <summary>Its events come from lines of its own, so it never waits for a text (local AI at a share of 100 %).</summary>
    public bool OwnLines => Alien || Rarity is Rarity.Dreamer or Rarity.Music;
    /// <summary>It only ever dreams: it never wakes, so it has no days and no nights.</summary>
    public bool Dreaming => Rarity == Rarity.Dreamer;

    /// <summary>How much colour it has by now, 0 to 1. Only the finder of colours begins without any.</summary>
    public double Colour => Rarity != Rarity.Colourless ? 1 : Math.Clamp(coloursFound / (double)Rare.Colours.Length, 0, 1);
    /// <summary>The time it lives through, as it feels from inside: backwards for the one living backwards.</summary>
    int LivedTime => Rarity == Rarity.Backwards ? Physics.Lifespan - SubjectiveTime : SubjectiveTime;

    /// <summary>The one living backwards begins where others end: in the evening of its life, in the mood of that time.</summary>
    internal void BeginAtTheEnd()
    {
        Phase = 4;
        Mindset = Math.Clamp(Mindset - Course.Mood[0] + Course.Mood[4], -1, 1);
    }

    /// <summary>What the log says when the one living backwards grows into an earlier time of its life.</summary>
    Txt Younger(int phase)
    {
        var name = Course.PhaseName(phase, Ending);
        var stage = Course.Stage(phase, Ending);
        return Txt.Both(en => en ? $"grows younger, now {name.En}: {stage.En}" : $"wird jünger, nun {name.De}: {stage.De}");
    }

    /// <summary>The finder of colours discovers them one by one, evenly over its life; the last one well before its end.</summary>
    void FindColours()
    {
        if (Rarity != Rarity.Colourless) return;
        int due = (int)((double)SubjectiveTime / Physics.Lifespan * (Rare.Colours.Length + 1.5));
        if (due <= coloursFound || coloursFound >= Rare.Colours.Length) return;
        var colour = Rare.Colours[coloursFound++];
        Report(Kind.Signal, Txt.Both(en => en ? $"discovers a colour: {colour.En}" : $"entdeckt eine Farbe: {colour.De}"));
    }

    /// <summary>
    /// The event of a rare reality, where its rule gives it one: a dream, a piece of music, or a moment of the earlier
    /// life it remembers (that one keeps the place it came from, like a quantum echo, so the Afterglow can show the
    /// way). Null: it happens as in any other reality.
    /// </summary>
    Txt? RareEvent(bool good, Random r, ref EchoOrigin? origin)
    {
        if (Rarity is Rarity.Dreamer or Rarity.Music) return Rare.Line(Rarity, good, r, rareLines);
        if (Rarity != Rarity.Returner || Earlier is not { } earlier || r.NextDouble() >= .3) return null;
        // It goes through the earlier life in its order, from one strong moment to the next.
        while (remembered < earlier.Events.Count && (earlier.Events[remembered].Strength < .5 || earlier.Events[remembered].Good != good)) remembered++;
        if (remembered >= earlier.Events.Count) { remembered = 0; return null; }
        var m = earlier.Events[remembered++];
        origin = new EchoOrigin(earlier.LifeId, m.Time);
        return Txt.Both(en => en ? $"Remembers an earlier life: ‘{m.Text.En}’" : $"Erinnert sich an ein früheres Leben: ‚{m.Text.De}‘") with { Motif = View.SymbolName(m.Text) };
    }

    /// <summary>The single moment goes on: nothing new happens, no time passes inside, until it has found its result.</summary>
    bool Hold()
    {
        if (++held < Physics.Lifespan) return true;
        State = State.Completed;
        Report(Kind.System, new("hat ihr Ergebnis gefunden und ist abgeschlossen", "has found its result and is complete"));
        return true;
    }

    internal void WriteRare(Utf8JsonWriter w)
    {
        if (Rarity == Rarity.None) return;
        w.WriteString("rare", Rare.Id(Rarity));
        w.WriteStartArray("rareState");
        foreach (int v in new[] { held, coloursFound, remembered, Earlier?.LifeId ?? EarlierId }) w.WriteNumberValue(v);
        w.WriteEndArray();
    }

    internal void ReadRare(JsonElement e)
    {
        if (!e.TryGetProperty("rare", out var id) || Rare.Of(id.GetString()) is not { } kind) return;
        Rarity = kind.Rarity;
        if (!e.TryGetProperty("rareState", out var s) || s.ValueKind != JsonValueKind.Array || s.GetArrayLength() < 4) return;
        held = s[0].GetInt32(); coloursFound = Math.Clamp(s[1].GetInt32(), 0, Rare.Colours.Length); remembered = Math.Max(0, s[2].GetInt32()); EarlierId = s[3].GetInt32();
    }
}

partial class Mind
{
    /// <summary>The next reality that arises is a rare one of this kind (for trials and preview pictures).</summary>
    public Rarity? NextRare { get; set; }
    /// <summary>The chance that a new reality is a rare one (see rare.json).</summary>
    public double RareChance { get; set; } = Rare.Chance;
    // Dice of their own, so the lives of a world come out the same with or without rare ones.
    readonly Random rareDice;
    readonly List<Rarity> rareTurns = new();
    int sinceRare = 60;   // realities that arose since the last rare one

    /// <summary>Perhaps this new reality is a rare one: seldom, never two at a time, and not among the very first lives.</summary>
    void PerhapsRare(Reality i)
    {
        if (i.IsThis || i.Alien || i.Course.Kind == PathKind.Belief) return;
        var asked = NextRare;
        // The longer none has been there, the likelier the next becomes: so they stay rare, and yet none keeps you waiting for days.
        sinceRare++;
        if (asked == null && (CompletedCount < Rare.Youth || Active.Any(a => a.Rarity != Rarity.None) || rareDice.NextDouble() >= RareChance * Math.Min(3, sinceRare / 100.0))) return;
        // The six take turns in a random order, so sooner or later each of them has been there.
        if (rareTurns.Count == 0) rareTurns.AddRange(Enumerable.Range(1, 6).Select(k => (Rarity)k).OrderBy(_ => rareDice.Next()));
        var kind = asked ?? rareTurns[^1];
        if (kind == Rarity.None) return;
        if (kind == Rarity.Returner)
        {
            // It needs a life to remember: one that can be read and had something to tell.
            var known = Archive.Where(a => !a.Alien && a.Events.Count(e => e.Strength >= .5) >= 4).Take(60).ToList();
            if (known.Count == 0) { if (asked != null) return; kind = rareTurns.FirstOrDefault(k => k != Rarity.Returner); if (kind == Rarity.None) return; }
            else i.Earlier = known[rareDice.Next(known.Count)];
        }
        rareTurns.Remove(kind);
        sinceRare = 0;
        NextRare = null;
        i.Rarity = kind;
        if (kind == Rarity.Backwards) i.BeginAtTheEnd();
    }

    /// <summary>After a world was read: the one who remembers finds the life it remembers again.</summary>
    void FindEarlier()
    {
        foreach (var i in Active)
            if (i.Rarity == Rarity.Returner && i.Earlier == null) i.Earlier = Archive.FirstOrDefault(a => a.LifeId == i.EarlierId);
    }
}
