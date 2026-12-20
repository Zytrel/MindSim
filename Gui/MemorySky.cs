using System.Numerics;
using Raylib_cs;
using static System.MathF;

namespace MindSim;

partial class View
{
    bool inMemory, stillSky, scrubbing, spinning, guideOpen, draggedSky;
    float skyTime, echoAge, spin, inclination = .43f;
    float memoryFade, guideFade;   // Afterglow and its info window fade in and out softly (0.6 s and 0.45 s)
    int starIndex, momentIndex;
    bool playingMemories;
    float memoryElapsed;

    // Reading the timeline and rotating the sky have independent pause controls.
    void AdvanceMemories(float dt)
    {
        if (!playingMemories || !inMemory || guideOpen || guideFade > 0 || scrubbing || Tracks.Count == 0) return;
        var life = Tracks[starIndex];
        memoryElapsed += dt;
        float duration = Math.Clamp(life.Events[momentIndex].Text.ToString().Length * .068f, 4.8f, 9);
        if (memoryElapsed < duration) return;
        if (momentIndex + 1 < life.Events.Count)
        {
            momentIndex++;
            Recall();
        }
        if (momentIndex == life.Events.Count - 1) playingMemories = false;
    }

    void SeekMemory(int index)
    {
        playingMemories = false;
        momentIndex = index;
        Recall();
    }
    List<MemoryStar> Tracks => mind.Archive;
    readonly Vector2[] starPoints = new Vector2[24];
    readonly Color[] starTints = new Color[24];
    static readonly Color[] Bands = { new(255,195,131,255), new(141,185,255,255), new(116,227,223,255) };
    static readonly float[] Radii = { 4.4f, 7.25f, 10.25f };
    static int Band(int i) => i < 6 ? 0 : i < 14 ? 1 : 2;
    static float StarAngle(int i) => i < 6 ? .2f + Tau*i/6 : i < 14 ? .39f + Tau*(i-6)/8 : .14f + Tau*(i-14)/10;
    float TrackWidth => Min(LogicalWidth * .66f, 760);

    void Overview(bool far)
    {
        InterruptTour();
        selected = null; selectedBall = null; focusBubble = null; focusBall = null; zoomTarget = far ? 390 : 95; zoomByHand = false;
    }

    // The animation clock stays independent from the sky's pause button.
    // Keep outgoing content separate from the live selection and its controls.
    int shownStar=-1, shownMoment, priorStar=-1, priorMoment;
    float lastAge, priorAge, memoryMix=1, mixDuration=.48f, peakGlow;
    readonly float[] starHover = new float[24];

    // The caption crossfades like a page turn in the theses: the old text fades out (0.6 s)
    // while the new one builds up letter by letter. Separate from the sky's crossfade.
    int quoteStar=-1, quoteMoment;
    float quoteFade;
    // The marker on the track glides to its moment like a damped spring, also after a click.
    float markAt, markVelocity;

    void StepSelection(float dt)
    {
        if (Tracks.Count==0) return;
        quoteAge+=dt;
        priorQuoteAge+=dt;
        quoteFade=Max(0,quoteFade-dt/.6f);
        if (quoteFade<=0) quoteStar=-1;
        if (starIndex!=shownStar || momentIndex!=shownMoment)
        {
            // Quick changes in a row keep only the more visible of the two texts as the outgoing one.
            if (shownStar>=0 && (quoteStar<0 || Ramp(quoteAge/.6f)>=Smooth(quoteFade)))
            {
                quoteStar=shownStar;
                quoteMoment=shownMoment;
                priorQuoteAge=quoteAge;
                quoteFade=1;
            }
            // Preserve the more visible layer if another click interrupts the fade.
            if (memoryMix>=.5f || priorStar<0)
            {
                priorStar=shownStar;
                priorMoment=shownMoment;
                priorAge=lastAge;
                memoryMix=0;
            }
            bool switched=shownStar!=starIndex;
            shownStar=starIndex;
            shownMoment=momentIndex;
            quoteAge=0;
            if (switched) { markAt=MarkGoal; markVelocity=0; }
            mixDuration=priorStar!=shownStar ? .6f : .44f;
            if (priorStar<0 || (priorStar==shownStar && priorMoment==shownMoment)) memoryMix=1;
        }
        {
            const float W=17;
            float x=markAt-MarkGoal, v=markVelocity, e=Exp(-W*dt), c=v+W*x;
            markAt=MarkGoal+(x+c*dt)*e;
            markVelocity=(v-W*c*dt)*e;
        }
        memoryMix=Min(1,memoryMix+dt/mixDuration);
        if (memoryMix>=1) priorStar=-1;
        lastAge=stillSky || scrubbing ? 1 : echoAge;
        peakGlow=Approach(peakGlow,momentIndex==Tracks[starIndex].Peak,dt/.22f);
    }

