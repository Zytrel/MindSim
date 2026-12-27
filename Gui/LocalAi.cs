// Local AI (Windows version only): a small language model on this computer writes additional events
// for the realities, on the fly. The web version does not have it.
//
// The model runs in a process of its own (the server of llama.cpp), started with a low priority and few
// threads, so the picture never stutters. The app talks to it on this computer only (127.0.0.1, with a key
// made up at every start). Nothing is downloaded before the window "Local AI" is told to, and nothing that
// is written ever leaves the computer.
//
// Small models repeat themselves and do not keep reliably to the tone of the theory. So every line has to
// pass the filters below before it may appear, and the catalogue (web/stories.json) always remains the base:
// without a model, or while it is still writing, everything comes from there.
using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MindSim;

static partial class LocalAi
{
    /// <summary>A model that can be chosen in the window. The file is fetched from Hugging Face and checked against its SHA-256.</summary>
    public sealed record ModelInfo(string Id, string Name, string File, string Url, long Bytes, string Sha256, string License, Txt Note);

    public static readonly ModelInfo[] Models =
    {
        new("gemma-4-e2b", "Gemma 4 E2B", "gemma-4-E2B-it-Q4_K_M.gguf",
            "https://huggingface.co/unsloth/gemma-4-E2B-it-GGUF/resolve/main/gemma-4-E2B-it-Q4_K_M.gguf",
            3106738272, "740185b21d22ceb83a11c3aa62ad5842ef32c70f6096d756bbee85a1e4ec34b8", "Apache 2.0",
            new("das schnellere", "the faster one")),
        new("gemma-4-e4b", "Gemma 4 E4B", "gemma-4-E4B-it-Q4_K_M.gguf",
            "https://huggingface.co/unsloth/gemma-4-E4B-it-GGUF/resolve/main/gemma-4-E4B-it-Q4_K_M.gguf",
            4977171584, "85a896a047553e842f25297ee5b031d64ff30147d9c4af17b1e4b394cd1fab87", "Apache 2.0",
            new("bessere Texte, langsamer", "better texts, slower")),
    };

    public static readonly Txt ModelsNote = new("Beide Modelle stammen von Google und stehen unter der Lizenz Apache 2.0.",
                                                "Both models are made by Google and come under the Apache 2.0 licence.");

    // The engine: llama.cpp's own Windows build (MIT licence), pinned to one release and checked against its SHA-256.
    public const string EngineTag = "b11840";
    // There are two of them: one for the processor alone, and one that lets the graphics card help (Vulkan).
    const string EngineBase = "https://github.com/ggml-org/llama.cpp/releases/download/" + EngineTag + "/llama-" + EngineTag + "-bin-win-";
    static string EngineUrl => EngineBase + (Gpu ? "vulkan-x64.zip" : "cpu-x64.zip");
    public static long EngineBytes => Gpu ? 36956784 : 24156518;
    static string EngineSha256 => Gpu ? "406c827d9cb6f968eafeabdfb6bca5a2c3c3a20722f6b8d4f0714fcba303a492"
                                      : "f805935dec8a6f527bf3d587419865c1cf486ba6a430dc0381ca97aedf0da034";

    // ---------------------------------------------------------------- Settings (kept between starts)

    public static bool Enabled { get; private set; }
    public static int Model { get; private set; }
    /// <summary>What the model writes: events of a life, and premonitions with their outcome (for the quantum echoes).</summary>
    public static bool Events { get; private set; } = true;
    public static bool Echoes { get; private set; } = true;
    /// <summary>How many of the events come from the model instead of the catalogue (0 to 1).</summary>
    public static double Share { get; private set; } = .35;
    /// <summary>A share of 100 % means only its texts: the catalogue stays silent for everything the model writes.
    /// An event without a text of the model simply does not happen, so at first very little does.
    /// That only holds while the model can really write: not while it is being downloaded and not after a failure,
    /// otherwise the realities would stand still for good.</summary>
    public static bool Sole => Enabled && Share >= 1 && State is Step.Starting or Step.Idle or Step.Writing;
    public static bool SoleEvents => Sole && Events;
    public static bool SoleEchoes => Sole && Echoes;
    /// <summary>The graphics card helps: much faster where it works, but the picture is drawn by the same card.
    /// If the engine does not start with it, the processor takes over again by itself.</summary>
    public static bool Gpu { get; private set; }
    /// <summary>What the engine said about the graphics card when it loaded the model (layers on the card, of how many).</summary>
    public static (int On, int Of)? GpuLayers { get; private set; }
    /// <summary>Gentle: fewer threads and a rest after every batch. Otherwise half of the processor.</summary>
    public static bool Gentle { get; private set; } = true;
    /// <summary>
    /// The child switch: nothing crude and no violence in what the model writes, at any stage. Switched off, people
    /// may swear and dark things may happen. Words that run down groups of people stay out either way.
    /// </summary>
    public static bool Child { get; private set; } = true;
    /// <summary>Lines of the model carry a small star in the log, so they can be told apart.</summary>
    public static bool Mark { get; private set; } = true;

    public static ModelInfo Chosen => Models[Model];

    // ---------------------------------------------------------------- State (for the window)

    public enum Step { Off, Missing, Loading, Checking, Starting, Idle, Writing, Failed }
    public static volatile Step State = Step.Off;
    static long loaded, total;
    public static long Loaded => Interlocked.Read(ref loaded);
    public static long Total => Interlocked.Read(ref total);
    /// <summary>What went wrong last, in both languages (null if nothing).</summary>
    public static volatile Txt? Error;
    static int written, dropped;
    /// <summary>Lines accepted and lines dropped by the filters since the app started.</summary>
    public static int Written => written;
    public static int Dropped => dropped;
    /// <summary>Words per second of the last batch (0 until the first one is done).</summary>
    public static volatile float Pace;
    /// <summary>What is being written right now (kind, group of the catalogue, begun at this tick), for the hidden overlay.</summary>
    public sealed record Piece(string What, string Group, long Since);
    public static volatile Piece? Doing;
    /// <summary>Main memory the engine holds (bytes), 0 when it is not running. What lies on the graphics card is not in it.</summary>
    public static long EngineMemory
    {
        get
        {
            try { if (engine is { HasExited: false } e) { e.Refresh(); return e.WorkingSet64; } } catch { }
            return 0;
        }
    }

