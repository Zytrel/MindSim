// The beat of the picture (Windows version only). Usually every refresh of the screen gets a new picture. While the
// local AI computes on the graphics card, the picture has to wait now and then until the card has finished a piece
// of the model's work, a few milliseconds each time. On a fast screen (100 Hz and more) the app then shows a new
// picture only with every second refresh: that leaves room for the waiting, and the picture runs evenly instead of
// stumbling between fast and slow.
using System.Runtime.InteropServices;
using Raylib_cs;

namespace MindSim;

partial class View
{
    /// <summary>For measuring: "full" (every refresh), "half" (every second one); without it the app decides.</summary>
    static readonly string pictureWish = Environment.GetEnvironmentVariable("MINDSIM_PICTURE") ?? "";
    int pictureBeat = 1;          // a new picture with every so many refreshes of the screen
    bool pictureBeatHeld;         // the graphics driver took the beat

    /// <summary>The beat in words, for the hidden overlay and the frame log.</summary>
    string BeatReport => pictureBeat == 1 ? "every refresh of the screen" : $"every {pictureBeat}nd refresh of the screen{(pictureBeatHeld ? "" : " (not taken by the driver)")}";

    int WantedBeat()
    {
        if (pictureWish == "full") return 1;
        if (pictureWish == "half") return 2;
        return LocalAi.Enabled && LocalAi.Gpu && LocalAi.State is LocalAi.Step.Starting or LocalAi.Step.Idle or LocalAi.Step.Writing && RefreshRate() >= 100 ? 2 : 1;
    }

    /// <summary>Called once a picture, on the thread that draws.</summary>
    void KeepBeat()
    {
        int wanted = WantedBeat();
        if (wanted == pictureBeat) return;
        pictureBeat = wanted;
        pictureBeatHeld = SwapEvery(wanted);
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    delegate int SwapInterval(int interval);
    [DllImport("opengl32.dll", CharSet = CharSet.Ansi, ExactSpelling = true)]
    static extern IntPtr wglGetProcAddress(string name);
    static SwapInterval? swapInterval;

    static bool SwapEvery(int refreshes)
    {
        if (!OperatingSystem.IsWindows()) return false;
        try
        {
            if (swapInterval == null)
            {
                IntPtr entry = wglGetProcAddress("wglSwapIntervalEXT");
                if (entry == IntPtr.Zero) return false;
                swapInterval = Marshal.GetDelegateForFunctionPointer<SwapInterval>(entry);
            }
            return swapInterval(refreshes) != 0;
        }
        catch { return false; }
    }
}
