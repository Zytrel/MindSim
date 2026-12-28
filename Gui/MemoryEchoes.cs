using System.Numerics;
using static System.MathF;

namespace MindSim;

partial class View
{
    // One link per fulfilled premonition. A rebirth has a new LifeId, even if its name is unchanged.
    sealed class MemoryLink(int source, int sent, int target, int received)
    {
        public readonly int A = source, B = target;
        public float Fade, Hover, Local, Bend=.63f;
        /// <summary>Not a quantum echo: a station of a memory the Mind passes on (see Heirlooms.cs), drawn in candle gold.</summary>
        public bool Gift;
        /// <summary>The late effect of a small decision in another reality (see Wings.cs); Hand: a hand made that decision, so its way stays to be seen.</summary>
        public bool Wing, Hand;
        /// <summary>A story that goes on in another reality (connectedness, an ability of the Mind, see Abilities.cs), drawn in the warm light of its thread.</summary>
        public bool Story;
        public bool Touches(int star) => star==A || star==B;
        public bool Active(int star, int moment) =>
            (star == A && moment == sent) || (star == B && moment == received);
        public (int star,int moment) Source => (A,sent);
        public (int star,int moment) Target => (B,received);
        public (int star,int moment) Other(int star) => star == B ? Source : Target;
    }

    bool allEchoes = LoadNetworkChoice();
    static string NetworkPath => Path.Combine(Environment.GetEnvironmentVariable("MINDSIM_AI_HOME") is { Length: > 0 } trial ? trial : OwnFolder.Real, "afterglow-network.txt");

    static bool LoadNetworkChoice()
    {
        try
        {
            return !File.Exists(NetworkPath) || !bool.TryParse(File.ReadAllText(NetworkPath), out bool on) || on;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return true; }
    }

