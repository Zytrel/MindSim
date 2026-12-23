using System.Numerics;
using Raylib_cs;

namespace MindSim;

partial class View
{
    static readonly Color Ink = new(7, 18, 35, 255), Aqua = new(112, 225, 222, 255), Frame = new(48, 71, 100, 255);
    static void Rule(float x, float y, float w, float h) =>
        Raylib.DrawRectangleRec(new Rectangle(x, y, w, h), Frame);

    void RightText(string text, float right, float y, float size, Color color) =>
        Text(text, right - TextWidth(text, size), y, size, color);

    static void OrbitMark(Vector2 center)
    {
        Raylib.DrawCircleV(center, 10, Alpha(Gold, .13f));
        Raylib.DrawCircleV(center, 5, Gold);
        Raylib.DrawRing(center, 14, 15, 0, 360, 48, Alpha(Aqua, .65f));
        Vector2 axis = new(.89f, -.46f);
        Vector2 Point(float a) => center + axis * (19 * MathF.Cos(a)) + new Vector2(-axis.Y, axis.X) * (7 * MathF.Sin(a));
        for (int k = 1; k <= 48; k++)
            Raylib.DrawLineEx(Point((k - 1) * MathF.Tau / 48), Point(k * MathF.Tau / 48), 1.1f, Aqua);
        Raylib.DrawCircleV(Point(.15f), 2.4f, Aqua);
    }

    // Hold the chosen side while it fits. When blocked, fade out at the old
    // anchor before looking for a new one, so a title never crosses its sphere.
    readonly Nameplate mindPlate = new();
    readonly List<Rectangle> occupied = new();

