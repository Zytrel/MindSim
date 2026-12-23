using System.Diagnostics;
using System.Globalization;

namespace MindSim;

/// <summary>
/// Watches how evenly the picture runs: the time from one picture to the next over the last ten seconds, and where
/// a late one spent its time (computing the world, drawing it, or waiting for the graphics card to show it). The
/// window of the local AI shows the result, because a model that computes on the graphics card competes with the
/// picture for it. "MindSim3D --frame-log [seconds]" writes every hitch to frames.txt and ends by itself.
///
/// Two measures: a picture is "late" when a refresh of the screen was missed (hardly to be seen on a fast screen,
/// and it happens without the model too), and it is a "hitch" when it stood still long enough to be noticed.
/// </summary>
sealed class FrameWatch
{
    readonly record struct Frame(double At, float Interval, float Update, float Draw, float Present, bool Writing, float Input, float World, float Tidying);

    /// <summary>A picture is late when it took this many times as long as usual: at least one refresh of the screen was missed.</summary>
    const float Late = 1.6f;
    /// <summary>A hitch: three times as long as usual, and at least a thirtieth of a second.</summary>
    static float Hitch(float usual) => Math.Max(3 * usual, 33);
    const double Span = 10;

    readonly Queue<Frame> recent = new();
    readonly Stopwatch clock = Stopwatch.StartNew();
    double begun = -1, updated, presenting, input, world, tidied;
    (float Rate, float Longest, int Hitches, int WhileWriting) lately;
    double latelyAt = -1;

    // Only for "--frame-log": everything since the start, apart for the times the model was writing and the times it was not.
    StreamWriter? log;
    double logUntil, blockAt;
    readonly List<float>[] all = { new(), new() };
    readonly List<Frame> logged = new();
    // Only for a walk through the views (see FrameWalk.cs): where each station began, and what the memory looked like then.
    readonly List<(double At, string Name, long Asked, int Small, int Middle, int Whole)> stations = new();
    readonly List<(double From, double Until, bool Reading)> phases = new();
    readonly int[] hitches = new int[2], lates = new int[2], byPart = new int[3];
    readonly double[] seconds = new double[2];
    int blockFrames, blockHitches, blockLate;
    float blockLongest;

    /// <summary>The loop begins a new picture.</summary>
    public void Begin(bool writing)
    {
        double now = clock.Elapsed.TotalSeconds;
        if (begun >= 0)
        {
            var frame = new Frame(now, (float)((now - begun) * 1000), (float)((updated - begun) * 1000),
                                  (float)((presenting - updated) * 1000), (float)((now - presenting) * 1000), writing,
                                  (float)((input - begun) * 1000), (float)((world - input) * 1000), (float)(Tidied() - tidied));
            recent.Enqueue(frame);
            while (recent.Count > 0 && recent.Peek().At < now - Span) recent.Dequeue();
            if (log != null) { Note(frame); if (Fine) lapPictures++; }
        }
        inPicture.Clear();
        begun = updated = presenting = input = world = now;
        tidied = Tidied();
    }

    /// <summary>For so many milliseconds in all the app has stood still to tidy its memory (the runtime's garbage collection).
    /// A picture that took long because of it could not help it, whatever part of the picture it happened in.</summary>
    static double Tidied() => GC.GetTotalPauseDuration().TotalMilliseconds;

    /// <summary>The mouse is read; the world has moved on (what follows until "Updated" is keeping it).</summary>
    public void InputRead() => input = world = clock.Elapsed.TotalSeconds;
    public void WorldMoved() => world = clock.Elapsed.TotalSeconds;

    /// <summary>The world is computed, now it is drawn.</summary>
    public void Updated() => updated = presenting = lapAt = clock.Elapsed.TotalSeconds;

