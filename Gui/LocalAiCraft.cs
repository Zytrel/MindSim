using System.Runtime.CompilerServices;

namespace MindSim;

// What can be said of a drawing in the sketchbook besides its strokes: how well it came out, and where its points
// of light sit. Neither changes a stroke. A later drawing is not the better one just because it is later: a hand
// that slipped stays behind one that did not, however early that one was made. And the points of light, which the
// realities form with their own points, follow the care the drawing was made with: gathered on the corners of a
// scribble, spread evenly along the strokes of a careful copy, and for a true copy they sit where they were set
// by hand on the symbol itself.

static partial class LocalAi
{
    sealed record Craft(double Quality, int[] Lights);
    static readonly ConditionalWeakTable<Drawing, Craft> crafts = new();

    /// <summary>Looks at a drawing of a thing once, when it comes into the sketchbook.</summary>
    static void Regard(string thing, Drawing drawing)
    {
        templates.TryGetValue(thing, out var symbol);
        crafts.AddOrUpdate(drawing, new Craft(QualityOf(drawing, symbol), LightsOf(drawing, symbol)));
    }

    /// <summary>How well a drawing came out, from 0 to 1 (one that is in no sketchbook is judged by what can be seen).</summary>
    internal static double Quality(Drawing drawing) => crafts.TryGetValue(drawing, out var craft) ? craft.Quality : QualityOf(drawing, null);

    /// <summary>The points of light of a drawing (x, y, x, y …).</summary>
    internal static int[] Lights(Drawing drawing) => crafts.TryGetValue(drawing, out var craft) ? craft.Lights : CornerLights(drawing.Paths);

    /// <summary>
    /// The kept drawings of a thing from the least to the best. What differs by less than a tenth counts as equally
    /// good, and then the later one is the better: a drawing need not be flawless to keep its place.
    /// </summary>
    static Drawing[] Ranked(IReadOnlyList<Drawing> versions) =>
        Enumerable.Range(0, versions.Count).OrderBy(k => Tenth(versions[k])).ThenBy(k => k).Select(k => versions[k]).ToArray();

    static int Tenth(Drawing drawing) => (int)Math.Round(Quality(drawing) * 10);

    // ---------------------------------------------------------------- How well it came out

    /// <summary>
    /// With a symbol drawn by hand for the thing: above all how close the strokes are to it and it to the strokes
    /// (so proportions, missing parts and parts too many all count), then lines that cross without need, then how
    /// much of the sheet is used. Without one only what can be seen: the sheet used, few crossings, enough line,
    /// and the practice of the hand that made it.
    /// </summary>
    static double QualityOf(Drawing drawing, int[][]? symbol)
    {
        var paths = drawing.Paths;
        int left = 9, right = -9, low = 9, high = -9, segments = 0;
        double length = 0;
        foreach (var path in paths)
            for (int j = 0; j + 1 < path.Length; j += 2)
            {
                left = Math.Min(left, path[j]); right = Math.Max(right, path[j]);
                low = Math.Min(low, path[j + 1]); high = Math.Max(high, path[j + 1]);
                if (j >= 2) { segments++; length += Math.Sqrt(Math.Pow(path[j] - path[j - 2], 2) + Math.Pow(path[j + 1] - path[j - 1], 2)); }
            }
        if (right < left) return 0;
        double spread = Math.Min(1, (right - left + high - low) / 28.0);
        int crossings = Crossings(paths);
        if (symbol != null)
        {
            double apart = (Apart(paths, symbol) + Apart(symbol, paths)) / 2;
            double likeness = 1 - Math.Min(1, apart / 3.5);
            double calm = 1 - Math.Min(1, Math.Max(0, crossings - Crossings(symbol)) / 4.0);
            return .75 * likeness + .15 * calm + .1 * spread;
        }
        double quiet = 1 - Math.Min(1, crossings / Math.Max(3.0, segments * .5));
        return .3 * spread + .3 * quiet + .2 * Math.Min(1, length / 40) + .2 * drawing.Hand;
    }

