using System.Text.Json;

namespace MindSim;

static class Synth
{
    public const int Rate = 44100;
    // The score is shared with the web renderer. All pitches are semitones from D3.
    readonly record struct Note(string Type, double Pitch, double Start, double Velocity, double Pan);
    sealed record Patch(double Duration, double Wet, float Gain, double Gap, Note[] Notes);
    static readonly Dictionary<string, Patch> Bank = ReadBank();

    static Dictionary<string, Patch> ReadBank()
    {
        using var stream = typeof(Synth).Assembly.GetManifestResourceStream("soundbank.json")!;
        using var data = JsonDocument.Parse(stream);
        return data.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => new Patch(
            p.Value.GetProperty("duration").GetDouble(), p.Value.GetProperty("wet").GetDouble(),
            p.Value.GetProperty("gain").GetSingle(), p.Value.GetProperty("gap").GetDouble(),
            p.Value.GetProperty("notes").EnumerateArray().Select(n =>
                new Note(n[0].GetString()!, n[1].GetDouble(), n[2].GetDouble(), n[3].GetDouble(), n[4].GetDouble())).ToArray()));
    }

    public static float Gain(string name) => Bank[name].Gain;
    public static double Gap(string name) => Bank[name].Gap;

    static readonly float[] Table = Enumerable.Range(0, 16384).Select(i => (float)Math.Sin(Math.Tau * i / 16384)).ToArray();
    static float Sin(double phase) => Table[(int)Math.Floor(phase * 16384) & 16383]; // phase in turns
    static double Smooth(double x) => x <= 0 ? 0 : x >= 1 ? 1 : x * x * (3 - 2 * x);

    static void Voice(float[] dry, float[] side, Note note, int seed)
    {
        var (type, pitch, start, velocity, pan) = note;
        var (attack, decay, spread, h2, h3, air) = type switch
        {
            "wood" => (.034, .13, .0007, .196, .05, .028),
            "felt" => (.115, 1.62, .0011, .218, .057, .02),
            "halo" => (.42, 2.02, .002, .124, .071, .018),
            "bow"  => (.88, 2.42, .0021, .182, .061, .031),
            "silk" => (3.85, 5.85, .0023, .16, .046, .026),
            "hush" => (.48, 1.06, .0012, 0d, 0d, 1d),
            _ => throw new InvalidDataException(type)
        };
        var noise = new Noise((uint)(7919 * seed));
        var breath = new Filter();
        double hz = 146.832384 * Math.Pow(2, pitch / 12), step = hz / Rate;
        bool sustained = type is "silk" or "bow";
        double drift = .078 + .014 * (seed % 7), phase = seed * .381966;
        int begin = (int)(start * Rate);
        double tail = Math.Min(1.7, decay * .74);
        double fall = Math.Exp(-1 / (Rate * decay)), mellow = Math.Exp(-1 / (Rate * decay * .54));
        float breathHz = (float)Math.Min(1550, hz * (type == "hush" ? 1.4 : 3.65));
        double release = 1, brightness = 1;
        for (int n = begin; n < dry.Length; n++)
        {
            double t = (double)(n - begin) / Rate;
            if (t > attack) release *= fall;
            double env = Smooth(t / attack) * release * velocity * Smooth((dry.Length - n) / (Rate * tail));
            double wave = Sin(phase + t * drift);
            double p = (n - begin) * step + (sustained ? .056 : .009) * wave;
            // Keep the fundamental centred. Two quieter, detuned strings supply stereo motion.
            double delta = t * hz * spread + .05 * Sin(.143 * t + phase);
            double left = Sin(p - delta), right = Sin(p + delta + .08);
            double colour = sustained ? .78 + .22 * Sin(phase + t * .19) : brightness;
            double core = .68 * Sin(p) + .16 * (left + right);
            double partials = h2 * Sin(2 * p + .04 * wave) + h3 * Sin(3 * p + .07 + t * .18);
            breath.Run(noise.Next(), breathHz, .68f);
            double wind = breath.Band * air;
            double tone = type == "hush" ? wind : core + colour * (partials + wind);
            double width = type == "hush" ? 0 : .195 * (right - left);
            dry[n] += (float)(env * tone);
            side[n] += (float)(env * (pan * tone + width));
            brightness *= mellow;
        }
    }

    public static float[] Render(string name)
    {
        var patch = Bank[name];
        int frames = (int)Math.Round(patch.Duration * Rate);
        var dry = new float[frames];
        var side = new float[frames];
        for (int i = 0; i < patch.Notes.Length; i++) Voice(dry, side, patch.Notes[i], i + 1);
        // Feed two soft, differently timed reflections into the room only.
        // Leave the sustained chords and the UI click clear of the echo.
        bool reflect = name != "Click" && name != "Strings" && !name.StartsWith("Pad", StringComparison.Ordinal);
        const int early = (int)(.39 * Rate), late = (int)(.81 * Rate);
        var room = new Room();
        // Soften the direct tone and its reflections before measuring the final level.
        var left = new Filter();
        var right = new Filter();
        float cutoff = name == "Feedback" ? 2100 : reflect ? 1050 : 680;   // the feedback piano notes are a little brighter
        int count = frames + (int)Math.Round((name == "Click" ? .26 : 3.8) * Rate);
        var output = new float[2 * count];
        // Match the loudest 250 ms of each gesture while retaining headroom for transients.
        double peak = 0, energy = 0, loudest = 0;
        const int block = Rate / 4;
        for (int n = 0; n < count; n++)
        {
            float mid = n < frames ? dry[n] : 0, diff = n < frames ? side[n] : 0;
            float send = mid;
            if (reflect && n >= early && n - early < frames) send += .39f * dry[n - early];
            if (reflect && n >= late && n - late < frames) send += .24f * dry[n - late];
            room.Run(send);
            double fade = Smooth((count - n - 1) / (Rate * .24));
            left.Run((float)(mid - diff + room.L * patch.Wet), cutoff, 1.52f);
            right.Run((float)(mid + diff + room.R * patch.Wet), cutoff, 1.52f);
            double l = left.Low * fade, r = right.Low * fade;
            output[2*n] = (float)l; output[2*n+1] = (float)r;
            peak = Math.Max(peak, Math.Max(Math.Abs(l), Math.Abs(r)));
            energy += .5 * (l*l + r*r);
            if ((n+1) % block == 0) { loudest = Math.Max(loudest, energy); energy = 0; }
        }
        float gain = (float)Math.Min(.86 / peak, .265 / Math.Sqrt(loudest / block));
        for (int i = 0; i < output.Length; i++) output[i] *= gain;
        return output;
    }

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
        const float Feedback = 0.921f, Damp = 0.72f;   // a long tail; the walls swallow the highs
        public float L, R;

        public Room()
        {
            for (int c = 0; c < 16; c++) combs[c] = new float[CombLengths[c % 8] + (c < 8 ? 0 : Spread)];
            for (int a = 0; a < 8; a++) alls[a] = new float[AllLengths[a % 4] + (a < 4 ? 0 : Spread)];
        }

        public void Run(float input)
        {
            float x = pre[preAt] * 0.085f;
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
            L = l * 1.6f; R = r * 1.6f;
        }

        float AllPass(int a, float input)
        {
            var buf = alls[a];
            int i = allAt[a];
            float back = buf[i];
            buf[i] = input + back * 0.5f;
            allAt[a] = (i + 1) % buf.Length;
            return back - .5f * buf[i];
        }
    }

    // Offset the 12 s and 8 s swells between channels for a slow stereo drift.
    public static float[] Ocean()
    {
        const int count = Rate * 24, overlap = Rate * 4;
        var result = new float[count * 2];
        float peak = 0;
        for (int channel = 0; channel < 2; channel++)
        {
            var noise = new Noise((uint)(83183 + channel * 771));
            var low = new Filter();
            var high = new Filter();
            var raw = new float[count + overlap];
            for (int n = 0; n < raw.Length; n++)
            {
                double t = (double)n / Rate;
                float a = Sin(t / 12 + .14 * channel), b = Sin(t / 8 + .6 * channel);
                float x = noise.Next();
                low.Run(x, 245 + 52 * b, 1.18f);
                high.Run(x, 1040 + 225 * a, .99f);
                raw[n] = low.Band * (.69f + .23f * a) + high.Band * (.082f + .046f * b);
            }
            for (int n = 0; n < count; n++)
            {
                float x = n < overlap ? raw[n] * Sin(.25 * n / overlap) + raw[n + count] * Sin(.25 + .25 * n / overlap) : raw[n];
                result[2*n + channel] = x;
                peak = Math.Max(peak, Math.Abs(x));
            }
        }
        for (int n = 0; n < result.Length; n++) result[n] *= .86f / peak;
        return result;
    }

    static readonly int[] progression = { 0, 1, 0, 2, 1, 0, 1, 2 };
    public static int ChordAt(int phrase) => progression[phrase % progression.Length];
    static readonly float[] frequencies = { 110, 123.4708f, 146.8324f, 164.8138f, 220, 246.9417f };
    public static float VoiceNote(float hue) => frequencies[(int)(hue / 360 * frequencies.Length) % frequencies.Length];
}
