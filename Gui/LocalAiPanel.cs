// The window "Local AI" (Windows version only): switch it on and off, choose the model, decide what it writes
// and how much of it appears. Everything works with the mouse. What it does is in LocalAi.cs.
using System.Numerics;
using Raylib_cs;

namespace MindSim;

partial class View
{
    bool ai;                    // the window is open
    float aiFade;
    bool aiBook;                // the window shows the sketchbook of the collection instead of the settings
    int aiBookPage;
    (string Key, double Until) aiSure;   // a button that deletes asks once more: the second click within a few seconds does it

    void ToggleAi()
    {
        ai = !(ai && !aiBook);
        if (ai) { help = false; aiBook = false; LocalAi.Start(); }
    }

    /// <summary>The sketchbook has a button of its own in the panel of the Mind; it opens in the same window.</summary>
    void ToggleSketchbook()
    {
        ai = !(ai && aiBook);
        if (ai) { help = false; aiBook = true; aiBookPage = 0; LocalAi.Start(); }
    }

    /// <summary>
    /// The button of the sketchbook beside the numbers of the Mind: the drawing made last, how practised the hand
    /// of the open collection is (the number and the line that fills), and its name. A click opens the sketchbook.
    /// </summary>
    void SketchbookButton(float x, float y, float w, float h)
    {
        var box = new Rectangle(x, y, w, h);
        uiAreasNew.Add(box);
        bool over = Raylib.CheckCollisionPointRec(Mouse, box), open = ai && aiBook;
        if (over) pointerHand = true;
        bool down = over && UiPress && Raylib.IsMouseButtonDown(MouseButton.Left) && Raylib.CheckCollisionPointRec(pressStart, box);
        float hover = Hover("sketchbook", over), lit = down ? 1 : hover;
        var bg = open ? new Color(21, 67, 81, 255) : new Color(19, 43, 62, 255);
        Raylib.DrawRectangleRounded(box, .3f, 8, Faded(Mix(bg, new Color(42, 78, 101, 255), lit)));
        Raylib.DrawRectangleRoundedLinesEx(box, .3f, 8, 1, Faded(Mix(open ? Aqua : new Color(49, 87, 108, 255), Aqua, lit)));
        float push = down ? 1 : 0;
        double hand = LocalAi.Hand();
        string percent = $"{hand * 100:0} %";
        float mark = 26, gap = 7, row = mark + gap + TextWidth(percent, 16), left = x + (w - row) / 2;
        var center = new Vector2(left + mark / 2, y + 8 + mark / 2 + push);
        if (LocalAi.NewestSketch is { } drawing)
        {
            // The drawing made last, small: blue from its own idea, gold with the template beside it (as in the book).
            float unit = mark / 19f;
            var ink = Faded(Mix(drawing.Copied ? new Color(255, 220, 155, 255) : new Color(155, 205, 255, 255), Color.White, hover * .4f));
            foreach (var path in drawing.Paths)
            {
                for (int j = 2; j + 1 < path.Length; j += 2)
                    Raylib.DrawLineEx(center + new Vector2(path[j - 2], -path[j - 1]) * unit, center + new Vector2(path[j], -path[j + 1]) * unit, 1.3f, ink);
                if (path.Length == 2) Raylib.DrawCircleV(center + new Vector2(path[0], -path[1]) * unit, 1.6f, ink);
            }
        }
        else if (dockIcons.TryGetValue("bTheses", out var book))
        {
            // Nothing drawn yet: an open book, still empty.
            var ink = Faded(Mix(Dim, Color.White, hover * .5f));
            foreach (var line in book)
                for (int j = 2; j < line.Length; j += 2)
                    Raylib.DrawLineEx(center + new Vector2(line[j - 2] - 8, line[j - 1] - 8) * 1.5f, center + new Vector2(line[j] - 8, line[j + 1] - 8) * 1.5f, 1.3f, ink);
        }
        Text(percent, left + mark + gap, y + 12 + push, 16, Mix(Ivory, Color.White, hover));
        string name = L("Skizzenbuch", "Sketchbook");
        Text(name, x + (w - TextWidth(name, 13)) / 2, y + 36 + push, 13, open ? Aqua : Mix(new Color(150, 214, 222, 255), Color.White, hover));
        // How practised the hand is, as a line that fills.
        float bar = w - 18;
        Raylib.DrawRectangleRec(new Rectangle(x + 9, y + h - 6, bar, 2), Faded(Frame));
        Raylib.DrawRectangleRec(new Rectangle(x + 9, y + h - 6, bar * (float)Math.Clamp(hand, 0, 1), 2), Faded(Aqua));
        if (hover > 0)
        {
            var (things, made) = LocalAi.SketchCount();
            var stage = LocalAi.SketchStage();
            Hint(x + w / 2, y, L($"Zeichenhand: {stage.De} · {things} {(things == 1 ? "Ding" : "Dinge")}, {made} {(made == 1 ? "Zeichnung" : "Zeichnungen")}",
                                 $"Drawing hand: {stage.En} · {things} {(things == 1 ? "thing" : "things")}, {made} {(made == 1 ? "drawing" : "drawings")}"), hover);
        }
        if (!Clicked(box)) return;
        audio.Play(Sfx.Click);
        ToggleSketchbook();
    }

