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

    // So many seconds the first words of a child stand alone before they become the line they stood for.
    const float GrownAt = 2.6f;
    static Txt? Grown(Txt told) => told.Early == Ages.FirstWords ? told.Whole : null;

    // Reading the timeline and rotating the sky have independent pause controls.
    void AdvanceMemories(float dt)
    {
        if (!playingMemories || !inMemory || guideOpen || guideFade > 0 || scrubbing || Tracks.Count == 0) return;
        var life = Tracks[starIndex];
        memoryElapsed += dt;
        var told = life.Events[momentIndex].Text;
        float duration = Math.Clamp((Grown(told) ?? told).ToString().Length * .068f, 4.8f, 9);
        if (Grown(told) != null) duration += GrownAt;   // first the child's words, then the line they become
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
    // What the sky knows of every star: its place on its orbit, and each picture where that lies on the screen.
    Vector3[] starPlace = [];
    Vector2[] starFlat = [], starPoints = [];
    Color[] starTints = [];
    float[] starHover = [];
    int[] starRing = [];
    float[] starScale = [], starLight = [];   // how large and how bright a star is among the others
    float[] ringCos = [], ringSin = [], ringLoose = [], ringLeanCos = [], ringLeanSin = [], ringShare = [];
    int laidRings = 1, laidStars = -1;
    float[] laneIn = { 1, 0, 0 };   // how far each of the three inner orbits has appeared
    float laidReach;   // how far out the farthest star stands
    static readonly Color[] Bands = { new(255,195,131,255), new(141,185,255,255), new(116,227,223,255) };
    static readonly float[] Radii = { 4.4f, 7.25f, 10.25f };
    // The sky has no edge: every finished life is a star, the newest innermost, and whenever an orbit is full a
    // further one begins outside it. The orbits lie three units apart and their stars about three units from each
    // other, so orbit k has 9 + 6k places (9, 15, 21, 27 ...) and the first k orbits together 3k² + 6k.
    static int PlacesOn(int k) => 9 + 6*k;
    static int FirstOn(int k) => 3*k*k + 6*k;
    static float Radius(int k) => k < 3 ? Radii[k] : Radii[2] + 3*(k-2);
    static readonly float[] FirstPlace = { .2f, .39f, .14f };
    static float PlaceStart(int k) => k < 3 ? FirstPlace[k] : .14f + 2.4f*k;
    // Only the three inner orbits are as tidy as drawn with compasses. Farther out the sky grows loose, like a galaxy:
    // places stay empty (more of them in lanes between the arms), the stars stand a little off their place, the
    // orbits lean out of the round, and the outer edge frays, because the last places are not taken in turn.
    // Nothing of this is thrown anew: places are told by their number, stars by the number of their life.
    static float Loose(int k) => Math.Clamp((k-2)/3.5f, 0, 1);
    static bool EmptyPlace(int k, int place)
    {
        float loose = Loose(k);
        if (loose <= 0) return false;
        float lane = .5f - .5f*Sin(2*Tau*place/PlacesOn(k) - Radius(k)/4.5f + 2.6f);
        return Hash(FirstOn(k)+place, 31) < loose*(.03f + .42f*lane*lane);
    }
    /// <summary>How far a lean orbit stands out of the round in a direction of the sky (as a part of its radius).</summary>
    static float Lean(float cos, float sin)
    {
        float sin2 = 2*sin*cos, cos2 = cos*cos-sin*sin, sin3 = sin*(3-4*sin*sin), cos3 = cos*(4*cos*cos-3);
        return .07f*(.54f*sin+.84f*cos) + .05f*(.91f*cos2-.42f*sin2) + .025f*(.96f*sin3+.28f*cos3);
    }
    const float LeanMost = .145f;
    /// <summary>How fast an orbit turns: the farther out, the slower.</summary>
    static float Turn(int k) => k < 3 ? .036f - .0085f*k : .019f*Pow(Radii[2]/Radius(k), 1.1f);
    static float RingWidth(int k) => Min(.44f + .22f*k, 1);
    /// <summary>The colour of an orbit: gold, blue and turquoise for the inner three, then cooler and paler ones in turn.</summary>
    static Color RingTint(int k) => k < 3 ? Bands[k]
        : Mix(Mix(Bands[1 + k%2], new Color(201,136,255,255), .18f + .14f*(k%3)), new Color(150,170,215,255), Min(.5f, .07f*(k-2)));
    /// <summary>The orbits the sky has now: one at first, and a further one only when the lives no longer fit.</summary>
    int Rings => laidRings;

    // The view: how near (1: the three inner orbits fill the picture) and where its middle lies. Seen from afar the
    // Mind is the middle; coming nearer, the picture moves over to the chosen star, as the main view does with a reality.
    // A young sky of one or two orbits is seen from nearer, so that what it has fills the picture just the same.
    float skyZoom = 1, skyZoomGoal = 1, skyAway, skyHome = 1;   // skyHome: Home, following as softly as the zoom
    Vector2 skyShift;   // from the Mind to the middle of the picture, in units of the sky
    bool skySettled;
    float ZoomIn => Max(2.6f, 1.7f*ZoomOut);
    /// <summary>The zoom at which the whole of a sky of up to three orbits fills the picture (1 with all three).</summary>
    float Home => Max(1, ZoomOut);
    /// <summary>The zoom at which orbit k just fits into the picture.</summary>
    static float FitZoom(int k) => 12.1f/(Radius(k)*(1 + LeanMost*Loose(k)) + 1.85f + .5f*Loose(k));
    float ZoomOut => laidRings <= 3 ? FitZoom(laidRings-1) : Min(1, 12.1f/(laidReach*1.06f + 1.85f));
    float OpenZoom => Max(.45f, ZoomOut);
    bool skyByHand;   // the wheel has chosen the distance
    int skyHandRings;   // ... in a sky of so many orbits

    void LayOutSky()
    {
        int n = Tracks.Count;
        if (laidStars == n && starPlace.Length == n) return;
        laidStars = n;
        float opened = OpenZoom;
        // The places in the order in which they are taken: orbit by orbit, and where the sky is loose a place may
        // wait up to two and a half orbits longer. So the last orbits are never a clean arc, they thin out.
        var places = new List<(float turn, int ring, int place)>();
        for (int k = 0, last = -1; last < 0 || k <= last; k++)
        {
            float wait = Loose(k)*2.5f*PlacesOn(k);
            for (int j = 0; j < PlacesOn(k); j++)
                if (!EmptyPlace(k, j)) places.Add((FirstOn(k) + j + wait*Hash(FirstOn(k)+j, 32), k, j));
            if (last < 0 && places.Count >= n) last = k + 3;
        }
        places.Sort();
        laidRings = 1;
        laidReach = 0;
        for (int i = 0; i < n; i++) laidRings = Math.Max(laidRings, places[i].ring + 1);
        int rings = Math.Max(3, laidRings);   // the three inner orbits always have their place in the lists
        ringCos = new float[rings]; ringSin = new float[rings]; ringLoose = new float[rings];
        ringLeanCos = new float[rings]; ringLeanSin = new float[rings]; ringShare = new float[rings];
        starPlace = new Vector3[n]; starFlat = new Vector2[n]; starPoints = new Vector2[n];
        starTints = new Color[n]; starHover = new float[n]; starRing = new int[n];
        starScale = new float[n]; starLight = new float[n];
        for (int i = 0; i < n; i++)
        {
            var (_, k, place) = places[i];
            var life = Tracks[i];
            float loose = Loose(k);
            starRing[i] = k;
            ringShare[k]++;
            // A star stands a little beside its place, and a life shines by what it found, a few by far more.
            starPlace[i] = OrbitPoint(k, PlaceStart(k) + Tau*(place + loose*.6f*(Hash(life.LifeId,33)-.5f))/PlacesOn(k),
                Radius(k) + loose*.8f*(Hash(life.LifeId,34)-.5f), loose*.2f*(Hash(life.LifeId,35)-.5f));
            laidReach = Max(laidReach, new Vector2(starPlace[i].X, starPlace[i].Y).Length());
            float found = Math.Clamp((float)life.Life.Insight/42, 0, 1), rare = Pow(Hash(life.LifeId,36), 4);
            starScale[i] = float.Lerp(1, .72f + .38f*found + .6f*rare, loose);
            starLight[i] = float.Lerp(1, .55f + .25f*found + .2f*Hash(life.LifeId,37), loose);
            starTints[i] = Mix(RingTint(k), Hsv(life.Hue,.59f,1,1), .53f);
        }
        for (int k = 0; k < rings; k++)
        {
            ringLoose[k] = Loose(k);
            // An orbit with few stars, at the fraying edge, shows little of its line and its dust.
            ringShare[k] = k < 3 ? 1 : Ramp(1.6f*ringShare[k]/PlacesOn(k));
        }
        // A sky that grows by an orbit while it is open moves back softly, as long as nothing else chose the distance.
        if (!skyByHand && Abs(skyZoomGoal-opened) < .0001f) skyZoomGoal = OpenZoom;
    }

    /// <summary>Sets the view at once (for the opening and for preview pictures).</summary>
    void SkyView(float zoom)
    {
        skyZoom = skyZoomGoal = Math.Clamp(zoom, ZoomOut, ZoomIn);
        skySettled = false;
    }

    static readonly Color Cradle = new(255,204,214,255);
    static string ChildhoodMemory => L("Kindheitserinnerung","Childhood memory");
    float TrackWidth => Min(LogicalWidth * .66f, 760);

    void Overview(bool far)
    {
        InterruptTour();
        selected = null; selectedBall = null; focusBubble = null; focusBall = null; focusFar = null; zoomTarget = far ? 390 : 95; zoomByHand = false;
    }

    // The animation clock stays independent from the sky's pause button.
    // Keep outgoing content separate from the live selection and its controls.
    int shownStar=-1, shownMoment, priorStar=-1, priorMoment;
    float lastAge, priorAge, memoryMix=1, mixDuration=.48f, peakGlow;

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
        laidStars=-1;
        LayOutSky();
        // The sky opens with all its orbits in the picture, as far as they can be told apart; where the wheel left it,
        // it stays, until the sky has grown by an orbit: then all of it is shown again.
        if (skyHandRings != laidRings) skyByHand = false;
        SkyView(skyByHand ? skyZoomGoal : OpenZoom);
        pressedStory=null;
        storyButtonFade=0;
        networkFade=allEchoes ? 1 : 0;
        giftButtonFade=giftButtonLit=0;
        IndexEchoes();
        storyArcs.Clear();
        if (Tracks.Count == 0) return;
        var (star, moment) = NewsInSky();
        SelectStar(star, moment);
    }

    /// <summary>
    /// The Afterglow opens where the news is that its button showed: at the life a memory was last passed on to
    /// (as far as that life is in the sky already), or at the rare reality that came home last. Otherwise at the
    /// latest life. News it does not open at stays news: the key of the rare realities carries the star then.
    /// </summary>
    (int Star, int? Moment) NewsInSky()
    {
        var tracks = Tracks;
        if (book.HeirloomNews)
        {
            var passed = book.Heirlooms.Where(h => h.Journey.Count > 1).MaxBy(h => h.Journey[^1].At);
            book.LookAtHeirlooms();
            if (passed != null)
            {
                var places = new Dictionary<int, int>();
                for (int i = 0; i < tracks.Count; i++) places.TryAdd(tracks[i].LifeId, i);
                var (station, when) = Stations(passed, places).LastOrDefault(s => s.Item1 >= 0, (-1, -1));
                if (station >= 0) return (station, when);
            }
        }
        if (book.RareNews && NewestRare() is >= 0 and int rare) { book.LookAtRare(); return (rare, 0); }
        return (0, null);
    }

    void SelectStar(int index, int? moment=null)
    {
        starIndex = (index + Tracks.Count) % Tracks.Count;
        SeekMemory(moment ?? Tracks[starIndex].Peak);
        audio.Signature(Tracks[starIndex].Voice,0,true);
    }

    /// <summary>For a preview picture: a memory in the first words of a child, or when they have become the whole line.</summary>
    void PreviewWords(bool late)
    {
        for (int i = 0; i < Tracks.Count; i++)
        {
            int k = Tracks[i].Events.ToList().FindIndex(e => Grown(e.Text) != null);
            if (k < 0) continue;
            SelectStar(i, k);
            StepSelection(0);
            echoAge = quoteAge = late ? GrownAt + 1.6f : 1.6f;
            return;
        }
    }

    void Recall()
    {
        memoryElapsed = echoAge = 0;
        float pan = starIndex >= starPoints.Length || starPoints[starIndex] == Vector2.Zero ? 0 : Math.Clamp(starPoints[starIndex].X / LogicalWidth - .5f, -.5f, .5f);
        var life = Tracks[starIndex];
        audio.Play(Sfx.Echo, .56f + .27f*(float)life.Events[momentIndex].Strength, pan, StepOf(life.Hue));
    }

    void CloseMemory() { StopMemories(); StopSymphony(); inMemory = false; guideOpen = false; pressOnUi = spinning = scrubbing = false; }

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
        // The mouse wheel brings the sky nearer or takes it farther away, as softly as the camera of the main view.
        float wheel = Raylib.GetMouseWheelMove();
        if (wheel != 0) { skyZoomGoal = Math.Clamp(skyZoomGoal*Pow(1.12f, wheel), ZoomOut, ZoomIn); skyByHand = true; skyHandRings = laidRings; }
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

    /// <summary>How large the stars are drawn: smaller from afar, a little larger from near.</summary>
    float StarSize => Math.Clamp(Pow(skyZoom,.55f), .3f, 1.35f);

    int NearStar()
    {
        float nearest = Max(9, 20*StarSize);
        int hit = -1;
        for (int i = 0; i < starPoints.Length; i++)
        {
            float d = Vector2.Distance(starPoints[i], Mouse);
            if (d < nearest) { hit = i; nearest = d; }
        }
        return hit;
    }

    // Precalculate a warped disk for each of the three inner lanes. Only the projection changes as it turns.
    readonly record struct Grain(Vector3 Local, Color Tint, float Size);
    const int LaneGrains = 9000;
    static readonly Color Violet = new(201,136,255,255);
    static readonly Lazy<Grain[][]> grains = new(() =>
    {
        var rng = new Random(733);
        float Noise() => rng.NextSingle()+rng.NextSingle()+rng.NextSingle()+rng.NextSingle()-2;
        var streams = new Grain[3][];
        for (int k = 0; k < 3; k++)
        {
            var lane = streams[k] = new Grain[LaneGrains];
            for (int j = 0; j < lane.Length; j++)
            {
                float a = rng.NextSingle()*Tau, strand = j%7, fuzz = j%4 == 0 ? 1.4f : .22f;
                float width = RingWidth(k);
                float r = Radii[k]+width*(.62f*Sin(2*a+strand*1.7f+k)+.32f*Sin(4*a+strand*.75f)+fuzz*Noise());
                float z = width*(.28f*Cos(3*a+strand)+Noise()*fuzz*.5f);
                var tint = Mix(Bands[k], Violet, .5f+.45f*Sin(2*a+strand*.41f+k));
                float glow = Pow(rng.NextSingle(), 4);
                lane[j] = new(OrbitPoint(k,a,r,z), Alpha(tint, (.08f+glow*.52f)*(.72f+.27f*Cos(3*a+strand*.23f))), .78f+glow*1.12f);
            }
        }
        return streams;
    });

    // The lanes farther out have no end, so their dust is not kept grain by grain. Three stretches of dust, each as
    // long as the third lane, are laid around an orbit as often as it takes; only the part in the picture is worked out.
    // A stretch is cut into pieces along the orbit, and the grains of a piece come in no order, so that from afar
    // any first few of them stand for all.
    readonly record struct Speck(float Along, float Out, float Up, float Violet, float Light, float Size);
    const int Pieces = 32, PieceSpecks = 430;
    static readonly Lazy<Speck[][]> stretches = new(() =>
    {
        var all = new Speck[3][];
        for (int n = 0; n < 3; n++)
        {
            var rng = new Random(734+n);
            float Noise() => rng.NextSingle()+rng.NextSingle()+rng.NextSingle()+rng.NextSingle()-2;
            var stretch = all[n] = new Speck[Pieces*PieceSpecks];
            for (int j = 0; j < stretch.Length; j++)
            {
                float along = (j/PieceSpecks + rng.NextSingle())/Pieces, a = along*Tau, strand = j%7, fuzz = j%4 == 0 ? 1.4f : .22f;
                float glow = Pow(rng.NextSingle(), 4);
                stretch[j] = new(along,
                    .62f*Sin(2*a+strand*1.7f+n)+.32f*Sin(4*a+strand*.75f)+fuzz*Noise(),
                    .28f*Cos(3*a+strand)+Noise()*fuzz*.5f,
                    .5f+.45f*Sin(2*a+strand*.41f+n),
                    (.08f+glow*.52f)*(.72f+.27f*Cos(3*a+strand*.23f)), .78f+glow*1.12f);
            }
        }
        return all;
    });
    // Each kind has a batch of its own, so that none is filled twice in one picture.
    QuadBatch? dustBatch, lineBatch, rayBatch, haloBatch, discBatch;

    /// <summary>
    /// Makes room for the shapes of the Afterglow with the graphics card. Called once at the start (after the soft dot
    /// and the disc exist), so that the picture that opens the Afterglow need not do it. The dust never shows more than
    /// its budget and one grain per piece in view; a batch that runs full hands over what it has and goes on.
    /// </summary>
    void PrepareSkyBatches()
    {
        dustBatch ??= new QuadBatch(null, DustBudget + 8192);
        lineBatch ??= new QuadBatch(null, 16384);
        rayBatch ??= new QuadBatch(null, 16384);
        haloBatch ??= new QuadBatch(softDot, 16384);
        discBatch ??= new QuadBatch(disc, 16384);
    }

    /// <summary>Works out both tables of dust; they depend on nothing but themselves, so any thread may do it.</summary>
    static void WarmSky()
    {
        _ = grains.Value; _ = stretches.Value;
        WarmCode();
    }

    /// <summary>
    /// Turns the program into machine code now, beside the supernova. Otherwise every part is translated in the picture
    /// that first needs it: the first picture of a view (the Afterglow, the book, the theses) then waits for that. Parts
    /// marked AggressiveOptimization are translated to their fastest form at once; without the mark a part with long
    /// loops starts in a rough form, and the first pictures of the Afterglow took three times as long as the later ones.
    /// </summary>
    [System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Only what is still there is prepared.")]
    [System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage("Trimming", "IL2065", Justification = "Only what is still there is prepared.")]
    [System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Only what is still there is prepared.")]
    static void WarmCode()
    {
        const System.Reflection.BindingFlags all = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static
            | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly;
        try
        {
            foreach (var type in typeof(View).Assembly.GetTypes())
            {
                if (type.ContainsGenericParameters) continue;
                foreach (var method in type.GetMethods(all))
                    if (!method.IsAbstract && !method.ContainsGenericParameters)
                        try { System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(method.MethodHandle); } catch (Exception) { }
            }
        }
        catch (Exception) { }   // then every part is translated when it is first needed, as before
    }

    /// <summary>How many stretches of dust lie around orbit k, and how many grains of each piece it shows (as dense as the third lane).</summary>
    static (int stretches, int specks) Dust(int k)
    {
        float lengths = Radius(k)/Radii[2];
        int count = Math.Max(1, (int)Round(lengths));
        return (count, Math.Min(PieceSpecks, (int)Round(LaneGrains*lengths/count/Pieces)));
    }
    readonly List<(int ring, int stretch, int piece)> dustInView = new();
    readonly List<int> starsInView = new();
    const int DustBudget = 32000;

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
        frameWatch.Lap("Afterglow: the rest (thread, track, keys)");
        if (inMemory) Raylib.SetMouseCursor(pointerHand?MouseCursor.PointingHand:spinning?MouseCursor.ResizeAll:MouseCursor.Default);
    }

    /// <summary>The info window "What remains?", like the web's: three short paragraphs and a button back to the stars.</summary>
    void DrawGuide(float w, float h)
    {
        Raylib.DrawRectangle(0, 0, (int)w + 1, (int)h + 1, FadedUi(new Color(3, 9, 25, 153)));
        float pw = MathF.Min(440, w * .9f), inner = pw - 60;
        string[] paragraphs =
        {
            L($"Jedes abgeschlossene Leben bleibt als Stern: die jüngsten innen, die älteren auf immer weiteren Bahnen. Ganz außen liegen die {Mind.ChildhoodLives} allerersten in einer kleinen Wiege, die Kindheitserinnerungen. Eine goldene Umlaufbahn kennzeichnet deine eigenen Leben. Ziehe am Himmel, um ihn zu drehen. Das Mausrad holt ihn näher oder rückt ihn weiter weg.",
              $"Every completed life stays as a star: the latest innermost, the earlier ones on ever wider orbits. Farthest out lie the very first {Mind.ChildhoodLives} in a small cradle, the childhood memories. A gold orbit marks each of your own lives. Drag the sky to turn it. The mouse wheel brings it nearer or moves it farther away."),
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

    /// <summary>Moves the view: the zoom follows the wheel softly, the middle of the picture the chosen star.</summary>
    void StepSkyView(float dt)
    {
        skyZoomGoal = Math.Clamp(skyZoomGoal, ZoomOut, ZoomIn);
        for (int k = 0; k < 3; k++) laneIn[k] = skySettled ? Approach(laneIn[k], k < laidRings, dt/1.4f) : k < laidRings ? 1 : 0;
        float zoom = skySettled ? Exp(Log(skyZoom) + (Log(skyZoomGoal)-Log(skyZoom))*(1-Exp(-8*dt))) : skyZoomGoal;
        skyHome = skySettled ? Exp(Log(skyHome) + (Log(Home)-Log(skyHome))*(1-Exp(-8*dt))) : Home;
        var goal = Vector2.Zero;
        if (Tracks.Count > 0 && starIndex < starFlat.Length)
        {
            // While the orbit of the chosen star fits into the picture, the Mind stays in the middle.
            // Nearer than that the picture moves over to the star.
            float fits = Min(skyHome, FitZoom(starRing[starIndex]));
            goal = starFlat[starIndex]*Ramp(Log(zoom/fits)/Log(1.6f));
        }
        skyShift = skySettled ? skyShift + (goal-skyShift)*(1-Exp(-5*dt)) : goal;
        skyZoom = zoom;
        bool away = Rings > 3 || skyZoom > skyHome*1.01f || skyShift.LengthSquared() > .01f;
        skyAway = skySettled ? Approach(skyAway, away, dt/.4f) : away ? 1 : 0;
        skySettled = true;
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    void DrawMemoryOrbits(float w, float h, int previewMoment)
    {
        float dt=Min(.08f, Raylib.GetFrameTime()), t=skyTime;
        var middle = new Vector2(w/2, (h-145)*.51f);
        var tilt = Matrix3x2.CreateRotation(-.136f-.025f*Cos(t*.09f));
        float v = inclination+.02f*Sin(.135f*t);
        LayOutSky();
        int rings = ringCos.Length;
        for (int k=0; k<rings; k++)
        {
            (ringSin[k], ringCos[k]) = SinCos(spin + t*Turn(k));
            // The lean of the orbits turns with the sky under the hand, not with the stars: they wander along it.
            // From orbit to orbit it is turned a little further, so the whole leans like a spiral.
            (ringLeanSin[k], ringLeanCos[k]) = SinCos(spin + .8f*Log(Radius(k)));
        }
        // Where a point of orbit k lies in the flat picture, in units of the sky and seen from the Mind.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
        Vector2 Flat(int k, float x, float y, float z)
        {
            float fx = ringCos[k]*x-ringSin[k]*y, fy = ringSin[k]*x+ringCos[k]*y;
            if (ringLoose[k] > 0)
            {
                float r = Sqrt(fx*fx+fy*fy);
                if (r > 0)
                {
                    float lean = 1 + ringLoose[k]*Lean((fx*ringLeanCos[k]+fy*ringLeanSin[k])/r, (fy*ringLeanCos[k]-fx*ringLeanSin[k])/r);
                    fx *= lean; fy *= lean;
                }
            }
            return Vector2.Transform(new Vector2(fx, -fy*v-z), tilt);
        }
        for (int i=0; i<starFlat.Length; i++) starFlat[i] = Flat(starRing[i], starPlace[i].X, starPlace[i].Y, starPlace[i].Z);
        StepSkyView(dt);
        float unit = Min(w/24.2f,(h-152)/14.6f)*skyZoom;
        var center = middle - unit*skyShift;   // the Mind
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
        Vector2 Project(int k, Vector3 p) => center + unit*Flat(k, p.X, p.Y, p.Z);
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
        bool Seen(Vector2 p, float reach) => p.X > -reach && p.X < w+reach && p.Y > -reach && p.Y < h+reach;
        for (int i=0; i<starFlat.Length; i++) starPoints[i] = center + unit*starFlat[i];

        // The part of the sky in the picture, as radii of orbits: only those orbits are looked at.
        float nearest = float.MaxValue, farthest = 0;
        Matrix3x2.Invert(tilt, out var upright);
        for (int j=0; j<32; j++)
        {
            float u = j%8/8f;
            var edge = (j/8) switch { 0 => new Vector2(u*w,0), 1 => new Vector2(w,u*h), 2 => new Vector2(w-u*w,h), _ => new Vector2(0,h-u*h) };
            var e = Vector2.Transform((edge-center)/unit, upright);
            float radius = Sqrt(e.X*e.X + e.Y*e.Y/(v*v));
            nearest = Min(nearest, radius); farthest = Max(farthest, radius);
        }
        if (Seen(center, 0)) nearest = 0;
        float slack = 3 + 2/v;
        int firstRing = Math.Max(3, (int)Ceiling(2 + ((nearest-slack)/(1+LeanMost)-Radii[2])/3)), lastRing = Math.Min(rings-1, (int)Floor(2 + ((farthest+slack)/(1-LeanMost)-Radii[2])/3));

        frameWatch.Lap("Afterglow: laying out");
        // From afar a part of the dust stands for all of it, and never more grains than the picture can carry.
        dustInView.Clear();
        int inView = 0;
        bool inner = nearest-slack < Radii[2];
        if (inner) inView += Math.Min(3, Rings)*LaneGrains;
        for (int k=firstRing; k<=lastRing; k++)
        {
            var (count, specks) = Dust(k);
            if (ringShare[k] < .02f) continue;
            float radius = Radius(k), reach = unit*(1.2f*PI*radius/(count*Pieces) + 2.4f);
            for (int m=0; m<count; m++)
            for (int piece=0; piece<Pieces; piece++)
            {
                if (!Seen(Project(k, OrbitPoint(k, 1.3f*k + Tau*(m+(piece+.5f)/Pieces)/count, radius)), reach)) continue;
                dustInView.Add((k,m,piece));
                inView += specks;
            }
        }
        float share = Math.Clamp(Pow(skyZoom,1.3f), .02f, 1);
        if (inView*share > DustBudget) share = DustBudget/(float)inView;
        float grainSize = Math.Clamp(Sqrt(skyZoom), .85f, 1.5f);
        float lineLight = Math.Clamp(.25f + skyZoom, .4f, 1);

        // Dust, orbit lines and the light and bodies of far stars are tens of thousands of small shapes:
        // each kind is gathered and handed to the graphics card in one go (see QuadBatch.cs).
        PrepareSkyBatches();
        BeginAdditive();
        // Of the three inner orbits only those are there that hold a star; a new one comes up softly.
        if (inner) for (int k=0; k<3; k++)
        {
            float there = Smooth(laneIn[k]);
            if (there <= 0) continue;
            var lane = grains.Value[k];
            int shown = (int)(lane.Length*share);
            for (int j=0; j<shown; j++)
            {
                var point = Project(k, lane[j].Local);
                if (Seen(point, 2)) dustBatch.Square(point,lane[j].Size*grainSize,there < 1 ? Alpha(lane[j].Tint,there) : lane[j].Tint);
            }
        }
        int lit = -1;
        float waveSin = 0, waveCos = 0, waveSin2 = 0, waveCos2 = 0;
        Color tint = default;
        foreach (var (k, m, piece) in dustInView)
        {
            var (count, specks) = Dust(k);
            float radius = Radius(k), start = 1.3f*k;
            if (k != lit)
            {
                lit = k;
                tint = Alpha(RingTint(k), ringShare[k]);
                (waveSin, waveCos) = SinCos(k);
                (waveSin2, waveCos2) = SinCos(2*k);
            }
            var stretch = stretches.Value[(k+m)%3];
            int from = piece*PieceSpecks, shown = Math.Max(1, (int)(specks*share));
            for (int j=from; j<from+shown; j++)
            {
                var speck = stretch[j];
                // The same wave as OrbitPoint, worked out from one sine and cosine.
                var (sin, cos) = SinCos(start + Tau*(m+speck.Along)/count);
                float sin2 = 2*sin*cos, cos2 = cos*cos-sin*sin, sin3 = sin*(3-4*sin*sin), cos3 = cos*(4*cos*cos-3);
                float r = radius + speck.Out;
                var point = center + unit*Flat(k, r*cos, r*sin,
                    speck.Up + .22f*(sin2*waveCos+cos2*waveSin) + .12f*(sin3*waveCos2+cos3*waveSin2));
                if (!Seen(point, 2)) continue;
                dustBatch.Square(point, speck.Size*grainSize,
                    Alpha(Mix(tint, Violet, speck.Violet), speck.Light*ringShare[k]));
            }
        }
        dustBatch.Draw();
        frameWatch.Lap("Afterglow: dust");
        // The lines of the orbits after all the dust: one kind of shape at a time is drawn in one go.
        if (inner) for (int k=0; k<3; k++)
        {
            float there = Smooth(laneIn[k]);
            if (there <= 0) continue;
            var prev = Project(k, OrbitPoint(k,0,Radii[k]));
            for (int j=1; j<=240; j++)
            {
                var p = Project(k, OrbitPoint(k,j*Tau/240,Radii[k]));
                lineBatch.Line(prev,p,1,Alpha(Bands[k],(.17f+.08f*Sin(j*Tau/120))*lineLight*there)); prev=p;
            }
        }
        lit = -1;
        foreach (var (k, m, piece) in dustInView)
        {
            int count = Dust(k).stretches;
            float radius = Radius(k), start = 1.3f*k;
            if (k != lit) { lit = k; tint = RingTint(k); }
            float light = lineLight*ringShare[k];
            float a0 = start + Tau*(m+piece/(float)Pieces)/count, step = Tau/(count*Pieces);
            int parts = skyZoom > .45f ? 4 : 1;
            var prev = Project(k, OrbitPoint(k,a0,radius));
            for (int j=1; j<=parts; j++)
            {
                float a = a0 + step*j/parts;
                var p = Project(k, OrbitPoint(k,a,radius));
                lineBatch.Line(prev,p,1,Alpha(tint,(.17f+.08f*Sin(2*a))*light)); prev=p;
            }
        }
        lineBatch.Draw();
        EndAdditive();
        if (Tracks.Count > 0)
        {
            DrawEchoes(previewMoment);
            float mix=Smooth(memoryMix);
            float figure = Min(w/24.2f,(h-152)/14.6f);
            if (priorStar>=0)
            {
                if (priorStar!=shownStar) DrawMemoryThread(center,priorStar,priorMoment,priorAge,1-mix);
                DrawRecollection(center,figure,priorStar,priorMoment,priorAge,1-mix);
            }
            DrawMemoryThread(center,shownStar,shownMoment,echoAge,StarWeight(shownStar));
            DrawRecollection(center,figure,shownStar,shownMoment,lastAge,mix);
        }
        float pulse = Tracks.Count > 0 ? .45f*Exp(-Pow((echoAge-1.68f)*2.65f,2)) : 0;
        // In a young sky, seen from nearer, the Mind is not as much larger as its orbits are.
        float mindSize = unit*.91f/Sqrt(skyHome);
        if (Seen(center, mindSize*4.4f)) SceneMind(center,mindSize,1,.17f+pulse,t);

        frameWatch.Lap("Afterglow: orbit lines");
        // Stars: first all their light in one go, then their bodies and marks, at last what belongs to the pointer.
        float size = StarSize, frame = Min(.06f,Raylib.GetFrameTime());
        // From near a star is drawn as it always was. From the middle distance, where hundreds are in the picture,
        // its light comes from one soft texture, and from afar it is a glow and a dot.
        bool whole = size >= .62f, fine = size >= .9f;
        int hover=kinPreview>=0 ? kinPreview : NearStar();
        FollowKin(hover,frame);
        starsInView.Clear();
        for (int i=0; i<Tracks.Count; i++)
        {
            if (Seen(starPoints[i], 12+34*size)) starsInView.Add(i);
            else if (i!=hover && starHover[i]>0) starHover[i]=Approach(starHover[i],false,frame/.22f);
        }
        float StarRadius(int i) => size*starScale[i]*(4.5f+2*Min(1,(float)Tracks[i].Life.Insight/42))*(.96f+.09f*Sin(t*1.7f+i*2.7f));
        void Halo(Vector2 p, float r, Color c, float a) => haloBatch!.Sprite(p, r, Alpha(c,a));
        BeginAdditive();
        foreach (int i in starsInView)
        {
            var p=starPoints[i]; var colour=starTints[i];
            float r=StarRadius(i), light=starLight[i];
            if (fine)
            {
                Raylib.DrawCircleGradient(p,r*6,Alpha(colour,.335f*light),Alpha(colour,0));
                Raylib.DrawCircleGradient(p,r*2.7f,Alpha(colour,.335f*light),Alpha(colour,0));
                Raylib.DrawCircleGradient(p,r*2.6f,Alpha(colour,.45f*light),Alpha(colour,0));
                Raylib.DrawCircleGradient(p,r*1.17f,Alpha(colour,.45f*light),Alpha(colour,0));
            }
            else if (whole) { Halo(p,r*5.4f,colour,.5f*light); Halo(p,r*2.5f,colour,.8f*light); }
            else Halo(p,Max(2.4f,r*(2.5f+4.5f*size)),colour,.68f*light);
        }
        // The small light that travels on the gold orbit of an own life.
        if (whole) foreach (int i in starsInView)
        {
            if (!Tracks[i].IsThis) continue;
            var p=starPoints[i]+size*new Vector2(24.1f,-9.75f);
            if (fine)
            {
                Raylib.DrawCircleGradient(p,9*size,Alpha(Gold,.4f),Alpha(Gold,0));
                Raylib.DrawCircleGradient(p,4.05f*size,Alpha(Gold,.4f),Alpha(Gold,0));
            }
            else Halo(p,8*size,Gold,.7f);
        }
        DrawKin(StarRadius,Seen,Halo);
        haloBatch.Draw();
        EndAdditive();
        frameWatch.Lap("Afterglow: light of the stars");
        // Then the bodies, one kind of shape after the other: rays, discs, the marks of own lives and of the childhood.
        if (whole) foreach (int i in starsInView)
        {
            var p=starPoints[i];
            float r=StarRadius(i);
            for (int j=0;j<4;j++)
            {
                float angle=j*Tau/4-.14f;
                rayBatch!.Line(p,p+new Vector2(Cos(angle),Sin(angle))*r*(j%2==0?3.6f:2.5f),1,Alpha(starTints[i],.65f*starLight[i]));
            }
        }
        rayBatch!.Draw();
        foreach (int i in starsInView)
        {
            var p=starPoints[i]; var colour=starTints[i];
            float r=StarRadius(i);
            if (fine) { Dot(p,r*.86f,colour); Dot(p,r*.62f,Ivory); }
            else if (whole)
            {
                discBatch.Sprite(p, r*.95f, colour);
                discBatch.Sprite(p, r*.7f, Ivory);
            }
            else
            {
                float d=Max(1.7f,r*1.9f);
                discBatch.Sprite(p, d/2, Alpha(Mix(colour,Ivory,.6f),.55f+.45f*starLight[i]));
            }
        }
        discBatch.Draw();
        foreach (int i in starsInView)
        {
            if (wingStars.Contains(i)) DrawWingStar(starPoints[i],whole ? 20*Max(size,.55f) : Max(1.7f,StarRadius(i)*1.9f)*.5f+4.5f,whole ? 1 : .8f);
            if (!Tracks[i].IsThis && !Tracks[i].Childhood && Tracks[i].Rarity == Rarity.None) continue;
            var p=starPoints[i];
            if (Tracks[i].Rarity != Rarity.None) DrawRareStar(p,whole ? 20*Max(size,.55f) : Max(1.7f,StarRadius(i)*1.9f)*.5f+4.5f,whole ? 1 : .8f);
            if (whole)
            {
                if (Tracks[i].IsThis) DrawOwnOrbit(p,size);
                if (Tracks[i].Childhood) DrawCradle(p,size);
            }
            else
            {
                // From afar own lives keep a touch of gold, childhood memories of rose.
                float d=Max(1.7f,StarRadius(i)*1.9f);
                if (Tracks[i].IsThis) Raylib.DrawRing(p,d*.5f+1.7f,d*.5f+2.7f,0,360,16,Alpha(Gold,.9f));
                if (Tracks[i].Childhood) Arc(p,d*.5f+(Tracks[i].IsThis?4.6f:2.6f),1.3f,25,155,Alpha(Cradle,.95f));
            }
        }
        float mark=Max(size,.55f);
        foreach (int i in starsInView)
        {
            var p=starPoints[i]; var colour=starTints[i];
            starHover[i]=Approach(starHover[i],i==hover,frame/.22f);
            float focus=StarWeight(i), over=Smooth(starHover[i]);
            if (focus+over<=0) continue;
            Ring(p,(15+2*Max(over,focus))*mark,1.2f,Alpha(Mix(colour,Ivory,focus),Max(over,focus)));
            if(focus>0) for(int j=0;j<36;j++)
                Dot(p+22*mark*new Vector2(Cos(j*Tau/36),Sin(j*Tau/36)),.85f,Alpha(colour,.85f*focus));
            float lift=27+21*mark;
            if(over>0) Centered(Tracks[i].Life.LifePath,Math.Clamp(p.X,135,w-135),p.Y-lift,15,Alpha(Ivory,over));
            if(over>0 && Tracks[i].Childhood) Centered(ChildhoodMemory,Math.Clamp(p.X,135,w-135),p.Y-lift-18,12,Alpha(Cradle,over));
            if(over>0 && Tracks[i].Rarity != Rarity.None) Centered(Rare.Of(Tracks[i].Rarity).Name,Math.Clamp(p.X,135,w-135),p.Y-lift-(Tracks[i].Childhood ? 34 : 18),12,Alpha(RareGold,over));
        }
        if(hover>=0) pointerHand=true;

        frameWatch.Lap("Afterglow: bodies of the stars");
        // Where the sky reaches down behind the words, it grows dark so that they stay readable.
        float veil=Smooth(skyAway);
        if (veil>0)
        {
            var night=new Color(4,5,14,255);
            Raylib.DrawRectangleGradientV(0,(int)h-300,(int)w+1,100,Alpha(night,0),Alpha(night,.9f*veil));
            Raylib.DrawRectangle(0,(int)h-200,(int)w+1,201,Alpha(night,.9f*veil));
            Raylib.DrawRectangleGradientV(0,0,(int)w+1,150,Alpha(night,.7f*veil),Alpha(night,0));
        }
    }

    // The inclined gold orbit stays distinct from the round selection and echo rings.
    void DrawOwnOrbit(Vector2 p, float size=1)
    {
        Vector2 At(float a)
        {
            float x=26*size*Cos(a), y=9*size*Sin(a);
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
        Dot(At(0),2.45f*size,Gold);   // its glow is drawn with the light of the stars
    }

    // A childhood memory lies in a small cradle: a pale crescent below the star, thin at its ends.
    void DrawCradle(Vector2 p, float size=1)
    {
        Vector2 At(float u)
        {
            float a=PI*(.13f+.74f*u);
            return p+13*size*new Vector2(Cos(a),Sin(a));
        }
        var previous=At(0);
        for (int k=1;k<=18;k++)
        {
            var next=At(k/18f);
            float body=Sin(PI*(k-.5f)/18);
            Line(previous,next,(.8f+1.7f*body)*Max(size,.7f),Alpha(Cradle,.5f+.45f*body));
            previous=next;
        }
    }

    // The same shape as the living gesture, now sketched in loose stardust.
    void DrawRecollection(Vector2 center, float unit, int index, int moment, float age, float weight)
    {
        if (age >= 4.8f) return;
        var life = Tracks[index];
        var e = life.Events[moment];
        var shape = Picture(life.Alien,e,life.Signs,1,life.LifeId);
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
    // The stories of a life are looked up when its star is first shown.
    readonly Dictionary<int,List<StoryArc>> storyArcs = new();
    StoryArc? pressedStory, hoveredStory;

    List<StoryArc> Arcs(int index)
    {
        if (storyArcs.TryGetValue(index, out var arcs)) return arcs;
        var track = Tracks[index];
        arcs = new List<StoryArc>();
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
        return storyArcs[index]=arcs;
    }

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
        foreach (var arc in Arcs(starIndex))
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
        // The symphony of the Mind (see SymphonyView.cs).
        rx -= 54;
        if (SymphonyKey(rx)) rx -= 54;
        // The rare realities of the archive (see RareView.cs).
        RareKey(rx);
        bool hoverTrack=previewMoment>=0;
        float dt=Min(.05f,Raylib.GetFrameTime());
        UpdateSymphony(dt);
        DrawSymphony(w);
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
            if (title>0)
                Centered((track.Childhood ? ChildhoodMemory+"   ·   " : "")+$"{track.Life.Reality}   ·   {track.Life.LifePath}",mid,y-116-lift,16,Alpha(track.IsThis ? Gold : Mix(starTints[index],Ivory,.48f),title));
            if (title>0 && track.Rarity != Rarity.None)
            {
                var rule=Wrap(RareLine(track),13,Min(TrackWidth+160,w-40),2);
                for (int row=0;row<rule.Count;row++) Centered(rule[row],mid,y-140-lift-17*(rule.Count-1-row),13,Alpha(RareGold,.92f*title));
            }
            if (count>0 && track.Rarity == Rarity.None && WingLine(track,moment) is { } way)
            {
                var rows=Wrap(way,13,Min(TrackWidth+160,w-40),2);
                for (int row=0;row<rows.Count;row++) Centered(rows[row],mid,y-140-lift-17*(rows.Count-1-row),13,Alpha(WingInk(e.Wing is { ByHand: true }),.92f*count));
            }
            // Connectedness, an ability of the Mind: this moment goes on with a story that began in another reality.
            if (count>0 && e.Handed && e.Origin is { } began)
            {
                var source=Tracks.FirstOrDefault(t => t.LifeId == began.LifeId);
                string told=source != null ? L($"Setzt eine Geschichte fort, die in {source.Life.Reality} begann", $"Goes on with a story that began in {source.Life.Reality}")
                                         : L("Setzt eine Geschichte fort, die in einer anderen Realität begann", "Goes on with a story that began in another reality");
                Centered(told,mid,y-140-lift,13,Alpha(StoryTint,.92f*count));
            }
            void Quote(Txt text,float shown,float since)
            {
                if (shown<=0) return;
                string quote=L($"„{text}“",$"“{text}”");
                int size=TextWidth(quote,26)>TrackWidth ? 19 : 26, glyph=0;
                var lines=Wrap(quote,size,TrackWidth,3);
                for(int j=0;j<lines.Count;j++)
                {
                    float row=y-60-lift+(j-lines.Count*.5f)*(size+4);
                    MemoryQuote(lines[j],mid,row,size,shown,ref glyph,since);
                }
            }
            // A child had only a few words for it: while the memory is looked at, they become the whole line.
            if (Grown(e.Text) is { } whole)
            {
                Quote(e.Text,weight*(1-Smooth(Math.Clamp((age-GrownAt)/.8f,0,1))),age);
                Quote(whole,weight*Smooth(Math.Clamp((age-GrownAt-.35f)/.6f,0,1)),age-GrownAt-.35f);
            }
            else Quote(e.Text,weight,age);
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
            previewShape=Picture(life.Alien,life.Events[previewMoment],life.Signs,1,life.LifeId);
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
                // A small decision and its late effects carry a butterfly where an echo has its dot (see WingView.cs).
                if (track.Events[j].Wing is { } wing)
                {
                    int partner=WingPartner(track,moment);
                    float near=j==moment || j==partner ? 1 : linkedTicks.TryGetValue((index,j),out var linked) ? Smooth(linked.Light) : 0;
                    var at=new Vector2(At(j),y+18);
                    if (near>0) Glow(at,11,WingInk(wing.ByHand),.5f*near*opacity);
                    Butterfly(at,5.2f+1.6f*near,.8f,FadedUi(Alpha(Mix(WingInk(wing.ByHand),Ivory,.5f*near),opacity*(.72f+.28f*near))),.15f);
                }
                else if (linkedTicks.TryGetValue((index,j),out var tick))
                {
                    float lit=Smooth(tick.Light);
                    var point=new Vector2(At(j),y+17);
                    var echo=tick.Gift ? Bands[0] : Bands[2];
                    if (lit>0) Glow(point,9,echo,.54f*lit*opacity);
                    Dot(point,1.8f+.85f*lit,Alpha(Mix(echo,Ivory,.76f*lit),opacity));
                }
            }
            foreach (var arc in Arcs(index))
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
        var bar=new Rectangle(x,y,cell*4+peakWidth+10,h);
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
        DrawWingButton(bar.X+bar.Width+8,y,h);
        DrawGiftButton(x+5+cell*3+peakWidth,y,cell,h);
    }

    float storyButtonFade, storyButtonActive;
    int storyButtonCount, storyButtonPart;

    void DrawStoryButton(float x,float y,float h)
    {
        List<int>? parts=null;
        foreach (var arc in Arcs(starIndex))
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
