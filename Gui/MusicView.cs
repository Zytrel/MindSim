// The person's own music in the world: what it moves (the same in web/js/musicview.js) and the small window that
// chooses and steers it. Without music nothing here changes anything.
using System.Globalization;
using System.Numerics;
using System.Text;
using Raylib_cs;

namespace MindSim;

partial class View
{
    readonly Music music = new();
    bool musicOpen;
    float musicFade;
    Task<string[]>? choosing;
    float musicStrength = 1;                    // how strongly the world moves along: 0 to 1.5
    // What the world follows at this moment; all of it is 0 without music.
    float musicOn, mKick, mBass, mHigh, mLoud, mDance, mFrac;
    int mBeat = -1;
    double musicClock;
    MusicTrack? clockFor;
    readonly float[] ballDance = new float[64];
    readonly List<(float T, float Hue, float Strength)> musicRings = new();
    (Vector3 Place, float Phase)[]? glints;

    bool musicRecalled, musicChanged;

    /// <summary>Takes up the settings of last time once, and keeps them whenever a control has been let go of.</summary>
    void KeepMusicSettings()
    {
        if (!musicRecalled)
        {
            musicRecalled = true;
            var kept = MusicSettings.Read();
            music.Shuffle = kept.Shuffle; musicStrength = kept.Movement; listens = kept.Listen;
            for (int k = 0; k < Equalizer.Bands; k++) audio.Tone[k] = kept.Tone[k];
        }
        if (!musicChanged || Raylib.IsMouseButtonDown(MouseButton.Left)) return;
        musicChanged = false;
        var now = new MusicSettings { Shuffle = music.Shuffle, Listen = listens, Movement = musicStrength };
        for (int k = 0; k < Equalizer.Bands; k++) now.Tone[k] = audio.Tone[k];
        now.Write();
    }

    bool placeRecalled;
    float placeKept;
    (bool, bool, int) placeSeen;

    /// <summary>
    /// The first time it goes on with the music of last time; then it keeps the place whenever the song changes or
    /// stops, and every few seconds, so that it is there even if the computer goes off. Not in previews and measuring runs.
    /// </summary>
    void KeepMusicPlace(float dt, bool closing = false)
    {
        if (!keepsPlace) return;
        if (!placeRecalled)
        {
            placeRecalled = true;
            if (MusicPlace.Read() is { } last) music.Resume(last);
        }
        placeKept += dt;
        var seen = (music.Active, music.Paused, music.Index);
        if (!closing && seen == placeSeen && (placeKept < 5 || !music.Active || music.Paused)) return;
        if (music.Now is not { } now) return;
        placeSeen = seen; placeKept = 0;
        now.Write();
    }

