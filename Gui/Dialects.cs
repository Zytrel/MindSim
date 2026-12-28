using System.Text;

namespace MindSim;

// Dialects of drawing (Windows version, while the local AI draws). Every reality has a slight manner of its own
// from the start, too slight to be seen. Along a quantum echo two realities take a little of each other's manner;
// when the same two exchange echoes again and again, what they have in common grows, and both draw like that from
// then on: rounder and softer, or with straight, geometric contours, leaning to one side, or with strikingly few
// points of light. Whoever they echo with later takes a little of it along, so a manner spreads among those who
// are connected. Now and then a new reality has, from its first day, the handwriting of one that is long gone.
//
// A manner never changes a drawing of the sketchbook: it is the way one reality shows it, in its dreams, in the
// figures of its points and later as a star in the Afterglow.

sealed partial class Signs
{
    /// <summary>The manner of the hand: round and soft (+) or geometric (−), leaning right (+) or left (−), few points of light (+). Each from −1 to 1.</summary>
    public double Soft { get; set; }
    public double Slant { get; set; }
    public double Sparse { get; set; }
    /// <summary>With which lives it has exchanged echoes, and how often.</summary>
    public Dictionary<int, int> Met { get; } = new();
    /// <summary>The life whose handwriting it has had from its first day (long gone by then), or null.</summary>
    public Txt? Like { get; set; }
    /// <summary>Echoes or an earlier life have shaped the manner: it is no longer the one this life began with.</summary>
    public bool Shaped { get; set; }

    /// <summary>From here on a trait can be seen a little, and from here on clearly.</summary>
    public const double Hint = .3, Clear = .6;

    /// <summary>The slight manner a life starts with: its own, and too slight to be seen.</summary>
    void Lean(int lifeId)
    {
        static double Part(int id, uint salt)
        {
            uint h = ((uint)id + salt) * 2246822519u;
            h ^= h >> 15; h *= 2654435761u; h ^= h >> 13;
            return ((h & 0xFFFF) / 65535.0 * 2 - 1) * .15;
        }
        // (Three numbers chosen so that the first lives of a world lean as often one way as the other.)
        (Soft, Slant, Sparse) = (Part(lifeId, 1098), Part(lifeId, 3123), Part(lifeId, 3835));
    }

    static int Step(double trait) => Math.Abs(trait) >= Clear ? 2 * Math.Sign(trait) : Math.Abs(trait) >= Hint ? Math.Sign(trait) : 0;

    /// <summary>What can be seen of the manner: each trait not at all (0), a little (1) or clearly (2), with its direction.</summary>
    public (int Soft, int Slant, int Sparse) Manner => (Step(Soft), Step(Slant), Math.Max(0, Step(Sparse)));

    /// <summary>The manner has at least one clear trait: a handwriting others can know it by.</summary>
    public bool Distinct => Manner is var (soft, slant, sparse) && (Math.Abs(soft) == 2 || Math.Abs(slant) == 2 || sparse == 2);

    /// <summary>Both have a handwriting others can know them by, and it is the same one.</summary>
    public bool Kin(Signs other) => Distinct && other.Distinct && Manner == other.Manner;

    /// <summary>The manner in words ("round and soft, slightly to the right"), or null while nothing of it can be seen.</summary>
    public Txt? MannerName()
    {
        var (soft, slant, sparse) = Manner;
        var parts = new List<Txt>();
        if (soft != 0) parts.Add(soft > 0 ? (soft == 2 ? new("rund und weich", "round and soft") : new("etwas runder", "a little rounder"))
                                          : (soft == -2 ? new("geometrisch", "geometric") : new("etwas kantiger", "a little more angular")));
        if (slant != 0) parts.Add(Math.Abs(slant) == 2
            ? (slant > 0 ? new("nach rechts geneigt", "leaning to the right") : new("nach links geneigt", "leaning to the left"))
            : (slant > 0 ? new("leicht nach rechts", "slightly to the right") : new Txt("leicht nach links", "slightly to the left")));
        if (sparse != 0) parts.Add(sparse == 2 ? new("mit wenigen Lichtpunkten", "with few points of light") : new("mit weniger Lichtpunkten", "with fewer points of light"));
        return parts.Count == 0 ? null : new(string.Join(", ", parts.Select(p => p.De)), string.Join(", ", parts.Select(p => p.En)));
    }

    /// <summary>Takes over the handwriting of a life that is long gone.</summary>
    public void Inherit(Signs from, Txt name)
    {
        (Soft, Slant, Sparse) = (from.Soft, from.Slant, from.Sparse);
        Like = name;
        Shaped = true;
    }
}

