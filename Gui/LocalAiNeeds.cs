// What the running realities are going to need from the local AI (Windows version only, share of 100 %).
//
// At a share of 100 % every event waits for a text of the model. Two things follow from what the lives need:
// the model writes on without a pause while a life waits, asleep or awake, or while the ready texts do not carry
// the present lives; and a new reality only comes once they do, and one more whole life besides. So a world is as
// large as its texts can feed: it no longer grows while those it has stand still.
//
// The Mind looks at one life after the other, ten a second, so that no picture has to wait for it.
namespace MindSim;

static partial class LocalAi
{
    /// <summary>
    /// "Owed": the kinds of event a life stands still for (asleep or awake) and that nothing ready would do for, with
    /// the moment since when. "Marks": so many ready lines of a kind there have to be to carry the present lives to
    /// their end, and one more life; only the kinds that did not have enough when they were counted.
    /// </summary>
    /// "Soon": the marks for their next few cycles alone (see Mind.FindPace). "Expected": how many lines of each kind
    /// the present lives and the next one will probably ask for until their end.
    internal sealed record Needs(IReadOnlyDictionary<string, long> Owed, IReadOnlyDictionary<string, int> Marks, IReadOnlyDictionary<string, int> Soon,
        IReadOnlyDictionary<string, double> Expected);
    static volatile Needs? needs;

    /// <summary>The Mind says what its lives need (null: nothing waits for the model).</summary>
    internal static void Need(Needs? now) => needs = now;

    /// <summary>
    /// How many lines of this kind a life could still be told right now, counted up to "enough": ready ones it has
    /// not lived through yet. A kind the model cannot write for the moment has enough: there the catalogue steps in.
    /// </summary>
    internal static int Untold(string group, HashSet<Stories.Scene>? seen, int enough)
    {
        lock (gate)
        {
            if (!pools.TryGetValue(group, out var pool) || pool.RestUntil > Environment.TickCount64) return enough;
            double now = Clock();
            int n = pool.Fresh.Count;
            for (int k = 0; k < pool.Old.Count && n < enough; k++)
                if (pool.Rested(pool.Old[k], now, Memory) && seen?.Contains(pool.Old[k]) != true) n++;
            return Math.Min(n, enough);
        }
    }

    /// <summary>All ready lines of a kind.</summary>
    internal static int ReadyOf(string group) { lock (gate) return pools.TryGetValue(group, out var pool) ? pool.Ready(Clock(), Memory) : 0; }

    /// <summary>Since when a life has been standing still for a line of this kind (0: none does). (Under "gate".)</summary>
    static long OwedSince(string group, int fresh) =>
        fresh == 0 && SoleEvents && needs is { } n && n.Owed.TryGetValue(group, out long since) ? since : 0;

    /// <summary>The ready lines of this kind do not carry the present lives. (Under "gate".)</summary>
    static int Lacking(string group, Pool<Stories.Scene> pool) =>
        SoleEvents && needs is { } n && n.Marks.TryGetValue(group, out int mark) ? Math.Max(0, mark - pool.Ready(Clock(), Memory)) : 0;

    /// <summary>
    /// There is work that must not wait for a pause: a life stands still for its text, or the ready texts do not
    /// carry the present lives.
    /// </summary>
    static bool Pressing()
    {
        if (Awaited()) return true;
        if (!SoleEvents || needs is not { } n) return false;
        long now = Environment.TickCount64;
        lock (gate) return n.Marks.Keys.Any(g => pools.TryGetValue(g, out var pool) && pool.RestUntil <= now && Lacking(g, pool) > 0);
    }

    /// <summary>The model has work but takes a breath ("go gently"): nobody is waiting.</summary>
    public static bool Pausing => pausing;
    static volatile bool pausing;

