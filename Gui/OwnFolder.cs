namespace MindSim;

/// <summary>
/// Whatever only tries something out never touches what the user has collected. A self-test begins new collections and
/// deletes them again, and a preview picture may write down a world, so both run in an empty folder of their own that is
/// gone afterwards. What needs a prepared folder (a trial of the model, a measuring run) has to name one with
/// MINDSIM_AI_HOME, and the real one is refused. This has to be settled before anything else asks for a path.
/// </summary>
static class OwnFolder
{
    /// <summary>These always get an empty folder, whatever the environment says.</summary>
    static readonly string[] tests =
    {
        "--ai-filters", "--ai-collections", "--ai-world", "--ai-belief", "--ai-stories", "--ai-memory", "--ai-rest", "--ai-needs", "--ai-sketch",
        "--gift-test", "--ages-test", "--book-test", "--batch-test", "--window-test", "--music-test", "--listen-test", "--listen-compare",
    };

    /// <summary>The folder of everything the user has collected.</summary>
    public static string Real => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MindSim");

    /// <summary>Settles where this run keeps its files. False: it would have written into the user's own folder and must not go on.</summary>
    public static bool Settle(string[] args)
    {
        string? given = Environment.GetEnvironmentVariable("MINDSIM_AI_HOME");
        bool own = !string.IsNullOrEmpty(given) && !Within(given, Real);
        // Only a look at the sketchbook as it is: reads the collection and puts a picture beside it.
        if (args.Contains("--ai-sketch") && args.Contains("sheet")) return true;
        if (tests.Any(args.Contains)) { Empty(); return true; }
        if (args.Contains("--screenshot")) { if (!own) Empty(); return true; }
        if (args.Contains("--ai-test") || (args.Contains("--frame-log") && (args.Contains("ai") || args.Contains("gpu"))))
        {
            if (own) return true;
            Console.Error.WriteLine($"This run writes into the folder of the local AI. Name one of its own with MINDSIM_AI_HOME (not {Real}).");
            return false;
        }
        return true;
    }

    /// <summary>Whether a folder is another one or lies inside it.</summary>
    internal static bool Within(string folder, string other)
    {
        static string Plain(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)) + Path.DirectorySeparatorChar;
        return Plain(folder).StartsWith(Plain(other), OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }

    static void Empty()
    {
        string folder = Directory.CreateTempSubdirectory("mindsim-test-").FullName;
        Environment.SetEnvironmentVariable("MINDSIM_AI_HOME", folder);
        Environment.SetEnvironmentVariable("MINDSIM_WINDOW", Path.Combine(folder, "window.txt"));
        AppDomain.CurrentDomain.ProcessExit += (_, _) => { try { Directory.Delete(folder, true); } catch { /* the system tidies its temporary files */ } };
    }
}
