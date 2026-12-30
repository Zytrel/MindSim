// The small moving pictures of the help: one for everything that can be seen in MindSim, each a loop drawn from
// simple shapes and light. The web version shows the very same pictures: web/js/helppictures.js is made from this
// file by "node tools/helppictures.mjs". So the code below the line "shared from here" keeps to what both languages
// understand: only float, int, string, bool and Color, plain functions, and the drawing tools of Help.cs
// (web/js/helpview.js). The middle of a picture is (0, 0), it is 156 wide and 92 high, y points down.
using Raylib_cs;
using static System.MathF;

namespace MindSim;

sealed partial class HelpArt
{
    // ---- shared from here ----

    /// <summary>Draws the picture with this name at the time t (seconds). False: there is none.</summary>
    bool Picture(string id, float t)
    {
        switch (id)
        {
            case "turn": Turn(t); return true;
            case "zoom": Zoom(t); return true;
            case "choose": Choose(t); return true;
            case "hover": Hover(t); return true;
            case "speed": Speed(t); return true;
            case "mindset": Mindset(t); return true;
            case "overview": Overview(t); return true;
            case "tour": Tour(t); return true;
            case "music": Music(t); return true;
            case "listen": Listen(t); return true;
            case "hide": Hide(t); return true;
            case "theses": ThesesAndProof(t); return true;
            case "birth": Birth(t); return true;
            case "mind": TheMind(t); return true;
            case "reality": OneReality(t); return true;
            case "mine": Mine(t); return true;
            case "thread": Thread(t); return true;
            case "ring": LifeRing(t); return true;
            case "seed": Seed(t); return true;
            case "glow": Shell(t); return true;
            case "street": Street(t); return true;
            case "prison": Prison(t); return true;
            case "power": Power(t); return true;
            case "addiction": Addiction(t); return true;
            case "criminal": Criminal(t); return true;
            case "seclusion": Seclusion(t); return true;
            case "alien": Alien(t); return true;
            case "rare": Rare(t); return true;
            case "eclipse": Eclipse(t); return true;
            case "unison": Unison(t); return true;
            case "sparks": Sparks(t); return true;
            case "ages": Ages(t); return true;
            case "figure": Figure(t); return true;
            case "echo": Echo(t); return true;
            case "thought": Thought(t); return true;
            case "kin": Kin(t); return true;
            case "feel": SoftThread(t, H(335, .28f, 1), 200, 280); return true;
            case "handed": SoftThread(t, H(39, .4f, 1), 40, 120); return true;
            case "phase": Phase(t); return true;
            case "knot": KnotOfPoints(t); return true;
            case "night": Night(t); return true;
            case "feedback": Feedback(t); return true;
            case "sleep": Sleep(t); return true;
            case "dream": Dream(t); return true;
            case "decision": Decision(t); return true;
            case "result": Result(t); return true;
            case "rebirth": Rebirth(t); return true;
            case "bluescreen": Bluescreen(t); return true;
            case "star": NewStar(t); return true;
            case "dots": LogDots(t); return true;
            case "moonsun": MoonSun(t); return true;
            case "system": SystemNote(t); return true;
            case "list": RealityList(t); return true;
            case "curve": Curve(t); return true;
            case "light": SkyLight(t, Gold); return true;
            case "ableglow": SkyLight(t, Violet); return true;
            case "minds": Minds(t); return true;
            case "shapes": Shapes(t); return true;
            case "play": Play(t); return true;
            case "duet": Duet(t); return true;
            case "infinity": Infinity(t); return true;
            case "spiral": Spiral(t); return true;
            case "expanse": Expanse(t); return true;
            case "edge": Edge(t); return true;
            case "sights": Sights(t); return true;
            case "afterglow": Afterglow(t); return true;
            case "cradle": Cradle(t); return true;
            case "trail": Trail(t); return true;
            case "arcecho": ArcBetween(t, Wave, 30, false); return true;
            case "arcstory": ArcBetween(t, Lilac, 24, true); return true;
            case "archeir": ArcBetween(t, Good, 34, false); return true;
            case "candle": Candle(t); return true;
            case "symphony": Symphony(t); return true;
            case "gift": Gift(t); return true;
            case "book": Book(t); return true;
            case "gallery": Gallery(t); return true;
            case "wishes": Wishes(t); return true;
            case "memories": Memories(t); return true;
            case "universe": Universe(t); return true;
            case "aistate": AiState(t); return true;
            case "ailine": AiLine(t); return true;
            case "aimark": AiMark(t); return true;
            case "aispeech": AiSpeech(t); return true;
            case "aisketch": AiSketch(t); return true;
            case "aihand": AiHand(t); return true;
            case "aiwait": AiWait(t); return true;
        }
        return false;
    }

    // ---------------------------------------------------------------- what comes up again and again

    float Frac(float x) { return x - Floor(x); }

    /// <summary>From 0 to 1 while x runs from a to b, softly at both ends.</summary>
    float Ramp(float x, float a, float b) { float v = Min(1, Max(0, (x - a) / (b - a))); return v * v * (3 - 2 * v); }

    /// <summary>There from a to b, coming and going within "soft".</summary>
    float Span(float x, float a, float b, float soft) { return Ramp(x, a, a + soft) * (1 - Ramp(x, b - soft, b)); }

    float Mid(float a, float b, float v) { return a + (b - a) * v; }

    /// <summary>A reality: a pale shell with a bright rim, and points of light moving inside. "calm" lays them down.</summary>
    void Bubble(float x, float y, float r, float hue, int points, float t, float a, float calm, float light)
    {
        if (r < 1 || a <= 0) return;
        G(x, y, r * 1.5f, H(hue, .5f, light), .16f * a);
        D(x, y, r, H(hue, .55f, .55f * light), .22f * a);
        R(x, y, r * .95f, r * .1f, H(hue, .45f, light), .16f * a);
        R(x, y, r, 1.1f, H(hue, .35f, light), .62f * a);
        if (r > 12) A(x, y, r * .84f, 1.3f, 212, 255, Ivory, .4f * a * light);
        for (int k = 0; k < points; k++)
        {
            float turn = N(k, 9) * 6.283f + t * (.5f + .8f * N(k, 10)) * (k % 2 == 0 ? 1 : -1);
            float far = r * (.18f + .58f * N(k, 11));
            float px = Mid(Cos(turn) * far, (N(k, 12) - .5f) * r * 1.1f, calm);
            float py = Mid(Sin(turn) * far, r * (.74f - .14f * N(k, 13)), calm);
            if (r > 12) G(x + px, y + py, r * .17f, H(hue, .5f, light), .4f * a);
            D(x + px, y + py, Max(.9f, r * .05f), H(hue, .2f, Min(1, light + .1f)), a);
        }
    }

    /// <summary>The Mind: a warm ball of light, its rays turn slowly and breathe.</summary>
    void Core(float x, float y, float r, float t, float a)
    {
        G(x, y, r * 3.2f * (1 + .05f * Sin(t * .9f)), Warm, .5f * a);
        for (int k = 0; k < 16; k++)
        {
            float turn = k * .3927f + t * .1f + .1f * Sin(t * .7f + k), reach = r * (1.35f + .4f * N(k, 21) + .16f * Sin(t * 1.1f + k * 2));
            L(x + Cos(turn) * r * .9f, y + Sin(turn) * r * .9f, x + Cos(turn) * reach, y + Sin(turn) * reach, Max(.8f, r * .06f), Gold, .4f * a);
        }
        D(x, y, r, Core1, a);
    }

    /// <summary>A mind in the distance: a bright ball of light.</summary>
    void Far(float x, float y, float r, float hue, float a)
    {
        G(x, y, r * 3.4f, H(hue, .35f, 1), .6f * a);
        D(x, y, r, H(hue, .1f, 1), a);
    }

    /// <summary>The mouse pointer; "press" (0 to 1) lets a ring go out from its tip.</summary>
    void Pointer(float x, float y, float press, float a)
    {
        if (press > 0 && press < 1) R(x, y, 3 + 11 * press, 1.4f, Aqua, (1 - press) * a);
        // On a touch screen a fingertip takes its place.
        if (Touch()) { G(x, y, 13, Ivory, .5f * a); D(x, y, 5.5f, Ivory, .55f * a); R(x, y, 6.5f, 1.2f, Ivory, .9f * a); return; }
        V(x, y, x, y + 14, x + 3.4f, y + 10.6f, Ivory, a);
        V(x, y, x + 3.4f, y + 10.6f, x + 9.6f, y + 9.6f, Ivory, a);
        L(x + 3.8f, y + 9.6f, x + 6.4f, y + 15.4f, 2.2f, Ivory, a);
    }

    void Star4(float x, float y, float r, Color c, float a)
    {
        float s = r * .24f;
        V(x, y - r, x - s, y, x + s, y, c, a); V(x, y + r, x + s, y, x - s, y, c, a);
        V(x - r, y, x, y + s, x, y - s, c, a); V(x + r, y, x, y - s, x, y + s, c, a);
    }

    /// <summary>A small light as on the buttons when something new waits.</summary>
    void NewLight(float x, float y, float t, float a)
    {
        float pulse = .5f + .5f * Sin(t * 1.9f);
        G(x, y, 11 + 3 * pulse, Gold, .6f * a);
        D(x, y, 2.7f + .7f * pulse, Gold, a);
    }

    void Moon(float x, float y, float r, Color c, float a)
    {
        for (int k = 0; k < 18; k++)
        {
            // A band of triangles from horn to horn, widest in the middle.
            float v0 = k / 18f, v1 = (k + 1) / 18f, a0 = .32f + v0 * 4.42f, a1 = .32f + v1 * 4.42f, in0 = r * (1 - .62f * Sin(v0 * 3.1416f)), in1 = r * (1 - .62f * Sin(v1 * 3.1416f));
            V(x + Cos(a0) * r, y + Sin(a0) * r, x + Cos(a1) * r, y + Sin(a1) * r, x + Cos(a1) * in1, y + Sin(a1) * in1, c, a);
            V(x + Cos(a0) * r, y + Sin(a0) * r, x + Cos(a1) * in1, y + Sin(a1) * in1, x + Cos(a0) * in0, y + Sin(a0) * in0, c, a);
        }
    }

    void Sun(float x, float y, float r, float t, Color c, float a)
    {
        D(x, y, r * .5f, c, a);
        for (int k = 0; k < 8; k++)
        {
            float turn = k * .7854f + t * .12f;
            L(x + Cos(turn) * r * .74f, y + Sin(turn) * r * .74f, x + Cos(turn) * r, y + Sin(turn) * r, Max(1, r * .16f), c, a);
        }
    }

    /// <summary>The sign of an open decision: a butterfly in a round frame.</summary>
    void Butterfly(float x, float y, float r, float t, float a)
    {
        D(x, y, r, Night0, .8f * a);
        R(x, y, r, 1.2f, Wing, .8f * a);
        float w = r * .66f * (.72f + .28f * Sin(t * 2.4f)), h = r * .66f;
        for (int side = -1; side <= 1; side += 2)
        {
            V(x, y, x + side * w * .95f, y - h, x + side * w * 1.05f, y - h * .12f, Wing, a);
            V(x, y, x + side * w * .98f, y - h * .12f, x + side * w * .55f, y + h * .82f, Wing, a);
        }
        L(x, y - h * .55f, x, y + h * .6f, 1.2f, Wing, a);
    }

    /// <summary>A symbol from the dreams (18 units wide). "shown": how much of its strokes is there; "slip": how far the hand slips.</summary>
    void Symbol(string name, float x, float y, float s, float width, Color c, float a, float shown, float slip, int seed)
    {
        int count = Strokes(name);
        float left = shown * count;
        for (int p = 0; p < count; p++)
        {
            int corners = Corners(name, p);
            float drawn = Min(1, Max(0, left - p)) * (corners - 1);
            for (int k = 1; k < corners; k++)
            {
                float part = Min(1, drawn - (k - 1));
                if (part <= 0) break;
                float x0 = At(name, p, k - 1, 0) + slip * 9 * (N(seed + p * 31 + k - 1, 51) - .5f), y0 = At(name, p, k - 1, 1) + slip * 9 * (N(seed + p * 31 + k - 1, 52) - .5f);
                float x1 = At(name, p, k, 0) + slip * 9 * (N(seed + p * 31 + k, 51) - .5f), y1 = At(name, p, k, 1) + slip * 9 * (N(seed + p * 31 + k, 52) - .5f);
                L(x + x0 * s, y - y0 * s, x + Mid(x0, x1, part) * s, y - Mid(y0, y1, part) * s, width, c, a);
            }
        }
    }