    /// <summary>
    /// "--ai-needs": checks without a model that a life waiting in its sleep is not forgotten, that the model writes
    /// first what the present lives lack, and that the world only grows once they are supplied. In the memory only.
    /// </summary>
    static int NeedsTest(Action<string> Say)
    {
        bool enabled = Enabled, events = Events, echoes = Echoes, paths = Paths, sketches = Sketches;
        double share = Share;
        var state = State;
        Enabled = Events = true; Echoes = Paths = Sketches = false; Share = 1; State = Step.Idle;
        Mind.LookEvery = 0;
        bool fine = true;
        void Expect(bool ok, string what) { Say($"{(ok ? "ok  " : "FAIL")} {what}"); fine &= ok; }
        int serial = 0;
        void Write(string group, int lines)
        {
            int early = group.StartsWith("Baby", StringComparison.Ordinal) ? Ages.Babble : group.StartsWith("Child", StringComparison.Ordinal) ? Ages.FirstWords : 0;
            lock (gate)
                for (int k = 0; k < lines; k++)
                    pools[group].Fresh.Enqueue(new(new Txt($"Zeile {++serial} {group}", $"Line {serial} {group}") { Generated = true, Early = early }, null));
        }
        static void Pass(Mind world, double seconds)
        {
            // At twice the normal speed, so that much happens in little time.
            for (double t = 0; t < seconds; t += 1 / 30.0) { world.Compute(2 * Mind.Normal / 30, 2); world.Spawn(1 / 30.0); }
        }
        try
        {
            lock (gate) { Empty(); eloquent = true; Sort(); }

            // ---- Nothing is written: every life ends up waiting, and sleeps and wakes meanwhile.
            var world = new Mind(5) { RareChance = 0 };
            world.Awaken();
            int asleep = 0, unnoticed = 0, most = 0;
            for (int k = 0; k < 1800 || (asleep <= 5 && k < 20000); k++)
            {
                Pass(world, 1);
                most = Math.Max(most, world.Active.Count);
                if (k < 60 || !world.Active.Any(i => i.Waiting) || world.Active.Any(i => i.Waiting && i.State == MindSim.State.Awake)) continue;
                asleep++;
                // What the old rule went by (a life that asked within the last 20 seconds) knows nothing of a sleeper.
                lock (gate) foreach (var p in pools.Values) p.Wanted = p.Since = 0;
                if (!Awaited() || NextJob() is not { What: "event" }) unnoticed++;
            }
            Expect(asleep > 5 && unnoticed == 0, $"while all waiting lives are asleep the model still knows that they wait ({asleep} moments, {unnoticed} missed)");
            Expect(most <= Mind.SmallWorld && !world.Supplied, $"without a text the world stays small (at most {most} realities)");
            var owed = world.Active.First(i => i.Owing != null).Owing!;
            lock (gate) foreach (var p in pools.Values) p.Wanted = p.Since = 0;
            Expect(NextJob()?.Group is { } first && world.Active.Any(i => i.Owing == first), $"what a life waits for is written first ({owed})");

            // ---- A great stock: the world grows to its usual size without anyone waiting.
            foreach (string group in pools.Keys) Write(group, 900);
            int grown = 0, waited = 0;
            for (int k = 0; k < 900; k++) { Pass(world, 1); grown = Math.Max(grown, world.Active.Count); if (k > 60) waited += world.Active.Count(i => i.Waiting); }
            Expect(grown >= 8 && waited == 0, $"with a great stock it grows to its usual size ({grown} realities, {waited} waits)");

            // ---- One kind runs out: no new reality begins, and that kind is written without a pause.
            string gone = "Everyday+";
            lock (gate) { pools[gone].Fresh.Clear(); pools[gone].Old.Clear(); }
            Pass(world, 3);
            bool held = Pressing();   // (a few missing lines the model writes in time: they alone need not hold back a new life)
            var job = NextJob(true);   // (an open story may come before it)
            Expect(held && job?.Group == gone, $"one kind runs out: the model writes it at once ({job?.Group}; supplied {world.Supplied}, pressing {Pressing()}, {world.LinesMissing} missing)");
            int began = 0;
            world.Started += i => { if (!i.IsThis) began++; };
            Pass(world, 240);
            Expect(began <= 1 || world.Active.Count <= Mind.SmallWorld, $"and hardly a new reality begins meanwhile ({began} in four minutes)");
            Write(gone, 900);
            Pass(world, 240);
            Expect(began > 0 && world.Supplied && !Pressing(), $"as soon as it is there again, new ones follow ({began})");

            // ---- Nobody waits and nothing is needed soon: the kind with the fewest ready lines is written.
            lock (gate) { Empty(); eloquent = true; Sort(); }
            foreach (string group in pools.Keys) Write(group, 9);
            lock (gate) for (int k = 0; k < 4; k++) pools["Prison-"].Fresh.Dequeue();
            lock (gate) for (int k = 0; k < 6; k++) pools["Street+"].Fresh.Dequeue();
            var least = NextJob(true);
            lock (gate) inHand.Add("Street+");
            var then = NextJob(true);
            lock (gate) inHand.Clear();
            Expect(least?.Group == "Street+" && then?.Group == "Prison-", $"nobody waits: the kind with the least stock comes next ({least?.Group}), the second hand takes the one after it ({then?.Group})");

            // ---- What is written follows the lives to come: early on more bad things and dark places, later more good ones.
            double[] bad = new double[2];
            for (int late = 0; late < 2; late++)
            {
                lock (gate) { Empty(); eloquent = true; Sort(); }
                foreach (string group in pools.Keys) Write(group, 20);
                // (The own reality alone, so that the next life weighs in the count.)
                var ahead = new Mind(3) { RareChance = 0, Practice = late };
                ahead.Awaken();
                ahead.Compute(0);
                int written = 0, dark = 0;
                for (int k = 0; k < 100; k++)
                    if (NextJob(true) is { What: "event" } next)
                    {
                        Write(next.Group, Batch); written++;
                        string of = next.Group[..^1];
                        if (next.Group[^1] == '-' || of is "Street" or "Criminal" or "Prison" or "Addiction") dark++;
                    }
                bad[late] = dark / (double)Math.Max(1, written);
            }
            Expect(bad[0] > bad[1] + .05, FormattableString.Invariant($"without practice {bad[0] * 100:0} % of what is written is bad or from a dark place, with much practice {bad[1] * 100:0} %"));

            // ---- A new life rather takes a path for which enough lies ready, but every path is still lived.
            lock (gate) { Empty(); eloquent = true; Sort(); }
            foreach (string group in pools.Keys) if (group[..^1] is not ("Prison" or "Criminal")) Write(group, 900);
            var chooser = new Mind(4) { RareChance = 0 };
            var dice4 = new Random(4); var tales = new Stories();
            var provided = chooser.Provided();
            var dim = LifeCourse.Catalogue(PathKind.Dark);
            var lived = new Dictionary<string, int>();
            double With = 0, without = dim.Average(provided);
            for (int k = 0; k < 600; k++)
            {
                var path = LifeCourse.Pick(PathKind.Dark, dice4, tales, false, provided)!;
                With += provided(path) / 600;
                lived[path.Name.En] = lived.GetValueOrDefault(path.Name.En) + 1;
            }
            Expect(With > without + .04 && lived.Count == dim.Length, FormattableString.Invariant($"a new life rather takes a path for which enough lies ready ({With * 100:0} % of its events instead of {without * 100:0} %), and all {lived.Count} of {dim.Length} paths are still lived, the rarest {lived.Values.Min()} times, the most frequent {lived.Values.Max()} times"));

            // ---- After waking there is a quiet while before anything happens, also where the text lies ready.
            (double Least, double Mean, double Most, int Times, double Apart, double Close, double Cycles) Quiet(double share)
            {
                Share = share;
                lock (gate) { Empty(); eloquent = true; Sort(); }
                var home = new Mind(8) { RareChance = 0 };
                home.Awaken();
                double cycles = 0, minutes = 0;   // how many cycles a life runs a minute (the measure of FindPace)
                var at = new Dictionary<Reality, int>();
                home.Computed += i => { if (at.GetValueOrDefault(i) != i.SubjectiveTime) { at[i] = i.SubjectiveTime; cycles++; } };
                double time = 0;
                var woke = new Dictionary<Reality, double>(); var had = new Dictionary<Reality, int>(); var was = new Dictionary<Reality, MindSim.State>();
                var pauses = new List<double>();
                // Between any two experiences of a life: how long, at the least and for one in a hundred.
                var last = new Dictionary<Reality, double>(); var apart = new List<double>();
                for (int k = 0; k < 60_000; k++)
                {
                    // (At first nothing is written, so that lives fall asleep with a text owed; then there is plenty.)
                    if (k == 20_000) foreach (string group in pools.Keys) Write(group, 900);
                    home.Compute(Mind.Normal / 10); home.Spawn(Mind.Normal / Mind.BirthPace / 10);
                    time += .1 * home.Pace;   // in seconds at 1×
                    minutes += .1 * home.Pace * home.Active.Count / 60;
                    foreach (var i in home.Active)
                    {
                        // (The small decision of a life is a moment too, but not an event.)
                        foreach (var m in i.Moments.Skip(had.GetValueOrDefault(i)).Where(m => m.Wing is not { After: false }))
                        {
                            if (last.TryGetValue(i, out double before)) apart.Add(time - before);
                            last[i] = time;
                        }
                        if (i.State != MindSim.State.Awake) woke.Remove(i);
                        else if (was.GetValueOrDefault(i) == MindSim.State.Sleeping) woke[i] = time;
                        if (i.Moments.Count > had.GetValueOrDefault(i) && woke.Remove(i, out double since) && k > 20_000) pauses.Add(time - since);
                        had[i] = i.Moments.Count; was[i] = i.State;
                    }
                }
                Share = 1;
                return (pauses.Min(), pauses.Average(), pauses.Max(), pauses.Count, apart.Min(), apart.Order().ElementAt(apart.Count / 100), cycles / minutes);
            }
            foreach (double part in new[] { 1, .5 })
            {
                var (least4, mean4, most4, times, apart4, close4, run) = Quiet(part);
                Expect(times > 30 && least4 > 5 && mean4 is > 10 and < 25, FormattableString.Invariant($"at a share of {part * 100:0} %: after waking {mean4:0} seconds pass at 1× before something happens (at least {least4:0}, at most {most4:0}; {times} times)"));
                Expect(apart4 > 2, FormattableString.Invariant($"and never two things at once: at least {apart4:0.0} seconds lie between two events of a life, in 99 of 100 cases more than {close4:0.0}"));
                if (part < 1) Expect(Math.Abs(run / Mind.CyclesAMinute - 1) < .15, FormattableString.Invariant($"a life runs {run:0.00} cycles a minute at 1×, reckoned with {Mind.CyclesAMinute:0.00}"));
            }

            // ---- A computer that writes less than the lives would use up at 1×: time runs as fast as the texts allow.
            (double Waiting, double Pace, double Spread, double Cycles, double Lives) Live(double linesAMinute, bool atWish)
            {
                lock (gate) { Empty(); eloquent = true; Sort(); }
                Mind.AtWish = atWish;
                MeterAs(linesAMinute);
                var home = new Mind(11) { RareChance = 0 };
                home.Awaken();
                double due = 0, waits = 0, lives = 0, cycles = 0;
                var paces = new List<double>();
                var at = new Dictionary<Reality, int>();
                home.Computed += i => { if (at.GetValueOrDefault(i) != i.SubjectiveTime) { at[i] = i.SubjectiveTime; cycles++; } };
                for (int k = 0; k < 3600; k++)
                {
                    { for (double t = 0; t < 1; t += 1 / 30.0) { home.Compute(Mind.Normal / 30); home.Spawn(Mind.Normal / Mind.BirthPace / 30); } }
                    for (due += linesAMinute / 60; due >= Batch; due -= Batch) if (NextJob() is { What: "event" } next) Write(next.Group, Batch);
                    if (k < 1200) { cycles = 0; continue; }   // the first twenty minutes: a new world with nothing written
                    paces.Add(home.Pace); lives += home.Active.Count; waits += home.Active.Count(i => i.Waiting);
                }
                double mean = paces.Average();
                Mind.AtWish = false;
                return (waits / lives, mean, Math.Sqrt(paces.Average(p => (p - mean) * (p - mean))), cycles / 40, lives / paces.Count);
            }
            foreach (double lines in new[] { 8.0, 16, 30 })
            {
                var before = Live(lines, true); var now = Live(lines, false);
                Expect(now.Waiting < .2 && (now.Waiting < .03 || now.Waiting < before.Waiting * .55) && (lines > 10 || now.Pace < .9) && now.Spread < .3,
                    FormattableString.Invariant($"{lines} lines a minute: time runs at {now.Pace:0.00} of 1× (± {now.Spread:0.00}), {now.Waiting * 100:0} % of the time is spent waiting instead of {before.Waiting * 100:0} %, {now.Cycles:0.0} cycles a minute instead of {before.Cycles:0.0}, {now.Lives:0.0} realities instead of {before.Lives:0.0}"));
            }
            MeterAs(0);

            // ---- Below 100 % nothing waits and nothing is held back.
            Share = .5;
            lock (gate) foreach (var p in pools.Values) { p.Fresh.Clear(); p.Old.Clear(); }
            Pass(world, 5);
            Expect(world.Supplied && !Pressing() && needs == null, "at a share below 100 % nothing is held back");
            Say(fine ? "the lives get what they need, and the world grows with it" : "NOT as expected");
            return fine ? 0 : 1;
        }
        finally
        {
            Mind.LookEvery = 100;
            eloquent = false;
            lock (gate) { Empty(); Unmeasured(); }
            Enabled = enabled; Events = events; Echoes = echoes; Paths = paths; Sketches = sketches; Share = share; State = state;
        }
    }
}

