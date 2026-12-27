// A hidden overlay with the figures behind the picture (Windows version only): Ctrl+D shows and hides it. It is a
// tool for looking into the running app, not a part of its controls, so neither the help nor a button names it.
using System.Globalization;
using Raylib_cs;

namespace MindSim;

partial class View
{
    bool debug;
    double debugMemoryAt = -10;
    long debugOwn, debugEngine;

    /// <summary>Ctrl+D, read in every view of the app.</summary>
    void DebugKey()
    {
        if ((Raylib.IsKeyDown(KeyboardKey.LeftControl) || Raylib.IsKeyDown(KeyboardKey.RightControl)) && Raylib.IsKeyPressed(KeyboardKey.D))
            debug = !debug;
    }

    List<(string Label, string Value, Color Colour)> DebugLines()
    {
        const float size = 13;
        static string N(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);
        static string P(double share) => N($"{share * 100:0} %");
        var lines = new List<(string, string, Color)>();
        void Line(string label, string value, Color? colour = null) => lines.Add((label, value, colour ?? Ivory));

        // The picture: how evenly it runs, and where a picture spends its time.
        var f = frameWatch.Detail;
        if (f.Usual > 0)
        {
            Line(L("Bild", "Picture"), N($"{1000 / f.Usual:0}/s · ") + L(N($"üblich {f.Usual:0.0} ms · in 10 s {f.Hitches} Haker, {f.Late} ausgelassen"),
                                                                        N($"usual {f.Usual:0.0} ms · in 10 s {f.Hitches} hitches, {f.Late} missed")), f.Hitches > 0 ? Gold : Ivory);
            Line(L("im Schnitt", "on average"), L(N($"rechnen {f.Compute:0.0} · zeichnen {f.Draw:0.0} · zeigen {f.Show:0.0} ms"),
                                                 N($"compute {f.Compute:0.0} · draw {f.Draw:0.0} · show {f.Show:0.0} ms")));
            Line(L("längstes", "longest"), L(N($"{f.Longest:0} ms = rechnen {f.LongCompute:0} + zeichnen {f.LongDraw:0} + zeigen {f.LongShow:0}"),
                                            N($"{f.Longest:0} ms = compute {f.LongCompute:0} + draw {f.LongDraw:0} + show {f.LongShow:0}"))
                                         + (f.LongWriting ? L(" · die KI schrieb", " · the AI was writing") : "")
                                         + (f.LongTidying >= 1 ? L(N($" · davon {f.LongTidying:0} ms Speicher aufräumen"), N($" · of that {f.LongTidying:0} ms tidying memory")) : ""), f.Hitches > 0 ? Gold : Ivory);
        }
        else Line(L("Bild", "Picture"), L("wird gemessen", "being measured"), Dim);
        Line(L("Fenster", "Window"), N($"{Raylib.GetScreenWidth()}×{Raylib.GetScreenHeight()} · {RefreshRate()} Hz · ") + L(N($"Maßstab {ui:0.00}"), N($"scale {ui:0.00}"))
                                     + $" · {L("Tempo", "speed")} {SpeedText}");

        // The world.
        int waiting = mind.Active.Count(r => r.Waiting);
        Line(L("Welt", "World"), L($"Realitäten {mind.Active.Count} · warten auf Text {waiting} · Nachglühen {mind.Archive.Count}",
                                   $"realities {mind.Active.Count} · waiting for text {waiting} · Afterglow {mind.Archive.Count}")
                                 + (LocalAi.Sole ? L($" · Tempo {P(mind.Pace)} · Fluss {P(mind.Flow)} · " + (mind.Supplied ? "versorgt" : $"{mind.LinesMissing} Zeilen fehlen"), $" · pace {P(mind.Pace)} · flow {P(mind.Flow)} · " + (mind.Supplied ? "supplied" : $"{mind.LinesMissing} lines missing")) : "")
                                 + (LocalAi.OpensStories ? L($" · offene Geschichten {mind.Active.Count(r => r.Open != null)}, davon {LocalAi.StoriesWaiting} ungeschrieben",
                                                              $" · open stories {mind.Active.Count(r => r.Open != null)}, {LocalAi.StoriesWaiting} of them unwritten") : ""));
        double pace = LocalAi.Sole ? mind.Pace * mind.Flow * Math.Sqrt(LocalAi.Growth) : 1;
        Line(L("Geister", "Minds"), L($"Übung im Schnitt {N($"{community.AverageSkill * 100:0.0}")} % · Tempo der Übung {P(pace)}",
                                      $"average practice {N($"{community.AverageSkill * 100:0.0}")} % · pace of practice {P(pace)}"));

        // The local AI.
        if (!LocalAi.Enabled) Line(L("KI", "AI"), L("aus", "off"), Dim);
        else
        {
            string state = LocalAi.Doing is { } d
                ? L($"schreibt {d.What} „{d.Group}“ seit {(Environment.TickCount64 - d.Since) / 1000} s", $"writing {d.What} \"{d.Group}\" for {(Environment.TickCount64 - d.Since) / 1000} s")
                : LocalAi.State.ToString();
            Line(L("KI", "AI"), state + L($" · Anteil {P(LocalAi.Share)}", $" · share {P(LocalAi.Share)}"), LocalAi.Error != null ? Gold : Ivory);
            if (LocalAi.Error is { } trouble) Line("", Shorten(trouble, size, 620), Gold);
            string card = !LocalAi.Gpu ? L("nur Prozessor", "processor only")
                : (LocalAi.GpuLayers is { } l ? L($"{l.On} von {l.Of} Ebenen auf der Karte", $"{l.On} of {l.Of} layers on the card") : L("Grafikkarte", "graphics card"))
                  + " · " + (LocalAi.CardPriority == 0 ? L("Vorrang gesenkt", "priority lowered") : LocalAi.CardPriority == null ? L("Vorrang normal", "priority normal")
                                                       : L($"Vorrang nicht gesenkt (0x{LocalAi.CardPriority:X8})", $"priority not lowered (0x{LocalAi.CardPriority:X8})"))
                  + (LocalAi.EngineExtra.Split(' ').Contains("-ub") ? "" : L($" · Pakete zu {LocalAi.CardPortion}", $" · portions of {LocalAi.CardPortion}"));
            Line(L("Modell", "Model"), $"{LocalAi.Chosen.Name} · {card}" + (LocalAi.EngineExtra.Length > 0 ? $" · {LocalAi.EngineExtra}" : ""));
            Line(L("Schreiben", "Writing"), L(N($"{LocalAi.Pace:0.0} Wörter/s · {LocalAi.LinesAMinute:0.0} Ereignisse/min · seit dem Start {LocalAi.Written} geschrieben, {LocalAi.Dropped} verworfen"),
                                              N($"{LocalAi.Pace:0.0} words/s · {LocalAi.LinesAMinute:0.0} events/min · since the start {LocalAi.Written} written, {LocalAi.Dropped} dropped")));
            if (LocalAi.LastAsked is { } turn)
                Line(L("zuletzt", "last"), L(N($"Vorgabe {turn.PromptTokens} Token gelesen in {turn.PromptMs / 1000:0.0} s ({turn.Known} bekannt) · Antwort {turn.AnswerTokens} Token in {turn.AnswerMs / 1000:0.0} s"),
                                             N($"prompt {turn.PromptTokens} tokens read in {turn.PromptMs / 1000:0.0} s ({turn.Known} known) · answer {turn.AnswerTokens} tokens in {turn.AnswerMs / 1000:0.0} s")));
            var store = LocalAi.Store;
            if (!store.Learning)
                Line(L("Vorrat", "Stock"), L(N($"{store.Minutes:0.0} von {LocalAi.Ahead:0} min{(store.Grown ? " (ausgewachsene Welt)" : "")} · Verbrauch {store.Use:0.0} Zeilen/min · ")
                                             + (store.Resting ? $"ruht seit {store.Since / 60000} min, weiter unter {LocalAi.Resume:0} min" : store.Whole ? "vollständig" : "wird aufgefüllt"),
                                             N($"{store.Minutes:0.0} of {LocalAi.Ahead:0} min{(store.Grown ? " (grown world)" : "")} · use {store.Use:0.0} lines/min · ")
                                             + (store.Resting ? $"resting for {store.Since / 60000} min, writes on below {LocalAi.Resume:0} min" : store.Whole ? "whole" : "being filled")));
            var (fresh, kept) = LocalAi.Stock();
            Line(L($"Sammlung {LocalAi.Collection}", $"Collection {LocalAi.Collection}"),
                 L($"{fresh} neu, {kept} gezeigt · Fülle {P(LocalAi.Fullness())} · Reife {P(LocalAi.Maturity())} · Wachstum {P(LocalAi.Growth)}",
                   $"{fresh} fresh, {kept} shown · fullness {P(LocalAi.Fullness())} · maturity {P(LocalAi.Maturity())} · growth {P(LocalAi.Growth)}"));
            var (things, drawn) = LocalAi.SketchCount();
            Line(L("Lernen", "Learning"), L($"Sprache {P(LocalAi.Speech())} ({LocalAi.SpeechStage().De}) · Hand {P(LocalAi.Hand())} ({LocalAi.SketchStage().De}), {drawn} Zeichnungen von {things} Dingen",
                                            $"speech {P(LocalAi.Speech())} ({LocalAi.SpeechStage().En}) · hand {P(LocalAi.Hand())} ({LocalAi.SketchStage().En}), {drawn} drawings of {things} things"));
        }

        // Main memory, asked for once a second (the graphics card's memory cannot be read from here).
        if (Raylib.GetTime() - debugMemoryAt > 1)
        {
            debugMemoryAt = Raylib.GetTime();
            debugOwn = Environment.WorkingSet;
            debugEngine = LocalAi.EngineMemory;
        }
        Line(L("Speicher", "Memory"), $"MindSim {LocalAi.Size(debugOwn)}" + (debugEngine > 0 ? L($" · KI {LocalAi.Size(debugEngine)} (ohne Grafikkarte)", $" · AI {LocalAi.Size(debugEngine)} (without the card)") : ""));
        // The look back (see MorningGift.cs): what the journal of this world would tell right now.
        var lately = Gift.Of(sinceGift, marksNow, mind.Active.Count(a => a.Open != null), false);
        Line(L("Rückblick", "Look back"), L($"seit {sinceGift.Since:dd.MM. HH:mm} · {sinceGift.Seconds / 60:0} von {GiftRun / 60:0} min gelaufen · {lately.Lines.Count} Zeilen{(lately.Tale != null ? ", eine Geschichte" : "")} · ohne Maus seit {(Raylib.GetTime() - lastActivity) / 60:0} von {GiftAway / 60:0} min",
                                            $"since {sinceGift.Since:dd.MM. HH:mm} · ran {sinceGift.Seconds / 60:0} of {GiftRun / 60:0} min · {lately.Lines.Count} lines{(lately.Tale != null ? ", a story" : "")} · no mouse for {(Raylib.GetTime() - lastActivity) / 60:0} of {GiftAway / 60:0} min"));
        return lines;
    }

