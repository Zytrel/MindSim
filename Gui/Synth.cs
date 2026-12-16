// The sounds of MindSim are not recordings: every one is computed here from sine waves and filtered noise,
// so the program needs no sound files. Every sound is put into a wide stereo room and made dull, as if heard
// from far away under water. The web version computes exactly the same sounds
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
        float low, band, lastCutoff = -1, f;
        public float Low, Band, High;
        public void Run(float input, float cutoff, float damping)
        {
            if (cutoff != lastCutoff) { f = 2 * MathF.Sin(MathF.PI * MathF.Min(cutoff, Rate / 6f) / Rate); lastCutoff = cutoff; }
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
            foreach (var p in partials)
            {
                // Every partial sounds twice, the second a hair higher: a slow shimmer, as with a real bell.
                float w = MathF.Tau * freq * p.Ratio * t;
                v += p.Amp * (MathF.Sin(w) + 0.35f * MathF.Sin(w * 1.0013f + 1)) / 1.35f * Envelope(t, attack, p.Decay);
            }
            o[n] += v * gain;
        }
    }

    /// <summary>
    /// A room far away, in stereo (in the style of Freeverb): a short pause before the first echo, eight damped echo
    /// loops per side and four diffusers. The right side uses slightly longer loops, which makes the room wide.
    /// The effects run through it once when they are computed; the background runs through it all the time.
    /// </summary>
    public sealed class Room
    {
        static readonly int[] CombLengths = { 1116, 1188, 1277, 1356, 1422, 1491, 1557, 1617 };
        static readonly int[] AllLengths = { 556, 441, 341, 225 };
        const int Spread = 23, PreDelay = 1100;   // 25 ms until the first echo
        readonly float[][] combs = new float[16][], alls = new float[8][];
        readonly float[] store = new float[16], pre = new float[PreDelay];
        readonly int[] combAt = new int[16], allAt = new int[8];
        int preAt;
        const float Feedback = 0.84f, Damp = 0.45f;   // a long tail; the walls swallow the highs
        public float L, R;

        public Room()
        {
            for (int c = 0; c < 16; c++) combs[c] = new float[CombLengths[c % 8] + (c < 8 ? 0 : Spread)];
            for (int a = 0; a < 8; a++) alls[a] = new float[AllLengths[a % 4] + (a < 4 ? 0 : Spread)];
        }

        public void Run(float input)
        {
            float x = pre[preAt] * 0.015f;
            pre[preAt] = input; preAt = (preAt + 1) % PreDelay;
            float l = 0, r = 0;
            for (int c = 0; c < 16; c++)
            {
                var buf = combs[c];
                int i = combAt[c];
                float output = buf[i];
                store[c] = output * (1 - Damp) + store[c] * Damp;
                buf[i] = x + store[c] * Feedback;
                combAt[c] = (i + 1) % buf.Length;
                if (c < 8) l += output; else r += output;
            }
            for (int a = 0; a < 4; a++) { l = AllPass(a, l); r = AllPass(a + 4, r); }
            L = l * 3; R = r * 3;
        }

        float AllPass(int a, float input)
        {
            var buf = alls[a];
            int i = allAt[a];
            float back = buf[i];
            buf[i] = input + back * 0.5f;
            allAt[a] = (i + 1) % buf.Length;
            return back - input;
        }
    }

    /// <summary>
    /// Puts a sound into the room, so that it seems to float far away. wet: how much of the room is heard.
    /// The result is stereo: left and right samples take turns (L R L R ...).
    /// </summary>
    static float[] Space(float[] dry, float wet, float tail = 2.6f)
    {
        int length = dry.Length + (int)(tail * Rate);
        var room = new Room();
        var rev = new float[2 * length];
        float dryPeak = 0, revPeak = 0;
        for (int n = 0; n < length; n++)
        {
            float input = n < dry.Length ? dry[n] : 0;
            dryPeak = MathF.Max(dryPeak, MathF.Abs(input));
            room.Run(input);
            rev[2 * n] = room.L; rev[2 * n + 1] = room.R;
            revPeak = MathF.Max(revPeak, MathF.Max(MathF.Abs(room.L), MathF.Abs(room.R)));
        }
        float k = revPeak > 0 ? dryPeak / revPeak : 0;
        var o = new float[2 * length];
        for (int n = 0; n < length; n++)
        {
            float d = (n < dry.Length ? dry[n] : 0) * (1 - 0.5f * wet);
            o[2 * n] = d + rev[2 * n] * k * wet;
            o[2 * n + 1] = d + rev[2 * n + 1] * k * wet;
        }
        return o;
    }

    /// <summary>
    /// Makes a stereo sound dull and distant, as if heard through water: two soft low-pass filters in a row, whose
    /// limit sways slowly up and down, a little differently on each side. A last, very low filter takes away any
    /// offset from zero, so that nothing clicks.
    /// </summary>
    static void Muffle(float[] o)
    {
        for (int c = 0; c < 2; c++)
        {
            var first = new Filter(); var second = new Filter();
            float lastIn = 0, lastOut = 0, cutoff = 0;
            for (int n = c; n < o.Length; n += 2)
            {
                // The limit is set anew every 32 samples: that is smooth enough for a slow sway.
                if (n / 2 % 32 == 0) cutoff = 650 + 200 * MathF.Sin(MathF.Tau * 0.6f * (n / 2) / Rate + c * 1.3f);
                first.Run(o[n], cutoff, 1.4f);
                second.Run(first.Low, cutoff, 1.4f);
                float x = second.Low;
                lastOut = x - lastIn + 0.9995f * lastOut;
                lastIn = x;
                o[n] = lastOut;
            }
        }
    }

    /// <summary>
    /// Finishes a sound: into the room (stereo), dull as under water, the loudest point at 0.9, and soft edges
    /// at the start (3 ms) and the end (80 ms), so that nothing clicks.
    /// </summary>
    static float[] Finish(float[] o, float space = 0)
    {
        float[] st;
        if (space > 0) st = Space(o, space);
        else { st = new float[2 * o.Length]; for (int n = 0; n < o.Length; n++) st[2 * n] = st[2 * n + 1] = o[n]; }
        Muffle(st);
        float peak = 0;
        foreach (var v in st) peak = MathF.Max(peak, MathF.Abs(v));
        float k = peak > 0 ? 0.9f / peak : 0;
        int frames = st.Length / 2, fadeIn = Math.Min(frames, (int)(0.003f * Rate)), fadeOut = Math.Min(frames, (int)(0.08f * Rate));
        for (int n = 0; n < frames; n++)
        {
            float edge = 1;
            if (n < fadeIn) edge *= 0.5f - 0.5f * MathF.Cos(MathF.PI * n / fadeIn);
            if (n >= frames - fadeOut) edge *= 0.5f - 0.5f * MathF.Cos(MathF.PI * (frames - n) / fadeOut);
            st[2 * n] *= k * edge;
            st[2 * n + 1] *= k * edge;
        }
        return st;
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

    /// <summary>
    /// The chords of the background: tonic (D), subdominant (G) and dominant (A), in a warm, middle register.
    /// Each has a root, a fifth, an octave, a major and a minor third, and a high fifth on top.
    /// </summary>
    public static readonly float[][] PadChords =
    {
        new[] { 73.42f, 110f, 146.83f, 185f, 174.61f, 220f },        // D2 A2 D3, F#3 / F3, A3
        new[] { 98f, 146.83f, 196f, 246.94f, 233.08f, 293.66f },     // G2 D3 G3, B3 / Bb3, D4
        new[] { 110f, 164.81f, 220f, 277.18f, 261.63f, 329.63f },    // A2 E3 A3, C#4 / C4, E4
    };
    /// <summary>The way through the chords: home, subdominant, home, dominant, and again from the start.</summary>
    public static readonly int[] Progression = { 0, 1, 0, 2 };
    /// <summary>Every chord is the one of its time for this long (seconds).</summary>
    public const float ChordLength = 26;

    /// <summary>Which chord belongs to time t.</summary>
    public static int ChordAt(float t) => Progression[(int)MathF.Floor(t / ChordLength) % Progression.Length];

    /// <summary>
    /// One breath of the background: a chord that swells up softly over four seconds, its notes entering one
    /// after another, and then fades away slowly into the room. No steady tone: between two breaths it is quiet.
    /// </summary>
    public static float[] Pad(int chord, bool minor)
    {
        var o = Buffer(12);
        var c = PadChords[chord];
        float[] notes = { c[0], c[1], c[2], minor ? c[4] : c[3], c[5] };
        float[] gains = { 1, 0.7f, 0.6f, 0.5f, 0.3f };
        for (int k = 0; k < notes.Length; k++)
        {
            int s0 = (int)(0.35f * k * Rate);
            for (int n = s0; n < o.Length; n++)
            {
                float t = (n - s0) / (float)Rate, w = MathF.Tau * notes[k] * t;
                float env = t < 4 ? Smooth(t / 4) : MathF.Exp(-(t - 4) / 2.4f);
                o[n] += gains[k] * (MathF.Sin(w) + 0.12f * MathF.Sin(2 * w)) * env;
            }
        }
        return Finish(o, 0.8f);
    }

    /// <summary>
    /// The sea far below: deep, slowly swelling noise, in stereo (L R L R ...), 16 seconds long and seamless
    /// when repeated (the end flows into the start).
    /// </summary>
    public static float[] Ocean()
    {
        const float seconds = 16, overlap = 3;
        int length = (int)(seconds * Rate), extra = (int)(overlap * Rate);
        var o = new float[2 * length];
        float peak = 0;
        for (int c = 0; c < 2; c++)
        {
            var noise = new Noise(21 + 8 * (uint)c); var first = new Filter(); var second = new Filter();
            var raw = new float[length + extra];
            for (int n = 0; n < raw.Length; n++)
            {
                float t = n / (float)Rate;
                float cutoff = 170 + 70 * MathF.Sin(MathF.Tau * t / 8 + c);
                first.Run(noise.Next(), cutoff, 1.2f);
                second.Run(first.Low, cutoff, 1.2f);
                float swell = 0.55f + 0.3f * MathF.Sin(MathF.Tau * t / 8 + 2 * c) + 0.15f * MathF.Sin(MathF.Tau * t * 3 / 16 + 1);
                raw[n] = second.Low * swell;
            }
            for (int n = 0; n < length; n++)
            {
                float v = raw[n];
                if (n < extra)
                {
                    float u = n / (float)extra;
                    v = raw[n] * MathF.Sin(MathF.PI / 2 * u) + raw[n + length] * MathF.Cos(MathF.PI / 2 * u);
                }
                o[2 * n + c] = v;
                peak = MathF.Max(peak, MathF.Abs(v));
            }
        }
        for (int n = 0; n < o.Length; n++) o[n] *= 0.9f / peak;
        return o;
    }

    /// <summary>Every reality sings a very quiet note of its own, chosen by its color, from two octaves of D major pentatonic.</summary>
    public static readonly float[] VoiceNotes = { 146.83f, 164.81f, 185f, 220f, 246.94f, 293.66f, 329.63f, 369.99f, 440f };
    public static float VoiceNote(float hue) => VoiceNotes[(int)(hue / 360f * VoiceNotes.Length) % VoiceNotes.Length];
}
