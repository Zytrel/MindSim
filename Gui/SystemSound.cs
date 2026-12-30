// What the computer is playing just now, whichever program plays it (Windows only). Windows hands out a copy of the
// sound on its way to the loudspeakers ("loopback"); newer versions leave MindSim's own sounds out of it, on older
// ones the whole mix comes and MindSim tells the listener how loud it is itself. The copy goes to LiveMusic.cs and is
// gone after a few seconds: nothing is written down or sent. No microphone is ever opened.
// The Windows interfaces are called by their places in the tables, because the small exe has no COM support built in.
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace MindSim;

sealed unsafe class SystemSound : IDisposable
{
    /// <summary>A sound file that is taken for the sound of the computer, in real time: for tests and preview pictures.</summary>
    static readonly string? Pretended = Environment.GetEnvironmentVariable("MINDSIM_LISTEN_FILE") is { Length: > 0 } file ? file : null;
    public static bool Possible => OperatingSystem.IsWindows() || Pretended != null;

    static readonly Stopwatch steady = Stopwatch.StartNew();
    static double Clock => steady.Elapsed.TotalSeconds;

    readonly Thread thread;
    readonly ManualResetEvent stop = new(false);
    readonly Func<float> own;
    volatile LiveMusic? live;
    volatile bool failed;
    volatile string way = "";

    /// <param name="own">How loud MindSim itself just was.</param>
    public SystemSound(Func<float> own)
    {
        this.own = own;
        thread = new Thread(Run) { IsBackground = true, Name = "listening along" };
        thread.Start();
    }

    /// <summary>What is playing, and the present second on its clock.</summary>
    public (LiveMusic.State State, double Time) Now => live is { } l ? (l.Now, l.Time(Clock)) : default;
    /// <summary>Windows does not give the sound away just now (no loudspeakers, for example); it is tried again and again.</summary>
    public bool Failed => failed;
    public string Way => way;

    public void Dispose()
    {
        stop.Set();
        thread.Join(500);
    }

    void Run()
    {
        if (Pretended != null) { Pretend(); return; }
        if (!OperatingSystem.IsWindows()) { failed = true; return; }
        CoInitializeEx(IntPtr.Zero, 0);
        string told = "";
        // The interface that leaves out one program is promised from build 20348 on, but works from 19041 on (as in OBS).
        bool without = Environment.OSVersion.Version.Build >= 19041;
        while (!stop.WaitOne(0))
        {
            try
            {
                if (without)
                {
                    try { Capture(true); }
                    catch (Refused e) when (!e.Opened && !everWithout) { without = false; Tell($"listening: {e.Message}; trying the whole mix"); }
                }
                if (!without) Capture(false);
            }
            catch (Refused e) { Tell($"listening: {e.Message}"); failed = !e.Opened; }
            // The loudspeakers were changed, or there are none: a new attempt in a moment.
            if (stop.WaitOne(1500)) return;
        }

        void Tell(string s) { if (s != told) Console.WriteLine(told = s); }
    }

    bool everWithout;                           // it has worked once: then a refusal is only a moment's trouble

    sealed class Refused(string what, int code, bool opened) : Exception($"{what} 0x{code:X8}") { public readonly bool Opened = opened; }

