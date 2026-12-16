// Playing the sounds: short effects (computed once at the start, see Synth.cs) and a quiet background
// that is computed continuously: a low drone and, very softly, one note for every running reality.
// Everything can be switched off with the "Sound" button. Without a sound device the program simply stays silent.
using Raylib_cs;

namespace MindSim;

enum Sfx { Chime, Knock, Birth, Gather, Arrive, Glitch, PowerOff, Sleep, Wake, Sparkle, Echo, Whoosh, Touch, Click, Pluck, Dim, Glimmer, Boom, Awaken }

sealed unsafe class Audio
{
    // Loudness of every effect (before distance and the master volume) and the shortest gap between two of the same kind.
    static readonly float[] Volume = { 0.10f, 0.14f, 0.10f, 0.09f, 0.16f, 0.06f, 0.09f, 0.05f, 0.05f, 0.04f, 0.06f, 0.05f, 0.08f, 0.10f, 0.09f, 0.06f, 0.20f, 0.55f, 0.24f };
    static readonly float[] MinGap = { 0.12f, 0.14f, 0.5f, 0.3f, 0.4f, 0.3f, 0.3f, 1.5f, 1.5f, 0.6f, 0.8f, 0.25f, 0.15f, 0.04f, 0.35f, 1f, 0, 0, 0 };
    public const float MasterVolume = 0.85f;

    bool ready, muted;
    Sound[][] voices = Array.Empty<Sound[]>();
    int[] nextVoice = Array.Empty<int>();
    readonly double[] lastPlayed = new double[Enum.GetValues<Sfx>().Length];

    // The background: a sound stream that is filled from here, piece by piece.
    AudioStream stream;
    const int Chunk = 4096;
    readonly short[] chunk = new short[Chunk];
    readonly float[] mix = new float[Chunk];
    readonly List<Oscillator> oscillators = new();
    readonly Dictionary<object, Oscillator> realityVoices = new();
    static readonly float Glide = 1 - MathF.Exp(-1f / (0.4f * Synth.Rate));   // gains glide to their target within about 0.4 s

    sealed class Oscillator
    {
        public float Freq, Phase, Gain, Target, Lfo;
        public bool Vibrato;
    }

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
        for (int k = 0; k < sounds.Length; k++)
        {
            var wave = Raylib.LoadWaveFromMemory(".wav", ToWav(sounds[k]()));
            var sound = Raylib.LoadSoundFromWave(wave);
            Raylib.UnloadWave(wave);
            // Several voices of the same sound, so that they can overlap.
            voices[k] = new Sound[4];
            voices[k][0] = sound;
            for (int v = 1; v < voices[k].Length; v++) voices[k][v] = Raylib.LoadSoundAlias(sound);
        }

        for (int k = 0; k < Synth.DroneNotes.Length; k++)
        {
            oscillators.Add(new Oscillator { Freq = Synth.DroneNotes[k] });
            oscillators.Add(new Oscillator { Freq = Synth.DroneNotes[k] + 0.12f });
        }
        oscillators.Add(new Oscillator { Freq = Synth.MajorThird });
        oscillators.Add(new Oscillator { Freq = Synth.MinorThird });
        Raylib.SetAudioStreamBufferSizeDefault(Chunk);
        stream = Raylib.LoadAudioStream(Synth.Rate, 16, 1);
        Raylib.PlayAudioStream(stream);
    }

    /// <summary>Plays an effect. pan: −1 left … 1 right; pitch: 1 = as computed.</summary>
    public void Play(Sfx s, float volume = 1, float pan = 0, float pitch = 1)
    {
        if (!ready || muted || volume <= 0.01f) return;
        int k = (int)s;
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
        if (!ready) return;
        foreach (var v in voices[(int)s]) Raylib.StopSound(v);
    }

    /// <summary>Sets the background: how loud each drone note is, and which realities sing how loudly.</summary>
    public void SetBackground(float[] droneGains, float major, float minor, IEnumerable<(object Key, float Hue, float Level)> realities)
    {
        if (!ready) return;
        for (int k = 0; k < droneGains.Length; k++) { oscillators[2 * k].Target = droneGains[k]; oscillators[2 * k + 1].Target = droneGains[k]; }
        oscillators[^2].Target = major;
        oscillators[^1].Target = minor;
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
                    mix[n] += MathF.Sin(o.Phase) * o.Gain;
                }
                o.Phase %= MathF.Tau;
                o.Lfo %= MathF.Tau;
            }
            foreach (var key in realityVoices.Where(p => p.Value.Target == 0 && p.Value.Gain < 1e-5f).Select(p => p.Key).ToList()) realityVoices.Remove(key);
            for (int n = 0; n < Chunk; n++) chunk[n] = (short)(Math.Clamp(mix[n], -1, 1) * 32767);
            fixed (short* p = chunk) Raylib.UpdateAudioStream(stream, p, Chunk);
        }
    }

    public void Close()
    {
        if (!ready) return;
        Raylib.UnloadAudioStream(stream);
        foreach (var set in voices)
        {
            for (int v = 1; v < set.Length; v++) Raylib.UnloadSoundAlias(set[v]);
            Raylib.UnloadSound(set[0]);
        }
        Raylib.CloseAudioDevice();
        ready = false;
    }

    /// <summary>A computed sound as a WAV file in memory (16 bit, mono).</summary>
    public static byte[] ToWav(float[] samples)
    {
        using var m = new MemoryStream();
        using var w = new BinaryWriter(m);
        int bytes = samples.Length * 2;
        w.Write("RIFF"u8); w.Write(36 + bytes); w.Write("WAVE"u8);
        w.Write("fmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Synth.Rate); w.Write(Synth.Rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8); w.Write(bytes);
        foreach (var s in samples) w.Write((short)(Math.Clamp(s, -1, 1) * 32767));
        w.Flush();
        return m.ToArray();
    }
}
