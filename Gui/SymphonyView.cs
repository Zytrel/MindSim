// The symphony of the Mind in the Afterglow (see Symphony.cs): a round key with a note plays the whole piece,
// movement by movement. Each movement breathes one chord (minor if its lives ended dark) and lets the tones of its
// lives sound; the star of a life that is still in the sky lights up with its tones. A row of small dots shows the
// movements: a click on one goes on from there.
using System.Numerics;
using Raylib_cs;
using static System.MathF;

namespace MindSim;

partial class View
{
    bool tunePlaying;
    List<Movement> tunePiece = new();
    int tuneAt, tuneMotif = -1, tuneNote, tuneStar = -1;
    float tuneWait, tuneFade, tuneLight;
    bool tuneWhole;   // played from the very first movement on, without a jump
    Tones? tuneVoice;
    readonly Dictionary<int, int> tunePlaces = new();

    void StartSymphony(int from = 0)
    {
        tunePiece = book.Piece;
        if (tunePiece.Count == 0) return;
        tunePlaying = true;
        tuneWhole = from == 0;
        tuneAt = Math.Clamp(from, 0, tunePiece.Count - 1);
        tuneMotif = -1; tuneNote = 0; tuneWait = .35f; tuneVoice = null; tuneStar = -1;
        tunePlaces.Clear();
        for (int i = 0; i < Tracks.Count; i++) tunePlaces.TryAdd(Tracks[i].LifeId, i);
    }

    void StopSymphony() => tunePlaying = false;

    /// <summary>The star of the life these tones are of, if it is still in the sky (−1 otherwise).</summary>
    int StarOf(Tones t) =>
        tunePlaces.TryGetValue(t.Life, out int i) && i < Tracks.Count && Tracks[i].Voice == t.Voice && Tracks[i].Life.SubjectiveTime == t.Cycles ? i : -1;

    /// <summary>The piece stands a little above the other quiet sounds (the same in js/afterglow.js).</summary>
    const float Presence = 1.6f;

    void UpdateSymphony(float dt)
    {
        tuneFade = settled ? (tunePlaying ? 1 : 0) : Approach(tuneFade, tunePlaying, dt / .5f);
        tuneLight = Max(0, tuneLight - dt / 1.5f);
        if (!tunePlaying) return;
        if (audio.Muted || !inMemory) { StopSymphony(); return; }
        if ((tuneWait -= dt) > 0) return;
        var m = tunePiece[tuneAt];
        var tones = m.Motifs;
        if (tuneMotif < 0)
        {
            // The movement begins with its chord: the same breath as in the simulation, in minor if its lives ended dark.
            var chord = Sfx.PadI + 2 * Synth.ChordAt(tuneAt) + (m.Mood < -.1f ? 1 : 0);
            if (audio.Loaded(chord)) audio.Play(chord, .85f * Presence);
            tuneMotif = 0; tuneNote = 0; tuneWait = 1.1f;
            return;
        }
        if (tuneMotif >= tones.Count)
        {
            if (tuneAt + 1 >= tunePiece.Count)
            {
                // The piece has been heard to its end (for now: it keeps growing).
                if (tuneWhole) scout.Note("tune.heard");
                StopSymphony();
                return;
            }
            tuneAt++; tuneMotif = -1; tuneWait = 1.4f;
            return;
        }
        var t = tones[tuneMotif];
        bool dark = t.Mood < Symphony.Dark;
        if (tuneNote == 0) { tuneVoice = t; tuneStar = StarOf(t); }
        float most = Max(1, tones.Max(x => x.Insight)), weight = .6f + .4f * Math.Clamp(t.Insight / most, 0, 1);
        float pan = tuneStar >= 0 && tuneStar < starPoints.Length && starPoints[tuneStar] != Vector2.Zero
            ? Math.Clamp(starPoints[tuneStar].X / LogicalWidth - .5f, -.5f, .5f) : (tuneMotif % 2 == 0 ? -.22f : .22f);
        audio.Play(Sfx.Signature, Presence * weight * (1 - .14f * tuneNote), pan, Symphony.Pitch(t, tuneNote));
        // Harmony, an ability of the Mind: the life before it in the movement sings along, quietly (see Abilities.cs).
        if (Harmony && tuneMotif > 0)
        {
            float own = Symphony.Pitch(t, tuneNote), other = Symphony.Pitch(tones[tuneMotif - 1], tuneNote);
            audio.Play(Sfx.Signature, .3f * Presence * weight * (1 - .14f * tuneNote), -pan * .6f, MathF.Abs(other - own) < .01f ? other / 2 : other);
        }
        tuneLight = 1;
        if (++tuneNote < 3) tuneWait = dark ? .74f : .56f;
        else { tuneNote = 0; tuneMotif++; tuneWait = dark ? 1.5f : 1.25f; }
    }

