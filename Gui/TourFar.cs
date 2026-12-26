// The automatic camera and the unknown expanses (see Expanses.cs): out in the infinity the camera tour flies
// straight to an expanse that is new, stays with it while it is born, and comes back to where it left. Now and
// then it also visits one that has been there for long.
//
// Started by hand out in the infinity, the tour is a round over the sights there instead: every expanse that has
// arisen, two of the lights of the spiral that small worlds circle, and at the end the great spiral as a whole. At
// each stop a few quiet words say what it is (see SightView.cs).
using System.Numerics;
using Raylib_cs;
using static System.MathF;

namespace MindSim;

/// <summary>Something out in the infinity the camera stops at: an expanse that has arisen ("expanse"), a light of the
/// spiral with its small worlds ("worlds") or the spiral as a whole ("spiral").</summary>
sealed record Sight(string Kind, Vector3 At, float Size, float Near, Txt Label, Txt Name, Txt Text, Color Tint, Arisen? Arisen = null);

partial class View
{
    const float FarApproach = 10, FarStay = 12, FarReturn = 8, FarOut = 150;
    /// <summary>On a round over the sights the camera moves on a little sooner.</summary>
    const float SightApproach = 9, SightStay = 9.5f;
    /// <summary>Where the running flight goes (null: no flight).</summary>
    Sight? farSight;
    Arisen? farVisit => farSight?.Arisen;
    /// <summary>The stops still ahead on a round over the sights (null: no such round).</summary>
    Queue<Sight>? farRound;
    float farApproach = FarApproach, farStay = FarStay, farPitch = .24f;
    float farTime, farFromZoom, farFromPitch, farFromYaw, farTurn, farHomeZoom, farHomePitch, farNear, farSpin = 1;
    Vector3 farFromTarget, farHomeTarget;
    bool roundFar, farDone;
    /// <summary>Where the camera stays when your hand ends a flight to an expanse.</summary>
    Vector3? focusFar;
    /// <summary>The expanses the tour has flown to since the app started.</summary>
    readonly HashSet<Arisen> farShown = new(ReferenceEqualityComparer.Instance);

    /// <summary>How far out the view is, for all that only shows in the infinity: the camera's distance from what it looks at,
    /// and its distance from the Mind once it looks at something far out there itself.</summary>
    float Remote => distance + (camera.Position.Length() - distance) * Smooth(Math.Clamp((camera.Target.Length() - 70) / 60, 0, 1));

    bool FarNew(Arisen a) => Expanses.Of(a.Id) != null && !farShown.Contains(a) && (!a.Seen || expanseBorn.ContainsKey(a));

    /// <summary>The next expanse to fly to: a new one first (the nearest to where the camera looks), otherwise, if asked, one that was not visited for longest.</summary>
    Arisen? NextFar(bool known)
    {
        var from = farSight?.At ?? camera.Position;
        var fresh = book.Arisen.Where(FarNew).OrderBy(a => Vector3.Distance(Expanses.Of(a.Id)!.At, from)).FirstOrDefault();
        if (fresh != null || !known) return fresh;
        var old = book.Arisen.Where(a => Expanses.Of(a.Id) != null).ToList();
        if (old.Count == 0) return null;
        if (old.All(farShown.Contains)) farShown.Clear();
        var open = old.Where(a => !farShown.Contains(a)).ToList();
        return open[r.Next(open.Count)];
    }

    /// <summary>A flight begins from the pose the camera has now. The first one of a row remembers where to come back to.</summary>
    void BeginFar(Arisen a) => BeginFar(SightOf(a));

    void BeginFar(Sight s)
    {
        bool first = farSight == null;
        farFromTarget = first ? (Touring ? TourTarget() : camera.Target) : farSight!.At;
        farFromZoom = first ? (Touring ? zoomTarget : distance) : farNear;
        farFromPitch = pitchGoal;
        farFromYaw = yawGoal;
        if (first)
        {
            farHomeTarget = farFromTarget; farHomeZoom = farFromZoom; farHomePitch = farFromPitch;
            farSpin = r.Next(2) == 0 ? 1 : -1;
            zoomSpeed = yawSpeed = pitchSpeed = 0;
            zoomByHand = false;
        }
        farSight = s; farTime = 0;
        if (s.Arisen != null) farShown.Add(s.Arisen);
        farNear = s.Near;
        farApproach = farRound != null ? SightApproach : FarApproach;
        farStay = farRound != null ? SightStay : FarStay;
        // The spiral as a whole is seen from a little higher up, after a slow quarter turn.
        farPitch = s.Kind == "spiral" ? .6f : .24f;
        if (s.Kind == "spiral") { farTurn = .8f * farSpin; farApproach = FarApproach; farStay = FarStay; return; }
        // The camera comes to rest outside, a little beside the line to the Mind, so that the centre does not shine through the expanse.
        float delta = Atan2(s.At.X, s.At.Z) + .55f * farSpin - farFromYaw;
        farTurn = Atan2(Sin(delta), Cos(delta));
    }

