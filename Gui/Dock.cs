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
        // The local AI only exists here, so its icon (a pen that writes) is not in the shared file.
        icons["bAi"] = new[] { new[] { 2.5f,13.5f, 3.6f,9.8f, 10.8f,2.6f, 13.4f,5.2f, 6.2f,12.4f, 2.5f,13.5f }, new[] { 9.2f,4.2f, 11.8f,6.8f }, new[] { 8.5f,13.5f, 13.5f,13.5f } };
        return icons;
    }

    bool DockButton(string id, float x, float y, float width, string label, bool active = false)
    {
        var box = new Rectangle(x, y, width, 28);
        uiAreasNew.Add(box);
        bool over = Raylib.CheckCollisionPointRec(Mouse, box);
        if (over) pointerHand = true;
        bool down = over && UiPress && Raylib.IsMouseButtonDown(MouseButton.Left) && Raylib.CheckCollisionPointRec(pressStart, box);
        float hover = Hover(id, over);
        bool setting = id is "bHelp" or "bLang" or "bFontMinus" or "bFontPlus" or "bAi";
        bool primary = id is "bNew" or "bMine" or "bOverview";
        var accent = primary ? Aqua : id == "bMemory" ? Gold : new Color(166,192,233,255);
        var bg = setting ? new Color(14,26,45,255) : primary ? new Color(19,43,62,255) : new Color(20,32,55,255);
        var edge = primary ? new Color(49,87,108,255) : new Color(48,66,95,255);
        if (active) { bg = new Color(21,67,81,255); edge = Aqua; }
        float lit = down ? 1 : hover;
        Raylib.DrawRectangleRounded(box,.63f,8,Faded(Mix(bg, new Color(42,78,101,255),lit)));
        if (!setting || lit > 0 || active)
            Raylib.DrawRectangleRoundedLinesEx(box,.63f,8,1,Faded(Alpha(Mix(edge,accent,lit),setting && !active ? lit : 1)));
        float size = primary ? 14.5f : 14;
        dockIcons.TryGetValue(id,out var paths);
        if (paths != null && TextWidth(label,size)+26 > width) size = 13;
        float gap = paths != null && TextWidth(label,size)+24 <= width ? 19 : 0;
        float left = x + (width - TextWidth(label,size) - gap)/2, mid = y + 14 + (down ? 1 : 0);
        if (gap > 0)
        {
            var ink = Faded(Mix(accent,Color.White,hover*.66f));
            foreach (var line in paths!)
            {
                Vector2 Point(int j) => new(left + line[j]*.88f,mid + (line[j+1]-8)*.88f);
                for (int j=2;j<line.Length;j+=2) Raylib.DrawLineEx(Point(j-2),Point(j),1.25f,ink);
            }
        }
        Text(label,left+gap,mid-size*.625f,size,active ? Aqua : Mix(setting ? new Color(190,205,228,255) : Ivory,Color.White,hover));
        if (!Clicked(box)) return false;
        audio.Play(Sfx.Click);
        return true;
    }
}
