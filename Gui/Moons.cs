using System.Numerics;
using Raylib_cs;
using static System.MathF;

namespace MindSim;

/// <summary>One reality on its orbit around a mind in the distance.</summary>
class Moon
{
    public Color Color, Light;
    public float Size, Grow, Delay, Angle, Radius, Flat = 1;
    public bool Dying;
    public Quaternion Frame = Quaternion.Identity;
    public Vector3 U, W;
    public Slot? Place;
    // Its own loose orbit.
    public Quaternion WildFrame;
    public float WildRadius, WildFlat, WildSpeed;

    /// <summary>Where the reality of the mind at <paramref name="pos"/> stands at the orbit angle <paramref name="a"/>, <paramref name="d"/> units out.</summary>
    public Vector3 At(Vector3 pos, float a, float d) => pos + (U * Cos(a) + W * Sin(a)) * d;
}

/// <summary>A place in a figure: the orbit and the angle relative to the turning figure.</summary>
record Slot(Quaternion Frame, float Radius, float Phase);

// Each mind in the distance carries its own realities: how many, in which colours, on which orbits.
// They take turns: for a while they drift loosely on crossing orbits, then they softly gather into a regular
// figure (one ring, two staggered rings, a spiral, a turning bar or an atom), which keeps its shape while it turns.
// Their number follows the mind's practice: few at the start, up to nine with full practice, now and then one more or less.
// Practice also brings order: the loose times grow rarer and shorter, with full practice only the figures change.
// Keep in step with web/js/moons.js.
class MoonSystem
{
    const float Outer = 7.4f;
    const int Figures = 5;
    readonly Func<float> rnd;
    readonly float hue, palette, size, baseRadius;
    public readonly float Speed;
    public readonly int Favourite;
    public List<Moon> Moons = new();
    float turn, order, phaseLeft, clock, changeIn, tilt, twist, skill;
    int drift, figure = -1, arms;
    bool ordered;
    Quaternion figureFrame;

    /// <summary>The number of realities a mind with this practice (0 to 1) carries: 2 at the start, 9 with full practice.</summary>
    public static int RealitiesFor(double skill) => 2 + (int)Math.Round(Math.Clamp(skill, 0, 1) * 7);

    /// <summary>The realities of one mind in the distance with the colour <paramref name="hue"/>; <paramref name="rnd"/> returns numbers in [0, 1).</summary>
    public MoonSystem(Func<float> rnd, float hue, double skill, int identity)
    {
        this.rnd = rnd; this.hue = hue; this.skill = (float)Math.Clamp(skill, 0, 1);
        Favourite = identity % Figures;
        palette = rnd(); size = .8f + rnd() * .4f; baseRadius = 2.3f + rnd() * 1.2f;
        Speed = (.07f + rnd() * .08f) * (rnd() < .5f ? -1 : 1);
        turn = rnd() * Tau;
        ordered = rnd() < .6f + .4f * this.skill; order = ordered ? 1 : 0;
        phaseLeft = ordered ? 20 + rnd() * 40 : 10 + rnd() * 20;
        changeIn = 30 + rnd() * 40;
        PickFigure();
        int count = Wanted(skill);
        for (int m = 0; m < count; m++) Add(.5f + m * .7f);
        Layout();
        foreach (var moon in Moons) PutInPlace(moon);
    }

    int Wanted(double skill) => Math.Clamp(RealitiesFor(skill) + drift, 2, 9);
    List<Moon> Living => Moons.Where(m => !m.Dying).ToList();

    void PickFigure()
    {
        // Keep the transitions varied. With practice the same silhouette
        // returns more often and stays a little longer.
        int before = figure;
        if (before != Favourite && rnd() < .72f * skill * skill)
            figure = Favourite;
        else
        {
            figure = (int)(rnd() * (before < 0 ? Figures : Figures - 1));
            if (before >= 0 && figure >= before) figure++;
        }
        figureFrame = Frame(Tilted(Vector3.UnitY, .15f + rnd() * .85f, rnd() * Tau), rnd() * Tau);
        tilt = .9f + rnd() * .5f; arms = rnd() < .5f ? 1 : 2; twist = .55f + rnd() * .4f;
    }