    void UpdateMusic(float dt)
    {
        KeepMusicSettings();
        KeepMusicPlace(dt);
        if (choosing is { IsCompleted: true })
        {
            if (choosing.Result.Length > 0) music.Open(choosing.Result);
            choosing = null;
        }
        music.Update();
        var track = music.Track;
        audio.Track = track;
        // Without a sound device (and for preview pictures) the song runs on the clock of the picture.
        if (!audio.Ready && track != null)
        {
            double seek = Interlocked.Exchange(ref track.Seek, -1);
            if (seek >= 0) track.At = seek;
            if (!track.Paused) track.At = Math.Min(track.Frames, track.At + dt * track.Rate);
        }
        bool playing = track != null && !track.Paused, own = playing;
        var (outside, moment) = ListenAlong();
        if (!own && outside.Sounding) playing = true;   // the person's own songs go first
        audio.Outside = !own && outside.Sounding;
        musicOn = Math.Clamp(musicOn + dt * (playing ? 1.2f : -1.2f), 0, 1);
        float strength = Smooth(musicOn) * musicStrength;
        float kick = 0, bass = 0, high = 0, loud = 0, dance = 0;
        if (track != null)
        {
            // The sound device reports its place in small steps: the picture runs on its own clock beside it.
            double at = track.Position;
            if (track != clockFor) { clockFor = track; musicClock = at; mBeat = -1; }
            if (own) musicClock += dt;
            if (Math.Abs(musicClock - at) > .2) musicClock = at;
            else musicClock += (at - musicClock) * Math.Min(1, dt * 2);
            if (own)
            {
                var a = track.Analysis;
                double t = musicClock;
                bass = a.At(a.Bass, t); high = a.At(a.High, t); loud = a.At(a.Loud, t); dance = a.At(a.Dance, t);
                int beat = Array.BinarySearch(a.Beats, (float)t);
                if (beat < 0) beat = ~beat - 1;
                if (beat >= 0 && beat < a.Beats.Length)
                {
                    float since = (float)t - a.Beats[beat];
                    float next = beat + 1 < a.Beats.Length ? a.Beats[beat + 1] - a.Beats[beat] : .5f;
                    mFrac = Math.Clamp(since / MathF.Max(.2f, next), 0, 1);
                    kick = a.Pulse(beat, since);
                    if (beat != mBeat && since < .15f && strength > .1f && (dance > .25f || beat % 4 == 0) && a.Strength[beat] > .2f)
                        musicRings.Add((0, (beat * 47) % 360, a.Strength[beat] * strength * (.35f + .65f * dance)));
                }
                mBeat = beat >= 0 && beat < a.Beats.Length && mFrac < 1 ? beat : -1;
            }
        }
        if (playing && !own)
        {
            (loud, bass, high, dance) = (outside.Loud, outside.Bass, outside.High, outside.Dance);
            if (outside.Period > 0)
            {
                // The beat is told in advance from the last seconds; between two looks it simply runs on.
                // (A little early: the picture needs a moment to be seen, as with songs of one's own.)
                double place = Math.Max(0, (moment + .03 - outside.BeatAt) / outside.Period);
                int beat = outside.Beat + (int)place;
                mFrac = (float)(place - (int)place);
                float since = mFrac * (float)outside.Period;
                kick = MusicAnalysis.Pulse(outside.Strength, outside.Strength, (float)outside.Period, since);
                if (beat != mBeat && mBeat >= 0 && since < .15f && strength > .1f && (dance > .25f || beat % 4 == 0) && outside.Strength > .2f)
                    musicRings.Add((0, beat * 47 % 360, outside.Strength * strength * (.35f + .65f * dance)));
                mBeat = beat;
            }
            else mBeat = -1;
        }
        static float Follow(float v, float goal, float dt) => v + (goal - v) * (1 - MathF.Exp(-dt / (goal > v ? .05f : .2f)));
        mKick = playing ? kick * strength : mKick * MathF.Exp(-dt / .12f);
        mBass = Follow(mBass, bass * strength, dt);
        mHigh = Follow(mHigh, high * strength, dt);
        mLoud = Follow(mLoud, loud * strength, dt * .5f);
        // Let sustained quiet and pauses settle sooner than a change of musical energy.
        bool quiet = !playing || mLoud <= .04f * strength;
        mDance = Follow(mDance, quiet ? 0 : dance * strength, quiet ? dt : dt * .12f);
        if (!playing && musicOn <= 0) { mKick = mBass = mHigh = mLoud = mDance = 0; }
        for (int k = musicRings.Count - 1; k >= 0; k--)
        {
            var ring = musicRings[k];
            ring.T += dt / 1.8f;
            if (ring.T >= 1) musicRings.RemoveAt(k); else musicRings[k] = ring;
        }
        // The minds in the distance only rock softly, once in four beats, each a little after the other.
        for (int i = 1; i < ballDance.Length && i < ballPlace.Length; i++)
        {
            float goal = mBeat >= 0 ? MathF.Sin(MathF.PI / 2 * (mBeat + mFrac) + i * 1.7f) * (mDance * .9f + mLoud * .12f) : 0;
            ballDance[i] += (goal - ballDance[i]) * (1 - MathF.Exp(-6 * dt));
        }
        camera.FovY = 45 * (1 - .016f * mKick * mDance);
    }

