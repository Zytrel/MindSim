// MindSim 3D: a presentation of the theory.
// Mouse-only controls: drag = rotate, mouse wheel = zoom, click = pick a reality or a mind,
// everything else via the buttons at the bottom right and in the panels. There are no keyboard shortcuts.
// Further parts of the view: Intro.cs (supernova and arrivals), Theses.cs (the theses), EdgeGlow.cs (the glow at the edge).
using System.Numerics;
using Raylib_cs;
using MindSim;

// Tests and previews never touch what the user has collected (see OwnFolder.cs). First of all, before anything asks for a path.
if (!OwnFolder.Settle(args)) return 2;

string? screenshot = null, focus = null; double warmup = 0;
for (int i = 0; i < args.Length - 1; i++)
    if (args[i] == "--screenshot")
    {
        screenshot = args[i + 1];
        warmup = args.Length > i + 2 && double.TryParse(args[i + 2], out var v) ? v : 40;
        focus = args.Length > i + 3 ? args[i + 3] : null;   // "feedback", "sleep", "figure", "farewell", "alien", "dark", "evening", "bluescreen", "help" ("help0" to "help6": its chapters, "help3-de" in German, "help3-now" with only what has happened so far), "proof", "expanses", "expanse", "expanse-new", "expanse-flight", "expanse-tour", "afterglow", "afterglow-gift", "afterglow-tune", "afterglow-info", "afterglow-childhood", "afterglow-far", "afterglow-near", "afterglow-old", "infinity", "theses", "theses-de", "intro", "card", "ai", "ai-live", "ai-only", "ai-log", "ai-book", "book", "book-card", "book-light", "book-empty", "light", "gallery", "gallery-first", "gallery-mid", "gallery-ai", "wish", "wishes", "wishes-carried", "memories", "memories-new", "asterism" or "german" for preview images
    }

// Windows only: "--ai-test [seconds] [fetch] [live] [remove]" tries the local AI without a window, "--ai-filters" checks its filters (see LocalAi.cs), "--ai-rest" when it rests (see LocalAiSupply.cs), "--ai-needs" what the lives need of it (see LocalAiNeeds.cs).
if (args.Contains("--ai-test") || args.Contains("--ai-filters") || args.Contains("--ai-collections") || args.Contains("--ai-world") || args.Contains("--ai-belief") || args.Contains("--ai-stories") || args.Contains("--ai-memory") || args.Contains("--ai-rest") || args.Contains("--ai-needs") || args.Contains("--ai-sketch")) return LocalAi.SelfTest(args);

// "--music-test file …" reads songs and listens for their beat (see Music.cs), without a window.
if (args.Contains("--listen-test")) return SystemSound.SelfTest(args.SkipWhile(a => a != "--listen-test").Skip(1).ToArray());
if (args.Contains("--listen-compare")) return LiveMusicTest.CompareAll(args.SkipWhile(a => a != "--listen-compare").Skip(1).ToArray());
if (args.Contains("--music-test")) return MindSim.Music.SelfTest(args.SkipWhile(a => a != "--music-test").Skip(1).ToArray());

// "--gift-test" checks the look back "the gift of the morning" (see MorningGift.cs), without a window.
if (args.Contains("--gift-test")) return MindSim.Gift.SelfTest();
// "--ages-test" checks what the ages of a life say and draw (see Ages.cs), without a window.
if (args.Contains("--ages-test") && args.Contains("sheet")) { File.WriteAllText("ages.svg", MindSim.View.AgesSheet(args.Contains("de"))); Console.WriteLine("ages.svg"); return 0; }
if (args.Contains("--ages-test")) return MindSim.Ages.Test();
// "--book-test" checks the book of discoveries (see Book.cs), without a window.
if (args.Contains("--book-test")) return MindSim.Book.SelfTest(args);
// "--batch-test" checks that shapes handed to the graphics card in one go look like the ones drawn one by one (see BatchTest.cs). Needs a window.
if (args.Contains("--batch-test")) return MindSim.View.BatchTest();
// "--window-test" checks the rules by which the window finds its place again (see WindowPlace.cs), without a window.
if (args.Contains("--window-test")) return MindSim.View.PlaceTest();

// "--frame-log [seconds] [ai] [gpu] [walk]": shows the app as usual, writes every late picture to frames.txt in the folder
// of the local AI and ends by itself. With "walk" it goes through all views by itself and ends after the last (see FrameWalk.cs);
// with "fine" on top the log says which part of the picture took how long (slower, because each part is waited for); with "quick" every station lasts a fifth of its time. With "ai" the local AI is switched on for it at a share of 100 %, with "gpu"
// on the graphics card as well (both are kept as settings: use a folder of its own, MINDSIM_AI_HOME).
double frameLog = 0;
if (Array.IndexOf(args, "--frame-log") is >= 0 and int at)
{
    frameLog = at + 1 < args.Length && double.TryParse(args[at + 1], System.Globalization.CultureInfo.InvariantCulture, out double s) && s > 0 ? s : 120;
    if (args.Contains("ai")) { LocalAi.Start(); LocalAi.Set(share: 1, gpu: args.Contains("gpu")); LocalAi.Switch(true); }
}

// No picture should wait for the memory to be tidied: the runtime tidies in the background, and the kind of tidying
// that halts everything is put off for as long as there is memory enough.
System.Runtime.GCSettings.LatencyMode = System.Runtime.GCLatencyMode.SustainedLowLatency;

new View { FrameLog = frameLog, FrameWalk = frameLog > 0 && args.Contains("walk"), FrameFine = args.Contains("fine"), FrameQuick = args.Contains("quick") }.Run(screenshot, warmup, focus);
return 0;

namespace MindSim
{
    /// <summary>Everything that only belongs to the display of a reality (position, particles, sparks).</summary>
    class Bubble
    {
        public required Reality Reality;
        public readonly Nameplate Plate = new();
        public float OrbitRadius, Tilt, Node, Phase, Angle;
        public float Light = 1, Size = 0, Pulse, Selection;
        public int SeenMoments, HeardMoments;
        public string? RecentText;
        public int[]? RecentShape;
        public float RecentAt;
        public bool RecentGood;
        public int[] Figure = Array.Empty<int>();
        public float FigureAge = 12, FigureFade;
        public float DreamTime, DreamLight;
        public Moment? Dream, Heirloom;
        public float Sleep;          // 0 = awake, 1 = fully at rest (soft transition for the resting animation)
        public float StreamTimer;       // until the next light point of the feedback stream
        public float StreamRest;       // how long the short feedback stream keeps flowing (seconds)
        public int NoteStep;           // which chord tone the next arriving light point of the stream sounds
        public float MarkTimer;     // until the next rising "z" during sleep
        public Vector3 Position, Dance;   // Dance: how far the music has moved it from its path (see MusicView.cs)
        public Vector3[] Particles = new Vector3[Reality.MaxPoints];
        public Vector3[] Velocity = new Vector3[Reality.MaxPoints];
        public Vector3[] RestPlace = new Vector3[Reality.MaxPoints];   // where the particles lie down during sleep
        public bool Returning; public float ReturnT;
        public float EchoStep = 1, EchoDelay;
        public float Rebirth = -1, Shadow;
        public Color Inherited;
        public bool Bluescreen;       // Abort: the bubble freezes, turns blue and goes out. Nothing travels to the mind.
        // Details of what is going on inside (see Details.cs).
        public float Grown;            // how many particles are visible: follows the points the reality has developed
        public int LastPhase, LastPoints;
        public State LastState;
        public bool HadThought, WasNight;
        public float ThoughtFlash, PhaseFlash;
        public Vector3 Knot;           // where the particles get stuck when the reality clings to something
        public readonly List<(int Cycle, float Mindset)> Trail = new();
        public readonly List<(int Cycle, bool Good)> Marks = new();
        public const float Radius = 1.5f;
    }

    record struct LightPulse(Bubble Target, float T, bool Outbound);
    // Forth and Back: how many drawings pass along it to the target and to the sender. Gift: the figure the points of
    // the target form when it arrives, the thing it draws more clearly from now on (Windows version, local AI).
    record struct QuantumPair(Bubble Sender, Bubble Target, float T, float Reply = 0, int Forth = 0, int Back = 0, int[]? Gift = null)
    {
        /// <summary>Not a quantum echo but a thread of an ability of the Mind (see AbilityView.cs): in this light, calmer, and without a tone.</summary>
        public Color? Tint { get; init; }
    }
    record struct InteractionFlight(Interaction Interaction, int Sender, int Target, Vector3 Deflection, float T, float Duration);
    record struct ReturnFlow(Bubble Sender, float T, float Duration, float Rotation, Color Color);
    record struct SleepMark(Bubble Sender, Vector3 Offset, float T);

    partial class View
    {
        Mind mind = null!;
        readonly Random r = new();
        readonly Dictionary<Reality, Bubble> bubbles = new();
        readonly List<Spark> sparks = new();
        readonly List<LightPulse> pulses = new();
        readonly List<QuantumPair> quantum = new();
        readonly List<(Vector3 At, Color Tint)> trades = new();   // drawings on their way along the quantum threads, this frame
        float nextQuantum;
        readonly List<(Vector3 Pos, float Size)> stars = new();
        Community community = null!;
        readonly List<InteractionFlight> flights = new();
        readonly List<ReturnFlow> returnFlows = new();
        readonly List<SleepMark> sleepMarks = new();
        Vector3[] ballPlace = Array.Empty<Vector3>(), wobble = Array.Empty<Vector3>(), wobbleVelocity = Array.Empty<Vector3>();
        float[] ballFlash = Array.Empty<float>(), ballSelection = Array.Empty<float>();
        MoonSystem[] ballMoons = Array.Empty<MoonSystem>();
        float[] ballAngle = Array.Empty<float>(), ballDistance = Array.Empty<float>(), ballHeight = Array.Empty<float>(), ballDrift = Array.Empty<float>();
        int? selectedBall;
        // What the camera turns around. It stays when the panel of the selection is closed (click into the void).
        Bubble? focusBubble;
        int? focusBall;

        // Font: a separate set of letters with hinting is created for every pixel size (see Typography.cs).
        readonly Dictionary<int, GlyphSet?> glyphSets = new();
        readonly Dictionary<int, Font> fonts = new();   // fallback if FreeType is missing
        string? fontPath;
        static readonly int[] codepoints = Enumerable.Range(32, 95).Concat(("äöüÄÖÜßéèêáàâíóôúûçñ„“”‚‘’…·–−×←→↑↓≈∞%‹›²³⁰¹⁴⁵⁶⁷⁸⁹⁻α" + Cryptic.Glyphs).Select(c => (int)c)).Distinct().ToArray();
        float ui = 1;   // scale of the interface (follows the Windows display scaling, adjustable with font −/+)
        const float FontStep = 0.1f;

        // Mouse control: interface areas of the last frame, so that clicks on them do not rotate the 3D view.
        List<Rectangle> uiAreas = new(), uiAreasNew = new();
        Vector2 pressStart;          // where the left mouse button was pressed (logical pixels)
        bool pressOnUi, draggingCamera, proofOnPress, pointerHand;
        // While something lies under a window (or a window fades out), it neither sees the mouse nor takes clicks.
        bool inputOff;
        Vector2 Mouse => previewMouse ?? (inputOff ? new Vector2(-1e5f, -1e5f) : Raylib.GetMousePosition() / ui);
        // Only for preview images: "MINDSIM_MOUSE=x,y" puts the pointer there (in the units of the layout), to show what pointing at something looks like.
        static readonly Vector2? previewMouse = Environment.GetEnvironmentVariable("MINDSIM_MOUSE")?.Split(',') is { Length: 2 } at
            && float.TryParse(at[0], System.Globalization.CultureInfo.InvariantCulture, out float mouseX) && float.TryParse(at[1], System.Globalization.CultureInfo.InvariantCulture, out float mouseY)
            ? new Vector2(mouseX, mouseY) : null;
        bool UiPress => pressOnUi && !inputOff;
        Camera3D camera;
        float yaw = 0.6f, pitch = 0.35f, distance = 26f, zoomTarget = 26f, mindPulse;
        // Camera moves started by the controls glide softly in and out; what the hand does (drag, wheel) responds at once and only comes to rest softly.
        float yawGoal = 0.6f, pitchGoal = 0.35f, yawSpeed, pitchSpeed, zoomSpeed;
        bool zoomByHand;
        Vector3 targetSpeed;
        Bubble? selected;
        Vector2 clickStart;
        // Speed: continuous and exponential. 1× is the default (two steps slower than the former "Normal").
        const double SpeedDefault = Mind.Normal, SpeedMin = 0.01, SpeedMax = 4, SpeedStep = 1.25;
        double speed = SpeedDefault;
        bool paused;
        double Rate => paused ? 0 : speed;
        /// <summary>The local AI (at a share of 100 %) cannot write as fast as the lives would run: time runs slower than the slider says (see LocalAiHands.cs).</summary>
        bool HeldBack => !paused && mind.Pace < .93;
        /// <summary>How fast time really runs.</summary>
        string SpeedText => paused ? L("Pause", "Paused") : SpeedOf(HeldBack ? speed * mind.Pace : speed);
        static string SpeedOf(double speed) => $"{speed / SpeedDefault:0.0#}×";
        static string L(string de, string en) => Lang.L(de, en);
        bool proof, help, cleanView;   // The help only opens on request.
        float viewTime;

        public View()
        {
            NewMind();

            for (int i = 0; i < 700; i++)
            {
                var d = Vector3.Normalize(new Vector3(Rnd(-1, 1), Rnd(-1, 1), Rnd(-1, 1)));
                stars.Add((d * Rnd(90, 160), Rnd(0.05f, 0.25f)));
            }
            // "There is not only me, but many others. They appeared to me as bright balls of light."
            // Light ball 0 is your own mind in the middle, the others float in the distance.
            // After the supernova they join one by one from far away (see Intro.cs).
            PlaceMinds(new Community(r, DistantMinds));
        }

        /// <summary>A new Mind, or one that was kept with a collection (see Worlds.cs): its realities get their bubbles.</summary>
        void NewMind(Mind? kept = null)
        {
            mind = kept ?? new Mind(r.Next());
            mind.Started += NewBubble;
            mind.Completed += _ => chronicle.Count(Chronicle.Lives);
            mind.Aborted += _ => chronicle.Count(Chronicle.BlueScreens);
            mind.Computed += i => { if (bubbles.TryGetValue(i, out var b)) { pulses.Add(new(b, 0, true)); b.Pulse = 1; } };
            mind.Completed += i => { if (bubbles.TryGetValue(i, out var b)) { b.Returning = true; if (selected == b) selected = null; } };
            mind.Aborted += i =>
            {
                if (!bubbles.TryGetValue(i, out var b)) return;
                b.Returning = b.Bluescreen = true;
                b.StreamRest = 0;
                returnFlows.RemoveAll(f => f.Sender == b);
                if (selected == b) selected = null;
            };
            mind.Echo += (sender, target, _) =>
            {
                if (bubbles.TryGetValue(sender, out var a) && bubbles.TryGetValue(target, out var b))
                {
                    b.EchoStep = sender.Physics.Hue < target.Physics.Hue ? 1.5f : 1;
                    quantum.Add(new(a, b, 0));
                }
            };
            HookAbilities();
            mind.Traded += (sender, target, toSender, toTarget) =>
            {
                int k = quantum.FindLastIndex(q => q.Sender.Reality == sender && q.Target.Reality == target);
                if (k < 0) return;
                var gift = toTarget.Length > 0 && LocalAi.SketchOf(toTarget[0], target.Signs) is { } drawing ? Written(Sketched(drawing), target.Signs).Points : null;
                quantum[k] = quantum[k] with { Forth = toTarget.Length, Back = toSender.Length, Gift = gift };
            };
            // Before falling asleep: the first light point of the feedback stream starts immediately.
            mind.ReportedBack += rm => { if (bubbles.TryGetValue(rm.Sender, out var b)) { b.StreamTimer = 1; b.StreamRest = 0.8f; b.NoteStep = 0; } };
            HookSounds();
            WatchMind();
            WatchBook();
            foreach (var i in mind.Active) NewBubble(i);
        }

        float Rnd(float a, float b) => a + (float)r.NextDouble() * (b - a);

        void NewBubble(Reality i)
        {
            var b = new Bubble
            {
                Reality = i,
                OrbitRadius = i.IsThis ? 9 : Rnd(7, 16),
                Tilt = Rnd(-0.45f, 0.45f),
                Node = Rnd(0, MathF.Tau),
                Phase = Rnd(0, MathF.Tau),
                SeenMoments = i.Moments.Count, HeardMoments = i.Moments.Count,
            };
            b.Angle = b.Phase;
            // A reality that was kept with its collection comes back on its orbit, with the trail of its mindset.
            if (i.Look is { Length: >= 5 } look)
            {
                (b.OrbitRadius, b.Tilt, b.Node, b.Phase, b.Angle) = (look[0], look[1], look[2], look[3], look[4]);
                for (int k = 5; k + 1 < look.Length; k += 2) b.Trail.Add(((int)look[k], look[k + 1]));
                foreach (var m in i.Moments.Skip(Math.Max(0, i.Moments.Count - 200))) b.Marks.Add((m.Time, m.Good));
            }
            if (i.IsThis && bubbles.Values.FirstOrDefault(b => b.Reality.IsThis && b.Returning) is { } past)
            {
                b.Rebirth = 0;
                if (!past.Bluescreen && past.Reality.Moments.Count > 0)
                    b.Heirloom = past.Reality.Moments[past.Reality.Peak];
                b.Inherited = Raylib.ColorFromHSV(past.Reality.Physics.Hue,.57f,1);
            }
            b.Grown = b.LastPoints = ParticlesFor(i);
            b.LastPhase = i.Phase;
            b.LastState = i.State;
            b.Knot = Vector3.Normalize(new Vector3(Rnd(-1, 1), Rnd(-1, 1), Rnd(-1, 1))) * 0.45f;
            for (int k = 0; k < b.Particles.Length; k++)
            {
                b.Particles[k] = new Vector3(Rnd(-1, 1), Rnd(-1, 1), Rnd(-1, 1)) * 0.6f;
                b.Velocity[k] = new Vector3(Rnd(-1, 1), Rnd(-1, 1), Rnd(-1, 1));
                // Rest place: a flat hollow at the bottom of the bubble.
                float a = Rnd(0, MathF.Tau), d = MathF.Sqrt(Rnd(0, 1)) * 0.6f;
                b.RestPlace[k] = new Vector3(MathF.Cos(a) * d, -0.98f + Rnd(0, 0.16f) + d * d * 0.35f, MathF.Sin(a) * d);
            }
            bubbles[i] = b;
        }

        // Title bar and taskbar icon: the same pictures as the .exe icon, one per size so small ones stay sharp.
        static void SetWindowIcons()
        {
            int[] sizes = { 16, 24, 32, 48, 64, 256 };
            var images = new Image[sizes.Length];
            for (int i = 0; i < sizes.Length; i++)
            {
                using var stream = typeof(View).Assembly.GetManifestResourceStream($"icon{sizes[i]}.png")!;
                using var bytes = new MemoryStream();
                stream.CopyTo(bytes);
                images[i] = Raylib.LoadImageFromMemory(".png", bytes.ToArray());
            }
            Raylib.SetWindowIcons(images);
            foreach (var image in images) Raylib.UnloadImage(image);
        }

        /// <summary>How evenly the picture runs (see FrameWatch.cs). FrameLog: so many seconds are written down, then the app ends.</summary>
        readonly FrameWatch frameWatch = new();
        public double FrameLog;

