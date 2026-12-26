using System.Numerics;
using Raylib_cs;
using static System.MathF;

namespace MindSim;

partial class View
{
    // Three close passes, a return along a life thread and a wide orbit.
    const float VisitLength = 11, Homeward = 3*VisitLength, TourLength = 78;
    bool tourEnabled = true, manualTour;
    float idle, tourTime, initialZoom, initialPitch, initialYaw, turn;
    int visit;
    Vector3 initialTarget;
    Bubble? visitor;
    int visitBall = -1;   // a visit to one of the minds in the distance instead of a reality
    readonly HashSet<Bubble> visited = new();
    // Every round is a little different: direction, height, closeness, which visit goes to a mind in the
    // distance, how far out the wide orbit goes and how far it turns.
    float roundSpin = 1, roundLift, roundNear = 1, roundWide = 390, roundTurn = 2.2f;
    int roundMindVisit = -1;

    void NewRound()
    {
        roundSpin = r.Next(2) == 0 ? 1 : -1;
        roundLift = Rnd(-.12f, .12f);
        roundNear = Rnd(.85f, 1.2f);
        // While an expanse is new, the round goes all the way out, to fly to it from there (see TourFar.cs).
        roundWide = r.NextDouble() < .7 || book.Arisen.Any(FarNew) ? 390 : Rnd(120, 170);
        roundFar = r.NextDouble() < .35;
        farDone = false;
        roundTurn = Rnd(1.6f, 2.6f) * (r.Next(2) == 0 ? 1 : -1);
        roundMindVisit = r.NextDouble() < .65 ? 1 + r.Next(2) : -1;
    }

    /// <summary>Where the current visit goes: a reality or a mind in the distance.</summary>
    Vector3? VisitPoint()
    {
        if (visitBall > 0) return BallPos(visitBall);
        if (visitor is not { Returning: true } b) return visitor?.Position;
        if (b.Bluescreen) return Vector3.Lerp(b.Position,wobble[0],Ramp((b.ReturnT-.65f)/.35f));
        var arc = ReturnPath(b);
        return arc.At(arc.Head);
    }

    // Only favour gestures still eligible when the seven-second approach ends.
    static Moment? VisitMemory(Bubble b, float lead)
    {
        var life = b.Reality;
        if (b.Returning || life.State != State.Awake || b.FigureAge+lead < 12) return null;
        for (int j=life.Moments.Count-1; j>=Max(0,life.Moments.Count-3); j--)
            if (life.Moments[j].Strength >= .73) return life.Moments[j];
        return null;
    }
    bool Touring => tourTime > 0 || farSight != null;
    Bubble? ListeningTo => Touring ? visitor : focusBubble;
    float HomeProgress => (tourTime-Homeward)/9;

    // The tour starts at once and leaves the panels as they are.
    void StartTour()
    {
        // Out in the infinity it is a round over the sights there (see TourFar.cs).
        if (!Touring && Remote >= FarOut) { StartSights(); return; }
        idle = 14;
        manualTour = true;
    }

    void InterruptTour()
    {
        if (Touring)
        {
            zoomTarget = distance;
            zoomSpeed = yawSpeed = pitchSpeed = 0;
            targetSpeed = Vector3.Zero;
            // The camera stays with what the tour was just visiting: a reality, a mind in the distance or an expanse.
            bool visiting = tourTime < Homeward + 4 && farSight == null;
            focusBubble = visiting && visitor is { Returning: false } ? visitor : null;
            focusBall = visiting && visitBall > 0 ? visitBall : null;
            focusFar = farSight != null && farSight.Kind != "spiral" && farTime < farApproach + farStay ? farSight.At : null;
            // An expanse the flight did not reach in time is still new for the next tour.
            if (farVisit is { Seen: false } unborn && !expanseBorn.ContainsKey(unborn)) farShown.Remove(unborn);
            visited.Clear();
        }
        idle = tourTime = 0;
        farSight = null; farRound = null;
        visitor = null;
        visitBall = -1;
        manualTour = false;
    }

