// MindSim 3D: a walkable presentation of the theory.
// Mouse-only controls: drag = rotate, mouse wheel = zoom, click = pick a reality or a Self,
// everything else via the buttons at the bottom right and in the panels.
// Keyboard shortcuts are available in addition: 0-4, N, D, S, B, H, +/-, arrow up/down.
using System.Numerics;
using Raylib_cs;
using MindSim;

string? screenshot = null, focus = null; double warmup = 0;
for (int i = 0; i < args.Length - 1; i++)
    if (args[i] == "--screenshot")
    {
        screenshot = args[i + 1];
        warmup = args.Length > i + 2 && double.TryParse(args[i + 2], out var v) ? v : 40;
        focus = args.Length > i + 3 ? args[i + 3] : null;   // "feedback", "sleep", "farewell", "alien", "dark", "evening", "bluescreen", "help" or "proof" for preview images
    }

new View().Run(screenshot, warmup, focus);

namespace MindSim
{
    /// <summary>Everything that only belongs to the display of a reality (position, particles, sparks).</summary>
    class Bubble
    {
        public required Reality Reality;
        public float OrbitRadius, Tilt, Node, Phase, Angle;
        public float Light = 1, Size = 0, Pulse;
        public float Sleep;          // 0 = awake, 1 = fully at rest (soft transition for the resting animation)
        public float StreamTimer;       // until the next light point of the feedback stream
        public float StreamRest;       // how long the short feedback stream keeps flowing (seconds)
        public bool Dissolved;         // on farewell: the bubble has contracted completely
        public float MarkTimer;     // until the next rising "z" during sleep
        public Vector3 Position;
        public Vector3[] Particles = new Vector3[36];
        public Vector3[] Velocity = new Vector3[36];
        public Vector3[] RestPlace = new Vector3[36];   // where the particles lie down during sleep
        public bool Returning; public float ReturnT;
        public bool Bluescreen;       // Abort: the bubble freezes, turns blue and goes out. Nothing travels to the Self.
        public const float Radius = 1.5f;
    }

    record struct Spark(Vector3 Pos, Vector3 Velocity, Color Color, float Life);
    record struct LightPulse(Bubble Target, float T, bool Outbound);
    record struct QuantumPair(Bubble Sender, Bubble Target, float T);
    record struct InteractionFlight(Interaction Interaction, int Sender, int Target, Vector3 Deflection, float T, float Duration);
    record struct ReturnFlow(Bubble Sender, float T, float Duration, float Rotation, Color Color);
    record struct SleepMark(Bubble Sender, Vector3 Offset, float T);

    class View
    {
        Self self = null!;
        readonly Random r = new();
        readonly Dictionary<Reality, Bubble> bubbles = new();
        readonly List<Spark> sparks = new();
        readonly List<LightPulse> pulses = new();
        readonly List<QuantumPair> quantum = new();
        readonly List<(Vector3 Pos, float Size)> stars = new();
        Community community;
        readonly List<InteractionFlight> flights = new();
        readonly List<ReturnFlow> returnFlows = new();
        readonly List<SleepMark> sleepMarks = new();
        Vector3[] ballPlace = Array.Empty<Vector3>(), wobble = Array.Empty<Vector3>(), wobbleVelocity = Array.Empty<Vector3>();
        float[] ballFlash = Array.Empty<float>();
        int[] ballMoons = Array.Empty<int>();
        float[] ballAngle = Array.Empty<float>(), ballDistance = Array.Empty<float>(), ballHeight = Array.Empty<float>(), ballDrift = Array.Empty<float>();
        int? selectedBall;

        // Font: a separate set of letters with hinting is created for every pixel size (see Typography.cs).
        readonly Dictionary<int, GlyphSet?> glyphSets = new();
        readonly Dictionary<int, Font> fonts = new();   // fallback if FreeType is missing
        string? fontPath;
        static readonly int[] codepoints = Enumerable.Range(32, 95).Concat("äöüÄÖÜß„“…·–−×→↑↓≈∞%ΞΨΩЖ".Select(c => (int)c)).Distinct().ToArray();
        float ui = 1;   // scale of the interface (follows the Windows display scaling, adjustable with font −/+)
        const float FontStep = 0.1f;

        // Mouse control: interface areas of the last frame, so that clicks on them do not rotate the 3D view.
        List<Rectangle> uiAreas = new(), uiAreasNew = new();
        Vector2 pressStart;          // where the left mouse button was pressed (logical pixels)
        bool pressOnUi, draggingCamera, proofOnPress, pointerHand;
        Vector2 Mouse => Raylib.GetMousePosition() / ui;
        Camera3D camera;
        float yaw = 0.6f, pitch = 0.35f, distance = 26f, selfPulse;
        Bubble? selected;
        Vector2 clickStart;
        // Speed: continuous and exponential. 1× is the default (two steps slower than the former "Normal").
        const double SpeedDefault = 0.24, SpeedMin = 0.02, SpeedMax = 4, SpeedStep = 1.25;
        static readonly double[] speedKeys = { 0.1, 0.24, 0.6, 1.6 };
        double speed = SpeedDefault;
        bool paused;
        double Rate => paused ? 0 : speed;
        string SpeedText => paused ? "Pause" : $"{speed / SpeedDefault:0.0#}×";
        bool proof, help;   // The help only opens on request.
        float viewTime;

        public View()
        {
            NewSelf();

            for (int i = 0; i < 700; i++)
            {
                var d = Vector3.Normalize(new Vector3(Rnd(-1, 1), Rnd(-1, 1), Rnd(-1, 1)));
                stars.Add((d * Rnd(90, 160), Rnd(0.05f, 0.25f)));
            }
            // "There is not only me, but many others. They appeared to me as bright balls of light."
            // Light ball 0 is your own Self in the middle, the others float in the distance.
            community = new Community(r, 6);
            int n = community.Balls.Count;
            ballPlace = new Vector3[n]; wobble = new Vector3[n]; wobbleVelocity = new Vector3[n]; ballFlash = new float[n]; ballMoons = new int[n];
            ballAngle = new float[n]; ballDistance = new float[n]; ballHeight = new float[n]; ballDrift = new float[n];
            for (int i = 1; i < n; i++)
            {
                ballAngle[i] = i * MathF.Tau / (n - 1) + 0.4f;
                ballDistance[i] = Rnd(36, 50);
                ballHeight[i] = Rnd(-10, 10);
                ballDrift[i] = Rnd(0.012f, 0.03f) * (r.Next(2) == 0 ? -1 : 1);
                ballMoons[i] = r.Next(3, 9);
            }
            MoveLightBalls(0);
        }

        void NewSelf()
        {
            self = new Self(r.Next());
            self.Started += NewBubble;
            self.Computed += i => { if (bubbles.TryGetValue(i, out var b)) { pulses.Add(new(b, 0, true)); b.Pulse = 1; } };
            self.Completed += i => { if (bubbles.TryGetValue(i, out var b)) { b.Returning = true; if (selected == b) selected = null; } };
            self.Aborted += i =>
            {
                if (!bubbles.TryGetValue(i, out var b)) return;
                b.Returning = b.Bluescreen = true;
                b.StreamRest = 0;
                returnFlows.RemoveAll(f => f.Sender == b);
                if (selected == b) selected = null;
            };
            self.Echo += (sender, target, _) => { if (bubbles.TryGetValue(sender, out var a) && bubbles.TryGetValue(target, out var b)) quantum.Add(new(a, b, 0)); };
            // Before falling asleep: the first light point of the feedback stream starts immediately.
            self.ReportedBack += rm => { if (bubbles.TryGetValue(rm.Sender, out var b)) { b.StreamTimer = 1; b.StreamRest = 0.8f; } };
            foreach (var i in self.Active) NewBubble(i);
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
            };
            b.Angle = b.Phase;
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

