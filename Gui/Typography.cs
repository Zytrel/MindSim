// Sharp text.
// Raylib rasterizes fonts with stb_truetype, which has no hinting: the vertical strokes of a letter
// often land between two screen pixels and turn into two half-bright pixels. That looks blurry, even if
// the font is created at exactly the right size and drawn 1:1. That is why MindSim rasterizes the letters
// itself here with FreeType and hinting: strokes, baseline and x-height snap to whole pixels.
// Drawing happens without scaling and without filtering, every letter on whole screen pixels.
using System.Numerics;
using System.Runtime.InteropServices;
using FreeTypeSharp;
using Raylib_cs;
using static FreeTypeSharp.FT;

namespace MindSim;

unsafe sealed class GlyphSet
{
    readonly record struct Glyph(uint Index, Rectangle Source, int Left, int Top, int Advance, int LsbDelta, int RsbDelta);

    /// <summary>Contrast of the edge pixels. Light text on a dark background would otherwise look thin and washed out.</summary>
    const double Gamma = 1.45;

    static FT_LibraryRec_* library;
    static bool attempted;
    // FreeType keeps the current size inside the font, so only one thread works with it at a time.
    static readonly object gate = new();

    /// <summary>Set if FreeType could not be loaded. MindSim then draws with the softer raylib font.</summary>
    public static string? Error { get; private set; }
    static readonly Dictionary<string, nint> faces = new();

    public int Pixel { get; }
    readonly Texture2D atlas;
    readonly Dictionary<int, Glyph> glyphs;
    readonly Dictionary<long, int> kerningTable;
    readonly Glyph fallback;

    /// <summary>
    /// How far below the top of a line the middle of its letters lies, in pixels: halfway between the middle of
    /// the small letters and the middle of the capitals. A dot or a star in front of a text belongs there.
    /// </summary>
    public float Middle { get; }

    GlyphSet(int pixelSize, Texture2D atlas, Dictionary<int, Glyph> glyphs, Dictionary<long, int> kerningTable)
    {
        Pixel = pixelSize; this.atlas = atlas; this.glyphs = glyphs; this.kerningTable = kerningTable;
        Middle = pixelSize * .56f;
        if (glyphs.TryGetValue('x', out var small) && glyphs.TryGetValue('H', out var capital))
        {
            float foot = small.Top + small.Source.Height;
            Middle = foot - (small.Source.Height + (foot - capital.Top)) / 4;
        }
        glyphs.TryGetValue('?', out fallback);
    }

    static bool Ready()
    {
        if (attempted) return library != null;
        attempted = true;
        try
        {
            FT_LibraryRec_* lib;
            if (FT_Init_FreeType(&lib) == FT_Error.FT_Err_Ok) library = lib;
            else Error = "FreeType ließ sich nicht starten";
        }
        catch (Exception)
        {
            library = null;
            Error = "freetype.dll ließ sich nicht laden (fehlt eventuell die Microsoft Visual C++ Laufzeit?)";
        }
        return library != null;
    }

    static FT_FaceRec_* FaceFor(string path)
    {
        if (faces.TryGetValue(path, out var g)) return (FT_FaceRec_*)g;
        FT_FaceRec_* face = null;
        var name = Marshal.StringToHGlobalAnsi(path);
        try { if (FT_New_Face(library, (byte*)name, 0, &face) != FT_Error.FT_Err_Ok) face = null; }
        finally { Marshal.FreeHGlobal(name); }
        faces[path] = (nint)face;
        return face;
    }

    /// <summary>
    /// Creates the letters for exactly one pixel size. "pixel" is, as in raylib, the distance from the
    /// ascender to the descender, so that the sizes match the previous ones. Returns null if FreeType is missing.
    /// </summary>
    public static GlyphSet? Load(string path, int pixelSize, IReadOnlyList<int> codepoints)
    {
        try
        {
            Letters? letters;
            lock (gate)
            {
                // Only the interface's own set of letters is prepared ahead; any other set is made on the spot.
                bool prepared = ReferenceEquals(aheadLetters, codepoints);
                if (!prepared || !ahead.Remove((path, pixelSize), out letters)) letters = Rasterize(path, pixelSize, codepoints);
                if (prepared) aheadDone.Add((path, pixelSize));
            }
            return letters == null ? null : Finish(letters);
        }
        catch (Exception e) { Error ??= e.Message; return null; }
    }

