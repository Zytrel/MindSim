// The help: a window with chapters, and in every chapter one card for each thing that can be seen, with a small
// moving picture beside its words. The words are in web/help.json, shared with the web version; the pictures are in
// HelpPictures.cs. Only the cards inside the window are drawn. A card is there once what it explains has happened in this
// world (see HelpSeen.cs); how to use the app is explained from the start. A click beside the window or on the cross closes it.
using System.Numerics;
using System.Text.Json;
using Raylib_cs;

namespace MindSim;

partial class View
{
    /// <param name="After">What has to have happened first (see Book.Explains); null: the card is always there.</param>
    internal sealed record HelpCard(string Id, Txt Title, Txt Text, string? After);
    internal static readonly (Txt Title, HelpCard[] Cards)[] helpChapters = LoadHelp();
    static (Txt, HelpCard[])[] LoadHelp()
    {
        static Txt Both(JsonElement e) { var parts = e.GetString()!.Split('~', 2); return new Txt(parts[0], parts[^1]); }
        using var stream = typeof(View).Assembly.GetManifestResourceStream("help.json")!;
        using var json = JsonDocument.Parse(stream);
        return json.RootElement.GetProperty("chapters").EnumerateArray().Select(c => (Both(c.GetProperty("title")),
            c.GetProperty("cards").EnumerateArray().Select(k => new HelpCard(k.GetProperty("id").GetString()!,
                Both(k.GetProperty("title")), Both(k.GetProperty("text")), k.TryGetProperty("after", out var after) ? after.GetString() : null)).ToArray())).ToArray();
    }

    int helpChapter;
    float helpScroll, helpGoal, helpGrab, helpTurned;
    bool helpDragging, helpPress;
    HelpArt? helpArt;
    (HelpCard[]? Cards, bool English, float Ui, float Width) helpKey;
    (List<string> Title, List<string> Lines)[]? helpWords;

    void ShowHelpChapter(int k)
    {
        helpChapter = Math.Clamp(k, 0, helpChapters.Length - 1);
        helpScroll = helpGoal = 0;
        helpTurned = viewTime;
        GatherHelp();
    }

