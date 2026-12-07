// The model behind the 3D view. Every rule here traces back to a line in the theory notes (Thesen.md).
namespace MindSim;

// Reporting: shortly before falling asleep, the reality sends the Self feedback about what it has experienced.
// Aborted: "Suicide is a blue screen." The reality ends without a result, nothing returns to the Self.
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

record Entry(Reality Source, int Section, Kind Kind, string Text);

record Result(string Reality, string LifePath, int SubjectiveTime, double Insight,
                double MindsetAtEnd, int GoodCount, int BadCount, string CoreExperience);

/// <summary>What a reality reports back to the Self before falling asleep: what it has experienced since its last sleep.</summary>
record Feedback(Reality Sender, int GoodCount, int BadCount, double Insight);

class Reality
{
    // "With a good mindset, many good things often happen that I actually have no influence on."
    static readonly string[] GoodEvents =
    {
        "Ein alter Freund meldet sich nach Jahren spontan",
        "Es läuft einfach alles",
        "Eine unerwartete Gelegenheit taucht auf",
        "Jemand meldet sich, an den man gerade gedacht hat",
        "Eine Tür geht auf, an die man nicht geklopft hat",
    };

    // "With a bad mindset, bad things come out of the blue."
    static readonly string[] BadEvents =
    {
        "Etwas geht aus heiterem Himmel kaputt",
        "Ein Plan zerfällt ohne erkennbaren Grund",
        "Ein Termin platzt ohne Vorwarnung",
        "Etwas geht verloren, das eben noch da war",
        "Ein Streit entsteht aus dem Nichts",
    };

    /// <summary>Chance per cycle that a reality aborts (rare: about one in twenty experiences it at some point).</summary>
    public static double AbortChance = 0.001;

    public string Name { get; }
    public LifeCourse Course { get; }
    public string LifePath => Course.Name;
    /// <summary>Life phase 0 to 4: baby, childhood, youth, adulthood, retirement (alien paths have their own phases).</summary>
    public int Phase { get; private set; }
    /// <summary>This reality (you) has no life phases: its path is not predetermined.</summary>
    public bool HasPhases => !IsThis;
    public int Ending { get; }                    // which of the possible life evenings was drawn
    public string PhaseName => HasPhases ? Course.PhaseName(Phase, Ending) : "";
    public string Stage => HasPhases ? Course.Stage(Phase, Ending) : "";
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
    public List<Entry> History { get; } = new();

    string coreExperience = "noch keine";
    double strongest;
    int sleepRest, awakeSinceSleep, feedbackRest;
    int goodSinceSleep, badSinceSleep;
    double insightSinceSleep;

    /// <summary>The feedback the reality is currently sending to the Self (only in the Reporting state).</summary>
    public Feedback? LastFeedback { get; private set; }
    public bool Resting => State == State.Sleeping;
    readonly Action<Entry> report;

    public Reality(string name, Physics physics, LifeCourse course, double mindset, bool isThis, Action<Entry> report, int ending = 0)
    {
        Name = name; Physics = physics; Course = course; Mindset = mindset; IsThis = isThis; this.report = report;
        Ending = ending;
    }

    /// <summary>A new reality with random physics and a random life path. The mindset starts at the path's basic mood.</summary>
    public static Reality CreateRandom(string name, Random r, Action<Entry> report)
    {
        var course = LifeCourse.Pick(r);
        double mindset = Math.Round(Math.Clamp(course.Mood[0] + r.NextDouble() * 0.8 - 0.4, -1, 1), 2);
        return new(name, Physics.Randomized(r), course, mindset, false, report, r.Next(course.Endings.Length));
    }

