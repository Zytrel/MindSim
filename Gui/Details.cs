// Small details that show what is going on inside the realities right now, and the sounds that go with them.
//  - A seed of light in the middle of every bubble grows with the insight it gathers (it becomes its result).
//  - A thin ring around every bubble shows how far its life has come, with a mark for every phase.
//  - The number of particles grows with the phase of life (a baby has few), in the evening of life they calm down and turn warm.
//  - The surroundings of a life can be seen: bars in prison, rain on the street, a crown of power, a slow swirl
//    in addiction, a quiet veil in seclusion, flashing lights in a criminal life, turning rings in alien realities.
//  - A circling thought (premonition) circles the bubble as a small lying eight in turquoise; when it comes true, it opens and flashes.
//  - Being stuck pulls the particles together into a knot.
//  - Every event sends a ripple over the bubble and a small "+" or "−" rises (for the selected reality the event itself).
//  - A new phase of life rises below the bubble as a word; a result that arrives makes the Mind send out a wave.
using System.Numerics;
using Raylib_cs;

namespace MindSim
{
    record struct Ripple(Bubble Bubble, float T, Color Color);
    record struct Floater(Bubble Bubble, Txt? Text, string Mark, Color Color, float T, float Duration, float Dx, bool Below, float Lift = 0);

    partial class View
    {
        readonly Audio audio = new();
        readonly List<Ripple> ripples = new();
        readonly List<Floater> floaters = new();
        readonly List<(float Age, Color Tint)> mindWaves = new();
        double lastBackgroundEvent;
        float nextBreath = 4;
        int phrase;

        /// <summary>Pentatonic steps: every reality has its own note, chosen by its color.</summary>
        static readonly float[] Steps = { 1f, 9 / 8f, 5 / 4f, 3 / 2f, 5 / 3f };
        static float StepOf(Reality i) => StepOf(i.Physics.Hue);
        static float StepOf(float hue) => Steps[(int)(hue / 360f * Steps.Length) % Steps.Length];

        /// <summary>How many particles a reality shows: the points it has developed so far (see Reality.Points).</summary>
        static int ParticlesFor(Reality i) => Math.Min(i.Points, Reality.MaxPoints);

        // ---------------------------------------------------------------- sound helpers

        /// <summary>Loudness and stereo position of something that happens at a place in space.</summary>
        (float Volume, float Pan) Place(Vector3 p, Bubble? b = null)
        {
            float distance = Vector3.Distance(camera.Position, p);
            float volume = Math.Clamp(22 / MathF.Max(1, distance), 0.3f, 1);
            if (b != null && (b == selected || hoverCard?.Reality == b.Reality)) volume *= 1.5f;
            float pan = 0;
            if (Vector3.Dot(p - camera.Position, camera.Target - camera.Position) > 0)
                pan = Math.Clamp(Raylib.GetWorldToScreen(p, camera).X / MathF.Max(1, Raylib.GetScreenWidth()) * 2 - 1, -1, 1) * 0.7f;
            return (volume, pan);
        }

        /// <summary>Chord tones for the feedback piano notes, in semitones from D5: I = D major, IV = G major, V = A major.</summary>
        /// <summary>Up the tones and back down again: 0 1 2 … n-1 n-2 … 1 0 1 …</summary>
        static int Turn(int step, int n) { int k = step % (2 * n - 2); return k < n ? k : 2 * n - 2 - k; }
        static readonly int[][] FeedbackTones = { new[] { -12, -8, -5, 0, 4, 7 }, new[] { -12, -7, -3, 0, 5, 9 }, new[] { -13, -10, -5, -1, 2, 7 } };

        /// <summary>A light point of a feedback stream reaches the mind: a soft piano note. The points of one stream climb up and down the
        /// tones of the current background chord (around D5, so the notes are only pitched by up to an octave down).</summary>
        void FeedbackNote(Bubble b, int step)
        {
            var tones = FeedbackTones[Synth.ChordAt(Math.Max(0, phrase - 1))];
            PlayAt(Sfx.Feedback, b.Position, b, Rnd(0.85f, 1f), MathF.Pow(2, tones[Turn(step, tones.Length)] / 12f));
        }