    /// <summary>A symbol as a constellation: faint lines and a star at every corner.</summary>
    void Stars(string name, float x, float y, float s, Color c, float t, float a)
    {
        Symbol(name, x, y, s, .8f, c, .45f * a, 1, 0, 0);
        int count = Strokes(name);
        for (int p = 0; p < count; p++)
        {
            int corners = Corners(name, p);
            for (int k = 0; k < corners; k++)
            {
                float px = x + At(name, p, k, 0) * s, py = y - At(name, p, k, 1) * s, shine = .75f + .25f * Sin(t * 2 + k * 1.7f + p);
                G(px, py, 5, c, .5f * a * shine);
                D(px, py, 1.3f, Ivory, a * shine);
            }
        }
    }

    /// <summary>A light with a short tail on its way from one place to another; "bend" lifts the way in the middle.</summary>
    void Mote(float x0, float y0, float x1, float y1, float bend, float v, float r, Color c, float a)
    {
        if (v <= 0 || v >= 1) return;
        for (int k = 7; k >= 0; k--)
        {
            float w = v - k * .022f;
            if (w <= 0) continue;
            float x = Mid(x0, x1, w), y = Mid(y0, y1, w) - bend * 4 * w * (1 - w);
            if (k == 0) { G(x, y, r * 4.5f, c, .7f * a); D(x, y, r, Ivory, a); }
            else D(x, y, r * (1 - k * .11f), c, a * (.5f - k * .06f));
        }
    }

    void Way(float x0, float y0, float x1, float y1, float bend, float width, Color c, float a)
    {
        for (int k = 0; k < 20; k++)
        {
            float v = k / 20f, w = (k + 1) / 20f;
            L(Mid(x0, x1, v), Mid(y0, y1, v) - bend * 4 * v * (1 - v), Mid(x0, x1, w), Mid(y0, y1, w) - bend * 4 * w * (1 - w), width, c, a);
        }
    }

    /// <summary>A small window with a few lines in it.</summary>
    void Window(float x, float y, float w, float h, int lines, float a)
    {
        Q(x, y, w, h, 4, Panel0, .95f * a); O(x, y, w, h, 4, Edge0, .9f * a);
        for (int k = 0; k < lines; k++) Q(x + 5, y + 6 + k * 6, (w - 10) * (k == 0 ? .55f : .65f + .35f * N(k, 77)), 2, 1, k == 0 ? Ivory : Gray, (k == 0 ? .9f : .5f) * a);
    }

    void Sky(int count, int seed, float t, float a)
    {
        for (int k = 0; k < count; k++)
            D((N(k, seed) - .5f) * 152, (N(k, seed + 1) - .5f) * 88, .5f + .6f * N(k, seed + 2), Ivory, a * (.3f + .25f * Sin(t * (.6f + N(k, seed + 3)) + k)));
    }

    void Key(string label, float y, float glow)
    {
        Q(-46, y - 12, 92, 24, 11, Mix(Button0, Button1, glow), 1); O(-46, y - 12, 92, 24, 11, Mix(Edge0, Aqua, glow), 1);
        W(label, 0, y, 14, Mix(Ivory, White, glow), 1);
    }

    // ---------------------------------------------------------------- controls

    void Turn(float t)
    {
        float swing = Sin(t * .9f), turn = swing * 1.1f;
        for (int half = 0; half < 2; half++)
        {
            // First what lies behind the Mind, then what lies in front of it.
            for (int k = 0; k < 6; k++)
            {
                float at = k * 1.0472f + turn, deep = Sin(at);
                if ((half == 0) != (deep < 0)) continue;
                Bubble(Cos(at) * 56, deep * 17 - 4, 7.5f + deep * 2.2f, 30 + k * 55, 4, t, .75f + .25f * deep, 0, 1);
            }
            if (half == 0) Core(0, -4, 9, t, 1);
        }
        Pointer(-swing * 30, 24, 0, 1);
        L(-swing * 30 - 13, 32, -swing * 30 - 7, 32, 1.4f, Aqua, .7f); L(-swing * 30 + 13, 32, -swing * 30 + 19, 32, 1.4f, Aqua, .7f);
    }

    void Zoom(float t)
    {
        float near = .5f - .5f * Cos(t * .9f), s = .55f + 1.05f * near;
        for (int k = 0; k < 5; k++) Bubble(-14 + Cos(k * 1.2566f + .5f) * 34 * s, Sin(k * 1.2566f + .5f) * 24 * s, 6.5f * s, 40 + k * 60, 4, t, 1, 0, 1);
        Core(-14, 0, 8 * s, t, 1);
        if (Touch())
        {
            float apart = 7 + 14 * near;
            Pointer(-14 - apart, apart * .7f, 0, 1); Pointer(-14 + apart, -apart * .7f, 0, 1);
            return;
        }
        // The mouse with its wheel: its notches run along.
        Q(51, -17, 20, 34, 10, Panel0, .95f); O(51, -17, 20, 34, 10, Ivory, .8f);
        Q(58.5f, -10, 5, 12, 2.5f, Button1, 1);
        for (int k = 0; k < 3; k++) { float v = Frac(near * 3 + k / 3f); L(59.5f, 1 - v * 10, 62.5f, 1 - v * 10, 1, Aqua, Sin(v * 3.1416f)); }
    }

    void Choose(float t)
    {
        float p = Frac(t / 7) * 7, open = Span(p, 1.5f, 5.3f, .5f);
        float there = Ramp(p, 0, 1.2f) - Ramp(p, 3, 4.6f);
        Bubble(-38, -4, 19, 200, 7, t, 1, 0, 1);
        R(-38, -4, 23, 1.3f, Aqua, open);
        Bubble(0, -34, 7, 320, 3, t, .6f, 0, 1);
        Window(20 + 8 * (1 - open), -34, 50, 60, 8, open);
        Pointer(Mid(4, -34, there), Mid(28, 0, there), p < 3 ? (p - 1.2f) / .7f : (p - 4.7f) / .7f, 1);
    }

    void Hover(float t)
    {
        float p = Frac(t / 6) * 6, there = Ramp(p, .3f, 1.5f) - Ramp(p, 4.4f, 5.7f), card = Span(p, 1.4f, 4.7f, .4f);
        Bubble(-36, 0, 17, 45, 6, t, 1, 0, 1);
        Q(-8, -32, 78, 50, 6, Panel0, .95f * card); O(-8, -32, 78, 50, 6, Edge0, card);
        D(1, -23, 2.6f, Gold, card);
        Q(8, -25, 34, 3, 1.5f, Ivory, .9f * card); Q(8, -16, 52, 2, 1, Gray, .6f * card); Q(8, -9, 44, 2, 1, Gray, .6f * card);
        Q(8, 1, 54, 2, 1, Edge0, card); Q(8, 1, 31, 2, 1, Aqua, card); Q(8, 8, 38, 2, 1, Gold, .7f * card);
        Pointer(Mid(-4, -32, there), Mid(34, 4, there), 0, 1);
    }

    void Speed(float t)
    {
        // Slow, faster, and with a click on the number back to normal.
        float p = Frac(t / 8) * 8, knob = .42f - .3f * Ramp(p, .5f, 1.8f) + .72f * Ramp(p, 2.4f, 4.6f) - .42f * Ramp(p, 6.2f, 6.5f);
        // The way so far is the area under the pace, so nothing jumps while the pace changes.
        float way = p + 1.6f * Ramp(p, 2.4f, 6.4f) * 4;
        Core(0, -16, 7, t, 1);
        for (int k = 0; k < 3; k++) { float at = way * .4363f + k * 2.0944f; Bubble(Cos(at) * 46, -16 + Sin(at) * 17, 6.5f, 30 + k * 110, 3, t, 1, 0, 1); }
        Q(-60, 27, 80, 4, 2, Edge0, 1); Q(-60, 27, 80 * knob, 4, 2, Aqua, 1);
        L(-60 + 80 * .42f, 23, -60 + 80 * .42f, 35, 1.5f, Gray, .9f);
        D(-60 + 80 * knob, 29, 6.5f, White, 1); D(-60 + 80 * knob, 29, 4, Aqua, 1);
        float click = Span(p, 5.7f, 6.9f, .3f);
        float pace = Exp((knob - .42f) * 5.3f) + .001f;
        W(Whole(pace) + "." + Whole(Floor(pace * 10) % 10) + "×", 48, 29, 15, Mix(Aqua, White, click), 1);
        if (p > 5) Pointer(Mid(70, 52, Ramp(p, 5, 6)), Mid(40, 32, Ramp(p, 5, 6)), (p - 6.1f) / .7f, Span(p, 5, 7.7f, .3f));
    }

    void Mindset(float t)
    {
        float p = Frac(t / 12) * 12, set = -.5f + 1.05f * Ramp(p, 1, 3.4f) - 1.05f * Ramp(p, 9.6f, 11.6f);
        float now = set + .2f * Sin(t * 1.3f) + .11f * Sin(t * 2.9f + 1);
        Color shell = now > 0 ? Mix(Neutral, Good, now * 1.4f) : Mix(Neutral, Bad, -now * 1.4f);
        G(0, -14, 40, shell, .5f); D(0, -14, 20, shell, .16f); R(0, -14, 20, 2, shell, .9f);
        for (int k = 0; k < 6; k++) { float at = k * 1.05f + t * .7f; D(Cos(at) * 11, -14 + Sin(at) * (6 + k), 1.3f, Ivory, .9f); }
        Q(-56, 26, 112, 7, 3, Edge0, 1);
        float end = 56 * now;
        Q(Min(0, end), 26, Abs(end), 7, 0, shell, 1);
        L(0, 23, 0, 36, 1.5f, Gray, 1);
        R(56 * set, 29.5f, 6.5f, 2.6f, White, 1);
        L(end, 20, end, 39, 2, White, 1);
    }

    void Overview(float t)
    {
        float p = Frac(t / 10) * 10, wide = Ramp(p, 1, 3) - Ramp(p, 8.8f, 10), far = Ramp(p, 4.6f, 7) - Ramp(p, 8.8f, 10);
        float s = 1.9f - 1.05f * wide - .72f * far;
        for (int k = 0; k < 34; k++)
        {
            float turn = k * .5f + t * .05f, reach = (70 + k * 9.5f) * (s + .16f) * .52f;
            Far(Cos(turn) * reach, -9 + Sin(turn) * reach * .5f, .9f + .8f * N(k, 31), 190 + 90 * N(k, 32), far);
        }
        for (int k = 0; k < 7; k++) { float at = k * .8976f + t * .12f; Bubble(Cos(at) * 46 * s, -9 + Sin(at) * 24 * s, 6.5f * s, 30 + k * 48, s > .4f ? 3 : 0, t, 1, 0, 1); }
        Core(0, -9, 8 * s, t, 1);
        Key(far > .02f || p > 3.6f && p < 9 ? X("Unendlichkeit", "Infinity") : X("Übersicht", "Overview"), 33, Max(Span(p, .5f, 1.6f, .4f), Span(p, 4.1f, 5.2f, .4f)));
    }

    void Tour(float t)
    {
        float p = Frac(t / 9) * 3;
        int leg = (int)Floor(p);
        float v = Ramp(p - leg, .35f, 1), from = leg * 2.0944f - 2.3f, at = from + 2.0944f * v;
        for (int k = 0; k < 3; k++) Bubble(Cos(k * 2.0944f - 2.3f) * 48, Sin(k * 2.0944f - 2.3f) * 27, 11, 40 + k * 100, 5, t, 1, 0, 1);
        Core(0, 0, 7, t, .9f);
        for (int k = 1; k < 22; k++) D(Cos(at - k * .085f) * 48, Sin(at - k * .085f) * 27, 1, Aqua, .5f * (1 - k / 22f));
        // The corners of a viewfinder glide from one reality to the next.
        float x = Cos(at) * 48, y = Sin(at) * 27, w = 17, h = 15;
        for (int sx = -1; sx <= 1; sx += 2) for (int sy = -1; sy <= 1; sy += 2)
        {
            L(x + sx * w, y + sy * h, x + sx * (w - 6), y + sy * h, 1.5f, Aqua, .95f);
            L(x + sx * w, y + sy * h, x + sx * w, y + sy * (h - 6), 1.5f, Aqua, .95f);
        }
    }

    void Hide(float t)
    {
        float p = Frac(t / 8) * 8, shown = 1 - Span(p, 1.6f, 6.6f, 1);
        Sky(18, 60, t, .8f);
        Core(0, -2, 9, t, 1);
        for (int k = 0; k < 4; k++) { float at = k * 1.5708f + t * .2f; Bubble(Cos(at) * 34, -2 + Sin(at) * 19, 6.5f, 60 + k * 80, 3, t, 1, 0, 1); }
        Window(-74, -42, 32, 26, 3, shown); Window(-74, -12, 32, 54, 7, shown); Window(42, -42, 32, 50, 7, shown); Window(30, 18, 44, 24, 3, shown);
        // The way back: the small eye at the top right.
        float eye = Span(p, 5, 7, .5f);
        A(62, -29, 9, 1.3f, 215, 325, Aqua, eye); A(62, -39.5f, 9, 1.3f, 35, 145, Aqua, eye); D(62, -34.3f, 2.2f, Aqua, eye);
    }

