using System.Numerics;
using Raylib_cs;
using static System.MathF;

namespace MindSim;

partial class View
{
    bool inMemory, stillSky, scrubbing, spinning, guideOpen;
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

    void OpenMemory()
    {
        inMemory = true; guideOpen = false; guideFade = 0;
        pressOnUi = draggingCamera = spinning = scrubbing = false;
        if (Tracks.Count > 0) SelectStar(0);
    }

    void SelectStar(int index)
    {
        starIndex = (index + Tracks.Count) % Tracks.Count;
        SeekMemory(Tracks[starIndex].Peak);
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
            spinning = !scrubbing && Mouse.Y > 78 && (Tracks.Count == 0 || Mouse.Y < y-96)
                && !uiAreas.Any(f => Raylib.CheckCollisionPointRec(Mouse, f));
        }
        if (scrubbing)
        {
            playingMemories = false;
            int end = Tracks[starIndex].Events.Count-1;
            momentIndex = (int)Round(Math.Clamp((Mouse.X-x)/TrackWidth, 0, 1)*end);
        }
        if (spinning && Raylib.IsMouseButtonDown(MouseButton.Left))
        {
            var d = Raylib.GetMouseDelta();
            spin += d.X*.005f;
            inclination = Math.Clamp(inclination + d.Y*.0005f, .32f, .51f);
        }
        if (Raylib.IsMouseButtonReleased(MouseButton.Left))
        {
            if (scrubbing) Recall();
            else if (spinning && Vector2.Distance(Mouse, pressStart) < 6)
            {
                int hit = NearStar();
                if (hit >= 0) SelectStar(hit);
            }
            spinning = scrubbing = false;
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
            DrawMemoryOrbits(LogicalWidth, LogicalHeight);
            DrawTrack(LogicalWidth, LogicalHeight);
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
            L("Hier leuchten die letzten abgeschlossenen Realitäten dieser Sitzung, bis zu 24.", "Here you see up to 24 recently completed realities from this session."),
            L("Wähle einen Stern oder wechsle mit den Pfeilknöpfen die Realität. Ziehe am Himmel, um ihn zu drehen.", "Choose a star or use the arrow buttons to change realities. Drag the sky to turn it."),
            L("Ziehe über die Spur oder starte unten die Wiedergabe. Hohe Striche stehen für tiefe Eindrücke. Der goldene Stern führt zum prägendsten Moment.", "Drag along the track or press play below it. Taller marks show stronger impressions. The gold star takes you to the strongest memory."),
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

    void DrawMemoryOrbits(float w, float h)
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
            DrawMemoryThread(center);
            DrawRecollection(center,unit);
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
            if(i==starIndex || i==hover) Ring(p,17,1.2f,i==starIndex?Ivory:tint);
            if(i==starIndex) for(int j=0;j<36;j++)
                Dot(p+22*new Vector2(Cos(j*Tau/36),Sin(j*Tau/36)),.85f,Alpha(tint,.85f));
        }
        if(hover>=0)
        {
            pointerHand=true;
            Centered(Tracks[hover].Life.LifePath,Math.Clamp(starPoints[hover].X,135,w-135),starPoints[hover].Y-48,15,Ivory);
        }
    }

    // The same shape as the living gesture, now sketched in loose stardust.
    void DrawRecollection(Vector2 center, float unit)
    {
        float age = stillSky || scrubbing ? 1 : echoAge;
        if (age >= 4.8f) return;
        var life = Tracks[starIndex];
        var e = life.Events[momentIndex];
        var shape = Picture(life.Alien,e);
        var star = starPoints[starIndex];
        float scale = Math.Clamp(unit*.078f,2.1f,4.4f);
        float side = star.Y < center.Y ? -1 : 1;
        var origin = new Vector2(star.X,star.Y + side*(25+10*scale));
        if (origin.Y < 112+9*scale || origin.Y > LogicalHeight-215-9*scale)
            origin = star + new Vector2((star.X < center.X ? 1 : -1)*(26+11*scale),0);
        float rise = Smooth(Min(1,age/.78f)), fade = Smooth(Math.Clamp((age-2.6f)/2.2f,0,1));
        var color = Mix(starTints[starIndex],Ivory,.47f);
        int k = 0;
        foreach (var path in shape.Paths)
        {
            Vector2 previous = default;
            for (int j=0;j<path.Length;j+=2,k++)
            {
                var point = origin + scale*new Vector2(path[j],-path[j+1]);
                var dust = new Vector2(Cos(k*2.4f),Sin(k*2.4f)) * scale * (3+9*Hash(k,7));
                var p = Vector2.Lerp(star,point,rise) + dust*(rise*(1-rise)+fade);
                float alpha = rise*(1-fade);
                if (j>0) Line(previous,p,1,Alpha(color,.57f*alpha*(1-fade)));
                Dot(p,1.35f,Alpha(color,alpha));
                Glow(p,6,color,.45f*alpha);
                previous=p;
            }
        }
    }

    void DrawMemoryThread(Vector2 center)
    {
        var life=Tracks[starIndex];
        var color=starTints[starIndex];
        var gold=Bands[0];
        Vector2 PathAt(float u) => center + Vector2.Transform(starPoints[starIndex]-center,Matrix3x2.CreateRotation((u-1)*.74f))*Pow(u,.82f);
        float head = 1-Smooth(Min(1,echoAge/2));
        var last=center;
        for(int j=1;j<=96;j++)
        {
            float u=j/96f;
            var p=PathAt(u);
            Line(last,p,1.3f,Alpha(Mix(gold,color,u),.37f+.54f*Exp(-Pow((u-head)*14,2))));
            last=p;
        }
        for(int j=0;j<life.Events.Count;j++)
        {
            var e=life.Events[j];
            Dot(PathAt(1-(j+.5f)/life.Events.Count),j==momentIndex?3:.6f+(float)e.Strength,Alpha(Mix(color,gold,(float)e.Strength),.85f));
        }
        if(head>0) { Glow(PathAt(head),17,color,.88f); Dot(PathAt(head),3,Ivory); }
    }

    void DrawTrack(float w,float h)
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
        if (Tracks.Count == 0) return;
        if (RoundButton(left - 57, y - 58, Glyph.Previous, L("Vorige Realität", "Previous reality"), false)) SelectStar(starIndex-1);
        if (RoundButton(left + TrackWidth + 57, y - 58, Glyph.Next, L("Nächste Realität", "Next reality"), false)) SelectStar(starIndex+1);
        var life=Tracks[starIndex]; var color=starTints[starIndex];
        Centered($"{life.Life.Reality}   ·   {life.Life.LifePath}",mid,y-116,16,Mix(color,Ivory,.48f));
        var e=life.Events[momentIndex];
        string quote=L($"„{e.Text}“",$"“{e.Text}”");
        int size=TextWidth(quote,26)>TrackWidth ? 19 : 26;
        var lines=Wrap(quote,size,TrackWidth,3);
        for(int j=0;j<lines.Count;j++) Centered(lines[j],mid,y-60+(j-lines.Count*.5f)*(size+4),size,Ivory);
        float X(int i) => left + TrackWidth*i/Max(1,life.Events.Count-1);
        if (Abs(Mouse.Y-y)<19 && Abs(Mouse.X-mid)<TrackWidth/2+6) pointerHand=true;
        for(int j=0;j<life.Events.Count;j++)
        {
            float peak=life.Peak==j?14:2+9*(float)life.Events[j].Strength;
            var shade=life.Peak==j?Bands[0]:Alpha(color,j==momentIndex?1:.6f);
            Line(new(X(j),y-peak),new(X(j),y+peak),2,shade);
        }
        Dot(new(X(momentIndex),y),4,Ivory);
        Ring(new(X(momentIndex),y),8,1,Ivory);
        string cycle=L($"Zyklus {e.Time} von {life.Life.SubjectiveTime}",$"Cycle {e.Time} of {life.Life.SubjectiveTime}");
        Centered(cycle,mid-151,y+32,15,Gray);
        DrawTransport(mid-62,y+25,life);
    }

    void DrawTransport(float x,float y,MemoryStar life)
    {
        const float h=38, cell=42, peakWidth=184;
        var bar=new Rectangle(x,y,cell*3+peakWidth+10,h);
        Raylib.DrawRectangleRounded(bar,1,12,FadedUi(new Color(10,21,40,222)));
        Raylib.DrawRectangleRoundedLinesEx(bar,1,12,1,FadedUi(new Color(135,180,212,105)));

        bool Key(int slot,Glyph icon,string hint,bool current=false)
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
            else if (current)
                Raylib.DrawRectangleRounded(new Rectangle(left+2,y+4,width-4,h-8),1,10,
                    FadedUi(Alpha(tint,.13f)));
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
        if(Key(3,Glyph.Peak,L("Prägendster Moment","Strongest memory"),momentIndex==life.Peak)) SeekMemory(life.Peak);
    }
}
