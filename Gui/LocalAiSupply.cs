// The stock of the local AI (Windows version only): once enough texts are ready, the model rests.
//
// "Enough" is not a fixed number. The writer measures how many lines of each kind the lives really ask for (it
// depends on how many realities there are, how fast time runs, the share of the model and which lives are being
// lived), and keeps ready what they use in half an hour: new lines, and kept ones that were not shown for twelve
// hours. When every kind has that much, the model rests, the sketchbook included, and its engine leaves the
// memory: the graphics card has nothing to do. It writes on when the stock has shrunk to twenty minutes, when one
// kind is almost used up or when a life stands still for a text. The gap between the two marks keeps it from
// switching on and off all the time.
//
// Two things are left as they were. A collection that is still learning to speak writes on as before: it learns by
// writing. And at a share of 100 % the world grows with the stock (see Growth), so there the stock is measured by
// what a grown world uses, not by the few realities a young collection can feed.
namespace MindSim;

static partial class LocalAi
{
    /// <summary>
    /// The stock in minutes of use: so much is written ahead ("Ahead"), below "Resume" the model writes on. "Span":
    /// the use is the average of about so many past minutes. "Patience": so long the sketchbook waits with a little
    /// work while the model rests.
    /// </summary>
    public const double Ahead = 30, Resume = 20;
    const double Span = 5, Sure = .33;
    const long Patience = 20 * 60_000;

    /// <summary>
    /// How the stock stands, for the window. "Minutes": how long the ready texts last at the measured use, counted
    /// up to "Ahead" for each kind. "Lasting": when the first kind would run out (infinite if nobody asks for
    /// texts). "Use": lines a minute. "Grown": measured by a grown world (share of 100 %). "Whole": every kind has
    /// its stock.
    /// </summary>
    public sealed record Supply(bool Resting, bool Learning, bool Grown, bool Whole, double Minutes, double Lasting, double Use, long Since);

    /// <summary>How the stock stood when the writer last looked (about once a second while it has nothing to write).</summary>
    public static Supply Store { get; private set; } = new(false, true, false, false, 0, 0, 0, 0);

    /// <summary>The model rests because the stock lasts for a while.</summary>
    public static bool AtRest => resting;
    static volatile bool resting;
    static long restSince, measuredAt;
    static double weight;   // how much of "Span" has been measured so far (0 to 1)

    /// <summary>The time the use is measured by, in milliseconds (the self-test lets it pass in a moment).</summary>
    static long Tick() => Environment.TickCount64 + (long)(clockShift * 1000);

    /// <summary>Nothing is known about the use any more: the AI was off, or another collection is open. (Under "gate".)</summary>
    static void Unmeasured()
    {
        resting = false;
        measuredAt = 0; weight = 0;
        foreach (var p in pools.Values) { p.Count = 0; p.Rate = 0; }
        foreach (var p in echoPools) { p.Count = 0; p.Rate = 0; }
        foreach (var p in signalPools.Values) { p.Count = 0; p.Rate = 0; }
        foreach (var p in pathPools.Values) { p.Count = 0; p.Rate = 0; }
    }

    /// <summary>
    /// Adds what the lives asked for since the last look to the use of each kind: a moving average, in which the
    /// last minutes count most. (Under "gate".)
    /// </summary>
    static void Measure(long now)
    {
        double minutes = (now - measuredAt) / 60_000.0;
        // The first look, or the computer slept in between: it starts again.
        if (measuredAt == 0 || minutes < 0 || minutes > 10) { Unmeasured(); measuredAt = now; return; }
        if (minutes < .15) return;
        measuredAt = now;
        double keep = Math.Exp(-minutes / Span);
        void Fold<T>(Pool<T> p) where T : class { p.Rate = p.Rate * keep + p.Count / minutes * (1 - keep); p.Count = 0; }
        foreach (var p in pools.Values) Fold(p);
        foreach (var p in echoPools) Fold(p);
        foreach (var p in signalPools.Values) Fold(p);
        foreach (var p in pathPools.Values) Fold(p);
        weight = weight * keep + (1 - keep);
    }

    /// <summary>One look at all the kinds of text the writer may write right now. (Under "gate".)</summary>
    sealed class Stocktaking(bool fluent, double share, double clock)
    {
        public readonly bool Fluent = fluent;
        public double Have, Use, Lasting = double.PositiveInfinity;
        public bool Awaited, Short, Low;

        /// <summary>How long the stock lasts, each kind counted up to "Ahead" minutes.</summary>
        public double Minutes => Use > 0 ? Have / Use : Ahead;

