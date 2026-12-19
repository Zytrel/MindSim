using System.Numerics;
using Raylib_cs;
using static System.MathF;

namespace MindSim;

partial class View
{
    float nextRecall, duetStart = -14;
    int duetA, duetB;
    readonly List<(Vector2 Center,float Radius)> lenses = new();

    static float Ramp(float x) => Smooth(Math.Clamp(x,0,1));

    // A soft comet follows the camera home. Every five minutes a reflection
    // sweeps along the life threads, staggered by their orbital phases.
    void TrailLight(Vector3 from, Vector3 to, float u, Color tint)
    {
        if (u<=0 || u>=1) return;
        float gain=Ramp(u*6)*Ramp((1-u)*6);
        for(int j=0;j<12;j++)
        {
            float k=1-j/12f;
            var p=Vector3.Lerp(from,to,Ramp(u-.009f*j));
            SoftDot(p,.08f+.25f*k,Alpha(tint,gain*k*.7f));
            if (j==0) SoftDot(p,1.3f,Alpha(tint,gain*.46f));
        }
    }

    void DrawAccents()
    {
        if (!IntroDone) return;
        if (distance > 145)
        {
            foreach (var b in bubbles.Values) b.Shadow=0;
            return;
        }
        var front = Vector3.Normalize(camera.Position-camera.Target);
        var right = Vector3.Normalize(Vector3.Cross(camera.Up,front));
        var up = Vector3.Cross(front,right);
        float t = viewTime;
        var core = wobble[0];
        float Depth(Vector3 p) => Vector3.Dot(camera.Position-p,front);
        Vector2 Plane(Vector3 p) => new(Vector3.Dot(p-camera.Position,right),Vector3.Dot(p-camera.Position,up));
        float coreDepth = Depth(core);
        lenses.Clear();
        Rlgl.DisableDepthMask();
        Raylib.BeginBlendMode(BlendMode.Additive);

        if (visitor != null && !visitor.Returning)
            TrailLight(visitor.Position,core,HomeProgress,Ivory);
        float shimmer=t%300-286;
        if (shimmer>0 && distance>65)
            Radiance(corona,core,19+distance*.14f,Alpha(Aqua,.52f*Sin(PI*shimmer/14)));

        // A well-balanced encounter leaves the two minds breathing in unison.
        float age = t-duetStart;
        if (age < 6)
        {
            float pulse = Pow(.5f-.5f*Cos(age*PI),2);
            for (int j=0;j<2;j++)
            {
                int i = j==0 ? duetA : duetB;
                var p = ballPlace[i]+wobble[i];
                Radiance(glass,p, (i==0 ? 8 : 6) + pulse*2,Alpha(Aqua,.52f*pulse));
                Radiance(corona,p,17,Alpha(Aqua,.34f*pulse));
            }
        }

        foreach (var b in bubbles.Values)
        {
            b.Shadow=0;
            if (b.Bluescreen) continue;
            var p=b.Position;
            if (b.Returning) continue;
            if (shimmer>0 && b.Size>.8f)
                TrailLight(core,p,(shimmer-b.Phase)/7,Raylib.ColorFromHSV(b.Reality.Physics.Hue,.4f,1));
            if (b.Rebirth >= 0)
            {
                float glow=Ramp((b.Rebirth-2.25f)/.85f)*Ramp((6.8f-b.Rebirth)/2.5f);
                Radiance(glass,core,6.7f,Alpha(b.Inherited,glow));
                Radiance(corona,core,19,Alpha(b.Inherited,.6f*glow));
                SoftDot(p,4,Alpha(b.Inherited,.8f*glow));
            }
            float r=Bubble.Radius*b.Size, depth=Depth(p);
            if (depth < .5f || b.Size < .5f) continue;
            Vector3 At(float a,float size) => p+size*(right*Cos(a)+up*Sin(a));

            if (b.Reality.Premonition!=null || b.ThoughtFlash>0)
            {
                float energy = b.Reality.Premonition!=null ? 1 : b.ThoughtFlash;
                float theta = .81f*t + b.Phase;
                var anchor=At(theta,r*.95f)+front*(.35f*r);
                Vector3 previous=anchor;
                for(int k=0;k<=32;k++)
                {
                    float a=Tau*k/32;
                    var point=anchor+r*(right*(.135f*Sin(a))+up*(.079f*Sin(2*a))+
                        (1-energy)*.62f*(right*Cos(a)+up*Sin(a)));
                    if(k>0) Raylib.DrawLine3D(previous,point,Alpha(Aqua,.85f*energy));
                    previous=point;
                }
                SoftDot(anchor,.65f*r,Alpha(Aqua,.55f*energy));
                if (b.ThoughtFlash>0)
                    SoftDot(Vector3.Lerp(p,anchor,b.ThoughtFlash),.62f*r,Alpha(Ivory,b.ThoughtFlash));
            }

            // A band of angular signs travels across the near face of an alien world.
            float pass=(t+b.Phase*10)%68;
            if(b.Reality.Alien && pass<9)
            {
                for(int k=0;k<8;k++)
                {
                    float a=k*.29f-1+pass*.115f-.52f;
                    var q=p+r*(right*Sin(a)+front*Cos(a)+up*(.32f+.13f*Sin(a)));
                    var axis=right*Cos(a)-front*Sin(a);
                    var ink=Alpha(new Color(202,189,255,255),.81f*Ramp(pass/2)*Ramp((9-pass)/2)*Max(0,Cos(a)));
                    var top=q+up*(.088f*r);
                    var foot=q-up*(.088f*r);
                    Raylib.DrawLine3D(top,foot,ink);
                    Raylib.DrawLine3D(foot,q+axis*(r*.07f),ink);
                    Raylib.DrawLine3D(Hash(k,9)<.5f ? top : foot,q-axis*(r*.076f),ink);
                }
            }

            // Work in the camera plane: only a foreground shell can eclipse the Mind.
            var c=Plane(p)/depth;
            if(coreDepth>depth+2)
            {
                float d=Vector2.Distance(c,Plane(core)/coreDepth)*depth;
                b.Shadow=.95f*Ramp((r+2*depth/coreDepth-d)/(1.25f*r))*Ramp((coreDepth-depth-2)/2);
                if (b.Shadow>.01f) Radiance(glass,p,3.16f*r,Alpha(Gold,b.Shadow));
            }
            // Split the light at the two intersections of projected rims.
            foreach (var lens in lenses)
            {
                var delta=(lens.Center-c)*depth;
                float d=delta.Length(), other=lens.Radius*depth;
                if(d>=r+other || d<=Abs(r-other)+.001f) continue;
                float a=Atan2(delta.Y,delta.X), da=Acos(Math.Clamp((d*d+r*r-other*other)/(2*r*d),-1,1));
                float amount=.6f*Sin(da)*Ramp((r+other-d)/.45f);
                for(int sign=-1;sign<=1;sign+=2)
                {
                    float angle=a+sign*da;
                    SoftDot(At(angle,r*.975f),.34f,Alpha(Aqua,amount));
                    SoftDot(At(angle,r*1.03f),.27f,Alpha(new Color(248,168,255,255),amount));
                }
            }
            lenses.Add((c,r/depth));
        }
        Raylib.EndBlendMode();
        Rlgl.EnableDepthMask();
    }
}
