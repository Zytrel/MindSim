using System.Numerics;
using Raylib_cs;

namespace MindSim;

partial class View
{
    /// <summary>
    /// "--batch-test": draws the same grains, lines, lights and balls once shape by shape (Raylib) and once in one go
    /// (QuadBatch, BallBatch) and compares the two pictures. They must not differ. Needs a window.
    /// </summary>
    public static int BatchTest()
    {
        Raylib.SetConfigFlags(ConfigFlags.HiddenWindow);
        Raylib.InitWindow(800, 600, "MindSim batch test");
        var white = Raylib.GenImageColor(64, 64, Color.Blank);
        for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
            Raylib.ImageDrawPixel(ref white, x, y, new Color(255, 255, 255, (int)(255 * Math.Clamp(1 - Vector2.Distance(new(x + .5f, y + .5f), new(32, 32)) / 32, 0, 1))));
        var dot = Raylib.LoadTextureFromImage(white);
        Raylib.UnloadImage(white);
        Raylib.SetTextureFilter(dot, TextureFilter.Bilinear);
        var squares = new QuadBatch(null, 256);   // fewer places than shapes: it has to hand over in between
        var lines = new QuadBatch(null, 4096);
        var sprites = new QuadBatch(dot, 4096);
        var balls = new BallBatch(6, 6, 512);
        var camera = new Camera3D(new Vector3(0, 4, 30), Vector3.Zero, Vector3.UnitY, 45, CameraProjection.Perspective);

        Image Picture(bool batched, bool additive)
        {
            var rng = new Random(5);
            float F(float from, float to) => from + (to - from) * rng.NextSingle();
            Color C() => new(rng.Next(256), rng.Next(256), rng.Next(256), rng.Next(1, 256));
            var target = Raylib.LoadRenderTexture(800, 600);
            Raylib.BeginTextureMode(target);
            Raylib.ClearBackground(new Color(4, 5, 14, 255));
            if (additive) Raylib.BeginBlendMode(BlendMode.Additive);
            for (int k = 0; k < 1500; k++)
            {
                var p = new Vector2(F(-10, 810), F(-10, 610)); float size = F(.6f, 6); var c = C();
                if (batched) squares.Square(p, size, c); else Raylib.DrawRectangleV(p, new Vector2(size), c);
            }
            squares.Draw();
            for (int k = 0; k < 1500; k++)
            {
                var a = new Vector2(F(0, 800), F(0, 600)); var b = a + new Vector2(F(-40, 40), F(-40, 40)); float width = F(.5f, 3); var c = C();
                if (batched) lines.Line(a, b, width, c); else Raylib.DrawLineEx(a, b, width, c);
            }
            lines.Draw();
            for (int k = 0; k < 1500; k++)
            {
                var p = new Vector2(F(0, 800), F(0, 600)); float r = F(1, 30); var c = C();
                if (batched) sprites.Sprite(p, r, c);
                else Raylib.DrawTexturePro(dot, new Rectangle(0, 0, 64, 64), new Rectangle(p.X, p.Y, 2 * r, 2 * r), new Vector2(r), 0, c);
            }
            sprites.Draw();
            if (additive)
            {
                Rlgl.DrawRenderBatchActive();
                Raylib.BeginMode3D(camera);
                Rlgl.DisableDepthMask();
                for (int k = 0; k < 400; k++)
                {
                    var p = new Vector3(F(-14, 14), F(-9, 9), F(-10, 10)); float r = F(.05f, .9f); var c = C();
                    if (batched) balls.Add(p, r, c); else Raylib.DrawSphereEx(p, r, 6, 6, c);
                }
                balls.Draw();
                Raylib.EndMode3D();
                Rlgl.EnableDepthMask();
                Raylib.EndBlendMode();
            }
            Raylib.EndTextureMode();
            var image = Raylib.LoadImageFromTexture(target.Texture);
            Raylib.UnloadRenderTexture(target);
            return image;
        }

        int failed = 0;
        unsafe
        {
            foreach (bool additive in new[] { false, true })
            {
                Image one = Picture(false, additive), other = Picture(true, additive);
                var a = new Span<byte>(one.Data, 800 * 600 * 4);
                var b = new Span<byte>(other.Data, 800 * 600 * 4);
                int differing = 0, most = 0, lit = 0;
                for (int k = 0; k < a.Length; k++)
                {
                    int d = Math.Abs(a[k] - b[k]);
                    if (d > 1) differing++;
                    most = Math.Max(most, d);
                    if (k % 4 == 0 && a[k] > 40) lit++;
                }
                bool same = differing == 0 && lit > 10000;
                Console.WriteLine($"{(same ? "ok    " : "FAILED")} {(additive ? "light that adds up, with balls" : "plain blending")}: {differing} values differ by more than 1 (the most: {most}), {lit} points are lit");
                if (!same) failed++;
                Raylib.UnloadImage(one); Raylib.UnloadImage(other);
            }
        }
        Raylib.CloseWindow();
        return failed;
    }
}
