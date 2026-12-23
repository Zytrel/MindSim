// The beginning: the mind appears like a supernova. First a growing point of light in the dark, then a
// blast with an expanding shell of light and glowing dust, then the mind condenses to its full size.
// Only then does it begin to compute: "Diese Realität" appears first, the other realities follow one by one
// (see Mind.Spawn), and the minds in the distance join slowly from far away.
using System.Numerics;
using Raylib_cs;

namespace MindSim
{
    record struct NovaDust(Vector3 Pos, Vector3 Velocity, Color Color, float Size, float Life, float MaxLife);

    partial class View
    {
        const float GlimmerAt = 0.8f, IgniteAt = 2.6f, AwakenAt = 6f, IntroEnd = 6.6f;
        float introTime;
        bool IntroDone => introTime >= IntroEnd;
        float[] ballArrival = Array.Empty<float>(), ballArrivalAt = Array.Empty<float>();
        const int NovaGrains = 520;
        readonly List<NovaDust> novaDust = new();
        readonly List<(Vector3 Pos, float Size, Color Color)> nebula = new();
        Vector3[] shellPoints = Array.Empty<Vector3>();
        BallBatch? shellSparks, dustBalls;

        /// <summary>Size of the mind during the supernova: 0 = not there yet, 1 = full size.</summary>
        float MindScale
        {
            get
            {
                if (introTime < GlimmerAt) return 0;
                if (introTime < IgniteAt)
                {
                    float u = (introTime - GlimmerAt) / (IgniteAt - GlimmerAt);
                    return .14f * Smooth(u);
                }
                float c = introTime - IgniteAt;
                if (c < 0.4f) return 0.14f - 0.12f * (c / 0.4f);   // the core collapses right after the blast
                float v = Math.Clamp((c - 0.4f) / (AwakenAt - IgniteAt - 0.4f), 0, 1);
                return 0.02f + 0.98f * EaseOutBack(v);
            }
        }

        static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1;
            return 1 + c3 * MathF.Pow(t - 1, 3) + c1 * MathF.Pow(t - 1, 2);
        }

        void UpdateIntro(float dt)
        {
            float before = introTime;
            introTime += dt;
            if (before < GlimmerAt && introTime >= GlimmerAt) audio.Play(Sfx.Glimmer);
            if (before < IgniteAt && introTime >= IgniteAt) { Explode(); audio.Play(Sfx.Boom); }
            if (before < AwakenAt && introTime >= AwakenAt) { Awaken(); audio.Play(Sfx.Awaken); }
            // The camera slowly comes closer while the mind is born.
            if (!IntroDone) distance = 26 + 16 * (1 - Smooth(Math.Clamp(introTime / IntroEnd, 0, 1)));

            for (int k = novaDust.Count - 1; k >= 0; k--)
            {
                var d = novaDust[k];
                d.Life -= dt; d.Pos += d.Velocity * dt; d.Velocity *= 1 - dt * 0.9f;
                if (d.Life <= 0) novaDust.RemoveAt(k); else novaDust[k] = d;
            }
        }

        void Awaken()
        {
            // Windows only: with the local AI switched on, the world of the open collection goes on where it stopped.
            // And if enough has happened there since the last look back, it is told now (see MorningGift.cs).
            if (WorldKept && OpenWorld()) { GiftAtStart(); return; }
            mind.Awaken();
            community.Balls[0].Present = true;
            ballArrival[0] = 1;
        }

        /// <summary>A click during the supernova jumps straight to the moment the mind is there.</summary>
        void SkipIntro()
        {
            if (introTime < AwakenAt)
            {
                Awaken();
                audio.Stop(Sfx.Glimmer); audio.Stop(Sfx.Boom);
                audio.Play(Sfx.Awaken);
            }
            introTime = IntroEnd;
            distance = 26;
        }

        /// <summary>The blast: glowing dust flies out in all directions, a shell of light expands, a nebula remains.</summary>
        void Explode()
        {
            Color[] palette =
            {
                new(255, 250, 235, 255), new(170, 210, 255, 255), new(110, 170, 255, 255),
                new(255, 200, 120, 255), new(230, 130, 255, 255), new(120, 240, 255, 255),
            };
            for (int k = 0; k < NovaGrains; k++)
            {
                var d = Vector3.Normalize(new Vector3(Rnd(-1, 1), Rnd(-1, 1), Rnd(-1, 1)));
                float life = Rnd(1.8f, 4.5f);
                novaDust.Add(new(d * Rnd(0, 0.4f), d * Rnd(4, 15), palette[r.Next(palette.Length)], Rnd(0.03f, 0.08f), life, life));
            }
            shellPoints = Enumerable.Range(0, 700).Select(_ => Vector3.Normalize(new Vector3(Rnd(-1, 1), Rnd(-1, 1), Rnd(-1, 1)))).ToArray();
            for (int k = 0; k < 20; k++)
            {
                var d = Vector3.Normalize(new Vector3(Rnd(-1, 1), Rnd(-0.5f, 0.5f), Rnd(-1, 1)));
                nebula.Add((d * Rnd(3, 12), Rnd(3, 7), Raylib.ColorFromHSV(Rnd(200, 290), 0.6f, 1f)));
            }
        }

