// The continuous voices stream in real time. The stereo instruments are rendered
// once off the UI thread and shared by each sound's polyphonic voices.
using Raylib_cs;

namespace MindSim;

enum Sfx { Chime, Knock, Birth, Gather, Arrive, Glitch, PowerOff, Sleep, Wake, Sparkle, Echo, Whoosh, Touch, Click, Pluck, Dim, Glimmer, Boom, Awaken, PadI, PadIMinor, PadIV, PadIVMinor, PadV, PadVMinor, Signature, Glass, Strings, Feedback, Light }

sealed unsafe class Audio
{
    static readonly string[] Names = Enum.GetNames<Sfx>();
    static readonly float[] Volume = Names.Select(Synth.Gain).ToArray();
    static readonly double[] MinGap = Names.Select(Synth.Gap).ToArray();
    static readonly int[] Order = { 16, 17, 18, 13, (int)Sfx.Glass, (int)Sfx.Strings, 10, (int)Sfx.Signature, 19, 2, 0, 1, 14, 12, 11, 3, 4, 9, 15, 7, 8, 5, 6, 21, 23, 20, 22, 24, (int)Sfx.Feedback, (int)Sfx.Light };
    readonly double[] lastPlayed = new double[Names.Length];
    readonly float[]?[] sounds = new float[Names.Length][];
    double nextAccent;
    bool pendingAwaken;
    float pendingStrings;
    AudioStream stream;
    static volatile StereoMixer? active;
    readonly StereoMixer mixer = new();

    public bool Ready { get; private set; }
    public bool Muted { get; set; }
    public float Level { get; set; } = .5f;
    /// <summary>The person's own music (see Music.cs). While it plays, the app's own sounds step back.</summary>
    public MusicTrack? Track { set => mixer.Track = value; }
    public Equalizer Tone => mixer.Tone;
    /// <summary>Music from elsewhere is playing (see SystemSound.cs): the app's own sounds withdraw gently and come back slowly.</summary>
    public bool Outside { set => mixer.Outside = value; }
    /// <summary>How loud the app itself was in the last moments (0 to 1).</summary>
    public float OwnLoudness => Ready ? mixer.Loudness : 0;
    public bool Reading { get => mixer.Reading; set => mixer.Reading = value; }
    public bool Loaded(Sfx s) => Volatile.Read(ref sounds[(int)s]) != null;
    public bool PreparingScore => Ready && !Loaded(Sfx.Glass);

    public void BeginChapter()
    {
        mixer.Chapter++;
        pendingStrings = 0;
        lastPlayed[(int)Sfx.Strings] = lastPlayed[(int)Sfx.Glass] = double.NegativeInfinity;
    }

    public void Init()
    {
        try
        {
            Raylib.SetTraceLogLevel(TraceLogLevel.Warning);
            Raylib.InitAudioDevice();
            if (!Raylib.IsAudioDeviceReady()) return;
        }
        catch { return; }
        Array.Fill(lastPlayed, double.NegativeInfinity);
        // Keep the original floats. No WAV conversion, resampling or uploads on the drawing thread.
        Task.Run(() =>
        {
            foreach (int k in Order) Volatile.Write(ref sounds[k], Synth.Render(Names[k]));
        });
        mixer.Ocean = Synth.Ocean();
        stream = Raylib.LoadAudioStream(Synth.Rate, 32, 2);
        if (!Raylib.IsAudioStreamValid(stream)) { Raylib.CloseAudioDevice(); return; }
        active = mixer;
        Raylib.SetAudioStreamCallback(stream, &Fill);
        Raylib.PlayAudioStream(stream);
        Ready = true;
    }

    // Raylib supplies one stereo output buffer at a time, independently of the display frame rate.
    [System.Runtime.InteropServices.UnmanagedCallersOnly(CallConvs = new[] { typeof(System.Runtime.CompilerServices.CallConvCdecl) })]
    static void Fill(void* buffer, uint frames)
    {
        var output = new Span<float>(buffer, (int)frames * 2);
        var current = active;
        if (current != null) current.Render(output);
        else output.Clear();
    }

    public void Play(Sfx s, float volume = 1, float pan = 0, float pitch = 1)
    {
        if (!Ready || Muted || volume <= .01f) return;
        int k = (int)s;
        var data = Volatile.Read(ref sounds[k]);
        if (data == null)
        {
            if (s == Sfx.Awaken) pendingAwaken = true;
            if (s == Sfx.Strings) pendingStrings = pitch;
            return;
        }
        double now = Raylib.GetTime();
        if (now - lastPlayed[k] < MinGap[k]) return;
        if (s < Sfx.Glimmer && s != Sfx.Click && s != Sfx.Echo)
        {
            if (Reading || now < nextAccent) return;
            nextAccent = now + 1.05;
        }
        lastPlayed[k] = now;
        mixer.Start(s, data, Math.Clamp(Volume[k] * volume, 0, 1), Math.Clamp(pan, -.55f, .55f), pitch);
    }

