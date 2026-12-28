// The person's own music: files and folders, one song after the other. Each song is read and listened through on a
// quiet thread before it starts, so that neither reading nor listening can disturb the picture.
using Raylib_cs;

namespace MindSim;

/// <summary>A song that is ready to play. Only the sound thread moves <see cref="At"/>.</summary>
sealed class MusicTrack
{
    public required short[] Data;
    public required int Rate;
    public required MusicAnalysis Analysis;
    public double At;                  // in frames
    public double Seek = -1;           // asked for by the drawing thread, in frames
    public volatile bool Paused;
    public int Frames => Data.Length / 2;
    public double Seconds => Frames / (double)Rate;
    public double Position => Volatile.Read(ref At) / Rate;
    public bool Ended => Volatile.Read(ref At) >= Frames - 1 && Volatile.Read(ref Seek) < 0;
}

sealed class Music
{
    static readonly string[] Kinds = { ".mp3", ".flac", ".wav", ".ogg" };
    public static bool Plays(string path) => Kinds.Contains(Path.GetExtension(path).ToLowerInvariant());

    readonly List<string> list = new();
    int[] order = Array.Empty<int>();   // the order of playing: as in the list, or shuffled
    int place, failures, step = 1;
    readonly Random dice = new();
    bool random;
    /// <summary>Random order. Switching it keeps the song that is playing and arranges the others anew.</summary>
    public bool Shuffle
    {
        get => random;
        set { if (random == value) return; random = value; if (list.Count > 0) Arrange(order[place]); }
    }
    Task<MusicTrack?>? reading;
    Task<(List<string> Songs, string Folder)>? searching;
    /// <summary>The folder the last songs came from, also after a restart; empty: none yet.</summary>
    public string Folder { get; private set; } = RecallFolder();
    public MusicTrack? Track { get; private set; }
    public bool Active => list.Count > 0;
    public bool Loading => reading != null || searching != null;
    public bool Paused { get; private set; }
    public bool Failed { get; private set; }
    /// <summary>The last choice held no songs (or its folder is not there now).</summary>
    public bool Nothing { get; private set; }
    public int Count => list.Count;
    public int Index => list.Count > 0 ? order[place] : 0;
    /// <summary>How many songs have had their turn, the present one included.</summary>
    public int Turn => place + 1;
    public string Title => list.Count > 0 ? Path.GetFileNameWithoutExtension(list[order[place]]) : "";

    /// <param name="keep">The song that stays where it is heard now; -1: any may come first.</param>
    void Arrange(int keep)
    {
        order = Enumerable.Range(0, list.Count).ToArray();
        place = Math.Max(0, keep);
        if (!random) return;
        dice.Shuffle(order);
        if (keep >= 0) (order[0], order[Array.IndexOf(order, keep)]) = (keep, order[0]);
        place = 0;
    }

    /// <summary>The songs in these files and folders.</summary>
    public static List<string> Gather(IEnumerable<string> paths)
    {
        var found = new List<string>();
        foreach (var path in paths)
        {
            if (found.Count >= 3000) break;
            try
            {
                if (Directory.Exists(path))
                    found.AddRange(Directory.EnumerateFiles(path, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, MaxRecursionDepth = 6 })
                        .Where(Plays).Take(3000 - found.Count).Order(StringComparer.CurrentCultureIgnoreCase));
                else if (Plays(path) && File.Exists(path)) found.Add(path);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { }
        }
        return found;
    }

    static string FolderFile => Path.Combine(Environment.GetEnvironmentVariable("MINDSIM_AI_HOME") is { Length: > 0 } trial ? trial : OwnFolder.Real, "music-folder.txt");

    static string RecallFolder()
    {
        try { return File.Exists(FolderFile) ? File.ReadAllText(FolderFile).Trim() : ""; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return ""; }
    }

