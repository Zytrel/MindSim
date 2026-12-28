using System.Numerics;
using System.Text.Json;
using Raylib_cs;

namespace MindSim;

partial class View
{
    // Strokes in a 16 by 16 view box, shared with the web toolbar.
    static readonly Dictionary<string,float[][]> dockIcons = LoadDockIcons();
    static Dictionary<string,float[][]> LoadDockIcons()
    {
        using var stream = typeof(View).Assembly.GetManifestResourceStream("controls.json")!;
        using var json = JsonDocument.Parse(stream);
        var icons = json.RootElement.EnumerateObject().ToDictionary(p => p.Name, p =>
            p.Value.EnumerateArray().Select(line => line.EnumerateArray().Select(n => n.GetSingle()).ToArray()).ToArray());
        return icons;
    }

    /// <param name="font">A size for the label that the whole row shares (otherwise the button picks the largest that fits).</param>
    /// <param name="hint">Shown on pointing, for a button that has only its sign (an empty label).</param>
    bool DockButton(string id, float x, float y, float width, string label, bool active = false, float font = 0, string hint = "")
    {
        var box = new Rectangle(x, y, width, 28);
        uiAreasNew.Add(box);
        bool over = Raylib.CheckCollisionPointRec(Mouse, box);
        if (over) pointerHand = true;
        bool down = over && UiPress && Raylib.IsMouseButtonDown(MouseButton.Left) && Raylib.CheckCollisionPointRec(pressStart, box);
        float hover = Hover(id, over);
        bool setting = id is "bHelp" or "bLang" or "bFontMinus" or "bFontPlus" or "bMusic";
        bool primary = id is "bMine" or "bOverview";
        bool sign = id == "bAi";   // the local AI shows its state in place of an icon, whatever the room
        var accent = primary ? Aqua : id == "bMemory" ? Gold : new Color(166,192,233,255);
        var bg = setting ? new Color(14,26,45,255) : primary ? new Color(19,43,62,255) : new Color(20,32,55,255);
        var edge = primary ? new Color(49,87,108,255) : new Color(48,66,95,255);
        if (active) { bg = new Color(21,67,81,255); edge = Aqua; }
        float lit = down ? 1 : hover;
        Raylib.DrawRectangleRounded(box,.63f,8,Faded(Mix(bg, new Color(42,78,101,255),lit)));
        if (!setting || lit > 0 || active)
            Raylib.DrawRectangleRoundedLinesEx(box,.63f,8,1,Faded(Alpha(Mix(edge,accent,lit),setting && !active ? lit : 1)));
        float size = font > 0 ? font : primary ? 14.5f : 14;
        dockIcons.TryGetValue(id,out var paths);
        if (paths != null && TextWidth(label,size)+26 > width) size = 13;
        float gap = sign || (paths != null && TextWidth(label,size)+24 <= width) ? label.Length > 0 ? 19 : 14 : 0;
        float left = x + (width - TextWidth(label,size) - gap)/2, mid = y + 14 + (down ? 1 : 0);
        if (sign) AiSign(x, y, width, left, mid, hover);
        else if (gap > 0)
        {
            var ink = Faded(Mix(accent,Color.White,hover*.66f));
            foreach (var line in paths!)
            {
                Vector2 Point(int j) => new(left + line[j]*.88f,mid + (line[j+1]-8)*.88f);
                for (int j=2;j<line.Length;j+=2) Raylib.DrawLineEx(Point(j-2),Point(j),1.25f,ink);
            }
        }
        Text(label,left+gap,mid-size*.625f,size,active ? Aqua : Mix(setting ? new Color(190,205,228,255) : Ivory,Color.White,hover));
        if (hint.Length > 0 && hover > 0) Hint(x + width / 2, y, hint, hover);
        if (sign && hover > 0) Hint(x + width / 2, y, AiStateText(), hover);
        if (!Clicked(box)) return false;
        audio.Play(Sfx.Click);
        return true;
    }

