// Playing the sounds: short effects (computed once at the start, see Synth.cs) and a quiet background
// that is computed continuously: deep chords that slowly move from home to the subdominant, home and the
// dominant, the sea far below, and, very softly, one note for every running reality. The background runs
// through a wide room (the same one as the effects), in stereo and with full precision (32 bit).
// Everything can be switched off with the "Sound" button. Without a sound device the program simply stays silent.
using Raylib_cs;

namespace MindSim;

enum Sfx { Chime, Knock, Birth, Gather, Arrive, Glitch, PowerOff, Sleep, Wake, Sparkle, Echo, Whoosh, Touch, Click, Pluck, Dim, Glimmer, Boom, Awaken }

sealed unsafe class Audio
{
    // Loudness of every effect (before distance and the master volume) and the shortest gap between two of the same kind.
    static readonly float[] Volume = { 0.05f, 0.06f, 0.025f, 0.06f, 0.10f, 0.04f, 0.05f, 0.03f, 0.03f, 0.03f, 0.04f, 0.03f, 0.05f, 0.05f, 0.05f, 0.035f, 0.12f, 0.35f, 0.16f };
    static readonly float[] MinGap = { 0.5f, 0.5f, 2f, 0.4f, 0.6f, 0.4f, 0.4f, 2.5f, 2.5f, 1f, 1.2f, 0.4f, 0.3f, 0.04f, 0.6f, 1.5f, 0, 0, 0 };
    public const float MasterVolume = 0.4f;

    bool ready, muted;
    Sound[][] voices = Array.Empty<Sound[]>();
    int[] nextVoice = Array.Empty<int>();
    readonly double[] lastPlayed = new double[Enum.GetValues<Sfx>().Length];

    // The background: a sound stream that is filled from here, piece by piece.
    AudioStream stream;
    const int Chunk = 4096;
    readonly float[] chunk = new float[2 * Chunk];
    readonly float[] mix = new float[Chunk];
    readonly List<Oscillator> oscillators = new();
    float[] droneFreqs = Array.Empty<float>();
    readonly Synth.Room room = new();
    float[] ocean = Array.Empty<float>();
    int oceanAt;
    float oceanGain, oceanTarget;
    const float Dry = 0.8f, Wet = 0.65f;
    readonly Dictionary<object, Oscillator> realityVoices = new();
    static readonly float Glide = 1 - MathF.Exp(-1f / (0.4f * Synth.Rate));   // gains glide to their target within about 0.4 s

    sealed class Oscillator
    {
        public float Freq, Phase, Gain, Target, Lfo;
        public bool Vibrato;   // a note of a reality: a gentle vibrato and a plainer tone than the chords
    }

    static readonly int[] Order = { 16, 17, 18, 13, 2, 0, 1, 14, 12, 11, 3, 4, 9, 10, 15, 7, 8, 5, 6 };
    readonly System.Collections.Concurrent.ConcurrentQueue<(int Kind, byte[] Wav)> computed = new();

    public bool Ready => ready;
    public bool Muted
    {
        get => muted;
        set { muted = value; if (ready) Raylib.SetMasterVolume(muted ? 0 : MasterVolume); }
    }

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
        Raylib.SetMasterVolume(muted ? 0 : MasterVolume);

        var sounds = new Func<float[]>[]
        {
            Synth.Chime, Synth.Knock, Synth.Birth, Synth.Gather, Synth.Arrive, Synth.Glitch, Synth.PowerOff,
            () => Synth.TwoNotes(true), () => Synth.TwoNotes(false), Synth.Sparkle, Synth.Echo, Synth.Whoosh,
            Synth.Touch, Synth.Click, Synth.Pluck, Synth.Dim, Synth.Glimmer, Synth.Boom, Synth.Awaken,
        };
        voices = new Sound[sounds.Length][];
        nextVoice = new int[sounds.Length];
        // The effects are computed one after another beside the program (the ones needed first come first),
        // so that the start is not held up; Update() hands each one to the sound device as soon as it is ready.
        Task.Run(() =>
        {
            foreach (int k in Order) computed.Enqueue((k, ToWav(sounds[k]())));
        });

