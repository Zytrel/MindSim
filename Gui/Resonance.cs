using System.Numerics;
using Raylib_cs;
using static System.MathF;

namespace MindSim;

partial class View
{
    // One brief connection at a time. Compare only recent, independent events,
    // never the outcome of an echo that already has its own quantum link.
    (Bubble A, Bubble B, float Start)? kinship;
    float nextKinship, unison, heartbeat;
    bool? together;   // whether there are enough realities, settled for each breath as it begins

    void RememberSimilarity(Bubble b, Entry e)
    {
        if (b.Reality.Alien || e.Text.En.Contains(" (") || b.Size < .8f) return;
        // Two realities are alike when they meet the same thing, however differently each of them draws it:
        // so here the picture is the latest drawing of the collection, not the one of this reality's hand.
        var shape = Picture(false,new(e.Section,e.Text,0,e.Kind == Kind.Good));
        b.RecentText=e.Text.En;
        b.RecentGood=e.Kind == Kind.Good;
        b.RecentAt=viewTime;
        b.RecentShape=shape.Points;
        if (viewTime < nextKinship || theses || proof) return;
        bool distinctive = shape != motifs["moon"] && shape != motifs["storm"] && shape != motifs["star"] && shape != blank;
        foreach (var other in bubbles.Values)
        {
            if (other == b || other.Returning || other.RecentText == null ||
                viewTime-other.RecentAt > 7 || other.RecentGood != b.RecentGood) continue;
            if (b.RecentText != other.RecentText && !(distinctive && b.RecentShape == other.RecentShape)) continue;
            kinship=(other,b,viewTime);
            scout?.Note("bond.kin",b.Reality,Witness.Plain(e.Text));
            nextKinship=viewTime+12;
            break;
        }
    }

    void UpdateResonance()
    {
        if (kinship is { } pair && (viewTime-pair.Start > 4.8f || pair.A.Returning || pair.B.Returning))
            kinship=null;
        float offset = (viewTime+150)%300-150;
        unison = viewTime < 294 ? 0 : Ramp((6-Abs(offset))/3.5f);
        // Only three or more realities breathe together; one born or gone during a breath does not cut it short.
        if (unison <= 0) together = null;
        else if (!(together ??= bubbles.Values.Count(b => !b.Returning) >= 3)) unison = 0;
        heartbeat = unison*(.5f+.5f*Cos(offset*Tau/4.5f));
        mindPulse = Max(mindPulse,.52f*heartbeat);
    }

    void DrawKinship()
    {
        if (kinship is not { } pair || Remote>120) return;
        float u = (viewTime-pair.Start)/4.8f;
        float a = Ramp(u*4)*Ramp((1-u)*3)*Ramp((120-distance)/50);
        if (a < .01f) return;
        var from=pair.A.Position;
        var to=pair.B.Position;
        var color=Mix(Raylib.ColorFromHSV(pair.A.Reality.Physics.Hue,.32f,1),
                      Raylib.ColorFromHSV(pair.B.Reality.Physics.Hue,.32f,1),.5f);
        var prev=from;
        for(int j=1;j<=32;j++)
        {
            float s=j/32f;
            var p=Vector3.Lerp(from,to,s)+Vector3.UnitY*(Sin(PI*s)*(1.15f+.19f*Sin(Tau*u+4*s)));
            float shine=Max(0,1-Abs(Abs(2*s-1)-(1-Ramp(u*1.35f)))*6);
            Raylib.DrawLine3D(prev,p,Alpha(color,a*(.19f+.42f*shine)));
            if (shine>0 || j%4==0) SoftDot(p,.12f+.21f*shine,Alpha(color,a*(.27f+.6f*shine)));
            prev=p;
        }
    }
}