static partial class LocalAi
{
    /// <summary>So much the common manner of two realities grows with every further echo between them.</summary>
    const double MannerGain = .3;
    /// <summary>So much of a stronger manner the fainter one takes over at the first echo between two, and so much of a handwriting at the second.</summary>
    const double FirstShare = .1, SecondShare = .35;
    /// <summary>One new life in so many has the handwriting of a life long gone, and so many lives must lie between them.</summary>
    const int HeirOneIn = 16, LongGone = 12;

    /// <summary>
    /// Along a quantum echo, while the local AI draws: at their first echo each of the two takes a little of the
    /// other's manner. From the second echo between the same two on, what they have in common grows with every
    /// echo, and both draw like that from now on. Answers for each of the two whether its handwriting has just
    /// become one others can know it by.
    /// </summary>
    internal static (bool Sender, bool Target) Attune(Reality sender, Reality target)
    {
        if (!Sketching || sender.Alien || target.Alien || sender == target) return (false, false);
        Signs a = sender.Signs, b = target.Signs;
        bool before1 = a.Distinct, before2 = b.Distinct;
        int times = a.Met.GetValueOrDefault(target.LifeId) + 1;
        a.Met[target.LifeId] = b.Met[sender.LifeId] = times;
        a.Shaped = b.Shaped = true;
        static double Size(Signs s) => Math.Sqrt(s.Soft * s.Soft + s.Slant * s.Slant + s.Sparse * s.Sparse);
        double sizeA = Size(a), sizeB = Size(b);
        if (times == 1)
        {
            // A first echo: the one with the fainter manner takes a little of the other's. Nobody loses any of its own.
            var (faint, strong) = sizeA < sizeB ? (a, b) : (b, a);
            faint.Soft += (strong.Soft - faint.Soft) * FirstShare; faint.Slant += (strong.Slant - faint.Slant) * FirstShare; faint.Sparse += (strong.Sparse - faint.Sparse) * FirstShare;
        }
        else if (before1 != before2)
        {
            // One of them has a handwriting of its own and keeps it. The other comes closer to it, and with the
            // third echo between the two it draws like that as well.
            var (own, other) = before1 ? (a, b) : (b, a);
            double share = times >= 3 ? 1 : SecondShare;
            other.Soft += (own.Soft - other.Soft) * share; other.Slant += (own.Slant - other.Slant) * share; other.Sparse += (own.Sparse - other.Sparse) * share;
        }
        else if (!before1)
        {
            // They know each other, and neither has a handwriting yet: what they have in common grows with every
            // further echo, and both draw like that from now on.
            double soft = (a.Soft + b.Soft) / 2, slant = (a.Slant + b.Slant) / 2, sparse = (a.Sparse + b.Sparse) / 2;
            double size = Math.Sqrt(soft * soft + slant * slant + sparse * sparse);
            if (size > 1e-6)
            {
                double grown = (size + MannerGain * (times - 1)) / size;
                soft = Math.Clamp(soft * grown, -1, 1); slant = Math.Clamp(slant * grown, -1, 1); sparse = Math.Clamp(sparse * grown, -1, 1);
            }
            (a.Soft, a.Slant, a.Sparse) = (b.Soft, b.Slant, b.Sparse) = (soft, slant, sparse);
        }
        return (!before1 && a.Distinct, !before2 && b.Distinct);
    }

    /// <summary>
    /// A life begins: now and then it has the handwriting of a life that is long gone (one whose handwriting others
    /// could know it by). Which life gets one, and whose, follows from the life alone, not from the dice of its
    /// world. Answers the name of that earlier life, or null.
    /// </summary>
    internal static Txt? Heritage(Reality born, IReadOnlyList<MemoryStar> archive)
    {
        if (!Sketching || born.Alien || archive.Count <= LongGone) return null;
        uint h = (uint)born.LifeId * 2654435761u;
        h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
        if (h % HeirOneIn != 0) return null;
        var gone = new List<MemoryStar>();
        for (int k = LongGone; k < archive.Count && gone.Count < 400; k++)
            if (!archive[k].Alien && !archive[k].Guest && archive[k].Signs.Distinct) gone.Add(archive[k]);
        if (gone.Count == 0) return null;
        var earlier = gone[(int)((h >> 8) % (uint)gone.Count)];
        born.Signs.Inherit(earlier.Signs, earlier.Life.Reality);
        return earlier.Life.Reality;
    }
}

