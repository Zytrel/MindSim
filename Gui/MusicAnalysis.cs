namespace MindSim;

/// <summary>
/// What a song does over time, worked out once before it plays (the web version does the same: web/js/musicanalysis.js):
/// loudness, basses and highs for every short slice, the places of the beat, and how lively the music is.
/// Looking these up while it plays costs the picture nothing.
/// </summary>
sealed class MusicAnalysis
{
    public const int Size = 1024, Hop = 512;
    public double Step;                       // seconds from one slice to the next
    public float[] Loud = Array.Empty<float>(), Bass = Array.Empty<float>(), High = Array.Empty<float>(), Dance = Array.Empty<float>();
    public float[] Beats = Array.Empty<float>(), Strength = Array.Empty<float>();   // seconds, 0 to 1
    public double Clear;                      // how clear the beat is, 0 to 1
    public double Tempo;                      // beats a minute; 0 where the music has no clear beat

    /// <param name="stereo">Interleaved left and right.</param>
    public static MusicAnalysis Of(short[] stereo, int rate)
    {
        // About 22 kHz is enough to listen for beats.
        int group = Math.Max(1, (int)Math.Round(rate / 22050.0)), frames = stereo.Length / 2 / group;
        var mono = new float[Math.Max(frames, Size)];
        for (int i = 0; i < frames; i++)
        {
            int sum = 0;
            for (int k = 0; k < group * 2; k++) sum += stereo[i * group * 2 + k];
            mono[i] = sum / (group * 2 * 32768f);
        }
        double sr = rate / (double)group;
        int n = 1 + (mono.Length - Size) / Hop;
        // Quiet recordings are listened to as closely as loud ones.
        var levels = new float[n];
        for (int f = 0; f < n; f++)
        {
            double power = 0;
            for (int i = 0; i < Hop; i++) power += mono[f * Hop + i] * mono[f * Hop + i];
            levels[f] = (float)Math.Sqrt(power / Hop);
        }
        Array.Sort(levels);
        float gain = .25f / Math.Max(.02f, levels[(int)((n - 1) * .95)]);
        var ear = new Ear(sr);
        float[] now = new float[ear.Bands], before = new float[ear.Bands];
        var a = new MusicAnalysis { Step = Hop / sr, Loud = new float[n], Bass = new float[n], High = new float[n], Dance = new float[n] };
        var flux = new float[n];
        for (int f = 0; f < n; f++)
        {
            (a.Loud[f], a.Bass[f], a.High[f]) = ear.Listen(mono.AsSpan(f * Hop, Size), now);
            float rise = ear.Rise(now, before, gain);
            flux[f] = f > 0 ? rise : 0;
        }
        // Everything relative to the song itself; near silence stays silent.
        Normalize(a.Loud, .02f); Normalize(a.Bass, .02f); Normalize(a.High, .008f);
        a.FindBeats(flux);
        return a;
    }

    /// <summary>Listens to one slice after another: the same ear for a whole song and for what is playing just now.</summary>
    internal sealed class Ear
    {
        readonly List<int> bands = new() { 1 };
        readonly float[] window = new float[Size], re = new float[Size], im = new float[Size];
        readonly int low0, low1, high0, high1;
        public int Bands => bands.Count - 1;

        public Ear(double sr)
        {
            // Beats are looked for in bands as wide as the ear hears them, the basses counting most.
            while (bands[^1] < Size / 2) bands.Add(Math.Min(Size / 2, Math.Max(bands[^1] + 1, (int)(bands[^1] * 1.3))));
            for (int i = 0; i < Size; i++) window[i] = .5f - .5f * MathF.Cos(MathF.Tau * i / Size);
            int Bin(double hz) => Math.Clamp((int)Math.Round(hz * Size / sr), 1, Size / 2 - 1);
            low0 = Bin(30); low1 = Bin(180); high0 = Bin(4000); high1 = Bin(10500);
        }

        /// <param name="strong">Takes how strong every band is.</param>
        public (float Loud, float Bass, float High) Listen(ReadOnlySpan<float> mono, Span<float> strong)
        {
            double power = 0;
            for (int i = 0; i < Size; i++)
            {
                float s = mono[i];
                power += s * s;
                re[i] = s * window[i]; im[i] = 0;
            }
            Fft(re, im);
            float bass = 0, high = 0;
            for (int k = 1; k < Size / 2; k++)
            {
                float mag = MathF.Sqrt(re[k] * re[k] + im[k] * im[k]) / (Size / 4);
                if (k >= low0 && k <= low1) bass += mag * mag;
                if (k >= high0 && k <= high1) high += mag * mag;
            }
            for (int b = 0; b + 1 < bands.Count; b++)
            {
                float sum = 0;
                for (int k = bands[b]; k < bands[b + 1]; k++) sum += re[k] * re[k] + im[k] * im[k];
                strong[b] = MathF.Sqrt(sum);
            }
            return ((float)Math.Sqrt(power / Size), MathF.Sqrt(bass), MathF.Sqrt(high));
        }

