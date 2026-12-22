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
    List<int>? playbackStory; // Kept during a pause, cleared on manual navigation.
    bool PlayingTimeline => playingMemories && playbackStory==null;

    void StopMemories()
    {
        playingMemories=false;
        playbackStory=null;
    }

    void ToggleStory(List<int> parts)
    {
        if (playbackStory==parts)
        {
            playingMemories=!playingMemories;
            return;
        }
        SeekMemory(parts[0]);
        playbackStory=parts;
        playingMemories=true;
    }

    void ToggleTimeline(int last)
    {
        bool start=!PlayingTimeline && last>0;
        if (playbackStory!=null) memoryElapsed=0;
        StopMemories();
        if (start && momentIndex==last) SeekMemory(0);
        playingMemories=start;
    }

    // Reading the timeline and rotating the sky have independent pause controls.
    void AdvanceMemories(float dt)
    {
        if (!playingMemories || !inMemory || guideOpen || guideFade > 0 || scrubbing || Tracks.Count == 0) return;
        var life = Tracks[starIndex];
        memoryElapsed += dt;
        float duration = Math.Clamp(life.Events[momentIndex].Text.ToString().Length * .068f, 4.8f, 9);
        if (memoryElapsed < duration) return;
        if (playbackStory is { } parts)
        {
            int i=parts.IndexOf(momentIndex);
            if (i<0 || i+1>=parts.Count) { StopMemories(); return; }
            momentIndex=parts[i+1];
            if (momentIndex==parts[^1]) StopMemories();
        }
        else
        {
            if (momentIndex+1>=life.Events.Count) { StopMemories(); return; }
            momentIndex++;
            if (momentIndex==life.Events.Count-1) StopMemories();
        }
        Recall();
    }

    void SeekMemory(int index)
    {
        StopMemories();
        momentIndex = index;
        Recall();
    }
    List<MemoryStar> Tracks => mind.Archive;
    readonly Vector2[] starPoints = new Vector2[Mind.AfterglowLives];
    readonly Color[] starTints = new Color[Mind.AfterglowLives];
    static readonly Color[] Bands = { new(255,195,131,255), new(141,185,255,255), new(116,227,223,255) };
    static readonly float[] Radii = { 4.4f, 7.25f, 10.25f };
    // The places on the three orbits, from the inside out: together Mind.AfterglowLives, and about equally far apart
    // on every orbit. The newest life stands innermost, the childhood memories at the end of the outer orbit.
    static readonly int[] Places = { 9, 15, 21 };
    static readonly float[] FirstPlace = { .2f, .39f, .14f };
    static int Band(int i) => i < Places[0] ? 0 : i < Places[0]+Places[1] ? 1 : 2;
    static float StarAngle(int i)
    {
        int k = Band(i);
        for (int j = 0; j < k; j++) i -= Places[j];
        return FirstPlace[k] + Tau*i/Places[k];
    }
    static readonly Color Cradle = new(255,204,214,255);
    static string ChildhoodMemory => L("Kindheitserinnerung","Childhood memory");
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
    readonly float[] starHover = new float[Mind.AfterglowLives];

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
        pressedStory=null;
        storyButtonFade=0;
        networkFade=allEchoes ? 1 : 0;
        IndexEchoes();
        storyArcs = Tracks.Select(track => {
            var arcs = new List<StoryArc>();
            for (int end=0; end<track.Events.Count; end++)
            {
                int start=track.Events[end].StoryStart;
                if (start<0 || start>=end) continue;
                // Stories never overlap. Adjacent arcs share one list of actual moments.
                var previous=arcs.Count>0 && arcs[^1].End==start ? arcs[^1] : null;
                if (previous!=null) previous.Continues=true;
                var arc=new StoryArc(start,end,previous?.Parts);
                arc.Parts.Add(end);
                arcs.Add(arc);
            }
            return arcs;
        }).ToArray();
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

    void CloseMemory() { StopMemories(); inMemory = false; guideOpen = false; pressOnUi = spinning = scrubbing = false; }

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
            pressedStory = StoryAt(Mouse);
            if (pressedStory!=null) StopMemories();
            scrubbing = pressedStory==null && Tracks.Count > 0 && Raylib.CheckCollisionPointRec(Mouse, new Rectangle(x-6, y-18, TrackWidth+12, 38));
            scrubTarget = -1;
            draggedSky = false;
            spinning = !scrubbing && Mouse.Y > 78 && (Tracks.Count == 0 || Mouse.Y < y-96)
                && !uiAreas.Any(f => Raylib.CheckCollisionPointRec(Mouse, f));
        }
        if (pressedStory!=null && Vector2.DistanceSquared(Mouse,pressStart)>=36)
            pressedStory=null;
        if (scrubbing)
        {
            // While sliding, only the marker and the small preview follow at once. The text changes when the
            // mouse rests for a moment (or lets go), so quick slides never pile up letters.
            StopMemories();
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
            if (pressedStory is { } story && StoryAt(Mouse)==story)
                SeekMemory(story.Target(momentIndex));
            else if (scrubbing && scrubTarget >= 0) { momentIndex = scrubTarget; Recall(); }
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
            pressedStory=null;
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
            L($"Die letzten {Mind.AfterglowLives-Mind.ChildhoodLives} abgeschlossenen Leben erscheinen als Sterne, dazu die {Mind.ChildhoodLives} allerersten: Diese Kindheitserinnerungen liegen in einer kleinen Wiege und bleiben für immer. Eine goldene Umlaufbahn kennzeichnet deine eigenen Leben. Ziehe am Himmel, um ihn zu drehen.",
              $"Stars show the last {Mind.AfterglowLives-Mind.ChildhoodLives} completed lives and the very first {Mind.ChildhoodLives}: these childhood memories lie in a small cradle and stay for good. A gold orbit marks each of your own lives. Drag the sky to turn it."),
            L("Ziehe über die Spur oder starte die Wiedergabe. Helle Striche zeigen intensive Momente, Gold den prägendsten. Lila Bögen verbinden die Teile einer Geschichte. Tippe auf einen Bogen zum Springen oder auf die lila Play-Taste für die ganze Geschichte.", "Drag along the track or press play. Brighter marks show stronger moments. Gold marks the strongest. Lilac arcs link parts of a story. Tap an arc to jump between parts or the lilac play button to watch the whole story."),
            L("Türkise Bögen führen zu anderen Leben. Der aktuelle Bogen leuchtet auf. Tippe darauf, um ihm zu folgen. Das Netzsymbol zeigt alle Verbindungen oder nur die des gewählten Sterns.", "Teal arcs lead to other lives. The current arc lights up. Tap it to follow it. The network button shows all connections or just those of the selected star."),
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
            if (Tracks[i].Childhood) DrawCradle(p);
            starHover[i]=Approach(starHover[i],i==hover,Min(.06f,Raylib.GetFrameTime())/.22f);
            float focus=StarWeight(i), over=Smooth(starHover[i]);
            if (focus+over>0) Ring(p,15+2*Max(over,focus),1.2f,Alpha(Mix(tint,Ivory,focus),Max(over,focus)));
            if(focus>0) for(int j=0;j<36;j++)
                Dot(p+22*new Vector2(Cos(j*Tau/36),Sin(j*Tau/36)),.85f,Alpha(tint,.85f*focus));
            if(over>0) Centered(Tracks[i].Life.LifePath,Math.Clamp(p.X,135,w-135),p.Y-48,15,Alpha(Ivory,over));
            if(over>0 && Tracks[i].Childhood) Centered(ChildhoodMemory,Math.Clamp(p.X,135,w-135),p.Y-66,12,Alpha(Cradle,over));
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

    // A childhood memory lies in a small cradle: a pale crescent below the star, thin at its ends.
    void DrawCradle(Vector2 p)
    {
        Vector2 At(float u)
        {
            float a=PI*(.13f+.74f*u);
            return p+13*new Vector2(Cos(a),Sin(a));
        }
        var previous=At(0);
        for (int k=1;k<=18;k++)
        {
            var next=At(k/18f);
            float body=Sin(PI*(k-.5f)/18);
            Line(previous,next,.8f+1.7f*body,Alpha(Cradle,.5f+.45f*body));
            previous=next;
        }
    }

    // The same shape as the living gesture, now sketched in loose stardust.
    void DrawRecollection(Vector2 center, float unit, int index, int moment, float age, float weight)
    {
        if (age >= 4.8f) return;
        var life = Tracks[index];
        var e = life.Events[moment];
        var shape = Picture(life.Alien,e,life.Signs);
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

    // Above the ticks, leaving the space below for quantum echoes.
    sealed class StoryArc(int start, int end, List<int>? parts=null)
    {
        public readonly int Start=start, End=end;
        public readonly List<int> Parts=parts ?? [start];
        public bool Continues;
        public float Light;
        public bool Touches(int i) => i==Start || i==End;
        public int Target(int current) => current==Start ? End : Start;
    }
    List<StoryArc>[] storyArcs = [];
    StoryArc? pressedStory, hoveredStory;

    // Reserve the centre of the timeline for scrubbing. In the small gap
    // between adjacent arcs the nearest endpoint wins.
    StoryArc? StoryAt(Vector2 p)
    {
        float above=LogicalHeight-78-p.Y;
        if (Tracks.Count==0 || above<11 || above>32) return null;
        float offset=p.X-(LogicalWidth-TrackWidth)/2;
        float step=TrackWidth/Max(1,Tracks[starIndex].Events.Count-1);
        StoryArc? closest=null;
        float best=5;
        foreach (var arc in storyArcs[starIndex])
        {
            float distance=Abs(offset-Math.Clamp(offset,step*arc.Start,step*arc.End));
            if (distance<best) { best=distance; closest=arc; }
        }
        return closest;
    }

    void DrawStoryArc(StoryArc arc,float x0,float x1,float y,float opacity)
    {
        float focus=Smooth(arc.Light);
        var lilac=new Color(194,168,255,255);
        var ink=Mix(lilac,Ivory,.74f*focus);
        var line=Alpha(ink,opacity*(.48f+.43f*focus));
        float rise=Math.Clamp((x1-x0)*.22f,3,8);
        var a=new Vector2(x0,y);
        var last=a;
        int steps=Math.Clamp((int)((x1-x0)/3),8,24);
        for (int k=1;k<=steps;k++)
        {
            float t=(float)k/steps;
            var point=new Vector2(float.Lerp(x0,x1,t),y-4*rise*t*(1-t));
            Line(last,point,1+.3f*focus,line);
            last=point;
        }
        void Endpoint(Vector2 p)
        {
            if (focus>0) Glow(p,9,lilac,.58f*focus*opacity);
            Dot(p,1.4f+.75f*focus,Alpha(ink,opacity*(.78f+.22f*focus)));
        }
        // Draw the shared moment once. The diamond is the join, never an extra target.
        if (arc.Start==arc.Parts[0]) Endpoint(a);
        else
        {
            float side=3.3f+focus;
            if (focus>0) Glow(a,10,lilac,.48f*focus*opacity);
            Raylib.DrawRectanglePro(new Rectangle(a.X,a.Y,side,side),new Vector2(side/2),45,
                FadedUi(Alpha(ink,opacity*(.9f+.1f*focus))));
        }
        if (!arc.Continues) Endpoint(last);
    }

    // The constellation, story and echo always preview exactly the same event.
    int TrackPreview()
    {
        hoveredStory=null;
        if (Tracks.Count==0 || inputOff || spinning) return -1;
        if (!scrubbing && StoryAt(Mouse) is { } arc)
        {
            hoveredStory=arc;
            return arc.Target(momentIndex);
        }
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
            ToggleNetwork();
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
                Centered((track.Childhood ? ChildhoodMemory+"   ·   " : "")+$"{track.Life.Reality}   ·   {track.Life.LifePath}",mid,y-116-lift,16,Alpha(track.IsThis ? Gold : Mix(starTints[index],Ivory,.48f),title));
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
            previewShape=Picture(life.Alien,life.Events[previewMoment],life.Signs);
            previewX=X(previewMoment);
            previewTint=Mix(color,Ivory,.43f);
        }
        // Keep the outgoing motif and its position, even on a shorter new track.
        if (previewAlpha>0 && previewShape!=null)
            preview.Draw(previewShape,new(previewX,y-44),previewTint,Ramp((previewAlpha-.16f)/.84f),dt);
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
            foreach (var arc in storyArcs[index])
            {
                int preview=index==starIndex ? previewMoment : -1;
                bool lit=hoveredStory?.Parts==arc.Parts ? arc==hoveredStory
                    : arc.Touches(moment) || arc.Touches(preview);
                float goal=lit ? 1 : arc.Parts.Contains(moment) || arc.Parts.Contains(preview) ? .56f : 0;
                arc.Light+=Math.Clamp(goal-arc.Light,-dt/.44f,dt/.28f);
                DrawStoryArc(arc,At(arc.Start),At(arc.End),y-16,opacity);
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
        if(Key(1,PlayingTimeline ? Glyph.Pause : Glyph.Play,
            PlayingTimeline ? L("Wiedergabe pausieren","Pause memories") : L("Erinnerungen abspielen","Play memories")))
            ToggleTimeline(last);
        if(Key(2,Glyph.Last,L("Letzter Moment","Last memory"))) SeekMemory(last);
        if(Key(3,Glyph.Peak,L("Prägendster Moment","Strongest memory"))) SeekMemory(life.Peak);
        DrawStoryButton(bar.X+bar.Width+8,y,h);
    }

    float storyButtonFade, storyButtonActive;
    int storyButtonCount, storyButtonPart;

    void DrawStoryButton(float x,float y,float h)
    {
        List<int>? parts=null;
        foreach (var arc in storyArcs[starIndex])
            if (arc.Touches(momentIndex)) { parts=arc.Parts; break; }
        float dt=Min(.05f,Raylib.GetFrameTime());
        bool active=playingMemories && playbackStory!=null;
        storyButtonFade=settled ? (parts!=null ? 1 : 0) : Approach(storyButtonFade,parts!=null,dt/.28f);
        storyButtonActive=Approach(storyButtonActive,active,dt/.24f);
        float fade=Smooth(storyButtonFade);
        if (fade<=0) return;
        if (parts!=null)
        {
            storyButtonCount=parts.Count;
            storyButtonPart=parts.IndexOf(momentIndex);
        }
        // Keep the main controls fixed while the story key fades in or out.
        var area=new Rectangle(x,y,64,h);
        bool over=parts!=null && Raylib.CheckCollisionPointRec(Mouse,area);
        if (parts!=null) uiAreasNew.Add(area);
        if (over) pointerHand=true;
        float hover=Hover(("transport",4),over);
        var lilac=new Color(202,180,255,255);
        var ink=Mix(lilac,Ivory,hover*.8f);
        Color Tint(Color c,float a=1) => FadedUi(Alpha(c,fade*a));
        float energy=Smooth(storyButtonActive);
        Raylib.DrawRectangleRounded(area,1,12,Tint(Mix(new Color(24,22,49,255),new Color(65,49,97,255),.65f*energy+.35f*hover),.94f));
        Raylib.DrawRectangleRoundedLinesEx(area,1,12,1,Tint(ink,.4f+.32f*hover+.22f*energy));
        float cy=y+h/2;
        DrawGlyph(new(x+17,cy),.78f,active ? Glyph.Pause : Glyph.Play,Tint(ink));
        for (int i=0;i<storyButtonCount;i++)
        {
            var p=new Vector2(x+42+(i-(storyButtonCount-1)*.5f)*7,cy);
            bool current=i==storyButtonPart;
            if (current) Glow(p,7,lilac,.48f*fade);
            Raylib.DrawCircleV(p,current ? 2.25f : 1.55f,Tint(current ? Ivory : lilac,current ? 1 : .58f));
        }
        if (parts==null) return;
        if (hover>0) Hint(x+32,y,active ? L("Geschichte pausieren","Pause story")
            : playbackStory!=null ? L("Geschichte fortsetzen","Resume story")
            : L("Geschichte abspielen","Play story"),hover*fade);
        if (Clicked(area))
        {
            audio.Play(Sfx.Click);
            ToggleStory(parts);
        }
    }
}
