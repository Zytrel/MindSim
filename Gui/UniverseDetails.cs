using System.Numerics;

namespace MindSim;

// What the history of the Mind puts into its sky, one thing for each thing that has happened (Tobias: the universe
// looked plain and dull). All of it is made of two shapes only, soft dots and thin threads, so the Windows version,
// the web version (js/universedetails.js, the same numbers) and the moving background draw it alike.
//   the galaxy of the lives   one star for every life that came home, in two arms that grow outwards
//   the drawings              what the Mind has drawn, as figures of stars, as sure as its hand is by now
//   the light of the paths    a cluster of stars in every cloud of light
//   far galaxies              one for every unknown expanse that has arisen
//   ringed worlds             the rare realities that came home
//   comets                    the wishes that came true
sealed partial record Universe
{
    /// <summary>A soft dot: its place in the picture (0…1 from the upper left), how far it reaches (in a picture 1920 wide), colour and strength.</summary>
    public readonly record struct Dot(float X, float Y, float R, Vector3 Tint, float A);
    /// <summary>A thin thread between two places of the picture.</summary>
    public readonly record struct Thread(float X1, float Y1, float X2, float Y2, Vector3 Tint, float A);

    public Dot[] Dots { get; init; } = Array.Empty<Dot>();
    public Thread[] Threads { get; init; } = Array.Empty<Thread>();
    /// <summary>What there is to tell of: stars of the galaxy, drawings, far galaxies, ringed worlds, comets.</summary>
    public int Lived { get; init; }
    public int Figures { get; init; }
    public int Far { get; init; }
    public int Worlds { get; init; }
    public int Comets { get; init; }
}

sealed partial class Book
{
    /// <summary>So many lives at most are a star of their own in the galaxy.</summary>
    const int MostGalaxyStars = 3000;

    static readonly (double X, double Y)[] FigurePlaces =
    {
        (.09, .17), (.23, .09), (.37, .20), (.10, .48), (.25, .37), (.41, .48), (.08, .81), (.23, .68),
        (.37, .82), (.52, .89), (.66, .81), (.80, .88), (.92, .68), (.93, .17), (.54, .11), (.52, .66),
    };

    /// <summary>A number from 0 to 1 for the i-th of many things, the same in both versions (whole numbers only).</summary>
    static double Scatter(int i, int which)
    {
        uint x = unchecked((uint)(i + 1) * 0x9E3779B1u ^ (uint)(which + 1) * 0x85EBCA6Bu);
        x ^= x >> 16;
        x = unchecked(x * 0x7FEB352Du);
        x ^= x >> 15;
        return x / 4294967296.0;
    }