        public void Run(string? screenshot, double warmup, string? focus)
        {
            // The app never stands still to tidy all of its memory at once unless memory really runs short: the
            // tidying then happens beside the picture (a long standstill of that kind shows in the frame log).
            System.Runtime.GCSettings.LatencyMode = System.Runtime.GCLatencyMode.SustainedLowLatency;
            Raylib.SetConfigFlags(ConfigFlags.Msaa4xHint | ConfigFlags.ResizableWindow |
                                  ConfigFlags.HiddenWindow | ConfigFlags.VSyncHint);
            Raylib.InitWindow(1500, 900, "MindSim 3D");
            SetWindowIcons();
            Raylib.SetExitKey(KeyboardKey.Null);
            Raylib.SetTargetFPS(60);
            fontPath = FindFont();
            FitToScreen();
            Raylib.SetWindowMinSize(MinWidth, MinHeight);
            // The window comes back where it was (see WindowPlace.cs); pictures for checking and measuring runs
            // keep the usual size and leave the kept place alone.
            keepsPlace = screenshot == null && FrameLog <= 0;
            RestorePlace();
            preferredUi = ui;
            FitPanels();
            BakeAtmosphere();
            // The dust of the Afterglow is worked out beside the supernova, not in the picture that opens the Afterglow,
            // and the room for its shapes is made now, before the window shows.
            Task.Run(WarmSky);
            PrepareSkyBatches();
            PrepareStageFade();
            // The layer in which the interface fades in is needed by the first picture of the world.
            FitLayer(ref uiLayer, Raylib.GetScreenWidth(), Raylib.GetScreenHeight());
            camera = new Camera3D(Vector3.Zero, Vector3.Zero, Vector3.UnitY, 45, CameraProjection.Perspective);
            if (screenshot == null) audio.Init();
            // The local AI starts again by itself if it was switched on the last time (never for preview images).
            if (screenshot == null) LocalAi.Start();
            keepsWorld = screenshot == null;
            ReadLivesAhead();
            giftsAllowed = screenshot == null && FrameLog <= 0;

            if (screenshot != null)
            {
                // For preview images: compute ahead for a while, then save an image.
                Lang.English = focus is not ("german" or "theses-de") && !(focus?.StartsWith("help") == true && focus.Contains("-de"));
                if (focus != null && focus.Contains("-de"))   // "afterglow-de", "thesis7-de" …: the same picture in German
                {
                    Lang.English = false;
                    focus = focus.Replace("-de", "");
                }
                if (focus is "afterglow" or "afterglow-gift" or "afterglow-tune" or "afterglow-kin" or "afterglow-words" or "afterglow-words-late" or "afterglow-rare" or "afterglow-info" or "afterglow-childhood" or "afterglow-far" or "afterglow-near" or "afterglow-old" or "farewell" or "speed" or "book" or "book-card" or "book-light" or "light" or "gallery" or "gallery-first" or "gallery-mid" or "gallery-ai" || focus != null && (focus.StartsWith("afterglow-rare") || focus.StartsWith("afterglow-wing") || focus == "afterglow-story")) speed = SpeedMax;
                if (focus == "bluescreen") Reality.AbortChance = 0.05;   // only for the preview image
                if (focus is "ai-live" or "ai-log" or "ai-only" or "ai-book" or "debug" or "gift-ai" or "ai-rest" or "ai-rest-grown" or "ai-stock" or "manner") LocalAi.Preview(focus is not ("ai-live" or "gift-ai" or "ai-rest" or "ai-stock" or "manner"));   // the kept lines count as just written
                // "music" (with MINDSIM_PREVIEW_MUSIC, a song): the world moving along; "music-window" with its window.
                if (focus?.StartsWith("music") == true && Environment.GetEnvironmentVariable("MINDSIM_PREVIEW_MUSIC") is { Length: > 0 } song)
                {
                    music.Open(song.Split(';'));
                    while (music.Loading) { Thread.Sleep(20); music.Update(); }
                    musicOpen = focus == "music-window";
                }
                for (int f = 0; f < warmup * 60; f++) Update(1 / 60f);
                // "music-listen" (with MINDSIM_LISTEN_FILE, taken for the sound of the computer) listens for ten real seconds.
                if (focus == "music-listen")
                {
                    listens = musicOpen = true;
                    for (int f = 0; f < 600; f++) { Thread.Sleep(16); Update(1 / 60f); }
                }
                if (focus != "intro") selected = bubbles.Values.FirstOrDefault(b => b.Reality.IsThis);
                // If requested, keep computing until a reality is just reporting back or sleeping, and show it.
                var rareKind = focus != null && focus.StartsWith("rare-") ? Rare.Of(focus[5..]) : null;
                Bubble? FocusBubble() => focus switch
                {
                    "feedback" => bubbles.Values.FirstOrDefault(b => !b.Returning && b.Reality.State == State.Reporting && returnFlows.Count(f => f.Sender == b) >= 5),
                    "farewell" => bubbles.Values.FirstOrDefault(b => b.Returning && !b.Bluescreen && b.ReturnT is > .71f and < .75f),
                    "bluescreen" => bubbles.Values.FirstOrDefault(b => b.Bluescreen && b.ReturnT > 0.3f),
                    "alien" => bubbles.Values.FirstOrDefault(b => !b.Returning && b.Reality.Course.Kind == PathKind.Alien && b.Reality.Phase >= 1),
                    "evening" => bubbles.Values.FirstOrDefault(b => !b.Returning && b.Reality.HasPhases && b.Reality.Phase == 4),
                    "dark" => bubbles.Values.FirstOrDefault(b => !b.Returning && b.Reality.Course.Kind == PathKind.Dark && b.Reality.Phase >= 3),
                    "figure" => bubbles.Values.FirstOrDefault(b => b.FigureAge is > 1.35f and < 2 && b.FigureFade == 1 && b.Grown >= 12),
                    "sleep" => bubbles.Values.FirstOrDefault(b => !b.Returning && b.Reality.Resting && b.Sleep > 0.95f && b.DreamLight > .85f && sleepMarks.Count(a => a.Sender == b) >= 2),
                    "setting" => bubbles.Values.FirstOrDefault(b => !b.Returning && !b.Reality.Resting && b.Reality.Setting is not (Setting.Settled or Setting.Alien) && b.Size > 0.99f),
                    // "rare-dreamer", "rare-colourless" …: a rare reality of that kind, well into its life.
                    // "fork": a small decision is open at a reality (see WingView.cs).
                    "fork" or "fork-far" => bubbles.Values.Where(b => !b.Returning && !b.Reality.IsThis && b.Reality.Fork != null && b.Size > .99f && InFront(b.Position)).MaxBy(b => b.Reality.Fork!.Until - b.Reality.SubjectiveTime),
                    _ when rareKind != null => bubbles.Values.FirstOrDefault(b => !b.Returning && b.Reality.Rarity == rareKind.Rarity && b.Size > .99f
                        && (rareKind.Rarity == Rarity.Moment ? b.Reality.Moments.Count == 1 : b.Reality.SubjectiveTime * 5 > b.Reality.Physics.Lifespan * 2) && (!b.Reality.Dreaming || b.DreamLight > .85f)),
                    _ => null,
                };
                bool bubbleFocus = focus is "figure" or "setting" or "feedback" or "farewell" or "bluescreen" or "alien" or "evening" or "dark" or "sleep" or "fork" or "fork-far" || rareKind != null;
                if (rareKind != null) mind.NextRare = rareKind.Rarity;
                // "afterglow-rare-dreamer" …: one of that kind has come home.
                if (focus != null && focus.StartsWith("afterglow-rare-") && Rare.Of(focus[15..]) is { } home)
                {
                    mind.NextRare = home.Rarity;
                    for (int f = 0; f < 240 * 60 && !mind.Archive.Any(a => a.Rarity == home.Rarity); f++) Update(1 / 60f);
                }
                // "afterglow-wing": a hand has made decisions, and their late effects have come home.
                if (focus != null && focus.StartsWith("afterglow-wing"))
                    for (int f = 0; f < 900 * 60 && PreviewWingLife() == null; f++)
                    {
                        foreach (var a in mind.Active) if (a.Fork != null) mind.Decide(a, a.LifeId % 2);
                        Update(1 / 60f);
                    }
                // "afterglow-story": every ability is awake (MADE UP), and a story that went on in another reality has come home.
                if (focus == "afterglow-story")
                {
                    mind.Able = _ => true;
                    for (int f = 0; f < 900 * 60 && PreviewStoryLife() == null; f++) Update(1 / 60f);
                }
                for (int f = 0; bubbleFocus && f < (rareKind != null ? 600 : 120) * 60 && FocusBubble() == null; f++) Update(1 / 60f);
                if (FocusBubble() is { } g) { selected = g.Returning ? null : g; focusBubble = g; zoomTarget = distance = focus is "figure" or "sleep" or "setting" || rareKind != null ? 14 : 22; camera.Target = g.Position; Update(0); }
                if (focus is "fork" or "fork-far" && FocusBubble() is { } open) PreviewFork(open, focus == "fork-far");
                // Two realities passing drawings along a quantum thread (for the picture: two to the target, one back).
                var awake = bubbles.Values.Where(b => !b.Returning && !b.Reality.Alien && b.Size > .9f).ToArray();
                // The two whose thread passes farthest from the bright Mind in the middle.
                if (focus == "trade" && awake.SelectMany(a => awake.Where(b => b != a).Select(b => new[] { a, b }))
                        .OrderByDescending(p => ((p[0].Position + p[1].Position) / 2).Length() - Vector3.Distance(p[0].Position, p[1].Position) * .4f).FirstOrDefault() is { } pair)
                {
                    quantum.Add(new(pair[0], pair[1], .5f, 0, 2, 1));
                    selected = null; focusBubble = null;
                    camera.Target = (pair[0].Position + pair[1].Position) / 2;
                    zoomTarget = distance = Vector3.Distance(pair[0].Position, pair[1].Position) * .8f + 9;
                    Update(0);
                }
                // "manner": a reality that draws in a handwriting it has from a life long gone (MADE UP for the picture).
                if (focus == "manner" && bubbles.Values.FirstOrDefault(b => !b.Returning && !b.Reality.Alien && !b.Reality.IsThis && b.Size > .99f && b.Reality.State == State.Awake) is { } hand)
                {
                    var signs = hand.Reality.Signs;
                    (signs.Soft, signs.Slant) = (.8, .4);
                    signs.Like = mind.Archive.Count > 0 ? mind.Archive[^1].Life.Reality : new Txt("Realität 3", "Reality 3");
                    hand.Reality.Premonition = null;
                    selected = hand; focusBubble = hand; camera.Target = hand.Position; Update(0);
                }
                showCard = focus == "card";
                cleanView = focus is "scene" or "infinity" or "tour" or "farewell" or "mind" or "trade";
                if (focus == "tour") showUiFade = 1;
                if (focus != null && focus.StartsWith("afterglow"))
                {
                    // "MINDSIM_PREVIEW_LIVES": a sky of so many lives, to see and to measure what a long-lived world looks like.
                    if (int.TryParse(Environment.GetEnvironmentVariable("MINDSIM_PREVIEW_LIVES"), out int lives)) mind.PreviewLives(lives);
                    OpenMemory(); memoryFade = 1; echoAge = 1.15f;
                }
                if (focus == "afterglow-childhood" && mind.Archive.Count > 0) { SelectStar(mind.Archive.Count - 1); echoAge = 1.15f; }   // the very first life
                if (focus == "afterglow-old" && mind.Archive.Count > 0) { SelectStar(mind.Archive.Count * 3 / 5); echoAge = 1.15f; }   // a life far out, seen from as near as the sky opens
                if (focus == "afterglow-far") SkyView(0);        // the whole sky
                if (focus is { } rareFocus && rareFocus.StartsWith("afterglow-rare")) { PreviewRare(rareFocus.Length > 15 ? rareFocus[15..] : null); echoAge = 1.15f; }   // a rare reality of the archive
                if (focus == "afterglow-story") { PreviewStory(); echoAge = 1.15f; }   // a story that went on in another reality (connectedness)
                if (focus is { } wingFocus && wingFocus.StartsWith("afterglow-wing")) { PreviewWing(wingFocus.EndsWith("late"), wingFocus.EndsWith("far")); echoAge = 1.15f; }   // a decision a hand made, its late effect, or the one in another reality
                if (focus == "afterglow-tune") PreviewSymphony();   // the symphony of the Mind is sounding
                if (focus == "afterglow-gift") { PreviewHeirloom(); echoAge = 1.15f; }   // a memory the Mind passed on through three lives (made up)
                if (focus is "afterglow-words" or "afterglow-words-late") PreviewWords(focus.EndsWith("late"));   // a memory of a child: its few words, or the whole line they become
                if (focus == "afterglow-kin") PreviewKin();   // the family of a handwriting shines up (made up)
                if (focus == "afterglow-near") SkyView(2.2f);    // close to the chosen star
                if (focus is "afterglow-old" or "afterglow-childhood") SkyView(1);
                if (float.TryParse(Environment.GetEnvironmentVariable("MINDSIM_PREVIEW_ZOOM"), System.Globalization.CultureInfo.InvariantCulture, out float near)) SkyView(near);
                if (focus == "afterglow-info") guideOpen = true;
                if (focus == "infinity") { selected = null; camera.Target = Vector3.Zero; distance = zoomTarget = 390; Update(0); }
                // "expanses": the infinity with all the unknown expanses, MADE UP for the picture. "expanse": the mouse over one of
                // them. "expanse-new": one of them is being born.
                if (focus is "expanses" or "expanse" or "expanse-new")
                {
                    selected = null; camera.Target = Vector3.Zero; distance = zoomTarget = 390; cleanView = true; Update(0);
                    var line = new Txt("Der Sturm kommt schneller als das Boot zurück", "The storm comes faster than the boat gets back");
                    int n = 0;
                    foreach (var e in Expanses.All)
                    {
                        var life = e.Id == "wave" ? bubbles.Values.Select(b => b.Reality).FirstOrDefault(r => !r.Alien && !r.IsThis) : null;
                        var a = book.Arise(e, life, life != null ? line : null, life != null ? 37 : 0);
                        a.Seen = !(focus == "expanse-new" && e.Id is "ember" or "twins" or "playing" or "asking");
                        if (!a.Seen && e.Id != "asking") expanseBorn[a] = viewTime - ExpanseBirth * (n++ == 0 ? .25f : n == 2 ? .45f : .65f);
                    }
                    if (focus == "expanse") expansePin = "wave";
                }
                // "expanse-flight": the camera tour flies from the infinity to an expanse that is new (MADE UP, as above).
                // "MINDSIM_PREVIEW_SECONDS": how far into the flight the picture is taken.
                // "expanse-tour": the same from the usual view; the tour goes there from its wide orbit.
                if (focus is "expanse-flight" or "expanse-tour")
                {
                    selected = null; camera.Target = Vector3.Zero; distance = zoomTarget = focus == "expanse-tour" ? 32 : 390; cleanView = true; Update(0);
                    foreach (var e in Expanses.All) book.Arise(e, null, null, 0).Seen = e.Id is not ("ember" or "listeners");
                    idle = 14;
                    float.TryParse(Environment.GetEnvironmentVariable("MINDSIM_PREVIEW_SECONDS"), System.Globalization.CultureInfo.InvariantCulture, out float seconds);
                    for (int f = 0; f < (seconds > 0 ? seconds : 17) * 60; f++)
                    {
                        Update(1 / 60f);
                        // What drawing every frame would do: an expanse in view begins to show itself.
                        foreach (var a in book.Arisen)
                            if (Expanses.Of(a.Id) is { } e && ExpanseThere(a, e) >= 1 && !a.Seen) book.Watched(a);
                    }
                    Console.WriteLine($"flight {farVisit?.Id} at {farTime:0.0} s, distance {distance:0}, remote {Remote:0}, touring {Touring}, tour time {tourTime:0.0}, unseen {book.Arisen.Count(x => !x.Seen)}");
                }
                // "sights": the round over the sights of the infinity, started by hand (expanses MADE UP, as above); "sights-ui" with the panels.
                // "MINDSIM_PREVIEW_SECONDS": how far into the round the picture is taken.
                if (focus is "sights" or "sights-ui")
                {
                    if (!IntroDone) SkipIntro();
                    selected = null; camera.Target = Vector3.Zero; distance = zoomTarget = 390; cleanView = focus == "sights"; Update(0);
                    foreach (var e in Expanses.All.Take(7)) book.Arise(e, null, null, 0).Seen = e.Id != "tide";
                    StartTour();
                    float.TryParse(Environment.GetEnvironmentVariable("MINDSIM_PREVIEW_SECONDS"), System.Globalization.CultureInfo.InvariantCulture, out float seconds);
                    var stops = new List<string>();
                    for (int f = 0; f < (seconds > 0 ? seconds : 15) * 60; f++)
                    {
                        Update(1 / 60f);
                        TendSights(1 / 60f);
                        foreach (var a in book.Arisen)
                            if (Expanses.Of(a.Id) is { } e && ExpanseThere(a, e) >= 1 && !a.Seen) book.Watched(a);
                        string at = farSight?.Arisen?.Id ?? farSight?.Kind ?? "end";
                        if (stops.LastOrDefault() != at) stops.Add(at);
                    }
                    Console.WriteLine($"sights: {string.Join(" ", stops)}; at {farTime:0.0} s, distance {distance:0}, remote {Remote:0}, touring {Touring}, caption {sightFade:0.00}, unseen {book.Arisen.Count(x => !x.Seen)}");
                }
                if (focus == "mind") { selected = null; SelectMind(1); selectedBall = null; distance = zoomTarget = 16; camera.Target = BallPos(1); Update(0); }
                if (focus == "ai-saved")
                {
                    // Only for checking: the world is kept, a new one begins, and the kept one comes back.
                    keepsWorld = true;
                    if (int.TryParse(Environment.GetEnvironmentVariable("MINDSIM_PREVIEW_LIVES"), out int many)) mind.PreviewLives(many);
                    int before = mind.Active.Count, lives = mind.Archive.Count;
                    SaveWorld();
                    FreshWorld();
                    for (int f = 0; f < 120; f++) Update(1 / 60f);
                    Console.WriteLine($"kept {before} realities and {lives} lives in the Afterglow, new world {mind.Active.Count} and {mind.Archive.Count}, " + (OpenWorld() ? $"back with {mind.Active.Count} and {mind.Archive.Count}" : "NOT read"));
                    SaveWorld();   // nothing new: the file of lives stays as it is
                    for (int f = 0; f < 240; f++) Update(1 / 60f);
                    selected = bubbles.Values.FirstOrDefault(b => b.Reality.IsThis);
                    keepsWorld = false;
                }
                help = focus?.StartsWith("help") == true;   // "help3": the fourth chapter; with "-now" only what has happened so far
                if (help && !focus!.Contains("-now")) book.ExplainsAll = true;
                if (help && focus!.Length > 4 && char.IsDigit(focus[4])) { ShowHelpChapter(focus[4] - '0'); helpTurned -= 3.4f; }
                debug = focus == "debug";
                // Only for the preview image: the sign on the button of the local AI in a given state ("ai-state-Writing").
                if (focus?.StartsWith("ai-state-") == true && Enum.TryParse<LocalAi.Step>(focus[9..], out var shown)) LocalAi.State = shown;
                // Only for the preview image: the window while the model rests on its stock, or fills it up.
                if (focus is "ai-rest" or "ai-rest-grown" or "ai-stock") LocalAi.PreviewStock(focus != "ai-stock", focus == "ai-rest-grown");
                ai = focus is "ai" or "ai-live" or "ai-only" or "ai-book" or "ai-rest" or "ai-rest-grown" or "ai-stock";
                aiBook = focus == "ai-book";
                if (help || ai || focus?.StartsWith("music") == true || focus is "theses" or "theses-de") selected = null;
                proof = focus == "proof";
                // The book of discoveries with what the warm-up found; "book-card" also shows the card of a star,
                // "book-light" that of a quiet light. "light": the sky at the height of its glow for a quiet light.
                if (focus == "light") lightAt = viewTime - 2.8f;
                if (focus is "book" or "book-card" or "book-light" or "book-empty")
                {
                    selected = null;
                    if (focus == "book-empty") { book = new Book(); scout!.Book = book; }
                    ToggleBook();
                    bookNewFrom = Math.Max(0, book.Found.Count - 3);
                    if (focus == "book-card") { bookCard = book.Found.LastOrDefault(d => d.Id.StartsWith("sym.") && d.Line != null); bookCardFade = 1; }
                    if (focus == "book-light") { bookCard = book.Found.LastOrDefault(d => Book.Stars[d.Id].Group.Rare && d.Line != null); bookCardFade = 1; }
                }
                // The gallery with what the warm-up drew: the symbol drawn most often, at its latest sheet ("gallery",
                // with one favourite), at its first ("gallery-first") or between its third and fourth ("gallery-mid").
                // MADE UP for the picture: that symbol is drawn until it has fourteen generations.
                // "gallery-ai": a thing the local AI drew, from the sketchbook of the collection in its folder (if there is one).
                if (focus is "gallery" or "gallery-first" or "gallery-mid" or "gallery-ai")
                {
                    selected = null;
                    ToggleBook();
                    bookPart = 1;
                    if (focus == "gallery-ai") LocalAi.Start();
                    if (focus == "gallery-ai" && LocalAi.Sketchbook() is { Length: > 0 } pages)
                    {
                        galleryThings = true;
                        var (thing, versions) = pages[0];
                        if (versions.Length > 1) book.ToggleFavourite(thing, versions[1].Paths, versions[1].Hand, versions[1].Copied);
                        galleryPick = "thing:" + thing; galleryLed = true; galleryAt = versions.Length - 1;
                    }
                    if (book.Leaves().OrderByDescending(l => l.Count).FirstOrDefault() is { Symbol: { } most } && focus != "gallery-ai")
                    {
                        for (int k = book.Sheets(most)[^1].Generation; k < 14 && mind.Active.Count > 0; k++) book.Draw(most, mind.Active[k % mind.Active.Count], book.Sheets(most)[^1].Line);
                        var sheets = book.Sheets(most);
                        if (focus == "gallery" && sheets.Count > 4) book.ToggleFavourite(most, sheets[4]);
                        galleryPick = most; galleryLed = true;
                        galleryAt = focus == "gallery" ? sheets.Count - 1 : focus == "gallery-first" ? 0 : MathF.Min(2.5f, sheets.Count - 1);
                    }
                }
                // The wishes: the signs to choose from ("wishes", one of them chosen), or a wish the Mind carries beside
                // wishes that came true ("wishes-carried": MADE UP for the picture from the lives that are running).
                // The constellations from memories ("memories"): three that have formed and some memories that still stand
                // alone, MADE UP for the picture from the lives that are running. "memories-new": the latest ones are new to you.
                // "asterism": the world at the height of the glow when a constellation forms.
                if (focus is "abilities" or "ability") PreviewAbilities(focus);
                if (focus is "universe" or "universe-sky" or "universe-save") PreviewUniverse(focus);
                if (focus == "asterism") asterismAt = viewTime - 2.6f;
                if (focus is "memories" or "memories-new")
                {
                    var made = new (string Id, Txt Line)[]
                    {
                        ("homecoming", new("Die beste Freundin zieht ans andere Ende der Welt", "A best friend moves halfway across the world")),
                        ("lullaby", new("Derselbe Albtraum kehrt zum dritten Mal zurück", "The same nightmare returns for the third time")),
                        ("comfort", new("Schreckt beim ersten Donner auf", "Startles at the first clap of thunder")),
                        ("spring", new("Ein langer, einsamer Winter", "A long, lonely winter")),
                        ("homecoming", new("Ein Brief kommt ungeöffnet zurück", "A letter comes back unopened")),
                        ("bread", new("Das Ersparte reicht nicht mehr für den Einkauf", "Savings no longer cover the groceries")),
                        ("comfort", new("Eine fremde Hand zieht im letzten Moment nach oben", "A stranger’s hand pulls someone up just in time")),
                        ("courage", new("Wird beim Mannschaftswählen zuletzt aufgerufen", "Is picked last for the team")),
                        ("spring", new("Die Bohne im Marmeladenglas schlägt Wurzeln", "The bean in the jam jar sprouts roots")),
                        ("homecoming", new("Ein alter Freund meldet sich nach Jahren spontan", "An old friend gets in touch out of the blue after years")),
                        ("freedom", new("Eine Nacht in der Zelle", "A night in the cell")),
                        ("summer", new("Entdeckt den Sonnenfleck auf dem Teppich", "Discovers a patch of sun on the rug")),
                        ("comfort", new("Die erste Wärme nach einer langen Regenzeit", "The first warmth after a long spell of rain")),
                        ("bread", new("Die Suppe schmeckt genau wie früher", "The soup tastes just like it used to")),
                        ("farewell", new("Ein alter Weggefährte geht", "An old companion passes away")),
                        ("summer", new("Der erste Drachen steigt über die Bäume", "A first kite soars above the trees")),
                        ("spring", new("Der einst gepflanzte Baum spendet jetzt Schatten", "A tree planted long ago now gives shade")),
                    };
                    var lives = mind.Active.Where(i => !i.Alien).ToList();
                    for (int k = 0; k < made.Length; k++)
                        book.Remember(Asterisms.Of(made[k].Id)!, lives[k * 7 % lives.Count], made[k].Line, 4 + k * 13 % 60);
                    if (focus == "memories") book.LookAtMemories();
                    selected = null;
                    ToggleBook();
                    bookPart = 3;
                    if (focus == "memories-new") memoryNewFrom = made.Length - 5;
                }
                // "wish": the world while the Mind carries a wish, at the height of the glow of one that just came true.
                if (focus == "wish") { book.Give("sea"); wishAt = viewTime - 2.6f; }
                if (focus is "wishes" or "wishes-carried")
                {
                    selected = null;
                    ToggleBook();
                    bookPart = 2;
                    if (focus == "wishes") wishPick = "sea";
                    else
                    {
                        var made = new (string Id, Txt Line, int Lives)[]
                        {
                            ("home", new("Die erste Nacht in der eigenen Wohnung", "The first night in a place of one’s own"), 41),
                            ("heard", new("Sagt das erste Wort", "Says the first word"), 17),
                            ("stars", new("Beim Blick durchs Teleskop sind die Saturnringe zu sehen", "Saturn’s rings come into focus"), 86),
                        };
                        foreach (var (wish, life) in made.Zip(mind.Active.Where(i => !i.Alien && !i.IsThis)))
                        {
                            book.Give(wish.Id);
                            for (int k = 0; k < wish.Lives; k++) book.Leave(null);
                            book.Come(life, wish.Line, 3 + wish.Lives % 40);
                        }
                        book.Give("sea");
                        for (int k = 0; k < 12; k++) book.Leave(null);
                    }
                }
                if (focus is "gift" or "gift-away" or "gift-ai") PreviewGift(focus);
                if (focus is "theses" or "theses-de") { theses = true; thesis = 4; thesisTime = 3; }
                // "thesis7" or "thesis7@5.5": thesis 7 at 5.5 seconds (for checking the pictures of the theses).
                if (focus != null && focus.StartsWith("thesis") && int.TryParse(focus[6..].Split('@')[0], out var tn))
                {
                    selected = null; theses = true; thesis = (tn - 1) % Theses.Length;
                    thesisTime = focus.Contains('@') ? float.Parse(focus.Split('@')[1], System.Globalization.CultureInfo.InvariantCulture) : 6;
                    viewTime += thesisTime;
                }
                if (theses) pageTime = thesisTime % ThesisDuration;
                SettleFades();
                for (int f = 0; f < 3; f++) { Draw(); SettleFades(); }
                Raylib.TakeScreenshot(screenshot);
                CloseAtmosphere();
                Raylib.CloseWindow();
                return;
            }

            // Resize, compile shaders and populate both swap buffers before Windows shows the client area.
            // EndDrawing also resets the frame clock after the cold start.
            Update(0);
            Draw();
            Draw();
            // Windows paints a freshly shown window white until its first picture arrives: show it fully
            // transparent and let it fade in once a few frames have been drawn.
            Raylib.SetWindowOpacity(0);
            Raylib.ClearWindowState(ConfigFlags.HiddenWindow);
            RestoreFull();
            int shownFrames = 0;
            float windowFade = 0;
            // The screen's vertical sync paces the frames. An extra 60 fps limiter would run on its own clock and
            // now and then miss a refresh, which shows as a tiny jolt in camera moves. Only if there is no vsync
            // (hundreds of frames a second) the limiter comes back, at the screen's refresh rate.
            Raylib.SetTargetFPS(0);
            double pacingStart = Raylib.GetTime();
            int frames = 0;
            while (!Raylib.WindowShouldClose() && !exitRequested)
            {
                frameWatch.Begin(LocalAi.State == LocalAi.Step.Writing);
                PrepareTextSizes();
                if (FrameLog > 0 && (IntroDone || FrameWalk) && !frameWatch.Logging)
                    frameWatch.StartLog(Path.Combine(LocalAi.Home, "frames.txt"), FrameWalk ? 3600 : FrameLog,   // a walk ends by itself
                        $"MindSim {System.Reflection.CustomAttributeExtensions.GetCustomAttribute<System.Reflection.AssemblyInformationalVersionAttribute>(System.Reflection.Assembly.GetExecutingAssembly())?.InformationalVersion.Split('+')[0]} · {Raylib.GetScreenWidth()}×{Raylib.GetScreenHeight()} · {RefreshRate()} Hz · {LocalAi.Report()}");
                if (FrameWalk && frameWatch.Logging) StepWalk();
                if (frameWatch.Logging)
                    while (LocalAi.Askeds.TryDequeue(out var turn))
                        frameWatch.Request((Environment.TickCount64 - turn.EndTick) / 1000.0, turn.PromptMs / 1000, turn.AnswerMs / 1000,
                            FormattableString.Invariant($"prompt {turn.PromptTokens} tokens new, {turn.Known} known, in {turn.PromptMs / 1000:0.0} s · answer {turn.AnswerTokens} tokens in {turn.AnswerMs / 1000:0.0} s"));
                if (frameWatch.LogDone) { frameWatch.EndLog(LocalAi.Report() + FormattableString.Invariant($" · {mind.Active.Count} realities, {mind.Active.Count(i => i.Waiting)} waiting for a text, time at {mind.Pace * 100:0} % of the speed set")); break; }
                FitPanels();
                NotePlace();
                Input();
                frameWatch.InputRead();
                Update(FrameStep());
                frameWatch.WorldMoved();
                KeepWorld();
                KeepBook(Math.Min(Raylib.GetFrameTime(), .1f));
                TendSky();
                frameWatch.Updated();
                Draw();
                if (++frames == 120)
                {
                    double average = (Raylib.GetTime() - pacingStart) / 120;
                    if (average < .004) Raylib.SetTargetFPS(RefreshRate());
                }
                if (windowFade < 1 && ++shownFrames > 3)
                {
                    windowFade = MathF.Min(1, windowFade + Math.Min(Raylib.GetFrameTime(), .05f) / .3f);
                    Raylib.SetWindowOpacity(Smooth(windowFade));
                }
            }
            KeepPlace();
            KeepMusicPlace(0, closing: true);
            if (WorldKept) SaveWorld();
            CloseBook();
            LocalAi.Close();
            system?.Dispose();
            audio.Close();
            CloseAtmosphere();
            Raylib.CloseWindow();
        }

