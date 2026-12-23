// A small animated picture below every thesis, showing what the thesis says. The web version draws the same
// pictures (web/js/thesisscenes.js). Every picture runs in a loop, is drawn from simple shapes and light,
// and fades in after the text has settled.
using System.Numerics;
using Raylib_cs;

namespace MindSim
{
    partial class View
    {
        // ---------------------------------------------------------------- drawing helpers

        static Color Hsv(float hue, float sat, float val, float a) => Alpha(Raylib.ColorFromHSV((hue % 360 + 360) % 360, sat, val), a);

        /// <summary>A soft glow: light that fades from the middle to the edge (additive), with a brighter core.</summary>
        static void Glow(Vector2 p, float r, Color c, float a)
        {
            if (a <= 0.003f || r <= 0) return;
            BeginAdditive();
            Raylib.DrawCircleGradient(p, r, Alpha(c, a * 0.5f), Alpha(c, 0));
            Raylib.DrawCircleGradient(p, r * 0.45f, Alpha(c, a * 0.5f), Alpha(c, 0));
            EndAdditive();
        }

        static void Ring(Vector2 p, float r, float width, Color c) { if (r > 0.5f && c.A > 0) Raylib.DrawRing(p, MathF.Max(0, r - width / 2), r + width / 2, 0, 360, 64, c); }
        static void Arc(Vector2 p, float r, float width, float from, float to, Color c) { if (r > 0.5f && c.A > 0 && to > from) Raylib.DrawRing(p, MathF.Max(0, r - width / 2), r + width / 2, from, to, 48, c); }
        static void Line(Vector2 a, Vector2 b, float width, Color c) { if (c.A > 0) Raylib.DrawLineEx(a, b, width, c); }
        static void Dot(Vector2 p, float r, Color c) { if (c.A > 0 && r > 0) Raylib.DrawCircleV(p, r, c); }

        // Directional rim light and the reflection of a second, smaller light.
        void Lens(Vector2 p, float r, float hue, float a)
        {
            if (r < 5 || a < .01f) return;
            var tint = Hsv(hue, .45f, 1, 1);
            if (glass.Id != 0)
            {
                var tex = glass.Texture;
                float d = r * 3.1f;
                BeginAdditive();
                Raylib.DrawTexturePro(tex, new Rectangle(0, 0, tex.Width, -tex.Height),
                    new Rectangle(p.X, p.Y, d, d), new Vector2(d / 2), 0, Alpha(tint, .85f * a));
                EndAdditive();
            }
            if (r < 22) return;
            Arc(p, r * .88f, 1.4f, 214, 257, Alpha(Ivory, .35f * a));
            Arc(p, r * .90f, 1, 40, 82, Alpha(tint, .52f * a));
            Glow(p + new Vector2(-.59f, -.8f) * r, .24f * r, Ivory, .36f * a);
        }

        /// <summary>A reality as a bubble: a pale shell, a rim and a few particles moving inside.</summary>
        void SceneBubble(Vector2 p, float r, float hue, float a, float t, int seed, float light = 1, bool frozen = false)
        {
            if (a <= 0.003f || r < 1) return;
            Dot(p, r, Hsv(hue, 0.5f, 0.6f * light, 0.16f * a));
            Ring(p, r, 1, Hsv(hue, .35f, light, .38f * a));
            Lens(p, r, hue, a * light);
            for (int k = 0; k < 7; k++)
            {
                float time = frozen ? 0 : t;
                float ang = Hash(seed, k) * MathF.Tau + time * (0.6f + Hash(seed, k + 9)) * (k % 2 == 0 ? 1 : -1);
                float d = r * (0.2f + 0.55f * Hash(seed, k + 20));
                float size = MathF.Max(1.15f, r * .048f);
                for (int j = r > 20 ? 7 : 0; j >= 0; j--)
                {
                    float theta = ang - j * .035f * (k % 2 == 0 ? 1 : -1);
                    var point = p + new Vector2(MathF.Cos(theta), MathF.Sin(theta)) * d;
                    Dot(point, size * (1 - j * .09f), Hsv(hue, j == 0 ? .26f : .65f, light, a * (j == 0 ? 1 : .35f - j * .04f)));
                    if (j == 0 && r > 20) Glow(point, size * 4, Hsv(hue, .5f, light, 1), a * .48f);
                }
            }
        }

        /// <summary>The Mind: a warm, bright ball of light. Its rays turn slowly and breathe (t = time of the picture).</summary>
        void SceneMind(Vector2 p, float r, float a, float pulse, float t)
        {
            if (a <= .003f) return;
            float breath = 1 + .04f * MathF.Sin(t * .7f);
            Glow(p, r * (2.6f + pulse) * breath, new Color(255, 226, 190, 255), 0.35f * a);
            float size = r * (1 + .15f * pulse);
            if (corona.Id != 0)
            {
                var tex = corona.Texture;
                var source = new Rectangle(0, 0, tex.Width, -tex.Height);
                BeginAdditive();
                // Two copies of the corona turn slowly against each other, so the rays move and swell gently.
                float s1 = size * 8 * (1 + .03f * MathF.Sin(t * .6f)), s2 = size * 8 * (1 + .04f * MathF.Sin(t * .45f + 2));
                Raylib.DrawTexturePro(tex, source, new Rectangle(p.X, p.Y, s1, s1), new Vector2(s1 / 2), t * 2f, Alpha(Color.White, a * (.72f + .08f * MathF.Sin(t * .8f))));
                Raylib.DrawTexturePro(tex, source, new Rectangle(p.X, p.Y, s2, s2), new Vector2(s2 / 2), 37 - t * 1.4f, Alpha(Color.White, a * (.28f + .08f * MathF.Sin(t * .8f + 3))));
                EndAdditive();
            }
            MindRays(p, size, a, pulse, t);
            Dot(p, size, Alpha(new Color(255, 245, 225, 255), a));
        }

        // Each strand carries a soft crest of light from the core to its tip.
        static void MindRays(Vector2 p, float size, float a, float pulse, float t)
        {
            BeginAdditive();
            TraceMindRays(size, pulse, t, (start, end, width, light) =>
                Line(p + start, p + end, MathF.Max(1, width), Alpha(Gold, a * light)));
            EndAdditive();
        }