/// <summary>What a manner makes of a drawing: its strokes and its points of light, on the grid from -9 to 9.</summary>
static class Dialect
{
    /// <summary>
    /// The drawing as a hand with this manner shows it. Round and soft: long lines get a point in their middle and
    /// every corner gives way towards its neighbours. Geometric: the corners move onto a coarse grid and what is
    /// nearly straight becomes straight. Leaning: the top moves to one side, the bottom to the other. Few points of
    /// light: only some of them stay. The points of light keep their place along their stroke.
    /// </summary>
    public static (int[][] Paths, int[] Points) Apply(int[][] paths, int[] points, int soft, int slant, int sparse)
    {
        if (soft == 0 && slant == 0 && sparse == 0) return (paths, points);
        var shaped = paths.Select(p => soft > 0 ? Rounded(p, soft) : soft < 0 ? Squared(p, -soft) : p.Select(n => (double)n).ToArray()).ToArray();
        if (soft > 0)
        {
            // A stroke that began or ended on another one still does: its end goes along with the corner it sat on.
            var ends = shaped.Select(stroke => stroke.ToArray()).ToArray();
            for (int i = 0; i < paths.Length; i++)
            {
                if (paths[i].Length < 4 || (paths[i][0] == paths[i][^2] && paths[i][1] == paths[i][^1])) continue;
                foreach (int at in new[] { 0, paths[i].Length - 2 })
                {
                    var moved = Follow(new[] { paths[i][at], paths[i][at + 1] }, paths, shaped, i, .6);
                    int to = at == 0 ? 0 : ends[i].Length - 2;
                    (ends[i][to], ends[i][to + 1]) = (moved[0], moved[1]);
                }
            }
            shaped = ends;
        }
        var lights = soft == 0 ? points.Select(n => (double)n).ToArray() : Follow(points, paths, shaped);
        if (slant != 0)
        {
            double lean = .17 * slant;
            foreach (var list in shaped.Append(lights))
                for (int j = 0; j + 1 < list.Length; j += 2) list[j] += lean * list[j + 1];
        }
        double reach = 9;
        foreach (var list in shaped.Append(lights)) foreach (double n in list) reach = Math.Max(reach, Math.Abs(n));
        static int Whole(double n, double reach) => (int)Math.Round(n * 9 / reach, MidpointRounding.AwayFromZero);
        var strokes = new List<int[]>();
        foreach (var stroke in shaped)
        {
            var path = new List<int>();
            for (int j = 0; j + 1 < stroke.Length; j += 2)
            {
                int x = Whole(stroke[j], reach), y = Whole(stroke[j + 1], reach);
                if (path.Count < 2 || path[^2] != x || path[^1] != y) { path.Add(x); path.Add(y); }
            }
            if (path.Count >= 2) strokes.Add(path.ToArray());
        }
        var seen = new List<(int X, int Y)>();
        for (int j = 0; j + 1 < lights.Length; j += 2)
        {
            var point = (Whole(lights[j], reach), Whole(lights[j + 1], reach));
            if (!seen.Contains(point)) seen.Add(point);
        }
        if (sparse > 0 && seen.Count > 6)
        {
            double share = Math.Max(sparse == 1 ? .7 : .45, 6.0 / seen.Count);
            seen = seen.Where((_, k) => Math.Floor((k + 1) * share) > Math.Floor(k * share)).ToList();
        }
        return (strokes.ToArray(), seen.SelectMany(p => new[] { p.X, p.Y }).ToArray());
    }

    /// <summary>
    /// Every corner between two lines of some length is cut off, by one grid step or by two. What is drawn in
    /// short steps is a curve already and stays as it is.
    /// </summary>
    static double[] Rounded(int[] path, int level)
    {
        var points = new List<(double X, double Y)>();
        for (int j = 0; j + 1 < path.Length; j += 2) points.Add((path[j], path[j + 1]));
        if (points.Count < 3) return path.Select(v => (double)v).ToArray();
        bool closed = points[0] == points[^1] && points.Count > 3;
        var next = new List<(double X, double Y)>();
        int count = closed ? points.Count - 1 : points.Count;
        void Corner((double X, double Y) v, (double X, double Y) a, (double X, double Y) b)
        {
            double la = Math.Sqrt(Math.Pow(a.X - v.X, 2) + Math.Pow(a.Y - v.Y, 2)), lb = Math.Sqrt(Math.Pow(b.X - v.X, 2) + Math.Pow(b.Y - v.Y, 2));
            double turn = la == 0 || lb == 0 ? 0 : Math.Abs((a.X - v.X) * (b.Y - v.Y) - (a.Y - v.Y) * (b.X - v.X)) / (la * lb);
            if (la < 3 || lb < 3 || turn < .3) { next.Add(v); return; }
            double ca = Math.Min(level, Math.Floor(.45 * la)) / la, cb = Math.Min(level, Math.Floor(.45 * lb)) / lb;
            next.Add((Math.Round(v.X + (a.X - v.X) * ca), Math.Round(v.Y + (a.Y - v.Y) * ca)));
            next.Add((Math.Round(v.X + (b.X - v.X) * cb), Math.Round(v.Y + (b.Y - v.Y) * cb)));
        }
        if (closed)
        {
            for (int k = 0; k < count; k++) Corner(points[k], points[(k + count - 1) % count], points[(k + 1) % count]);
            next.Add(next[0]);
        }
        else
        {
            next.Add(points[0]);
            for (int k = 1; k + 1 < count; k++) Corner(points[k], points[k - 1], points[k + 1]);
            next.Add(points[^1]);
        }
        return next.SelectMany(p => new[] { p.X, p.Y }).ToArray();
    }