        void PlayAt(Sfx s, Vector3 p, Bubble? b = null, float volume = 1, float pitch = 1)
        {
            var (v, pan) = Place(p, b);
            audio.Play(s, v * volume, pan, pitch);
        }

        void ToggleSound()
        {
            if (audio.Level == 0) audio.Level = .5f;
            audio.Muted = !audio.Muted;
        }

        /// <summary>Hooks the sounds to what the mind reports.</summary>
        void HookSounds()
        {
            mind.Started += i => audio.Play(Sfx.Birth, 0.8f, 0, i.IsThis ? 1 : StepOf(i));
            mind.Completed += i => { if (bubbles.TryGetValue(i, out var b))
                {
                    PlayAt(Sfx.Gather,b.Position,b,.52f);
                    audio.Signature(i.Voice,Place(b.Position).Pan,false,Harmony);
                } };
            mind.Aborted += i => { if (bubbles.TryGetValue(i, out var b)) PlayAt(Sfx.Glitch, b.Position, b); };
            mind.ReportedBack += rm => { if (bubbles.TryGetValue(rm.Sender, out var b)) PlayAt(Sfx.Sparkle, b.Position, b, 1, StepOf(rm.Sender)); };
            mind.Computed += i =>
            {
                if (!bubbles.TryGetValue(i, out var b)) return;
                // (Several steps can belong to one cycle: the last one counts.)
                if (b.Trail.Count > 0 && b.Trail[^1].Item1 == i.SubjectiveTime) b.Trail.RemoveAt(b.Trail.Count - 1);
                b.Trail.Add((i.SubjectiveTime, (float)i.Mindset));
                if (b.Trail.Count > 140) b.Trail.RemoveAt(0);
            };
        }

        /// <summary>An event in a reality: ripple, rising sign, sound.</summary>
        void EventDetails(Bubble b, Entry e)
        {
            bool good = e.Kind == Kind.Good;
            var color = good ? new Color(255, 210, 100, 255) : new Color(240, 90, 90, 255);
            ripples.Add(new(b, 0, color));
            b.Marks.Add((e.Section, good));
            if (b.Marks.Count > 200) b.Marks.RemoveAt(0);
            bool close = b == selected || hoverCard?.Reality == b.Reality;
            if (close) floaters.Add(new(b, e.Text, "", color, 0, 3.2f, Rnd(-3, 3), false));
            else if (floaters.Count(f => f.Bubble == b) < 2) floaters.Add(new(b, null, good ? "+" : "−", color, 0, 1.4f, Rnd(-10, 10), false));
            // Events of the selected reality are always heard, the others only now and then and more quietly.
            double now = Raylib.GetTime();
            if (!close && now - lastBackgroundEvent < 2.2) return;
            if (!close) lastBackgroundEvent = now;
            PlayAt(good ? Sfx.Chime : Sfx.Knock, b.Position, b, close ? 1 : 0.35f, StepOf(b.Reality));
        }

