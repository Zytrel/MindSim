using System.Numerics;
using Raylib_cs;

namespace MindSim;

/// <summary>
/// A single large ball, as Raylib.DrawSphereEx draws it (the same corners, the same colour), but from a mesh that
/// already lies on the graphics card. Raylib.DrawSphereEx hands over every corner by itself, in every picture: the
/// core of the Mind alone has 11,808 of them, the shell of a reality 2,052, and a usual world came to some 50,000
/// corners of balls a picture. Here a ball costs one call, whatever its fineness.
/// What was drawn before is handed over first, so the order in the picture stays as it was; blending and the depth
/// mask apply as they are set. (Many small balls of light whose order does not matter: BallBatch.)
/// </summary>
static unsafe class OneBall
{
    static readonly Dictionary<(int Rings, int Slices), Mesh> meshes = new();
    static Material material;
    static bool ready;

    public static void Draw(Vector3 middle, float radius, int rings, int slices, Color colour)
    {
        if (QuadBatch.OneByOne) { Raylib.DrawSphereEx(middle, radius, rings, slices, colour); return; }
        if (!ready) { material = Raylib.LoadMaterialDefault(); ready = true; }
        if (!meshes.TryGetValue((rings, slices), out var mesh))
        {
            var corners = BallBatch.Corners(rings, slices);
            mesh = new Mesh { VertexCount = corners.Length, TriangleCount = corners.Length / 3 };
            mesh.AllocVertices();
            corners.AsSpan().CopyTo(new Span<Vector3>(mesh.Vertices, corners.Length));
            Raylib.UploadMesh(ref mesh, false);
            meshes[(rings, slices)] = mesh;
        }
        Rlgl.DrawRenderBatchActive();
        material.Maps[(int)MaterialMapIndex.Albedo].Color = colour;
        // Raylib keeps a matrix the other way round than System.Numerics does.
        Raylib.DrawMesh(mesh, material, Matrix4x4.Transpose(Matrix4x4.CreateScale(radius) * Matrix4x4.CreateTranslation(middle)));
    }
}
