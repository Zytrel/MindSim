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

    // A few tiny worlds orbit distant minds. None creates a live simulation.
    void DistantLives(Vector3 right)
    {
        float fade = Ramp((Remote-114)/136);
        if (fade <= 0) return;
        var up = Vector3.Cross(right,Vector3.Normalize(camera.Target-camera.Position));
        var stars = cosmos.Value;
        float t = viewTime;
        if (t%300 > 286)
            Radiance(corona,wobble[0],Remote*.28f,Alpha(Aqua,.7f*fade*Sin(PI*(t%300-286)/14)));
        for(int arm=0;arm<6;arm++)
        {
            var f=stars[arm*32+11+arm%3*3];
            for(int j=0;j<3;j++)
            {
                float a=t*(.44f-.092f*j)+arm+j*2.1f, r=4+j*1.6f;
                Vector3 At(float angle) => f.End + r*(right*Cos(angle)+up*(.46f*Sin(angle)+.35f*Cos(angle+arm)));
                Raylib.DrawLine3D(At(a-.65f),At(a),Alpha(f.Tint,.38f*fade));
                SoftDot(At(a),2.6f,Alpha(Ivory,.95f*fade));
            }
        }

        // A birth, an exchange between two distant minds, then a travelling wave.
        int epoch=(int)(t/54);
        float age=t%54;
        var seed=stars[epoch*37%192];
        if(age<10)
        {
            float u=age/10, light=Ramp(age/1.6f)*Ramp((10-age)/7)*fade;
            Radiance(corona,seed.End,14+32*u,Alpha(Gold,light),t*3);
            for(int j=0;j<48;j++)
            {
                float a=j*Tau/48, r=(4+17*Pow(u,.68f))*(.9f+.2f*Hash(j,epoch));
                SoftDot(seed.End+r*(right*Cos(a)+up*Sin(a)),1.9f,Alpha(seed.Tint,.8f*light));
            }
        }
        if(age is > 12 and < 28)
        {
            var a=stars[(epoch*37+14)%192].End;
            var z=stars[(epoch*37+21)%192].End;
            float u=(age-12)/16, amount=Sin(PI*u)*fade;
            var prev=a;
            for(int j=1;j<=48;j++)
            {
                float step=j/48f;
                var p=Vector3.Lerp(a,z,step)+up*(10*Sin(PI*step));
                Raylib.DrawLine3D(prev,p,Alpha(Aqua,.46f*amount));
                SoftDot(p,4,Alpha(Ivory,amount*Exp(-Pow((step-(.5f-.5f*Cos(Tau*u)))*15,2))));
                prev=p;
            }
        }
        if(age>30)
        {
            float head=(age-30)*1.5f-3;
            for(int n=0;n<3;n++) for(int j=0;j<32;j++)
            {
                float light=Max(0,1-Abs(j-head+n*1.1f)/3);
                if(light>0) SoftDot(stars[(epoch+n)%6*32+j].End,10,Alpha(Aqua,light*fade*.75f));
            }
        }
    }

    float wideBlend, LookBack;
    float[]? farLight;

    // On the wide leg of the tour our own realities take on the neighbours' moon trails.
    // Follow the actual orbital planes, including a stationary moon while it sleeps.
    void DrawLookBack()
    {
        if (LookBack<.002f) return;
        Radiance(pearl,wobble[0],11,Alpha(Gold,.82f*LookBack),viewTime*2);
        foreach (var b in bubbles.Values)
        {
            if (b.Returning || b.Size<=.01f) continue;
            float amount=LookBack*b.Size*Ramp((b.Position.Length()-3)/3);
            var tint=Hsv(b.Reality.Physics.Hue,.46f,1,1);
            var orbit=Quaternion.CreateFromAxisAngle(Vector3.UnitX,b.Tilt)*Quaternion.CreateFromAxisAngle(Vector3.UnitY,b.Node);
            var step=Quaternion.CreateFromAxisAngle(Vector3.Transform(Vector3.UnitY,orbit),.044f);
            var p=b.Position;
            Radiance(pearl,p,3.8f*b.Size,Alpha(tint,.79f*amount));
            for (int k=1;k<=7;k++)
            {
                var q=Vector3.Transform(p,step);
                Raylib.DrawLine3D(p,q,Alpha(tint,.42f*(1-k/8f)*amount));
                p=q;
            }
        }
    }

    void DrawInfinity()
    {
        if (Remote <= 96) return;
        Rlgl.DisableDepthMask();
        Raylib.BeginBlendMode(BlendMode.Additive);
        var right = Vector3.Normalize(Vector3.Cross(camera.Target-camera.Position,camera.Up));
        var stars = cosmos.Value;
        farLight ??= new float[stars.Length];

        // One kind of shape at a time: first every line, then the small bodies, then the lights (see DrawGathered).
        gathering = true;
        for (int id = 0; id < stars.Length; id++)
        {
            var f = stars[id];
            float fade = Smooth(Math.Clamp((Remote-70-f.Radius*.8f)/106,0,1));
            float phase = viewTime*.11f-id*.073f;
            float pulse = Pow(.5f+.5f*Cos(phase*Tau),8);
            float light = fade*(.69f+.14f*Sin(viewTime*.72f+id*3.1f)+.16f*pulse);
            farLight[id] = fade < .01f ? 0 : light;
            if (fade < .01f) continue;
            Raylib.DrawLine3D(f.Start, f.End, Alpha(f.Tint,fade*(.135f+.21f*pulse)));
            var shade = Alpha(f.Tint,.43f*fade);
            foreach (var p in f.Dust) Raylib.DrawLine3D(p,p+right*.37f,shade);
            if (f.Size>1.3f) Radiance(mist,f.End,52,Alpha(f.Tint,.06f*fade));
            Radiance(corona,f.End,8.6f*f.Size,Alpha(f.Tint,light),(id+1)*33+viewTime);
            Radiance(pearl,f.End,7.6f*f.Size,Alpha(Mix(f.Tint,Ivory,.63f),light));
        }
        DrawExpanses(right, Vector3.Cross(right, Vector3.Normalize(camera.Target-camera.Position)));
        DistantLives(right);
        DrawLookBack();
        for (int id = 0; id < stars.Length; id++)
            if (farLight[id] > 0) Raylib.DrawSphereEx(stars[id].End,.74f*stars[id].Size,4,6,Alpha(Ivory,farLight[id]));
        DrawGathered();
        Raylib.EndBlendMode();
        Rlgl.EnableDepthMask();
    }
}
