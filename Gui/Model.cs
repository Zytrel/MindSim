// The model behind the 3D view. Every rule here traces back to a line in the theory notes (Lifetheory).
namespace MindSim;

// Reporting: shortly before falling asleep, the reality sends the mind feedback about what it has experienced.
// Aborted: "Suicide is a blue screen." The reality ends without a result, nothing returns to the mind.
enum State { Awake, Reporting, Sleeping, Completed, Aborted }

/// <summary>
/// "The physical laws are fixed and unchangeable in this reality."
/// "Other realities could run with completely different parameters."
/// A record is immutable: once created, the laws of a reality never change again.
/// </summary>
record Physics(
    double Gravity,          // pulls the particles in the bubble downwards
    double LightSpeed, // top speed of the particles
    double Elasticity,         // how strongly particles bounce off the wall of the bubble
    double Noise,             // how chaotic random events are
    double MindsetCoupling,      // how strongly the mindset colors chance
    double EventDensity,       // how much happens per life section
    int Lifespan,             // life sections until the result is found
    float Hue)
{
    /// <summary>The parameters of "our" reality, normalized to our physics.</summary>
    public static Physics Ours => new(9.81, 1.0, 0.75, 0.30, 0.35, 1.0, 500, 205f);

    public static Physics Randomized(Random r) => new(
        Gravity: Math.Round(r.NextDouble() * 25, 2),
        LightSpeed: Math.Round(0.3 + r.NextDouble() * 2.5, 2),
        Elasticity: Math.Round(0.3 + r.NextDouble() * 0.7, 2),
        Noise: Math.Round(0.1 + r.NextDouble() * 0.4, 2),
        MindsetCoupling: Math.Round(r.NextDouble() * 0.5, 2),
        EventDensity: Math.Round(0.5 + r.NextDouble() * 1.5, 2),
        Lifespan: r.Next(35, 90),
        Hue: r.Next(0, 360));
}

/// <summary>
/// What a line of the log is: something good or bad that happens in a reality, a signal from inside it (an echo, its own
/// word on falling asleep), or a note of the system about it (feedback, night mode, phase of life, end). Falling asleep
/// and waking are notes of the system too, with marks of their own: a moon and a sun.
/// </summary>
enum Kind { Good, Bad, Signal, System, Sleep, Wake }

// Keep only the identity and time of the sending life, never a reference
// back to a reality that may already have left the archive.
readonly record struct EchoOrigin(int LifeId, int Cycle);
record Moment(int Time, Txt Text, double Strength, bool Good, EchoOrigin? Origin = null, int StoryStart = -1)
{
    /// <summary>What it has to do with a small decision (see Wings.cs): the decision itself, or a late effect of one.</summary>
    public Wing? Wing { get; init; }
    /// <summary>Connectedness, an ability of the Mind: this moment goes on with a story that began in another reality (Origin says where; see Abilities.cs).</summary>
    public bool Handed => StoryStart == -2;
}
record MemoryStar(Result Life, float Hue, IReadOnlyList<Moment> Events, int Peak, bool Alien, int Voice, int LifeId, bool IsThis)
{
    /// <summary>Windows version, local AI: how this life drew its things (see Signs in LocalAiSketch.cs).</summary>
    public Signs Signs { get; init; } = new(LifeId);
    /// <summary>The how-manieth life of its world this was to find its result (1: the very first one, 0: not known).</summary>
    public long Number { get; init; }
    /// <summary>A rare reality (see Rare.cs): it followed rules of its own.</summary>
    public Rarity Rarity { get; init; }
    /// <summary>A rare reality of an earlier world, which the book kept: a guest in the Afterglow of this one (see RareView.cs).</summary>
    public bool Guest { get; init; }
    /// <summary>A childhood memory: one of the very first lives of its world. The Afterglow keeps it for good.</summary>
    public bool Childhood => Number is >= 1 and <= Mind.ChildhoodLives;
}

record Entry(Reality Source, int Section, Kind Kind, Txt Text);

record Result(Txt Reality, Txt LifePath, int SubjectiveTime, double Insight,
                double MindsetAtEnd, int GoodCount, int BadCount, Txt CoreExperience);

/// <summary>What a reality reports back to the mind before falling asleep: what it has experienced since its last sleep.</summary>
record Feedback(Reality Sender, int GoodCount, int BadCount, double Insight);

partial class Reality
{
    readonly Stories stories;
    readonly HashSet<Stories.Scene> seen = new(ReferenceEqualityComparer.Instance);
    // Even a mishap can have a happy ending. Wait for a naturally positive event.
    // Use a moment index, since a single cycle may contain several events.
    (Stories.Scene Scene, int Due, int Start)? sequel;

    /// <summary>Chance per cycle that a reality aborts (rare: about one in twenty experiences it at some point).</summary>
    public static double AbortChance = 0.001;

    public Txt Name { get; }
    public int LifeId { get; set; }
    public int Voice { get; set; }
    public LifeCourse Course { get; }
    public Txt LifePath => Course.Name;
    /// <summary>An alien reality: everything it experiences is written in a script no language can translate.</summary>
    public bool Alien => Course.Alien;
    /// <summary>Life phase 0 to 4: baby, childhood, youth, adulthood, retirement (alien paths have their own phases).</summary>
    public int Phase { get; private set; }
    /// <summary>This reality (you) has no life phases: its path is not predetermined.</summary>
    public bool HasPhases => !IsThis && Rarity != Rarity.Moment;
    public int Ending { get; }                    // which of the possible life evenings was drawn
    public Txt PhaseName => HasPhases ? Course.PhaseName(Phase, Ending) : Txt.Empty;
    public Txt Stage => HasPhases ? Course.Stage(Phase, Ending) : Txt.Empty;
    /// <summary>The surroundings this life is in right now (prison, street …). This reality is always settled.</summary>
    public Setting Setting
    {
        get
        {
            if (!HasPhases) return Setting.Settled;
            var where = Course.SettingAt(Phase, Ending);
            return where == Setting.Belief && Freed ? Setting.Settled : where;
        }
    }
    /// <summary>
    /// A life that had lost its way in a faith (see PathKind.Belief) has found out of the circle: a premonition
    /// that reached it from another reality came true. From then on it lives an ordinary life.
    /// </summary>
    public bool Freed { get; internal set; }

