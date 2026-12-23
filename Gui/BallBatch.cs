using System.Numerics;
using Raylib_cs;

namespace MindSim;

/// <summary>
/// Many small balls of one fineness, handed to the graphics card in one go. Raylib.DrawSphereEx hands over every
/// corner by itself, which is fine for a few balls, but the supernova has more than a thousand of them at once
/// (360,000 corners in every picture). The balls look exactly the same: the same corners, the same colours.
/// Their order among each other and against what is drawn around them is not kept, so this is only for light
/// that adds up (additive blending without writing depth), where the order makes no difference.
/// </summary>
sealed unsafe class BallBatch
{
    readonly Vector3[] ball;
    readonly int room, rings, slices;
    Mesh mesh;
    Material material;
    int count;

    public BallBatch(int rings, int slices, int room)
    {
        this.room = room; this.rings = rings; this.slices = slices;
        ball = Corners(rings, slices);
        if (QuadBatch.OneByOne) return;
        mesh = new Mesh { VertexCount = room * ball.Length, TriangleCount = room * ball.Length / 3 };
        mesh.AllocVertices();
        mesh.AllocColors();
        Raylib.UploadMesh(ref mesh, true);
        material = Raylib.LoadMaterialDefault();
    }

    /// <summary>The corners of the ball Raylib.DrawSphereEx draws around the origin with radius 1, triangle by triangle.</summary>
    public static Vector3[] Corners(int rings, int slices)
    {
        float ring = MathF.PI / (rings + 1), slice = 2 * MathF.PI / slices;
        float cosRing = MathF.Cos(ring), sinRing = MathF.Sin(ring), cosSlice = MathF.Cos(slice), sinSlice = MathF.Sin(slice);
        var corners = new List<Vector3>();
        Vector3 v0, v1, v2 = new(0, 1, 0), v3 = new(sinRing, cosRing, 0);
        for (int i = 0; i < rings + 1; i++)
        {
            for (int j = 0; j < slices; j++)
            {
                v0 = v2; v1 = v3;
                v2 = new(cosSlice * v2.X - sinSlice * v2.Z, v2.Y, sinSlice * v2.X + cosSlice * v2.Z);
                v3 = new(cosSlice * v3.X - sinSlice * v3.Z, v3.Y, sinSlice * v3.X + cosSlice * v3.Z);
                corners.AddRange(new[] { v0, v3, v1, v0, v2, v3 });
            }
            v2 = v3;
            v3 = new(cosRing * v3.X + sinRing * v3.Y, -sinRing * v3.X + cosRing * v3.Y, v3.Z);
        }
        return corners.ToArray();
    }

    public void Add(Vector3 middle, float radius, Color colour)
    {
        if (QuadBatch.OneByOne) { Raylib.DrawSphereEx(middle, radius, rings, slices, colour); return; }
        if (count >= room || colour.A == 0) return;
        var corners = new Span<Vector3>(mesh.Vertices + count * ball.Length * 3, ball.Length);
        var colours = new Span<Color>(mesh.Colors + count * ball.Length * 4, ball.Length);
        for (int k = 0; k < ball.Length; k++) corners[k] = middle + ball[k] * radius;
        colours.Fill(colour);
        count++;
    }

    /// <summary>Draws what was added since the last time, inside the 3D view, with the blending that is set.</summary>
    public void Draw()
    {
        if (count == 0) return;
        int corners = count * ball.Length;
        Raylib.UpdateMeshBuffer(mesh, 0, mesh.Vertices, corners * 3 * sizeof(float), 0);
        Raylib.UpdateMeshBuffer(mesh, 3, mesh.Colors, corners * 4, 0);
        var part = mesh;
        part.VertexCount = corners; part.TriangleCount = corners / 3;
        Raylib.DrawMesh(part, material, Matrix4x4.Identity);
        count = 0;
    }
}
