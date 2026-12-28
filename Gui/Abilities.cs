// Evolutionary abilities (an idea of Ada's): with growing experience the Mind discovers new ways to express itself.
//
//   Memory          earlier experiences come up in dreams
//   Empathy         realities sense the mood of other realities
//   Foresight       premonitions reach far ahead
//   Harmony         the tones of lives that come home complement each other
//   Imagination     two known symbols join into a new picture
//   Connectedness   a story goes on in another reality
//   Creative power  figures of a completely new kind arise
//
// Each one develops through fitting experiences (the book of discoveries counts them, see AbilityWatch.cs), so how
// soon it awakes depends on the history of this Mind. There are no points and no levels: an ability sleeps, and one
// day it is awake. From then on something can happen in the world that could not happen before. Nothing here is
// better or worse for a sad life than for a happy one.
//
// The catalogue (abilities.json, shared with the web version, js/abilities.js) holds the names, what each ability
// makes possible, how many fitting experiences it takes, and how often its effects come.
using System.Text.Json;

namespace MindSim;

enum Ability { Memory, Empathy, Foresight, Harmony, Imagination, Connectedness, Creation }

/// <summary>One ability: its name, what it makes possible, where it grows from, and how many fitting experiences it takes.</summary>
sealed record AbilityKind(Ability Ability, string Id, Txt Name, Txt Can, Txt From, int Needs);

static class Abilities
{
    public static readonly AbilityKind[] All;
    /// <summary>The symbols that sound (they feed the harmony).</summary>
    public static readonly HashSet<string> Sounds;
    /// <summary>How often the effects come: a dream of an earlier life per falling asleep, a sensed mood per step, a far premonition per echo, an imagined picture or a created figure per good event, a story passed on per story part that is due.</summary>
    public static readonly double Dream, Feel, Mood, Far, Imagine, Pass, Create;
    public static readonly int AheadFrom, AheadTo;

    public static AbilityKind Of(Ability ability) => All[(int)ability];
    public static AbilityKind? Of(string? id) => All.FirstOrDefault(a => a.Id == id);

    static Abilities()
    {
        using var stream = typeof(Abilities).Assembly.GetManifestResourceStream("abilities.json")!;
        using var data = JsonDocument.Parse(stream);
        var root = data.RootElement;
        var all = new List<AbilityKind>();
        foreach (var a in root.GetProperty("abilities").EnumerateObject())
        {
            Txt T(string name) => Txt.Pair(a.Value.GetProperty(name).GetString()!);
            all.Add(new(Enum.Parse<Ability>(a.Name == "creation" ? "Creation" : a.Name, true), a.Name, T("name"), T("can"), T("from"), a.Value.GetProperty("needs").GetInt32()));
        }
        All = all.OrderBy(a => a.Ability).ToArray();
        Sounds = root.GetProperty("sounds").EnumerateArray().Select(s => s.GetString()!).ToHashSet();
        double N(string name) => root.GetProperty(name).GetDouble();
        Dream = N("dream"); Feel = N("feel"); Mood = N("mood"); Far = N("far"); Imagine = N("imagine"); Pass = N("pass"); Create = N("create");
        AheadFrom = root.GetProperty("ahead")[0].GetInt32(); AheadTo = root.GetProperty("ahead")[1].GetInt32();
    }

    /// <summary>The motif of a picture imagined from two symbols ("bird+tree"), and of a figure of a new kind ("made:4711").</summary>
    public static string Imagined(string a, string b) => a + "+" + b;
    public static string Made(int seed) => "made:" + seed;

