using System.Numerics;
using Raylib_cs;
using static System.MathF;

namespace MindSim;

partial class View
{
    // Camera and light follow the same curve as the core moves.
    readonly record struct ReturnArc(Vector3 Start, Vector3 End, Vector3 Bend, Vector3 Side, Vector3 Lift, float Flight)
    {
        public float Head => Flight*Flight*(2-Flight);
        public Vector3 At(float u) => Vector3.Lerp(Start, End, u) + Bend*(4*u*(1-u));
    }

    ReturnArc ReturnPath(Bubble b)
    {
        var core = wobble[0];
        var radial = b.Position-core;
        float length = radial.Length();
        var axis = length < .01f ? Vector3.UnitZ : radial/length;
        var side = Vector3.Normalize(Vector3.Cross(Abs(axis.Y)<.95f ? Vector3.UnitY : Vector3.UnitX,axis));
        var lift = Vector3.Cross(axis,side);
        var bend = (.8f*lift + (.45f*Sin(b.Phase))*side)*Min(3.2f,.27f*length);
        return new(b.Position,core,bend,side,lift,Math.Clamp((b.ReturnT-.46f)/.54f,0,1));
    }

    void DrawHomecoming(Bubble b)
    {
        float t = b.ReturnT;
        var tint = Raylib.ColorFromHSV(b.Reality.Physics.Hue,.56f,1);
        var light = Mix(tint,Gold,.52f);
        var arc = ReturnPath(b);
        var side = arc.Side;
        var lift = arc.Lift;
        float flight = arc.Flight, head = arc.Head;
        float gather = Ramp((t-.31f)/.18f);
        float gain = gather*Ramp((1-t)/.14f);
        var pearlAt = arc.At(head);
        if (t < .61f)
        {
            float bloom = gather*Ramp((.61f-t)/.18f);
            Radiance(glass,b.Position,3.8f+4.8f*gather,Alpha(tint,.44f*bloom));
        }

        // Two fine, tapered strands with a common head and a slowly twisting wake.
        float span=Min(head,.54f);
        if(span>.001f)
        {
            for(int strand=-1;strand<=1;strand+=2)
            {
                var old=pearlAt;
                for(int j=1;j<=32;j++)
                {
                    float q=j/32f, a=5*q+3*flight+b.Phase;
                    float width=strand*.22f*Sin(PI*q)*Ramp(span/.3f);
                    var p=arc.At(head-q*span)+width*(side*Cos(a)+lift*Sin(a));
                    Raylib.DrawLine3D(old,p,Alpha(strand>0 ? light : tint,.76f*gain*(1-q)));
                    old=p;
                }
            }
            for(int j=1;j<=22;j++)
            {
                float q=j/22f, strength=gain*(1-q)*(1-q)*Ramp(span/.18f);
                var p=arc.At(head-q*span);
                SoftDot(p,.44f-.28f*q,Alpha(tint,.52f*strength));
                if (j%3==0) SoftDot(p,.105f,Alpha(Ivory,.64f*strength));
            }
        }
        float focus = 1+.28f*Sin(PI*flight);
        SoftDot(pearlAt,2.25f*focus,Alpha(tint,.54f*gain));
        SoftDot(pearlAt,.94f*focus,Alpha(light,.86f*gain));
        Disc(pearlAt,.33f*gain,Alpha(Ivory,gain));
        Radiance(corona,pearlAt,2.8f*focus,Alpha(tint,.66f*gain),t*84);
    }
}
