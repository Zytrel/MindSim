using System.Numerics;
using Raylib_cs;

namespace MindSim;

// For measuring only ("--frame-log 0 walk", see Program.cs and FrameWatch.cs): the app walks by itself through
// everything that can be seen (the world, the infinity, the Afterglow near and far, the parts of the book, the
// proof, the theses), has the sky painted anew and the world and the book kept, and the frame log says for each
// station how evenly the picture ran there. Nobody has to click, so the same walk can be compared between two
// builds or two computers.
partial class View
{
    /// <summary>The frame log walks through the views by itself and ends after the last one.</summary>
    public bool FrameWalk;
    /// <summary>The walk also measures each part of the picture by itself (see FrameWatch.Lap).</summary>
    public bool FrameFine { set => frameWatch.Fine = value; }
    /// <summary>A short walk: every station lasts a fifth of its time (enough to see how each view opens).</summary>
    public bool FrameQuick;
    int walkAt = -1;
    double walkNext;
    (string Name, double Seconds, Action Go)[] walk = [];

    (string, double, Action)[] WalkPlan()
    {
        // With the model the world gets more time: a request to it takes a quarter of a minute and longer.
        double world = LocalAi.Enabled && LocalAi.Installed(LocalAi.Chosen) ? 90 : 25;
        void Home() { if (inMemory) CloseMemory(); if (bookOpen) ToggleBook(); if (theses) ToggleTheses(); proof = false; cleanView = false; }
        void Part(int k) { if (!bookOpen) ToggleBook(); TurnBook(k); }
        var plan = new List<(string, double, Action)>
        {
            ("the world", world, () => { }),
            ("the world, the sky is painted anew", 9, () => skyLives = long.MaxValue),
            ("the world, the sky is painted anew (2)", 9, () => skyLives = long.MaxValue),
            ("the world, world and book are kept", 6, () => { if (WorldKept) SaveWorld(later: true); WriteBook(); }),
            ("the world, world and book are kept (2)", 6, () => { if (WorldKept) SaveWorld(later: true); WriteBook(); }),
            ("the world, world and book are kept (3)", 6, () => { if (WorldKept) SaveWorld(later: true); WriteBook(); }),
            ("overview", 12, () => Overview(false)),
            ("infinity", 20, () => Overview(true)),
            ("infinity, panels hidden", 12, () => cleanView = true),
            ("Afterglow, as it opens", 15, () => { Home(); Overview(false); OpenMemory(); }),
            ("Afterglow, the whole sky", 20, () => { skyZoomGoal = ZoomOut; skyByHand = true; }),
            ("Afterglow, near a star", 12, () => skyZoomGoal = ZoomIn),
            ("Afterglow, halfway", 12, () => skyZoomGoal = MathF.Sqrt(ZoomOut * ZoomIn)),
            ("book: the sky", 8, () => { Home(); Part(0); }),
            ("book: the gallery", 8, () => Part(1)),
            ("book: the wishes", 8, () => Part(2)),
            ("book: the memories", 8, () => Part(3)),
            ("book: the universe", 8, () => Part(4)),
            ("the proof", 8, () => { Home(); proof = true; }),
            ("the theses", 12, () => { Home(); ToggleTheses(); }),
            ("the world again", 12, Home),
        };
        return plan.ToArray();
    }

    bool? walkModel;

    void StepWalk()
    {
        if (walkAt < 0) { walkAt = 0; walk = WalkPlan(); frameWatch.Station("the supernova"); }
        if (!IntroDone) return;
        double now = Raylib.GetTime();
        // With the model the walk begins once it writes (loading it takes a while and is a station of its own), at the latest after four minutes.
        // Asked once: looking at the files in every picture can wait for the disk while the model is read from it.
        walkModel ??= LocalAi.Enabled && LocalAi.Installed(LocalAi.Chosen);
        if (walkAt == 0 && walkModel == true && LocalAi.State is not (LocalAi.Step.Idle or LocalAi.Step.Writing or LocalAi.Step.Failed))
        {
            if (walkNext == 0) { walkNext = now + 240; frameWatch.Station("the world, while the model is loaded"); }
            if (now < walkNext) return;
        }
        if (walkAt == 0) walkNext = 0;
        if (now < walkNext) return;
        if (walkAt >= walk.Length) { frameWatch.Finish(); return; }
        var (name, seconds, go) = walk[walkAt++];
        go();
        frameWatch.Station(name + (inMemory ? $" ({mind.Archive.Count} lives)" : ""));
        walkNext = now + (FrameQuick ? seconds / 5 : seconds);
    }
}