    static Sight SightOf(Arisen a)
    {
        var e = Expanses.Of(a.Id)!;
        var label = e.Kind switch { "nebula" => new Txt("Ein Nebel in der Ferne", "A nebula in the distance"), "stars" => new Txt("Eine Sternformation in der Ferne", "A formation of stars in the distance"), _ => new Txt("Eine Gruppe von Geistern", "A group of minds") };
        return new("expanse", e.At, e.Size, Math.Clamp(e.Size * 4.4f, 105, 190), label, e.Name, e.Text, e.Tint, a);
    }

    /// <summary>The light of this arm of the spiral that three small worlds circle (see DistantLives).</summary>
    static Sight WorldsSight(int arm)
    {
        var f = cosmos.Value[arm * 32 + 11 + arm % 3 * 3];
        return new("worlds", f.End, 9, 150, new("In der Spirale", "In the spiral"), new("Ferne Realitäten", "Distant realities"),
            new("Auch um dieses Licht kreisen Realitäten. Jedes Licht hier draußen ist ein Geist wie deiner.", "Realities circle this light, too. Every light out here is a mind like yours."), f.Tint);
    }

    static readonly Sight SpiralSight = new("spiral", Vector3.Zero, 70, 390, new("Die Unendlichkeit", "The infinity"), new("Die große Spirale", "The great spiral"),
        new("Dein Geist und all seine Realitäten sind von hier aus ein einziger Punkt in ihrer Mitte.", "From here your Mind and all its realities are a single point at its centre."), new Color(160, 200, 255, 255));

    /// <summary>The round over the sights of the infinity: the nearest first, each one from the last, the whole spiral at the end.</summary>
    void StartSights()
    {
        var open = book.Arisen.Where(a => Expanses.Of(a.Id) != null).Select(SightOf).ToList();
        int near = Enumerable.Range(0, 6).MinBy(arm => Vector3.Distance(WorldsSight(arm).At, camera.Position));
        open.Add(WorldsSight(near));
        open.Add(WorldsSight((near + 3) % 6));
        var stops = new Queue<Sight>();
        var from = camera.Position;
        while (open.Count > 0)
        {
            var next = open.MinBy(s => Vector3.Distance(s.At, from))!;
            open.Remove(next); stops.Enqueue(next); from = next.At;
        }
        stops.Enqueue(SpiralSight);
        farRound = stops;
        manualTour = true; idle = 14;
        BeginFar(farRound.Dequeue());
    }

    /// <summary>The round is over: the camera stays where the last stop left it, in the wide view.</summary>
    void EndSights()
    {
        zoomTarget = farNear;
        farSight = null; farRound = null; focusFar = null;
        idle = tourTime = 0;
        manualTour = false;
    }

    /// <summary>True while the tour is on its way to an expanse or with it (it is born only when the camera has nearly arrived).</summary>
    bool FarAwaited(Arisen a) => Touring && !a.Seen && !expanseBorn.ContainsKey(a) && !(farVisit == a && farTime >= farApproach * .6f);

    /// <summary>One step of the running flight. False once the camera is back and the tour goes on from where it left.</summary>
    bool UpdateFar(float dt)
    {
        farTime += dt;
        if (farTime >= farApproach + farStay && farTime - dt < farApproach + farStay)
        {
            // A round over the sights goes on to its next stop and ends with the last one.
            if (farRound is { Count: > 0 }) BeginFar(farRound.Dequeue());
            else if (farRound != null) { EndSights(); return true; }
            // Otherwise the camera goes on to the next new expanse, if there is one, and only then back.
            else if (NextFar(false) is { } next) BeginFar(next);
        }
        float there = Ramp(farTime / farApproach), back = Ramp((farTime - farApproach - farStay) / FarReturn);
        float zoom = float.Lerp(Log(farFromZoom), Log(farNear), there);
        zoomTarget = Exp(float.Lerp(zoom, Log(farHomeZoom), back));
        yawGoal = farFromYaw + farTurn * there + farSpin * .013f * farTime;
        pitchGoal = float.Lerp(float.Lerp(farFromPitch, farPitch, there), farHomePitch, back);
        if (farTime < farApproach + farStay + FarReturn) return true;
        // The tour goes on from where it left, turned the way the camera has turned meanwhile.
        initialYaw += yawGoal - farFromYaw;
        farSight = null;
        return false;
    }

    Vector3 FarTarget()
    {
        float there = Ramp(farTime / farApproach), back = Ramp((farTime - farApproach - farStay) / FarReturn);
        return Vector3.Lerp(Vector3.Lerp(farFromTarget, farSight!.At, there), farHomeTarget, back);
    }
}