    /// <summary>
    /// The phase of life that fits its age, for what it lives through, says and draws. Your own reality has an age
    /// too, although its path is not laid out: it begins as a baby like every other. Only a single moment has none (-1).
    /// </summary>
    public int AgePhase => HasPhases ? Phase : IsThis ? AgePhaseAt(SubjectiveTime) : -1;
    internal int AgePhaseAt(int time) => !HasPhases && !IsThis ? -1
        : LifeCourse.PhaseAt(Rarity == Rarity.Backwards ? Physics.Lifespan - time : time, Physics.Lifespan);
    /// <summary>How much of its span this life has lived (0 to 1). A single moment counts as grown.</summary>
    double Lived => Rarity == Rarity.Moment || Physics.Lifespan <= 0 ? 1 : Math.Clamp((double)LivedTime / Physics.Lifespan, 0, 1);
    /// <summary>How this life can speak at its age: 0 first sounds, 1 babble, 2 first words, 3 simple sentences, 4 fluent (see Ages.cs).</summary>
    public int SpeechStage => Alien ? Ages.Fluent : Ages.Stage(Lived);   // nobody can read an alien's script, so nobody can say how well it speaks
    /// <summary>How sure its hand is at its age, from a scribble to the symbol as it is (see Ages.cs).</summary>
    public double DrawingHand => Ages.Hand(Lived);
    /// <summary>A line as this life can say it at its age: a baby only babbles, a child speaks its first words.</summary>
    Txt Say(Txt line) => Alien ? line : Ages.Say(line, SpeechStage, $"{LifeId}#{Moments.Count}");
    /// <summary>A thought that reaches this life from another reality is in its head the way it can think it at its age.</summary>
    public Premonition Hears(Premonition p) => Alien || SpeechStage >= Ages.Sentences ? p
        : p with { Thought = Ages.Say(p.Thought, SpeechStage, $"{LifeId}#{Moments.Count}#thought"), Outcome = Say(p.Outcome) };

    /// <summary>Windows version, local AI: the hand of this life for the drawings of the collection, and what it was given (see LocalAiSketch.cs).</summary>
    public Signs Signs => signs ??= new Signs(LifeId);
    Signs? signs;
    public Physics Physics { get; }
    public bool IsThis { get; }               // the reality that is "you" right now
    public State State { get; private set; } = State.Awake;
    public double Mindset { get; set; }         // -1 to +1, adjustable by keyboard for "this reality"
    public int SubjectiveTime { get; private set; }
    public double Insight { get; private set; }
    public int GoodCount { get; private set; }
    public int BadCount { get; private set; }
    public double Fixation { get; private set; }  // 0..1
    public int NightMode { get; private set; }      // remaining sections in night mode
    public Premonition? Premonition { get; set; }
    // Unlike the short log, the life track contains only experiences, with no back-reference.
    public List<Moment> Moments { get; } = new();
    public int Peak { get; private set; }
    public List<Entry> History { get; } = new();

    // Windows only, local AI at a share of 100 %: the event the model has not written a text for yet.
    // The life stands still until it has one, in the middle of its cycle ("todo" events are still to come).
    (bool Good, double Strength, string Group)? owed;
    bool midCycle;
    /// <summary>Something of this cycle is still to come.</summary>
    internal bool MidCycle => midCycle;
    int todo;
    /// <summary>Stands still: the local AI has not written the text of the next event yet.</summary>
    public bool Waiting => owed != null && !TextReady;
    /// <summary>It has just woken up and nothing has happened to it since: a quiet while (see Mind.Compute).</summary>
    internal bool JustWoke { get; set; }

    Txt coreExperience = new("noch keine", "none yet");
    double strongest;
    int sleepRest, awakeSinceSleep, feedbackRest;
    int waitedSinceSleep;   // steps it stood still for a text since its last sleep (local AI at 100 %)
    int goodSinceSleep, badSinceSleep;
    double insightSinceSleep;

    /// <summary>The feedback the reality is currently sending to the mind (only in the Reporting state).</summary>
    public Feedback? LastFeedback { get; private set; }
    public bool Resting => State == State.Sleeping;
    readonly Action<Entry> report;

    /// <summary>
    /// The points of light inside the reality. It begins with one or a few, and what it lives through lets new ones
    /// appear, spontaneously: most readily when something good happens to a bright mindset. A reality in which
    /// little succeeds drifts along with a few for its whole existence, a successful one can get really crowded.
    /// </summary>
    public int Points { get; private set; } = 1;
    public const int MaxPoints = 72;


    /// <summary>
    /// The basic attitude of "this reality": where you set the slider. What happens lets the mindset sway a little
    /// around it, and with every cycle the mindset finds part of the way back. So you set the direction, and
    /// life still leaves its mark. (The other realities have no such anchor: their mindset goes where life takes it.)
    /// </summary>
    public double Attitude { get; internal set; }
    /// <summary>So far an event moves your mindset when good and bad are equally likely; so much of the way back it finds with every cycle.</summary>
    public const double Sway = 0.05, Homing = 0.12;

    /// <summary>You move the slider: the basic attitude goes there, and the mindset keeps its distance from it.</summary>
    public void Steer(double attitude)
    {
        attitude = Math.Clamp(attitude, -1, 1);
        Mindset = Math.Clamp(Mindset + attitude - Attitude, -1, 1);
        Attitude = attitude;
    }

    public Reality(Txt name, Physics physics, LifeCourse course, double mindset, bool isThis, Action<Entry> report, Stories stories, int ending = 0)
    {
        Name = name; Physics = physics; Course = course; Mindset = Attitude = mindset; IsThis = isThis; this.report = report;
        if (!isThis) Points = 1 + (int)(physics.Hue * 7) % 3;   // yours begins with a single one
        this.stories = stories;
        Ending = ending;
    }