    void ThesesAndProof(float t)
    {
        float p = Frac(t / 10) * 10, words = Span(p, 0, 5, .8f), proof = Span(p, 5, 10, .8f);
        for (int k = 0; k < 9; k++)
        {
            // Every letter hovers first and then falls into its place.
            float fall = Ramp(p, .3f + k * .12f, 1.6f + k * .12f), wide = 6 + 5 * N(k, 41);
            Q(-52 + (k % 5) * 21 + (1 - fall) * 26 * (N(k, 42) - .5f), -31 + (k < 5 ? 0 : 9) + (1 - fall) * 20 * (N(k, 43) - .5f), wide + 6, 2.6f, 1.3f, Ivory, words * (.3f + .6f * fall));
        }
        Core(26, 16, 6, t, words); Bubble(-26, 16, 11, 205, 5, t, words, 0, 1);
        Way(-14, 16, 18, 16, 0, 1, Blue, .4f * words); Mote(-14, 16, 18, 16, 0, Frac(t * .45f), 1.5f, Gold, words);
        float before = 0, beforeY = 0;
        for (int k = 0; k <= 90; k++)
        {
            float at = k * .06981f, r = 26 + 8 * Sin(at * 3 + t * .8f) + 5 * Sin(at * 5 - t * .6f), x = Cos(at) * r * 1.4f, y = Sin(at) * r;
            if (k > 0) L(before, beforeY, x, y, 1.4f, H(190 + 60 * Sin(at + t * .4f), .45f, 1), .85f * proof);
            before = x; beforeY = y;
        }
        for (int k = 0; k < 5; k++) { float at = t * .5f + k * 1.2566f; G(Cos(at) * 15, Sin(at) * 10, 9, Violet, .7f * proof); D(Cos(at) * 15, Sin(at) * 10, 1.8f, Ivory, proof); }
    }

    // ---------------------------------------------------------------- the Mind and its realities

    void Birth(float t)
    {
        float p = Frac(t / 10) * 10, burst = Ramp(p, 1.8f, 3.2f), gone = 1 - Ramp(p, 9.3f, 10);
        Sky(26, 64, t, .9f);
        G(0, 0, 4 + 9 * Ramp(p, .2f, 1.8f), White, (1 - burst) * gone);
        D(0, 0, .6f + 2 * Ramp(p, .2f, 1.8f), White, gone);
        G(0, 0, 90 * burst + 1, Warm, .95f * burst * (1 - Ramp(p, 2.6f, 4.8f)));
        float shell = Ramp(p, 1.9f, 5.4f);
        for (int k = 0; k < 60; k++)
        {
            float at = N(k, 45) * 6.283f, r = shell * (34 + 44 * N(k, 46));
            D(Cos(at) * r * 1.25f, Sin(at) * r, 1.2f, H(20 + 200 * N(k, 47), .4f, 1), (1 - Ramp(p, 3, 5.6f)) * burst);
        }
        R(0, 0, 70 * shell + 1, 1.5f, Blue, .6f * burst * (1 - Ramp(p, 3, 5)));
        Core(0, 0, 10 * Ramp(p, 2.4f, 4.4f), t, Ramp(p, 2.4f, 4) * gone);
        for (int k = 0; k < 5; k++)
        {
            float come = Ramp(p, 4.8f + k * .7f, 5.9f + k * .7f), at = k * 1.2566f + .3f + t * .1f;
            Bubble(Cos(at) * 50 * come, Sin(at) * 28 * come, 7.5f * come, 205 + k * 65, 3, t, come * gone, 0, 1);
        }
    }

    void TheMind(float t)
    {
        Sky(16, 68, t, .7f);
        Core(0, 0, 18, t, 1);
        float wave = Frac(t / 5);
        R(0, 0, 20 + 40 * wave, 1.4f, Gold, .5f * (1 - wave) * Ramp(wave, 0, .1f));
    }

    void OneReality(float t)
    {
        Bubble(-33, 0, 29, 200, 14, t, 1, 0, 1);
        // Next to it a world with other laws: the same points fall quickly and jump back.
        G(41, 0, 40, H(30, .5f, 1), .16f); D(41, 0, 25, H(30, .55f, .55f), .22f); R(41, 0, 25, 1.1f, H(30, .35f, 1), .62f); A(41, 0, 21, 1.3f, 212, 255, Ivory, .4f);
        for (int k = 0; k < 7; k++)
        {
            float x = (k - 3) * 6, floor = Sqrt(480 - x * x), v = Frac(t * (.75f + .3f * N(k, 48)) + N(k, 49)), y = floor - 4 * v * (1 - v) * (22 + 10 * N(k, 50));
            G(41 + x, y, 4.5f, H(30, .5f, 1), .4f); D(41 + x, y, 1.4f, H(30, .2f, 1), 1);
        }
    }

    void Thread(float t)
    {
        Core(-50, 6, 10, t, 1);
        Way(-39, 5, 24, -2, 9, 1.1f, H(190, .4f, 1), .4f);
        float p = Frac(t / 2.4f);
        Mote(-39, 5, 24, -2, 9, p * 1.4f, 1.8f, Gold, 1);
        float hit = Span(p, .7f, 1, .12f);
        G(44, -4, 40, H(190, .5f, 1), .35f * hit);
        Bubble(44, -4, 20, 190, 7, t, 1, 0, 1);
        W(X("Zyklus ", "Cycle ") + Whole(12 + Floor(t / 2.4f + .28f) % 60), 44, 31, 13, Mix(Gray, Ivory, hit), 1);
    }

    void LifeRing(float t)
    {
        float p = Frac(t / 9), life = Min(1, p * 1.12f), a = 1 - Ramp(p, .95f, 1);
        Bubble(0, 0, 25, 150, (int)Floor(3 + life * 9), t, 1, 0, 1);
        R(0, 0, 33, 1, Gray, .3f);
        A(0, 0, 33, 2.6f, -90, -90 + 360 * life, Gold, .95f * a);
        for (int k = 0; k < 5; k++)
        {
            float at = -1.5708f + k * 1.2566f;
            L(Cos(at) * 30, Sin(at) * 30, Cos(at) * 37, Sin(at) * 37, 1.5f, life * 5 >= k ? Ivory : Gray, .9f);
        }
        float end = -1.5708f + 6.2832f * life;
        G(Cos(end) * 33, Sin(end) * 33, 8, Gold, .9f * a); D(Cos(end) * 33, Sin(end) * 33, 2, Ivory, a);
    }

    void Seed(float t)
    {
        float p = Frac(t / 10), grown = Ramp(p, .05f, .85f), a = 1 - Ramp(p, .94f, 1);
        Bubble(0, 0, 36, 260, 0, t, 1, 0, 1);
        G(0, 0, 8 + 22 * grown, Gold, (.5f + .4f * grown) * a); D(0, 0, 1.4f + 3.6f * grown, Core1, a);
        for (int k = 0; k < 16; k++)
        {
            // A new point appears at the light and drifts out among the others.
            float born = k / 17f * .85f, out0 = Ramp(p, born, born + .1f), at = N(k, 15) * 6.283f + t * (.3f + .4f * N(k, 16)), r = (12 + 19 * N(k, 17)) * out0;
            G(Cos(at) * r, Sin(at) * r, 5, H(260, .5f, 1), .4f * out0 * a); D(Cos(at) * r, Sin(at) * r, 1.5f, H(260, .2f, 1), out0 * a);
        }
    }

    void Shell(float t)
    {
        float mood = Sin(t * .7f);
        for (int k = 0; k < 2; k++)
        {
            float m = k == 0 ? mood : -mood, x = k == 0 ? -36 : 36;
            Color c = m > 0 ? Mix(Neutral, Good, m) : Mix(Neutral, Bad, -m);
            G(x, 0, 48, c, .5f * Abs(m) + .08f); D(x, 0, 25, c, .15f); R(x, 0, 24, 3, c, .3f); R(x, 0, 25, 1.4f, c, .95f);
            for (int j = 0; j < 8; j++) { float at = N(j, 18) * 6.283f + t * (.4f + .6f * N(j, 19)), r = 6 + 14 * N(j, 20); D(x + Cos(at) * r, Sin(at) * r, 1.4f, Mix(Ivory, c, .4f), .95f); }
        }
    }

    void Street(float t)
    {
        Bubble(0, 0, 32, 215, 8, t, 1, 0, .8f);
        for (int k = 0; k < 13; k++)
        {
            float x = (k - 6) * 4.5f, v = Frac(t * .9f + N(k, 22)), high = Sqrt(Max(0, 860 - x * x)), y = Mid(-high, high - 7, v);
            L(x, y, x - 1.3f, y + 7, 1.2f, Blue, .75f * Sin(v * 3.1416f));
        }
    }

    void Prison(float t)
    {
        Bubble(0, 0, 32, 30, 9, t, 1, 0, .8f);
        for (int k = -3; k <= 3; k++) { float high = Sqrt(960 - k * k * 68); L(k * 8.3f, -high, k * 8.3f, high, 2.2f, Gray, .9f); }
    }

    void Power(float t)
    {
        Bubble(0, 8, 29, 280, 12, t, 1, 0, 1);
        float up = -30 + Sin(t * 1.3f);
        G(0, up, 26, Good, .5f);
        V(-15, up + 8, -15, up - 8, -6, up + 8, Good, .95f); V(-9, up + 8, 0, up - 13, 9, up + 8, Good, .95f); V(6, up + 8, 15, up - 8, 15, up + 8, Good, .95f);
        Q(-15, up + 7, 30, 4, 1, Good, 1);
    }

    void Alien(float t)
    {
        Bubble(-34, 0, 25, 285, 8, t, 1, 0, 1);
        for (int k = 0; k < 2; k++) { float lean = Cos(t * (.8f + k * .5f) + k); Oval(-34, 0, 32, Max(2, 13 * Abs(lean)), k * 70 + 25, 1.1f, Violet, .6f); }
        for (int k = 0; k < 10; k++)
        {
            // Signs that nobody can read, each one of its own.
            float x = 14 + (k % 5) * 13, y = k < 5 ? -13 : 11, a = .55f + .45f * Sin(t * 1.4f + k * 1.3f);
            int kind = (k * 3 + (k < 5 ? 0 : 1)) % 5;
            if (kind == 0) { R(x, y, 4.5f, 1.3f, Violet, a); L(x, y - 8, x, y + 1, 1.3f, Violet, a); }
            else if (kind == 1) { L(x - 4, y + 5, x, y - 6, 1.3f, Violet, a); L(x, y - 6, x + 4, y + 5, 1.3f, Violet, a); D(x, y + 1, 1.3f, Violet, a); }
            else if (kind == 2) { A(x, y - 2, 4.5f, 1.3f, 180, 360, Violet, a); L(x - 4.5f, y + 5, x + 4.5f, y + 5, 1.3f, Violet, a); }
            else if (kind == 3) { L(x - 4, y - 5, x + 4, y - 5, 1.3f, Violet, a); L(x + 4, y - 5, x - 4, y + 5, 1.3f, Violet, a); L(x - 1, y + 5, x + 4, y + 5, 1.3f, Violet, a); }
            else { L(x, y - 6, x, y + 6, 1.3f, Violet, a); A(x, y, 4.5f, 1.3f, 300, 420, Violet, a); }
        }
    }

    void Mine(float t)
    {
        float p = Frac(t / 8), chosen = Span(p, .42f, .95f, .06f), press = Ramp(p, .4f, .5f);
        Bubble(-34, 0, 23, 200, 8, t, 1, 0, 1);
        Oval(-34, 0, 33, 11, 14 + 8 * Sin(t * .4f), 1.6f, Blue, 1);
        Bubble(42, 0, 19, 30, 7, t, 1, 0, 1);
        Oval(42, 0, 30, 10, 0, 1.5f, White, chosen);
        Pointer(Mid(72, 47, Ramp(p, .15f, .36f)), Mid(38, 6, Ramp(p, .15f, .36f)), press, Span(p, .08f, .72f, .08f));
    }

    void Addiction(float t)
    {
        Bubble(0, 0, 32, 300, 6, t, 1, 0, .8f);
        float ox = 0, oy = 0;
        for (int k = 1; k <= 40; k++)
        {
            float u = k / 40f, w = u * 10 - t * 2.4f, x = Cos(w) * u * 26, y = Sin(w) * u * 26;
            L(ox, oy, x, y, 1.5f, H(300 + u * 120, .6f, 1), .8f); ox = x; oy = y;
        }
    }