    int scrubTarget = -1;
    float scrubRest;
    float MarkGoal => (float)(scrubbing && scrubTarget >= 0 && starIndex == shownStar ? scrubTarget : shownMoment)/Max(1,Tracks[shownStar].Events.Count-1);

    float StarWeight(int index)
    {
        if (priorStar<0 || priorStar==shownStar) return index==shownStar ? 1 : 0;
        float mix=Smooth(memoryMix);
        return index==shownStar ? mix : index==priorStar ? 1-mix : 0;
    }

    void OpenMemory()
    {
        inMemory = true; guideOpen = false; guideFade = 0;
        pressOnUi = draggingCamera = spinning = scrubbing = false;
        shownStar=priorStar=quoteStar=-1;
        quoteFade=0;
        previewAlpha=0;
        previewShape=null;
        preview.Clear();
        memoryMix=peakGlow=1;
        Array.Clear(starHover);
        allEchoes=false;
        networkFade=0;
        IndexEchoes();
        if (Tracks.Count > 0) SelectStar(0);
    }

    void SelectStar(int index, int? moment=null)
    {
        starIndex = (index + Tracks.Count) % Tracks.Count;
        SeekMemory(moment ?? Tracks[starIndex].Peak);
        audio.Signature(Tracks[starIndex].Voice,0,true);
    }

    void Recall()
    {
        memoryElapsed = echoAge = 0;
        float pan = starPoints[starIndex] == Vector2.Zero ? 0 : starPoints[starIndex].X / LogicalWidth - .5f;
        var life = Tracks[starIndex];
        audio.Play(Sfx.Echo, .56f + .27f*(float)life.Events[momentIndex].Strength, pan, StepOf(life.Hue));
    }

    void CloseMemory() { playingMemories = false; inMemory = false; guideOpen = false; pressOnUi = spinning = scrubbing = false; }

    void MemoryInput()
    {
        if (guideOpen)
        {
            // The info window takes the input: its button, a click beside it or Esc closes it.
            if (Raylib.IsKeyPressed(KeyboardKey.Escape)) guideOpen = false;
            if (Raylib.IsMouseButtonPressed(MouseButton.Left)) { pressStart = Mouse; pressOnUi = true; }
            return;
        }
        if (Raylib.IsKeyPressed(KeyboardKey.Escape)) { CloseMemory(); return; }
        if (Raylib.IsMouseButtonPressed(MouseButton.Left))
        {
            pressStart = Mouse;
            pressOnUi = true;
        }
        float x = (LogicalWidth - TrackWidth)/2, y = LogicalHeight - 78;
        if (Raylib.IsMouseButtonPressed(MouseButton.Left))
        {
            scrubbing = Tracks.Count > 0 && Raylib.CheckCollisionPointRec(Mouse, new Rectangle(x-6, y-18, TrackWidth+12, 38));
            scrubTarget = -1;
            draggedSky = false;
            spinning = !scrubbing && Mouse.Y > 78 && (Tracks.Count == 0 || Mouse.Y < y-96)
                && !uiAreas.Any(f => Raylib.CheckCollisionPointRec(Mouse, f));
        }
        if (scrubbing)
        {
            // While sliding, only the marker and the small preview follow at once. The text changes when the
            // mouse rests for a moment (or lets go), so quick slides never pile up letters.
            playingMemories = false;
            int end = Tracks[starIndex].Events.Count-1;
            int j = (int)Round(Math.Clamp((Mouse.X-x)/TrackWidth, 0, 1)*end);
            if (j != scrubTarget) { scrubTarget = j; scrubRest = 0; }
            scrubRest += Raylib.GetFrameTime();
            if (scrubRest >= .22f) momentIndex = j;
        }
        if (spinning && Raylib.IsMouseButtonDown(MouseButton.Left))
        {
            draggedSky |= Vector2.DistanceSquared(Mouse,pressStart)>=36;
            var d = Raylib.GetMouseDelta();
            spin += d.X*.005f;
            inclination = Math.Clamp(inclination + d.Y*.0005f, .32f, .51f);
        }
        if (Raylib.IsMouseButtonReleased(MouseButton.Left))
        {
            if (scrubbing && scrubTarget >= 0) { momentIndex = scrubTarget; Recall(); }
            else if (spinning && !draggedSky && Vector2.Distance(Mouse, pressStart) < 6)
            {
                int hit = NearStar();
                if (NearLink(hit) is { } link)
                {
                    var other=link.Other(starIndex);
                    SelectStar(other.star,other.moment);
                }
                else if (hit >= 0) SelectStar(hit);
            }
            spinning = scrubbing = false;
            scrubTarget = -1;
        }
    }