        /// <summary>Changes inside a living reality: new phase of life, falling asleep, waking up, night mode, a thought that comes true.</summary>
        void WatchBubble(Bubble b, float dt)
        {
            var i = b.Reality;
            b.Grown += (ParticlesFor(i) - b.Grown) * MathF.Min(1, dt * 1.2f);
            // A new point appears at the seed of light in the middle and drifts out among the others.
            for (int k = b.LastPoints; k < ParticlesFor(i); k++)
            {
                b.Particles[k] = new Vector3(Rnd(-1, 1), Rnd(-1, 1), Rnd(-1, 1)) * 0.04f;
                b.Velocity[k] = new Vector3(Rnd(-1, 1), Rnd(-1, 1), Rnd(-1, 1)) * 0.5f;
            }
            b.LastPoints = ParticlesFor(i);
            b.ThoughtFlash = MathF.Max(0, b.ThoughtFlash - dt * 1.2f);
            b.PhaseFlash = MathF.Max(0, b.PhaseFlash - dt * 0.8f);
            if (i.HasPhases && i.Phase != b.LastPhase)
            {
                b.LastPhase = i.Phase;
                b.PhaseFlash = 1;
                floaters.Add(new(b, Txt.Both(en => "→ " + (en ? i.PhaseName.En : i.PhaseName.De)), "", PathColor(i.Course.Kind), 0, 3.4f, 0, true));
                PlayAt(Sfx.Pluck, b.Position, b, 1, Steps[Math.Min(i.Phase, Steps.Length - 1)]);
            }
            if (i.State != b.LastState)
            {
                if (i.State == State.Sleeping) PlayAt(Sfx.Sleep, b.Position, b);
                else if (b.LastState == State.Sleeping && i.State == State.Awake) PlayAt(Sfx.Wake, b.Position, b);
                b.LastState = i.State;
            }
            HearRare(b);
            bool night = i.NightMode > 0;
            if (night && !b.WasNight) PlayAt(Sfx.Dim, b.Position, b);
            b.WasNight = night;
            if (b.EchoDelay > 0 && (b.EchoDelay -= dt) <= 0 && !theses && !audio.Muted)
                QuantumNote(b,b.EchoStep,.45f);
            if (i.Premonition != null) b.HadThought = true;
            else if (b.HadThought)
            {
                b.HadThought = false;
                b.ThoughtFlash = 1;
                if (!theses && !audio.Muted && viewTime >= nextRecall)
                {
                    QuantumNote(b,b.EchoStep == 1 ? 1.5f : 1,.53f);
                    b.EchoDelay = .54f;
                    nextRecall = viewTime + 3.2f;
                }
            }
        }

        void UpdateDetails(float dt)
        {
            for (int k = ripples.Count - 1; k >= 0; k--)
            {
                var p = ripples[k]; p.T += dt / 1.6f;
                if (p.T >= 1 || !bubbles.ContainsKey(p.Bubble.Reality)) ripples.RemoveAt(k); else ripples[k] = p;
            }
            for (int k = floaters.Count - 1; k >= 0; k--)
            {
                var f = floaters[k]; f.T += dt / f.Duration;
                if (f.Text != null && !f.Below)
                {
                    // Event words of one reality never lie on top of each other: each newer word lifts the older ones
                    // by a line, and from the third word on the oldest ones fade out early.
                    int newer = 0;
                    for (int n = k + 1; n < floaters.Count; n++)
                        if (floaters[n].Bubble == f.Bubble && floaters[n].Text != null && !floaters[n].Below) newer++;
                    f.Lift += (newer * 16 - f.Lift) * MathF.Min(1, dt * 14);
                    if (newer >= 2) f.T = MathF.Max(f.T, 2 / 3f) + dt * 0.6f;
                }
                if (f.T >= 1 || !bubbles.ContainsKey(f.Bubble.Reality) || f.Bubble.Returning) floaters.RemoveAt(k); else floaters[k] = f;
            }
            for (int k = mindWaves.Count - 1; k >= 0; k--)
            {
                var wave=mindWaves[k];
                wave.Age+=dt/2.4f;
                if (wave.Age>=1) mindWaves.RemoveAt(k);
                else mindWaves[k]=wave;
            }
            UpdateBackground();
            audio.Update();
        }