    // ---------------------------------------------------------------- Along with what the computer plays

    bool listens;
    SystemSound? system;

    /// <summary>Opens or closes the ear as the person wishes, and says what it hears.</summary>
    (LiveMusic.State, double) ListenAlong()
    {
        if (!listens || !SystemSound.Possible)
        {
            system?.Dispose();
            system = null;
            return default;
        }
        system ??= new SystemSound(() => audio.OwnLoudness);
        return system.Now;
    }

    /// <summary>A reality dances: it hops on every other beat and sways over two, the livelier the music the more.</summary>
    Vector3 DanceOf(Bubble b, Vector3 place, float dt)
    {
        var goal = Vector3.Zero;
        float amount = (mDance * 1.1f + mLoud * .12f) * (1 - .85f * b.Sleep);
        if (mBeat >= 0 && amount > .001f)
        {
            int own = b.Reality.Voice;
            if (((mBeat + own) & 1) == 0) goal.Y = MathF.Sin(MathF.PI * MathF.Min(1, mFrac * 1.25f)) * amount;
            var side = new Vector3(-place.Z, 0, place.X);
            if (side.LengthSquared() > .01f) goal += Vector3.Normalize(side) * MathF.Sin(MathF.PI * (mBeat + mFrac) + own * 2.1f) * amount * .6f;
        }
        b.Dance += (goal - b.Dance) * (1 - MathF.Exp(-18 * dt));
        return b.Dance;
    }

    /// <summary>How much a reality swells with the beat (1 without music).</summary>
    float Swell => 1 + mKick * (.05f + .13f * mDance) + mBass * .05f;

    /// <summary>Rings that run outwards from the Mind, glints for the high notes, a warmer light when it is loud.</summary>
    void DrawMusic3D()
    {
        if (musicOn <= 0 && musicRings.Count == 0) return;
        Rlgl.DisableDepthMask();
        Raylib.BeginBlendMode(BlendMode.Additive);
        var o = wobble[0];
        foreach (var (t, hue, strength) in musicRings)
        {
            float u = 1 - (1 - t) * (1 - t), radius = 4 + 19 * u, fade = (1 - t) * (1 - t) * MathF.Min(1, t * 8);
            var color = Alpha(Raylib.ColorFromHSV(hue, .45f, 1), .85f * strength * fade * (1 - .8f * LookBack));
            for (int k = 0; k < 3; k++) Raylib.DrawCircle3D(o, radius - k * .12f, Vector3.UnitX, 90, Alpha(color, color.A / 255f * (1 - k * .3f)));
        }
        if (mLoud > .01f && MindScale > .5f)
            Radiance(pearl, o, MainRadius * 11, Alpha(new Color(255, 214, 160, 255), (.12f * mLoud + .1f * mKick) * (1 - .8f * LookBack)));
        if (mHigh > .03f)
        {
            if (glints == null)
            {
                var dice = new Random(7);
                glints = Enumerable.Range(0, 130).Select(_ =>
                {
                    float y = (float)dice.NextDouble() * 1.4f - .7f, around = (float)dice.NextDouble() * MathF.Tau, far = 9 + (float)dice.NextDouble() * 26;
                    float flat = MathF.Sqrt(1 - y * y);
                    return (new Vector3(MathF.Cos(around) * flat, y * .7f, MathF.Sin(around) * flat) * far, (float)dice.NextDouble() * MathF.Tau);
                }).ToArray();
            }
            float bright = MathF.Min(1, mHigh);
            foreach (var (place, phase) in glints)
            {
                float twinkle = MathF.Max(0, MathF.Sin(viewTime * 5 + phase * 3));
                float a = bright * twinkle * twinkle * .9f;
                if (a > .03f) SoftDot(place, .28f + .3f * bright, new Color(200, 228, 255, (int)(230 * a)));
            }
        }
        Raylib.EndBlendMode();
        DepthMaskOn();
    }