        static void TraceMindRays(float size, float pulse, float t, Action<Vector2, Vector2, float, float> stroke)
        {
            const int count = 28;
            for (int i = 0; i < count; i++)
            {
                float phase = MathF.Tau * Hash(i, 41);
                float angle = MathF.Tau * (i + .55f * Hash(i, 42)) / count + .085f * t + .045f * MathF.Sin(.76f * t + phase);
                float length = .38f + .56f * Hash(i, 43) + .13f * MathF.Sin(t + phase) + .23f * pulse;
                float crest = (t * (.19f + .12f * Hash(i, 44)) + Hash(i, 45)) % 1;
                float shine = .58f * MathF.Sin(MathF.PI * crest);
                var prev = size * .98f * new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                for (int j = 1; j <= 10; j++)
                {
                    float q = j * .1f;
                    float theta = angle + .065f * q * MathF.Sin(phase + .83f * t - 1.6f * q);
                    var end = size * (.98f + q * length) * new Vector2(MathF.Cos(theta), MathF.Sin(theta));
                    float d = q - .05f - crest;
                    float light = .34f * (1.05f - q) + shine * MathF.Exp(-60 * d * d);
                    stroke(prev, end, size * .026f * (1.4f - .65f * q), light);
                    prev = end;
                }
            }
        }

        // ---------------------------------------------------------------- the pictures

        RenderTexture2D stageTarget;
        Shader stageFade;
        int stageFadeBands = -1;

        // Layers cannot be nested, and the theses themselves are drawn into a layer (so that they can fade).
        // So the picture is rendered before that layer, with the stage of the previous frame (one frame later).
        (int K, Rectangle Stage, float Time, float A)? stagePending;
        Rectangle stageRegion;
        int stageRendered = -1;

        /// <summary>Lays the picture for thesis k onto the stage (a rectangle in logical pixels):
        /// it fades out softly at the edges and is added to the sky like light.</summary>
        void DrawThesisScene(int k, Rectangle stage, float time, float a)
        {
            if (a <= 0.003f || stage.Height < 50) return;
            // The last picture lets its halo fade into the surrounding sky on its own.
            if (k == 11) { DrawThesisPicture(k, stage, time, a); return; }
            stagePending = (k, stage, time, a);
            if (stageRendered != k || stageTarget.Id == 0) return;
            // Fade over the margin and a little into the stage: about a fifth of the width, a third of the height on each side.
            Raylib.SetShaderValue(stageFade, stageFadeBands, new Vector2(.12f, .3f), ShaderUniformDataType.Vec2);
            Raylib.BeginShaderMode(stageFade);
            BeginAdditive();
            var tex = stageTarget.Texture;
            Raylib.DrawTexturePro(tex, new Rectangle(0, 0, tex.Width, -tex.Height), stageRegion, Vector2.Zero, 0, Color.White);
            EndAdditive();
            Raylib.EndShaderMode();
        }

        /// <summary>The soft edge of the stage. Made at the start: the graphics card takes a moment to translate it.</summary>
        void PrepareStageFade()
        {
            if (stageFadeBands != -1) return;
            stageFade = Raylib.LoadShaderFromMemory(null!, "#version 330\nin vec2 fragTexCoord; in vec4 fragColor; uniform sampler2D texture0; uniform vec2 bands; out vec4 finalColor;\n"
                + "void main(){ vec2 u=fragTexCoord; float m=smoothstep(0.,bands.x,u.x)*smoothstep(0.,bands.x,1.-u.x)*smoothstep(0.,bands.y,u.y)*smoothstep(0.,bands.y,1.-u.y);"
                + " finalColor=vec4(texture(texture0,u).rgb*m*fragColor.a,1.); }");
            stageFadeBands = Raylib.GetShaderLocation(stageFade, "bands");
        }

        /// <summary>Renders the picture that DrawThesisScene asked for into its own layer, on black.</summary>
        void RenderThesisPicture()
        {
            if (stagePending is not var (k, stage, time, a)) return;
            stagePending = null;
            float mx = stage.Width * .04f, my = stage.Height * .12f;
            // The layer starts on a whole screen pixel, so that its text stays sharp.
            float rx = MathF.Floor((stage.X - mx) * ui) / ui, ry = MathF.Floor((stage.Y - my) * ui) / ui;
            var region = new Rectangle(rx, ry, stage.Width + 2 * mx, stage.Height + 2 * my);
            int pw = Math.Max(1, (int)MathF.Round(region.Width * ui)), ph = Math.Max(1, (int)MathF.Round(region.Height * ui));
            region.Width = pw / ui; region.Height = ph / ui;   // one texel per screen pixel
            if (stageTarget.Id == 0 || stageTarget.Texture.Width != pw || stageTarget.Texture.Height != ph)
            {
                if (stageTarget.Id != 0) Raylib.UnloadRenderTexture(stageTarget);
                stageTarget = Raylib.LoadRenderTexture(pw, ph);
                Raylib.SetTextureFilter(stageTarget.Texture, TextureFilter.Bilinear);
            }
            PrepareStageFade();
            Raylib.BeginTextureMode(stageTarget);
            Raylib.ClearBackground(Color.Black);
            Rlgl.PushMatrix();
            Rlgl.LoadIdentity();
            Rlgl.Scalef(ui, ui, 1);
            Rlgl.Translatef(-region.X, -region.Y, 0);
            textShiftX = (int)MathF.Round(rx * ui); textShiftY = (int)MathF.Round(ry * ui);
            DrawThesisPicture(k, stage, time, a);
            textShiftX = textShiftY = 0;
            Rlgl.PopMatrix();
            Raylib.EndTextureMode();
            stageRegion = region; stageRendered = k;
        }