        void DrawSupernova()
        {
            float c = introTime - IgniteAt;
            if (introTime < GlimmerAt || c > 14) return;
            Rlgl.DisableDepthMask();
            Raylib.BeginBlendMode(BlendMode.Additive);
            // A continuous, local bloom across the moment of ignition.
            float bloom = Smooth(Math.Clamp((c + 1.8f) / 2.15f, 0, 1)) * (1 - Smooth(Math.Clamp((c - .35f) / 2, 0, 1)));
            if (bloom > 0) Radiance(corona, Vector3.Zero, 6 + 20 * bloom, Alpha(new Color(175, 203, 255, 255), bloom * .76f));
            if (c >= 0)
            {
                // Fireball and shell of light.
                // Stay inside the nearest camera distance to avoid single-frame near-plane flashes.
                float u = Math.Clamp(c / 3.5f, 0, 1), radius = 1 + 21 * (1 - MathF.Pow(1 - u, 3));
                float rise = Smooth(Math.Clamp(c / .42f, 0, 1));
                float fade = MathF.Pow(1 - u, 2) * rise;
                if (u < 1)
                {
                    for (int k = 1; k <= 5; k++)
                        Raylib.DrawSphereEx(Vector3.Zero, radius * 0.1f * k, 24, 24, new Color(255, 235 - k * 12, 210 - k * 10, (int)(36 * fade)));
                    // The sparks of the shell and the dust below: more than a thousand small balls, handed over in one go.
                    shellSparks ??= new BallBatch(4, 4, shellPoints.Length);
                    foreach (var p in shellPoints)
                        shellSparks.Add(p * radius, 0.12f + 0.2f * u, new Color(150, 200, 255, (int)(200 * fade)));
                    shellSparks.Draw();
                    Raylib.DrawCircle3D(Vector3.Zero, radius, Vector3.UnitX, 90, new Color(140, 230, 255, (int)(220 * fade)));
                    Raylib.DrawCircle3D(Vector3.Zero, radius * 0.92f, new Vector3(1, 0, 1), 70, new Color(255, 200, 140, (int)(160 * fade)));
                }
                // Glowing dust, each grain fading on its own.
                if (novaDust.Count > 0) dustBalls ??= new BallBatch(6, 6, 2 * NovaGrains);
                foreach (var d in novaDust)
                {
                    float a = d.Life / d.MaxLife * rise;
                    dustBalls!.Add(d.Pos, d.Size, Alpha(d.Color, a));
                    dustBalls.Add(d.Pos, d.Size * 3, Alpha(d.Color, 0.12f * a));
                }
                dustBalls?.Draw();
                // Split the low intensity between tint and alpha for finer 8-bit fades.
                // Smaller clouds dissipate first so their last visible steps don't coincide.
                float density = .2f * Smooth(Math.Clamp(c / 1.5f, 0, 1));
                foreach (var (pos, size, color) in nebula)
                {
                    float remaining = 14 - c - .35f * (7 - size);
                    float opacity = density * Smooth(Math.Clamp(remaining / 8, 0, 1));
                    if (opacity > 0) Radiance(mist, pos, 2 * size, Alpha(Brighten(color, .2f), opacity));
                }
            }
            Raylib.EndBlendMode();
            Rlgl.EnableDepthMask();
        }

        void DrawIntroCaption(float t)
        {
            int w = LogicalWidth, h = LogicalHeight;
            string caption = t < IgniteAt ? L("Aus dem Nichts …", "Out of nothing …") : L("Der Geist entsteht", "The Mind is born");
            // Let the shell cross the title area while the two captions are between fades.
            float since = t < IgniteAt ? t : t - IgniteAt;
            float until = (t < IgniteAt ? IgniteAt : IntroEnd) - t;
            float a = Smooth(Math.Clamp((since - .6f) / .8f, 0, 1)) * Smooth(Math.Clamp(until / .55f, 0, 1));
            Centered("M I N D S I M     3 D", w / 2, h * .78f - 28, 15, Alpha(Aqua, a));
            Centered(caption, w / 2, h * 0.78f, 29, Alpha(new Color(255, 235, 210, 255), a));
            Centered(L("Klicken zum Überspringen", "Click to skip"), w / 2, h - 40, 14, Alpha(new Color(140, 160, 210, 255), 0.7f * Math.Clamp(t / 1.5f, 0, 1) * Smooth(Math.Clamp((IntroEnd - t) / .55f, 0, 1))));
        }

        /// <summary>The minds in the distance join one by one: each flies in from far away and slows down.</summary>
        void UpdateArrivals(float dt)
        {
            for (int i = 1; i < ballArrival.Length; i++)
            {
                if (introTime < ballArrivalAt[i] || ballArrival[i] >= 1) continue;
                ballArrival[i] = MathF.Min(1, ballArrival[i] + dt / 7f);
                if (ballArrival[i] >= 1)
                {
                    community.Balls[i].Present = true; ballFlash[i] = 1;
                    var (_, pan) = Place(ballPlace[i]);
                    audio.Play(Sfx.Sparkle, 0.8f, pan, 0.75f);
                }
            }
        }

        /// <summary>A fading trail of light behind a mind that is still on its way.</summary>
        void DrawArrivalTrail(int i, Color color, float seen)
        {
            var pos = BallPos(i);
            if (pos.LengthSquared() < 1) return;
            var back = Vector3.Normalize(pos);
            float length = 30 * (1 - ballArrival[i]);
            Rlgl.DisableDepthMask();
            Raylib.BeginBlendMode(BlendMode.Additive);
            for (int k = 1; k <= 16; k++)
            {
                float u = k / 16f;
                Raylib.DrawSphereEx(pos + back * length * u, 0.9f * (1 - u) + 0.1f, 6, 6, Alpha(color, 0.25f * (1 - u) * seen));
            }
            Raylib.EndBlendMode();
            Rlgl.EnableDepthMask();
        }
    }
}