        static string? FindFont()
        {
            string[] candidates =
            {
                @"C:\Windows\Fonts\segoeui.ttf", @"C:\Windows\Fonts\arial.ttf",
                "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", "/System/Library/Fonts/Supplemental/Arial.ttf",
            };
            return candidates.FirstOrDefault(File.Exists);
        }

        /// <summary>Only if FreeType is missing: the (softer) raylib font.</summary>
        Font FontFor(int pixel)
        {
            if (fonts.TryGetValue(pixel, out var f)) return f;
            f = fontPath != null ? Raylib.LoadFontEx(fontPath, pixel, codepoints, codepoints.Length) : Raylib.GetFontDefault();
            if (fontPath != null) Raylib.SetTextureFilter(f.Texture, TextureFilter.Point);
            fonts[pixel] = f;
            return f;
        }

        // The sizes the views ask for, most common first (world, Afterglow, book, proof, theses), then every size in
        // between: they are rasterized ahead by a quiet thread, so that the first picture of a view need not do it.
        static readonly float[] usualSizes = { 15, 13, 14, 26, 12, 25, 18, 16, 17, 14.5f, 22, 10.5f, 11, 20, 38, 30, 34 };
        float preparedUi;

        void PrepareTextSizes()
        {
            if (ui == preparedUi || fontPath == null) return;
            preparedUi = ui;
            int smallest = Pixel(10), largest = Pixel(40);
            GlyphSet.PrepareAhead(fontPath, usualSizes.Select(Pixel).Concat(Enumerable.Range(smallest, largest - smallest + 1)).Distinct().ToArray(), codepoints);
        }

        GlyphSet? GlyphSetFor(int pixel)
        {
            if (!glyphSets.TryGetValue(pixel, out var s))
            {
                s = fontPath != null ? GlyphSet.Load(fontPath, pixel, codepoints) : null;
                glyphSets[pixel] = s;
            }
            return s;
        }

        // A mark that grows (the z of a sleeping reality) passes through a new text size every few pictures.
        // Only its own letter is prepared for those sizes, not the whole alphabet, so that it costs nothing.
        static readonly int[] sleepLetter = { 'z' };
        readonly Dictionary<int, GlyphSet?> sleepLetters = new();

        GlyphSet? SleepLetterFor(int pixel)
        {
            if (glyphSets.TryGetValue(pixel, out var whole) && whole != null) return whole;
            if (!sleepLetters.TryGetValue(pixel, out var s))
            {
                s = fontPath != null ? GlyphSet.Load(fontPath, pixel, sleepLetter) : null;
                sleepLetters[pixel] = s;
            }
            return s;
        }

        /// <summary>
        /// Window and interface fitted to the screen. The base size follows the Windows display scaling
        /// (e.g. 125 % or 150 %), the font starts out two steps larger.
        /// </summary>
        void FitToScreen()
        {
            int m = Raylib.GetCurrentMonitor();
            int mw = Raylib.GetMonitorWidth(m), mh = Raylib.GetMonitorHeight(m);
            float dpi = Math.Clamp(Raylib.GetWindowScaleDPI().X, 1f, 3f);
            float baseScale = mw > 0 && mh > 0 ? Math.Max(1f, Math.Min(dpi, Math.Min(mw * 0.92f / 1400f, mh * 0.88f / 800f))) : dpi;
            ui = baseScale + 2 * FontStep;
            if (mw > 0 && mh > 0)
            {
                int w = (int)Math.Min(1500 * ui, mw * 0.92f), h = (int)Math.Min(900 * ui, mh * 0.88f);
                // The panels need at least about 1100 × 640 points.
                ui = Math.Max(1f, Math.Min(ui, Math.Min(w / 1100f, h / 640f)));
                Raylib.SetWindowSize(w, h);
                Raylib.SetWindowPosition((mw - w) / 2, (mh - h) / 2);
            }
            if (float.TryParse(Environment.GetEnvironmentVariable("MINDSIM_SCALE"), System.Globalization.CultureInfo.InvariantCulture, out var s)) ui = Math.Clamp(s, 0.6f, 3f);
        }

        // Keep the list, chart and controls reachable after resizing.
        float preferredUi;
        void FitPanels()
        {
            float limit = Math.Min(Raylib.GetScreenWidth() / 1100f, Raylib.GetScreenHeight() / 710f);
            ui = Math.Clamp(preferredUi, .6f, MathF.Max(.6f, limit));
        }

        // ---------------------------------------------------------------- Input

        void Input()
        {
            DebugKey();
            TakeDroppedSongs();
            if (Raylib.GetMouseDelta() != Vector2.Zero || Raylib.GetMouseWheelMove() != 0 || Raylib.IsMouseButtonPressed(MouseButton.Left) || Raylib.IsMouseButtonPressed(MouseButton.Right))
            {
                // Back after a long while with nobody at the mouse: the Mind tells what happened meanwhile (see MorningGift.cs).
                GiftActivity(Raylib.GetTime() - lastActivity);
                lastActivity = Raylib.GetTime();
            }
            // Hover delays auto-start but leaves an active camera path untouched.
            if (!Touring && !manualTour && Raylib.GetMouseDelta() != Vector2.Zero) idle = 0;
            if (inMemory) { MemoryInput(); return; }
            if (memoryFade > 0) return;   // Afterglow is still fading out
            // Two quiet keys for the desktop: Esc closes what is open (or the app), Tab hides or shows the panels.
            if (Raylib.IsKeyPressed(KeyboardKey.Escape))
            {
                if (giftOpen) giftOpen = false;
                else if (bookOpen) bookOpen = false;
                else if (theses) theses = false;
                else if (proof) proof = false;
                else if (help) help = false;
                else if (ai) ai = false;
                else if (musicOpen) musicOpen = false;
                else if (cleanView) cleanView = false;
                else exitRequested = true;
                return;
            }
            if (Raylib.IsKeyPressed(KeyboardKey.Tab) && !theses && !proof && !bookOpen) cleanView = !cleanView;
            if (Raylib.IsMouseButtonPressed(MouseButton.Left) || Raylib.IsMouseButtonPressed(MouseButton.Right))
            {
                clickStart = Raylib.GetMousePosition();
                pressStart = Mouse;
                pressOnUi = proof || theses || bookOpen || giftOpen || ((help || ai) && !cleanView) || uiAreas.Any(f => Raylib.CheckCollisionPointRec(Mouse, f));
                giftOnPress = giftOpen;
                draggingCamera = !pressOnUi;
                if (draggingCamera) InterruptTour();
                else if (!Touring) idle = 0;
                proofOnPress = proof;
            }
            // End the gesture on release, including a click that skips the intro.
            if (draggingCamera && Raylib.IsMouseButtonReleased(MouseButton.Left) && Vector2.Distance(clickStart, Raylib.GetMousePosition()) < 5 && IntroDone) Pick();
            draggingCamera &= Raylib.IsMouseButtonDown(MouseButton.Left) || Raylib.IsMouseButtonDown(MouseButton.Right);
            if (draggingCamera)
            {
                var d = Raylib.GetMouseDelta();
                yawGoal -= d.X * 0.005f; // The scene follows the mouse (and the finger in the web version).
                pitchGoal = Math.Clamp(pitchGoal + d.Y * 0.005f, -1.3f, 1.3f);
            }
            // The mouse wheel scrolls the list of realities when the mouse is over it, otherwise it zooms.
            float wheel = giftOpen || bookOpen || ((help || ai) && !cleanView) || musicOpen && !cleanView && Raylib.CheckCollisionPointRec(Mouse, MusicFrame) ? 0 : Raylib.GetMouseWheelMove();
            if (!proof && !theses && !cleanView && Raylib.CheckCollisionPointRec(Mouse, listArea)) listScroll -= wheel * 40;
            else if (!proof && !theses && wheel != 0) { InterruptTour(); zoomTarget = Math.Clamp(zoomTarget * MathF.Pow(.9f, wheel), 6, 430); zoomByHand = true; }
            // A click during the supernova skips it.
            if (!IntroDone && Raylib.IsMouseButtonReleased(MouseButton.Left)) SkipIntro();
        }

        /// <summary>You practise along: your mind interacts with the selected mind, otherwise a random one that is already there.</summary>
        void Interact()
        {
            var present = Enumerable.Range(1, community.Balls.Count - 1).Where(i => community.Balls[i].Present).ToList();
            int target = selectedBall is int g && g > 0 && community.Balls[g].Present ? g : present.Count > 0 ? present[r.Next(present.Count)] : -1;
            if (target < 0 || !community.Balls[0].Present) return;
            StartFlight(community.Interact(community.Balls[0], community.Balls[target]));
            scout?.Note("mind.you");
        }


        void SelectReality(Bubble? bubble)
        {
            // A reality picked in a panel leaves a running tour alone (a click into the scene has already ended it).
            if (bubble != null && bubble != selected) audio.Signature(bubble.Reality.Voice,Place(bubble.Position).Pan,true);
            selected = bubble;
            selectedBall = null;
            if (bubble != null) { focusBubble = bubble; focusBall = null; focusFar = null; }
            if (bubble != null && zoomTarget >= 95) { zoomTarget = 26; zoomByHand = false; }
        }

        /// <summary>A click on a mind centres the camera on it, so dragging turns around it; from far away the camera comes closer.</summary>
        void SelectMind(int i)
        {
            // The panel shows one thing at a time: a reality that was selected makes way for the mind.
            selected = null;
            selectedBall = focusBall = i; focusBubble = null; focusFar = null;
            if (i > 0 && zoomTarget >= 95) { zoomTarget = 30; zoomByHand = false; }
        }

        float MainRadius => MindScale * (2 + MathF.Sin(viewTime * 1.3f) * .08f + mindPulse * .35f) * (1 + mBass * .08f + mKick * (.04f + .09f * mDance));

        // A single depth comparison for hover and click, including the Mind.
        (Bubble? Bubble, int? Mind) PickAt(Ray ray)
        {
            float nearest = float.PositiveInfinity;
            Bubble? bubble = null;
            int? mindIndex = null;
            foreach (var b in bubbles.Values)
            {
                if (b.Returning || b.Size <= .01f) continue;
                var hit = Raylib.GetRayCollisionSphere(ray, b.Position, Bubble.Radius * b.Size);
                if (!hit.Hit || hit.Distance >= nearest) continue;
                nearest = hit.Distance;
                bubble = b;
            }
            for (int i = 0; i < ballPlace.Length; i++)
            {
                if (!community.Balls[i].Present) continue;
                var hit = Raylib.GetRayCollisionSphere(ray, BallPos(i), i == 0 ? MainRadius : 2.6f);
                if (!hit.Hit || hit.Distance >= nearest) continue;
                nearest = hit.Distance;
                bubble = null;
                mindIndex = i;
            }
            return (bubble, mindIndex);
        }

        void Pick()
        {
            var (bubble, ball) = PickAt(Raylib.GetScreenToWorldRay(Raylib.GetMousePosition(), camera));
            if (ball is int i && i != selectedBall) SelectMind(i);
            else SelectReality(bubble == selected ? null : bubble);
        }

        Vector3 BallPos(int i) => ballPlace[i] + wobble[i] + Vector3.UnitY * ballDance[i];

        void StartFlight(Interaction s)
        {
            int sender = community.Balls.IndexOf(s.Sender), target = community.Balls.IndexOf(s.Target);
            // A failed attempt flies past the target.
            var deflection = s.Hit ? Vector3.Zero : Vector3.Normalize(new Vector3(Rnd(-1, 1), Rnd(-1, 1), Rnd(-1, 1))) * Rnd(6, 11);
            float duration = Vector3.Distance(ballPlace[sender], ballPlace[target]) / 22f;
            flights.Add(new(s, sender, target, deflection, 0, duration));
            var (_, pan) = Place(ballPlace[sender]);
            audio.Play(Sfx.Whoosh, sender == 0 || target == 0 ? 1 : 0.6f, pan, 0.9f + 0.2f * (float)s.Strength / 2);
        }