        void DrawThesisPicture(int k, Rectangle stage, float time, float a)
        {
            var c = new Vector2(stage.X + stage.Width / 2, stage.Y + stage.Height / 2);
            float u = stage.Height / 2, t = time;
            switch (k)
            {
                case 0: SceneSimulation(c, u, t, a); break;
                case 1: SceneParallel(c, u, t, a, stage); break;
                case 2: SceneQuantum(c, u, t, a); break;
                case 3: SceneClocks(c, u, t, a); break;
                case 4: SceneLaws(c, u, t, a); break;
                case 5: SceneSleep(c, u, t, a); break;
                case 6: SceneResult(c, u, t, a); break;
                case 7: SceneBluescreen(c, u, t, a); break;
                case 8: SceneLightBalls(c, u, t, a); break;
                case 9: SceneMindset(c, u, t, a); break;
                case 10: SceneProof(c, u, t, a); break;
                default: SceneMore(c, u, t, a); break;
            }
        }

        /// <summary>1: We start inside one reality, then the view pulls back: it is one of many, all computed by the Mind.</summary>
        void SceneSimulation(Vector2 c, float u, float t, float a)
        {
            float zoom = 1 + 5 * (1 - Smooth(Math.Clamp((t - 1.2f) / 5f, 0, 1)));
            var mine = c + new Vector2(u * 1.15f, -u * 0.25f);
            Vector2 Map(Vector2 p) => c + (p - c - (mine - c) * (zoom - 1) / zoom * 1.2f) * zoom;
            float reveal = Smooth(Math.Clamp((t - 2.5f) / 3f, 0, 1));
            for (int j = 0; j < 140; j++)
            {
                float ang = j * MathF.Tau / 140 + t * .05f;
                var p = c + new Vector2(MathF.Cos(ang) * u * 1.9f, MathF.Sin(ang) * u * .62f);
                Dot(Map(p), 1.1f, Alpha(Gold, a * reveal * .45f));
            }
            for (int k = 0; k < 7; k++)
            {
                float ang = k * MathF.Tau / 7 + t * 0.05f + 0.4f;
                var p = c + new Vector2(MathF.Cos(ang) * u * 1.9f, MathF.Sin(ang) * u * 0.62f);
                Line(Map(c), Map(p), 1, Hsv(30 + k * 47, 0.4f, 1, 0.18f * a * reveal));
                float pulse = (t * .46f + k * .37f) % 1;
                Glow(Vector2.Lerp(Map(c), Map(p), pulse), 9, Gold, a * reveal * MathF.Sin(pulse * MathF.PI));
                SceneBubble(Map(p), u * 0.17f * zoom, 30 + k * 47, a * reveal, t, k + 3);
            }
            Line(Map(c), Map(mine), 1.2f, Alpha(Blue, 0.4f * a));
            SceneMind(Map(c), u * 0.32f * zoom, a * reveal, 0.15f * MathF.Sin(t * 1.3f), t);
            SceneBubble(Map(mine), u * 0.2f * zoom, 205, a, t, 1);
            Ring(Map(mine), u * 0.27f * zoom, 1.2f, Alpha(Blue, 0.7f * a));
        }

        /// <summary>2: Realities without end: rows of bubbles coming out of the depth, more and more of them.</summary>
        void SceneParallel(Vector2 c, float u, float t, float a, Rectangle stage)
        {
            // Rays diverge from the same vanishing point as the rows of worlds.
            for (int k = -12; k <= 12; k++)
            {
                var origin = c - Vector2.UnitY * u * .55f;
                Line(origin, c + new Vector2(k * u * .46f, u), 1, Alpha(Blue, .09f * a));
            }
            for (int layer = 5; layer >= 0; layer--)
            {
                float z = layer - (t * 0.35f % 1);   // drifts towards the viewer
                if (z < -0.2f) continue;
                // Each row keeps its own number while it drifts forward, so the loop has no seam.
                int row = layer + (int)(t * 0.35f);
                float scale = 1 / (1 + z * 0.9f);
                float fade = Math.Clamp(1.1f - z * 0.2f, 0, 1) * Math.Clamp((z + 0.2f) * 3, 0, 1) * Math.Clamp(5 - z, 0, 1);
                float r = u * 0.26f * scale, spacing = r * 3.4f;
                int count = (int)(stage.Width / spacing) + 2;
                float y = c.Y - u * 0.55f + u * 1.45f * scale;
                for (int k = -count / 2; k <= count / 2; k++)
                {
                    int id = row * 31 + k;
                    var p = new Vector2(c.X + k * spacing + (row % 2) * spacing / 2, y);
                    SceneBubble(p, r, 170 + Hash(id, 5) * 148, a * fade, t, id);
                }
            }
            Glow(new Vector2(c.X, c.Y - u * 0.55f), u * 0.7f, new Color(170, 190, 255, 255), 0.25f * a);
        }