        /// <summary>
        /// Overlapping, slowly voiced chords follow the mood of the active realities.
        /// Advance only once the next instrument is available.
        /// </summary>
        void UpdateBackground()
        {
            if (!audio.Ready) return;
            float t = viewTime, presence = Math.Clamp((introTime - AwakenAt) / 3, 0, 1);
            audio.Reading = theses;
            if (!theses && presence >= 1 && t >= nextBreath)
            {
                var human = mind.Active.Where(i => !i.Alien).ToList();
                float mood = human.Count == 0 ? 0 : (float)human.Average(i => i.Mindset);
                var chord = Sfx.PadI + 2 * Synth.ChordAt(phrase) + (mood < -0.1f ? 1 : 0);
                if (!audio.Muted && audio.Loaded(chord))
                {
                    audio.Play(chord);
                    phrase++;
                    nextBreath = t + Rnd(11.5f, 13.5f);
                }
            }
            var focus = ListeningTo;
            float close = !theses && focus is { Returning: false } ? Smooth(Math.Clamp((25-distance)/15,0,1)) : 0;
            var voices = bubbles.Values.Where(b => !b.Returning).Select(b =>
            {
                var i = b.Reality;
                float level = i.Resting ? .00045f : i.NightMode > 0 ? .0004f : .0008f * b.Light;
                float normal = b == selected ? 3 : 1;
                level *= b == focus ? float.Lerp(normal,3.8f,close) : normal*(1-.48f*close);
                var (volume, pan) = Place(b.Position);
                level *= theses ? .14f : .65f + .55f * volume;
                return ((object)b, i.Physics.Hue, level * b.Size * presence, pan);
            });
            const float seaGain = .7079458f; // -3 dB
            audio.SetBackground((theses ? .008f : .014f) * seaGain * presence, voices, close*(focus?.Sleep ?? 0));
        }

        // ---------------------------------------------------------------- particles

        /// <summary>Extra forces on the particles: the surroundings, being stuck, the calm of the evening of life.</summary>
        void ParticleForces(Bubble b, float dt)
        {
            var i = b.Reality;
            var setting = i.Setting;
            float fixation = (float)i.Fixation;
            for (int k = 0; k < b.Particles.Length; k++)
            {
                var v = b.Velocity[k];
                var p = b.Particles[k];
                if (setting == Setting.Addiction) v += Vector3.Cross(Vector3.UnitY, p) * 2.2f * dt;   // a slow whirl
                if (setting == Setting.Seclusion) v *= 1 - dt * 1.2f;                               // stillness
                if (fixation > 0.3f) v += (b.Knot - p) * (fixation - 0.3f) * 8 * dt;               // pulled into a knot
                if (i.HasPhases && i.Phase == 4 && v.Length() > 0.9f) v *= 1 - dt * 1.5f;           // calmer in the evening of life
                b.Velocity[k] = v;
            }
        }

        /// <summary>The color of a particle: warmer in the evening of life, gray on the street, shifting colors in addiction.</summary>
        Color ParticleColor(Bubble b, int k)
        {
            var i = b.Reality;
            float hue = i.Physics.Hue;
            if (i.Setting == Setting.Addiction) hue = (hue + 40 * MathF.Sin(viewTime * 2 + k * 0.4f) + 360) % 360;
            var c = Raylib.ColorFromHSV(hue, 0.7f * (float)i.Colour, 1f);
            if (i.HasPhases && i.Phase == 4) c = Mix(c, new Color(255, 215, 160, 255), 0.35f * (float)i.Colour);
            if (i.Setting == Setting.Street) c = Mix(c, new Color(150, 150, 160, 255), 0.5f);
            return Brighten(c, 0.25f + 0.75f * b.Light);
        }

        /// <summary>Particle k is visible as far as the reality has grown (soft when a new one appears).</summary>
        static float ParticleScale(Bubble b, int k) => Math.Clamp(b.Grown - k, 0, 1);

        // ---------------------------------------------------------------- 3D details