    void Capture(bool without)
    {
        IntPtr client = 0, capture = 0, format = 0, device = 0, devices = 0;
        string id = "";
        bool opened = false, started = false;
        using var ready = new AutoResetEvent(false);
        void Need(string what, int code) { if (code < 0) throw new Refused(what, code, opened); }
        try
        {
            const uint Loopback = 0x20000, OnEvent = 0x40000, Convert = 0x80000000;
            int channels = 2, rate = 44100;
            bool floats = false;
            if (without)
            {
                client = WithoutUs();
                var plain = new WaveFormat { Tag = 1, Channels = 2, Rate = 44100, BytesPerSecond = 44100 * 4, Block = 4, Bits = 16 };
                Need("Initialize", ((delegate* unmanaged[Stdcall]<IntPtr, int, uint, long, long, WaveFormat*, IntPtr, int>)Table(client, 3))
                    (client, 0, Loopback | OnEvent | Convert, 2_000_000, 0, &plain, 0));
                Need("SetEventHandle", ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)Table(client, 13))(client, ready.SafeWaitHandle.DangerousGetHandle()));
            }
            else
            {
                Need("CoCreateInstance", CoCreateInstance(DeviceEnumerator, 0, 23, IDeviceEnumerator, out devices));
                Need("GetDefaultAudioEndpoint", ((delegate* unmanaged[Stdcall]<IntPtr, int, int, IntPtr*, int>)Table(devices, 4))(devices, 0, 0, &device));
                id = Id(device);
                var kind = IAudioClient;
                Need("Activate", ((delegate* unmanaged[Stdcall]<IntPtr, Guid*, int, IntPtr, IntPtr*, int>)Table(device, 3))(device, &kind, 23, 0, &client));
                Need("GetMixFormat", ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)Table(client, 8))(client, &format));
                var mix = (WaveFormat*)format;
                channels = mix->Channels; rate = (int)mix->Rate;
                // The mix is always counted in fractions; older drivers may still name whole numbers of 16 bits.
                floats = mix->Bits == 32;
                if (!floats && mix->Bits != 16) throw new Refused($"format of {mix->Bits} bits", -1, false);
                Need("Initialize", ((delegate* unmanaged[Stdcall]<IntPtr, int, uint, long, long, IntPtr, IntPtr, int>)Table(client, 3))
                    (client, 0, Loopback, 2_000_000, 0, format, 0));
            }
            var part = IAudioCaptureClient;
            Need("GetService", ((delegate* unmanaged[Stdcall]<IntPtr, Guid*, IntPtr*, int>)Table(client, 14))(client, &part, &capture));
            Need("Start", ((delegate* unmanaged[Stdcall]<IntPtr, int>)Table(client, 10))(client));
            opened = started = true;
            Console.WriteLine($"listening: {(way = without ? "everything but MindSim" : "the whole mix")}, {channels} channels, {rate} Hz");
            failed = false; everWithout |= without;

            var ear = new LiveMusic(rate);
            live = ear;
            var samples = new float[4096 * channels];
            double given = Clock, looked = given;   // up to when there was sound or silence; when the loudspeakers were looked at
            var waits = new WaitHandle[] { stop, ready };
            while ((without ? WaitHandle.WaitAny(waits, 20) : stop.WaitOne(10) ? 0 : 1) != 0)
            {
                while (true)
                {
                    uint next = 0, frames = 0, flags = 0;
                    byte* data = null;
                    Need("GetNextPacketSize", ((delegate* unmanaged[Stdcall]<IntPtr, uint*, int>)Table(capture, 5))(capture, &next));
                    if (next == 0) break;
                    Need("GetBuffer", ((delegate* unmanaged[Stdcall]<IntPtr, byte**, uint*, uint*, ulong*, ulong*, int>)Table(capture, 3))(capture, &data, &frames, &flags, null, null));
                    int n = (int)frames * channels;
                    if (samples.Length < n) samples = new float[n];
                    if ((flags & 2) != 0 || data == null) Array.Clear(samples, 0, n);
                    else if (floats) new ReadOnlySpan<float>(data, n).CopyTo(samples);
                    else for (int i = 0; i < n; i++) samples[i] = ((short*)data)[i] / 32768f;
                    Need("ReleaseBuffer", ((delegate* unmanaged[Stdcall]<IntPtr, uint, int>)Table(capture, 4))(capture, frames));
                    ear.Hear(samples.AsSpan(0, n), channels, rate, Clock, without ? 0 : own());
                    given = Clock;
                }
                // Where nothing plays, Windows hands out nothing at all: that is silence, and time goes on in it.
                if (Clock - given > 5) given = Clock - 1;   // the computer was asleep
                if (Clock - given > .25)
                {
                    int n = Math.Min(samples.Length / channels, (int)((Clock - given - .1) * rate));
                    Array.Clear(samples, 0, n * channels);
                    ear.Hear(samples.AsSpan(0, n * channels), channels, rate, Clock);
                    given += n / (double)rate;
                }
                if (!without && Clock > looked + 2)
                {
                    looked = Clock;
                    IntPtr other = 0;
                    if (((delegate* unmanaged[Stdcall]<IntPtr, int, int, IntPtr*, int>)Table(devices, 4))(devices, 0, 0, &other) >= 0)
                    {
                        string now = Id(other);
                        Release(other);
                        if (now != id) return;          // other loudspeakers: listen there
                    }
                }
            }
        }
        finally
        {
            if (started) ((delegate* unmanaged[Stdcall]<IntPtr, int>)Table(client, 11))(client);
            live = null;
            Release(capture); Release(client); Release(device); Release(devices);
            if (format != 0) CoTaskMemFree(format);
        }
    }

    /// <summary>"--listen-test [seconds]": says every second what is heard of the sound of the computer, without a window.</summary>
    public static int SelfTest(string[] words)
    {
        int seconds = words.Length > 0 && int.TryParse(words[0], out int s) ? s : 20;
        using var sound = new SystemSound(() => 0);
        for (int k = 1; k <= seconds; k++)
        {
            Thread.Sleep(1000);
            var (n, _) = sound.Now;
            Console.WriteLine(FormattableString.Invariant(
                $"{k,3} s: {(sound.Failed ? "no sound given" : n.Sounding ? "playing" : "silent")}, tempo {n.Tempo:0.0}, beat {n.Beat}, dance {n.Dance:0.00}, loud {n.Loud:0.00}, bass {n.Bass:0.00}, high {n.High:0.00}"));
        }
        return sound.Failed ? 1 : 0;
    }

    void Pretend()
    {
        if (Music.Read(Pretended!) is not { } t) { failed = true; return; }
        var ear = new LiveMusic(t.Rate);
        way = "a file"; live = ear;
        var samples = new float[t.Rate / 100 * 2];
        double begun = Clock;
        for (long at = 0; !stop.WaitOne(5);)
            while (at / (double)t.Rate < Clock - begun)
            {
                for (int i = 0; i < samples.Length; i++) { long j = 2 * at + i; samples[i] = j < t.Data.Length ? t.Data[j] / 32768f : 0; }
                at += samples.Length / 2;
                ear.Hear(samples, 2, t.Rate, Clock);
            }
    }

    // ---------------------------------------------------------------- Windows

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    struct WaveFormat { public ushort Tag, Channels; public uint Rate, BytesPerSecond; public ushort Block, Bits, Extra; }
    [StructLayout(LayoutKind.Sequential)]
    struct Activation { public int Type; public uint Process; public int Mode; }
    [StructLayout(LayoutKind.Sequential)]
    struct Blob { public ushort Kind, R1, R2, R3; public uint Size; public Activation* Data; }

    static readonly Guid IUnknown = new("00000000-0000-0000-C000-000000000046"), IAgile = new("94EA2B94-E9CC-49E0-C0FF-EE64CA8F5B90"),
        ICompleted = new("41D949AB-9862-444A-80F6-C261334DA5EB"), IAudioClient = new("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"),
        IAudioCaptureClient = new("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), IDeviceEnumerator = new("A95664D2-9614-4F35-A746-DE8DB63617E6"),
        DeviceEnumerator = new("BCDE0395-E52F-467C-8E3D-C4579291692E");

    [DllImport("ole32.dll")] static extern int CoInitializeEx(IntPtr reserved, int kind);
    [DllImport("ole32.dll")] static extern void CoTaskMemFree(IntPtr memory);
    [DllImport("ole32.dll")] static extern int CoCreateInstance(in Guid what, IntPtr outer, int where, in Guid kind, out IntPtr made);
    [DllImport("mmdevapi.dll", CharSet = CharSet.Unicode)]
    static extern int ActivateAudioInterfaceAsync(string device, in Guid kind, Blob* how, IntPtr handler, out IntPtr operation);

    static IntPtr Table(IntPtr thing, int place) => (*(IntPtr**)thing)[place];
    static void Release(IntPtr thing) { if (thing != 0) ((delegate* unmanaged[Stdcall]<IntPtr, uint>)Table(thing, 2))(thing); }

    static string Id(IntPtr device)
    {
        IntPtr text = 0;
        if (((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)Table(device, 5))(device, &text) < 0) return "";
        string id = Marshal.PtrToStringUni(text) ?? "";
        CoTaskMemFree(text);
        return id;
    }

    // The answer to the request below comes on a thread of Windows; the one who waits for it is woken by this event.
    static readonly AutoResetEvent answered = new(false);
    static readonly IntPtr handler = MakeHandler();

    static IntPtr MakeHandler()
    {
        // One table and one object that points to it. They live as long as the app, so nobody has to count.
        var memory = (IntPtr*)NativeMemory.Alloc(5, (nuint)sizeof(IntPtr));
        memory[0] = (IntPtr)(memory + 1);
        memory[1] = (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, Guid*, IntPtr*, int>)&Ask;
        memory[2] = memory[3] = (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, uint>)&Count;
        memory[4] = (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)&Completed;
        return (IntPtr)memory;
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    static int Ask(IntPtr self, Guid* kind, IntPtr* answer)
    {
        bool known = *kind == IUnknown || *kind == IAgile || *kind == ICompleted;
        *answer = known ? self : 0;
        return known ? 0 : unchecked((int)0x80004002);
    }
    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    static uint Count(IntPtr self) => 1;
    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    static int Completed(IntPtr self, IntPtr operation) { answered.Set(); return 0; }

    /// <summary>The sound of all programs except this one.</summary>
    static IntPtr WithoutUs()
    {
        var how = new Activation { Type = 1, Process = (uint)Environment.ProcessId, Mode = 1 };
        var blob = new Blob { Kind = 65, Size = (uint)sizeof(Activation), Data = &how };
        answered.Reset();
        int code = ActivateAudioInterfaceAsync("VAD\\Process_Loopback", IAudioClient, &blob, handler, out IntPtr operation);
        if (code < 0) throw new Refused("ActivateAudioInterfaceAsync", code, false);
        try
        {
            if (!answered.WaitOne(5000)) throw new Refused("no answer from Windows", -1, false);
            int result = 0;
            IntPtr made = 0;
            code = ((delegate* unmanaged[Stdcall]<IntPtr, int*, IntPtr*, int>)Table(operation, 3))(operation, &result, &made);
            if (code < 0 || result < 0 || made == 0) throw new Refused("Process_Loopback", code < 0 ? code : result, false);
            // What was made is an unknown thing until it says that it is an audio client.
            IntPtr client = 0;
            var kind = IAudioClient;
            code = ((delegate* unmanaged[Stdcall]<IntPtr, Guid*, IntPtr*, int>)Table(made, 0))(made, &kind, &client);
            Release(made);
            if (code < 0) throw new Refused("IAudioClient", code, false);
            return client;
        }
        finally { Release(operation); }
    }
}
