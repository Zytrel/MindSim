// The book of discoveries on the screen: a sky that fills with stars (see Book.cs). It lies over the world like the
// proof, the world goes on behind it, and a star that is discovered while the book is open appears at once.
using System.Globalization;
using System.Numerics;
using Raylib_cs;

namespace MindSim;

partial class View
{
    Book book = new();
    Scout? scout;
    bool bookOpen;
    float bookFade, bookTime, bookGlow, bookCardFade;
    int bookNewFrom;                 // the discoveries from this one on were new when the book was opened
    readonly HashSet<string> galleryNew = new(StringComparer.Ordinal);   // the drawings that are new while the gallery is shown
    readonly HashSet<string> galleryFront = new(StringComparer.Ordinal); // those that were new when it was opened: they hang in front
    (int, Book?) sketchesSeen;
    int wishNewFrom;                 // the wishes that came true from this one on were new when the wishes were opened
    Discovery? bookCard;             // the star whose card is shown (it keeps it while it fades out)
    double bookSoundAt = -100;

    // Where the open book is kept: −1 nowhere yet, 0 with the app, N with collection N of the local AI.
    int bookHome = -1, bookWritten, trailWritten;
    double bookWrittenAt;
    /// <summary>When the sky last glowed for a quiet light (in viewTime), long ago if never.</summary>
    float lightAt = -100;
    Mind? bookMind;
    readonly Page bookPage = new();