        public void Run(string? screenshot, double warmup, string? focus)
        {
            Raylib.SetConfigFlags(ConfigFlags.Msaa4xHint | ConfigFlags.ResizableWindow);
            Raylib.InitWindow(1500, 900, "MindSim 3D: Das Selbst und seine Realitäten");
            Raylib.SetTargetFPS(60);
            fontPath = FindFont();
            FitToScreen();
            camera = new Camera3D(Vector3.Zero, Vector3.Zero, Vector3.UnitY, 45, CameraProjection.Perspective);

            if (screenshot != null)
            {
                // For preview images: compute ahead for a while, then save an image.
                selected = bubbles.Values.First(b => b.Reality.IsThis);
                if (focus == "bluescreen") Reality.AbortChance = 0.05;   // only for the preview image
                for (int f = 0; f < warmup * 60; f++) Update(1 / 60f);
                // If requested, keep computing until a reality is just reporting back or sleeping, and show it.
                Bubble? FocusBubble() => focus switch
                {
                    "feedback" => bubbles.Values.FirstOrDefault(b => !b.Returning && b.Reality.State == State.Reporting && returnFlows.Count(f => f.Sender == b) >= 5),
                    "farewell" => bubbles.Values.FirstOrDefault(b => b.Returning && !b.Bluescreen && b.ReturnT > 0.3f),
                    "bluescreen" => bubbles.Values.FirstOrDefault(b => b.Bluescreen && b.ReturnT > 0.3f),
                    "alien" => bubbles.Values.FirstOrDefault(b => !b.Returning && b.Reality.Course.Kind == PathKind.Alien && b.Reality.Phase >= 1),
                    "evening" => bubbles.Values.FirstOrDefault(b => !b.Returning && b.Reality.HasPhases && b.Reality.Phase == 4),
                    "dark" => bubbles.Values.FirstOrDefault(b => !b.Returning && b.Reality.Course.Kind == PathKind.Dark && b.Reality.Phase >= 3),
                    "sleep" => bubbles.Values.FirstOrDefault(b => !b.Returning && b.Reality.Resting && b.Sleep > 0.95f && sleepMarks.Count(a => a.Sender == b) >= 2),
                    _ => null,
                };
                for (int f = 0; focus != null && f < 120 * 60 && FocusBubble() == null; f++) Update(1 / 60f);
                if (FocusBubble() is { } g) { selected = g.Returning ? null : g; distance = focus == "sleep" ? 16 : 22; camera.Target = g.Position * 0.6f; Update(0); }
                help = focus == "help";
                if (help) selected = null;
                proof = focus == "proof";
                for (int f = 0; f < 3; f++) Draw();
                Raylib.TakeScreenshot(screenshot);
                Raylib.CloseWindow();
                return;
            }

            while (!Raylib.WindowShouldClose())
            {
                Input();
                Update(Raylib.GetFrameTime());
                Draw();
            }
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

        GlyphSet? GlyphSetFor(int pixel)
        {
            if (!glyphSets.TryGetValue(pixel, out var s))
            {
                s = fontPath != null ? GlyphSet.Load(fontPath, pixel, codepoints) : null;
                glyphSets[pixel] = s;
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

        // ---------------------------------------------------------------- Input

        void Input()
        {
            if (Raylib.IsMouseButtonPressed(MouseButton.Left) || Raylib.IsMouseButtonPressed(MouseButton.Right))
            {
                clickStart = Raylib.GetMousePosition();
                pressStart = Mouse;
                pressOnUi = proof || uiAreas.Any(f => Raylib.CheckCollisionPointRec(Mouse, f));
                draggingCamera = !pressOnUi;
                proofOnPress = proof;
            }
            if (draggingCamera && (Raylib.IsMouseButtonDown(MouseButton.Left) || Raylib.IsMouseButtonDown(MouseButton.Right)))
            {
                var d = Raylib.GetMouseDelta();
                yaw += d.X * 0.005f;
                pitch = Math.Clamp(pitch + d.Y * 0.005f, -1.3f, 1.3f);
            }
            // A click (without dragging) into the scene selects, a click into the void returns to the overview.
            if (draggingCamera && Raylib.IsMouseButtonReleased(MouseButton.Left) && Vector2.Distance(clickStart, Raylib.GetMousePosition()) < 5) Pick();
            if (!proof) distance = Math.Clamp(distance - Raylib.GetMouseWheelMove() * 3f, 6, 140);

            if (Raylib.IsKeyPressed(KeyboardKey.Zero) || Raylib.IsKeyPressed(KeyboardKey.Space)) paused = !paused;
            for (int k = 1; k <= 4; k++) if (Raylib.IsKeyPressed(KeyboardKey.Zero + k)) { speed = speedKeys[k - 1]; paused = false; }
            if (Raylib.IsKeyPressed(KeyboardKey.B)) proof = !proof;
            if (Raylib.IsKeyPressed(KeyboardKey.H)) help = !help;
            if (Raylib.IsKeyPressed(KeyboardKey.Equal) || Raylib.IsKeyPressed(KeyboardKey.KpAdd) || Raylib.IsKeyPressed(KeyboardKey.RightBracket)) ui = MathF.Min(3f, ui + FontStep);
            if (Raylib.IsKeyPressed(KeyboardKey.Minus) || Raylib.IsKeyPressed(KeyboardKey.KpSubtract) || Raylib.IsKeyPressed(KeyboardKey.Slash)) ui = MathF.Max(0.6f, ui - FontStep);
            if (Raylib.IsKeyPressed(KeyboardKey.D)) { selected = bubbles.Values.FirstOrDefault(b => b.Reality.IsThis && !b.Returning); selectedBall = null; }
            if (Raylib.IsKeyPressed(KeyboardKey.S)) Interact();
            if (Raylib.IsKeyPressed(KeyboardKey.N)) NewReality();

            // During sleep the mindset rests too.
            var you = self.Active.FirstOrDefault(i => i.IsThis);
            if (you != null && !you.Resting)
            {
                float dt = Raylib.GetFrameTime();
                if (Raylib.IsKeyDown(KeyboardKey.Up)) you.Mindset = Math.Clamp(you.Mindset + dt * 0.6, -1, 1);
                if (Raylib.IsKeyDown(KeyboardKey.Down)) you.Mindset = Math.Clamp(you.Mindset - dt * 0.6, -1, 1);
            }
        }

        /// <summary>You practise along: your Self interacts with the selected Self, otherwise a random one.</summary>
        void Interact()
        {
            int target = selectedBall is int g && g > 0 ? g : r.Next(1, community.Balls.Count);
            StartFlight(community.Interact(community.Balls[0], community.Balls[target]));
        }

        void NewReality() { if (self.Active.Count < self.MaxActive) self.StartRandom(); }

        void Pick()
        {
            var ray = Raylib.GetScreenToWorldRay(Raylib.GetMousePosition(), camera);
            selected = bubbles.Values
                .Where(b => !b.Returning && Raylib.GetRayCollisionSphere(ray, b.Position, Bubble.Radius * b.Size).Hit)
                .OrderBy(b => Vector3.Distance(camera.Position, b.Position))
                .FirstOrDefault();
            selectedBall = null;
            if (selected != null) return;
            for (int i = 0; i < ballPlace.Length; i++)
                if (Raylib.GetRayCollisionSphere(ray, BallPos(i), i == 0 ? 2.2f : 2.6f).Hit) { selectedBall = i; break; }
        }

        Vector3 BallPos(int i) => ballPlace[i] + wobble[i];

        void StartFlight(Interaction s)
        {
            int sender = community.Balls.IndexOf(s.Sender), target = community.Balls.IndexOf(s.Target);
            // A failed attempt flies past the target.
            var deflection = s.Hit ? Vector3.Zero : Vector3.Normalize(new Vector3(Rnd(-1, 1), Rnd(-1, 1), Rnd(-1, 1))) * Rnd(6, 11);
            float duration = Vector3.Distance(ballPlace[sender], ballPlace[target]) / 22f;
            flights.Add(new(s, sender, target, deflection, 0, duration));
        }

        /// <summary>The Selves in the distance buzz around slowly: wide, leisurely orbits with small loops.</summary>
        void MoveLightBalls(float dt)
        {
            float t = viewTime;
            for (int i = 1; i < ballPlace.Length; i++)
            {
                ballAngle[i] += dt * ballDrift[i];
                float d = ballDistance[i] + MathF.Sin(t * 0.07f + i * 1.3f) * 5;
                float y = ballHeight[i] + MathF.Sin(t * 0.05f + i * 2.1f) * 5;
                var loop = new Vector3(MathF.Sin(t * 0.23f + i), MathF.Sin(t * 0.19f + i * 2) * 0.6f, MathF.Cos(t * 0.21f + i)) * 1.6f;
                ballPlace[i] = new Vector3(MathF.Cos(ballAngle[i]) * d, y, MathF.Sin(ballAngle[i]) * d) + loop;
            }
        }

        void UpdateLightBalls(float dt)
        {
            MoveLightBalls(dt);
            var fresh = community.Practise(Rate * dt * 1.8);
            if (fresh != null) StartFlight(fresh);

            for (int k = flights.Count - 1; k >= 0; k--)
            {
                var f = flights[k];
                f.T += dt / f.Duration;
                if (f.T >= 1)
                {
                    if (f.Interaction.Hit)
                    {
                        // Hit: the light ball wobbles, gently or violently depending on the force, and lights up briefly.
                        var direction = Vector3.Normalize(ballPlace[f.Target] - ballPlace[f.Sender] + new Vector3(0.01f, 0, 0));
                        wobbleVelocity[f.Target] += direction * (float)f.Interaction.Strength * 6f;
                        ballFlash[f.Target] = 1;
                        if (f.Target == 0) selfPulse = MathF.Max(selfPulse, 0.6f * (float)f.Interaction.Strength);
                    }
                    flights.RemoveAt(k);
                }
                else flights[k] = f;
            }

            for (int i = 0; i < wobble.Length; i++)
            {
                // Damped spring: after the interaction the light ball swings back to its place.
                wobbleVelocity[i] += (-wobble[i] * 12f - wobbleVelocity[i] * 2.5f) * dt;
                wobble[i] += wobbleVelocity[i] * dt;
                ballFlash[i] = MathF.Max(0, ballFlash[i] - dt * 1.2f);
            }
        }

        // ---------------------------------------------------------------- Update

        void Update(float dt)
        {
            viewTime += dt;
            if (!proof) self.Compute(Rate * dt);
            // New realities appear at the pace of the speed: at 1× about every 30 seconds (random).
            if (!proof && !paused) self.Spawn(dt * speed / SpeedDefault);
            selfPulse = MathF.Max(0, selfPulse - dt);

            UpdateLightBalls(dt);
            var target = selected?.Position ?? (selectedBall is int gb ? BallPos(gb) : Vector3.Zero);
            camera.Target = Vector3.Lerp(camera.Target, target * 0.6f, MathF.Min(1, dt * 2));
            camera.Position = camera.Target + new Vector3(MathF.Cos(pitch) * MathF.Sin(yaw), MathF.Sin(pitch), MathF.Cos(pitch) * MathF.Cos(yaw)) * distance;

            // Sparks emitted by the Self: good events golden, bad ones dark red.
            while (self.Log.Count > readCount) Happening(self.Log[readCount++]);
            if (readCount > 150) { self.Log.RemoveRange(0, 50); readCount -= 50; }

            foreach (var b in bubbles.Values.ToList()) UpdateBubble(b, dt);

            for (int k = sparks.Count - 1; k >= 0; k--)
            {
                var f = sparks[k];
                f.Life -= dt; f.Pos += f.Velocity * dt; f.Velocity *= 1 - dt * 1.5f;
                if (f.Life <= 0) sparks.RemoveAt(k); else sparks[k] = f;
            }
            for (int k = pulses.Count - 1; k >= 0; k--)
            {
                var p = pulses[k]; p.T += dt * 2.2f;
                if (p.T >= 1) pulses.RemoveAt(k); else pulses[k] = p;
            }
            for (int k = quantum.Count - 1; k >= 0; k--)
            {
                var q = quantum[k]; q.T += dt * 0.5f;
                if (q.T >= 1) quantum.RemoveAt(k); else quantum[k] = q;
            }
            // Feedback stream: when a light point reaches the Self, it lights up very slightly.
            for (int k = returnFlows.Count - 1; k >= 0; k--)
            {
                var f = returnFlows[k]; f.T += dt / f.Duration;
                if (f.T >= 1 || !bubbles.ContainsKey(f.Sender.Reality)) { if (f.T >= 1) selfPulse = MathF.Max(selfPulse, 0.22f); returnFlows.RemoveAt(k); }
                else returnFlows[k] = f;
            }
            for (int k = sleepMarks.Count - 1; k >= 0; k--)
            {
                var a = sleepMarks[k]; a.T += dt / 3.4f;
                if (a.T >= 1 || !bubbles.ContainsKey(a.Sender.Reality)) sleepMarks.RemoveAt(k); else sleepMarks[k] = a;
            }
        }

        int readCount;

        void Happening(Entry e)
        {
            if (!bubbles.TryGetValue(e.Source, out var b) || e.Kind == Kind.Signal) return;
            var color = e.Kind == Kind.Good ? new Color(255, 205, 80, 255) : new Color(200, 40, 50, 255);
            for (int k = 0; k < 14; k++)
            {
                var d = Vector3.Normalize(new Vector3(Rnd(-1, 1), Rnd(-1, 1), Rnd(-1, 1)));
                sparks.Add(new(b.Position + d * Bubble.Radius, d * Rnd(1.5f, 4f), color, Rnd(0.6f, 1.4f)));
            }
        }

        void UpdateBubble(Bubble b, float dt)
        {
            var i = b.Reality;

            if (b.Bluescreen)
            {
                // Blue screen: everything freezes (the particles no longer move), the bubble turns blue,
                // in the end it collapses like an old screen being switched off. No light travels to the Self.
                b.ReturnT += dt / 3.6f;
                b.Size = b.ReturnT < 0.75f ? 1 : MathF.Max(0, 1 - Smooth((b.ReturnT - 0.75f) / 0.25f));
                if (b.ReturnT >= 1) bubbles.Remove(i);
                return;
            }

            if (b.Returning)
            {
                // Farewell: the bubble contracts glowing, its particles swirl to the center,
                // then the result travels to the Self as a ball of light.
                b.ReturnT += dt / 3.2f;
                float contracted = Math.Clamp(b.ReturnT / 0.4f, 0, 1);
                b.Size = 1 - Smooth(contracted);
                var rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, dt * (1.5f + 8 * contracted));
                for (int k = 0; k < b.Particles.Length; k++) b.Particles[k] = Vector3.Transform(b.Particles[k], rotation);
                if (contracted >= 1 && !b.Dissolved)
                {
                    b.Dissolved = true;
                    for (int k = 0; k < 26; k++)
                    {
                        var d = Vector3.Normalize(new Vector3(Rnd(-1, 1), Rnd(-1, 1), Rnd(-1, 1)));
                        sparks.Add(new(b.Position, d * Rnd(1.5f, 4.5f), new Color(255, 240, 200, 255), Rnd(0.6f, 1.3f)));
                    }
                }
                if (b.ReturnT >= 1) { bubbles.Remove(i); selfPulse = 1.2f; }
                return;
            }

            b.Size = MathF.Min(1, b.Size + dt * 0.7f);
            b.Pulse = MathF.Max(0, b.Pulse - dt * 3);
            bool resting = i.Resting;
            b.Sleep = resting ? MathF.Min(1, b.Sleep + dt * 0.6f) : MathF.Max(0, b.Sleep - dt * 1.5f);

            // The orbit only moves with the subjective time of the reality. While it sleeps, it stands still.
            float targetAngle = b.Phase + i.SubjectiveTime * 0.09f;
            b.Angle += (targetAngle - b.Angle) * MathF.Min(1, dt * 1.5f);
            var p = new Vector3(MathF.Cos(b.Angle) * b.OrbitRadius, 0, MathF.Sin(b.Angle) * b.OrbitRadius);
            p = Vector3.Transform(p, Quaternion.CreateFromAxisAngle(Vector3.UnitX, b.Tilt) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, b.Node));
            b.Position = p;

            // Light: when falling asleep it slowly sinks, during sleep it breathes calmly. In night mode it drops immediately.
            float targetLight = i.NightMode > 0 ? 0.12f
                            : resting ? 0.3f + 0.07f * Breath(b)
                            : i.State == State.Reporting ? 0.7f : 1f;
            if (i.NightMode > 0) b.Light = targetLight;
            else b.Light += (targetLight - b.Light) * MathF.Min(1, dt * 0.8f);

            // Shortly before falling asleep: the feedback flows as a stream of small light points to the Self.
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
                float breath = Breath(b);
                for (int k = 0; k < b.Particles.Length; k++)
                {
                    var target = b.RestPlace[k] + new Vector3(0, breath * 0.05f + MathF.Sin(viewTime * 0.8f + k) * 0.015f, 0);
                    b.Particles[k] = Vector3.Lerp(b.Particles[k], target, MathF.Min(1, dt * 0.9f));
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
            float g = (float)ph.Gravity * 0.12f, c = (float)ph.LightSpeed * 1.4f, el = (float)ph.Elasticity;
            float inner = Bubble.Radius * 0.85f;
            for (int k = 0; k < b.Particles.Length; k++)
            {
                var v = b.Velocity[k];
                v.Y -= g * dt;
                if (v.Length() > c) v = Vector3.Normalize(v) * c;
                if (v.Length() < 0.2f) v += new Vector3(Rnd(-1, 1), Rnd(0, 2), Rnd(-1, 1)) * 0.5f;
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
            Raylib.BeginMode3D(camera);

            foreach (var (pos, gr) in stars) Raylib.DrawSphereEx(pos, gr, 3, 4, new Color(180, 190, 230, 200));
            DrawLightBalls();
            DrawSelf();

            foreach (var b in bubbles.Values)
            {
                if (b.Size <= 0.01f) continue;
                // Life thread: the Self computes this reality.
                // With a blue screen it is torn.
                if (!b.Bluescreen)
                    Raylib.DrawLine3D(Vector3.Zero, b.Position, Alpha(Raylib.ColorFromHSV(b.Reality.Physics.Hue, 0.4f, 0.9f), 0.18f + b.Light * 0.15f));
                // Particles
                var tf = Brighten(Raylib.ColorFromHSV(b.Reality.Physics.Hue, 0.7f, 1f), 0.25f + 0.75f * b.Light);
                foreach (var t in b.Particles) Raylib.DrawSphereEx(b.Position + t * b.Size, 0.06f * b.Size, 4, 5, tf);
            }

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
            Rlgl.EnableDepthMask();

            // Returning results: first a flash where the bubble was, then the ball of light on its way to the Self.
            foreach (var b in bubbles.Values.Where(b => b.Returning && !b.Bluescreen))
            {
                float contracted = Math.Clamp(b.ReturnT / 0.4f, 0, 1);
                float flash = contracted < 1 ? contracted * contracted : MathF.Max(0, 1 - (b.ReturnT - 0.4f) * 4);
                float way = Smooth(Math.Clamp((b.ReturnT - 0.35f) / 0.65f, 0, 1));
                var pos = Vector3.Lerp(b.Position, Vector3.Zero, way);
                float sphere = 0.1f + 0.25f * MathF.Min(1, contracted * 1.3f);
                Raylib.DrawSphereEx(pos, sphere, 10, 10, Color.White);
                if (way > 0) Raylib.DrawLine3D(b.Position, pos, new Color(255, 255, 255, (int)(120 * (1 - way))));
                Rlgl.DisableDepthMask();
                Raylib.BeginBlendMode(BlendMode.Additive);
                Raylib.DrawSphereEx(b.Position, Bubble.Radius * (0.4f + 0.9f * flash), 14, 14, new Color(255, 235, 200, (int)(90 * flash)));
                Raylib.DrawSphereEx(pos, sphere * 3, 10, 10, new Color(255, 240, 210, 50));
                Raylib.EndBlendMode();
                Rlgl.EnableDepthMask();
            }

            // Quantum echoes: entangled wavy line between two realities ("possibly").
            foreach (var q in quantum)
            {
                Vector3 a = q.Sender.Position, z = q.Target.Position;
                var cross = Vector3.Normalize(Vector3.Cross(z - a, Vector3.UnitY) + new Vector3(0.001f, 0, 0));
                Vector3 old = a;
                for (int s = 1; s <= 40; s++)
                {
                    float u = s / 40f;
                    var fresh = Vector3.Lerp(a, z, u) + cross * MathF.Sin(u * 30 - viewTime * 10) * 0.35f * MathF.Sin(u * MathF.PI)
                              + Vector3.UnitY * MathF.Sin(u * MathF.PI) * 2.5f;
                    float bright = MathF.Max(0, 1 - MathF.Abs(u - q.T) * 4);
                    Raylib.DrawLine3D(old, fresh, new Color(80, 240, 255, (int)(40 + 215 * bright)));
                    old = fresh;
                }
            }

            foreach (var f in sparks) Raylib.DrawSphereEx(f.Pos, 0.07f, 4, 4, Alpha(f.Color, Math.Clamp(f.Life, 0, 1)));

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
                    Raylib.DrawSphereEx(b.Position, rb, 18, 18, Alpha(BluescreenBlue, 0.55f * flicker));
                    Raylib.DrawSphereWires(b.Position, rb * 1.02f, 8, 12, Alpha(new Color(150, 190, 255, 255), 0.5f * flicker));
                    continue;
                }
                // During sleep the shell rises and falls gently with the breath.
                float breath = Breath(b) * b.Sleep;
                float rad = Bubble.Radius * b.Size * (1 + b.Pulse * 0.04f + breath * 0.05f);
                var aura = Mix(MindsetColor(i.Mindset), new Color(120, 140, 255, 255), b.Sleep * 0.7f);
                Raylib.DrawSphereEx(b.Position, rad, 18, 18, Alpha(Brighten(Raylib.ColorFromHSV(i.Physics.Hue, 0.5f, 0.6f), b.Light), 0.10f + 0.10f * b.Light));
                Raylib.DrawSphereWires(b.Position, rad * 1.02f, 8, 12, Alpha(Brighten(aura, 0.4f + 0.6f * b.Light), 0.25f + 0.35f * b.Light));
                Raylib.BeginBlendMode(BlendMode.Additive);
                Raylib.DrawSphereEx(b.Position, rad * 1.25f, 14, 14, Alpha(aura, 0.05f + 0.08f * b.Light * (float)Math.Abs(i.Mindset)));
                // Night-blue shimmer of rest, swelling and fading with the breath.
                if (b.Sleep > 0.01f)
                    Raylib.DrawSphereEx(b.Position, rad * 1.2f, 16, 16, Alpha(new Color(110, 130, 255, 255), (0.09f + 0.08f * (Breath(b) + 1) / 2) * b.Sleep));
                Raylib.EndBlendMode();
                if (b == selected) Raylib.DrawCircle3D(b.Position, rad * 1.45f, Vector3.UnitX, 90, Color.White);
                if (i.IsThis) Raylib.DrawCircle3D(b.Position, rad * 1.3f, Vector3.UnitX, 90 + viewTime * 20, new Color(120, 200, 255, 200));
            }
            Rlgl.EnableDepthMask();
            Raylib.EndMode3D();

            // The interface is drawn in "logical" pixels and scaled up with ui.
            uiAreasNew.Clear();
            pointerHand = false;
            Rlgl.PushMatrix();
            Rlgl.Scalef(ui, ui, 1);
            DrawLabels();
            if (proof) DrawProof();
            else DrawInterface();
            Rlgl.PopMatrix();
            (uiAreas, uiAreasNew) = (uiAreasNew, uiAreas);
            Raylib.SetMouseCursor(pointerHand ? MouseCursor.PointingHand : draggingCamera && Raylib.IsMouseButtonDown(MouseButton.Left) ? MouseCursor.ResizeAll : MouseCursor.Default);
            Raylib.EndDrawing();
        }

        static float Smooth(float t) => t * t * (3 - 2 * t);

        static readonly Color BluescreenBlue = new(0, 90, 200, 255);

        /// <summary>
        /// The blue screen above an aborted reality: a blue image with ":(" and interference stripes.
        /// At the end it contracts to a line and a dot, like an old tube screen being switched off.
        /// </summary>
        void DrawBluescreen(Bubble b)
        {
            if (Vector3.Dot(b.Position - camera.Position, camera.Target - camera.Position) < 0) return;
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
                Text("Realität angehalten", rect.X + w * 0.1f, rect.Y + h * 0.1f + large * 1.2f, small, new Color(225, 235, 255, 255));
                Text("kein Ergebnis", rect.X + w * 0.1f, rect.Y + h * 0.1f + large * 1.2f + small * 1.4f, small, new Color(190, 210, 255, 255));
            }
            if (width < 1) Raylib.DrawCircleV(middle, 2.5f * (1 - width) + 1, new Color(220, 235, 255, (int)(255 * width)));
        }

