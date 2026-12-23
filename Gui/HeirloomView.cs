// The most precious gift in the Afterglow (see Heirlooms.cs): beside the controls of a life's trail a small candle
// gives the chosen moment to the Mind. Where a memory has been passed on, the stations of its journey are joined by
// golden arcs (see MemoryEchoes.cs) and the candle is lit; a click on it goes on to the next station.
using System.Numerics;
using Raylib_cs;
using static System.MathF;

namespace MindSim;

partial class View
{
    float giftButtonFade, giftButtonLit, afterglowGlow;

    /// <summary>Where the stations of a journey are in the sky: for each one its star and its moment, or (-1, -1) if that life is not there.</summary>
    List<(int Star, int Moment)> Stations(Heirloom h, Dictionary<int, int> places)
    {
        var found = new List<(int, int)>();
        for (int k = 0; k < h.Journey.Count; k++)
        {
            (int, int) at = (-1, -1);
            if (places.TryGetValue(h.Journey[k].LifeId, out int star))
                for (int j = 0; j < Tracks[star].Events.Count; j++)
                    if (Book.IsStation(h.Journey[k], k, Tracks[star].Events[j])) { at = (star, j); break; }
            found.Add(at);
        }
        return found;
    }

    /// <summary>The journeys become golden arcs between the stars of the lives that carried a memory (a life that is not in the sky is passed over).</summary>
    void IndexHeirlooms(Dictionary<int, int> places)
    {
        foreach (var h in book.Heirlooms)
        {
            (int Star, int Moment) last = (-1, -1);
            foreach (var at in Stations(h, places))
            {
                if (at.Star < 0) continue;
                linkedTicks.TryAdd(at, new());
                linkedTicks[at].Gift = true;
                if (last.Star >= 0 && last.Star != at.Star) memoryLinks.Add(new(last.Star, last.Moment, at.Star, at.Moment) { Gift = true, Bend = .5f });
                last = at;
            }
        }
    }

    /// <summary>The candle at the end of the trail's controls: give this moment to the Mind, or see where it has gone.</summary>
    void DrawGiftButton(float x, float y, float width, float h)
    {
        var track = Tracks[starIndex];
        int moment = Math.Clamp(momentIndex, 0, track.Events.Count - 1);
        var at = track.Events.Count > 0 ? book.HeirloomAt(track.LifeId, track.Events[moment]) : null;
        bool free = book.HeirloomWaiting == null, shown = !track.Alien && track.Events.Count > 0;
        float dt = Min(.05f, Raylib.GetFrameTime());
        giftButtonFade = settled ? (shown ? 1 : 0) : Approach(giftButtonFade, shown, dt / .28f);
        giftButtonLit = settled ? (at != null ? 1 : 0) : Approach(giftButtonLit, at != null, dt / .3f);
        float fade = .3f + .7f * Smooth(giftButtonFade), lit = Smooth(giftButtonLit);
        var area = new Rectangle(x, y, width, h);
        bool over = shown && Raylib.CheckCollisionPointRec(Mouse, area);
        uiAreasNew.Add(area);
        bool can = shown && (at != null || free);
        if (over && can) pointerHand = true;
        float hover = Hover(("transport", 4), over);
        var candle = Bands[0];
        var ink = Mix(Mix(Gray, candle, Max(lit, can ? .6f : 0)), Ivory, hover * .7f);
        float cx = x + width / 2, cy = y + h / 2;
        if (lit > 0)
        {
            Raylib.DrawRectangleRounded(new Rectangle(x + 3, y + 4, width - 6, h - 8), 1, 10, FadedUi(Alpha(candle, .15f * lit)));
            Glow(new(cx, cy - 6), 12, candle, .55f * lit * (.8f + .2f * Sin(viewTime * 2.3f)));
        }
        DrawGlyph(new(cx, cy), .78f, Glyph.Candle, FadedUi(Alpha(ink, fade * (can ? 1 : .5f))));
        if (!shown) return;
        string hint;
        if (at is { } station)
        {
            var journey = station.Of.Journey;
            int lives = journey.Count - 1;
            hint = station.Step > 0
                ? L($"Vom Geist weitergegeben: Leben {station.Step} von {lives} seit {journey[0].Who?.De}", $"Passed on by the Mind: life {station.Step} of {lives} since {journey[0].Who?.En}")
                : station.Of.Waiting ? L("Dem Geist mitgegeben, noch bei keinem Kind. Klick: zurücknehmen", "Given to the Mind, with no child yet. Click: take it back")
                : L($"Dem Geist mitgegeben am {Day(journey[0].At)}, seitdem in {lives} Leben", $"Given to the Mind on {Day(journey[0].At)}, in {lives} {(lives == 1 ? "life" : "lives")} since");
            if (!station.Of.Waiting) hint += L(" · Klick: nächste Station", " · Click: next station");
        }
        else hint = free ? L("Diese Erinnerung dem Geist mitgeben", "Give this memory to the Mind")
            : L("Eine Erinnerung ist noch unterwegs zu ihrem ersten Kind", "A memory is still on its way to its first child");
        if (hover > 0) Hint(Math.Clamp(cx, 190, LogicalWidth - 190), y, hint, hover);
        if (!Clicked(area) || !can) return;
        if (at is { } here)
        {
            if (here.Of.Waiting) { book.TakeBack(); audio.Play(Sfx.Click); IndexEchoes(); return; }
            // On to the next station that is in the sky (after the last one, back to where it began).
            var places = new Dictionary<int, int>();
            for (int i = 0; i < Tracks.Count; i++) places.TryAdd(Tracks[i].LifeId, i);
            var stations = Stations(here.Of, places);
            for (int k = 1; k <= stations.Count; k++)
            {
                var next = stations[(here.Step + k) % stations.Count];
                if (next.Star < 0 || next == (starIndex, moment)) continue;
                audio.Play(Sfx.Click);
                SelectStar(next.Star, next.Moment);
                return;
            }
            return;
        }
        if (scout.Entrust(track, moment) == null) return;
        audio.Play(Sfx.Light, .5f, 0, 1.06f);
        IndexEchoes();
    }

