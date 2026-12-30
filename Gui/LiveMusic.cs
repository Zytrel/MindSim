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

    const double Window = 9, Enough = 3.5, Look = .28;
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
    float trust, strength, dance, steady;
    bool sounding;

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
        if (active >= 3) sounding = true;
        if (still > 2.5) { sounding = false; active = 0; }
        if (still > .7) Forget();

        // Loud and quiet are measured by the loudest of the last while, so that a quiet player dances as well as a loud one.
        float slower = (float)Math.Exp(-step / 25);
        topLoud = MathF.Max(l, topLoud * slower); topBass = MathF.Max(b, topBass * slower); topHigh = MathF.Max(h, topHigh * slower);
        if ((sinceLook += step) >= Look && count * step >= Enough) { sinceLook = 0; LookBack(); }

        while (period > 0 && beatAt + period <= slices * step) { beatAt += period; beat++; }
        float much = MathF.Max(steady, trust);
        float level = still > .1 ? 0 : MathF.Min(1, l / (MathF.Max(topLoud, .002f) * .8f));
        bool sure = trust > .3f && period > 0;
        lock (gate)
            state = new State(sounding, still > .3, level * much, still > .1 ? 0 : much * MathF.Min(1, b / (MathF.Max(topBass, .002f) * .8f)),
                still > .1 ? 0 : much * MathF.Min(1, h / (MathF.Max(topHigh, .0008f) * .8f)), still > .3 ? 0 : dance * trust,
                sure ? 60 / period : 0, beatAt, beat, sure ? period : 0, sure ? strength * trust * MathF.Min(1, level * 2.5f) : 0);
    }

    /// <summary>After silence something new begins: the old beat says nothing about it.</summary>
    void Forget()
    {
        count = 0; period = 0; trust = 0; steady = 0; dance = 0; against = 0; sinceLook = 0;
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
        steady += (even - steady) * .12f;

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
        a.FindBeats(flux);
        Follow(a, n);
    }

    /// <summary>
    /// The running beat is drawn towards the newly found one. Only when several looks in a row agree is it trusted
    /// (speech and noise give another beat every time), and only when several disagree is it given up.
    /// </summary>
    void Follow(MusicAnalysis a, int n)
    {
        double found = 0, place = 0;
        int beats = a.Beats.Length;
        if (a.Tempo > 0 && beats >= 5)
        {
            // The line through the last beats: finer than one slice.
            int first = Math.Max(0, beats - 14);
            double rough = 60 / a.Tempo, x = 0, y = 0, xx = 0, xy = 0;
            int m = beats - first, at = 0;
            for (int i = first; i < beats; i++)
            {
                if (i > first) at += Math.Max(1, (int)Math.Round((a.Beats[i] - a.Beats[i - 1]) / rough));
                x += at; y += a.Beats[i]; xx += (double)at * at; xy += at * (double)a.Beats[i];
            }
            found = (m * xy - x * y) / (m * xx - x * x);
            place = (y - found * x) / m + found * at + (slices - n) * step;
            double wide = 0;
            at = 0;
            for (int i = first; i < beats; i++)
            {
                if (i > first) at += Math.Max(1, (int)Math.Round((a.Beats[i] - a.Beats[i - 1]) / rough));
                double miss = a.Beats[i] - (y - found * x) / m - found * at;
                wide += miss * miss / m;
            }
            // Machines and drummers keep time; the beats found in speech stumble. Where a sound is as even as music
            // (see LookBack), a player may be freer.
            if (Math.Sqrt(wide) / found > .022 + .045 * steady || a.Clear < .15) found = 0;
            else if (Math.Abs(found / rough - 1) > .08) found = 0;
        }
        float lively = 0, hit = 0;
        int last = Math.Max(0, n - (int)(2 / step));
        for (int i = last; i < n; i++) lively += a.Dance[i] / (n - last);
        for (int i = Math.Max(0, beats - 8); i < beats; i++) hit += a.Strength[i] / Math.Min(8, beats);

        if (found <= 0) { Doubt(); return; }
        if (period > 0)
        {
            double off = (place - beatAt) / period;
            off -= Math.Round(off);
            if (Math.Abs(found / period - 1) < .05 && Math.Abs(off) < .18)
            {
                period += (found - period) * .3;
                beatAt += off * period * .35;
                trust = MathF.Min(1, trust + .22f); against = 0;
                strength += (hit - strength) * .3f; dance += (lively - dance) * .3f;
                return;
            }
            // Half or double the tempo is another way of counting the same beat: no reason to change quickly.
            double times = found / period;
            bool other = Math.Abs(times - 2) < .12 || Math.Abs(times - .5) < .03;
            if (++against < (other ? 18 : 4)) { if (!other) Doubt(); return; }
        }
        period = found; beatAt = place; against = 0; beat++;
        while (beatAt > slices * step) beatAt -= period;
        trust = MathF.Min(trust, .15f); strength = hit; dance = lively;

        void Doubt()
        {
            trust = MathF.Max(0, trust - .12f);
            if (trust <= 0) period = 0;
        }
    }
}
