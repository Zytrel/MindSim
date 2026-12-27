// How much the local AI writes, and how fast the lives may run on it (Windows version only).
//
// Two hands (only for trying out, MINDSIM_AI_HANDS=2): while the lives lack texts, the model writes two kinds of event
// at once. Measured on a GTX 970 with Gemma 4 E4B it gains nothing: 41 lines of events in three minutes, one after the
// other 44, and every single text takes about twice as long, because one answer stands still while the other request
// is being read. On a card that holds a whole model with room to spare it may be otherwise.
//
// The pace: at a share of 100 % every event needs a text of the model, and how many it writes a minute depends on the
// computer. So the writing is measured, and time runs as fast as the texts allow: what the lives need next is set
// against what lies ready and what will be written meanwhile. The slider stays what you wish for. Without this, lives
// ran at full pace into the next missing text and stood still there.
namespace MindSim;

static partial class LocalAi
{
    // ---------------------------------------------------------------- Two hands

    /// <summary>So many requests the engine works on at once (for trying things out: MINDSIM_AI_HANDS=2).</summary>
    static readonly int Hands = int.TryParse(Environment.GetEnvironmentVariable("MINDSIM_AI_HANDS"), out int n) ? Math.Clamp(n, 1, 2) : 1;

    /// <summary>The kinds of event that are being written right now. (Under "gate".)</summary>
    static readonly HashSet<string> inHand = new();
    static int sinceOther;      // batches of events since anything else had its turn
    static int sinceStory = 3;  // and since the last ending of an open story
    /// <summary>The engine has given a first answer since it was started: until then one hand alone gets it sooner.</summary>
    static volatile bool warm;
    static Thread? helper;
    /// <summary>What the second hand is writing, or null.</summary>
    public static volatile Piece? DoingToo;

    /// <summary>The next thing to write, taken in hand: the other hand leaves its kind alone until it is put down.</summary>
    static Job? TakeJob(bool second = false)
    {
        lock (gate)
        {
            var job = NextJob(second);
            if (job is { What: "event" }) inHand.Add(job.Group);
            return job;
        }
    }

    static void PutDown(Job job) { if (job.What == "event") lock (gate) inHand.Remove(job.Group); }

    /// <summary>
    /// The second hand: only while the engine is running and the first one writes, and only for events the present
    /// lives lack. Everything else, the engine and its troubles too, is the business of the first (see Work).
    /// </summary>
    static void Help()
    {
        while (!quit)
        {
            var token = turn.Token;
            Job? job = null;
            try
            {
                if (engineReady && warm && Enabled && State == Step.Writing && Pressing()) job = TakeJob(true);
                if (job == null) { token.WaitHandle.WaitOne(250); continue; }
                DoingToo = new(job.What, job.Group, Environment.TickCount64);
                using (new Stint()) Write(job, token);
                lastWork = Environment.TickCount64;
            }
            catch (OperationCanceledException) { }
            catch (Exception) { token.WaitHandle.WaitOne(2000); }   // the first hand meets the same trouble and reports it
            finally { DoingToo = null; if (job != null) PutDown(job); }
        }
    }

    // ---------------------------------------------------------------- How much it writes

    // Measured over the time in which at least one hand was at work, whatever at: drawings, life paths and premonitions
    // take their share of it. The last minutes count most.
    static readonly object meter = new();
    static int atWork;
    static long workSince;
    static double workMinutes, workLines;
    const double MeterSpan = 5;
    /// <summary>What is assumed as long as nothing was ever measured on this computer: lines a minute.</summary>
    const double Guess = 8;
    static double measured;     // of an earlier session (kept with the settings), 0: never

    /// <summary>Lines of events the model can write a minute on this computer, all filters passed.</summary>
    public static double LinesAMinute
    {
        get
        {
            lock (meter)
            {
                // What is known from before weighs as much as one minute of writing.
                double before = measured > 0 ? measured : Guess;
                return Math.Max(.5, (workLines + before) / (workMinutes + 1));
            }
        }
    }

    /// <summary>One piece of work of one hand.</summary>
    sealed class Stint : IDisposable
    {
        public Stint() { lock (meter) if (atWork++ == 0) workSince = Environment.TickCount64; }
        public void Dispose() { lock (meter) { Fold(); atWork--; } }
    }

    static void Fold()
    {
        long now = Environment.TickCount64;
        double minutes = (now - workSince) / 60_000.0, keep = Math.Exp(-minutes / MeterSpan);
        workSince = now;
        workMinutes = workMinutes * keep + minutes; workLines *= keep;
    }

    static void Delivered(int lines) { lock (meter) { if (atWork > 0) Fold(); workLines += lines; } }

    /// <summary>Another model or the other way of computing: what was measured no longer holds.</summary>
    static void MeterAnew() { lock (meter) { measured = 0; workMinutes = workLines = 0; workSince = Environment.TickCount64; } }

    /// <summary>For the self-test: a computer that writes so many lines a minute.</summary>
    static void MeterAs(double lines) { lock (meter) { measured = lines; workMinutes = workLines = 0; } }