partial class Reality
{
    /// <summary>The kind of event it stands still for (local AI at a share of 100 %), or null.</summary>
    internal string? Owing => owed is { } o ? o.Group + (o.Good ? "+" : "-") : null;
    /// <summary>Since when it has been standing still, as far as the Mind has noticed.</summary>
    internal long OwedSince;
    /// <summary>The text it stood still for has come meanwhile, as far as the Mind has noticed.</summary>
    internal bool TextReady;

    internal int Untold(string group, int enough) => LocalAi.Untold(group, seen, enough);

    /// <summary>
    /// Adds how many lines of each kind this life is going to need until its end, going by the phases still to
    /// come, their surroundings and its mindset as it is now.
    /// </summary>
    /// <param name="cycles">Only so many cycles ahead (a part of one counts as such).</param>
    internal void Foresee(Dictionary<string, double> lines, double cycles = double.PositiveInfinity)
    {
        if (OwnLines || (Rarity == Rarity.Moment && SubjectiveTime >= 1)) return;
        double good = Math.Clamp(0.5 + Mindset * Physics.MindsetCoupling, 0, 1);
        void Add(int phase, double events)
        {
            var where = HasPhases ? Course.SettingAt(phase, Ending) : Setting.Settled;
            if (where == Setting.Belief && Freed) where = Setting.Settled;
            foreach (var (group, part) in Stories.Groups(where, phase)) Expect(lines, group, events * part, good);
        }
        if (midCycle) Add(AgePhase, todo);
        int last = Rarity == Rarity.Moment ? 1 : Physics.Lifespan;
        for (int t = SubjectiveTime + 1; t <= last && cycles > 0; t++, cycles--)
            Add(AgePhaseAt(t), Physics.EventDensity * Math.Min(1, cycles));
    }