        /// <summary>The minds in the distance buzz around slowly: wide, leisurely orbits with small loops.</summary>
        void MoveLightBalls(float dt)
        {
            float t = viewTime;
            for (int i = 1; i < ballPlace.Length; i++)
            {
                ballAngle[i] += dt * ballDrift[i];
                float d = ballDistance[i] + MathF.Sin(t * 0.07f + i * 1.3f) * 5;
                float y = ballHeight[i] + MathF.Sin(t * 0.05f + i * 2.1f) * 5;
                var loop = new Vector3(MathF.Sin(t * 0.23f + i), MathF.Sin(t * 0.19f + i * 2) * 0.6f, MathF.Cos(t * 0.21f + i)) * 1.6f;
                var place = new Vector3(MathF.Cos(ballAngle[i]) * d, y, MathF.Sin(ballAngle[i]) * d) + loop;
                // Before and during its arrival the mind comes in from far away along its direction.
                float far = 1 + 4.5f * MathF.Pow(1 - ballArrival[i], 2);
                ballPlace[i] = place * far;
                // Its realities come out a few seconds after the arrival.
                ballMoons[i].Update(dt, community.Balls[i].Skill, ballArrival[i] >= 1 && introTime - ballArrivalAt[i] > 7);
            }
        }

        void UpdateLightBalls(float dt)
        {
            UpdateArrivals(dt);
            MoveLightBalls(dt);
            // Windows only, local AI at a share of 100 %: the minds practise at the pace at which the realities
            // really live (they wait for their texts), and a young collection, which has little to tell yet, lets
            // them practise more slowly still. So the practice does not run ahead of everything else.
            double pace = LocalAi.Sole ? mind.Pace * mind.Flow * Math.Sqrt(LocalAi.Growth) : 1;
            var fresh = community.Practise(Rate * dt * 1.8 * pace);
            if (fresh != null) StartFlight(fresh);

            for (int k = flights.Count - 1; k >= 0; k--)
            {
                var f = flights[k];
                f.T += dt / f.Duration;
                if (f.T >= 1)
                {
                    community.Arrive(f.Interaction);
                    DiscoverInteraction(f.Interaction);
                    if (f.Interaction.Hit)
                    {
                        if (viewTime >= duetStart + 32 && Math.Abs(f.Interaction.Strength - 1) < .19)
                        {
                            (duetStart,duetA,duetB) = (viewTime,f.Sender,f.Target);
                            int Voice(int i) => i == 0 ? 42 : ballMoons[i].Favourite + 5 * i;
                            audio.Duet(Voice(duetA), Place(BallPos(duetA)).Pan,
                                       Voice(duetB), Place(BallPos(duetB)).Pan);
                        }
                        // Hit: the light ball wobbles, gently or violently depending on the force, and lights up briefly.
                        var direction = Vector3.Normalize(ballPlace[f.Target] - ballPlace[f.Sender] + new Vector3(0.01f, 0, 0));
                        wobbleVelocity[f.Target] += direction * (float)f.Interaction.Strength * 6f;
                        ballFlash[f.Target] = 1;
                        if (f.Target == 0) mindPulse = MathF.Max(mindPulse, 0.6f * (float)f.Interaction.Strength);
                        var (_, pan) = Place(ballPlace[f.Target]);
                        audio.Play(Sfx.Touch, MathF.Min(1, 0.4f + 0.4f * (float)f.Interaction.Strength) * (f.Sender == 0 || f.Target == 0 ? 1 : 0.6f), pan, 1.25f - 0.25f * MathF.Min(2, (float)f.Interaction.Strength));
                    }
                    flights.RemoveAt(k);
                }
                else flights[k] = f;
            }

            mind.Practice = community.AverageSkill;
            for (int i = 0; i < wobble.Length; i++)
            {
                // Damped spring: after the interaction the light ball swings back to its place.
                wobbleVelocity[i] += (-wobble[i] * 12f - wobbleVelocity[i] * 2.5f) * dt;
                wobble[i] += wobbleVelocity[i] * dt;
                ballFlash[i] = MathF.Max(0, ballFlash[i] - dt * 1.2f);
            }
        }

        // ---------------------------------------------------------------- Update

        // Use the same clock as the travelling wave, even at high simulation speed.
        void QuantumNote(Bubble b, float pitch, float strength)
        {
            var (volume, pan) = Place(b.Position, b);
            audio.Play(Sfx.Echo, strength * (.48f + .46f * volume), pan, pitch);
        }

        void Update(float dt)
        {
            audio.StepSignature(dt);
            UpdateMusic(dt);
            if (inMemory || memoryFade > 0)
            {
                if (!stillSky) { skyTime += dt; echoAge += dt; }
                AdvanceMemories(dt);
                audio.Update();
                return;
            }
            viewTime += dt;
            UpdateIntro(dt);
            UpdateTour(dt);
            float wideView=Ramp((tourTime-48)/6)*Ramp((68-tourTime)/5);
            wideBlend=float.Lerp(wideBlend,wideView,1-MathF.Exp(-3*dt));
            LookBack=wideBlend*Ramp((Remote-96)/42);
            if (IntroDone)
            {
                // Zoom glides in proportion (logarithmically), so a long way out to the infinity feels as calm as a small step.
                // The wheel zooms at once and slows down softly; the buttons glide in and out.
                float logDistance = MathF.Log(distance);
                if (zoomByHand)
                {
                    float before = logDistance;
                    logDistance += (MathF.Log(zoomTarget) - logDistance) * (1 - MathF.Exp(-8 * dt));
                    if (dt > 0) zoomSpeed = (logDistance - before) / dt;
                }
                else Glide(ref logDistance, ref zoomSpeed, MathF.Log(zoomTarget), 6f, dt);
                distance = MathF.Exp(logDistance);
            }
            else zoomSpeed = 0;
            // The rotation sticks to the mouse while dragging and keeps turning a little after letting go, coming to rest softly.
            if (draggingCamera)
            {
                if (dt > 0)
                {
                    float catchUp = 1 - MathF.Exp(-25 * dt);
                    yawSpeed += ((yawGoal - yaw) / dt - yawSpeed) * catchUp;
                    pitchSpeed += ((pitchGoal - pitch) / dt - pitchSpeed) * catchUp;
                }
            }
            else
            {
                yawGoal += yawSpeed * dt;
                pitchGoal = Math.Clamp(pitchGoal + pitchSpeed * dt, -1.3f, 1.3f);
                if (MathF.Abs(pitchGoal) >= 1.3f) pitchSpeed = 0;
                float settle = MathF.Exp(-6 * dt);
                yawSpeed *= settle; pitchSpeed *= settle;
            }
            yaw = yawGoal; pitch = pitchGoal;
            if (theses && IntroDone) UpdateTheses(dt);
            // The world runs on under every view that lies over it (the theses, the proof, the book).
            mind.Compute(Rate * dt, speed / SpeedDefault); scout?.Look();
            // New realities appear at the pace of the speed, until an equilibrium of about ten is reached.
            if (!paused) mind.Spawn(dt * speed / Mind.BirthPace);
            mindPulse = MathF.Max(0, mindPulse - dt);

            UpdateLightBalls(dt);

            // Sparks from the realities: good events golden, bad ones red.
            while (mind.Log.Count > readCount) Happening(mind.Log[readCount++]);
            if (readCount > 150) { mind.Log.RemoveRange(0, 50); readCount -= 50; }

            UpdateResonance();
            for (int j=0;j<ballSelection.Length;j++)
                ballSelection[j] = Approach(ballSelection[j],j==selectedBall,dt/.36f);
            foreach (var b in bubbles.Values.ToList()) UpdateBubble(b, dt);

            // The camera follows after everything has moved, so a followed reality sits still on the screen even when frame times vary.
            // A selected reality or mind is the exact centre of rotation.
            if (focusBubble != null && !bubbles.ContainsKey(focusBubble.Reality)) focusBubble = null;
            var target = Touring ? TourTarget() : (focusBubble != null ? focusBubble.Position - focusBubble.Dance : (Vector3?)null) ?? (focusBall is int gb ? BallPos(gb) - Vector3.UnitY * ballDance[gb] : focusFar ?? Vector3.Zero);
            var focusPoint = camera.Target;
            Glide(ref focusPoint, ref targetSpeed, target, 3.2f, dt);
            camera.Target = focusPoint;
            camera.Position = camera.Target + new Vector3(MathF.Cos(pitch) * MathF.Sin(yaw), MathF.Sin(pitch), MathF.Cos(pitch) * MathF.Cos(yaw)) * distance;

            for (int k = sparks.Count - 1; k >= 0; k--)
                if (viewTime - sparks[k].Start >= sparks[k].Duration) sparks.RemoveAt(k);
            for (int k = pulses.Count - 1; k >= 0; k--)
            {
                var p = pulses[k]; p.T += dt * 2.2f;
                if (p.T >= 1) pulses.RemoveAt(k); else pulses[k] = p;
            }
            for (int k = quantum.Count - 1; k >= 0; k--)
            {
                var q = quantum[k];
                if (theses || audio.Muted) q.Reply = 0;
                else if (q.T == 0 && q.Tint == null && viewTime >= nextQuantum && audio.Loaded(Sfx.Echo))
                {
                    bool rising = q.Sender.Reality.Physics.Hue < q.Target.Reality.Physics.Hue;
                    QuantumNote(q.Sender, rising ? 1 : 1.5f, 1);
                    q.Reply = rising ? 1.5f : 1;
                    nextQuantum = viewTime + 4.2f;
                }
                q.T += dt * (q.Tint != null ? .3f : .5f);
                if (q.T >= 1)
                {
                    if (q.Reply > 0) QuantumNote(q.Target, q.Reply, .83f);
                    // What arrived shows at once: the points of the target gather as the thing it now draws more clearly.
                    if (q.Gift is { Length: > 0 } gift && q.Target.Reality.State == State.Awake && !q.Target.Returning)
                    { q.Target.Figure = gift; q.Target.FigureAge = 0; q.Target.FigureFade = 1; }
                    quantum.RemoveAt(k);
                }
                else quantum[k] = q;
            }
            // Feedback stream: when a light point reaches the mind, it lights up very slightly; each point sounds a soft piano note.
            for (int k = returnFlows.Count - 1; k >= 0; k--)
            {
                var f = returnFlows[k]; f.T += dt / f.Duration;
                if (f.T >= 1 || !bubbles.ContainsKey(f.Sender.Reality))
                {
                    if (f.T >= 1)
                    {
                        mindPulse = MathF.Max(mindPulse, 0.22f);
                        FeedbackNote(f.Sender, f.Sender.NoteStep++);
                    }
                    returnFlows.RemoveAt(k);
                }
                else returnFlows[k] = f;
            }
            for (int k = sleepMarks.Count - 1; k >= 0; k--)
            {
                var a = sleepMarks[k]; a.T += dt / 3.4f;
                if (a.T >= 1 || !bubbles.ContainsKey(a.Sender.Reality)) sleepMarks.RemoveAt(k); else sleepMarks[k] = a;
            }
            UpdateDetails(dt);
        }

        int readCount;

        void Happening(Entry e)
        {
            if (!bubbles.TryGetValue(e.Source, out var b) || e.Kind is not (Kind.Good or Kind.Bad)) return;
            if (b.Returning) return;
            RememberSimilarity(b, e);
            EventDetails(b, e);
            EmitSparks(b, e.Kind == Kind.Good);
        }

        void UpdateBubble(Bubble b, float dt)
        {
            var i = b.Reality;

            b.Selection = Approach(b.Selection,b==selected,dt/.36f);
            UpdateFigure(b, dt);
            if (b.Bluescreen)
            {
                // Blue screen: everything freezes (the particles no longer move), the bubble turns blue,
                // in the end it collapses like an old screen being switched off. No light travels to the mind.
                float before = b.ReturnT;
                b.ReturnT += dt / 3.6f;
                if (before < 0.75f && b.ReturnT >= 0.75f) PlayAt(Sfx.PowerOff, b.Position);
                b.Size = b.ReturnT < 0.75f ? 1 : MathF.Max(0, 1 - Smooth((b.ReturnT - 0.75f) / 0.25f));
                if (b.ReturnT >= 1) bubbles.Remove(i);
                return;
            }

            if (b.Returning)
            {
                // Farewell: the bubble contracts glowing, its particles swirl to the center,
                // then the result travels to the mind as a ball of light.
                b.ReturnT += dt / 3.2f;
                b.Size = 1 - Ramp((b.ReturnT-.31f)/.21f);
                mindPulse = MathF.Max(mindPulse,1.2f*Ramp((b.ReturnT-.87f)/.13f));
                if (b.ReturnT >= 1)
                {
                    bubbles.Remove(i); mindPulse = 1.2f;
                    mindWaves.Add((0, Raylib.ColorFromHSV(i.Physics.Hue,.4f,1)));
                    audio.Play(Sfx.Arrive, 1, 0, i.IsThis ? 1 : StepOf(i) >= 1.4f ? StepOf(i) / 2 : StepOf(i));
                }
                return;
            }

            b.Size = MathF.Min(1, b.Size + dt * 0.7f);
            b.Pulse = MathF.Max(0, b.Pulse - dt * 3);
            WatchBubble(b, dt);
            bool resting = i.Resting || i.Dreaming;   // a rare reality that only dreams never wakes
            b.Sleep = resting ? MathF.Min(1, b.Sleep + dt * 0.6f) : MathF.Max(0, b.Sleep - dt * 1.5f);

            UpdateDream(b, dt);
            // The orbit only moves with the subjective time of the reality. While it sleeps, it stands still.
            float targetAngle = b.Phase + i.SubjectiveTime * 0.09f;
            b.Angle += (targetAngle - b.Angle) * MathF.Min(1, dt * 1.5f);
            var p = new Vector3(MathF.Cos(b.Angle) * b.OrbitRadius, 0, MathF.Sin(b.Angle) * b.OrbitRadius);
            p = Vector3.Transform(p, Quaternion.CreateFromAxisAngle(Vector3.UnitX, b.Tilt) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, b.Node));
            var dance = DanceOf(b, p, dt);
            b.Position = p + dance;
            // Presentation follows the returning light. The model keeps its own clock.
            if (b.Rebirth >= 0)
            {
                b.Rebirth += dt;
                float u = Smooth(Math.Clamp((b.Rebirth-3.1f)/3,0,1));
                b.Position = Vector3.Lerp(wobble[0],p,u) + dance*u;
                b.Size = MathF.Min(b.Size, .24f + .76f*u);
                if (b.Rebirth >= 7) { b.Rebirth = -1; b.Heirloom = null; }
            }

            // Light: when falling asleep it slowly sinks, during sleep it breathes calmly. In night mode it dims quickly but softly.
            float targetLight = i.NightMode > 0 ? 0.12f
                            : resting ? 0.3f + 0.07f * Breath(b)
                            : i.State == State.Reporting ? 0.7f : 1f;
            b.Light += (targetLight - b.Light) * MathF.Min(1, dt * (i.NightMode > 0 ? 4 : 0.8f));

            // Shortly before falling asleep: the feedback flows as a stream of small light points to the mind.
            if (b.StreamRest > 0 && Rate > 0)
            {
                b.StreamRest -= dt;
                b.StreamTimer += dt * 9f;
                var color = Raylib.ColorFromHSV(i.Physics.Hue, 0.35f, 1f);
                while (b.StreamTimer >= 1)
                {
                    b.StreamTimer -= 1;
                    returnFlows.Add(new(b, 0, Rnd(1.2f, 1.6f), Rnd(0, MathF.Tau), color));
                }
            }

            if (resting)
            {
                // Resting: the reality pauses and interacts with nothing. Its particles lie down in a
                // hollow at the bottom of the bubble and rise and fall with the calm breath.
                // They glide there with their speed: a moving particle slows down softly instead of stopping at once.
                float breath = Breath(b), steer = MathF.Min(1, dt * 2.5f);
                for (int k = 0; k < b.Particles.Length; k++)
                {
                    // A very gentle sway ("Wabern") so the sleeping particles are never completely still.
                    var target = b.RestPlace[k] + new Vector3(MathF.Sin(viewTime * 0.55f + k * 1.7f) * 0.05f,
                        breath * 0.05f + MathF.Sin(viewTime * 0.8f + k) * 0.035f, MathF.Sin(viewTime * 0.47f + k * 2.3f) * 0.05f);
                    b.Velocity[k] += ((target - b.Particles[k]) * 0.9f - b.Velocity[k]) * steer;
                    b.Particles[k] += b.Velocity[k] * dt;
                }
                // Now and then a small "z" rises.
                b.MarkTimer -= dt;
                if (b.MarkTimer <= 0 && b.Sleep > 0.5f)
                {
                    b.MarkTimer = Rnd(0.9f, 1.4f);
                    sleepMarks.Add(new(b, new Vector3(Rnd(-0.5f, 0.5f), 0, Rnd(-0.5f, 0.5f)), 0));
                }
                return;
            }

            // Particles in the bubble obey the fixed laws of exactly this reality.
            var ph = i.Physics;
            float g = (float)ph.Gravity * 0.12f * (1 - b.Sleep), c = (float)ph.LightSpeed * 1.4f, el = (float)ph.Elasticity;
            float inner = Bubble.Radius * 0.85f;
            ParticleForces(b, dt);
            for (int k = 0; k < b.Particles.Length; k++)
            {
                var v = b.Velocity[k];
                v.Y -= g * dt;
                if (v.Length() > c) v = Vector3.Normalize(v) * c;
                // Nudge slow particles back into motion: a soft push over a few frames (not one jolt), just after waking up even softer.
                if (v.Length() < 0.2f) v += new Vector3(Rnd(-1, 1), Rnd(0, 2), Rnd(-1, 1)) * (3 * dt * (1 - b.Sleep));
                var pos = b.Particles[k] + v * dt;
                if (pos.Length() > inner)
                {
                    var n = Vector3.Normalize(pos);
                    v = (v - 2 * Vector3.Dot(v, n) * n) * el;
                    pos = n * inner;
                }
                b.Particles[k] = pos; b.Velocity[k] = v;
            }
        }

        // ---------------------------------------------------------------- Drawing

        static Color MindsetColor(double m)
        {
            var neutral = new Vector3(150, 150, 175);
            var target = m >= 0 ? new Vector3(255, 205, 70) : new Vector3(220, 50, 60);
            var v = Vector3.Lerp(neutral, target, (float)Math.Abs(m));
            return new Color((int)v.X, (int)v.Y, (int)v.Z, 255);
        }

        static Color Mix(Color a, Color b, float t) =>
            new((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t), (byte)(a.A + (b.A - a.A) * t));
        static Color Alpha(Color c, float a) => new(c.R, c.G, c.B, (byte)Math.Clamp(a * 255, 0, 255));
        static Color Brighten(Color c, float f) => new((byte)Math.Min(255, c.R * f), (byte)Math.Min(255, c.G * f), (byte)Math.Min(255, c.B * f), c.A);

        void Draw()
        {
            Raylib.BeginDrawing();
            Raylib.ClearBackground(new Color(4, 5, 14, 255));
            DrawSky();
            frameWatch.Lap("sky");
            StepMemoryFades(MathF.Min(Raylib.GetFrameTime(), .1f));
            if (inMemory && memoryFade >= 1)
            {
                DrawMemory();
                (uiAreas, uiAreasNew) = (uiAreasNew, uiAreas);
                DrawDebug();
                frameWatch.Lap("the rest");
                frameWatch.Presenting();
                Raylib.EndDrawing();
                return;
            }
            StepFades(MathF.Min(Raylib.GetFrameTime(), .1f));
            // Once the theses cover everything, the world below needs no drawing.
            if (!IntroDone || thesesFade < 1) DrawWorld();
            DrawOverlay();
        }

