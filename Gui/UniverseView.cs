using System.Numerics;
using System.Text.Json;
using Raylib_cs;

namespace MindSim;

// The personal universe on the screen (see Universe.cs): the sky behind the world is painted from the history of the
// Mind, the fifth part of the book shows the whole of it, and two keys there save it as a large picture or as a
// moving background.
partial class View
{
    Shader skyShader;
    Texture2D skyQuad;
    int skyLayer;
    string skySource = "";

    Universe universe = Universe.Plain;
    Book? skyBook;
    RenderTexture2D skyNext;     // the sky that is coming: painted strip by strip from skyRow on (−1: none), then it takes over as skyTurn goes from 0 to 1
    int skyRow = -1;
    float skyTurn;
    const int SkyStrips = 12;
    const float SkyTurnTime = 6;
    long skyLives = -1;
    int skyFound = -1;
    int universeSave;            // a key of the book was pressed: 1 the picture, 2 the moving background (done before the next frame is drawn)
    string? universeSaved;       // where the last one was saved, or why not
    bool universeFailed;
    RenderTexture2D skyBookPicture;   // the whole sky at full strength, for the part of the book
    Universe? skyBookShows;
    bool universeLarge;               // the picture of the book fills the window
    double universeSavedAt = -99;

    /// <summary>
    /// Once a frame, before anything is drawn. The sky follows the book: it is painted again when the book is another
    /// one, when a discovery has been made, and from time to time as lives come home (ever more rarely, as every
    /// single life changes less).
    /// </summary>
    void TendSky()
    {
        if (skyShader.Id == 0 || sky.Id == 0) return;
        if (book != skyBook || book.Found.Count != skyFound || book.Lives < skyLives || book.Lives - skyLives >= 5 + skyLives / 50)
        {
            // Another book has another sky at once. Otherwise the sky changes the way a sky does: the new picture is
            // painted aside, a strip per frame (a whole picture at once can cost a frame), and then slowly takes over.
            bool atOnce = book != skyBook || skyNext.Id == 0 || !keepsWorld;   // a picture for checking shows the sky as it is
            if (atOnce || skyRow < 0 && skyTurn <= 0)
            {
                (skyBook, skyLives, skyFound) = (book, book.Lives, book.Found.Count);
                universe = book.OwnSky();
                if (atOnce) { PaintSky(sky, universe, strength: UniverseLook.Behind); (skyRow, skyTurn) = (-1, 0); }
                else skyRow = 0;
            }
        }
        if (skyRow >= 0)
        {
            int to = Math.Min(sky.Texture.Height, skyRow + sky.Texture.Height / SkyStrips);
            PaintSky(skyNext, universe, skyRow, to, UniverseLook.Behind);
            skyRow = to < sky.Texture.Height ? to : -1;
            if (skyRow < 0) skyTurn = 1e-4f;
        }
        else if (skyTurn > 0 && (skyTurn += Raylib.GetFrameTime() / SkyTurnTime) >= 1)
        {
            (sky, skyNext) = (skyNext, sky);
            skyTurn = 0;
        }
        if (bookOpen && bookPart == 4 && !ReferenceEquals(skyBookShows, universe) && skyRow < 0 && skyTurn <= 0) PaintBookSky();
        if (universeSave != 0)
        {
            int what = universeSave;
            universeSave = 0;
            try { universeSaved = what == 1 ? SaveUniversePicture() : SaveUniverseBackground(); universeFailed = false; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException)
            {
                universeSaved = L("Das ließ sich nicht speichern: ", "This could not be saved: ") + e.Message; universeFailed = true;
            }
            universeSavedAt = Raylib.GetTime();
        }
    }