    // ---------------------------------------------------------------- The window

    void ToggleMusic()
    {
        musicOpen = !musicOpen;
        if (musicOpen) { help = false; ai = false; }
    }

    void TakeDroppedSongs()
    {
        if (!Raylib.IsFileDropped()) return;
        music.Open(Raylib.GetDroppedFiles());
        musicOpen = true; help = false; ai = false;
    }

    static readonly float ListenRow = SystemSound.Possible ? 46 : 0;   // only Windows gives the sound of the computer away
    static readonly float MusicHeight = 386 + ListenRow;
    Rectangle MusicFrame => new(LogicalWidth - Margin - ButtonWidth, LogicalHeight - Margin - ButtonHeight - Gap - MusicHeight, ButtonWidth, MusicHeight);

    /// <summary>The title in the letters the app has: others lose their accents, or become a question mark.</summary>
    static string Legible(string s)
    {
        var known = new HashSet<int>(codepoints);
        var text = new StringBuilder();
        foreach (char c in s.Replace('_', ' '))
        {
            if (known.Contains(c)) { text.Append(c); continue; }
            var plain = c.ToString().Normalize(NormalizationForm.FormD)[0];
            text.Append(known.Contains(plain) ? plain : '?');
        }
        return text.ToString();
    }

    static string FolderName(string path) => Path.GetFileName(Path.TrimEndingDirectorySeparator(path)) is { Length: > 0 } name ? name : path;

    static string Clock(double seconds) => $"{(int)seconds / 60}:{(int)seconds % 60:00}";