        /// <summary>Calm breath of a sleeping reality, about every four and a half seconds, from −1 to 1.</summary>
        float Breath(Bubble b) => MathF.Sin(viewTime * MathF.Tau / 4.5f + b.Phase);

        /// <summary>Place of a light point in the feedback stream: from the bubble along the life thread to the Self, slightly winding.</summary>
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

        void DrawSelf()
        {
            float p = MathF.Sin(viewTime * 1.3f) * 0.08f + selfPulse * 0.35f;
            var o = wobble[0];
            Raylib.DrawSphereEx(o, 2.0f + p, 32, 32, new Color(255, 245, 225, 255));
            Rlgl.DisableDepthMask();
            Raylib.BeginBlendMode(BlendMode.Additive);
            for (int k = 1; k <= 4; k++)
                Raylib.DrawSphereEx(o, 2.0f + p + k * 0.35f, 24, 24, new Color(255, 190, 120, 14 - k * 3));
            Raylib.EndBlendMode();
            Rlgl.EnableDepthMask();
            for (int k = 0; k < 3; k++)
            {
                Rlgl.PushMatrix();
                Rlgl.Rotatef(viewTime * (8 + k * 5), k == 1 ? 1 : 0, 1, k == 2 ? 1 : 0);
                Raylib.DrawCircle3D(o, 3.2f + k * 0.5f, Vector3.UnitX, 90, new Color(255, 220, 170, 110));
                Rlgl.PopMatrix();
            }
            if (ballFlash[0] > 0 || selectedBall == 0)
                Raylib.DrawCircle3D(o, 4.8f + ballFlash[0], Vector3.UnitX, 90, new Color(255, 255, 255, (int)(80 + 175 * ballFlash[0])));
        }