        void DrawWorld()
        {
            Raylib.BeginMode3D(camera);

            DrawStars();
            frameWatch.Lap("stars");
            DrawInfinity();
            frameWatch.Lap("infinity");
            DrawMind();
            frameWatch.Lap("the Mind");
            DrawLightBalls();
            frameWatch.Lap("minds in the distance");
            DrawSupernova();
            DrawMusic3D();

            foreach (var b in bubbles.Values)
            {
                if (b.Size <= 0.01f) continue;
                // Life thread: the mind computes this reality.
                // With a blue screen it is torn.
                if (!b.Bluescreen)
                    Raylib.DrawLine3D(wobble[0], b.Position, Alpha(Raylib.ColorFromHSV(b.Reality.Physics.Hue, 0.4f, 0.9f), (0.18f + b.Light * 0.15f + .34f*heartbeat)*(b.Returning ? b.Size : 1)*(1-.83f*LookBack)));
            }

            frameWatch.Lap("life threads");
            // The particles of all realities, gathered with one camera basis and drawn together.
            var front = Vector3.Normalize(camera.Position - camera.Target);
            var right = Vector3.Normalize(Vector3.Cross(camera.Up, front));
            var up = Vector3.Cross(front, right);
            foreach (var b in bubbles.Values)
                if (b.Size > .01f) DrawParticles(b, front, right, up);
            frameWatch.Lap("particles");
            GatherSparks(front);
            DrawParticleLights();
            frameWatch.Lap("lights of the particles");
            DrawDetails3D();
            frameWatch.Lap("details in the realities");

            foreach (var p in pulses)
            {
                if (p.Target.Returning) continue;
                Raylib.DrawSphereEx(Vector3.Lerp(Vector3.Zero, p.Target.Position, p.T), 0.12f, 6, 6, new Color(220, 235, 255, 230));
            }

            // Feedback stream before falling asleep: light points in the color of the reality, with a short tail.
            foreach (var f in returnFlows)
            {
                if (f.Sender.Returning) continue;
                var pos = ReturnFlowPlace(f, f.T);
                float visible = MathF.Min(1, MathF.Min(f.T * 8, (1 - f.T) * 6));
                Raylib.DrawLine3D(ReturnFlowPlace(f, f.T - 0.05f), pos, Alpha(f.Color, 0.25f * visible));
                Raylib.DrawSphereEx(pos, 0.06f, 6, 6, Alpha(f.Color, 0.65f * visible));
            }
            Rlgl.DisableDepthMask();
            Raylib.BeginBlendMode(BlendMode.Additive);
            foreach (var f in returnFlows)
                if (!f.Sender.Returning)
                    Raylib.DrawSphereEx(ReturnFlowPlace(f, f.T), 0.13f, 6, 6, Alpha(f.Color, 0.08f * MathF.Min(1, MathF.Min(f.T * 8, (1 - f.T) * 6))));
            Raylib.EndBlendMode();
            DepthMaskOn();

            // Completed lives return along a colored arc. An abort has no result.
            Rlgl.DisableDepthMask();
            Raylib.BeginBlendMode(BlendMode.Additive);
            DrawKinship();
            foreach (var b in bubbles.Values)
                if (b.Returning && !b.Bluescreen) DrawHomecoming(b);
            Raylib.EndBlendMode();
            DepthMaskOn();

            // A fading thread must not write an invisible line into the depth buffer.
            Rlgl.DisableDepthMask();
            foreach (var q in quantum)
            {
                float fade = Ramp(MathF.Min(q.T / .12f, (1 - q.T) / .3f));
                Vector3 a = q.Sender.Position, z = q.Target.Position;
                var cross = Vector3.Normalize(Vector3.Cross(z - a, Vector3.UnitY) + new Vector3(0.001f, 0, 0));
                Vector3 old = a;
                bool calm = q.Tint != null;
                Vector3 Along(float u) => Vector3.Lerp(a, z, u) + cross * MathF.Sin(u * (calm ? 9 : 30) - viewTime * (calm ? 2.4f : 10)) * (calm ? .5f : .35f) * MathF.Sin(u * MathF.PI)
                                        + Vector3.UnitY * MathF.Sin(u * MathF.PI) * 2.5f;
                // Drawings that pass along the thread: warm points of light, to the target and back to the sender.
                for (int g = 0; g < q.Forth + q.Back; g++)
                {
                    bool back = g >= q.Forth;
                    float u = q.T * 1.15f - (back ? g - q.Forth : g) * .07f - (back ? .12f : 0);
                    if (u is <= 0 or >= 1) continue;
                    var gold = new Color(255, 214, 140, (int)(200 * fade * MathF.Sin(u * MathF.PI)));
                    trades.Add((Along(back ? 1 - u : u), gold));
                }
                for (int s = 1; s <= 40; s++)
                {
                    float u = s / 40f;
                    var fresh = Along(u);
                    float bright = MathF.Max(0, 1 - MathF.Abs(u - q.T) * 4);
                    Raylib.DrawLine3D(old, fresh, q.Tint is { } tint ? Alpha(tint, (.12f + .62f * bright) * fade) : new Color(80, 240, 255, (int)((40 + 215 * bright) * fade)));
                    old = fresh;
                }
            }

            if (quantum.Count > 0) Rlgl.DrawRenderBatchActive();
            if (trades.Count > 0)
            {
                Raylib.BeginBlendMode(BlendMode.Additive);
                foreach (var (at, gold) in trades) { SoftDot(at, .85f, gold); Disc(at, .2f, gold); }
                Raylib.EndBlendMode();
                trades.Clear();
            }
            DepthMaskOn();

            frameWatch.Lap("flows, homecomings, threads");
            DrawAccents();
            frameWatch.Lap("accents");
            // Transparent shells last.
            Rlgl.DisableDepthMask();
            foreach (var b in bubbles.Values.OrderByDescending(b => Vector3.Distance(camera.Position, b.Position)))
            {
                if (b.Size <= 0.01f) continue;
                var i = b.Reality;
                if (b.Bluescreen)
                {
                    // Flicker in the first moments, then a steady blue.
                    float flicker = b.ReturnT < 0.08f && ((int)(viewTime * 30) & 1) == 0 ? 0.3f : 1f;
                    float rb = Bubble.Radius * b.Size;
                    Ball(b.Position, rb, 18, 18, Alpha(BluescreenBlue, 0.55f * flicker));
                    Raylib.DrawSphereWires(b.Position, rb * 1.02f, 8, 12, Alpha(new Color(150, 190, 255, 255), 0.5f * flicker));
                    continue;
                }
                // During sleep the shell rises and falls gently with the breath.
                float breath = Breath(b) * (b.Sleep + (1-b.Sleep)*unison);
                float rad = Bubble.Radius * b.Size * (1 + b.Pulse * 0.04f + breath * 0.05f) * Swell;
                // A rare reality that knows no colours yet is grey, and gains them as it discovers them (see Rare.cs).
                float colour = (float)i.Colour;
                var aura = Pale(Mix(MindsetColor(i.Mindset), new Color(120, 140, 255, 255), b.Sleep * 0.7f), colour);
                Ball(b.Position, rad, 18, 18, Alpha(Mix(Brighten(Raylib.ColorFromHSV(i.Physics.Hue, 0.5f * colour, 0.6f), b.Light),Ink,b.Shadow), 0.10f + 0.10f * b.Light + .5f*b.Shadow));
                Raylib.DrawSphereWires(b.Position, rad, 8, 12, Alpha(aura, (.05f + .12f * b.Light)*(1-LookBack)));
                Raylib.BeginBlendMode(BlendMode.Additive);
                var tint = Mix(aura, Raylib.ColorFromHSV(i.Physics.Hue, .48f * colour, 1), .35f);
                Radiance(glass, b.Position, rad * 3.1f, Alpha(Brighten(tint, 1.28f), (.45f + .55f * b.Light)*(1-.82f*LookBack)));
                DrawDream(b, rad);
                // Night-blue shimmer of rest, swelling and fading with the breath.
                if (b.Sleep > 0.01f)
                    Ball(b.Position, rad * 1.2f, 16, 16, Alpha(new Color(110, 130, 255, 255), (0.09f + 0.08f * (Breath(b) + 1) / 2) * b.Sleep));
                Raylib.EndBlendMode();
                if (b.Selection > 0) Raylib.DrawCircle3D(b.Position, rad * 1.45f, Vector3.UnitX, 90, Alpha(Color.White,Smooth(b.Selection)));
                if (i.IsThis) Raylib.DrawCircle3D(b.Position, rad * 1.3f, Vector3.UnitX, 90 + viewTime * 20, new Color(120, 200, 255, 200));
                if (i.Rarity != Rarity.None) DrawRareRings(b, rad);
            }
            frameWatch.Lap("shells of the realities");
            DrawLifeRings(front);
            Rlgl.DrawRenderBatchActive();
            DepthMaskOn();
            Raylib.EndMode3D();
            frameWatch.Lap("life rings");
        }

        void DrawOverlay()
        {
            // The glow at the edge lies behind the panels, but over the theses (they have no panels at the edge).
            bool covered = IntroDone && thesesFade >= 1;
            if (!covered) DrawEdgeGlow();
            frameWatch.Lap("glow at the edge");
            DrawLightGlow();
            frameWatch.Lap("glow of the lights");

            // The interface is drawn in "logical" pixels and scaled up with ui.
            uiAreasNew.Clear();
            pointerHand = false;
            if (!covered)
            {
                Rlgl.PushMatrix();
                Rlgl.Scalef(ui, ui, 1);
                // The caption of the intro fades out (also when the intro is skipped with a click).
                if (!IntroDone) captionTime = introTime;
                if (captionFade > 0)
                {
                    drawFade = Smooth(captionFade);
                    DrawIntroCaption(captionTime);
                    drawFade = 1;
                }
                if (IntroDone)
                {
                    // Below an open window the interface stays visible while the window fades, but takes no input.
                    inputOff = theses || proof || memoryFade > 0 || giftOpen || bookOpen;
                    if (proofFade < 1 && thesesFade < 1)
                    {
                        drawFade = Smooth(1 - proofFade) * Smooth(1 - thesesFade);
                        DrawSleepMarks();
                        drawFade = 1;
                    }
                    frameWatch.Lap("sleep marks, caption");
                    // What the camera tour is showing out in the infinity (see SightView.cs).
                    DrawSightCaption();
                    if (uiFade > 0) DrawFadingInterface();
                    frameWatch.Lap("panels and labels");
                    // What the mouse rests on far out in the infinity (see ExpanseView.cs).
                    HoverExpanse();
                    DrawExpanseHint();
                    DrawExpanseCard();
                    // "Show UI" appears softly when the mouse comes to the top right corner.
                    if (cleanView && showUiFade > 0)
                        Faded(showUiFade * Smooth(1 - uiFade), CleanControls);
                    inputOff = false;
                    if (proofFade > 0)
                    {
                        drawFade = Smooth(proofFade); inputOff = !proof || theses;
                        DrawProof();
                        drawFade = 1; inputOff = false;
                    }
                    frameWatch.Lap("expanse card, proof");
                    // The book of discoveries lies over the world like the proof (see BookView.cs).
                    if (bookFade > 0)
                    {
                        drawFade = Smooth(bookFade); inputOff = !bookOpen || giftOpen;
                        DrawBook();
                        drawFade = 1; inputOff = false;
                    }
                    frameWatch.Lap("book");
                    // The look back lies over everything else, also while the panels are hidden.
                    if (giftFade > 0)
                    {
                        drawFade = Smooth(giftFade); inputOff = !giftOpen;
                        DrawGift(LogicalWidth);
                        drawFade = 1; inputOff = false;
                    }
                }
                Rlgl.PopMatrix();
            }
            frameWatch.Lap("look back, help");
            if (IntroDone && thesesFade > 0) DrawThesesLayer();
            frameWatch.Lap("theses");
            if (memoryFade > 0) DrawMemory();   // Afterglow fading in or out over the frozen world
            (uiAreas, uiAreasNew) = (uiAreasNew, uiAreas);
            DrawDebug();
            frameWatch.Lap("the rest");
            frameWatch.Presenting();
            Raylib.SetMouseCursor(pointerHand ? MouseCursor.PointingHand : draggingCamera && Raylib.IsMouseButtonDown(MouseButton.Left) ? MouseCursor.ResizeAll : MouseCursor.Default);
            Raylib.EndDrawing();
        }

        static float Smooth(float t) => t * t * (3 - 2 * t);

        /// <summary>Critically damped spring: starts gently, arrives gently, never overshoots (exact for any frame time).</summary>
        static void Glide(ref float value, ref float speed, float goal, float stiffness, float dt)
        {
            float away = value - goal, push = (speed + stiffness * away) * dt, fade = MathF.Exp(-stiffness * dt);
            speed = (speed - stiffness * push) * fade;
            value = goal + (away + push) * fade;
        }

        static void Glide(ref Vector3 value, ref Vector3 speed, Vector3 goal, float stiffness, float dt)
        {
            Vector3 away = value - goal, push = (speed + stiffness * away) * dt;
            float fade = MathF.Exp(-stiffness * dt);
            speed = (speed - stiffness * push) * fade;
            value = goal + (away + push) * fade;
        }

        static readonly Color BluescreenBlue = new(0, 90, 200, 255);

        /// <summary>
        /// The blue screen above an aborted reality: a blue image with ":(" and interference stripes.
        /// At the end it contracts to a line and a dot, like an old tube screen being switched off.
        /// </summary>
        void DrawBluescreen(Bubble b)
        {
            if (!InFront(b.Position)) return;
            var middle = OnScreen(b.Position);
            var right = Vector3.Normalize(Vector3.Cross(camera.Target - camera.Position, Vector3.UnitY) + new Vector3(0.001f, 0, 0));
            float r = Vector2.Distance(middle, OnScreen(b.Position + right * Bubble.Radius));
            float t = b.ReturnT;
            float open = Smooth(Math.Clamp(t / 0.1f, 0, 1));                          // image switches on
            float height = t < 0.75f ? 1 : MathF.Max(0.012f, 1 - Smooth((t - 0.75f) / 0.15f));   // to the line
            float width = t < 0.9f ? 1 : MathF.Max(0, 1 - Smooth((t - 0.9f) / 0.1f));          // to the dot
            float w = 2.1f * r * open * width, h = 1.4f * r * open * height;
            if (w < 1 || h < 0.5f) return;
            var rect = new Rectangle(middle.X - w / 2, middle.Y - h / 2, w, h);
            Raylib.DrawRectangleRec(rect, Alpha(BluescreenBlue, 0.92f));
            // Interference stripes running across the image.
            var noise = new Random((int)(viewTime * 12) + b.Reality.GetHashCode());
            for (int k = 0; k < 4; k++)
            {
                float sy = rect.Y + (float)noise.NextDouble() * h, sh = 1 + (float)noise.NextDouble() * 3;
                float offset = ((float)noise.NextDouble() - 0.5f) * w * 0.15f;
                Raylib.DrawRectangleRec(new Rectangle(rect.X + offset, sy, w, MathF.Min(sh, rect.Y + h - sy)), new Color(120, 170, 255, 70));
            }
            if (height > 0.6f && width > 0.99f && r > 14)
            {
                int large = (int)Math.Clamp(r * 0.55f, 12, 40), small = (int)Math.Clamp(r * 0.16f, 9, 13);
                Text(":(", rect.X + w * 0.1f, rect.Y + h * 0.1f, large, Color.White);
                Text(L("Realität angehalten", "Reality halted"), rect.X + w * 0.1f, rect.Y + h * 0.1f + large * 1.2f, small, new Color(225, 235, 255, 255));
                Text(L("kein Ergebnis", "no result"), rect.X + w * 0.1f, rect.Y + h * 0.1f + large * 1.2f + small * 1.4f, small, new Color(190, 210, 255, 255));
            }
            if (width < 1) Raylib.DrawCircleV(middle, 2.5f * (1 - width) + 1, new Color(220, 235, 255, (int)(255 * width)));
        }

        /// <summary>Calm breath of a sleeping reality, about every four and a half seconds, from −1 to 1.</summary>
        float Breath(Bubble b) => (1-unison)*MathF.Sin(viewTime * MathF.Tau / 4.5f + b.Phase) + 2*heartbeat-unison;

        /// <summary>Place of a light point in the feedback stream: from the bubble along the life thread to the mind, slightly winding.</summary>
        static Vector3 ReturnFlowPlace(ReturnFlow f, float t)
        {
            var a = f.Sender.Position;
            if (a.LengthSquared() < 0.01f) return a;
            var direction = Vector3.Normalize(-a);
            var start = a + direction * Bubble.Radius * f.Sender.Size * 0.9f;
            var target = -direction * 2.3f;
            var cross1 = Vector3.Normalize(Vector3.Cross(direction, Vector3.UnitY) + new Vector3(0.001f, 0, 0));
            var cross2 = Vector3.Cross(direction, cross1);
            float u = Math.Clamp(t, 0, 1), w = MathF.Sin(u * MathF.PI) * 0.35f, phi = f.Rotation + u * 9f;
            return Vector3.Lerp(start, target, u) + (cross1 * MathF.Cos(phi) + cross2 * MathF.Sin(phi)) * w;
        }

        // Keep the rays in the same camera-facing plane as the corona, with depth testing.
        void WorldMindRays(Vector3 center, float radius, float strength)
        {
            var forward = Vector3.Normalize(camera.Target - camera.Position);
            var right = Vector3.Normalize(Vector3.Cross(forward, camera.Up));
            var down = Vector3.Cross(forward, right);
            Vector3 Plane(Vector2 p) => center + right * p.X + down * p.Y;
            TraceMindRays(radius, mindPulse, viewTime, (start, end, width, light) =>
            {
                var dir = Vector2.Normalize(end - start);
                var edge = (right * dir.Y - down * dir.X) * (width * .5f);
                var a = Plane(start);
                var b = Plane(end);
                var color = Alpha(Gold, strength * light);
                Raylib.DrawTriangle3D(a - edge, b - edge, b + edge, color);
                Raylib.DrawTriangle3D(a - edge, b + edge, a + edge, color);
            });
        }

        void DrawMind()
        {
            // During the supernova the mind first shines as a tiny point, then condenses to its full size.
            float s = MindScale;
            if (s <= 0.001f) return;
            float radius = MainRadius;
            var o = wobble[0];
            Ball(o, radius, 40, 48, new Color(255, 243, 220, 255));
            // Draw the core now, while it still writes depth: switching the depth mask does not flush raylib's batch,
            // so without this the core landed in the depth buffer only by chance and realities behind it showed through.
            Rlgl.DrawRenderBatchActive();
            Rlgl.DisableDepthMask();
            Raylib.BeginBlendMode(BlendMode.Additive);
            Radiance(corona, o, radius * 8, Alpha(Color.White,1-.75f*LookBack), viewTime * 2);
            float strength = Smooth(Math.Clamp((s - .65f) / .35f, 0, 1))*(1-.88f*LookBack);
            if (strength > 0) WorldMindRays(o, radius, strength);
            Raylib.EndBlendMode();
            DepthMaskOn();
            float rings = Math.Clamp((introTime - AwakenAt + 1.5f) / 1.5f, 0, 1);
            for (int k = 0; k < 3 && rings > 0; k++)
            {
                Rlgl.PushMatrix();
                Rlgl.Rotatef(viewTime * (8 + k * 5), k == 1 ? 1 : 0, 1, k == 2 ? 1 : 0);
                Raylib.DrawCircle3D(o, (3.2f + k * 0.5f) * s, Vector3.UnitX, 90, new Color(255, 238, 210, (int)(110 * rings*(1-LookBack))));
                Rlgl.PopMatrix();
            }
            if (strength > 0) DrawMindAura(o, s, strength);
            if (ballFlash[0] > 0 || ballSelection[0] > 0)
                Raylib.DrawCircle3D(o, 4.8f + ballFlash[0], Vector3.UnitX, 90, Alpha(Color.White,MathF.Max(80/255f*Smooth(ballSelection[0]),ballFlash[0])));
        }

        /// <summary>
        /// A breathing halo and an occasional soft wave of light.
        /// </summary>
        void DrawMindAura(Vector3 o, float s, float strength)
        {
            float t = viewTime;
            Rlgl.DisableDepthMask();
            Raylib.BeginBlendMode(BlendMode.Additive);
            float breath = 0.5f + 0.5f * MathF.Sin(t * 0.55f);
            Radiance(corona, o, s * (17 + breath), Alpha(new Color(255, 242, 222, 255), .22f * strength), 37 - t * 1.4f);
            // A soft wave about every seven seconds.
            float wave = t % 7f / 2.8f;
            if (wave < 1)
                Ball(o, 2.0f * s * (1.05f + 1.6f * Smooth(wave)), 24, 24, new Color(255, 242, 220, (int)(22 * strength * MathF.Pow(1 - wave, 2))));
            Raylib.EndBlendMode();
            DepthMaskOn();
        }

        static readonly List<Moon> NoMoons = new();

