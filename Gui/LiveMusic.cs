// Listening along to what is playing just now (see SystemSound.cs). A song from a file is heard as a whole before it
// starts; here only what has sounded so far is known. So the last seconds are looked at again and again with the same
// ear and the same search for the beat (MusicAnalysis.cs), and from them the coming beats are told in advance.
// The sound itself is only listened to: nothing of it is kept beyond these seconds, written down or sent.
namespace MindSim;

sealed class LiveMusic
{
    /// <summary>What is known at this moment. Times are seconds on the clock of the listener (see Time).</summary>
    public readonly record struct State(
        bool Sounding,          // something has been playing for a while; stays true through short gaps
        bool Quiet,             // nothing to be heard at this very moment
        float Loud, float Bass, float High, float Dance,
        double Tempo,           // beats a minute; 0 as long as no beat is certain
        double BeatAt, int Beat, double Period, float Strength);

    const double Window = 12, Enough = 2.6, Look = .23;
    const float Silence = .0006f;               // about -64 dB: below this nothing plays

    readonly double step;
    readonly int group, room;
    readonly MusicAnalysis.Ear ear;
    readonly float[] mono = new float[MusicAnalysis.Size];
    int filled, gathered;
    double sum;
    // The last seconds, slice by slice, the oldest first.
    readonly float[] loud, bass, high;
    readonly float[][] strong;
    int count;
    long slices;                                // all slices so far, counted from the start
    double heard;                               // seconds of sound so far
    float topLoud, topBass, topHigh;
    double active, still, sinceLook;
    // The beat that runs along.
    double beatAt, period;
    int beat, against;
    float trust, strength, dance, steady, recent;
    bool sounding, looked;

    readonly object gate = new();
    State state;
    double ahead = double.NaN;

    public LiveMusic(int rate)
    {
        group = Math.Max(1, (int)Math.Round(rate / 22050.0));
        double sr = rate / (double)group;
        step = MusicAnalysis.Hop / sr;
        ear = new(sr);
        room = (int)(Window / step);
        loud = new float[room]; bass = new float[room]; high = new float[room];
        strong = new float[room][];
        for (int i = 0; i < room; i++) strong[i] = new float[ear.Bands];
    }

    public State Now { get { lock (gate) return state; } }

    /// <summary>The second of the sound that is playing at this moment of the given clock.</summary>
    public double Time(double clock) { lock (gate) return double.IsNaN(ahead) ? 0 : clock + ahead; }

    /// <param name="samples">Left and right (or more) in turn.</param>
    /// <param name="clock">Now, in seconds of a steady clock.</param>
    /// <param name="own">How loud MindSim itself just was, where its sounds are part of what is heard; otherwise 0.</param>
    public void Hear(ReadOnlySpan<float> samples, int channels, int rate, double clock, float own = 0)
    {
        int frames = samples.Length / channels;
        for (int i = 0; i < frames; i++)
        {
            for (int c = 0; c < channels; c++) sum += samples[i * channels + c];
            if (++gathered < group) continue;
            float s = (float)(sum / (group * channels));
            mono[filled++] = float.IsFinite(s) ? s : 0;
            gathered = 0; sum = 0;
            if (filled < MusicAnalysis.Size) continue;
            Slice(own);
            Array.Copy(mono, MusicAnalysis.Hop, mono, 0, MusicAnalysis.Size - MusicAnalysis.Hop);
            filled = MusicAnalysis.Size - MusicAnalysis.Hop;
        }
        heard += frames / (double)rate;
        // Sound comes in portions, sometimes late, never early: the earliest ones tell the time.
        lock (gate)
        {
            double now = heard - clock;
            ahead = double.IsNaN(ahead) || now > ahead || now < ahead - .5 ? now : ahead + (now - ahead) * .01;
        }
    }

