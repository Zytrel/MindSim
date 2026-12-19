using System.Numerics;
using Raylib_cs;
using static System.MathF;

namespace MindSim;

partial class View
{
    // One continuous path from the collapsing shell to just inside the moving core.
    // The animation uses the existing 3.2 s return clock, independent of simulation speed.
    void DrawHomecoming(Bubble b)
    {
        float t = b.ReturnT;
        var tint = Raylib.ColorFromHSV(b.Reality.Physics.Hue,.56f,1);
        var light = Mix(tint,Gold,.52f);
        var core = wobble[0];
        var radial = b.Position-core;
        float length = radial.Length();
        if (length < .01f) return;
        var axis = radial/length;
        var side = Vector3.Normalize(Vector3.Cross(Abs(axis.Y)<.95f ? Vector3.UnitY : Vector3.UnitX,axis));
        var lift = Vector3.Cross(axis,side);
        var bend = (.8f*lift + (.45f*Sin(b.Phase))*side)*Min(3.2f,.27f*length);
        var end = core+axis*Min(1.6f,length*.5f);
        Vector3 Path(float u) => Vector3.Lerp(b.Position,end,u) + bend*(4*u*(1-u));

        float gather = Ramp(t/.34f), flight = Math.Clamp((t-.3f)/.7f,0,1);
        float head = flight*flight*(2-flight);
        float gain = gather*Ramp((1-t)/.14f);
        var pearlAt = Path(head);
        if (t < .61f)
        {
            // The last rim drifts out as the colored grains spiral inward.
            float bloom = gather*Ramp((.61f-t)/.32f);
            Radiance(glass,b.Position,3.8f+4.8f*Ramp(t/.61f),Alpha(tint,.44f*bloom));
            for(int j=0;j<18;j++)
            {
                float a=j*2.4f+5*gather;
                float r=(1-gather)*Bubble.Radius*(.68f+.48f*Hash(j,8));
                var p=b.Position+r*(side*Cos(a)+lift*Sin(a)+axis*(Hash(j,5)-.5f));
                SoftDot(p,.18f,Alpha(light,.68f*Sin(PI*gather)));
            }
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
                    var p=Path(head-q*span)+width*(side*Cos(a)+lift*Sin(a));
                    Raylib.DrawLine3D(old,p,Alpha(strand>0 ? light : tint,.76f*gain*(1-q)));
                    old=p;
                }
            }
            for(int j=1;j<=22;j++)
            {
                float q=j/22f, strength=gain*(1-q)*(1-q)*Ramp(span/.18f);
                var p=Path(head-q*span);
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
