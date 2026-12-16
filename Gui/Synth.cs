// The sounds of MindSim are not recordings: every one is computed here from sine waves, filtered noise and
// a plucked string, so the program needs no sound files. The web version computes exactly the same sounds
// (web/js/synth.js is a line-by-line copy of this file), so both versions sound alike.
// All sounds are tuned to D major pentatonic (D E F# A B), which makes any overlap consonant.
namespace MindSim;

static class Synth
{
    public const int Rate = 44100;

    /// <summary>Deterministic noise (xorshift), so that every start sounds the same.</summary>
    sealed class Noise
    {
        uint s;
        public Noise(uint seed) => s = seed;
        public float Next()
        {
            s ^= s << 13; s ^= s >> 17; s ^= s << 5;
            return s / 4294967296f * 2 - 1;
        }
    }

    /// <summary>State-variable filter: low, band and high pass of the same signal.</summary>
    sealed class Filter
    {
        float low, band;
        public float Low, Band, High;
        public void Run(float input, float cutoff, float damping)
        {
            float f = 2 * MathF.Sin(MathF.PI * MathF.Min(cutoff, Rate / 6f) / Rate);
            Low = low + f * band;
            High = input - Low - damping * band;
            Band = band + f * High;
            low = Low; band = Band;
        }
    }

    static float[] Buffer(float seconds) => new float[(int)(seconds * Rate)];

    /// <summary>A soft attack (seconds) followed by an exponential decay (time constant in seconds).</summary>
    static float Envelope(float t, float attack, float decay) =>
        t < 0 ? 0 : t < attack ? Smooth(t / attack) : MathF.Exp(-(t - attack) / decay);

    static float Smooth(float u) => u * u * (3 - 2 * u);

    /// <summary>A bell or glass tone: partials (ratio to the base frequency, loudness, decay time).</summary>
    static void Bell(float[] o, float start, float freq, float gain, float attack, params (float Ratio, float Amp, float Decay)[] partials)
    {
        int s0 = (int)(start * Rate);
        for (int n = s0; n < o.Length; n++)
        {
            float t = (n - s0) / (float)Rate, v = 0;
            foreach (var p in partials) v += p.Amp * MathF.Sin(MathF.Tau * freq * p.Ratio * t) * Envelope(t, attack, p.Decay);
            o[n] += v * gain;
        }
    }

    /// <summary>
    /// A wide, soft space around a sound (a reverb in the style of Freeverb: six damped echo loops and two diffusers),
    /// so that every sound seems to float far away in space. wet: how much of the space is heard.
    /// </summary>
    static float[] Space(float[] dry, float wet, float tail = 2.2f)
    {
        var o = new float[dry.Length + (int)(tail * Rate)];
        int[] combLengths = { 1116, 1188, 1277, 1356, 1422, 1491 }, allLengths = { 556, 341 };
        var combs = combLengths.Select(n => new float[n]).ToArray();
        var alls = allLengths.Select(n => new float[n]).ToArray();
        var store = new float[combs.Length];
        var rev = new float[o.Length];
        float dryPeak = 0, revPeak = 0;
        for (int n = 0; n < o.Length; n++)
        {
            float input = n < dry.Length ? dry[n] : 0, sum = 0;
            dryPeak = MathF.Max(dryPeak, MathF.Abs(input));
            for (int c = 0; c < combs.Length; c++)
            {
                var buf = combs[c];
                int i = n % buf.Length;
                float output = buf[i];
                store[c] = output * 0.6f + store[c] * 0.4f;   // the walls swallow the highs
                buf[i] = input + store[c] * 0.87f;
                sum += output;
            }
            for (int a = 0; a < alls.Length; a++)
            {
                var buf = alls[a];
                int i = n % buf.Length;
                float back = buf[i];
                buf[i] = sum + back * 0.5f;
                sum = back - sum;
            }
            rev[n] = sum;
            revPeak = MathF.Max(revPeak, MathF.Abs(sum));
        }
        float k = revPeak > 0 ? dryPeak / revPeak : 0;
        for (int n = 0; n < o.Length; n++) o[n] = (n < dry.Length ? dry[n] : 0) * (1 - 0.5f * wet) + rev[n] * k * wet;
        return o;
    }

    /// <summary>
    /// Makes a sound dull and distant, as if heard through water: two soft low-pass filters in a row, whose
    /// limit sways slowly up and down.
    /// </summary>
    static void Muffle(float[] o)
    {
        var first = new Filter(); var second = new Filter();
        for (int n = 0; n < o.Length; n++)
        {
            float t = n / (float)Rate, cutoff = 650 + 200 * MathF.Sin(MathF.Tau * 0.6f * t);
            first.Run(o[n], cutoff, 1.4f);
            second.Run(first.Low, cutoff, 1.4f);
            o[n] = second.Low;
        }
    }

