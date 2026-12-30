// Part of "--music-test": is listening along (LiveMusic.cs) as good as reading the whole song beforehand?
using System.Globalization;

namespace MindSim;

static class LiveMusicTest
{
    /// <summary>What the live ear made of a sound, looked at sixty times a second.</summary>
    sealed record Run(double FirstBeat, double Off, double Tempo, float Dance, float Loud, float SureShare, double Sounds, double Silent, int Jumps);

    static Run Listen(float[] stereo, int rate, float[]? beats)
    {
        var live = new LiveMusic(rate);
        double first = -1, sounds = -1, silent = -1, off = 0, dance = 0, loud = 0, tempo = 0;
        int seen = 0, sure = 0, compared = 0, jumps = 0, before = 0;
        int block = rate / 100;
        for (int at = 0; at + block <= stereo.Length / 2; at += block)
        {
            double clock = (at + block) / (double)rate;
            live.Hear(stereo.AsSpan(2 * at, 2 * block), 2, rate, clock);
            if (clock < seen / 60.0) continue;
            seen++;
            var s = live.Now;
            if (s.Sounding && sounds < 0) sounds = clock;
            if (!s.Sounding && sounds >= 0 && silent < 0) silent = clock;
            dance += s.Dance; loud += s.Loud;
            if (s.Period <= 0) continue;
            sure++; tempo = s.Tempo;
            if (first < 0) first = clock;
            double t = live.Time(clock), place = (t - s.BeatAt) / s.Period;
            int beat = s.Beat + (int)Math.Floor(place);
            if (beat > before + 1 || beat < before) jumps += before == 0 ? 0 : 1;
            before = beat;
            if (beats is not { Length: > 1 } || clock < first + 2) continue;
            // The nearest beat of the whole song, seen from the beat that is told just now.
            double told = s.BeatAt + Math.Floor(place) * s.Period;
            int near = Array.BinarySearch(beats, (float)told);
            if (near < 0) near = ~near;
            double miss = Math.Min(near < beats.Length ? Math.Abs(beats[near] - told) : 9, near > 0 ? Math.Abs(told - beats[near - 1]) : 9);
            if (told < beats[^1]) { off += miss; compared++; }
        }
        seen = Math.Max(1, seen);
        return new(first, compared > 0 ? off / compared : 0, tempo, (float)(dance / seen), (float)(loud / seen), sure / (float)seen, sounds, silent, jumps);
    }

    static string Tell(string name, Run r) => string.Create(CultureInfo.InvariantCulture,
        $"live {name}: sounds from {r.Sounds:0.0} s, beat from {r.FirstBeat:0.0} s, sure {r.SureShare:P0}, tempo {r.Tempo:0.0}, off by {r.Off * 1000:0} ms, dance {r.Dance:0.00}, loud {r.Loud:0.00}, jumps {r.Jumps}, silent from {r.Silent:0.0} s");

    /// <summary>A song beside what was found when it was read as a whole.</summary>
    public static void Compare(string name, MusicTrack t)
    {
        var a = t.Analysis;
        Console.WriteLine(Tell(name, Listen(t.Data.Select(s => s / 32768f).ToArray(), t.Rate, a.Beats))
            + string.Create(CultureInfo.InvariantCulture, $"   (whole: tempo {a.Tempo:0.0}, dance {(a.Dance.Length > 0 ? a.Dance.Average() : 0):0.00})"));
    }

    public static bool Test()
    {
        bool fine = true;
        void Check(string what, bool good, Run r) { fine &= good; Console.WriteLine($"{Tell(what, r)} {(good ? "ok" : "WRONG")}"); }
        foreach (int rate in new[] { 44100, 48000, 96000 })
            foreach (float volume in new[] { .8f, .02f })
            {
                // Four seconds of nothing, 20 of drums, 6 of nothing.
                var beats = Enumerable.Range(0, 40).Select(k => 4 + k * .5f).ToArray();
                var r = Listen(Drums(rate, 30, beats, volume), rate, beats);
                Check($"drums at {rate} Hz, volume {volume}", r.Sounds is > 6.5 and < 8 && r.FirstBeat is > 6 and < 10.5 && Math.Abs(r.Tempo - 120) < 1.5
                    && r.Off < .03 && r.Dance > .07f && r.Jumps == 0 && r.Silent is > 26 and < 27.5, r);
            }
        {
            // One short tone every six seconds, as from a chat: no music.
            const int rate = 48000;
            var x = new float[rate * 30 * 2];
            for (int k = 0; k < 5; k++)
                for (int i = 0; i < rate; i++) x[2 * (k * 6 * rate + i)] = x[2 * (k * 6 * rate + i) + 1] = .4f * MathF.Sin(i * MathF.Tau * 880 / rate) * MathF.Exp(-i / (.2f * rate));
            var r = Listen(x, rate, null);
            Check("single tones", r.Sounds < 0 && r.FirstBeat < 0 && r.Loud < .02f, r);
            // Hiss: something is playing, but nobody dances to it.
            var dice = new Random(3);
            for (int i = 0; i < x.Length; i++) x[i] = .1f * ((float)dice.NextDouble() - .5f);
            r = Listen(x, rate, null);
            Check("hiss", r.Sounds > 0 && r.Dance < .02f, r);
        }
        // The app's own sounds: gone gently within a few seconds, back slowly, and a click is always heard.
        var mixer = new StereoMixer { Ocean = new float[Synth.Rate * 2], Level = 1 };
        mixer.SetBackground(0, new[] { ((object)"a", 200f, .2f, 0f) }, 0);
        var block = new float[Synth.Rate / 50 * 2];
        float Loud(double seconds)
        {
            float top = 0;
            for (int k = 0; k < seconds * 50; k++) { mixer.Render(block); if (k >= seconds * 50 - 5) top = MathF.Max(top, block.Max(MathF.Abs)); }
            return top;
        }
        float whole = Loud(6);
        mixer.Outside = true;
        float soon = Loud(.5) / whole, gone = Loud(5.5) / whole;
        var tick = Enumerable.Repeat(.5f, Synth.Rate).ToArray();
        mixer.Start(Sfx.Click, tick, 1, 0, 1);
        float click = Loud(.2);
        Loud(2);
        mixer.Outside = false;
        float first = Loud(1) / whole, back = Loud(12) / whole, own = mixer.Loudness;
        bool gentle = whole > .05f && soon is > .5f and < .98f && gone < .02f && click > .3f && first is > .1f and < .4f && back > .9f && own > .03f;
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"own sounds: after half a second {soon:P0}, after six {gone:P0}, a click {click:0.00}, one second into the pause {first:P0}, after thirteen {back:P0} {(gentle ? "ok" : "WRONG")}"));
        return fine && gentle;
    }

    static float[] Drums(int rate, int seconds, float[] beats, float volume)
    {
        var x = new float[rate * seconds * 2];
        foreach (var beat in beats)
            for (int i = 0, at = (int)(beat * rate); i < rate / 3 && at + i < rate * seconds; i++)
                x[2 * (at + i)] = x[2 * (at + i) + 1] = volume * MathF.Sin(i * MathF.Tau * 80 / rate) * MathF.Exp(-20f * i / rate);
        return x;
    }
}
