using System.Numerics;
using Raylib_cs;

namespace MindSim;

partial class View
{
    RenderTexture2D sky, corona, glass, pearl, mist;

    Texture2D softDot, disc;   // a round, soft glow (like the web's soft dots), for halos that must not show a hard edge

    void BakeAtmosphere()
    {
        MakeSoftDot();
        using var source = new StreamReader(typeof(View).Assembly.GetManifestResourceStream("atmosphere.glsl")!);
        skySource = source.ReadToEnd();
        var shader = Raylib.LoadShaderFromMemory(null!, "#version 330\nin vec2 fragTexCoord; out vec4 finalColor;\n"
            + skySource + "\nvoid main(){finalColor=bake(vec2(fragTexCoord.x,1.0-fragTexCoord.y));}");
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
        skyNext = Raylib.LoadRenderTexture(1920, 1080);
        Raylib.SetTextureFilter(skyNext.Texture, TextureFilter.Bilinear);
        corona = Bake(768, 768, 1);
        glass = Bake(512, 512, 2);
        pearl = Bake(512, 512, 3);
        mist = Bake(256, 256, 4);
        // The shader stays: the sky is painted again whenever the history of the Mind has changed it (UniverseView.cs).
        (skyShader, skyQuad, skyLayer) = (shader, quad, layer);
    }

    void MakeSoftDot()
    {
        // The soft glow of the web's soft dots, and the round dot with a smooth edge of its plain dots.
        softDot = RoundTexture(d =>
        {
            float edge = Math.Clamp((d - .85f) / .15f, 0, 1);
            return MathF.Exp(-d * d * 3.5f) * (1 - edge * edge * (3 - 2 * edge));
        });
        disc = RoundTexture(d => 1 - Math.Clamp((d - .82f) / .18f, 0, 1));
    }