    /// <summary>
    /// The Self gives this reality one computation step. Returns true if the reality actually
    /// moved on (subjective time passed), otherwise false.
    /// </summary>
    public bool Step(Random r)
    {
        if (State is State.Completed or State.Aborted) return false;

        // "As soon as I sleep, the reality pauses." No subjective time passes, and the reality
        // interacts with nothing: no events, no quantum echoes, no mindset that shifts. It rests.
        if (State == State.Sleeping)
        {
            if (--sleepRest <= 0) { State = State.Awake; Report(Kind.Signal, "wacht auf, die Realität läuft weiter"); }
            return false;
        }

        // Before falling asleep: the feedback flows to the Self. Then the reality falls asleep.
        if (State == State.Reporting)
        {
            if (--feedbackRest <= 0)
            {
                State = State.Sleeping;
                sleepRest = r.Next(2, 5);
                LastFeedback = null;
                Report(Kind.Signal, "schläft ein, ruht und pausiert");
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
            Report(Kind.Signal, "Zu lange festgehangen: Die Lichtsteuerung springt direkt in den Nachtmodus");
        }

        // "Suicide is a blue screen": rarely, a reality aborts before it has found its result.
        // Then it is worthless: no result and no feedback to the Self. Your own reality is exempt.
        if (!IsThis && Phase >= 2 && r.NextDouble() < AbortChance)
        {
            State = State.Aborted;
            Report(Kind.Signal, "Suizid: Bluescreen, die Realität endet ohne Ergebnis und ohne Rückmeldung ans Selbst");
            return true;
        }

        // "Death is not an end, it means that the reality has found its result."
        if (SubjectiveTime >= Physics.Lifespan)
        {
            State = State.Completed;
            Report(Kind.Signal, "hat ihr Ergebnis gefunden und ist abgeschlossen");
            return true;
        }

        if (++awakeSinceSleep >= 6 && r.NextDouble() < 0.3)
        {
            // Before falling asleep, it tells the Self what it has experienced since its last sleep.
            State = State.Reporting;
            feedbackRest = 1;
            awakeSinceSleep = 0;
            LastFeedback = new Feedback(this, goodSinceSleep, badSinceSleep, Math.Round(insightSinceSleep, 1));
            Report(Kind.Signal, $"schickt vor dem Schlafen eine Rückmeldung ans Selbst: {goodSinceSleep}-mal Gutes, {badSinceSleep}-mal Schlechtes");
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
        string text = (HasPhases ? Course.EventText(Phase, Ending, good, r) : null) ?? (good ? GoodEvents[r.Next(GoodEvents.Length)] : BadEvents[r.Next(BadEvents.Length)]);

        // A premonition (perhaps via the quantum channel of another reality) comes true.
        if (Premonition != null && Premonition.Good == good)
        {
            text = $"{Premonition.Outcome} (Vorahnung war: \"{Premonition.Thought}\")";
            Premonition = null;
        }

        if (good) { GoodCount++; goodSinceSleep++; } else { BadCount++; badSinceSleep++; }
        insightSinceSleep += strength;
        // What happens also colors the mindset in return. You steer "this reality" yourself with the arrow keys.
        if (!IsThis) Mindset = Math.Clamp(Mindset + (good ? 0.03 : -0.03) * strength + (r.NextDouble() - 0.5) * 0.06, -1, 1);
        Insight += strength;
        Fixation = Math.Clamp(Fixation + (good ? -0.25 : 0.2) + (Mindset < -0.3 ? 0.1 : 0), 0, 1);
        if (strength > strongest) { strongest = strength; coreExperience = text; }
        Report(good ? Kind.Good : Kind.Bad, text);
    }

    void Report(Kind kind, string text)
    {
        var e = new Entry(this, SubjectiveTime, kind, text);
        History.Add(e);
        if (History.Count > 40) History.RemoveAt(0);
        report(e);
    }

    public Result Result() =>
        new(Name, LifePath, SubjectiveTime, Math.Round(Insight, 1), Math.Round(Mindset, 2), GoodCount, BadCount, coreExperience);
}

record Premonition(string Thought, string Outcome, bool Good);

/// <summary>"My waking reality is only a simulation of a larger whole, my actual self."</summary>
class Self
{
    // "On the way to school the thought 'I need a saw' kept circling in my head.
    //  After school my bike was locked with a stranger's lock."
    public static readonly Premonition[] Echoes =
    {
        new("Ich brauche eine Säge", "Das Fahrrad ist mit einem fremden Schloss abgeschlossen", false),
        new("Ich sollte mal wieder an ihn denken", "Ein alter Freund meldet sich nach Jahren spontan", true),
        new("Heute nimm lieber einen Schirm mit", "Ein Wolkenbruch aus heiterem Himmel", false),
        new("Heute wird etwas gut", "Es läuft einfach alles", true),
    };

    readonly Random r;
    readonly Dictionary<Reality, double> clock = new();   // every reality gets computation time at its own rhythm
    readonly Dictionary<Reality, double> account = new();
    int number = 1;
    /// <summary>Seconds until the next new reality (random, about 30).</summary>
    public double NewRealityIn { get; private set; } = 30;

    public List<Reality> Active { get; } = new();
    public List<Result> Results { get; } = new();
    public List<Entry> Log { get; } = new();
    public int FeedbackCount { get; private set; }
    public int Aborts { get; private set; }
    public double TotalInsight => Results.Sum(e => e.Insight);
    public int MaxActive { get; set; } = 14;

    public event Action<Reality>? Started, Computed, Completed, Aborted;
    public event Action<Feedback>? ReportedBack;
    public event Action<Reality, Reality, Premonition>? Echo;

    public Self(int seed)
    {
        r = new Random(seed);
        StartThis(0.2);
        for (int i = 0; i < 6; i++) StartRandom();
    }

    void AddToLog(Entry e)
    {
        Log.Add(e);
        if (Log.Count > 200) Log.RemoveAt(0);
    }

    /// <summary>Your own reality: our physics, 80 to 100 cycles long.</summary>
    void StartThis(double mindset) =>
        Start(new Reality("Diese Realität", Physics.Ours with { Lifespan = r.Next(80, 101) }, LifeCourse.You, mindset, true, AddToLog));

    public void StartRandom() => Start(Reality.CreateRandom($"Realität {++number}", r, AddToLog));

    void Start(Reality i)
    {
        Active.Add(i);
        clock[i] = 0.6 + r.NextDouble();
        account[i] = r.NextDouble();
        Started?.Invoke(i);
    }

    /// <summary>
    /// "There is no time, everything happens at once." There is no shared clock:
    /// the Self only hands out computation steps, each reality at its own fluctuating rhythm.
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
                    if (i.State == State.Awake && r.NextDouble() < 0.025) SendEcho(i);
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
                Results.Add(i.Result());
                Completed?.Invoke(i);
                // When your own reality has found its result, a new one begins. You take your mindset with you.
                if (i.IsThis) StartThis(i.Mindset);
            }
            else if (i.State == State.Aborted)
            {
                // Blue screen: the reality disappears, its value is lost.
                Active.Remove(i);
                Aborts++;
                Aborted?.Invoke(i);
            }
        }
    }

    /// <summary>
    /// "There are many more realities running in parallel, possibly infinitely many."
    /// About every 30 seconds, randomly distributed, the Self begins a new reality.
    /// </summary>
    public void Spawn(double seconds)
    {
        NewRealityIn -= seconds;
        if (Active.Count == 0) NewRealityIn = Math.Min(NewRealityIn, 3);
        if (NewRealityIn > 0) return;
        if (Active.Count < MaxActive) StartRandom();
        NewRealityIn = 18 + r.NextDouble() * 24;
    }

    /// <summary>"The realities possibly communicate via quantum processes."</summary>
    void SendEcho(Reality sender)
    {
        // Whoever sleeps or is just falling asleep receives no echoes. Alien realities do not understand our thoughts.
        var targets = Active.Where(a => a != sender && a.State == State.Awake && a.Premonition == null && a.Course.Kind != PathKind.Alien).ToList();
        if (targets.Count == 0) return;
        var target = targets[r.Next(targets.Count)];
        var v = Echoes[r.Next(Echoes.Length)];
        target.Premonition = v;
        AddToLog(new Entry(target, target.SubjectiveTime, Kind.Signal, $"Ein Gedanke kreist im Kopf: \"{v.Thought}\" (Echo aus {sender.Name})"));
        Echo?.Invoke(sender, target, v);
    }
}

