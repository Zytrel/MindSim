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
    readonly HashSet<Bubble> visited = new();
    bool Touring => tourTime > 0;
    Bubble? ListeningTo => Touring ? visitor : focusBubble;
    float HomeProgress => (tourTime-Homeward)/9;

    // The tour starts at once and leaves the panels as they are.
    void StartTour()
    {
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
            focusBubble = tourTime < Homeward + 4 && visitor is { Returning: false } ? visitor : null;
            focusBall = null;
            visited.Clear();
        }
        idle = tourTime = 0;
        visitor = null;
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
            1 => 1-b.Sleep + b.FigureFade + (b.Reality.Premonition != null ? 1 : 0),
            _ => Vector3.Distance(b.Position, initialTarget)
        };
        var options = bubbles.Values.Where(b => !b.Returning && b.Size>.8f)
            .OrderBy(b => b == visitor).ThenBy(b => visited.Contains(b)).ThenByDescending(Score);
        visitor = options.FirstOrDefault();
        if (visitor != null) visited.Add(visitor);
        // Approach from outside the orbit so the core rarely hides the destination.
        float delta = visitor == null ? .85f : Atan2(visitor.Position.X,visitor.Position.Z)-initialYaw;
        turn = Math.Clamp(Atan2(Sin(delta),Cos(delta)),-2.4f,2.4f);
    }

    void UpdateTour(float dt)
    {
        // Once a tour runs, hiding or showing the panels does not stop it.
        bool panels = !cleanView && !manualTour && !Touring;
        if (panels || (!manualTour && (!tourEnabled || paused)) || proof || theses || !IntroDone || draggingCamera)
        {
            InterruptTour();
            return;
        }
        idle += dt;
        if (idle < 14 || dt <= 0) return;
        if (!Touring || tourTime >= TourLength)
        {
            // A new round continues from where the last one looks, without a jolt.
            Vector3? from = Touring ? TourTarget() : null;
            tourTime = 0;
            visited.Clear();
            BeginVisit(0, from);
        }
        tourTime += dt;
        if (visit < 2 && tourTime >= (visit+1)*VisitLength) BeginVisit(visit+1, TourTarget());
        float local = tourTime-visit*VisitLength;
        float sweep = Ramp(local/7);
        float orbit = Ramp((local-3)/8);
        float direction = visit == 1 ? -1 : 1;
        float home = Ramp(HomeProgress), wide = Ramp((tourTime-42)/15), back = Ramp((tourTime-64)/14);
        float near = visitor == null ? 26 : visit == 0 ? 10 : visit == 1 ? 8.6f : 11.5f;
        float zoom = float.Lerp(Log(initialZoom),Log(near),sweep);
        if (initialZoom < 22) zoom += .81f*Sin(PI*sweep);
        zoom = float.Lerp(zoom,Log(31),home);
        zoom = float.Lerp(zoom,Log(390),wide);
        zoomTarget = Exp(float.Lerp(zoom,Log(32),back));
        yawGoal = initialYaw + turn*sweep + direction*1.04f*orbit + .8f*home + 2.2f*Ramp((tourTime-40)/34);
        pitchGoal = float.Lerp(initialPitch,visit==1 ? -.32f : .38f,sweep)
            + direction*.32f*Sin(PI*sweep) - .24f*direction*orbit + .22f*home + .62f*wide - .67f*back;
    }

    Vector3 TourTarget()
    {
        float u = Ramp((tourTime-visit*VisitLength)/7);
        var point = visitor?.Position ?? Vector3.Zero;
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