    void BeginVisit(int index, Vector3? from = null)
    {
        // The next visit starts exactly where the last one's goals are; the zoom keeps its speed, so nothing jolts.
        initialTarget = from ?? camera.Target;
        visit = index;
        initialZoom = from != null ? zoomTarget : distance;
        initialPitch = pitchGoal;
        initialYaw = yawGoal;
        yawSpeed = pitchSpeed = 0;
        if (from == null) zoomSpeed = 0;
        zoomByHand = false;
        // Prefer a dream, an awake scene, then a different life across the system.
        float Score(Bubble b) => index switch {
            0 => b.Sleep + b.DreamLight,
            1 => 1-b.Sleep + (VisitMemory(b,7) != null ? 1 : 0) + (b.Reality.Premonition != null ? 1 : 0),
            _ => Vector3.Distance(b.Position, initialTarget)
        };
        if (index == 0) NewRound();
        // Now and then a visit goes to one of the minds in the distance that have already arrived.
        var minds = Enumerable.Range(1, Math.Max(0, ballPlace.Length - 1)).Where(i => ballArrival[i] >= 1 && community.Balls[i].Present).ToList();
        visitBall = index == roundMindVisit && minds.Count > 0 ? minds[r.Next(minds.Count)] : -1;
        if (visitBall > 0) visitor = null;
        else
        {
            var options = bubbles.Values.Where(b => !b.Returning && b.Size>.8f)
                .OrderBy(b => b == visitor).ThenBy(b => visited.Contains(b)).ThenByDescending(Score);
            visitor = options.FirstOrDefault();
            if (visitor != null) visited.Add(visitor);
        }
        // Approach from outside the orbit so the core rarely hides the destination.
        var point = VisitPoint();
        float delta = point is not Vector3 p ? .85f : Atan2(p.X,p.Z)-initialYaw;
        turn = Math.Clamp(Atan2(Sin(delta),Cos(delta)),-2.4f,2.4f);
    }

    void UpdateTour(float dt)
    {
        // A running tour ends only by the user's own hand on the scene (press, drag, wheel) or the tour button.
        // Panels, pause, the Auto switch or a reality picked in a panel leave it running.
        if (!IntroDone || draggingCamera)
        {
            InterruptTour();
            return;
        }
        // While the theses or the proof cover the scene, the tour waits and goes on afterwards.
        if (proof || theses) return;
        // The automatic start waits for hidden panels, a running sky and Auto switched on.
        if (!Touring && !manualTour && (!cleanView || !tourEnabled || paused))
        {
            idle = 0;
            return;
        }
        idle += dt;
        if (idle < 14 || dt <= 0) return;
        if (farSight != null && UpdateFar(dt)) return;
        // From out in the infinity the tour flies straight to an expanse that is new.
        if (!Touring && distance >= FarOut && NextFar(false) is { } fresh) { BeginFar(fresh); return; }
        if (!Touring || tourTime >= TourLength)
        {
            // A new round continues from where the last one looks, without a jolt.
            Vector3? from = Touring ? TourTarget() : null;
            tourTime = 0;
            visited.Clear();
            BeginVisit(0, from);
        }
        tourTime += dt;
        // On its wide orbit it does the same, and now and then it visits one that has been there for long.
        if (!farDone && roundWide >= 300 && tourTime >= 57 && tourTime < 63 && NextFar(roundFar) is { } far)
        {
            farDone = true;
            BeginFar(far);
            return;
        }
        if (visit < 2 && tourTime >= (visit+1)*VisitLength) BeginVisit(visit+1, TourTarget());
        float local = tourTime-visit*VisitLength;
        if (visitor is { Returning: true } gone && gone.ReturnT >= 1) visitor = null;
        if (visit == 1 && local >= 7 && local-dt < 7 && visitor is { } b && VisitMemory(b,0) is { } moment)
        {
            b.Figure = Picture(b.Reality,moment).Points;
            b.FigureAge = 0;
            b.FigureFade = 1;
        }
        float sweep = Ramp(local/7);
        float orbit = Ramp((local-3)/8);
        // The turn may go either way; the height stays as designed, so the pitch never runs into its limit.
        float side = visit == 1 ? -1 : 1, direction = side * roundSpin;
        float home = Ramp(HomeProgress), wide = Ramp((tourTime-42)/15), back = Ramp((tourTime-64)/14);
        float near = visitBall > 0 ? 12 * roundNear : visitor == null ? 26 : (visit == 0 ? 10 : visit == 1 ? 8.6f : 11.5f) * roundNear;
        if (visitor is { Returning: true } returning) near = float.Lerp(near,26,Ramp((returning.ReturnT-.4f)/.6f));
        float zoom = float.Lerp(Log(initialZoom),Log(near),sweep);
        if (initialZoom < 22) zoom += .81f*Sin(PI*sweep);
        zoom = float.Lerp(zoom,Log(31),home);
        zoom = float.Lerp(zoom,Log(roundWide),wide);
        zoomTarget = Exp(float.Lerp(zoom,Log(32),back));
        yawGoal = initialYaw + turn*sweep + direction*1.04f*orbit + .8f*home + roundTurn*Ramp((tourTime-40)/34);
        pitchGoal = float.Lerp(initialPitch,(visit==1 ? -.32f : .38f) + roundLift,sweep)
            + side*.32f*Sin(PI*sweep) - .24f*side*orbit + .22f*home + .62f*wide - .67f*back;
    }