    int NearStar()
    {
        float nearest = 20;
        int hit = -1;
        for (int i = 0; i < Tracks.Count; i++)
        {
            float d = Vector2.Distance(starPoints[i], Mouse);
            if (d < nearest) { hit = i; nearest = d; }
        }
        return hit;
    }

    // Precalculate a warped disk for each lane. Only the projection changes as it turns.
    readonly record struct Grain(Vector3 Local, Color Tint, float Size);
    static readonly Lazy<Grain[][]> grains = new(() =>
    {
        var rng = new Random(733);
        float Noise() => rng.NextSingle()+rng.NextSingle()+rng.NextSingle()+rng.NextSingle()-2;
        var streams = new Grain[3][];
        for (int k = 0; k < 3; k++)
        {
            var lane = streams[k] = new Grain[9000];
            for (int j = 0; j < lane.Length; j++)
            {
                float a = rng.NextSingle()*Tau, strand = j%7, fuzz = j%4 == 0 ? 1.4f : .22f;
                float width = .44f + k*.22f;
                float r = Radii[k]+width*(.62f*Sin(2*a+strand*1.7f+k)+.32f*Sin(4*a+strand*.75f)+fuzz*Noise());
                float z = width*(.28f*Cos(3*a+strand)+Noise()*fuzz*.5f);
                var tint = Mix(Bands[k], new Color(201,136,255,255), .5f+.45f*Sin(2*a+strand*.41f+k));
                float glow = Pow(rng.NextSingle(), 4);
                lane[j] = new(OrbitPoint(k,a,r,z), Alpha(tint, (.08f+glow*.52f)*(.72f+.27f*Cos(3*a+strand*.23f))), .78f+glow*1.12f);
            }
        }
        return streams;
    });

    static Vector3 OrbitPoint(int k, float a, float r, float z=0) =>
        new(r*Cos(a),r*Sin(a),z+.22f*Sin(2*a+k)+.12f*Sin(3*a+2*k));

    /// <summary>Steps the soft fades of Afterglow and its info window (called once per frame).</summary>
    void StepMemoryFades(float dt)
    {
        memoryFade = Approach(memoryFade, inMemory, dt / .6f);
        guideFade = settled && guideOpen ? 1 : Approach(guideFade, inMemory && guideOpen, dt / .45f);
    }

    /// <summary>Afterglow over whatever lies below. While it fades, the frozen world shows through.</summary>
    void DrawMemory()
    {
        float frameTime=Min(.08f, Raylib.GetFrameTime());
        StepSelection(frameTime);
        networkFade=Approach(networkFade,allEchoes,frameTime/.55f);
        float alpha = Smooth(memoryFade);
        if (alpha < 1)
        {
            // Cover the world with Afterglow's own night sky as strongly as Afterglow is shown.
            int sw = Raylib.GetScreenWidth(), sh = Raylib.GetScreenHeight();
            Raylib.DrawRectangle(0, 0, sw, sh, Alpha(new Color(4, 5, 14, 255), alpha));
            DrawSky(alpha);
            uiAreasNew.Clear();
        }
        else { uiAreasNew.Clear(); pointerHand = false; }
        bool under = inputOff;
        inputOff = !inMemory || guideOpen || guideFade > 0;
        Rlgl.PushMatrix(); Rlgl.Scalef(ui,ui,1);
        Faded(alpha, () =>
        {
            int previewMoment=TrackPreview();
            DrawMemoryOrbits(LogicalWidth, LogicalHeight, previewMoment);
            DrawTrack(LogicalWidth, LogicalHeight, previewMoment);
        });
        inputOff = !inMemory;
        if (guideFade > 0) Faded(Smooth(guideFade) * alpha, () => DrawGuide(LogicalWidth, LogicalHeight));
        Rlgl.PopMatrix();
        inputOff = under;
        if (inMemory) Raylib.SetMouseCursor(pointerHand?MouseCursor.PointingHand:spinning?MouseCursor.ResizeAll:MouseCursor.Default);
    }

