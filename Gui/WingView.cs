// The butterfly effect in the picture (see Wings.cs). A reality whose one decision is open carries a sign: a small
// butterfly in a round frame. It sits at the rim of the sphere in the scene and beside the name in the list of the
// realities, still and quiet, so it is found at a glance (the small star stays the sign for something new). Whoever
// points at that reality gets a small card with the two ways and may decide. Nothing waits for it: after a few cycles the reality decides by itself and the butterfly flies off.
// In the Afterglow a decision and its late effects carry a small butterfly below their tick (golden when the hand
// of whoever watches made it), a line says where a moment came from, a round key leads from one to the other, and
// the star of a life you touched has a butterfly beside it.
using System.Numerics;
using Raylib_cs;
using static System.MathF;

namespace MindSim;

partial class View
{
    /// <summary>The pale green of a brimstone butterfly; what a hand decided is golden.</summary>
    static readonly Color WingTint = new(176, 236, 196, 255);
    static Color WingInk(bool byHand) => byHand ? Gold : WingTint;

    /// <summary>A small butterfly: four wings and a body. "open" (0 to 1) is how far the wings are spread.</summary>
    static void Butterfly(Vector2 p, float size, float open, Color ink, float tilt = 0)
    {
        if (ink.A == 0) return;
        float c = Cos(tilt), s = Sin(tilt), spread = .25f + .75f * Math.Clamp(open, 0, 1);
        Vector2 At(float x, float y) => p + new Vector2(x * c - y * s, x * s + y * c) * size;
        void Wing(float x0, float y0, float x1, float y1)
        {
            var a = At(0, 0); var b = At(x0 * spread, y0); var d = At(x1 * spread, y1);
            // Raylib only fills a triangle whose corners run counter-clockwise.
            if ((b.X - a.X) * (d.Y - a.Y) - (b.Y - a.Y) * (d.X - a.X) > 0) (b, d) = (d, b);
            Raylib.DrawTriangle(a, b, d, ink);
        }
        foreach (int side in stackalloc[] { -1, 1 })
        {
            Wing(side * .95f, -1f, side * 1.05f, -.12f);
            Wing(side * .98f, -.12f, side * .55f, .82f);
        }
        Raylib.DrawLineEx(At(0, -.55f), At(0, .6f), Max(1, size * .16f), new Color(ink.R, ink.G, ink.B, (byte)(ink.A * .9f)));
    }

    /// <summary>
    /// The sign of an open decision: a butterfly in a round frame, the same in the scene and in the list. It does not
    /// fly about; only its wings move, slowly.
    /// </summary>
    void ForkSign(Vector2 p, float radius, float light, float phase = 0)
    {
        if (light <= .01f) return;
        Raylib.DrawCircleV(p, radius, Faded(new Color(9, 16, 30, (int)(200 * light))));
        Raylib.DrawRing(p, radius - 1.25f, radius, 0, 360, 40, Faded(Alpha(WingTint, .78f * light)));
        Butterfly(p + new Vector2(0, radius * .06f), radius * .66f, .78f + .22f * Sin(viewTime * 2.4f + phase), Faded(Alpha(WingTint, light)));
    }

    // The card of the open decision: one at a time, it fades in and out and keeps its last content while it goes.
    Bubble? forkBubble;
    Fork? forkShown;
    float forkFade;
    bool forkPinned;   // only for a preview picture: the card stays without a pointer
    Rectangle forkArea;
    readonly Dictionary<Bubble, float> flutters = new();