    /// <summary>Drawn last, over everything, and it takes no clicks.</summary>
    void DrawDebug()
    {
        if (!debug) return;
        const float size = 13, row = 18, pad = 10;
        var lines = DebugLines();
        float labels = lines.Max(l => TextWidth(l.Label, size)) + 14, values = lines.Max(l => TextWidth(l.Value, size));
        float w = labels + values + 2 * pad, h = lines.Count * row + 2 * pad - 4;
        // Below the Mind, between the panels: the only place that is free in every view.
        float left = Margin + LeftWidth + Gap, right = LogicalWidth - Margin - RightWidth - Gap;
        float x = MathF.Round(Math.Clamp((left + right - w) / 2, 4, Math.Max(4, LogicalWidth - w - 4))), y = MathF.Round(Raylib.GetScreenHeight() / ui - h - Margin);
        float before = drawFade;
        drawFade = 1;
        Rlgl.PushMatrix();
        Rlgl.LoadIdentity();
        Rlgl.Scalef(ui, ui, 1);
        Raylib.DrawRectangleRounded(new Rectangle(x, y, w, h), .08f, 6, new Color(4, 8, 20, 215));
        Raylib.DrawRectangleRoundedLinesEx(new Rectangle(x, y, w, h), .08f, 6, 1, new Color(113, 166, 218, 70));
        for (int i = 0; i < lines.Count; i++)
        {
            Text(lines[i].Label, x + pad, y + pad - 2 + i * row, size, Dim);
            Text(lines[i].Value, x + pad + labels, y + pad - 2 + i * row, size, lines[i].Colour);
        }
        Rlgl.PopMatrix();
        drawFade = before;
    }
}