    void DrawHelp(int viewWidth)
    {
        const float PictureWidth = HelpArt.Width, PictureHeight = HelpArt.Height, Pad = 22, Gap2 = 14, Inside = 9;
        helpArt ??= new HelpArt(this);
        if (helpBook != book) GatherHelp();   // opened, or another world has come
        float w = MathF.Min(1080, viewWidth - 2 * Margin), h = MathF.Min(740, LogicalHeight - 2 * Margin);
        float hx = (viewWidth - w) / 2, hy = (LogicalHeight - h) / 2;
        var window = new Rectangle(hx, hy, w, h);
        Raylib.DrawRectangle(0, 0, LogicalWidth, LogicalHeight, Alpha(Ink, .4f * drawFade));
        Panel(hx, hy, w, h, HelpSeeThrough);
        // A press that began before the help was open (the click on its button) must not close it.
        if (Raylib.IsMouseButtonPressed(MouseButton.Left)) helpPress = !inputOff;

        Text(L("So geht's", "How it works"), hx + Pad, hy + 16, 22, Ivory);
        if (RoundButton(hx + w - 34, hy + 32, Glyph.Close, L("Schließen", "Close"), true, 34)) help = false;

        // The chapters, in as many rows as they need.
        float tx = hx + Pad, ty = hy + 54;
        for (int k = 0; k < helpChapters.Length; k++)
        {
            if (k != helpChapter && !helpChapters[k].Cards.Any(book.Explains)) continue;   // nothing of it has happened yet
            string name = helpChapters[k].Title;
            float bw = TextWidth(name, 15) + 26;
            if (tx + bw > hx + w - Pad && tx > hx + Pad) { tx = hx + Pad; ty += 36; }
            if (Button(tx, ty, bw, 28, name, k == helpChapter) && k != helpChapter) ShowHelpChapter(k);
            if (k != helpChapter && helpChapters[k].Cards.Any(book.HelpNew)) NewMark(tx + bw - 8, ty + 7);
            tx += bw + 8;
        }

        string? note = fontPath != null && GlyphSet.Error != null ? L($"Hinweis: Scharfe Schrift nicht verfügbar, {GlyphSet.Error}", $"Note: sharp font not available, {GlyphSet.Error}") : null;
        float top = ty + 42, bottom = hy + h - (note != null ? 60 : 38), visible = bottom - top;
        Text(L("Ein Klick neben das Fenster schließt die Hilfe.", "Click beside the window to close the help.") + (helpMore ? L(" Mehr erscheint hier, sobald es vorgekommen ist.", " More will appear here once it has happened.") : ""), hx + Pad, hy + h - 28, 14, Blue);
        if (note != null) Text(note, hx + Pad, hy + h - 50, 14, Gray);

        // The cards of the chapter in columns; the cards of a row are equally high.
        var cards = helpShown;
        float room = w - 2 * Pad - 12;
        int columns = room >= 2 * 420 + Gap2 ? 2 : 1;
        float cardWidth = (room - (columns - 1) * Gap2) / columns;
        bool beside = cardWidth >= PictureWidth + 180;   // in a very narrow window the words stand below the picture
        float textWidth = cardWidth - 2 * Inside - (beside ? PictureWidth + 14 : 0);
        // The words are only broken into lines again when something about them has changed.
        var key = ((HelpCard[]?)cards, Lang.English, ui, textWidth);
        if (helpWords == null || helpKey != key)
        {
            helpKey = key;
            helpWords = cards.Select(c => (Wrap(c.Title, 15, textWidth), Wrap(c.Text, 14, textWidth))).ToArray();
        }
        (List<string> Title, List<string> Lines)[] words = helpWords;
        float Tall(int k) => words[k].Title.Count * 20 + 3 + words[k].Lines.Count * 18;
        float Height(int k) => 2 * Inside + (beside ? MathF.Max(PictureHeight, Tall(k)) : PictureHeight + 8 + Tall(k));
        float RowHeight(int row) => columns == 2 && row * 2 + 1 < cards.Length ? MathF.Max(Height(row * 2), Height(row * 2 + 1)) : Height(row * columns);
        int rows = (cards.Length + columns - 1) / columns;
        float content = (rows - 1) * 10;
        for (int row = 0; row < rows; row++) content += RowHeight(row);
        float most = MathF.Max(0, content - visible);
        if (!inputOff && Raylib.CheckCollisionPointRec(Mouse, window)) helpGoal -= Raylib.GetMouseWheelMove() * 70;
        helpGoal = Math.Clamp(helpGoal, 0, most);
        helpScroll += (helpGoal - helpScroll) * (1 - MathF.Exp(-14 * MathF.Min(.1f, Raylib.GetFrameTime())));
        if (MathF.Abs(helpGoal - helpScroll) < .3f) helpScroll = helpGoal;
        helpScroll = Math.Clamp(helpScroll, 0, most);

        float outer = drawFade;
        drawFade = outer * Smooth(Math.Clamp((viewTime - helpTurned) / .35f, 0, 1));
        float cy = top - helpScroll;
        for (int row = 0; row < rows; row++)
        {
            float high = RowHeight(row);
            if (cy + high > top && cy < bottom)
                for (int k = row * columns; k < Math.Min(cards.Length, (row + 1) * columns); k++)
                {
                    float cx = hx + Pad + (k - row * columns) * (cardWidth + Gap2);
                    HelpScissor(hx, top, w, visible);
                    var box = new Rectangle(cx, cy, cardWidth, high);
                    float round = MathF.Min(1, 20 / high);
                    Raylib.DrawRectangleRounded(box, round, 6, Faded(new Color(17, 30, 52, 150)));
                    float px = cx + Inside + (beside ? 0 : (textWidth - PictureWidth) / 2), py = cy + Inside;
                    var picture = new Rectangle(px, py, PictureWidth, PictureHeight);
                    Raylib.DrawRectangleRounded(picture, .16f, 6, Faded(new Color(5, 9, 22, 235)));
                    float lx = cx + Inside + (beside ? PictureWidth + 14 : 0);
                    float ly = beside ? cy + MathF.Max(Inside, (high - Tall(k)) / 2) : py + PictureHeight + 8;
                    foreach (var line in words[k].Title) { Text(line, lx, ly, 15, Aqua); ly += 20; }
                    if (helpFresh.Contains(cards[k].Id)) NewMark(cx + cardWidth - 12, cy + 12);
                    ly += 3;
                    foreach (var line in words[k].Lines) { Text(line, lx, ly, 14, Ivory); ly += 18; }
                    Raylib.EndScissorMode();
                    // The picture is cut off at its own frame and at the edge of the list.
                    float from = MathF.Max(top, py + 1), to = MathF.Min(bottom, py + PictureHeight - 1);
                    if (to <= from) continue;
                    HelpScissor(px + 1, from, PictureWidth - 2, to - from);
                    helpArt.Draw(cards[k].Id, new Vector2(px + PictureWidth / 2, py + PictureHeight / 2), viewTime - helpTurned + .25f * k, drawFade);
                    Raylib.EndScissorMode();
                }
            cy += high + 10;
        }
        drawFade = outer;
        HelpScrollBar(new Rectangle(hx + w - Pad - 2, top + 2, 6, visible - 4), visible, content, most);

        if (inputOff || !help) return;
        // Closed by a click that began and ended beside the window.
        if (Raylib.IsMouseButtonReleased(MouseButton.Left) && helpPress && !helpDragging
            && !Raylib.CheckCollisionPointRec(pressStart, window) && !Raylib.CheckCollisionPointRec(Mouse, window)) help = false;
    }