    static readonly object gate = new();
    static readonly List<Txt> recent = new();
    static readonly List<string> drops = new();

    /// <summary>The latest accepted lines, newest first.</summary>
    public static Txt[] Recent(int count) { lock (gate) return recent.Take(count).ToArray(); }
    public static string[] Drops() { lock (gate) return drops.ToArray(); }

    /// <summary>Lines waiting that nobody has seen yet, and all lines kept on this computer.</summary>
    public static (int Fresh, int Kept) Stock()
    {
        lock (gate) return (pools.Values.Sum(p => p.Fresh.Count) + echoPools.Sum(p => p.Fresh.Count) + signalPools.Values.Sum(p => p.Fresh.Count) + pathPools.Values.Sum(p => p.Fresh.Count),
                            pools.Values.Sum(p => p.Fresh.Count + p.Old.Count) + echoPools.Sum(p => p.Fresh.Count + p.Old.Count)
                            + signalPools.Values.Sum(p => p.Fresh.Count + p.Old.Count) + pathPools.Values.Sum(p => p.Fresh.Count + p.Old.Count));
    }

    // ---------------------------------------------------------------- Files

    /// <summary>Everything lives in one folder below the user's local application data.</summary>
    public static readonly string Home = Environment.GetEnvironmentVariable("MINDSIM_AI_HOME") is { Length: > 0 } home ? home
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MindSim", "LocalAI");
    static string SettingsFile => Path.Combine(Home, "settings.json");
    static string LibraryFile => Path.Combine(Home, "collections", $"collection-{Collection}.json");
    static string EngineFolder => Path.Combine(Home, "engine", EngineTag + (Gpu ? "-vulkan" : ""));
    static readonly string ServerName = OperatingSystem.IsWindows() ? "llama-server.exe" : "llama-server";

    public static string ModelPath(ModelInfo m) =>
        Environment.GetEnvironmentVariable("MINDSIM_AI_MODEL") is { Length: > 0 } file ? file : Path.Combine(Home, "models", m.File);

    static string? EnginePath()
    {
        if (Environment.GetEnvironmentVariable("MINDSIM_AI_ENGINE") is { Length: > 0 } file) return File.Exists(file) ? file : null;
        return Directory.Exists(EngineFolder) ? Directory.EnumerateFiles(EngineFolder, ServerName, SearchOption.AllDirectories).FirstOrDefault() : null;
    }

    public static bool Installed(ModelInfo m) => File.Exists(ModelPath(m)) && EnginePath() != null;
    /// <summary>What still has to be fetched for this model, in bytes (the engine counts once).</summary>
    public static long Missing(ModelInfo m) => (File.Exists(ModelPath(m)) ? 0 : m.Bytes) + (EnginePath() != null ? 0 : EngineBytes);

    static bool started;

