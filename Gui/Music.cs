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

/// <summary>How the person likes to listen: random order, how strongly the world moves along, the tone. Kept beyond a restart.</summary>
sealed class MusicSettings
{
    public const float MostMovement = 1.5f;
    public bool Shuffle, Listen;       // Listen: along with what the computer is playing (SystemSound.cs)
    public float Movement = 1;
    public readonly float[] Tone = new float[Equalizer.Bands];

    static string Place => Path.Combine(Environment.GetEnvironmentVariable("MINDSIM_AI_HOME") is { Length: > 0 } trial ? trial : OwnFolder.Real, "music-settings.txt");

    /// <summary>What was kept; whatever is missing or cannot be understood stays as at the first start.</summary>
    public static MusicSettings Read()
    {
        var kept = new MusicSettings();
        try
        {
            if (!File.Exists(Place)) return kept;
            foreach (var line in File.ReadAllLines(Place))
            {
                var words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (words.Length < 2) continue;
                if (words[0] == "shuffle") kept.Shuffle = words[1] == "on";
                else if (words[0] == "listen") kept.Listen = words[1] == "on";
                else if (words[0] == "movement" && Number(words[1]) is { } much) kept.Movement = Math.Clamp(much, 0, MostMovement);
                else if (words[0] == "tone" && words.Length == Equalizer.Bands + 1)
                    for (int k = 0; k < Equalizer.Bands; k++) kept.Tone[k] = Math.Clamp(Number(words[k + 1]) ?? 0, -Equalizer.Most, Equalizer.Most);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return kept;

        static float? Number(string s) => float.TryParse(s, System.Globalization.CultureInfo.InvariantCulture, out float v) && float.IsFinite(v) ? v : null;
    }

    public void Write()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Place)!);
            File.WriteAllText(Place, FormattableString.Invariant($"shuffle {(Shuffle ? "on" : "off")}\nlisten {(Listen ? "on" : "off")}\nmovement {Movement}\ntone ")
                + string.Join(" ", Tone.Select(db => db.ToString(System.Globalization.CultureInfo.InvariantCulture))) + "\n");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* then they last until the app closes */ }
    }

    /// <summary>Written and read again they are the same; a damaged file is no harm.</summary>
    public static bool Test()
    {
        var one = new MusicSettings { Shuffle = true, Listen = true, Movement = 1.25f };
        one.Tone[0] = 7; one.Tone[9] = -12;
        one.Write();
        var two = Read();
        bool same = two.Shuffle && two.Listen && two.Movement == 1.25f && two.Tone.SequenceEqual(one.Tone);
        File.WriteAllText(Place, "shuffle\nmovement NaN\ntone 1 2\nnonsense");
        var three = Read();
        File.Delete(Place);
        return same && !three.Shuffle && !three.Listen && three.Movement == 1 && three.Tone.All(db => db == 0);
    }
}

/// <summary>Where the music was when the app closed.</summary>
/// <param name="Song">Empty: nothing was on.</param>
/// <param name="Sources">The files and folders the list was made from.</param>
sealed record MusicPlace(bool Playing, double Seconds, string Song, string[] Sources)
{
    static string Place => Path.Combine(Environment.GetEnvironmentVariable("MINDSIM_AI_HOME") is { Length: > 0 } trial ? trial : OwnFolder.Real, "music-place.txt");