        /// <summary>
        /// Counts one kind: what it has ready, and whether more of it is to be written. "least": so many lines are
        /// kept whatever is used; "whole": at a share of 100 %, what a grown world uses in "Ahead" minutes.
        /// </summary>
        public (int Ready, bool Wanted) Count<T>(Pool<T> pool, int least, int whole, bool awaited) where T : class
        {
            if (awaited) Awaited = true;
            // Still learning to speak: as ever, a few unseen lines of each kind, replaced as they are used.
            if (!Fluent)
            {
                int unseen = pool.Fresh.Count;
                if (unseen < least) Short = true;
                return (unseen, unseen < least || awaited);
            }
            int ready = pool.Ready(clock, Memory);
            double rate = Math.Max(weight > 0 ? pool.Rate / weight * share : 0, whole / Ahead);
            double mark = Math.Max(least, Math.Ceiling(rate * Ahead - 1e-9));
            Have += Math.Min(ready, rate * Ahead);
            Use += rate;
            if (rate * Ahead >= 1) Lasting = Math.Min(Lasting, ready / rate);
            if (ready < mark) Short = true;
            if (ready * 3 < mark) Low = true;
            return (ready, ready < mark || awaited);
        }
    }

    /// <summary>
    /// The model is resting and goes on resting: nothing is written, nothing drawn. It ends when the stock has
    /// shrunk to "Resume" minutes, when one kind is down to a third of its stock, when a life stands still for a
    /// text, or when enough has come together in the sketchbook. (Under "gate".)
    /// </summary>
    static bool Resting(Stocktaking stock, bool story)
    {
        if (!resting) return false;
        int sketch = Sketches ? SketchWork() : 0;
        if (!stock.Fluent || stock.Awaited || stock.Low || stock.Minutes < Resume || story
            || sketch >= 2 * NameBatch || (sketch > 0 && Tick() - restSince > Patience))
        {
            resting = false;
            return false;
        }
        Note(stock);
        return true;
    }

    /// <summary>
    /// After the look: if nothing at all is to be done, the stock is whole and the model rests from now on. Not
    /// while the collection learns to speak, and not before the use has been measured for a while. (Under "gate".)
    /// </summary>
    static void Rest(Stocktaking stock, bool idle)
    {
        if (idle && stock.Fluent && weight >= Sure) { resting = true; restSince = Tick(); }
        Note(stock);
    }

    /// <summary>Only for preview images ("--screenshot … ai-rest", "ai-rest-grown", "ai-stock"): the window as it looks while the model rests, or fills its stock.</summary>
    internal static void PreviewStock(bool rests, bool grown)
    {
        resting = rests;
        State = rests ? Step.Idle : Step.Writing;
        Store = rests ? new(true, false, grown, !grown, grown ? 26 : Ahead, grown ? 26 : 47, 14.2, 6 * 60_000) : new(false, false, false, false, 23.4, 12, 14.2, 0);
    }

    static void Note(Stocktaking stock) =>
        Store = new(resting, !stock.Fluent, stock.Fluent && Share >= 1, !stock.Short, stock.Minutes, stock.Lasting, stock.Use, resting ? Tick() - restSince : 0);