        /// <summary>3: Two realities far apart. A wave travels between them, and when it arrives, a thought circles in the other one.</summary>
        void SceneQuantum(Vector2 c, float u, float t, float a)
        {
            var left = c - new Vector2(u * 1.9f, 0);
            var right = c + new Vector2(u * 1.9f, 0);
            const float period = 4.8f;
            float cycles = t / period, cycle = (cycles % 1) * period;
            bool toRight = (int)cycles % 2 == 0;
            // Keep the strands anchored. The phase slows to a stop before reversing.
            var to = toRight ? right : left;
            float travel = Smooth(Math.Clamp((cycle - .4f) / 2.2f, 0, 1));
            if (!toRight) travel = 1 - travel;
            float phase = 3.1f * period / MathF.PI * MathF.Cos(MathF.PI * cycles);
            var turquoise = new Color(80, 240, 255, 255);
            for (int strand = -1; strand <= 1; strand += 2)
            {
                Vector2 old = left;
                var tint = strand < 0 ? turquoise : new Color(206, 154, 255, 255);
                for (int j = 1; j <= 120; j++)
                {
                    float v = j / 120f, wave = v * MathF.Tau * 3 + phase;
                    float edge = MathF.Sin(v * MathF.PI);
                    float envelope = MathF.Exp(-100 * (v - travel) * (v - travel));
                    float lift = MathF.Sin(wave) * strand * (.16f + .15f * envelope) - .13f;
                    var point = Vector2.Lerp(left, right, v) + new Vector2(0, lift * u * edge);
                    Line(old, point, 1.3f + envelope * 2, Alpha(tint, a * (.42f + .5f * envelope + .11f * strand * MathF.Cos(wave))));
                    if (j % 6 == 0) Dot(point, 1.7f, Alpha(Ivory, .7f * a));
                    if (j % 3 == 0) Glow(point, 18, tint, a * .42f * Smooth(envelope) * edge);
                    old = point;
                }
            }
            float arrived = Math.Clamp((cycle - 2.6f) / 2f, 0, 1);
            SceneBubble(left, u * 0.42f, 200, a, t, 11);
            SceneBubble(right, u * 0.42f, 320, a, t, 12);
            if (arrived > 0 && arrived < 1)
            {
                float response = a * Smooth(MathF.Min(1, arrived * 9));
                Glow(to, u * 0.6f * (1 + arrived * 0.4f), turquoise, 0.4f * (1 - arrived) * response);
                for (int k = 0; k < 6; k++)
                {
                    float ang = t * 2.4f - k * 0.16f;
                    Dot(to + new Vector2(MathF.Cos(ang), MathF.Sin(ang) * 0.5f) * u * 0.58f, k == 0 ? 3 : 2.2f * (1 - k / 7f), Alpha(new Color(130, 220, 240, 255), response * MathF.Min(1, (1 - arrived) * 3) * (k == 0 ? 1 : 0.6f)));
                }
            }
            // Entangled spins: always opposite, flipping together.
            float turn = t * .8f + .1f;
            float angle = MathF.PI * ((int)turn % 2 + Smooth(Math.Clamp((turn % 1 - .8f) * 5, 0, 1)));
            var axis = new Vector2(MathF.Sin(angle), -MathF.Cos(angle));
            var ink = Alpha(turquoise, .8f * a);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                var p = sign > 0 ? left : right;
                var dir = axis * sign;
                var tip = p + dir * (u * .25f);
                var wing = new Vector2(-dir.Y, dir.X) * 4;
                Line(p, tip, 1.5f, ink);
                Line(tip, tip - dir * 5 + wing, 1.5f, ink);
                Line(tip, tip - dir * 5 - wing, 1.5f, ink);
            }
        }

        /// <summary>4: There is no shared clock. Every reality has its own, each running at its own, changing pace. One sleeps, and the last one runs backwards.</summary>
        void SceneClocks(Vector2 c, float u, float t, float a)
        {
            float[] speeds = { 0.35f, 1.4f, 0.8f, 0f, -2.3f }; // The last clock runs backwards.
            float r = u * 0.42f, gap = MathF.Min(u * 1.25f, r * 3f);
            for (int k = 0; k < speeds.Length; k++)
            {
                var p = c + new Vector2((k - 2) * gap, 0);
                float hue = 30 + k * 70;
                // Each clock runs in its own rhythm, sometimes faster, sometimes slower (always in its own direction).
                float time = speeds[k] * (t + MathF.Min(0.6f, 0.9f / (0.7f + k * 0.3f)) * MathF.Sin(t * (0.7f + k * 0.3f) + k));
                Dot(p, r, Hsv(hue, 0.4f, 0.4f, 0.25f * a));
                Lens(p, r, hue, a);
                Arc(p, r * 1.11f, 2, -90, -90 + 360 * (((time * .25f + k) % 1 + 1) % 1), Hsv(hue, .45f, 1, .6f * a));
                for (int m = 0; m < 12; m++)
                {
                    float ang = m * MathF.Tau / 12;
                    var dir = new Vector2(MathF.Cos(ang), MathF.Sin(ang));
                    Line(p + dir * r * 0.82f, p + dir * r * 0.95f, 1, Hsv(hue, 0.3f, 1, 0.5f * a));
                }
                float hand = time * 1.6f - MathF.PI / 2 + k;
                Line(p, p + new Vector2(MathF.Cos(hand), MathF.Sin(hand)) * r * 0.78f, 2, Alpha(Color.White, 0.9f * a));
                float small = time * 0.13f - MathF.PI / 2 + k * 2;
                Line(p, p + new Vector2(MathF.Cos(small), MathF.Sin(small)) * r * 0.5f, 2.5f, Hsv(hue, 0.4f, 1, 0.9f * a));
                Dot(p, 2.5f, Alpha(Color.White, a));
                if (speeds[k] == 0)
                    for (int z = 0; z < 2; z++)
                    {
                        float rise = (t * 0.5f + z * 0.5f) % 1;
                        Text("z", p.X + r * 0.7f + rise * 14, p.Y - r * 0.6f - rise * 26, 12 + rise * 8, Alpha(new Color(170, 190, 255, 255), MathF.Sin(rise * MathF.PI) * a));
                    }
            }
        }

        /// <summary>5: The same launch under three constant accelerations.</summary>
        void SceneLaws(Vector2 c, float u, float t, float a)
        {
            float r = u * 0.72f, gap = MathF.Min(u * 2.1f, r * 2.9f);
            for (int b = 0; b < 3; b++)
            {
                var p = c + new Vector2((b - 1) * gap, -u * 0.08f);
                bool ours = b == 1;
                float hue = ours ? 202 : b == 0 ? 165 : 26;
                float gravity = ours ? 9.81f : b == 0 ? 3.72f : 24.79f;
                var tint = Hsv(hue, .48f, 1, 1);
                Dot(p, r, Alpha(tint, a * .07f));
                Lens(p, r, hue, a);
                // Equal launch speeds, different flight times. One radius represents one metre.
                for (int k = 0; k < 7; k++)
                {
                    float x = (k - 3) * .2f;
                    float floor = MathF.Sqrt(.82f - x * x);
                    float speed = 3.26f - .11f * MathF.Abs(k - 3);
                    float period = 2 * speed / gravity;
                    float age = (t + period * Hash(k, 40)) % period;
                    Vector2 At(float s) => p + new Vector2(x, floor - speed * s + .5f * gravity * s * s) * r;
                    for (int j = 1; j <= 14; j++)
                    {
                        float past = age - j * .009f;
                        if (past < 0) break;
                        Line(At(past), At(past + .009f), 1.7f, Alpha(tint, .65f * a * (1 - j / 15f)));
                    }
                    Glow(At(age), r * .19f, tint, a * .7f);
                    Dot(At(age), MathF.Max(1.6f, r * .035f), Alpha(Ivory, a));
                    Glow(At(0), r * .23f, tint, a * MathF.Exp(-age * 20) * .7f);
                }
                string label = $"g = {gravity:0.00}".Replace('.', Lang.English ? '.' : ',');
                Centered(label, p.X, p.Y + r + 4, 15, Alpha(ours ? Gold : tint, a));
            }
        }