    /// <summary>A new reality with random physics and a random life path. The mindset starts at the path's basic mood.</summary>
    public static Reality CreateRandom(Txt name, Random r, Action<Entry> report, Stories stories, LifeCourse course)
    {
        double mindset = Math.Round(Math.Clamp(course.Mood[0] + r.NextDouble() * 0.8 - 0.4, -1, 1), 2);
        return new(name, Physics.Randomized(r), course, mindset, false, report, stories, r.Next(course.Endings.Length));
    }

    /// <summary>
    /// The mind gives this reality one computation step. Returns true if the reality actually
    /// moved on (something happened in it, or a cycle passed), otherwise false.
    /// </summary>
    public bool Step(Random r)
    {
        if (State is State.Completed or State.Aborted) return false;

        // "As soon as I sleep, the reality pauses." No subjective time passes, and the reality
        // interacts with nothing: no events, no quantum echoes, no mindset that shifts. It rests.
        if (State == State.Sleeping)
        {
            if (--sleepRest <= 0) { State = State.Awake; JustWoke = true; Rest("Wake", r); }
            return false;
        }

        // Before falling asleep: the feedback flows to the mind. Then the reality falls asleep.
        if (State == State.Reporting)
        {
            if (--feedbackRest <= 0)
            {
                State = State.Sleeping;
                sleepRest = r.Next(2, 5);
                LastFeedback = null;
                Rest("Sleep", r);
            }
            return false;
        }

        JustWoke = false;
        if (!midCycle)
        {
            // A rare reality made of a single moment: once that moment is there, nothing more happens inside.
            if (Rarity == Rarity.Moment && SubjectiveTime >= 1) return Hold();
            SubjectiveTime++;
            if (NightMode > 0) NightMode--;
            // Your own mindset finds its way back to the basic attitude you set.
            if (IsThis) Mindset += (Attitude - Mindset) * Homing;

            // The life path develops in stages, from baby to retirement. Each stage recolors the mindset.
            // (A rare reality that lives backwards begins in the evening of its life and ends as a newborn.)
            int phase = LifeCourse.PhaseAt(LivedTime, Physics.Lifespan);
            bool told = false;
            if (HasPhases && phase != Phase)
            {
                told = true;
                Phase = phase;
                Mindset = Math.Clamp(Mindset * 0.5 + Course.Mood[phase] * 0.5, -1, 1);
                Report(Kind.System, Rarity == Rarity.Backwards ? Younger(phase) : Course.Transition(phase, Ending));
            }
            FindColours();
            told |= Flutter();

            todo = (int)Physics.EventDensity + (r.NextDouble() < Physics.EventDensity % 1 ? 1 : 0);
            if (Rarity == Rarity.Moment) todo = 1;
            midCycle = true;
            // A new phase of life or a decision stands by itself; what happens in this cycle comes after it.
            if (told) return Passed(r);
        }
        // One experience at a time: however much a cycle holds, there is a step's quiet between any two of them.
        if (LateEffect()) return Passed(r);
        // An event that has to wait for its text holds the whole cycle: no subjective time passes meanwhile.
        if (todo > 0)
        {
            if (!Happening(r))
            {
                // Its day takes its course all the same, at almost the usual pace: after a while the reality
                // falls asleep, and the text is still owed when it wakes up.
                if (awakeSinceSleep + ++waitedSinceSleep * 3 / 4 >= 6 && r.NextDouble() < 0.3) EndDay(r);
                return false;
            }
            if (--todo > 0) return Passed(r);
        }
        midCycle = false;

        // "The light control goes straight into night mode when I cling to something for too long."
        if (Fixation >= 1 && NightMode == 0)
        {
            NightMode = 3;
            Fixation = 0;
            Report(Kind.System, stories.Signal("Night",r));
        }

        // "Suicide is a blue screen": rarely, a reality aborts before it has found its result.
        // Then it is worthless: no result and no feedback to the mind. Your own reality is exempt.
        if (!IsThis && Rarity == Rarity.None && Phase >= 2 && r.NextDouble() < AbortChance)
        {
            State = State.Aborted;
            Report(Kind.System, new("Suizid: Bluescreen, die Realität endet ohne Ergebnis und ohne Rückmeldung an den Geist", "Suicide: blue screen, the reality ends without a result and without feedback to the Mind"));
            return true;
        }

        // "Death is not an end, it means that the reality has found its result."
        if (SubjectiveTime >= Physics.Lifespan)
        {
            State = State.Completed;
            Report(Kind.System, new("hat ihr Ergebnis gefunden und ist abgeschlossen", "has found its result and is complete"));
            return true;
        }

        return Passed(r);
    }

    /// <summary>One step of its day has passed: after a while the reality falls asleep, if need be in the middle of a cycle.</summary>
    bool Passed(Random r)
    {
        if (++awakeSinceSleep >= 6 && r.NextDouble() < 0.3) EndDay(r);
        return true;
    }

    /// <summary>Before falling asleep, the reality tells the mind what it has experienced since its last sleep.</summary>
    void EndDay(Random r)
    {
        // A reality that only dreams never wakes, and a single moment has no days.
        if (Rarity is Rarity.Dreamer or Rarity.Moment) return;
        awakeSinceSleep = waitedSinceSleep = 0;
        if (goodSinceSleep + badSinceSleep == 0)
        {
            // A day spent waiting for its text has nothing to tell: it falls asleep at once.
            State = State.Sleeping;
            sleepRest = r.Next(2, 5);
            Rest("Sleep", r);
            return;
        }
        State = State.Reporting;
        feedbackRest = 1;
        LastFeedback = new Feedback(this, goodSinceSleep, badSinceSleep, Math.Round(insightSinceSleep, 1));
        int good = goodSinceSleep, bad = badSinceSleep;
        var feedback = stories.Signal("Feedback",r);
        Report(Kind.System, new($"{feedback.De}: {good}-mal Gutes, {bad}-mal Schlechtes",
                                $"{feedback.En}: {good}× good, {bad}× bad"));
        goodSinceSleep = badSinceSleep = 0;
        insightSinceSleep = 0;
    }

