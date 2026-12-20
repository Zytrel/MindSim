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

enum Kind { Good, Bad, Signal }

// Keep only the identity and time of the sending life, never a reference
// back to a reality that may already have left the archive.
readonly record struct EchoOrigin(int LifeId, int Cycle);
record Moment(int Time, Txt Text, double Strength, bool Good, EchoOrigin? Origin = null);
record MemoryStar(Result Life, float Hue, IReadOnlyList<Moment> Events, int Peak, bool Alien, int Voice, int LifeId, bool IsThis);

record Entry(Reality Source, int Section, Kind Kind, Txt Text);

record Result(Txt Reality, Txt LifePath, int SubjectiveTime, double Insight,
                double MindsetAtEnd, int GoodCount, int BadCount, Txt CoreExperience);

/// <summary>What a reality reports back to the mind before falling asleep: what it has experienced since its last sleep.</summary>
record Feedback(Reality Sender, int GoodCount, int BadCount, double Insight);

class Reality
{
    // "With a good mindset, many good things often happen that I actually have no influence on."
    static readonly Txt[] GoodEvents = new[]
    {
        "Ein alter Freund meldet sich nach Jahren spontan~An old friend gets in touch out of the blue after years",
        "Es läuft einfach alles~Everything just works out",
        "Eine unerwartete Gelegenheit taucht auf~An unexpected opportunity turns up",
        "Jemand meldet sich, an den man gerade gedacht hat~Someone you were just thinking of gets in touch",
        "Eine Tür geht auf, an die man nicht geklopft hat~A door opens that you never knocked on",
        "Ein Fremder hält den letzten Bus auf~A stranger holds the last bus",
        "Im alten Mantel steckt noch Geld~There is still money in an old coat",
        "Jemand hat den verlorenen Schlüssel abgegeben~Someone has handed in the missing key",
        "Ein Brief kommt mit Jahren Verspätung an~A letter arrives years late",
        "Die ganze Straße riecht nach frischem Brot~The whole street smells of fresh bread",
        "Im Wartezimmer beginnt eine Freundschaft~A friendship begins in a waiting room",
        "Jemand hebt das letzte Stück Kuchen auf~Someone saves the last slice of cake",
        "Zwei fangen gleichzeitig an, sich zu entschuldigen~Two people start apologising at the same time",
        "Ein schiefer Ton bringt den ganzen Chor zum Lachen~One wrong note makes the whole choir laugh",
        "In einer Mauerritze blüht eine Sonnenblume~A sunflower blooms in a crack in the wall",
        "Jemand erinnert sich an ein kleines Versprechen~Someone remembers a small promise",
        "Ein Umweg führt zu einer Wiese voller Glühwürmchen~A detour leads to a meadow full of fireflies",
    }.Select(Txt.Pair).ToArray();

    // "With a bad mindset, bad things come out of the blue."
    static readonly Txt[] BadEvents = new[]
    {
        "Etwas geht aus heiterem Himmel kaputt~Something breaks out of the blue",
        "Ein Plan zerfällt ohne erkennbaren Grund~A plan falls apart for no apparent reason",
        "Ein Termin platzt ohne Vorwarnung~An appointment falls through without warning",
        "Etwas geht verloren, das eben noch da war~Something gets lost that was there a moment ago",
        "Ein Streit entsteht aus dem Nichts~An argument arises out of nowhere",
        "Der letzte Zug fährt vor der Nase weg~The last train pulls away a second too soon",
        "Ein Foto verblasst ausgerechnet an den Gesichtern~The faces are the first to fade in a photo",
        "Der Schlüssel bricht im Schloss ab~The key snaps in the lock",
        "Die Lieblingstasse zerspringt beim Abwasch~A favourite mug shatters in the sink",
        "Der Regen wäscht die Kreidezeichnung fort~Rain washes away a chalk drawing",
        "Ein vertrauter Laden ist über Nacht verschwunden~A familiar shop is gone overnight",
        "Ein Scherz trifft einen wunden Punkt~A joke touches a nerve",
        "Ein Geheimnis wird vor allen ausgeplaudert~A secret is blurted out in public",
        "Mitten in der Nacht tropft es von der Decke~Water drips from the ceiling in the dead of night",
        "Der Sturm fällt den alten Baum im Hof~A storm brings down the old tree in the yard",
        "Eine Nachricht geht an die falsche Person~A message goes to the wrong person",
        "Die Bühne bleibt leer, das Konzert fällt aus~The stage stays empty as the concert is called off",
    }.Select(Txt.Pair).ToArray();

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
    public bool HasPhases => !IsThis;
    public int Ending { get; }                    // which of the possible life evenings was drawn
    public Txt PhaseName => HasPhases ? Course.PhaseName(Phase, Ending) : Txt.Empty;
    public Txt Stage => HasPhases ? Course.Stage(Phase, Ending) : Txt.Empty;
    /// <summary>The surroundings this life is in right now (prison, street …). This reality is always settled.</summary>
    public Setting Setting => HasPhases ? Course.SettingAt(Phase, Ending) : Setting.Settled;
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