        /// <summary>How much louder the bands have become since the slice before; "before" takes the new levels.</summary>
        public float Rise(ReadOnlySpan<float> strong, Span<float> before, float gain)
        {
            float rise = 0;
            for (int b = 0; b + 1 < bands.Count; b++)
            {
                float level = MathF.Log(1 + 100 * gain * strong[b] / (Size / 4));
                if (level > before[b]) rise += (level - before[b]) * (bands[b] <= low1 ? 2.5f : 1);
                before[b] = level;
            }
            return rise;
        }
    }

    static void Normalize(float[] v, float floor)
    {
        var sorted = (float[])v.Clone();
        Array.Sort(sorted);
        float top = Math.Max(floor, sorted[(int)((sorted.Length - 1) * .95)]);
        for (int i = 0; i < v.Length; i++) v[i] = Math.Min(1, v[i] / top);
    }

    static readonly double[] W = { 1, 1, 1, 2 };   // how much one, two, three and four beats later count: four are most often a bar

    /// <summary>From the rises of all slices (and Loud) to tempo, beats and liveliness.</summary>
    /// <param name="near">Slices from beat to beat that are already trusted: held on to where another tempo fits only a little better.</param>
    /// <param name="around">Seconds to each side over which the liveliness is judged.</param>
    /// <param name="evenly">Look whether even hits were taken for every other one (a few seconds are too little to tell).</param>
    internal void FindBeats(float[] flux, double near = 0, double around = 3, bool evenly = true)
    {
        int n = flux.Length;
        // Onsets: what rises above its surroundings.
        var onset = new float[n];
        var sum = new double[n + 1];
        for (int i = 0; i < n; i++) sum[i + 1] = sum[i] + flux[i];
        double square = 0;
        for (int i = 0; i < n; i++)
        {
            int from = Math.Max(0, i - 12), to = Math.Min(n, i + 13);
            onset[i] = (float)Math.Max(0, flux[i] - (sum[to] - sum[from]) / (to - from));
            square += onset[i] * onset[i];
        }
        float scale = (float)Math.Sqrt(square / n);
        if (scale < 1e-4f) return;
        for (int i = 0; i < n; i++) onset[i] /= scale;

        // The tempo: the distance at which the onsets repeat best, preferring what people would clap to.
        var soft = new float[n];
        for (int i = 0; i < n; i++) soft[i] = .5f * onset[i] + .25f * (onset[Math.Max(0, i - 1)] + onset[Math.Min(n - 1, i + 1)]);
        float mean = soft.Average();
        double Alike(int lag) { double s = 0; for (int i = lag; i < n; i++) s += (soft[i] - mean) * (soft[i - lag] - mean); return s / Math.Max(1, n - lag); }
        double shortest = 60 / 190.0 / Step, longest = 60 / 60.0 / Step;
        int period = 0;
        var alike = new double[Math.Min(n / 2, (int)(W.Length * longest) + 2) + 1];
        for (int lag = 0; lag < alike.Length; lag++) alike[lag] = Alike(lag);
        double zero = alike[0], best = 0;
        // A true beat fits again after two, three and four beats; a rhythm that only happens to repeat does not.
        for (double p = shortest; p <= longest && 2 * p < alike.Length - 1; p += .1)
        {
            double fits = 0, weight = 0;
            for (int m = 1; m <= W.Length && m * p < alike.Length - 1; m++)
            {
                double x = m * p, w = W[m - 1];
                int i = (int)x;
                fits += w * (alike[i] + (alike[i + 1] - alike[i]) * (x - i));
                weight += w;
            }
            double octaves = Math.Log2(60 / (p * Step) / 110);
            double value = fits / weight * Math.Exp(-.5 * octaves * octaves / (.9 * .9));
            if (near > 0 && Math.Abs(p / near - 1) < .04) value *= 1.15;
            if (value > best) { best = value; period = (int)(p + .5); }
        }
        // A beat between two slices can line up better every second time. Count the
        // intervening hits only if both their timing and their loudness agree. Only for hits as hard as drums:
        // an evenly picked guitar looks the same but is calm, and at twice the tempo the world would dance wildly to it.
        if (evenly && scale > 6 && period >= Math.Round(120 / 190.0 / Step))
        {
            int shorter = period / 2;
            if (period % 2 != 0 && Alike(shorter + 1) > Alike(shorter)) shorter++;
            if (Alike(shorter) > Math.Max(.5 * zero, .85 * Alike(period)))
            {
                double difference = 0, energy = 0;
                for (int i = shorter; i < n; i++)
                {
                    double x = Loud[i], y = Loud[i - shorter];
                    difference += (x - y) * (x - y);
                    energy += x * x + y * y;
                }
                if (difference < .04 * energy) period = shorter;
            }
        }
        double clear = Clear = period > 0 ? Math.Clamp((Alike(period) / zero - .08) / .17, 0, 1) * Math.Clamp((scale - 1.5) / 2.5, 0, 1) : 0;   // soft pads and hiss have no beat

        // Lively music: fast beats or many onsets, and loud enough. Judged over about six seconds.
        var peaks = new double[n + 1];
        for (int i = 0; i < n; i++)
        {
            bool peak = onset[i] > 1.2f && (i == 0 || onset[i] >= onset[i - 1]) && (i == n - 1 || onset[i] > onset[i + 1]);
            peaks[i + 1] = peaks[i] + (peak ? 1 : 0);
        }
        var loudness = new double[n + 1];
        for (int i = 0; i < n; i++) loudness[i + 1] = loudness[i] + Loud[i];
        double fast = period > 0 ? Math.Clamp((60 / (period * Step) - 75) / 45, 0, 1) : 0;
        int half = (int)(around / Step);
        for (int i = 0; i < n; i++)
        {
            int from = Math.Max(0, i - half), to = Math.Min(n, i + half + 1);
            double busy = Math.Clamp(((peaks[to] - peaks[from]) / ((to - from) * Step) - 1.6) / 2.8, 0, 1);
            double loud = Math.Clamp(((loudness[to] - loudness[from]) / (to - from) - .12) / .3, 0, 1);
            Dance[i] = (float)(clear * loud * Math.Min(1, .75 * fast + .55 * busy));
        }
        if (clear <= 0) return;
        Tempo = 60 / (period * Step);

        // The beats themselves: places about one period apart that fall on as many strong onsets as possible.
        var score = new float[n];
        var from_ = new int[n];
        for (int i = 0; i < n; i++)
        {
            float top = 0; int at = -1;
            for (int j = Math.Max(0, i - 2 * period); j <= i - period / 2; j++)
            {
                double off = Math.Log((i - j) / (double)period);
                float value = (float)(score[j] - 100 * off * off);
                if (at < 0 || value > top) { top = value; at = j; }
            }
            score[i] = soft[i] + (at >= 0 ? Math.Max(0, top) : 0);
            from_[i] = at >= 0 && top > 0 ? at : -1;
        }
        int last = n - 1;
        for (int i = Math.Max(0, n - period); i < n; i++) if (score[i] > score[last]) last = i;
        var places = new List<int>();
        for (int i = last; i >= 0; i = from_[i]) places.Add(i);
        places.Reverse();
        // A slice hears the Size samples from its start: the onset lies near the end of its window.
        double offset = Size * .6 / (Hop / Step);
        Beats = places.Select(i => (float)(i * Step + offset)).ToArray();
        Strength = places.Select(i =>
        {
            float hit = 0, loud = 0;
            for (int j = Math.Max(0, i - 2); j <= Math.Min(n - 1, i + 2); j++) { hit = Math.Max(hit, onset[j]); loud = Math.Max(loud, Loud[j]); }
            return (float)(clear * Math.Clamp(.35 + hit / 5, 0, 1) * Math.Clamp(loud * 2.5 - .1, 0, 1));
        }).ToArray();
    }