    // Five pentatonic notes with four possible moves per step. Only one
    // phrase can be pending, even when several lives finish together.
    static readonly int[] Scale = { -5, -3, -1, 2, 4 };
    int voice, note = 3;
    float delay, quiet, balance;
    int answer = -1;
    float answerPan;

    // Two three-note signatures answer each other during the shared breath.
    public void Duet(int a, float panA, int b, float panB)
    {
        if (!Ready || Muted || Reading || !Loaded(Sfx.Signature) || note < 3 || answer >= 0) return;
        voice=a; balance=panA; answer=b; answerPan=panB; second=-1;
        note=0; delay=.4f; quiet=4.8f;
    }

    /// <summary>
    /// Harmony, an ability of the Mind (see Abilities.cs): the tones of a life that comes home are joined, quietly, by
    /// those of the life that came home before it. -1: nobody joins.
    /// </summary>
    int second = -1, before = -1;

    public void Signature(int id, float pan, bool selected, bool harmony = false)
    {
        if (!Ready || Muted || Reading || !Loaded(Sfx.Signature) || (!selected && quiet > 0)) return;
        second=harmony && before>=0 && before!=id ? before : -1;
        if (!selected) before=id;
        answer=-1;
        voice=id;
        balance=pan;
        note=0;
        delay=selected ? .14f : .32f;
        quiet=3.2f;
    }

    public void StepSignature(float dt)
    {
        quiet-=dt;
        if (Muted || Reading) { note=3; answer=-1; }
        bool duet=answer>=0;
        if (note>=(duet ? 6 : 3) || (delay-=dt)>0) return;
        bool reply=duet && note%2==1;
        int id=reply ? answer : voice, step=duet ? note/2 : note;
        int key=id%5;
        if (step>0) key=(key+1+id/5%4)%5;
        if (step>1) key=(key+1+id/20)%5;
        float pan=reply ? answerPan : balance;
        Play(Sfx.Signature, duet ? .47f-.06f*step : 1-.16f*step,
             pan*(duet ? .75f : 1-.35f*step), MathF.Pow(2,Scale[key]/12f));
        if (!duet && second>=0)
        {
            // The second voice: the same step of the other life's tones, an octave lower where both would sing the same.
            int other=second%5;
            if (step>0) other=(other+1+second/5%4)%5;
            if (step>1) other=(other+1+second/20)%5;
            Play(Sfx.Signature, .34f-.05f*step, -pan*.6f, MathF.Pow(2,(Scale[other]-(other==key ? 12 : 0))/12f));
        }
        delay=duet ? (reply ? .88f : .63f) : note==0 ? .49f : .67f;
        note++;
        if (note==6) answer=-1;
    }

    public void Stop(Sfx s) => mixer.Release(s);

    public void SetBackground(float sea, IEnumerable<(object Key, float Hue, float Level, float Pan)> realities, float space)
    {
        if (Ready) mixer.SetBackground(sea, realities, space);
    }

    public void Update()
    {
        if (!Ready) return;
        mixer.Level = Muted ? 0 : .8f * Level;
        mixer.MusicLevel = Muted ? 0 : Math.Min(1, 1.5f * Level);
        if (pendingStrings > 0 && Loaded(Sfx.Strings))
        {
            if (Reading) Play(Sfx.Strings, 1, 0, pendingStrings);
            pendingStrings = 0;
        }
        if (pendingAwaken && Loaded(Sfx.Awaken))
        {
            if (!Reading) Play(Sfx.Awaken);
            pendingAwaken = false;
        }
    }

    public void Close()
    {
        if (!Ready) return;
        Raylib.StopAudioStream(stream);
        Raylib.UnloadAudioStream(stream);
        active = null;
        Raylib.CloseAudioDevice();
        Ready = false;
    }
}

// One producer (the UI), one consumer (the audio callback). Only the callback
// advances phases, playheads and fades. No locks, allocations or device calls in Render.
sealed class StereoMixer
{
    public float[] Ocean = Array.Empty<float>();
    public volatile float Level = .4f;
    public volatile bool Reading;
    public volatile int Chapter;
    public volatile MusicTrack? Track;
    public volatile float MusicLevel;
    public readonly Equalizer Tone = new();
    public volatile bool Outside;
    public volatile float Loudness;
    float duck = 1, musicGain, headroom = 1;
    bool returning;
    volatile float oceanTarget, spaceTarget;
    float dreamSpace;
    int oceanAt;
    float master, oceanGain;
    readonly Synth.Room room = new();

