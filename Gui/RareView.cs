// How the rare realities show (see Rare.cs and RareArchive.cs). In the scene a rare reality wears two thin rings of
// pale gold; the dreamer lies in the blue of sleep and shows its dreams, the finder of colours is grey and gains its
// colour, and every moment of the sounding one is a quiet tone. In the Afterglow the rare realities of the archive
// stay in the sky for good, even those of an earlier world, each with its rings; a round key leads from one to the
// next, and above the life of the chosen one stands the sentence that says its rule.
using System.Numerics;
using Raylib_cs;
using static System.MathF;

namespace MindSim;

partial class View
{
    static readonly Color RareGold = new(250, 226, 170, 255);

    /// <summary>A colour with only so much of its colour left (0: grey).</summary>
    static Color Pale(Color c, float colour)
    {
        if (colour >= 1) return c;
        byte grey = (byte)Math.Clamp(.3f * c.R + .52f * c.G + .18f * c.B + 14, 0, 255);
        return Mix(new Color(grey, grey, grey, c.A), c, Math.Clamp(colour, 0, 1));
    }

    /// <summary>Two thin rings around a rare reality, turning slowly against each other.</summary>
    void DrawRareRings(Bubble b, float rad)
    {
        var gold = Alpha(RareGold, (.3f + .1f * Sin(viewTime * .9f + b.Phase)) * b.Size * (1 - .8f * LookBack));
        Raylib.DrawCircle3D(b.Position, rad * 1.2f, new Vector3(1, .35f, 0), 74 + viewTime * 9, gold);
        Raylib.DrawCircle3D(b.Position, rad * 1.2f, new Vector3(.2f, 0, 1), 62 - viewTime * 7, gold);
    }

    /// <summary>The sounding one: every new moment is a quiet tone of its voice, a low one where the moment was hard.</summary>
    void HearRare(Bubble b)
    {
        var i = b.Reality;
        int count = i.Moments.Count;
        if (b.HeardMoments >= count) { b.HeardMoments = count; return; }
        if (i.Rarity == Rarity.Music && !theses && !audio.Muted && IntroDone)
        {
            var m = i.Moments[^1];
            int step = Symphony.Notes(i.Voice)[count % 3];
            PlayAt(Sfx.Signature, b.Position, b, .3f + .3f * (float)m.Strength, Pow(2, (Symphony.Scale[step] - (m.Good ? 0 : 12)) / 12f));
        }
        b.HeardMoments = count;
    }

    // ----- the Afterglow -----

    List<MemoryStar>? skyAll;
    (int Own, MemoryStar? Newest, Book? Book, int Rare, RareLife? RareNewest) skyOf;

    /// <summary>
    /// The stars of the Afterglow: every life of this world, and behind them the rare realities the book keeps from
    /// an earlier one (on Windows a world without a collection begins anew with every start, the book stays).
    /// </summary>
    List<MemoryStar> Tracks
    {
        get
        {
            // Asked for many times a picture (for every star in view): the usual answer must cost nothing, so what
            // builds the list stands in a method of its own.
            var own = mind.Archive;
            var rare = book.Rare;
            if (rare.Count == 0) return own;
            var newest = own.Count > 0 ? own[0] : null;
            if (skyAll != null && skyOf.Own == own.Count && ReferenceEquals(skyOf.Newest, newest) && ReferenceEquals(skyOf.Book, book)
                && skyOf.Rare == rare.Count && ReferenceEquals(skyOf.RareNewest, rare[0])) return skyAll;
            skyOf = (own.Count, newest, book, rare.Count, rare[0]);
            return skyAll = WithGuests(own, rare);
        }
    }

    static List<MemoryStar> WithGuests(List<MemoryStar> own, IReadOnlyList<RareLife> rare)
    {
        static (int, string, int, int) Life(MemoryStar s) => (s.LifeId, s.Life.Reality.De, s.Life.SubjectiveTime, s.Events.Count);
        var there = own.Select(Life).ToHashSet();
        // A guest gets a number of its own, and what it had of other lives of its world stays behind: those are not here.
        var guests = rare.Where(r => !there.Contains(Life(r.Star))).Select(r => r.Star with
        {
            Guest = true, Number = 0, LifeId = -1 - (int)(r.At.Ticks / TimeSpan.TicksPerSecond % 100_000_000),
            Events = r.Star.Events.Select(e => e.Origin == null ? e : e with { Origin = null }).ToList(),
        }).ToList();
        return guests.Count == 0 ? own : own.Concat(guests).ToList();
    }