    /// <summary>Scales a sound so that its loudest point lies at 0.9, and fades out the last 30 ms without a click.</summary>
    static float[] Finish(float[] o, float space = 0)
    {
        if (space > 0) o = Space(o, space);
        Muffle(o);
        float peak = 0;
        foreach (var v in o) peak = MathF.Max(peak, MathF.Abs(v));
        float k = peak > 0 ? 0.9f / peak : 0;
        int fade = Math.Min(o.Length, (int)(0.03f * Rate));
        for (int n = 0; n < o.Length; n++)
        {
            float edge = n >= o.Length - fade ? (o.Length - n) / (float)fade : 1;
            o[n] *= k * edge;
        }
        return o;
    }

    // ---------------------------------------------------------------- the sounds

    /// <summary>Something good happens: a small, soft bell (A4).</summary>
    public static float[] Chime()
    {
        var o = Buffer(1.6f);
        Bell(o, 0, 440, 1, 0.03f, (1, 1, 0.7f), (2, 0.2f, 0.35f), (3, 0.06f, 0.15f));
        return Finish(o, 0.75f);
    }

    /// <summary>Something bad happens: a soft, low, muffled tone that sinks a little (D3 towards C3).</summary>
    public static float[] Knock()
    {
        var o = Buffer(1.2f);
        float phase = 0;
        for (int n = 0; n < o.Length; n++)
        {
            float t = n / (float)Rate;
            float freq = 146.83f - 16 * Smooth(MathF.Min(1, t / 0.8f));
            phase += MathF.Tau * freq / Rate;
            o[n] = (MathF.Sin(phase) + 0.2f * MathF.Sin(2 * phase)) * Envelope(t, 0.04f, 0.4f);
        }
        return Finish(o, 0.6f);
    }

    /// <summary>A new reality appears: a soft tone that swells slowly and rises a fifth (G3 to D4).</summary>
    public static float[] Birth()
    {
        var o = Buffer(1.6f);
        float phase = 0;
        for (int n = 0; n < o.Length; n++)
        {
            float t = n / (float)Rate;
            float freq = 196 * (1 + 0.5f * Smooth(MathF.Min(1, t / 1.2f)));
            phase += MathF.Tau * freq / Rate;
            float env = t < 0.8f ? Smooth(t / 0.8f) : MathF.Exp(-(t - 0.8f) / 0.5f);
            float shimmer = 0.04f * MathF.Sin(4 * phase) * (0.5f + 0.5f * MathF.Sin(MathF.Tau * 7 * t));
            o[n] = (MathF.Sin(phase) + 0.3f * MathF.Sin(2 * phase) + shimmer) * env;
        }
        return Finish(o, 0.8f);
    }

    /// <summary>A reality has found its result: four quick, rising points of light (D5 E5 F#5 A5).</summary>
    public static float[] Gather()
    {
        var o = Buffer(1.1f);
        float[] notes = { 587.33f, 659.25f, 739.99f, 880f };
        for (int k = 0; k < notes.Length; k++) Bell(o, k * 0.11f, notes[k], 0.6f + 0.1f * k, 0.015f, (1, 1, 0.3f), (2, 0.1f, 0.1f));
        return Finish(o, 0.85f);
    }

    /// <summary>The result arrives at the Mind: a warm D major chord that rings out slowly.</summary>
    public static float[] Arrive()
    {
        var o = Buffer(3.2f);
        float[] notes = { 146.83f, 220f, 293.66f, 369.99f, 440f };
        for (int k = 0; k < notes.Length; k++)
        {
            Bell(o, k * 0.06f, notes[k], 1f / (1 + k * 0.25f), 0.12f, (1, 1, 1.6f), (2, 0.12f, 0.7f));
            Bell(o, k * 0.06f, notes[k] * 1.003f, 0.5f / (1 + k * 0.25f), 0.12f, (1, 1, 1.4f));
        }
        return Finish(o, 0.7f);
    }

    /// <summary>A reality freezes (blue screen): a soft tone that falters for a moment.</summary>
    public static float[] Glitch()
    {
        var o = Buffer(0.5f);
        for (int n = 0; n < o.Length; n++)
        {
            float t = n / (float)Rate;
            float gate = 0.55f + 0.45f * MathF.Cos(MathF.Tau * 14 * t);
            o[n] = (MathF.Sin(MathF.Tau * 220 * t) + 0.3f * MathF.Sin(MathF.Tau * 233 * t)) * gate * Envelope(t, 0.03f, 0.15f);
        }
        return Finish(o, 0.6f);
    }