    /// <summary>A new reality with its own colour; it rises out of the mind after <paramref name="delay"/> seconds.</summary>
    Moon Add(float delay)
    {
        int m = Moons.Count;
        // Mono, related shades, a contrasting companion every third orbit, or pale silver.
        float h = hue, s = .4f + rnd() * .2f;
        if (palette < .3f) s = .54f;
        else if (palette < .65f) h += (rnd() * 2 - 1) * 35;
        else if (palette < .85f) h += m % 3 == 1 ? 160 + rnd() * 40 : (rnd() * 2 - 1) * 12;
        else { h += (rnd() * 2 - 1) * 20; s = .18f + rnd() * .12f; }
        var color = Raylib.ColorFromHSV((h % 360 + 360) % 360, s, 1);
        var light = new Color((byte)(color.R + (255 - color.R) * .78f), (byte)(color.G + (255 - color.G) * .78f), (byte)(color.B + (255 - color.B) * .78f), (byte)255);
        var moon = new Moon { Color = color, Light = light, Size = size * (.75f + rnd() * .5f), Delay = clock + delay, Angle = rnd() * Tau };
        Scatter(moon);
        Moons.Add(moon);
        return moon;
    }

    /// <summary>A loose orbit of its own: any tilt, any distance, a little faster near the mind.</summary>
    void Scatter(Moon moon)
    {
        // The more practice, the tidier even the loose orbits: they tilt less against each other.
        moon.WildFrame = Frame(Tilted(Vector3.UnitY, rnd() * 1.5f * (1 - .6f * skill), rnd() * Tau), rnd() * Tau);
        moon.WildRadius = baseRadius + rnd() * (Outer - baseRadius);
        moon.WildFlat = .55f + rnd() * .45f;
        moon.WildSpeed = Pow(baseRadius / moon.WildRadius, 1.2f) * (.75f + rnd() * .5f);
    }

    /// <summary>Every living reality gets its place in the current figure.</summary>
    void Layout()
    {
        var all = Living;
        int n = all.Count;
        float way = Sign(Speed), b = baseRadius;
        Quaternion TiltedFrame(float angle) => Quaternion.Concatenate(Quaternion.CreateFromAxisAngle(Vector3.UnitX, angle), figureFrame);
        int fig = figure == 4 && n < 3 ? 0 : figure;
        for (int i = 0; i < n; i++)
        {
            var f = figureFrame;
            float radius = b + 2.2f, phase = i * Tau / n;
            if (fig == 1)            // two rings, staggered like an antiprism
            {
                int k = (n + 1) / 2;
                if (i % 2 == 1) f = TiltedFrame(tilt);
                phase = (i >> 1) * Tau / k + (i % 2) * Tau / k / 2;
            }
            else if (fig == 2)       // a spiral with one or two arms, the outer realities trailing
            {
                int k = (n + arms - 1) / arms, j = arms == 2 ? i >> 1 : i;
                radius = b + j * Math.Min(.9f, (Outer - b) / Math.Max(1, k - 1));
                phase = (arms == 2 ? (i % 2) * PI : 0) - way * j * twist;
            }
            else if (fig == 3)       // a bar turning through the mind
            {
                int j = i >> 1, k = (n + 1) / 2;
                radius = b + j * Math.Min(1.1f, (Outer - b) / Math.Max(1, k - 1));
                phase = (i % 2) * PI;
            }
            else if (fig == 4)       // an atom: three orbits crossing at 60 degrees
            {
                int p = i % 3, j = i / 3, k = (n - p + 2) / 3;
                f = TiltedFrame(p * PI / 3);
                phase = j * Tau / k + p * Tau / (3 * k);
            }
            all[i].Place = new Slot(f, Math.Min(Outer, radius), phase);
        }
        foreach (var moon in Moons) if (moon.Dying) moon.Place = null;
    }

    /// <summary>Puts a reality straight onto the orbit it is heading for.</summary>
    void PutInPlace(Moon moon)
    {
        var s = ordered ? moon.Place : null;
        moon.Frame = s?.Frame ?? moon.WildFrame;
        moon.Radius = s?.Radius ?? moon.WildRadius;
        moon.Flat = s != null ? 1 : moon.WildFlat;
        if (s != null) moon.Angle = turn + s.Phase;
        Basis(moon);
    }

    static void Basis(Moon moon)
    {
        moon.U = Vector3.Transform(Vector3.UnitX, moon.Frame);
        moon.W = Vector3.Transform(Vector3.UnitZ, moon.Frame) * moon.Flat;
    }