        /// <summary>
        /// 6: A reality lives and counts its cycles, then falls asleep and dreams: the count stands still, and along a
        /// soft stream of light it reaches the Mind, the higher consciousness, which glows up. Then it wakes up.
        /// </summary>
        void SceneSleep(Vector2 c, float u, float t, float a)
        {
            const float period = 10;
            float p = t % period;
            int round = (int)(t / period);
            float sleep = p < 3.5f ? 0 : p < 4.3f ? Smooth((p - 3.5f) / 0.8f) : p < 8.4f ? 1 : p < 9.2f ? 1 - Smooth((p - 8.4f) / 0.8f) : 0;
            // The dream comes a little after falling asleep and fades a little before waking up.
            float dream = Smooth(Math.Clamp((p - 4.3f) / 1.2f, 0, 1)) * (1 - Smooth(Math.Clamp((p - 7.6f) / 1, 0, 1)));
            // The time awake keeps growing over all rounds, so nothing jumps when the picture starts over.
            float awakeTime = round * 4.3f + MathF.Min(p, 3.5f) + MathF.Max(0, p - 9.2f);
            int cycle = 12 + (int)(awakeTime * 2.5f);
            var centre = c + new Vector2(-u * 1.25f, u * 0.08f);
            float r = u * 0.68f * (1 + 0.04f * sleep * MathF.Sin(t * 1.4f));
            float light = 1 - 0.65f * sleep;
            var mindPos = c + new Vector2(u * 1.55f, -u * 0.1f);
            SceneMind(mindPos, u * 0.34f, a * (0.55f + 0.45f * dream), dream * 0.5f, t);
            // The dream: a soft stream of light from the sleeping reality up to the Mind, and golden light coming back.
            if (dream > 0)
            {
                var from = centre + new Vector2(r * 0.5f, -r * 0.75f);
                var to = mindPos + new Vector2(-u * 0.2f, -u * 0.1f);
                Vector2 Curve(float v, float lift)
                {
                    var k = Vector2.Lerp(from, to, 0.5f) - new Vector2(0, u * lift);
                    float w = 1 - v;
                    return w * w * from + 2 * w * v * k + v * v * to;
                }
                for (int j = 0; j < 40; j++) Line(Curve(j / 40f, 0.9f), Curve((j + 1) / 40f, 0.9f), 1, Alpha(new Color(170, 160, 255, 255), 0.18f * dream * a));
                for (int k = 0; k < 9; k++)
                {
                    float v = (t * 0.22f + k / 9f) % 1, seen = MathF.Sin(v * MathF.PI) * dream * a;
                    var q = Curve(v, 0.9f);
                    Glow(q, u * 0.12f, new Color(185, 170, 255, 255), 0.35f * seen);
                    Dot(q, MathF.Max(1.5f, u * 0.035f), Alpha(new Color(215, 205, 255, 255), 0.85f * seen));
                }
                for (int k = 0; k < 4; k++)
                {
                    float v = 1 - (t * 0.16f + k / 4f + 0.13f) % 1, seen = MathF.Sin(v * MathF.PI) * dream * a;
                    var q = Curve(v, 0.6f);
                    Glow(q, u * 0.1f, Gold, 0.3f * seen);
                    Dot(q, MathF.Max(1.3f, u * 0.03f), Alpha(new Color(255, 235, 200, 255), 0.8f * seen));
                }
            }
            Dot(centre, r, Hsv(205, 0.5f, 0.6f * light, 0.16f * a));
            Ring(centre, r, 1, Hsv(205, .35f, light, .38f * a));
            Lens(centre, r, 204 + sleep * 40, (1 - sleep * .42f) * a);
            if (sleep > 0)
            {
                var moon = centre - new Vector2(.1f, .22f) * r;
                Glow(moon, .64f * r, Blue, sleep * a * .41f);
                Dot(moon, .29f * r, Alpha(Ivory, sleep * a));
                Dot(moon + new Vector2(.12f, -.09f) * r, .26f * r, Alpha(new Color(32, 40, 81, 255), sleep * a));
            }
            Glow(centre, r * 1.2f, new Color(110, 130, 255, 255), 0.25f * sleep * a);
            // The particles look like those of every other picture (pale core, trail, glow). Asleep they lie down
            // at the bottom and only sway very gently.
            float size = MathF.Max(1.15f, r * .048f);
            for (int k = 0; k < 12; k++)
            {
                float dir = k % 2 == 0 ? 1 : -1, d = r * (0.2f + 0.6f * Hash(k, 62));
                float ang = Hash(k, 60) * MathF.Tau + awakeTime * (0.8f + Hash(k, 61)) * dir;
                var resting = centre + new Vector2((Hash(k, 63) - 0.5f) * r * 1.1f + MathF.Sin(t * 0.55f + k * 1.7f) * r * 0.035f,
                    r * (0.72f - 0.12f * Hash(k, 64)) + MathF.Sin(t * 0.8f + k) * r * 0.03f);
                for (int j = r > 20 && sleep < 1 ? 7 : 0; j >= 0; j--)
                {
                    float theta = ang - j * .035f * dir;
                    var point = Vector2.Lerp(centre + new Vector2(MathF.Cos(theta), MathF.Sin(theta)) * d, resting, sleep);
                    Dot(point, size * (1 - j * .09f), Hsv(205, j == 0 ? .26f : .65f, light, a * (j == 0 ? 1 : (.35f - j * .04f) * (1 - sleep))));
                    if (j == 0 && r > 20) Glow(point, size * 4, Hsv(205, .5f, light, 1), a * .48f);
                }
            }
            for (int z = 0; z < 3 && sleep > 0.5f; z++)
            {
                float rise = (t * 0.45f + z / 3f) % 1;
                Text("z", centre.X - r * 0.95f - rise * 18, centre.Y - r * 0.5f - rise * 30, 13 + rise * 10, Alpha(new Color(170, 190, 255, 255), MathF.Sin(rise * MathF.PI) * sleep * a));
            }
            // The count of cycles: it stops while the reality sleeps.
            var info = c + new Vector2(-u * 0.3f, u * 0.12f);
            Text($"{L("Zyklus", "Cycle")} {cycle}", info.X, info.Y, 22, Alpha(sleep > 0.5f ? Gray : Ivory, a));
            Text(sleep > 0.5f ? L("pausiert", "paused") : L("läuft", "running"), info.X, info.Y + 30, 15, Alpha(sleep > 0.5f ? new Color(150, 165, 255, 255) : Gold, a));
            if (sleep > 0.5f)
            {
                Raylib.DrawRectangleRec(new Rectangle(info.X + 90, info.Y + 32, 4, 14), Alpha(new Color(150, 165, 255, 255), a));
                Raylib.DrawRectangleRec(new Rectangle(info.X + 98, info.Y + 32, 4, 14), Alpha(new Color(150, 165, 255, 255), a));
            }
        }