    /// <summary>The info window "What remains?", like the web's: three short paragraphs and a button back to the stars.</summary>
    void DrawGuide(float w, float h)
    {
        Raylib.DrawRectangle(0, 0, (int)w + 1, (int)h + 1, FadedUi(new Color(3, 9, 25, 153)));
        float pw = MathF.Min(440, w * .9f), inner = pw - 60;
        string[] paragraphs =
        {
            L("Die letzten 24 abgeschlossenen Leben erscheinen als Sterne. Eine goldene Umlaufbahn kennzeichnet deine eigenen. Ziehe am Himmel, um ihn zu drehen.", "Stars show up to 24 completed lives. A gold orbit marks each of yours. Drag the sky to turn it."),
            L("Wähle einen Stern und ziehe über die Spur oder starte die Wiedergabe. Helle Striche zeigen intensive Momente, Gold den prägendsten.", "Choose a star and drag along its track or press play. Brighter marks show stronger moments. Gold marks the strongest."),
            L("Türkise Bögen verbinden den Stern mit anderen Leben. Der Bogen zum aktuellen Moment leuchtet auf. Tippe auf einen Bogen, um ihm zu folgen. Das Netzsymbol zeigt alle Verbindungen.", "Teal arcs link the star to other lives. The current moment’s arc lights up. Tap an arc to follow it. The network button shows all connections."),
        };
        var lines = paragraphs.Select(p => Wrap(p, 16, inner)).ToList();
        float ph = 30 + 54 + lines.Sum(l => l.Count * 25.6f + 10) + 13 + 40 + 30;
        float px = (w - pw) / 2, py = (h - ph) / 2;
        var box = new Rectangle(px, py, pw, ph);
        uiAreasNew.Add(box);
        Raylib.DrawRectangleRounded(box, 36 / MathF.Min(pw, ph), 10, FadedUi(new Color(11, 21, 40, 247)));
        Raylib.DrawRectangleRoundedLinesEx(box, 36 / MathF.Min(pw, ph), 10, 1, FadedUi(new Color(160, 221, 255, 68)));
        float ty = py + 30;
        Text(L("Was bleibt?", "What remains?"), px + 30, ty, 30, Bands[0]);
        ty += 54;
        foreach (var paragraph in lines)
        {
            foreach (var line in paragraph) { Text(line, px + 30, ty, 16, new Color(212, 222, 237, 255)); ty += 25.6f; }
            ty += 10;
        }
        string label = L("Zurück zu den Sternen", "Back to the stars");
        float bw = TextWidth(label, 15) + 40, bx = w / 2 - bw / 2, by = ty + 13;
        var button = new Rectangle(bx, by, bw, 40);
        uiAreasNew.Add(button);
        bool hovered = Raylib.CheckCollisionPointRec(Mouse, button);
        if (hovered) pointerHand = true;
        Raylib.DrawRectangleRounded(button, 1, 12, FadedUi(Mix(new Color(182, 232, 237, 255), new Color(214, 247, 250, 255), Hover("guideButton", hovered))));
        Centered(label, w / 2, by + 10, 15, new Color(8, 19, 36, 255));
        if (guideOpen && Raylib.IsMouseButtonReleased(MouseButton.Left) && pressOnUi
            && (Clicked(button) || !Raylib.CheckCollisionPointRec(pressStart, box) && !Raylib.CheckCollisionPointRec(Mouse, box)))
        {
            if (Clicked(button)) audio.Play(Sfx.Click);
            guideOpen = false;
        }
    }