    /// <summary>Reads the settings and the lines kept from earlier. If the local AI was on, it starts again by itself.</summary>
    public static void Start()
    {
        if (started) return;
        started = true;
        try
        {
            if (File.Exists(SettingsFile))
            {
                using var json = JsonDocument.Parse(File.ReadAllText(SettingsFile));
                var o = json.RootElement;
                bool Flag(string name, bool otherwise) => o.TryGetProperty(name, out var v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : otherwise;
                Enabled = Flag("enabled", false);
                Events = Flag("events", true); Echoes = Flag("echoes", true); Gentle = Flag("gentle", true); Mark = Flag("mark", true); Paths = Flag("paths", true);
                Gpu = Flag("gpu", false); Child = Flag("child", true); Sketches = Flag("sketches", true);
                if (o.TryGetProperty("collection", out var c) && c.TryGetInt32(out int number) && number > 0) Collection = number;
                if (o.TryGetProperty("lines", out var l) && l.TryGetDouble(out double lines) && lines is > 0 and < 10_000) measured = lines;
                if (o.TryGetProperty("share", out var s) && s.TryGetDouble(out double share)) Share = Math.Clamp(share, 0, 1);
                if (o.TryGetProperty("model", out var m) && m.GetString() is { } id) Model = Math.Max(0, Array.FindIndex(Models, x => x.Id == id));
            }
        }
        catch { /* a broken settings file only means the defaults */ }
        FindCollections();
        ReadLibrary();
        if (Enabled) Awake();
    }

    static void Save()
    {
        try
        {
            Directory.CreateDirectory(Home);
            using var stream = new MemoryStream();
            using (var w = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
            {
                w.WriteStartObject();
                w.WriteBoolean("enabled", Enabled); w.WriteString("model", Chosen.Id);
                w.WriteBoolean("events", Events); w.WriteBoolean("echoes", Echoes);
                w.WriteNumber("share", Math.Round(Share, 2)); w.WriteBoolean("gentle", Gentle); w.WriteBoolean("mark", Mark); w.WriteBoolean("paths", Paths); w.WriteBoolean("gpu", Gpu); w.WriteBoolean("child", Child); w.WriteBoolean("sketches", Sketches); w.WriteNumber("collection", Collection);
                w.WriteNumber("lines", Math.Round(LinesAMinute, 1));   // a minute, as measured (see LocalAiHands.cs)
                w.WriteEndObject();
            }
            File.WriteAllBytes(SettingsFile, stream.ToArray());
        }
        catch { /* settings that cannot be written are simply not kept */ }
    }

    // ---------------------------------------------------------------- What the window can do

    /// <summary>Switches the local AI on or off. Only "fetch" allows it to download what is missing.</summary>
    public static void Switch(bool on, bool fetch = false)
    {
        Enabled = on;
        if (fetch) mayFetch = true;
        if (!on) mayFetch = false;
        Error = null; failures = 0;
        Save();
        Interrupt();
        if (on) Awake();
    }

    public static void Choose(int model)
    {
        if (model == Model) return;
        MeterAnew();
        Model = model; mayFetch = false; Error = null; failures = 0;
        Save();
        Interrupt();
    }

    public static void Set(bool? events = null, bool? echoes = null, double? share = null, bool? gentle = null, bool? mark = null, bool? gpu = null, bool? paths = null, bool? child = null, bool? sketches = null)
    {
        Sketches = sketches ?? Sketches;
        bool sift = child == true && !Child;
        Child = child ?? Child;
        bool restart = (gentle is { } g && g != Gentle) || (gpu is { } c && c != Gpu);
        // Ticking the graphics card is also the yes to fetching its engine (about 37 MB) if the local AI is on.
        if (gpu == true && !Gpu && Enabled) mayFetch = true;
        if (gpu != null && gpu != Gpu) { Error = null; failures = 0; }
        Gpu = gpu ?? Gpu;
        Events = events ?? Events; Echoes = echoes ?? Echoes; Gentle = gentle ?? Gentle; Mark = mark ?? Mark; Paths = paths ?? Paths;
        Share = Math.Clamp(share ?? Share, 0, 1);
        Save();
        if (restart) MeterAnew();
        if (restart || sift) Interrupt();
        if (sift) Sift();
    }

    /// <summary>
    /// The child switch was switched on: what the collection holds passes the filters once more, and what is too
    /// crude for it now is gone from it for good.
    /// </summary>
    static void Sift()
    {
        WriteLibrary();
        lock (gate) { Empty(); ReadLibrary(); }
        WriteLibrary();
    }

    // ---------------------------------------------------------------- Collections (like saved games)

    /// <summary>
    /// Everything the model writes goes into the open collection, and that collection alone sets the pace of time
    /// at 100 %. There can be several, each a world of its own that grows from nothing; the models are shared.
    /// </summary>
    public static int Collection { get; private set; } = 1;
    /// <summary>Where the world of the open collection is kept: its realities and the state of the Mind (see SavedWorld.cs).</summary>
    public static string WorldFile => Path.Combine(Home, "collections", $"world-{Collection}.json");
    /// <summary>Every life of the collection's Afterglow, a line each (see LivesFile in SavedWorld.cs).</summary>
    public static string LivesOfWorld => Path.Combine(Home, "collections", $"lives-{Collection}.jsonl");
    static readonly List<int> collections = new() { 1 };
    /// <summary>The numbers of all collections on this computer, in order.</summary>
    public static int[] Collections() { lock (gate) return collections.ToArray(); }

    /// <summary>Looks which collections exist. What an earlier version kept in one file becomes collection 1.</summary>
    static void FindCollections()
    {
        try
        {
            string folder = Path.Combine(Home, "collections"), old = Path.Combine(Home, "written.json");
            if (File.Exists(old) && !File.Exists(Path.Combine(folder, "collection-1.json")))
            {
                Directory.CreateDirectory(folder);
                File.Move(old, Path.Combine(folder, "collection-1.json"));
            }
            var found = new List<int>();
            if (Directory.Exists(folder))
                foreach (string kind in new[] { "collection-", "world-" })
                    foreach (string file in Directory.EnumerateFiles(folder, kind + "*.json"))
                        if (int.TryParse(Path.GetFileNameWithoutExtension(file)[kind.Length..], out int n) && n > 0) found.Add(n);
            if (!found.Contains(Collection)) found.Add(Collection);   // the open one may still be empty and unsaved
            found.Sort();
            lock (gate) { collections.Clear(); collections.AddRange(found.Distinct()); }
        }
        catch { /* then there is just the one open collection */ }
    }

    /// <summary>Opens another collection: the open one is saved first, then the pools hold only what the other one has.</summary>
    public static void Open(int number)
    {
        if (number == Collection || number < 1) return;
        Interrupt();               // a batch that is being written belongs to the old collection: it is dropped
        WriteLibrary();
        lock (gate)
        {
            Empty();
            Collection = number;
            if (!collections.Contains(number)) { collections.Add(number); collections.Sort(); }
            ReadLibrary();
        }
        WriteLibrary();            // so a new, still empty collection exists on the drive as well
        Save();
    }

    /// <summary>Starts a new, empty collection and opens it.</summary>
    public static void NewCollection() => Open(Collections().DefaultIfEmpty(0).Max() + 1);

    /// <summary>Opens the collection before (−1) or after (+1) the open one.</summary>
    public static void Turn(int step)
    {
        var all = Collections();
        int at = Array.IndexOf(all, Collection) + step;
        if (at >= 0 && at < all.Length) Open(all[at]);
    }

    /// <summary>Deletes the open collection for good. The one before it is opened; the last one is only emptied.</summary>
    public static void Forget()
    {
        Interrupt();
        string file = LibraryFile, world = WorldFile, lives = LivesOfWorld, book = Path.Combine(Home, "collections", $"book-{Collection}.json");   // its book of discoveries goes with it (see BookView.cs)
        int gone = Collection;
        lock (gate)
        {
            Empty();
            try { File.Delete(file); File.Delete(world); File.Delete(book); File.Delete(lives); File.Delete(LivesFile.Aside(lives)); } catch { }
            if (collections.Count > 1)
            {
                int at = collections.IndexOf(gone);
                collections.Remove(gone);
                Collection = collections[Math.Clamp(at - 1, 0, collections.Count - 1)];
                ReadLibrary();
            }
        }
        Save();
    }

    /// <summary>Removes all downloaded model files and the engine from this computer and switches the local AI off.</summary>
    public static void Remove()
    {
        Switch(false);
        removing = true;
        Awake();
        Interrupt();
    }

    /// <summary>Removes one downloaded model (also a half downloaded one). The chosen one is in use, so the local AI
    /// is switched off first; the engine and the other models stay.</summary>
    public static void Remove(int model)
    {
        if (model < 0 || model >= Models.Length) return;
        if (model == Model) Switch(false);
        lock (gate) unwanted.Add(Models[model]);
        Awake();
        Interrupt();
    }

    /// <summary>What lies on the drive, for the window. Looked up at most twice a second, not in every frame.</summary>
    /// <param name="Saved">The open collection with its world, as it lies on the drive.</param>
    /// <param name="AllSaved">All collections with their worlds together.</param>
    public sealed record Shelf(long[] Bytes, bool[] Whole, long Used, bool Engine, long Saved, long AllSaved);
    static Shelf shelf = new(new long[Models.Length], new bool[Models.Length], 0, false, 0, 0);
    static long shelfRead = -1;

    public static Shelf Disk()
    {
        long now = Environment.TickCount64;
        long read = Interlocked.Read(ref shelfRead);
        if (read >= 0 && now - read < 500) return shelf;
        Interlocked.Exchange(ref shelfRead, now);
        try
        {
            // A model given from outside (for trying out) is not ours to list or to delete.
            bool own = Environment.GetEnvironmentVariable("MINDSIM_AI_MODEL") is not { Length: > 0 };
            var bytes = new long[Models.Length];
            var whole = new bool[Models.Length];
            for (int k = 0; k < Models.Length && own; k++)
            {
                string file = Path.Combine(Home, "models", Models[k].File);
                whole[k] = File.Exists(file);
                bytes[k] = whole[k] ? new FileInfo(file).Length : File.Exists(file + ".part") ? new FileInfo(file + ".part").Length : 0;
            }
            long sum = 0;
            foreach (string folder in new[] { Path.Combine(Home, "models"), Path.Combine(Home, "engine") })
                if (Directory.Exists(folder))
                    sum += new DirectoryInfo(folder).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length);
            long saved = 0, allSaved = 0;
            string kept = Path.Combine(Home, "collections");
            if (Directory.Exists(kept))
                foreach (var f in new DirectoryInfo(kept).EnumerateFiles("*.json*"))
                {
                    allSaved += f.Length;
                    if (f.Name == Path.GetFileName(LibraryFile) || f.Name == Path.GetFileName(WorldFile) || f.Name == Path.GetFileName(LivesOfWorld)) saved += f.Length;
                }
            shelf = new(bytes, whole, sum, EnginePath() != null, saved, allSaved);
        }
        catch { /* a file that vanishes while it is counted: the next look is right again */ }
        return shelf;
    }

    /// <summary>Ends the engine. Called when the app closes.</summary>
    public static void Close()
    {
        quit = true;
        Interrupt();
        worker?.Join(3000);
        StopEngine();
        if (started) WriteLibrary();   // which lines were shown when belongs to the collection as well
    }

    // ---------------------------------------------------------------- The worker

    static Thread? worker;
    static volatile bool quit, mayFetch, removing;
    static readonly List<ModelInfo> unwanted = new();
    static CancellationTokenSource turn = new();
    static int failures;
    static long lastWork;

    static void Awake()
    {
        lock (gate)
        {
            if (worker != null) return;
            worker = new Thread(Work) { IsBackground = true, Name = "Local AI", Priority = ThreadPriority.BelowNormal };
            worker.Start();
            if (Hands < 2) return;
            helper = new Thread(Help) { IsBackground = true, Name = "Local AI, second hand", Priority = ThreadPriority.BelowNormal };
            helper.Start();
        }
    }

    /// <summary>Whatever the worker is doing (waiting, downloading, asking), it looks at the settings again at once.</summary>
    static void Interrupt()
    {
        var old = Interlocked.Exchange(ref turn, new CancellationTokenSource());
        try { old.Cancel(); } catch { }
    }

    static void Work()
    {
        while (!quit)
        {
            var token = turn.Token;
            try
            {
                if (removing)
                {
                    StopEngine();
                    foreach (string folder in new[] { Path.Combine(Home, "models"), Path.Combine(Home, "engine") })
                        if (Directory.Exists(folder)) Directory.Delete(folder, true);
                    removing = false;
                    Interlocked.Exchange(ref shelfRead, -1);
                }
                ModelInfo[] leaving;
                lock (gate) { leaving = unwanted.ToArray(); unwanted.Clear(); }
                foreach (var m in leaving)
                {
                    // Only the chosen model is ever open, and only in the engine.
                    if (m == Chosen) StopEngine();
                    string file = Path.Combine(Home, "models", m.File);
                    File.Delete(file);
                    File.Delete(file + ".part");
                    Interlocked.Exchange(ref shelfRead, -1);
                }
                if (!Enabled) { StopEngine(); State = Step.Off; lock (gate) Unmeasured(); token.WaitHandle.WaitOne(60_000); continue; }
                var model = Chosen;
                if (!Installed(model))
                {
                    StopEngine();
                    if (!mayFetch) { State = Step.Missing; token.WaitHandle.WaitOne(60_000); continue; }
                    Fetch(model, token);
                }
                pausing = false;
                var job = TakeJob();
                if (job == null)
                {
                    // Enough in stock: rest. After a while the engine leaves the memory, it is back within seconds;
                    // sooner when the stock lasts for many minutes (see LocalAiSupply.cs).
                    if (DoingToo != null) { token.WaitHandle.WaitOne(250); continue; }   // the second hand is still at it
                    State = Step.Idle;
                    if (engine != null && Environment.TickCount64 - lastWork > (AtRest ? 20_000 : 90_000)) StopEngine();
                    token.WaitHandle.WaitOne(1000);
                    continue;
                }
                long begun;
                try
                {
                    EnsureEngine(model, token);
                    State = Step.Writing;
                    begun = Environment.TickCount64;
                    Doing = new(job.What, job.Group, begun);
                    using (new Stint()) Write(job, token);
                    warm = true;
                }
                finally { Doing = null; PutDown(job); }
                lastWork = Environment.TickCount64;
                failures = 0; Error = null;
                // While a life stands still for its text, or the ready texts do not carry the present lives (share of
                // 100 %), the next batch follows at once.
                if (Pressing()) continue;
                State = Step.Idle;
                pausing = true;
                // Gentle: rest as long as the writing took, so the processor is busy at most half of the time.
                // The rest ends as soon as a life stands still for its text.
                long rest = lastWork + (Gentle ? Math.Clamp(lastWork - begun, 2000, 45_000) : 1500);
                while (Environment.TickCount64 < rest && !Pressing() && !token.WaitHandle.WaitOne(250)) { }
                pausing = false;
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Again) { }
            catch (Exception e)
            {
                removing = false;
                lock (gate) unwanted.Clear();
                StopEngine();
                Error = e is Trouble t ? t.Text : new($"Fehler: {e.Message}", $"Error: {e.Message}");
                State = Step.Failed;
                // Twice it tries again by itself, after that only when something is changed in the window.
                token.WaitHandle.WaitOne(++failures < 3 ? 20_000 : Timeout.Infinite);
            }
        }
        StopEngine();
    }

    /// <summary>Not a failure: the worker simply starts its round again (the settings have changed underneath it).</summary>
    sealed class Again : Exception { }

    sealed class Trouble(string de, string en) : Exception(en)
    {
        public Txt Text { get; } = new(de, en);
    }

    // ---------------------------------------------------------------- Download

    static readonly HttpClient web = new(new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.None, ConnectTimeout = TimeSpan.FromSeconds(30) })
        { Timeout = Timeout.InfiniteTimeSpan };

