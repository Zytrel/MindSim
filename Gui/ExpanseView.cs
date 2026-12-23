// The unknown expanses in the infinity (see Expanses.cs): what has arisen far out is drawn beyond the spiral, in the
// same quiet lights. A new one is born before your eyes the first time you look out there; until then only a small
// star on the "Overview" button says that something is waiting. The mouse over one tells what it is and what it arose
// from. Same geometry as web/js/expanseview.js.
using System.Numerics;
using Raylib_cs;
using static System.MathF;

namespace MindSim;

partial class View
{
    internal static readonly string[] ExpanseShapes = { "ring", "wave", "ladder", "arc", "twin", "bowl", "line", "centre", "cluster", "circle", "pairs", "arcs" };

    /// <summary>The points of a formation or a group, in its own plane (it always faces the viewer), and the lines between them.</summary>
    sealed record FarShape(Vector2[] Points, (int A, int B)[] Links, Vector3[] Clouds, float[] Wide, float[] Blend, Vector3[] Dust);
    static readonly Dictionary<string, FarShape> farShapes = new();

    static FarShape ShapeOf(Expanse e)
    {
        if (farShapes.TryGetValue(e.Id, out var known)) return known;
        var points = new List<Vector2>();
        var links = new List<(int, int)>();
        int id = 7000 + e.Index * 100;
        void Chain(int from, int to) { for (int k = from; k < to; k++) links.Add((k, k + 1)); }
        switch (e.Shape)
        {
            case "ring":
                for (int k = 0; k < 14; k++) points.Add(new(Cos(k * Tau / 14), .62f * Sin(k * Tau / 14)));
                Chain(0, 13); links.Add((13, 0));
                break;
            case "wave":
                for (int k = 0; k < 15; k++) { float x = -1.4f + 2.8f * k / 14; points.Add(new(x, .42f * Sin(x * 2.4f))); }
                Chain(0, 14);
                break;
            case "ladder":
                for (int k = 0; k < 6; k++)
                {
                    float y = -1 + .4f * k;
                    points.Add(new(-.3f + .12f * y, y)); points.Add(new(.3f + .12f * y, y));
                    links.Add((2 * k, 2 * k + 1));
                    if (k > 0) { links.Add((2 * k - 2, 2 * k)); links.Add((2 * k - 1, 2 * k + 1)); }
                }
                break;
            case "arc":
                for (int k = 0; k < 11; k++) { float a = PI - PI * k / 10; points.Add(new(1.1f * Cos(a), .95f * Sin(a) - .4f)); }
                Chain(0, 10);
                break;
            case "twin":
                for (int arm = 0; arm < 2; arm++)
                    for (int k = 0; k < 8; k++) { float r = .16f + .125f * k, a = .7f * k + arm * PI; points.Add(new(r * Cos(a), r * Sin(a))); }
                Chain(0, 7); Chain(8, 15); links.Add((0, 8));
                break;
            case "bowl":
                for (int k = 0; k < 9; k++) { float a = PI * k / 8; points.Add(new(-Cos(a), .25f - .85f * Sin(a))); }
                Chain(0, 8);
                points.Add(new(-.3f, .62f)); points.Add(new(0, .9f)); points.Add(new(.3f, .62f));
                break;
            case "line":
                for (int k = 0; k < e.Count; k++) points.Add(new(-1.1f + 2.2f * k / (e.Count - 1), .2f * Sin(k * 1.9f)));
                break;
            case "centre":
                points.Add(Vector2.Zero);
                for (int k = 1; k < e.Count; k++) { float a = (k - 1) * Tau / (e.Count - 1) + .3f; points.Add(new(.95f * Cos(a), .8f * Sin(a))); }
                break;
            case "cluster":
                for (int k = 0; k < e.Count; k++) { float a = k * 2.4f + Hash(id, k), r = .25f + .8f * Sqrt((k + .5f) / e.Count); points.Add(new(r * Cos(a), .8f * r * Sin(a))); }
                break;
            case "circle":
                for (int k = 0; k < e.Count; k++) { float a = k * Tau / e.Count; points.Add(new(.9f * Cos(a), .8f * Sin(a))); }
                break;
            case "pairs":
                for (int k = 0; k < e.Count; k++) { float a = (k / 2) * Tau / (e.Count / 2) + .5f; points.Add(new(.8f * Cos(a), .7f * Sin(a))); }
                break;
            case "arcs":
                for (int k = 0; k < e.Count; k++) { float a = k * Tau / e.Count + .4f; points.Add(new(.95f * Cos(a), .75f * Sin(a))); links.Add((k, (k + 1) % e.Count)); }
                break;
        }
        // A nebula: soft clouds in two colours, lying around its place in all three directions, and dust between them.
        int clouds = e.Kind == "nebula" ? 14 : 0, grains = e.Kind == "nebula" ? 80 : 0;
        var cloud = new Vector3[clouds]; var wide = new float[clouds]; var blend = new float[clouds];
        for (int k = 0; k < clouds; k++)
        {
            cloud[k] = e.Size * new Vector3((Hash(id, 1 + k) - .5f) * 2.3f, (Hash(id, 21 + k) - .5f) * 1.2f, (Hash(id, 41 + k) - .5f) * 2.3f);
            wide[k] = e.Size * (1f + 1.3f * Hash(id, 61 + k));
            blend[k] = Hash(id, 81 + k);
        }
        var dust = new Vector3[grains];
        for (int k = 0; k < grains; k++)
        {
            var around = cloud[k % clouds];
            dust[k] = around + e.Size * .9f * new Vector3(Hash(id + 1, k) - .5f, Hash(id + 2, k) - .5f, Hash(id + 3, k) - .5f);
        }
        return farShapes[e.Id] = new(points.ToArray(), links.ToArray(), cloud, wide, blend, dust);
    }

