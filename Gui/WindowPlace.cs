using System.Globalization;
using System.Numerics;
using Raylib_cs;

namespace MindSim;

/// <summary>
/// The window comes back where it was: its place, its size and whether it filled the screen are written down when the
/// app closes and taken up again at the next start. If the screen it stood on is gone, or has become smaller, the
/// window is moved and shrunk until it can be seen and reached again; if nothing fits, the usual start size is used.
/// </summary>
partial class View
{
    /// <summary>Where the place is kept. MINDSIM_WINDOW names another file (for trying out).</summary>
    static string PlaceFile => Environment.GetEnvironmentVariable("MINDSIM_WINDOW") is { Length: > 0 } given ? given
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MindSim", "window.txt");

    /// <summary>A place on the desktop, in pixels: the picture's upper left corner and its size.</summary>
    public readonly record struct Spot(int X, int Y, int Width, int Height, bool Full);

    /// <summary>Not in preview pictures and measuring runs: they keep the usual size and leave the kept place alone.</summary>
    bool keepsPlace;
    /// <summary>The window as it last stood while it did not fill the screen (that is where it returns to).</summary>
    Spot? stood;
    bool full, fullAtStart;

    public const int MinWidth = 660, MinHeight = 426;
    const int TitleBar = 32;

    /// <summary>Called once after the usual size is set: takes up the kept place, if there is one that still fits.</summary>
    void RestorePlace()
    {
        if (!keepsPlace || ReadPlace() is not { } kept) return;
        var screens = new List<Rectangle>();
        for (int m = 0; m < Raylib.GetMonitorCount(); m++)
        {
            Vector2 at = Raylib.GetMonitorPosition(m);
            int w = Raylib.GetMonitorWidth(m), h = Raylib.GetMonitorHeight(m);
            if (w > 0 && h > 0) screens.Add(new Rectangle(at.X, at.Y, w, h));
        }
        if (Fit(kept, screens) is not { } place) return;
        Raylib.SetWindowSize(place.Width, place.Height);
        Raylib.SetWindowPosition(place.X, place.Y);
        stood = place with { Full = false };
        fullAtStart = place.Full;
    }

    /// <summary>Called once the window is shown: a window that filled the screen fills it again (on the screen it stood on).</summary>
    void RestoreFull()
    {
        if (fullAtStart) Raylib.MaximizeWindow();
        fullAtStart = false;
    }

    /// <summary>
    /// The kept place on the screens that are there now. It stays as it is where most of the window can be seen and
    /// its title bar reached; otherwise it moves to the screen it overlaps most (or the first one) and shrinks to fit.
    /// Null if there is no screen to go by.
    /// </summary>
    public static Spot? Fit(Spot kept, IReadOnlyList<Rectangle> screens)
    {
        if (screens.Count == 0) return null;
        float Shared(Rectangle s) =>
            Math.Max(0, Math.Min(kept.X + kept.Width, s.X + s.Width) - Math.Max(kept.X, s.X)) *
            Math.Max(0, Math.Min(kept.Y + kept.Height, s.Y + s.Height) - Math.Max(kept.Y, s.Y));
        var screen = screens.OrderByDescending(Shared).First();
        int sx = (int)screen.X, sy = (int)screen.Y, sw = (int)screen.Width, sh = (int)screen.Height;
        int width = Math.Clamp(kept.Width, Math.Min(MinWidth, sw), sw);
        int height = Math.Clamp(kept.Height, Math.Min(MinHeight, sh - TitleBar), sh - TitleBar);
        // Reachable: the title bar lies on the screen, and at least a good hand's width of it.
        const int grip = 160;
        int x = Math.Clamp(kept.X, sx + grip - width, sx + sw - grip);
        int y = Math.Clamp(kept.Y, sy + TitleBar, sy + sh - grip);
        // A window that is larger than the screen now, or of which less than half would be seen (its screen is
        // gone, or stands elsewhere now), is brought back onto the screen completely.
        if (width != kept.Width || height != kept.Height || Shared(screen) < .5f * kept.Width * kept.Height)
        {
            x = Math.Clamp(x, sx, sx + sw - width);
            y = Math.Clamp(y, sy + TitleBar, Math.Max(sy + TitleBar, sy + sh - height));
        }
        return new Spot(x, y, width, height, kept.Full);
    }

