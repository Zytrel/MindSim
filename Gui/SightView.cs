// What the camera tour shows out in the infinity is named (see TourFar.cs): while the camera rests at a sight, a few
// quiet words below it say what it is. On a round over the sights the passing events of the spiral are named, too.
using System.Numerics;
using Raylib_cs;
using static System.MathF;

namespace MindSim;

partial class View
{
    /// <summary>The sight whose words are shown (it stays while they fade), and how far they are there.</summary>
    Sight? sightShown;
    float sightFade, roundFade;

    /// <summary>The words come when the camera has nearly arrived and go before it leaves. An expanse that is only being born is named once it shows.</summary>
    float SightLight()
    {
        if (farSight is not { } s) return 0;
        float light = Ramp((farTime - farApproach * .72f) / 2.4f) * Ramp((farApproach + farStay - farTime) / 1.6f);
        if (s.Arisen is { } a && Expanses.Of(a.Id) is { } e) light *= Ramp((ExpanseThere(a, e) - .25f) / .4f);
        return light;
    }

    void TendSights(float dt)
    {
        float want = SightLight();
        if (want > 0 && (sightShown == farSight || sightFade <= .01f)) sightShown = farSight;
        if (sightShown != farSight) want = 0;
        sightFade = want >= sightFade ? want : Max(want, sightFade - dt / .7f);
        roundFade = Approach(roundFade, farRound != null, dt / 1.5f);
    }

    /// <summary>Where the scene is free: the panels keep their room while they are shown.</summary>
    (float Left, float Top, float Right, float Bottom) SceneRoom()
    {
        float panels = Smooth(uiFade);
        return (16 + 404 * panels, 16 + 140 * panels, LogicalWidth - 16, LogicalHeight - 28 - 200 * panels);
    }

    bool InFrontOfCamera(Vector3 p) => Vector3.Dot(p - camera.Position, camera.Target - camera.Position) > 0;

    void DrawSightCaption()
    {
        TendSights(Raylib.GetFrameTime());
        if (proof || theses || bookOpen || giftOpen || memoryFade > 0) return;
        if (sightFade <= .01f || sightShown is not { } s || !InFrontOfCamera(s.At)) { DrawFarEvents(null); return; }
        var p = OnScreen(s.At);
        var right = Vector3.Normalize(Vector3.Cross(camera.Target - camera.Position, camera.Up));
        float reach = Vector2.Distance(OnScreen(s.At + right * s.Size), p);
        string label = Caps(s.Label);
        var rows = Wrap(s.Text, 14, 340, 3);
        float w = Max(Max(TextWidth(label, 11), TextWidth(s.Name, 18)), rows.Max(row => TextWidth(row, 14)));
        float h = 18 + 27 + rows.Count * 20 - 3;
        var room = SceneRoom();
        // Below the sight, as near as the free part of the scene allows; the words may lie over its lower rim.
        float y = Min(p.Y + reach * .8f + 18, room.Bottom - h);
        y = Math.Clamp(y, room.Top, Max(room.Top, room.Bottom - h));
        float x = Math.Clamp(p.X, Min(room.Left + w / 2 + 16, LogicalWidth / 2f), Max(room.Right - w / 2 - 16, LogicalWidth / 2f));
        var plate = new Rectangle(x - w / 2 - 18, y - 12, w + 36, h + 24);
        DrawFarEvents(plate);
        float was = drawFade;
        drawFade *= Smooth(sightFade);
        Raylib.DrawRectangleRounded(plate, .42f, 12, Faded(new Color(6, 12, 24, 150)));
        Text(label, x - TextWidth(label, 11) / 2, y, 11, Mix(s.Tint, Gold, .5f));
        Text(s.Name, x - TextWidth(s.Name, 18) / 2, y + 18, 18, Ivory);
        for (int k = 0; k < rows.Count; k++) Text(rows[k], x - TextWidth(rows[k], 14) / 2, y + 45 + k * 20, 14, Gray);
        drawFade = was;
    }

    /// <summary>On a round over the sights: what passes in the spiral meanwhile (the 54 second phrase of DistantLives) is named where it happens.</summary>
    /// <param name="taken">Where the words of a sight stand: nothing is written across them.</param>
    void DrawFarEvents(Rectangle? taken)
    {
        float far = roundFade * Ramp((Remote - 114) / 136);
        if (far <= .01f) return;
        var stars = cosmos.Value;
        int epoch = (int)(viewTime / 54);
        float age = viewTime % 54;
        void Name(Vector3 at, float below, float light, string text)
        {
            if (light <= .01f || !InFrontOfCamera(at)) return;
            var p = OnScreen(at);
            var room = SceneRoom();
            float w = TextWidth(text, 13);
            if (p.X - w / 2 < room.Left || p.X + w / 2 > room.Right || p.Y + below < room.Top || p.Y + below + 18 > room.Bottom) return;
            if (taken is { } t && Raylib.CheckCollisionRecs(t, new Rectangle(p.X - w / 2 - 8, p.Y + below - 6, w + 16, 30))) return;
            Text(text, p.X - w / 2, p.Y + below, 13, Faded(Alpha(Mix(Aqua, Ivory, .55f), .8f * light * far)));
        }
        if (age < 10) Name(stars[epoch * 37 % 192].End, 26, Ramp((age - 1) / 2) * Ramp((10 - age) / 3), L("Eine Geburt in der Ferne", "A birth far away"));
        else if (age is > 12 and < 28)
            Name(Vector3.Lerp(stars[(epoch * 37 + 14) % 192].End, stars[(epoch * 37 + 21) % 192].End, .5f), 22, Sin(PI * (age - 12) / 16), L("Zwei Geister tauschen sich aus", "Two minds in exchange"));
        else if (age > 31)
        {
            // The wave is named at the middle of its arm, so the words stand still while it runs.
            Name(stars[epoch % 6 * 32 + 16].End, 24, Ramp((age - 31) / 2) * Ramp((53 - age) / 3), L("Eine Welle läuft durch die Spirale", "A wave runs through the spiral"));
        }
    }
}