    void Criminal(float t)
    {
        Bubble(0, 0, 32, 215, 9, t, 1, 0, .8f);
        float at = t * 1.3f, x = Cos(at) * 32, y = -10 + Sin(at) * 9;
        Color c = Frac(t * 1.25f) < .5f ? Bad : H(218, .65f, 1);
        G(x, y, 20, c, 1); D(x, y, 2.8f, c, 1);
    }

    void Seclusion(float t)
    {
        Bubble(0, 0, 32, 235, 8, t * .4f, 1, 0, .8f);
        D(0, 0, 20 + 1.2f * Sin(t * .7f), Ivory, .2f); G(0, 0, 37, Ivory, .4f); Oval(0, 0, 21, 8, t * 6, 1.2f, Ivory, .6f);
    }

    void Eclipse(float t)
    {
        float p = Frac(t / 9), x = Mid(-92, 92, p), near = Max(0, 1 - Abs(x) / 46), dark = Ramp(near, .1f, .8f);
        Core(0, 0, 24, t, 1);
        G(x, 3, 44, Good, .9f * dark);
        D(x, 3, 19, Night0, .93f * dark); Bubble(x, 3, 19, 215, 7, t, 1 - .55f * dark, 0, 1 - .4f * dark);
        R(x, 3, 19.5f, 1.8f, Gold, dark);
    }

    void Unison(float t)
    {
        // First light runs along all threads, then everything breathes together.
        float p = Frac(t / 12), all = Span(p, .36f, 1, .1f), beat = all * (.5f - .5f * Cos((p - .36f) * 12 * 2.2f));
        G(0, 0, 70, Warm, .5f * beat);
        for (int k = 0; k < 5; k++)
        {
            float turn = k * 1.2566f + .5f, x = Cos(turn) * 56, y = Sin(turn) * 31, run = Ramp(p, .02f + k * .03f, .26f + k * .03f);
            L(0, 0, x, y, 1, H(k * 72, .4f, 1), .25f + .5f * beat);
            Mote(0, 0, x, y, 0, run, 1.7f, H(k * 72, .4f, 1), 1);
            Bubble(x, y, 10.5f * (1 + .13f * beat), k * 72, 4, t, 1, 0, 1);
        }
        Core(0, 0, 11 * (1 + .16f * beat), t, 1);
    }

    void Music(float t)
    {
        // Two beats a second and a half: rings run outwards, the realities hop by turns.
        float beats = t / .75f, step = Frac(beats), kick = Exp(-step * 4);
        int odd = (int)Floor(beats) % 2;
        for (int k = 0; k < 3; k++)
        {
            float u = (step + k) / 3;
            R(0, 4, 12 + 58 * u, 1.3f, H(Floor(beats - k) * 47 % 360, .45f, 1), .5f * (1 - u) * (1 - u));
        }
        Core(0, 4, 10 * (1 + .18f * kick), t, 1);
        for (int k = 0; k < 4; k++)
        {
            float x = -57 + k * 38 + Sin((beats + k) * 3.1416f) * 3, hop = k % 2 == odd ? Sin(3.1416f * step) * 13 : 0;
            if (k == 1 || k == 2) x = x * 1.75f;
            Bubble(x, (k == 0 || k == 3 ? 8 : -12) - hop, 10 * (1 + .1f * kick), k * 85, 4, t, 1, 0, 1);
        }
        // A pair of notes.
        float nx = 0, ny = -29 - 3 * kick;
        L(nx - 4, ny + 6, nx - 4, ny - 6, 1.6f, Aqua, .95f);
        L(nx + 5, ny + 4, nx + 5, ny - 8, 1.6f, Aqua, .95f);
        L(nx - 4, ny - 6, nx + 5, ny - 8, 2.2f, Aqua, .95f);
        D(nx - 6, ny + 6, 2.6f, Aqua, .95f);
        D(nx + 3, ny + 4, 2.6f, Aqua, .95f);
    }

    void Listen(float t)
    {
        // A loudspeaker on the left, its sound runs to the Mind, and the world moves along.
        float beats = t / .75f, step = Frac(beats), kick = Exp(-step * 4);
        int odd = (int)Floor(beats) % 2;
        Q(-71, -29, 30, 54, 5, Panel0, .95f); O(-71, -29, 30, 54, 5, Edge0, 1);
        R(-56, 6, 9 + 1.5f * kick, 1.8f, Aqua, .95f);
        D(-56, 6, 3.5f + kick, Aqua, .9f);
        D(-56, -15, 3, Aqua, .8f);
        for (int k = 0; k < 3; k++)
        {
            float u = Frac(beats * .5f + k / 3f);
            A(-56, 4, 24 + 34 * u, 1.6f, -26, 26, Aqua, .8f * Sin(3.1416f * u));
        }
        Core(20, 0, 10 * (1 + .18f * kick), t, 1);
        for (int k = 0; k < 3; k++)
        {
            float hop = k % 2 == odd ? Sin(3.1416f * step) * 12 : 0;
            Bubble(k == 0 ? 0 : k == 1 ? 42 : 62, (k == 0 ? 30 : k == 1 ? 24 : -4) - hop, 9 * (1 + .1f * kick), 40 + k * 95, 4, t, 1, 0, 1);
        }
    }

    void Rare(float t)
    {
        Sky(14, 72, t, .7f);
        Oval(0, 0, 41, 12, 18 + 5 * Sin(t * .5f), 1.3f, Good, .9f); Oval(0, 0, 41, 12, -24 + 5 * Sin(t * .4f + 2), 1.3f, Good, .7f);
        Bubble(0, 0, 25, 48, 10, -t, 1, 0, 1);
        for (int k = 0; k < 2; k++) { float at = t * (k == 0 ? .8f : -.6f) + k * 2, lean = (k == 0 ? 18 + 5 * Sin(t * .5f) : -24 + 5 * Sin(t * .4f + 2)) * .01745f, x = Cos(at) * 41, y = Sin(at) * 12; G(x * Cos(lean) - y * Sin(lean), x * Sin(lean) + y * Cos(lean), 7, Good, .9f); }
    }

    // ---------------------------------------------------------------- within a life

    void Sparks(float t)
    {
        for (int k = 0; k < 2; k++)
        {
            float x = k == 0 ? -36 : 36, p = Frac(t / 3.6f + k * .5f);
            Color c = k == 0 ? Good : Bad;
            Bubble(x, 4, 21, k == 0 ? 45 : 355, 6, t, 1, 0, 1);
            float a = (1 - Ramp(p, .3f, .8f)) * Ramp(p, 0, .05f);
            R(x, 4, 8 + 28 * p, 1.4f, c, .7f * a);
            for (int j = 0; j < 14; j++)
            {
                float at = j * .4488f + N(j, 23), r = (12 + 26 * N(j, 24)) * Sqrt(p * 1.2f), y = 4 + Sin(at) * r + 16 * p * p;
                G(x + Cos(at) * r, y, 5, c, .7f * a); D(x + Cos(at) * r, y, 1.5f, Mix(c, White, .4f), a);
            }
            W(k == 0 ? "+" : "−", x, -28 - 9 * p, 18, c, a);
        }
    }

    void Ages(float t)
    {
        // The same kite, drawn by a baby, a child, a young person and a grown-up.
        float p = Frac(t / 12) * 4;
        int age = (int)Floor(p);
        float v = p - age, slip = age == 0 ? 1.15f : age == 1 ? .5f : age == 2 ? .17f : 0;
        Symbol("kite", -34, -4, 3.3f, 1.7f, Mix(Gold, Aqua, age / 3f), 1 - Ramp(v, .92f, 1), Ramp(v, .02f, .5f) * (age == 0 ? .7f : 1), slip, 5);
        string word = age == 0 ? X("„dadada“", "“dadada”") : age == 1 ? X("„Drachen da!“", "“Kite up!”") : age == 2 ? X("„Er fliegt!“", "“It flies!”") : X("„Er schwebt.“", "“It soars.”");
        W(word, 36, -6, 13, Ivory, Span(v, .1f, 1, .1f));
        for (int k = 0; k < 4; k++) D(21 + k * 10, 14, k == age ? 3 : 1.8f, k <= age ? Gold : Gray, k <= age ? 1 : .5f);
    }

    void Figure(float t)
    {
        float p = Frac(t / 8), form = Span(p, .2f, .8f, .16f);
        Bubble(0, 0, 39, 195, 0, t, 1, 0, 1);
        G(0, 0, 36, Gold, .3f * form);
        int count = Strokes("bird"), n = 0;
        for (int s = 0; s < count; s++)
        {
            int corners = Corners("bird", s);
            for (int k = 0; k < corners * 2 - 1; k++)
            {
                int j = (int)Floor(k / 2f), j1 = k % 2 == 1 && j < corners - 1 ? j + 1 : j;
                float px = (At("bird", s, j, 0) + At("bird", s, j1, 0)) * 1.4f, py = -(At("bird", s, j, 1) + At("bird", s, j1, 1)) * 1.4f;
                float at = N(n, 25) * 6.283f + t * (.4f + .5f * N(n, 26)), r = 6 + 27 * N(n, 27), x = Mid(Cos(at) * r, px, form), y = Mid(Sin(at) * r, py, form);
                G(x, y, 5.5f, H(195 - 150 * form, .5f, 1), .5f); D(x, y, 1.6f, Ivory, 1);
                n++;
            }
        }
    }

    void Echo(float t)
    {
        float p = Frac(t / 5), v = Ramp(p, .08f, .6f), lit = Span(p, .55f, 1, .15f);
        float ox = 0, oy = 0;
        for (int k = 0; k <= 46; k++)
        {
            float w = k / 46f, near = Exp(-70 * (w - v) * (w - v)) * Span(p, .03f, .7f, .1f), x = Mid(-32, 32, w), y = Sin(w * 25 - t * 5) * (2 + 11 * near) * Sin(w * 3.1416f);
            if (k > 0) L(ox, oy, x, y, 1.1f + near * 1.4f, Wave, .22f + .75f * near);
            ox = x; oy = y;
        }
        Bubble(-52, 0, 19, 200, 6, t, 1, 0, 1); Bubble(52, 0, 19, 320, 6, t, 1, 0, 1);
        G(52, 0, 38, Wave, .6f * lit); R(52, 0, 21 + 10 * Ramp(p, .55f, 1), 1.4f, Wave, .8f * lit * (1 - Ramp(p, .7f, 1)));
    }

    void Thought(float t)
    {
        // The lying eight circles at the edge; when the premonition comes true it opens into a ring and flashes.
        float p = Frac(t / 8), true0 = Ramp(p, .66f, .72f), gone = Ramp(p, .7f, .9f), at = -2.6f + Min(p, .7f) * 9, a = Ramp(p, 0, .06f) * (1 - gone), open = 26 * gone;
        Bubble(0, 0, 31, 320, 9, t, 1, 0, 1);
        float x = Cos(at) * 28, y = Sin(at) * 28, ox = 0, oy = 0;
        G(x, y, 26, Wave, .75f * a);
        for (int k = 0; k <= 32; k++)
        {
            float w = k * .19635f, nx = x + 11 * Sin(w) + open * Cos(w), ny = y - 6.4f * Sin(2 * w) - open * Sin(w);
            if (k > 0) L(ox, oy, nx, ny, 1.5f, Wave, a);
            ox = nx; oy = ny;
        }
        float flash = true0 * (1 - gone);
        G(Mid(x, 0, gone), Mid(y, 0, gone), 48, Ivory, .9f * flash); R(0, 0, 31 + 24 * gone, 1.6f, Wave, .9f * flash);
    }

    void Phase(float t)
    {
        float p = Frac(t / 9) * 3;
        int now = (int)Floor(p);
        float v = p - now, flash = Span(v, 0, .45f, .06f), a = Span(v, .02f, .72f, .1f);
        G(0, -9, 56, Aqua, .6f * flash); R(0, -9, 26 + 18 * Ramp(v, 0, .45f), 1.5f, Aqua, .7f * flash);
        Bubble(0, -9, 25, 165, 6 + now * 4, t, 1, 0, 1);
        W("→ " + (now == 0 ? X("Kindheit", "Childhood") : now == 1 ? X("Jugend", "Youth") : X("Erwachsenenalter", "Adulthood")), 0, 34 - 7 * Ramp(v, 0, .7f), 14, Aqua, a);
    }