        void DrawDetails3D()
        {
            float t = viewTime;
            foreach (var b in bubbles.Values)
            {
                if (b.Returning || b.Size <= 0.01f) continue;
                var i = b.Reality;
                var P = b.Position;
                float s = b.Size, R = Bubble.Radius * s;

                // The seed of light: everything this reality has understood so far. At the end it becomes its result.
                // Only a faint warm haze in the middle (drawn below), no bright dot: it drew the eye away from the particles.
                float seed = s * MathF.Min(0.3f, 0.05f + 0.018f * MathF.Sqrt((float)i.Insight)) * (1 + 0.06f * MathF.Sin(t * 2 + b.Phase));

                switch (i.Setting)
                {
                    case Setting.Prison:
                        // Bars all around, and two rings holding them.
                        var bar = new Color(160, 160, 178, (int)(85 * (0.4f + 0.6f * b.Light)));
                        for (int k = 0; k < 10; k++)
                        {
                            float a = k * MathF.Tau / 10;
                            var x = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * R * 0.75f;
                            Raylib.DrawLine3D(P + x - Vector3.UnitY * R * 0.66f, P + x + Vector3.UnitY * R * 0.66f, bar);
                        }
                        Raylib.DrawCircle3D(P + Vector3.UnitY * R * 0.66f, R * 0.75f, Vector3.UnitX, 90, bar);
                        Raylib.DrawCircle3D(P - Vector3.UnitY * R * 0.66f, R * 0.75f, Vector3.UnitX, 90, bar);
                        break;
                    case Setting.Street:
                        // Rain falling through the bubble.
                        for (int k = 0; k < 9; k++)
                        {
                            float a = Hash(k, 31) * MathF.Tau, d = MathF.Sqrt(Hash(k, 32)) * 0.5f * R;
                            float fall = (t * (0.9f + 0.4f * Hash(k, 33)) + Hash(k, 34)) % 1f;
                            float top = MathF.Sqrt(MathF.Max(0, R * R * 0.8f - d * d));
                            var p0 = P + new Vector3(MathF.Cos(a) * d, top - fall * 2 * top, MathF.Sin(a) * d);
                            Raylib.DrawLine3D(p0, p0 + new Vector3(0.03f, 0.22f * s, 0), new Color(150, 175, 210, (int)(70 * b.Light)));
                        }
                        break;
                    case Setting.Power:
                        // A small golden crown above the bubble.
                        var crown = P + Vector3.UnitY * R * 1.15f;
                        Raylib.DrawCircle3D(crown, R * 0.42f, Vector3.UnitX, 90, new Color(255, 215, 120, (int)(105 * b.Light)));
                        for (int k = 0; k < 5; k++)
                        {
                            float a = t * 0.6f + k * MathF.Tau / 5;
                            var p0 = crown + new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * R * 0.42f;
                            Raylib.DrawLine3D(p0, p0 + Vector3.UnitY * R * 0.16f, new Color(255, 225, 140, (int)(120 * b.Light)));
                            Raylib.DrawSphereEx(p0 + Vector3.UnitY * R * 0.17f, 0.035f * s, 5, 5, new Color(255, 235, 170, 190));
                        }
                        break;
                    case Setting.Criminal:
                        // A light at the edge that circles and flashes red and blue.
                        float ca = t * 1.3f + b.Phase;
                        var cp = P + new Vector3(MathF.Cos(ca), 0.35f, MathF.Sin(ca)) * R * 1.02f;
                        bool red = ((int)(t * 2.5f)) % 2 == 0;
                        Rlgl.DisableDepthMask(); Raylib.BeginBlendMode(BlendMode.Additive);
                        Raylib.DrawSphereEx(cp, 0.22f * s, 8, 8, red ? new Color(255, 60, 70, (int)(60 * b.Light)) : new Color(70, 120, 255, (int)(60 * b.Light)));
                        Raylib.EndBlendMode(); DepthMaskOn();
                        Raylib.DrawSphereEx(cp, 0.05f * s, 5, 5, red ? new Color(255, 140, 140, 170) : new Color(150, 180, 255, 170));
                        break;
                    case Setting.Seclusion:
                        // A quiet, pale veil inside.
                        Rlgl.DisableDepthMask(); Raylib.BeginBlendMode(BlendMode.Additive);
                        Ball(P, R * (0.55f + 0.03f * MathF.Sin(t * 0.7f + b.Phase)), 14, 14, new Color(220, 225, 255, (int)(16 * b.Light)));
                        Raylib.EndBlendMode(); DepthMaskOn();
                        Raylib.DrawCircle3D(P, R * 0.6f, Vector3.UnitY, t * 6, new Color(220, 225, 255, (int)(42 * b.Light)));
                        break;
                    case Setting.Alien:
                        // Rings that turn around axes no one here knows.
                        var violet = new Color(200, 150, 255, (int)(95 * b.Light));
                        Raylib.DrawCircle3D(P, R * 1.12f, Vector3.Normalize(new Vector3(1, 0.3f, 0)), t * 37 + b.Phase * 50, violet);
                        Raylib.DrawCircle3D(P, R * 1.18f, Vector3.Normalize(new Vector3(0.2f, 1, 0.5f)), -t * 29 + b.Phase * 30, Alpha(violet, 0.4f * b.Light));
                        break;
                    case Setting.Addiction:
                        // A faint spiral turning inside.
                        Vector3 old = P;
                        for (int k = 1; k <= 30; k++)
                        {
                            float u = k / 30f, a = u * 9 - t * 2.4f;
                            var p0 = P + new Vector3(MathF.Cos(a) * u * R * 0.7f, (u - 0.5f) * R * 0.3f, MathF.Sin(a) * u * R * 0.7f);
                            Raylib.DrawLine3D(old, p0, Alpha(Raylib.ColorFromHSV((i.Physics.Hue + u * 120) % 360, 0.6f, 1), 0.22f * b.Light));
                            old = p0;
                        }
                        break;
                }

                Rlgl.DisableDepthMask(); Raylib.BeginBlendMode(BlendMode.Additive);
                SoftDot(P, seed * 7, Alpha(new Color(255, 225, 180, 255), 0.1f * b.Light * (1 - 0.6f * b.Sleep)));
                // A knot where the particles get stuck.
                if (i.Fixation > 0.35)
                    SoftDot(P + b.Knot * s, 0.9f * s, Alpha(new Color(120, 110, 255, 255), 0.45f * (float)(i.Fixation - 0.35) / 0.65f));
                if (b.ThoughtFlash > 0)
                    Ball(P, R * (1.05f + 0.5f * (1 - b.ThoughtFlash)), 16, 16, new Color(130, 220, 240, (int)(60 * b.ThoughtFlash)));
                if (b.PhaseFlash > 0)
                    Ball(P, R * (1.05f + 0.7f * Smooth(1 - b.PhaseFlash)), 16, 16, Alpha(PathColor(i.Course.Kind), 0.22f * b.PhaseFlash * b.PhaseFlash));
                Raylib.EndBlendMode(); DepthMaskOn();
            }

            // Waves from the Mind when a result has arrived.
            if (mindWaves.Count > 0)
            {
                Rlgl.DisableDepthMask(); Raylib.BeginBlendMode(BlendMode.Additive);
                foreach (var (w, tint) in mindWaves)
                {
                    float fade=(1-w)*(1-w), radius=2*(1.1f+3*Smooth(w));
                    Radiance(glass,wobble[0],radius*3.1f,Alpha(tint,.34f*fade));
                    Ball(wobble[0],radius,24,24,Alpha(Mix(tint,Gold,.5f),.085f*fade));
                }
                Raylib.EndBlendMode(); DepthMaskOn();
            }
        }