    /// <summary>A small star on the "Afterglow" button while a memory has been passed on that you have not looked for yet.</summary>
    void AfterglowMark(float x, float y)
    {
        afterglowGlow = Max(0, afterglowGlow - Raylib.GetFrameTime() / 5);
        if (!(book.HeirloomNews || RareWaits) || inMemory) return;
        float pulse = .5f + .5f * Sin(viewTime * 1.6f), glow = Smooth(Math.Clamp(afterglowGlow, 0, 1));
        var p = new Vector2(x, y);
        Raylib.DrawCircleGradient(p, 7 + 6 * glow, Faded(Alpha(Gold, .22f + .3f * glow)), Alpha(Gold, 0));
        Raylib.DrawCircleV(p, 2.2f + .5f * pulse + glow, Faded(Alpha(Gold, .75f + .25f * pulse)));
    }

    /// <summary>For a preview picture: a journey through three lives, MADE UP from the lives in the sky.</summary>
    void PreviewHeirloom()
    {
        var human = Enumerable.Range(0, Tracks.Count).Where(i => !Tracks[i].Alien && !Tracks[i].IsThis && Tracks[i].Events.Count > 6).ToList();
        if (human.Count < 4) return;
        int[] stars = { human[^1], human[human.Count * 2 / 3], human[human.Count / 3], human[0] };
        var from = Tracks[stars[0]];
        int source = Enumerable.Range(0, from.Events.Count).FirstOrDefault(j => View.SymbolName(from.Events[j].Text) is "melody" or "guitar", from.Peak);
        if (scout.Entrust(from, source) is not { } h) return;
        for (int k = 1; k < stars.Length; k++)
        {
            var track = Tracks[stars[k]];
            var events = track.Events.ToList();
            int j = Math.Min(2, events.Count - 1);
            var line = Heirlooms.Line(h);
            events[j] = events[j] with { Text = line, Good = true };
            Tracks[stars[k]] = track with { Events = events };
            h.Journey.Add(new(track.LifeId, events[j].Time, DateTime.Now, book.Lives + 150 * k, track.Life.Reality, track.Life.LifePath, line));
        }
        IndexEchoes();
        SelectStar(stars[2], Math.Min(2, Tracks[stars[2]].Events.Count - 1));
    }
}