    /// <summary>
    /// The strokes of a figure of a completely new kind: a few strokes of a hand, repeated by a symmetry (mirrored
    /// like a crystal, or turned like a windmill), so no two are alike and none looks like a thing of the world.
    /// On the sheet of the symbols (−9 to 9, whole numbers). The same in both versions.
    /// </summary>
    public static int[][] MadePaths(int seed)
    {
        uint state = (uint)seed * 2654435761u + 12345u;
        int Next(int n) { state = state * 1664525u + 1013904223u; return (int)((state >> 8) % (uint)n); }
        int kind = Next(3), strokes = 2 + Next(2);
        var first = new List<int[]>();
        var corners = new List<(int X, int Y)>();
        for (int s = 0; s < strokes; s++)
        {
            int n = 3 + Next(2);
            var path = new int[n * 2];
            // The figure holds together: the first stroke starts on its axis (a windmill's in its middle), every
            // further one at a corner that is there already.
            int from = s == 0 ? 0 : Next(corners.Count), start = Next(4);
            int x = s == 0 ? 0 : corners[from].X, y = s == 0 ? (kind == 1 ? 0 : start) : corners[from].Y;
            for (int k = 0; k < n; k++)
            {
                path[k * 2] = x; path[k * 2 + 1] = y;
                corners.Add((x, y));
                int dx = Next(8) - 2, dy = Next(8) - 2;
                if (dx == 0 && dy == 0) dx = 2;
                x = Math.Clamp(x + dx, 0, 9); y = Math.Clamp(y + dy, 0, 9);
            }
            first.Add(path);
        }
        // Every figure fills its sheet: the farthest corner lies at 8.
        int reach = Math.Max(1, corners.Max(c => Math.Max(c.X, c.Y)));
        if (reach != 8)
            foreach (var path in first)
                for (int k = 0; k < path.Length; k++) path[k] = (path[k] * 16 + reach) / (2 * reach);
        static int[] Turn(int[] p, int quarter)
        {
            var q = new int[p.Length];
            for (int k = 0; k < p.Length; k += 2)
                (q[k], q[k + 1]) = quarter switch { 1 => (-p[k + 1], p[k]), 2 => (-p[k], -p[k + 1]), 3 => (p[k + 1], -p[k]), _ => (p[k], p[k + 1]) };
            return q;
        }
        static int[] Flip(int[] p, bool x, bool y)
        {
            var q = (int[])p.Clone();
            for (int k = 0; k < q.Length; k += 2) { if (x) q[k] = -q[k]; if (y) q[k + 1] = -q[k + 1]; }
            return q;
        }
        var all = new List<int[]>();
        foreach (var p in first)
            switch (kind)
            {
                case 0: all.Add(p); all.Add(Flip(p, true, false)); all.Add(Flip(p, false, true)); all.Add(Flip(p, true, true)); break;   // a crystal: mirrored both ways
                case 1: for (int q = 0; q < 4; q++) all.Add(Turn(p, q)); break;                                                           // a windmill: turned by quarters
                default: all.Add(p); all.Add(Flip(p, true, false)); all.Add(Turn(p, 2)); all.Add(Flip(Turn(p, 2), true, false)); break;   // a blossom: mirrored and turned over
            }
        return all.ToArray();
    }
}

record Premonition(Txt Thought, Txt Outcome, bool Good, EchoOrigin? Origin = null)
{
    /// <summary>Foresight: it comes true in this cycle of the life at the earliest; Since is the cycle it came in (0: an ordinary premonition).</summary>
    public int Due { get; init; }
    public int Since { get; init; }
}

partial class Stories
{
    /// <summary>Asked at the moment something could happen: is this ability of the Mind awake? (The book knows, see AbilityWatch.cs.)</summary>
    public Func<Ability, bool>? Able;
    public bool Can(Ability ability) => Able?.Invoke(ability) == true;
    /// <summary>The dice of the abilities: their own, so a world in which none is awake runs exactly as before.</summary>
    public Random AbleDice = new();
    /// <summary>The strongest moment of an earlier life of the Mind, to dream of (the Mind knows its lives).</summary>
    public Func<Reality, Moment?>? Recall;
    /// <summary>A story is passed on: another reality will live its next part. False: nobody could take it.</summary>
    public Func<Reality, Scene, EchoOrigin, bool>? HandOn;
}

partial class Reality
{
    /// <summary>Memory: the moment of an earlier life this reality dreams of while it sleeps.</summary>
    public Moment? Recalled { get; private set; }
    // Connectedness: the part of a story that began in another reality and goes on here.
    (Stories.Scene Scene, int Due, EchoOrigin From, Txt Where)? handed;
    internal bool Carries => handed != null;

    /// <summary>Memory: falling asleep, it now and then dreams of an earlier life of the Mind.</summary>
    void DreamOfEarlier(string rest)
    {
        if (rest == "Wake") { Recalled = null; return; }
        if (rest != "Sleep" || Apart || !stories.Can(Ability.Memory) || stories.AbleDice.NextDouble() >= Abilities.Dream) return;
        if (stories.Recall?.Invoke(this) is not { } m) return;
        Recalled = m;
        Report(Kind.Signal, Txt.Both(en => en ? $"dreams of an earlier life: ‘{m.Text.En}’" : $"träumt von einem früheren Leben: ‚{m.Text.De}‘") with { Motif = m.Text.Motif });
    }