    static double[] Squared(int[] path, int level)
    {
        // A little: only what is nearly straight becomes straight. Clearly: the corners also move onto a coarse grid.
        int grid = level == 1 ? 1 : 3;
        double near = level == 1 ? 1.0 : 1.2;
        var points = new List<(double X, double Y)>();
        for (int j = 0; j + 1 < path.Length; j += 2)
        {
            int most = 9 / grid * grid;
            // A point right between two places of the grid goes to the even one: the drawing neither grows nor shrinks.
            var p = ((double)Math.Clamp((int)Math.Round(path[j] / (double)grid, MidpointRounding.ToEven) * grid, -most, most),
                     (double)Math.Clamp((int)Math.Round(path[j + 1] / (double)grid, MidpointRounding.ToEven) * grid, -most, most));
            if (points.Count == 0 || points[^1] != p) points.Add(p);
        }
        // What is nearly straight becomes straight.
        for (int k = 1; k + 1 < points.Count;)
        {
            var (a, b, c) = (points[k - 1], points[k], points[k + 1]);
            double dx = c.Item1 - a.Item1, dy = c.Item2 - a.Item2, l = Math.Sqrt(dx * dx + dy * dy);
            double off = l == 0 ? double.MaxValue : Math.Abs(dx * (b.Item2 - a.Item2) - dy * (b.Item1 - a.Item1)) / l;
            double along = l == 0 ? 0 : ((b.Item1 - a.Item1) * dx + (b.Item2 - a.Item2) * dy) / (l * l);
            if (off < near && along is > 0 and < 1) points.RemoveAt(k); else k++;
        }
        return points.SelectMany(p => new[] { p.Item1, p.Item2 }).ToArray();
    }

    /// <summary>Every point of light keeps its place along the stroke it sits on, wherever that stroke has moved to.</summary>
    static double[] Follow(int[] points, int[][] paths, double[][] shaped, int except = -1, double within = double.MaxValue)
    {
        var moved = new double[points.Length];
        for (int j = 0; j + 1 < points.Length; j += 2)
        {
            double x = points[j], y = points[j + 1], least = double.MaxValue, share = 0, nx = x, ny = y;
            int on = -1;
            for (int i = 0; i < paths.Length; i++)
            {
                if (i == except) continue;
                var path = paths[i];
                double whole = 0, walked = 0;
                for (int k = 2; k + 1 < path.Length; k += 2) whole += Math.Sqrt(Math.Pow(path[k] - path[k - 2], 2) + Math.Pow(path[k + 1] - path[k - 1], 2));
                if (path.Length == 2)
                {
                    double d = Math.Sqrt(Math.Pow(x - path[0], 2) + Math.Pow(y - path[1], 2));
                    if (d < least) (least, on, share, nx, ny) = (d, i, 0, path[0], path[1]);
                }
                for (int k = 2; k + 1 < path.Length; k += 2)
                {
                    double ax = path[k - 2], ay = path[k - 1], dx = path[k] - ax, dy = path[k + 1] - ay, l = dx * dx + dy * dy;
                    double t = l == 0 ? 0 : Math.Clamp(((x - ax) * dx + (y - ay) * dy) / l, 0, 1);
                    double d = Math.Sqrt(Math.Pow(x - ax - t * dx, 2) + Math.Pow(y - ay - t * dy, 2));
                    if (d < least) (least, on, share, nx, ny) = (d, i, whole == 0 ? 0 : (walked + t * Math.Sqrt(l)) / whole, ax + t * dx, ay + t * dy);
                    walked += Math.Sqrt(l);
                }
            }
            if (least > within) on = -1;   // it sits on no other stroke: it stays where it is
            var (px, py) = on < 0 ? (x, y) : At(shaped[on], share);
            if (on < 0) (nx, ny) = (x, y);
            moved[j] = px + (x - nx); moved[j + 1] = py + (y - ny);
        }
        return moved;
    }

