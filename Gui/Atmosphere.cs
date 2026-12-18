using System.Numerics;
using Raylib_cs;

namespace MindSim;

partial class View
{
    RenderTexture2D sky, corona, glass, pearl, mist;

    Shader beadShader;
    Texture2D beadQuad;
    Texture2D softDot;   // a round, soft glow (like the web's soft dots), for halos that must not show a hard edge

    void BakeAtmosphere()
    {
        MakeSoftDot();
        using var source = new StreamReader(typeof(View).Assembly.GetManifestResourceStream("atmosphere.glsl")!);
        string code = source.ReadToEnd();
        var shader = Raylib.LoadShaderFromMemory(null!, "#version 330\nin vec2 fragTexCoord; out vec4 finalColor;\n"
            + code + "\nvoid main(){finalColor=bake(vec2(fragTexCoord.x,1.0-fragTexCoord.y));}");
        int layer = Raylib.GetShaderLocation(shader, "layer");
        if (layer < 0) { Raylib.UnloadShader(shader); return; } // Keep the plain star field on older graphics drivers.
        var white = Raylib.GenImageColor(2, 2, Color.White);
        var quad = Raylib.LoadTextureFromImage(white);
        Raylib.UnloadImage(white);

        RenderTexture2D Bake(int width, int height, float index)
        {
            var target = Raylib.LoadRenderTexture(width, height);
            Raylib.BeginTextureMode(target);
            Raylib.ClearBackground(Color.Blank);
            Raylib.BeginShaderMode(shader);
            Raylib.SetShaderValue(shader, layer, index, ShaderUniformDataType.Float);
            Raylib.DrawTexturePro(quad, new Rectangle(0, 0, 2, 2), new Rectangle(0, 0, width, height), Vector2.Zero, 0, Color.White);
            Raylib.EndShaderMode();
            Raylib.EndTextureMode();
            Raylib.SetTextureFilter(target.Texture, TextureFilter.Bilinear);
            return target;
        }

        sky = Bake(1920, 1080, 0);
        corona = Bake(768, 768, 1);
        glass = Bake(512, 512, 2);
        pearl = Bake(512, 512, 3);
        mist = Bake(256, 256, 4);
        Raylib.UnloadShader(shader);

        beadShader = Raylib.LoadShaderFromMemory(null!, "#version 330\n#define BEAD\nin vec2 fragTexCoord; in vec4 fragColor; out vec4 finalColor;\n"
            + code + "\nvoid main(){finalColor=bead(fragTexCoord,fragColor.rgb);}");
        if (beadShader.Id == Rlgl.GetShaderIdDefault()) beadShader = default;
        if (beadShader.Id != 0) beadQuad = quad;
        else Raylib.UnloadTexture(quad);
    }

    void MakeSoftDot()
    {
        const int size = 64;
        var image = Raylib.GenImageColor(size, size, Color.Blank);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + .5f) / size * 2 - 1, dy = (y + .5f) / size * 2 - 1, d = MathF.Sqrt(dx * dx + dy * dy);
                float edge = Math.Clamp((d - .85f) / .15f, 0, 1);
                float a = MathF.Exp(-d * d * 3.5f) * (1 - edge * edge * (3 - 2 * edge));
                Raylib.ImageDrawPixel(ref image, x, y, new Color(255, 255, 255, (int)(255 * a)));
            }
        softDot = Raylib.LoadTextureFromImage(image);
        Raylib.UnloadImage(image);
        Raylib.SetTextureFilter(softDot, TextureFilter.Bilinear);
    }

    /// <summary>A soft camera-facing glow (call inside additive blending with the depth mask off).</summary>
    void SoftDot(Vector3 center, float diameter, Color tint)
    {
        if (softDot.Id == 0 || tint.A == 0) return;
        var forward = Vector3.Normalize(camera.Target - camera.Position);
        var up = Vector3.Normalize(Vector3.Cross(Vector3.Cross(forward, camera.Up), forward));
        Raylib.DrawBillboardPro(camera, softDot, new Rectangle(0, 0, softDot.Width, softDot.Height), center, up,
            new Vector2(diameter), new Vector2(diameter / 2), 0, tint);
    }

    void CloseAtmosphere()
    {
        if (softDot.Id != 0) { Raylib.UnloadTexture(softDot); softDot = default; }
        if (sky.Id == 0) return;
        if (beadShader.Id != 0)
        {
            Raylib.UnloadShader(beadShader);
            Raylib.UnloadTexture(beadQuad);
        }
        Raylib.UnloadRenderTexture(sky);
        Raylib.UnloadRenderTexture(corona);
        Raylib.UnloadRenderTexture(glass);
        Raylib.UnloadRenderTexture(pearl);
        Raylib.UnloadRenderTexture(mist);
    }

    void DrawSky(float alpha = 1)
    {
        if (sky.Id == 0) return;
        var tex = sky.Texture;
        float w = Raylib.GetScreenWidth(), h = Raylib.GetScreenHeight();
        float scale = MathF.Max(w / tex.Width, h / tex.Height) * 1.08f;
        float x = (tex.Width - w / scale) * (.5f + .46f * MathF.Sin(yaw));
        float y = (tex.Height - h / scale) * (.5f - .46f * MathF.Sin(pitch));
        Raylib.DrawTexturePro(tex, new Rectangle(x, y, w / scale, -h / scale), new Rectangle(0, 0, w, h),
            Vector2.Zero, 0, Alpha(Color.White, alpha * Smooth(Math.Clamp((introTime - IgniteAt) / 4f, 0, 1))));
    }

    // Camera-facing additive light, depth-tested against the core and particles.
    void Radiance(RenderTexture2D layer, Vector3 center, float diameter, Color tint, float rotation = 0)
    {
        if (layer.Id == 0) return;
        var tex = layer.Texture;
        var forward = Vector3.Normalize(camera.Target - camera.Position);
        var up = Vector3.Normalize(Vector3.Cross(Vector3.Cross(forward, camera.Up), forward));
        Raylib.DrawBillboardPro(camera, tex, new Rectangle(0, 0, tex.Width, -tex.Height), center, up,
            new Vector2(diameter), new Vector2(diameter / 2), rotation, tint);
    }
}
