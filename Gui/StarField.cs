using System.Numerics;
using Raylib_cs;

namespace MindSim;

// The stars around the world are the same in every picture: only their twinkling changes, and their fading where the
// camera flies out through them. They used to be handed to the graphics card ball by ball, 126,000 corners in every
// picture, which took more time than everything else in the world view together. Now they are handed over once, and
// the graphics card does the twinkling and the fading.
partial class View
{
    Mesh starMesh;
    Material starMaterial;
    int starEye = -1, starTime, starGlow, starSpark;
    bool starsBuilt;

    unsafe void BuildStars()
    {
        starsBuilt = true;
        if (QuadBatch.OneByOne) return;
        var shader = Raylib.LoadShaderFromMemory(
            "#version 330\nin vec3 vertexPosition; in vec3 vertexNormal; uniform mat4 mvp; uniform vec3 eye; uniform float time; uniform float light; uniform float spark; out float glow;\n"
            // vertexNormal carries the middle of the star the corner belongs to.
            + "void main(){ float near=clamp((distance(vertexNormal,eye)-12.0)/18.0,0.0,1.0); glow=near*light*(0.55+0.3*sin(time+vertexNormal.x))*(1.0+spark*sin(time*9.0+vertexNormal.y*3.1+vertexNormal.z));\n"
            + "gl_Position=glow>0.0 ? mvp*vec4(vertexPosition,1.0) : vec4(0.0,0.0,2.0,1.0); }",
            "#version 330\nin float glow; uniform vec4 colDiffuse; out vec4 finalColor;\nvoid main(){ finalColor=vec4(colDiffuse.rgb,glow); }");
        starEye = Raylib.GetShaderLocation(shader, "eye");
        starTime = Raylib.GetShaderLocation(shader, "time");
        starGlow = Raylib.GetShaderLocation(shader, "light");
        starSpark = Raylib.GetShaderLocation(shader, "spark");
        if (starEye < 0 || starTime < 0 || starGlow < 0) { starEye = -1; Raylib.UnloadShader(shader); return; }   // older graphics drivers: ball by ball as before

        // The same small ball as Raylib.DrawSphereEx(…, 4, 6, …) draws, corner for corner.
        var ball = BallBatch.Corners(4, 6);

        var mesh = new Mesh { VertexCount = stars.Count * ball.Length, TriangleCount = stars.Count * ball.Length / 3 };
        mesh.AllocVertices();
        mesh.AllocNormals();
        var corners = new Span<Vector3>(mesh.Vertices, mesh.VertexCount);
        var middles = new Span<Vector3>(mesh.Normals, mesh.VertexCount);
        int n = 0;
        foreach (var (pos, size) in stars)
            foreach (var corner in ball)
            {
                corners[n] = pos + corner * (size * .65f);
                middles[n++] = pos;
            }
        Raylib.UploadMesh(ref mesh, false);
        starMesh = mesh;
        starMaterial = Raylib.LoadMaterialDefault();
        starMaterial.Shader = shader;
        starMaterial.Maps[(int)MaterialMapIndex.Albedo].Color = Ivory;
    }

    /// <summary>The stars, inside the 3D view and before everything else of the world.</summary>
    void DrawStars()
    {
        float light = Math.Clamp(introTime / 1.2f, 0, 1);
        if (!starsBuilt) BuildStars();
        if (starEye < 0)
        {
            // Stars close to the camera (flying out through the star shell) fade away, as in the web version.
            foreach (var (pos, size) in stars)
            {
                float near = Math.Clamp((Vector3.Distance(pos, camera.Position) - 12) / 18, 0, 1);
                if (near > 0) Raylib.DrawSphereEx(pos, size * .65f, 4, 6, Alpha(Ivory, near * light * (.55f + .3f * MathF.Sin(viewTime + pos.X))));
            }
            return;
        }
        if (light <= 0) return;
        var shader = starMaterial.Shader;
        Raylib.SetShaderValue(shader, starEye, camera.Position, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(shader, starTime, viewTime % (2 * MathF.PI), ShaderUniformDataType.Float);
        Raylib.SetShaderValue(shader, starGlow, light, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(shader, starSpark, Math.Min(1, mHigh) * .7f, ShaderUniformDataType.Float);
        Raylib.DrawMesh(starMesh, starMaterial, Matrix4x4.Identity);
    }
}