    /// <summary>When each expanse began to show itself (in viewTime). One that was watched before is simply there.</summary>
    readonly Dictionary<Arisen, float> expanseBorn = new(ReferenceEqualityComparer.Instance);
    const float ExpanseBirth = 9;
    Arisen? expanseHover;
    /// <summary>For a preview picture: the card of this expanse is shown as if the mouse rested on it.</summary>
    string? expansePin;
    float expanseCardFade, expanseGlow;
    (Arisen A, Expanse E, Vector2 At)? expanseCard;

    /// <summary>How far the view is out for this expanse: 0 it is not to be seen yet, 1 it is fully there.</summary>
    float ExpanseFade(Expanse e) => Smooth(Math.Clamp((Remote - 60 - e.At.Length() * .7f) / 106, 0, 1));

    /// <summary>So far from the edge of the window an expanse must lie to count as in view (less in a narrow window).</summary>
    float ExpanseEdge => Min(60, Min(LogicalWidth, LogicalHeight) * .1f);

    /// <summary>How far an expanse has shown itself: unseen ones are born, one after the other, once they are in view.</summary>
    float ExpanseThere(Arisen a, Expanse e)
    {
        if (expanseBorn.TryGetValue(a, out float since)) return Math.Clamp((viewTime - since) / ExpanseBirth, 0, 1);
        if (a.Seen) return 1;
        // The camera tour is on its way: it is born when the camera is nearly there (see TourFar.cs).
        if (FarAwaited(a)) return 0;
        // Not before it is in view, and not while another one has only just begun.
        if (ExpanseFade(e) <= .6f || expanseBorn.Values.Any(t => viewTime - t <= ExpanseBirth * .55f)) return 0;
        var p = OnScreen(e.At);
        if (p.X < ExpanseEdge || p.Y < ExpanseEdge || p.X > LogicalWidth - ExpanseEdge || p.Y > LogicalHeight - ExpanseEdge) return 0;
        expanseBorn[a] = viewTime;
        if (IntroDone) audio.Play(Sfx.Light, .4f, Math.Clamp(p.X / Max(1, LogicalWidth) * 2 - 1, -1, 1) * .5f, .63f);
        return 0;
    }

    void FarStar(Vector3 p, float size, Color tint, float light)
    {
        Radiance(corona, p, 8.6f * size, Alpha(tint, light), p.X * 7);
        Radiance(pearl, p, 7.6f * size, Alpha(Mix(tint, Ivory, .63f), light));
        SoftDot(p, 2 * size, Alpha(Ivory, light));
    }

