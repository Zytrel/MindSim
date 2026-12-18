using System.Numerics;
using System.Text.Json;
using Raylib_cs;

namespace MindSim;

partial class View
{
    readonly record struct Note(float At, float Semitones, float Pan);
    sealed record Chapter(Txt Title, Color Accent, float Root, Note[] Notes);
    static readonly Chapter[] Chapters = ReadChapters();
    static Chapter[] ReadChapters()
    {
        using var stream = typeof(View).Assembly.GetManifestResourceStream("chapters.json")!;
        using var data = JsonDocument.Parse(stream);
        return data.RootElement.EnumerateArray().Select(c => new Chapter(
            new Txt(c.GetProperty("de").GetString()!, c.GetProperty("en").GetString()!),
            Raylib.GetColor(Convert.ToUInt32(c.GetProperty("color").GetString()![1..] + "ff", 16)),
            c.GetProperty("root").GetSingle(),
            c.GetProperty("notes").EnumerateArray().Select(n =>
                new Note(n[0].GetSingle(), n[1].GetSingle(), n[2].GetSingle())).ToArray())).ToArray();
    }

    bool autoTheses = true, exitRequested;
    float pageTime, beat, swell;
    int nextNote;

    void ToggleAuto()
    {
        autoTheses = !autoTheses;
        if (!autoTheses) pageTime = MathF.Min(pageTime, ThesisDuration - 1);
    }

    void UpdateTheses(float dt)
    {
        // The illustration and music keep their own time while the reader holds the page.
        if (autoTheses) pageTime += dt;
        if (pageTime >= ThesisDuration) ShowThesis(thesis + 1);
        thesisTime += dt;
        beat *= MathF.Exp(-dt * 2.8f);
        // The glow follows the notes with a slow swell instead of jumping up (that read as flashes on phones).
        swell += (beat - swell) * (1 - MathF.Exp(-dt * 2.5f));
        var chapter = Chapters[thesis];
        if (thesisTime < 1 && audio.PreparingScore) return;
        while (nextNote < chapter.Notes.Length && chapter.Notes[nextNote].At <= thesisTime)
        {
            var n = chapter.Notes[nextNote];
            if (nextNote == 0) audio.Play(Sfx.Strings, 1, 0, MathF.Pow(2, (chapter.Root + 5) / 12));
            audio.Play(Sfx.Glass, nextNote == 0 ? 1 : .78f, n.Pan, MathF.Pow(2, (n.Semitones - 12) / 12));
            nextNote++;
            beat = 1;
        }
    }

    void VolumeSlider(float x, float y, float w)
    {
        var icon = new Rectangle(x - 33, y - 12, 26, 24);
        uiAreasNew.Add(icon);
        bool onIcon = Raylib.CheckCollisionPointRec(Mouse, icon);
        if (Clicked(icon)) ToggleSound();
        if (onIcon)
        {
            pointerHand = true;
            Raylib.DrawRectangleRounded(icon, .48f, 6, new Color(39, 67, 93, 255));
        }
        var hit = new Rectangle(x - 6, y - 10, w + 12, 21);
        uiAreasNew.Add(hit);
        bool over = Raylib.CheckCollisionPointRec(Mouse, hit);
        if (UiPress && Raylib.IsMouseButtonDown(MouseButton.Left) && Raylib.CheckCollisionPointRec(pressStart, hit))
        {
            audio.Level = Math.Clamp((Mouse.X - x) / w, 0, 1);
            audio.Muted = audio.Level <= 0;
            over = true;
        }
        if (over) pointerHand = true;
        var tint = audio.Muted ? Dim : Aqua;
        var bars = onIcon ? Color.White : audio.Muted ? Gray : Aqua;
        for (int k = 0; k < 3; k++)
            Raylib.DrawRectangleRec(new Rectangle(x - 26 + k * 5, y - 2 - k * 2, 2.5f, 4 + k * 4), bars);
        if (audio.Muted)
        {
            var start = new Vector2(x - 28, y - 7);
            var end = new Vector2(x - 12, y + 7);
            Raylib.DrawLineEx(start, end, 4, Ink);
            Raylib.DrawLineEx(start, end, 2, Ivory);
        }
        Rule(x, y - 1, w, 3);
        float fill = w * audio.Level;
        Raylib.DrawRectangleRec(new Rectangle(x, y - 1, fill, 3), tint);
        Dot(new Vector2(x + fill, y), over ? 6 : 5, tint);
        if (over || onIcon)
        {
            float ty = theses ? y + 12 : y - 41;
            string hint = onIcon ? (audio.Muted ? L("Ton einschalten · M", "Unmute · M") : L("Stummschalten · M", "Mute · M")) : $"{audio.Level:P0}";
            float cx = onIcon ? x - 20 : x + w / 2, width = TextWidth(hint, 14) + 22;
            Raylib.DrawRectangleRounded(new Rectangle(cx - width / 2, ty, width, 23), .5f, 6, Ink);
            Centered(hint, cx, ty + 2, 14, Ivory);
        }
    }

    void ChapterControls(int w, int h, Color accent)
    {
        OrbitMark(new Vector2(44, 40));
        Text(L("Die Thesen", "The theses"), 77, 25, 22, Ivory);
        Text($"{thesis + 1:00}  /  {Theses.Length:00}", 206, 30, 15, accent);
        // The same round controls as in Afterglow: sound, pause/play (automatic page turning), close.
        if (RoundButton(w - 156, 42, audio.Muted ? Glyph.Muted : Glyph.Sound,
                audio.Muted ? L("Klang einschalten · M", "Unmute · M") : L("Klang ausschalten · M", "Mute · M"))) ToggleSound();
        if (RoundButton(w - 102, 42, autoTheses ? Glyph.Pause : Glyph.Play,
                autoTheses ? L("Anhalten · Leertaste", "Hold · Space") : L("Automatisch weiterblättern · Leertaste", "Turn pages automatically · Space"))) ToggleAuto();
        if (RoundButton(w - 48, 42, Glyph.Close, L("Schließen · Esc", "Close · Esc"))) theses = false;

        float x = w / 2f, y = h - 70, first = x - (Chapters.Length - 1) * 29 / 2f;
        if (Button(first - 30 - 122, y, 122, 36, L("‹  Zurück", "‹  Back"))) ShowThesis(thesis - 1);
        if (Button(first + (Chapters.Length - 1) * 29 + 30, y, 122, 36, L("Weiter  ›", "Next  ›"))) ShowThesis(thesis + 1);
        for (int k = 0; k < Chapters.Length; k++)
        {
            var p = new Vector2(first + k * 29, y + 18);
            var f = new Rectangle(p.X - 14, p.Y - 17, 28, 34);
            bool hover = Raylib.CheckCollisionPointRec(Mouse, f);
            if (hover)
            {
                pointerHand = true;
                Centered(Chapters[k].Title, p.X, y - 24, 15, Ivory);
            }
            if (k == thesis)
            {
                Glow(p, 18, accent, .42f);
                Ring(p, 9, 1, accent);
            }
            Dot(p, hover || k == thesis ? 4.5f : 3.2f, hover ? Ivory : k == thesis ? accent : k < thesis ? Gray : Dim);
            if (Clicked(f)) ShowThesis(k);
        }
        Rule(x - 171, y + 42, 342, 2);
        Raylib.DrawRectangleRec(new Rectangle(x - 171, y + 42, 342 * pageTime / ThesisDuration, 2), accent);
    }
}