    /// <summary>
    /// The reality falls asleep or wakes up, and the log says so. That line comes from the system, not from the
    /// reality: it is always there, in plain words from the catalogue, it waits for nobody and need not be new.
    /// Windows only: what the reality itself has to say to it stands beside it, if the local AI has such a line
    /// ready (before it falls asleep, after it has woken up); otherwise it says nothing (see LocalAiPaths.cs).
    /// </summary>
    void Rest(string name, Random r)
    {
        var own = Alien ? null : LocalAi.Signal(name, r);
        if (own != null && name == "Sleep") Report(Kind.Signal, own);
        Report(name == "Sleep" ? Kind.Sleep : Kind.Wake, stories.Signal(name, r));
        if (own != null && name == "Wake") Report(Kind.Signal, own);
        DreamOfEarlier(name);
    }

    /// <summary>Something happens. False: its text is not written yet (local AI at 100 %), it has to be asked for again.</summary>
    bool Happening(Random r)
    {
        bool good, again = owed != null;
        double strength;
        string? group = null;
        if (owed is { } held) (good, strength, group) = held;
        else
        {
            // "The mindset is connected to what happens, even for things I have no influence on."
            double chanceGood = Math.Clamp(0.5 + Mindset * Physics.MindsetCoupling + (r.NextDouble() - 0.5) * Physics.Noise, 0, 1);
            good = r.NextDouble() < chanceGood;
            strength = 0.2 + r.NextDouble() * 0.8;
            if (Rarity == Rarity.Moment) strength = 1;
        }
        Txt text;

        // A premonition (perhaps via the quantum channel of another reality) comes true.
        EchoOrigin? origin = null;
        int storyStart = -1;
        Txt? continued = null, imagined = null;
        bool whole = false;
        if (!again && Premonition != null && Premonition.Good == good && SubjectiveTime >= Premonition.Due)
        {
            var p = Premonition;
            origin = p.Origin;
            // Foresight: what was foreseen long ago weighs more when it comes (see Abilities.cs).
            if (p.Due > 0) strength = Math.Max(strength, .8);
            text = p.Due > 0 ? Foreseen(p) : Txt.Both(en => en ? $"{p.Outcome.En} (the premonition was: \"{p.Thought.En}\")" : $"{p.Outcome.De} (Vorahnung war: \"{p.Thought.De}\")") with { Motif = p.Outcome.Motif, Generated = p.Outcome.Generated, Early = p.Outcome.Early, Whole = p.Outcome.Whole };
            Premonition = null;
        }
        // A rare reality dreams it, hears it as music, or remembers it from an earlier life (see Rare.cs).
        else if (!again && Rarity != Rarity.None && RareEvent(good, r, ref origin) is { } rare) text = rare;
        // A memory the Mind passes on comes up in a child (see Heirlooms.cs).
        // (It is the Mind's memory, not the child's own words: it comes up whole.)
        else if (!again && good && !Alien && Rarity == Rarity.None && HasPhases && Phase == 1 && stories.Gift?.Invoke(this) is { } gift) { text = gift; whole = true; }
        // Connectedness: a story that began in another reality goes on here (see Abilities.cs).
        else if (!again && good && handed is { } told && SubjectiveTime >= told.Due && Setting == Setting.Settled)
        {
            text = told.Scene.Text; origin = told.From; storyStart = -2; handed = null; continued = told.Where;
            if (told.Scene.Later != null && sequel == null && Open == null) sequel = (told.Scene.Later, SubjectiveTime + r.Next(3, 8), Moments.Count);
        }
        // Creative power: the moment is the making of a figure of a completely new kind.
        // (It takes a hand that is nearly sure: a baby or a child makes none.)
        else if (!again && good && SpeechStage >= Ages.Sentences && Create(strength) is { } made) text = made;
        // Windows only, local AI: the life comes back to the story it left open (see LocalAiStories.cs).
        else if (!again && Closing(good) is { } closing) (text, storyStart) = closing;
        else
        {
            Stories.Scene scene;
            // Windows only: with a share of 100 % for the local AI (only its texts) no story of the catalogue is continued either.
            if (LocalAi.SoleEvents && !Alien) sequel = null;
            // Connectedness: now and then the next part of a story is lived by another reality.
            if (!again && good && sequel is { } due && SubjectiveTime >= due.Due && Setting == Setting.Settled && PassStoryOn(due)) sequel = null;
            if (!again && good && sequel is { } next && SubjectiveTime>=next.Due && Setting==Setting.Settled)
            {
                scene = next.Scene;
                storyStart = next.Start;
                sequel = null;
            }
            else
            {
                // … and an event the model has no text for yet waits until it has one (see LocalAi.cs).
                int phase = AgePhase;
                group ??= stories.Group(Setting,phase,r);
                if (stories.Event(Setting,phase,group,good,r,seen,again) is { } drawn) scene = drawn;
                else { owed = (good,strength,group); return false; }
                owed = null;
            }
            // Each arc starts at the preceding part, even in a four-part story.
            text = scene.Text;
            // One story at a time (in the Afterglow their arcs never overlap): while one is open, none of the catalogue begins.
            if (sequel == null && scene.Later != null && Open == null)
                sequel = (scene.Later,SubjectiveTime+r.Next(3,8),Moments.Count);
            else if (sequel == null && scene.Later == null && storyStart < 0) text = PerhapsOpen(text, group, r);
        }

        // What a life can say follows its age: a baby only babbles, a child speaks its first words (see Ages.cs).
        if (!whole) text = Say(text);
        // Imagination: the symbol of a good moment may join with one this life has seen before.
        if (!again && good && origin == null) text = Imagine(text, out imagined);
        Live(text, strength, good, origin, storyStart, r);
        if (continued is { } where) Report(Kind.Signal, Txt.Both(en => en ? $"goes on with a story that began in {where.En}" : $"setzt eine Geschichte fort, die in {where.De} begann"));
        if (imagined != null) Report(Kind.Signal, imagined);
        return true;
    }