    /// <summary>Drawn with the infinity, in its additive light.</summary>
    void DrawExpanses(Vector3 right, Vector3 up)
    {
        float t = viewTime;
        foreach (var a in book.Arisen)
        {
            if (Expanses.Of(a.Id) is not { } e) continue;
            float far = ExpanseFade(e);
            if (far < .01f) continue;
            float there = ExpanseThere(a, e);
            if (there >= 1 && !a.Seen) book.Watched(a);
            if (there <= 0) continue;
            float fade = far * Smooth(there), breath = .5f + .5f * Sin(t * .31f + e.Index * 1.7f);
            var shape = ShapeOf(e);
            Vector3 At(Vector2 q) => e.At + e.Size * (right * q.X + up * q.Y);

            // Being born: a ring of dust opens around the place, and a light stands in it for a moment.
            if (there < 1)
            {
                float u = there, light = Ramp(u / .16f) * Ramp((1 - u) / .7f) * far;
                Radiance(pearl, e.At, e.Size * (.5f + 1.1f * u), Alpha(Mix(e.Tint, Gold, .5f), .8f * light));
                for (int j = 0; j < 48; j++)
                {
                    float angle = j * Tau / 48, r = e.Size * (.2f + 1.25f * Pow(u, .68f)) * (.92f + .16f * Hash(j, e.Index));
                    SoftDot(e.At + r * (right * Cos(angle) + up * Sin(angle)), 1.9f, Alpha(e.Tint, .8f * light));
                }
            }

            if (e.Kind == "nebula")
            {
                for (int k = 0; k < shape.Clouds.Length; k++)
                {
                    float swell = 1 + .05f * Sin(t * .23f + k * 2.1f);
                    Radiance(mist, e.At + shape.Clouds[k], shape.Wide[k] * swell, Alpha(Mix(e.Tint, e.Tint2, shape.Blend[k]), (.12f + .03f * breath) * fade), k * 47);
                }
                var shade = Alpha(Mix(e.Tint, Ivory, .35f), .5f * fade);
                foreach (var p in shape.Dust) Raylib.DrawLine3D(e.At + p, e.At + p + right * .37f, shade);
                for (int k = 0; k < 4; k++)
                    FarStar(e.At + shape.Clouds[k * 2] * .55f, .5f + .5f * Hash(e.Index, k), Mix(e.Tint2, Ivory, .4f), fade * (.62f + .2f * Sin(t * .7f + k * 2.3f)));
            }
            else if (e.Kind == "stars")
            {
                // The lines draw themselves from star to star while it is born.
                for (int k = 0; k < shape.Links.Length; k++)
                {
                    float drawn = Ramp(there * 1.6f * shape.Links.Length - k * 1.2f - shape.Links.Length * .3f);
                    if (drawn <= 0) continue;
                    var (from, to) = (At(shape.Points[shape.Links[k].A]), At(shape.Points[shape.Links[k].B]));
                    Raylib.DrawLine3D(from, Vector3.Lerp(from, to, drawn), Alpha(e.Tint, (.3f + .1f * breath) * far));
                }
                for (int k = 0; k < shape.Points.Length; k++)
                {
                    float size = .5f + .55f * Hash(7000 + e.Index * 100, 200 + k);
                    FarStar(At(shape.Points[k]), size, e.Tint, fade * (.66f + .16f * Sin(t * .72f + k * 3.1f) + .16f * Pow(.5f + .5f * Cos((t * .11f - k * .09f) * Tau), 8)));
                }
            }
            else
            {
                // A group of minds: each a warm light of its own, with small worlds around it, like the ones we know.
                Radiance(mist, e.At, e.Size * 3.2f, Alpha(e.Tint, .09f * fade));
                for (int k = 0; k < shape.Points.Length; k++)
                {
                    var q = shape.Points[k];
                    if (e.Shape == "pairs") { float turn = t * .16f + (k / 2) * 2.1f + (k % 2) * PI; q += .22f * new Vector2(Cos(turn), Sin(turn)); }
                    if (e.Shape == "line") q.Y += .05f * Sin(t * .2f + k);
                    var p = At(q);
                    float size = e.Shape == "centre" && k == 0 ? 1.7f : 1.2f;
                    float light = fade * (.72f + .16f * Sin(t * .5f + k * 2.7f + e.Index));
                    Radiance(corona, p, 9 * size, Alpha(e.Tint, light), k * 40 + t);
                    Radiance(pearl, p, 7.4f * size, Alpha(Mix(e.Tint, Gold, .5f), light));
                    SoftDot(p, 2.2f * size, Alpha(Ivory, light));
                    for (int j = 0; j < 2; j++)
                    {
                        float turn = t * (.4f - .1f * j) * (k % 2 == 0 ? 1 : -1) + k * 1.3f + j * 2.4f, r = (2.9f + 1.5f * j) * size;
                        Vector3 World(float angle) => p + r * (right * Cos(angle) + up * (.5f * Sin(angle) + .3f * Cos(angle + k)));
                        Raylib.DrawLine3D(World(turn - .6f), World(turn), Alpha(e.Tint, .34f * fade));
                        SoftDot(World(turn), 2, Alpha(Ivory, .9f * fade));
                    }
                }
                // "The Asking Ones" send a light to each other, from one to the next, again and again.
                for (int k = 0; k < shape.Links.Length; k++)
                {
                    var (from, to) = (At(shape.Points[shape.Links[k].A]), At(shape.Points[shape.Links[k].B]));
                    float u = (t * .09f + k * .25f) % 1;
                    var prev = from;
                    for (int j = 1; j <= 16; j++)
                    {
                        float step = j / 16f;
                        var p = Vector3.Lerp(from, to, step) + (e.At - Vector3.Lerp(from, to, .5f)) * (-.35f * Sin(PI * step));
                        Raylib.DrawLine3D(prev, p, Alpha(e.Tint, .16f * fade));
                        SoftDot(p, 2.4f, Alpha(Ivory, fade * Exp(-Pow((step - u) * 7, 2))));
                        prev = p;
                    }
                }
            }
        }
    }