    static Texture2D RoundTexture(Func<float, float> alphaAt)
    {
        const int size = 64;
        var image = Raylib.GenImageColor(size, size, Color.Blank);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + .5f) / size * 2 - 1, dy = (y + .5f) / size * 2 - 1;
                float a = Math.Clamp(alphaAt(MathF.Sqrt(dx * dx + dy * dy)), 0, 1);
                Raylib.ImageDrawPixel(ref image, x, y, new Color(255, 255, 255, (int)(255 * a)));
            }
        var texture = Raylib.LoadTextureFromImage(image);
        Raylib.UnloadImage(image);
        Raylib.SetTextureFilter(texture, TextureFilter.Bilinear);
        return texture;
    }

    /// <summary>Lets what follows write depth again. What was drawn while the mask was off may still wait in Raylib's batch (switching the
    /// mask hands nothing over), and a batch handed over later would write the whole rectangle of every dot into the depth buffer: the
    /// dots of a particle's trail then cut pieces out of each other and out of every light behind them. So the batch goes first.</summary>
    static void DepthMaskOn() { Rlgl.DrawRenderBatchActive(); Rlgl.EnableDepthMask(); }

    /// <summary>A large ball like Raylib.DrawSphereEx draws it, from a mesh on the graphics card (see OneBall.cs).</summary>
    static void Ball(Vector3 middle, float radius, int rings, int slices, Color colour) => OneBall.Draw(middle, radius, rings, slices, colour);

    /// <summary>A soft camera-facing glow (call inside additive blending with the depth mask off).</summary>
    void SoftDot(Vector3 center, float diameter, Color tint) => Billboard(softDot, center, diameter, tint);

    /// <summary>A round dot with a smooth edge, facing the camera (like the web's plain dots).</summary>
    void Disc(Vector3 center, float diameter, Color tint) => Billboard(disc, center, diameter, tint);

    void Billboard(Texture2D texture, Vector3 center, float diameter, Color tint)
    {
        if (texture.Id == 0 || tint.A == 0) return;
        if (gathering && texture.Id == softDot.Id) { gathered[3].Add(new(center, diameter, tint, 0)); return; }
        var forward = Vector3.Normalize(camera.Target - camera.Position);
        var up = Vector3.Normalize(Vector3.Cross(Vector3.Cross(forward, camera.Up), forward));
        Raylib.DrawBillboardPro(camera, texture, new Rectangle(0, 0, texture.Width, texture.Height), center, up,
            new Vector2(diameter), new Vector2(diameter / 2), 0, tint);
    }

    // Every change of texture ends a draw call, and the infinity has hundreds of lights of four kinds. Additive
    // light adds up the same in any order, so there the lights are gathered and drawn kind by kind.
    readonly record struct Light(Vector3 At, float Diameter, Color Tint, float Rotation);
    readonly List<Light>[] gathered = [new(), new(), new(), new()];   // mist, corona, pearl, soft dots
    bool gathering;

    void DrawGathered()
    {
        gathering = false;
        var forward = Vector3.Normalize(camera.Target - camera.Position);
        var up = Vector3.Normalize(Vector3.Cross(Vector3.Cross(forward, camera.Up), forward));
        for (int kind = 0; kind < gathered.Length; kind++)
        {
            var tex = kind switch { 0 => mist.Texture, 1 => corona.Texture, 2 => pearl.Texture, _ => softDot };
            var source = new Rectangle(0, 0, tex.Width, kind < 3 ? -tex.Height : tex.Height);
            foreach (var l in gathered[kind])
                Raylib.DrawBillboardPro(camera, tex, source, l.At, up, new Vector2(l.Diameter), new Vector2(l.Diameter / 2), l.Rotation, l.Tint);
            gathered[kind].Clear();
        }
    }

    void CloseAtmosphere()
    {
        if (softDot.Id != 0) { Raylib.UnloadTexture(softDot); softDot = default; }
        if (disc.Id != 0) { Raylib.UnloadTexture(disc); disc = default; }
        if (sky.Id == 0) return;
        Raylib.UnloadShader(skyShader); skyShader = default;
        Raylib.UnloadTexture(skyQuad);
        Raylib.UnloadRenderTexture(sky);
        Raylib.UnloadRenderTexture(skyNext);
        if (skyBookPicture.Id != 0) { Raylib.UnloadRenderTexture(skyBookPicture); skyBookPicture = default; skyBookShows = null; }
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
        float light = alpha * Smooth(Math.Clamp((introTime - IgniteAt) / 4f, 0, 1));
        Raylib.DrawTexturePro(tex, new Rectangle(x, y, w / scale, -h / scale), new Rectangle(0, 0, w, h), Vector2.Zero, 0, Alpha(Color.White, light));
        if (skyTurn > 0)   // the sky that is coming (UniverseView.cs)
            Raylib.DrawTexturePro(skyNext.Texture, new Rectangle(x, y, w / scale, -h / scale), new Rectangle(0, 0, w, h), Vector2.Zero, 0, Alpha(Color.White, light * Smooth(skyTurn)));
    }

    // Camera-facing additive light, depth-tested against the core and particles.
    void Radiance(RenderTexture2D layer, Vector3 center, float diameter, Color tint, float rotation = 0)
    {
        if (layer.Id == 0) return;
        if (gathering)
        {
            int kind = layer.Id == mist.Id ? 0 : layer.Id == corona.Id ? 1 : layer.Id == pearl.Id ? 2 : -1;
            if (kind >= 0) { gathered[kind].Add(new(center, diameter, tint, rotation)); return; }
        }
        var tex = layer.Texture;
        var forward = Vector3.Normalize(camera.Target - camera.Position);
        var up = Vector3.Normalize(Vector3.Cross(Vector3.Cross(forward, camera.Up), forward));
        Raylib.DrawBillboardPro(camera, tex, new Rectangle(0, 0, tex.Width, -tex.Height), center, up,
            new Vector2(diameter), new Vector2(diameter / 2), rotation, tint);
    }
}