    sealed class Voice
    {
        public required float[] Data;
        public Sfx Kind;
        public int Chapter;
        public double At;
        public float Rate, Gain, Pan, Cross, Envelope;
        public volatile bool Releasing;
    }

    // Reserve room for overlapping tails. Never restart an occupied voice.
    readonly Voice?[] voices = new Voice[48];
    public void Start(Sfx kind, float[] data, float gain, float pan, float pitch)
    {
        for (int i = 0; i < voices.Length; i++)
        {
            if (Volatile.Read(ref voices[i]) != null) continue;
            float angle = MathF.Abs(pan) * MathF.PI / 2;
            Volatile.Write(ref voices[i], new Voice {
                Kind = kind, Data = data, Rate = pitch, Gain = gain, Chapter = Chapter,
                Pan = MathF.Cos(angle), Cross = MathF.CopySign(MathF.Sin(angle), pan),
                Envelope = kind < Sfx.Glass && Reading && kind != Sfx.Click ? .07f : 1
            });
            return;
        }
    }

    public void Release(Sfx kind)
    {
        for (int i = 0; i < voices.Length; i++)
            if (Volatile.Read(ref voices[i]) is { } v && v.Kind == kind) v.Releasing = true;
    }

    sealed class Oscillator
    {
        public float Step, Drift, Phase, Lfo, Pan;
        public volatile float Gain, Target, TargetPan;
        public bool Seen;
    }
    readonly Dictionary<object, Oscillator> live = new();
    volatile Oscillator[] oscillators = Array.Empty<Oscillator>();

    public void SetBackground(float sea, IEnumerable<(object Key, float Hue, float Level, float Pan)> realities, float space)
    {
        oceanTarget = sea;
        spaceTarget = space;
        bool changed = false;
        foreach (var o in live.Values) o.Seen = false;
        foreach (var (key, hue, level, pan) in realities)
        {
            if (!live.TryGetValue(key, out var o))
            {
                const float unit = MathF.Tau / Synth.Rate;
                live[key] = o = new Oscillator { Step = Synth.VoiceNote(hue) * unit,
                    Drift = (.08f + hue * .00037f) * unit, Phase = hue * .01745f };
                changed = true;
            }
            o.Seen = true;
            o.Target = level;
            o.TargetPan = pan;
        }
        foreach (var (key, o) in live)
        {
            if (o.Seen) continue;
            o.Target = 0;
            if (o.Gain < 1e-6f) { live.Remove(key); changed = true; }
        }
        if (changed) oscillators = live.Values.ToArray();
    }

    static float Glide(float seconds) => (float)(1 - Math.Exp(-1.0 / (seconds * Synth.Rate)));
    static readonly float Move = Glide(.4f), Page = Glide(.43f), End = Glide(.25f), Volume = Glide(.03f);

    const float UnderMusic = .4f;              // how loud the sounds of events remain while music plays
    /// <summary>The breathing chords and what lies under a book belong to the background, like the sea and the held tones.</summary>
    static bool Background(Sfx kind) => kind is >= Sfx.PadI and <= Sfx.PadVMinor or Sfx.Glass or Sfx.Strings;