        /// <summary>The other minds as bright light balls, each with its own small realities.</summary>
        void DrawLightBalls()
        {
            for (int i = 1; i < ballPlace.Length; i++)
            {
                // Not yet there: the mind is still on its way from the distance.
                float arrived = ballArrival[i];
                if (ballArrivalAt[i] > introTime) continue;
                var pos = BallPos(i);
                var color = Raylib.ColorFromHSV(community.Balls[i].Hue, .54f, 1f);
                float flash = ballFlash[i], size = 0.35f + 0.65f * Smooth(arrived), seen = Math.Clamp((introTime - ballArrivalAt[i]) / 1.5f, 0, 1);
                if (arrived < 1) DrawArrivalTrail(i, color, seen);
                float phase = viewTime * .68f + i * 2.4f;
                float radius = (1.5f + flash * .4f) * size * (1 + .035f * MathF.Sin(phase)) * (1 + mKick * (.03f + .03f * mDance));   // quietly: the dancing is for the realities
                var light = Mix(color, Color.White, .78f);
                Ball(pos, radius * (pearl.Id == 0 ? 1 : .32f), 20, 24, Alpha(light, seen));
                Rlgl.DrawRenderBatchActive();   // the ball writes depth before the mask goes off (see DrawMind)
                Rlgl.DisableDepthMask();
                Raylib.BeginBlendMode(BlendMode.Additive);
                Radiance(pearl, pos, radius * 6.4f, Alpha(color, seen), phase * 14);
                Radiance(corona, pos, radius * 2.6f, Alpha(light, .64f * seen), -phase * 9);
                Radiance(glass, pos, radius * 3.1f, Alpha(light, .42f * seen), -phase * 17);
                if (flash > 0) Radiance(glass, pos, radius * 3.1f * (2.1f - flash), Alpha(color, flash * .7f));
                // After the arrival its realities grow out of the mind one by one: each rises softly onto its orbit.
                var moons = arrived >= 1 ? ballMoons[i].Moons : NoMoons;
                float way = MathF.Sign(ballMoons[i].Speed);
                // Kind by kind (all tails, all bodies, all lights): light that adds up does not care about the order,
                // and the graphics card gets three orders for a mind's realities instead of three for each.
                for (int kind = 0; kind < 3; kind++)
                    foreach (var moon in moons)
                    {
                        float grow = Smooth(moon.Grow);
                        if (grow <= 0) continue;
                        float angle = moon.Angle - 1.2f * way * (1 - grow), d = moon.Radius * (.3f + .7f * grow);
                        var mp = moon.At(pos, angle, d);
                        if (kind == 0)
                            for (int k = 1; k <= 7; k++)
                                Raylib.DrawLine3D(moon.At(pos, angle - way * (k - 1) * .044f, d), moon.At(pos, angle - way * k * .044f, d), Alpha(moon.Color, .38f * (1 - k / 8f) * grow));
                        else if (kind == 1) Raylib.DrawSphereEx(mp, .11f * moon.Size * (.4f + .6f * grow), 6, 6, Alpha(moon.Light, .95f * grow));
                        else Radiance(pearl, mp, 1.65f * moon.Size * (.6f + .4f * grow), Alpha(moon.Color, .55f * grow));
                    }
                Raylib.EndBlendMode();
                DepthMaskOn();
                if (ballSelection[i]>0) Raylib.DrawCircle3D(pos, 3.6f, Vector3.UnitX, 90, Alpha(Color.White,Smooth(ballSelection[i])));
            }

            // Interaction in flight: a light thread with a bright head. Missed attempts fade out behind the target.
            Rlgl.DisableDepthMask();
            Raylib.BeginBlendMode(BlendMode.Additive);
            foreach (var f in flights)
            {
                Vector3 a = BallPos(f.Sender), z = BallPos(f.Target) + f.Deflection;
                Vector3 Orbit(float u) => Vector3.Lerp(a, z, u) + Vector3.UnitY * MathF.Sin(u * MathF.PI) * 4f;
                float head = Smooth(Math.Clamp(f.T, 0, 1));
                float ending = f.Interaction.Hit ? 1 : 1 - Math.Max(0, f.T - 0.7f) / 0.3f;
                var color = Raylib.ColorFromHSV(f.Interaction.Sender.Hue, .55f, 1f);
                // The thread first, then its lights: one order each instead of two for every piece.
                for (int kind = 0; kind < 2; kind++)
                {
                    Vector3 old = Orbit(Math.Max(0, head - 0.25f));
                    for (int s = 1; s <= 12; s++)
                    {
                        float u = Math.Max(0, head - 0.25f) + (head - Math.Max(0, head - 0.25f)) * s / 12f;
                        var fresh = Orbit(u);
                        if (kind == 0) Raylib.DrawLine3D(old, fresh, Alpha(color, ending * s / 12f));
                        else Radiance(pearl, fresh, .4f + 1.65f * s / 12f, Alpha(color, ending * s / 27f));
                        old = fresh;
                    }
                }
                var headPos = Orbit(head);
                Raylib.DrawSphereEx(headPos, .23f, 10, 10, Alpha(Color.White, ending));
                Radiance(pearl, headPos, 3.7f, Alpha(color, ending));
                Radiance(corona, headPos, 2.1f, Alpha(Color.White, .7f * ending));
            }
            Raylib.EndBlendMode();
            DepthMaskOn();
        }

        static readonly Color Gold = new(255, 225, 190, 255), Ivory = new(235, 235, 245, 255), Gray = new(170, 175, 200, 255),
                              Dim = new(130, 135, 165, 255), Blue = new(140, 210, 255, 255);
        const float Margin = 14, Gap = 12, LeftWidth = 330, RightWidth = 432, ButtonWidth = 432, ButtonHeight = 176;

        int Pixel(float size) => Math.Max(6, (int)MathF.Round(size * ui));

        // While a thesis picture is drawn into its own layer, the text moves with it (in screen pixels).
        int textShiftX, textShiftY;

        void Text(string s, float x, float y, float size, Color color, bool sleepMark = false)
        {
            // At exactly the required pixel size, rasterized with hinting and set 1:1 onto whole screen pixels:
            // that keeps the text sharp.
            if (drawFade < 1) color = new Color(color.R, color.G, color.B, (byte)(color.A * drawFade));
            int pixel = Pixel(size);
            int sx = (int)MathF.Round(x * ui) - textShiftX, sy = (int)MathF.Round(y * ui) - textShiftY;
            var glyphSet = sleepMark ? SleepLetterFor(pixel) : GlyphSetFor(pixel);
            if (glyphSet != null)
            {
                Rlgl.PushMatrix();
                Rlgl.LoadIdentity();   // real screen pixels instead of the scaled interface
                glyphSet.Draw(s, sx, sy, color);
                Rlgl.PopMatrix();
            }
            else Raylib.DrawTextEx(FontFor(pixel), s, new Vector2(sx / ui, sy / ui), pixel / ui, 0, color);
        }

        /// <summary>
        /// The height of the middle of the letters of a text drawn at y in that size. Marks in front of a text
        /// (dot, star, lamp) are centred there, whatever the size of the interface.
        /// </summary>
        float Midline(float y, float size)
        {
            var glyphSet = GlyphSetFor(Pixel(size));
            return glyphSet != null ? (MathF.Round(y * ui) + glyphSet.Middle) / ui : y + size * .56f;
        }

        float TextWidth(string s, float size)
        {
            int pixel = Pixel(size);
            var glyphSet = GlyphSetFor(pixel);
            return (glyphSet != null ? glyphSet.Width(s) : Raylib.MeasureTextEx(FontFor(pixel), s, pixel, 0).X) / ui;
        }

        /// <summary>Shortens a text with "…" until it fits into the given width.</summary>
        string Shorten(string s, float size, float width)
        {
            if (TextWidth(s, size) <= width) return s;
            int lo = 0, hi = s.Length;   // longest start that still fits with "…"
            while (lo < hi)
            {
                int m = (lo + hi + 1) / 2;
                if (TextWidth(s[..m].TrimEnd() + "…", size) <= width) lo = m; else hi = m - 1;
            }
            return s[..lo].TrimEnd() + "…";
        }

        /// <summary>Wraps a text at word boundaries. There are never more than maxLines lines, the rest ends with "…".</summary>
        List<string> Wrap(string s, float size, float width, int maxLines = 99)
        {
            var lines = new List<string>();
            var words = s.Split(' ');
            string line = "";
            for (int k = 0; k < words.Length; k++)
            {
                string probe = line.Length == 0 ? words[k] : line + " " + words[k];
                if (line.Length > 0 && TextWidth(probe, size) > width)
                {
                    if (lines.Count >= maxLines - 1)
                    {
                        lines.Add(Shorten(line + " " + string.Join(' ', words[k..]), size, width));
                        return lines;
                    }
                    lines.Add(Shorten(line, size, width));
                    line = words[k];
                }
                else line = probe;
            }
            if (line.Length > 0) lines.Add(Shorten(line, size, width));
            return lines;
        }

        int LogicalWidth => (int)(Raylib.GetScreenWidth() / ui);
        int LogicalHeight => (int)(Raylib.GetScreenHeight() / ui);
        Vector2 OnScreen(Vector3 p) => Raylib.GetWorldToScreen(p, camera) / ui;

        /// <summary>Small "z" rise quietly above a sleeping reality, sway and fade.</summary>
        Vector3 SleepMarkPlace(SleepMark a)
        {
            // They rise sideways at an angle, so that they do not collide with the name above the bubble.
            var right = Vector3.Normalize(Vector3.Cross(camera.Target - camera.Position, Vector3.UnitY) + new Vector3(0.001f, 0, 0));
            float r = Bubble.Radius * a.Sender.Size;
            return a.Sender.Position + right * (r * 0.8f + a.T * 1.6f + MathF.Sin(a.T * 6 + a.Offset.X * 5) * 0.2f)
                   + Vector3.UnitY * (r * 0.35f + a.T * 1.5f) + a.Offset * 0.3f;
        }

        static int refreshRate;
        static double refreshAsked = -10;

        /// <summary>The refresh rate of the screen the window is on (asked again every two seconds, the window may move).</summary>
        static int RefreshRate()
        {
            if (Raylib.GetTime() - refreshAsked > 2)
            {
                refreshAsked = Raylib.GetTime();
                int rate = Raylib.GetMonitorRefreshRate(Raylib.GetCurrentMonitor());
                refreshRate = rate is >= 30 and <= 360 ? rate : 60;
            }
            return refreshRate;
        }

        /// <summary>Frame time for the animation: a time that is almost a whole number of screen refreshes is taken as
        /// exactly that, so the small jitter of the measured frame time does not make the camera wobble.</summary>
        static float FrameStep()
        {
            float raw = Math.Min(Raylib.GetFrameTime(), .1f), interval = 1f / RefreshRate();
            float refreshes = MathF.Round(raw / interval);
            return refreshes >= 1 && MathF.Abs(raw - refreshes * interval) < .15f * interval ? refreshes * interval : raw;
        }

        /// <summary>Zooming out towards the infinity, the labels and "z" in the scene fade gradually with the distance (gone at 135).</summary>
        float FarFade => Smooth(Math.Clamp((135 - distance) / 55f, 0, 1));

        void DrawLabels()
        {
            if (Remote <= 135)
            {
                DrawDetails2D();
                foreach (var b in bubbles.Values)
                    if (b.Bluescreen) DrawBluescreen(b);
                DrawNameplates();
            }
            // The small decisions: a butterfly at every reality whose decision is open (see WingView.cs).
            DrawFlutters();
        }

        /// <summary>The "z" belong to the scene, not to the interface: they stay when the panels are hidden.</summary>
        void DrawSleepMarks()
        {
            if (Remote > 135) return;
            foreach (var a in sleepMarks)
            {
                if (a.Sender.Returning) continue;
                var place = SleepMarkPlace(a);
                if (!InFront(place)) continue;
                var p = OnScreen(place);
                float visible = MathF.Sin(a.T * MathF.PI) * a.Sender.Sleep * FarFade;
                Text("z", p.X, p.Y, 14 + a.T * 12, new Color(170, 190, 255, (int)(230 * visible)), sleepMark: true);
            }
        }

        /// <summary>Alien realities: even their state can only be written in their own script.</summary>
        static string Say(Reality i, string de, string en) => i.Alien ? Cryptic.Of(de) : L(de, en);

        static string StateWord(Reality i) => i.State switch
        {
            State.Sleeping => Say(i, "schläft", "asleep"),
            State.Reporting => Say(i, "meldet zurück", "reporting back"),
            _ => i.Waiting ? Say(i, "wartet", "waiting") : i.Dreaming ? Say(i, "träumt", "dreaming") : i.NightMode > 0 ? Say(i, "Nachtmodus", "night mode") : Say(i, "wach", "awake"),
        };

        // The panel of the selected reality (or mind) and the help let the scene shine through.
        const float SeeThrough = .72f, HelpSeeThrough = .90f;

        void Panel(float x, float y, float w, float h, float opacity = 239 / 255f)
        {
            var f = new Rectangle(x, y, w, h);
            uiAreasNew.Add(f);
            float round = Math.Min(1, 26 / MathF.Max(1, MathF.Min(w, h)));
            Raylib.DrawRectangleRounded(new Rectangle(x, y + 4, w, h), round, 8, new Color(1, 5, 16, (int)(95 * opacity * drawFade)));
            Raylib.DrawRectangleRounded(f, round, 8, new Color(10, 19, 37, (int)(255 * opacity * drawFade)));
            Raylib.DrawRectangleRoundedLinesEx(f, round, 8, 1, new Color(113, 166, 218, (int)(66 * drawFade)));
        }

        bool Clicked(Rectangle f) =>
            Raylib.IsMouseButtonReleased(MouseButton.Left) && UiPress &&
            Raylib.CheckCollisionPointRec(pressStart, f) && Raylib.CheckCollisionPointRec(Mouse, f);

        /// <summary>A button to click. Returns true if it was just clicked.</summary>
        bool Button(float x, float y, float w, float h, string text, bool active = false)
        {
            var f = new Rectangle(x, y, w, h);
            uiAreasNew.Add(f);
            bool hovered = Raylib.CheckCollisionPointRec(Mouse, f);
            bool pressed = hovered && UiPress && Raylib.IsMouseButtonDown(MouseButton.Left) && Raylib.CheckCollisionPointRec(pressStart, f);
            if (hovered) pointerHand = true;
            float glow = Hover(("button", x, y), hovered);
            var ground = pressed ? new Color(78, 123, 151, 255) : active ? Aqua :
                Mix(new Color(22, 38, 61, 255), new Color(39, 67, 93, 255), glow);
            Raylib.DrawRectangleRounded(f, 0.45f, 6, Faded(ground));
            Raylib.DrawRectangleRoundedLinesEx(f, 0.45f, 6, 1, Faded(active ? Aqua : Mix(Frame, Aqua, glow)));
            float g = h < 26 ? 13 : 15;
            string t = Shorten(text, g, w - 8);
            Text(t, x + (w - TextWidth(t, g)) / 2, y + (h - g * 1.25f) / 2, g,
                active && !pressed ? Ink : Mix(Ivory, Color.White, glow));
            bool clicked = Clicked(f);
            if (clicked) audio.Play(Sfx.Click);
            return clicked;
        }

        // Where a speed lies on its slider (0 to 1) and which speed lies there: 1× is exactly in the middle, and in each
        // half every equal distance multiplies the speed.
        static double SpeedPlace(double speed) => speed < SpeedDefault
            ? .5 * Math.Log(speed / SpeedMin) / Math.Log(SpeedDefault / SpeedMin)
            : .5 + .5 * Math.Log(speed / SpeedDefault) / Math.Log(SpeedMax / SpeedDefault);
        static double SpeedAt(double place) => place < .5
            ? SpeedMin * Math.Pow(SpeedDefault / SpeedMin, 2 * place)
            : SpeedDefault * Math.Pow(SpeedMax / SpeedDefault, 2 * place - 1);

        /// <summary>Continuous slider for the speed (see SpeedPlace).</summary>
        void SpeedSlider(float x, float y, float w)
        {
            var f = new Rectangle(x - 8, y - 10, w + 16, 28);
            uiAreasNew.Add(f);
            bool hovered = Raylib.CheckCollisionPointRec(Mouse, f);
            if (hovered) pointerHand = true;
            if (UiPress && Raylib.IsMouseButtonDown(MouseButton.Left) && Raylib.CheckCollisionPointRec(pressStart, f))
            {
                double fraction = Math.Clamp((Mouse.X - x) / w, 0, 1);
                speed = SpeedAt(fraction);
                paused = false;
                pointerHand = true;
            }
            float a = (float)SpeedPlace(speed);
            var color = paused ? new Color(110, 115, 140, 255) : Aqua;
            Raylib.DrawRectangleRec(new Rectangle(x, y + 2, w, 4), Frame);
            // Up to the knob goes what is wished for, bright only as far as time really runs.
            float real = HeldBack ? Math.Clamp((float)SpeedPlace(speed * mind.Pace), 0, a) : a;
            Raylib.DrawRectangleRec(new Rectangle(x, y + 2, w * a, 4), HeldBack ? Alpha(color, .3f) : color);
            if (HeldBack) Raylib.DrawRectangleRec(new Rectangle(x, y + 2, w * real, 4), Gold);
            // marker at the 1× default
            float s = x + w * .5f;
            Raylib.DrawRectangleRec(new Rectangle(s - 1, y - 3, 2, 14), new Color(200, 205, 230, 255));
            Raylib.DrawCircleV(new Vector2(x + w * a, y + 4), hovered ? 9 : 8, Color.White);
            Raylib.DrawCircleV(new Vector2(x + w * a, y + 4), hovered ? 6 : 5, color);
        }

        /// <summary>A slider from -1 to +1 that can be dragged with the mouse.</summary>
        /// <summary>"shown": the bar shows this value instead of the knob's (the mindset of the moment around the attitude you set).</summary>
        double Slider(float x, float y, float w, double value, Color color, double? shown = null)
        {
            var f = new Rectangle(x - 8, y - 8, w + 16, 24);
            uiAreasNew.Add(f);
            bool hovered = Raylib.CheckCollisionPointRec(Mouse, f);
            if (hovered) pointerHand = true;
            if (UiPress && Raylib.IsMouseButtonDown(MouseButton.Left) && Raylib.CheckCollisionPointRec(pressStart, f))
            {
                value = Math.Clamp((Mouse.X - x) / w * 2 - 1, -1, 1);
                pointerHand = true;
            }
            Bar(x, y, w, shown ?? value, color);
            float kx = x + (float)(value + 1) / 2 * w;
            if (shown is { } now)
            {
                // Two things at once: an open ring where you set it, and a bright line where it is right now.
                Raylib.DrawRing(new Vector2(kx, y + 4), hovered ? 6 : 5, hovered ? 9 : 8, 0, 360, 32, Color.White);
                Raylib.DrawRectangleRec(new Rectangle(x + (float)(now + 1) / 2 * w - 1, y - 6, 2, 20), Color.White);
                return value;
            }
            Raylib.DrawCircleV(new Vector2(kx, y + 4), hovered ? 9 : 8, Color.White);
            Raylib.DrawCircleV(new Vector2(kx, y + 4), hovered ? 6 : 5, color);
            return value;
        }

        void Bar(float x, float y, float w, double value, Color color)
        {
            Raylib.DrawRectangleRec(new Rectangle(x, y, w, 8), new Color(40, 42, 60, 255));
            float middle = x + w / 2;
            float l = (float)(value * w / 2);
            Raylib.DrawRectangleRec(new Rectangle(Math.Min(middle, middle + l), y, Math.Abs(l), 8), color);
            Raylib.DrawRectangleRec(new Rectangle(middle - 1, y - 2, 2, 12), Color.White);
        }

        // ---------------------------------------------------------------- Interface
        // Left: the mind, below it the running realities all the way down. Right: the selected reality or the
        // selected mind, below it the buttons. Top middle: the minds practising. Bottom middle: the log.

        void DrawInterface()
        {
            int viewWidth = LogicalWidth, viewHeight = LogicalHeight;
            hoverCard = null;
            bool under = inputOff;
            if (help || ai) musicOpen = false;
            bool overMusic = musicOpen && Raylib.CheckCollisionPointRec(Raylib.GetMousePosition() / ui, MusicFrame);
            inputOff = under || help || ai || overMusic;
            float belowMind = DrawMindPanel(Margin, Margin, LeftWidth);
            DrawStatus(Margin, belowMind + Gap, LeftWidth, viewHeight - Margin - (belowMind + Gap));

            float rightX = viewWidth - Margin - RightWidth, buttonTop = viewHeight - Margin - ButtonHeight;
            // The panel of the selection fades out before it shows something else, and fades in again.
            var shownB = shownBubble; int? shownG = shownBall;
            bool panelInput = inputOff;
            if (sideFade < 1) inputOff = true;
            Faded(Smooth(sideFade), () =>
            {
                if (shownB != null) DrawRealityPanel(shownB.Reality, rightX, Margin, buttonTop - Gap - Margin);
                else if (shownG is int gb) DrawBallPanel(community.Balls[gb], rightX, Margin);
            });
            inputOff = panelInput;
            DrawButtonBar(viewWidth - Margin - ButtonWidth, buttonTop);

            float middleLeft = Margin + LeftWidth + Gap;
            float middleRight = shownB != null || shownG != null ? rightX - Gap : viewWidth - Margin;
            DrawSkill(viewWidth, middleLeft, middleRight);
            DrawLog(middleLeft, viewWidth - Margin - ButtonWidth - Gap, buttonTop);
            // The small decisions: the card of the one that is pointed at (see WingView.cs).
            DrawForks();

            // Hovering over a reality (in the list or in the scene) shows a small card with everything about it.
            if (!showCard) hoverCard = null;
            else if (hoverCard == null && !draggingCamera && !draggingScrollBar && !uiAreasNew.Any(f => Raylib.CheckCollisionPointRec(Mouse, f)))
            {
                var ray = Raylib.GetScreenToWorldRay(Raylib.GetMousePosition(), camera);
                var hit = PickAt(ray);
                if (hit.Bubble is { } b)
                {
                    pointerHand = true;
                    // Where the card of an open decision stands, it takes the place of the small card.
                    if (b != forkBubble || forkFade <= 0) hoverCard = (b.Reality, Mouse + new Vector2(18, 14));
                }
                // A mind can be clicked just like a reality, so the pointer shows it too.
                else if (hit.Mind != null) pointerHand = true;
            }
            // The card fades in and out (a little quicker than the windows); fading out it keeps its last content.
            bool swapping = hoverCard.HasValue && shownCard.HasValue && hoverCard.Value.Reality != shownCard.Value.Reality;
            cardFade = Approach(cardFade, hoverCard != null && !swapping,
                MathF.Min(Raylib.GetFrameTime(),.1f)/(swapping ? .13f : .23f));
            if (hoverCard != null && (!swapping || cardFade==0)) shownCard=hoverCard;
            if (shownCard is var (ri, at)) Faded(Smooth(cardFade), () => DrawRealityCard(ri, at.X, at.Y));
            inputOff = under;
            // The window of the person's own music.
            musicFade = Approach(musicFade, musicOpen, MathF.Min(Raylib.GetFrameTime(), .1f) / .23f);
            if (musicFade > 0)
            {
                drawFade = Smooth(musicFade); inputOff = under || !musicOpen;
                if (musicOpen) uiAreasNew.Add(MusicFrame);
                DrawMusic();
                drawFade = 1; inputOff = under;
            }
            // The help lies over the panels and fades in and out.
            if (helpFade > 0)
            {
                drawFade = Smooth(helpFade); inputOff = under || !help;
                DrawHelp(viewWidth);
                drawFade = 1; inputOff = under;
            }
            // So does the window of the local AI.
            if (aiFade > 0)
            {
                drawFade = Smooth(aiFade); inputOff = under || !ai;
                DrawAi(viewWidth);
                drawFade = 1; inputOff = under;
            }
        }