    /// <summary>An experience takes its place in the life: it counts, it colours the mindset, and it is told.</summary>
    void Live(Txt text, double strength, bool good, EchoOrigin? origin, int storyStart, Random r, Wing? wing = null)
    {
        if (good) { GoodCount++; goodSinceSleep++; } else { BadCount++; badSinceSleep++; }
        // Whoever goes round in circles in a faith gets nowhere: what happens adds next to nothing to what is
        // learned, and hardly a new point of light develops.
        bool circling = Setting == Setting.Belief;
        double learned = circling ? strength * .1 : strength;
        insightSinceSleep += learned;
        // What happens also colors the mindset in return. You steer "this reality" yourself with the mindset slider in its panel.
        // Your own mindset sways with what happens. What was to be expected moves it little, a surprise more: so in the
        // long run it stays around the attitude you set instead of drifting further in its direction.
        if (IsThis) Mindset = Math.Clamp(Mindset + ((good ? 1 : 0) - Math.Clamp(0.5 + Mindset * Physics.MindsetCoupling, 0, 1)) * 2 * Sway * strength, -1, 1);
        else Mindset = Math.Clamp(Mindset + (good ? 0.03 : -0.03) * strength + (r.NextDouble() - 0.5) * 0.06, -1, 1);
        Insight += learned;
        if (Points < MaxPoints && r.NextDouble() < (circling ? .1 : 1) * strength * (good ? 0.25 + 1.6 * Math.Pow(Math.Max(0, Mindset), 1.5) : 0.05)) Points++;
        Fixation = Math.Clamp(Fixation + (good ? -0.25 : 0.2) + (Mindset < -0.3 ? 0.1 : 0), 0, 1);
        // What a life takes home as its strongest experience is rather one it had words for: a moment of babble
        // counts half for that, one of first words three quarters.
        double weight = strength * (Alien ? 1 : text.Early == Ages.Babble ? .5 : text.Early == Ages.FirstWords ? .75 : 1);
        if (weight > strongest) { strongest = weight; coreExperience = text; Peak = Moments.Count; }
        Moments.Add(new(SubjectiveTime, Alien ? Cryptic.Ensure(text) : text, strength, good, origin, storyStart) { Wing = wing });
        Report(good ? Kind.Good : Kind.Bad, text);
        // The way out of the circle: something that another reality had a hunch of really happens here.
        if (circling && origin != null && r.NextDouble() < .12)
        {
            Freed = true;
            Report(Kind.Signal, new("lässt die eine Frage los und sieht sich um", "lets go of the one question and looks around"));
        }
    }

    /// <summary>A line about this reality that is not one of its experiences (a wish it brings home, see Wishes.cs).</summary>
    internal void Tell(Txt text) => Report(Kind.System, text);

    void Report(Kind kind, Txt text)
    {
        // Whatever an alien reality experiences can only be written down in its own script.
        if (Alien) text = Cryptic.Ensure(text);
        var e = new Entry(this, SubjectiveTime, kind, text);
        History.Add(e);
        if (History.Count > 40) History.RemoveAt(0);
        report(e);
    }

    public Result Result() =>
        new(Name, LifePath, SubjectiveTime, Math.Round(Insight, 1), Math.Round(Mindset, 2), GoodCount, BadCount, coreExperience);
}


/// <summary>"My waking reality is only a simulation of a larger whole, my actual being": the mind (der Geist).</summary>
partial class Mind
{
    readonly Stories stories = new();
    /// <summary>The wish the Mind carries (see Wishes.cs): events and life paths that fit it come a little more often.</summary>
    public Wish? Wish { get => stories.Wish; set => stories.Wish = value; }
    /// <summary>Asked for a memory the Mind passes on to a child (see Heirlooms.cs).</summary>
    public Func<Reality, Txt?>? Gift { get => stories.Gift; set => stories.Gift = value; }
    public static readonly Premonition[] Echoes = Stories.Echoes;

    readonly Random r;
    readonly Dictionary<Reality, double> clock = new();   // every reality gets computation time at its own rhythm
    readonly Dictionary<Reality, double> account = new();
    int number = 1;
    /// <summary>Seconds until the next new reality.</summary>
    public double NewRealityIn { get; private set; }

    public List<Reality> Active { get; } = new();
    public List<MemoryStar> Archive { get; } = new();
    /// <summary>
    /// The very first lives of a world are its childhood memories. Windows keeps every life in the Afterglow (the sky
    /// grows orbit by orbit); the web keeps these and the latest ones.
    /// </summary>
    public const int ChildhoodLives = 5;
    public long CompletedCount { get; private set; }
    public List<Entry> Log { get; } = new();
    public int FeedbackCount { get; private set; }
    public int Aborts { get; private set; }
    public double TotalInsight { get; private set; }
    public int MaxActive { get; set; } = 14;
    /// <summary>Around this many realities the mind settles: below it, new ones come quickly, above it only rarely.</summary>
    public int Equilibrium { get; set; } = 10;
    /// <summary>The mind has appeared (after the supernova) and begins to compute realities.</summary>
    public bool Awake { get; private set; }

    public event Action<Reality>? Started, Computed, Completed, Aborted;
    public event Action<Feedback>? ReportedBack;
    public event Action<Reality, Reality, Premonition>? Echo;
    /// <summary>Along an echo the two passed each other drawings: the things the sender got, and those the target got.</summary>
    public event Action<Reality, Reality, string[], string[]>? Traded;

    /// <summary>Only for preview pictures and for measuring: an Afterglow of so many lives, filled up with copies of those it has or cut down to its first ones.</summary>
    public void PreviewLives(int count)
    {
        // Fewer than the world has: a young sky, of the first lives only.
        if (Archive.Count > count) { Archive.RemoveRange(0, Archive.Count - count); CompletedCount = count; }
        var own = Archive.ToList();
        for (int block = 1; own.Count > 0 && Archive.Count < count; block++)
        {
            int shift = block * 100000;
            foreach (var star in own.TakeWhile(_ => Archive.Count < count))
                Archive.Add(star with { LifeId = star.LifeId + shift,
                    Events = star.Events.Select(e => e.Origin is { } o ? e with { Origin = new(o.LifeId + shift, o.Cycle) } : e).ToList() });
        }
        CompletedCount = Math.Max(CompletedCount, Archive.Count);
        if (Archive.Count > 0) nextLifeId = Math.Max(nextLifeId, Archive.Max(star => star.LifeId));
        for (int i = 0; i < Archive.Count; i++) Archive[i] = Archive[i] with { Number = CompletedCount - i };
    }