    public void Render(Span<float> output)
    {
        output.Clear();
        var track = Track;
        bool song = track != null && !track.Paused, outside = Outside;
        float own = song || outside ? 0 : 1;
        // The app's own background falls silent under the music; what happens in the world stays to be heard, softly
        // (Tobias's wish), and the clicks of the buttons as ever. Under music from elsewhere all of it withdraws gently,
        // and once that is silent it comes back over about ten seconds.
        if (outside) returning = true; else if (song || duck > .98f) returning = false;
        double seconds = song ? .35 : outside ? 1.2 : returning ? 4 : .35;
        duck += (own - duck) * (float)(1 - Math.Exp(-output.Length / 2 / (seconds * Synth.Rate)));
        float rest = duck, events = UnderMusic + (1 - UnderMusic) * duck;
        foreach (var o in oscillators)
        {
            float gain = o.Gain, target = o.Target, pan = o.TargetPan;
            for (int n = 0; n < output.Length; n += 2)
            {
                gain += (target - gain) * Move;
                o.Pan += (pan - o.Pan) * Move;
                o.Lfo += o.Drift;
                o.Phase += o.Step * (1 + .00095f * MathF.Sin(o.Lfo));
                float sample = (MathF.Sin(o.Phase) + .075f * MathF.Sin(2 * o.Phase) + .012f * MathF.Sin(3 * o.Phase)) * gain;
                output[n] += sample * rest;
                output[n+1] += sample * o.Pan * rest;
            }
            o.Phase %= MathF.Tau;
            o.Lfo %= MathF.Tau;
            o.Gain = gain;
        }
        float sea = oceanTarget;
        for (int n = 0; n < output.Length; n += 2)
        {
            float mid = output[n], side = output[n+1];
            dreamSpace += (spaceTarget - dreamSpace) * Move;
            room.Run(mid * (1 + .38f*dreamSpace));
            oceanGain += (sea - oceanGain) * Move;
            output[n] = (mid - side) * .58f + room.L * .49f + Ocean[oceanAt++] * oceanGain * rest;
            output[n+1] = (mid + side) * .58f + room.R * .49f + Ocean[oceanAt++] * oceanGain * rest;
            if (oceanAt == Ocean.Length) oceanAt = 0;
        }

        bool reading = Reading;
        int chapter = Chapter;
        for (int i = 0; i < voices.Length; i++)
        {
            var v = Volatile.Read(ref voices[i]);
            if (v == null) continue;
            bool score = v.Kind >= Sfx.Glass;
            bool fading = v.Releasing || (score && (v.Chapter != chapter || !reading));
            float target = fading ? 0 : !score && reading && v.Kind != Sfx.Click ? .07f : 1;
            float glide = fading ? (score ? Page : End) : v.Kind == Sfx.Click ? Volume : Move;
            var data = v.Data;
            int frames = data.Length / 2 - 1;
            for (int n = 0; n < output.Length && v.At < frames; n += 2)
            {
                int frame = (int)v.At, j = 2 * frame;
                float f = (float)(v.At - frame);
                float l = float.Lerp(data[j], data[j+2], f), r = float.Lerp(data[j+1], data[j+3], f);
                v.At += v.Rate;
                v.Envelope += (target - v.Envelope) * glide;
                float gain = v.Envelope * v.Gain * (v.Kind == Sfx.Click ? 1 : Background(v.Kind) ? rest : events);
                output[n] += gain * (v.Cross < 0 ? l - r * v.Cross : l * v.Pan);
                output[n+1] += gain * (v.Cross < 0 ? r * v.Pan : r + l * v.Cross);
            }
            if (v.At >= frames || fading && v.Envelope < .00004f) Volatile.Write(ref voices[i], null);
        }

        float level = Level;
        for (int n = 0; n < output.Length; n += 2)
        {
            master += (level - master) * Volume;
            output[n] = Math.Clamp(master * output[n], -1, 1);
            output[n+1] = Math.Clamp(master * output[n+1], -1, 1);
        }
        if (track != null) Play(track, output);
        // The loudest of the last moments, fading within about a fifth of a second.
        float power = 0;
        foreach (float x in output) power += x * x;
        float held = Loudness * MathF.Exp(-output.Length / 2 / (.2f * Synth.Rate));
        Loudness = MathF.Max(held, MathF.Sqrt(power / Math.Max(1, output.Length)));
    }

    /// <summary>The song on top of everything, at the rate of the device.</summary>
    void Play(MusicTrack t, Span<float> output)
    {
        double seek = Interlocked.Exchange(ref t.Seek, -1);
        if (seek >= 0) { t.At = seek; musicGain = 0; }
        // Only pause stops the playhead. While muted the equalizer and the picture
        // still follow the same samples, including seeks and the end of the song.
        bool paused = t.Paused;
        float goal = paused ? 0 : MusicLevel;
        if (goal == 0 && musicGain < .001f)
        {
            musicGain = 0;
            if (paused) return;
        }
        double at = t.At, rate = t.Rate / (double)Synth.Rate;
        var data = t.Data;
        int last = t.Frames - 1;
        float room = Tone.Headroom();
        for (int n = 0; n < output.Length && at < last; n += 2)
        {
            headroom += (room - headroom) * Volume;
            musicGain += (goal - musicGain) * Volume;
            int j = 2 * (int)at;
            float f = (float)(at - (int)at), g = 1f / 32768;
            float left = g * float.Lerp(data[j], data[j + 2], f), right = g * float.Lerp(data[j + 1], data[j + 3], f);
            Tone.Run(ref left, ref right);
            output[n] = Math.Clamp(output[n] + left * musicGain * headroom, -1, 1);
            output[n+1] = Math.Clamp(output[n+1] + right * musicGain * headroom, -1, 1);
            at += rate;
        }
        Volatile.Write(ref t.At, at >= last ? t.Frames : at);
    }
}
