using System.Numerics;
using Raylib_cs;
using static System.MathF;

namespace MindSim;

/// <summary>One reality on its orbit around a mind in the distance.</summary>
record struct Moon(Vector3 U, Vector3 W, float Radius, float Speed, float Phase, float Size, Color Color, Color Light)
{
    /// <summary>Where the reality of the mind at <paramref name="pos"/> stands at the orbit angle <paramref name="a"/>, <paramref name="d"/> units out.</summary>
    public Vector3 At(Vector3 pos, float a, float d) => pos + (U * Cos(a) + W * Sin(a)) * d;

    // Each mind in the distance carries its own realities: how many, in which colours, on which orbits.
    // One mind keeps them on a flat disc, another as a light shell of crossing orbits, a third on two rings.
    // Keep in step with web/js/moons.js.
    public static Moon[] Make(Func<float> rnd, float hue)
    {
        int count = 2 + (int)(rnd() * 8);
        float style = rnd();
        bool disc = style < .4f, shell = !disc && style < .75f;
        var first = Tilted(Vector3.UnitY, .15f + rnd() * .85f, rnd() * Tau);
        var second = Tilted(first, .7f + rnd() * .6f, rnd() * Tau);
        float flat = .55f + rnd() * .45f, baseRadius = 2.3f + rnd() * 1.2f;
        int steps = disc || shell ? count - 1 : (count + 1) / 2 - 1;
        float gap = Math.Min(.35f + rnd() * .55f, steps > 0 ? (7.4f - baseRadius) / steps : 1);
        float speed = (.07f + rnd() * .08f) * (rnd() < .5f ? -1 : 1);
        float palette = rnd(), size = .8f + rnd() * .4f;
        var moons = new Moon[count];
        for (int m = 0; m < count; m++)
        {
            var normal = disc ? first : shell ? Tilted(first, rnd() * 1.1f, rnd() * Tau) : m % 2 == 1 ? second : first;
            int ring = disc || shell ? m : m >> 1;
            float radius = baseRadius + ring * gap * (shell ? .75f : 1);
            var side = Math.Abs(normal.Y) > .9f ? Vector3.UnitX : Vector3.UnitY;
            var u = Vector3.Normalize(Vector3.Cross(normal, side));
            var w = Vector3.Cross(normal, u) * flat;
            // Mono, related shades, a contrasting companion every third orbit, or pale silver.
            float h = hue, s = .4f + rnd() * .2f;
            if (palette < .3f) s = .54f;
            else if (palette < .65f) h += (rnd() * 2 - 1) * 35;
            else if (palette < .85f) h += m % 3 == 1 ? 160 + rnd() * 40 : (rnd() * 2 - 1) * 12;
            else { h += (rnd() * 2 - 1) * 20; s = .18f + rnd() * .12f; }
            var color = Raylib.ColorFromHSV((h % 360 + 360) % 360, s, 1);
            var light = new Color((byte)(color.R + (255 - color.R) * .78f), (byte)(color.G + (255 - color.G) * .78f), (byte)(color.B + (255 - color.B) * .78f), (byte)255);
            moons[m] = new Moon(u, w, radius, speed, FigurePhase(m, count, disc, shell, rnd()), size * (.75f + rnd() * .5f), color, light);
        }
        return moons;
    }

    /// <summary>The realities stand in regular figures: all turn together at one speed, so the figure keeps its shape.
    /// A disc becomes a spiral with 1 to 3 arms, a shell is spread evenly around, two rings are staggered like an antiprism.</summary>
    static float FigurePhase(int m, int count, bool disc, bool shell, float unused)
    {
        if (disc) return m * Tau * (1 + count % 3) / count;
        if (shell) return m * Tau / count;
        int n = (count + 1) / 2;
        return (m >> 1) * Tau / n + (m % 2) * Tau / n / 2;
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
