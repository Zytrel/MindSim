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

    // Reserve the projected spheres first, then place the most important captions.
    // If both sides are crowded, drop the secondary text before hiding a caption.
    readonly List<Rectangle> occupied = new();
    void DrawNameplates()
    {
        occupied.Clear();
        float left = Margin + LeftWidth + Gap;
        float right = LogicalWidth - Margin - (selected != null || selectedBall != null ? RightWidth + Gap : 0);
        float bottom = LogicalHeight - Margin;
        occupied.Add(new Rectangle(LogicalWidth - Margin - ButtonWidth, bottom - ButtonHeight, ButtonWidth, ButtonHeight));
        occupied.Add(new Rectangle(left, Margin, right - left, 104));
        if (mind.Log.Count > 0) occupied.Add(new Rectangle(left, bottom - 152, right - left, 152));
        var origin = OnScreen(wobble[0]);
        float core = Vector2.Distance(origin, OnScreen(wobble[0] + Vector3.Normalize(Vector3.Cross(camera.Position - camera.Target, camera.Up)) * 2));
        void Reserve(Vector2 p, float radius) => occupied.Add(new Rectangle(p.X - radius, p.Y - radius, 2 * radius, 2 * radius));
        Reserve(origin, core);
        var visible = bubbles.Values.Where(b => !b.Returning && b.Size > .3f &&
            Vector3.Dot(b.Position - camera.Position, camera.Target - camera.Position) > 0)
            .Select(b => (Bubble: b, Circle: ScreenCircle(b)))
            .OrderByDescending(a => a.Bubble == selected || a.Bubble.Reality == hoverCard?.Reality)
            .ThenByDescending(a => a.Bubble.Reality.IsThis).ThenByDescending(a => a.Circle.Radius).ToList();
        foreach (var (_, circle) in visible) Reserve(circle.Middle, circle.Radius);

        void Caption(Vector2 center, float radius, string title, Color ink, string detail = "", string stage = "")
        {
            if (center.X < left || center.X > right || center.Y < 0 || center.Y > bottom) return;
            int lines = stage.Length > 0 ? 3 : detail.Length > 0 ? 2 : 1;
            for (; lines >= 1; lines--)
            {
                float width = MathF.Max(TextWidth(title, 15), MathF.Max(lines >= 2 ? TextWidth(detail, 13) : 0,
                    lines == 3 ? TextWidth(stage, 13) : 0)) + 18;
                float height = 26 + (lines - 1) * 16;
                if (width > right - left) continue;
                float x = Math.Clamp(center.X - width / 2, left, right - width);
                if (MathF.Abs(x + width / 2 - center.X) > radius + 16) continue;
                for (int side = 0; side < 2; side++)
                {
                    float y = side == 0 ? center.Y - radius - height - 12 : center.Y + radius + 12;
                    var box = new Rectangle(x, y, width, height);
                    if (y < Margin || y + height > bottom || occupied.Any(f => Raylib.CheckCollisionRecs(f, box))) continue;
                    occupied.Add(new Rectangle(x - 3, y - 3, width + 6, height + 6));
                    Raylib.DrawRectangleRounded(box, .42f, 6, Alpha(Ink, .81f));
                    Centered(title, x + width / 2, y + 3, 15, ink);
                    if (lines >= 2) Centered(detail, x + width / 2, y + 21, 13, Gray);
                    if (lines == 3) Centered(stage, x + width / 2, y + 37, 13, Gold);
                    return;
                }
            }
        }

        Caption(origin, core * 1.24f, L("Der Geist", "The Mind"), Gold);
        foreach (var (b, (center, radius)) in visible)
        {
            var i = b.Reality;
            string state = i.State != State.Awake || i.NightMode > 0 ? " · " + StateWord(i) : "";
            string phase = i.HasPhases ? $" · {i.PhaseName}" : "";
            bool focus = b == selected || hoverCard?.Reality == i;
            Caption(center, radius * 1.12f, i.Name + state, focus ? Aqua : i.IsThis ? Blue : Ivory,
                focus || radius > 25 ? $"{L("Zyklus", "Cycle")} {i.SubjectiveTime}/{i.Physics.Lifespan}{phase}" : "",
                focus && i.HasPhases ? Shorten(i.Stage, 13, 220) : "");
        }
    }
}