        // Every note of the chords once (shared notes only once), each played twice, slightly detuned, so that they beat slowly.
        droneFreqs = Synth.Chords.SelectMany(c => c).Distinct().ToArray();
        foreach (var f in droneFreqs)
        {
            oscillators.Add(new Oscillator { Freq = f });
            oscillators.Add(new Oscillator { Freq = f + 0.12f });
        }
        ocean = Synth.Ocean();
        Raylib.SetAudioStreamBufferSizeDefault(Chunk);
        stream = Raylib.LoadAudioStream(Synth.Rate, 32, 2);
        Raylib.PlayAudioStream(stream);
    }

    /// <summary>Plays an effect. pan: −1 left … 1 right; pitch: 1 = as computed.</summary>
    public void Play(Sfx s, float volume = 1, float pan = 0, float pitch = 1)
    {
        int k = (int)s;
        if (!ready || muted || volume <= 0.01f || voices[k] == null) return;
        double now = Raylib.GetTime();
        if (now - lastPlayed[k] < MinGap[k]) return;
        lastPlayed[k] = now;
        var v = voices[k][nextVoice[k]];
        nextVoice[k] = (nextVoice[k] + 1) % voices[k].Length;
        Raylib.SetSoundVolume(v, Math.Clamp(Volume[k] * volume, 0, 1));
        Raylib.SetSoundPan(v, Math.Clamp(pan, -1, 1));
        Raylib.SetSoundPitch(v, pitch);
        Raylib.PlaySound(v);
    }

    public void Stop(Sfx s)
    {
        if (!ready || voices[(int)s] == null) return;
        foreach (var v in voices[(int)s]) Raylib.StopSound(v);
    }

    /// <summary>
    /// Sets the background: how much of each chord is heard (chords), how loud root, fifth, octave, major and minor
    /// third are (roles), how loud the sea is, and which realities sing how loudly.
    /// </summary>
    public void SetBackground(float[] chords, float[] roles, float sea, IEnumerable<(object Key, float Hue, float Level)> realities)
    {
        if (!ready) return;
        for (int k = 0; k < droneFreqs.Length; k++)
        {
            float target = 0;
            for (int c = 0; c < Synth.Chords.Length; c++)
                for (int r = 0; r < roles.Length; r++)
                    if (Synth.Chords[c][r] == droneFreqs[k]) target += chords[c] * roles[r];
            oscillators[2 * k].Target = oscillators[2 * k + 1].Target = target / 2;
        }
        oceanTarget = sea;
        foreach (var o in realityVoices.Values) o.Target = 0;
        foreach (var (key, hue, level) in realities)
        {
            if (!realityVoices.TryGetValue(key, out var o))
                realityVoices[key] = o = new Oscillator { Freq = Synth.VoiceNote(hue), Vibrato = true };
            o.Target = level;
        }
    }

    /// <summary>Fills the background stream whenever it has played a piece.</summary>
    public void Update()
    {
        if (!ready) return;
        while (computed.TryDequeue(out var c))
        {
            var wave = Raylib.LoadWaveFromMemory(".wav", c.Wav);
            var sound = Raylib.LoadSoundFromWave(wave);
            Raylib.UnloadWave(wave);
            // Several voices of the same sound, so that they can overlap.
            var set = new Sound[4];
            set[0] = sound;
            for (int v = 1; v < set.Length; v++) set[v] = Raylib.LoadSoundAlias(sound);
            voices[c.Kind] = set;
        }
        for (int round = 0; round < 2 && Raylib.IsAudioStreamProcessed(stream); round++)
        {
            var all = oscillators.Concat(realityVoices.Values).ToList();
            Array.Clear(mix);
            foreach (var o in all)
            {
                float step = MathF.Tau * o.Freq / Synth.Rate;
                for (int n = 0; n < Chunk; n++)
                {
                    o.Gain += (o.Target - o.Gain) * Glide;
                    if (o.Gain < 1e-5f) { o.Phase += step; continue; }
                    // A slow, gentle vibrato for the notes of the realities.
                    float wobble = 1;
                    if (o.Vibrato) { o.Lfo += MathF.Tau * 4.5f / Synth.Rate; wobble = 1 + 0.003f * MathF.Sin(o.Lfo); }
                    o.Phase += step * wobble;
                    mix[n] += (o.Vibrato ? MathF.Sin(o.Phase) + 0.1f * MathF.Sin(2 * o.Phase) : Synth.DroneWave(o.Phase)) * o.Gain;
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
                chunk[2 * n] = Math.Clamp(mix[n] * Dry + room.L * Wet + seaL, -1, 1);
                chunk[2 * n + 1] = Math.Clamp(mix[n] * Dry + room.R * Wet + seaR, -1, 1);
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