    void KnotOfPoints(float t)
    {
        // Pulled together more and more, and loose again as soon as something good happens.
        float p = Frac(t / 9), tight = Ramp(p, .08f, .5f) * (1 - Ramp(p, .68f, .84f)), good = Span(p, .64f, .9f, .06f);
        Bubble(0, 0, 34, 250, 0, t, 1, 0, 1);
        G(9, -6, 26, H(250, .55f, 1), .75f * tight);
        for (int k = 0; k < 13; k++)
        {
            float turn = N(k, 9) * 6.283f + t * (.5f + .8f * N(k, 10)) * (k % 2 == 0 ? 1 : -1), far = 7 + 20 * N(k, 11);
            float x = Mid(Cos(turn) * far, 9 + Cos(turn) * 4.5f, tight), y = Mid(Sin(turn) * far, -6 + Sin(turn) * 4.5f, tight);
            G(x, y, 5, H(250, .5f, 1), .4f); D(x, y, 1.5f, Ivory, .95f);
        }
        G(0, 0, 60, Good, .4f * good); W("+", 46, 8 - 26 * Ramp(p, .64f, .9f), 18, Good, good);
        for (int k = 0; k < 3; k++) W("−", 46, 8 - 26 * Ramp(p, .08f + k * .13f, .3f + k * .13f), 18, Bad, Span(p, .08f + k * .13f, .3f + k * .13f, .06f));
    }

    void Kin(float t)
    {
        // The same thing happens to both, then light runs from both sides to the middle of the arc.
        float p = Frac(t / 7), a = Span(p, .26f, .92f, .1f), run = Ramp(p, .3f, .75f), met = Span(p, .02f, .5f, .08f);
        Bubble(-48, 14, 21, 200, 7, t, 1, 0, 1); Bubble(48, 14, 21, 130, 7, t + 3, 1, 0, 1);
        Symbol("umbrella", -48, 14, 1.25f, 1.2f, Ivory, met, 1, 0, 3); Symbol("umbrella", 48, 14, 1.25f, 1.2f, Ivory, Span(p, .1f, .56f, .08f), 1, 0, 3);
        Color c = H(165, .3f, 1);
        Way(-44, -8, 44, -8, 25, 1.1f, c, .35f * a);
        for (int side = -1; side <= 1; side += 2)
            for (int k = 0; k < 6; k++)
            {
                float w = .5f * Max(0, run - k * .05f), x = side * (44 - 88 * w), y = -8 - 100 * w * (1 - w);
                G(x, y, 8 - k, c, .55f * a * (1 - k / 6f)); if (k == 0) D(x, y, 1.7f, Ivory, a);
            }
    }

    /// <summary>A quiet thread from one reality to another in its own colour.</summary>
    void SoftThread(float t, Color c, float hue0, float hue1)
    {
        float p = Frac(t / 5), v = Ramp(p, .05f, .75f), a = Span(p, 0, .95f, .12f), ox = 0, oy = 0;
        for (int j = 0; j <= 36; j++)
        {
            float w = j / 36f, near = Max(0, 1 - Abs(w - v) * 4), x = Mid(-33, 33, w), y = 8 * Sin(w * 9 - t * 2.4f) * Sin(w * 3.1416f);
            if (j > 0) L(ox, oy, x, y, 1.2f + 1.2f * near, c, (.25f + .7f * near) * a);
            ox = x; oy = y;
        }
        G(52, 0, 38, c, .7f * Span(p, .6f, 1, .15f));
        Bubble(-52, 0, 20, hue0, 6, t, 1, 0, 1); Bubble(52, 0, 20, hue1, 6, t + 2, 1, 0, 1);
    }

    void Rebirth(float t)
    {
        float p = Frac(t / 9), grow = Ramp(p, .22f, .6f), a = 1 - Ramp(p, .94f, 1), glow = Span(p, .12f, .55f, .12f), x = Mid(-42, 34, grow), r = 5 + 23 * grow;
        G(-42, 0, 60, H(280, .5f, 1), .75f * glow);
        // The light of the old life arrives.
        Mote(-76, -44, -42, 0, 0, Ramp(p, 0, .13f), 2.4f, H(280, .4f, 1), 1);
        Way(-42, 0, x, 0, 6 * grow, 1, H(200, .4f, 1), .4f * grow * a);
        Core(-42, 0, 13, t, 1);
        Bubble(x, 0, r, 200, 7, t, a * Ramp(p, .2f, .26f), 0, 1); R(x, 0, r + 5, 1.2f, Blue, .8f * a * grow);
        Symbol("heart", x, 0, 1.7f, 1.4f, Ivory, Span(p, .56f, .86f, .08f), 1, 0, 3);
    }

    void Night(float t)
    {
        float p = Frac(t / 9), dark = Ramp(p, .5f, .515f) * (1 - Ramp(p, .8f, .98f));
        Bubble(0, 0, 30, 25, 10, t, 1, 0, 1 - .78f * dark);
        for (int k = 0; k < 5; k++)
        {
            // One bad thing after the other, until it is too much.
            float q = p - .08f - k * .085f, a = Span(q, 0, .16f, .05f);
            R(0, 0, 6 + 170 * Max(0, q), 1.4f, Bad, .8f * a); W("−", 40 + 1.8f * k, 18 - k * 9, 15, Bad, Ramp(q, 0, .02f) * (1 - Ramp(p, .5f, .55f)));
        }
        D(0, 0, 30, Night0, .55f * dark); R(0, 0, 30, 1.2f, NightBlue, .5f * dark);
    }

    void Feedback(float t)
    {
        Core(-50, 0, 11, t, 1);
        Way(26, 2, -38, 0, 14, 1, H(160, .4f, 1), .25f);
        for (int k = 0; k < 8; k++)
        {
            float v = Frac(t * .32f + k / 8f), a = Sin(v * 3.1416f);
            float x = Mid(26, -38, v), y = Mid(2, 0, v) - 14 * 4 * v * (1 - v) + 3 * Sin(k * 2.4f);
            G(x, y, 7, H(160, .5f, 1), .7f * a); D(x, y, 1.8f, H(160, .2f, 1), a);
        }
        float tone = Frac(t * .32f * 8);
        R(-50, 0, 13 + 12 * tone, 1.2f, Gold, .55f * (1 - tone));
        Bubble(44, 3, 21, 160, 7, t * .5f, 1, .5f + .5f * Sin(t * .4f), .85f);
    }

    void Sleep(float t)
    {
        float breath = 1 + .045f * Sin(t * 1.2f);
        Bubble(0, 4, 29 * breath, 228, 10, t * .2f, 1, 1, .62f + .12f * Sin(t * 1.2f));
        for (int k = 0; k < 3; k++)
        {
            float v = Frac(t * .22f + k / 3f);
            W("z", 24 + 22 * v + 3 * Sin(v * 6), -12 - 26 * v, 15, NightBlue, Sin(v * 3.1416f));
        }
    }

    void Dream(float t)
    {
        float p = Frac(t / 7), a = Span(p, .08f, .92f, .22f);
        Bubble(0, 0, 41 + Sin(t * 1.2f), 232, 11, t * .2f, 1, 1, .6f);
        Stars(Floor(t / 7) % 2 == 0 ? "boat" : "tree", 0, -4, 2.7f, Dreamy, t, a);
    }

    void Decision(float t)
    {
        float p = Frac(t / 9) * 9, card = Span(p, 2, 5.6f, .5f), open = 1 - Ramp(p, 5, 5.6f) + Ramp(p, 8.6f, 9), late = Span(p, 6.6f, 8.6f, .5f);
        Bubble(-40, 4, 21, 120, 7, t, 1, 0, 1);
        G(-40, 4, 44, Good, .6f * late); Star4(-40, 4, 26 * late, Good, .7f * late);
        Butterfly(-23, -17, 11, t, open);
        Q(0, -30, 72, 52, 7, Panel0, .96f * card); O(0, -30, 72, 52, 7, Edge0, card);
        Q(8, -22, 50, 2.4f, 1.2f, Ivory, .9f * card); Q(8, -14, 38, 2.4f, 1.2f, Ivory, .9f * card);
        float pick = Ramp(p, 4.2f, 4.5f);
        Q(7, -4, 27, 17, 7, Mix(Button0, Button1, pick), card); O(7, -4, 27, 17, 7, Mix(Edge0, Aqua, pick), card); Q(39, -4, 27, 17, 7, Button0, card); O(39, -4, 27, 17, 7, Edge0, card);
        Q(13, 3.5f, 15, 2, 1, Ivory, card); Q(45, 3.5f, 15, 2, 1, Ivory, card);
        float go = Ramp(p, .6f, 1.8f), on = Ramp(p, 3, 4.1f);
        Pointer(Mid(Mid(20, -32, go), 22, on), Mid(Mid(38, 8, go), 6, on), (p - 4.3f) / .7f, 1 - Ramp(p, 5, 5.6f));
        if (late > 0) W(X("Jahre später", "Years later"), 34, 6, 13, Good, late);
    }

    void Result(float t)
    {
        float p = Frac(t / 7), shrink = Ramp(p, .36f, .52f), v = Ramp(p, .5f, .76f), glow = Span(p, .74f, 1, .1f);
        Core(-48, 0, 11 * (1 + .12f * glow), t, 1);
        R(-48, 0, 12 + 34 * Ramp(p, .75f, 1), 1.5f, Gold, .8f * glow * (1 - Ramp(p, .8f, 1)));
        float grow = Ramp(p, 0, .08f), r = 24 * grow * (1 - shrink);
        G(42, 0, 46, Good, .8f * Span(p, .28f, .58f, .1f));
        Bubble(42, 0, r, 95, 9, t + 6 * shrink, 1 - shrink, 0, 1);
        A(42, 0, r + 5, 2, -90, -90 + 360 * Min(1, p / .34f), Gold, .9f * (1 - shrink) * grow);
        for (int k = 0; k < 12; k++) { float at = k * .5236f, far = 34 * Ramp(p, .48f, .72f); D(42 + Cos(at) * far, Sin(at) * far, 1.4f, Good, Span(p, .48f, .72f, .06f)); }
        if (v < 1 && p > .5f) { G(Mid(42, -48, v), -12 * Sin(v * 3.1416f), 15, Gold, 1); D(Mid(42, -48, v), -12 * Sin(v * 3.1416f), 4, Core1, 1); }
    }

    void Bluescreen(float t)
    {
        float p = Frac(t / 8), blue = Ramp(p, .34f, .36f), off = Ramp(p, .7f, .78f), back = 1 - Ramp(p, .96f, 1);
        Core(-52, 0, 9, t, 1);
        // The thread tears: both ends draw back.
        float torn = Ramp(p, .36f, .5f);
        L(-41, 0, Mid(-9, -40, torn), 6 * torn, 1.1f, Mix(Aqua, Gray, blue), .6f * (1 - .6f * torn)); L(Mid(-9, 12, torn), 6 * torn, 13, 0, 1.1f, Mix(Aqua, Gray, blue), .6f * (1 - torn));
        Bubble(40, 0, 27, 205, 8, Min(p, .34f) * 8, (1 - blue) * Ramp(p, 0, .06f), 0, 1);
        float flat = 1 - off, a = blue * back * (1 - Ramp(p, .8f, .9f));
        if (flat > .04f)
        {
            G(40, 0, 44 * flat + 4, Blue0, .5f * a);
            for (int k = -13; k < 13; k++)
            {
                // The disc, line by line: it goes out like an old tube, flat first.
                float y = (k + .5f) * 2.08f, w = Sqrt(Max(0, 729 - y * y)), shift = 2.5f * Max(0, Sin(t * 9 + k * 1.7f) - .8f) * 5;
                Q(40 - w + shift, (y - 1.1f) * flat, 2 * w, Max(.6f, 2.2f * flat), 0, Blue0, a * (k % 2 == 0 ? 1 : .82f));
            }
            W(":(", 40, 0, 26, White, a * (1 - Ramp(p, .69f, .72f)));
        }
        else { L(40 - 27 * (1 - Ramp(p, .78f, .86f)), 0, 40 + 27 * (1 - Ramp(p, .78f, .86f)), 0, 1.6f, White, a); }
    }

    // ---------------------------------------------------------------- signs

    void NewStar(float t)
    {
        float p = Frac(t / 8) * 8, seen = Ramp(p, 4.2f, 4.7f) * (1 - Ramp(p, 7.4f, 8)), press = Span(p, 3.6f, 4.8f, .3f);
        Q(-46, -15, 92, 30, 14, Mix(Button0, Button1, press), 1); O(-46, -15, 92, 30, 14, Mix(Edge0, Aqua, press), 1);
        W(X("Das Buch", "The book"), 0, 0, 15, Ivory, 1);
        NewLight(37, -8, t, 1 - seen);
        Pointer(Mid(58, 14, Ramp(p, 2, 3.6f)), Mid(36, 6, Ramp(p, 2, 3.6f)), (p - 3.9f) / .7f, Span(p, 1.8f, 6, .5f));
    }