    public static MusicPlace? Read()
    {
        try
        {
            if (!File.Exists(Place)) return null;
            var lines = File.ReadAllLines(Place);
            if (lines.Length < 4 || lines[0] is not ("playing" or "paused")) return null;
            bool number = double.TryParse(lines[1], System.Globalization.CultureInfo.InvariantCulture, out double at) && double.IsFinite(at) && at > 0;
            return new MusicPlace(lines[0] == "playing", number ? at : 0, lines[2], lines.Skip(3).Where(l => l.Length > 0).ToArray());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    public void Write()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Place)!);
            File.WriteAllLines(Place, Song.Length == 0 ? new[] { "stopped" }
                : new[] { Playing ? "playing" : "paused", Seconds.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), Song }.Concat(Sources));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* then the next start is a silent one */ }
    }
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
    string[] sources = Array.Empty<string>();   // the files and folders the list was made from
    MusicPlace? resuming;                       // set while the songs of last time are looked for
    double from;                                // where the song that is being read begins, in seconds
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
    public void Open(IEnumerable<string> paths) => Look(paths.ToArray(), null);

    void Look(string[] given, MusicPlace? place)
    {
        resuming = place;
        Nothing = Failed = false;
        searching = Task.Run(() => (Gather(given), FolderOf(given)));
        seeking = given;
    }
    string[] seeking = Array.Empty<string>();

    /// <summary>
    /// Goes on where the last run ended: the same song at the same place, playing or paused as it was. If the song is
    /// not there any more it stays silent, without a word.
    /// </summary>
    public void Resume(MusicPlace place)
    {
        if (place.Song.Length > 0 && place.Sources.Length > 0) Look(place.Sources, place);
    }

    /// <summary>Where the music is, for the next start. Null while that is not settled (what was kept before stays).</summary>
    public MusicPlace? Now => searching != null ? null
        : !Active ? new MusicPlace(false, 0, "", Array.Empty<string>())
        : new MusicPlace(!Paused, Track?.Position ?? from, list[order[place]], sources);

    /// <summary>The folder of last time again.</summary>
    public void OpenLast() { if (Folder.Length > 0) Open(new[] { Folder }); }

    void Begin(List<string> found, string folder)
    {
        var back = resuming;
        resuming = null;
        int first = back == null ? -1 : found.FindIndex(path => path.Equals(back.Song, StringComparison.OrdinalIgnoreCase));
        if (back != null && first < 0) return;
        if (found.Count == 0) { Nothing = true; return; }
        sources = seeking;
        KeepFolder(folder);
        list.Clear(); list.AddRange(found);
        Arrange(first); step = 1; failures = 0; Paused = back is { Playing: false }; Failed = false;
        Load(back?.Seconds ?? 0);
    }

    void Load(double at = 0)
    {
        Track = null; from = at;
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
            if (search.IsCompletedSuccessfully) Begin(search.Result.Songs, search.Result.Folder); else { resuming = null; Nothing = true; }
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
            if (from > 0) track.At = Math.Min(from * track.Rate, track.Frames * .999);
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

    // No files or sound device needed. A muted song still drives the picture, a paused one stays put.
    static bool SyncTest()
    {
        var a = new MusicAnalysis { Beats = new[] { 0f, .33f }, Strength = new[] { 1f, .6f } };
        bool smooth = MathF.Abs(a.Pulse(0, .33f) - a.Pulse(1, 0)) < .0001f
            && a.Pulse(0, 0) == 0 && a.Pulse(1, .06f) == .6f;

        var song = new MusicTrack { Data = new short[2 * Synth.Rate], Rate = Synth.Rate, Analysis = a };
        Array.Fill(song.Data, (short)1000);
        var mixer = new StereoMixer { Ocean = new float[2 * Synth.Rate], Track = song, MusicLevel = 0 };
        var block = new float[882];
        mixer.Render(block);
        bool muted = song.At == block.Length / 2 && block.All(s => s == 0);
        song.Paused = true;
        song.Seek = 100;
        mixer.Render(block);
        bool paused = song.At == 100;
        song.Paused = false;
        song.Seek = song.Frames - 20;
        mixer.Render(block);
        Console.WriteLine($"sync: continuous pulse {smooth}, muted playback {muted}, paused seek {paused}, reached end {song.Ended}");
        // 160 bpm falls halfway between analysis slices at 48 kHz. A quiet offbeat at
        // 80 bpm should not trigger the same correction as two equally strong beats.
        // Evenly picked strings at 88 bpm are calm music, however even they are.
        static bool CheckPicking(int rate)
        {
            var samples = new short[2 * 16 * rate];
            for (int i = 0; i < samples.Length / 2; i++)
            {
                double t = i / (double)rate, eighth = 60 / 88.0 / 2, phase = t % eighth, sound = 0;
                for (int k = 1; k < 8; k++) sound += (Math.Sin(Math.Tau * 110 * k * phase) + Math.Sin(Math.Tau * 165 * k * phase)) / Math.Pow(k, 1.3);
                samples[2 * i] = samples[2 * i + 1] = (short)((t % (2 * eighth) < eighth ? 6000 : 5000) * sound * Math.Min(1, phase / .004) * Math.Exp(-phase / .25));
            }
            var analysis = MusicAnalysis.Of(samples, rate);
            Console.WriteLine($"sync: picking at 88 bpm and {rate} Hz, detected {analysis.Tempo:0.0}");
            return Math.Abs(analysis.Tempo - 88) < 4;
        }
        static bool CheckBeat(int rate, bool even)
        {
            var samples = new short[2 * 10 * rate];
            for (int i = 0; i < samples.Length / 2; i++)
            {
                double t = i / (double)rate, phase = t % .375;
                double level = even || t % .75 < .375 ? 17500 : 1750;
                samples[2 * i] = samples[2 * i + 1] = (short)(level * Math.Sin(Math.Tau * 80 * phase) * Math.Exp(-20 * phase));
            }
            var analysis = MusicAnalysis.Of(samples, rate);
            int expected = even ? 160 : 80;
            Console.WriteLine($"sync: {expected} bpm at {rate} Hz, detected {analysis.Tempo:0.0} ({analysis.Beats.Length} beats)");
            return Math.Abs(analysis.Tempo - expected) < 6 && Math.Abs(analysis.Beats.Length - expected / 6.0) < 2;
        }
        return smooth && muted && paused && song.Ended && CheckBeat(44100, true) && CheckBeat(48000, true) && CheckBeat(48000, false) && CheckPicking(44100) && CheckPicking(48000);
    }

    /// <summary>"--music-test [file …]": checks sync and optionally reads songs without a window.</summary>
    public static int SelfTest(string[] files)
    {
        int bad = SyncTest() ? 0 : 1;
        if (!LiveMusicTest.Test()) bad++;
        if (files.Length == 0) return bad;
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
            LiveMusicTest.Compare(Path.GetFileName(file), t);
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
        // Closed in the middle of a song: the next start goes on there, playing or paused as it was; stopped stays stopped;
        // a song that is gone stays silent.
        if (songs.Length > 0)
        {
            static Music Again()
            {
                var m = new Music();
                if (MusicPlace.Read() is { } place) m.Resume(place);
                for (int k = 0; k < 4000 && m.Loading; k++) { m.Update(); Thread.Sleep(5); }
                return m;
            }
            var before = new Music { Shuffle = true };
            before.Open(songs);
            while (before.Loading) { before.Update(); Thread.Sleep(5); }
            before.Skip(1);
            while (before.Loading) { before.Update(); Thread.Sleep(5); }
            before.Track!.At = 12.5 * before.Track.Rate;
            before.Now!.Write();
            var after = Again();
            bool goes = after.Title == before.Title && after.Count == songs.Length && !after.Paused && Math.Abs(after.Track!.Position - 12.5) < .02;
            before.TogglePause(); before.Now!.Write(); after = Again();
            bool rests = after.Title == before.Title && after.Paused && after.Track!.Paused && Math.Abs(after.Track.Position - 12.5) < .02;
            (before.Now! with { Song = songs[0] + ".gone.mp3" }).Write(); after = Again();
            bool quiet = !after.Active && !after.Nothing && !after.Failed;
            before.Stop(); before.Now!.Write(); after = Again();
            bool stopped = !after.Active;
            if (!goes || !rests || !quiet || !stopped) bad++;
            Console.WriteLine($"next start: goes on {goes}, stays paused {rests}, song gone and silent {quiet}, stopped {stopped}");
        }
        bool settings = MusicSettings.Test();
        if (!settings) bad++;
        Console.WriteLine($"settings: {(settings ? "ok" : "WRONG")}");
        return bad == 0 ? 0 : 1;

        static int Whole(string[] songs) => songs.Length + 1;
    }
}