    void DrawMemoryOrbits(float w, float h, int previewMoment)
    {
        float unit=Min(w/24.2f,(h-152)/14.6f), t=skyTime;
        var center = new Vector2(w/2, (h-145)*.51f);
        var tilt = Matrix3x2.CreateRotation(-.136f-.025f*Cos(t*.09f));
        BeginAdditive();
        for (int k=0; k<3; k++)
        {
            float a = spin + t*(.036f-.0085f*k), c=Cos(a), s=Sin(a), v=inclination+.02f*Sin(.135f*t);
            Vector2 Project(Vector3 p) => center + unit*Vector2.Transform(new Vector2(c*p.X-s*p.Y, -(s*p.X+c*p.Y)*v-p.Z), tilt);
            foreach (var g in grains.Value[k])
            {
                var point = Project(g.Local);
                Raylib.DrawRectangleV(point,new Vector2(g.Size),g.Tint);
            }
            var prev = Project(OrbitPoint(k,0,Radii[k]));
            for (int j=1; j<=240; j++)
            {
                var p = Project(OrbitPoint(k,j*Tau/240,Radii[k]));
                Line(prev,p,1,Alpha(Bands[k],.17f+.08f*Sin(j*Tau/120))); prev=p;
            }
            for (int i=0; i<Tracks.Count; i++)
            {
                if (Band(i)!=k) continue;
                starPoints[i]=Project(OrbitPoint(k,StarAngle(i),Radii[k]));
                starTints[i]=Mix(Bands[k],Hsv(Tracks[i].Hue,.59f,1,1),.53f);
            }
        }
        EndAdditive();
        if (Tracks.Count > 0)
        {
            DrawEchoes(previewMoment);
            float mix=Smooth(memoryMix);
            if (priorStar>=0)
            {
                if (priorStar!=shownStar) DrawMemoryThread(center,priorStar,priorMoment,priorAge,1-mix);
                DrawRecollection(center,unit,priorStar,priorMoment,priorAge,1-mix);
            }
            DrawMemoryThread(center,shownStar,shownMoment,echoAge,StarWeight(shownStar));
            DrawRecollection(center,unit,shownStar,shownMoment,lastAge,mix);
        }
        float pulse = Tracks.Count > 0 ? .45f*Exp(-Pow((echoAge-1.68f)*2.65f,2)) : 0;
        SceneMind(center,unit*.91f,1,.17f+pulse,t);

        int hover=NearStar();
        for(int i=0;i<Tracks.Count;i++)
        {
            var p=starPoints[i]; var tint=starTints[i];
            float r=(4.5f+2*Min(1,(float)Tracks[i].Life.Insight/42))*(.96f+.09f*Sin(t*1.7f+i*2.7f));
            Glow(p,r*6,tint,.67f); Glow(p,r*2.6f,tint,.9f);
            for (int j=0;j<4;j++)
            {
                float angle=j*Tau/4-.14f;
                Line(p,p+new Vector2(Cos(angle),Sin(angle))*r*(j%2==0?3.6f:2.5f),1,Alpha(tint,.65f));
            }
            Dot(p,r*.86f,tint); Dot(p,r*.62f,Ivory);
            if (Tracks[i].IsThis) DrawOwnOrbit(p);
            starHover[i]=Approach(starHover[i],i==hover,Min(.06f,Raylib.GetFrameTime())/.22f);
            float focus=StarWeight(i), over=Smooth(starHover[i]);
            if (focus+over>0) Ring(p,15+2*Max(over,focus),1.2f,Alpha(Mix(tint,Ivory,focus),Max(over,focus)));
            if(focus>0) for(int j=0;j<36;j++)
                Dot(p+22*new Vector2(Cos(j*Tau/36),Sin(j*Tau/36)),.85f,Alpha(tint,.85f*focus));
            if(over>0) Centered(Tracks[i].Life.LifePath,Math.Clamp(p.X,135,w-135),p.Y-48,15,Alpha(Ivory,over));
        }
        if(hover>=0) pointerHand=true;
    }

    // The inclined gold orbit stays distinct from the round selection and echo rings.
    void DrawOwnOrbit(Vector2 p)
    {
        Vector2 At(float a)
        {
            float x=26*Cos(a), y=9*Sin(a);
            return p+new Vector2(.927f*x+.375f*y,-.375f*x+.927f*y);
        }
        var previous=At(0);
        for (int k=1;k<=48;k++)
        {
            float a=Tau*k/48;
            var next=At(a);
            Line(previous,next,1.35f,Alpha(Gold,.80f+.15f*Sin(a)));
            previous=next;
        }
        Glow(At(0),9,Gold,.8f);
        Dot(At(0),2.45f,Gold);
    }

    // The same shape as the living gesture, now sketched in loose stardust.
    void DrawRecollection(Vector2 center, float unit, int index, int moment, float age, float weight)
    {
        if (age >= 4.8f) return;
        var life = Tracks[index];
        var e = life.Events[moment];
        var shape = Picture(life.Alien,e);
        var star = starPoints[index];
        float scale = Math.Clamp(unit*.078f,2.1f,4.4f);
        float side = star.Y < center.Y ? -1 : 1;
        var origin = new Vector2(star.X,star.Y + side*(25+10*scale));
        if (origin.Y < 112+9*scale || origin.Y > LogicalHeight-215-9*scale)
            origin = star + new Vector2((star.X < center.X ? 1 : -1)*(26+11*scale),0);
        float rise = Smooth(Min(1,age/.78f)), fade = Smooth(Math.Clamp((age-2.6f)/2.2f,0,1));
        var color = Mix(starTints[index],Ivory,.47f);
        int k = 0;
        foreach (var path in shape.Paths)
        {
            Vector2 previous = default;
            for (int j=0;j<path.Length;j+=2,k++)
            {
                var point = origin + scale*new Vector2(path[j],-path[j+1]);
                var dust = new Vector2(Cos(k*2.4f),Sin(k*2.4f)) * scale * (3+9*Hash(k,7));
                var p = Vector2.Lerp(star,point,rise) + dust*(rise*(1-rise)+fade);
                float alpha = rise*(1-fade)*weight;
                if (j>0) Line(previous,p,1,Alpha(color,.57f*alpha*(1-fade)));
                Dot(p,1.35f,Alpha(color,alpha));
                Glow(p,6,color,.45f*alpha);
                previous=p;
            }
        }
    }