    void ToggleNetwork()
    {
        allEchoes = !allEchoes;
        try
        {
            string path = NetworkPath;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, allEchoes.ToString());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The view still remembers the choice for this session.
        }
    }

    float networkFade;
    readonly List<MemoryLink> memoryLinks = new();
    // Several links may meet at one event. Give each tick a single fade.
    sealed class EchoTick { public float Light; public bool Gift; }
    readonly Dictionary<(int star,int moment),EchoTick> linkedTicks = new();
    static float MemoryLight(double strength) => .36f + .51f * Ramp(((float)strength-.2f)/.8f);

    void IndexEchoes()
    {
        memoryLinks.Clear();
        linkedTicks.Clear();
        wingFar.Clear();
        // The list of lives and the moments of a life are fetched once each, not for every moment: with thousands
        // of lives the opening of the Afterglow otherwise waits for this.
        var tracks=Tracks;
        var places=new Dictionary<int,int>();
        for (int i=0;i<tracks.Count;i++) places.TryAdd(tracks[i].LifeId,i);
        for (int b=0;b<tracks.Count;b++)
        {
            var moments=tracks[b].Events;
            int count=moments.Count;
            for (int j=0;j<count;j++)
            {
                var moment=moments[j];
                if (moment.Origin is not { } origin) continue;
                var wing=moment.Wing;
                if (wing is { After: true }) wingFar.Add((origin.LifeId,origin.Cycle));
                if (!places.TryGetValue(origin.LifeId,out int a) || a==b) continue;
                // Sending can happen between recorded moments.
                var events=tracks[a].Events;
                int i=0;
                for (int k=1;k<events.Count;k++)
                    if (Abs(events[k].Time-origin.Cycle)<=Abs(events[i].Time-origin.Cycle)) i=k;
                // The late effect of a decision starts at the decision itself.
                if (wing is { After: true } && Reality.TurnOf(events) is >= 0 and int turn) i=turn;
                memoryLinks.Add(new(a,i,b,j) { Wing=wing is { After: true }, Hand=wing is { After: true, ByHand: true }, Story=moment.Handed });
                linkedTicks.TryAdd((a,i),new());
                linkedTicks.TryAdd((b,j),new());
            }
        }

        IndexHeirlooms(places);
        IndexWings();
        // Separate repeated echoes; the reverse direction naturally curves to the other side.
        foreach (var group in memoryLinks.GroupBy(l=>(l.A,l.B)))
        {
            int n=group.Count(), index=0;
            if (n<2) continue;
            float spacing=Min(.36f,.84f/(n-1));
            foreach (var link in group) link.Bend+=spacing*(index++-(n-1)*.5f);
        }
    }

    const int LinkSteps=40, QuietSteps=16;
    Vector2 LinkPoint(MemoryLink link,float u)
    {
        var a=starPoints[link.A];
        var v=starPoints[link.B]-a;
        return a+v*u+new Vector2(-v.Y,v.X)*(link.Bend*u*(1-u));
    }

    MemoryLink? NearLink(int hit)
    {
        MemoryLink? closest=null;
        float limit=9*9;
        foreach (var link in memoryLinks)
        {
            if (hit>=0)
            {
                if (link.Fade>=.15f && link.Active(starIndex,momentIndex) && link.Other(starIndex).star==hit) return link;
                continue;
            }
            if (!link.Gift && !link.Hand && (link.Touches(starIndex) ? link.Local<.15f : !allEchoes || networkFade*NetworkLight<.15f)) continue;
            var p=starPoints[link.A];
            // An arc stays within its two stars and the bulge between them.
            var end=starPoints[link.B];
            float bulge=.26f*Abs(link.Bend)*(Abs(end.X-p.X)+Abs(end.Y-p.Y))+9;
            if (Mouse.X<Min(p.X,end.X)-bulge || Mouse.X>Max(p.X,end.X)+bulge || Mouse.Y<Min(p.Y,end.Y)-bulge || Mouse.Y>Max(p.Y,end.Y)+bulge) continue;
            for (int k=1;k<=LinkSteps;k++)
            {
                var q=LinkPoint(link,k/(float)LinkSteps);
                var v=q-p;
                float u=Math.Clamp(Vector2.Dot(Mouse-p,v)/Max(.001f,v.LengthSquared()),0,1);
                float d=Vector2.DistanceSquared(Mouse,p+v*u);
                if (d<limit) { closest=link; limit=d; }
                p=q;
            }
        }
        return closest;
    }

    /// <summary>From afar and in a sky of many lives the quiet network steps back: thousands of arcs would only lay a haze over the stars.</summary>
    float NetworkLight => Ramp((StarSize-.5f)/.35f)*Min(1,Sqrt(120f/Max(1,memoryLinks.Count)));

    void DrawEchoes(int previewMoment)
    {
        float dt=Min(.09f,Raylib_cs.Raylib.GetFrameTime());
        float w=LogicalWidth, h=LogicalHeight, quiet=NetworkLight;
        var hover=spinning || guideOpen ? null : NearLink(NearStar());
        if (hover!=null && !guideOpen) pointerHand=true;
        foreach (var (key,tick) in linkedTicks)
        {
            bool lit=key==(starIndex,previewMoment);
            tick.Light=Approach(tick.Light,lit,dt/(lit?.28f:.42f));
        }
        foreach (var link in memoryLinks)
        {
            bool active=link.Active(starIndex,momentIndex);
            bool preview=link.Active(starIndex,previewMoment);
            // Keep the underlying network independent of the bright moving echo.
            link.Local=Approach(link.Local,link.Touches(starIndex),dt/.5f);
            link.Fade=Approach(link.Fade,active||preview,dt/(preview?.31f:.46f));
            link.Hover=Approach(link.Hover,link==hover,dt/.21f);
            float focus=Smooth(link.Fade), local=Smooth(link.Local), over=Smooth(link.Hover);
            float field=Smooth(networkFade)*quiet;
            if (field<.13f) field=0;   // too faint to be seen
            if (link.Gift) field=1.7f;   // a journey stays to be seen, whatever the network shows
            if (link.Hand) field=1.3f;   // and so does the way of a decision a hand made
            var accent=link.Gift ? Bands[0] : link.Wing ? WingInk(link.Hand) : link.Story ? StoryTint : Bands[2];
            if (local+field+focus+over<=0) continue;
            // An arc outside the picture is not drawn (it stays within its two stars and the bulge between them).
            Vector2 from=starPoints[link.A], to=starPoints[link.B];
            float span=Abs(to.X-from.X)+Abs(to.Y-from.Y), bulge=.26f*Abs(link.Bend)*span+40;
            if (Max(from.X,to.X)<-bulge || Min(from.X,to.X)>w+bulge || Max(from.Y,to.Y)<-bulge || Min(from.Y,to.Y)>h+bulge) continue;
            float send=Smooth(linkedTicks[link.Source].Light), receive=Smooth(linkedTicks[link.Target].Light);
            float baseLight=float.Lerp(.19f*field,.39f,local);
            var tint=link.Gift ? Mix(Bands[0],Gold,Max(over,focus)) : link.Wing ? Mix(WingInk(link.Hand),Ivory,.3f*Max(over,focus)) : link.Story ? Mix(StoryTint,Ivory,.3f*Max(over,focus)) : Mix(Bands[1],Bands[2],Max(local,Max(over,focus)));
            float width=1+.22f*local+.46f*focus+.48f*over;
            void Highlight(int star,float amount)
            {
                if (amount<=0) return;
                var point=starPoints[star];
                Glow(point,31,accent,.42f*amount);
                Ring(point,13+3*amount,1.15f,Alpha(accent,.81f*amount));
            }
            Highlight(link.B,send);
            Highlight(link.A,receive);
            // Only an arc that carries the moving light needs fine steps: the quiet ones of the network look the same with few.
            var p=starPoints[link.A];
            float phase=(skyTime*.23f)%1;
            int steps=focus>0 ? LinkSteps : Math.Clamp((int)(span/14),4,QuietSteps);
            for (int k=1;k<=steps;k++)
            {
                float u=k/(float)steps;
                var q=LinkPoint(link,u);
                float pulse=focus>0 ? .27f*Exp(-Pow((u-phase)*10,2)) : 0;
                float light=float.Lerp(baseLight,.78f+.13f*Max(send,receive)+pulse,focus);
                Line(p,q,width,Alpha(tint,Min(1,light+.27f*over)));
                p=q;
            }
            if (focus<=0) continue;
            var bead=LinkPoint(link,phase);
            float glow=focus*Sin(PI*phase);
            Dot(bead,5,Alpha(accent,.22f*glow));
            Dot(bead,2,Alpha(Ivory,glow));
        }
    }
}