    void DrawMusic()
    {
        var frame = MusicFrame;
        float x = frame.X, y = frame.Y, w = frame.Width;
        Panel(x, y, w, frame.Height);
        Text(ListenRow > 0 ? L("Musik", "Music") : L("Eigene Musik", "Your own music"), x + 16, y + 14, 18, Ivory);
        if (RoundButton(x + w - 28, y + 26, Glyph.Close, L("Schließen", "Close"), true, 30)) musicOpen = false;
        if (ListenRow > 0)
        {
            if (Button(x + 16, y + 46, 96, 28, L("Mithören", "Listen"), listens)) { listens = !listens; musicChanged = true; }
            Text(Shorten(Listening(), 12.5f, w - 138), x + 122, y + 53, 12.5f, listens ? Aqua : Gray);
            Raylib.DrawRectangleRec(new Rectangle(x + 16, y + 82, w - 32, 1), Faded(Frame));
            y += ListenRow;
        }

        float half = (w - 32 - 8) / 2;
        if (Button(x + 16, y + 46, half, 28, L("Lieder wählen …", "Choose songs …")) && FileDialog.Possible && choosing == null)
            choosing = FileDialog.Files(WindowHandle(), L("Lieder wählen", "Choose songs"), L("Musik", "Music"), music.Folder);
        if (Button(x + 24 + half, y + 46, half, 28, L("Ordner wählen …", "Choose a folder …")) && FileDialog.Possible && choosing == null)
            choosing = FileDialog.Folder(WindowHandle(), L("Ordner mit Musik wählen", "Choose a folder with music"), music.Folder);
        Text(L("oder zieh Lieder und Ordner in das Fenster", "or drag songs and folders into the window"), x + 16, y + 80, 12.5f, Gray);

        var track = music.Track;
        bool last = !music.Active && music.Folder.Length > 0;   // the folder of last time is a click away
        string title = music.Active ? Legible(music.Title) : last ? L("Zuletzt: ", "Last time: ") + Legible(FolderName(music.Folder)) : L("Noch kein Lied", "No song yet");
        Text(Shorten(title, 15, w - 32), x + 16, y + 102, 15, music.Active ? Aqua : last ? Ivory : Dim);
        string state = choosing != null ? L("Im Auswahlfenster …", "In the file window …")
            : music.Loading ? L("wird gelesen und angehört …", "being read and listened to …")
            : music.Nothing ? L("Dort sind gerade keine Lieder zu finden", "No songs to be found there just now")
            : music.Failed ? L("Eine Datei ließ sich nicht lesen", "One file could not be read")
            : music.Active && music.Count > 1 ? L($"Lied {(music.Shuffle ? music.Turn : music.Index + 1)} von {music.Count}", $"Song {(music.Shuffle ? music.Turn : music.Index + 1)} of {music.Count}")
            : last ? L("Die Wiedergabetaste spielt den Ordner wieder", "The play key plays this folder again")
            : "";
        Text(state, x + 16, y + 122, 12.5f, Gray);
        if (track != null)
        {
            string time = $"{Clock(track.Position)} / {Clock(track.Seconds)}";
            Text(time, x + w - 16 - TextWidth(time, 12.5f), y + 122, 12.5f, Gray);
        }

        // Where the song is; a click or a drag goes there.
        double place = track != null ? track.Position / Math.Max(.01, track.Seconds) : 0;
        if (MusicBar(x + 16, y + 144, w - 32, (float)place, Aqua) is { } there && track != null) music.Seek(there);

        float row = y + 158;
        if (Button(x + 16, row + 4, 96, 28, L("Zufällig", "Shuffle"), music.Shuffle)) { music.Shuffle = !music.Shuffle; musicChanged = true; }
        float middle = x + w / 2;
        if (RoundButton(middle - 46, row + 18, Glyph.Previous, L("Zurück", "Back"), false, 34)) music.Skip(-1);
        if (RoundButton(middle, row + 18, music.Paused || !music.Active ? Glyph.Play : Glyph.Pause, music.Paused ? L("Weiter", "Play") : "Pause", false, 40))
        {
            if (music.Active) music.TogglePause(); else if (!music.Loading) music.OpenLast();
        }
        if (RoundButton(middle + 46, row + 18, Glyph.Next, L("Nächstes Lied", "Next song"), false, 34)) music.Skip(1);
        if (Button(x + w - 112, row + 4, 96, 28, L("Beenden", "Stop"))) music.Stop();

        Text(L("Bewegung", "Movement"), x + 16, y + 214, 13, Ivory);
        float sx = x + 110, sw = w - 110 - 70;
        if (MusicBar(sx, y + 220, sw, musicStrength / MusicSettings.MostMovement, Gold) is { } moved) { musicStrength = MathF.Round((float)moved * 30) / 20; musicChanged = true; }
        string percent = (musicStrength * 100).ToString("0", CultureInfo.InvariantCulture) + " %";
        Text(percent, x + w - 16 - TextWidth(percent, 13), y + 214, 13, Gray);
        DrawTone(x, y + 240, w);
    }

    /// <summary>In a few words: what is heard of the sound of the computer.</summary>
    string Listening()
    {
        if (!listens || system == null) return L("Die Welt tanzt zu dem, was der PC spielt", "The world dances to what the PC plays");
        if (music.Track is { Paused: false }) return L("Dein eigenes Lied geht vor", "Your own song goes first");
        if (system.Failed) return L("Windows gibt gerade keinen Ton weiter", "Windows passes no sound on just now");
        var heard = system.Now.State;
        return !heard.Sounding ? L("Gerade ist es still", "It is quiet just now")
            : heard.Tempo > 0 ? L($"Musik, etwa {heard.Tempo:0} Schläge pro Minute", $"Music, about {heard.Tempo:0} beats a minute")
            : L("Hört zu, noch ohne Takt", "Listening, no beat yet");
    }