    static void Fft(float[] re, float[] im)
    {
        int n = re.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j) { (re[i], re[j]) = (re[j], re[i]); (im[i], im[j]) = (im[j], im[i]); }
        }
        for (int size = 2; size <= n; size <<= 1)
        {
            float angle = -MathF.Tau / size, stepRe = MathF.Cos(angle), stepIm = MathF.Sin(angle);
            for (int start = 0; start < n; start += size)
            {
                float wr = 1, wi = 0;
                for (int k = 0; k < size / 2; k++)
                {
                    int a = start + k, b = a + size / 2;
                    float tr = re[b] * wr - im[b] * wi, ti = re[b] * wi + im[b] * wr;
                    re[b] = re[a] - tr; im[b] = im[a] - ti;
                    re[a] += tr; im[a] += ti;
                    (wr, wi) = (wr * stepRe - wi * stepIm, wr * stepIm + wi * stepRe);
                }
            }
        }
    }

    /// <summary>Carry the previous pulse through the attack instead of dropping to zero on every beat.</summary>
    public float Pulse(int beat, float since)
    {
        return beat == 0 ? Pulse(0, Strength[0], 1, since) : Pulse(Strength[beat - 1], Strength[beat], Beats[beat] - Beats[beat - 1], since);
    }

    /// <param name="before">Strength of the beat before.</param>
    /// <param name="apart">Seconds between the two.</param>
    public static float Pulse(float before, float strength, float apart, float since)
    {
        const float attack = .06f, decay = .17f;
        if (since >= attack) return strength * MathF.Exp(-(since - attack) / decay);
        float t = since / attack;
        return float.Lerp(before * MathF.Exp(-(apart + since - attack) / decay), strength, t * t * (3 - 2 * t));
    }

    /// <summary>A value between the slices at this second.</summary>
    public float At(float[] v, double seconds)
    {
        if (v.Length == 0) return 0;
        double x = Math.Clamp(seconds / Step - 1, 0, v.Length - 1);
        int i = (int)x, j = Math.Min(v.Length - 1, i + 1);
        return float.Lerp(v[i], v[j], (float)(x - i));
    }
}
