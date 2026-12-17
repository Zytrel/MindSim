// The continuous voices stream in real time. The stereo instruments are rendered
// once off the UI thread and shared by each sound's polyphonic voices.
using Raylib_cs;

namespace MindSim;

enum Sfx { Chime, Knock, Birth, Gather, Arrive, Glitch, PowerOff, Sleep, Wake, Sparkle, Echo, Whoosh, Touch, Click, Pluck, Dim, Glimmer, Boom, Awaken, PadI, PadIMinor, PadIV, PadIVMinor, PadV, PadVMinor, Glass, Strings }

sealed unsafe class Audio
{
    // Loudness of every effect (before distance and the master volume) and the shortest gap between two of the same kind.
    static readonly string[] Names = Enum.GetNames<Sfx>();
    static readonly float[] Volume = Names.Select(Synth.Gain).ToArray();
    static readonly double[] MinGap = Names.Select(Synth.Gap).ToArray();
    public float Level { get; set; } = .5f;
    float master = .4f;
    public bool Reading { get; set; }
    public bool PreparingScore => ready && voices[(int)Sfx.Glass] == null;
    readonly List<(int Kind, int Slot, float Gain, int Chapter, bool Releasing)> playing = new();
    int currentChapter;
    public void BeginChapter()
    {
        currentChapter++;
        pendingStrings = 0;
        lastPlayed[(int)Sfx.Strings] = lastPlayed[(int)Sfx.Glass] = double.NegativeInfinity;
    }
    float sceneMix = 1, scoreMix;
    double nextAccent;
    bool pendingAwaken;
    float pendingStrings;
    public bool Loaded(Sfx s) => ready && voices[(int)s] != null;

    bool ready, muted;
    Sound[][] voices = Array.Empty<Sound[]>();
    int[] nextVoice = Array.Empty<int>();
    readonly double[] lastPlayed = new double[Enum.GetValues<Sfx>().Length];

    // The background: a sound stream that is filled from here, piece by piece.
    AudioStream stream;
    const int Chunk = 4096;
    readonly float[] chunk = new float[2 * Chunk];
    readonly float[] mix = new float[Chunk];
    readonly float[] side = new float[Chunk];
    readonly Synth.Room room = new();
    float[] ocean = Array.Empty<float>();
    int oceanAt;
    float oceanGain, oceanTarget;
    const float Dry = .58f, Wet = .49f;
    readonly Dictionary<object, Oscillator> realityVoices = new();
    static readonly float Glide = 1 - MathF.Exp(-1f / (0.4f * Synth.Rate));   // gains glide to their target within about 0.4 s

    sealed class Oscillator
    {
        public float Freq, Phase, Gain, Target, Lfo;
        public float Pan, TargetPan, Drift;
    }

    static readonly int[] Order = { 16, 17, 18, 13, 25, 26, 19, 2, 0, 1, 14, 12, 11, 3, 4, 9, 10, 15, 7, 8, 5, 6, 21, 23, 20, 22, 24 };
    readonly System.Collections.Concurrent.ConcurrentQueue<(int Kind, byte[] Wav)> computed = new();

    public bool Ready => ready;
    public bool Muted { get => muted; set => muted = value; }

    public void Init()
    {
        try
        {
            Raylib.SetTraceLogLevel(TraceLogLevel.Warning);
            Raylib.InitAudioDevice();
            ready = Raylib.IsAudioDeviceReady();
        }
        catch { ready = false; }
        if (!ready) return;
        Raylib.SetMasterVolume(master);

        voices = new Sound[Names.Length][];
        nextVoice = new int[Names.Length];
        Array.Fill(lastPlayed, double.NegativeInfinity);
        // The effects are computed one after another beside the program (the ones needed first come first),
        // so that the start is not held up; Update() hands each one to the sound device as soon as it is ready.
        Task.Run(() =>
        {
            foreach (int k in Order) computed.Enqueue((k, ToWav(Synth.Render(Names[k]))));
        });

        ocean = Synth.Ocean();
        Raylib.SetAudioStreamBufferSizeDefault(Chunk);
        stream = Raylib.LoadAudioStream(Synth.Rate, 32, 2);
        Raylib.PlayAudioStream(stream);
    }