    /// <summary>
    /// The state of the local AI on its button, each with a shape of its own (not only a colour): an open ring = off,
    /// an arrow into a tray = downloading (with a line that fills), a turning arc = the model is being loaded,
    /// the pen with its line growing = writing, two bars = a short pause, a moon = resting because enough texts are
    /// ready, a full dot = ready, a warning triangle = it does not work.
    /// </summary>
    void AiSign(float x, float y, float width, float left, float mid, float hover, bool button = true)
    {
        var state = LocalAi.State;
        Vector2 P(float u, float v) => new(left + u * .88f, mid + (v - 8) * .88f);
        void Stroke(Color c, params float[] p) { for (int j = 2; j < p.Length; j += 2) Raylib.DrawLineEx(P(p[j - 2], p[j - 1]), P(p[j], p[j + 1]), 1.25f, Faded(c)); }
        Color Lit(Color c) => Mix(c, Color.White, hover * .5f);
        switch (state)
        {
            case LocalAi.Step.Failed:
                var red = Lit(new Color(255, 143, 143, 255));
                Stroke(red, 8, 2, 14.5f, 13.5f, 1.5f, 13.5f, 8, 2);
                Stroke(red, 8, 6.3f, 8, 9.8f);
                Stroke(red, 8, 11.4f, 8, 11.9f);
                break;
            case LocalAi.Step.Loading:
                var down = Lit(Alpha(Aqua, .7f + .3f * MathF.Sin(viewTime * 3)));
                Stroke(down, 8, 2, 8, 10.5f);
                Stroke(down, 4.6f, 7.2f, 8, 10.5f, 11.4f, 7.2f);
                Stroke(down, 2.5f, 13.5f, 13.5f, 13.5f);
                if (LocalAi.Total > 0)
                {
                    float bar = width - 20, under = y + (button ? 24 : 19);
                    Raylib.DrawRectangleRec(new Rectangle(x + 10, under, bar, 2), Faded(Frame));
                    Raylib.DrawRectangleRec(new Rectangle(x + 10, under, bar * Math.Clamp(LocalAi.Loaded / (float)LocalAi.Total, 0, 1), 2), Faded(Aqua));
                }
                break;
            case LocalAi.Step.Checking or LocalAi.Step.Starting:
                float turn = viewTime * 100 % 360;
                Raylib.DrawRing(P(8, 8), 4.3f, 5.7f, turn, turn + 250, 24, Faded(Lit(Aqua)));
                break;
            case LocalAi.Step.Writing:
                var pen = Lit(Gold);
                Stroke(pen, 2.5f, 13.5f, 3.6f, 9.8f, 10.8f, 2.6f, 13.4f, 5.2f, 6.2f, 12.4f, 2.5f, 13.5f);
                Stroke(pen, 9.2f, 4.2f, 11.8f, 6.8f);
                // The line it writes grows, pauses and begins again.
                float written = Math.Clamp(viewTime * .45f % 1 * 1.4f, 0, 1);
                Stroke(pen, 8.5f, 13.5f, 8.5f + 6 * written, 13.5f);
                break;
            case LocalAi.Step.Idle when LocalAi.AtRest:
                Moon(P(8, 8), 5.4f, Faded(Lit(AiRests)));
                break;
            case LocalAi.Step.Idle when LocalAi.Pausing:
                Raylib.DrawRectangleRec(new Rectangle(P(4.4f, 0).X, P(0, 3.4f).Y, 2.2f, 8.1f), Faded(Lit(Aqua)));
                Raylib.DrawRectangleRec(new Rectangle(P(9.2f, 0).X, P(0, 3.4f).Y, 2.2f, 8.1f), Faded(Lit(Aqua)));
                break;
            case LocalAi.Step.Idle:
                Raylib.DrawCircleV(P(8, 8), 5, Faded(Lit(Aqua)));
                break;
            default:
                Raylib.DrawRing(P(8, 8), 4.2f, 5.6f, 0, 360, 24, Faded(Lit(Dim)));
                break;
        }
    }

    static readonly Color AiRests = new(150, 165, 255, 255);