    /// <summary>Paints a sky into a picture of any size: the nebula by the shared shader, then the stars of the discoveries.</summary>
    void PaintSky(RenderTexture2D target, Universe u, int fromRow = 0, int toRow = -1, float strength = 1)
    {
        int w = target.Texture.Width, h = target.Texture.Height;
        if (toRow < 0) toRow = h;
        void Value<T>(string name, T value, ShaderUniformDataType type) where T : unmanaged
        {
            int at = Raylib.GetShaderLocation(skyShader, name);
            if (at >= 0) Raylib.SetShaderValue(skyShader, at, value, type);
        }
        var at = new Vector4[8];
        var tint = new Vector3[8];
        for (int k = 0; k < u.Clouds.Length && k < 8; k++)
        {
            var c = u.Clouds[k];
            (at[k], tint[k]) = (new(c.At.X, c.At.Y, c.Radius, c.Strength), c.Tint);
        }

        Raylib.BeginTextureMode(target);
        if (fromRow == 0) Raylib.ClearBackground(Color.Blank);
        Raylib.BeginShaderMode(skyShader);
        Raylib.SetShaderValue(skyShader, skyLayer, 0f, ShaderUniformDataType.Float);
        Value("depth", u.Depth, ShaderUniformDataType.Float);
        Value("tintA", u.TintA, ShaderUniformDataType.Vec3);
        Value("tintB", u.TintB, ShaderUniformDataType.Vec3);
        Value("tintC", u.TintC, ShaderUniformDataType.Vec3);
        Value("tilt", u.Tilt, ShaderUniformDataType.Float);
        Value("width", u.Width, ShaderUniformDataType.Float);
        Value("warm", u.Warm, ShaderUniformDataType.Float);
        if (Raylib.GetShaderLocation(skyShader, "cloudAt") is >= 0 and int clouds) Raylib.SetShaderValueV(skyShader, clouds, at, ShaderUniformDataType.Vec4, 8);
        if (Raylib.GetShaderLocation(skyShader, "cloudTint") is >= 0 and int tints) Raylib.SetShaderValueV(skyShader, tints, tint, ShaderUniformDataType.Vec3, 8);
        // The 2 x 2 quad stands for the whole picture, so a part of it paints just these rows of it.
        Raylib.DrawTexturePro(skyQuad, new Rectangle(0, 2f * fromRow / h, 2, 2f * (toRow - fromRow) / h), new Rectangle(0, fromRow, w, toRow - fromRow), Vector2.Zero, 0, Color.White);
        Raylib.EndShaderMode();
        if (toRow < h) { Raylib.EndTextureMode(); return; }
        DrawSkyThings(u, w, h, strength);
        Raylib.EndTextureMode();
    }

    /// <summary>The picture of the book: the sky behind the world with everything in it brought to full strength.</summary>
    void PaintBookSky()
    {
        if (skyBookPicture.Id == 0)
        {
            skyBookPicture = Raylib.LoadRenderTexture(sky.Texture.Width, sky.Texture.Height);
            Raylib.SetTextureFilter(skyBookPicture.Texture, TextureFilter.Bilinear);
        }
        if (skyBookPicture.Id == 0) return;
        int w = skyBookPicture.Texture.Width, h = skyBookPicture.Texture.Height;
        Raylib.BeginTextureMode(skyBookPicture);
        Raylib.ClearBackground(Color.Black);
        Raylib.DrawTexturePro(sky.Texture, new Rectangle(0, 0, sky.Texture.Width, -sky.Texture.Height), new Rectangle(0, 0, w, h), Vector2.Zero, 0, Color.White);
        DrawSkyThings(universe, w, h, 1 - UniverseLook.Behind, stars: false);
        Raylib.EndTextureMode();
        skyBookShows = universe;
    }