    /// <summary>The same for a life on this path that has not begun, of average length and density, over all its evenings; "part": it counts only so much.</summary>
    internal static void Foresee(Dictionary<string, double> lines, LifeCourse path, double part, int first)
    {
        const int cycles = 60;
        for (int t = 1; t <= Math.Min(first, cycles); t++)
        {
            int phase = LifeCourse.PhaseAt(t, cycles);
            double good = Math.Clamp(.5 + path.Mood[phase] * .25, 0, 1);
            for (int ending = 0; ending < path.Endings.Length; ending++)
                foreach (var (group, share) in Stories.Groups(path.SettingAt(phase, ending), phase))
                    Expect(lines, group, 1.25 * part * share / path.Endings.Length, good);
        }
    }

    static void Expect(Dictionary<string, double> lines, string group, double events, double good)
    {
        lines[group + "+"] = lines.GetValueOrDefault(group + "+") + events * good;
        lines[group + "-"] = lines.GetValueOrDefault(group + "-") + events * (1 - good);
    }
}

partial class Mind
{
    /// <summary>So many realities there may be even while the texts do not suffice, so that a young world is not empty.</summary>
    public const int SmallWorld = 2;
    /// <summary>Milliseconds between two looks at a life (the self-test does not wait).</summary>
    internal static int LookEvery = 100;

