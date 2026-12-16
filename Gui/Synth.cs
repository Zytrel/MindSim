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

    /// <summary>Scales a sound so that its loudest point lies at 0.9, and fades out the last 30 ms without a click.</summary>
    static float[] Finish(float[] o)
    {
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

    /// <summary>Something good happens: a small glass bell (A5).</summary>
    public static float[] Chime()
    {
        var o = Buffer(1.6f);
        Bell(o, 0, 880, 1, 0.004f, (1, 1, 0.55f), (2.0f, 0.15f, 0.3f), (2.756f, 0.3f, 0.18f), (5.404f, 0.12f, 0.08f));
        return Finish(o);
    }

    /// <summary>Something bad happens: a muffled, low knock that sinks a little.</summary>
    public static float[] Knock()
    {
        var o = Buffer(0.8f);
        var noise = new Noise(7); var filter = new Filter();
        float phase = 0;
        for (int n = 0; n < o.Length; n++)
        {
            float t = n / (float)Rate;
            float freq = 98 - 12 * Smooth(MathF.Min(1, t / 0.5f));
            phase += MathF.Tau * freq / Rate;
            float tone = (MathF.Sin(phase) + 0.35f * MathF.Sin(2 * phase)) * Envelope(t, 0.008f, 0.22f);
            filter.Run(noise.Next(), 260, 0.7f);
            o[n] = tone + 0.6f * filter.Low * Envelope(t, 0.002f, 0.05f);
        }
        return Finish(o);
    }

    /// <summary>A new reality appears: a soft tone that swells and rises a fifth (G4 to D5).</summary>
    public static float[] Birth()
    {
        var o = Buffer(1.6f);
        float phase = 0;
        for (int n = 0; n < o.Length; n++)
        {
            float t = n / (float)Rate;
            float freq = 392 * (1 + 0.5f * Smooth(MathF.Min(1, t / 0.7f)));
            phase += MathF.Tau * freq / Rate;
            float env = t < 0.35f ? Smooth(t / 0.35f) : MathF.Exp(-(t - 0.35f) / 0.4f);
            float shimmer = 0.18f * MathF.Sin(4 * phase) * (0.5f + 0.5f * MathF.Sin(MathF.Tau * 7 * t));
            o[n] = (MathF.Sin(phase) + 0.3f * MathF.Sin(2 * phase) + shimmer) * env;
        }
        return Finish(o);
    }

    /// <summary>A reality has found its result: four quick, rising points of light (D6 E6 F#6 A6).</summary>
    public static float[] Gather()
    {
        var o = Buffer(1.1f);
        float[] notes = { 1174.7f, 1318.5f, 1480f, 1760f };
        for (int k = 0; k < notes.Length; k++) Bell(o, k * 0.09f, notes[k], 0.6f + 0.1f * k, 0.003f, (1, 1, 0.25f), (2, 0.2f, 0.1f));
        return Finish(o);
    }

    /// <summary>The result arrives at the Mind: a warm D major chord that rings out slowly.</summary>
    public static float[] Arrive()
    {
        var o = Buffer(3.2f);
        float[] notes = { 146.83f, 220f, 293.66f, 369.99f, 440f };
        for (int k = 0; k < notes.Length; k++)
        {
            Bell(o, k * 0.03f, notes[k], 1f / (1 + k * 0.25f), 0.02f, (1, 1, 1.6f), (2, 0.2f, 0.7f));
            Bell(o, k * 0.03f, notes[k] * 1.003f, 0.5f / (1 + k * 0.25f), 0.02f, (1, 1, 1.4f));
        }
        return Finish(o);
    }

    /// <summary>A reality freezes (blue screen): a short, stuttering buzz.</summary>
    public static float[] Glitch()
    {
        var o = Buffer(0.3f);
        var filter = new Filter();
        for (int n = 0; n < o.Length; n++)
        {
            float t = n / (float)Rate;
            float square = MathF.Sin(MathF.Tau * 180 * t) >= 0 ? 1 : -1;
            filter.Run(square, 900, 0.5f);
            float gate = ((int)(t / 0.03f)) % 3 == 1 ? 0.15f : 1;
            o[n] = filter.Low * gate * Envelope(t, 0.003f, 0.12f);
        }
        return Finish(o);
    }

    /// <summary>The frozen reality goes out like an old tube screen: a tone that drops away.</summary>
    public static float[] PowerOff()
    {
        var o = Buffer(0.6f);
        float phase = 0;
        for (int n = 0; n < o.Length; n++)
        {
            float t = n / (float)Rate;
            float freq = 60 + 840 * MathF.Exp(-t / 0.09f);
            phase += MathF.Tau * freq / Rate;
            float click = t < 0.0015f ? 1 - t / 0.0015f : 0;
            o[n] = MathF.Sin(phase) * Envelope(t, 0.002f, 0.16f) + 0.5f * click;
        }
        return Finish(o);
    }

    /// <summary>Two soft notes: falling asleep goes down (A4 to E4), waking up goes up.</summary>
    public static float[] TwoNotes(bool down)
    {
        var o = Buffer(1.4f);
        float a = down ? 440 : 329.63f, b = down ? 329.63f : 440;
        Bell(o, 0, a, 1, 0.06f, (1, 1, 0.5f), (3, 0.1f, 0.2f));
        Bell(o, 0.35f, b, 0.9f, 0.06f, (1, 1, 0.55f), (3, 0.1f, 0.2f));
        return Finish(o);
    }

    /// <summary>Feedback before sleep: a light sprinkle of five high points.</summary>
    public static float[] Sparkle()
    {
        var o = Buffer(0.9f);
        float[] notes = { 1480f, 1760f, 1318.5f, 1975.5f, 2349.3f };
        for (int k = 0; k < notes.Length; k++) Bell(o, k * 0.05f, notes[k], 1 - k * 0.12f, 0.002f, (1, 1, 0.12f));
        return Finish(o);
    }

    /// <summary>A quantum echo: a wavering tone (D6) that comes back twice, more faintly each time.</summary>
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
                phase += MathF.Tau * 1174.7f * vibrato / Rate;
                float env = t < 0.4f ? Smooth(t / 0.4f) : MathF.Exp(-(t - 0.4f) / 0.35f);
                o[n] += MathF.Sin(phase) * env * gain;
            }
        }
        return Finish(o);
    }

    /// <summary>An interaction flies: a breath of wind that rises.</summary>
    public static float[] Whoosh()
    {
        var o = Buffer(1.1f);
        var noise = new Noise(11); var filter = new Filter();
        for (int n = 0; n < o.Length; n++)
        {
            float t = n / (float)Rate, u = t / 1.1f;
            filter.Run(noise.Next(), 400 + 2000 * u * u, 0.35f);
            float env = MathF.Sin(MathF.PI * u);
            o[n] = filter.Band * env * env;
        }
        return Finish(o);
    }

    /// <summary>An interaction hits: a clear glass touch (D6).</summary>
    public static float[] Touch()
    {
        var o = Buffer(1.3f);
        Bell(o, 0, 1174.7f, 1, 0.003f, (1, 1, 0.4f), (2, 0.25f, 0.2f), (3.01f, 0.1f, 0.1f));
        return Finish(o);
    }

    /// <summary>A button: a very short, soft tick.</summary>
    public static float[] Click()
    {
        var o = Buffer(0.07f);
        var noise = new Noise(3);
        for (int n = 0; n < o.Length; n++)
        {
            float t = n / (float)Rate;
            o[n] = (MathF.Sin(MathF.Tau * 1800 * t) + 0.15f * noise.Next()) * MathF.Exp(-t / 0.012f);
        }
        return Finish(o);
    }

    /// <summary>A new phase of life begins: a plucked string (D4), computed like a real string (Karplus-Strong).</summary>
    public static float[] Pluck()
    {
        var o = Buffer(1.6f);
        var noise = new Noise(5);
        int period = (int)(Rate / 293.66f);
        var line = new float[period];
        float last = 0;
        for (int k = 0; k < period; k++) { last = 0.5f * last + 0.5f * noise.Next(); line[k] = last; }
        for (int n = 0; n < o.Length; n++)
        {
            int k = n % period, next = (k + 1) % period;
            float v = line[k];
            line[k] = 0.996f * 0.5f * (line[k] + line[next]);
            o[n] = v;
        }
        return Finish(o);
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
            o[n] = (MathF.Sin(phase) + 0.2f * MathF.Sin(2 * phase)) * Envelope(t, 0.05f, 0.35f);
        }
        return Finish(o);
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
            filter.Run(noise.Next(), 3000, 0.3f);
            float fade = t > 1.8f ? MathF.Max(0, 1 - (t - 1.8f) / 0.2f) : 1;
            o[n] = (0.5f * MathF.Sin(MathF.Tau * 2349.3f * t) + 0.4f * MathF.Sin(MathF.Tau * 2637f * t) + 0.5f * filter.Band) * tremble * u * u * fade;
        }
        return Finish(o);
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
            o[n] = 0.9f * rumble + 0.6f * low.Low * Envelope(t, 0.004f, 1.8f) + 0.15f * high.Band * Envelope(t, 0.003f, 0.6f);
        }
        // Afterglow: a few faint points of light in the pentatonic scale, fewer and fewer.
        float[] notes = { 1174.7f, 1318.5f, 1480f, 1760f, 1975.5f, 2349.3f };
        for (int k = 0; k < 14; k++)
        {
            float start = 0.3f + 3f * MathF.Pow(k / 14f, 1.4f);
            Bell(o, start, notes[(k * 5 + 2) % notes.Length], 0.08f * (1 - k / 16f), 0.003f, (1, 1, 0.3f));
        }
        return Finish(o);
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
        return Finish(o);
    }

    // ---------------------------------------------------------------- the quiet background

    /// <summary>The notes of the drone: D2, A2, D3, each played twice, slightly detuned, so that they beat slowly.</summary>
    public static readonly float[] DroneNotes = { 73.42f, 110f, 146.83f };
    public static readonly float[] DroneGains = { 0.025f, 0.018f, 0.012f };
    /// <summary>The third above the drone: major (F#3) when the realities feel good, minor (F3) when they don't.</summary>
    public const float MajorThird = 185f, MinorThird = 174.61f;
    /// <summary>Every reality sings a very quiet note of its own, chosen by its color, from two octaves of D major pentatonic.</summary>
    public static readonly float[] VoiceNotes = { 293.66f, 329.63f, 369.99f, 440f, 493.88f, 587.33f, 659.25f, 739.99f, 880f };
    public static float VoiceNote(float hue) => VoiceNotes[(int)(hue / 360f * VoiceNotes.Length) % VoiceNotes.Length];
}