    /// <summary>What the history has put into the sky (UniverseDetails.cs), and the constellations of the discoveries.</summary>
    void DrawSkyThings(Universe u, int w, int h, float strength, bool stars = true)
    {

        // The constellations of the discoveries: quiet stars among the others, joined by lines one hardly sees.
        float k1 = w / 1920f;
        static Color Lit(Vector3 c, float a) => new((int)(c.X * 255), (int)(c.Y * 255), (int)(c.Z * 255), (int)(Math.Clamp(a, 0, 1) * 255));
        var dot = new Rectangle(0, 0, softDot.Width, softDot.Height);
        Raylib.BeginBlendMode(BlendMode.Additive);
        foreach (var t in u.Threads)
            Raylib.DrawLineEx(new Vector2(t.X1 * w, t.Y1 * h), new Vector2(t.X2 * w, t.Y2 * h), MathF.Max(1, 1.5f * k1), Lit(t.Tint, t.A * strength));
        foreach (var d in u.Dots)
            Raylib.DrawTexturePro(softDot, dot, new Rectangle(d.X * w - d.R * k1, d.Y * h - d.R * k1, d.R * k1 * 2, d.R * k1 * 2), Vector2.Zero, 0, Lit(d.Tint, d.A * strength));
        if (!stars) { Raylib.EndBlendMode(); return; }
        foreach (var (from, to) in u.Lines)
        {
            Vector2 a = u.Stars[from].At * new Vector2(w, h), b = u.Stars[to].At * new Vector2(w, h);
            if (Vector2.Distance(a, b) < 9 * k1) continue;
            var dir = Vector2.Normalize(b - a);
            Raylib.DrawLineEx(a + dir * 4 * k1, b - dir * 4 * k1, MathF.Max(1, k1), Lit(u.Stars[from].Tint, UniverseLook.Line * u.Shine));
        }
        foreach (var s in u.Stars)
        {
            var p = s.At * new Vector2(w, h);
            float glow = UniverseLook.Glow * s.Size * k1, core = UniverseLook.Core * s.Size * k1;
            Raylib.DrawTexturePro(softDot, new Rectangle(0, 0, softDot.Width, softDot.Height), new Rectangle(p.X - glow, p.Y - glow, glow * 2, glow * 2), Vector2.Zero, 0, Lit(s.Tint, UniverseLook.GlowLight * u.Shine));
            Raylib.DrawTexturePro(softDot, new Rectangle(0, 0, softDot.Width, softDot.Height), new Rectangle(p.X - core, p.Y - core, core * 2, core * 2), Vector2.Zero, 0, Lit(Vector3.Lerp(s.Tint, Vector3.One, .5f), UniverseLook.CoreLight * u.Shine));
        }
        Raylib.EndBlendMode();
    }

    /// <summary>Where the pictures of the universe are saved: the user's pictures, in a folder of MindSim.</summary>
    static string UniverseFolder()
    {
        string? home = Environment.GetEnvironmentVariable("MINDSIM_AI_HOME");
        string pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        if (pictures.Length == 0) pictures = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string folder = string.IsNullOrEmpty(home) ? Path.Combine(pictures, "MindSim") : Path.Combine(home, "universe");
        Directory.CreateDirectory(folder);
        return folder;
    }

    static string UniverseFile(string ending) => Path.Combine(UniverseFolder(), $"MindSim-Universe-{DateTime.Now:yyyy-MM-dd-HHmmss}.{ending}");

    /// <summary>Saves the sky as a large picture (3840 × 2160). Returns the file.</summary>
    unsafe string SaveUniversePicture()
    {
        var large = Raylib.LoadRenderTexture(3840, 2160);
        if (large.Id == 0) throw new NotSupportedException(L("Die Grafikkarte gibt kein so großes Bild her.", "The graphics card cannot make a picture this large."));
        PaintSky(large, universe);
        var image = Raylib.LoadImageFromTexture(large.Texture);
        Raylib.UnloadRenderTexture(large);
        Raylib.ImageFlipVertical(ref image);
        Raylib.ImageFormat(ref image, PixelFormat.UncompressedR8G8B8);
        // Through memory, so that a folder with any letters in its name works.
        int size = 0;
        using var type = new Utf8Buffer(".png");
        byte* data = (byte*)Raylib.ExportImageToMemory(image, type.AsPointer(), &size);
        Raylib.UnloadImage(image);
        if (data == null || size <= 0) throw new IOException(L("Das Bild ließ sich nicht erzeugen.", "The picture could not be made."));
        string file = UniverseFile("png");
        try { File.WriteAllBytes(file, new ReadOnlySpan<byte>(data, size).ToArray()); }
        finally { Raylib.MemFree(data); }
        return file;
    }

    /// <summary>
    /// Saves the sky as a moving background: one file that paints this sky by itself and lets it drift slowly, its
    /// stars twinkling. It opens in any browser; programs that show a web page as the desktop background take it as
    /// it is. Returns the file.
    /// </summary>
    string SaveUniverseBackground()
    {
        using var script = new StreamReader(typeof(View).Assembly.GetManifestResourceStream("wallpaper.js")!);
        string file = UniverseFile("html");
        File.WriteAllText(file, UniverseLook.Page(skySource, universe.Json(), script.ReadToEnd()));
        return file;
    }