    /// <summary>The letters of one size, rasterized and packed, not yet with the graphics card.</summary>
    sealed record Letters(int Pixel, IReadOnlyList<int> Codepoints, int Width, int Height, byte[] Opacity, Dictionary<int, Glyph> Glyphs, Dictionary<long, int> Kerning);

    // ---- sizes prepared ahead
    // A view that shows a text size for the first time used to rasterize its letters in that very picture: a few
    // milliseconds per size, and the first picture of the world brings nine sizes along (measured as a hitch of
    // 85 ms). So the sizes the interface can ask for are rasterized by a quiet thread right after the start,
    // while the supernova plays; what is left for the picture is handing the finished letters to the graphics card.
    static readonly Dictionary<(string, int), Letters> ahead = new();
    static readonly HashSet<(string, int)> aheadDone = new();
    static IReadOnlyList<int>? aheadLetters;
    static int aheadRun;

    /// <summary>
    /// Rasterizes these sizes in the background, in this order. A new call replaces what an earlier one still had
    /// to do (the interface got another scale) and lets go of the sizes that were prepared for it and never asked for.
    /// </summary>
    public static void PrepareAhead(string path, IReadOnlyList<int> pixelSizes, IReadOnlyList<int> codepoints)
    {
        int run;
        lock (gate)
        {
            run = ++aheadRun;
            if (!ReferenceEquals(aheadLetters, codepoints)) { ahead.Clear(); aheadDone.Clear(); aheadLetters = codepoints; }
            foreach (var key in ahead.Keys.Where(k => k.Item1 != path || !pixelSizes.Contains(k.Item2)).ToList()) ahead.Remove(key);
        }
        var thread = new Thread(() =>
        {
            foreach (int pixel in pixelSizes)
                lock (gate)
                {
                    if (run != aheadRun) return;
                    if (aheadDone.Contains((path, pixel)) || ahead.ContainsKey((path, pixel))) continue;
                    try { if (Rasterize(path, pixel, codepoints) is { } letters) ahead[(path, pixel)] = letters; else return; }
                    catch (Exception) { return; }   // the picture will find out by itself and say so
                }
        }) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "text sizes" };
        thread.Start();
    }

    /// <summary>For the self-test: waits until nothing is left to prepare (at most the given time).</summary>
    public static bool AheadReady(string path, IReadOnlyList<int> pixelSizes, int milliseconds)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (true)
        {
            lock (gate) if (pixelSizes.All(p => aheadDone.Contains((path, p)) || ahead.ContainsKey((path, p)))) return true;
            if (clock.ElapsedMilliseconds > milliseconds) return false;
            Thread.Sleep(5);
        }
    }

    /// <summary>The work that needs no graphics card: all letters of one size, packed into one picture. Call with the gate held.</summary>
    static Letters? Rasterize(string path, int pixelSize, IReadOnlyList<int> codepoints)
    {
        if (!Ready()) return null;
        var face = FaceFor(path);
        if (face == null) return null;

        double units = face->units_per_EM;
        double height = face->ascender - face->descender;
        if (units <= 0 || height <= 0) return null;
        double em = pixelSize * units / height;
        if (FT_Set_Char_Size(face, 0, (nint)Math.Round(em * 64), 72, 72) != FT_Error.FT_Err_Ok) return null;
        int baseline = (int)Math.Round(face->ascender * em / units);

        // First rasterize all letters, then pack them into an atlas.
        var images = new List<(int Codepoint, uint Index, int W, int H, byte[] Data, int Left, int Top, int Advance, int Lsb, int Rsb)>();
        foreach (int z in codepoints)
        {
            uint index = FT_Get_Char_Index(face, (nuint)z);
            if (index == 0) continue;
            // Normal hinting with the auto-hinter: aligns horizontal and vertical strokes to the pixel grid.
            if (FT_Load_Glyph(face, index, FT_LOAD.FT_LOAD_FORCE_AUTOHINT) != FT_Error.FT_Err_Ok) continue;
            var slot = face->glyph;
            if (FT_Render_Glyph(slot, FT_Render_Mode_.FT_RENDER_MODE_NORMAL) != FT_Error.FT_Err_Ok) continue;
            var bm = slot->bitmap;
            int w = (int)bm.width, h = (int)bm.rows;
            var data = new byte[w * h];
            if (bm.pixel_mode == FT_Pixel_Mode_.FT_PIXEL_MODE_GRAY)
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                        data[y * w + x] = Contrast[bm.buffer[y * bm.pitch + x]];
            else if (bm.pixel_mode == FT_Pixel_Mode_.FT_PIXEL_MODE_MONO)
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                        data[y * w + x] = (byte)((bm.buffer[y * bm.pitch + x / 8] >> (7 - x % 8) & 1) * 255);
            int advance = (int)((slot->advance.x + 32) >> 6);
            images.Add((z, index, w, h, data, slot->bitmap_left, baseline - slot->bitmap_top, advance, (int)slot->lsb_delta, (int)slot->rsb_delta));
        }
        if (images.Count == 0) return null;

        const int atlasWidth = 512, gap = 1;
        int px = gap, py = gap, rowHeight = 0;
        var places = new (int X, int Y)[images.Count];
        for (int k = 0; k < images.Count; k++)
        {
            var b = images[k];
            if (px + b.W + gap > atlasWidth) { px = gap; py += rowHeight + gap; rowHeight = 0; }
            places[k] = (px, py);
            px += b.W + gap;
            rowHeight = Math.Max(rowHeight, b.H);
        }
        int atlasHeight = py + rowHeight + gap;

        var opacity = new byte[atlasWidth * atlasHeight];
        var glyphs = new Dictionary<int, Glyph>();
        for (int k = 0; k < images.Count; k++)
        {
            var b = images[k];
            for (int y = 0; y < b.H; y++)
                b.Data.AsSpan(y * b.W, b.W).CopyTo(opacity.AsSpan((places[k].Y + y) * atlasWidth + places[k].X));
            glyphs[b.Codepoint] = new Glyph(b.Index, new Rectangle(places[k].X, places[k].Y, b.W, b.H), b.Left, b.Top, b.Advance, b.Lsb, b.Rsb);
        }

        // Kerning, e.g. for "Te" or "Wa", already rounded to whole pixels. Only the pairs the font moves at all are asked.
        var kerning = new Dictionary<long, int>();
        foreach (var (l, r, li, ri) in KernedPairs(path, face, codepoints))
        {
            FT_Vector_ v;
            if (FT_Get_Kerning(face, li, ri, FT_Kerning_Mode_.FT_KERNING_DEFAULT, &v) == FT_Error.FT_Err_Ok && v.x != 0)
                kerning[((long)l << 32) | (uint)r] = (int)(v.x >> 6);
        }
        return new Letters(pixelSize, codepoints, atlasWidth, atlasHeight, opacity, glyphs, kerning);
    }

    static readonly byte[] Contrast = Enumerable.Range(0, 256).Select(k => (byte)Math.Round(255 * Math.Pow(k / 255.0, 1 / Gamma))).ToArray();

    /// <summary>Hands the letters to the graphics card (on the thread that draws).</summary>
    static GlyphSet Finish(Letters letters)
    {
        // White with opacity per pixel, so that the color stays free when drawing.
        int count = letters.Width * letters.Height;
        byte* pixel4 = (byte*)Raylib.MemAlloc((uint)(count * 4));
        for (int k = 0; k < count; k++)
        {
            byte* p = pixel4 + 4 * k;
            p[0] = p[1] = p[2] = 255;
            p[3] = letters.Opacity[k];
        }
        var image = new Image { Data = pixel4, Width = letters.Width, Height = letters.Height, Mipmaps = 1, Format = PixelFormat.UncompressedR8G8B8A8 };
        var texture = Raylib.LoadTextureFromImage(image);
        Raylib.UnloadImage(image);
        Raylib.SetTextureFilter(texture, TextureFilter.Point);
        Raylib.SetTextureWrap(texture, TextureWrap.Clamp);
        return new GlyphSet(letters.Pixel, texture, letters.Glyphs, letters.Kerning);
    }

    static readonly Dictionary<(string, IReadOnlyList<int>), (int, int, uint, uint)[]> kerned = new();

    /// <summary>
    /// The pairs of letters the font moves closer or apart, found once per font and set of letters. Asking every
    /// pair for every text size took about four fifths of the time a new size needs, and that showed as a hitch
    /// whenever a view brought a size along that had not been drawn yet.
    /// </summary>
    static (int Left, int Right, uint LeftIndex, uint RightIndex)[] KernedPairs(string path, FT_FaceRec_* face, IReadOnlyList<int> codepoints)
    {
        if (kerned.TryGetValue((path, codepoints), out var known)) return known;
        var pairs = new List<(int, int, uint, uint)>();
        if (((long)face->face_flags & (long)FT_FACE_FLAG.FT_FACE_FLAG_KERNING) != 0)
            foreach (int l in codepoints)
            {
                uint li = FT_Get_Char_Index(face, (nuint)l);
                if (li == 0) continue;
                foreach (int r in codepoints)
                {
                    uint ri = FT_Get_Char_Index(face, (nuint)r);
                    FT_Vector_ v;
                    if (ri != 0 && FT_Get_Kerning(face, li, ri, FT_Kerning_Mode_.FT_KERNING_UNSCALED, &v) == FT_Error.FT_Err_Ok && v.x != 0)
                        pairs.Add((l, r, li, ri));
                }
            }
        return kerned[(path, codepoints)] = pairs.ToArray();
    }

    Glyph Lookup(int z) => glyphs.TryGetValue(z, out var g) ? g : fallback;

    // Identical kerning and hinting for full lines and individually animated letters.
    int Adjustment(int before, int beforeRsb, int z, Glyph g)
    {
        if (before < 0) return 0;
        kerningTable.TryGetValue(((long)before << 32) | (uint)z, out var k);
        int delta = beforeRsb - g.LsbDelta;
        return k + (delta > 32 ? -1 : delta < -31 ? 1 : 0);
    }

    /// <summary>Draws the text with its top left corner on the screen pixel (x, y).</summary>
    public void Draw(string s, int x, int y, Color color)
    {
        int pen = x, before = -1, beforeRsb = 0;
        foreach (var r in s.EnumerateRunes())
        {
            int z = r.Value;
            var g = Lookup(z);
            pen += Adjustment(before, beforeRsb, z, g);
            if (g.Source.Width > 0)
                Raylib.DrawTexturePro(atlas, g.Source, new Rectangle(pen + g.Left, y + g.Top, g.Source.Width, g.Source.Height), Vector2.Zero, 0, color);
            pen += g.Advance;
            before = z; beforeRsb = g.RsbDelta;
        }
    }

    /// <summary>Width of the text in screen pixels, exactly as Draw sets it.</summary>
    public int Width(string s, Span<int> origins = default)
    {
        int pen = 0, index = 0, before = -1, beforeRsb = 0;
        foreach (var r in s.EnumerateRunes())
        {
            int z = r.Value;
            var g = Lookup(z);
            pen += Adjustment(before, beforeRsb, z, g);
            if (!origins.IsEmpty) origins[index++] = pen;
            pen += g.Advance;
            before = z; beforeRsb = g.RsbDelta;
        }
        return pen;
    }
}