    /// <summary>
    /// "--ai-rest": checks without a model when the writer rests. A young collection writes on as ever; a stocked
    /// one rests once its use is measured, stays at rest while the stock shrinks from thirty to twenty minutes,
    /// then writes a whole portion and rests again; a waiting life ends the rest at once; and at a share of 100 %
    /// the same stock is not enough. Everything happens in the memory only: no collection is read or written.
    /// </summary>
    static int RestTest(Action<string> Say)
    {
        bool enabled = Enabled, events = Events, echoes = Echoes, paths = Paths, sketches = Sketches;
        double share = Share;
        var state = State;
        Enabled = Events = true; Echoes = Paths = Sketches = false; Share = .5; State = Step.Idle;
        int serial = 0;
        Stories.Scene Line(string group) => new(new Txt($"Zeile {++serial} {group}", $"Line {serial} {group}") { Generated = true }, null);
        var random = new Random(1);
        var seen = new HashSet<Stories.Scene>();
        string[] busy = { "Everyday+", "Adult-", "Child+" };
        int taken = 0;
        // Ten seconds pass; every thirty seconds each of the three busy kinds is asked for once.
        int step = 0;
        Job? Pass()
        {
            if (step++ % 3 == 0)
                foreach (string group in busy) if (Event(group, 30, random, seen).Line != null) taken++;
            clockShift += 10;
            return NextJob();
        }
        try
        {
            lock (gate) { Empty(); Unmeasured(); }
            // ---- A young collection: three unseen lines of each kind, then six.
            foreach (var (group, pool) in pools) for (int k = 0; k < 3; k++) pool.Fresh.Enqueue(Line(group));
            var first = NextJob();
            foreach (var (group, pool) in pools) for (int k = 0; k < 3; k++) pool.Fresh.Enqueue(Line(group));
            var none = NextJob();
            bool learning = Store.Learning && !AtRest;
            lock (gate) pools["Later+"].Take(Clock());
            var after = NextJob();
            // Minutes pass with everything in stock: a collection that learns to speak never rests for long.
            for (int k = 0; k < 30; k++) { clockShift += 10; NextJob(); }
            bool young = first != null && none == null && learning && after is { Group: "Later+" } && !AtRest;
            Say($"young collection ({Speech() * 100:0} % of the way to speaking fluently): three unseen lines of each kind, writes {first?.Group ?? "nothing"} · six of each, writes {none?.Group ?? "nothing"} · one is used, writes {after?.Group ?? "nothing"} · at rest after five minutes: {AtRest}");

            // ---- A stocked collection: twenty lines of each kind, forty-five of the three busy ones.
            lock (gate)
            {
                foreach (var (group, pool) in pools) while (pool.Old.Count + pool.Fresh.Count < (busy.Contains(group) ? 45 : 20)) pool.Old.Add(Line(group));
                Unmeasured();
            }
            bool fluent = Speech() >= 1;
            Job? job = null;
            bool early = false;
            for (int k = 0; k < 6; k++) { job = Pass(); early |= AtRest; }   // the first minute: nothing is known about the use yet
            int began = -1;
            for (int k = 6; k < 36 && began < 0; k++) { job = Pass(); if (AtRest) began = k; }
            var whole = Store;
            Say($"stocked collection (fluent: {fluent}): at rest within the first minute: {early} · at rest after {(began + 1) / 6.0:0.0} minutes, stock for {whole.Minutes:0.0} minutes, the first kind lasts {whole.Lasting:0} minutes, use {whole.Use:0.00} lines a minute");
            bool rests = fluent && !early && began >= 0 && job == null && whole.Minutes >= Ahead - .01 && whole.Lasting >= Ahead && !OpensNewStories && OpensStories;

            // ---- The lives go on using it: the rest lasts until the stock is down to twenty minutes.
            int quiet = 0;
            double least = Ahead;
            while (quiet < 600 && (job = Pass()) == null) { quiet++; least = Math.Min(least, Store.Minutes); }
            var woke = Store;
            Say($"rest: {quiet / 6.0:0.0} minutes without a single job, stock down to {least:0.0} minutes · then writes {job?.Group ?? "nothing"} with a stock for {woke.Minutes:0.0} minutes, {taken} lines used so far");
            bool gap = quiet >= 60 && job != null && busy.Contains(job.Group) && !AtRest && woke.Minutes < Resume && woke.Minutes > Resume - 3 && least >= Resume && OpensNewStories;

            // ---- Writing on: batch after batch until every kind has its stock again.
            int batches = 0, written = 0;
            while (job != null && batches < 200)
            {
                lock (gate) { var pool = pools[job.Group]; for (int k = 0; k < Batch; k++) pool.Fresh.Enqueue(Line(job.Group)); Rested(pool, Batch); }
                batches++; written += Batch;
                job = NextJob();
            }
            Say($"writing on: {batches} batches ({written} lines) until the stock is whole again · at rest: {AtRest}, stock for {Store.Minutes:0.0} minutes");
            bool refill = batches >= 5 && job == null && AtRest && Store.Minutes >= Ahead - .01;

            // ---- A life stands still for a text: the rest ends at once.
            lock (gate) pools["Baby+"].Want(Environment.TickCount64);
            var urgent = NextJob();
            bool waits = urgent is { Group: "Baby+" } && !AtRest;
            lock (gate) pools["Baby+"].Wanted = pools["Baby+"].Since = 0;
            var calm = NextJob();
            Say($"a life waits for a line of Baby+: writes {urgent?.Group ?? "nothing"} · afterwards: {calm?.Group ?? "nothing"}, at rest: {AtRest}");
            waits &= calm == null && AtRest;

            // ---- At a share of 100 % the world grows with the stock: the same stock is far from whole.
            Share = 1;
            var grown = NextJob();
            var needed = Store;
            Share = .5;
            Say($"share of 100 %: writes {grown?.Group ?? "nothing"}, the stock would do for {needed.Minutes:0.0} of {Ahead:0} minutes of a grown world");
            bool sole = grown != null && !AtRest && needed.Grown && needed.Minutes < Resume;

            bool fine = young && rests && gap && refill && waits && sole;
            Say(fine ? "the model rests when the stock lasts, and only then" : $"NOT as expected (young {young}, rests {rests}, gap {gap}, refill {refill}, waits {waits}, sole {sole})");
            return fine ? 0 : 1;
        }
        finally
        {
            lock (gate) { Empty(); Unmeasured(); }
            clockShift = 0;
            Enabled = enabled; Events = events; Echoes = echoes; Paths = paths; Sketches = sketches; Share = share; State = state;
        }
    }
}