    /// <summary>How far the strokes of one drawing are from those of another, on average along the strokes.</summary>
    static double Apart(int[][] from, int[][] to)
    {
        double sum = 0;
        int count = 0;
        foreach (var (x, y) in Along(from)) { sum += Away(x, y, to); count++; }
        return count == 0 ? 18 : sum / count;
    }

    /// <summary>Places along the strokes, about one grid step apart.</summary>
    static IEnumerable<(double X, double Y)> Along(int[][] paths)
    {
        foreach (var path in paths)
        {
            if (path.Length >= 2) yield return (path[0], path[1]);
            for (int j = 2; j + 1 < path.Length; j += 2)
            {
                double dx = path[j] - path[j - 2], dy = path[j + 1] - path[j - 1];
                int steps = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(dx * dx + dy * dy)));
                for (int s = 1; s <= steps; s++) yield return (path[j - 2] + dx * s / steps, path[j - 1] + dy * s / steps);
            }
        }
    }

    /// <summary>How far a place is from the nearest stroke.</summary>
    static double Away(double x, double y, int[][] paths)
    {
        double least = double.MaxValue;
        foreach (var path in paths)
        {
            if (path.Length == 2) least = Math.Min(least, Math.Sqrt(Math.Pow(x - path[0], 2) + Math.Pow(y - path[1], 2)));
            for (int j = 2; j + 1 < path.Length; j += 2)
            {
                double ax = path[j - 2], ay = path[j - 1], dx = path[j] - ax, dy = path[j + 1] - ay, l = dx * dx + dy * dy;
                double t = l == 0 ? 0 : Math.Clamp(((x - ax) * dx + (y - ay) * dy) / l, 0, 1);
                least = Math.Min(least, Math.Sqrt(Math.Pow(x - ax - t * dx, 2) + Math.Pow(y - ay - t * dy, 2)));
            }
        }
        return least;
    }

    /// <summary>How often two lines of a drawing cut through each other (lines that only meet at an end do not).</summary>
    static int Crossings(int[][] paths)
    {
        var lines = new List<(int Ax, int Ay, int Bx, int By)>();
        foreach (var path in paths)
            for (int j = 2; j + 1 < path.Length; j += 2) lines.Add((path[j - 2], path[j - 1], path[j], path[j + 1]));
        static long Side(int ax, int ay, int bx, int by, int px, int py) => (long)(bx - ax) * (py - ay) - (long)(by - ay) * (px - ax);
        int count = 0;
        for (int a = 0; a < lines.Count; a++)
            for (int b = a + 1; b < lines.Count; b++)
            {
                var (p, q) = (lines[a], lines[b]);
                long s1 = Side(p.Ax, p.Ay, p.Bx, p.By, q.Ax, q.Ay), s2 = Side(p.Ax, p.Ay, p.Bx, p.By, q.Bx, q.By);
                long s3 = Side(q.Ax, q.Ay, q.Bx, q.By, p.Ax, p.Ay), s4 = Side(q.Ax, q.Ay, q.Bx, q.By, p.Bx, p.By);
                if (Math.Sign(s1) * Math.Sign(s2) < 0 && Math.Sign(s3) * Math.Sign(s4) < 0) count++;
            }
        return count;
    }

    // ---------------------------------------------------------------- Where its points of light sit

    /// <summary>So many points of light at most (the symbols drawn by hand have 16 to 33).</summary>
    const int MostLights = 36;

    /// <summary>
    /// The care a drawing was made with decides: a scribble and a first glance have their points on the corners,
    /// a closer look spreads them evenly along the strokes, and with the symbol beside it the points sit where
    /// they were set by hand on the symbol, as far as the strokes follow it; where the hand went its own way, so
    /// do its points.
    /// </summary>
    static int[] LightsOf(Drawing drawing, int[][]? symbol)
    {
        double care = drawing.Copied ? drawing.Look / (double)Closest : .5 * drawing.Hand;
        if (care < .5) return CornerLights(drawing.Paths);
        if (drawing.Look < Closest || symbol == null || !templateLights.TryGetValue(symbol, out var set))
            return EvenLights(drawing.Paths, care >= .75 ? 3 : 4);
        if (drawing.Paths.Length == symbol.Length && drawing.Paths.Zip(symbol).All(p => p.First.AsSpan().SequenceEqual(p.Second))) return set;
        var points = new List<(int X, int Y)>();
        for (int j = 0; j + 1 < set.Length; j += 2)
            if (Away(set[j], set[j + 1], drawing.Paths) <= 1 && !points.Contains((set[j], set[j + 1]))) points.Add((set[j], set[j + 1]));
        int taken = points.Count;
        var own = EvenLights(drawing.Paths, 3);
        for (int j = 0; j + 1 < own.Length && points.Count < MostLights; j += 2)
        {
            bool far = true;
            for (int k = 0; k < taken && far; k++) far = Math.Max(Math.Abs(points[k].X - own[j]), Math.Abs(points[k].Y - own[j + 1])) > 2;
            if (far && !points.Contains((own[j], own[j + 1]))) points.Add((own[j], own[j + 1]));
        }
        return points.SelectMany(p => new[] { p.X, p.Y }).ToArray();
    }

    /// <summary>The points gather on the corners of the strokes, and on the middle of the long lines.</summary>
    internal static int[] CornerLights(int[][] paths)
    {
        var points = new List<(int X, int Y)>();
        void Point(int x, int y) { if (points.Count < MostLights && !points.Contains((x, y))) points.Add((x, y)); }
        foreach (var path in paths)
            for (int j = 0; j + 1 < path.Length; j += 2) Point(path[j], path[j + 1]);
        foreach (var path in paths)
            for (int j = 2; j + 1 < path.Length; j += 2)
                if (Math.Abs(path[j] - path[j - 2]) + Math.Abs(path[j + 1] - path[j - 1]) >= 6)
                    Point((path[j] + path[j - 2]) / 2, (path[j + 1] + path[j - 1]) / 2);
        return points.SelectMany(p => new[] { p.X, p.Y }).ToArray();
    }

    /// <summary>
    /// The points sit on the corners and, between them, about "gap" grid steps apart along every line, none right
    /// beside another. A drawing with very much line gets a wider gap instead of losing its last strokes.
    /// </summary>
    static int[] EvenLights(int[][] paths, int gap)
    {
        for (; ; gap++)
        {
            var points = new List<(int X, int Y)>();
            foreach (var path in paths)
                for (int j = 0; j + 1 < path.Length; j += 2)
                    if (!points.Contains((path[j], path[j + 1]))) points.Add((path[j], path[j + 1]));
            int corners = points.Count;
            foreach (var path in paths)
                for (int j = 2; j + 1 < path.Length; j += 2)
                {
                    double dx = path[j] - path[j - 2], dy = path[j + 1] - path[j - 1];
                    int parts = (int)Math.Round(Math.Sqrt(dx * dx + dy * dy) / gap);
                    for (int s = 1; s < parts; s++)
                    {
                        int x = (int)Math.Round(path[j - 2] + dx * s / parts, MidpointRounding.AwayFromZero), y = (int)Math.Round(path[j - 1] + dy * s / parts, MidpointRounding.AwayFromZero);
                        if (!points.Any(p => Math.Max(Math.Abs(p.X - x), Math.Abs(p.Y - y)) < 2)) points.Add((x, y));
                    }
                }
            if (points.Count <= MostLights || gap >= 9 || corners >= MostLights)
                return points.Take(MostLights).SelectMany(p => new[] { p.X, p.Y }).ToArray();
        }
    }
}