    /// <summary>
    /// Only for a fine walk: a part of the picture is drawn. What was handed to the graphics card is sent off and
    /// waited for, so that the time of this part holds all it cost (the processor's work and the card's). That makes
    /// the whole picture slower than usual: the parts can be compared with each other, not with a run without "fine".
    /// </summary>
    public bool Fine;
    double lapAt;
    readonly Dictionary<string, double> laps = new();
    /// <summary>The parts of the picture that is being drawn right now: a hitch says with them where it lost its time.</summary>
    readonly Dictionary<string, double> inPicture = new();
    readonly List<(string Station, int Pictures, KeyValuePair<string, double>[] Parts)> lapped = new();
    int lapPictures;

    public void Lap(string part)
    {
        if (!Fine || log == null) return;
        Raylib_cs.Rlgl.DrawRenderBatchActive();
        try { if (OperatingSystem.IsWindows()) FinishWindows(); else FinishLinux(); } catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { }
        double now = clock.Elapsed.TotalSeconds;
        laps[part] = laps.GetValueOrDefault(part) + (now - lapAt) * 1000;
        inPicture[part] = inPicture.GetValueOrDefault(part) + (now - lapAt) * 1000;
        lapAt = now;
    }

    [System.Runtime.InteropServices.DllImport("opengl32.dll", EntryPoint = "glFinish")] static extern void FinishWindows();
    [System.Runtime.InteropServices.DllImport("libGL.so.1", EntryPoint = "glFinish")] static extern void FinishLinux();

    void CloseLaps()
    {
        if (stations.Count > 0 && lapPictures > 0) lapped.Add((stations[^1].Name, lapPictures, laps.ToArray()));
        laps.Clear(); lapPictures = 0;
    }

    /// <summary>Everything is drawn, now the graphics card has to show it.</summary>
    public void Presenting() => presenting = clock.Elapsed.TotalSeconds;

    float Usual()
    {
        if (recent.Count < 30) return 0;
        var sorted = recent.Select(f => f.Interval).OrderBy(v => v).ToArray();
        return sorted[sorted.Length / 2];
    }

    /// <summary>The last ten seconds: pictures a second, the longest time between two (ms), how many hitches, and how many of those while the model was writing.</summary>
    public (float Rate, float Longest, int Hitches, int WhileWriting) Lately
    {
        get
        {
            double now = clock.Elapsed.TotalSeconds;
            if (now - latelyAt < .5) return lately;
            latelyAt = now;
            float usual = Usual();
            if (usual <= 0) return lately = default;
            var late = recent.Where(f => f.Interval > Hitch(usual)).ToArray();
            return lately = (1000 / usual, recent.Max(f => f.Interval), late.Length, late.Count(f => f.Writing));
        }
    }

    /// <summary>For the hidden overlay, the last ten seconds in full: the usual time between two pictures, how a picture
    /// spends it on average, the longest one with its parts, and how many were late or hitches.</summary>
    public (float Usual, float Compute, float Draw, float Show, float Longest, float LongCompute, float LongDraw, float LongShow, bool LongWriting, int Late, int Hitches, float LongTidying) Detail
    {
        get
        {
            double now = clock.Elapsed.TotalSeconds;
            if (now - detailAt < .5) return detail;
            detailAt = now;
            float usual = Usual();
            if (usual <= 0) return detail = default;
            var worst = recent.MaxBy(f => f.Interval);
            return detail = (usual, recent.Average(f => f.Update), recent.Average(f => f.Draw), recent.Average(f => f.Present),
                             worst.Interval, worst.Update, worst.Draw, worst.Present, worst.Writing,
                             recent.Count(f => f.Interval > Late * usual), recent.Count(f => f.Interval > Hitch(usual)), worst.Tidying);
        }
    }
    (float, float, float, float, float, float, float, float, bool, int, int, float) detail;
    double detailAt = -1;

    public bool Logging => log != null;

    /// <summary>A walk through the views has reached its next station: what follows is measured under its name.</summary>
    public void Station(string name)
    {
        if (log == null) return;
        CloseLaps();
        stations.Add(Stamp(name));
        Say($"== {N(stations[^1].At)} s: {name}");
    }