    void LogLine(float y, string mark, float t, float a)
    {
        Color c = mark == "good" ? Good : mark == "bad" ? Bad : mark == "wave" ? Aqua : mark == "moon" ? NightBlue : mark == "sun" ? Morning : Aqua;
        if (mark == "moon") Moon(-58, y, 7, c, a);
        else if (mark == "sun") Sun(-58, y, 8, t, c, a);
        else if (mark == "ring") { R(-58, y, 5.6f, 1.6f, c, a); D(-58, y, 1.9f, c, a); }
        else if (mark == "star") Star4(-58, y, 8, Good, a);
        else { G(-58, y, 9, c, .5f * a); D(-58, y, 3.7f, c, a); }
    }

    void LogDots(float t)
    {
        Q(-73, -40, 146, 80, 7, Panel0, .8f); O(-73, -40, 146, 80, 7, Edge0, .9f);
        for (int k = 0; k < 3; k++)
        {
            float y = -23 + k * 23, a = .55f + .45f * Span(Frac(t / 6 - k / 3f), 0, .36f, .1f);
            LogLine(y, k == 0 ? "good" : k == 1 ? "bad" : "wave", t, a);
            W(k == 0 ? X("ein Fest im Garten", "a garden party") : k == 1 ? X("Zug verpasst", "missed the train") : X("ein ferner Gedanke", "a distant thought"), 9, y, 13, Ivory, a);
        }
    }

    void MoonSun(float t)
    {
        float p = Frac(t / 8), day = Span(p, .5f, 1, .1f), dusk = 1 - day;
        Bubble(18, 0, 28, 205 + 25 * dusk, 9, t * .3f, 1, dusk, .6f + .4f * day);
        G(-42, 0, 26, NightBlue, .4f * dusk); Moon(-42, 0, 16, NightBlue, dusk);
        G(-42, 0, 30, Morning, .5f * day); Sun(-42, 0, 18, t, Morning, day);
        for (int k = 0; k < 2; k++) { float v = Frac(t * .3f + k / 2f); W("z", 48 + 14 * v, -14 - 20 * v, 14, NightBlue, Sin(v * 3.1416f) * dusk); }
    }

    void SystemNote(float t)
    {
        float p = Frac(t / 9) * 3;
        int k = (int)Floor(p);
        float a = Span(p - k, 0, 1, .15f), pulse = Frac(t / 3);
        R(0, -14, 13, 3, Aqua, 1); D(0, -14, 4.4f, Aqua, 1);
        R(0, -14, 14 + 14 * pulse, 1.3f, Aqua, .6f * (1 - pulse));
        W(k == 0 ? X("Rückmeldung an den Geist", "Feedback to the Mind") : k == 1 ? X("Neue Phase: Jugend", "New phase: youth") : X("Das Ergebnis ist gefunden", "The result is found"), 0, 27, 13, Ivory, a);
    }

    void RealityList(float t)
    {
        Q(-73, -42, 146, 84, 7, Panel0, .8f); O(-73, -42, 146, 84, 7, Edge0, .9f);
        int chosen = (int)Floor(t / 3) % 3;
        for (int k = 0; k < 3; k++)
        {
            float y = -27 + k * 26, mood = Sin(t * .5f + k * 2.2f), life = Frac(t * .03f * (1 + k * .4f) + .2f + k * .27f);
            Color c = mood > 0 ? Mix(Neutral, Good, mood) : Mix(Neutral, Bad, -mood);
            if (k == chosen) Q(-69, y - 10, 138, 24, 5, Button1, .7f * Span(Frac(t / 3), 0, 1, .15f));
            G(-58, y - 1, 9, c, .5f); D(-58, y - 1, 3.8f, c, 1);
            Q(-46, y - 4, 40 + 12 * k, 2.8f, 1.4f, Ivory, .9f); Q(-46, y + 2, 66 - 9 * k, 2, 1, Gray, .55f);
            Q(-46, y + 8, 106, 1.8f, 0, Edge0, 1); Q(-46, y + 8, 106 * life, 1.8f, 0, k == chosen ? Aqua : c, 1);
        }
    }

    void Curve(float t)
    {
        float p = Min(1, Frac(t / 10) * 1.2f), a = 1 - Ramp(Frac(t / 10), .94f, 1);
        L(-70, 0, 70, 0, 1, Gray, .35f);
        float ox = 0, oy = 0;
        for (int k = 0; k <= 70; k++)
        {
            float v = k / 70f;
            if (v > p) break;
            float m = .55f * Sin(v * 7 + .6f) + .28f * Sin(v * 17 + 2), x = -70 + 140 * v, y = -30 * m;
            Color c = m > 0 ? Mix(Neutral, Good, m * 1.6f) : Mix(Neutral, Bad, -m * 1.6f);
            if (k > 0) L(ox, oy, x, y, 2, c, a);
            if (k % 9 == 5) { L(x, 40, x, 40 - 5 - 5 * N(k, 30), 2, N(k, 29) + m > .5f ? Good : Bad, .85f * a); }
            ox = x; oy = y;
        }
        G(ox, oy, 9, Ivory, .8f * a); D(ox, oy, 2.4f, White, a);
    }

    void SkyLight(float t, Color c)
    {
        float a = Span(Frac(t / 6), .1f, .95f, .35f);
        G(0, -58, 130, c, .95f * a); G(0, -46, 80, c, .5f * a);
        Sky(26, 76, t, .9f);
        Core(0, 20, 6, t, 1);
        for (int k = 0; k < 5; k++) { float at = k * 1.2566f + t * .15f; Bubble(Cos(at) * 34, 20 + Sin(at) * 11, 4.5f, 40 + k * 66, 0, t, 1, 0, 1); }
    }

    // ---------------------------------------------------------------- far away

    void Minds(float t)
    {
        Sky(16, 80, t, .7f);
        for (int m = 0; m < 3; m++)
        {
            float x = m == 0 ? -46 : m == 1 ? 6 : 50, y = (m == 1 ? 14 : -10) + 3 * Sin(t * .5f + m * 2), hue = 200 + m * 70;
            Far(x, y, m == 1 ? 7 : 5.5f, hue, 1);
            for (int k = 0; k < 4 + m; k++)
            {
                float at = t * (.6f + .12f * k) + k * 1.7f, r = 14 + 2.6f * k, lean = k * .9f + m, px = Cos(at) * r, py = Sin(at) * r * .4f;
                D(x + px * Cos(lean) - py * Sin(lean), y + px * Sin(lean) + py * Cos(lean), 1.9f, H(hue + k * 24, .45f, 1), 1);
            }
        }
    }

    void Shapes(float t)
    {
        // Loose, a ring, loose, a spiral, loose, two rings.
        float p = Frac(t / 18) * 3;
        int kind = (int)Floor(p);
        float form = Span(p - kind, .15f, 1, .25f);
        Far(0, 0, 9, 205, 1);
        for (int k = 0; k < 9; k++)
        {
            float loose = t * (.4f + .25f * N(k, 33)) + k * 2.1f, reach = 24 + 16 * N(k, 34), lean = N(k, 35) * 3;
            float ax = Cos(loose) * reach, ay = Sin(loose) * reach * .45f, x0 = ax * Cos(lean) - ay * Sin(lean), y0 = ax * Sin(lean) + ay * Cos(lean);
            float at = t * .5f + (kind == 1 ? k * .62f : kind == 0 ? k * .69813f : k * 1.3963f), r = kind == 0 ? 36 : kind == 1 ? 15 + k * 3 : k < 5 ? 22 : 38;
            if (kind == 2 && k >= 5) at = -t * .4f + k * 1.5708f;
            float x = Mid(x0, Cos(at) * r * 1.3f, form), y = Mid(y0, Sin(at) * r * .9f, form);
            G(x, y, 8, H(180 + k * 14, .5f, 1), .5f); D(x, y, 2.7f, H(180 + k * 14, .35f, 1), 1);
        }
    }

    void Play(float t)
    {
        // The first throw misses, the second one hits.
        float p = Frac(t / 7) * 2;
        int turn = (int)Floor(p);
        float v = Ramp(p - turn, .1f, .6f), hit = turn == 1 ? Span(p - 1, .58f, 1, .08f) : 0;
        float wobble = hit * 4 * Sin(t * 13) * (1 - Ramp(p - 1, .6f, 1));
        Far(-54, 10, 7, 205, 1); Far(52 + wobble, -8, 7 + 2 * hit, 300, 1);
        R(52, -8, 9 + 22 * Ramp(p - 1, .58f, 1), 1.4f, Violet, hit * (1 - Ramp(p - 1, .65f, 1)));
        float x1 = turn == 0 ? 74 : 52, y1 = turn == 0 ? 36 : -8;
        Way(-54, 10, Mid(-54, x1, v), Mid(10, y1, v), 9 * v, 1.2f, Aqua, .55f * (1 - Ramp(p - turn, .6f, .8f)));
        Mote(-54, 10, x1, y1, 9, v, 2.4f, Aqua, 1);
    }

    void Duet(float t)
    {
        float p = Frac(t / 9), beat = .5f - .5f * Cos(Max(0, p - .3f) * 9 * 3.1416f), a = Span(p, .3f, .97f, .05f), pulse = beat * beat * a;
        for (int side = -1; side <= 1; side += 2)
        {
            G(side * 40, 0, 40, Aqua, .85f * pulse); R(side * 40, 0, 15 + 9 * pulse, 1.4f, Aqua, .7f * pulse);
            Far(side * 40, 0, 7 + 1.5f * pulse, side < 0 ? 205 : 320, 1);
        }
        Way(-32, 0, 32, 0, 16, 1, H(205, .5f, 1), .3f * Span(p, .02f, .36f, .06f));
        Mote(-32, 0, 32, 0, 16, Ramp(p, .02f, .3f), 2.2f, H(205, .5f, 1), 1);
    }

    void Infinity(float t)
    {
        float p = Frac(t / 10), out0 = Ramp(p, .06f, .7f) * (1 - Ramp(p, .9f, 1)), s = Pow(.13f, out0);
        for (int k = 0; k < 60; k++)
        {
            float at = k * 2.4f, r = 28 * Sqrt(k + 1.5f) * s * 3, x = Cos(at) * r * 1.35f, y = Sin(at) * r * .8f;
            if (Abs(x) < 86 && Abs(y) < 54) Far(x, y, 1.3f + 1.6f * N(k, 36) * (1 + s), 180 + 130 * N(k, 37), Ramp(out0, .1f, .5f));
        }
        for (int k = 0; k < 6; k++) { float at = k * 1.0472f + t * .15f; Bubble(Cos(at) * 48 * s, Sin(at) * 28 * s, 8 * s, 30 + k * 55, s > .5f ? 4 : 0, t, 1, 0, 1); }
        Core(0, 0, Max(2.2f, 11 * s), t, 1);
    }

    void Spiral(float t)
    {
        float wave = Frac(t / 7) * 1.4f, born = Frac(t / 7);
        G(0, 0, 44, Blue, .35f);
        for (int arm = 0; arm < 4; arm++) for (int k = 0; k < 24; k++)
        {
            float v = (k + 1) / 24f, at = arm * 1.5708f + v * 4.2f - t * .1f, r = 5 + 68 * v, x = Cos(at) * r + 3 * (N(k, arm + 38) - .5f), y = Sin(at) * r * .56f + 3 * (N(k, arm + 90) - .5f);
            float lit = Exp(-90 * (v - wave) * (v - wave));
            G(x, y, 4 + 5 * lit, H(200 + 80 * v, .4f, 1), (.35f + .6f * lit) * (1.1f - v * .5f)); D(x, y, .9f + .9f * lit, Ivory, .75f + .25f * lit);
        }
        Far(0, 0, 3.4f, 40, 1);
        float bx = Cos(2.4f - t * .1f) * 44, by = Sin(2.4f - t * .1f) * 25;
        G(bx, by, 22 * Ramp(born, 0, .3f), Warm, 1 - Ramp(born, .25f, .8f)); D(bx, by, 2.4f, White, Ramp(born, 0, .3f) * (1 - Ramp(born, .8f, 1)));
    }

    void Expanse(float t)
    {
        float p = Frac(t / 12) * 3;
        int kind = (int)Floor(p);
        float v = p - kind, a = Ramp(v, .05f, .45f) * (1 - Ramp(v, .88f, 1));
        Sky(24, 84, t, .7f);
        if (kind == 0)
            for (int k = 0; k < 11; k++) G((N(k, 53) - .5f) * 86 + 3 * Sin(t * .3f + k), (N(k, 54) - .5f) * 40, (18 + 20 * N(k, 55)) * (.4f + .6f * a), k % 2 == 0 ? H(175, .55f, 1) : H(285, .5f, 1), .42f * a);
        else if (kind == 1)
            for (int k = 0; k < 19; k++) { float x = (k - 9) * 7, y = 15 * Sin(k * .62f + t * .4f), at = Ramp(a * 1.6f - k / 32f, 0, .5f); G(x, y, 7, Blue, .7f * at); D(x, y, 1.6f, Ivory, at); }
        else
            for (int k = 0; k < 5; k++) { float x = -52 + k * 26 + 5 * Sin(t * .5f), y = 9 * Sin(k * 1.1f + t * .4f); Far(x, y, 3.6f * a, 30 + k * 20, a); D(x + 9 * Cos(t + k), y + 5 * Sin(t + k), 1.1f, Ivory, .8f * a); }
        Star4(0, 0, 30 * Span(v, 0, .3f, .14f), White, .7f * Span(v, 0, .3f, .14f));
    }