    float rareKeyFade;

    /// <summary>The rings of a rare reality around its star in the Afterglow.</summary>
    void DrawRareStar(Vector2 p, float reach, float alpha)
    {
        if (alpha <= .01f) return;
        float t = viewTime * .5f;
        for (int k = 0; k < 2; k++)
        {
            // An ellipse that turns slowly: the two lean against each other.
            float lean = (k == 0 ? .6f : -.6f) + (k == 0 ? t : -t) * .35f, a = reach, b = a * .4f;
            Vector2 last = default;
            for (int j = 0; j <= 28; j++)
            {
                float u = j * Tau / 28, x = a * Cos(u), y = b * Sin(u);
                var q = p + new Vector2(x * Cos(lean) - y * Sin(lean), x * Sin(lean) + y * Cos(lean));
                if (j > 0) Raylib.DrawLineEx(last, q, 1.05f, Alpha(RareGold, .8f * alpha));
                last = q;
            }
        }
    }

    /// <summary>The round key of the Afterglow that leads to the next rare reality in the sky. False: there is none.</summary>
    bool RareKey(float x)
    {
        var tracks = Tracks;
        if (!tracks.Any(t => t.Rarity != Rarity.None)) return false;
        bool here = starIndex < tracks.Count && tracks[starIndex].Rarity != Rarity.None;
        rareKeyFade = Approach(rareKeyFade, here, Raylib.GetFrameTime() / .4f);
        // While one has come home that you have not visited yet, the key carries the small star and leads to that one first.
        int waiting = book.RareNews ? NewestRare() : -1;
        if (book.RareNews && waiting < 0) book.LookAtRare();   // nothing to lead to: no star stays lit for it
        if (RoundButton(x, 46, Glyph.Rare, waiting >= 0 ? L("Zur seltenen Realität, die zuletzt heimkam", "To the rare reality that came home last") : L("Zur nächsten seltenen Realität", "To the next rare reality"), active: Smooth(rareKeyFade)))
        {
            if (waiting >= 0) SelectStar(waiting, 0);
            else
                for (int k = 1; k <= tracks.Count; k++)
                {
                    int next = (starIndex + k) % tracks.Count;
                    if (tracks[next].Rarity == Rarity.None) continue;
                    SelectStar(next, 0);
                    break;
                }
            book.LookAtRare();
        }
        else if (waiting >= 0) NewMark(x + 15, 46 - 15);
        return true;
    }

    /// <summary>Where the rare reality that came home last is in the sky, or -1.</summary>
    int NewestRare()
    {
        if (book.Rare.Count == 0) return -1;
        // One of an earlier world is a guest in this sky and has another number there: it is known by its life.
        var newest = book.Rare[0].Star;
        return Tracks.FindIndex(t => t.Rarity == newest.Rarity && t.Life.SubjectiveTime == newest.Life.SubjectiveTime && t.Events.Count == newest.Events.Count && t.Life.Reality.De == newest.Life.Reality.De);
    }

    /// <summary>What stands above the life of a rare reality: its name and the sentence that says its rule.</summary>
    static string RareLine(MemoryStar star)
    {
        var kind = Rare.Of(star.Rarity);
        return $"{kind.Name}   ·   {kind.Rule}";
    }

    /// <summary>A small star on the "Afterglow" button is also there while a rare reality has come home that you have not visited yet.</summary>
    bool RareWaits => book.RareNews;

    /// <summary>For a preview picture: the Afterglow with a rare reality of the archive chosen.</summary>
    void PreviewRare(string? which)
    {
        var tracks = Tracks;
        int index = tracks.FindIndex(t => t.Rarity != Rarity.None && (which == null || Rare.Id(t.Rarity) == which));
        if (index < 0) index = tracks.FindIndex(t => t.Rarity != Rarity.None);
        if (index >= 0) { SelectStar(index); rareKeyFade = 1; }
    }
}
