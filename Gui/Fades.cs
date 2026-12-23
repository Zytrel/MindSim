using System.Numerics;
using System.Runtime.CompilerServices;
using Raylib_cs;

namespace MindSim;

// Windows and pages blend softly: the theses, the proof, the help and the whole interface (Hide UI)
// fade in and out, and turning a thesis crossfades from the old page to the new one (the same in the web version).
partial class View
{
    const float FadeTime = .6f;
    float thesesFade, proofFade, helpFade, pageFade = 0, uiFade = 0, showUiFade, captionFade = 1, captionTime;
    float drawFade = 1;              // multiplies the alpha of panels and text while a window fades
    bool snapshotPage;               // the next frame keeps the old page for the crossfade
    RenderTexture2D thesesLayer, pageLayer, uiLayer;

    static float Approach(float v, bool on, float step) => Math.Clamp(v + (on ? step : -step), 0, 1);

    void StepFades(float dt)
    {
        float step = dt / FadeTime;
        thesesFade = Approach(thesesFade, theses && IntroDone, step);
        proofFade = Approach(proofFade, proof, step);
        helpFade = Approach(helpFade, help && !cleanView, step);
        aiFade = Approach(aiFade, ai && !cleanView, step);
        giftFade = Approach(giftFade, giftOpen, step);
        bookFade = Approach(bookFade, bookOpen, step);
        uiFade = Approach(uiFade, !cleanView && IntroDone && !bookOpen && !proof, step);   // the book and the proof lie over the world alone: no panel shows through their pages
        // With the panels hidden the small bar at the top right stays faint (25 %) while the mouse is active,
        // fades out softly after 3 s without activity and shows fully when the mouse comes to it.
        float barGoal = !cleanView || !IntroDone ? 0
            : Mouse.Y < 74 && Mouse.X > LogicalWidth - TourBarWidth - 32 ? 1
            : Raylib.GetTime() - lastActivity < 3 ? .25f : 0;
        float barStep = dt / (barGoal > showUiFade ? .3f : 1.2f);
        showUiFade = showUiFade < barGoal ? MathF.Min(barGoal, showUiFade + barStep) : MathF.Max(barGoal, showUiFade - barStep);
        // Once the bar has gone, the mouse pointer goes too; any movement brings both back.
        bool hidePointer = cleanView && IntroDone && barGoal == 0 && !theses && !proof && !inMemory && !bookOpen;
        if (hidePointer != Raylib.IsCursorHidden())
        {
            if (hidePointer) Raylib.HideCursor();
            else Raylib.ShowCursor();
        }
        captionFade = Approach(captionFade, !IntroDone, step);
        pageFade = Math.Max(0, pageFade - step);
        StepPanelFades(dt);
    }