    Txt coreExperience = new("noch keine", "none yet");
    double strongest;
    int sleepRest, awakeSinceSleep, feedbackRest;
    int goodSinceSleep, badSinceSleep;
    double insightSinceSleep;

    /// <summary>The feedback the reality is currently sending to the mind (only in the Reporting state).</summary>
    public Feedback? LastFeedback { get; private set; }
    public bool Resting => State == State.Sleeping;
    readonly Action<Entry> report;

    public Reality(Txt name, Physics physics, LifeCourse course, double mindset, bool isThis, Action<Entry> report, int ending = 0)
    {
        Name = name; Physics = physics; Course = course; Mindset = mindset; IsThis = isThis; this.report = report;
        Ending = ending;
    }

    /// <summary>A new reality with random physics and a random life path. The mindset starts at the path's basic mood.</summary>
    public static Reality CreateRandom(Txt name, Random r, Action<Entry> report, double practice = 0)
    {
        var course = LifeCourse.Pick(r, practice);
        double mindset = Math.Round(Math.Clamp(course.Mood[0] + r.NextDouble() * 0.8 - 0.4, -1, 1), 2);
        return new(name, Physics.Randomized(r), course, mindset, false, report, r.Next(course.Endings.Length));
    }

    /// <summary>
    /// The mind gives this reality one computation step. Returns true if the reality actually
    /// moved on (subjective time passed), otherwise false.
    /// </summary>
    public bool Step(Random r)
    {
        if (State is State.Completed or State.Aborted) return false;

        // "As soon as I sleep, the reality pauses." No subjective time passes, and the reality
        // interacts with nothing: no events, no quantum echoes, no mindset that shifts. It rests.
        if (State == State.Sleeping)
        {
            if (--sleepRest <= 0) { State = State.Awake; Report(Kind.Signal, new("wacht auf, die Realität läuft weiter", "wakes up, the reality continues")); }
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
                Report(Kind.Signal, new("schläft ein, ruht und pausiert", "falls asleep, rests and pauses"));
            }
            return false;
        }

        SubjectiveTime++;
        if (NightMode > 0) NightMode--;

        // The life path develops in stages, from baby to retirement. Each stage recolors the mindset.
        int phase = LifeCourse.PhaseAt(SubjectiveTime, Physics.Lifespan);
        if (HasPhases && phase != Phase)
        {
            Phase = phase;
            Mindset = Math.Clamp(Mindset * 0.5 + Course.Mood[phase] * 0.5, -1, 1);
            Report(Kind.Signal, Course.Transition(phase, Ending));
        }

        int count = (int)Physics.EventDensity + (r.NextDouble() < Physics.EventDensity % 1 ? 1 : 0);
        for (int i = 0; i < count; i++) Happening(r);

        // "The light control goes straight into night mode when I cling to something for too long."
        if (Fixation >= 1 && NightMode == 0)
        {
            NightMode = 3;
            Fixation = 0;
            Report(Kind.Signal, new("Zu lange festgehangen: Die Lichtsteuerung springt direkt in den Nachtmodus", "Stuck for too long: the light control jumps straight into night mode"));
        }

        // "Suicide is a blue screen": rarely, a reality aborts before it has found its result.
        // Then it is worthless: no result and no feedback to the mind. Your own reality is exempt.
        if (!IsThis && Phase >= 2 && r.NextDouble() < AbortChance)
        {
            State = State.Aborted;
            Report(Kind.Signal, new("Suizid: Bluescreen, die Realität endet ohne Ergebnis und ohne Rückmeldung an den Geist", "Suicide: blue screen, the reality ends without a result and without feedback to the Mind"));
            return true;
        }

        // "Death is not an end, it means that the reality has found its result."
        if (SubjectiveTime >= Physics.Lifespan)
        {
            State = State.Completed;
            Report(Kind.Signal, new("hat ihr Ergebnis gefunden und ist abgeschlossen", "has found its result and is complete"));
            return true;
        }