    void HelpScissor(float x, float y, float w, float h)
    {
        int x0 = (int)MathF.Round(x * ui), y0 = (int)MathF.Round(y * ui);
        Raylib.BeginScissorMode(x0, y0, (int)MathF.Round((x + w) * ui) - x0, (int)MathF.Round((y + h) * ui) - y0);
    }

    void HelpScrollBar(Rectangle track, float visible, float content, float most)
    {
        if (most <= 0) { helpDragging = false; return; }
        float high = MathF.Max(28, track.Height * visible / content), travel = track.Height - high;
        var thumb = new Rectangle(track.X, track.Y + travel * helpScroll / most, track.Width, high);
        var grip = new Rectangle(track.X - 6, track.Y, track.Width + 12, track.Height);
        bool over = !inputOff && Raylib.CheckCollisionPointRec(Mouse, grip);
        if (over || helpDragging) pointerHand = true;
        if (over && Raylib.IsMouseButtonPressed(MouseButton.Left))
        {
            helpDragging = true;
            helpGrab = Raylib.CheckCollisionPointRec(Mouse, new Rectangle(grip.X, thumb.Y, grip.Width, high)) ? Mouse.Y - thumb.Y : high / 2;
        }
        if (helpDragging) helpGoal = helpScroll = Math.Clamp((Mouse.Y - helpGrab - track.Y) / travel * most, 0, most);
        thumb.Y = track.Y + travel * helpScroll / most;
        Raylib.DrawRectangleRounded(track, 1, 4, Faded(new Color(40, 42, 64, 255)));
        Raylib.DrawRectangleRounded(thumb, 1, 4, Faded(helpDragging ? new Color(170, 190, 255, 255) : over ? new Color(140, 160, 230, 255) : new Color(95, 110, 175, 255)));
        if (!Raylib.IsMouseButtonDown(MouseButton.Left)) helpDragging = false;
    }

    /// <summary>The strokes of a symbol from the dreams, for the pictures of the help.</summary>
    internal static int[][] HelpStrokes(string name) => motifs[name].Paths;

    internal static float HelpHash(int a, int b) => Hash(a, b);

    /// <summary>A word in the middle of a picture of the help: (x, y) is the middle of its letters.</summary>
    internal void HelpWord(string s, float x, float y, float size, Color c) => Text(s, x - TextWidth(s, size) / 2, y - Midline(0, size), size, c);
}

/// <summary>The drawing tools the pictures of the help are made with (the same as in web/js/helpview.js): lengths in
/// logical pixels from the middle of the picture, and the strength of everything as the last number.</summary>
sealed partial class HelpArt
{
    public const float Width = 156, Height = 92;
    readonly View view;
    Vector2 middle;
    float strength;
    static ShapeBatch? gathered;
    static ShapeBatch shapes => gathered ??= new ShapeBatch(12288);

    public HelpArt(View view) => this.view = view;

    public void Draw(string id, Vector2 at, float t, float a)
    {
        if (a <= .004f) return;
        middle = at; strength = a;
        Picture(id, t);
        shapes.Draw();
    }

    static readonly Color Ivory = new(235, 235, 245, 255), Gray = new(140, 148, 180, 255), White = new(255, 255, 255, 255), Aqua = new(112, 225, 222, 255), Blue = new(140, 210, 255, 255),
        Gold = new(255, 225, 190, 255), Good = new(255, 205, 90, 255), Bad = new(255, 105, 105, 255), Neutral = new(150, 150, 175, 255), Warm = new(255, 200, 140, 255), Core1 = new(255, 245, 225, 255),
        Violet = new(200, 150, 255, 255), Lilac = new(196, 160, 255, 255), Wave = new(80, 240, 255, 255), Wing = new(176, 236, 196, 255), Night0 = new(9, 16, 30, 255), NightBlue = new(150, 165, 255, 255),
        Morning = new(250, 214, 130, 255), Dreamy = new(190, 180, 255, 255), Paper = new(190, 232, 236, 255), Slate = new(70, 90, 140, 255), Blue0 = new(0, 90, 200, 255),
        Panel0 = new(16, 29, 52, 255), Edge0 = new(62, 88, 124, 255), Button0 = new(20, 34, 56, 255), Button1 = new(42, 78, 101, 255);

    Color Ink(Color c, float a) => new(c.R, c.G, c.B, (byte)Math.Clamp(a * strength * 255, 0, 255));
    static bool Seen(Color c) => c.A > 0;