    void Edge(float t)
    {
        float p = Frac(t / 8), v = Ramp(p, .32f, .66f) * (1 - Ramp(p, .94f, 1)), shift = -62 * v;
        for (int k = 0; k < 40; k++) D(Frac(N(k, 56) + shift / 200) * 200 - 100, (N(k, 57) - .5f) * 88, .5f + .7f * N(k, 58), Ivory, .5f);
        Core(-24 + shift, 4, 8, t, 1);
        for (int k = 0; k < 8; k++) G(94 + shift + (N(k, 53) - .5f) * 34, -6 + (N(k, 54) - .5f) * 30, 18, k % 2 == 0 ? H(175, .55f, 1) : H(285, .5f, 1), .5f);
        O(-76, -44, 152, 88, 6, Edge0, .9f);
        NewLight(70, -6, t * 1.4f, 1 - Ramp(v, .2f, .7f));
        Pointer(Mid(22, -36, v), 20, 0, Span(p, .18f, .8f, .1f));
    }

    void Sights(float t)
    {
        float p = Frac(t / 12) * 3;
        int stop = (int)Floor(p);
        float v = p - stop, move = Ramp(v, .72f, 1), at = stop + move, calm = Span(v, 0, .74f, .15f);
        for (int k = 0; k < 40; k++) D(Frac(N(k, 56) - at / 3) * 170 - 85, (N(k, 57) - .5f) * 84, .5f + .7f * N(k, 58), Ivory, .5f);
        for (int s = 0; s < 4; s++)
        {
            float x = (s - at) * 130;
            if (Abs(x) > 110) continue;
            int kind = s % 3;
            if (kind == 0) for (int k = 0; k < 8; k++) G(x + (N(k, 53) - .5f) * 50, -10 + (N(k, 54) - .5f) * 28, 20, k % 2 == 0 ? H(175, .55f, 1) : H(285, .5f, 1), .45f);
            else if (kind == 1) { Far(x, -10, 7, 45, 1); for (int k = 0; k < 3; k++) { float b = t * .7f + k * 2.0944f; Bubble(x + Cos(b) * 26, -10 + Sin(b) * 11, 4.5f, 160 + k * 60, 0, t, 1, 0, 1); } }
            else for (int k = 0; k < 44; k++) { float w = (k + 1) / 44f, b = k % 2 * 3.1416f + w * 6 - t * .15f; D(x + Cos(b) * 44 * w, -10 + Sin(b) * 22 * w, 1.2f, H(200 + 80 * w, .3f, 1), .95f); }
        }
        W(stop == 0 ? X("Morgennebel", "Morning Mist") : stop == 1 ? X("Ferne Realitäten", "Distant realities") : X("Die große Spirale", "The great spiral"), 0, 33, 13, Ivory, calm);
    }

    // ---------------------------------------------------------------- what remains

    void Afterglow(float t)
    {
        float come = Frac(t / 9);
        Core(0, 0, 7, t, 1);
        for (int ring = 0; ring < 3; ring++)
        {
            float w = 26 + ring * 21, h = 12 + ring * 13;
            Oval(0, 0, w, h, 0, 1, ring == 0 ? Gold : ring == 1 ? Blue : Aqua, .3f);
            for (int k = 0; k < 4 + ring * 3; k++)
            {
                float at = k * 6.2832f / (4 + ring * 3) + t * (.22f - ring * .05f) + ring, x = Cos(at) * w, y = Sin(at) * h;
                bool last = ring == 2 && k == 0;
                float a = last ? Ramp(come, .3f, .42f) * (1 - Ramp(come, .95f, 1)) : 1;
                if (last) { float v = Ramp(come, .05f, .36f); if (v < 1) { G(x * v, y * v, 9, Gold, .9f); D(x * v, y * v, 2, Ivory, 1); } }
                G(x, y, 7, H(30 + 47 * k + 90 * ring, .4f, 1), .6f * a); D(x, y, 1.7f + N(k, ring + 59), Ivory, a);
            }
        }
    }

    void Cradle(float t)
    {
        Sky(18, 88, t, .6f);
        Core(-52, -22, 5, t, .8f); Oval(-52, -22, 17, 9, 0, 1, Gold, .3f);
        float rock = 7 * Sin(t * .8f);
        for (int k = 0; k < 24; k++)
        {
            float a0 = (20 + k * 5.83f + rock) * .01745f, a1 = (25.83f + k * 5.83f + rock) * .01745f;
            L(16 + Cos(a0) * 38, -12 + Sin(a0) * 34, 16 + Cos(a1) * 38, -12 + Sin(a1) * 34, 1.5f, Gold, .6f);
        }
        for (int k = 0; k < 5; k++)
        {
            float at = (36 + k * 27 + rock) * .01745f, x = 16 + Cos(at) * 27, y = -12 + Sin(at) * 24, shine = .8f + .2f * Sin(t * 1.5f + k * 2);
            G(x, y, 12, H(35 + k * 12, .4f, 1), .8f * shine); D(x, y, 3, Core1, shine);
        }
    }

    void Trail(float t)
    {
        float v = Frac(t / 9), at = v * 22;
        L(-70, 26, 70, 26, 1, Gray, .5f);
        for (int k = 0; k < 22; k++)
        {
            float strong = k == 14 ? 1 : .15f + .55f * N(k, 62), x = -68 + k * 6.45f, near = Exp(-1.6f * (at - k - .5f) * (at - k - .5f));
            Color c = k == 14 ? Good : Aqua;
            L(x, 26, x, 26 - 50 * strong, 2.6f, Mix(c, White, .5f * near), .4f + .6f * Max(near, strong * .7f));
            if (k == 14) G(x, -24, 11, Good, .7f);
        }
        float px = -70 + 142 * v;
        D(px, 26, 4, White, 1); G(px, 26, 10, Aqua, .8f);
    }

    /// <summary>An arc between two stars of the Afterglow.</summary>
    void ArcBetween(float t, Color c, float bend, bool sameLife)
    {
        float p = Frac(t / 5), a = Span(p, 0, 1, .15f);
        Stars3(t);
        if (sameLife) L(-48, 20, 48, 20, 1.2f, Gray, .6f);
        Way(-48, 20, 48, 20, bend, 1.4f + .8f * a, c, .4f + .55f * a);
        Mote(-48, 20, 48, 20, bend, p * 1.2f, 2.3f, c, 1);
        for (int side = -1; side <= 1; side += 2) { G(side * 48, 20, 14, Ivory, .6f); D(side * 48, 20, 3.4f, Ivory, 1); }
    }

    void Stars3(float t)
    {
        for (int k = 0; k < 9; k++) D(-66 + 132 * N(k, 61), -38 + 76 * N(k, 62), .9f, Ivory, .25f + .15f * Sin(t + k));
    }

    void Candle(float t)
    {
        float p = Frac(t / 9), v = Ramp(p, .2f, .7f), child = Span(p, .68f, 1, .1f), flick = Sin(t * 7) * .8f + Sin(t * 11.3f) * .5f;
        Q(-61, 2, 13, 30, 2, Ivory, .9f); L(-54.5f, 2, -54.5f, -4, 1.4f, Gray, 1);
        G(-54.5f, -11, 25, Morning, .8f + .05f * flick);
        V(-59, -9, -50, -9, -54.5f + flick * .6f, -23 + flick, Morning, 1); D(-54.5f, -8.5f, 4.5f, Morning, 1); D(-54.5f, -8, 2.2f, White, 1);
        // On its way the memory passes many lives.
        for (int k = 0; k < 4; k++) Bubble(-24 + k * 17, 8 - 5 * (k % 2), 5, 170 + 40 * k, 0, t, .35f, 0, 1);
        Mote(-52, -14, 52, 6, 17, v, 2.5f, Gold, 1);
        Bubble(54, 6, 19, 40, 3, t, 1, 0, 1);
        G(54, 6, 34, Gold, .6f * child); Symbol("melody", 54, 6, 1.15f, 1.4f, Gold, child, 1, .22f, 3);
    }

    void Symphony(float t)
    {
        for (int k = 0; k < 5; k++) L(-74, -16 + k * 8, 74, -16 + k * 8, 1, Gray, .3f);
        for (int k = 0; k < 9; k++)
        {
            float v = Frac(t / 12 + k / 9f), x = 74 - 148 * v, y = 16 - 4 * Floor(9 * N(k, 65)), a = Sin(v * 3.1416f), now = Exp(-.012f * x * x);
            Color c = H(30 + 40 * k, .4f, 1);
            G(x, y, 8 + 12 * now, c, (.3f + .7f * now) * a);
            D(x, y, 3.6f, Mix(c, White, .4f * now), a); L(x + 3, y, x + 3, y - 17, 1.4f, Mix(c, White, .4f * now), a);
            R(x, y, 4 + 16 * Frac(-x / 40 + 10), 1, c, now * .4f * a);
        }
        for (int k = 0; k < 6; k++) D(-15 + k * 6, 38, k == 5 ? 1.4f + .5f * Sin(t * 2) : 1.7f, k == 5 ? Gray : Gold, .9f);
    }

    void Gift(float t)
    {
        float p = Frac(t / 9 + .1f), a = Span(p, .12f, .94f, .1f);
        G(0, 46, 90, Morning, .45f * a); Sun(0, 46, 17, t, Morning, .9f * a);
        Q(-52, -40, 104, 66, 8, Panel0, .96f * a); O(-52, -40, 104, 66, 8, Edge0, a);
        R(-31, -9, 14, 1, Edge0, a); Symbol("home", -31, -9, 1.05f, 1.2f, Paper, a, Ramp(p, .25f, .55f), 0, 0);
        for (int k = 0; k < 5; k++) Q(-9, -29 + k * 10, (k == 4 ? 30 : 46 + 8 * N(k, 66)) * Ramp(p, .22f + k * .07f, .32f + k * .07f), 2.6f, 1.3f, k == 0 ? Gold : Ivory, .85f * a);
    }

    void Book(float t)
    {
        float p = Frac(t / 11), all = 1 - Ramp(p, .94f, 1);
        Sky(22, 92, t, .5f);
        for (int k = 0; k < 7; k++)
        {
            float x = -56 + k * 18.5f, y = 22 * Sin(k * 1.9f + .5f), born = .05f + k * .105f, a = Ramp(p, born, born + .06f) * all, flash = Span(p, born, born + .14f, .05f);
            if (k > 0)
            {
                float join = Ramp(p, born + .02f, born + .1f), x0 = x - 18.5f, y0 = 22 * Sin((k - 1) * 1.9f + .5f);
                L(x0, y0, Mid(x0, x, join), Mid(y0, y, join), 1, Blue, .55f * join * all);
            }
            G(x, y, 9 + 10 * flash, Gold, .8f * a); D(x, y, 2.3f, Ivory, a); Star4(x, y, 15 * flash, Gold, .9f * flash);
        }
    }

    void Gallery(float t)
    {
        float p = Frac(t / 14) * 4;
        int now = (int)Floor(p);
        for (int k = 0; k < 4; k++)
        {
            float x = -57 + k * 38, there = now > k ? 1 : now == k ? Ramp(p - now, 0, .75f) : 0, a = 1 - Ramp(p, 3.88f, 4);
            Q(x - 16, -20, 32, 40, 3, Panel0, .9f); O(x - 16, -20, 32, 40, 3, k == now ? Aqua : Edge0, .9f);
            Symbol("boat", x, 0, 1.45f, 1.2f, Paper, a, there * (k == 0 ? .75f : 1), k == 0 ? .75f : k == 1 ? .36f : k == 2 ? .14f : 0, 9 + k * 5);
        }
        W(X("mit jedem Leben sicherer", "surer with every life"), 0, 34, 13, Gray, .9f);
    }

    void Wishes(float t)
    {
        float p = Frac(t / 10), v = Ramp(p, .16f, .46f), true0 = Span(p, .66f, 1, .1f);
        Core(26, 2, 12, t, 1);
        float x = Mid(-50, 26, v), y = Mid(4, -30, v), s = 1.15f - .3f * v;
        G(0, -58, 120, Gold, .7f * true0);
        R(-50, 4, 19, 1.2f, Aqua, .5f * (1 - v)); D(x, y, 17 * s, Panel0, .55f); R(x, y, 17 * s, 1.2f, Mix(Aqua, Good, true0), 1 - Ramp(p, .95f, 1));
        Symbol("wave", x, y, 1.15f * s, 1.5f, Mix(Aqua, Good, true0), 1 - Ramp(p, .95f, 1), 1, 0, 0);
        for (int k = 0; k < 8; k++) { float at = k * .7854f + .2f, r = 18 + 16 * Ramp(p, .66f, .95f); D(x + Cos(at) * r, y + Sin(at) * r, 1.5f, Good, true0); }
    }

