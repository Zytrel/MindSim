// Round controls with a line icon, the same as the web version's round buttons (Afterglow and the theses):
// sound, pause/play, info, close, previous, next. Drawn in the scaled interface coordinates.
using System.Numerics;
using Raylib_cs;

namespace MindSim;

partial class View
{
    enum Glyph { Sound, Muted, Pause, Play, Info, Close, Previous, Next, First, Last, Peak, Camera, Eye, Network, Candle, Note, Rare }

    /// <summary>A round button (44 px like the web's), centered at (cx, cy). The hint shows below or above it on hover.</summary>
    bool RoundButton(float cx, float cy, Glyph glyph, string hint, bool hintBelow = true, float size = 44, float active = 0)
    {
        float r = size / 2;
        var f = new Rectangle(cx - r, cy - r, size, size);
        uiAreasNew.Add(f);
        var center = new Vector2(cx, cy);
        bool hovered = Raylib.CheckCollisionPointCircle(Mouse, center, r);
        bool pressed = hovered && UiPress && Raylib.IsMouseButtonDown(MouseButton.Left) && Raylib.CheckCollisionPointRec(pressStart, f);
        if (hovered) pointerHand = true;
        float glow = Hover(("round", cx, cy), hovered);
        // Web: background #070e2177, border #bfd4ff42; hover background #90dee71c, border #96d6e794.
        float highlight = MathF.Max(glow,active);
        Raylib.DrawCircleV(center, r, FadedUi(pressed ? new Color(144, 222, 231, 52) : Mix(new Color(7, 14, 33, 119), new Color(144, 222, 231, 28), highlight)));
        Raylib.DrawRing(center, r - 1, r, 0, 360, 48, FadedUi(Mix(new Color(191, 212, 255, 66), new Color(150, 214, 231, 148), highlight)));
        DrawGlyph(center, size * 21f / 44 / 24, glyph, FadedUi(Mix(Mix(Ivory, Color.White, glow),Aqua,active)));
        if (glow > 0)
        {
            float w = TextWidth(hint, 14) + 22;
            float hx = Math.Clamp(cx - w / 2, 4, LogicalWidth - w - 4), hy = hintBelow ? cy + r + 8 : cy - r - 34;
            float old = drawFade;
            drawFade = old * glow;
            Raylib.DrawRectangleRounded(new Rectangle(hx, hy, w, 26), .4f, 6, FadedUi(new Color(14, 17, 38, 245)));
            Text(hint, hx + 11, hy + 5, 14, Ivory);
            drawFade = old;
        }
        bool clicked = Clicked(f) && hovered;
        if (clicked) audio.Play(Sfx.Click);
        return clicked;
    }

    // Hover effects ease in and out like the web's CSS transitions.
    const float HoverTime = .25f;
    readonly Dictionary<object, float> hoverGlow = new();

    /// <summary>How strongly the element with this key is hovered right now, 0 to 1, easing softly.</summary>
    float Hover(object key, bool hovered)
    {
        hoverGlow.TryGetValue(key, out float v);
        v = Approach(v, hovered, Raylib.GetFrameTime() / HoverTime);
        if (v > 0) hoverGlow[key] = v; else hoverGlow.Remove(key);
        return Smooth(v);
    }

    Color FadedUi(Color c) => drawFade < 1 ? new Color(c.R, c.G, c.B, (byte)(c.A * drawFade)) : c;