        (Reality Reality, Vector2 At)? hoverCard;
        bool showCard = true;   // only preview images without a "card" switch it off (the mouse sits in the middle there)

        float DrawMindPanel(float x, float y, float w)
        {
            float inner = w - 32;
            var clock = Wrap(L("Jede Realität erlebt ihre eigene Zeit. Der Geist verteilt die Rechenschritte in wechselndem Rhythmus.",
                               "Each reality has its own sense of time. The Mind distributes computation steps in a changing rhythm."), 14, inner);
            float h = 202 + clock.Count * 17;
            Panel(x, y, w, h);
            OrbitMark(new Vector2(x + 33, y + 29));
            Text(L("Der Geist", "The Mind"), x + 61, y + 12, 26, Ivory);
            Text("M I N D S I M   3 D", x + w - 116, y + 22, 12, Aqua);
            Text(Shorten(L("Das eigentliche Ich, das alle Realitäten rechnet.", "The actual being that computes all realities."), 14, inner), x + 16, y + 49, 14, Gray);
            string[] labels = { L("Aktiv", "Running"), L("Beendet", "Completed"), L("Erkenntnis", "Insight") };
            string[] values = { $"{mind.Active.Count}", $"{mind.CompletedCount}", $"{mind.TotalInsight:0.0}" };
            // Windows only: the sketchbook of the local AI has its button beside the numbers, as soon as the AI is
            // switched on or something has been drawn. Without it the three numbers share the whole row.
            bool book = LocalAi.Enabled || LocalAi.SketchCount().Drawn > 0;
            const float BookWidth = 86;
            float numbers = book ? inner - BookWidth - 6 : inner;
            for (int k = 0; k < 3; k++)
            {
                float cx = x + 16 + (k + .5f) * numbers / 3;
                if (k > 0) Rule(cx - numbers / 6, y + 79, 1, 39);
                // A long number gets a smaller size instead of running into its neighbours.
                int size = 25;
                while (size > 15 && TextWidth(values[k], size) > numbers / 3 - 8) size--;
                Centered(values[k], cx, y + 70 + (25 - size) * .7f, size, k == 0 ? Aqua : k == 1 ? Ivory : Gold);
                Centered(labels[k], cx, y + 102, book ? 13 : 14, Gray);
            }
            if (book) SketchbookButton(x + 16 + numbers + 6, y + 66, BookWidth, 56);
            Text(L("Rückmeldungen vor dem Schlaf", "Feedback before sleep"), x + 16, y + 130, 15, Gray);
            Text(L("Suizide (Bluescreen)", "Suicides (blue screen)"), x + 16, y + 151, 15, Gray);
            RightText($"{mind.FeedbackCount}", x + w - 16, y + 130, 15, Ivory);
            RightText($"{mind.Aborts}", x + w - 16, y + 151, 15, Ivory);
            Rule(x + 16, y + 177, inner, 1);
            float zy = y + 185;
            foreach (var z in clock) { Text(z, x + 16, zy, 14, Gray); zy += 17; }
            return y + h;
        }

        static Color EntryColor(Kind k) => k switch
        {
            Kind.Good => Gold, Kind.Bad => new Color(255, 143, 143, 255),
            Kind.Sleep => new Color(150, 165, 255, 255),   // the blue of the night, as in the word "asleep"
            Kind.Wake => new Color(250, 214, 130, 255),    // the yellow of the morning sun
            _ => Aqua,
        };

        /// <summary>The most recent event of a reality (not counting the sleep messages), for the overviews.</summary>
        static Entry? LastEvent(Reality i) => i.History.LastOrDefault(e => e.Kind is Kind.Good or Kind.Bad) ?? i.History.LastOrDefault();

        // Scrolling of the list of running realities (in logical pixels), and the dragged scroll bar.
        float listScroll;
        bool draggingScrollBar;
        float scrollGrab;
        Rectangle listArea;

        /// <summary>
        /// Bottom left: the state of all running realities at a glance, three lines each (state, path and phase,
        /// latest event). A click on a line selects the reality, hovering over it shows a card with all details.
        /// If not all fit, the list scrolls: with the mouse wheel or the scroll bar at the side.
        /// </summary>
        void DrawStatus(float x, float y, float w, float h)
        {
            if (h < 80) { listArea = default; return; }
            Panel(x, y, w, h);
            Text(L("Laufende Realitäten", "Running realities"), x + 14, y + 10, 18, Gold);
            string count = $"{mind.Active.Count}";
            Text(count, x + w - 14 - TextWidth(count, 16), y + 12, 16, Gray);
            float top = y + 40, bottom = y + h - 8;
            var list = mind.Active.OrderByDescending(i => i.IsThis).ToList();
            const float line = 72;
            float visible = bottom - top, content = list.Count * line;
            bool scrolling = content > visible;
            float barWidth = scrolling ? 12 : 0;
            listScroll = Math.Clamp(listScroll, 0, MathF.Max(0, content - visible));
            listArea = new Rectangle(x, top, w, visible);

            // Only what lies inside the list is drawn (cut off at the top and bottom edge).
            Raylib.BeginScissorMode((int)(x * ui), (int)(top * ui), (int)(w * ui), (int)(visible * ui));
            float zy = top - listScroll;
            foreach (var i in list)
            {
                if (zy + line < top || zy > bottom || !bubbles.TryGetValue(i, out var b)) { zy += line; continue; }
                // A new reality fades into the list.
                float outer = drawFade;
                drawFade = outer * Fresh(i);
                float rw = w - barWidth;
                var field = new Rectangle(x + 6, zy - 2, rw - 12, line - 4);
                bool inside = Raylib.CheckCollisionPointRec(Mouse, listArea);
                bool hovered = inside && !draggingScrollBar && Raylib.CheckCollisionPointRec(Mouse, field);
                if (hovered) { pointerHand = true; hoverCard = (i, new Vector2(x + w + 8, MathF.Max(top, zy - 2))); }
                float glow = Hover(i, hovered);
                float focus=Smooth(b.Selection);
                if (focus+glow>0)
                    Raylib.DrawRectangleRounded(field, .25f, 4, Faded(Alpha(
                        Mix(new Color(30,50,73,255),new Color(28,68,87,255),focus),220/255f*MathF.Max(glow,focus))));
                // A second click on the same reality closes its panel again (the camera stays).
                if (inside && Clicked(field)) { if (selected == b) selected = null; else SelectReality(b); }

                // Dot in the color of the mindset, then name and state.
                zy += 3;
                var dot = new Vector2(x + 20, Midline(zy, 15));
                Raylib.DrawCircleV(dot, 8, Faded(Alpha(MindsetColor(i.Mindset), .2f)));
                Raylib.DrawCircleV(dot, 4, Faded(MindsetColor(i.Mindset)));
                string state = StateWord(i);
                var zColor = i.State == State.Sleeping ? new Color(150, 165, 255, 255) : i.State == State.Reporting ? new Color(130, 220, 240, 255)
                    : i.NightMode > 0 ? new Color(120, 120, 150, 255) : Gray;
                float right = x + rw - 14;
                float stateWidth = TextWidth(state, 14);
                Text(state, right - stateWidth, zy + 1, 14, zColor);
                float left = x + 32, space = right - stateWidth - 10 - left, full = right - left;
                Txt path = i.LifePath;
                string cycle = $"{L("Zyklus", "Cycle")} {i.SubjectiveTime}/{i.Physics.Lifespan}";
                // A reality whose decision is open carries the sign of the scene beside its name (see WingView.cs).
                float fork = Hover(("fork", i), i.Fork != null);
                if (fork > 0) space -= 24;
                string name = Shorten(i.Name, 15, space);
                Text(name, left, zy, 15, i.IsThis ? Blue : Ivory);
                if (fork > 0) ForkSign(new Vector2(left + TextWidth(name, 15) + 16, Midline(zy, 15)), 9, Smooth(fork), b.Phase * 5);
                // The cycle stands at the right below the state, for your own reality just as for the others.
                string below = i.IsThis ? path : $"{path} · {i.PhaseName}";
                float cw = TextWidth(cycle, 12) + 8;
                Text(Shorten(below, 13, full - cw), left, zy + 19, 13, i.IsThis ? Gray : PathColor(i.Course.Kind));
                Text(cycle, right - TextWidth(cycle, 12), zy + 20, 12, Dim);
                if (LastEvent(i) is { } e)
                    Text(Shorten($"{L("„", "“")}{e.Text}{L("“", "”")}", 13, full), left, zy + 37, 13, Alpha(EntryColor(e.Kind), 0.85f));
                // Thin bar: how far the reality is in its lifespan.
                zy -= 3;
                float by = zy + line - 11;
                Raylib.DrawRectangleRec(new Rectangle(left, by, full, 2), Faded(new Color(40, 42, 64, 255)));
                Raylib.DrawRectangleRec(new Rectangle(left, by, full * Math.Clamp((float)i.SubjectiveTime / i.Physics.Lifespan, 0, 1), 2), Faded(b == selected ? Aqua : MindsetColor(i.Mindset)));
                drawFade = outer;
                zy += line;
            }
            Raylib.EndScissorMode();

            if (!scrolling) { draggingScrollBar = false; return; }
            // The scroll bar: a slim track with a rounded thumb that can be dragged.
            var track = new Rectangle(x + w - 13, top + 2, 6, visible - 4);
            float thumbHeight = MathF.Max(28, track.Height * visible / content);
            float travel = track.Height - thumbHeight, maxScroll = content - visible;
            var thumb = new Rectangle(track.X, track.Y + travel * listScroll / maxScroll, track.Width, thumbHeight);
            var grip = new Rectangle(track.X - 6, track.Y, track.Width + 12, track.Height);
            bool overGrip = Raylib.CheckCollisionPointRec(Mouse, grip);
            if (overGrip) pointerHand = true;
            if (Raylib.IsMouseButtonPressed(MouseButton.Left) && overGrip)
            {
                draggingScrollBar = true;
                // Grabbing the thumb keeps the grip point, a click into the track jumps there.
                scrollGrab = Raylib.CheckCollisionPointRec(Mouse, new Rectangle(grip.X, thumb.Y, grip.Width, thumb.Height)) ? Mouse.Y - thumb.Y : thumbHeight / 2;
            }
            if (!Raylib.IsMouseButtonDown(MouseButton.Left)) draggingScrollBar = false;
            if (draggingScrollBar && travel > 0)
                listScroll = Math.Clamp((Mouse.Y - scrollGrab - track.Y) / travel * maxScroll, 0, maxScroll);
            thumb.Y = track.Y + travel * listScroll / maxScroll;
            Raylib.DrawRectangleRounded(track, 1, 6, new Color(30, 34, 62, 220));
            var thumbColor = draggingScrollBar ? new Color(170, 190, 255, 255) : overGrip ? new Color(140, 160, 230, 255) : new Color(95, 110, 175, 255);
            Raylib.DrawRectangleRounded(thumb, 1, 6, thumbColor);
        }

        /// <summary>
        /// A card with everything about a running reality: path, current stage, state, mindset, counts and the
        /// latest events. Appears when hovering over a reality in the list or in the scene.
        /// </summary>
        void DrawRealityCard(Reality i, float x, float y)
        {
            float w = 340, inner = w - 24;
            var events = i.History.Where(e => e.Kind is Kind.Good or Kind.Bad).TakeLast(3).Reverse().ToList();
            var stage = i.HasPhases ? Wrap($"{i.PhaseName}: {i.Stage}", 14, inner, 2) : new List<string>();
            float h = 12 + 24 + 20 + stage.Count * 18 + 22 + 22 + 20 + 22 + events.Count * 18 + 10;
            x = MathF.Min(x, LogicalWidth - w - 6);
            y = Math.Clamp(y, 6, MathF.Max(6, LogicalHeight - h - 6));
            var f = new Rectangle(x, y, w, h);
            Raylib.DrawRectangleRounded(f, 22 / MathF.Min(w, h), 6, Alpha(Ink, .98f));
            Raylib.DrawRectangleRoundedLinesEx(f, 22 / MathF.Min(w, h), 6, 1, Alpha(PathColor(i.Course.Kind), 0.6f));
            float ty = y + 10;
            Text(i.Name, x + 12, ty, 18, i.IsThis ? Blue : Ivory);
            string st = StateWord(i);
            Text(st, x + w - 12 - TextWidth(st, 14), ty + 3, 14, Gray);
            ty += 24;
            Text(Shorten(i.IsThis ? L("Die Realität, die du gerade erlebst", "The reality you are experiencing right now") : i.LifePath, 14, inner), x + 12, ty, 14, i.IsThis ? Gray : PathColor(i.Course.Kind));
            ty += 20;
            foreach (var z in stage) { Text(z, x + 12, ty, 14, Alpha(PathColor(i.Course.Kind), 0.85f)); ty += 18; }
            Text(Shorten($"{L("Zyklus", "Cycle")} {i.SubjectiveTime} {L("von", "of")} {i.Physics.Lifespan} · {L("Erkenntnis", "Insight")} {i.Insight:0.0}", 14, inner), x + 12, ty, 14, Ivory);
            ty += 22;
            Text($"Mindset {i.Mindset:+0.00;-0.00; 0.00}", x + 12, ty, 14, Ivory);
            Bar(x + 130, ty + 4, inner - 118, i.Mindset, MindsetColor(i.Mindset));
            ty += 22;
            Text(Shorten(L($"{i.GoodCount}-mal Gutes · {i.BadCount}-mal Schlechtes · Festhängen {i.Fixation:P0}", $"{i.GoodCount}× good · {i.BadCount}× bad · stuck {i.Fixation:P0}"), 14, inner), x + 12, ty, 14, Gray);
            ty += 20;
            Text(L("Zuletzt", "Latest"), x + 12, ty, 14, Gold);
            ty += 22;
            foreach (var e in events) { Text(Shorten(e.Text, 13, inner), x + 12, ty, 13, EntryColor(e.Kind)); ty += 18; }
        }

        /// <summary>Top middle: the minds practising interaction.</summary>
        void DrawSkill(int viewWidth, float left, float right)
        {
            float w = MathF.Min(500, right - left);
            if (w < 220) return;
            float mx = Math.Clamp(viewWidth / 2f - w / 2, left, right - w);
            var interactions = community.History.TakeLast(3).Reverse().ToList();
            Panel(mx, Margin, w, 52 + interactions.Count * 18);
            Text(L("Die Geister spielen", "The minds play"), mx + 14, 22, 18, Gold);
            string cut = w < 350 ? $"{community.AverageSkill:P0}" : L($"Übung im Schnitt: {community.AverageSkill:P0}", $"Average practice: {community.AverageSkill:P0}");
            RightText(cut, mx + w - 14, 25, 14, Aqua);
            Rule(mx + 14, Margin + 39 + interactions.Count * 18, w - 28, 2);
            Raylib.DrawRectangleRec(new Rectangle(mx + 14, Margin + 39 + interactions.Count * 18, (w - 28) * (float)community.AverageSkill, 2), Aqua);
            float sy = 46;
            foreach (var s in interactions)
            {
                float old = drawFade;
                drawFade = old * Fresh(s);   // a new interaction fades in
                Text(Shorten(s.Text, 14, w - 28), mx + 14, sy, 14, s.Hit ? new Color(255, 245, 220, 255) : new Color(150, 150, 175, 255));
                drawFade = old;
                sy += 18;
            }
        }

        /// <summary>Bottom middle: the log. Long entries are wrapped instead of cut off.</summary>
        void DrawLog(float left, float right, float py)
        {
            float w = right - left;
            if (w < 220) return;
            const int maxLines = 7;
            const float zh = 21;
            var lines = new List<(string Text, Entry Entry, bool Next, float Fade)>();
            for (int k = Math.Min(readCount, mind.Log.Count) - 1; k >= 0 && lines.Count < maxLines; k--)
            {
                var e = mind.Log[k];
                var parts = Wrap($"{e.Source.Name}, {L("Zyklus", "cycle")} {e.Section}: {e.Text}", 15, w - 24 - 14, 3);
                if (lines.Count + parts.Count > maxLines) break;
                float fresh = Fresh(e);
                lines.InsertRange(0, parts.Select((t, j) => (t, e, j > 0, fresh)));
            }
            if (lines.Count == 0) return;
            Panel(left, py, w, ButtonHeight);
            float ty = py + (ButtonHeight - maxLines * zh) / 2 + (maxLines - lines.Count) * zh;
            foreach (var z in lines)
            {
                // A new entry fades in.
                float old = drawFade;
                drawFade = old * z.Fade;
                if (!z.Next) EntryMark(z.Entry, new Vector2(left + 15, Midline(ty, 15)), 2.8f);
                Text(z.Text, left + 27, ty, 15, z == lines[^1] ? Ivory : Gray);
                drawFade = old;
                ty += zh;
            }
        }