        // ---------------------------------------------------------------- 2D details (over the scene)

        /// <summary>Middle of a bubble on the screen and its radius there (in logical pixels).</summary>
        (Vector2 Middle, float Radius) ScreenCircle(Bubble b)
        {
            var right = Vector3.Normalize(Vector3.Cross(camera.Target - camera.Position, Vector3.UnitY) + new Vector3(0.001f, 0, 0));
            var m = OnScreen(b.Position);
            return (m, Vector2.Distance(m, OnScreen(b.Position + right * Bubble.Radius * b.Size)));
        }

        /// <summary>In front of the camera and not hidden by the Mind: signs of a reality behind the Mind must not shine through it.</summary>
        bool InFront(Vector3 p)
        {
            var ray = p - camera.Position;
            if (Vector3.Dot(ray, camera.Target - camera.Position) <= 0) return false;
            float s = MindScale, r = 2 * s + (MathF.Sin(viewTime * 1.3f) * 0.08f + mindPulse * 0.35f) * s;
            if (r <= 0.01f) return true;
            var off = camera.Position - wobble[0];
            float a = Vector3.Dot(ray, ray), b = 2 * Vector3.Dot(off, ray), disc = b * b - 4 * a * (Vector3.Dot(off, off) - r * r);
            if (disc <= 0) return true;
            float t = (-b - MathF.Sqrt(disc)) / (2 * a);
            return !(t > 0 && t < 1);
        }

