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
    bool DockButton(string id, float x, float y, float width, string label, bool active = false, float font = 0)
    {
        var box = new Rectangle(x, y, width, 28);
        uiAreasNew.Add(box);
        bool over = Raylib.CheckCollisionPointRec(Mouse, box);
        if (over) pointerHand = true;
        bool down = over && UiPress && Raylib.IsMouseButtonDown(MouseButton.Left) && Raylib.CheckCollisionPointRec(pressStart, box);
        float hover = Hover(id, over);
        bool setting = id is "bHelp" or "bLang" or "bFontMinus" or "bFontPlus";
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
        float gap = sign || (paths != null && TextWidth(label,size)+24 <= width) ? 19 : 0;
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
        if (sign && hover > 0) Hint(x + width / 2, y, AiStateText(), hover);
        if (!Clicked(box)) return false;
        audio.Play(Sfx.Click);
        return true;
    }

    /// <summary>
    /// The state of the local AI on its button, each with a shape of its own (not only a colour): an open ring = off,
    /// an arrow into a tray = downloading (with a line that fills), a turning arc = the model is being loaded,
    /// the pen with its line growing = writing, a full dot = ready, a warning triangle = it does not work.
    /// </summary>
    void AiSign(float x, float y, float width, float left, float mid, float hover)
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
                    float bar = width - 20;
                    Raylib.DrawRectangleRec(new Rectangle(x + 10, y + 24, bar, 2), Faded(Frame));
                    Raylib.DrawRectangleRec(new Rectangle(x + 10, y + 24, bar * Math.Clamp(LocalAi.Loaded / (float)LocalAi.Total, 0, 1), 2), Faded(Aqua));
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
            case LocalAi.Step.Idle:
                Raylib.DrawCircleV(P(8, 8), 5, Faded(Lit(Aqua)));
                break;
            default:
                Raylib.DrawRing(P(8, 8), 4.2f, 5.6f, 0, 360, 24, Faded(Lit(Dim)));
                break;
        }
    }

    /// <summary>The same state in words, for the hint above the button.</summary>
    static string AiStateText()
    {
        long total = LocalAi.Total;
        string what = LocalAi.State switch
        {
            LocalAi.Step.Loading => total > 0 ? L($"lädt herunter ({100 * LocalAi.Loaded / total} %)", $"downloading ({100 * LocalAi.Loaded / total} %)") : L("lädt herunter", "downloading"),
            LocalAi.Step.Checking => L("prüft die geladene Datei", "checking the downloaded file"),
            LocalAi.Step.Starting => L("das Modell wird geladen", "the model is being loaded"),
            LocalAi.Step.Writing => L("schreibt gerade", "writing right now"),
            LocalAi.Step.Idle => LocalAi.AtRest ? L("ruht, genug Texte liegen bereit", "resting, enough texts are ready") : L("bereit", "ready"),
            LocalAi.Step.Failed => L("es klappt gerade nicht", "it does not work right now"),
            LocalAi.Step.Missing => L("aus, das Modell ist noch nicht geladen", "off, the model is not downloaded yet"),
            _ => L("aus", "off"),
        };
        return L("Lokale KI: ", "Local AI: ") + what;
    }
}