    /// <summary>For preview images: every window is already fully shown or hidden.</summary>
    void SettleFades()
    {
        thesesFade = theses ? 1 : 0; proofFade = proof ? 1 : 0; helpFade = help && !cleanView ? 1 : 0; aiFade = ai && !cleanView ? 1 : 0; giftFade = giftOpen ? 1 : 0; bookFade = bookOpen ? 1 : 0; uiFade = cleanView || !IntroDone || bookOpen || proof ? 0 : 1; captionFade = IntroDone ? 0 : 1; pageFade = 0;
        foreach (var b in bubbles.Values) b.Selection = b==selected ? 1 : 0;
        for (int i=0;i<ballSelection.Length;i++) ballSelection[i]=i==selectedBall ? 1 : 0;
        shownBubble = selected; shownBall = selectedBall; sideFade = selected != null || selectedBall != null ? 1 : 0;
        cardFade = shownCard != null ? 1 : 0; settled = true;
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

    /// <summary>The labels and panels of the interface fade with Hide UI.</summary>
    void DrawFadingInterface()
    {
        bool under = inputOff;
        int areas = uiAreasNew.Count;
        if (cleanView) inputOff = true;
        Faded(Smooth(uiFade), () =>
        {
            if (proofFade < 1) Faded(FarFade, DrawLabels);
            DrawInterface();
        });
        // A fading interface takes no clicks: the world below it can be grabbed right away.
        if (cleanView) uiAreasNew.RemoveRange(areas, uiAreasNew.Count - areas);
        inputOff = under;
    }

    bool layerBusy;
    static bool inUiLayer;   // drawing into the transparent layer of Faded()

    /// <summary>
    /// Additive light. Inside the transparent layer of Faded() it adds only colour and leaves the layer's alpha alone:
    /// otherwise a glow texture (opaque black around its light) would cover the world below as a dark square.
    /// </summary>
    static void BeginAdditive()
    {
        if (!inUiLayer) { Raylib.BeginBlendMode(BlendMode.Additive); return; }
        Rlgl.SetBlendFactorsSeparate(GlSrcAlpha, GlOne, GlZero, GlOne, GlFuncAdd, GlFuncAdd);
        Raylib.BeginBlendMode(BlendMode.CustomSeparate);
    }

    static void EndAdditive()
    {
        if (!inUiLayer) { Raylib.EndBlendMode(); return; }
        Rlgl.SetBlendFactorsSeparate(GlSrcAlpha, GlOneMinusSrcAlpha, GlOne, GlOneMinusSrcAlpha, GlFuncAdd, GlFuncAdd);
        Raylib.BeginBlendMode(BlendMode.CustomSeparate);
    }

    /// <summary>
    /// Draws a part of the interface as strongly as it is shown. While it fades it is drawn into its own transparent
    /// layer (colours premultiplied by their alpha) and laid over the rest; inside such a layer the alpha of panels
    /// and text is lowered instead. Expects the scaled interface matrix of DrawOverlay.
    /// </summary>
    void Faded(float alpha, Action draw)
    {
        if (alpha <= 0) return;
        if (alpha >= 1) { draw(); return; }
        if (layerBusy)
        {
            float old = drawFade;
            drawFade = old * alpha;
            draw();
            drawFade = old;
            return;
        }
        layerBusy = true;
        int w = Raylib.GetScreenWidth(), h = Raylib.GetScreenHeight();
        FitLayer(ref uiLayer, w, h);
        // Leave the scaled interface matrix (as DrawThesesLayer does) and set it up again inside the layer.
        Rlgl.PopMatrix();
        Raylib.BeginTextureMode(uiLayer);
        Raylib.ClearBackground(Color.Blank);
        Rlgl.PushMatrix();
        Rlgl.LoadIdentity();
        Rlgl.Scalef(ui, ui, 1);
        // rgb is blended as usual (so it ends up multiplied by alpha), alpha adds up like coverage.
        Rlgl.SetBlendFactorsSeparate(GlSrcAlpha, GlOneMinusSrcAlpha, GlOne, GlOneMinusSrcAlpha, GlFuncAdd, GlFuncAdd);
        Raylib.BeginBlendMode(BlendMode.CustomSeparate);
        inUiLayer = true;
        try { draw(); } finally { inUiLayer = false; }
        Raylib.EndBlendMode();
        Rlgl.PopMatrix();
        Raylib.EndTextureMode();

        Raylib.BeginBlendMode(BlendMode.AlphaPremultiply);
        Raylib.DrawTexturePro(uiLayer.Texture, new Rectangle(0, 0, w, -h), new Rectangle(0, 0, w, h), Vector2.Zero, 0, new Color(alpha, alpha, alpha, alpha));
        Raylib.EndBlendMode();
        Rlgl.PushMatrix();
        Rlgl.Scalef(ui, ui, 1);
        layerBusy = false;
    }

    // ---- the panel of the selected reality, the hover card and new lines

    Bubble? shownBubble;             // what the right panel shows; it fades out before it shows something else
    int? shownBall;
    float sideFade, cardFade;
    bool settled;                    // preview images: everything new is already fully shown
    (Reality Reality, Vector2 At)? shownCard;
    readonly System.Runtime.CompilerServices.ConditionalWeakTable<object, StrongBox<double>> born = new();

    void StepPanelFades(float dt)
    {
        bool same = shownBubble == selected && shownBall == selectedBall;
        if (!same)
        {
            sideFade = Math.Max(0, sideFade - dt / .23f);
            if (sideFade == 0) { shownBubble = selected; shownBall = selectedBall; }
        }
        else sideFade = Approach(sideFade, shownBubble != null || shownBall != null, dt / .3f);
    }

    /// <summary>How far something new (a line in the log, a reality in the list) has faded in: 0 when first drawn, 1 after FadeTime.</summary>
    float Fresh(object o)
    {
        if (settled) return 1;
        double now = Raylib.GetTime();
        var t = born.GetValue(o, _ => new StrongBox<double>(now)).Value;
        return Smooth(Math.Clamp((float)(now - t) / FadeTime, 0, 1));
    }

    /// <summary>A colour with the alpha of the current fade.</summary>
    Color Faded(Color c) => drawFade < 1 ? new Color(c.R, c.G, c.B, (byte)(c.A * drawFade)) : c;

    const int GlZero = 0, GlOne = 1, GlSrcAlpha = 0x0302, GlOneMinusSrcAlpha = 0x0303, GlFuncAdd = 0x8006;
}