    void DrawMemoryThread(Vector2 center, int index, int moment, float age, float weight)
    {
        var life=Tracks[index];
        var color=starTints[index];
        var gold=Bands[0];
        Vector2 PathAt(float u) => center + Vector2.Transform(starPoints[index]-center,Matrix3x2.CreateRotation((u-1)*.74f))*Pow(u,.82f);
        float head = stillSky ? 0 : 1-Smooth(Min(1,age/2));
        var last=center;
        for(int j=1;j<=96;j++)
        {
            float u=j/96f;
            var p=PathAt(u);
            Line(last,p,1.3f,Alpha(Mix(gold,color,u),weight*(.37f+.54f*Exp(-Pow((u-head)*14,2)))));
            last=p;
        }
        for(int j=0;j<life.Events.Count;j++)
        {
            var e=life.Events[j];
            float focus=j==moment ? 1 : 0;
            if (priorStar==shownStar) focus=float.Lerp(j==priorMoment?1:0,focus,Smooth(memoryMix));
            Dot(PathAt(1-(j+.5f)/life.Events.Count),float.Lerp(.6f+(float)e.Strength,3,focus),
                Alpha(Mix(color,gold,(float)e.Strength),weight*float.Lerp(MemoryLight(e.Strength),1,focus)));
        }
        if(head>0) { Glow(PathAt(head),17,color,.88f*weight); Dot(PathAt(head),3,Alpha(Ivory,weight)); }
    }

    Motif? previewShape;
    float previewAlpha, previewX;
    Color previewTint;

    readonly Constellation preview = new();

    // Apply each offset to the final, pixel-snapped origin. Measuring letters
    // separately loses pair kerning and FreeType's hinting corrections.
    float quoteAge, priorQuoteAge;
    void MemoryQuote(string line,float mid,float y,int size,float weight,ref int index,float age)
    {
        if (weight<=0) return;
        var font=GlyphSetFor(Pixel(size));
        if (age>=2.4f || settled || font==null)
        {
            Centered(line,mid,y,size,Alpha(Ivory,weight));
            return;
        }
        Span<int> origins=stackalloc int[line.Length];
        int width=font.Width(line,origins), j=0;
        float start=Round((mid-width/ui*.5f)*ui), k=size/30f;
        foreach(var rune in line.EnumerateRunes())
        {
            float x=(start+origins[j++])/ui;
            if(rune.Value!=' ')
            {
                // Like the lettering of the theses: each letter comes from a scattered place
                // with two faint ghosts (superposition) and settles.
                string glyph=rune.ToString();
                int g=index++;
                float begin=.12f+g*.005f;
                float shown=Math.Clamp((age-begin+.5f)/.5f,0,1);
                if (shown<=0) continue;
                float u=Ramp((age-begin)/.9f);
                if (u>=1) { Text(glyph,x,y,size,Alpha(Ivory,weight)); continue; }
                var scatter=new Vector2(Hash(g,1)-.5f,Hash(g,2)-.5f)*90*k;
                var scatter2=new Vector2(Hash(g,3)-.5f,Hash(g,4)-.5f)*70*k;
                float spread=.55f*(1-u);
                var wobble=new Vector2(Sin(age*5+g),Cos(age*4.3f+g*1.7f))*6*k*(1-u);
                float ghosts=.3f*shown*(1-u)*weight;
                if (ghosts>.01f)
                {
                    Text(glyph,x+scatter2.X*spread,y+scatter2.Y*spread,size,Alpha(new Color(120,200,255,255),ghosts));
                    Text(glyph,x-scatter.X*.6f*spread,y-scatter.Y*.6f*spread,size,Alpha(new Color(200,140,255,255),ghosts*.8f));
                }
                Text(glyph,x+scatter.X*spread+wobble.X,y+scatter.Y*spread+wobble.Y,size,Alpha(Ivory,(.25f+.75f*u)*shown*weight));
            }
        }
    }

    // The constellation and the echo always preview exactly the same event.
    int TrackPreview()
    {
        if (Tracks.Count==0 || inputOff || spinning) return -1;
        float offset=Mouse.X-LogicalWidth/2;
        if (!scrubbing && (Abs(Mouse.Y-(LogicalHeight-78))>20 || Abs(offset)>TrackWidth/2+6)) return -1;
        return (int)Round(Math.Clamp(offset/TrackWidth+.5f,0,1)*(Tracks[starIndex].Events.Count-1));
    }