    /// <summary>Empathy: it senses the mood of another reality, and its own moves a little towards it.</summary>
    internal void Sense(Reality other)
    {
        bool bright = other.Mindset > 0;
        Mindset = Math.Clamp(Mindset + (bright ? .03 : -.03), -1, 1);
        var who = other.Name;
        Report(Kind.Signal, Txt.Both(en => en
            ? (bright ? $"senses the joy of {who.En}" : $"senses how heavy things are for {who.En}")
            : (bright ? $"spürt die Freude von {who.De}" : $"spürt, wie schwer es {who.De} gerade hat")));
    }

    /// <summary>Foresight: what a far-sighted premonition says when it comes true, many cycles later.</summary>
    Txt Foreseen(Premonition p)
    {
        return Txt.Both(en => en ? $"{p.Outcome.En} (foreseen long ago, in cycle {p.Since}: \"{p.Thought.En}\")" : $"{p.Outcome.De} (lange vorher geahnt, in Zyklus {p.Since}: \"{p.Thought.De}\")") with { Motif = p.Outcome.Motif, Generated = p.Outcome.Generated, Early = p.Outcome.Early, Whole = p.Outcome.Whole };
    }

    /// <summary>Imagination: now and then the symbol of a good moment joins with one this life has seen before.</summary>
    Txt Imagine(Txt text, out Txt? said)
    {
        said = null;
        if (Apart || !stories.Can(Ability.Imagination) || stories.AbleDice.NextDouble() >= Abilities.Imagine) return text;
        if (View.SymbolName(text) is not { } now) return text;
        var before = Moments.Select(m => View.SymbolName(m.Text)).Where(s => s != null && s != now).Distinct().ToList();
        if (before.Count == 0) return text;
        string with = before[stories.AbleDice.Next(before.Count)]!;
        Txt a = SymbolTitle(now), b = SymbolTitle(with);
        said = new Txt($"verbindet in der Fantasie zwei Bilder: {a.De} und {b.De}", $"joins two pictures in its imagination: {a.En} and {b.En}") { Motif = Abilities.Imagined(now, with) };
        return text with { Motif = Abilities.Imagined(now, with) };
    }

    /// <summary>The name of a symbol as the book of discoveries has it ("the wave"), not at the start of a sentence.</summary>
    static Txt SymbolTitle(string symbol)
    {
        static string Low(string s) => s.Length > 0 ? char.ToLowerInvariant(s[0]) + s[1..] : s;
        static bool Article(string s) => s.StartsWith("Der ") || s.StartsWith("Die ") || s.StartsWith("Das ") || s.StartsWith("Ein ") || s.StartsWith("Eine ");
        return Book.Stars.TryGetValue("sym." + symbol, out var star) ? new Txt(Article(star.Title.De) ? Low(star.Title.De) : star.Title.De, Low(star.Title.En)) : new Txt(symbol, symbol);
    }

    /// <summary>Creative power: now and then a strong good moment is the making of a figure of a completely new kind.</summary>
    Txt? Create(double strength)
    {
        if (Apart || strength < .6 || !stories.Can(Ability.Creation) || stories.AbleDice.NextDouble() >= Abilities.Create) return null;
        return new Txt("Erschafft eine Figur, die es noch nie gab", "Creates a figure that never existed before") { Motif = Abilities.Made(LifeId * 131 + SubjectiveTime) };
    }

    /// <summary>Connectedness: the next part of a story that is due is now and then lived by another reality. True: it was passed on.</summary>
    bool PassStoryOn((Stories.Scene Scene, int Due, int Start) next)
    {
        if (Apart || !stories.Can(Ability.Connectedness) || stories.AbleDice.NextDouble() >= Abilities.Pass) return false;
        int start = Math.Clamp(next.Start, 0, Math.Max(0, Moments.Count - 1));
        if (Moments.Count == 0 || stories.HandOn?.Invoke(this, next.Scene, new EchoOrigin(LifeId, Moments[start].Time)) != true) return false;
        return true;
    }

