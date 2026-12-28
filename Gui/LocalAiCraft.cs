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
    sealed record Craft(double Quality, int[] Lights, Rating Rating);

    /// <summary>
    /// How a drawing is rated, each part from 0 to 1. With a symbol drawn by hand for its thing ("Template"): how
    /// close it comes to it, whether its small marks are there ("Marks": eyes, a keyhole; null where the symbol has none),
    /// how calm its lines are (none crossing without need) and how much of the sheet it uses.
    /// Without one, what can be seen: the sheet used, calm lines, enough line, and the practice of the hand.
    /// </summary>
    internal sealed record Rating(double Total, bool Template, double Likeness, double Calm, double Sheet, double Line, double Practice, double? Marks = null)
    {
        /// <summary>The rating as it is shown: from 0 to 10 with one decimal ("7,6" in German).</summary>
        public string Mark(bool german) => (Total * 10).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture).Replace('.', german ? ',' : '.');

        /// <summary>The rating in words, with what it is made of.</summary>
        public Txt Words()
        {
            static string P(double share) => $"{share * 100:0} %";
            return Template
                ? new Txt($"Bewertung {Mark(true)} von 10 · Nähe zur Vorlage {P(Likeness)}{(Marks is { } m ? $" · Augen und Punkte {P(m)}" : "")} · ruhige Linien {P(Calm)} · Blatt genutzt {P(Sheet)}",
                          $"Rating {Mark(false)} of 10 · close to the template {P(Likeness)}{(Marks is { } n ? $" · eyes and dots {P(n)}" : "")} · calm lines {P(Calm)} · sheet used {P(Sheet)}")
                : new Txt($"Bewertung {Mark(true)} von 10 · Blatt genutzt {P(Sheet)} · ruhige Linien {P(Calm)} · genug Linie {P(Line)} · Übung der Hand {P(Practice)}",
                          $"Rating {Mark(false)} of 10 · sheet used {P(Sheet)} · calm lines {P(Calm)} · enough line {P(Line)} · practice of the hand {P(Practice)}");
        }
    }

    /// <summary>
    /// The rating of a drawing, for showing it. One that is in the sketchbook has it from when it came in; any other
    /// (a favourite the sketchbook has let go) is rated now, against the symbol of its thing if there is one.
    /// </summary>
    internal static Rating RatingOf(Drawing drawing, string? thing = null)
    {
        if (crafts.TryGetValue(drawing, out var craft)) return craft.Rating;
        int[][]? symbol = null;
        if (thing != null) templates.TryGetValue(thing, out symbol);
        return Rate(drawing, symbol);
    }

    /// <summary>Whether this is the drawing of its thing that is rated best: the one a reality with a sure hand shows.</summary>
    internal static bool Best(string thing, Drawing drawing) => ranked.TryGetValue(thing, out var order) && order.Length > 1 && ReferenceEquals(order[^1], drawing);
    static readonly ConditionalWeakTable<Drawing, Craft> crafts = new();

    /// <summary>Looks at a drawing of a thing once, when it comes into the sketchbook.</summary>
    static void Regard(string thing, Drawing drawing)
    {
        templates.TryGetValue(thing, out var symbol);
        var rating = Rate(drawing, symbol);
        crafts.AddOrUpdate(drawing, new Craft(rating.Total, LightsOf(drawing, symbol), rating));
    }

    /// <summary>How well a drawing came out, from 0 to 1 (one that is in no sketchbook is judged by what can be seen).</summary>
    internal static double Quality(Drawing drawing) => crafts.TryGetValue(drawing, out var craft) ? craft.Quality : QualityOf(drawing, null);

    /// <summary>The points of light of a drawing (x, y, x, y …).</summary>
    internal static int[] Lights(Drawing drawing) => crafts.TryGetValue(drawing, out var craft) ? craft.Lights : CornerLights(drawing.Paths);

    /// <summary>
    /// The kept drawings of a thing from the least to the best. What has the same rating as it is shown (from 0
    /// to 10, with one decimal) counts as equally good, and then the later one is the better.
    /// </summary>
    static Drawing[] Ranked(IReadOnlyList<Drawing> versions) =>
        Enumerable.Range(0, versions.Count).OrderBy(k => MarkOf(versions[k])).ThenBy(k => k).Select(k => versions[k]).ToArray();

    static int MarkOf(Drawing drawing) => (int)Math.Round(Quality(drawing) * 100);

    // ---------------------------------------------------------------- How well it came out

    /// <summary>
    /// With a symbol drawn by hand for the thing: above all how close the strokes are to it and it to the strokes
    /// (so proportions, missing parts and parts too many all count) and whether its small marks are there, which hardly
    /// count along the strokes although a cat without eyes is no cat, then lines that cross without need, then how
    /// much of the sheet is used. Without one only what can be seen: the sheet used, few crossings, enough line,
    /// and the practice of the hand that made it.
    /// </summary>
    static double QualityOf(Drawing drawing, int[][]? symbol) => Rate(drawing, symbol).Total;

    /// <summary>The same with its parts, for showing them (see Rating).</summary>
    static Rating Rate(Drawing drawing, int[][]? symbol)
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
        if (right < left) return new Rating(0, symbol != null, 0, 0, 0, 0, drawing.Hand);
        double spread = Math.Min(1, (right - left + high - low) / 28.0);
        int crossings = Crossings(paths);
        if (symbol != null)
        {
            double apart = (Apart(paths, symbol) + Apart(symbol, paths)) / 2;
            double likeness = 1 - Math.Min(1, apart / 3.5);
            double calm = 1 - Math.Min(1, Math.Max(0, crossings - Crossings(symbol)) / 4.0);
            // The sheet counts as far as the symbol itself uses it.
            var all = symbol.SelectMany(p => Enumerable.Range(0, p.Length / 2).Select(k => (X: p[2 * k], Y: p[2 * k + 1]))).ToArray();
            spread = Math.Min(1, spread / Math.Clamp((all.Max(p => p.X) - all.Min(p => p.X) + all.Max(p => p.Y) - all.Min(p => p.Y)) / 28.0, .1, 1));
            var (marks, count) = MarksMet(paths, symbol);
            double weight = count == 0 ? 0 : Math.Min(.4, .1 + .1 * count), like = (1 - weight) * likeness + weight * marks;
            return new Rating(.75 * like + .15 * calm + .1 * spread, true, likeness, calm, spread, Math.Min(1, length / 40), drawing.Hand, count == 0 ? null : marks);
        }
        double quiet = 1 - Math.Min(1, crossings / Math.Max(3.0, segments * .5));
        return new Rating(.3 * spread + .3 * quiet + .2 * Math.Min(1, length / 40) + .2 * drawing.Hand, false, 0, quiet, spread, Math.Min(1, length / 40), drawing.Hand);
    }

    /// <summary>
    /// How many of the small marks of a symbol (single points and strokes no longer than two steps: eyes, a keyhole)
    /// a drawing has in their places, from 0 to 1, and how many there are. Each mark of the drawing counts once.
    /// </summary>
    static (double Met, int Count) MarksMet(int[][] paths, int[][] symbol)
    {
        static List<(double X, double Y)> Marks(int[][] of)
        {
            var found = new List<(double, double)>();
            foreach (var p in of)
            {
                var xs = p.Where((_, k) => k % 2 == 0).ToArray(); var ys = p.Where((_, k) => k % 2 == 1).ToArray();
                if (xs.Length > 0 && ys.Length > 0 && xs.Max() - xs.Min() <= 2 && ys.Max() - ys.Min() <= 2) found.Add(((xs.Max() + xs.Min()) / 2.0, (ys.Max() + ys.Min()) / 2.0));
            }
            return found;
        }
        var wanted = Marks(symbol); var there = Marks(paths);
        int count = wanted.Count;
        double met = 0;
        while (wanted.Count > 0 && there.Count > 0)
        {
            var (a, b, away) = wanted.SelectMany(w => there.Select(t => (w, t, Math.Sqrt(Math.Pow(w.X - t.X, 2) + Math.Pow(w.Y - t.Y, 2))))).MinBy(m => m.Item3);
            met += 1 - Math.Min(1, away / 3);
            wanted.Remove(a); there.Remove(b);
        }
        return (count == 0 ? 1 : met / count, count);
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
