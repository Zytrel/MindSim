// The window "Local AI" (Windows version only): switch it on and off, choose the model, decide what it writes
// and how much of it appears. Everything works with the mouse. What it does is in LocalAi.cs.
using System.Numerics;
using Raylib_cs;

namespace MindSim;

partial class View
{
    bool ai;                    // the window is open
    float aiFade;
    (string Key, double Until) aiSure;   // a button that deletes asks once more: the second click within a few seconds does it

    void ToggleAi()
    {
        ai = !ai;
        if (ai) { help = false; LocalAi.Start(); }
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

    /// <summary>The dot in front of a line of the log, or the sparkle if the local AI wrote the line.</summary>
    void EntryMark(Entry e, Vector2 c, float r)
    {
        if (e.Text.Generated && LocalAi.Mark) Sparkle(c, r * 1.9f, Faded(EntryColor(e.Kind)));
        else Raylib.DrawCircleV(c, r, Faded(EntryColor(e.Kind)));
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
        var box = new Rectangle(x, y + 1, 17, 17);
        if (round)
        {
            Raylib.DrawRing(new Vector2(x + 8.5f, y + 9.5f), 7.2f, 8.5f, 0, 360, 32, edge);
            if (on) Raylib.DrawCircleV(new Vector2(x + 8.5f, y + 9.5f), 4.2f, Faded(Aqua));
        }
        else
        {
            Raylib.DrawRectangleRoundedLinesEx(box, .3f, 6, 1.3f, edge);
            if (on)
            {
                Raylib.DrawLineEx(new Vector2(x + 3.8f, y + 9.8f), new Vector2(x + 7.4f, y + 13.4f), 2, Faded(Aqua));
                Raylib.DrawLineEx(new Vector2(x + 7.4f, y + 13.4f), new Vector2(x + 13.4f, y + 5.6f), 2, Faded(Aqua));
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
        float h = 16 + 32 + intro.Count * 18 + 14           // title and introduction
                  + 44 + error.Count * 18                   // state and the main button
                  + 34 + LocalAi.Models.Length * 28 + 22    // model
                  + 34 + 6 * 28                             // what it writes
                  + 34 + Math.Max(1, lines.Length) * 20 + 26 // lately written
                  + 34 + 36 + 22                            // collection
                  + 14 + 30 + 18;                           // buttons
        float hx = (viewWidth - w) / 2, hy = MathF.Max(Margin, (LogicalHeight - h) / 2);
        Raylib.DrawRectangle(0, 0, LogicalWidth, LogicalHeight, Alpha(Ink, .4f * drawFade));
        // The whole view belongs to the window while it is open: a click beside it closes it.
        uiAreasNew.Add(new Rectangle(0, 0, LogicalWidth, LogicalHeight));
        Panel(hx, hy, w, h, HelpSeeThrough);
        var frame = new Rectangle(hx, hy, w, h);

        float x = hx + pad, y = hy + 16;
        Text(L("Lokale KI", "Local AI"), x, y, 22, Ivory);
        if (RoundButton(hx + w - 32, hy + 30, Glyph.Close, L("Schließen", "Close"), true, 32)) ai = false;
        y += 32;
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
        Raylib.DrawCircleV(new Vector2(x + 7, y + 15), 5, Faded(Alpha(lamp, pulse)));
        float buttonWidth = 232;
        Text(Shorten(status, 16, inner - buttonWidth - 34), x + 22, y + 5, 16, Ivory);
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
        y += 34;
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
            y += 28;
        }
        Text(Shorten(LocalAi.ModelsNote, 13, inner), x, y - 3, 13, Dim);
        y += 22;

        // ---- What it writes
        Text(Caps(L("Was sie schreibt", "What it writes")), x, y + 6, 13, Gold);
        y += 34;
        if (Check(x, y, L("Ereignisse", "Events"), LocalAi.Events)) LocalAi.Set(events: !LocalAi.Events);
        if (Check(x + inner * .27f, y, L("Vorahnungen", "Premonitions"), LocalAi.Echoes)) LocalAi.Set(echoes: !LocalAi.Echoes);
        if (Check(x + inner * .56f, y, L("Lebenswege und Schlaf", "Life paths and sleep"), LocalAi.Paths)) LocalAi.Set(paths: !LocalAi.Paths);
        y += 28;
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
        y += 28;
        if (Check(x, y, L("Schonend rechnen: wenige Prozessorkerne, mit Pausen", "Go gently: few processor cores, with rests"), LocalAi.Gentle)) LocalAi.Set(gentle: !LocalAi.Gentle);
        y += 28;
        // The graphics card: several times faster where it works, but it also draws this picture.
        string card = L("Grafikkarte mitrechnen lassen: schneller, das Bild kann ruckeln", "Let the graphics card help: faster, the picture may stutter");
        if (Check(x, y, card, LocalAi.Gpu)) LocalAi.Set(gpu: !LocalAi.Gpu);
        string cardNote = LocalAi.Gpu && LocalAi.GpuLayers is { } layers ? L($"{layers.On} von {layers.Of} Schichten", $"{layers.On} of {layers.Of} layers")
            : !LocalAi.Gpu && LocalAi.GpuTrouble != null ? L("ging hier nicht", "did not work here")
            : LocalAi.Gpu && !disk.Engine ? LocalAi.Size(LocalAi.EngineBytes) : "";
        Text(cardNote, x + 26 + TextWidth(card, 15) + 14, y + 1, 14, LocalAi.GpuTrouble != null && !LocalAi.Gpu ? new Color(255, 170, 160, 255) : Gray);
        y += 28;
        string mark = L("Ihre Texte im Protokoll mit einem Stern kennzeichnen", "Mark its texts in the log with a star");
        if (Check(x, y, mark, LocalAi.Mark)) LocalAi.Set(mark: !LocalAi.Mark);
        Sparkle(new Vector2(x + 26 + TextWidth(mark, 15) + 16, y + 10), 5.3f, Faded(Gold));
        y += 28;
        // The child switch. Off: people swear now and then, and dark things may happen.
        string child = L("Kinderschalter: nichts Derbes, keine Gewalt", "Child switch: nothing crude, no violence");
        if (Check(x, y, child, LocalAi.Child)) LocalAi.Set(child: !LocalAi.Child);
        if (!LocalAi.Child) Text(L("aus: es wird auch mal derb geflucht", "off: now and then somebody swears"), x + 26 + TextWidth(child, 15) + 14, y + 1, 14, Gray);
        y += 28;

        // ---- Lately written
        Text(Caps(L("Zuletzt geschrieben", "Written lately")), x, y + 6, 13, Gold);
        y += 34;
        if (lines.Length == 0) { Text(L("Noch nichts.", "Nothing yet."), x, y, 15, Dim); y += 20; }
        foreach (var line in lines)
        {
            Sparkle(new Vector2(x + 6, y + 10), 4.6f, Faded(Gold));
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
        y += 34;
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
        y += 22 + 14;

        // ---- Clearing up
        if (SureButton("forget", x, y, half, all.Length > 1 ? L($"Sammlung {LocalAi.Collection} löschen", $"Delete collection {LocalAi.Collection}") : L("Sammlung leeren", "Empty the collection"))) { worldWrite.Wait(); LocalAi.Forget(); WorldOfCollection(); }
        if (disk.Used > 0 && SureButton("remove", x + half + 10, y, half, L($"Alles Geladene löschen ({LocalAi.Size(disk.Used)})", $"Delete all downloads ({LocalAi.Size(disk.Used)})")))
            LocalAi.Remove();

        if (Raylib.CheckCollisionPointRec(Mouse, frame)) { }
        else if (!inputOff && Raylib.IsMouseButtonReleased(MouseButton.Left) && UiPress && !Raylib.CheckCollisionPointRec(pressStart, frame)) ai = false;
    }
}