    (double At, string Name, long Asked, int Small, int Middle, int Whole) Stamp(string name) =>
        (clock.Elapsed.TotalSeconds, name, GC.GetTotalAllocatedBytes(false), GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2));

    /// <summary>The walk is over: the log ends with the next picture.</summary>
    public void Finish() => logUntil = clock.Elapsed.TotalSeconds;
    public bool LogDone => log != null && clock.Elapsed.TotalSeconds >= logUntil;

    public void StartLog(string file, double forSeconds, string heading)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        log = new StreamWriter(file, false) { AutoFlush = true };
        logUntil = clock.Elapsed.TotalSeconds + forSeconds;
        blockAt = clock.Elapsed.TotalSeconds;
        Say(heading);
        Say("late: a refresh of the screen was missed. hitch: three times as long as usual and at least 33 ms.");
        Say("every hitch: when (s), time since the picture before (ms), of that computing (reading the mouse + moving the world + keeping it) / drawing / showing (ms), and whether the model was writing; \"tidying memory\": so long the app stood still in that picture to tidy its memory");
    }

    void Say(string line) { log!.WriteLine(line); Console.WriteLine(line); }

    static string N(double v) => v.ToString("0.0", CultureInfo.InvariantCulture);

    string Slowest() => !Fine || inPicture.Count == 0 ? "" :
        "  · " + string.Join(", ", inPicture.OrderByDescending(p => p.Value).Take(3).Where(p => p.Value >= 1).Select(p => $"{p.Key} {N((float)p.Value)}"));

    void Note(Frame f)
    {
        float usual = Usual();
        if (usual <= 0) return;   // the first half second has no measure yet
        int w = f.Writing ? 1 : 0;
        logged.Add(f);
        all[w].Add(f.Interval);
        seconds[w] += f.Interval / 1000;
        blockFrames++;
        blockLongest = Math.Max(blockLongest, f.Interval);
        if (f.Interval > usual * Late) { lates[w]++; blockLate++; }
        if (f.Interval > Hitch(usual))
        {
            hitches[w]++; blockHitches++;
            byPart[f.Present >= f.Update && f.Present >= f.Draw ? 2 : f.Draw >= f.Update ? 1 : 0]++;
            Say($"{N(f.At),8}  {N(f.Interval),6}  {N(f.Update),5} ({N(f.Input)} + {N(f.World)} + {N(f.Update - f.Input - f.World)}) / {N(f.Draw),5} / {N(f.Present),5}  {(f.Writing ? "writing" : "")}{(f.Tidying >= 1 ? $"  tidying memory {N(f.Tidying)} ms" : "")}{Slowest()}");
        }
        if (f.At - blockAt >= Span)
        {
            Say($"-- {N(blockAt)} to {N(f.At)} s: {blockFrames} pictures, usually {N(usual)} ms apart, the longest {N(blockLongest)} ms, {blockLate} late, {blockHitches} hitches");
            blockAt = f.At; blockFrames = blockHitches = blockLate = 0; blockLongest = 0;
        }
    }

    /// <summary>A request to the model has ended: so many seconds ago it began to read its prompt, so many seconds ago it began to write.</summary>
    public void Request(double endedAgo, double readingSeconds, double writingSeconds, string what)
    {
        if (log == null) return;
        double end = clock.Elapsed.TotalSeconds - endedAgo, wrote = end - writingSeconds, read = wrote - readingSeconds;
        phases.Add((read, wrote, true));
        phases.Add((wrote, end, false));
        Say($"   request: read its prompt from {N(read)} to {N(wrote)} s, wrote from {N(wrote)} to {N(end)} s · {what}");
    }

    string Measure(IEnumerable<float> intervals)
    {
        var sorted = intervals.OrderBy(v => v).ToArray();
        if (sorted.Length == 0) return "no pictures";
        double seconds = sorted.Sum() / 1000.0;
        string Over(float ms) => $"{sorted.Count(v => v > ms)} ({N(sorted.Count(v => v > ms) / Math.Max(1, seconds) * 60)} a minute)";
        return $"{N(seconds)} s, {sorted.Length} pictures, half within {N(sorted[sorted.Length / 2])} ms, 99 of 100 within {N(sorted[(int)(sorted.Length * .99)])} ms, " +
               $"the longest {N(sorted[^1])} ms · longer than 20 ms: {Over(20)}, than 30 ms: {Over(30)}, than 50 ms: {Over(50)}, than 100 ms: {Over(100)}";
    }

    public void EndLog(string closing)
    {
        if (log == null) return;
        CloseLaps();
        Say("in fixed measures (they compare runs with a different beat of the picture):");
        Say($"all pictures: {Measure(logged.Select(f => f.Interval))}");
        foreach (bool reading in new[] { true, false })
            Say($"while the model was {(reading ? "reading its prompt" : "writing its answer")}: " +
                Measure(logged.Where(f => phases.Any(p => p.Reading == reading && f.At > p.From && f.At <= p.Until)).Select(f => f.Interval)));
        Say($"outside of finished requests: {Measure(logged.Where(f => !phases.Any(p => f.At > p.From && f.At <= p.Until)).Select(f => f.Interval))}");
        for (int w = 1; w >= 0; w--)
        {
            var sorted = all[w].OrderBy(v => v).ToArray();
            if (sorted.Length == 0) { Say($"{(w == 1 ? "while the model was writing" : "while it was not writing")}: no pictures"); continue; }
            Say($"{(w == 1 ? "while the model was writing" : "while it was not writing")}: {N(seconds[w])} s, {sorted.Length} pictures, " +
                $"half of them within {N(sorted[sorted.Length / 2])} ms, 99 of 100 within {N(sorted[(int)(sorted.Length * .99)])} ms, the longest {N(sorted[^1])} ms, " +
                $"{lates[w]} late ({N(lates[w] / Math.Max(1, seconds[w]) * 60)} a minute), {hitches[w]} hitches ({N(hitches[w] / Math.Max(1, seconds[w]) * 60)} a minute)");
        }
        if (stations.Count > 0)
        {
            Say("station by station (computing / drawing / showing: the average picture; memory: asked for per picture, and how often it was tidied, small / middle / whole):");
            stations.Add(Stamp("end"));
            for (int k = 0; k + 1 < stations.Count; k++)
            {
                var (from, to) = (stations[k], stations[k + 1]);
                var there = logged.Where(f => f.At > from.At && f.At <= to.At).ToArray();
                if (there.Length == 0) { Say($"{from.Name}: no pictures"); continue; }
                var worst = there.MaxBy(f => f.Interval);
                Say($"{from.Name}: {Measure(there.Select(f => f.Interval))}");
                Say($"      {N(there.Average(f => f.Update))} / {N(there.Average(f => f.Draw))} / {N(there.Average(f => f.Present))} ms · the longest at {N(worst.At)} s: {N(worst.Update)} / {N(worst.Draw)} / {N(worst.Present)} ms" +
                    $"{(worst.Tidying >= 1 ? $", tidying memory {N(worst.Tidying)} ms" : "")} · memory {N((to.Asked - from.Asked) / 1024.0 / there.Length)} KB a picture, tidied {to.Small - from.Small} / {to.Middle - from.Middle} / {to.Whole - from.Whole}");
            }
        }
        if (Fine)
        {
            Say("part by part (the average picture of each station, ms; each part was waited for, so the sum is more than a usual picture takes):");
            foreach (var (station, pictures, parts) in lapped)
                Say($"{station}: " + string.Join(" · ", parts.OrderByDescending(p => p.Value).Where(p => p.Value / pictures >= .05).Select(p => $"{p.Key} {(p.Value / pictures).ToString("0.00", CultureInfo.InvariantCulture)}")));
        }
        Say($"the hitches spent most of their time: {byPart[0]} computing the world, {byPart[1]} drawing, {byPart[2]} waiting to be shown");
        Say(closing);
        log.Dispose();
        log = null;
    }
}