    /// <summary>A small sparkle marks what the local AI wrote (in the log and in the history of a reality).</summary>
    static void Sparkle(Vector2 c, float r, Color color)
    {
        // A star with four points: long tips up, down, left and right, drawn as a fan around the middle.
        var points = new Vector2[8];
        for (int k = 0; k < 8; k++)
        {
            float angle = k * MathF.PI / 4, reach = k % 2 == 0 ? r : r * .3f;
            points[k] = c + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * reach;
        }
        for (int k = 0; k < 8; k++) Raylib.DrawTriangle(c, points[(k + 1) % 8], points[k], color);
    }

    /// <summary>A filled triangle, whichever way round its corners are given.</summary>
    static void Triangle(Vector2 a, Vector2 b, Vector2 c, Color color)
    {
        bool turned = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X) > 0;
        if (turned) Raylib.DrawTriangle(a, c, b, color); else Raylib.DrawTriangle(a, b, c, color);
    }


    /// <summary>Minutes in words: "45 Minuten", "2 Stunden", "mehr als 12 Stunden" (after twelve hours a shown line is ready again).</summary>
    static string Lasts(double minutes) =>
        minutes > 720 ? L("mehr als 12 Stunden", "more than 12 hours")
        : minutes >= 90 ? L($"etwa {Math.Round(minutes / 60)} Stunden", $"about {Math.Round(minutes / 60)} hours")
        : L($"etwa {Math.Round(minutes)} Minuten", $"about {Math.Round(minutes)} minutes");

    /// <summary>
    /// The local AI rests, and why: how long the ready texts last at the pace the lives use them, and from where on
    /// it writes again (see LocalAiSupply.cs). At a share of 100 % the stock is measured by a grown world.
    /// </summary>
    static (string Status, string? Why) RestNote()
    {
        var store = LocalAi.Store;
        if (double.IsInfinity(store.Lasting)) return (L("Ruht · gerade braucht niemand neue Texte", "Resting · nobody needs new texts right now"), null);
        // While every kind has its stock: when the first one runs out. Later: how much of the half hour is left.
        string lasts = Lasts(store.Whole ? Math.Max(store.Lasting, LocalAi.Ahead) : store.Minutes);
        return (L($"Ruht · Vorrat für {lasts}", $"Resting · stock for {lasts}"),
                store.Grown ? L($"für eine ausgewachsene Welt · weiter unter {LocalAi.Resume:0} Minuten", $"for a grown world · writes on below {LocalAi.Resume:0} minutes")
                            : L($"schreibt weiter unter {LocalAi.Resume:0} Minuten", $"writes on below {LocalAi.Resume:0} minutes"));
    }

    /// <summary>While it writes: how far the stock has got (nothing while the collection still learns to speak).</summary>
    static string? StockNote()
    {
        var store = LocalAi.Store;
        if (store.Learning || store.Whole || double.IsInfinity(store.Lasting)) return null;
        string world = store.Grown ? L(" einer ausgewachsenen Welt", " of a grown world") : "";
        return L($"Vorrat für {Math.Floor(store.Minutes):0} von {LocalAi.Ahead:0} Minuten{world}", $"stock for {Math.Floor(store.Minutes):0} of {LocalAi.Ahead:0} minutes{world}");
    }

    /// <summary>A crescent moon, open towards the upper right: the mark of a reality that falls asleep.</summary>
    static void Moon(Vector2 c, float r, Color color)
    {
        // A disc with a smaller disc cut out of it. Both arcs run from horn to horn, a band of triangles joins them.
        const float open = -35 * MathF.PI / 180, outerHalf = 52.95f * MathF.PI / 180, innerHalf = 93.74f * MathF.PI / 180;
        const int steps = 18;
        var hollow = c + new Vector2(MathF.Cos(open), MathF.Sin(open)) * r * .55f;
        Vector2 Outer(float t) { float a = open + outerHalf + t * (2 * MathF.PI - 2 * outerHalf); return c + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r; }
        Vector2 Inner(float t) { float a = open + innerHalf + t * (2 * MathF.PI - 2 * innerHalf); return hollow + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r * .8f; }
        for (int k = 0; k < steps; k++)
        {
            float t = k / (float)steps, next = (k + 1) / (float)steps;
            Triangle(Outer(t), Inner(t), Outer(next), color);
            Triangle(Inner(t), Inner(next), Outer(next), color);
        }
    }

    /// <summary>A small sun, a disc with eight short rays around it: the mark of a reality that wakes up.</summary>
    static void Sun(Vector2 c, float r, Color color)
    {
        Raylib.DrawCircleV(c, r * .48f, color);
        for (int k = 0; k < 8; k++)
        {
            var way = new Vector2(MathF.Cos(k * MathF.PI / 4), MathF.Sin(k * MathF.PI / 4));
            Raylib.DrawLineEx(c + way * r * .74f, c + way * r, MathF.Max(1, r * .22f), color);
        }
    }

    /// <summary>
    /// The mark in front of a line of the log: a dot for what happens in a reality, the sparkle if the local AI wrote
    /// the line, a moon where the reality falls asleep, a sun where it wakes, and a ring with a point in its middle
    /// for every other note of the system (feedback, night mode, phase of life, end).
    /// </summary>
    void EntryMark(Entry e, Vector2 c, float r)
    {
        var color = Faded(EntryColor(e.Kind));
        if (e.Text.Generated && LocalAi.Mark) Sparkle(c, r * 1.9f, color);
        else if (e.Kind == Kind.Sleep) Moon(c, r * 1.7f, color);
        else if (e.Kind == Kind.Wake) Sun(c, r * 1.85f, color);
        else if (e.Kind == Kind.System)
        {
            Raylib.DrawRing(c, r * 1.2f, r * 1.6f, 0, 360, 28, color);
            Raylib.DrawCircleV(c, r * .45f, color);
        }
        else Raylib.DrawCircleV(c, r, color);
    }

    bool Check(float x, float y, string label, bool on, bool round = false, float size = 15)
    {
        float w = 26 + TextWidth(label, size);
        var f = new Rectangle(x - 4, y - 4, w + 8, 26);
        uiAreasNew.Add(f);
        bool hovered = Raylib.CheckCollisionPointRec(Mouse, f);
        if (hovered) pointerHand = true;
        float glow = Hover(("check", x, y), hovered);
        var edge = Faded(Mix(on ? Aqua : Frame, Color.White, glow * .5f));
        // The box sits on the middle of the letters of its label.
        float top = Midline(y, size) - 9.5f;
        var box = new Rectangle(x, top + 1, 17, 17);
        if (round)
        {
            Raylib.DrawRing(new Vector2(x + 8.5f, top + 9.5f), 7.2f, 8.5f, 0, 360, 32, edge);
            if (on) Raylib.DrawCircleV(new Vector2(x + 8.5f, top + 9.5f), 4.2f, Faded(Aqua));
        }
        else
        {
            Raylib.DrawRectangleRoundedLinesEx(box, .3f, 6, 1.3f, edge);
            if (on)
            {
                Raylib.DrawLineEx(new Vector2(x + 3.8f, top + 9.8f), new Vector2(x + 7.4f, top + 13.4f), 2, Faded(Aqua));
                Raylib.DrawLineEx(new Vector2(x + 7.4f, top + 13.4f), new Vector2(x + 13.4f, top + 5.6f), 2, Faded(Aqua));
            }
        }
        Text(label, x + 26, y, size, Mix(Ivory, Color.White, glow));
        bool clicked = Clicked(f);
        if (clicked) audio.Play(Sfx.Click);
        return clicked;
    }

    /// <summary>A slider from 0 to 1.</summary>
    double ShareSlider(float x, float y, float w, double value)
    {
        var f = new Rectangle(x - 8, y - 9, w + 16, 26);
        uiAreasNew.Add(f);
        bool hovered = Raylib.CheckCollisionPointRec(Mouse, f);
        if (hovered) pointerHand = true;
        if (UiPress && Raylib.IsMouseButtonDown(MouseButton.Left) && Raylib.CheckCollisionPointRec(pressStart, f))
        {
            // In steps of five per cent.
            value = Math.Round(Math.Clamp((Mouse.X - x) / w, 0, 1) * 20) / 20;
            pointerHand = true;
        }
        Raylib.DrawRectangleRec(new Rectangle(x, y + 2, w, 4), Faded(Frame));
        Raylib.DrawRectangleRec(new Rectangle(x, y + 2, w * (float)value, 4), Faded(Aqua));
        var knob = new Vector2(x + w * (float)value, y + 4);
        Raylib.DrawCircleV(knob, hovered ? 9 : 8, Faded(Color.White));
        Raylib.DrawCircleV(knob, hovered ? 6 : 5, Faded(Aqua));
        return value;
    }

    /// <summary>A button for something that cannot be undone: the first click asks, the second one does it.</summary>
    bool SureButton(string key, float x, float y, float w, string text, float h = 30)
    {
        bool asking = aiSure.Key == key && Raylib.GetTime() < aiSure.Until;
        string question = h < 30 ? L("Sicher?", "Sure?") : L("Wirklich? Noch einmal klicken", "Really? Click once more");
        if (!Button(x, y, w, h, asking ? question : text)) return false;
        if (asking) { aiSure = default; return true; }
        aiSure = (key, Raylib.GetTime() + 4);
        return false;
    }

    static string Caps(string s) => string.Join(" ", s.ToUpperInvariant().ToCharArray());

    void DrawAi(int viewWidth)
    {
        var state = LocalAi.State;
        var model = LocalAi.Chosen;
        bool on = LocalAi.Enabled, busy = state is LocalAi.Step.Loading or LocalAi.Step.Checking;
        float w = MathF.Min(640, viewWidth - 2 * Margin), pad = 22, inner = w - 2 * pad;

        var intro = Wrap(L("Ein kleines Sprachmodell auf diesem Rechner schreibt zusätzliche Ereignisse für die Realitäten. Es arbeitet nur hier: Nichts davon verlässt den Rechner.",
                           "A small language model on this computer writes additional events for the realities. It works only here: none of it leaves the computer."), 14, inner - 40);
        var error = state == LocalAi.Step.Failed && LocalAi.Error is { } trouble ? Wrap(trouble, 14, inner, 3) : new List<string>();
        var lines = LocalAi.Recent(2);
        // The window has grown line by line. Where it would be taller than the view, its headings and rows move
        // closer together (as far as they can), so that the buttons at the bottom stay reachable.
        float head = 34, row = 28, h;
        for (int step = 0; ; step++)
        {
            h = 16 + 32 + intro.Count * 18 + 14                 // title and introduction
                + 44 + error.Count * 18                         // state and the main button
                + head + LocalAi.Models.Length * row + 22       // model
                + head + 6 * row                                // what it writes
                + head + Math.Max(1, lines.Length) * 20 + 26    // lately written
                + head + 36 + 20 + 22                           // collection
                + 14 + 30 + 18;                                 // buttons
            if (h <= LogicalHeight - 2 * Margin || step == 7) break;
            head--; if (step % 2 == 0) row--;
        }
        float hx = (viewWidth - w) / 2, hy = MathF.Max(Margin, (LogicalHeight - h) / 2);
        Raylib.DrawRectangle(0, 0, LogicalWidth, LogicalHeight, Alpha(Ink, .4f * drawFade));
        // The whole view belongs to the window while it is open: a click beside it closes it.
        uiAreasNew.Add(new Rectangle(0, 0, LogicalWidth, LogicalHeight));
        Panel(hx, hy, w, h, HelpSeeThrough);
        var frame = new Rectangle(hx, hy, w, h);

        float x = hx + pad, y = hy + 16;
        Text(aiBook ? L($"Skizzenbuch · Sammlung {LocalAi.Collection}", $"Sketchbook · collection {LocalAi.Collection}") : L("Lokale KI", "Local AI"), x, y, 22, Ivory);
        if (RoundButton(hx + w - 32, hy + 30, Glyph.Close, L("Schließen", "Close"), true, 32)) ai = false;
        y += 32;
        if (aiBook)
        {
            DrawSketchbook(x, y, inner, hy + h - 18);
            if (!Raylib.CheckCollisionPointRec(Mouse, frame) && !inputOff && Raylib.IsMouseButtonReleased(MouseButton.Left) && UiPress && !Raylib.CheckCollisionPointRec(pressStart, frame)) ai = false;
            return;
        }
        foreach (string line in intro) { Text(line, x, y, 14, Gray); y += 18; }
        y += 14;

        // ---- State and the one button that switches it on or off
        var (fresh, kept) = LocalAi.Stock();
        var disk = LocalAi.Disk();
        int waiting = mind.Active.Count(i => i.Waiting);
        long missing = LocalAi.Missing(model);
        string status = state switch
        {
            LocalAi.Step.Loading => L($"Lädt herunter: {LocalAi.Size(LocalAi.Loaded)} von {LocalAi.Size(LocalAi.Total)}", $"Downloading: {LocalAi.Size(LocalAi.Loaded)} of {LocalAi.Size(LocalAi.Total)}"),
            LocalAi.Step.Checking => L("Prüft die geladene Datei", "Checking the downloaded file"),
            LocalAi.Step.Starting => L("Das Modell wird geladen", "The model is being loaded"),
            LocalAi.Step.Writing => waiting > 0 ? L($"Schreibt gerade · {waiting} {(waiting == 1 ? "Realität wartet" : "Realitäten warten")} darauf", $"Writing right now · {waiting} {(waiting == 1 ? "reality is" : "realities are")} waiting for it")
                : L("Schreibt gerade", "Writing right now"),
            LocalAi.Step.Idle when LocalAi.AtRest => RestNote().Status,
            LocalAi.Step.Idle when LocalAi.Pausing => L("Macht kurz Pause, niemand wartet", "Taking a short break, nobody is waiting"),
            LocalAi.Step.Idle => fresh > 0 ? L("Ruht, neue Texte liegen bereit", "Resting, new texts are ready") : L("Bereit", "Ready"),
            LocalAi.Step.Failed => L("Es klappt gerade nicht", "It does not work right now"),
            _ when missing > 0 && File.Exists(LocalAi.ModelPath(model)) => L($"Aus · die KI-Engine fehlt noch ({LocalAi.Size(missing)})", $"Off · the AI engine is still missing ({LocalAi.Size(missing)})"),
            _ => missing > 0 ? L($"Aus · Modell noch nicht geladen ({LocalAi.Size(missing)})", $"Off · model not downloaded yet ({LocalAi.Size(missing)})") : L("Aus", "Off"),
        };
        var lamp = state switch
        {
            LocalAi.Step.Failed => new Color(255, 143, 143, 255),
            LocalAi.Step.Writing => Gold,
            LocalAi.Step.Off or LocalAi.Step.Missing => Dim,
            _ => Aqua,
        };
        float pulse = state is LocalAi.Step.Writing or LocalAi.Step.Loading or LocalAi.Step.Starting or LocalAi.Step.Checking ? .65f + .35f * MathF.Sin(viewTime * 4) : 1;
        // Why it rests, or how far the stock has got, in a smaller line below: the two share the height of the button.
        string? stock = state == LocalAi.Step.Idle && LocalAi.AtRest ? RestNote().Why : state == LocalAi.Step.Writing && waiting == 0 ? StockNote() : null;
        float sy = stock != null ? y - 2 : y + 5;
        Raylib.DrawCircleV(new Vector2(x + 7, Midline(sy, 16)), 5, Faded(Alpha(lamp, pulse)));
        float buttonWidth = 232;
        Text(Shorten(status, 16, inner - buttonWidth - 34), x + 22, sy, 16, Ivory);
        if (stock != null) Text(Shorten(stock, 13, inner - buttonWidth - 34), x + 22, y + 19, 13, Gray);
        if (state == LocalAi.Step.Loading && LocalAi.Total > 0)
        {
            float bar = inner - buttonWidth - 34;
            Raylib.DrawRectangleRec(new Rectangle(x + 22, y + 29, bar, 3), Faded(Frame));
            Raylib.DrawRectangleRec(new Rectangle(x + 22, y + 29, bar * Math.Clamp(LocalAi.Loaded / (float)LocalAi.Total, 0, 1), 3), Faded(Aqua));
        }
        string action = busy ? L("Abbrechen", "Cancel")
            : on && state != LocalAi.Step.Missing ? L("Ausschalten", "Switch off")
            : missing > 0 ? L("Herunterladen und einschalten", "Download and switch on") : L("Einschalten", "Switch on");
        if (Button(x + inner - buttonWidth, y, buttonWidth, 32, action, on && !busy && state != LocalAi.Step.Missing))
        {
            if (busy || (on && state != LocalAi.Step.Missing))
            {
                if (WorldKept) SaveWorld();
                LocalAi.Switch(false);
            }
            else
            {
                // Switching on opens the collection, and with it its world, unless that world is on the screen already.
                LocalAi.Switch(true, fetch: true);
                if (liveWorld != LocalAi.Collection && !OpenWorld()) liveWorld = LocalAi.Collection;
            }
        }
        y += 44;
        foreach (string line in error) { Text(line, x + 22, y - 6, 14, new Color(255, 170, 160, 255)); y += 18; }

        // ---- Model
        Text(Caps(L("Modell", "Model")), x, y + 6, 13, Gold);
        y += head;
        for (int k = 0; k < LocalAi.Models.Length; k++)
        {
            var m = LocalAi.Models[k];
            if (Check(x, y, m.Name, k == LocalAi.Model, true) && !busy) LocalAi.Choose(k);
            // What lies on the drive can be deleted again, each model for itself; a half downloaded one too.
            bool there = disk.Whole[k], part = !there && disk.Bytes[k] > 0, loading = busy && k == LocalAi.Model;
            float room = inner - 146, wide = 92;
            if ((there || part) && !loading)
            {
                room -= wide + 12;
                if (SureButton("remove" + k, x + inner - wide, y - 3, wide, L("Löschen", "Delete"), 24)) LocalAi.Remove(k);
            }
            string note = $"{LocalAi.Size(m.Bytes)} · {m.Note}" + (there ? L(" · geladen", " · downloaded")
                : part ? L($" · {LocalAi.Size(disk.Bytes[k])} geladen", $" · {LocalAi.Size(disk.Bytes[k])} downloaded") : "");
            Text(Shorten(note, 14, room), x + 146, y + 1, 14, there ? Gray : Dim);
            y += row;
        }
        Text(Shorten(LocalAi.ModelsNote, 13, inner), x, y - 3, 13, Dim);
        y += 22;

        // ---- What it writes
        Text(Caps(L("Was sie schreibt", "What it writes")), x, y + 6, 13, Gold);
        y += head;
        if (Check(x, y, L("Ereignisse", "Events"), LocalAi.Events)) LocalAi.Set(events: !LocalAi.Events);
        if (Check(x + inner * .215f, y, L("Vorahnungen", "Premonitions"), LocalAi.Echoes)) LocalAi.Set(echoes: !LocalAi.Echoes);
        if (Check(x + inner * .47f, y, L("Lebenswege, Schlaf", "Life paths, sleep"), LocalAi.Paths)) LocalAi.Set(paths: !LocalAi.Paths);
        if (Check(x + inner * .82f, y, L("Symbole", "Symbols"), LocalAi.Sketches)) LocalAi.Set(sketches: !LocalAi.Sketches);
        y += row;
        string shareLabel = L("Anteil ihrer Texte", "Share of its texts");
        Text(shareLabel, x, y, 15, Ivory);
        double share = ShareSlider(x + 150, y + 6, 150, LocalAi.Share);
        if (share != LocalAi.Share) LocalAi.Set(share: share);
        Text($"{LocalAi.Share * 100:0} %", x + 316, y, 15, Aqua);
        // At 100 % everything comes from the model: a life waits until the text of its next event is written.
        string rest = LocalAi.Share >= 1 ? L("alles von ihr, die Zeit wartet", "all from it, time waits for it")
            : LocalAi.Share <= 0 ? L("alles kommt aus dem Katalog", "everything comes from the catalogue")
            : L("der Rest kommt aus dem Katalog", "the rest comes from the catalogue");
        Text(Shorten(rest, 14, inner - 366), x + 366, y + 1, 14, LocalAi.Share >= 1 ? Gold : Gray);
        y += row;
        string gently = L("Schonend rechnen: wenige Prozessorkerne, mit Pausen", "Go gently: few processor cores, with rests");
        if (Check(x, y, gently, LocalAi.Gentle)) LocalAi.Set(gentle: !LocalAi.Gentle);
        // How evenly the picture runs meanwhile (see FrameWatch.cs): the model must never be bought with a picture that hitches.
        if (LocalAi.Enabled && frameWatch.Lately is { Rate: > 0 } run)
        {
            string even = L($"Bild {run.Rate:0}/s · längstes {run.Longest:0} ms · ", $"Picture {run.Rate:0}/s · longest {run.Longest:0} ms · ")
                + (run.Hitches == 0 ? L("kein Haker", "no hitch") : run.Hitches == 1 ? L("1 Haker", "1 hitch") : L($"{run.Hitches} Haker", $"{run.Hitches} hitches"));
            float width = TextWidth(even, 13);
            if (x + inner - width > x + 26 + TextWidth(gently, 15) + 14) Text(even, x + inner - width, y + 2, 13, run.Hitches > 0 ? Gold : Dim);
        }
        y += row;
        // The graphics card: several times faster where it works, but it also draws this picture.
        string card = L("Grafikkarte mitrechnen lassen: schneller, das Bild kann ruckeln", "Let the graphics card help: faster, the picture may stutter");
        if (Check(x, y, card, LocalAi.Gpu)) LocalAi.Set(gpu: !LocalAi.Gpu);
        // Behind the layers: whether Windows let the engine queue up behind everything else on the card.
        string turn = LocalAi.CardPriority is { } answer && answer != 0 ? L(" · Vorrang nicht gesenkt", " · priority not lowered") : "";
        string cardNote = LocalAi.Gpu && LocalAi.GpuLayers is { } layers ? L($"{layers.On} von {layers.Of} Schichten", $"{layers.On} of {layers.Of} layers") + turn
            : !LocalAi.Gpu && LocalAi.GpuTrouble != null ? L("ging hier nicht", "did not work here")
            : LocalAi.Gpu && !disk.Engine ? LocalAi.Size(LocalAi.EngineBytes) : "";
        Text(cardNote, x + 26 + TextWidth(card, 15) + 14, y + 1, 14, LocalAi.GpuTrouble != null && !LocalAi.Gpu ? new Color(255, 170, 160, 255) : Gray);
        y += row;
        string mark = L("Ihre Texte im Protokoll mit einem Stern kennzeichnen", "Mark its texts in the log with a star");
        if (Check(x, y, mark, LocalAi.Mark)) LocalAi.Set(mark: !LocalAi.Mark);
        Sparkle(new Vector2(x + 26 + TextWidth(mark, 15) + 16, Midline(y, 15)), 5.3f, Faded(Gold));
        y += row;
        // The child switch. Off: people swear now and then, and dark things may happen.
        string child = L("Kinderschalter: nichts Derbes, keine Gewalt", "Child switch: nothing crude, no violence");
        if (Check(x, y, child, LocalAi.Child)) LocalAi.Set(child: !LocalAi.Child);
        if (!LocalAi.Child) Text(L("aus: es wird auch mal derb geflucht", "off: now and then somebody swears"), x + 26 + TextWidth(child, 15) + 14, y + 1, 14, Gray);
        y += row;

        // ---- Lately written
        Text(Caps(L("Zuletzt geschrieben", "Written lately")), x, y + 6, 13, Gold);
        y += head;
        if (lines.Length == 0) { Text(L("Noch nichts.", "Nothing yet."), x, y, 15, Dim); y += 20; }
        foreach (var line in lines)
        {
            Sparkle(new Vector2(x + 6, Midline(y, 15)), 4.6f, Faded(Gold));
            Text(Shorten(line, 15, inner - 22), x + 22, y, 15, Ivory);
            y += 20;
        }
        string pace = LocalAi.Pace > 0 ? L($" · etwa {LocalAi.Pace:0.0} Wörter pro Sekunde", $" · about {LocalAi.Pace:0.0} words a second") : "";
        var stage = LocalAi.SpeechStage();
        Text(Shorten(L($"Sprache: {stage.De} · seit dem Start {LocalAi.Written} geschrieben, {LocalAi.Dropped} verworfen{pace}",
                       $"Speech: {stage.En} · since the start {LocalAi.Written} written, {LocalAi.Dropped} dropped{pace}"), 14, inner), x, y + 4, 14, Gray);
        y += 26;

        // ---- The collection: everything written stays on this computer. There can be several, like saved games;
        // each one grows from nothing, and the larger it is, the less a life has to wait at 100 %.
        Text(Caps(L("Sammlung mit ihren Realitäten", "Collection with its realities")), x, y + 6, 13, Gold);
        y += head;
        var all = LocalAi.Collections();
        int place = Array.IndexOf(all, LocalAi.Collection);
        if (RoundButton(x + 15, y + 13, Glyph.Previous, L("Vorherige Sammlung", "Previous collection"), false, 30) && place > 0) { SaveWorld(); LocalAi.Turn(-1); WorldOfCollection(); }
        string which = L($"Sammlung {LocalAi.Collection}", $"Collection {LocalAi.Collection}") + (all.Length > 1 ? L($" · {place + 1} von {all.Length}", $" · {place + 1} of {all.Length}") : "");
        Text(which, x + 42, y + 3, 16, Ivory);
        float after = x + 42 + TextWidth(which, 16) + 27;
        if (RoundButton(after, y + 13, Glyph.Next, L("Nächste Sammlung", "Next collection"), false, 30) && place < all.Length - 1) { SaveWorld(); LocalAi.Turn(1); WorldOfCollection(); }
        float half = (inner - 10) / 2;
        if (Button(x + half + 10, y - 2, half, 30, L("Neue Sammlung anfangen", "Start a new collection"))) { SaveWorld(); LocalAi.NewCollection(); FreshWorld(); }
        y += 36;
        double full = LocalAi.Fullness() * 100;
        var born = chronicle.Born;
        int lives = mind.Active.Count;
        string since = L($"begonnen am {born.Day}.{born.Month}.", $"begun on {born.ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture)}");
        int ready = LocalAi.Ready();
        Text(Shorten(L($"{kept} Texte, {ready} bereit · {full:0} % des Katalogs · {lives} {(lives == 1 ? "Realität" : "Realitäten")} · {since}",
                       $"{kept} texts, {ready} ready · {full:0} % of the catalogue · {lives} {(lives == 1 ? "reality" : "realities")} · {since}"), 14, inner), x, y, 14, Gray);
        y += 20;
        // How much room it takes on the drive (the texts and drawings, and the world with its realities).
        Text(Shorten(L($"Größe auf dem Rechner: {LocalAi.Small(disk.Saved)}", $"Size on this computer: {LocalAi.Small(disk.Saved)}")
                     + (all.Length > 1 ? L($" · alle {all.Length} Sammlungen zusammen: {LocalAi.Small(disk.AllSaved)}", $" · all {all.Length} collections together: {LocalAi.Small(disk.AllSaved)}") : ""), 14, inner), x, y, 14, Gray);
        y += 22 + 14;

        // ---- Clearing up
        if (SureButton("forget", x, y, half, all.Length > 1 ? L($"Sammlung {LocalAi.Collection} löschen", $"Delete collection {LocalAi.Collection}") : L("Sammlung leeren", "Empty the collection"))) { worldPage.Writing.Wait(); LocalAi.Forget(); WorldOfCollection(); }
        if (disk.Used > 0 && SureButton("remove", x + half + 10, y, half, L($"Alles Geladene löschen ({LocalAi.Size(disk.Used)})", $"Delete all downloads ({LocalAi.Size(disk.Used)})")))
            LocalAi.Remove();

        if (Raylib.CheckCollisionPointRec(Mouse, frame)) { }
        else if (!inputOff && Raylib.IsMouseButtonReleased(MouseButton.Left) && UiPress && !Raylib.CheckCollisionPointRec(pressStart, frame)) ai = false;
    }

    /// <summary>
    /// The sketchbook of the open collection: one row for every thing the model has drawn, from its first drawing
    /// (left) to its latest (right), the thing drawn last on top. Blue: drawn from its own idea. Gold: the symbol
    /// drawn by hand lay beside it. Nothing here is tidied by the app.
    /// </summary>
    void DrawSketchbook(float x, float y, float inner, float bottom)
    {
        var pages = LocalAi.Sketchbook();
        var (things, made) = LocalAi.SketchCount();
        var stage = LocalAi.SketchStage();
        Text(Shorten(L($"Stufe: {stage.De} ({LocalAi.Hand() * 100:0} %) · {things} {(things == 1 ? "Ding" : "Dinge")}, {made} {(made == 1 ? "Zeichnung" : "Zeichnungen")}",
                       $"Stage: {stage.En} ({LocalAi.Hand() * 100:0} %) · {things} {(things == 1 ? "thing" : "things")}, {made} {(made == 1 ? "drawing" : "drawings")}"), 15, inner - 40), x, y, 15, Aqua);
        y += 24;
        foreach (string line in Wrap(L("Jede Reihe ist ein Ding, so wie die KI es nennt: links seine erste Zeichnung, rechts die neueste. Blau zeichnet sie aus dem Kopf, golden zeichnet sie ab, was sie von der Vorlage sah: erst wenig, dann mehr. Nichts wird nachgebessert. Jede Realität hat ihre eigene Hand, von ungelenk bis sicher; über Quantenechos geben sie einander ihre klareren Zeichnungen weiter. Die Zahl rechts unten ist die Bewertung der Zeichnung von 0 bis 10 (Maus darauf: woraus sie sich ergibt); die am besten bewertete ist golden markiert, sie zeigt eine Realität mit sicherer Hand.",
                                       "Every row is one thing, named in the AI's own word: its first drawing on the left, its latest on the right. Blue is drawn from its own idea, gold is copied from what it saw of the template: little at first, then more. Nothing is touched up. Every reality has a hand of its own, from clumsy to sure; along quantum echoes they pass each other their clearer drawings. The number at the bottom right is the rating of the drawing from 0 to 10 (point at it to see what it is made of); the one rated best is marked in gold, and that is the one a reality with a sure hand shows."), 14, inner))
        { Text(line, x, y, 14, Gray); y += 18; }
        y += 10;

        const int Columns = 6;
        const float Names = 104;
        float cell = (inner - Names) / Columns, rowHeight = MathF.Min(cell, 82);
        int rows = Math.Max(1, (int)((bottom - 44 - y) / rowHeight));
        int sheets = Math.Max(1, (pages.Length + rows - 1) / rows);
        aiBookPage = Math.Clamp(aiBookPage, 0, sheets - 1);
        if (pages.Length == 0) Text(L("Noch nichts gezeichnet.", "Nothing drawn yet."), x, y + 6, 15, Dim);
        (Vector2 At, string Text)? pointed = null;
        for (int row = 0; row < rows && aiBookPage * rows + row < pages.Length; row++)
        {
            var (thing, versions) = pages[aiBookPage * rows + row];
            float top = y + row * rowHeight;
            Raylib.DrawLineEx(new Vector2(x, top), new Vector2(x + inner, top), 1, Faded(Alpha(Frame, .5f)));
            Text(Shorten(thing, 15, Names - 8), x, top + rowHeight / 2 - 8, 15, Ivory);
            for (int k = 0; k < versions.Length && k < Columns; k++)
            {
                var drawing = versions[k];
                var center = new Vector2(x + Names + (k + .5f) * cell, top + rowHeight / 2 + 4);
                float unit = (rowHeight - 22) / 19f;
                var ink = Faded(drawing.Copied ? new Color(255, 220, 155, 255) : new Color(155, 205, 255, 255));
                // A copy says how closely the symbol was seen (several of them can come from the same hand), the others how practised the hand was.
                var seen = LocalAi.LookName(drawing.Look);
                Text(drawing.Copied && drawing.Look is > 0 and < 4 ? L(seen.De, seen.En) : $"{drawing.Hand * 100:0} %", x + Names + k * cell + 4, top + 4, 11, Dim);
                // How the drawing is rated (see LocalAiCraft.cs), from 0 to 10: the best of its thing in gold. Pointing at the drawing says what the rating is made of.
                var rating = LocalAi.RatingOf(drawing, thing);
                string mark = rating.Mark(!Lang.English);
                bool best = LocalAi.Best(thing, drawing);
                float markX = x + Names + (k + 1) * cell - TextWidth(mark, 11) - 6, markY = top + rowHeight - 15;
                Text(mark, markX, markY, 11, best ? Gold : Dim);
                if (best) Raylib.DrawPoly(new Vector2(markX - 7, markY + 6), 4, 3.2f, 0, Faded(Gold));
                if (Raylib.CheckCollisionPointRec(Mouse, new Rectangle(x + Names + k * cell, top, cell, rowHeight)))
                    pointed = (new Vector2(x + Names + (k + .5f) * cell, top + 6), rating.Words());
                foreach (var path in drawing.Paths)
                {
                    for (int j = 2; j + 1 < path.Length; j += 2)
                        Raylib.DrawLineEx(center + new Vector2(path[j - 2], -path[j - 1]) * unit, center + new Vector2(path[j], -path[j + 1]) * unit, 1.5f, ink);
                    if (path.Length == 2) Raylib.DrawCircleV(center + new Vector2(path[0], -path[1]) * unit, 2.2f, ink);
                }
            }
        }

        if (pointed is { } shown) Hint(shown.At.X, shown.At.Y, shown.Text);

        float foot = bottom - 30;
        if (Button(x, foot, 150, 30, L("Schließen", "Close"))) ai = false;
        if (sheets > 1)
        {
            string which = L($"Seite {aiBookPage + 1} von {sheets}", $"Page {aiBookPage + 1} of {sheets}");
            float width = TextWidth(which, 15);
            if (RoundButton(x + inner - width - 61, foot + 15, Glyph.Previous, L("Vorherige Seite", "Previous page"), false, 30) && aiBookPage > 0) aiBookPage--;
            Text(which, x + inner - width - 38, foot + 6, 15, Ivory);
            if (RoundButton(x + inner - 15, foot + 15, Glyph.Next, L("Nächste Seite", "Next page"), false, 30) && aiBookPage < sheets - 1) aiBookPage++;
        }
    }
}