    /// <summary>The ten tone controls, each pulled up or down.</summary>
    void DrawTone(float x, float y, float w)
    {
        const float Travel = 64;
        var tone = audio.Tone;
        Text(L("Klang", "Tone"), x + 16, y + 4, 13, Ivory);
        if (Button(x + w - 16 - 70, y, 70, 24, L("Neutral", "Flat"))) { tone.Flat(); musicChanged = true; }
        float left = x + 32, step = (w - 64) / (Equalizer.Bands - 1), top = y + 42;
        for (int k = 0; k < Equalizer.Bands; k++)
        {
            float cx = left + k * step;
            var hit = new Rectangle(cx - 15, top - 9, 30, Travel + 18);
            uiAreasNew.Add(hit);
            bool over = Raylib.CheckCollisionPointRec(Mouse, hit);
            bool held = UiPress && Raylib.IsMouseButtonDown(MouseButton.Left) && Raylib.CheckCollisionPointRec(pressStart, hit);
            if (over || held) pointerHand = true;
            if (held)
            {
                float db = (.5f - Math.Clamp((Mouse.Y - top) / Travel, 0, 1)) * 2 * Equalizer.Most;
                tone[k] = MathF.Abs(db) < 1.2f ? 0 : MathF.Round(db);   // the middle catches
                musicChanged = true;
            }
            float knob = top + Travel * (.5f - tone[k] / (2 * Equalizer.Most)), middle = top + Travel / 2;
            Raylib.DrawRectangleRounded(new Rectangle(cx - 2, top, 4, Travel), 1, 4, Faded(Frame));
            Raylib.DrawRectangleRec(new Rectangle(cx - 7, middle - .5f, 14, 1), Faded(Frame));
            Raylib.DrawRectangleRec(new Rectangle(cx - 2, MathF.Min(knob, middle), 4, MathF.Abs(knob - middle)), Faded(Aqua));
            Raylib.DrawCircleV(new Vector2(cx, knob), over || held ? 7 : 5.5f, Faded(Color.White));
            bool kilo = Equalizer.Hz[k] >= 1000;
            string number = (Equalizer.Hz[k] / (kilo ? 1000 : 1)).ToString("0", CultureInfo.InvariantCulture), label = number + (kilo ? "k" : "");
            if (held || over) Text($"{number} {(kilo ? "kHz" : "Hz")}: {(tone[k] > 0 ? "+" : "")}{tone[k].ToString("0", CultureInfo.InvariantCulture)} dB", x + 76, y + 4, 13, Gray);
            Text(label, cx - TextWidth(label, 11) / 2, top + Travel + 12, 11, held || over ? Ivory : Gray);
        }
    }

    /// <summary>A thin bar with a knob. Returns the place (0 to 1) while it is pressed or dragged.</summary>
    double? MusicBar(float x, float y, float w, float value, Color color)
    {
        var hit = new Rectangle(x - 6, y - 9, w + 12, 20);
        uiAreasNew.Add(hit);
        bool over = Raylib.CheckCollisionPointRec(Mouse, hit);
        bool held = UiPress && Raylib.IsMouseButtonDown(MouseButton.Left) && Raylib.CheckCollisionPointRec(pressStart, hit);
        if (over || held) pointerHand = true;
        Raylib.DrawRectangleRounded(new Rectangle(x, y - 2, w, 4), 1, 4, Faded(Frame));
        Raylib.DrawRectangleRounded(new Rectangle(x, y - 2, MathF.Max(4, w * Math.Clamp(value, 0, 1)), 4), 1, 4, Faded(color));
        Raylib.DrawCircleV(new Vector2(x + w * Math.Clamp(value, 0, 1), y), over || held ? 7 : 5.5f, Faded(Color.White));
        return held ? Math.Clamp((Mouse.X - x) / w, 0, 1) : null;
    }

    static unsafe IntPtr WindowHandle() => (IntPtr)Raylib.GetWindowHandle();
}