    void Memories(float t)
    {
        float p = Frac(t / 11 + .12f), named = Ramp(p, .58f, .7f), all = 1 - Ramp(p, .94f, 1);
        for (int k = 0; k < 3; k++)
        {
            // Three memories come from three lives and find their place.
            float x = k == 0 ? -34 : k == 1 ? 4 : 38, y = k == 0 ? 6 : k == 1 ? -26 : 0, come = Ramp(p, .05f + k * .14f, .2f + k * .14f), x0 = x + 30 * (k - 1), y0 = 60;
            float x1 = k == 0 ? 4 : k == 1 ? 38 : -34, y1 = k == 0 ? -26 : k == 1 ? 0 : 6;
            if (k < 2) L(x, y, Mid(x, x1, named), Mid(y, y1, named), 1.2f, Dreamy, .8f * all * named);
            if (come < 1 && come > 0) Mote(x0, y0, x, y, 0, come, 2.2f, H(30 + 100 * k, .4f, 1), 1);
            float a = Ramp(come, .9f, 1) * all;
            G(x, y, 13, H(30 + 100 * k, .4f, 1), .8f * a); D(x, y, 3, Ivory, a);
        }
        W(X("Heimkehr", "Homecoming"), 2, 32, 15, Dreamy, named * all);
    }

    void Universe(float t)
    {
        float grown = .5f - .5f * Cos(t * .5f);
        for (int k = 0; k < 12; k++)
        {
            float x = (N(k, 67) - .5f) * 140 + 4 * Sin(t * .2f + k), y = (N(k, 68) - .5f) * 56 + x * .16f;
            G(x, y, 28 + 20 * N(k, 69), Mix(Slate, H(k % 3 == 0 ? 320 : k % 3 == 1 ? 185 : 35, .6f, 1), grown), .16f + .3f * grown);
        }
        Sky(44, 96, t, 1.2f);
        for (int k = 0; k < 4; k++) { float x = -34 + k * 20, y = -18 + 9 * Sin(k * 2.3f); if (k > 0) L(x - 20, -18 + 9 * Sin((k - 1) * 2.3f), x, y, .9f, Ivory, .5f * grown); D(x, y, 1.8f, White, .3f + .7f * grown); }
    }

    // ---------------------------------------------------------------- the local AI

    void AiSign0(int state, float x, float y, float s, float t, float a)
    {
        if (state == 0) R(x, y, 5 * s, 1.5f * s, Gray, a);
        else if (state == 1)
        {
            float fall = Frac(t * .7f) * 2 * s;
            L(x, y - 6 * s + fall, x, y + 1 * s + fall, 1.4f * s, Aqua, a); L(x - 3 * s, y - 2 * s + fall, x, y + 1 * s + fall, 1.4f * s, Aqua, a); L(x + 3 * s, y - 2 * s + fall, x, y + 1 * s + fall, 1.4f * s, Aqua, a);
            L(x - 6 * s, y + 6 * s, x + 6 * s, y + 6 * s, 1.4f * s, Aqua, a);
        }
        else if (state == 2) A(x, y, 5 * s, 1.5f * s, Frac(t * .28f) * 360, Frac(t * .28f) * 360 + 250, Aqua, a);
        else if (state == 3)
        {
            L(x - 5 * s, y + 4 * s, x + 3 * s, y - 5 * s, 3 * s, Gold, a); V(x - 7.4f * s, y + 6.6f * s, x - 6.2f * s, y + 3 * s, x - 3.8f * s, y + 5 * s, Gold, a);
            L(x, y + 6.4f * s, x + 7 * s * Min(1, Frac(t * .45f) * 1.4f), y + 6.4f * s, 1.3f * s, Gold, a);
        }
        else if (state == 6) D(x, y, 5 * s, Aqua, a);
        else if (state == 4) { Q(x - 3.8f * s, y - 4.6f * s, 2.5f * s, 9.2f * s, .5f * s, Aqua, a); Q(x + 1.3f * s, y - 4.6f * s, 2.5f * s, 9.2f * s, .5f * s, Aqua, a); }
        else if (state == 5) Moon(x, y, 5.6f * s, NightBlue, a);
        else { L(x, y - 6 * s, x + 7 * s, y + 6 * s, 1.4f * s, Bad, a); L(x + 7 * s, y + 6 * s, x - 7 * s, y + 6 * s, 1.4f * s, Bad, a); L(x - 7 * s, y + 6 * s, x, y - 6 * s, 1.4f * s, Bad, a); L(x, y - 1.6f * s, x, y + 2 * s, 1.4f * s, Bad, a); D(x, y + 4 * s, .8f * s, Bad, a); }
    }

    void AiState(float t)
    {
        int now = (int)Floor(t / 1.8f) % 8;
        for (int k = 0; k < 8; k++)
        {
            float x = -57 + (k % 4) * 38, y = k < 4 ? -20 : 20, lit = k == now ? Span(Frac(t / 1.8f), 0, 1, .2f) : 0;
            Q(x - 16, y - 14, 32, 28, 10, Mix(Button0, Button1, lit), 1); O(x - 16, y - 14, 32, 28, 10, Mix(Edge0, Aqua, lit), 1);
            AiSign0(k, x, y, 1.2f + .2f * lit, t, 1);
        }
    }

    void AiLine(float t)
    {
        // The foot of the button bar, with its words changing.
        float p = Frac(t / 12) * 3;
        int now = (int)Floor(p);
        float a = Span(p - now, 0, 1, .12f);
        Color c = now == 0 ? Gold : now == 1 ? NightBlue : Aqua;
        Q(-73, -36, 146, 72, 7, Panel0, .9f); O(-73, -36, 146, 72, 7, Edge0, 1);
        for (int k = 0; k < 6; k++) Q(-66 + (k % 3) * 45, -29 + (k < 3 ? 0 : 19), 42, 15, 7, Button0, 1);
        Q(-66, 11, 132, 19, 9, c, (.13f + .05f * Sin(t * 2.2f)) * a);
        AiSign0(now == 0 ? 3 : now == 1 ? 5 : 6, -55, 20.5f, .8f, t, a);
        W(now == 0 ? X("schreibt", "writing") : now == 1 ? X("ruht", "resting") : X("bereit", "ready"), 6, 20.5f, 13, Mix(c, White, .25f), a);
    }

    void AiMark(float t)
    {
        float p = Frac(t / 6), pulse = .5f + .5f * Sin(t * 2);
        Q(-73, -40, 146, 80, 7, Panel0, .8f); O(-73, -40, 146, 80, 7, Edge0, .9f);
        G(-58, -4, 14 + 4 * pulse, Good, .5f); LogLine(-4, "star", t, 1);
        LogLine(-27, "good", t, .5f); Q(-44, -28.4f, 90, 2.8f, 1.4f, Gray, .4f); LogLine(19, "bad", t, .5f); Q(-44, 17.6f, 72, 2.8f, 1.4f, Gray, .4f);
        // The line is being written.
        float w = 104 * Ramp(p, .05f, .6f);
        Q(-44, -5.5f, w, 3.2f, 1.6f, Ivory, .95f * (1 - Ramp(p, .94f, 1))); L(-42 + w, -10, -42 + w, 2, 1.3f, Gold, .5f + .5f * Sin(t * 7));
    }

    void AiSpeech(float t)
    {
        float p = Frac(t / 14) * 4;
        int stage = (int)Floor(p);
        float a = Span(p - stage, 0, 1, .15f);
        W(stage == 0 ? "xk rn otfa" : stage == 1 ? "bababa luu" : stage == 2 ? X("Haus … Regen da", "house … rain there") : X("Es regnet auf das Haus.", "It rains on the house."), 0, -8, 15, Mix(Gray, Ivory, stage / 3f), a);
        for (int k = 0; k < 4; k++) { Q(-46 + k * 24, 20, 20, 4, 2, Edge0, 1); Q(-46 + k * 24, 20, 20 * (k < stage ? 1 : k == stage ? p - stage : 0), 4, 2, Gold, .95f); }
    }

    void AiSketch(float t)
    {
        float p = Frac(t / 12) * 3;
        int now = (int)Floor(p);
        float v = p - now, a = 1 - Ramp(v, .9f, 1);
        Q(-60, -36, 72, 72, 4, Panel0, .95f); O(-60, -36, 72, 72, 4, Edge0, 1);
        Symbol("tree", -24, 0, 3.2f, 1.7f, Paper, a, Ramp(v, .03f, .55f), now == 0 ? .95f : now == 1 ? .4f : .04f, 13);
        float seen = Ramp(v, .55f, .66f) * a;
        W(now == 0 ? "2" : now == 1 ? "6" : "9", 44, -7, 26, now == 2 ? Good : Ivory, seen);
        for (int k = 0; k < 10; k++) D(26 + k * 4, 16, 1.4f, k < (now == 0 ? 2 : now == 1 ? 6 : 9) ? Good : Edge0, Max(.4f, seen));
        if (now == 2) Star4(44, -28, 7 * seen, Good, seen);
    }

    void AiHand(float t)
    {
        // The same house in four hands.
        for (int k = 0; k < 4; k++)
        {
            float x = -57 + k * 38, lit = .55f + .45f * Sin(t * .9f - k * 1.2f), shown = Ramp(Frac(t / 10), .02f + k * .08f, .3f + k * .08f), a = lit * (1 - Ramp(Frac(t / 10), .94f, 1));
            Color c = H(40 + k * 70, .35f, 1);
            float lean = k == 2 ? 7 : 0;
            float w = shown * 5;
            if (k == 0) { L(x - 11, 14, x - 11, 0, 2, c, a * Min(1, w)); A(x, 0, 11, 2, 180, 180 + 180 * Min(1, Max(0, w - 1)), c, a); L(x + 11, 0, x + 11, 14, 2, c, a * Min(1, Max(0, w - 2))); A(x, 12, 11, 2, 10, 170, c, a * Min(1, Max(0, w - 3))); }
            else if (k == 3) { D(x - 11, 14, 2, c, a * Min(1, w)); D(x - 11, -2, 2, c, a * Min(1, Max(0, w - 1))); D(x, -15, 2, c, a * Min(1, Max(0, w - 2))); D(x + 11, -2, 2, c, a * Min(1, Max(0, w - 3))); D(x + 11, 14, 2, c, a * Min(1, Max(0, w - 4))); }
            else
            {
                L(x - 11, 14, x - 11 + lean, -2, 1.6f, c, a * Min(1, w)); L(x - 11 + lean, -2, x + lean * 1.8f, -15, 1.6f, c, a * Min(1, Max(0, w - 1))); L(x + lean * 1.8f, -15, x + 11 + lean, -2, 1.6f, c, a * Min(1, Max(0, w - 2)));
                L(x + 11 + lean, -2, x + 11, 14, 1.6f, c, a * Min(1, Max(0, w - 3))); L(x + 11, 14, x - 11, 14, 1.6f, c, a * Min(1, Max(0, w - 4)));
            }
        }
    }

    void AiWait(float t)
    {
        float p = Frac(t / 8), waits = 1 - Ramp(p, .7f, .74f), move = p < .7f ? 0 : (p - .7f) * 8;
        float go = Ramp(p, .72f, .98f);
        Bubble(-40, 0, 23, 180, 8, Floor(t / 8) * 2.4f + move, 1, 0, 1 - .3f * waits);
        G(-40, 0, 46, Good, .6f * go * (1 - Ramp(p, .9f, 1)));
        for (int k = 0; k < 3; k++) D(-47 + k * 7, -33, 1.9f, Gold, waits * (.35f + .65f * Max(0, Sin(t * 3 - k * .8f))));
        Q(0, -25, 72, 50, 5, Panel0, .95f); O(0, -25, 72, 50, 5, Edge0, 1);
        for (int k = 0; k < 3; k++) Q(8, -14 + k * 12, (k == 2 ? 34 : 54) * Ramp(p, .04f + k * .21f, .24f + k * .21f), 2.8f, 1.4f, Ivory, .9f);
        int row = p < .24f ? 0 : p < .45f ? 1 : 2;
        float px = 8 + (row == 2 ? 34 : 54) * Ramp(p, .04f + row * .21f, .24f + row * .21f), py = -14 + row * 12;
        L(px + 1, py, px + 8, py - 10, 2.4f, Gold, waits);
    }
}