    Vector3 TourTarget()
    {
        if (farSight != null) return FarTarget();
        float u = Ramp((tourTime-visit*VisitLength)/7);
        var point = VisitPoint() ?? Vector3.Zero;
        var target = Vector3.Lerp(initialTarget,point,u);
        // Lift the path over the Mind between close-ups.
        target.Y += (visit == 1 ? 4 : -2)*Sin(PI*u);
        return target*(1-Ramp(HomeProgress));
    }

    const float TourBarWidth = 428;
    float autoKnob = 1;
    double lastActivity;   // when the mouse last moved or clicked (for the faint bar while the panels are hidden)

    void CleanControls()
    {
        float x = LogicalWidth - 14 - TourBarWidth, y = 14, cy = y+24;
        var bar = new Rectangle(x,y,TourBarWidth,48);
        Raylib.DrawRectangleRounded(bar,1,14,FadedUi(new Color(8,18,36,240)));
        Raylib.DrawRectangleRoundedLinesEx(bar,1,14,1,FadedUi(new Color(89,133,164,154)));

        bool Action(int index, float offset, float width, string label)
        {
            var area = new Rectangle(x+offset,y+5,width,38);
            uiAreasNew.Add(area);
            bool over = Raylib.CheckCollisionPointRec(Mouse,area);
            if (over) pointerHand = true;
            bool down = over && UiPress && Raylib.IsMouseButtonDown(MouseButton.Left) &&
                Raylib.CheckCollisionPointRec(pressStart,area);
            float hover = Hover(("tour",index),over);
            var accent = index==0 && Touring ? Gold : Aqua;
            float amount = (index==0 ? .11f : 0) + (down ? .19f : hover*.09f);
            Raylib.DrawRectangleRounded(area,1,12,FadedUi(Alpha(accent,amount)));
            float tw = TextWidth(label,14);
            float center = area.X+width/2;
            float left = center-(tw+(index==0 ? 34 : index==1 ? 39 : 27))/2;
            var text = Mix(index==0 ? accent : Ivory,Color.White,hover);
            if (index==0)
            {
                var ink = FadedUi(Ink);
                float cx = left+13;
                Raylib.DrawCircleV(new(cx,cy),12,FadedUi(accent));
                if (Touring) Raylib.DrawRectangleRounded(new Rectangle(cx-4,cy-4,8,8),.4f,5,ink);
                else Raylib.DrawTriangle(new(cx-3,cy-5),new(cx-3,cy+5),new(cx+5,cy),ink);
                left+=34;
            }
            else if (index==1)
            {
                autoKnob = Approach(autoKnob,tourEnabled,Raylib.GetFrameTime()/.2f);
                float u = Smooth(autoKnob), start=left+tw+9;
                Raylib.DrawRectangleRounded(new Rectangle(start,cy-8,30,16),1,10,FadedUi(Mix(Frame,Aqua,u)));
                Raylib.DrawCircleV(new(start+8+14*u,cy),5.5f,FadedUi(Mix(Ivory,Ink,u)));
            }
            else
            {
                DrawGlyph(new(left+9,cy),.86f,Glyph.Eye,FadedUi(Mix(Aqua,Ivory,hover)));
                left+=27;
            }
            Text(label,left,cy-9,14,text);
            if (!Clicked(area)) return false;
            audio.Play(Sfx.Click);
            return true;
        }

        string title = Touring ? L("Kamerafahrt stoppen","Stop camera tour") : L("Kamerafahrt starten","Start camera tour");
        if (Action(0,5,190,title))
        {
            if (Touring) InterruptTour();
            else StartTour();
        }
        if (Action(1,199,102,"Auto")) tourEnabled = !tourEnabled;
        if (Action(2,305,118,L("Anzeigen","Show UI"))) cleanView = false;
    }
}
