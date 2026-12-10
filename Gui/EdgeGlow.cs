// The glow at the edge of the screen: a bluish, space-like shimmer that slowly undulates ("Wabern").
// Several waves of different length run around the whole edge, so the glow swells and ebbs in places,
// shifts between deep blue, violet and turquoise, and fine sparks of dust drift through it.
using Raylib_cs;

namespace MindSim
{
    partial class View
    {
        void DrawEdgeGlow()
        {
            int w = Raylib.GetScreenWidth(), h = Raylib.GetScreenHeight();
            float t = viewTime, depth = 34 * ui, perimeter = 2 * (w + h);
            // Fades in with the mind, so the supernova begins in complete darkness.
            float presence = Math.Clamp((introTime - IgniteAt) / 3f, 0, 1);
            if (presence <= 0) return;
            const int step = 5;
            Raylib.BeginBlendMode(BlendMode.Additive);
            for (int edge = 0; edge < 4; edge++)
            {
                int length = edge % 2 == 0 ? w : h;
                for (int s = 0; s < length; s += step)
                {
                    // Position along the whole edge (clockwise), so that the waves flow around the corners.
                    float along = edge switch { 0 => s, 1 => w + s, 2 => w + h + (w - s), _ => 2 * w + h + (h - s) } / perimeter * MathF.Tau;
                    float wave = 0.5f + 0.22f * MathF.Sin(along * 3 + t * 0.35f) + 0.16f * MathF.Sin(along * 7 - t * 0.6f)
                               + 0.08f * MathF.Sin(along * 17 + t * 1.1f) + 0.06f * MathF.Sin(along * 2 - t * 0.17f);
                    float hue = 226 + 20 * MathF.Sin(along * 2 + t * 0.12f) - 12 * MathF.Sin(along * 5 - t * 0.21f);
                    var color = Raylib.ColorFromHSV(hue, 0.78f, 1f);
                    float d = depth * (0.5f + 1.5f * wave);
                    // A wide, soft veil and a narrow, brighter seam.
                    Band(edge, s, step, d * 1.8f, Alpha(color, (0.05f + 0.12f * wave) * presence), w, h);
                    Band(edge, s, step, d * 0.55f, Alpha(color, (0.06f + 0.2f * wave * wave) * presence), w, h);
                }
            }
            // Fine dust drifting through the glow and twinkling.
            for (int k = 0; k < 70; k++)
            {
                float u = (Hash(k, 91) + t * 0.004f * (1 + Hash(k, 92))) % 1f * perimeter;
                float inset = (0.2f + 1.3f * Hash(k, 93)) * depth * (1 + 0.3f * MathF.Sin(t * 0.5f + k));
                float x, y;
                if (u < w) { x = u; y = inset; }
                else if (u < w + h) { x = w - inset; y = u - w; }
                else if (u < 2 * w + h) { x = w - (u - w - h); y = h - inset; }
                else { x = inset; y = h - (u - 2 * w - h); }
                float twinkle = MathF.Max(0, MathF.Sin(t * (0.8f + Hash(k, 94)) + k * 2.3f));
                Raylib.DrawCircleV(new System.Numerics.Vector2(x, y), (0.8f + 1.2f * twinkle) * ui, Alpha(new Color(190, 215, 255, 255), 0.5f * twinkle * presence));
            }
            Raylib.EndBlendMode();
        }

        /// <summary>A strip of the glow running from the edge inwards and fading out.</summary>
        static void Band(int edge, int s, int step, float d, Color color, int w, int h)
        {
            var none = Alpha(color, 0);
            int di = (int)d;
            switch (edge)
            {
                case 0: Raylib.DrawRectangleGradientV(s, 0, step, di, color, none); break;
                case 1: Raylib.DrawRectangleGradientH(w - di, s, di, step, none, color); break;
                case 2: Raylib.DrawRectangleGradientV(s, h - di, step, di, none, color); break;
                default: Raylib.DrawRectangleGradientH(0, s, di, step, color, none); break;
            }
        }
    }
}