    void DrawTrack(float w,float h,int previewMoment)
    {
        float mid=w/2, y=h-78, left=mid-TrackWidth/2;
        Text("M I N D S I M",36,24,13,Bands[0]);
        Text(L("Nachklang","Afterglow"),34,40,38,Ivory);
        if (Tracks.Count == 0)
            Centered(L("Noch keine abgeschlossene Realität.","No completed realities yet."),mid,h*.81f-10,20,Ivory);
        else
            Text(L("Wähle einen Stern und folge seiner Spur.","Choose a star and follow its trail."),36,94,15,Gray);
        // Round controls like the web's: sound, pause/play, how it works, back.
        float rx = w - 48;
        if (RoundButton(rx, 46, Glyph.Close, L("Zurück zur Simulation", "Return to simulation"))) CloseMemory();
        rx -= 54;
        if (RoundButton(rx, 46, Glyph.Info, L("So funktioniert es", "How it works"))) guideOpen = true;
        rx -= 54;
        if (RoundButton(rx, 46, stillSky ? Glyph.Play : Glyph.Pause, stillSky ? L("Bewegung fortsetzen", "Resume motion") : L("Bewegung anhalten", "Pause motion"))) stillSky = !stillSky;
        rx -= 54;
        if (RoundButton(rx, 46, audio.Muted ? Glyph.Muted : Glyph.Sound, audio.Muted ? L("Klang einschalten", "Unmute") : L("Klang ausschalten", "Mute"))) ToggleSound();
        rx -= 54;
        if (RoundButton(rx,46,Glyph.Network,allEchoes
            ? L("Nur Verbindungen der Auswahl","Selected reality’s connections only")
            : L("Alle Verbindungen anzeigen","Show all connections"),active:Smooth(networkFade)))
            allEchoes=!allEchoes;
        if (Tracks.Count == 0) return;
        bool hoverTrack=previewMoment>=0;
        float dt=Min(.05f,Raylib.GetFrameTime());
        previewAlpha=Approach(previewAlpha,hoverTrack,dt/(hoverTrack?.39f:.44f));
        float lift = Ramp(previewAlpha/.78f)*29;
        if (RoundButton(left - 57, y - 58 - lift, Glyph.Previous, L("Vorige Realität", "Previous reality"), false)) SelectStar(starIndex-1);
        if (RoundButton(left + TrackWidth + 57, y - 58 - lift, Glyph.Next, L("Nächste Realität", "Next reality"), false)) SelectStar(starIndex+1);
        var life=Tracks[starIndex]; var color=starTints[starIndex];
        float X(int i) => left + TrackWidth*i/Max(1,life.Events.Count-1);
        // Both the title and the quote keep their own line breaks during a handover.
        void CaptionAt(int index,int moment,float weight,float age,float title,float count)
        {
            var track=Tracks[index];
            var e=track.Events[moment];
            string quote=L($"„{e.Text}“",$"“{e.Text}”");
            int size=TextWidth(quote,26)>TrackWidth ? 19 : 26;
            var lines=Wrap(quote,size,TrackWidth,3);
            if (title>0)
                Centered($"{track.Life.Reality}   ·   {track.Life.LifePath}",mid,y-116-lift,16,Alpha(track.IsThis ? Gold : Mix(starTints[index],Ivory,.48f),title));
            int glyph=0;
            for(int j=0;j<lines.Count;j++)
            {
                float row=y-60-lift+(j-lines.Count*.5f)*(size+4);
                MemoryQuote(lines[j],mid,row,size,weight,ref glyph,age);
            }
            string cycle=L($"Zyklus {e.Time} von {track.Life.SubjectiveTime}",$"Cycle {e.Time} of {track.Life.SubjectiveTime}");
            if (count>0) Centered(cycle,mid-151,y+32,15,Alpha(Gray,count));
        }
        float mix=Smooth(memoryMix);
        bool newStar=quoteStar>=0 && quoteStar!=shownStar;
        if (quoteStar>=0)
        {
            float fade=Smooth(quoteFade);
            CaptionAt(quoteStar,quoteMoment,fade,priorQuoteAge,newStar ? fade : 0,fade);
        }
        // The quote builds up by itself; the title fades in only with a new reality, the cycle count always.
        CaptionAt(shownStar,shownMoment,1,quoteAge,newStar ? Ramp(quoteAge/.6f) : 1,
            quoteStar>=0 ? Ramp(quoteAge/(newStar ? .6f : .3f)) : 1);
        if (hoverTrack)
        {
            pointerHand=true;
            previewShape=Picture(life.Alien,life.Events[previewMoment]);
            previewX=X(previewMoment);
            previewTint=Mix(color,Ivory,.43f);
        }
        // Keep the outgoing motif and its position, even on a shorter new track.
        if (previewAlpha>0 && previewShape!=null)
            preview.Draw(previewShape,new(previewX,y-38),previewTint,Ramp((previewAlpha-.16f)/.84f),dt);
        else if (previewShape!=null)
        {
            preview.Clear();
            previewShape=null;
        }
        void Ticks(int index,int moment,float opacity)
        {
            var track=Tracks[index];
            int count=track.Events.Count;
            float At(int i) => left+TrackWidth*i/Max(1,count-1);
            for (int j=0;j<count;j++)
            {
                float peak=track.Peak==j?14:2+9*(float)track.Events[j].Strength;
                var shade=track.Peak==j ? Bands[0] : starTints[index];
                float light=track.Peak==j ? 1 : MemoryLight(track.Events[j].Strength);
                float focus=j==moment?1:0;
                if (priorStar==shownStar) focus=float.Lerp(j==priorMoment?1:0,focus,mix);
                Line(new(At(j),y-peak),new(At(j),y+peak),2,Alpha(shade,opacity*float.Lerp(light,1,focus)));
                if (linkedTicks.TryGetValue((index,j),out var tick))
                {
                    float lit=Smooth(tick.Light);
                    var point=new Vector2(At(j),y+17);
                    if (lit>0) Glow(point,9,Bands[2],.54f*lit*opacity);
                    Dot(point,1.8f+.85f*lit,Alpha(Mix(Bands[2],Ivory,.76f*lit),opacity));
                }
            }
            float marker=index==shownStar ? left+TrackWidth*markAt : At(moment);
            Dot(new(marker,y),4,Alpha(Ivory,opacity));
            Ring(new(marker,y),8,1,Alpha(Ivory,opacity));
        }
        if (priorStar>=0 && priorStar!=shownStar) Ticks(priorStar,priorMoment,1-mix);
        Ticks(shownStar,shownMoment,StarWeight(shownStar));
        DrawTransport(mid-62,y+25,life);
    }