    /// <summary>
    /// Names this world, so that the file of its lives (LivesFile in SavedWorld.cs) is never taken for another world's.
    /// </summary>
    public long Mark { get; set; } = NewMark();
    public static long NewMark() => Random.Shared.NextInt64(1, 1L << 52);

    /// <summary>
    /// Lives that were kept elsewhere (see LivesFile in SavedWorld.cs) come back into the Afterglow, each once, the newest
    /// first. A life that is running again, or that belongs to a time this world has not reached, is left out: its file
    /// was written after the world was. Returns whether all of them belong here, each named once. "Foreign": they are
    /// the lives of another world (one of them bears the number of a life here and is not that life); none is taken.
    /// </summary>
    public bool Join(IReadOnlyList<MemoryStar> kept, out bool foreign)
    {
        var known = new Dictionary<int, int>();
        for (int i = 0; i < Archive.Count; i++) known.TryAdd(Archive[i].LifeId, i);
        foreign = kept.Any(star => known.TryGetValue(star.LifeId, out int at)
            && (Archive[at].Events.Count != star.Events.Count || Archive[at].Hue != star.Hue || Archive[at].Life.SubjectiveTime != star.Life.SubjectiveTime));
        if (foreign) return false;
        var running = Active.Select(i => i.LifeId).ToHashSet();
        var seen = new HashSet<int>();
        bool all = true;
        foreach (var star in kept)
        {
            if (star.LifeId > nextLifeId || star.Number > CompletedCount || running.Contains(star.LifeId) || !seen.Add(star.LifeId)) { all = false; continue; }
            // A world kept in between by a version that did not number its lives only guesses the numbers: the file knows them.
            if (known.TryGetValue(star.LifeId, out int at)) { if (Archive[at].Number != star.Number) Archive[at] = Archive[at] with { Number = star.Number }; }
            else Archive.Add(star);
        }
        Archive.Sort((a, b) => a.Number != b.Number ? b.Number.CompareTo(a.Number) : b.LifeId.CompareTo(a.LifeId));
        FindEarlier();   // a rare reality that remembers an earlier life finds it among them
        return all;
    }

    /// <summary>At first the mind computes nothing yet: it only begins after its supernova (see Awaken).</summary>
    public Mind(int seed) { r = new Random(seed); rareDice = new Random(seed ^ 0x52617265); wingDice = new Random(seed ^ 0x57696e67); BeginWings(); BeginAbilities(seed); }

    /// <summary>After the supernova: your own reality begins first, then the others follow one by one (see Spawn).</summary>
    public void Awaken()
    {
        if (Awake) return;
        Awake = true;
        StartThis(0.2);
        NewRealityIn = 2.5;
    }

    void AddToLog(Entry e)
    {
        Log.Add(e);
        if (Log.Count > 200) Log.RemoveAt(0);
    }

    /// <summary>Your own reality: our physics, 80 to 100 cycles long.</summary>
    void StartThis(double mindset) =>
        Start(new Reality(new("Diese Realität", "This reality"), Physics.Ours with { Lifespan = r.Next(80, 101) }, LifeCourse.You, mindset, true, AddToLog, stories));

    /// <summary>Average practice of the minds (0 to 1): the more, the fewer dark life paths.</summary>
    public double Practice;

    // Windows only, local AI at a share of 100 %: the kind of life path the next reality is waiting for.
    PathKind? owedKind;
    /// <summary>A new reality is due, but the local AI has not written its life path yet.</summary>
    public bool AwaitingPath => owedKind != null;

    /// <summary>A new reality begins. False: it has to wait for its life path (only if it may: "mayWait").</summary>
    public bool StartRandom(bool mayWait = false)
    {
        var kind = owedKind ?? LifeCourse.DrawKind(r, Practice);
        // Windows only, local AI at a share of 100 %: rather a path for which enough events lie ready (see LocalAiNeeds.cs).
        var course = LifeCourse.Pick(kind, r, stories, mayWait, LocalAi.SoleEvents ? Provided() : null);
        owedKind = course == null ? kind : null;
        if (course == null) return false;
        int n = ++number;
        var life = Reality.CreateRandom(new($"Realität {n}", $"Reality {n}"), r, AddToLog, stories, course);
        PerhapsRare(life);
        Start(life);
        if (life.Rarity != Rarity.None) life.Tell(Rare.Of(life.Rarity).Arises);
        return true;
    }

    int nextVoice, nextLifeId;

    void Start(Reality i)
    {
        i.LifeId = ++nextLifeId;
        i.Voice = nextVoice;
        nextVoice = (nextVoice+29)%80;
        Active.Add(i);
        clock[i] = 0.6 + r.NextDouble();
        account[i] = r.NextDouble();
        Started?.Invoke(i);
        // Windows only, while the local AI draws: now and then a new life has the handwriting of one that is long gone.
        if (LocalAi.Heritage(i, Archive) is { } earlier)
            AddToLog(new Entry(i, i.SubjectiveTime, Kind.Signal, Txt.Both(en => en
                ? $"draws in the handwriting of {earlier.En}, which is long gone: {i.Signs.MannerName()?.En}"
                : $"zeichnet in der Handschrift von {earlier.De}, die längst vergangen ist: {i.Signs.MannerName()?.De}")));
    }

    /// <summary>
    /// "There is no time, everything happens at once." There is no shared clock:
    /// the mind only hands out computation steps, each reality at its own fluctuating rhythm.
    /// "rate" only determines how fast we watch as observers.
    /// </summary>
    /// <summary>The normal speed (1×): so many steps a second for a life of average rhythm.</summary>
    public const double Normal = .12;
    /// <summary>At this speed new realities follow each other in the seconds written in Spawn. (At 1× it takes twice as long, as everything does.)</summary>
    public const double BirthPace = .24;

    double flowDone, flowOffered;
    /// <summary>The share of steps in which a life really moved on, lately (1: nobody has to wait).</summary>
    public double Flow => flowOffered > .5 ? Math.Clamp(flowDone / flowOffered, 0, 1) : 1;

