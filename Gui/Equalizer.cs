namespace MindSim;

/// <summary>
/// Five simple tone controls for the person's own music (not for the app's sounds), the same as the web version's
/// filters. The beat is listened for before them, so turning the bass down does not stop the dancing.
/// The filters are those of the "Audio EQ Cookbook" by Robert Bristow-Johnson.
/// </summary>
sealed class Equalizer
{
    public const int Bands = 5;
    public const float Most = 12;   // dB up or down
    public static readonly float[] Hz = { 60, 230, 910, 3600, 12000 };
    readonly float[] gains = new float[Bands], set = new float[Bands];
    readonly double[,] c = new double[Bands, 5], z = new double[Bands, 4];

    /// <summary>Set by the drawing thread; the sound thread takes it up with its next block.</summary>
    public float this[int band] { get => Volatile.Read(ref gains[band]); set => Volatile.Write(ref gains[band], Math.Clamp(value, -Most, Most)); }
    public void Flat() { for (int k = 0; k < Bands; k++) this[k] = 0; }

    void Prepare(int k, float db)
    {
        set[k] = db;
        double a = Math.Pow(10, db / 40), w = Math.Tau * Hz[k] / Synth.Rate, cos = Math.Cos(w), sin = Math.Sin(w);
        double b0, b1, b2, a0, a1, a2;
        if (k == 0 || k == Bands - 1)
        {
            // Shelves at both ends, with the slope the web's filters have (S = 1).
            double alpha = sin / 2 * Math.Sqrt(2), root = 2 * Math.Sqrt(a) * alpha, side = k == 0 ? 1 : -1;
            b0 = a * (a + 1 - side * (a - 1) * cos + root);
            b1 = side * 2 * a * (a - 1 - side * (a + 1) * cos);
            b2 = a * (a + 1 - side * (a - 1) * cos - root);
            a0 = a + 1 + side * (a - 1) * cos + root;
            a1 = side * -2 * (a - 1 + side * (a + 1) * cos);
            a2 = a + 1 + side * (a - 1) * cos - root;
        }
        else
        {
            double alpha = sin / 2;   // Q = 1
            b0 = 1 + alpha * a; b1 = -2 * cos; b2 = 1 - alpha * a;
            a0 = 1 + alpha / a; a1 = -2 * cos; a2 = 1 - alpha / a;
        }
        c[k, 0] = b0 / a0; c[k, 1] = b1 / a0; c[k, 2] = b2 / a0; c[k, 3] = a1 / a0; c[k, 4] = a2 / a0;
    }

    /// <summary>One stereo sample through all bands (only the sound thread).</summary>
    public void Run(ref float left, ref float right)
    {
        for (int k = 0; k < Bands; k++)
        {
            float db = this[k];
            if (db != set[k]) Prepare(k, set[k] + Math.Clamp(db - set[k], -.05f, .05f));   // glides, so that nothing crackles
            if (set[k] == 0) continue;
            double l = left, r = right;
            double outLeft = c[k, 0] * l + z[k, 0], outRight = c[k, 0] * r + z[k, 2];
            z[k, 0] = c[k, 1] * l - c[k, 3] * outLeft + z[k, 1]; z[k, 1] = c[k, 2] * l - c[k, 4] * outLeft;
            z[k, 2] = c[k, 1] * r - c[k, 3] * outRight + z[k, 3]; z[k, 3] = c[k, 2] * r - c[k, 4] * outRight;
            left = (float)outLeft; right = (float)outRight;
        }
    }

    /// <summary>A little headroom when bands are raised, so that loud songs do not break.</summary>
    public float Headroom()
    {
        float up = 0;
        for (int k = 0; k < Bands; k++) up = Math.Max(up, this[k]);
        return MathF.Pow(10, -up * .6f / 20);
    }
}
