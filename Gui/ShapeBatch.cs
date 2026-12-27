using System.Numerics;
using Raylib_cs;

namespace MindSim;

/// <summary>
/// Small shapes of every kind (discs, rings, lines, boxes), gathered as triangles and handed to the graphics card in
/// one go, in the order they were added. Raylib hands over corner by corner and starts a new part whenever triangles
/// and rectangles take turns, which the pictures of the help do all the time (see <see cref="QuadBatch"/>).
/// </summary>
sealed unsafe class ShapeBatch
{
    const int Fine = 192;   // steps of the prepared circle
    static readonly Vector2[] circle = [.. Enumerable.Range(0, Fine + 1).Select(k => new Vector2(MathF.Cos(k * MathF.Tau / Fine), MathF.Sin(k * MathF.Tau / Fine)))];

    readonly int room;
    readonly Mesh mesh;
    readonly Material material;
    readonly Vector3* corners;
    readonly Color* colours;
    int count;

    /// <param name="triangles">How many triangles fit in before it hands over by itself.</param>
    public ShapeBatch(int triangles)
    {
        room = triangles * 3;
        var made = new Mesh { VertexCount = room, TriangleCount = triangles };
        made.AllocVertices();
        made.AllocColors();
        new Span<float>(made.Vertices, room * 3).Clear();
        Raylib.UploadMesh(ref made, true);
        mesh = made;
        corners = (Vector3*)made.Vertices;
        colours = (Color*)made.Colors;
        material = Raylib.LoadMaterialDefault();
    }

    public void Triangle(Vector2 a, Vector2 b, Vector2 c, Color ca, Color cb, Color cc)
    {
        if (count + 3 > room) Draw();
        var p = corners + count;
        var q = colours + count;
        p[0] = new(a, 0); p[1] = new(b, 0); p[2] = new(c, 0);
        q[0] = ca; q[1] = cb; q[2] = cc;
        count += 3;
    }

    void Four(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color colour)
    {
        Triangle(a, b, c, colour, colour, colour);
        Triangle(a, c, d, colour, colour, colour);
    }

    /// <summary>A disc whose colour runs from the middle to the rim. The steps have to divide 192.</summary>
    public void Disc(Vector2 middle, float r, int steps, Color inside, Color rim)
    {
        int stride = Fine / steps;
        for (int k = 0; k < Fine; k += stride) Triangle(middle, middle + circle[k] * r, middle + circle[k + stride] * r, inside, rim, rim);
    }

    /// <summary>A part of a ring between two angles in degrees, clockwise from the right.</summary>
    public void Ring(Vector2 middle, float inner, float outer, float from, float to, int steps, Color colour)
    {
        float step = (to - from) / steps * (MathF.PI / 180), at = from * (MathF.PI / 180);
        var last = new Vector2(MathF.Cos(at), MathF.Sin(at));
        for (int k = 1; k <= steps; k++)
        {
            var next = new Vector2(MathF.Cos(at + k * step), MathF.Sin(at + k * step));
            Four(middle + last * inner, middle + last * outer, middle + next * outer, middle + next * inner, colour);
            last = next;
        }
    }

    public void Line(Vector2 from, Vector2 to, float width, Color colour)
    {
        var delta = to - from;
        float length = delta.Length();
        if (length <= 0 || width <= 0) return;
        var side = new Vector2(-delta.Y, delta.X) * (width / (2 * length));
        Four(from - side, from + side, to + side, to - side, colour);
    }

    const int Bend = 6;   // steps of one round corner

    /// <summary>The k-th point (0 to 4 * (Bend + 1) - 1) on the edge of a box with round corners, moved inwards by some width.</summary>
    static Vector2 Edge(int k, Vector2 corner, float w, float h, float r, float inwards)
    {
        int side = k / (Bend + 1) % 4, step = k % (Bend + 1);
        var middle = corner + new Vector2(side is 0 or 3 ? w - r : r, side is 0 or 1 ? h - r : r);
        return middle + circle[side * (Fine / 4) + step * (Fine / 4 / Bend)] * (r - inwards);
    }

    /// <summary>A filled box with round corners; the point is its top left corner.</summary>
    public void Box(Vector2 corner, float w, float h, float r, Color colour)
    {
        if (r <= 0)
        {
            Four(corner, corner + new Vector2(0, h), corner + new Vector2(w, h), corner + new Vector2(w, 0), colour);
            return;
        }
        r = MathF.Min(r, MathF.Min(w, h) / 2);
        var middle = corner + new Vector2(w / 2, h / 2);
        const int all = 4 * (Bend + 1);
        var last = Edge(all - 1, corner, w, h, r, 0);
        for (int k = 0; k < all; k++)
        {
            var next = Edge(k, corner, w, h, r, 0);
            Triangle(middle, last, next, colour, colour, colour);
            last = next;
        }
    }

    /// <summary>The outline of such a box, one unit wide, just outside of it.</summary>
    public void Outline(Vector2 corner, float w, float h, float r, Color colour)
    {
        r = Math.Clamp(r, 0, MathF.Min(w, h) / 2);
        const int all = 4 * (Bend + 1);
        Vector2 lastIn = Edge(all - 1, corner, w, h, r, 0), lastOut = Edge(all - 1, corner, w, h, r, -1);
        for (int k = 0; k < all; k++)
        {
            Vector2 nextIn = Edge(k, corner, w, h, r, 0), nextOut = Edge(k, corner, w, h, r, -1);
            Four(lastIn, lastOut, nextOut, nextIn, colour);
            lastIn = nextIn; lastOut = nextOut;
        }
    }

    /// <summary>Draws what was added since the last time, after everything that was drawn before.</summary>
    public void Draw()
    {
        if (count == 0) return;
        Rlgl.DrawRenderBatchActive();
        Raylib.UpdateMeshBuffer(mesh, 0, mesh.Vertices, count * 3 * sizeof(float), 0);
        Raylib.UpdateMeshBuffer(mesh, 3, mesh.Colors, count * 4, 0);
        var part = mesh;
        part.VertexCount = count; part.TriangleCount = count / 3;
        Rlgl.DisableBackfaceCulling();
        Raylib.DrawMesh(part, material, Matrix4x4.Identity);
        Rlgl.EnableBackfaceCulling();
        count = 0;
    }
}