    static string BookFile(int home) => home > 0
        ? Path.Combine(LocalAi.Home, "collections", $"book-{home}.json")
        : Path.Combine(Environment.GetEnvironmentVariable("MINDSIM_AI_HOME") is { Length: > 0 } trial ? trial
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MindSim"), "book.json");

    /// <summary>A new Mind (or the one of a kept world) is watched from now on: what happens there for the first time goes into the book.</summary>
    void WatchBook()
    {
        double begun = Raylib.GetTime();
        scout = new Scout(mind, book)
        {
            // A wish has come true: the sky glows softly once, in another light than for a quiet light, and a quiet chord sounds.
            Came = _ =>
            {
                bookGlow = 1;
                if (!IntroDone) return;
                wishAt = viewTime;
                audio.Play(Sfx.Light, bookOpen ? .45f : .7f, 0, 1.19f);
                bookSoundAt = Raylib.GetTime();
            },
            // A memory has found its place in the sky: the button of the book glows. When a constellation forms, the sky
            // glows softly once, in a pale silver, and a quiet chord sounds.
            Placed = _ => bookGlow = 1,
            // Something has arisen far out: the small star on the "Overview" button glows, nothing else.
            Arose = (_, _) => expanseGlow = 1,
            // A memory you gave has come up in a child: the small star on the "Afterglow" button glows, nothing else.
            Passed = (_, _, _) => afterglowGlow = 1,
            // A rare reality has come home and stays in the archive: the same small star glows.
            Visited = _ => afterglowGlow = 1,
            // A decision you made has had its late effect: the same small star glows.
            Rippled = (_, _, _) => afterglowGlow = 1,
            // An ability of the Mind has awoken: the sky glows softly once, in a pale violet, and a quiet chord sounds.
            Awoke = (kind, _) => AbilityAwoke(kind),
            Formed = _ =>
            {
                if (!IntroDone) return;
                asterismAt = viewTime;
                audio.Play(Sfx.Light, bookOpen ? .45f : .7f, 0, .84f);
                bookSoundAt = Raylib.GetTime();
            },
            Made = d =>
            {
                bookGlow = 1;
                double now = Raylib.GetTime();
                // A quiet light (see Lights.cs): the sky glows softly once and a quiet chord sounds, nothing more.
                if (Book.Stars[d.Id].Group.Rare)
                {
                    if (!IntroDone) return;
                    lightAt = viewTime;
                    audio.Play(Sfx.Light, bookOpen ? .6f : 1);
                    bookSoundAt = now;
                    return;
                }
                if (d.Id.StartsWith("able.", StringComparison.Ordinal)) return;   // an ability has its own quiet sign (see AbilityView.cs)
                // A quiet note, and only now and then: never in the first rush of a new world, never twice within a minute.
                if (bookOpen || !IntroDone || now - begun < 90 || now - bookSoundAt < 60) return;
                bookSoundAt = now;
                audio.Play(Sfx.Chime, .3f, 0, .75f);
            },
        };
    }

    /// <summary>
    /// Once a frame. The book follows the world: with the local AI on it is the book of the open collection, otherwise
    /// the one of the app. A world that simply goes on under another roof (the local AI was just switched on and the
    /// collection had no world yet) takes its book along. Every change is written down at once, beside the picture.
    /// </summary>
    void KeepBook(float dt)
    {
        bookGlow = MathF.Max(0, bookGlow - dt / 6);
        if (bookOpen)
        {
            // What a part of the book holds is looked at once that part is shown, not before.
            bookTime += dt;
            if (bookPart == 0) book.Look();
            else if (bookPart == 1) { galleryNew.UnionWith(book.NewDrawings); book.LookAtGallery(); }
            else if (bookPart == 2) book.LookAtWishes();
            else if (bookPart == 4) book.LookAtUniverse();
        }
        DiscoverAround();
        WatchForHelp();
        if (!keepsWorld) return;   // a picture for checking keeps nothing
        int home = WorldKept ? LocalAi.Collection : 0;
        if (home != bookHome || mind != bookMind)
        {
            if (bookHome >= 0 && (book.Changes != bookWritten || book.TrailChanges != trailWritten)) WriteBook(wait: true);
            bookPage.Writing.Wait();
            bool goesOn = mind == bookMind && bookHome == 0 && home > 0 && !File.Exists(BookFile(home));
            if (!goesOn) { book = Book.Open(BookFile(home)); bookWritten = book.Changes; bookNewFrom = book.Found.Count; bookCard = null; }
            else bookWritten = -1;
            (bookHome, bookMind) = (home, mind);
            if (scout != null) scout.Book = book;
        }
        if (WorldKept && (LocalAi.SketchesMade, book) != sketchesSeen)
        {
            sketchesSeen = (LocalAi.SketchesMade, book);
            book.Sketched(LocalAi.SketchMarks());
        }
        // A discovery is written down at once, the trail of the lights (which grows with every life) once a minute.
        if (book.Changes != bookWritten || (book.TrailChanges != trailWritten && Raylib.GetTime() - bookWrittenAt > 60)) WriteBook();
    }

    /// <summary>Writes the book down beside the picture. While the last writing is still under way it waits for the next frame ("wait": for the writing itself).</summary>
    void WriteBook(bool wait = false)
    {
        if (bookPage.Busy) { if (!wait) return; bookPage.Writing.Wait(); }
        bookWritten = book.Changes; trailWritten = book.TrailChanges; bookWrittenAt = Raylib.GetTime();
        bookPage.Keep(BookFile(bookHome), bookPage.Json(book.Write, indented: true));
    }

    /// <summary>At the end of the app: whatever is still being written is finished first.</summary>
    void CloseBook()
    {
        if (keepsWorld && bookHome >= 0 && (book.Changes != bookWritten || book.TrailChanges != trailWritten)) WriteBook(wait: true);
        bookPage.Writing.Wait();
    }

    void ToggleBook()
    {
        bookOpen = !bookOpen;
        if (!bookOpen) return;
        proof = false; help = false; ai = false;
        bookTime = 0; bookCard = null; bookCardFade = 0;
        TurnBook(bookPart);
    }

    /// <summary>A part of the book is opened: what is new in it stays marked for as long as it is shown.</summary>
    void TurnBook(int part)
    {
        bookPart = part;
        universeLarge = false;
        if (part == 0) bookNewFrom = book.Seen;
        if (part == 1) { galleryPick = null; galleryNew.Clear(); galleryNew.UnionWith(book.NewDrawings); galleryFront.Clear(); galleryFront.UnionWith(galleryNew); }   // the gallery begins with what was drawn last, and plays its story once
        if (part == 2) { wishPick = null; wishPage = 0; wishNewFrom = book.WishesSeen; }
        if (part == 3) { bookTime = 0; memoryNewFrom = book.RememberedSeen; memoryCard = null; memoryCardFade = 0; }
    }

    // ---- what the view itself sees for the first time: the Minds in the distance, the breath in unison, the local AI

    double discoverAroundAt;

    void DiscoverAround()
    {
        if (scout == null || !IntroDone || Raylib.GetTime() - discoverAroundAt < 1) return;
        discoverAroundAt = Raylib.GetTime();
        var balls = community.Balls;
        if (balls.Skip(1).FirstOrDefault(b => b.Present) is { } arrived) scout.Note("mind.arrival", arrived.Name);
        if (balls.All(b => b.Present)) scout.Note("mind.circle");
        if (balls.Count(b => b.Present) > 1 && community.AverageSkill >= .5) scout.Note("mind.practised");
        if (unison > .5f) scout.Note("bond.unison");
        if (marksNow is { } marks)
        {
            for (int k = 1; k <= Math.Min(marks.Speech, 4); k++) scout.Note("ai.speech" + k);
            if (marks.Drawn > 0) scout.Note("ai.drawing");
            for (int k = 1; k <= Math.Min(marks.Hand, 3); k++) scout.Note("ai.hand" + k);
        }
    }

    /// <summary>An interaction between two Minds has arrived.</summary>
    void DiscoverInteraction(Interaction s)
    {
        if (scout == null || !s.Hit) return;
        scout.Note("mind.hit", s.Sender.Subject, s.Text);
        if (s.Strength is >= .6 and <= 1.4) scout.Note("mind.right", s.Sender.Subject, s.Text);
        if (s.Sender.IsYou) scout.Note("mind.yours", s.Target.Name, s.Text);
        if (s.Target.IsYou) scout.Note("mind.reached", s.Sender.Name, s.Text);
    }

    // ---- the sky of the book

    static string When(DateTime t) => Lang.English ? t.ToString("d MMM yyyy, HH:mm", CultureInfo.InvariantCulture) : t.ToString("dd.MM.yyyy, HH:mm", CultureInfo.InvariantCulture);
    static string Day(DateTime t) => Lang.English ? t.ToString("d MMM yyyy", CultureInfo.InvariantCulture) : t.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

    /// <summary>The pale colour of a constellation: each has its own, none is loud.</summary>
    static Color StarTint(Book.Constellation group) => Mix(Raylib.ColorFromHSV(Book.Chance(group.Id, 5) * 360, .42f, 1), Ivory, .45f);

    void DrawBook()
    {
        int w = LogicalWidth, h = LogicalHeight;
        Raylib.DrawRectangle(0, 0, w + 2, h + 2, new Color(3, 4, 12, (int)(249 * drawFade)));
        uiAreasNew.Add(new Rectangle(0, 0, w, h));
        const float Top = 92, Bottom = 46;
        float scale = MathF.Min(w / 3.5f, (h - Top - Bottom) / 1.92f);
        var middle = new Vector2(w / 2f, Top + (h - Top - Bottom) / 2f);
        Vector2 At(Book.Star s) => middle + s.Place * scale;
        // In a small window the stars lie closer together, so they are drawn finer.
        float fine = Math.Clamp(scale / 330, .5f, 1);

        // The book has four parts: the sky of the discoveries, the gallery of the drawings (GalleryView.cs), the wishes
        // (WishView.cs) and the constellations from memories (AsterismView.cs).
        // The fifth part is the personal universe: the sky all of this has made (UniverseView.cs).
        bool gallery = bookPart == 1, wishes = bookPart == 2, memories = bookPart == 3, cosmos = bookPart == 4;
        string[] parts = { L("Der Himmel", "The sky"), L("Die Galerie", "The gallery"), L("Die Wünsche", "The wishes"), L("Die Erinnerungen", "The memories"), L("Das Universum", "The universe") };
        var wide = parts.Select(p => MathF.Max(w < 1100 ? 84 : 104, TextWidth(p, 15) + (w < 1100 ? 18 : 30))).ToArray();
        float tabs = w - 48 - 22 - 16 - wide.Sum() - 24;
        float TabAt(int k) => tabs + wide.Take(k).Sum() + 8 * k;
        Text(Caps(gallery ? L("Die Galerie des Geistes", "The gallery of the Mind") : wishes ? L("Wünsche an den Geist", "Wishes to the Mind")
                  : memories ? L("Sternbilder aus Erinnerungen", "Constellations from memories") : cosmos ? L("Ein persönliches Universum", "A universe of its own")
                  : L("Das Buch der Entdeckungen", "The book of discoveries")), 30, 24, 13, Gold);
        string about = gallery ? L("Wie der Geist seine Symbole zeichnen lernt", "How the Mind learns to draw its symbols")
                     : wishes ? L("Was du dem Geist mitgibst", "What you give the Mind to take along")
                     : memories ? L("Was die Leben nach Hause gebracht haben", "What the lives have brought home")
                     : cosmos ? (Universe.Stage(universe.Depth) == 0 ? L("Noch ist dieser Himmel schlicht. Mit jedem Leben wird er mehr der eigene.", "This sky is still plain. With every life it becomes more its own.")
                                : Universe.Stage(universe.Depth) == 1 ? L("Dieser Himmel beginnt, der eigene zu werden", "This sky begins to become its own")
                                : Universe.Stage(universe.Depth) == 2 ? L("Dieser Himmel trägt die Züge dieses Geistes", "This sky bears the features of this Mind")
                                : L("Diesen Himmel gibt es nur einmal", "There is this sky only once"))
                     : L("Was der Geist zum ersten Mal hervorgebracht hat", "What the Mind has brought forth for the first time");
        float aboutSize = TextWidth(about, 22) <= tabs - 46 ? 22 : 17;
        Text(Shorten(about, aboutSize, tabs - 46), 30, 46 + (22 - aboutSize) * .7f, aboutSize, Ivory);
        // A part that holds something new carries the small star of the book's button until it is opened.
        for (int k = 0; k < parts.Length; k++)
        {
            if (Button(TabAt(k), 33, wide[k], 30, parts[k], bookPart == k) && bookPart != k) TurnBook(k);
            bool news = k switch { 0 => book.Unseen > 0, 1 => book.GalleryNews, 2 => book.WishNews, 3 => book.MemoryNews, _ => book.UniverseNews };
            if (news && bookPart != k) NewMark(TabAt(k) + wide[k] - 8, 33 + 7);
        }
        (gallery, wishes, memories, cosmos) = (bookPart == 1, bookPart == 2, bookPart == 3, bookPart == 4);
        if (RoundButton(w - 48, 48, Glyph.Close, L("Schließen", "Close"))) bookOpen = false;
        if (gallery) { DrawGallery(); return; }
        if (wishes) { DrawWishes(); return; }
        if (cosmos) { DrawUniverse(); return; }
        if (memories) { DrawAsterisms(middle, scale, fine); return; }

        var found = book.Found;
        if (found.Count == 0)
        {
            string empty = L("Noch ist der Himmel leer. Was zum ersten Mal geschieht, wird hier ein Stern.", "The sky is still empty. Whatever happens for the first time becomes a star here.");
            Text(empty, (w - TextWidth(empty, 17)) / 2, middle.Y - 12, 17, Gray);
            return;
        }

        // How far every star has appeared: the known ones quickly in the order they were found, the new ones after
        // them one by one, and a star that is discovered while the book is open at that very moment.
        var shown = new Dictionary<Discovery, float>(found.Count, ReferenceEqualityComparer.Instance);
        var now = DateTime.Now;
        int known = Math.Min(bookNewFrom, found.Count);
        for (int j = 0; j < found.Count; j++)
        {
            float delay = j < known ? .15f + MathF.Min(j * .016f, 1.2f) : .15f + MathF.Min(known * .016f, 1.2f) + .5f + MathF.Min((j - known) * .22f, 3.5f);
            float byBook = settled ? 1 : Smooth(Math.Clamp((bookTime - delay) / .7f, 0, 1));
            float byAge = settled ? 1 : Smooth(Math.Clamp((float)(now - found[j].At).TotalSeconds / .9f, 0, 1));
            shown[found[j]] = MathF.Min(byBook, byAge);
        }

        // The lines of the constellations: every star is joined to the nearest earlier one of its kind.
        foreach (var (from, to) in book.Lines())
        {
            Book.Star a = Book.Stars[from.Id], b = Book.Stars[to.Id];
            float light = MathF.Min(shown[from], shown[to]);
            if (light <= 0) continue;
            Vector2 pa = At(a), pb = At(b), dir = Vector2.Normalize(pb - pa);
            if (Vector2.Distance(pa, pb) < 16 * fine) continue;
            Raylib.DrawLineEx(pa + dir * 7 * fine, pb - dir * 7 * fine, 1, Faded(Alpha(StarTint(a.Group), .2f * light)));
        }

        // The name of a constellation appears below it once two of its stars are there.
        foreach (var group in Book.Sky)
        {
            float light = 0; int stars = 0;
            foreach (var s in group.Stars)
                if (book.Of(s.Id) is { } d) { stars++; light = MathF.Max(light, shown[d]); }
            if (stars < 2 || light <= 0 || group.Rare) continue;
            string name = Caps(group.Name);
            var below = middle + (group.At + new Vector2(0, group.Radius + .035f)) * scale;
            float half = TextWidth(name, 10.5f) / 2;
            Text(name, Math.Clamp(below.X, half + 12, MathF.Max(half + 12, w - half - 12)) - half, below.Y, 10.5f, Alpha(Mix(StarTint(group), Gray, .5f), .5f * light));
        }

        Discovery? nearest = null;
        float reach = 15;
        for (int j = 0; j < found.Count; j++)
        {
            var d = found[j];
            var star = Book.Stars[d.Id];
            float light = shown[d];
            if (light <= 0) continue;
            var p = At(star);
            bool fresh = j >= known;
            var tint = fresh ? Mix(StarTint(star.Group), Gold, .6f) : star.Group.Rare ? Mix(Gold, Ivory, .45f) : StarTint(star.Group);
            float twinkle = 1 + .13f * MathF.Sin(viewTime * (.5f + Book.Chance(d.Id, 7)) + Book.Chance(d.Id, 8) * 6.28f);
            float size = (2.5f + (fresh ? .5f : 0)) * star.Size * (.55f + .45f * light) * (.4f + .6f * fine);
            if (!inputOff && Vector2.Distance(Mouse, p) is float away && away < reach) { reach = away; nearest = d; }
            float over = bookCard == d ? bookCardFade : 0;
            Raylib.DrawCircleGradient(p, size * (5.5f + 2 * over) * twinkle * (.5f + .5f * fine), Faded(Alpha(tint, (.2f + .16f * over + (fresh ? .08f : 0)) * light)), Alpha(tint, 0));
            if (star.Group.Rare)
            {
                // A quiet light: four fine rays that breathe slowly, and a brighter heart.
                float rays = size * (7 + 1.2f * MathF.Sin(viewTime * .7f + j) + 2 * over) * (.5f + .5f * fine);
                var ray = Faded(Alpha(Mix(tint, Color.White, .5f), .5f * light));
                foreach (var dir in new[] { Vector2.UnitX, Vector2.UnitY })
                {
                    Raylib.DrawLineEx(p - dir * rays, p + dir * rays, 1, Alpha(ray, .5f));
                    Raylib.DrawLineEx(p - dir * rays * .45f, p + dir * rays * .45f, 1, ray);
                }
                size *= 1.25f;
            }
            Raylib.DrawCircleV(p, size, Faded(Alpha(Mix(tint, Color.White, .55f + .3f * over), light)));
            // A new star is greeted by a ring that widens once and then stays as a faint halo breathing slowly.
            if (fresh)
            {
                float ring = Smooth(Math.Clamp(light * 1.4f, 0, 1)), breath = .5f + .5f * MathF.Sin(viewTime * 1.1f + j);
                Raylib.DrawRing(p, size + (5 + 4 * ring + breath) * fine, size + (5 + 4 * ring + breath) * fine + 1, 0, 360, 36, Faded(Alpha(Gold, (.16f + .14f * breath) * light)));
            }
        }

        string count = found.Count == 1 ? L("Eine Entdeckung", "One discovery") : L($"{found.Count} Entdeckungen", $"{found.Count} discoveries");
        string since = L($"{count} seit dem {Day(found[0].At)}", $"{count} since {Day(found[0].At)}");
        Text(since, 30, h - 34, 13, Dim);
        string latest = L("Zuletzt: ", "Latest: ") + Book.Stars[found[^1].Id].Title;
        Text(latest, w - 30 - TextWidth(latest, 13), h - 34, 13, Dim);

        // The card of the star under the mouse fades in; before it shows another star it fades out.
        float step = Raylib.GetFrameTime() / .22f;
        if (settled) { bookCard = nearest ?? bookCard; bookCardFade = bookCard != null && (nearest != null || bookCardFade > 0) ? 1 : 0; }
        else if (nearest != null && (bookCard == nearest || bookCardFade <= 0)) { bookCard = nearest; bookCardFade = MathF.Min(1, bookCardFade + step); }
        else bookCardFade = MathF.Max(0, bookCardFade - step);
        if (nearest != null) pointerHand = true;
        if (bookCard != null && bookCardFade > 0 && book.Has(bookCard.Id))
        {
            float old = drawFade;
            drawFade = old * Smooth(bookCardFade);
            DrawBookCard(bookCard, At(Book.Stars[bookCard.Id]));
            drawFade = old;
        }
    }

    void DrawBookCard(Discovery d, Vector2 p)
    {
        var star = Book.Stars[d.Id];
        int[][]? sketch = d.Id.StartsWith("sym.", StringComparison.Ordinal) ? SymbolPaths(d.Id[4..]) : null;
        const float Pad = 18, Sheet = 58;
        float w = 348, inner = w - 2 * Pad - (sketch != null ? Sheet + 14 : 0);
        var title = Wrap(star.Title, 17, inner);
        var line = d.Line is { } l && l.De.Length > 0 ? Wrap(L($"„{l.De}“", $"“{l.En}”"), 14, w - 2 * Pad, 4) : new List<string>();
        var meaning = star.Meaning is { } what ? Wrap(what, 14, w - 2 * Pad, 4) : new List<string>();
        var who = new List<string>();
        if (d.Who != null) who.Add(d.Who);
        if (d.Path != null) who.Add(d.Path);
        if (d.Cycle > 0) who.Add(L($"Zyklus {d.Cycle}", $"cycle {d.Cycle}"));
        string from = string.Join(" · ", who);
        float head = MathF.Max(20 + title.Count * 23, sketch != null ? Sheet : 0);
        float h = 14 + head + (meaning.Count > 0 ? 8 + meaning.Count * 20 : 0) + (line.Count > 0 ? 10 + line.Count * 20 : 0) + (from.Length > 0 ? 8 + 18 : 0) + 6 + 18 + 12;
        float x = Math.Clamp(p.X + 18, 10, LogicalWidth - w - 10), y = p.Y + 18;
        if (y + h > LogicalHeight - 10) y = p.Y - 18 - h;
        y = MathF.Max(10, y);
        if (x < p.X + 18 && MathF.Abs(p.Y - (y + h / 2)) < h / 2 + 10) x = MathF.Max(10, p.X - 18 - w);   // never over its own star
        Panel(x, y, w, h, 250 / 255f);
        uiAreasNew.RemoveAt(uiAreasNew.Count - 1);   // the card takes no clicks
        float tx = x + Pad, ty = y + 14;
        if (sketch != null)
        {
            var center = new Vector2(x + Pad + Sheet / 2, ty + Sheet / 2);
            float unit = Sheet / 24f;
            Raylib.DrawCircleV(center, Sheet / 2, Faded(new Color(60, 110, 150, 30)));
            var ink = Faded(Mix(StarTint(star.Group), Color.White, .35f));
            foreach (var path in sketch)
            {
                for (int k = 2; k + 1 < path.Length; k += 2)
                    Raylib.DrawLineEx(center + new Vector2(path[k - 2], -path[k - 1]) * unit, center + new Vector2(path[k], -path[k + 1]) * unit, 1.5f, ink);
                if (path.Length == 2) Raylib.DrawCircleV(center + new Vector2(path[0], -path[1]) * unit, 2, ink);
            }
            tx += Sheet + 14;
        }
        Text(Caps(star.Group.Rare ? L("Ein stilles Licht", "A quiet light") : L("Zum ersten Mal", "For the first time")), tx, ty, 11, Gold);
        float yy = ty + 20;
        foreach (string row in title) { Text(row, tx, yy, 17, Ivory); yy += 23; }
        yy = y + 14 + head;
        if (meaning.Count > 0)
        {
            yy += 8;
            foreach (string row in meaning) { Text(row, x + Pad, yy, 14, Mix(Ivory, Gold, .35f)); yy += 20; }
        }
        if (line.Count > 0)
        {
            yy += 10;
            foreach (string row in line) { Text(row, x + Pad, yy, 14, Ivory); yy += 20; }
        }
        if (from.Length > 0) { yy += 8; Text(Shorten(from, 13, w - 2 * Pad), x + Pad, yy, 13, Gray); yy += 18; }
        yy += 6;
        Text(When(d.At), x + Pad, yy, 13, Dim);
    }

    /// <summary>
    /// The sky glows softly once for a quiet light: a wide, pale gold veil from above that comes within two seconds
    /// and goes within eight. It lies over the scene and under everything else.
    /// </summary>
    void DrawLightGlow()
    {
        SkyGlow(viewTime - lightAt, new Color(255, 226, 170, 255), 1);
        SkyGlow(viewTime - wishAt, new Color(255, 196, 222, 255), 1);   // a wish that came true: the same veil in a soft rose
        SkyGlow(viewTime - asterismAt, new Color(200, 214, 255, 255), 1.15f);   // a constellation from memories: in a pale silver blue
        SkyGlow(viewTime - abilityAt, AbilityTint, 1.1f);   // an ability of the Mind awakes: in a pale violet
    }

    void SkyGlow(float t, Color pale, float strength)
    {
        if (t < 0 || t > 11 || !IntroDone) return;
        float glow = strength * Smooth(Math.Clamp(t / 2.2f, 0, 1)) * (1 - Smooth(Math.Clamp((t - 3) / 8f, 0, 1)));
        int w = Raylib.GetScreenWidth(), h = Raylib.GetScreenHeight();
        Raylib.BeginBlendMode(BlendMode.Additive);
        Raylib.DrawRectangleGradientV(0, 0, w, (int)(h * .66f), Alpha(pale, .13f * glow), Alpha(pale, 0));
        Raylib.DrawCircleGradient(new Vector2(w * .5f, -h * .2f), h * .95f, Alpha(pale, .15f * glow), Alpha(pale, 0));
        Raylib.EndBlendMode();
    }

    /// <summary>On the button of the book: a small star while it holds something you have not looked at, brighter just after a discovery.</summary>
    void BookMark(float x, float y)
    {
        if (book.News && !bookOpen) NewMark(x, y, Smooth(bookGlow));
    }

    /// <summary>
    /// The small star that says "something new is here": on a button, on a part of the book, on the new thing itself.
    /// It breathes slowly and is brighter for a moment (glow) just after the new thing came.
    /// </summary>
    void NewMark(float x, float y, float glow = 0)
    {
        float pulse = .5f + .5f * MathF.Sin(viewTime * 1.6f);
        var p = new Vector2(x, y);
        Raylib.DrawCircleGradient(p, 7 + 6 * glow, Faded(Alpha(Gold, .22f + .3f * glow)), Alpha(Gold, 0));
        Raylib.DrawCircleV(p, 2.2f + .5f * pulse + glow, Faded(Alpha(Gold, .75f + .25f * pulse)));
    }
}