    void DrawUniverse()
    {
        int w = LogicalWidth, h = LogicalHeight;
        const float Top = 92;
        var u = universe;
        var lines = new List<string>();
        if (u.Leading.Length == 2)
        {
            Txt a = Txt.Pair(UniverseLook.Names[u.Leading[0].Id]), b = Txt.Pair(UniverseLook.Names[u.Leading[1].Id]);
            lines.Add(L($"Die Farben des Nebels: Erlebnisse {a.De} und {b.De}. Davon haben die Leben dieses Geistes mehr nach Hause gebracht als üblich.",
                        $"The colours of the nebula: experiences {a.En} and {b.En}. The lives of this Mind have brought home more of them than is usual."));
        }
        else lines.Add(L("Die Farben des Nebels sind noch die des Anfangs. Sie kommen aus dem, was die Leben nach Hause bringen.",
                         "The colours of the nebula are still those of the beginning. They come from what the lives bring home."));
        lines.Add(u.Stars.Length > 0
            ? L("Die Sternbilder: die Entdeckungen dieses Geistes, so wie sie im Buch stehen.", "The constellations: the discoveries of this Mind, as they stand in the book.")
            : L("Die Sternbilder: Noch steht keines am Himmel. Jede Entdeckung wird ein Stern.", "The constellations: none stands in the sky yet. Every discovery becomes a star."));
        lines.Add(u.Clouds.Length > 0
            ? L($"Das Licht: Am stärksten leuchtet der Lebensweg „{u.Clouds[0].Path.De}“, dessen Leben auffallend {(u.Clouds[0].Bright ? "hell" : "schwer")} nach Hause kamen. Helle Wege leuchten warm, schwere tiefblau.",
                $"The light: the life path “{u.Clouds[0].Path.En}” shines strongest, its lives came home markedly {(u.Clouds[0].Bright ? "bright" : "hard")}. Bright paths shine warm, hard ones deep blue.")
            : L("Das Licht: Es folgt den Lebenswegen, sobald Leben nach Hause kommen.", "The light: it follows the life paths as soon as lives come home."));
        foreach (string line in UniverseLook.Things(u.Lived, u.Figures, u.Far, u.Worlds, u.Comets)) lines.Add(Txt.Pair(line).ToString()!);

        var whole = skyBookShows != null ? skyBookPicture.Texture : sky.Texture;
        var source = new Rectangle(0, 0, whole.Width, -whole.Height);
        if (universeLarge && sky.Id != 0)
        {
            // The whole window for the sky; a click brings the page back.
            float fit = MathF.Min(w / (float)whole.Width, (h - 98) / (float)whole.Height);
            var all = new Rectangle((w - whole.Width * fit) / 2, 90, whole.Width * fit, whole.Height * fit);
            Raylib.DrawTexturePro(whole, source, all, Vector2.Zero, 0, Faded(Color.White));
            if (Clicked(all)) universeLarge = false;
            return;
        }

        float size = w < 1100 ? 13 : 15, row = size * 1.45f;
        float below = lines.Count * row + 14 + 34 + 26;
        float high = MathF.Max(120, h - Top - 22 - below), wide = MathF.Min(w - 80, high * 16 / 9);
        high = wide * 9 / 16;
        var frame = new Rectangle((w - wide) / 2, Top, wide, high);
        if (sky.Id != 0)
        {
            Raylib.DrawTexturePro(whole, source, frame, Vector2.Zero, 0, Faded(Color.White));
            if (Clicked(frame)) universeLarge = true;
            Raylib.DrawRectangleLinesEx(new Rectangle(frame.X - 1, frame.Y - 1, frame.Width + 2, frame.Height + 2), 1, Faded(Alpha(Frame, .8f)));
        }
        float y = frame.Y + frame.Height + 14;
        foreach (string line in lines)
        {
            string t = Shorten(line, size, w - 60);
            Text(t, (w - TextWidth(t, size)) / 2, y, size, Gray);
            y += row;
        }
        string picture = L("Als Bild speichern", "Save as a picture"), moving = L("Als bewegten Hintergrund speichern", "Save as a moving background");
        float pw = TextWidth(picture, 15) + 34, mw = TextWidth(moving, 15) + 34, x = (w - pw - mw - 12) / 2;
        y += 6;
        if (Button(x, y, pw, 32, picture) && sky.Id != 0) universeSave = 1;
        if (Button(x + pw + 12, y, mw, 32, moving) && sky.Id != 0) universeSave = 2;
        float left = 9 - (float)(Raylib.GetTime() - universeSavedAt);
        if (universeSaved != null && left > 0)
        {
            string note = universeFailed ? universeSaved : L("Gespeichert: ", "Saved: ") + universeSaved;
            note = Shorten(note, 13, w - 60);
            Text(note, (w - TextWidth(note, 13)) / 2, y + 40, 13, Alpha(universeFailed ? Gray : Gold, Math.Clamp(left / 1.5f, 0, 1)));
        }
    }

