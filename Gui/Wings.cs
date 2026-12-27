// The butterfly effect (an idea of Ada's): once in a life a tiny decision comes up ("A lost letter lies on the
// platform": take it along, or leave it). Whoever watches may decide it with a click. Whoever does nothing leaves
// it to the reality, which decides by itself after a few cycles: the simulation never waits for an input.
//
// What was decided has an effect decades later: an experience in the same life, and now and then one in another
// reality that knows nothing of the letter. Whether the late effect is a bright or a hard one is not in the hand of
// whoever decided: it depends on the mindset of that later time, as everything does. The moments keep where they
// came from (Moment.Wing), so the Afterglow can show the way from the decision to its effects.
//
// The catalogue (choices.json, shared with the web version, js/wings.js) holds the decisions and their late effects.
using System.Text.Json;

namespace MindSim;

/// <summary>One way to decide: the word on the key, what was done, the late effect in the same life (bright or hard), and the one in another reality.</summary>
sealed record WingOption(Txt Label, Txt Done, Txt Bright, Txt Hard, Txt Far, bool FarGood);

/// <summary>A tiny decision: the moment it comes up, its short name, the symbol it shows, and its two ways.</summary>
sealed record Choice(string Id, string Motif, Txt Text, Txt Name, WingOption A, WingOption B)
{
    public WingOption Of(int option) => option == 0 ? A : B;
    /// <summary>The line of the decided moment: "The lost letter: taken along".</summary>
    public Txt Decided(int option)
    {
        static string Up(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
        var done = Of(option).Done;
        return new Txt($"{Up(Name.De)}: {done.De}", $"{Up(Name.En)}: {done.En}") { Motif = Motif };
    }
}

/// <summary>
/// What a moment has to do with a small decision: it is the decision itself (by the hand of whoever watches, or by
/// the reality itself), or a late effect of one (After).
/// </summary>
readonly record struct Wing(string Choice, int Option, bool ByHand, bool After);

/// <summary>A decision that is open right now: until this cycle of its life the reality waits for a hand, then it decides by itself.</summary>
sealed record Fork(Choice Choice, int Until);

/// <summary>A late effect on its way to another reality: where it comes from, and in which cycle of the target's life it arrives.</summary>
readonly record struct WingRipple(string Choice, int Option, bool ByHand, int Life, int Cycle, int Due);

static class Wings
{
    /// <summary>So many cycles a decision stays open; it comes up between these shares of a life.</summary>
    public static readonly int Patience;
    public static readonly double From, To;
    /// <summary>The share of lives a decision comes up in, and the chance that an effect also reaches another reality.</summary>
    public static readonly double Share, Far;
    /// <summary>The late effect comes so many cycles after the decision.</summary>
    public static readonly int Soonest, Latest;
    public static readonly Choice[] All;

    public static Choice? Of(string? id) => All.FirstOrDefault(c => c.Id == id);

    static Wings()
    {
        using var stream = typeof(Wings).Assembly.GetManifestResourceStream("choices.json")!;
        using var data = JsonDocument.Parse(stream);
        var root = data.RootElement;
        Patience = root.GetProperty("patience").GetInt32();
        From = root.GetProperty("from").GetDouble(); To = root.GetProperty("to").GetDouble();
        Share = root.GetProperty("share").GetDouble(); Far = root.GetProperty("far").GetDouble();
        Soonest = root.GetProperty("soonest").GetInt32(); Latest = root.GetProperty("latest").GetInt32();
        var all = new List<Choice>();
        foreach (var c in root.GetProperty("choices").EnumerateObject())
        {
            Txt T(JsonElement e, string name) => Txt.Pair(e.GetProperty(name).GetString()!);
            WingOption O(string name)
            {
                var o = c.Value.GetProperty(name);
                return new(T(o, "label"), T(o, "done"), T(o, "bright"), T(o, "hard"), T(o, "far"), o.GetProperty("farGood").GetBoolean());
            }
            string motif = c.Value.GetProperty("motif").GetString()!;
            all.Add(new(c.Name, motif, T(c.Value, "text") with { Motif = motif }, T(c.Value, "name"), O("a"), O("b")));
        }
        All = all.ToArray();
    }
}

partial class Stories
{
    /// <summary>The dice of the small decisions: their own, so the lives of a world do not depend on how often they are thrown. Null: no decisions come up.</summary>
    public Random? WingDice;
    /// <summary>A decision was made: perhaps its effect also reaches another reality (the Mind knows which ones there are).</summary>
    public Action<Reality, WingRipple>? Spread;
    public double WingShare = Wings.Share;
    readonly List<Choice> choiceTurns = new();