    /// <summary>The frozen reality goes out like an old tube screen: a tone that drops away.</summary>
    public static float[] PowerOff()
    {
        var o = Buffer(0.6f);
        float phase = 0;
        for (int n = 0; n < o.Length; n++)
        {
            float t = n / (float)Rate;
            float freq = 70 + 520 * MathF.Exp(-t / 0.15f);
            phase += MathF.Tau * freq / Rate;
            o[n] = MathF.Sin(phase) * Envelope(t, 0.02f, 0.2f);
        }
        return Finish(o, 0.65f);
    }

    /// <summary>Two soft notes: falling asleep goes down (A4 to E4), waking up goes up.</summary>
    public static float[] TwoNotes(bool down)
    {
        var o = Buffer(1.4f);
        float a = down ? 440 : 329.63f, b = down ? 329.63f : 440;
        Bell(o, 0, a, 1, 0.12f, (1, 1, 0.5f), (3, 0.05f, 0.2f));
        Bell(o, 0.4f, b, 0.9f, 0.12f, (1, 1, 0.55f), (3, 0.05f, 0.2f));
        return Finish(o, 0.75f);
    }

    /// <summary>Feedback before sleep: a light sprinkle of five high points.</summary>
    public static float[] Sparkle()
    {
        var o = Buffer(0.9f);
        float[] notes = { 739.99f, 880f, 659.25f, 987.77f, 1174.7f };
        for (int k = 0; k < notes.Length; k++) Bell(o, k * 0.07f, notes[k], 1 - k * 0.12f, 0.01f, (1, 1, 0.15f));
        return Finish(o, 0.85f);
    }

    /// <summary>A quantum echo: a wavering tone (D5) that comes back twice, more faintly each time.</summary>
    public static float[] Echo()
    {
        var o = Buffer(2.4f);
        for (int copy = 0; copy < 3; copy++)
        {
            float start = copy * 0.28f, gain = copy == 0 ? 1 : copy == 1 ? 0.5f : 0.25f, phase = 0;
            int s0 = (int)(start * Rate);
            for (int n = s0; n < o.Length; n++)
            {
                float t = (n - s0) / (float)Rate;
                float vibrato = 1 + 0.015f * MathF.Min(1, t / 0.8f) * MathF.Sin(MathF.Tau * 6 * t);
                phase += MathF.Tau * 587.33f * vibrato / Rate;
                float env = t < 0.4f ? Smooth(t / 0.4f) : MathF.Exp(-(t - 0.4f) / 0.35f);
                o[n] += MathF.Sin(phase) * env * gain;
            }
        }
        return Finish(o, 0.7f);
    }

    /// <summary>An interaction flies: a breath of wind that rises.</summary>
    public static float[] Whoosh()
    {
        var o = Buffer(1.1f);
        var noise = new Noise(11); var filter = new Filter();
        for (int n = 0; n < o.Length; n++)
        {
            float t = n / (float)Rate, u = t / 1.1f;
            filter.Run(noise.Next(), 300 + 1100 * u * u, 0.5f);
            float env = MathF.Sin(MathF.PI * u);
            o[n] = filter.Band * env * env;
        }
        return Finish(o, 0.6f);
    }

    /// <summary>An interaction hits: a soft glass touch (D5).</summary>
    public static float[] Touch()
    {
        var o = Buffer(1.3f);
        Bell(o, 0, 587.33f, 1, 0.02f, (1, 1, 0.45f), (2, 0.12f, 0.2f));
        return Finish(o, 0.75f);
    }

    /// <summary>A button: a very short, soft drop of sound.</summary>
    public static float[] Click()
    {
        var o = Buffer(0.12f);
        for (int n = 0; n < o.Length; n++)
        {
            float t = n / (float)Rate;
            o[n] = MathF.Sin(MathF.Tau * 587.33f * t) * Envelope(t, 0.006f, 0.03f);
        }
        return Finish(o, 0.3f);
    }

    /// <summary>A new phase of life begins: a soft, low, rounded tone (D3 with a faint D4), like a felt mallet far away.</summary>
    public static float[] Pluck()
    {
        var o = Buffer(1.6f);
        for (int n = 0; n < o.Length; n++)
        {
            float t = n / (float)Rate;
            o[n] = (MathF.Sin(MathF.Tau * 146.83f * t) + 0.3f * MathF.Sin(MathF.Tau * 293.66f * t)) * Envelope(t, 0.06f, 0.6f);
        }
        return Finish(o, 0.7f);
    }

