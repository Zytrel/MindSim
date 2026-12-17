using System.Numerics;
using Raylib_cs;

namespace MindSim;

// Windows and pages blend softly: the theses, the proof and the help fade in and out,
// and turning a thesis crossfades from the old page to the new one (the same in the web version).
partial class View
{
    const float FadeTime = .6f;
    float thesesFade, proofFade, helpFade, pageFade = 0;
    float drawFade = 1;              // multiplies the alpha of panels and text while a window fades
    bool snapshotPage;               // the next frame keeps the old page for the crossfade
    RenderTexture2D thesesLayer, pageLayer;

    static float Approach(float v, bool on, float step) => Math.Clamp(v + (on ? step : -step), 0, 1);

    void StepFades(float dt)
    {
        float step = dt / FadeTime;
        thesesFade = Approach(thesesFade, theses && IntroDone, step);
        proofFade = Approach(proofFade, proof, step);
        helpFade = Approach(helpFade, help && !cleanView, step);
        pageFade = Math.Max(0, pageFade - step);
    }

    /// <summary>For preview images: every window is already fully shown or hidden.</summary>
    void SettleFades()
    {
        thesesFade = theses ? 1 : 0; proofFade = proof ? 1 : 0; helpFade = help && !cleanView ? 1 : 0; pageFade = 0;
    }

    static void FitLayer(ref RenderTexture2D layer, int w, int h)
    {
        if (layer.Id != 0 && layer.Texture.Width == w && layer.Texture.Height == h) return;
        if (layer.Id != 0) Raylib.UnloadRenderTexture(layer);
        layer = Raylib.LoadRenderTexture(w, h);
    }

    /// <summary>The theses are drawn into their own layer with the sky, then laid over the world as strongly as they are shown.</summary>
    void DrawThesesLayer()
    {
        int w = Raylib.GetScreenWidth(), h = Raylib.GetScreenHeight();
        FitLayer(ref thesesLayer, w, h);
        FitLayer(ref pageLayer, w, h);
        var full = new Rectangle(0, 0, w, -h);
        if (snapshotPage)
        {
            // The layer still holds the old page: keep it for the crossfade.
            snapshotPage = false;
            Raylib.BeginTextureMode(pageLayer);
            Raylib.ClearBackground(Color.Blank);
            Raylib.DrawTexturePro(thesesLayer.Texture, full, new Rectangle(0, 0, w, h), Vector2.Zero, 0, Color.White);
            Raylib.EndTextureMode();
            pageFade = 1;
        }
        RenderThesisPicture();
        Raylib.BeginTextureMode(thesesLayer);
        Raylib.ClearBackground(new Color(4, 5, 14, 255));
        DrawSky();
        Rlgl.PushMatrix();
        Rlgl.LoadIdentity();
        Rlgl.Scalef(ui, ui, 1);
        inputOff = !theses;
        DrawTheses();
        inputOff = false;
        Rlgl.PopMatrix();
        DrawEdgeGlow();
        // Translucent strokes lowered the alpha of the layer; it is opaque everywhere, so it covers the world when shown.
        Rlgl.DrawRenderBatchActive();
        Rlgl.ColorMask(false, false, false, true);
        Raylib.DrawRectangle(0, 0, w, h, Color.White);
        Rlgl.DrawRenderBatchActive();
        Rlgl.ColorMask(true, true, true, true);
        Raylib.EndTextureMode();

        Raylib.DrawTexturePro(thesesLayer.Texture, full, new Rectangle(0, 0, w, h), Vector2.Zero, 0, Alpha(Color.White, Smooth(thesesFade)));
        if (pageFade > 0)
            Raylib.DrawTexturePro(pageLayer.Texture, full, new Rectangle(0, 0, w, h), Vector2.Zero, 0, Alpha(Color.White, Smooth(pageFade) * Smooth(thesesFade)));
    }
}