    // For trying out, or for a computer without internet: a folder on a server that holds the same files under
    // their own names. They are checked against the same SHA-256, so a mirror cannot slip in anything else.
    static string From(string url) => Environment.GetEnvironmentVariable("MINDSIM_AI_MIRROR") is { Length: > 0 } mirror
        ? mirror.TrimEnd('/') + "/" + url[(url.LastIndexOf('/') + 1)..] : url;

    static void Fetch(ModelInfo model, CancellationToken token)
    {
        Directory.CreateDirectory(Path.Combine(Home, "models"));
        Directory.CreateDirectory(Path.Combine(Home, "engine"));
        bool needEngine = EnginePath() == null, needModel = !File.Exists(ModelPath(model));
        if (needEngine && !OperatingSystem.IsWindows())
            throw new Trouble("Die lokale KI gibt es nur in der Windows-Version.", "The local AI only exists in the Windows version.");
        string zip = EngineFolder + ".zip", file = ModelPath(model);
        long Part(string path) => File.Exists(path + ".part") ? new FileInfo(path + ".part").Length : 0;
        long need = (needEngine ? EngineBytes - Part(zip) : 0) + (needModel ? model.Bytes - Part(file) : 0);
        try
        {
            long free = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(Home))!).AvailableFreeSpace;
            if (free < need + (200L << 20))
                throw new Trouble($"Zu wenig Platz auf dem Laufwerk: {Size(need)} werden gebraucht, {Size(free)} sind frei.",
                                  $"Not enough space on the drive: {Size(need)} are needed, {Size(free)} are free.");
        }
        catch (Exception e) when (e is not Trouble) { /* if the drive cannot be asked, the download simply tries */ }

        Interlocked.Exchange(ref total, (needEngine ? EngineBytes : 0) + (needModel ? model.Bytes : 0));
        Interlocked.Exchange(ref loaded, 0);
        State = Step.Loading;
        if (needEngine)
        {
            Download(EngineUrl, zip, EngineBytes, EngineSha256, token);
            // Unpack next to the target and move it there in one step, so a half unpacked engine is never used.
            string temp = EngineFolder + ".tmp";
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
            ZipFile.ExtractToDirectory(zip, temp);
            if (Directory.Exists(EngineFolder)) Directory.Delete(EngineFolder, true);
            Directory.Move(temp, EngineFolder);
            File.Delete(zip);
            if (EnginePath() == null)
                throw new Trouble("Im Paket der KI-Engine fehlt das Programm.", "The package of the AI engine does not contain the program.");
        }
        if (needModel) Download(model.Url, file, model.Bytes, model.Sha256, token);
    }

    /// <summary>Fetches a file, continues where an earlier attempt stopped, and only keeps it if its SHA-256 is right.</summary>
    static void Download(string url, string target, long bytes, string sha256, CancellationToken token)
    {
        string part = target + ".part";
        long have = File.Exists(part) ? new FileInfo(part).Length : 0;
        if (have > bytes) { File.Delete(part); have = 0; }
        State = Step.Loading;
        Interlocked.Add(ref loaded, have);
        if (have < bytes)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, From(url));
            request.Headers.UserAgent.ParseAdd("MindSim3D");
            if (have > 0) request.Headers.Range = new RangeHeaderValue(have, null);
            using var response = web.Send(request, HttpCompletionOption.ResponseHeadersRead, token);
            if (have > 0 && response.StatusCode != HttpStatusCode.PartialContent)
            {
                // The server does not continue: start this file again from the beginning.
                Interlocked.Add(ref loaded, -have);
                have = 0;
                if (response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable)
                {
                    File.Delete(part);
                    throw new Trouble("Der Download muss neu beginnen.", "The download has to start again.");
                }
            }
            if (!response.IsSuccessStatusCode)
                throw new Trouble($"Download nicht möglich ({(int)response.StatusCode}). Besteht eine Verbindung zum Internet?",
                                  $"Download not possible ({(int)response.StatusCode}). Is there a connection to the internet?");
            using var input = response.Content.ReadAsStream(token);
            using var output = new FileStream(part, have > 0 ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.Read, 1 << 20);
            var buffer = new byte[1 << 17];
            while (true)
            {
                // A connection that sends nothing for a minute counts as broken; the part already there is kept.
                using var stall = CancellationTokenSource.CreateLinkedTokenSource(token);
                stall.CancelAfter(60_000);
                int n;
                try { n = input.ReadAsync(buffer, stall.Token).AsTask().GetAwaiter().GetResult(); }
                catch (OperationCanceledException) when (!token.IsCancellationRequested)
                {
                    throw new Trouble("Die Verbindung ist abgerissen. Der Download macht später dort weiter.", "The connection broke off. The download continues from there later.");
                }
                if (n <= 0) break;
                output.Write(buffer, 0, n);
                Interlocked.Add(ref loaded, n);
            }
        }
        State = Step.Checking;
        string hash;
        using (var stream = new FileStream(part, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20))
        using (var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
        {
            var buffer = new byte[1 << 20];
            int n;
            while ((n = stream.Read(buffer, 0, buffer.Length)) > 0)
            {
                token.ThrowIfCancellationRequested();
                sha.AppendData(buffer, 0, n);
            }
            hash = Convert.ToHexString(sha.GetHashAndReset());
        }
        if (!hash.Equals(sha256, StringComparison.OrdinalIgnoreCase))
        {
            File.Delete(part);
            Interlocked.Add(ref loaded, -bytes);
            throw new Trouble("Die heruntergeladene Datei ist nicht die erwartete. Sie wurde wieder gelöscht.", "The downloaded file is not the expected one. It has been deleted again.");
        }
        File.Move(part, target, true);
        State = Step.Loading;
    }

    /// <summary>A size as it is usually given for downloads: 1 GB = 1000 MB.</summary>
    public static string Size(long bytes) => bytes >= 1_000_000_000
        ? (bytes / 1e9).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture).Replace('.', Lang.English ? '.' : ',') + " GB"
        : $"{(bytes > 0 ? Math.Max(1, bytes / 1_000_000) : 0)} MB";

    /// <summary>The size of something small (a collection): kB below one MB, then MB with one decimal.</summary>
    public static string Small(long bytes) => bytes >= 100_000_000 ? Size(bytes)
        : bytes >= 1_000_000 ? (bytes / 1e6).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture).Replace('.', Lang.English ? '.' : ',') + " MB"
        : $"{(bytes > 0 ? Math.Max(1, bytes / 1000) : 0)} kB";

    // ---------------------------------------------------------------- The engine (a process of its own)

    static Process? engine;
    static string address = "", key = "", engineModel = "";
    static bool engineGentle, engineGpu;
    static readonly Queue<string> engineLog = new();
    static readonly HttpClient local = new(new SocketsHttpHandler { UseProxy = false }) { Timeout = Timeout.InfiniteTimeSpan };

    /// <summary>Gentle: a quarter of the processor (at most 4 threads). Otherwise half of it (at most 8).</summary>
    static int Threads => int.TryParse(Environment.GetEnvironmentVariable("MINDSIM_AI_THREADS"), out int n) && n > 0 ? n
        : Gentle ? Math.Clamp(Environment.ProcessorCount / 4, 1, 4) : Math.Clamp(Environment.ProcessorCount / 2, 2, 8);

    /// <summary>The engine has answered: only then it may be asked.</summary>
    static volatile bool engineReady;

    static void EnsureEngine(ModelInfo model, CancellationToken token)
    {
        bool running = engine is { HasExited: false } && engineModel == model.Id && engineGentle == Gentle && engineGpu == Gpu;
        if (running && engineReady) return;
        // Still starting (the wait for it was interrupted, say by a change of the settings): it is waited for
        // again, not started anew and not asked before it listens.
        if (!running) StartEngine(model);
        AwaitEngine(engine!, engineGpu, token);
    }

    static void StartEngine(ModelInfo model)
    {
        StopEngine();
        State = Step.Starting;
        string program = EnginePath() ?? throw new Trouble("Die KI-Engine fehlt.", "The AI engine is missing.");
        int port;
        using (var probe = new TcpListener(IPAddress.Loopback, 0)) { probe.Start(); port = ((IPEndPoint)probe.LocalEndpoint).Port; }
        key = Guid.NewGuid().ToString("N");
        var info = new ProcessStartInfo(program)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
            WorkingDirectory = Path.GetDirectoryName(program)!,
        };
        // Room for what is written at once (they share a small context between them), no web page, no thinking aloud, reachable from this computer only.
        foreach (string a in new[] { "-m", ModelPath(model), "--host", "127.0.0.1", "--port", $"{port}", "--api-key", key,
                                     "-c", "4096", "-np", $"{Hands}", "--kv-unified", "-t", $"{Threads}", "--no-webui", "--reasoning-budget", "0" })
            info.ArgumentList.Add(a);
        // With the graphics card nothing more has to be said: that engine puts as much of the model onto the card
        // as fits there (its "fit" is on by default) and leaves the rest to the processor. It only tells how many
        // layers that are when it is asked to tell a little more than usual.
        lock (engineLog) engineLog.Clear();
        GpuLayers = null;
        bool card = Gpu;
        if (card) { info.ArgumentList.Add("-lv"); info.ArgumentList.Add("4"); }
        // So much of the card's memory (MB) stays free when the model is laid on it; the engine alone would leave 1024.
        // Every layer left to the processor makes the card wait for it. Measured on a GTX 970 (4 GB) with Gemma 4 E4B:
        // 37 of 43 layers on the card 5.4 words a second, 42 of 43 (700 free) 10.3, both with a smooth picture. With 512
        // free all 43 were on it: slower again (4.8), and 425 pictures a minute took longer than 30 ms.
        if (card) { info.ArgumentList.Add("-fitt"); info.ArgumentList.Add($"{CardSpare}"); }
        // For trying things out: more arguments for the engine (say "-ub 32 -ngl 20"), and everything it says in a file.
        EngineExtra = Environment.GetEnvironmentVariable("MINDSIM_AI_ENGINE_ARGS") ?? "";
        // On the graphics card the model reads what it is given in small portions. The card cannot break off a
        // piece of work it has begun, so the picture waits for as long as one portion takes. Measured on a GTX 970
        // with Gemma 4 E4B and prompts of about 400 tokens: in one large portion (the engine takes 512 at once)
        // pictures up to 1070 ms apart, with portions of 32 about 90 pictures a minute longer than 50 ms, with
        // portions of 4 none longer than 30 ms. Reading a prompt then takes 22 s instead of 13 s.
        if (card && !EngineExtra.Split(' ').Contains("-ub")) { info.ArgumentList.Add("-ub"); info.ArgumentList.Add($"{CardPortion}"); }
        foreach (string a in EngineExtra.Split(' ', StringSplitOptions.RemoveEmptyEntries)) info.ArgumentList.Add(a);
        StreamWriter? said = null;
        if (Environment.GetEnvironmentVariable("MINDSIM_AI_ENGINE_LOG") is { Length: > 0 })
            try { said = new StreamWriter(Path.Combine(Home, "engine.log"), true) { AutoFlush = true }; said.WriteLine($"==== engine started {DateTime.Now:HH:mm:ss}: {string.Join(' ', info.ArgumentList.Where(a => a != key))}"); } catch (IOException) { }
        var p = new Process { StartInfo = info };
        void Keep(object _, DataReceivedEventArgs e)
        {
            if (e.Data == null) return;
            if (said != null) lock (said) { try { said.WriteLine(e.Data); } catch (Exception x) when (x is IOException or ObjectDisposedException) { } }
            if (card && offloaded.Match(e.Data) is { Success: true } m) GpuLayers = (int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value));
            lock (engineLog) { engineLog.Enqueue(e.Data); while (engineLog.Count > 30) engineLog.Dequeue(); }
        }
        p.OutputDataReceived += Keep;
        p.ErrorDataReceived += Keep;
        p.Start();
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();
        // Below everything else on this computer: the picture and the sound always come first.
        try { p.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
        TieToApp(p);
        CardPriority = null;
        if (card) YieldCard(p);
        engineReady = warm = false;
        engine = p; engineModel = model.Id; engineGentle = Gentle; engineGpu = card; address = $"http://127.0.0.1:{port}";
    }

    static void AwaitEngine(Process p, bool card, CancellationToken token)
    {
        State = Step.Starting;
        long until = Environment.TickCount64 + 240_000;
        while (true)
        {
            token.ThrowIfCancellationRequested();
            bool ended = p.HasExited;
            if (ended || Environment.TickCount64 > until)
            {
                if (card)
                {
                    // The graphics card cannot do it (too old, too little memory, no driver): on with the processor.
                    string why = LastLog();
                    StopEngine();
                    Gpu = false;
                    Save();
                    GpuTrouble = new($"Mit der Grafikkarte ging es nicht, der Prozessor rechnet wieder allein. {why}", $"It did not work with the graphics card, the processor computes alone again. {why}");
                    throw new Again();
                }
                if (ended) throw new Trouble($"Die KI-Engine ist gleich wieder beendet worden. {LastLog()}", $"The AI engine ended again at once. {LastLog()}");
                throw new Trouble("Die KI-Engine antwortet nicht.", "The AI engine does not answer.");
            }
            if (Healthy(token)) break;
            token.WaitHandle.WaitOne(300);
        }
        engineReady = true;
        if (card) { GpuTrouble = null; YieldCard(p); }   // once more: only now the engine has opened the graphics card for certain
    }

    /// <summary>
    /// Windows: the engine gets the graphics card only when nothing else wants it. The priority of a process for the
    /// processor does not reach the card, which has a scheduler of its own; this is its counterpart. Without it the
    /// card takes turns between the model and the picture, and the picture hitches while a batch is written.
    /// For comparing: MINDSIM_AI_GPU_PRIORITY=normal leaves it alone.
    /// </summary>
    static void YieldCard(Process p)
    {
        if (!OperatingSystem.IsWindows() || Environment.GetEnvironmentVariable("MINDSIM_AI_GPU_PRIORITY") == "normal") return;
        try { CardPriority = D3DKMTSetProcessSchedulingPriorityClass(p.Handle, 0 /* idle */); }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException or InvalidOperationException) { CardPriority = -1; }
    }

    /// <summary>What Windows answered when the engine was put behind everything else on the graphics card (0: done), null: not asked.</summary>
    public static int? CardPriority { get; private set; }

    [DllImport("gdi32.dll")]
    static extern int D3DKMTSetProcessSchedulingPriorityClass(IntPtr process, int priorityClass);

    /// <summary>So many words at once the model reads on the graphics card (the engine's "-ub").</summary>
    public const int CardPortion = 4;
    /// <summary>So much of the card's memory stays free, in MB (the engine's "-fitt").</summary>
    const int CardSpare = 700;

    /// <summary>What the engine was told in addition (MINDSIM_AI_ENGINE_ARGS), for the frame log.</summary>
    public static string EngineExtra { get; private set; } = "";

    /// <summary>The state of the local AI in one line, for the frame log.</summary>
    public static string Report()
    {
        string card = !Gpu ? "processor only"
            : $"graphics card{(GpuLayers is { } l ? $" ({l.On} of {l.Of} layers)" : "")}, its turn on the card: " +
              (CardPriority == 0 ? "behind everything else" : CardPriority == null ? "like everything else" : $"could not be lowered (0x{CardPriority:X8})");
        return FormattableString.Invariant($"local AI {(Enabled ? State + (State == Step.Failed && Error is { } trouble ? $" ({trouble.En})" : "") : "off")} · {(Environment.GetEnvironmentVariable("MINDSIM_AI_MODEL") is { Length: > 0 } file ? Path.GetFileName(file) : Chosen.Name)} · share {Share * 100:0} % · {card} · {(Gentle ? "gentle" : "not gentle")}{(EngineExtra.Length > 0 ? " · engine also told: " + EngineExtra : "")} · {Pace:0.#} words/s · {LinesAMinute:0.0} events a minute · {Written} written since the start");
    }

    /// <summary>Why the graphics card was given up the last time, for the window.</summary>
    public static Txt? GpuTrouble { get; private set; }
    static readonly System.Text.RegularExpressions.Regex offloaded = new(@"offloaded (\d+)/(\d+) layers", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    static string LastLog()
    {
        lock (engineLog) return engineLog.LastOrDefault(l => l.Contains("error", StringComparison.OrdinalIgnoreCase)) ?? engineLog.LastOrDefault() ?? "";
    }

    static bool Healthy(CancellationToken token)
    {
        try
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
            limit.CancelAfter(2000);
            using var request = new HttpRequestMessage(HttpMethod.Get, address + "/health");
            request.Headers.Authorization = new("Bearer", key);
            using var response = local.Send(request, limit.Token);
            return response.IsSuccessStatusCode;
        }
        catch (Exception) when (!token.IsCancellationRequested) { return false; }
    }

    static void StopEngine()
    {
        var p = engine;
        engine = null;
        engineReady = false;
        if (p == null) return;
        try { if (!p.HasExited) { p.Kill(true); p.WaitForExit(3000); } } catch { }
        p.Dispose();
    }

    static string Ask(string body, CancellationToken token)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(TimeSpan.FromMinutes(12));
        using var request = new HttpRequestMessage(HttpMethod.Post, address + "/v1/chat/completions")
            { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        request.Headers.Authorization = new("Bearer", key);
        try
        {
            using var response = local.Send(request, limit.Token);
            using var reader = new StreamReader(response.Content.ReadAsStream(limit.Token), Encoding.UTF8);
            string text = reader.ReadToEnd();
            if (response.IsSuccessStatusCode) NoteTurn(text);
            if (!response.IsSuccessStatusCode)
                throw new Trouble($"Die KI-Engine meldet einen Fehler ({(int)response.StatusCode}).", $"The AI engine reports an error ({(int)response.StatusCode}): {(text.Length > 200 ? text[..200] : text)}");
            return text;
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new Trouble("Die KI-Engine hat zu lange für eine Antwort gebraucht.", "The AI engine took too long to answer.");
        }
    }

    /// <summary>One request to the engine: when it ended, how many tokens of the prompt it had to read and how long that
    /// took, how many it wrote and how long that took, and how many tokens of the prompt it still knew from before.</summary>
    public sealed record Asked(long EndTick, int PromptTokens, double PromptMs, int AnswerTokens, double AnswerMs, int Known);
    public static volatile Asked? LastAsked;
    /// <summary>The last requests, for the frame log (which sets them against the pictures of that time).</summary>
    public static readonly System.Collections.Concurrent.ConcurrentQueue<Asked> Askeds = new();

    static void NoteTurn(string answer)
    {
        try
        {
            using var doc = JsonDocument.Parse(answer);
            if (!doc.RootElement.TryGetProperty("timings", out var t)) return;
            double Number(string name) => t.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : 0;
            var turn = new Asked(Environment.TickCount64, (int)Number("prompt_n"), Number("prompt_ms"), (int)Number("predicted_n"), Number("predicted_ms"), (int)Number("cache_n"));
            LastAsked = turn;
            Askeds.Enqueue(turn);
            while (Askeds.Count > 64) Askeds.TryDequeue(out _);
        }
        catch (JsonException) { }
    }

    // Windows: a job object ends the engine together with the app, even if the app is ended the hard way.
    static IntPtr job;

    static void TieToApp(Process p)
    {
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            if (job == IntPtr.Zero)
            {
                job = CreateJobObjectW(IntPtr.Zero, null);
                var limits = new JobLimits { Basic = new BasicLimits { LimitFlags = 0x2000 /* kill on job close */ } };
                SetInformationJobObject(job, 9 /* extended limit information */, ref limits, Marshal.SizeOf<JobLimits>());
            }
            AssignProcessToJobObject(job, p.Handle);
        }
        catch { /* without the job the engine is still ended in Close */ }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct BasicLimits
    {
        public long PerProcessUserTimeLimit, PerJobUserTimeLimit;
        public uint LimitFlags;
        public UIntPtr MinimumWorkingSetSize, MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public UIntPtr Affinity;
        public uint PriorityClass, SchedulingClass;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct JobLimits
    {
        public BasicLimits Basic;
        public ulong ReadOperations, WriteOperations, OtherOperations, ReadTransfers, WriteTransfers, OtherTransfers;
        public UIntPtr ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemoryUsed, PeakJobMemoryUsed;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateJobObjectW(IntPtr attributes, string? name);
    [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(IntPtr job, int kind, ref JobLimits limits, int length);
    [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
}
