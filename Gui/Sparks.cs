using System.Numerics;
using Raylib_cs;
using static System.MathF;

namespace MindSim;

partial class View
{
    // A shell releases a few embers. The wake samples the same path as the
    // head, so it curves with it and keeps its length at any frame rate.
    readonly record struct Spark(Vector3 Origin, Vector3 Velocity, Vector3 Drift,
        bool Good, float Start, float Duration, float Size)
    {
        public Vector3 At(float t) =>
            Origin + Velocity * (t / (1 + .85f*t)) + Drift * (t*t / (.6f+t));
    }

    void EmitSparks(Bubble b, bool good)
    {
        // A newly born reality can still be inside the Mind.
        if (b.Size<=0 || Vector3.DistanceSquared(b.Position,wobble[0])<25) return;
        for (int k=0; k<11; k++)
        {
            var d=new Vector3(Rnd(-1,1),Rnd(-1,1),Rnd(-1,1));
            d=d.LengthSquared()>.00001f ? Vector3.Normalize(d) : Vector3.UnitY;
            float size=.72f+.036f*(k*7%11);
            var drift=Vector3.Cross(d,Vector3.UnitY)*(k%2==0?.86f:-.86f)
                      + Vector3.UnitY*(good?.46f:-.46f);
            sparks.Add(new(b.Position+d*(Bubble.Radius*b.Size), d*Rnd(1.35f,3.5f),drift,good,
                viewTime+.011f*k,Rnd(.9f,1.42f),size));
        }
    }

    // Use the existing depth-tested glow batch. Distant sparks need only a
    // pinprick and a halo, not a row of subpixel samples.
    void GatherSparks(Vector3 front)
    {
        var toMind=wobble[0]-camera.Position;
        float inner=3.25f*MindScale;
        foreach (var f in sparks)
        {
            float t=viewTime-f.Start;
            if (t<=0) continue;
            float u=t/f.Duration;
            var p=f.At(t);
            var ray=p-camera.Position;
            float depth=-Vector3.Dot(ray,front);
            if (depth<=1) continue;
            float light=.77f*Ramp(t/.13f)*Ramp((1-u)/.72f)*Ramp((depth-1)/3);
            // Fade the entire wake as it crosses the Mind, even in the foreground.
            float projection=Vector3.Dot(toMind,ray)/ray.LengthSquared();
            if (projection>0 && inner>0)
                light*=Ramp(((toMind-ray*projection).Length()-inner-.38f*projection)/1.2f);
            if (light<.006f) continue;
            float glint=Ramp(1-Abs(u-(.24f+.9f*(f.Size-.72f)))/.16f);
            float size=f.Size*(1-.38f*u+.13f*glint);
            var tint=f.Good ? new Color(255,172,54,255) : new Color(255,56,86,255);
            var core=f.Good ? new Color(255,237,173,255) : new Color(255,141,119,255);
            particleGlows.Add((p,.39f*size,Alpha(tint,light*(.17f+.07f*glint))));
            particleGlows.Add((p,.19f*size,Alpha(tint,light*.46f)));
            particleGlows.Add((p,.101f*size,Alpha(core,light*(.83f+.17f*glint))));
            float trail=light*Ramp((54-depth)/20), detail=Ramp((34-depth)/16);
            float span=Min(.11f,t);
            for (int j=1;j<=7;j++)
            {
                float v=j/8f, a=(1-v)*trail*.42f*(j%2==0?1:detail);
                if (a<.005f) continue;
                particleGlows.Add((f.At(t-span*v),(.125f-.065f*v)*size,Alpha(tint,a)));
            }
        }
    }
}