    /// <summary>The mouse over an expanse: which one (drawn later as a card), nothing while a panel has the mouse.</summary>
    void HoverExpanse()
    {
        expanseHover = null;
        if (Remote > 120 && !proof && !theses && !bookOpen && !giftOpen && memoryFade <= 0 && !uiAreas.Any(f => Raylib.CheckCollisionPointRec(Mouse, f)))
        {
            float best = float.MaxValue;
            var right = Vector3.Normalize(Vector3.Cross(camera.Target - camera.Position, camera.Up));
            foreach (var a in book.Arisen)
            {
                if (Expanses.Of(a.Id) is not { } e || ExpanseFade(e) < .5f || (!a.Seen && !(expanseBorn.TryGetValue(a, out float since) && viewTime - since > ExpanseBirth * .5f))) continue;
                var p = OnScreen(e.At);
                float reach = Max(30, Vector2.Distance(OnScreen(e.At + right * e.Size), p) * (e.Kind == "nebula" ? 1.2f : 1.05f)), away = Vector2.Distance(p, Mouse);
                if (away > reach || away / reach >= best) continue;
                best = away / reach; expanseHover = a; expanseCard = (a, e, p);
            }
        }
        if (expansePin != null && book.Arisen.FirstOrDefault(a => a.Id == expansePin) is { } pinned && Expanses.Of(expansePin) is { } shown)
        {
            expanseHover = pinned; expanseCard = (pinned, shown, OnScreen(shown.At)); expanseCardFade = 1;
        }
        expanseCardFade = Math.Clamp(expanseCardFade + (expanseHover != null ? 1 : -1) * Raylib.GetFrameTime() / .28f, 0, 1);
        expanseGlow = Max(0, expanseGlow - Raylib.GetFrameTime() / 5);
    }