    /// <summary>Plays an effect. pan: −1 left … 1 right; pitch: 1 = as computed.</summary>
    public void Play(Sfx s, float volume = 1, float pan = 0, float pitch = 1)
    {
        int k = (int)s;
        if (!ready || muted || volume <= 0.01f) return;
        if (voices[k] == null)
        {
            if (s == Sfx.Awaken) pendingAwaken = true;
            if (s == Sfx.Strings) pendingStrings = pitch;
            return;
        }
        double now = Raylib.GetTime();
        if (now - lastPlayed[k] < MinGap[k]) return;
        // Keep accelerated simulations from turning into a stream of notifications.
        if (s < Sfx.Glimmer && s != Sfx.Click)
        {
            if (Reading || now < nextAccent) return;
            nextAccent = now + .74;
        }
        lastPlayed[k] = now;
        int slot = nextVoice[k];
        var v = voices[k][slot];
        nextVoice[k] = (slot + 1) % voices[k].Length;
        bool score = s is Sfx.Glass or Sfx.Strings;
        float gain = Math.Clamp(Volume[k] * volume, 0, 1);
        if (s != Sfx.Click)
        {
            playing.RemoveAll(p => p.Kind == k && p.Slot == slot);
            playing.Add((k, slot, gain, score ? currentChapter : -1, false));
        }
        Raylib.SetSoundVolume(v, gain * (s == Sfx.Click ? 1 : score ? scoreMix : sceneMix));
        Raylib.SetSoundPan(v, Math.Clamp(pan, -.55f, .55f));
        Raylib.SetSoundPitch(v, pitch);
        Raylib.PlaySound(v);
    }

    public void Stop(Sfx s)
    {
        if (!ready || voices[(int)s] == null) return;
        // Release the intro gently even when the user skips midway through a note.
        for (int i = 0; i < playing.Count; i++)
        {
            var p = playing[i];
            if (p.Kind == (int)s) { p.Releasing = true; playing[i] = p; }
        }
    }

    /// <summary>Sets the background: how loud the sea is, and which realities sing how loudly.</summary>
    public void SetBackground(float sea, IEnumerable<(object Key, float Hue, float Level, float Pan)> realities)
    {
        if (!ready) return;
        oceanTarget = sea;
        foreach (var o in realityVoices.Values) o.Target = 0;
        foreach (var (key, hue, level, pan) in realities)
        {
            if (!realityVoices.TryGetValue(key, out var o))
                realityVoices[key] = o = new Oscillator { Freq = Synth.VoiceNote(hue), Drift = .08f + hue * .00037f, Phase = hue * .01745f };
            o.Target = level;
            o.TargetPan = pan;
        }
    }