    /// <summary>The icons of the web's SVGs (viewBox 24×24, stroke 1.55, round ends), scaled by s around the center.</summary>
    static void DrawGlyph(Vector2 c, float s, Glyph glyph, Color ink)
    {
        Vector2 P(float x, float y) => c + new Vector2(x - 12, y - 12) * s;
        void L(float x0, float y0, float x1, float y1, float width = 1.55f)
        {
            float wpx = width * s;
            Raylib.DrawLineEx(P(x0, y0), P(x1, y1), wpx, ink);
            Raylib.DrawCircleV(P(x0, y0), wpx / 2, ink);
            Raylib.DrawCircleV(P(x1, y1), wpx / 2, ink);
        }
        switch (glyph)
        {
            case Glyph.Sound or Glyph.Muted:
                L(4, 10, 4, 14); L(8, 6, 8, 18); L(12, 3, 12, 21); L(16, 6, 16, 18); L(20, 10, 20, 14);
                if (glyph == Glyph.Muted) L(2, 2, 22, 22, 2.5f);
                break;
            case Glyph.Network:
                L(4,15,10,5); L(10,5,20,10); L(20,10,14,20); L(14,20,4,15); L(4,15,20,10);
                Raylib.DrawCircleV(P(4,15),2.3f*s,ink);
                Raylib.DrawCircleV(P(10,5),2.3f*s,ink);
                Raylib.DrawCircleV(P(20,10),2.3f*s,ink);
                Raylib.DrawCircleV(P(14,20),2.3f*s,ink);
                break;
            case Glyph.Pause:
                L(8, 5, 8, 19, 3); L(16, 5, 16, 19, 3);
                break;
            case Glyph.Play:
                L(7, 5, 18, 12); L(18, 12, 7, 19); L(7, 19, 7, 5);
                break;
            case Glyph.Info:
                L(12, 11, 12, 18); L(10, 11, 12, 11); L(10, 18, 14, 18);
                Raylib.DrawCircleV(P(12, 6), 1.3f * s, ink);
                break;
            case Glyph.Close:
                L(5, 5, 19, 19); L(19, 5, 5, 19);
                break;
            case Glyph.First:
                L(5,5,5,19,2); L(18,5,9,12); L(9,12,18,19); L(18,19,18,5);
                break;
            case Glyph.Last:
                L(19,5,19,19,2); L(6,5,15,12); L(15,12,6,19); L(6,19,6,5);
                break;
            case Glyph.Note:
                L(9.5f,17.5f,9.5f,5.5f); L(18.5f,15.5f,18.5f,3.5f); L(9.5f,5.5f,18.5f,3.5f,2.2f);
                L(6.3f,18,7.9f,17.6f,4.4f); L(15.3f,16,16.9f,15.6f,4.4f);
                break;
            case Glyph.Rare:
                // A small light with two rings that lean against each other.
                for (int ring = 0; ring < 2; ring++)
                    for (int j = 0; j < 16; j++)
                    {
                        float u = j * MathF.Tau / 16, v = (j + 1) * MathF.Tau / 16, lean = ring == 0 ? .62f : -.62f;
                        float x1 = 9.6f * MathF.Cos(u), y1 = 4 * MathF.Sin(u), x2 = 9.6f * MathF.Cos(v), y2 = 4 * MathF.Sin(v);
                        L(12 + x1 * MathF.Cos(lean) - y1 * MathF.Sin(lean), 12 + x1 * MathF.Sin(lean) + y1 * MathF.Cos(lean),
                          12 + x2 * MathF.Cos(lean) - y2 * MathF.Sin(lean), 12 + x2 * MathF.Sin(lean) + y2 * MathF.Cos(lean), 1.5f);
                    }
                Raylib.DrawCircleV(P(12, 12), 2.2f * s, ink);
                break;
            case Glyph.Candle:
                L(9,12,9,21); L(15,12,15,21); L(9,21,15,21); L(9,12,15,12); L(12,12,12,9.5f);
                L(12,2.5f,14.2f,6.2f); L(14.2f,6.2f,12,8.6f); L(12,8.6f,9.8f,6.2f); L(9.8f,6.2f,12,2.5f);
                break;
            case Glyph.Peak:
                L(12,2,15,9); L(15,9,22,12); L(22,12,15,15); L(15,15,12,22);
                L(12,22,9,15); L(9,15,2,12); L(2,12,9,9); L(9,9,12,2);
                break;
            case Glyph.Eye:
                for (int side=-1;side<=1;side+=2)
                {
                    var previous = P(1,12);
                    for (int j=1;j<=16;j++)
                    {
                        float u=j/16f;
                        var next=P(1+22*u,12+side*7*MathF.Sin(MathF.PI*u));
                        Raylib.DrawLineEx(previous,next,1.6f*s,ink);
                        previous=next;
                    }
                }
                Raylib.DrawRing(c,2.2f*s,3.8f*s,0,360,24,ink);
                break;
            case Glyph.Camera:
                L(2,5,15,5); L(15,5,15,19); L(15,19,2,19); L(2,19,2,5);
                L(15,10,22,6); L(22,6,22,18); L(22,18,15,14);
                L(7,9,11,12); L(11,12,7,15); L(7,15,7,9);
                break;
            case Glyph.Previous:
                L(14, 5, 7, 12); L(7, 12, 14, 19);
                break;
            case Glyph.Next:
                L(10, 5, 17, 12); L(17, 12, 10, 19);
                break;
        }
    }
}