    /// <summary>
    /// The line at the foot of the button bar: what the local AI is doing right now, in words and in the colour of its
    /// sign, readable without pointing at anything. A click opens its window.
    /// </summary>
    void AiLine(float x, float y, float w)
    {
        const float h = 22, size = 13;
        var box = new Rectangle(x, y, w, h);
        uiAreasNew.Add(box);
        bool over = Raylib.CheckCollisionPointRec(Mouse, box);
        if (over) pointerHand = true;
        float hover = Hover("aiLine", over);
        var state = LocalAi.State;
        bool off = state is LocalAi.Step.Off or LocalAi.Step.Missing, busy = state is LocalAi.Step.Writing or LocalAi.Step.Starting or LocalAi.Step.Loading or LocalAi.Step.Checking;
        var colour = state switch
        {
            LocalAi.Step.Failed => new Color(255, 143, 143, 255),
            LocalAi.Step.Writing => Gold,
            LocalAi.Step.Off or LocalAi.Step.Missing => Dim,
            LocalAi.Step.Idle when LocalAi.AtRest => AiRests,
            _ => Aqua,
        };
        // A tint behind the words: quiet while nothing happens, breathing slowly while the AI is at work.
        float tint = off ? .05f : busy ? .13f + .04f * MathF.Sin(viewTime * 2.2f) : .1f;
        Raylib.DrawRectangleRounded(box, .6f, 8, Faded(Alpha(colour, tint + .1f * hover)));
        AiSign(x, y, w, x + 9, y + h / 2, hover, false);
        Text(Shorten(AiStateText(), size, w - 40), x + 30, y + h / 2 - size * .625f, size, Mix(off ? new Color(150, 163, 186, 255) : colour, Color.White, .25f + hover * .4f));
        if (LocalAi.SoleEvents && !mind.Supplied && hover > 0)
            Hint(x + w / 2, y, L("Neue Realitäten kommen erst, wenn die Texte für die jetzigen reichen", "New realities only come once there are enough texts for the present ones"), hover);
        if (!Clicked(box)) return;
        audio.Play(Sfx.Click);
        ToggleAi();
    }

    /// <summary>The state of the local AI in words, for the line in the button bar and the hint above its button.</summary>
    string AiStateText()
    {
        // Asleep or awake: every life that stands still for its text.
        int waiting = mind.Active.Count(i => i.Waiting);
        long total = LocalAi.Total;
        string what = LocalAi.State switch
        {
            LocalAi.Step.Loading => total > 0 ? L($"lädt herunter ({100 * LocalAi.Loaded / total} %)", $"downloading ({100 * LocalAi.Loaded / total} %)") : L("lädt herunter", "downloading"),
            LocalAi.Step.Checking => L("prüft die geladene Datei", "checking the downloaded file"),
            LocalAi.Step.Starting => L("das Modell wird geladen", "the model is being loaded"),
            LocalAi.Step.Writing => (LocalAi.Doing?.What == "draw" ? L("zeichnet", "drawing") : L("schreibt", "writing"))
                + (waiting > 0 ? L($" · {waiting} {(waiting == 1 ? "Realität wartet" : "Realitäten warten")} auf Text", $" · {waiting} {(waiting == 1 ? "reality is" : "realities are")} waiting for a text")
                    : HeldBack ? L($" · die Zeit läuft im Takt der Texte ({SpeedText})", $" · time keeps pace with the texts ({SpeedText})")
                    : LocalAi.SoleEvents && !mind.Supplied ? L(" · füllt den Vorrat für die Realitäten", " · filling the stock for the realities") : L(" auf Vorrat", " ahead")),
            LocalAi.Step.Idle when LocalAi.AtRest => L("ruht · genug Texte liegen bereit", "resting · enough texts are ready"),
            LocalAi.Step.Idle => LocalAi.Pausing ? L("macht kurz Pause · niemand wartet", "taking a short break · nobody is waiting") : L("bereit", "ready"),
            LocalAi.Step.Failed => L("es klappt gerade nicht", "it does not work right now"),
            LocalAi.Step.Missing => L("aus, das Modell ist noch nicht geladen", "off, the model is not downloaded yet"),
            _ => L("aus", "off"),
        };
        return L("Lokale KI: ", "Local AI: ") + what;
    }
}