    /// <summary>
    /// Local AI at a share of 100 %: no life waits for a text, and the model writes enough, with what lies ready, to
    /// supply the present lives and one more at the speed that is set. Always true otherwise. Only then a new reality
    /// comes (see Spawn).
    /// </summary>
    public bool Supplied { get; private set; } = true;
    /// <summary>How well one more life could be supplied (1: just in full; see FindPace).</summary>
    public double Room { get; private set; } = 1;
    /// <summary>So many lines are missing to carry the present lives and one more to their end without writing.</summary>
    public int LinesMissing { get; private set; }

    /// <summary>What was seen at the last look at a life: what it will need, and how much of it was missing for it.</summary>
    sealed class Outlook
    {
        public readonly Dictionary<string, double> Lines = new(), Near = new();
        public readonly Dictionary<string, int> Missing = new();
    }
    readonly Dictionary<Reality, Outlook> outlooks = new(ReferenceEqualityComparer.Instance);
    readonly Outlook newcomer = new();
    const int OrdinaryLife = 60;
    double lookedTo = -1;

    /// <summary>
    /// What the next life will probably need, over all paths it might take: without practice many are dark and bad
    /// things happen in them, later nearly all are bright (see LifeCourse.DrawKind). "first": only so many cycles.
    /// </summary>
    void LooksTo(Dictionary<string, double> lines, int first)
    {
        lines.Clear();
        double dark = LifeCourse.DarkShare(Practice), light = Math.Max(0, .75 - LifeCourse.BeliefShare - dark);
        foreach (var (kind, share) in new[] { (PathKind.Light, light), (PathKind.Dark, dark), (PathKind.Turn, .15), (PathKind.Belief, LifeCourse.BeliefShare) })
        {
            var paths = LifeCourse.Catalogue(kind);
            // (An alien life needs no texts; the share is that of the others.)
            foreach (var path in paths) Reality.Foresee(lines, path, share / .9 / paths.Length, first);
        }
    }