    /// <summary>How short a kind of event is (0 to 1): few ready lines, and many that will be asked for. (Under "gate".)</summary>
    static double Fewest(string group, int ready)
    {
        double asked = needs is { } n ? n.Expected.GetValueOrDefault(group) : 1;
        return (asked + .01) / (asked + .01 + ready + 1);
    }

    /// <summary>What the present lives are going to need within the next cycles and nothing is ready for. (Under "gate".)</summary>
    static int Soon<T>(string group, Pool<T> pool) where T : class =>
        needs is { } n && n.Soon.TryGetValue(group, out int mark) ? Math.Max(0, mark - pool.Ready(Clock(), Memory)) : 0;
}

partial class Mind
{
    /// <summary>The next stretch of a life the pace looks at, in cycles, and how many cycles a life of average rhythm runs a minute at 1× (with its nights).</summary>
    internal const double Stretch = 12, CyclesAMinute = 27.5 * Normal, Average = 1.1;
    /// <summary>Slower than this time never runs: a life that lacks a text then stands still for a moment after all.</summary>
    const double Slowest = .04;

    /// <summary>
    /// The share of the wished pace at which time runs (local AI at a share of 100 %; otherwise 1): so fast that the
    /// texts for what comes next are written in time.
    /// </summary>
    public double Pace { get; private set; } = 1;
    double paceGoal = 1;
    /// <summary>Only for the self-test, to compare: time runs as wished whatever the texts allow, as it did before.</summary>
    internal static bool AtWish;

    /// <summary>
    /// How fast the lives may run: "wish" is the speed that is set, as a multiple of 1×. Twice the same question, for
    /// the next stretch and for the whole rest of the present lives: how long does it take at the wished speed, and how
    /// long until the missing texts are written? The slower answer counts: the first keeps a life from running into a
    /// gap, the second spreads a stock over the lives instead of using it up in a rush.
    /// </summary>
    /// <returns>How well one more life could be supplied besides, by the same measure (1 or more: in full).</returns>
    double FindPace(double wish)
    {
        double lines = LocalAi.LinesAMinute, perMinute = CyclesAMinute * Math.Max(.01, wish);
        // Time only allows for one more life where one is about to begin: your own reality anew, or one that keeps
        // the world from growing empty. Any other comes when there is enough for it anyway.
        bool birth = Active.Count <= SmallWorld || Active.Any(i => i.IsThis && i.Physics.Lifespan - i.SubjectiveTime <= Stretch);
        double near = Lack(birth ? Coming : outlooks.Values, o => o.Near, true), first = birth ? near : Lack(Coming, o => o.Near, true), whole = Lack(outlooks.Values, o => o.Lines, false), more = Lack(Coming, o => o.Lines, false);
        double goal = 1, room = 10;
        if (near > 0) goal = Math.Min(goal, Stretch / perMinute * lines / near);
        if (first > 0) room = Math.Min(room, Stretch / perMinute * lines / first);
        if (whole > 0)
        {
            // How long the present lives still last, those with many lines to come counting most.
            double all = 0, cycles = 0;
            foreach (var (life, o) in outlooks)
            {
                double need = o.Lines.Values.Sum();
                all += need; cycles += need * Math.Max(1, life.Physics.Lifespan - life.SubjectiveTime) * Average / clock.GetValueOrDefault(life, Average);
            }
            if (all > 0) goal = Math.Min(goal, cycles / all / perMinute * lines / whole);
        }
        // With one more: the lives go on for as long as before, or for one whole life if there is hardly another.
        if (more > 0)
        {
            double all = 0, cycles = 0;
            foreach (var (life, o) in outlooks)
            {
                double need = o.Lines.Values.Sum();
                all += need; cycles += need * Math.Max(1, life.Physics.Lifespan - life.SubjectiveTime) * Average / clock.GetValueOrDefault(life, Average);
            }
            double next = newcomer.Lines.Values.Sum();
            all += next; cycles += next * OrdinaryLife;
            room = Math.Min(room, cycles / all / perMinute * lines / more);
        }
        paceGoal = AtWish ? 1 : Math.Clamp(goal, Slowest, 1);

        return room;

        double Lack(IEnumerable<Outlook> of, Func<Outlook, Dictionary<string, double>> part, bool spare)
        {
            double sum = 0;
            foreach (string group in of.SelectMany(o => part(o).Keys).Distinct())
            {
                double need = of.Sum(o => part(o).GetValueOrDefault(group));
                if (spare) need = WithSpare(need);
                double missing = need - LocalAi.Untold(group, null, (int)Math.Ceiling(need));
                if (missing <= 0) continue;
                // Lines are written several at a time: even a single one takes as long as a whole batch.
                sum += spare ? Math.Ceiling(missing / LocalAi.Batch) * LocalAi.Batch : missing;
            }
            return sum;
        }
    }

    /// <summary>What happens next is a matter of chance: so many lines of a kind lie ready where so many are to be expected.</summary>
    static double WithSpare(double expected) => expected + 2 * Math.Sqrt(expected);
}
