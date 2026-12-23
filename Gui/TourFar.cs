// The automatic camera and the unknown expanses (see Expanses.cs): out in the infinity the camera tour flies
// straight to an expanse that is new, stays with it while it is born, and comes back to where it left. Now and
// then it also visits one that has been there for long.
using System.Numerics;
using static System.MathF;

namespace MindSim;

partial class View
{
    const float FarApproach = 10, FarStay = 12, FarReturn = 8, FarOut = 150;
    Arisen? farVisit;
    Expanse? farPlace;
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
        var from = farPlace?.At ?? camera.Position;
        var fresh = book.Arisen.Where(FarNew).OrderBy(a => Vector3.Distance(Expanses.Of(a.Id)!.At, from)).FirstOrDefault();
        if (fresh != null || !known) return fresh;
        var old = book.Arisen.Where(a => Expanses.Of(a.Id) != null).ToList();
        if (old.Count == 0) return null;
        if (old.All(farShown.Contains)) farShown.Clear();
        var open = old.Where(a => !farShown.Contains(a)).ToList();
        return open[r.Next(open.Count)];
    }

    /// <summary>A flight begins from the pose the camera has now. The first one of a row remembers where to come back to.</summary>
    void BeginFar(Arisen a)
    {
        bool first = farVisit == null;
        var e = Expanses.Of(a.Id)!;
        farFromTarget = first ? (Touring ? TourTarget() : camera.Target) : farPlace!.At;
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
        farVisit = a; farPlace = e; farTime = 0;
        farShown.Add(a);
        farNear = Math.Clamp(e.Size * 4.4f, 105, 190);
        // The camera comes to rest outside, a little beside the line to the Mind, so that the centre does not shine through the expanse.
        float delta = Atan2(e.At.X, e.At.Z) + .55f * farSpin - farFromYaw;
        farTurn = Atan2(Sin(delta), Cos(delta));
    }

    /// <summary>True while the tour is on its way to an expanse or with it (it is born only when the camera has nearly arrived).</summary>
    bool FarAwaited(Arisen a) => Touring && !a.Seen && !expanseBorn.ContainsKey(a) && !(farVisit == a && farTime >= FarApproach * .6f);

    void UpdateFar(float dt)
    {
        farTime += dt;
        // After its stay the camera goes on to the next new expanse, if there is one, and only then back.
        if (farTime >= FarApproach + FarStay && farTime - dt < FarApproach + FarStay && NextFar(false) is { } next) BeginFar(next);
        float there = Ramp(farTime / FarApproach), back = Ramp((farTime - FarApproach - FarStay) / FarReturn);
        float zoom = float.Lerp(Log(farFromZoom), Log(farNear), there);
        zoomTarget = Exp(float.Lerp(zoom, Log(farHomeZoom), back));
        yawGoal = farFromYaw + farTurn * there + farSpin * .013f * farTime;
        pitchGoal = float.Lerp(float.Lerp(farFromPitch, .24f, there), farHomePitch, back);
        if (farTime < FarApproach + FarStay + FarReturn) return;
        // The tour goes on from where it left, turned the way the camera has turned meanwhile.
        initialYaw += yawGoal - farFromYaw;
        farVisit = null; farPlace = null;
    }

    Vector3 FarTarget()
    {
        float there = Ramp(farTime / FarApproach), back = Ramp((farTime - FarApproach - FarStay) / FarReturn);
        return Vector3.Lerp(Vector3.Lerp(farFromTarget, farPlace!.At, there), farHomeTarget, back);
    }
}