    void DrawExpanseCard()
    {
        if (expanseCardFade <= 0 || expanseCard is not { } card) return;
        var (a, e, at) = card;
        float was = drawFade;
        drawFade *= Smooth(expanseCardFade);
        const float Pad = 18;
        float w = 356;
        var text = Wrap(e.Text, 14, w - 2 * Pad, 5);
        var line = a.Line is { } l && l.De.Length > 0 ? Wrap(L($"„{l.De}“", $"“{l.En}”"), 14, w - 2 * Pad, 3) : new List<string>();
        var who = new List<string>();
        if (a.Who != null) who.Add(a.Who);
        if (a.Path != null) who.Add(a.Path);
        if (a.Cycle > 0) who.Add(L($"Zyklus {a.Cycle}", $"cycle {a.Cycle}"));
        string from = string.Join(" · ", who);
        float h = 14 + 20 + 25 + 8 + text.Count * 20 + (line.Count > 0 ? 12 + 18 + line.Count * 20 : 0) + (from.Length > 0 ? 6 + 18 : 0) + 8 + 18 + 12;
        float x = Math.Clamp(at.X + 26, 10, LogicalWidth - w - 10), y = at.Y + 26;
        if (y + h > LogicalHeight - 10) y = at.Y - 26 - h;
        y = Max(10, y);
        if (x < at.X + 26 && Abs(at.Y - (y + h / 2)) < h / 2 + 10) x = Max(10, at.X - 26 - w);
        Panel(x, y, w, h, 244 / 255f);
        uiAreasNew.RemoveAt(uiAreasNew.Count - 1);   // the card takes no clicks
        float yy = y + 14;
        string kind = e.Kind switch { "nebula" => L("Ein Nebel in der Ferne", "A nebula in the distance"), "stars" => L("Eine Sternformation in der Ferne", "A formation of stars in the distance"), _ => L("Eine Gruppe von Geistern", "A group of minds") };
        Text(Caps(kind), x + Pad, yy, 11, Mix(e.Tint, Gold, .5f));
        yy += 20;
        Text(e.Name, x + Pad, yy, 18, Ivory);
        yy += 25 + 8;
        foreach (string row in text) { Text(row, x + Pad, yy, 14, Gray); yy += 20; }
        if (line.Count > 0)
        {
            yy += 12;
            Text(L("Zuletzt kam heim:", "The last to come home:"), x + Pad, yy, 13, Dim);
            yy += 18;
            foreach (string row in line) { Text(row, x + Pad, yy, 14, Ivory); yy += 20; }
        }
        if (from.Length > 0) { yy += 6; Text(Shorten(from, 13, w - 2 * Pad), x + Pad, yy, 13, Gray); yy += 18; }
        yy += 8;
        Text(L($"Seit dem {When(a.At)}", $"Since {When(a.At)}"), x + Pad, yy, 13, Dim);
        drawFade = was;
    }

    /// <summary>
    /// Out in the infinity, while something waits that is not in view: a small light at the edge of the window, on
    /// the side where it lies. Turn the view that way and it is born.
    /// </summary>
    void DrawExpanseHint()
    {
        if (Remote <= 150 || proof || theses || bookOpen || giftOpen || memoryFade > 0) return;
        foreach (var a in book.Arisen)
        {
            if (a.Seen || expanseBorn.ContainsKey(a) || Expanses.Of(a.Id) is not { } e) continue;
            if (ExpanseFade(e) <= .6f) return;
            var p = OnScreen(e.At);
            var middle = new Vector2(LogicalWidth, LogicalHeight) / 2;
            bool behind = Vector3.Dot(e.At - camera.Position, camera.Target - camera.Position) <= 0;
            if (!behind && p.X >= ExpanseEdge && p.Y >= ExpanseEdge && p.X <= LogicalWidth - ExpanseEdge && p.Y <= LogicalHeight - ExpanseEdge) return;   // in view: it is about to be born
            var way = (p - middle) * (behind ? -1 : 1);
            if (way.Length() < 1) way = new Vector2(1, 0);
            way = Vector2.Normalize(way);
            float reach = Min((middle.X - 30) / Max(.001f, Abs(way.X)), (middle.Y - 30) / Max(.001f, Abs(way.Y)));
            var at = middle + way * reach;
            float pulse = .5f + .5f * Sin(viewTime * 1.6f), there = Ramp((Remote - 150) / 60);
            Raylib.DrawCircleGradient(at, 26, Faded(Alpha(Gold, (.16f + .1f * pulse) * there)), Alpha(Gold, 0));
            Raylib.DrawCircleV(at, 2.4f + .6f * pulse, Faded(Alpha(Gold, (.6f + .3f * pulse) * there)));
            return;
        }
    }

    /// <summary>A small star on the "Overview" button while something waits out there that you have not watched arise.</summary>
    void ExpanseMark(float x, float y)
    {
        if (!book.ExpanseUnseen || distance > 150) return;
        float pulse = .5f + .5f * Sin(viewTime * 1.6f), glow = Smooth(Math.Clamp(expanseGlow, 0, 1));
        var p = new Vector2(x, y);
        Raylib.DrawCircleGradient(p, 7 + 6 * glow, Faded(Alpha(Gold, .22f + .3f * glow)), Alpha(Gold, 0));
        Raylib.DrawCircleV(p, 2.2f + .5f * pulse + glow, Faded(Alpha(Gold, .75f + .25f * pulse)));
    }
}