    /// <summary>Tells how much of what a life on a path will need lies ready, beyond what the present lives will ask for (0 to 1).</summary>
    internal Func<LifeCourse, double> Provided()
    {
        var free = new Dictionary<string, double>();   // counted once, however many paths are compared
        return path =>
        {
            var lines = new Dictionary<string, double>();
            Reality.Foresee(lines, path, 1, OrdinaryLife);
            double all = lines.Values.Sum(), have = 0;
            foreach (var (group, need) in lines)
            {
                if (!free.TryGetValue(group, out double left))
                    free[group] = left = Math.Max(0, LocalAi.ReadyOf(group) - outlooks.Values.Sum(o => o.Lines.GetValueOrDefault(group)));
                have += Math.Min(need, left);
            }
            return all > 0 ? have / all : 1;
        };
    }

    /// <summary>Whose next cycles count: all present lives, and one that begins, for a birth is never far (your own reality begins anew at once).</summary>
    IEnumerable<Outlook> Coming => outlooks.Values.Append(newcomer);
    long lookedAt;
    int lookNext;

    /// <summary>Looks at the next life, and tells the local AI what all of them need.</summary>
    void LookAhead(double wish)
    {
        if (!LocalAi.SoleEvents)
        {
            paceGoal = 1;
            if (Supplied && outlooks.Count == 0) return;
            outlooks.Clear(); newcomer.Lines.Clear();
            Supplied = true; LinesMissing = 0;
            LocalAi.Need(null);
            return;
        }
        long now = Environment.TickCount64;
        if (now - lookedAt < LookEvery && now >= lookedAt) return;
        lookedAt = now;
        foreach (var gone in outlooks.Keys.Where(i => !Active.Contains(i)).ToList()) outlooks.Remove(gone);
        if (newcomer.Lines.Count == 0 || Math.Abs(Practice - lookedTo) > .01)
        {
            lookedTo = Practice;
            LooksTo(newcomer.Lines, OrdinaryLife); LooksTo(newcomer.Near, (int)Stretch);
        }

        // One life a look; the place after the last one stands for the reality that would come next.
        lookNext = lookNext >= Active.Count ? 0 : lookNext + 1;
        var life = lookNext < Active.Count ? Active[lookNext] : null;
        var outlook = newcomer;
        if (life != null)
        {
            if (!outlooks.TryGetValue(life, out outlook!)) outlooks[life] = outlook = new();
            outlook.Lines.Clear();
            life.Foresee(outlook.Lines);
            outlook.Near.Clear();
            life.Foresee(outlook.Near, Stretch * clock.GetValueOrDefault(life, Average) / Average);
        }
        outlook.Missing.Clear();
        foreach (string group in outlook.Lines.Keys)
        {
            // All lives draw from the same lines, and none of them hears one twice.
            double all = newcomer.Lines.GetValueOrDefault(group) + outlooks.Values.Sum(o => o.Lines.GetValueOrDefault(group));
            int enough = (int)Math.Ceiling(all), have = life?.Untold(group, enough) ?? LocalAi.Untold(group, null, enough);
            int missing = (int)Math.Round(all - have);
            if (missing > 0) outlook.Missing[group] = missing;
        }

        var short_ = new Dictionary<string, int>();
        foreach (var o in outlooks.Values.Append(newcomer))
            foreach (var (group, missing) in o.Missing) short_[group] = Math.Max(short_.GetValueOrDefault(group), missing);
        LinesMissing = short_.Values.Sum();

        var owed = new Dictionary<string, long>();
        foreach (var i in Active)
        {
            if (i.Owing is not { } group) { i.OwedSince = 0; i.TextReady = false; continue; }
            if (i.OwedSince == 0) i.OwedSince = now;
            i.TextReady = i.Untold(group, 1) > 0;
            if (!i.TextReady) owed[group] = Math.Min(owed.GetValueOrDefault(group, long.MaxValue), i.OwedSince);
        }
        var soon = Coming.SelectMany(o => o.Near).GroupBy(p => p.Key).ToDictionary(g => g.Key, g => (int)Math.Ceiling(WithSpare(g.Sum(p => p.Value))));
        LocalAi.Need(new(owed, short_.ToDictionary(p => p.Key, p => LocalAi.ReadyOf(p.Key) + p.Value), soon,
            Coming.SelectMany(o => o.Lines).GroupBy(p => p.Key).ToDictionary(g => g.Key, g => g.Sum(p => p.Value))));
        // A new reality may come when the model writes enough for it too at the speed that is set.
        Room = FindPace(wish);
        Supplied = Room >= 1 && Pace > .95 && outlooks.Count == Active.Count && !Active.Any(i => i.Waiting);
    }
}