        /// <summary>7: A life comes full circle, contracts into a ball of light, and its result travels to the Mind. Then a new one begins.</summary>
        void SceneResult(Vector2 c, float u, float t, float a)
        {
            const float period = 8;
            float p = t % period;
            var mindPos = c + new Vector2(u * 1.7f, 0);
            var life = c - new Vector2(u * 1.3f, 0);
            float progress = Math.Clamp(p / 4.2f, 0, 1);
            float contract = Smooth(Math.Clamp((p - 4.4f) / 0.9f, 0, 1));
            float travel = Smooth(Math.Clamp((p - 5.3f) / 1.4f, 0, 1));
            float arrived = p > 6.7f ? 1 - Math.Clamp((p - 6.7f) / 1.3f, 0, 1) : 0;
            float hue = Hash((int)(t / period), 80) * 360;
            SceneMind(mindPos, u * 0.38f, a, arrived * 0.6f, t);
            if (arrived > 0) Ring(mindPos, u * 0.38f * (1.2f + 2.2f * (1 - arrived)), 2, Alpha(new Color(255, 220, 170, 255), arrived * 0.6f * a));
            Line(life, mindPos, 1, Hsv(hue, 0.4f, 0.9f, 0.2f * a * (1 - travel)));
            float r = u * 0.6f * (1 - contract) * Smooth(Math.Clamp(p / 0.6f, 0, 1));
            SceneBubble(life, r, hue, a, t, (int)(t / period));
            // The ring of life fills up.
            if (contract < 1) Arc(life, u * 0.72f, 2, -90, -90 + 360 * progress, Hsv(hue, 0.4f, 1, 0.8f * a * (1 - contract)));
            if (contract > 0 && travel < 1)
            {
                Vector2 Trail(float v) => Vector2.Lerp(life, mindPos, v) - new Vector2(0, u * .36f * MathF.Sin(v * MathF.PI));
                var ball = Trail(travel);
                for (int j = 1; j < 26 && j * .01f < travel; j++)
                    Dot(Trail(travel - j * .01f), 4 - .14f * j, Alpha(Gold, a * (1 - j / 26f)));
                Glow(ball, u * 0.35f, new Color(255, 240, 210, 255), 0.6f * a);
                Dot(ball, 3 + 4 * contract, Alpha(Color.White, a));
            }
            if (contract > 0 && contract < 1) Glow(life, u * (0.4f + 0.8f * contract), new Color(255, 235, 200, 255), 0.5f * contract * a);
        }

        /// <summary>8: A life stops before its time: it freezes, turns blue, goes out like an old screen. Nothing reaches the Mind.</summary>
        void SceneBluescreen(Vector2 c, float u, float t, float a)
        {
            const float period = 8;
            float p = t % period;
            var mindPos = c + new Vector2(u * 1.7f, 0);
            var life = c - new Vector2(u * 1.3f, 0);
            float frozen = p > 2.4f ? 1 : 0, appear = Smooth(Math.Clamp(p / 0.6f, 0, 1));
            float off = Math.Clamp((p - 5f) / 0.9f, 0, 1);
            SceneMind(mindPos, u * 0.38f, a * 0.85f, 0, t);
            // The thread to the Mind tears when the reality freezes.
            if (frozen == 0) Line(life, mindPos, 1, Alpha(new Color(150, 170, 220, 255), 0.25f * a));
            else
            {
                Line(life, Vector2.Lerp(life, mindPos, 0.3f), 1, Alpha(new Color(150, 170, 220, 255), 0.2f * a * (1 - off)));
                Line(Vector2.Lerp(life, mindPos, 0.55f), mindPos, 1, Alpha(new Color(150, 170, 220, 255), 0.12f * a));
            }
            float progress = MathF.Min(p, 2.4f) / 6f;
            if (frozen == 0)
            {
                SceneBubble(life, u * 0.6f * appear, 280, a, t, 5);
                Arc(life, u * 0.72f, 2, -90, -90 + 360 * progress, Hsv(280, 0.4f, 1, 0.8f * a));
                return;
            }
            // The blue screen: it glows up softly, then contracts to a line and a dot.
            float height = off < 0.6f ? 1 - Smooth(off / 0.6f) * 0.985f : 0.015f;
            float width = off < 0.6f ? 1 : 1 - Smooth((off - 0.6f) / 0.4f);
            float w = u * 1.3f * width, h = u * 0.9f * height;
            if (off < 1 && w > 1)
            {
                float glowUp = Smooth(Math.Clamp((p - 2.4f) / 0.5f, 0, 1));
                Raylib.DrawRectangleRec(new Rectangle(life.X - w / 2, life.Y - h / 2, w, h), Alpha(BluescreenBlue, 0.92f * glowUp * a));
                if (height > 0.6f)
                {
                    Text(":(", life.X - w / 2 + w * 0.1f, life.Y - h / 2 + h * 0.08f, u * 0.32f, Alpha(Color.White, a));
                    Text(L("kein Ergebnis", "no result"), life.X - w / 2 + w * 0.1f, life.Y - h / 2 + h * 0.58f, 13, Alpha(new Color(200, 220, 255, 255), a));
                }
            }
            else if (off >= 1 && p < 6.6f) Dot(life, 2.5f * (1 - (p - 5.9f) / 0.7f), Alpha(new Color(220, 235, 255, 255), a));
            Arc(life, u * 0.72f, 2, -90, -90 + 360 * progress, Alpha(BluescreenBlue, 0.7f * a * (1 - off)));
        }