        /// <summary>The other Selves as bright light balls, each with its own small realities.</summary>
        void DrawLightBalls()
        {
            for (int i = 1; i < ballPlace.Length; i++)
            {
                var pos = BallPos(i);
                var color = Raylib.ColorFromHSV(community.Balls[i].Hue, 0.25f, 1f);
                float flash = ballFlash[i];
                Raylib.DrawSphereEx(pos, 1.5f + flash * 0.4f, 16, 16, Brighten(color, 1.1f));
                Rlgl.DisableDepthMask();
                Raylib.BeginBlendMode(BlendMode.Additive);
                for (int k = 1; k <= 3; k++)
                    Raylib.DrawSphereEx(pos, 1.5f + k * 0.7f + flash, 14, 14, Alpha(color, (0.10f + flash * 0.15f) / k));
                Raylib.EndBlendMode();
                Rlgl.EnableDepthMask();
                for (int m = 0; m < ballMoons[i]; m++)
                {
                    float a = viewTime * (0.1f + m * 0.03f) + m * 1.7f;
                    var mp = pos + new Vector3(MathF.Cos(a) * (3 + m * 0.6f), MathF.Sin(a * 0.7f + m), MathF.Sin(a) * (3 + m * 0.6f));
                    Raylib.DrawSphereEx(mp, 0.18f, 6, 6, Alpha(color, 0.6f));
                }
                if (selectedBall == i) Raylib.DrawCircle3D(pos, 3.6f, Vector3.UnitX, 90, Color.White);
            }

            // Interaction in flight: a light thread with a bright head. Missed attempts fade out behind the target.
            foreach (var f in flights)
            {
                Vector3 a = BallPos(f.Sender), z = BallPos(f.Target) + f.Deflection;
                Vector3 Orbit(float u) => Vector3.Lerp(a, z, u) + Vector3.UnitY * MathF.Sin(u * MathF.PI) * 4f;
                float head = Smooth(Math.Clamp(f.T, 0, 1));
                float ending = f.Interaction.Hit ? 1 : 1 - Math.Max(0, f.T - 0.7f) / 0.3f;
                var color = Raylib.ColorFromHSV(f.Interaction.Sender.Hue, 0.3f, 1f);
                Vector3 old = Orbit(Math.Max(0, head - 0.25f));
                for (int s = 1; s <= 12; s++)
                {
                    float u = Math.Max(0, head - 0.25f) + (head - Math.Max(0, head - 0.25f)) * s / 12f;
                    var fresh = Orbit(u);
                    Raylib.DrawLine3D(old, fresh, Alpha(color, ending * s / 12f));
                    Raylib.DrawSphereEx(fresh, 0.08f + 0.22f * s / 12f, 6, 6, Alpha(color, ending * s / 14f));
                    old = fresh;
                }
                var headPos = Orbit(head);
                Raylib.DrawSphereEx(headPos, 0.5f, 10, 10, Alpha(Color.White, ending));
                Raylib.BeginBlendMode(BlendMode.Additive);
                Raylib.DrawSphereEx(headPos, 1.3f, 10, 10, Alpha(color, 0.25f * ending));
                Raylib.EndBlendMode();
            }
        }