    void DrawNameplates()
    {
        occupied.Clear();
        float left = Margin + LeftWidth + Gap;
        float right = LogicalWidth - Margin - (selected != null || selectedBall != null ? RightWidth + Gap : 0);
        float bottom = LogicalHeight - Margin;
        occupied.Add(new Rectangle(LogicalWidth - Margin - ButtonWidth, bottom - ButtonHeight, ButtonWidth, ButtonHeight));
        occupied.Add(new Rectangle(left, Margin, right - left, 104));
        float logWidth = LogicalWidth - Margin - ButtonWidth - Gap - left;
        if (mind.Log.Count > 0 && logWidth >= 220)
            occupied.Add(new Rectangle(left, bottom - ButtonHeight, logWidth, ButtonHeight));
        // The card of an open decision stands below its sphere, where a caption likes to stand: the caption gives way.
        if (forkFade > 0 && forkBubble != null) occupied.Add(forkArea);
        var origin = OnScreen(wobble[0]);
        float core = Vector2.Distance(origin, OnScreen(wobble[0] + Vector3.Normalize(Vector3.Cross(camera.Position - camera.Target, camera.Up)) * 2));
        void Reserve(Vector2 p, float radius) => occupied.Add(new Rectangle(p.X - radius, p.Y - radius, 2 * radius, 2 * radius));
        Reserve(origin, core);
        var visible = bubbles.Values.Where(b => !b.Returning && b.Size > .3f &&
            Vector3.Dot(b.Position - camera.Position, camera.Target - camera.Position) > 0)
            .Select(b => (Bubble: b, Circle: ScreenCircle(b)))
            .OrderByDescending(a => a.Bubble == selected || a.Bubble.Reality == hoverCard?.Reality)
            .ThenByDescending(a => a.Bubble.Reality.IsThis)
            .ThenByDescending(a => a.Bubble.Plate.Level > 0)
            .ThenByDescending(a => a.Circle.Radius).ToList();
        foreach (var (_, circle) in visible) Reserve(circle.Middle, circle.Radius);
        // A reality that leaves (behind the camera, home to the mind) lets its caption fade out where it was.
        var leaving = bubbles.Values.Where(b => b.Plate.Level > 0 && b.Plate.Title.Length > 0 && !visible.Any(a => a.Bubble == b)).ToList();

        void Caption(Nameplate plate, Vector2? at, float radius, string title, Color ink, string detail = "", string stage = "")
        {
            float dt = Math.Clamp(viewTime - plate.Last, 0, .1f);
            if (viewTime - plate.Last > .25f) plate.Level = 0;
            plate.Last = viewTime;
            bool pinned = plate.Level > 0;
            float titleWidth = TextWidth(title, 15) + 18;
            float detailWidth = detail.Length > 0 ? TextWidth(detail, 13) + 18 : 0;
            float stageWidth = stage.Length > 0 ? TextWidth(stage, 13) + 18 : 0;
            float width = plate.Width, height = plate.Height;
            int lines = stageWidth > 0 ? 3 : detailWidth > 0 ? 2 : 1;
            bool fits = false;
            var center = at ?? Vector2.Zero;
            if (at != null && center.X >= left && center.X <= right && center.Y >= 0 && center.Y <= bottom)
            {
                for (; lines > 0 && !fits; lines--)
                {
                    float w = MathF.Max(titleWidth, MathF.Max(lines >= 2 ? detailWidth : 0, lines == 3 ? stageWidth : 0));
                    float h = 26 + (lines - 1) * 16;
                    if (w > right - left) continue;
                    float x = Math.Clamp(center.X - w / 2, left, right - w);
                    if (MathF.Abs(x + w / 2 - center.X) > radius + 16) continue;
                    // Newly added lines need more clearance than ones already on screen.
                    float gap = pinned && lines <= plate.Lines ? -1 : 4;
                    for (int attempt = 0; attempt < (pinned ? 1 : 2); attempt++)
                    {
                        bool below = pinned ? plate.Below : attempt == 1;
                        float y = below ? center.Y + radius + 12 : center.Y - radius - h - 12;
                        var test = new Rectangle(x - gap, y - gap, w + 2 * gap, h + 2 * gap);
                        if (y < Margin + gap || y + h > bottom - gap || occupied.Any(f => Raylib.CheckCollisionRecs(f, test))) continue;
                        occupied.Add(new Rectangle(x - 3, y - 3, w + 6, h + 6));
                        plate.Below = below;
                        plate.Lines = lines;
                        width = w;
                        height = h;
                        fits = true;
                        break;
                    }
                }
            }

            plate.Level = settled ? (fits ? 1 : 0) : Math.Clamp(plate.Level + dt * (fits ? 2.5f : -3.3f), -.3f, 1);   // in .4 s, out .3 s
            if (plate.Level <= 0 || titleWidth > right - left) return;
            float ease = pinned ? 1 - MathF.Exp(-17 * dt) : 1;
            plate.Width = Math.Clamp(float.Lerp(plate.Width, width, ease), titleWidth, right - left);
            plate.Height = float.Lerp(plate.Height, height, ease);
            if (fits && plate.Lines >= 2) plate.Detail = detail;
            if (fits && plate.Lines == 3) plate.Stage = stage;

            // Dampen tiny movements without leaving the title behind on fast turns.
            if (at != null)
            {
                var anchor = center + new Vector2(0, (plate.Below ? 1 : -1) * (radius + 12));
                var lag = pinned ? (plate.Anchor - anchor) * MathF.Exp(-32 * dt) : Vector2.Zero;
                plate.Anchor = anchor + Vector2.Clamp(lag, new Vector2(-4), new Vector2(4));
            }
            // A new title or color (state, language, hover) crossfades with the old one.
            if (plate.Title != title || plate.Tint.R != ink.R || plate.Tint.G != ink.G || plate.Tint.B != ink.B)
            {
                if (pinned && plate.Title.Length > 0) { plate.OldTitle = plate.Title; plate.OldTint = plate.Tint; plate.Swap = 0; }
                else plate.Swap = 1;
                plate.Title = title;
                plate.Tint = ink;
            }
            plate.Swap = settled ? 1 : MathF.Min(1, plate.Swap + dt / .4f);
            float px = Math.Clamp(plate.Anchor.X - plate.Width / 2, left, right - plate.Width);
            float py = plate.Anchor.Y - (plate.Below ? 0 : plate.Height);
            float mid = px + plate.Width / 2;
            float a = Smooth(plate.Level);
            Raylib.DrawRectangleRounded(new Rectangle(px, py, plate.Width, plate.Height), .42f, 6, Alpha(Ink, .81f * a));
            float swap = Smooth(plate.Swap);
            if (swap < 1) Centered(plate.OldTitle, mid, py + 3, 15, Alpha(plate.OldTint, a * (1 - swap)));
            Centered(title, mid, py + 3, 15, Alpha(ink, a * swap));
            void Extra(string text, int row, Color color)
            {
                float room = MathF.Min(plate.Height - 26 - (row - 1) * 16, plate.Width - TextWidth(text, 13));
                if (room > 0) Centered(text, mid, py + 5 + row * 16, 13, Alpha(color, a * Smooth(MathF.Min(1, room / 16))));
            }
            if (plate.Height > 26.5f) Extra(plate.Detail, 1, Gray);
            if (plate.Height > 42.5f) Extra(plate.Stage, 2, Gold);
        }

        // While the Mind carries a wish (see Wishes.cs), its name says so.
        Caption(mindPlate, origin, core * 1.24f, L("Der Geist", "The Mind"), Gold,
                AbilityNote.Length > 0 ? AbilityNote : book.Carried != null ? L("trägt einen Wunsch", "carries a wish") : "");
        foreach (var b in leaving) Caption(b.Plate, null, 0, b.Plate.Title, b.Plate.Tint);
        foreach (var (b, (center, radius)) in visible)
        {
            var i = b.Reality;
            string state = i.State != State.Awake || i.NightMode > 0 ? " · " + StateWord(i) : "";
            string phase = i.HasPhases ? $" · {i.PhaseName}" : "";
            bool focus = b == selected || hoverCard?.Reality == i;
            bool showCycle = focus || radius > (b.Plate.Lines >= 2 ? 23 : 27);
            Caption(b.Plate, center, radius * 1.12f, i.Name + state, focus ? Aqua : i.IsThis ? Blue : Ivory,
                showCycle ? $"{L("Zyklus", "Cycle")} {i.SubjectiveTime}/{i.Physics.Lifespan}{phase}" : "",
                focus && i.Resting && b.DreamLight > .25f && b.Dream != null ? Shorten(L("Traum · ", "Dream · ") + b.Dream.Text, 13, 300) :
                focus && i.HasPhases ? Shorten(i.Stage, 13, 220) : "");
        }
    }
}

sealed class Nameplate
{
    public float Level, Last, Width, Height;
    public bool Below;
    public int Lines;
    public Vector2 Anchor;
    public string Detail = "", Stage = "";
    public string Title = "", OldTitle = "";   // a new title crossfades with the old one
    public Color Tint, OldTint;
    public float Swap = 1;
}