    /// <summary>The decisions take turns in a shuffled order, so none comes again before all others have been there.</summary>
    public Choice NextChoice(Random dice)
    {
        if (choiceTurns.Count == 0) choiceTurns.AddRange(Wings.All.OrderBy(_ => dice.Next()));
        var c = choiceTurns[^1];
        choiceTurns.RemoveAt(choiceTurns.Count - 1);
        return c;
    }
}

partial class Reality
{
    /// <summary>The small decision that is open right now, if any.</summary>
    public Fork? Fork { get; private set; }
    /// <summary>The decision of this life, once it is made.</summary>
    public Wing? Turn { get; private set; }

    int forkAt;            // the cycle the decision comes up in; 0: not settled yet, -1: none in this life
    int afterDue = -1;     // the cycle its late effect arrives in, here in the same life
    readonly List<WingRipple> ripples = new();   // late effects of decisions made elsewhere that will arrive here

    /// <summary>A life that can be read and follows the usual rules has its one small decision. Rare realities live by rules of their own.</summary>
    internal bool Chooses => !Alien && Rarity == Rarity.None;

    /// <summary>Once per cycle: a decision comes up, or an open one is made by the reality itself. True if one of them did.</summary>
    bool Flutter()
    {
        if (stories.WingDice is not { } dice || !Chooses) return false;
        if (forkAt == 0)
        {
            // A life that was already past that time when decisions came into the world has none.
            int at = Math.Max(2, (int)(Physics.Lifespan * (Wings.From + dice.NextDouble() * (Wings.To - Wings.From))));
            forkAt = dice.NextDouble() < stories.WingShare && SubjectiveTime <= at ? at : -1;
        }
        if (Fork is { } open) return SubjectiveTime >= open.Until && Decide(dice.Next(2), false);
        if (Turn != null || forkAt <= 0 || SubjectiveTime < forkAt || SubjectiveTime >= Physics.Lifespan - 1) return false;
        var choice = stories.NextChoice(dice);
        Fork = new(choice, SubjectiveTime + Wings.Patience);
        Report(Kind.Signal, choice.Text);
        return true;
    }

    /// <summary>A late effect whose time has come arrives, one at a time. True if one did.</summary>
    bool LateEffect()
    {
        if (stories.WingDice is not { } dice || !Chooses) return false;
        if (afterDue > 0 && SubjectiveTime >= afterDue && Turn is { } turn && Wings.Of(turn.Choice) is { } own)
        {
            afterDue = -1;
            Arrive(own, turn, null, dice);
            return true;
        }
        for (int k = ripples.Count - 1; k >= 0; k--)
        {
            var ripple = ripples[k];
            if (SubjectiveTime < ripple.Due) continue;
            ripples.RemoveAt(k);
            if (Wings.Of(ripple.Choice) is not { } from) continue;
            Arrive(from, new(ripple.Choice, ripple.Option, ripple.ByHand, false), new EchoOrigin(ripple.Life, ripple.Cycle), dice);
            return true;
        }
        return false;
    }

    /// <summary>
    /// The open decision is made: by the hand of whoever watches, or by the reality itself. The moment stays in the
    /// life; its effect is on its way from now on.
    /// </summary>
    internal bool Decide(int option, bool byHand)
    {
        if (Fork is not { } open || stories.WingDice is not { } dice || State is State.Completed or State.Aborted) return false;
        Fork = null;
        var choice = open.Choice;
        option = Math.Clamp(option, 0, 1);
        Turn = new Wing(choice.Id, option, byHand, false);
        var text = choice.Decided(option);
        Moments.Add(new(SubjectiveTime, text, .2, true) { Wing = Turn });
        Report(Kind.Signal, byHand
            ? new Txt($"Ein Flügelschlag von außen. {text.De}", $"A wingbeat from outside. {text.En}") { Motif = text.Motif }
            : new Txt($"Entscheidet selbst. {text.De}", $"Decides by itself. {text.En}") { Motif = text.Motif });
        // Decades later: if the life lasts that long, the effect arrives in it; now and then (and always when the
        // life is too short) it reaches another reality.
        int due = SubjectiveTime + dice.Next(Wings.Soonest, Wings.Latest + 1);
        bool here = due < Physics.Lifespan;
        if (here) afterDue = due;
        if (!here || dice.NextDouble() < Wings.Far) stories.Spread?.Invoke(this, new WingRipple(choice.Id, option, byHand, LifeId, SubjectiveTime, 0));
        return true;
    }

    /// <summary>A late effect of a decision made in another reality will arrive here.</summary>
    internal void Await(WingRipple ripple) => ripples.Add(ripple);