/// <summary>
/// "There is not only me, but many others. They appeared to me as bright balls of light.
///  We could interact with each other, but we are still practising and finding out how it all works."
/// </summary>
class LightBall
{
    public required string Name { get; init; }
    public float Hue { get; init; }
    public bool IsYou { get; init; }        // this Self, i.e. you
    public double Skill { get; set; }      // 0 = completely unpractised, 1 = confident
    public int Attempts { get; set; }
    public int Hit { get; set; }
    public int Received { get; set; }
}

record Interaction(LightBall Sender, LightBall Target, bool Hit, double Strength)
{
    public string Manner => !Hit ? "daneben" : Strength < 0.6 ? "getroffen, aber sehr zart"
                       : Strength > 1.4 ? "getroffen, etwas zu fest" : "getroffen, genau richtig";
    public string Text => $"{Sender.Name} interagiert mit {Target.Name}: {Manner}";
}

class Community
{
    readonly Random r;
    double nextAttempt = 2;

    public List<LightBall> Balls { get; } = new();
    public List<Interaction> History { get; } = new();
    public double AverageSkill => Balls.Average(b => b.Skill);

    public Community(Random r, int others)
    {
        this.r = r;
        Balls.Add(new LightBall { Name = "dein Selbst", Hue = 35, IsYou = true, Skill = 0.15 });
        for (int i = 1; i <= others; i++)
            Balls.Add(new LightBall { Name = $"Selbst {i}", Hue = r.Next(0, 360), Skill = r.NextDouble() * 0.3 });
    }

    /// <summary>From time to time a light ball tries to interact with another one.</summary>
    public Interaction? Practise(double step)
    {
        nextAttempt -= step;
        if (nextAttempt > 0) return null;
        nextAttempt = 2 + r.NextDouble() * 4;
        var sender = Balls[r.Next(Balls.Count)];
        var others = Balls.Where(b => b != sender).ToList();
        return Interact(sender, others[r.Next(others.Count)]);
    }

    public Interaction Interact(LightBall sender, LightBall target)
    {
        sender.Attempts++;
        // Whoever has practised little often misses ...
        bool hit = r.NextDouble() < 0.2 + 0.75 * sender.Skill;
        // ... and can hardly dose the force: sometimes too gentle, sometimes too hard.
        double strength = Math.Max(0.15, 1 + (r.NextDouble() * 2 - 1) * (1 - sender.Skill) * 0.9);
        if (hit) { sender.Hit++; target.Received++; }

        // Every attempt is practice. Whoever is addressed also learns how it feels.
        sender.Skill = Math.Min(1, sender.Skill + (1 - sender.Skill) * (hit ? 0.05 : 0.025));
        if (hit) target.Skill = Math.Min(1, target.Skill + (1 - target.Skill) * 0.015);

        var s = new Interaction(sender, target, hit, strength);
        History.Add(s);
        if (History.Count > 50) History.RemoveAt(0);
        return s;
    }
}