    /// <summary>The next part of a story that began elsewhere will be lived here.</summary>
    internal void Take(Stories.Scene scene, int due, EchoOrigin from, Txt where) => handed = (scene, due, from, where);
    // A kept world: the story that is on its way to this life.
    internal void WriteHanded(System.Text.Json.Utf8JsonWriter w)
    {
        if (handed is not { } h) return;
        w.WriteStartArray("handed");
        w.WriteStringValue(h.Scene.Text.De); w.WriteNumberValue(h.Due); w.WriteNumberValue(h.From.LifeId); w.WriteNumberValue(h.From.Cycle);
        w.WriteStringValue(h.Where.De); w.WriteStringValue(h.Where.En);
        w.WriteEndArray();
    }

    internal void ReadHanded(JsonElement e, Dictionary<string, Stories.Scene> scenes)
    {
        if (e.TryGetProperty("handed", out var h) && h.ValueKind == JsonValueKind.Array && h.GetArrayLength() >= 6 && scenes.TryGetValue(h[0].GetString() ?? "", out var scene))
            handed = (scene, h[1].GetInt32(), new EchoOrigin(h[2].GetInt32(), h[3].GetInt32()), new Txt(h[4].GetString() ?? "", h[5].GetString() ?? ""));
    }

    internal void SayPassed(Txt to) => Report(Kind.Signal, Txt.Both(en => en ? $"passes a story on: it goes on in {to.En}" : $"gibt eine Geschichte weiter: Sie geht in {to.De} weiter"));
}

partial class Mind
{
    /// <summary>Asked whenever something could happen that takes an ability (the book of discoveries answers, see AbilityWatch.cs).</summary>
    public Func<Ability, bool>? Able { get => stories.Able; set => stories.Able = value; }
    /// <summary>A reality has sensed the mood of another (the view shows a soft thread between them).</summary>
    public event Action<Reality, Reality>? Felt;
    /// <summary>A story was passed on from one reality to another.</summary>
    public event Action<Reality, Reality>? PassedOn;

    void BeginAbilities(int seed)
    {
        stories.AbleDice = new Random(seed ^ 0x41626c65);
        stories.Recall = Recall;
        stories.HandOn = HandOn;
    }

    /// <summary>The strongest moment of one of the latest lives that can be read, in plain words.</summary>
    Moment? Recall(Reality dreamer)
    {
        var known = Archive.Where(a => !a.Alien && !a.Guest && a.Events.Count > 0).Take(80).ToList();
        if (known.Count == 0) return null;
        var life = known[stories.AbleDice.Next(known.Count)];
        var m = life.Events[Math.Clamp(life.Peak, 0, life.Events.Count - 1)];
        return m with { Text = Witness.Plain(m.Text) with { Motif = View.SymbolName(m.Text) } };
    }

    /// <summary>Empathy: now and then an awake reality senses another one whose mood is strong.</summary>
    void PerhapsFeel(Reality i)
    {
        if (i.Apart || i.State != State.Awake || !stories.Can(Ability.Empathy) || stories.AbleDice.NextDouble() >= Abilities.Feel) return;
        var others = Active.Where(a => a != i && !a.Alien && Math.Abs(a.Mindset) > Abilities.Mood && a.State is not (State.Completed or State.Aborted)).ToList();
        if (others.Count == 0) return;
        var other = others[stories.AbleDice.Next(others.Count)];
        i.Sense(other);
        Felt?.Invoke(i, other);
    }

    /// <summary>Foresight: now and then a premonition reaches far ahead.</summary>
    Premonition PerhapsFar(Premonition v, Reality target)
    {
        if (!stories.Can(Ability.Foresight) || stories.AbleDice.NextDouble() >= Abilities.Far) return v;
        int due = target.SubjectiveTime + stories.AbleDice.Next(Abilities.AheadFrom, Abilities.AheadTo + 1);
        return due < target.Physics.Lifespan - 1 ? v with { Due = due, Since = target.SubjectiveTime } : v;
    }

    /// <summary>Connectedness: another reality that lives a settled life and has time ahead takes the next part of the story.</summary>
    bool HandOn(Reality from, Stories.Scene scene, EchoOrigin origin)
    {
        var others = Active.Where(a => a != from && a.Chooses && !a.Carries && a.Setting == Setting.Settled && a.State is not (State.Completed or State.Aborted)
                                       && a.Physics.Lifespan - a.SubjectiveTime > 10).ToList();
        if (others.Count == 0) return false;
        var to = others[stories.AbleDice.Next(others.Count)];
        to.Take(scene, to.SubjectiveTime + stories.AbleDice.Next(2, 7), origin, from.Name);
        from.SayPassed(to.Name);
        PassedOn?.Invoke(from, to);
        return true;
    }
}