    /// <summary>Night mode: the light goes down, a tone sinks (A3 to D3).</summary>
    public static float[] Dim()
    {
        var o = Buffer(1f);
        float phase = 0;
        for (int n = 0; n < o.Length; n++)
        {
            float t = n / (float)Rate;
            float freq = 220 - 73 * Smooth(MathF.Min(1, t / 0.6f));
            phase += MathF.Tau * freq / Rate;
            o[n] = (MathF.Sin(phase) + 0.2f * MathF.Sin(2 * phase)) * Envelope(t, 0.08f, 0.35f);
        }
        return Finish(o, 0.65f);
    }

    /// <summary>Before the supernova: a trembling, high glimmer that grows for almost two seconds.</summary>
    public static float[] Glimmer()
    {
        var o = Buffer(2.0f);
        var noise = new Noise(13); var filter = new Filter();
        for (int n = 0; n < o.Length; n++)
        {
            float t = n / (float)Rate, u = MathF.Min(1, t / 1.8f);
            float tremble = 0.6f + 0.4f * MathF.Sin(MathF.Tau * (9 + 4 * u) * t);
            filter.Run(noise.Next(), 1500, 0.3f);
            float fade = t > 1.8f ? MathF.Max(0, 1 - (t - 1.8f) / 0.2f) : 1;
            o[n] = (0.5f * MathF.Sin(MathF.Tau * 1174.7f * t) + 0.4f * MathF.Sin(MathF.Tau * 1318.5f * t) + 0.3f * filter.Band) * tremble * u * u * fade;
        }
        return Finish(o, 0.6f);
    }

    /// <summary>The supernova: a deep, falling thunder with a rush of noise and a bright shimmer.</summary>
    public static float[] Boom()
    {
        var o = Buffer(4.0f);
        var noise = new Noise(17); var low = new Filter(); var high = new Filter();
        float phase = 0;
        for (int n = 0; n < o.Length; n++)
        {
            float t = n / (float)Rate;
            float freq = 32 + 23 * MathF.Exp(-t / 0.6f);
            phase += MathF.Tau * freq / Rate;
            float rumble = MathF.Sin(phase) * Envelope(t, 0.005f, 1.2f);
            float x = noise.Next();
            low.Run(x, 80 + 220 * MathF.Exp(-t / 0.8f), 0.6f);
            high.Run(x, 2000, 0.4f);
            o[n] = 0.9f * rumble + 0.45f * low.Low * Envelope(t, 0.03f, 1.8f) + 0.05f * high.Band * Envelope(t, 0.02f, 0.6f);
        }
        // Afterglow: a few faint points of light in the pentatonic scale, fewer and fewer.
        float[] notes = { 587.33f, 659.25f, 739.99f, 880f, 987.77f, 1174.7f };
        for (int k = 0; k < 14; k++)
        {
            float start = 0.3f + 3f * MathF.Pow(k / 14f, 1.4f);
            Bell(o, start, notes[(k * 5 + 2) % notes.Length], 0.08f * (1 - k / 16f), 0.01f, (1, 1, 0.3f));
        }
        return Finish(o, 0.55f);
    }

    /// <summary>The Mind is there: a broad, slowly swelling D major chord.</summary>
    public static float[] Awaken()
    {
        var o = Buffer(4.5f);
        float[] notes = { 146.83f, 220f, 293.66f, 369.99f, 440f, 659.25f };
        for (int k = 0; k < notes.Length; k++)
        {
            Bell(o, 0, notes[k], 1f / (1 + k * 0.3f), 0.25f, (1, 1, 2.5f), (2, 0.15f, 1.2f));
            Bell(o, 0, notes[k] * 0.997f, 0.5f / (1 + k * 0.3f), 0.25f, (1, 1, 2.3f));
        }
        return Finish(o, 0.6f);
    }

    // ---------------------------------------------------------------- the quiet background

    /// <summary>The notes of the drone: D1, A1, D2, each played twice, slightly detuned, so that they beat slowly.</summary>
    public static readonly float[] DroneNotes = { 36.71f, 55f, 73.42f };
    public static readonly float[] DroneGains = { 0.016f, 0.012f, 0.008f };
    /// <summary>The third above the drone: major (F#3) when the realities feel good, minor (F3) when they don't.</summary>
    public const float MajorThird = 92.5f, MinorThird = 87.31f;
    /// <summary>Every reality sings a very quiet note of its own, chosen by its color, from two octaves of D major pentatonic.</summary>
    public static readonly float[] VoiceNotes = { 146.83f, 164.81f, 185f, 220f, 246.94f, 293.66f, 329.63f, 369.99f, 440f };
    public static float VoiceNote(float hue) => VoiceNotes[(int)(hue / 360f * VoiceNotes.Length) % VoiceNotes.Length];
}