    void Slice(float own)
    {
        if (count == room)
        {
            Array.Copy(loud, 1, loud, 0, room - 1); Array.Copy(bass, 1, bass, 0, room - 1); Array.Copy(high, 1, high, 0, room - 1);
            var first = strong[0];
            Array.Copy(strong, 1, strong, 0, room - 1);
            strong[^1] = first;
            count--;
        }
        var (l, b, h) = ear.Listen(mono, strong[count]);
        loud[count] = l; bass[count] = b; high[count] = h;
        count++; slices++;

        bool plays = l > Silence + own * 1.5f;
        still = plays ? 0 : still + step;
        // The gaps between the hits of a drum belong to it.
        active = still < .5 ? Math.Min(4, active + step) : Math.Max(0, active - step);
        // One notification is not music; and the pause between two songs is not the end of it.
        if (active >= 2) sounding = true;
        if (still > 2.5) { sounding = false; active = 0; }
        if (still > .7) Forget();

        // Loud and quiet are measured by the loudest of the last while, so that a quiet player dances as well as a loud one.
        float slower = (float)Math.Exp(-step / 25);
        topLoud = MathF.Max(l, topLoud * slower); topBass = MathF.Max(b, topBass * slower); topHigh = MathF.Max(h, topHigh * slower);
        if ((sinceLook += step) >= Look && count * step >= Enough) { sinceLook = 0; LookBack(); }

        while (period > 0 && beatAt + period <= slices * step) { beatAt += period; beat++; }
        float much = MathF.Max(steady, trust);
        float level = still > .1 ? 0 : MathF.Min(1, l / (MathF.Max(topLoud, .002f) * .8f));
        recent = MathF.Max(level, recent * (float)Math.Exp(-step / .5));
        bool sure = trust > .3f && period > 0;
        lock (gate)
            state = new State(sounding, still > .3, level * much, still > .1 ? 0 : much * MathF.Min(1, b / (MathF.Max(topBass, .002f) * .8f)),
                still > .1 ? 0 : much * MathF.Min(1, h / (MathF.Max(topHigh, .0008f) * .8f)), still > .3 ? 0 : dance * trust,
                sure ? 60 / period : 0, beatAt, beat, sure ? period : 0, sure ? strength * trust * MathF.Min(1, recent * 2.5f) : 0);
    }

    /// <summary>After silence something new begins: the old beat says nothing about it.</summary>
    void Forget()
    {
        count = 0; period = 0; trust = 0; steady = 0; dance = 0; against = 0; sinceLook = 0; newer = 0; known = 0; looked = false;
        topLoud = topBass = topHigh = 0;
    }

    /// <summary>Looks at the last seconds as a whole.</summary>
    void LookBack()
    {
        int n = count;
        var a = new MusicAnalysis { Step = step, Loud = new float[n], Dance = new float[n] };
        var sorted = loud.AsSpan(0, n).ToArray();
        float mean = sorted.Average();
        // Speech is full of small gaps, music hardly ever.
        int from = Math.Max(0, n - (int)(5 / step));
        float around = 0;
        for (int i = from; i < n; i++) around += loud[i] / (n - from);
        int gaps = 0;
        for (int i = from; i < n; i++) if (loud[i] < .4f * around) gaps++;
        float even = Math.Clamp((.2f - gaps / (float)(n - from)) / .12f, 0, 1);
        steady = looked ? steady + (even - steady) * .2f : even;
        looked = true;

        Array.Sort(sorted);
        float top = MathF.Max(.0015f, sorted[(int)((n - 1) * .95)]);
        for (int i = 0; i < n; i++) a.Loud[i] = MathF.Min(1, loud[i] / top);
        var flux = new float[n];
        var before = new float[ear.Bands];
        for (int i = 0; i < n; i++)
        {
            float rise = ear.Rise(strong[i], before, .25f / top);
            flux[i] = i > 0 ? rise : 0;
        }
        a.FindBeats(flux, trust > .5f ? period / step : 0, 1.2, evenly: false);
        var whole = Line(a, n);

        // The last few seconds alone: they tell first that another song has begun, and that the music rests.
        int few = Math.Min(n, (int)(Few / step));
        if (period > 0 && n > few * 1.3)
        {
            var b = new MusicAnalysis { Step = step, Loud = a.Loud[^few..], Dance = new float[few] };
            b.FindBeats(flux[^few..], 0, 1.2, evenly: false);
            var late = Line(b, few);
            double times = late.Period / period;
            bool other = late.Period > 0 && Alien(times);
            // Again and again the same foreign tempo: the old seconds are thrown away, they belong to another song.
            newer = !other ? 0 : Math.Abs(late.Period / newPeriod - 1) < .05 ? newer + 1 : 1;
            newPeriod = late.Period;
            if (newer >= 5 && !(whole.Period > 0 && Math.Abs(whole.Period / period - 1) < .04 && whole.Clear > late.Clear + .2))
            {
                Cut(few);
                Start(late, .5f);
                return;
            }
        }
        Follow(whole);
    }

    const double Few = 4.5;
    int newer;
    double newPeriod;