    Universe SkyDetails(Universe u)
    {
        var dots = new List<Universe.Dot>();
        var threads = new List<Universe.Thread>();
        void Dot(double px, double py, double dx, double dy, double r, Vector3 tint, double a) =>
            dots.Add(new((float)(px + dx / 1920), (float)(py + dy / 1080), (float)r, tint, (float)a));
        void Thread(double px, double py, double x1, double y1, double x2, double y2, Vector3 tint, double a) =>
            threads.Add(new((float)(px + x1 / 1920), (float)(py + y1 / 1080), (float)(px + x2 / 1920), (float)(py + y2 / 1080), tint, (float)a));
        static Vector3 Pale(Vector3 c, float white) => Vector3.Lerp(c / MathF.Max(.01f, MathF.Max(c.X, MathF.Max(c.Y, c.Z))), Vector3.One, white);
        var white = new Vector3(.93f, .94f, 1);
        var gold = new Vector3(1, .83f, .6f);

        // The galaxy of the lives.
        int lived = (int)Math.Min(Lives, MostGalaxyStars);
        if (lived > 0)
        {
            double grown = Math.Sqrt(lived / (double)MostGalaxyStars), reach = 110 + 260 * grown;
            const double Cx = .69, Cy = .39;
            double cos = Math.Cos(-.45), sin = Math.Sin(-.45);
            Vector3 inner = Pale(u.TintA, .4f), outer = Pale(u.TintB, .3f);
            Dot(Cx, Cy, 0, 0, reach * .62, Pale(u.TintA, .15f), .13);
            Dot(Cx, Cy, 0, 0, reach * .3, Pale(u.TintA, .55f), .2);
            Dot(Cx, Cy, 0, 0, reach * .1, new(1, .93f, .82f), .55);
            for (int i = 0; i < lived; i++)
            {
                double t = Scatter(i, 0), v = Scatter(i, 1) + Scatter(i, 2) - 1, q = Scatter(i, 3);
                // Most stand in one of the two arms, some drift between them.
                double angle = Scatter(i, 4) < .18 ? Scatter(i, 5) * 2 * Math.PI : (i & 1) * Math.PI + t * 4.4 + v * (1.25 - .7 * t);
                double far = reach * (.05 + .95 * Math.Pow(t, .85)) * (1 + .22 * (Scatter(i, 6) - .5));
                double x = Math.Cos(angle) * far, y = Math.Sin(angle) * far * .52;
                Vector3 tint = q < .55 * u.Warm ? gold : Vector3.Lerp(white, t < .5 ? inner : outer, .7f);
                // The first lives are bright stars; the more there are, the finer each one is.
                double fine = 1 - .45 * grown;
                Dot(Cx, Cy, x * cos - y * sin, x * sin + y * cos, (2.4 + 3.6 * q * q * q) * (.6 + .4 * fine) + .8 * fine, tint, (.5 + .45 * q) * fine);
            }
        }

        // The drawings: every place of the sky holds the symbol drawn most often among those that belong to it.
        int figures = 0;
        var places = new (string Symbol, int Count)?[FigurePlaces.Length];
        foreach (var (symbol, leaf) in drawn)
        {
            if (leaf.Kept.Count == 0) continue;
            int at = (int)(Chance(symbol, 21) * FigurePlaces.Length) % FigurePlaces.Length;
            if (places[at] is not { } held || leaf.Count > held.Count || leaf.Count == held.Count && string.CompareOrdinal(symbol, held.Symbol) < 0)
                places[at] = (symbol, leaf.Count);
        }
        for (int at = 0; at < places.Length; at++)
        {
            if (places[at] is not { } held || View.SymbolPaths(held.Symbol) is not { } paths) continue;
            figures++;
            var sheet = drawn[held.Symbol].Kept[^1];
            var strokes = Draft(paths, held.Symbol, sheet.Seed, HandOf(held.Symbol, sheet.Generation, sheet.Seed));
            Vector3 tint = Stars.TryGetValue("sym." + held.Symbol, out var star) ? Universe.StarTint(star.Group) : white;
            var (px, py) = FigurePlaces[at];
            const double Unit = 6.2;
            Dot(px, py, 0, 0, 96, tint, .07);
            foreach (var (points, ink) in strokes)
            {
                if (ink <= 0) continue;
                for (int i = 0; i < points.Length; i++)
                {
                    double x = points[i].X * Unit, y = -points[i].Y * Unit;
                    bool end = i == 0 || i == points.Length - 1;
                    Dot(px, py, x, y, end ? 6.5 : 4, Vector3.Lerp(tint, Vector3.One, .35f), (end ? .85 : .55) * ink);
                    if (i > 0) Thread(px, py, points[i - 1].X * Unit, -points[i - 1].Y * Unit, x, y, tint, .42 * ink);
                }
            }
        }

        // The light of the paths: stars gathered in every cloud.
        foreach (var c in u.Clouds)
        {
            int n = Math.Min(60, 8 + Walked(c.Path).Times);
            double px = (c.At.X / 1.78 + 1) / 2, py = (1 - c.At.Y) / 2;
            var tint = Pale(c.Tint, .35f);
            string key = c.Path.De + "~" + c.Path.En;
            double turn = Chance(key, 22);
            for (int i = 0; i < n; i++)
            {
                int k = i + (int)(turn * 100000);
                double t = Scatter(k, 7), angle = Scatter(k, 8) * 2 * Math.PI;
                double far = c.Radius * 250 * (Scatter(k, 9) + Scatter(k, 10)) * .75;
                Dot(px, py, Math.Cos(angle) * far, Math.Sin(angle) * far * .8, 2.6 + 3 * t * t, tint, .35 + .4 * t);
            }
        }

        // Far galaxies, clusters and circles: the unknown expanses that have arisen.
        int farOnes = 0;
        foreach (var a in arisen)
        {
            if (Expanses.Of(a.Id) is not { } e) continue;
            farOnes++;
            double px = .05 + .9 * Chance(a.Id, 31), py = .07 + .86 * Chance(a.Id, 32), size = 38 + 34 * Chance(a.Id, 33);
            var one = new Vector3(e.Tint.R, e.Tint.G, e.Tint.B) / 255;
            var two = new Vector3(e.Tint2.R, e.Tint2.G, e.Tint2.B) / 255;
            double lie = Chance(a.Id, 34) * 6.28, squash = .3 + .5 * Chance(a.Id, 35), cos = Math.Cos(lie), sin = Math.Sin(lie);
            Dot(px, py, 0, 0, size * 1.6, one, .16);
            if (e.Kind == "minds")
                for (int i = 0; i < 7; i++)
                {
                    double angle = i * 6.283185307179586 / 7 + lie, x = Math.Cos(angle) * size, y = Math.Sin(angle) * size * .6;
                    Dot(px, py, x, y, 12, two, .3);
                    Dot(px, py, x, y, 4.5, Vector3.Lerp(two, Vector3.One, .5f), .9);
                }
            else
            {
                Dot(px, py, 0, 0, size * .3, Vector3.Lerp(one, Vector3.One, .5f), .6);
                bool knots = e.Kind == "stars";
                for (int i = 0; i < 90; i++)
                {
                    int k = i + a.Id.Length * 997 + (int)(lie * 1000);
                    double t = Math.Pow(Scatter(k, 11), .8), angle = (i & 1) * Math.PI + t * (knots ? 2.2 : 5.2) + (Scatter(k, 12) + Scatter(k, 13) - 1) * (knots ? 1.3 : .8);
                    double x = Math.Cos(angle) * size * 1.5 * t, y = Math.Sin(angle) * size * 1.5 * t * squash;
                    Dot(px, py, x * cos - y * sin, x * sin + y * cos, knots && i % 9 == 0 ? 6 : 2.6, i % 3 == 0 ? two : Vector3.Lerp(one, Vector3.One, .3f), .75 - .45 * t);
                }
            }
        }

        // Ringed worlds: the rare realities of the archive.
        foreach (var r in rare)
        {
            string kind = MindSim.Rare.Id(r.Kind), key = kind + "#" + r.Lives;
            double px = .06 + .88 * Chance(key, 41), py = .08 + .84 * Chance(key, 42), size = 13 + 8 * Chance(key, 43);
            var tint = Universe.Hsv(Chance(kind, 5) * 360, .45f, 1);
            Dot(px, py, 0, 0, size * 3.4, tint, .2);
            Dot(px, py, 0, 0, size * 1.25, tint, .75);
            Dot(px, py, -size * .25, -size * .3, size * .6, Vector3.Lerp(tint, Vector3.One, .7f), .85);
            // Every world has its ring at its own lie, some a second, fainter one around it.
            double lie = -.8 + 1.6 * Chance(key, 44), open = .18 + .25 * Chance(key, 45), c = Math.Cos(lie), s = Math.Sin(lie);
            for (int ring = 0; ring < (Chance(key, 46) < .4 ? 2 : 1); ring++)
                for (int i = 0; i < 64; i++)
                {
                    double angle = i * 6.283185307179586 / 64, wide = size * (2.3 + .9 * ring);
                    double x = Math.Cos(angle) * wide, y = Math.Sin(angle) * wide * open;
                    Dot(px, py, x * c - y * s, x * s + y * c, 2.4 - .5 * ring, Vector3.Lerp(tint, Vector3.One, .45f), .7 - .35 * ring);
                }
        }

        // Comets: the latest wishes that came true.
        int comets = Math.Min(7, granted.Count);
        for (int k = granted.Count - comets; k < granted.Count; k++)
        {
            string key = granted[k].Id + "#" + k;
            double px = .06 + .84 * Chance(key, 51), py = .1 + .75 * Chance(key, 52), lie = -.25 - .5 * Chance(key, 53), length = 110 + 90 * Chance(key, 54);
            var rose = new Vector3(1, .66f, .74f);
            double dx = Math.Cos(lie) * length / 9, dy = Math.Sin(lie) * length / 9;
            Dot(px, py, 0, 0, 18, rose, .4);
            Dot(px, py, 0, 0, 6, new(1, .92f, .94f), .95);
            for (int i = 0; i < 9; i++)
            {
                Thread(px, py, dx * i, dy * i, dx * (i + 1), dy * (i + 1), rose, .5 * (1 - i / 9.0));
                Dot(px, py, dx * (i + .7), dy * (i + .7), 9 - i * .7, rose, .22 * (1 - i / 9.0));
            }
        }

        return u with { Dots = dots.ToArray(), Threads = threads.ToArray(), Lived = lived, Figures = figures, Far = farOnes, Worlds = rare.Count, Comets = comets };
    }
}