    /// <summary>For the preview pictures "universe" (the part of the book) and "universe-sky" (the world before this sky).</summary>
    void PreviewUniverse(string focus)
    {
        if (Environment.GetEnvironmentVariable("MINDSIM_PREVIEW_BOOK") is { Length: > 0 } file && File.Exists(file))
        {
            book = Book.Open(file);
            if (scout != null) scout.Book = book;
        }
        selected = null;
        TendSky();
        if (focus == "universe-save")
        {
            // Both keys of the book, for checking what they save.
            Console.WriteLine("picture: " + SaveUniversePicture());
            Console.WriteLine("background: " + SaveUniverseBackground());
        }
        if (focus != "universe") return;
        ToggleBook();
        bookPart = 4;
        PaintBookSky();
        universeLarge = Environment.GetEnvironmentVariable("MINDSIM_PREVIEW_LARGE") == "1";
    }
}

/// <summary>How the stars of the discoveries are drawn into the sky, and the page of the moving background (the same in the web version).</summary>
static class UniverseLook
{
    /// <summary>How strong what the history puts into the sky stands behind the world, so that the realities stay in front.</summary>
    public const float Behind = .42f;

    /// <summary>What the picture shows beside its colours, clouds and constellations: only what there already is.</summary>
    public static IEnumerable<string> Things(int lived, int figures, int far, int worlds, int comets)
    {
        if (lived > 0) yield return "Die Galaxie: Jedes Leben, das nach Hause kam, ist ein Stern darin."
            + (figures > 0 ? " Die Figuren sind die Zeichnungen des Geistes, so sicher wie seine Hand heute ist." : "")
            + "~The galaxy: every life that came home is a star in it." + (figures > 0 ? " The figures are the Mind’s drawings, as sure as its hand is today." : "");
        var de = new List<string>();
        var en = new List<string>();
        if (far > 0) { de.Add("ferne Galaxien für die entdeckten Weiten"); en.Add("far galaxies for the expanses that have arisen"); }
        if (worlds > 0) { de.Add("Ringwelten für seltene Realitäten"); en.Add("ringed worlds for rare realities"); }
        if (comets > 0) { de.Add("Kometen für erfüllte Wünsche"); en.Add("comets for wishes that came true"); }
        if (de.Count > 0) yield return "Dazu " + string.Join(", ", de) + ".~And " + string.Join(", ", en) + ".";
    }

    public const float Line = .11f, Glow = 6.5f, GlowLight = .34f, Core = 2.1f, CoreLight = .95f;

    /// <summary>How the six kinds of experience are named in the sentence about the colours.</summary>
    public static readonly Dictionary<string, string> Names = new()
    {
        ["sky"] = "vom Himmel~of the sky", ["living"] = "vom Lebendigen~of living things", ["home"] = "vom Zuhause~of home",
        ["journeys"] = "vom Unterwegssein~of being on the way", ["people"] = "vom Miteinander~of togetherness", ["doing"] = "vom Tun~of making and doing",
    };

    /// <summary>The file of the moving background: the shader of the sky, this sky's values and the small script that paints and moves it.</summary>
    public static string Page(string shader, string universe, string script) =>
        "<!doctype html>\n<html><head><meta charset=\"utf-8\"><title>MindSim</title>"
        + "<style>html,body{margin:0;height:100%;background:#04050e;overflow:hidden}canvas{display:block;width:100vw;height:100vh}</style></head>"
        + "<body><canvas id=\"sky\"></canvas><script>\nconst SHADER = " + JsonSerializer.Serialize(shader).Replace("<", "\\u003c") + ";\nconst UNIVERSE = " + universe + ";\n"
        + script + "\n</script></body></html>\n";
}