        static readonly Color Gold = new(255, 225, 190, 255), Ivory = new(235, 235, 245, 255), Gray = new(170, 175, 200, 255),
                              Dim = new(130, 135, 165, 255), Blue = new(140, 210, 255, 255);
        const float Margin = 14, Gap = 12, LeftWidth = 330, RightWidth = 400, ButtonWidth = 432, ButtonHeight = 142;

        int Pixel(float size) => Math.Max(6, (int)MathF.Round(size * ui));

        void Text(string s, float x, float y, float size, Color color)
        {
            // At exactly the required pixel size, rasterized with hinting and set 1:1 onto whole screen pixels:
            // that keeps the text sharp.
            int pixel = Pixel(size);
            int sx = (int)MathF.Round(x * ui), sy = (int)MathF.Round(y * ui);
            var glyphSet = GlyphSetFor(pixel);
            if (glyphSet != null)
            {
                Rlgl.PushMatrix();
                Rlgl.LoadIdentity();   // real screen pixels instead of the scaled interface
                glyphSet.Draw(s, sx, sy, color);
                Rlgl.PopMatrix();
            }
            else Raylib.DrawTextEx(FontFor(pixel), s, new Vector2(sx / ui, sy / ui), pixel / ui, 0, color);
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

        void DrawLabels()
        {
            foreach (var b in bubbles.Values)
                if (b.Bluescreen) DrawBluescreen(b);
            foreach (var a in sleepMarks)
            {
                if (a.Sender.Returning || Vector3.Dot(a.Sender.Position - camera.Position, camera.Target - camera.Position) < 0) continue;
                var p = OnScreen(SleepMarkPlace(a));
                float visible = MathF.Sin(a.T * MathF.PI) * a.Sender.Sleep;
                Text("z", p.X, p.Y, 14 + a.T * 12, new Color(170, 190, 255, (int)(230 * visible)));
            }
            var sp = OnScreen(new Vector3(0, 3.2f, 0) + wobble[0]);
            Text("Das Selbst", sp.X - 38, sp.Y - 10, 18, new Color(255, 230, 200, 230));
            foreach (var b in bubbles.Values)
            {
                if (b.Returning || Vector3.Dot(b.Position - camera.Position, camera.Target - camera.Position) < 0) continue;
                var s = OnScreen(b.Position + new Vector3(0, Bubble.Radius + 0.5f, 0));
                var i = b.Reality;
                string extra = i.State switch
                {
                    State.Sleeping => "  · schläft",
                    State.Reporting => "  · meldet sich zurück",
                    _ => i.NightMode > 0 ? "  · Nachtmodus" : "",
                };
                var color = i.IsThis ? Blue : new Color(220, 220, 235, 220);
                Text(i.Name + extra, s.X - 40, s.Y - 18, 16, color);
                string phase = i.HasPhases ? $" · {i.PhaseName}" : "";
                Text($"Zyklus {i.SubjectiveTime}/{i.Physics.Lifespan}{phase}", s.X - 40, s.Y - 2, 13, new Color(160, 165, 190, 200));
            }
        }

        void Panel(float x, float y, float w, float h)
        {
            var f = new Rectangle(x, y, w, h);
            uiAreasNew.Add(f);
            Raylib.DrawRectangleRounded(f, 12 / MathF.Max(1, MathF.Min(w, h)), 6, new Color(10, 12, 28, 215));
        }

        bool Clicked(Rectangle f) =>
            Raylib.IsMouseButtonReleased(MouseButton.Left) && pressOnUi &&
            Raylib.CheckCollisionPointRec(pressStart, f) && Raylib.CheckCollisionPointRec(Mouse, f);

        /// <summary>A button to click. Returns true if it was just clicked.</summary>
        bool Button(float x, float y, float w, float h, string text, bool active = false)
        {
            var f = new Rectangle(x, y, w, h);
            uiAreasNew.Add(f);
            bool hovered = Raylib.CheckCollisionPointRec(Mouse, f);
            bool pressed = hovered && pressOnUi && Raylib.IsMouseButtonDown(MouseButton.Left) && Raylib.CheckCollisionPointRec(pressStart, f);
            if (hovered) pointerHand = true;
            var ground = active ? new Color(70, 105, 185, 240) : pressed ? new Color(75, 85, 140, 240) : hovered ? new Color(48, 56, 100, 240) : new Color(28, 32, 60, 240);
            Raylib.DrawRectangleRounded(f, 0.35f, 6, ground);
            Raylib.DrawRectangleRoundedLinesEx(f, 0.35f, 6, 1, active || hovered ? new Color(150, 170, 230, 255) : new Color(80, 90, 140, 255));
            float g = 15;
            string t = Shorten(text, g, w - 8);
            Text(t, x + (w - TextWidth(t, g)) / 2, y + (h - g * 1.25f) / 2, g, active || hovered ? Color.White : new Color(215, 220, 240, 255));
            return Clicked(f);
        }

        /// <summary>Continuous slider for the speed, exponential: every equal distance doubles (or multiplies) the speed.</summary>
        void SpeedSlider(float x, float y, float w)
        {
            var f = new Rectangle(x - 8, y - 10, w + 16, 28);
            uiAreasNew.Add(f);
            bool hovered = Raylib.CheckCollisionPointRec(Mouse, f);
            if (hovered) pointerHand = true;
            double span = Math.Log(SpeedMax / SpeedMin);
            if (pressOnUi && Raylib.IsMouseButtonDown(MouseButton.Left) && Raylib.CheckCollisionPointRec(pressStart, f))
            {
                double fraction = Math.Clamp((Mouse.X - x) / w, 0, 1);
                speed = SpeedMin * Math.Exp(fraction * span);
                paused = false;
                pointerHand = true;
            }
            float a = (float)(Math.Log(speed / SpeedMin) / span);
            var color = paused ? new Color(110, 115, 140, 255) : new Color(110, 150, 240, 255);
            Raylib.DrawRectangleRec(new Rectangle(x, y, w, 8), new Color(40, 42, 60, 255));
            Raylib.DrawRectangleRec(new Rectangle(x, y, w * a, 8), color);
            // marker at the 1× default
            float s = x + w * (float)(Math.Log(SpeedDefault / SpeedMin) / span);
            Raylib.DrawRectangleRec(new Rectangle(s - 1, y - 3, 2, 14), new Color(200, 205, 230, 255));
            Raylib.DrawCircleV(new Vector2(x + w * a, y + 4), hovered ? 9 : 8, Color.White);
            Raylib.DrawCircleV(new Vector2(x + w * a, y + 4), hovered ? 6 : 5, color);
        }

        /// <summary>A slider from -1 to +1 that can be dragged with the mouse.</summary>
        double Slider(float x, float y, float w, double value, Color color)
        {
            var f = new Rectangle(x - 8, y - 8, w + 16, 24);
            uiAreasNew.Add(f);
            bool hovered = Raylib.CheckCollisionPointRec(Mouse, f);
            if (hovered) pointerHand = true;
            if (pressOnUi && Raylib.IsMouseButtonDown(MouseButton.Left) && Raylib.CheckCollisionPointRec(pressStart, f))
            {
                value = Math.Clamp((Mouse.X - x) / w * 2 - 1, -1, 1);
                pointerHand = true;
            }
            Bar(x, y, w, value, color);
            float kx = x + (float)(value + 1) / 2 * w;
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
        // Left: the Self, below it the results all the way down. Right: the selected reality or the
        // selected Self, below it the buttons. Top middle: the Selves practising. Bottom middle: the log.

        void DrawInterface()
        {
            int viewWidth = LogicalWidth, viewHeight = LogicalHeight;

            float belowSelf = DrawSelfPanel(Margin, Margin, LeftWidth);
            DrawStatus(Margin, belowSelf + Gap, LeftWidth, viewHeight - Margin - (belowSelf + Gap));

            float rightX = viewWidth - Margin - RightWidth, buttonTop = viewHeight - Margin - ButtonHeight;
            if (selected != null) DrawRealityPanel(selected.Reality, rightX, Margin, buttonTop - Gap - Margin);
            else if (selectedBall is int gb) DrawBallPanel(community.Balls[gb], rightX, Margin);
            DrawButtonBar(viewWidth - Margin - ButtonWidth, buttonTop);

            float middleLeft = Margin + LeftWidth + Gap;
            float middleRight = selected != null || selectedBall != null ? rightX - Gap : viewWidth - Margin;
            DrawSkill(viewWidth, middleLeft, middleRight);
            DrawLog(middleLeft, viewWidth - Margin - ButtonWidth - Gap, viewHeight);

            if (help) DrawHelp(viewWidth, middleLeft, middleRight);
        }

        float DrawSelfPanel(float x, float y, float w)
        {
            float inner = w - 28;
            var clock = Wrap("Es gibt keine globale Uhr. Jede Realität zählt nur ihre eigene, subjektive Zeit. Das Selbst verteilt Rechenschritte in wechselndem Rhythmus.", 14, inner);
            var distant = Wrap("Die hellen Lichtbälle: Selbste in der Ferne.", 14, inner);
            float h = 204 + clock.Count * 17 + 6 + distant.Count * 17 + 8;
            Panel(x, y, w, h);
            Text("Das Selbst", x + 14, y + 10, 26, Gold);
            Text(Shorten("Das eigentliche Ich, das alle Realitäten rechnet.", 14, inner), x + 14, y + 42, 14, Gray);
            float zy = y + 66;
            foreach (var z in new[]
            {
                $"Laufende Realitäten: {self.Active.Count}",
                $"Abgeschlossene Realitäten: {self.Results.Count}",
                $"Rückmeldungen vor dem Schlaf: {self.FeedbackCount}",
                $"Suizide (Bluescreen): {self.Aborts}",
                $"Gesammelte Erkenntnis: {self.TotalInsight:0.0}",
                $"Geschwindigkeit: {SpeedText}",
            })
            {
                Text(Shorten(z, 17, inner), x + 14, zy, 17, Ivory);
                zy += 22;
            }
            zy = y + 204;
            foreach (var z in clock) { Text(z, x + 14, zy, 14, Gray); zy += 17; }
            zy += 6;
            foreach (var z in distant) { Text(z, x + 14, zy, 14, Gray); zy += 17; }
            return y + h;
        }

        /// <summary>The results fill all the space down to the bottom. The newest is at the top.</summary>
        /// <summary>
        /// Bottom left: the state of all running realities at a glance. A click on a line selects the reality.
        /// If not all fit in detail (two lines), every reality is shown on one line.
        /// </summary>
        void DrawStatus(float x, float y, float w, float h)
        {
            if (h < 80) return;
            Panel(x, y, w, h);
            Text("Laufende Realitäten", x + 14, y + 10, 18, Gold);
            string count = $"{self.Active.Count}";
            Text(count, x + w - 14 - TextWidth(count, 16), y + 12, 16, Gray);
            float top = y + 40, bottom = y + h - 8, inner = w - 28;
            var list = self.Active.OrderByDescending(i => i.IsThis).ToList();
            bool detailed = list.Count * 44 <= bottom - top;
            float line = detailed ? 44 : 23;
            float zy = top;
            int shown = 0;
            foreach (var i in list)
            {
                if (zy + line > bottom - (shown < list.Count - 1 ? 16 : 0) && shown < list.Count - 1) break;
                if (!bubbles.TryGetValue(i, out var b)) continue;
                var field = new Rectangle(x + 6, zy - 2, w - 12, line - 2);
                uiAreasNew.Add(field);
                bool hovered = Raylib.CheckCollisionPointRec(Mouse, field);
                if (hovered) pointerHand = true;
                if (b == selected || hovered)
                    Raylib.DrawRectangleRounded(field, 0.25f, 4, b == selected ? new Color(50, 62, 110, 200) : new Color(34, 40, 72, 200));
                if (Clicked(field)) { selected = b; selectedBall = null; }

                // Dot in the color of the mindset, then name and state.
                Raylib.DrawCircleV(new Vector2(x + 20, zy + 9), 5, MindsetColor(i.Mindset));
                string state = i.State switch
                {
                    State.Sleeping => "schläft",
                    State.Reporting => "meldet zurück",
                    _ => i.NightMode > 0 ? "Nachtmodus" : "wach",
                };
                var zColor = i.State == State.Sleeping ? new Color(150, 165, 255, 255) : i.State == State.Reporting ? new Color(130, 220, 240, 255)
                    : i.NightMode > 0 ? new Color(120, 120, 150, 255) : Gray;
                float stateWidth = TextWidth(state, 14);
                Text(state, x + w - 14 - stateWidth, zy + 1, 14, zColor);
                float left = x + 32, space = x + w - 14 - stateWidth - 10 - left;
                string path = i.IsThis ? "dein Leben" : i.LifePath;
                if (detailed)
                {
                    Text(Shorten(i.Name, 15, space), left, zy, 15, i.IsThis ? Blue : Ivory);
                    string below = i.IsThis ? $"{path} · Zyklus {i.SubjectiveTime}/{i.Physics.Lifespan}" : $"{path} · {i.PhaseName}";
                    Text(Shorten(below, 13, x + w - 14 - left), left, zy + 19, 13, i.IsThis ? Gray : PathColor(i.Course.Kind));
                    // Thin bar: how far the reality is in its lifespan.
                    float viewWidth = x + w - 14 - left;
                    Raylib.DrawRectangleRec(new Rectangle(left, zy + 36, viewWidth, 2), new Color(40, 42, 64, 255));
                    Raylib.DrawRectangleRec(new Rectangle(left, zy + 36, viewWidth * Math.Clamp((float)i.SubjectiveTime / i.Physics.Lifespan, 0, 1), 2), new Color(200, 170, 110, 255));
                }
                else
                {
                    string brief = i.IsThis ? i.Name : $"{i.Name} · {i.LifePath} · {i.PhaseName}";
                    Text(Shorten(brief, 14, space), left, zy + 1, 14, i.IsThis ? Blue : Ivory);
                }
                zy += line;
                shown++;
            }
            int remainder = list.Count - shown;
            if (remainder > 0) Text($"… und {remainder} weitere", x + 14, bottom - 16, 13, Dim);
        }

        void DrawResults(float x, float y, float w, float h)
        {
            if (h < 80) return;
            Panel(x, y, w, h);
            Text("Zurückgemeldete Ergebnisse", x + 14, y + 10, 18, Gold);
            float top = y + 40, bottom = y + h - 10, inner = w - 28;
            var all = self.Results;
            if (all.Count == 0)
            {
                var lines = Wrap("Noch hat keine Realität ihr Ergebnis gefunden. Ist eine Realität abgeschlossen, wandert ihr Ergebnis als Lichtkugel zum Selbst und erscheint hier.", 14, inner, Math.Max(1, (int)((bottom - top) / 17)));
                foreach (var z in lines) { Text(z, x + 14, top, 14, Gray); top += 17; }
                return;
            }
            double best = Math.Max(0.1, all.Max(e => e.Insight));
            // If all fit in detail, every result gets more lines. Otherwise compact, so that as many as possible are visible.
            bool detailed = all.Count <= 12 && all.Sum(e => ResultHeight(e, inner, true)) <= bottom - top;
            float ey = top;
            int shown = 0;
            for (int k = all.Count - 1; k >= 0; k--)
            {
                var e = all[k];
                float eh = ResultHeight(e, inner, detailed);
                if (ey + eh - 8 > bottom - (k > 0 ? 18 : 0)) break;   // leave space at the bottom for "… and N older"
                DrawResult(e, x + 14, ey, inner, detailed, best);
                ey += eh;
                shown++;
            }
            int remainder = all.Count - shown;
            if (remainder > 0) Text(remainder == 1 ? "… und 1 älteres Ergebnis" : $"… und {remainder} ältere Ergebnisse", x + 14, bottom - 16, 13, Dim);
        }

        float ResultHeight(Result e, float width, bool detailed) =>
            detailed ? 25 + Wrap($"„{e.CoreExperience}“", 14, width, 2).Count * 17 + 16 + 12 : 25 + 17 + 10;

        void DrawResult(Result e, float x, float y, float width, bool detailed, double best)
        {
            string value = $"Erkenntnis {e.Insight:0.0}";
            float wb = TextWidth(value, 15);
            Text(Shorten($"{e.Reality} ({e.LifePath})", 15, width - wb - 10), x, y, 15, Ivory);
            Text(value, x + width - wb, y, 15, Gold);
            // Thin bar: insight compared to the best result so far.
            Raylib.DrawRectangleRec(new Rectangle(x, y + 19, width, 2), new Color(40, 42, 64, 255));
            Raylib.DrawRectangleRec(new Rectangle(x, y + 19, width * (float)Math.Clamp(e.Insight / best, 0, 1), 2), new Color(200, 170, 110, 255));
            float zy = y + 25;
            if (!detailed)
            {
                Text(Shorten($"„{e.CoreExperience}“", 14, width), x, zy, 14, Gray);
                return;
            }
            foreach (var z in Wrap($"„{e.CoreExperience}“", 14, width, 2)) { Text(z, x, zy, 14, Gray); zy += 17; }
            string right = $"Mindset {e.MindsetAtEnd:+0.00;-0.00;0.00}";
            float rb = TextWidth(right, 13);
            Text(Shorten($"{e.GoodCount} gut · {e.BadCount} schlecht · {e.SubjectiveTime} Zyklen", 13, width - rb - 10), x, zy, 13, Dim);
            Text(right, x + width - rb, zy, 13, Dim);
        }

        /// <summary>Top middle: the Selves practising interaction.</summary>
        void DrawSkill(int viewWidth, float left, float right)
        {
            float w = MathF.Min(500, right - left);
            if (w < 220) return;
            float mx = Math.Clamp(viewWidth / 2f - w / 2, left, right - w);
            // An interaction only appears in the list once it has arrived (or flown past).
            var interactions = community.History.Where(v => !flights.Any(f => ReferenceEquals(f.Interaction, v))).TakeLast(3).Reverse().ToList();
            Panel(mx, Margin, w, 52 + interactions.Count * 18);
            Text("Die Selbste üben", mx + 14, 22, 18, Gold);
            string cut = $"Übung im Schnitt: {community.AverageSkill:P0}";
            Text(cut, mx + w - 14 - TextWidth(cut, 14), 25, 14, Gray);
            float sy = 46;
            foreach (var s in interactions)
            {
                Text(Shorten(s.Text, 14, w - 28), mx + 14, sy, 14, s.Hit ? new Color(255, 245, 220, 255) : new Color(150, 150, 175, 255));
                sy += 18;
            }
        }

        /// <summary>Bottom middle: the log. Long entries are wrapped instead of cut off.</summary>
        void DrawLog(float left, float right, int viewHeight)
        {
            float w = MathF.Min(780, right - left);
            if (w < 220) return;
            const int maxLines = 7;
            const float zh = 19;
            var lines = new List<(string Text, Color Color, bool Next)>();
            for (int k = Math.Min(readCount, self.Log.Count) - 1; k >= 0 && lines.Count < maxLines; k--)
            {
                var e = self.Log[k];
                var f = e.Kind switch { Kind.Good => new Color(255, 210, 100, 255), Kind.Bad => new Color(240, 90, 90, 255), _ => new Color(130, 220, 240, 255) };
                var parts = Wrap($"{e.Source.Name}, Zyklus {e.Section}: {e.Text}", 15, w - 24 - 14, 3);
                if (lines.Count + parts.Count > maxLines) break;
                lines.InsertRange(0, parts.Select((t, j) => (t, f, j > 0)));
            }
            if (lines.Count == 0) return;
            float h = lines.Count * zh + 18, py = viewHeight - Margin - h;
            Panel(left, py, w, h);
            float ty = py + 9;
            foreach (var z in lines)
            {
                Text(z.Text, left + 12 + (z.Next ? 14 : 0), ty, 15, z.Color);
                ty += zh;
            }
        }

        void DrawHelp(int viewWidth, float left, float right)
        {
            // Short instructions, a click on them hides them.
            float w = MathF.Min(580, right - left);
            float hx = Math.Clamp(viewWidth / 2f - w / 2, left, MathF.Max(left, right - w)), hy = 140;
            string[] glyphSets =
            {
                "Mit gedrückter Maustaste ziehen: Ansicht drehen · Mausrad: zoomen",
                "Klick auf eine Realität oder ein Selbst: Details · Klick ins Leere: zurück",
                "Goldene Funken: Gutes · rote: Schlechtes · türkise Wellen: Quantenechos",
                "Lichtpunkte zum Selbst: Rückmeldung vor dem Schlaf · aufsteigende „z“: Die Realität schläft und ruht",
            };
            if (fontPath != null && GlyphSet.Error != null) glyphSets = glyphSets.Append($"Hinweis: Scharfe Schrift nicht verfügbar, {GlyphSet.Error}").ToArray();
            var lines = glyphSets.SelectMany(z => Wrap(z, 15, w - 28)).ToList();
            float h = 34 + lines.Count * 20 + 30;
            Panel(hx, hy, w, h);
            Text("So geht's", hx + 14, hy + 8, 18, Ivory);
            float ty = hy + 34;
            foreach (var z in lines) { Text(z, hx + 14, ty, 15, Gray); ty += 20; }
            Text("Klick auf diesen Hinweis blendet ihn aus.", hx + 14, ty + 6, 14, Blue);
            var f = new Rectangle(hx, hy, w, h);
            if (Raylib.CheckCollisionPointRec(Mouse, f)) pointerHand = true;
            if (Clicked(f)) help = false;
        }


        /// <summary>All actions as buttons, so that only the mouse is needed.</summary>
        void DrawButtonBar(float x, float y)
        {
            Panel(x, y, ButtonWidth, ButtonHeight);
            Text("Geschwindigkeit", x + 14, y + 8, 14, Gray);
            string value = SpeedText;
            Text(value, x + ButtonWidth - 14 - TextWidth(value, 14), y + 8, 14, paused ? Gold : Ivory);
            if (Button(x + 14, y + 28, 70, 28, "Pause", paused)) paused = !paused;
            // Reset sets the speed back to 1×.
            if (Button(x + 90, y + 28, 70, 28, "Reset")) { speed = SpeedDefault; paused = false; }
            if (Button(x + 166, y + 28, 30, 28, "−")) { speed = Math.Max(SpeedMin, speed / SpeedStep); paused = false; }
            SpeedSlider(x + 210, y + 38, ButtonWidth - 210 - 58);
            if (Button(x + ButtonWidth - 44, y + 28, 30, 28, "+")) { speed = Math.Min(SpeedMax, speed * SpeedStep); paused = false; }

            if (Button(x + 14, y + 66, 130, 28, "Neue Realität")) NewReality();
            bool youActive = selected?.Reality.IsThis == true;
            if (Button(x + 151, y + 66, 130, 28, "Meine Realität", youActive))
            {
                selected = bubbles.Values.FirstOrDefault(b => b.Reality.IsThis && !b.Returning);
                selectedBall = null;
            }
            if (Button(x + 288, y + 66, 130, 28, "Übersicht"))
            {
                selected = null; selectedBall = null; distance = 95;
            }

            if (Button(x + 14, y + 102, 110, 28, "Der Beweis")) proof = true;
            if (Button(x + 131, y + 102, 84, 28, "Schrift −")) ui = MathF.Max(0.6f, ui - FontStep);
            if (Button(x + 222, y + 102, 84, 28, "Schrift +")) ui = MathF.Min(3f, ui + FontStep);
            if (Button(x + 313, y + 102, 105, 28, "Hilfe", help)) help = !help;
        }

        /// <summary>Right: the selected reality. The history fills the space down to the buttons.</summary>
        static Color PathColor(PathKind kind) => kind switch
        {
            PathKind.Dark => new Color(240, 120, 110, 255),
            PathKind.Turn => new Color(120, 220, 200, 255),
            PathKind.Alien => new Color(200, 150, 255, 255),
            _ => new Color(255, 215, 140, 255),
        };

        void DrawRealityPanel(Reality i, float x, float y, float h)
        {
            float w = RightWidth, inner = w - 28;
            h = MathF.Max(h, 382);
            Panel(x, y, w, h);
            Text(i.Name, x + 14, y + 10, 26, i.IsThis ? Blue : Ivory);
            if (i.IsThis) Text("Die Realität, die du gerade erlebst", x + 14, y + 40, 15, Gray);
            else
            {
                Text("Lebenspfad: ", x + 14, y + 40, 15, Gray);
                float lw = TextWidth("Lebenspfad: ", 15);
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
                State.Sleeping => "schläft, ruht und wechselwirkt mit nichts",
                State.Reporting => "wird müde, meldet sich beim Selbst zurück",
                State.Completed => "abgeschlossen",
                State.Aborted => "Suizid, Bluescreen ohne Ergebnis",
                _ => i.NightMode > 0 ? "wach, Licht im Nachtmodus" : "wach",
            };
            Text(Shorten($"Zustand: {state}", 16, inner), x + 14, y + 86, 16, Ivory);
            Text(Shorten($"Subjektive Zeit: {i.SubjectiveTime} von {i.Physics.Lifespan} Zyklen", 16, inner), x + 14, y + 108, 16, Ivory);

            Text($"Mindset {i.Mindset:+0.00;-0.00; 0.00}", x + 14, y + 134, 16, Ivory);
            // You can move the mindset of your own reality with the mouse. During sleep it rests.
            if (i.IsThis && !i.Resting) i.Mindset = Slider(x + 150, y + 140, 220, i.Mindset, MindsetColor(i.Mindset));
            else Bar(x + 150, y + 140, 220, i.Mindset, MindsetColor(i.Mindset));
            Text("Festhängen", x + 14, y + 156, 16, Ivory);
            Bar(x + 150, y + 162, 220, i.Fixation, new Color(120, 140, 255, 255));

            Text(Shorten($"Gute Ereignisse: {i.GoodCount}   Schlechte: {i.BadCount}   Erkenntnis: {i.Insight:0.0}", 15, inner), x + 14, y + 182, 15, Ivory);

            var ph = i.Physics;
            Text(i.IsThis ? "Physik (fest, unsere Werte)" : "Physik (fest, nur in dieser Realität)", x + 14, y + 210, 17, Gold);
            Text(Shorten($"Gravitation {ph.Gravity:0.00} · Lichtgeschw. {ph.LightSpeed:0.00} c", 15, inner), x + 14, y + 232, 15, Gray);
            Text(Shorten($"Elastizität {ph.Elasticity:0.00} · Rauschen {ph.Noise:0.00}", 15, inner), x + 14, y + 250, 15, Gray);
            Text(Shorten($"Mindset-Kopplung {ph.MindsetCoupling:0.00} · Ereignisdichte {ph.EventDensity:0.00}", 15, inner), x + 14, y + 268, 15, Gray);
            double chance = Math.Clamp(0.5 + i.Mindset * ph.MindsetCoupling, 0, 1);
            Text($"Chance auf Gutes gerade: etwa {chance:P0}", x + 14, y + 290, 15, Ivory);
            if (i.Premonition != null) Text(Shorten($"Kreisender Gedanke: „{i.Premonition.Thought}“", 15, inner), x + 14, y + 310, 15, new Color(130, 220, 240, 255));

            Text("Verlauf", x + 14, y + 336, 17, Gold);
            float ly = y + 360;
            int space = Math.Max(1, (int)((y + h - 8 - ly) / 19));
            foreach (var e in i.History.TakeLast(space).Reverse())
            {
                var f = e.Kind switch { Kind.Good => new Color(255, 210, 100, 255), Kind.Bad => new Color(240, 90, 90, 255), _ => new Color(130, 220, 240, 255) };
                Text(Shorten($"{e.Section,3}: {e.Text}", 14, inner), x + 14, ly, 14, f);
                ly += 19;
            }
        }

        void DrawBallPanel(LightBall b, float x, float y)
        {
            float w = RightWidth, inner = w - 28;
            Panel(x, y, w, 262);
            Text(b.IsYou ? "Dein Selbst" : b.Name, x + 14, y + 10, 26, b.IsYou ? Gold : Ivory);
            Text(Shorten(b.IsYou ? "Auch du bist eines der vielen Selbste." : "Ein Selbst in der Ferne, als heller Lichtball", 15, inner), x + 14, y + 40, 15, Gray);
            Text("Übung", x + 14, y + 70, 16, Ivory);
            Raylib.DrawRectangleRec(new Rectangle(x + 150, y + 76, 220, 8), new Color(40, 42, 60, 255));
            Raylib.DrawRectangleRec(new Rectangle(x + 150, y + 76, 220 * (float)b.Skill, 8), new Color(255, 235, 190, 255));
            Text($"{b.Skill:P0}", x + 100, y + 70, 16, Ivory);
            Text(Shorten($"Interaktionsversuche: {b.Attempts}, davon getroffen: {b.Hit}", 16, inner), x + 14, y + 96, 16, Ivory);
            Text(Shorten($"Mit diesem Selbst interagiert worden: {b.Received}-mal", 16, inner), x + 14, y + 118, 16, Ivory);
            float ty = y + 152;
            foreach (var z in Wrap("Wir können miteinander interagieren, aber wir üben noch und finden gerade heraus, wie das alles funktioniert.", 15, inner, 3))
            {
                Text(z, x + 14, ty, 15, Gray);
                ty += 18;
            }
            if (Button(x + 14, y + 216, inner, 32, b.IsYou ? "Mit einem fernen Selbst interagieren" : "Mit diesem Selbst interagieren")) Interact();
        }

        /// <summary>
        /// "The proof cannot be described in our language. Only analogies help."
        /// That is why the view here shows no words, only shapes.
        /// </summary>
        void Centered(string s, float middle, float y, int size, Color color) => Text(s, middle - TextWidth(s, size) / 2, y, size, color);

        void DrawProof()
        {
            int viewWidth = LogicalWidth, viewHeight = LogicalHeight;
            Raylib.DrawRectangle(0, 0, viewWidth, viewHeight, new Color(2, 2, 8, 235));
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
                        Raylib.DrawLineEx(p0, p1, 2, Alpha(color, 0.85f));
                        if (noise.Next(3) == 0) Raylib.DrawCircleLines((int)p0.X, (int)p0.Y, 5, color);
                    }
                }
            Centered("Der Beweis", viewWidth / 2, viewHeight / 2 - 290, 30, new Color(255, 230, 200, 255));
            Centered("In dieser Realität gibt es keine vernünftigen Wörter dafür. Nur Analogien.", viewWidth / 2, viewHeight / 2 + 236, 18, new Color(190, 190, 210, 255));
            uiAreasNew.Add(new Rectangle(0, 0, viewWidth, viewHeight));
            pointerHand = true;
            Centered("Klicken, um zurückzukehren", viewWidth / 2, viewHeight / 2 + 286, 15, new Color(140, 210, 255, 255));
            // A click anywhere closes the proof (but not the same click that opened it).
            if (Raylib.IsMouseButtonReleased(MouseButton.Left) && proofOnPress) proof = false;
        }
    }
}