        if (++awakeSinceSleep >= 6 && r.NextDouble() < 0.3)
        {
            // Before falling asleep, it tells the mind what it has experienced since its last sleep.
            State = State.Reporting;
            feedbackRest = 1;
            awakeSinceSleep = 0;
            LastFeedback = new Feedback(this, goodSinceSleep, badSinceSleep, Math.Round(insightSinceSleep, 1));
            int good = goodSinceSleep, bad = badSinceSleep;
            Report(Kind.Signal, Txt.Both(en => en ? $"sends feedback to the Mind before sleeping: {good}× good, {bad}× bad"
                                                  : $"schickt vor dem Schlafen eine Rückmeldung an den Geist: {good}-mal Gutes, {bad}-mal Schlechtes"));
            goodSinceSleep = badSinceSleep = 0;
            insightSinceSleep = 0;
        }
        return true;
    }

    void Happening(Random r)
    {
        // "The mindset is connected to what happens, even for things I have no influence on."
        double chanceGood = Math.Clamp(0.5 + Mindset * Physics.MindsetCoupling + (r.NextDouble() - 0.5) * Physics.Noise, 0, 1);
        bool good = r.NextDouble() < chanceGood;
        double strength = 0.2 + r.NextDouble() * 0.8;
        Txt text = (HasPhases ? Course.EventText(Phase, Ending, good, r) : null) ?? (good ? GoodEvents[r.Next(GoodEvents.Length)] : BadEvents[r.Next(BadEvents.Length)]);

        // A premonition (perhaps via the quantum channel of another reality) comes true.
        EchoOrigin? origin = null;
        if (Premonition != null && Premonition.Good == good)
        {
            var p = Premonition;
            origin = p.Origin;
            text = Txt.Both(en => en ? $"{p.Outcome.En} (the premonition was: \"{p.Thought.En}\")" : $"{p.Outcome.De} (Vorahnung war: \"{p.Thought.De}\")");
            Premonition = null;
        }

        if (good) { GoodCount++; goodSinceSleep++; } else { BadCount++; badSinceSleep++; }
        insightSinceSleep += strength;
        // What happens also colors the mindset in return. You steer "this reality" yourself with the mindset slider in its panel.
        if (!IsThis) Mindset = Math.Clamp(Mindset + (good ? 0.03 : -0.03) * strength + (r.NextDouble() - 0.5) * 0.06, -1, 1);
        Insight += strength;
        Fixation = Math.Clamp(Fixation + (good ? -0.25 : 0.2) + (Mindset < -0.3 ? 0.1 : 0), 0, 1);
        if (strength > strongest) { strongest = strength; coreExperience = text; Peak = Moments.Count; }
        Moments.Add(new(SubjectiveTime, Alien ? Cryptic.Ensure(text) : text, strength, good, origin));
        Report(good ? Kind.Good : Kind.Bad, text);
    }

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

record Premonition(Txt Thought, Txt Outcome, bool Good, EchoOrigin? Origin = null);

/// <summary>"My waking reality is only a simulation of a larger whole, my actual being": the mind (der Geist).</summary>
class Mind
{
    public static readonly Premonition[] Echoes =
    {
        new(new("Ich stelle noch eine Tasse hin", "I’ll set out another cup"), new("Ein alter Freund steht vor der Tür", "An old friend is at the door"), true),
        new(new("Woher kenne ich diese Melodie?", "How do I know this tune?"), new("Die Spieluhr aus der Kindheit taucht wieder auf", "A childhood music box turns up"), true),
        new(new("Heute bleibe ich länger wach", "I’ll stay up late tonight"), new("Polarlichter über den Dächern", "Northern lights dance above the rooftops"), true),
        new(new("Ich sollte das Buch noch einmal aufschlagen", "I should open that book again"), new("Zwischen den Seiten liegt ein Liebesbrief", "A love letter lies between the pages"), true),
        new(new("Ich muss zur alten Brücke", "I need to go to the old bridge"), new("Dort wartet jemand mit zwei Angelruten", "Someone is waiting there with two fishing rods"), true),
        new(new("Wo sind die Kerzen?", "Where are the candles?"), new("Im ganzen Viertel fällt der Strom aus", "The whole neighbourhood loses power"), false),
        new(new("Heute lieber die Treppe", "I’ll take the stairs today"), new("Der Aufzug bleibt zwischen zwei Etagen stecken", "The lift gets stuck between floors"), false),
        new(new("Habe ich das Fenster zugemacht?", "Did I close the window?"), new("Ein Windstoß fegt alle Noten vom Klavier", "A gust sweeps the sheet music off the piano"), false),
        new(new("Ich sollte mir die Nummer aufschreiben", "I should write that number down"), new("Das Handy landet im Wasser", "The phone falls into the water"), false),
        new(new("Es ist so still im Garten", "The garden is so quiet"), new("Das Nest liegt unter dem Apfelbaum", "The nest lies beneath the apple tree"), false),
        new(new("Ich sollte den Koffer markieren", "I should mark my suitcase"), new("Ein Fremder nimmt den falschen Koffer mit", "A stranger walks off with the wrong suitcase"), false),
        new(new("Ich sollte mal wieder an ihn denken", "I should think of him again"), new("Ein alter Freund meldet sich nach Jahren spontan", "An old friend gets in touch out of the blue after years"), true),
        new(new("Heute nimm lieber einen Schirm mit", "Better take an umbrella today"), new("Ein Wolkenbruch aus heiterem Himmel", "A cloudburst out of a clear sky"), false),
        new(new("Heute wird etwas gut", "Something good will happen today"), new("Es läuft einfach alles", "Everything just works out"), true),
    };