        /// <summary>All actions as buttons, so that only the mouse is needed.</summary>
        void DrawButtonBar(float x, float y)
        {
            Panel(x, y, ButtonWidth, ButtonHeight);
            // Playback, speed, volume and the manual camera tour.
            if (IconButton(x + 14, y + 4, paused ? Icon.Play : Icon.Pause, paused, paused ? L("Weiter", "Play") : "Pause")) paused = !paused;
            SpeedSlider(x + 52, y + 12, 140);
            if (ValueButton(x + 208, y + 4, 52, SpeedText, paused || HeldBack ? Gold : Aqua,
                    HeldBack ? L($"Eingestellt sind {SpeedOf(speed)}, die Texte der KI reichen gerade für {SpeedText}", $"Set to {SpeedOf(speed)}, the AI's texts are enough for {SpeedText} right now") : L("Zurück auf 1×", "Back to 1×")))
            { speed = SpeedDefault; paused = false; }
            VolumeSlider(x + 306, y + 16, 76);
            if (IconButton(x + 393, y + 4, Icon.Camera, Touring, Touring ? L("Kamerafahrt stoppen", "Stop camera tour") : Remote >= FarOut ? L("Kamerafahrt über die Besonderheiten starten", "Start camera tour of the sights") : L("Kamerafahrt starten", "Start camera tour")))
            {
                if (Touring) InterruptTour();
                else StartTour();
            }

            // The first row: where you are, the wide view, the bare picture, and the local AI with its state.
            // Each button gets the room its label needs, and what is left over is shared out evenly.
            bool youActive = selected?.Reality.IsThis == true;
            string mine = L("Meine Realität", "My reality"), wide = zoomTarget == 95 ? L("Unendlichkeit", "Infinity") : L("Übersicht", "Overview");
            string hide = L("Ausblenden", "Hide UI"), aiLabel = L("Lokale KI", "Local AI");
            float[] room = { TextWidth(mine, 13) + 25, TextWidth(L("Übersicht", "Overview"), 13) + 25, TextWidth(hide, 13) + 25, TextWidth(aiLabel, 13) + 25 };
            float spare = (ButtonWidth - 28 - 3 * 7 - room.Sum()) / 4, bx = x + 14;
            float Next(int k) { float at = bx; bx += room[k] + spare + 7; return at; }
            // One size for the whole row: the usual one where every label fits with its icon, otherwise the small one.
            float font = TextWidth(mine, 14.5f) + 26 <= room[0] + spare && TextWidth(wide, 14.5f) + 26 <= room[1] + spare
                      && TextWidth(hide, 14) + 26 <= room[2] + spare && TextWidth(aiLabel, 14) + 26 <= room[3] + spare ? 0 : 13;
            if (DockButton("bMine", Next(0), y + 38, room[0] + spare, mine, youActive, font))
            {
                // A second click closes the panel again (the camera stays).
                if (youActive) selected = null;
                else SelectReality(bubbles.Values.FirstOrDefault(b => b.Reality.IsThis && !b.Returning));
            }
            float overviewAt = Next(1);
            if (DockButton("bOverview", overviewAt, y + 38, room[1] + spare, wide, false, font)) Overview(zoomTarget == 95);
            ExpanseMark(overviewAt + room[1] + spare - 9, y + 38 + 7);
            if (DockButton("hideUi", Next(2), y + 38, room[2] + spare, hide, false, font)) cleanView = true;
            // Windows only: a small language model on this computer writes additional events (see LocalAi.cs).
            if (DockButton("bAi", Next(3), y + 38, room[3] + spare, aiLabel, ai && !aiBook, font)) ToggleAi();

            // The four places to go to share one size of label, like the row above.
            string thesesLabel = L("Die Thesen", "The theses"), proofLabel = L("Der Beweis", "The proof"), memoryLabel = L("Nachklang", "Afterglow"), bookLabel = L("Das Buch", "The book");
            float placeFont = new[] { thesesLabel, proofLabel, memoryLabel, bookLabel }.All(label => TextWidth(label, 14) + 26 <= 95) ? 0 : 13;
            if (DockButton("bTheses", x + 14, y + 74, 96, thesesLabel, false, placeFont)) ToggleTheses();
            if (DockButton("bProof", x + 117, y + 74, 96, proofLabel, false, placeFont)) proof = true;
            if (DockButton("bMemory", x + 220, y + 74, 96, memoryLabel, false, placeFont)) OpenMemory();
            AfterglowMark(x + 220 + 96 - 9, y + 74 + 7);
            // The book of discoveries (see Book.cs): a small star on the button while it holds something new.
            if (DockButton("bBook", x + 323, y + 74, 95, bookLabel, false, placeFont)) ToggleBook();
            BookMark(x + 323 + 95 - 9, y + 74 + 7);

            // The language button names the language you switch to. Beside it the text size (signs only, the words are in
            // their hints), the person's own music and the help. The three with words share the room that is left.
            const float SizeKey = 44;
            float word = (ButtonWidth - 28 - 4 * 7 - 2 * SizeKey) / 3, third = x + 14 + word + 7;
            if (DockButton("bLang", x + 14, y + 110, word, Lang.English ? "Deutsch" : "English", false, placeFont)) Lang.English = !Lang.English;
            if (DockButton("bFontMinus", third, y + 110, SizeKey, "", hint: L("Schrift kleiner", "Smaller text"))) preferredUi = MathF.Max(0.6f, ui - FontStep);
            if (DockButton("bFontPlus", third + SizeKey + 7, y + 110, SizeKey, "", hint: L("Schrift größer", "Larger text"))) preferredUi = MathF.Min(3f, ui + FontStep);
            if (DockButton("bMusic", x + ButtonWidth - 14 - 2 * word - 7, y + 110, word, L("Musik", "Music"), musicOpen, placeFont)) ToggleMusic();
            if (DockButton("bHelp", x + ButtonWidth - 14 - word, y + 110, word, L("Hilfe", "Help"), help, placeFont)) { help = !help; helpPress = false; ai = false; helpBook = null; }
            HelpMark(x + ButtonWidth - 14 - 9, y + 110 + 7);

            // What the local AI is doing, in words (see Dock.cs).
            AiLine(x + 14, y + 144, ButtonWidth - 28);
        }

        enum Icon { Pause, Play, Camera }

        /// <summary>A text without a frame that can be clicked, like the multiplier behind the speed slider.</summary>
        bool ValueButton(float x, float y, float w, string text, Color color, string hint)
        {
            var f = new Rectangle(x, y, w, 24);
            uiAreasNew.Add(f);
            bool hovered = Raylib.CheckCollisionPointRec(Mouse, f);
            if (hovered) pointerHand = true;
            float glow = Hover(("value", x, y), hovered);
            if (glow > 0) Raylib.DrawRectangleRounded(f, .48f, 6, Faded(Alpha(new Color(39, 67, 93, 255), glow)));
            Text(text, x + (w - TextWidth(text, 14)) / 2, y + 4, 14, Mix(color, Color.White, glow));
            if (glow > 0) Hint(x + w / 2, y, hint, glow);
            bool clicked = Clicked(f);
            if (clicked) audio.Play(Sfx.Click);
            return clicked;
        }

        void Hint(float cx, float y, string hint, float strength = 1)
        {
            float w = TextWidth(hint, 14) + 22, hx = Math.Clamp(cx - w / 2, 4, LogicalWidth - w - 4), hy = y - 34;
            float old = drawFade;
            drawFade = old * strength;
            Raylib.DrawRectangleRounded(new Rectangle(hx, hy, w, 26), .4f, 6, Faded(new Color(14, 17, 38, 245)));
            Text(hint, hx + 11, hy + 5, 14, Ivory);
            drawFade = old;
        }

        /// <summary>A small clickable symbol without a frame (like the sound bars); the hint shows on hover.</summary>
        bool IconButton(float x, float y, Icon icon, bool active, string hint)
        {
            var f = new Rectangle(x, y, 26, 24);
            uiAreasNew.Add(f);
            bool hovered = Raylib.CheckCollisionPointRec(Mouse, f);
            if (hovered) pointerHand = true;
            float glow = Hover(("icon", x, y), hovered);
            if (glow > 0) Raylib.DrawRectangleRounded(f, .48f, 6, Faded(Alpha(new Color(39, 67, 93, 255), glow)));
            var c = Faded(Mix(active ? Gold : Aqua, Color.White, glow));
            float cx = x + 13, cy = y + 12;
            switch (icon)
            {
                case Icon.Camera:
                    DrawGlyph(new(cx,cy),.83f,Glyph.Camera,c);
                    break;
                case Icon.Pause:
                    Raylib.DrawRectangleRec(new Rectangle(cx - 5, cy - 6, 3.5f, 12), c);
                    Raylib.DrawRectangleRec(new Rectangle(cx + 1.5f, cy - 6, 3.5f, 12), c);
                    break;
                case Icon.Play:
                    Raylib.DrawTriangle(new Vector2(cx - 4, cy - 7), new Vector2(cx - 4, cy + 7), new Vector2(cx + 7, cy), c);
                    break;
            }
            if (glow > 0) Hint(x + 13, y, hint, glow);
            bool clicked = Clicked(f);
            if (clicked) audio.Play(Sfx.Click);
            return clicked;
        }

        /// <summary>Right: the selected reality. The history fills the space down to the buttons.</summary>
        static Color PathColor(PathKind kind) => kind switch
        {
            PathKind.Dark => new Color(255, 155, 146, 255),
            PathKind.Turn => new Color(120, 220, 200, 255),
            PathKind.Alien => new Color(200, 150, 255, 255),
            PathKind.Belief => new Color(196, 202, 226, 255),   // pale, like something that stands still
            _ => new Color(255, 215, 140, 255),
        };

        void DrawRealityPanel(Reality i, float x, float y, float h)
        {
            float w = RightWidth, inner = w - 28;
            h = MathF.Max(h, 1);
            Panel(x, y, w, h, SeeThrough);
            Text(i.Name, x + 16, y + 10, 25, i.IsThis ? Blue : Ivory);
            // A rare reality: its name beside it (the sentence that says its rule stands in the log, where it arose).
            if (i.Rarity != Rarity.None) Text(Shorten("· " + Rare.Of(i.Rarity).Name, 15, inner - TextWidth(i.Name, 25) - 12), x + 24 + TextWidth(i.Name, 25), y + 19, 15, RareGold);
            Rule(x + 16, y + 60, inner - 4, 1);
            if (i.IsThis) Text(L("Die Realität, die du gerade erlebst", "The reality you are experiencing right now"), x + 14, y + 40, 15, Gray);
            else
            {
                string label = L("Lebenspfad: ", "Life path: ");
                Text(label, x + 14, y + 40, 15, Gray);
                float lw = TextWidth(label, 15);
                Text(Shorten(i.LifePath, 15, inner - lw), x + 14 + lw, y + 40, 15, PathColor(i.Course.Kind));
            }
            // The current stage of the life path, from baby to the evening of life. This reality has no phases,
            // so everything below it moves up one line.
            if (i.HasPhases)
            {
                // Long stages wrap onto a second line, everything below then slides down a bit.
                var stageLines = Wrap($"{i.PhaseName}: {i.Stage}", 16, inner, 2);
                for (int z = 0; z < stageLines.Count; z++)
                    Text(stageLines[z], x + 14 + (z > 0 ? 12 : 0), y + 62 + z * 20, 16, PathColor(i.Course.Kind));
                if (stageLines.Count > 1) { y += 20; h -= 20; }
            }
            else { y -= 22; h += 22; }
            string state = i.State switch
            {
                State.Sleeping => Say(i, "schläft, ruht und wechselwirkt mit nichts", "asleep, resting and interacting with nothing"),
                State.Reporting => Say(i, "wird müde, meldet sich beim Geist zurück", "getting tired, reporting back to the Mind"),
                State.Completed => Say(i, "abgeschlossen", "completed"),
                State.Aborted => Say(i, "Suizid, Bluescreen ohne Ergebnis", "suicide, blue screen without a result"),
                _ => i.Waiting ? Say(i, "wartet, bis die lokale KI weitergeschrieben hat", "waiting until the local AI has written on")
                    : i.Dreaming ? Say(i, "träumt und wacht nie auf", "dreaming, and never wakes")
                    : i.Rarity == Rarity.Moment ? Say(i, "ein einziger, sehr langer Moment", "one single, very long moment")
                    : i.NightMode > 0 ? Say(i, "wach, Licht im Nachtmodus", "awake, light in night mode") : Say(i, "wach", "awake"),
            };
            if (i.Rarity == Rarity.Backwards) state += L(" · lebt rückwärts", " · living backwards");
            if (i.Rarity == Rarity.Colourless && i.Colour < 1) state += L(" · sucht die Farben", " · looking for the colours");
            if (i.Rarity == Rarity.Music) state += L(" · hört nur Musik", " · hears only music");
            if (i.Rarity == Rarity.Returner) state += L(" · erinnert sich", " · remembers");
            if (i.Open != null && !i.Alien) state += L(" · eine Geschichte ist offen", " · one story is open");
            Text(Shorten($"{L("Zustand", "State")}: {state}", 16, inner), x + 14, y + 86, 16, Ivory);
            Text(Shorten(L($"Subjektive Zeit: {i.SubjectiveTime} von {i.Physics.Lifespan} Zyklen", $"Subjective time: {i.SubjectiveTime} of {i.Physics.Lifespan} cycles"), 16, inner), x + 14, y + 108, 16, Ivory);

            Text($"Mindset {i.Mindset:+0.00;-0.00; 0.00}", x + 14, y + 134, 16, Ivory);
            // You can move the mindset of your own reality with the mouse. During sleep it rests.
            if (i.IsThis && !i.Resting) i.Steer(Slider(x + 150, y + 140, 220, i.Attitude, MindsetColor(i.Mindset), i.Mindset));
            else Bar(x + 150, y + 140, 220, i.Mindset, MindsetColor(i.Mindset));
            Text(L("Festhängen", "Stuck"), x + 14, y + 156, 16, Ivory);
            Rule(x + 150, y + 162, 220, 8);
            Raylib.DrawRectangleRec(new Rectangle(x + 150, y + 162, 220 * (float)Math.Clamp(i.Fixation, 0, 1), 8), new Color(120, 140, 255, 255));

            Text(Shorten(L($"Gute Ereignisse: {i.GoodCount}   Schlechte: {i.BadCount}   Erkenntnis: {i.Insight:0.0}", $"Good events: {i.GoodCount}   Bad: {i.BadCount}   Insight: {i.Insight:0.0}"), 15, inner), x + 14, y + 182, 15, Ivory);

            var ph = i.Physics;
            Text(i.IsThis ? L("Physik (fest, unsere Naturkonstanten)", "Physics (fixed, our constants of nature)") : L("Physik (fest, nur in dieser Realität)", "Physics (fixed, only in this reality)"), x + 14, y + 210, 17, Gold);
            if (i.IsThis)
            {
                // Your own reality runs with the real constants of nature.
                Text(Shorten(L("Lichtgeschwindigkeit c = 299 792 458 m/s", "Speed of light c = 299,792,458 m/s"), 15, inner), x + 14, y + 232, 15, Gray);
                Text(Shorten(L("Gravitationskonstante G = 6,674·10⁻¹¹ m³/(kg·s²)", "Gravitational constant G = 6.674·10⁻¹¹ m³/(kg·s²)"), 15, inner), x + 14, y + 250, 15, Gray);
                Text(Shorten(L("Planck h = 6,626·10⁻³⁴ J·s · Feinstruktur α ≈ 1/137,036", "Planck h = 6.626·10⁻³⁴ J·s · fine structure α ≈ 1/137.036"), 15, inner), x + 14, y + 268, 15, Gray);
            }
            else
            {
                Text(Shorten(L($"Gravitation {ph.Gravity:0.00} · Lichtgeschw. {ph.LightSpeed:0.00} c", $"Gravity {ph.Gravity:0.00} · speed of light {ph.LightSpeed:0.00} c"), 15, inner), x + 14, y + 232, 15, Gray);
                Text(Shorten(L($"Elastizität {ph.Elasticity:0.00} · Rauschen {ph.Noise:0.00}", $"Elasticity {ph.Elasticity:0.00} · noise {ph.Noise:0.00}"), 15, inner), x + 14, y + 250, 15, Gray);
                Text(Shorten(L($"Mindset-Kopplung {ph.MindsetCoupling:0.00} · Ereignisdichte {ph.EventDensity:0.00}", $"Mindset coupling {ph.MindsetCoupling:0.00} · event density {ph.EventDensity:0.00}"), 15, inner), x + 14, y + 268, 15, Gray);
            }
            double chance = Math.Clamp(0.5 + i.Mindset * ph.MindsetCoupling, 0, 1);
            Text(L($"Chance auf Gutes gerade: etwa {chance:P0}", $"Chance of something good right now: about {chance:P0}"), x + 14, y + 290, 15, Ivory);
            if (i.Premonition != null) Text(Shorten(L($"Kreisender Gedanke: „{i.Premonition.Thought}“", $"Circling thought: “{i.Premonition.Thought}”"), 15, inner), x + 14, y + 310, 15, new Color(130, 220, 240, 255));
            else if (i.Alien) Text(Shorten(L("Für das, was hier geschieht, hat unsere Sprache keine Wörter.", "Our language has no words for what happens here."), 14, inner), x + 14, y + 310, 14, Alpha(PathColor(PathKind.Alien), 0.8f));
            // While the local AI draws: the manner this reality draws in, once something of it can be seen (see Dialects.cs).
            else if (LocalAi.Sketching && i.Signs.MannerName() is { } manner)
                Text(Shorten((i.Signs.Like is { } like ? L($"Handschrift von {like}: ", $"Handwriting of {like}: ") : L("Handschrift: ", "Handwriting: ")) + manner, 14, inner), x + 14, y + 310, 14, new Color(255, 220, 155, 255));

            // The mindset over the life so far, with the phases and every good and bad event.
            Text(L("Mindset im Lebensverlauf", "Mindset over this life"), x + 14, y + 334, 17, Gold);
            if (bubbles.TryGetValue(i, out var bubble)) DrawMoodChart(bubble, x + 14, y + 358, inner, 46);
            Text(L("Verlauf", "History"), x + 14, y + 414, 17, Gold);
            float ly = y + 438;
            int space = Math.Max(0, (int)((y + h - 8 - ly) / 21));
            foreach (var e in i.History.TakeLast(space).Reverse())
            {
                RightText($"{e.Section}", x + 36, ly, 14, Dim);
                EntryMark(e, new Vector2(x + 49, Midline(ly, 14)), 2.6f);
                Text(Shorten(e.Text, 14, inner - 46), x + 60, ly, 14, Gray);
                ly += 21;
            }
        }

        void DrawBallPanel(LightBall b, float x, float y)
        {
            float w = RightWidth, inner = w - 28;
            Panel(x, y, w, 262, SeeThrough);
            Text(b.IsYou ? L("Dein Geist", "Your mind") : b.Name, x + 14, y + 10, 26, b.IsYou ? Gold : Ivory);
            Text(Shorten(b.IsYou ? L("Auch dein Geist ist einer der vielen.", "Your mind, too, is one of many.") : L("Ein Geist in der Ferne, als heller Lichtball", "A mind in the distance, as a bright ball of light"), 15, inner), x + 14, y + 40, 15, Gray);
            Text(L("Übung", "Practice"), x + 14, y + 70, 16, Ivory);
            Raylib.DrawRectangleRec(new Rectangle(x + 150, y + 76, 220, 8), new Color(40, 42, 60, 255));
            Raylib.DrawRectangleRec(new Rectangle(x + 150, y + 76, 220 * (float)b.Skill, 8), new Color(255, 235, 190, 255));
            Text($"{b.Skill:P0}", x + 100, y + 70, 16, Ivory);
            Text(Shorten(L($"Interaktionsversuche: {b.Attempts}, davon getroffen: {b.Hit}", $"Interaction attempts: {b.Attempts}, of which hit: {b.Hit}"), 16, inner), x + 14, y + 96, 16, Ivory);
            Text(Shorten(L($"Mit diesem Geist interagiert worden: {b.Received}-mal", $"Others interacted with this mind: {b.Received}×"), 16, inner), x + 14, y + 118, 16, Ivory);
            float ty = y + 152;
            foreach (var z in Wrap(L("Wir können miteinander interagieren, aber wir üben noch und finden gerade heraus, wie das alles funktioniert.",
                                     "We can interact with each other, but we are still practising and only just finding out how it all works."), 15, inner, 3))
            {
                Text(z, x + 14, ty, 15, Gray);
                ty += 18;
            }
            if (Button(x + 14, y + 216, inner, 32, b.IsYou ? L("Mit einem fernen Geist interagieren", "Interact with a distant mind") : L("Mit diesem Geist interagieren", "Interact with this mind"))) Interact();
        }

        /// <summary>
        /// "The proof cannot be described in our language. Only analogies help."
        /// That is why the view here shows no words, only shapes.
        /// </summary>
        void Centered(string s, float middle, float y, int size, Color color) => Text(s, middle - TextWidth(s, size) / 2, y, size, color);

        void DrawProof()
        {
            int viewWidth = LogicalWidth, viewHeight = LogicalHeight;
            Raylib.DrawRectangle(0, 0, viewWidth, viewHeight, new Color(2, 2, 8, (int)(235 * drawFade)));
            var noise = new Random(7);
            float t = viewTime * 0.3f;
            for (int z = 0; z < 5; z++)
                for (int s = 0; s < 9; s++)
                {
                    float cx = viewWidth / 2 - 360 + s * 90, cy = viewHeight / 2 - 190 + z * 80;
                    var color = Raylib.ColorFromHSV(30 + noise.Next(0, 40), 0.4f, 1f);
                    int parts = noise.Next(2, 5);
                    for (int k = 0; k < parts; k++)
                    {
                        float a = (float)noise.NextDouble() * MathF.Tau + t * (noise.Next(2) * 2 - 1);
                        float l = 12 + (float)noise.NextDouble() * 20;
                        var p0 = new Vector2(cx, cy) + new Vector2(MathF.Cos(a), MathF.Sin(a)) * l;
                        var p1 = new Vector2(cx, cy) + new Vector2(MathF.Cos(a + 2.2f), MathF.Sin(a + 2.2f)) * l * 0.7f;
                        Raylib.DrawLineEx(p0, p1, 2, Alpha(color, 0.85f * drawFade));
                        if (noise.Next(3) == 0) Raylib.DrawCircleLines((int)p0.X, (int)p0.Y, 5, Alpha(color, drawFade));
                    }
                }
            Centered(L("Der Beweis", "The proof"), viewWidth / 2, viewHeight / 2 - 290, 30, new Color(255, 230, 200, 255));
            Centered(L("In dieser Realität gibt es keine vernünftigen Wörter dafür. Nur Analogien.", "In this reality there are no proper words for it. Only analogies."), viewWidth / 2, viewHeight / 2 + 236, 18, new Color(190, 190, 210, 255));
            uiAreasNew.Add(new Rectangle(0, 0, viewWidth, viewHeight));
            pointerHand = true;
            Centered(L("Klicken, um zurückzukehren", "Click to return"), viewWidth / 2, viewHeight / 2 + 286, 15, new Color(140, 210, 255, 255));
            // A click anywhere closes the proof (but not the same click that opened it).
            if (!inputOff && Raylib.IsMouseButtonReleased(MouseButton.Left) && proofOnPress) proof = false;
        }
    }
}