        /// <summary>9: Bright balls of light practising: threads of light fly between them, some hit gently, some too hard, some miss.</summary>
        void SceneLightBalls(Vector2 c, float u, float t, float a)
        {
            const int n = 5;
            Vector2 Pos(int k) => c + new Vector2((k - 2) * u * 1.05f, MathF.Sin(k * 1.7f + t * 0.4f) * u * 0.35f);
            float[] wobble = new float[n];
            // A new attempt every 1.1 seconds; the last few are still visible.
            int now = (int)(t / 1.1f);
            for (int j = now - 2; j <= now; j++)
            {
                if (j < 0) continue;
                int from = (int)(Hash(j, 90) * n) % n, to = (from + 1 + (int)(Hash(j, 91) * (n - 1))) % n;
                bool hit = Hash(j, 92) > 0.35f;
                float strength = 0.4f + 1.2f * Hash(j, 93);
                float f = (t - j * 1.1f) / 0.9f;
                if (f < 0 || f > 2) continue;
                var aPos = Pos(from);
                var bPos = Pos(to) + (hit ? Vector2.Zero : new Vector2(0, (Hash(j, 94) > 0.5f ? 1 : -1) * u * 0.7f));
                if (f < 1)
                {
                    float head = Smooth(f);
                    var color = Hsv(Hash(from, 95) * 360, 0.3f, 1, 1);
                    for (int s = 0; s < 10; s++)
                    {
                        float v = MathF.Max(0, head - 0.3f) + (head - MathF.Max(0, head - 0.3f)) * s / 9f;
                        var p = Vector2.Lerp(aPos, bPos, v) - new Vector2(0, MathF.Sin(v * MathF.PI) * u * 0.45f);
                        float shine = a * s / 9f * (hit ? 1 : 1 - MathF.Max(0, f - .6f) / .4f);
                        Glow(p, u * .105f, color, .44f * shine);
                        Dot(p, 1 + 2.5f * s / 9f, Alpha(color, shine));
                    }
                }
                else if (hit)
                {
                    float d = f - 1;
                    wobble[to] += MathF.Sin(d * 18) * MathF.Exp(-d * 4) * strength * u * 0.08f;
                    Glow(Pos(to), u * .5f, Color.White, .3f * (1 - d) * a);
                    Ring(Pos(to), u * (.16f + .29f * Smooth(d)), 1.4f, Alpha(Ivory, .52f * (1 - d) * a));
                }
            }
            for (int k = 0; k < n; k++)
            {
                var p = Pos(k) + new Vector2(wobble[k], 0);
                float hue = Hash(k, 95) * 360, r = u * .16f * (1 + .04f * MathF.Sin(t * .8f + k));
                var color = Hsv(hue, .56f, 1, 1);
                Glow(p, r * 4, color, .48f * a);
                Glow(p, r * 1.45f, color, .78f * a);
                Lens(p, r, hue, a);
                Dot(p, r * .32f, Alpha(Mix(color, Color.White, .78f), a));
                Glow(p, r * .72f, Color.White, .72f * a);
                for (int moon = 0; moon < 3; moon++)
                {
                    float angle = t * (.45f + k * .1f) + moon * MathF.Tau / 3;
                    for (int j = 6; j >= 0; j--)
                    {
                        float v = angle - .065f * j;
                        var m = p + new Vector2(.33f * MathF.Cos(v), .22f * MathF.Sin(v)) * u;
                        Dot(m, j == 0 ? 2 : 1, Alpha(color, a * (1 - j / 7f)));
                        if (j == 0) Glow(m, 9, color, .65f * a);
                    }
                }
            }
        }

        /// <summary>10: The mindset rises and falls. With it, what happens around the reality turns golden or red, though it does nothing for it.</summary>
        void SceneMindset(Vector2 c, float u, float t, float a)
        {
            float m = MathF.Sin(t * 0.45f) * 0.9f;
            var centre = c + new Vector2(u * 0.6f, 0);
            var color = MindsetColor(m);
            // A ribbon records the recent swing of the mindset.
            float bx = c.X - u * 2.2f, bw = u * 1.6f, by = c.Y;
            Vector2 Last(float f) => new(bx + bw * f, by - .41f * u - .2f * u * MathF.Sin(t * .45f - (1 - f) * 4));
            for (int j = 1; j <= 70; j++)
                Line(Last((j - 1) / 70f), Last(j / 70f), 1.5f, Alpha(color, a * j / 70));
            Dot(Last(1), 3, Alpha(color, a));
            Text("Mindset", bx, by - .86f * u, 15, Alpha(Ivory, a));
            Raylib.DrawRectangleRec(new Rectangle(bx, by, bw, 8), Alpha(new Color(40, 42, 60, 255), a));
            float mid = bx + bw / 2, l = m * bw / 2;
            Raylib.DrawRectangleRec(new Rectangle(MathF.Min(mid, mid + l), by, MathF.Abs(l), 8), Alpha(color, a));
            Dot(new Vector2(mid + l, by + 4), 7, Alpha(Color.White, a));
            Dot(new Vector2(mid + l, by + 4), 4.5f, Alpha(color, a));
            string chance = L($"Chance auf Gutes: {0.5f + 0.45f * m:P0}", $"Chance of good: {0.5f + 0.45f * m:P0}");
            Text(chance, bx, by + 18, 13, Alpha(Gray, a));
            // The reality with its aura.
            Glow(centre, u * 1.1f, color, 0.35f * MathF.Abs(m) * a);
            SceneBubble(centre, u * 0.55f, 205, a, t, 21);
            // Events coming out of nowhere: every 0.3 seconds one, golden or red depending on the mindset.
            int now = (int)(t / 0.3f);
            for (int j = now - 6; j <= now; j++)
            {
                if (j < 0) continue;
                float age = (t - j * 0.3f) / 1.8f;
                if (age < 0 || age > 1) continue;
                float mAt = MathF.Sin(j * 0.3f * 0.45f) * 0.9f;
                bool good = Hash(j, 97) < 0.5f + 0.45f * mAt;
                float ang = Hash(j, 98) * MathF.Tau;
                var start = centre + new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * u * 1.4f;
                var p = Vector2.Lerp(start, centre, Smooth(MathF.Min(1, age * 1.6f)) * 0.55f);
                var ec = good ? new Color(255, 210, 100, 255) : new Color(240, 90, 90, 255);
                float vis = MathF.Sin(age * MathF.PI);
                Glow(p, 9, ec, 0.5f * vis * a);
                Text(good ? "+" : "−", p.X - 4, p.Y - 10, 16, Alpha(ec, vis * a));
            }
        }