    /// <param name="wish">The speed that is set, as a multiple of 1× (see FindPace).</param>
    public void Compute(double rate, double wish = 1)
    {
        // Windows only, local AI at a share of 100 %: how freely time flows right now, measured on the lives that
        // may have to wait for a text. Alien realities need no text; they keep the pace of the others, so they
        // neither run ahead nor fill the log alone.
        bool sole = LocalAi.Sole;
        flowDone *= .9995; flowOffered *= .9995;   // looks back over about half a minute
        if (!sole) flowDone = flowOffered = 0;
        double flow = Flow;
        LookAhead(wish);   // what the lives need from the model (see LocalAiNeeds.cs)
        // Time glides to the pace the texts allow, within about ten seconds at 1×: nobody is to see it jump.
        Pace += (paceGoal - Pace) * (1 - Math.Exp(-rate / Math.Max(.01, wish) / (10 * Normal)));
        rate *= Pace;
        foreach (var i in Active.ToList())
        {
            account[i] += rate * clock[i] * (0.3 + r.NextDouble() * 1.4) * (sole && i.OwnLines ? flow : 1);
            // Its text has come: it goes on at once, however slowly time runs (see FindPace). Only not straight after waking.
            if (i.Owing != null && i.TextReady && !i.JustWoke && i.State == State.Awake) account[i] = Math.Max(1, account[i]);
            while (account[i] >= 1 && i.State is not (State.Completed or State.Aborted))
            {
                account[i] -= 1;
                var before = i.State;
                bool counts = sole && !i.OwnLines && before == State.Awake;
                // Only an awake reality is computed further and can send out quantum echoes.
                bool moved = i.Step(r);
                // After waking it lies there quietly for a while (longer or shorter) before anything happens to it.
                if (before == State.Sleeping && i.State == State.Awake) account[i] = -(.3 + .9 * r.NextDouble());
                if (counts) { flowOffered++; if (moved) flowDone++; }
                if (moved)
                {
                    Computed?.Invoke(i);
                    // Once per cycle, however many steps it takes: perhaps an echo, perhaps the mood of another reality.
                    if (!i.MidCycle)
                    {
                        if (i.State == State.Awake && r.NextDouble() < 0.04) SendEcho(i);
                        PerhapsFeel(i);
                    }
                }
                if (before == State.Awake && i.State == State.Reporting && i.LastFeedback is { } rm)
                {
                    FeedbackCount++;
                    ReportedBack?.Invoke(rm);
                }
            }
            if (i.State == State.Completed)
            {
                Active.Remove(i);
                clock.Remove(i); account.Remove(i);   // nothing may stay behind for a finished reality
                var life = i.Result();
                CompletedCount++;
                TotalInsight += life.Insight;
                if (i.Moments.Count > 0)
                {
                    Archive.Insert(0, new(life, i.Physics.Hue, i.Moments, i.Peak, i.Alien, i.Voice, i.LifeId, i.IsThis) { Signs = i.Signs, Number = CompletedCount, Rarity = i.Rarity });
                }
                Completed?.Invoke(i);
                // When your own reality has found its result, a new one begins. You take your mindset with you.
                if (i.IsThis) StartThis(i.Attitude);
            }
            else if (i.State == State.Aborted)
            {
                // Blue screen: the reality disappears, its value is lost.
                Active.Remove(i);
                clock.Remove(i); account.Remove(i);
                Aborts++;
                Aborted?.Invoke(i);
            }
        }
    }

    /// <summary>
    /// "There are many more realities running in parallel, possibly infinitely many."
    /// After the supernova the realities appear one by one until an equilibrium of about ten is reached.
    /// Whenever one finishes, a new one follows after a while. Above the equilibrium a new one only comes rarely.
    /// </summary>
    public void Spawn(double seconds)
    {
        if (!Awake) return;
        // Windows only, local AI at a share of 100 %: the world grows with its collection. A new reality takes the
        // longer to come, the less a collection can say yet and the more the lives have to wait for their texts.
        // And beyond the first two none comes at all until the model writes enough for the lives there are and one
        // more at the speed that is set, the ready texts counted in (see LocalAiNeeds.cs).
        if (!Supplied && Active.Count >= SmallWorld) return;
        if (LocalAi.Sole && owedKind == null) seconds *= LocalAi.Growth * (Supplied ? 1 : Flow * Flow);
        NewRealityIn -= seconds;
        if (NewRealityIn > 0) return;
        int n = Active.Count;
        // … and a new reality that is due waits until its life path is written: it asks again shortly.
        if (n < MaxActive && (owedKind != null || n < Equilibrium || r.NextDouble() < 0.4) && !StartRandom(true)) { NewRealityIn = 1.5; return; }
        n = Active.Count;
        bool growing = CompletedCount == 0 && Aborts == 0;   // the first build-up after the supernova
        NewRealityIn = n < Equilibrium ? (growing ? 3.5 + r.NextDouble() * 3 : 5 + r.NextDouble() * 9) : 30 + r.NextDouble() * 40;
    }