    readonly Random r;
    readonly Dictionary<Reality, double> clock = new();   // every reality gets computation time at its own rhythm
    readonly Dictionary<Reality, double> account = new();
    int number = 1;
    /// <summary>Seconds until the next new reality.</summary>
    public double NewRealityIn { get; private set; }

    public List<Reality> Active { get; } = new();
    public List<MemoryStar> Archive { get; } = new();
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

    /// <summary>At first the mind computes nothing yet: it only begins after its supernova (see Awaken).</summary>
    public Mind(int seed) => r = new Random(seed);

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
        Start(new Reality(new("Diese Realität", "This reality"), Physics.Ours with { Lifespan = r.Next(80, 101) }, LifeCourse.You, mindset, true, AddToLog));

    /// <summary>Average practice of the minds (0 to 1): the more, the fewer dark life paths.</summary>
    public double Practice;

    public void StartRandom()
    {
        int n = ++number;
        Start(Reality.CreateRandom(new($"Realität {n}", $"Reality {n}"), r, AddToLog, Practice));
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
    }

    /// <summary>
    /// "There is no time, everything happens at once." There is no shared clock:
    /// the mind only hands out computation steps, each reality at its own fluctuating rhythm.
    /// "rate" only determines how fast we watch as observers.
    /// </summary>
    public void Compute(double rate)
    {
        foreach (var i in Active.ToList())
        {
            account[i] += rate * clock[i] * (0.3 + r.NextDouble() * 1.4);
            while (account[i] >= 1 && i.State is not (State.Completed or State.Aborted))
            {
                account[i] -= 1;
                var before = i.State;
                // Only an awake reality is computed further and can send out quantum echoes.
                if (i.Step(r))
                {
                    Computed?.Invoke(i);
                    if (i.State == State.Awake && r.NextDouble() < 0.04) SendEcho(i);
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
                    Archive.Insert(0, new(life, i.Physics.Hue, i.Moments, i.Peak, i.Alien, i.Voice, i.LifeId, i.IsThis));
                    if (Archive.Count > 24) Archive.RemoveAt(24);
                }
                Completed?.Invoke(i);
                // When your own reality has found its result, a new one begins. You take your mindset with you.
                if (i.IsThis) StartThis(i.Mindset);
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
        NewRealityIn -= seconds;
        if (NewRealityIn > 0) return;
        int n = Active.Count;
        if (n < MaxActive && (n < Equilibrium || r.NextDouble() < 0.4)) StartRandom();
        n = Active.Count;
        bool growing = CompletedCount == 0 && Aborts == 0;   // the first build-up after the supernova
        NewRealityIn = n < Equilibrium ? (growing ? 3.5 + r.NextDouble() * 3 : 5 + r.NextDouble() * 9) : 30 + r.NextDouble() * 40;
    }

    /// <summary>"The realities possibly communicate via quantum processes."</summary>
    void SendEcho(Reality sender)
    {
        // Whoever sleeps or is just falling asleep receives no echoes. Alien realities do not understand our thoughts.
        var targets = Active.Where(a => a != sender && a.State == State.Awake && a.Premonition == null && !a.Alien).ToList();
        if (targets.Count == 0) return;
        var target = targets[r.Next(targets.Count)];
        var v = Echoes[r.Next(Echoes.Length)] with { Origin = new EchoOrigin(sender.LifeId, sender.SubjectiveTime) };
        target.Premonition = v;
        var from = sender.Name;
        AddToLog(new Entry(target, target.SubjectiveTime, Kind.Signal,
            Txt.Both(en => en ? $"A thought keeps circling: \"{v.Thought.En}\" (echo from {from.En})" : $"Ein Gedanke kreist im Kopf: \"{v.Thought.De}\" (Echo aus {from.De})")));
        Echo?.Invoke(sender, target, v);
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

class Community
{
    readonly Random r;
    double nextAttempt = 2;

    public List<LightBall> Balls { get; } = new();
    public List<Interaction> History { get; } = new();
    public double AverageSkill => Balls.Where(b => b.Present).Select(b => b.Skill).DefaultIfEmpty(0).Average();

    public Community(Random r, int others)
    {
        this.r = r;
        Balls.Add(new LightBall { Name = new("dein Geist", "your mind"), Hue = 35, IsYou = true, Skill = 0.15 });
        for (int i = 1; i <= others; i++)
            Balls.Add(new LightBall { Name = new($"Geist {i}", $"Mind {i}"), Hue = r.Next(0, 360), Skill = r.NextDouble() * 0.3 });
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