    /// <summary>Not the same tempo, and not the same one counted in halves, thirds or doubles either.</summary>
    static bool Alien(double times)
    {
        foreach (double same in new[] { 1, 2, .5, 1.5, 2 / 3.0, 4 / 3.0, .75, 3, 1 / 3.0 }) if (Math.Abs(times / same - 1) < .035) return false;
        return true;
    }

    /// <summary>Only the last slices stay.</summary>
    void Cut(int keep)
    {
        int gone = count - keep;
        Array.Copy(loud, gone, loud, 0, keep); Array.Copy(bass, gone, bass, 0, keep); Array.Copy(high, gone, high, 0, keep);
        for (int i = 0; i < keep; i++) (strong[i], strong[i + gone]) = (strong[i + gone], strong[i]);
        count = keep; newer = 0;
    }

    /// <summary>A beat as found: seconds from one to the next (0: none), where the last one was, how clear, how strong and how lively.</summary>
    readonly record struct Found(double Period, double Place, double Clear, float Hit, float Lively);

    Found Line(MusicAnalysis a, int n)
    {
        int beats = a.Beats.Length;
        float lively = 0, hit = 0;
        int last = Math.Max(0, n - (int)(1 / step));
        for (int i = last; i < n; i++) lively += a.Dance[i] / (n - last);
        if (a.Tempo <= 0 || beats < (steady > .5f ? 4 : 7) || a.Clear < .15) return new(0, 0, 0, 0, 0);
        for (int i = Math.Max(0, beats - 6); i < beats; i++) hit += a.Strength[i] / Math.Min(6, beats);
        // The line through the last beats: finer than one slice.
        int first = Math.Max(0, beats - 12);
        double rough = 60 / a.Tempo, x = 0, y = 0, xx = 0, xy = 0, wide = 0;
        int m = beats - first;
        var at = new int[m];
        for (int i = 0; i < m; i++)
        {
            if (i > 0) at[i] = at[i - 1] + Math.Max(1, (int)Math.Round((a.Beats[first + i] - a.Beats[first + i - 1]) / rough));
            double b = a.Beats[first + i];
            x += at[i]; y += b; xx += (double)at[i] * at[i]; xy += at[i] * b;
        }
        double found = (m * xy - x * y) / (m * xx - x * x), begin = (y - found * x) / m;
        for (int i = 0; i < m; i++) { double miss = a.Beats[first + i] - begin - found * at[i]; wide += miss * miss / m; }
        // Machines and drummers keep time; the beats found in speech stumble. Where a sound is as even as music
        // (see LookBack), a player may be freer.
        if (Math.Sqrt(wide) / found > .022 + .045 * steady || Math.Abs(found / rough - 1) > .08) return new(0, 0, 0, 0, 0);
        return new(found, begin + found * at[^1] + (slices - n) * step, a.Clear, hit, lively);
    }

    /// <summary>
    /// The running beat is drawn towards the newly found one. Only when several looks in a row agree is it trusted
    /// (speech and noise give another beat every time), and only when several disagree is it given up.
    /// </summary>
    void Follow(Found f)
    {
        if (f.Period <= 0) { Doubt(); return; }
        if (period > 0)
        {
            double off = (f.Place - beatAt) / period;
            off -= Math.Round(off);
            if (Math.Abs(f.Period / period - 1) < .05 && Math.Abs(off) < .18)
            {
                period += (f.Period - period) * .35;
                beatAt += off * period * .4;
                trust = MathF.Min(1, trust + .25f); against = 0; known += Look;
                strength += (f.Hit - strength) * .4f; dance += (f.Lively - dance) * .5f;
                return;
            }
            // Half or double the tempo is another way of counting the same beat: no reason to change quickly.
            double times = f.Period / period;
            bool other = Math.Abs(times - 2) < .12 || Math.Abs(times - .5) < .03;
            if (++against < (other ? 18 : trust > .9f ? 6 : 3)) { if (!other) Doubt(); return; }
        }
        Start(f, .1f + .25f * (float)f.Clear);
    }

    void Start(Found f, float sure)
    {
        period = f.Period; beatAt = f.Place; against = 0; beat++; known = 0;
        while (beatAt > slices * step) beatAt -= period;
        trust = sure; strength = f.Hit; dance = f.Lively;
    }

    /// <summary>A beat that has run for long is not lost in a quiet passage: it goes on, and so does the dance when it is loud again.</summary>
    double known;
    void Doubt()
    {
        trust = MathF.Max(0, trust - (known > 6 ? .035f : .12f));
        if (trust <= 0) period = 0;
    }
}