    /// <summary>The round key in the row at the top right (only once the piece has a tone).</summary>
    bool SymphonyKey(float x)
    {
        if (book.Movements.Count == 0 && book.OpenMovement is not { Lives: > 0 }) return false;
        if (RoundButton(x, 46, Glyph.Note, tunePlaying ? L("Symphonie anhalten", "Stop the symphony") : L("Die Symphonie des Geistes anhören", "Listen to the Mind’s symphony"), active: Smooth(tuneFade)))
        {
            if (tunePlaying) StopSymphony();
            else
            {
                if (audio.Muted) ToggleSound();
                StartSymphony();
            }
        }
        return true;
    }

    /// <summary>What is sounding: the movement, whose tones, the row of movements, and the light on the star.</summary>
    void DrawSymphony(float w)
    {
        float fade = Smooth(tuneFade);
        if (fade <= 0 || tunePiece.Count == 0) return;
        int at = Math.Clamp(tuneAt, 0, tunePiece.Count - 1);
        var m = tunePiece[at];
        float mid = w / 2;
        bool open = m == book.OpenMovement;
        Centered(L("D I E   S Y M P H O N I E   D E S   G E I S T E S", "T H E   M I N D ’ S   S Y M P H O N Y"), mid, 26, 13, Alpha(Bands[0], fade));
        string lives = m.Lives == 1 ? L("1 Leben", "1 life") : L($"{m.Lives} Leben", $"{m.Lives} lives");
        string days = Day(m.From) == Day(m.To) ? Day(m.From) : L($"{Day(m.From)} bis {Day(m.To)}", $"{Day(m.From)} to {Day(m.To)}");
        Centered(L($"Satz {at + 1}", $"Movement {at + 1}") + $"   ·   {lives}   ·   " + (open ? L("wächst noch", "still growing") : days), mid, 46, 16, Alpha(Ivory, fade));
        if (tuneVoice is { } t && tuneLight > 0)
        {
            string who = L(t.Who?.De ?? "", t.Who?.En ?? "") + (t.Path != null ? "   ·   " + L(t.Path.De, t.Path.En) : "");
            Centered(who, mid, 71, 15, Alpha(Mix(Gold, Ivory, .35f), fade * Smooth(Min(1, tuneLight * 1.6f))));
        }
        // The movements as a row of dots (the growing one is a small ring); a click goes on from there.
        int n = tunePiece.Count;
        float gap = Min(11, Min(560, w - 520) / Max(1, n)), left = mid - gap * (n - 1) / 2, y = 101;
        var row = new Rectangle(left - 8, y - 9, gap * (n - 1) + 16, 18);
        bool over = tunePlaying && Raylib.CheckCollisionPointRec(Mouse, row);
        int aimed = over ? Math.Clamp((int)Round((Mouse.X - left) / Max(.01f, gap)), 0, n - 1) : -1;
        if (tunePlaying) uiAreasNew.Add(row);
        if (over) pointerHand = true;
        for (int k = 0; k < n; k++)
        {
            var p = new Vector2(left + gap * k, y);
            bool now = k == at, growing = tunePiece[k] == book.OpenMovement;
            var ink = now ? Ivory : k == aimed ? Gold : tunePiece[k].Mood < -.1f ? Bands[2] : Bands[0];
            float size = now ? 2.9f : k == aimed ? 2.6f : Min(1.9f, gap * .32f);
            if (now) Glow(p, 11, Gold, .5f * fade);
            if (growing && !now) Ring(p, size + .6f, 1, Alpha(ink, .75f * fade));
            else Dot(p, size, Alpha(ink, (now ? 1 : k < at ? .75f : .45f) * fade));
        }
        if (aimed >= 0)
        {
            Hint(Math.Clamp(left + gap * aimed, 120, w - 120), y + 34, L($"Satz {aimed + 1}", $"Movement {aimed + 1}"), fade);
            if (Clicked(row)) { audio.Play(Sfx.Click); StartSymphony(aimed); }
        }
        // The star of the life whose tones are sounding.
        if (tuneStar >= 0 && tuneStar < starPoints.Length && tuneLight > 0 && starPoints[tuneStar] != Vector2.Zero)
        {
            var p = starPoints[tuneStar];
            float light = Smooth(tuneLight) * fade;
            Glow(p, 38, Gold, .55f * light);
            Ring(p, 15 + 9 * (1 - tuneLight), 1.2f, Alpha(Gold, .85f * light));
        }
    }

    /// <summary>For a preview picture: the piece as it is, sounding in its first movement.</summary>
    void PreviewSymphony()
    {
        StartSymphony();
        if (!tunePlaying) return;
        tuneFade = 1;
        var tones = tunePiece[tuneAt].Motifs;
        tuneMotif = Math.Min(1, tones.Count - 1); tuneNote = 1;
        tuneVoice = tones[tuneMotif]; tuneStar = StarOf(tuneVoice); tuneLight = .9f;
    }
}