    /// <summary><paramref name="awake"/>: the mind has arrived and its realities may come out; <paramref name="skill"/>: its practice.</summary>
    public void Update(float dt, double skill, bool awake)
    {
        if (!awake || dt <= 0) return;
        float way = Sign(Speed);
        clock += dt;
        // Loose and ordered take turns; every new order is a new figure. The more practice, the rarer and shorter
        // the loose times: with full practice the figures only change into one another.
        this.skill = (float)Math.Clamp(skill, 0, 1);
        phaseLeft -= dt;
        if (phaseLeft <= 0)
        {
            ordered = !ordered || rnd() < this.skill;
            phaseLeft = ordered ? (40 + rnd() * 40) * (1 + .5f * this.skill) : (20 + rnd() * 25) * (1 - .7f * this.skill);
            if (ordered)
            {
                PickFigure();
                if (figure == Favourite) phaseLeft *= 1 + .26f * this.skill;
                Layout();
            }
            else foreach (var moon in Moons) Scatter(moon);
        }
        order = Math.Clamp(order + (ordered ? dt : -dt) / 7, 0, 1);
        // Now and then a reality is added or one returns home, following the practice.
        if (Moons.All(m => m.Grow >= 1 && !m.Dying) && (changeIn -= dt) <= 0)
        {
            changeIn = 25 + rnd() * 40;
            if (rnd() < .35f) drift = (int)(rnd() * 3) - 1;
            int want = Wanted(skill);
            var living = Living;
            if (want > living.Count) { var moon = Add(0); Layout(); PutInPlace(moon); }
            else if (want < living.Count) { living[(int)(rnd() * living.Count)].Dying = true; Layout(); }
        }
        turn += Speed * dt;
        float follow = 1 - Exp(-.45f * dt), o = order * order * (3 - 2 * order);
        foreach (var moon in Moons)
        {
            if (clock > moon.Delay) moon.Grow = Math.Clamp(moon.Grow + (moon.Dying ? -dt : dt) / 2.6f, 0, 1);
            var s = ordered ? moon.Place : null;
            moon.Frame = Quaternion.Slerp(moon.Frame, s?.Frame ?? moon.WildFrame, follow);
            moon.Radius += ((s?.Radius ?? moon.WildRadius) - moon.Radius) * follow;
            moon.Flat += ((s != null ? 1 : moon.WildFlat) - moon.Flat) * follow;
            // In the figure all turn at one speed; a reality that is not yet in its place catches up or waits a little.
            float pace = Speed * moon.WildSpeed;
            if (moon.Place is { } p)
            {
                float behind = (((turn + p.Phase - moon.Angle) * way + .25f * PI) % Tau + Tau) % Tau - .25f * PI;
                pace = (1 - o) * pace + o * (Speed + way * Math.Clamp(.5f * behind, -.8f * Math.Abs(Speed), .6f));
            }
            moon.Angle += pace * dt;
            Basis(moon);
        }
        Moons.RemoveAll(m => m.Dying && m.Grow <= 0);
    }

    /// <summary>The position of an orbit in space: its plane has the normal <paramref name="normal"/> and is turned by <paramref name="spin"/> within itself.</summary>
    static Quaternion Frame(Vector3 normal, float spin)
    {
        float d = Vector3.Dot(Vector3.UnitY, normal);
        var axis = Vector3.Cross(Vector3.UnitY, normal);
        var align = axis.LengthSquared() < 1e-8f
            ? (d > 0 ? Quaternion.Identity : Quaternion.CreateFromAxisAngle(Vector3.UnitX, PI))
            : Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis), Acos(Math.Clamp(d, -1, 1)));
        return Quaternion.Concatenate(Quaternion.CreateFromAxisAngle(Vector3.UnitY, spin), align);
    }

    /// <summary>The direction <paramref name="axis"/> tilted by <paramref name="angle"/> towards the compass direction <paramref name="around"/>.</summary>
    static Vector3 Tilted(Vector3 axis, float angle, float around)
    {
        var side = Math.Abs(axis.Y) > .9f ? Vector3.UnitX : Vector3.UnitY;
        var u = Vector3.Normalize(Vector3.Cross(axis, side));
        var w = Vector3.Cross(axis, u);
        var lean = u * Cos(around) + w * Sin(around);
        return Vector3.Normalize(axis * Cos(angle) + lean * Sin(angle));
    }
}