        // Keep the 2D strokes in logical pixels, but put their plane at the
        // depth of the reality so the Mind can hide part of a ring or ripple.
        void DrawLifeRings(Vector3 front)
        {
            float opacity = Smooth(uiFade) * FarFade;
            if (!IntroDone || proofFade >= 1 || opacity <= 0) return;
            float focal = LogicalHeight / (2 * MathF.Tan(camera.FovY * MathF.PI / 360));
            bool BeginRing(Bubble b, float minRadius, out float rs)
            {
                float depth = Vector3.Dot(camera.Position - b.Position, front);
                rs = depth > .01f ? Bubble.Radius * b.Size * focal / depth : 0;
                if (rs < minRadius) return false;
                Rlgl.PushMatrix();
                Rlgl.Translatef(b.Position.X, b.Position.Y, b.Position.Z);
                Rlgl.Rotatef(yaw * 180 / MathF.PI, 0, 1, 0);
                Rlgl.Rotatef(-pitch * 180 / MathF.PI, 1, 0, 0);
                Rlgl.Scalef(depth / focal, -depth / focal, 0);
                return true;
            }
            var m = Vector2.Zero;
            // The ring of life: how far each reality has come, with a mark for every phase.
            foreach (var b in bubbles.Values)
            {
                if (b.Returning || b.Size < 0.5f || !BeginRing(b, 9, out float rs)) continue;
                var i = b.Reality;
                bool close = b == selected || hoverCard?.Reality == i;
                var color = i.IsThis ? Blue : PathColor(i.Course.Kind);
                float a = opacity * (close ? 0.75f : 0.28f) * (0.45f + 0.55f * b.Light), r0 = rs * 1.17f;
                float progress = Math.Clamp((float)i.SubjectiveTime / i.Physics.Lifespan, 0, 1);
                Raylib.DrawRing(m, r0, r0 + 1.2f, 0, 360, 64, Alpha(color, 0.1f * a));
                if (progress > 0) Raylib.DrawRing(m, r0 - 0.3f, r0 + 1.6f, -90, -90 + 360 * progress, 64, Alpha(color, a));
                if (i.HasPhases)
                    foreach (var limit in LifeCourse.Limits)
                    {
                        float ang = -MathF.PI / 2 + MathF.Tau * (float)limit;
                        var dir = new Vector2(MathF.Cos(ang), MathF.Sin(ang));
                        Raylib.DrawLineEx(m + dir * (r0 - 3), m + dir * (r0 + 4), 1.2f, Alpha(color, a * (progress >= limit ? 1 : 0.5f)));
                    }
                // The head of the ring: a small point where life is right now.
                float head = -MathF.PI / 2 + MathF.Tau * progress;
                Raylib.DrawCircleV(m + new Vector2(MathF.Cos(head), MathF.Sin(head)) * (r0 + 0.6f), close ? 2.6f : 2f, Alpha(Brighten(color, 1.2f), a));
                Rlgl.PopMatrix();
            }

            // Ripples of events.
            foreach (var p in ripples)
            {
                if (!BeginRing(p.Bubble, 4, out float rs)) continue;
                // A soft, widening halo instead of a sharp line.
                float r = rs * (1 + 0.8f * Smooth(p.T)), fade = opacity * MathF.Sin(MathF.PI * MathF.Min(1, p.T * 1.15f));
                Raylib.DrawRing(m, r - 3, r + 3, 0, 360, 48, Alpha(p.Color, 0.06f * fade));
                Raylib.DrawRing(m, r - 0.5f, r + 0.5f, 0, 360, 48, Alpha(p.Color, 0.22f * fade));
                Rlgl.PopMatrix();
            }
        }

