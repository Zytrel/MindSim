using System.Numerics;
using Raylib_cs;
using static System.MathF;

namespace MindSim;

partial class View
{
    // Match the nearest free star from its current position, even on a
    // mid-flight reversal. Only rebuild targets on changes of silhouette.
    sealed class Constellation
    {
        sealed class Star
        {
            public Vector2 Position, From, Target;
            public float Alpha, Initial;
            public bool Used;
        }

        readonly List<Star> stars = new(36);
        readonly List<Vector2> points = new(36);
        // Keep partially visible outlines alive across quick reversals.
        readonly List<(Motif Shape,float Ink,float Time)> trails = new();
        Motif? shape;
        float age, x, ink, initialInk;
        static float Tail(float t) => 1-Ramp(t/.34f);

        public void Clear()
        {
            shape = null;
            trails.Clear();
            stars.Clear();
        }

        void Retarget(Motif next)
        {
            points.Clear();
            foreach (var path in next.Paths)
                for (int j=0;j<path.Length;j+=2)
                {
                    var p=new Vector2(path[j],-path[j+1])*2.05f;
                    if (!points.Contains(p)) points.Add(p);
                }
            foreach (var s in stars)
            {
                s.Used=false;
                s.From=s.Position;
                s.Initial=s.Alpha;
            }
            foreach (var point in points)
            {
                Star? best=null;
                float distance=float.MaxValue;
                foreach (var s in stars)
                {
                    if (s.Used) continue;
                    float d=Vector2.DistanceSquared(s.Position,point);
                    if (d>=distance) continue;
                    distance=d; best=s;
                }
                if (best==null)
                {
                    best=new Star { Position=shape==null?point:point*.35f, Alpha=shape==null?1:0 };
                    best.From=best.Position;
                    best.Initial=best.Alpha;
                    stars.Add(best);
                }
                best.Used=true;
                best.Target=point;
            }
            if (shape!=null && ink>.01f) trails.Add((shape,ink,0));
            initialInk=shape==null?1:0;
            for (int i=trails.Count-1;i>=0;i--)
            {
                var t=trails[i];
                if (t.Shape!=next) continue;
                initialInk=t.Ink*Tail(t.Time);
                trails.RemoveAt(i);
            }
            ink=initialInk;
            shape=next;
            age=0;
        }

        public void Draw(Motif next, Vector2 center, Color color, float alpha, float dt)
        {
            if (shape==null) x=center.X;
            if (next!=shape) Retarget(next);
            x=float.Lerp(x,center.X,1-Exp(-24*dt));
            center.X=x;
            age+=dt;
            void Lines(Motif? m,float weight)
            {
                if (m==null || weight<.01f) return;
                var tint=Alpha(color,.88f*alpha*weight);
                foreach (var path in m.Paths)
                    for (int j=2;j<path.Length;j+=2)
                        Line(center+new Vector2(path[j-2],-path[j-1])*2.05f,
                             center+new Vector2(path[j],-path[j+1])*2.05f,1,tint);
            }
            for (int i=trails.Count-1;i>=0;i--)
            {
                var t=trails[i];
                t.Time+=dt;
                float opacity=t.Ink*Tail(t.Time);
                if (opacity<.01f) { trails.RemoveAt(i); continue; }
                trails[i]=t;
                Lines(t.Shape,opacity);
            }
            ink=float.Lerp(initialInk,1,Ramp((age-.05f)/.46f));
            Lines(shape,ink);
            for (int i=0;i<stars.Count;i++)
            {
                var s=stars[i];
                float u=Min(1,age/(.46f+i%5*.03f));
                float turn=(i%2==1?1:-1)*u*1.15f;
                var delta=s.From-s.Target;
                s.Position=s.Target+(1-u)*(1-u)*(delta*Cos(turn)+new Vector2(-delta.Y,delta.X)*Sin(turn));
                s.Alpha=float.Lerp(s.Initial,s.Used?1:0,Smooth(u));
                if (s.Alpha<.01f) continue;
                Glow(center+s.Position,4,color,.45f*alpha*s.Alpha);
                Dot(center+s.Position,1.1f,Alpha(Ivory,alpha*s.Alpha));
            }
            if (age>=.58f && stars.Count>points.Count) stars.RemoveAll(s=>!s.Used);
        }
    }
}
