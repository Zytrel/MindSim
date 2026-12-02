// Scharfe Schrift.
// Raylib rastert Schriften mit stb_truetype, und das kennt kein Hinting: Die senkrechten Striche eines Buchstabens
// landen oft zwischen zwei Bildschirmpixeln und werden zu zwei halbhellen Pixeln. Das wirkt unscharf, auch wenn
// die Schrift in genau der richtigen Größe erzeugt und 1:1 gezeichnet wird. Darum rastert MindSim die Buchstaben
// hier selbst mit FreeType und Hinting: Striche, Grundlinie und x-Höhe rasten auf ganze Pixel ein.
// Gezeichnet wird ohne Skalierung und ohne Filter, jeder Buchstabe auf ganzen Bildschirmpixeln.
using System.Numerics;
using System.Runtime.InteropServices;
using FreeTypeSharp;
using Raylib_cs;
using static FreeTypeSharp.FT;

namespace MindSim;

unsafe sealed class Schriftsatz
{
    readonly record struct Glyphe(uint Index, Rectangle Quelle, int Links, int Oben, int Vorschub, int LsbDelta, int RsbDelta);

    /// <summary>Kontrast der Kantenpixel. Helle Schrift auf dunklem Grund wirkt sonst dünn und verwaschen.</summary>
    const double Gamma = 1.45;

    static FT_LibraryRec_* bibliothek;
    static bool versucht;

    /// <summary>Gesetzt, wenn FreeType nicht geladen werden konnte. Dann zeichnet MindSim mit der weicheren raylib-Schrift.</summary>
    public static string? Fehler { get; private set; }
    static readonly Dictionary<string, nint> gesichter = new();

    public int Pixel { get; }
    readonly Texture2D atlas;
    readonly Dictionary<int, Glyphe> glyphen;
    readonly Dictionary<long, int> unterschneidung;
    readonly Glyphe ersatz;

    Schriftsatz(int pixel, Texture2D atlas, Dictionary<int, Glyphe> glyphen, Dictionary<long, int> unterschneidung)
    {
        Pixel = pixel; this.atlas = atlas; this.glyphen = glyphen; this.unterschneidung = unterschneidung;
        glyphen.TryGetValue('?', out ersatz);
    }

    static bool Bereit()
    {
        if (versucht) return bibliothek != null;
        versucht = true;
        try
        {
            FT_LibraryRec_* lib;
            if (FT_Init_FreeType(&lib) == FT_Error.FT_Err_Ok) bibliothek = lib;
            else Fehler = "FreeType ließ sich nicht starten";
        }
        catch (Exception)
        {
            bibliothek = null;
            Fehler = "freetype.dll ließ sich nicht laden (fehlt eventuell die Microsoft Visual C++ Laufzeit?)";
        }
        return bibliothek != null;
    }

    static FT_FaceRec_* Gesicht(string pfad)
    {
        if (gesichter.TryGetValue(pfad, out var g)) return (FT_FaceRec_*)g;
        FT_FaceRec_* face = null;
        var name = Marshal.StringToHGlobalAnsi(pfad);
        try { if (FT_New_Face(bibliothek, (byte*)name, 0, &face) != FT_Error.FT_Err_Ok) face = null; }
        finally { Marshal.FreeHGlobal(name); }
        gesichter[pfad] = (nint)face;
        return face;
    }

    /// <summary>
    /// Erzeugt die Buchstaben für genau eine Pixelgröße. "pixel" ist wie bei raylib der Abstand von der
    /// Oberlänge bis zur Unterlänge, damit die Größen zu den bisherigen passen. Gibt null zurück, wenn FreeType fehlt.
    /// </summary>
    public static Schriftsatz? Lade(string pfad, int pixel, IReadOnlyList<int> zeichen)
    {
        try { return Erzeuge(pfad, pixel, zeichen); }
        catch (Exception e) { Fehler ??= e.Message; return null; }
    }

