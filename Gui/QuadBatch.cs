using System.Numerics;
using Raylib_cs;

namespace MindSim;

/// <summary>
/// Many flat shapes of one kind (grains of dust, short lines, soft lights, discs), handed to the graphics card in one
/// go. Raylib hands over every corner by itself, which is fine for hundreds of shapes; the Afterglow has tens of
/// thousands in one picture. The shapes come out exactly as Raylib.DrawRectangleV, DrawLineEx and DrawTexturePro
/// (whole texture, not turned) draw them, in the order they were added, with the blending that is set when
/// <see cref="Draw"/> is called.
/// </summary>
sealed unsafe class QuadBatch
{
    /// <summary>
    /// For measuring only: with MINDSIM_DRAW_ONE_BY_ONE=1 every shape is drawn by itself as before, so that the same
    /// build can be compared with and without the gathering on the same computer.
    /// </summary>
    public static readonly bool OneByOne = Environment.GetEnvironmentVariable("MINDSIM_DRAW_ONE_BY_ONE") == "1";

    readonly int room;
    readonly Texture2D? picture;
    Mesh mesh;
    Material material;
    int count;
    Vector3* corners;
    Color* colours;

    /// <param name="texture">The picture every shape shows whole; none for plain colour.</param>
    public QuadBatch(Texture2D? texture, int room)
    {
        this.room = room;
        picture = texture;
        if (OneByOne) return;
        mesh = new Mesh { VertexCount = room * 6, TriangleCount = room * 2 };
        mesh.AllocVertices();
        mesh.AllocTexCoords();
        mesh.AllocColors();
        var places = new Span<Vector2>(mesh.TexCoords, room * 6);
        for (int k = 0; k < room; k++)
        {
            // top left, bottom left, bottom right; top left, bottom right, top right
            places[6 * k] = new(0, 0); places[6 * k + 1] = new(0, 1); places[6 * k + 2] = new(1, 1);
            places[6 * k + 3] = new(0, 0); places[6 * k + 4] = new(1, 1); places[6 * k + 5] = new(1, 0);
        }
        new Span<float>(mesh.Vertices, room * 18).Clear();
        Raylib.UploadMesh(ref mesh, true);
        corners = (Vector3*)mesh.Vertices;
        colours = (Color*)mesh.Colors;
        material = Raylib.LoadMaterialDefault();
        if (texture is { } t) Raylib.SetMaterialTexture(ref material, MaterialMapIndex.Albedo, t);
    }

    void Add(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color colour)
    {
        if (count == room) Draw();
        var p = corners + 6 * count;
        p[0] = new(a, 0); p[1] = new(b, 0); p[2] = new(c, 0); p[3] = new(a, 0); p[4] = new(c, 0); p[5] = new(d, 0);
        var q = colours + 6 * count;
        q[0] = q[1] = q[2] = q[3] = q[4] = q[5] = colour;
        count++;
    }

    /// <summary>
    /// A rectangle whose colour runs from one side to the other, as Raylib.DrawRectangleGradientV (top to bottom) and
    /// DrawRectangleGradientH (left to right) draw it.
    /// </summary>
    public void Gradient(int x, int y, int width, int height, Color first, Color second, bool downwards)
    {
        if (OneByOne)
        {
            if (downwards) Raylib.DrawRectangleGradientV(x, y, width, height, first, second);
            else Raylib.DrawRectangleGradientH(x, y, width, height, first, second);
            return;
        }
        if (count == room) Draw();
        var p = corners + 6 * count;
        Vector3 a = new(x, y, 0), b = new(x, y + height, 0), c = new(x + width, y + height, 0), d = new(x + width, y, 0);
        p[0] = a; p[1] = b; p[2] = c; p[3] = a; p[4] = c; p[5] = d;
        var q = colours + 6 * count;
        // top left, bottom left, bottom right; top left, bottom right, top right
        q[0] = q[3] = first; q[2] = q[4] = second;
        q[1] = downwards ? second : first; q[5] = downwards ? first : second;
        count++;
    }

    /// <summary>A square with its top left corner at the point, as Raylib.DrawRectangleV(point, (size, size), colour).</summary>
    public void Square(Vector2 point, float size, Color colour)
    {
        if (colour.A == 0) return;
        if (OneByOne) { Raylib.DrawRectangleV(point, new Vector2(size), colour); return; }
        Add(point, new(point.X, point.Y + size), new(point.X + size, point.Y + size), new(point.X + size, point.Y), colour);
    }

    /// <summary>The whole texture around a middle, as Raylib.DrawTexturePro with the origin in its middle and no turn.</summary>
    public void Sprite(Vector2 middle, float half, Color colour)
    {
        if (colour.A == 0) return;
        if (OneByOne) { var t = picture!.Value; Raylib.DrawTexturePro(t, new Rectangle(0, 0, t.Width, t.Height), new Rectangle(middle.X, middle.Y, 2 * half, 2 * half), new Vector2(half), 0, colour); return; }
        Add(new(middle.X - half, middle.Y - half), new(middle.X - half, middle.Y + half), new(middle.X + half, middle.Y + half), new(middle.X + half, middle.Y - half), colour);
    }

    /// <summary>A line of a width, as Raylib.DrawLineEx.</summary>
    public void Line(Vector2 from, Vector2 to, float width, Color colour)
    {
        if (colour.A == 0) return;
        if (OneByOne) { Raylib.DrawLineEx(from, to, width, colour); return; }
        var delta = to - from;
        float length = delta.Length();
        if (length <= 0 || width <= 0) return;
        var side = new Vector2(-delta.Y, delta.X) * (width / (2 * length));
        Add(from - side, from + side, to + side, to - side, colour);
    }

    /// <summary>Draws what was added since the last time, after everything that was drawn before.</summary>
    public void Draw()
    {
        if (count == 0) return;
        Rlgl.DrawRenderBatchActive();
        Raylib.UpdateMeshBuffer(mesh, 0, mesh.Vertices, count * 6 * 3 * sizeof(float), 0);
        Raylib.UpdateMeshBuffer(mesh, 3, mesh.Colors, count * 6 * 4, 0);
        var part = mesh;
        part.VertexCount = count * 6; part.TriangleCount = count * 2;
        Rlgl.DisableBackfaceCulling();
        Raylib.DrawMesh(part, material, Matrix4x4.Identity);
        Rlgl.EnableBackfaceCulling();
        count = 0;
    }
}