    /// <summary>The signs at the realities with an open decision. They belong to the labels of the scene: below the panels,
    /// a little brighter at the reality that is pointed at or selected, dimmed behind a sphere that stands in front and gone behind the Mind.</summary>
    void DrawFlutters()
    {
        float dt = Min(.1f, Raylib.GetFrameTime());
        bool shown = Remote <= 135;
        var forward = Vector3.Normalize(camera.Target - camera.Position);
        var side = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitY) + new Vector3(.001f, 0, 0));
        var above = Vector3.Cross(side, forward);
        foreach (var b in bubbles.Values)
        {
            bool open = shown && b.Reality.Fork != null && !b.Returning;
            flutters.TryGetValue(b, out float was);
            float now = Approach(was, open, dt / (open ? .8f : .5f));
            if (now <= 0) { flutters.Remove(b); continue; }
            flutters[b] = now;
            if (Vector3.Dot(b.Position - camera.Position, forward) <= 0) continue;
            var (middle, radius) = ScreenCircle(b);
            if (radius < 1) continue;
            // It sits at the upper right of the sphere, just outside its ring of life, always at the same place.
            float light = Smooth(now) * FarFade;
            var p = middle + new Vector2(Cos(-.75f), Sin(-.75f)) * (radius * 1.17f + 13)
                    + new Vector2(0, -(1 - Smooth(now)) * 14);   // it comes down to the sphere and rises away from it
            // Where it sits in the scene: the Mind hides it, and a sphere in front of it lets it through only dimly.
            float perPixel = Bubble.Radius * b.Size / radius;
            if (!InFront(b.Position + (side * (p.X - middle.X) - above * (p.Y - middle.Y)) * perPixel)) continue;
            float depth = Vector3.DistanceSquared(b.Position, camera.Position), covered = 0;
            foreach (var other in bubbles.Values)
            {
                if (other == b || other.Returning || other.Size < .3f || Vector3.DistanceSquared(other.Position, camera.Position) >= depth) continue;
                var (m, r) = ScreenCircle(other);
                covered = Max(covered, Math.Clamp((r - Vector2.Distance(p, m)) / 6, 0, 1));
            }
            bool close = b == selected || hoverCard?.Reality == b.Reality || forkBubble == b && forkFade > 0;
            light *= (close ? 1 : .8f) * (1 - .7f * covered);
            ForkSign(p, Math.Clamp(radius * .2f, 11, 14), light, b.Phase * 5);
        }
        foreach (var gone in flutters.Keys.Where(b => !bubbles.ContainsValue(b)).ToList()) flutters.Remove(gone);
    }

    /// <summary>The card of the open decision at the reality that is pointed at. It does not come up on its own: a selected reality
    /// shows it like any other, while the pointer rests on it.</summary>
    void DrawForks()
    {
        float dt = Min(.1f, Raylib.GetFrameTime());
        bool shown = Remote <= 135;

        // Which card: the one the pointer rests on, else the reality the pointer is over.
        Bubble? want = forkPinned && shown ? forkBubble : null;
        if (want == null && shown && !inputOff && !draggingCamera)
        {
            bool onCard = forkFade > 0 && forkBubble?.Reality.Fork != null
                && Raylib.CheckCollisionPointRec(Mouse, new Rectangle(forkArea.X - 14, forkArea.Y - 22, forkArea.Width + 28, forkArea.Height + 36));
            if (onCard) want = forkBubble;
            else if (!uiAreasNew.Any(f => Raylib.CheckCollisionPointRec(Mouse, f))
                     && PickAt(Raylib.GetScreenToWorldRay(Raylib.GetMousePosition(), camera)).Bubble is { Reality.Fork: not null } over) want = over;
        }
        bool swap = want != null && forkBubble != null && want != forkBubble && forkFade > 0;
        forkFade = Approach(forkFade, want != null && !swap, dt / (swap ? .15f : .3f));
        if (want != null && (!swap || forkFade == 0)) { forkBubble = want; forkShown = want.Reality.Fork; }
        if (forkFade <= 0 || forkBubble is not { } at || forkShown is not { } fork) { if (forkFade <= 0) forkBubble = null; return; }
        if (!bubbles.ContainsValue(at)) { forkBubble = null; forkFade = 0; return; }

        var choice = fork.Choice;
        const float w = 318;
        var lines = Wrap(choice.Text.ToString(), 16, w - 32 - 30, 3);
        float h = 16 + lines.Count * 21 + 10 + 34 + 12 + 16 + 12;
        var circle = ScreenCircle(at);
        float x = Math.Clamp(circle.Middle.X - w / 2, Margin + LeftWidth + Gap, MathF.Max(Margin + LeftWidth + Gap, LogicalWidth - Margin - w - (selected != null ? RightWidth + Gap : 0)));
        float y = circle.Middle.Y + circle.Radius + 12;
        if (y + h > LogicalHeight - Margin - ButtonHeight - Gap) y = circle.Middle.Y - circle.Radius - 12 - h;
        y = Math.Clamp(y, Margin, MathF.Max(Margin, LogicalHeight - Margin - h));
        forkArea = new Rectangle(x, y, w, h);
        bool live = at.Reality.Fork == fork;
        bool before = inputOff;
        if (!live) inputOff = true;
        Faded(Smooth(forkFade), () =>
        {
            Panel(x, y, w, h, .93f);
            Butterfly(new Vector2(x + w - 24, y + 22), 8, .5f + .5f * Sin(viewTime * 5), Faded(Alpha(WingTint, .9f)), .2f);
            float ty = y + 14;
            foreach (string line in lines) { Text(line, x + 16, ty, 16, Ivory); ty += 21; }
            ty += 8;
            float half = (w - 32 - 10) / 2;
            for (int option = 0; option < 2; option++)
                if (Button(x + 16 + option * (half + 10), ty, half, 34, choice.Of(option).Label.ToString()) && live) mind.Decide(at.Reality, option);
            ty += 34 + 10;
            Text(Shorten(L("Sonst entscheidet die Realität gleich von allein.", "Otherwise the reality will soon decide by itself."), 13, w - 32), x + 16, ty, 13, Gray);
        });
        inputOff = before;
    }

    // ---------------------------------------------------------------- Afterglow

    /// <summary>The stars of lives in which a hand decided (indexed with the echoes, see MemoryEchoes.cs).</summary>
    readonly HashSet<int> wingStars = new();

    void IndexWings()
    {
        wingStars.Clear();
        var tracks = Tracks;
        for (int i = 0; i < tracks.Count; i++)
        {
            var events = tracks[i].Events;
            for (int j = 0; j < events.Count; j++)
                if (events[j].Wing is { ByHand: true, After: false }) { wingStars.Add(i); break; }
        }
    }

    /// <summary>The butterfly beside the star of a life you touched.</summary>
    void DrawWingStar(Vector2 p, float reach, float alpha)
    {
        if (alpha <= .01f) return;
        Butterfly(p + new Vector2(reach * .8f, -reach * .8f), Math.Clamp(reach * .42f, 3.2f, 8), .75f + .25f * Sin(viewTime * 2.2f + p.X * .05f), Alpha(Gold, .9f * alpha), .5f);
    }

    /// <summary>The moment in the same life that belongs to this one: the late effect of a decision, or the decision of a late effect. -1: none (yet, or it went to another reality).</summary>
    static int WingPartner(MemoryStar life, int moment)
    {
        if (moment < 0 || moment >= life.Events.Count || life.Events[moment].Wing is not { } wing) return -1;
        if (wing.After) return life.Events[moment].Origin == null ? Reality.TurnOf(life.Events) : -1;
        for (int k = moment + 1; k < life.Events.Count; k++)
            if (life.Events[k].Wing is { After: true } && life.Events[k].Origin == null) return k;
        return -1;
    }

    /// <summary>What stands above a moment that belongs to a small decision: who decided, and where it leads or comes from.</summary>
    string? WingLine(MemoryStar life, int moment)
    {
        if (moment < 0 || moment >= life.Events.Count || life.Events[moment].Wing is not { } wing || Wings.Of(wing.Choice) is not { } choice) return null;
        var e = life.Events[moment];
        string who = wing.ByHand ? L("Ein Flügelschlag von außen", "A wingbeat from outside") : L("Selbst entschieden", "Decided by itself");
        if (!wing.After)
        {
            int late = WingPartner(life, moment);
            bool away = wingFar.Contains((life.LifeId, e.Time));
            string then = late >= 0 ? L($"wirkt in Zyklus {life.Events[late].Time} nach", $"its effect arrives in cycle {life.Events[late].Time}") : "";
            if (away) then += (then.Length > 0 ? L(" und", " and") + " " : "") + L("erreicht eine andere Realität", then.Length > 0 ? "reaches another reality" : "its effect reaches another reality");
            return then.Length > 0 ? $"{who}   ·   {then}" : who;
        }
        string made = choice.Decided(wing.Option).ToString();
        if (e.Origin is { } origin)
        {
            var source = Tracks.FirstOrDefault(t => t.LifeId == origin.LifeId);
            string where = source != null ? L($"in {source.Life.Reality}", $"in {source.Life.Reality}") : L("in einer anderen Realität", "in another reality");
            return L($"Späte Folge einer Entscheidung {where}: „{made}“", $"Late effect of a decision {where}: “{made}”") + (wing.ByHand ? "   ·   " + who : "");
        }
        int turn = WingPartner(life, moment);
        return L($"Späte Folge von „{made}“", $"Late effect of “{made}”") + (turn >= 0 ? L($" (Zyklus {life.Events[turn].Time})", $" (cycle {life.Events[turn].Time})") : "") + (wing.ByHand ? "   ·   " + who : "");
    }

    /// <summary>The decisions whose effect reached another reality: life and cycle (indexed with the echoes).</summary>
    readonly HashSet<(int Life, int Cycle)> wingFar = new();

    float wingButtonFade;
    int wingButtonTarget = -1;

    /// <summary>
    /// Beside the transport bar, where the key of a story stands for a moment of a story: the key that leads from a
    /// decision to its late effect in the same life and back. (A moment is never both.)
    /// </summary>
    void DrawWingButton(float x, float y, float h)
    {
        int target = WingPartner(Tracks[starIndex], momentIndex);
        float dt = Min(.05f, Raylib.GetFrameTime());
        wingButtonFade = settled ? (target >= 0 ? 1 : 0) : Approach(wingButtonFade, target >= 0, dt / .28f);
        float fade = Smooth(wingButtonFade);
        if (fade <= 0) return;
        if (target >= 0) wingButtonTarget = target;
        bool byHand = wingButtonTarget >= 0 && wingButtonTarget < Tracks[starIndex].Events.Count && Tracks[starIndex].Events[wingButtonTarget].Wing is { ByHand: true };
        var area = new Rectangle(x, y, 64, h);
        bool over = target >= 0 && Raylib.CheckCollisionPointRec(Mouse, area);
        if (target >= 0) uiAreasNew.Add(area);
        if (over) pointerHand = true;
        float hover = Hover(("transport", 5), over);
        var ink = Mix(WingInk(byHand), Ivory, hover * .8f);
        Color Tint(Color c, float a = 1) => FadedUi(Alpha(c, fade * a));
        Raylib.DrawRectangleRounded(area, 1, 12, Tint(Mix(new Color(16, 34, 40, 255), new Color(34, 70, 66, 255), hover), .94f));
        Raylib.DrawRectangleRoundedLinesEx(area, 1, 12, 1, Tint(ink, .4f + .32f * hover));
        float cy = y + h / 2;
        bool back = target >= 0 ? target < momentIndex : wingButtonTarget < momentIndex;
        Butterfly(new Vector2(x + (back ? 42 : 22), cy), 7.5f, .8f, Tint(ink), .2f);
        DrawGlyph(new(x + (back ? 20 : 44), cy), .62f, back ? Glyph.Previous : Glyph.Next, Tint(ink, .85f));
        if (target < 0) return;
        if (hover > 0) Hint(x + 32, y, back ? L("Zur Entscheidung", "To the decision") : L("Zur späten Folge", "To the late effect"), hover * fade);
        if (Clicked(area))
        {
            audio.Play(Sfx.Click);
            SeekMemory(target);
        }
    }

    /// <summary>For a preview picture: the card of the decision that is open at this reality (or, from afar, only its butterfly).</summary>
    void PreviewFork(Bubble b, bool far)
    {
        flutters[b] = 1;
        if (far) { selected = null; focusBubble = null; camera.Target = Vector3.Zero; zoomTarget = distance = 30; Update(0); return; }
        forkBubble = b; forkShown = b.Reality.Fork; forkFade = 1; forkPinned = true;
    }

    /// <summary>For a preview picture: a life that came home with a decision a hand made, its late effect, and an effect in another life that came home too.</summary>
    MemoryStar? PreviewWingLife() => mind.Archive.FirstOrDefault(a => a.Events.Any(e => e.Wing is { ByHand: true, After: false }) && a.Events.Any(e => e.Wing is { After: true } && e.Origin == null)
        && mind.Archive.Any(o => o.Events.Any(e => e.Wing is { After: true } && e.Origin?.LifeId == a.LifeId)));

    /// <summary>For a preview picture: the Afterglow at that decision, at its late effect, or at its effect in another reality.</summary>
    void PreviewWing(bool late, bool far)
    {
        if (PreviewWingLife() is not { } life) return;
        var tracks = Tracks;
        int index = tracks.FindIndex(t => t.LifeId == life.LifeId), turn = Reality.TurnOf(life.Events);
        if (far)
        {
            int other = tracks.FindIndex(t => t.Events.Any(e => e.Wing is { After: true } && e.Origin?.LifeId == life.LifeId));
            if (other >= 0) { SelectStar(other, tracks[other].Events.ToList().FindIndex(e => e.Wing is { After: true } && e.Origin?.LifeId == life.LifeId)); wingButtonFade = 0; return; }
        }
        if (index >= 0) SelectStar(index, late ? WingPartner(life, turn) : turn);
        wingButtonFade = 1;
    }
}