    /// <summary>Every picture: remembers where the window stands, as long as it neither fills the screen nor is put away.</summary>
    void NotePlace()
    {
        if (!keepsPlace || Raylib.IsWindowMinimized() || Raylib.IsWindowFullscreen()) return;
        full = Raylib.IsWindowMaximized();
        if (full) return;
        Vector2 at = Raylib.GetWindowPosition();
        int w = Raylib.GetScreenWidth(), h = Raylib.GetScreenHeight();
        if (w >= MinWidth / 2 && h >= MinHeight / 2) stood = new Spot((int)at.X, (int)at.Y, w, h, false);
    }

    /// <summary>When the app closes: writes the place down. A place that cannot be written is simply not kept.</summary>
    void KeepPlace()
    {
        if (!keepsPlace || stood is not { } place) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PlaceFile)!);
            File.WriteAllText(PlaceFile, string.Create(CultureInfo.InvariantCulture,
                $"{place.X} {place.Y} {place.Width} {place.Height} {(full ? "full" : "window")}\n"));
        }
        catch { }
    }

    static Spot? ReadPlace()
    {
        try
        {
            if (!File.Exists(PlaceFile)) return null;
            string[] parts = File.ReadAllText(PlaceFile).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 4) return null;
            int[] n = parts.Take(4).Select(p => int.Parse(p, CultureInfo.InvariantCulture)).ToArray();
            if (n[2] < 100 || n[3] < 100 || n[2] > 20000 || n[3] > 20000 || Math.Abs(n[0]) > 100000 || Math.Abs(n[1]) > 100000) return null;
            return new Spot(n[0], n[1], n[2], n[3], parts.Length > 4 && parts[4] == "full");
        }
        catch { return null; }
    }

    /// <summary>The self-test (--window-test): the rules by which a kept place is taken up again, without a window.</summary>
    public static int PlaceTest()
    {
        var one = new[] { new Rectangle(0, 0, 1920, 1080) };
        var two = new[] { new Rectangle(0, 0, 1920, 1080), new Rectangle(1920, 0, 2560, 1440) };
        int failed = 0;
        void Check(string what, Spot? got, Spot want)
        {
            bool ok = got == want;
            if (!ok) failed++;
            Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {what}: {got}");
        }
        Check("a place on the screen stays", Fit(new(77, 94, 1766, 950, false), one), new(77, 94, 1766, 950, false));
        Check("filling the screen is kept", Fit(new(200, 150, 1200, 700, true), one), new(200, 150, 1200, 700, true));
        Check("on the second screen it stays there", Fit(new(2300, 200, 1800, 1000, false), two), new(2300, 200, 1800, 1000, false));
        Check("the second screen is gone: back onto the first", Fit(new(2300, 200, 1800, 1000, false), one), new(120, 80, 1800, 1000, false));
        Check("far outside: back onto the screen", Fit(new(-5000, 4000, 1200, 700, false), one), new(0, 380, 1200, 700, false));
        Check("larger than the screen now: shrunk and wholly on it", Fit(new(2000, 100, 2400, 1300, false), one), new(0, 32, 1920, 1048, false));
        Check("title bar above the screen: brought down", Fit(new(300, -200, 1200, 700, false), one), new(300, 32, 1200, 700, false));
        Check("no screen known: the usual size", Fit(new(0, 0, 1200, 700, false), Array.Empty<Rectangle>()) ?? default, default);
        Console.WriteLine(failed == 0 ? "the window finds its place again" : $"{failed} checks failed");
        return failed == 0 ? 0 : 1;
    }
}