    /// <summary>A disc.</summary>
    void D(float x, float y, float r, Color c, float a) { c = Ink(c, a); if (r > 0 && Seen(c)) shapes.Disc(middle + new Vector2(x, y), r, r < 4 ? 16 : r < 12 ? 24 : 48, c, c); }
    /// <summary>A soft glow, bright in the middle.</summary>
    void G(float x, float y, float r, Color c, float a)
    {
        var full = Ink(c, a * .5f);
        if (r <= 0 || !Seen(full)) return;
        var none = new Color(c.R, c.G, c.B, (byte)0);
        shapes.Disc(middle + new Vector2(x, y), r, 32, full, none);
        shapes.Disc(middle + new Vector2(x, y), r * .5f, 32, full, none);
    }
    /// <summary>A ring of radius r and width w.</summary>
    void R(float x, float y, float r, float w, Color c, float a) => A(x, y, r, w, 0, 360, c, a);
    /// <summary>A part of a ring, from one angle to another (degrees, clockwise from the right).</summary>
    void A(float x, float y, float r, float w, float from, float to, Color c, float a)
    {
        c = Ink(c, a);
        if (r > .3f && to > from && Seen(c)) shapes.Ring(middle + new Vector2(x, y), MathF.Max(0, r - w / 2), r + w / 2, from, to, Math.Max(3, (int)((to - from) / 360 * (r < 10 ? 24 : 56))), c);
    }
    /// <summary>A line.</summary>
    void L(float x0, float y0, float x1, float y1, float w, Color c, float a) { c = Ink(c, a); if (Seen(c)) shapes.Line(middle + new Vector2(x0, y0), middle + new Vector2(x1, y1), w, c); }
    /// <summary>A filled triangle, whichever way round its corners are given.</summary>
    void V(float x0, float y0, float x1, float y1, float x2, float y2, Color c, float a)
    {
        c = Ink(c, a);
        if (!Seen(c)) return;
        shapes.Triangle(middle + new Vector2(x0, y0), middle + new Vector2(x1, y1), middle + new Vector2(x2, y2), c, c, c);
    }
    /// <summary>A filled rectangle with round corners.</summary>
    void Q(float x, float y, float w, float h, float r, Color c, float a)
    {
        c = Ink(c, a);
        if (w <= 0 || h <= 0 || !Seen(c)) return;
        shapes.Box(middle + new Vector2(x, y), w, h, r < .8f ? 0 : r, c);
    }
    /// <summary>The outline of a rectangle with round corners.</summary>
    void O(float x, float y, float w, float h, float r, Color c, float a) { c = Ink(c, a); if (w > 0 && h > 0 && Seen(c)) shapes.Outline(middle + new Vector2(x, y), w, h, r, c); }
    /// <summary>The outline of an ellipse, turned by some degrees.</summary>
    void Oval(float x, float y, float rx, float ry, float turn, float w, Color c, float a)
    {
        c = Ink(c, a);
        if (!Seen(c)) return;
        float cos = MathF.Cos(turn * MathF.PI / 180), sin = MathF.Sin(turn * MathF.PI / 180);
        Vector2 On(int k) { float at = k * MathF.Tau / 48, px = MathF.Cos(at) * rx, py = MathF.Sin(at) * ry; return middle + new Vector2(x + px * cos - py * sin, y + px * sin + py * cos); }
        for (int k = 0; k < 48; k++) shapes.Line(On(k), On(k + 1), w, c);
    }
    /// <summary>A word, (x, y) is its middle.</summary>
    void W(string s, float x, float y, float size, Color c, float a) { if (a <= .004f) return; shapes.Draw(); view.HelpWord(s, middle.X + x, middle.Y + y, size, new Color(c.R, c.G, c.B, (byte)Math.Clamp(a * 255, 0, 255))); }

    /// <summary>Is there a touch screen instead of a mouse? Only in the web version.</summary>
    static bool Touch() => false;
    static string X(string de, string en) => Lang.English ? en : de;
    static string Whole(float x) => ((int)x).ToString();
    static Color H(float hue, float sat, float val) => Raylib.ColorFromHSV((hue % 360 + 360) % 360, sat, val);
    static Color Mix(Color a, Color b, float v)
    {
        v = Math.Clamp(v, 0, 1);
        return new((byte)(a.R + (b.R - a.R) * v), (byte)(a.G + (b.G - a.G) * v), (byte)(a.B + (b.B - a.B) * v), (byte)255);
    }
    /// <summary>A number between 0 and 1 that is always the same for the same two numbers.</summary>
    static float N(int a, int b) => View.HelpHash(a, b);

    static int Strokes(string name) => View.HelpStrokes(name).Length;
    static int Corners(string name, int stroke) => View.HelpStrokes(name)[stroke].Length / 2;
    static float At(string name, int stroke, int corner, int axis) => View.HelpStrokes(name)[stroke][corner * 2 + axis];
}
