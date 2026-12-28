using System.Numerics;
using Raylib_cs;

namespace MindSim;

/// <summary>
/// Family resemblance in the Afterglow (Windows version, local AI): when the pointer rests on a star, the stars of the
/// lives that drew in the same handwriting (see Dialects.cs) shine up very softly for a moment, the near ones first,
/// however many generations lie between them. Nothing says so anywhere: it is there to be noticed. The same
/// star does it again when the pointer comes back to it.
/// </summary>
partial class View
{
    /// <summary>So long the pointer has to rest on a star, and so long one glow comes and goes (in seconds).</summary>
    const float KinRest = .45f, KinRise = .8f, KinStay = .7f, KinGo = 1.6f;

    int kinLife = -1, kinTracks, kinPreview = -1;
    float kinAge, kinFade;
    readonly List<(int Star, float Wait)> kin = new();

    /// <summary>Follows the pointer: whose family is shown, and how far the glow has come.</summary>
    void FollowKin(int hover, float dt)
    {
        int life = hover >= 0 && hover < Tracks.Count ? Tracks[hover].LifeId : -1;
        kinAge += dt;
        if (life != kinLife)
        {
            // What still glows goes softly before the next family comes.
            kinFade = kin.Count == 0 ? 0 : Math.Max(0, kinFade - dt / .4f);
            if (kinFade > 0 && kinTracks == Tracks.Count) return;
            (kinLife, kinAge, kinFade) = (life, 0, 1);
            FindKin(hover);
        }
        else if (kinTracks != Tracks.Count) FindKin(hover);   // a life has come home meanwhile: the stars have moved on by one place
    }

    void FindKin(int star)
    {
        kin.Clear();
        kinTracks = Tracks.Count;
        if (star < 0 || star >= Tracks.Count || (!LocalAi.Sketching && kinPreview < 0)) return;
        var hand = Tracks[star].Signs;
        if (Tracks[star].Alien || !hand.Distinct) return;
        for (int i = 0; i < Tracks.Count; i++)
            if (i != star && !Tracks[i].Alien && hand.Kin(Tracks[i].Signs))
                kin.Add((i, Math.Min(1.4f, (starPlace[i] - starPlace[star]).Length() * .06f)));
    }

    /// <summary>The glow itself, into the soft light of the stars: "halo" draws one (place, radius, colour, strength).</summary>
    void DrawKin(Func<int, float> radius, Func<Vector2, float, bool> seen, Action<Vector2, float, Color, float> halo)
    {
        if (kin.Count == 0 || kinAge < KinRest) return;
        foreach (var (star, wait) in kin)
        {
            float a = kinAge - KinRest - wait;
            if (a <= 0 || a >= KinRise + KinStay + KinGo || star >= starPoints.Length) continue;
            float glow = Smooth(Math.Clamp(a / KinRise, 0, 1)) * (1 - Smooth(Math.Clamp((a - KinRise - KinStay) / KinGo, 0, 1))) * Smooth(kinFade);
            float r = Math.Max(13, radius(star) * 7.5f);
            var p = starPoints[star];
            if (!seen(p, r)) continue;
            var colour = Mix(starTints[star], Ivory, .45f);
            halo(p, r, colour, .34f * glow);
            halo(p, r * .45f, colour, .4f * glow);
        }
    }

    /// <summary>For a preview picture ("afterglow-kin"): a family MADE UP of every sixth life, with the pointer on one of them.</summary>
    void PreviewKin()
    {
        for (int i = 0; i < Tracks.Count; i++)
            if (i % 6 == 2 && !Tracks[i].Alien) { var s = Tracks[i].Signs; (s.Soft, s.Slant, s.Sparse) = (.8, .7, 0); kinPreview = i; }
        FollowKin(kinPreview, 0);
        kinAge = KinRest + 1.6f;
    }
}