    /// <summary>"The realities possibly communicate via quantum processes."</summary>
    void SendEcho(Reality sender)
    {
        // Whoever sleeps or is just falling asleep receives no echoes. Alien realities do not understand our thoughts.
        var targets = Active.Where(a => a != sender && a.State == State.Awake && a.Premonition == null && !a.Apart).ToList();
        if (targets.Count == 0) return;
        var target = targets[r.Next(targets.Count)];
        // Windows only: the local AI may contribute a premonition of its own (see LocalAi.cs).
        var written = LocalAi.Echo(r);
        if (written == null && LocalAi.SoleEchoes) return;   // only its texts: no echo until the model has one
        var v = (written ?? stories.Draw(Echoes,r)) with { Origin = new EchoOrigin(sender.LifeId, sender.SubjectiveTime) };
        v = PerhapsFar(v, target);   // foresight: now and then it reaches far ahead (see Abilities.cs)
        v = target.Hears(v);         // a baby or a child has it in its head the way it can think at its age
        target.Premonition = v;
        var from = sender.Name;
        AddToLog(new Entry(target, target.SubjectiveTime, Kind.Signal,
            Txt.Both(en => v.Due > 0
                ? (en ? $"A thought of something far ahead keeps circling: \"{v.Thought.En}\" (echo from {from.En})" : $"Ein Gedanke an etwas weit Entferntes kreist im Kopf: \"{v.Thought.De}\" (Echo aus {from.De})")
                : (en ? $"A thought keeps circling: \"{v.Thought.En}\" (echo from {from.En})" : $"Ein Gedanke kreist im Kopf: \"{v.Thought.De}\" (Echo aus {from.De})")) with { Generated = v.Thought.Generated }));
        Echo?.Invoke(sender, target, v);
        // Windows only, while the local AI draws: along the echo each of the two takes over what the other draws more clearly.
        var (toSender, toTarget) = LocalAi.Trade(sender, target);
        static Txt Clearer(int things, Txt like) => Txt.Both(en => en
            ? $"now draws {(things == 1 ? "one thing" : things + " things")} as clearly as {like.En}"
            : $"zeichnet {(things == 1 ? "ein Ding" : things + " Dinge")} jetzt so klar wie {like.De}");
        if (toTarget.Length > 0) AddToLog(new Entry(target, target.SubjectiveTime, Kind.Signal, Clearer(toTarget.Length, from)));
        if (toSender.Length > 0) AddToLog(new Entry(sender, sender.SubjectiveTime, Kind.Signal, Clearer(toSender.Length, target.Name)));
        if (toTarget.Length + toSender.Length > 0) Traded?.Invoke(sender, target, toSender, toTarget);
        // And their manners of drawing come closer; two that exchange echoes again and again find one of their own (see Dialects.cs).
        var (senderFound, targetFound) = LocalAi.Attune(sender, target);
        static Txt Found(Signs signs, Txt with) => Txt.Both(en => en
            ? $"has found a handwriting together with {with.En}: {signs.MannerName()?.En}"
            : $"hat mit {with.De} zu einer gemeinsamen Handschrift gefunden: {signs.MannerName()?.De}");
        if (targetFound) AddToLog(new Entry(target, target.SubjectiveTime, Kind.Signal, Found(target.Signs, from)));
        if (senderFound) AddToLog(new Entry(sender, sender.SubjectiveTime, Kind.Signal, Found(sender.Signs, target.Name)));
    }
}

/// <summary>
/// "There is not only me, but many others. They appeared to me as bright balls of light.
///  We could interact with each other, but we are still practising and finding out how it all works."
/// </summary>
class LightBall
{
    public required Txt Name { get; init; }
    public float Hue { get; init; }
    public bool IsYou { get; init; }        // this mind, i.e. you
    /// <summary>The name at the start of a sentence ("Dein Geist interagiert …").</summary>
    public Txt Subject => IsYou ? new("Dein Geist", "Your mind") : Name;
    /// <summary>The name after "mit" ("… interagiert mit deinem Geist").</summary>
    public Txt Object => IsYou ? new("deinem Geist", "your mind") : Name;
    /// <summary>The minds in the distance only join one by one after the supernova.</summary>
    public bool Present { get; set; }
    public double Skill { get; set; }      // 0 = completely unpractised, 1 = confident
    public int Attempts { get; set; }
    public int Hit { get; set; }
    public int Received { get; set; }
}

record Interaction(LightBall Sender, LightBall Target, bool Hit, double Strength)
{
    public Txt Manner => !Hit ? new("daneben", "missed") : Strength < 0.6 ? new("getroffen, aber sehr zart", "hit, but very gently")
                       : Strength > 1.4 ? new("getroffen, etwas zu fest", "hit, a little too hard") : new("getroffen, genau richtig", "hit, just right");
    public Txt Text => Txt.Both(en => en ? $"{Sender.Subject.En} interacts with {Target.Object.En}: {Manner.En}" : $"{Sender.Subject.De} interagiert mit {Target.Object.De}: {Manner.De}");
}

partial class Community
{
    readonly Random r;
    double nextAttempt = 2;

    public List<LightBall> Balls { get; } = new();
    public List<Interaction> History { get; } = new();
    public double AverageSkill => Balls.Where(b => b.Present).Select(b => b.Skill).DefaultIfEmpty(0).Average();

    /// <summary>Every mind begins unpractised: all of the practice is earned by interacting.</summary>
    public Community(Random r, int others)
    {
        this.r = r;
        Balls.Add(new LightBall { Name = new("dein Geist", "your mind"), Hue = 35, IsYou = true });
        for (int i = 1; i <= others; i++)
            Balls.Add(new LightBall { Name = new($"Geist {i}", $"Mind {i}"), Hue = r.Next(0, 360) });
    }

    /// <summary>From time to time a light ball tries to interact with another one (only among those already present).</summary>
    public Interaction? Practise(double step)
    {
        nextAttempt -= step;
        if (nextAttempt > 0) return null;
        nextAttempt = 2 + r.NextDouble() * 4;
        var present = Balls.Where(b => b.Present).ToList();
        if (present.Count < 2) return null;
        var sender = present[r.Next(present.Count)];
        var others = present.Where(b => b != sender).ToList();
        return Interact(sender, others[r.Next(others.Count)]);
    }

    public Interaction Interact(LightBall sender, LightBall target)
    {
        sender.Attempts++;
        // Whoever has practised little often misses ...
        bool hit = r.NextDouble() < 0.2 + 0.75 * sender.Skill;
        // ... and can hardly dose the force: sometimes too gentle, sometimes too hard.
        double strength = Math.Max(0.15, 1 + (r.NextDouble() * 2 - 1) * (1 - sender.Skill) * 0.9);
        return new Interaction(sender, target, hit, strength);
    }

    // The flight owns the pending result. Only arrival publishes it.
    public void Arrive(Interaction s)
    {
        var (sender, target, hit, _) = s;
        if (hit) { sender.Hit++; target.Received++; }

        // Only a hit is progress: the sender learns, and whoever is addressed learns how it feels. Your own mind learns a little more slowly.
        static double Pace(LightBall b) => b.IsYou ? 0.6 : 1;
        if (hit)
        {
            sender.Skill = Math.Min(1, sender.Skill + (1 - sender.Skill) * 0.05 * Pace(sender));
            target.Skill = Math.Min(1, target.Skill + (1 - target.Skill) * 0.015 * Pace(target));
        }

        History.Add(s);
        if (History.Count > 50) History.RemoveAt(0);
    }
}