    static (double X, double Y) At(double[] stroke, double share)
    {
        if (stroke.Length < 4) return stroke.Length >= 2 ? (stroke[0], stroke[1]) : (0, 0);
        double whole = 0;
        for (int k = 2; k + 1 < stroke.Length; k += 2) whole += Math.Sqrt(Math.Pow(stroke[k] - stroke[k - 2], 2) + Math.Pow(stroke[k + 1] - stroke[k - 1], 2));
        double want = share * whole;
        for (int k = 2; k + 1 < stroke.Length; k += 2)
        {
            double l = Math.Sqrt(Math.Pow(stroke[k] - stroke[k - 2], 2) + Math.Pow(stroke[k + 1] - stroke[k - 1], 2));
            if (want <= l || k + 3 >= stroke.Length)
            {
                double t = l == 0 ? 0 : Math.Clamp(want / l, 0, 1);
                return (stroke[k - 2] + t * (stroke[k] - stroke[k - 2]), stroke[k - 1] + t * (stroke[k + 1] - stroke[k - 1]));
            }
            want -= l;
        }
        return (stroke[^2], stroke[^1]);
    }

    /// <summary>For the self-test: a few symbols in every manner, as a picture file (SVG).</summary>
    public static string Sheet(IReadOnlyList<(string Name, int[][] Paths, int[] Points)> symbols, bool german = false)
    {
        (Txt Name, int Soft, int Slant, int Sparse)[] manners =
        {
            (new("wie gezeichnet", "as drawn"), 0, 0, 0), (new("etwas runder", "a little rounder"), 1, 0, 0), (new("rund und weich", "round and soft"), 2, 0, 0),
            (new("etwas kantiger", "a little angular"), -1, 0, 0), (new("geometrisch", "geometric"), -2, 0, 0),
            (new("nach rechts geneigt", "leaning right"), 0, 2, 0), (new("nach links geneigt", "leaning left"), 0, -2, 0), (new("wenige Lichtpunkte", "few points"), 0, 0, 2),
            (new("rund, leicht geneigt", "round, leaning"), 2, 1, 0), (new("geometrisch, wenige", "geometric, few"), -2, 0, 2),
        };
        const int cell = 130, left = 110;
        var svg = new StringBuilder();
        svg.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{left + manners.Length * cell}\" height=\"{symbols.Count * cell + 24}\" style=\"background:#0a1224\">\n");
        for (int k = 0; k < manners.Length; k++)
            svg.Append($"<text x=\"{left + k * cell + 6}\" y=\"16\" fill=\"#8496b8\" font-family=\"sans-serif\" font-size=\"12\">{(german ? manners[k].Name.De : manners[k].Name.En)}</text>\n");
        for (int row = 0; row < symbols.Count; row++)
        {
            svg.Append($"<text x=\"12\" y=\"{24 + row * cell + cell / 2 + 5}\" fill=\"#96aac8\" font-family=\"sans-serif\" font-size=\"15\">{symbols[row].Name}</text>\n");
            for (int k = 0; k < manners.Length; k++)
            {
                var (paths, points) = Apply(symbols[row].Paths, symbols[row].Points, manners[k].Soft, manners[k].Slant, manners[k].Sparse);
                double cx = left + k * cell + cell / 2.0, cy = 24 + row * cell + cell / 2.0, unit = cell / 22.0;
                foreach (var path in paths)
                    if (path.Length >= 4)
                        svg.Append("<polyline points=\"" + string.Join(" ", Enumerable.Range(0, path.Length / 2).Select(i => FormattableString.Invariant($"{cx + path[2 * i] * unit:0.#},{cy - path[2 * i + 1] * unit:0.#}")))
                                   + "\" fill=\"none\" stroke=\"#ffdc9b\" stroke-opacity=\".5\" stroke-width=\"1.4\" stroke-linejoin=\"round\" stroke-linecap=\"round\"/>\n");
                for (int i = 0; i + 1 < points.Length; i += 2)
                    svg.Append(FormattableString.Invariant($"<circle cx=\"{cx + points[i] * unit:0.#}\" cy=\"{cy - points[i + 1] * unit:0.#}\" r=\"2.2\" fill=\"#ffffff\"/>\n"));
            }
        }
        svg.Append("</svg>\n");
        return svg.ToString();
    }
}