        /// <summary>11: Something that has no words here: a shape that keeps changing, surrounded by signs that cannot be read.</summary>
        void SceneProof(Vector2 c, float u, float t, float a)
        {
            // The shape morphs between a circle, a triangle, a square and a star, each only an analogy.
            float phase = t * 0.35f;
            int from = (int)phase % 4, to = (from + 1) % 4;
            float mix = Smooth(phase - MathF.Floor(phase));
            float Radius(int shape, float ang) => shape switch
            {
                0 => 1,
                1 => MathF.Cos(MathF.PI / 3) / MathF.Cos((ang % (MathF.Tau / 3)) - MathF.PI / 3),
                2 => MathF.Cos(MathF.PI / 4) / MathF.Cos((ang % (MathF.Tau / 4)) - MathF.PI / 4),
                _ => 0.65f + 0.35f * MathF.Cos(ang * 5),
            };
            for (int layer = 0; layer < 14; layer++)
            {
                float rot = t * .23f + layer * (.105f + .06f * MathF.Sin(t * .7f)), size = u * (.83f - layer * .046f);
                Vector2 old = default;
                for (int s = 0; s <= 120; s++)
                {
                    float ang = s / 120f * MathF.Tau;
                    float rr = size * (Radius(from, ang) * (1 - mix) + Radius(to, ang) * mix);
                    var p = c + new Vector2(MathF.Cos(ang + rot), MathF.Sin(ang + rot)) * rr;
                    if (s > 0) Line(old, p, 1.1f, Hsv(185 + layer * 8 + 14 * MathF.Sin(t), .46f, 1, (.72f - layer * .034f) * a));
                    old = p;
                }
            }
            Glow(c, u * 0.4f, new Color(255, 220, 180, 255), 0.25f * a);
            // Signs drifting around and dissolving.
            for (int k = 0; k < 16; k++)
            {
                float life = (t * 0.25f + Hash(k, 100)) % 1;
                float ang = Hash(k, 101) * MathF.Tau + t * 0.1f;
                float d = u * (1.0f + 0.9f * Hash(k, 102)) + life * 12;
                var p = c + new Vector2(MathF.Cos(ang) * d * 1.5f, MathF.Sin(ang) * d * 0.8f);
                string glyph = Cryptic.Glyphs[(int)(Hash(k, 103 + (int)(t * 0.25f + Hash(k, 100))) * Cryptic.Glyphs.Length) % Cryptic.Glyphs.Length].ToString();
                Text(glyph, p.X, p.Y, 18, Alpha(PathColor(PathKind.Alien), MathF.Sin(life * MathF.PI) * 0.8f * a));
            }
        }

        /// <summary>12: From one small reality the view grows: ring after ring of realities, all held by something far larger.</summary>
        void SceneMore(Vector2 c, float u, float t, float a)
        {
            const float period = 12;
            float p = t % period;
            float grow = Smooth(Math.Clamp((p - 0.8f) / 7f, 0, 1));
            float fadeOut = 1 - Smooth(Math.Clamp((p - 10.8f) / 1.2f, 0, 1));
            Glow(c, u * (0.6f + 1.4f * grow), new Color(255, 200, 140, 255), 0.3f * grow * a * fadeOut);
            for (int ring = 1; ring <= 4; ring++)
            {
                float show = Smooth(Math.Clamp(grow * 5 - ring + 0.5f, 0, 1)) * fadeOut;
                if (show <= 0) continue;
                int count = ring * 6;
                float rad = u * 0.45f * ring * (0.6f + 0.4f * show);
                for (int k = 0; k < count; k++)
                {
                    float ang = k * MathF.Tau / count + t * 0.06f * (ring % 2 == 0 ? 1 : -1);
                    var pos = c + new Vector2(MathF.Cos(ang) * rad * 1.5f, MathF.Sin(ang) * rad * .47f);
                    var next = c + new Vector2(MathF.Cos(ang + MathF.Tau / count) * rad * 1.5f, MathF.Sin(ang + MathF.Tau / count) * rad * .47f);
                    Line(pos, next, 1, Alpha(Aqua, .3f * show * a));
                    Line(c, pos, 1, Hsv(k * 37 + ring * 50, 0.4f, 1, 0.12f * show * a));
                    SceneBubble(pos, u * (0.16f - ring * 0.015f), k * 37 + ring * 50, show * a, t, ring * 40 + k);
                }
            }
            SceneBubble(c, u * 0.22f, 205, a, t, 1);
            Ring(c, u * 0.3f, 1.4f, Alpha(Blue, 0.8f * a));
        }
    }
}