    void KeepFolder(string folder)
    {
        if (folder.Length == 0 || folder == Folder) return;
        Folder = folder;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FolderFile)!);
            File.WriteAllText(FolderFile, folder);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* then it is known until the app closes */ }
    }

    /// <summary>The folder these paths stand for: the first folder among them, or the one the first song lies in.</summary>
    static string FolderOf(string[] paths) =>
        paths.FirstOrDefault(Directory.Exists) ?? (paths.Length > 0 ? Path.GetDirectoryName(paths[0]) : null) ?? "";

    /// <summary>Looks for the songs on a quiet thread (a disk may have to wake up first); what plays goes on until they are found.</summary>
    public void Open(IEnumerable<string> paths)
    {
        var given = paths.ToArray();
        Nothing = Failed = false;
        searching = Task.Run(() => (Gather(given), FolderOf(given)));
    }

    /// <summary>The folder of last time again.</summary>
    public void OpenLast() { if (Folder.Length > 0) Open(new[] { Folder }); }

    void Begin(List<string> found, string folder)
    {
        if (found.Count == 0) { Nothing = true; return; }
        KeepFolder(folder);
        list.Clear(); list.AddRange(found);
        Arrange(-1); step = 1; failures = 0; Paused = false; Failed = false;
        Load();
    }

    void Load()
    {
        Track = null;
        string path = list[order[place]];
        reading = Task.Run(() => Read(path));
    }

    public static MusicTrack? Read(string path)
    {
        try
        {
            if (new FileInfo(path).Length > 600_000_000) return null;
            var bytes = File.ReadAllBytes(path);   // (the sound library cannot open names with umlauts itself)
            var (data, rate) = Path.GetExtension(path).Equals(".flac", StringComparison.OrdinalIgnoreCase)
                ? Flac.Read(bytes) : Decode(bytes, Path.GetExtension(path).ToLowerInvariant());
            return new MusicTrack { Data = data, Rate = rate, Analysis = MusicAnalysis.Of(data, rate) };
        }
        catch (Exception e)
        {
            Console.WriteLine($"music: {Path.GetFileName(path)} not read ({e.Message})");
            return null;
        }
    }

    static unsafe (short[], int) Decode(byte[] bytes, string kind)
    {
        var wave = Raylib.LoadWaveFromMemory(kind, bytes);
        if (wave.FrameCount == 0 || wave.Data == null || wave.Channels == 0 || wave.SampleRate == 0)
            throw new InvalidDataException("no sound in it");
        float* samples = Raylib.LoadWaveSamples(wave);
        try
        {
            int channels = (int)wave.Channels, frames = (int)wave.FrameCount;
            var data = new short[checked(frames * 2)];
            for (int i = 0; i < frames; i++)
                for (int side = 0; side < 2; side++)
                    data[i * 2 + side] = (short)Math.Clamp(samples[i * channels + Math.Min(side, channels - 1)] * 32767, -32768, 32767);
            return (data, (int)wave.SampleRate);
        }
        finally { Raylib.UnloadWaveSamples(samples); Raylib.UnloadWave(wave); }
    }

    public void Update()
    {
        if (searching is { IsCompleted: true } search)
        {
            searching = null;
            if (search.IsCompletedSuccessfully) Begin(search.Result.Songs, search.Result.Folder); else Nothing = true;
        }
        if (reading is { IsCompleted: true })
        {
            var track = reading.Result;
            reading = null;
            if (track == null)
            {
                Failed = true;
                if (++failures >= list.Count) Stop(true);
                else Move(step);
                return;
            }
            failures = 0;
            track.Paused = Paused;
            Track = track;
        }
        if (Track is { Ended: true })
        {
            if (place + 1 < list.Count) { step = 1; place++; Load(); }
            else Stop();
        }
    }

    void Move(int by)
    {
        step = by;
        place = ((place + by) % list.Count + list.Count) % list.Count;
        Load();
    }

    /// <summary>The song before (or, a little way into a song, its beginning) or the next one.</summary>
    public void Skip(int by)
    {
        if (!Active) return;
        if (by < 0 && Track is { } t && (t.Position > 3 || list.Count == 1)) { Seek(0); return; }
        Failed = Nothing = false; failures = 0;
        Move(by);
    }

    public void TogglePause()
    {
        Paused = !Paused;
        if (Track is { } t) t.Paused = Paused;
    }

    /// <param name="place">0 the beginning, 1 the end.</param>
    public void Seek(double place)
    {
        if (Track is { } t) Volatile.Write(ref t.Seek, Math.Clamp(place, 0, .999) * t.Frames);
    }

    public void Stop(bool failed = false)
    {
        list.Clear(); place = 0; Track = null; reading = null; searching = null; Paused = Nothing = false; Failed = failed;
    }

    /// <summary>"--music-test file …": reads and listens through songs without a window.</summary>
    public static int SelfTest(string[] files)
    {
        int bad = 0;
        foreach (var file in files)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            if (Read(file) is not { } t) { bad++; continue; }
            var a = t.Analysis;
            ulong sum = 14695981039346656037;
            foreach (var s in t.Data) sum = (sum ^ (ushort)s) * 1099511628211;
            Console.WriteLine(FormattableString.Invariant(
                $"{Path.GetFileName(file)}: {t.Seconds:0.00} s at {t.Rate}, tempo {a.Tempo:0.0}, {a.Beats.Length} beats, dance {a.Dance.Average():0.00}, loud {a.Loud.Average():0.00}, bass {a.Bass.Average():0.00}, high {a.High.Average():0.00}, sum {sum:x16}, read in {clock.ElapsedMilliseconds} ms"));
            Console.WriteLine("  beats " + string.Join(" ", a.Beats.Skip(8).Take(8).Select(b => b.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture))));
            // Through the mixer as the sound device would ask for it: the song must come out as it went in, then the pause must be silent.
            var mixer = new StereoMixer { Ocean = new float[Synth.Rate * 2], Track = t, MusicLevel = 1 };
            t.Seek = t.Frames * .4;
            var block = new float[882];
            clock.Restart();
            for (int k = 0; k < 100; k++) mixer.Render(block);
            double spent = clock.Elapsed.TotalMilliseconds, at = t.At / t.Frames, difference = 0;
            int shift = (int)Math.Round(t.At) - 441 * t.Rate / Synth.Rate;
            for (int n = 0; n < 882; n++) difference = Math.Max(difference, Math.Abs(block[n] - t.Data[2 * (shift + n / 2 * t.Rate / Synth.Rate) + n % 2] / 32768.0));
            t.Paused = true;
            for (int k = 0; k < 40; k++) mixer.Render(block);
            float silence = block.Max(MathF.Abs);
            double still = t.At;
            mixer.Render(block);
            bool fine = (t.Rate != Synth.Rate || difference < .01) && silence < .001f && still == t.At;
            if (!fine) bad++;
            Console.WriteLine(FormattableString.Invariant($"  mixer {(fine ? "ok" : "WRONG")}: at {at:0.000}, difference {difference:0.0000}, paused {silence:0.0000}, {spent / 100:0.000} ms for 10 ms of sound"));
            if (Environment.GetEnvironmentVariable("MINDSIM_MUSIC_DUMP") is { } dump)
                File.WriteAllBytes(Path.Combine(dump, Path.GetFileName(file) + ".raw"), System.Runtime.InteropServices.MemoryMarshal.AsBytes(t.Data.AsSpan()).ToArray());
        }
        // The list: every song once, in both orders; switching the order keeps the song that is playing; a file that cannot be read is passed over.
        var songs = files.Where(File.Exists).ToArray();
        foreach (bool random in new[] { false, true })
        {
            var music = new Music { Shuffle = random };
            music.Open(songs.Append(files[0] + ".missing.mp3").Concat(songs.Take(1)));
            var heard = new List<int>();
            for (int k = 0; k < 4000 && (music.Active || music.Loading); k++)
            {
                music.Update();
                if (music.Track is { } t && (heard.Count == 0 || heard[^1] != music.Index))
                {
                    heard.Add(music.Index);
                    if (heard.Count == 2)
                    {
                        // Switched twice in the middle of a song: it goes on, and in random order all others are still to come.
                        music.Shuffle = !random; music.Shuffle = random;
                        if (music.Index != heard[^1] || music.Track != t) { bad++; Console.WriteLine("list: the song changed with the order"); }
                    }
                    t.At = t.Frames;
                }
                Thread.Sleep(5);
            }
            bool whole = heard.Distinct().Count() == Whole(songs) && !music.Active;
            if (!whole) bad++;
            Console.WriteLine($"list {(random ? "shuffled" : "in order")}: {string.Join(" ", heard)} {(whole ? "ok" : "WRONG")}");
        }
        // The folder of the songs is known again after a restart and plays as a whole; one without songs changes nothing.
        if (songs.Length > 0)
        {
            static void Wait(Music m) { for (int k = 0; k < 4000 && m.searching != null; k++) { m.Update(); Thread.Sleep(5); } }
            string folder = Path.GetDirectoryName(songs[0])!, empty = Directory.CreateTempSubdirectory("mindsim-empty-").FullName;
            var next = new Music();
            bool known = next.Folder == folder;
            next.OpenLast(); Wait(next);
            bool plays = next.Count == Gather(new[] { folder }).Count && next.Count > 0;
            next.Open(new[] { empty }); Wait(next);
            bool stays = next.Nothing && next.Active && new Music().Folder == folder;
            Directory.Delete(empty);
            if (!known || !plays || !stays) bad++;
            Console.WriteLine($"folder: known {known}, plays {plays} ({next.Count} songs), stays {stays}");
        }
        return bad == 0 ? 0 : 1;

        static int Whole(string[] songs) => songs.Length + 1;
    }
}