    void DrawTransport(float x,float y,MemoryStar life)
    {
        const float h=38, cell=42, peakWidth=184;
        var bar=new Rectangle(x,y,cell*3+peakWidth+10,h);
        Raylib.DrawRectangleRounded(bar,1,12,FadedUi(new Color(10,21,40,222)));
        Raylib.DrawRectangleRoundedLinesEx(bar,1,12,1,FadedUi(new Color(135,180,212,105)));

        bool Key(int slot,Glyph icon,string hint)
        {
            float left=x+5+cell*slot, width=slot==3 ? peakWidth : cell;
            var area=new Rectangle(left,y,width,h);
            uiAreasNew.Add(area);
            bool over=Raylib.CheckCollisionPointRec(Mouse,area);
            if(over) pointerHand=true;
            float hover=Hover(("transport",slot),over);
            float cx=left+width/2, cy=y+h/2;
            var tint=slot==3 ? Mix(Gold,Color.White,.78f*hover) : slot==1 ? Aqua : Mix(Ivory,Aqua,hover);
            if(slot==1)
                Raylib.DrawCircleV(new(cx,cy),15,FadedUi(Mix(Aqua,Ivory,hover*.55f)));
            else if (slot==3 && peakGlow>0)
                Raylib.DrawRectangleRounded(new Rectangle(left+2,y+4,width-4,h-8),1,10,
                    FadedUi(Alpha(tint,.13f*Smooth(peakGlow))));
            float titleWidth=slot==3 ? TextWidth(hint,14)+6 : 0;
            DrawGlyph(new(cx-titleWidth/2,cy),.78f,icon,FadedUi(slot==1 ? Ink : tint));
            if(slot==3) Text(hint,cx-titleWidth/2+13,cy-9,14,tint);
            else if(hover>0) Hint(cx,y,hint,hover);
            if(!Clicked(area)) return false;
            audio.Play(Sfx.Click);
            return true;
        }

        int last=life.Events.Count-1;
        if(Key(0,Glyph.First,L("Erster Moment","First memory"))) SeekMemory(0);
        if(Key(1,playingMemories ? Glyph.Pause : Glyph.Play,
            playingMemories ? L("Wiedergabe pausieren","Pause memories") : L("Erinnerungen abspielen","Play memories")))
        {
            if(!playingMemories && momentIndex==last) SeekMemory(0);
            playingMemories=last>0 && !playingMemories;
        }
        if(Key(2,Glyph.Last,L("Letzter Moment","Last memory"))) SeekMemory(last);
        if(Key(3,Glyph.Peak,L("Prägendster Moment","Strongest memory"))) SeekMemory(life.Peak);
    }
}