        void DrawDetails2D()
        {
            // Rising signs, words and new phases of life.
            var right = Vector3.Normalize(Vector3.Cross(camera.Target - camera.Position, Vector3.UnitY) + new Vector3(0.001f, 0, 0));
            foreach (var f in floaters)
            {
                var b = f.Bubble;
                if (!InFront(b.Position)) continue;
                float visible = MathF.Min(1, f.T * 6) * MathF.Min(1, (1 - f.T) * 3);
                if (f.Below)
                {
                    var p = OnScreen(b.Position - Vector3.UnitY * (Bubble.Radius * b.Size + 0.35f));
                    string s = f.Text!;
                    Text(s, p.X - TextWidth(s, 15) / 2, p.Y + 6 - Smooth(f.T) * 12, 15, Alpha(f.Color, visible * 0.8f));
                }
                else
                {
                    var p = OnScreen(b.Position + right * Bubble.Radius * b.Size * 0.85f) + new Vector2(f.Dx, -Smooth(f.T) * 34 - f.Lift);
                    if (f.Text != null) Text(Shorten(f.Text, 13, 230), p.X + 6, p.Y - 8, 13, Alpha(f.Color, visible * 0.8f));
                    else Text(f.Mark, p.X, p.Y - 8, 15, Alpha(f.Color, visible * 0.5f));
                }
            }
        }

        // ---------------------------------------------------------------- the panel chart

        /// <summary>
        /// The mindset over the life so far: a line from birth to now, the phases of life as marks, and below and
        /// above it every good (golden) and bad (red) event as a small tick.
        /// </summary>
        void DrawMoodChart(Bubble b, float x, float y, float w, float h)
        {
            var i = b.Reality;
            Raylib.DrawRectangleRounded(new Rectangle(x, y, w, h), 0.15f, 4, new Color(18, 20, 42, 220));
            float life = MathF.Max(1, i.Physics.Lifespan), mid = y + h / 2, span = h / 2 - 7;
            float X(float cycle) => x + 4 + (w - 8) * Math.Clamp(cycle / life, 0, 1);
            Raylib.DrawLineEx(new Vector2(x + 4, mid), new Vector2(x + w - 4, mid), 1, new Color(70, 75, 110, 255));
            if (i.HasPhases)
                foreach (var limit in LifeCourse.Limits)
                    Raylib.DrawLineEx(new Vector2(X((float)limit * life), y + 3), new Vector2(X((float)limit * life), y + h - 3), 1, Alpha(PathColor(i.Course.Kind), 0.3f));
            foreach (var (cycle, good) in b.Marks)
            {
                float mx = X(cycle);
                if (good) Raylib.DrawLineEx(new Vector2(mx, y + 1), new Vector2(mx, y + 5), 1.2f, new Color(255, 210, 100, 200));
                else Raylib.DrawLineEx(new Vector2(mx, y + h - 5), new Vector2(mx, y + h - 1), 1.2f, new Color(240, 90, 90, 200));
            }
            for (int k = 1; k < b.Trail.Count; k++)
            {
                var (c0, m0) = b.Trail[k - 1];
                var (c1, m1) = b.Trail[k];
                Raylib.DrawLineEx(new Vector2(X(c0), mid - m0 * span), new Vector2(X(c1), mid - m1 * span), 1.6f, MindsetColor((m0 + m1) / 2));
            }
            var now = new Vector2(X(i.SubjectiveTime), mid - (float)i.Mindset * span);
            Raylib.DrawLineEx(new Vector2(now.X, y + 3), new Vector2(now.X, y + h - 3), 1, new Color(200, 205, 230, 60));
            Raylib.DrawCircleV(now, 3, MindsetColor(i.Mindset));
        }
    }
}