    /// <summary>
    /// The late effect arrives. In the life that decided, the mindset of this later time says whether it is a bright
    /// or a hard one; another reality only gets what reaches it.
    /// </summary>
    void Arrive(Choice choice, Wing turn, EchoOrigin? origin, Random dice)
    {
        var option = choice.Of(turn.Option);
        bool good = origin != null ? option.FarGood : dice.NextDouble() < Math.Clamp(0.5 + Mindset * Physics.MindsetCoupling, 0, 1);
        var text = (origin != null ? option.Far : good ? option.Bright : option.Hard) with { Motif = choice.Motif };
        Live(text, .55 + dice.NextDouble() * .4, good, origin, -1, dice, turn with { After = true });
    }

    /// <summary>The moment of this life in which its decision was made, or -1.</summary>
    public static int TurnOf(IReadOnlyList<Moment> moments)
    {
        for (int k = 0; k < moments.Count; k++) if (moments[k].Wing is { After: false }) return k;
        return -1;
    }

    internal void WriteWing(Utf8JsonWriter w)
    {
        if (forkAt == 0 && ripples.Count == 0) return;
        w.WriteStartObject("wing");
        w.WriteNumber("at", forkAt);
        if (Fork is { } open) { w.WriteString("open", open.Choice.Id); w.WriteNumber("until", open.Until); }
        if (afterDue > 0) w.WriteNumber("due", afterDue);
        if (ripples.Count > 0)
        {
            w.WriteStartArray("ripples");
            foreach (var p in ripples)
            {
                w.WriteStartArray();
                w.WriteStringValue(p.Choice); w.WriteNumberValue(p.Option); w.WriteBooleanValue(p.ByHand);
                w.WriteNumberValue(p.Life); w.WriteNumberValue(p.Cycle); w.WriteNumberValue(p.Due);
                w.WriteEndArray();
            }
            w.WriteEndArray();
        }
        w.WriteEndObject();
    }

    /// <summary>A world kept before decisions existed has no "wing": its running lives settle theirs when they go on.</summary>
    internal void ReadWing(JsonElement e)
    {
        if (TurnOf(Moments) is >= 0 and int made) Turn = Moments[made].Wing;
        if (!e.TryGetProperty("wing", out var wing) || wing.ValueKind != JsonValueKind.Object) return;
        forkAt = wing.TryGetProperty("at", out var at) && at.ValueKind == JsonValueKind.Number ? at.GetInt32() : 0;
        if (wing.TryGetProperty("open", out var open) && Wings.Of(open.GetString()) is { } choice && Turn == null)
            Fork = new(choice, wing.TryGetProperty("until", out var until) ? until.GetInt32() : SubjectiveTime + Wings.Patience);
        if (wing.TryGetProperty("due", out var due) && due.ValueKind == JsonValueKind.Number && Turn != null) afterDue = due.GetInt32();
        if (!wing.TryGetProperty("ripples", out var list) || list.ValueKind != JsonValueKind.Array) return;
        foreach (var p in list.EnumerateArray())
            if (p.ValueKind == JsonValueKind.Array && p.GetArrayLength() >= 6 && Wings.Of(p[0].GetString()) != null)
                ripples.Add(new(p[0].GetString()!, Math.Clamp(p[1].GetInt32(), 0, 1), p[2].GetBoolean(), p[3].GetInt32(), p[4].GetInt32(), p[5].GetInt32()));
    }
}

partial class Mind
{
    readonly Random wingDice;

    /// <summary>The share of lives a small decision comes up in (0: none, for trials that need the old course of things).</summary>
    public double WingShare { get => stories.WingShare; set => stories.WingShare = value; }

    void BeginWings()
    {
        stories.WingDice = wingDice;
        stories.Spread = Spread;
    }

    /// <summary>Whoever watches decides the open decision of this reality. False: there is none (any more).</summary>
    public bool Decide(Reality i, int option) => i.Decide(option, true);

    /// <summary>The effect of a decision reaches another reality: one that can be read, lives by the usual rules and has decades ahead of it.</summary>
    void Spread(Reality from, WingRipple ripple)
    {
        var others = Active.Where(a => a != from && a.Chooses && !a.IsThis && a.State is not (State.Completed or State.Aborted)
                                       && a.Physics.Lifespan - a.SubjectiveTime > Wings.Soonest + 2).ToList();
        if (others.Count == 0) return;
        var to = others[wingDice.Next(others.Count)];
        int latest = Math.Min(Wings.Latest, to.Physics.Lifespan - to.SubjectiveTime - 2);
        to.Await(ripple with { Due = to.SubjectiveTime + wingDice.Next(Wings.Soonest, latest + 1) });
    }
}