    static Schriftsatz? Erzeuge(string pfad, int pixel, IReadOnlyList<int> zeichen)
    {
        if (!Bereit()) return null;
        var face = Gesicht(pfad);
        if (face == null) return null;

        double einheiten = face->units_per_EM;
        double hoehe = face->ascender - face->descender;
        if (einheiten <= 0 || hoehe <= 0) return null;
        double em = pixel * einheiten / hoehe;
        if (FT_Set_Char_Size(face, 0, (nint)Math.Round(em * 64), 72, 72) != FT_Error.FT_Err_Ok) return null;
        int grundlinie = (int)Math.Round(face->ascender * em / einheiten);

        var lut = new byte[256];
        for (int k = 0; k < 256; k++) lut[k] = (byte)Math.Round(255 * Math.Pow(k / 255.0, 1 / Gamma));

        // Erst alle Buchstaben rastern, dann in einen Atlas packen.
        var bilder = new List<(int Zeichen, uint Index, int W, int H, byte[] Daten, int Links, int Oben, int Vorschub, int Lsb, int Rsb)>();
        foreach (int z in zeichen)
        {
            uint index = FT_Get_Char_Index(face, (nuint)z);
            if (index == 0) continue;
            // Normales Hinting mit dem Autohinter: richtet waagerechte und senkrechte Striche am Pixelraster aus.
            if (FT_Load_Glyph(face, index, FT_LOAD.FT_LOAD_FORCE_AUTOHINT) != FT_Error.FT_Err_Ok) continue;
            var slot = face->glyph;
            if (FT_Render_Glyph(slot, FT_Render_Mode_.FT_RENDER_MODE_NORMAL) != FT_Error.FT_Err_Ok) continue;
            var bm = slot->bitmap;
            int w = (int)bm.width, h = (int)bm.rows;
            var daten = new byte[w * h];
            if (bm.pixel_mode == FT_Pixel_Mode_.FT_PIXEL_MODE_GRAY)
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                        daten[y * w + x] = lut[bm.buffer[y * bm.pitch + x]];
            else if (bm.pixel_mode == FT_Pixel_Mode_.FT_PIXEL_MODE_MONO)
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                        daten[y * w + x] = (byte)((bm.buffer[y * bm.pitch + x / 8] >> (7 - x % 8) & 1) * 255);
            int vorschub = (int)((slot->advance.x + 32) >> 6);
            bilder.Add((z, index, w, h, daten, slot->bitmap_left, grundlinie - slot->bitmap_top, vorschub, (int)slot->lsb_delta, (int)slot->rsb_delta));
        }
        if (bilder.Count == 0) return null;

        const int breite = 512, abstand = 1;
        int px = abstand, py = abstand, zeile = 0;
        var orte = new (int X, int Y)[bilder.Count];
        for (int k = 0; k < bilder.Count; k++)
        {
            var b = bilder[k];
            if (px + b.W + abstand > breite) { px = abstand; py += zeile + abstand; zeile = 0; }
            orte[k] = (px, py);
            px += b.W + abstand;
            zeile = Math.Max(zeile, b.H);
        }
        int atlasHoehe = py + zeile + abstand;

        // Weiß mit Deckkraft je Pixel, damit die Farbe beim Zeichnen frei bleibt.
        int bytes = breite * atlasHoehe * 4;
        byte* pixel4 = (byte*)Raylib.MemAlloc((uint)bytes);
        new Span<byte>(pixel4, bytes).Clear();
        for (int k = 0; k < bilder.Count; k++)
        {
            var b = bilder[k];
            for (int y = 0; y < b.H; y++)
                for (int x = 0; x < b.W; x++)
                {
                    byte* p = pixel4 + ((orte[k].Y + y) * breite + orte[k].X + x) * 4;
                    p[0] = p[1] = p[2] = 255;
                    p[3] = b.Daten[y * b.W + x];
                }
        }
        var bild = new Image { Data = pixel4, Width = breite, Height = atlasHoehe, Mipmaps = 1, Format = PixelFormat.UncompressedR8G8B8A8 };
        var textur = Raylib.LoadTextureFromImage(bild);
        Raylib.UnloadImage(bild);
        Raylib.SetTextureFilter(textur, TextureFilter.Point);
        Raylib.SetTextureWrap(textur, TextureWrap.Clamp);

        var glyphen = new Dictionary<int, Glyphe>();
        for (int k = 0; k < bilder.Count; k++)
        {
            var b = bilder[k];
            glyphen[b.Zeichen] = new Glyphe(b.Index, new Rectangle(orte[k].X, orte[k].Y, b.W, b.H), b.Links, b.Oben, b.Vorschub, b.Lsb, b.Rsb);
        }

        // Unterschneidung (Kerning), etwa bei "Te" oder "Wa", schon auf ganze Pixel gerundet.
        var kerning = new Dictionary<long, int>();
        if (((long)face->face_flags & (long)FT_FACE_FLAG.FT_FACE_FLAG_KERNING) != 0)
            foreach (var l in glyphen)
                foreach (var r in glyphen)
                {
                    FT_Vector_ v;
                    if (FT_Get_Kerning(face, l.Value.Index, r.Value.Index, FT_Kerning_Mode_.FT_KERNING_DEFAULT, &v) == FT_Error.FT_Err_Ok && v.x != 0)
                        kerning[((long)l.Key << 32) | (uint)r.Key] = (int)(v.x >> 6);
                }

        return new Schriftsatz(pixel, textur, glyphen, kerning);
    }

    Glyphe Finde(int z) => glyphen.TryGetValue(z, out var g) ? g : ersatz;

    /// <summary>Zeichnet den Text mit der linken oberen Ecke auf dem Bildschirmpixel (x, y).</summary>
    public void Zeichne(string s, int x, int y, Color farbe)
    {
        int stift = x, vorher = -1, vorherRsb = 0;
        foreach (var r in s.EnumerateRunes())
        {
            int z = r.Value;
            var g = Finde(z);
            if (vorher >= 0)
            {
                if (unterschneidung.TryGetValue(((long)vorher << 32) | (uint)z, out var k)) stift += k;
                // Ausgleich für das Hinting, damit die Abstände zwischen den Buchstaben gleichmäßig bleiben.
                if (vorherRsb - g.LsbDelta > 32) stift--;
                else if (vorherRsb - g.LsbDelta < -31) stift++;
            }
            if (g.Quelle.Width > 0)
                Raylib.DrawTexturePro(atlas, g.Quelle, new Rectangle(stift + g.Links, y + g.Oben, g.Quelle.Width, g.Quelle.Height), Vector2.Zero, 0, farbe);
            stift += g.Vorschub;
            vorher = z; vorherRsb = g.RsbDelta;
        }
    }

    /// <summary>Breite des Texts in Bildschirmpixeln, genau so, wie Zeichne ihn setzt.</summary>
    public int Breite(string s)
    {
        int stift = 0, vorher = -1, vorherRsb = 0;
        foreach (var r in s.EnumerateRunes())
        {
            int z = r.Value;
            var g = Finde(z);
            if (vorher >= 0)
            {
                if (unterschneidung.TryGetValue(((long)vorher << 32) | (uint)z, out var k)) stift += k;
                if (vorherRsb - g.LsbDelta > 32) stift--;
                else if (vorherRsb - g.LsbDelta < -31) stift++;
            }
            stift += g.Vorschub;
            vorher = z; vorherRsb = g.RsbDelta;
        }
        return stift;
    }
}
