using System.Numerics;
using Raylib_cs;
using static System.MathF;

namespace MindSim;

partial class View
{
    // At great distance the local community becomes a single point on a larger spiral.
    // These lights are scenery. Only the six neighbouring minds take part in the game.
    sealed record Filament(Vector3 Start, Vector3 End, Vector3[] Dust, Color Tint, float Size, float Radius);
    static readonly Lazy<Filament[]> cosmos = new(BuildCosmos);
    static Filament[] BuildCosmos()
    {
        var result = new List<Filament>();
        for (int arm = 0; arm < 6; arm++)
        {
            Vector3 prev = Vector3.Zero;
            for (int j = 0; j < 32; j++)
            {
                int id = arm*32+j;
                float r = 43+6.6f*j, a = arm*Tau/6 + r*.013f + .12f*Sin(j*.37f+arm);
                float Scatter(int n) => Hash(id,n)-.5f;
                var p = new Vector3(r*Cos(a)+14*Scatter(1), r*(.14f*Sin(a*2+arm*.4f)-.13f*Sin(a)-.05f*Cos(a))+14*Scatter(2), r*Sin(a)+14*Scatter(3));
                var tint = Mix(new Color(112,188,255,255), new Color(227,151,255,255), .5f+.48f*Sin(a*2+arm));
                if (Hash(id,4)>.82f) tint = new Color(255,215,154,255);
                var dust = new Vector3[36];
                for (int k = 0; k < dust.Length; k++)
                {
                    float spread = (9+52*Pow(Hash(id,5+k),3))*(.65f+r/260);
                    dust[k] = Vector3.Lerp(prev,p,Hash(id,50+k))+spread*new Vector3(Scatter(100+k),Scatter(150+k),Scatter(200+k));
                }
                result.Add(new(prev,p,dust,tint,.62f+1.6f*Pow(Hash(id,6),3),r));
                prev = p;
            }
        }
        return result.ToArray();
    }

    void DrawInfinity()
    {
        if (distance <= 96) return;
        Rlgl.DisableDepthMask();
        Raylib.BeginBlendMode(BlendMode.Additive);
        int id = 0;
        var right = Vector3.Normalize(Vector3.Cross(camera.Target-camera.Position,camera.Up));
        foreach (var f in cosmos.Value)
        {
            float fade = Smooth(Math.Clamp((distance-70-f.Radius*.8f)/106,0,1));
            float phase = viewTime*.11f-id*.073f;
            float pulse = Pow(.5f+.5f*Cos(phase*Tau),8);
            float light = fade*(.69f+.14f*Sin(viewTime*.72f+id*3.1f)+.16f*pulse);
            id++;
            if (fade < .01f) continue;
            Raylib.DrawLine3D(f.Start, f.End, Alpha(f.Tint,fade*(.135f+.21f*pulse)));
            var shade = Alpha(f.Tint,.43f*fade);
            foreach (var p in f.Dust) Raylib.DrawLine3D(p,p+right*.37f,shade);
            if (f.Size>1.3f) Radiance(mist,f.End,52,Alpha(f.Tint,.06f*fade));
            Radiance(corona,f.End,8.6f*f.Size,Alpha(f.Tint,light),id*33+viewTime);
            Radiance(pearl,f.End,7.6f*f.Size,Alpha(Mix(f.Tint,Ivory,.63f),light));
            Raylib.DrawSphereEx(f.End,.74f*f.Size,4,6,Alpha(Ivory,light));
        }
        Raylib.EndBlendMode();
        Rlgl.EnableDepthMask();
    }
}