    /// <summary>Fills the background stream whenever it has played a piece.</summary>
    public void Update()
    {
        if (!ready) return;
        float dt = Raylib.GetFrameTime();
        master += ((muted ? 0 : .8f * Level) - master) * (1 - MathF.Exp(-dt * 32));
        Raylib.SetMasterVolume(master < .0001f ? 0 : master);
        float glide = 1 - MathF.Exp(-dt * 5);
        sceneMix += ((Reading ? .09f : 1) - sceneMix) * glide;
        scoreMix += ((Reading ? 1 : 0) - scoreMix) * glide;
        for (int i = playing.Count - 1; i >= 0; i--)
        {
            var p = playing[i];
            var sound = voices[p.Kind][p.Slot];
            if (!Raylib.IsSoundPlaying(sound)) { playing.RemoveAt(i); continue; }
            if (p.Releasing || p.Chapter >= 0 && p.Chapter != currentChapter)
            {
                p.Gain *= 1 - glide;
                playing[i] = p;
                if (p.Gain < .0001f) { Raylib.StopSound(sound); playing.RemoveAt(i); continue; }
            }
            Raylib.SetSoundVolume(sound, p.Gain * (p.Chapter >= 0 ? scoreMix : sceneMix));
        }
        while (computed.TryDequeue(out var c))
        {
            var wave = Raylib.LoadWaveFromMemory(".wav", c.Wav);
            var sound = Raylib.LoadSoundFromWave(wave);
            Raylib.UnloadWave(wave);
            // Several voices of the same sound, so that they can overlap.
            var set = new Sound[c.Kind == (int)Sfx.Glass ? 10 : 4];
            set[0] = sound;
            for (int v = 1; v < set.Length; v++) set[v] = Raylib.LoadSoundAlias(sound);
            voices[c.Kind] = set;
            if (c.Kind == (int)Sfx.Strings && pendingStrings > 0)
            {
                if (Reading) Play(Sfx.Strings, 1, 0, pendingStrings);
                pendingStrings = 0;
            }
            if (c.Kind == (int)Sfx.Awaken && pendingAwaken)
            {
                pendingAwaken = false;
                if (!Reading) Play(Sfx.Awaken);
            }
        }
        for (int round = 0; round < 2 && Raylib.IsAudioStreamProcessed(stream); round++)
        {
            Array.Clear(mix);
            Array.Clear(side);
            foreach (var o in realityVoices.Values)
            {
                float step = MathF.Tau * o.Freq / Synth.Rate;
                for (int n = 0; n < Chunk; n++)
                {
                    o.Gain += (o.Target - o.Gain) * Glide;
                    if (o.Gain < 1e-5f) { o.Phase += step; continue; }
                    // A slow, gentle vibrato for the notes of the realities.
                    o.Lfo += MathF.Tau * o.Drift / Synth.Rate;
                    o.Phase += step * (1 + .00095f * MathF.Sin(o.Lfo));
                    o.Pan += (o.TargetPan - o.Pan) * Glide;
                    float sample = (MathF.Sin(o.Phase) + .17f * MathF.Sin(2 * o.Phase) + .05f * MathF.Sin(3 * o.Phase)) * o.Gain;
                    mix[n] += sample;
                    side[n] += sample * o.Pan;
                }
                o.Phase %= MathF.Tau;
                o.Lfo %= MathF.Tau;
            }
            foreach (var key in realityVoices.Where(p => p.Value.Target == 0 && p.Value.Gain < 1e-5f).Select(p => p.Key).ToList()) realityVoices.Remove(key);
            // Into the room, and the sea below everything.
            for (int n = 0; n < Chunk; n++)
            {
                room.Run(mix[n]);
                oceanGain += (oceanTarget - oceanGain) * Glide;
                float seaL = ocean[2 * oceanAt] * oceanGain, seaR = ocean[2 * oceanAt + 1] * oceanGain;
                oceanAt = (oceanAt + 1) % (ocean.Length / 2);
                chunk[2 * n] = Math.Clamp((mix[n] - side[n]) * Dry + room.L * Wet + seaL, -1, 1);
                chunk[2 * n + 1] = Math.Clamp((mix[n] + side[n]) * Dry + room.R * Wet + seaR, -1, 1);
            }
            fixed (float* p = chunk) Raylib.UpdateAudioStream(stream, p, Chunk);
        }
    }

    public void Close()
    {
        if (!ready) return;
        Raylib.UnloadAudioStream(stream);
        foreach (var set in voices)
        {
            if (set == null) continue;
            for (int v = 1; v < set.Length; v++) Raylib.UnloadSoundAlias(set[v]);
            Raylib.UnloadSound(set[0]);
        }
        Raylib.CloseAudioDevice();
        ready = false;
    }

    /// <summary>A computed sound (stereo, L R L R ...) as a WAV file in memory, with full precision (32 bit float).</summary>
    public static byte[] ToWav(float[] samples)
    {
        using var m = new MemoryStream();
        using var w = new BinaryWriter(m);
        int bytes = samples.Length * 4;
        w.Write("RIFF"u8); w.Write(38 + bytes); w.Write("WAVE"u8);
        w.Write("fmt "u8); w.Write(18); w.Write((short)3); w.Write((short)2); w.Write(Synth.Rate); w.Write(Synth.Rate * 8); w.Write((short)8); w.Write((short)32); w.Write((short)0);
        w.Write("data"u8); w.Write(bytes);
        foreach (var s in samples) w.Write(Math.Clamp(s, -1, 1));
        w.Flush();
        return m.ToArray();
    }
}
