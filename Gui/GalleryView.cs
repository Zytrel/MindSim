// The gallery of the Mind on the screen (see Gallery.cs): the second part of the book of discoveries. On the left
// every symbol the Mind has drawn, on the right the chosen one, large. Moving the mouse across the large sheet runs
// through its generations, from the first crooked lines to the symbol as it is; a click keeps the sheet that is
// shown as a favourite. With the local AI the things the model drew itself are here too.
using System.Numerics;
using Raylib_cs;

namespace MindSim;

partial class View
{
    /// <summary>The part of the book that is open: 0 the sky of the discoveries, 1 the gallery.</summary>
    int bookPart;
    string? galleryPick;             // the chosen symbol or thing ("thing:" in front of a thing of the local AI)
    float galleryAt, galleryPlay;    // which sheet is shown (between two sheets: on the way), and since when the choice plays
    bool galleryLed;                 // the mouse has taken over, the story no longer plays by itself
    int galleryPage;
    bool galleryThings;              // for the preview image "gallery-ai": the sketchbook of the local AI is shown although nothing is kept
    readonly Dictionary<(string, int, int), (Vector2[] Points, float Ink)[]> drafts = new();

    /// <summary>One row of the gallery: a symbol of the catalogue with its sheets, or a thing the local AI drew.</summary>
    sealed record Hanging(string Key, string Title, Color Tint, List<Sheet>? Sheets, List<LocalAi.Drawing>? Versions)
    {
        public int Count => Sheets?.Count ?? Versions!.Count;
    }

    List<Hanging> Hangings()
    {
        var all = new List<Hanging>();
        foreach (var (symbol, _) in book.Leaves())
        {
            Book.Stars.TryGetValue("sym." + symbol, out var star);
            all.Add(new Hanging(symbol, star?.Title ?? symbol, star != null ? StarTint(star.Group) : Ivory, book.Sheets(symbol), null));
        }
        // What the local AI drew itself: its kept versions, and the favourites the sketchbook has let go since.
        var things = WorldKept || galleryThings ? LocalAi.Sketchbook() : Array.Empty<(string Thing, LocalAi.Drawing[] Versions)>();
        var names = things.Select(t => t.Thing).Concat(book.Favourites.Where(f => f.Thing).Select(f => f.Name)).Distinct().ToList();
        foreach (string thing in names)
        {
            var versions = things.FirstOrDefault(t => t.Thing == thing).Versions?.ToList() ?? new List<LocalAi.Drawing>();
            foreach (var f in book.Favourites.Where(f => f.Thing && f.Name == thing && !versions.Any(v => Same(v.Paths, f.Paths!))))
            {
                int at = versions.FindIndex(1 <= versions.Count ? 1 : 0, v => v.Hand > f.Hand);
                versions.Insert(at < 0 ? Math.Max(0, versions.Count - 1) : at, new LocalAi.Drawing(f.Paths!, f.Hand, f.Copied));
            }
            if (versions.Count > 0) all.Add(new Hanging("thing:" + thing, thing, new Color(155, 205, 255, 255), null, versions));
        }
        // What is new hangs in front, so that it is seen on the first page.
        return all.OrderBy(h => galleryFront.Contains(h.Key) ? 0 : 1).ToList();
    }

    static bool Same(int[][] a, int[][] b) => a.Length == b.Length && a.Zip(b).All(p => p.First.AsSpan().SequenceEqual(p.Second));

    (Vector2[] Points, float Ink)[] DraftOf(string symbol, Sheet sheet)
    {
        var key = (symbol, sheet.Generation, sheet.Seed);
        if (drafts.TryGetValue(key, out var strokes)) return strokes;
        if (drafts.Count > 4000) drafts.Clear();
        return drafts[key] = SymbolPaths(symbol) is { } paths ? Book.Draft(paths, symbol, sheet.Seed, Book.HandOf(symbol, sheet.Generation, sheet.Seed)) : Array.Empty<(Vector2[], float)>();
    }

    static (Vector2[] Points, float Ink)[] Strokes(int[][] paths) =>
        paths.Select(p => (Enumerable.Range(0, p.Length / 2).Select(i => new Vector2(p[i * 2], p[i * 2 + 1])).ToArray(), 1f)).ToArray();

    /// <summary>Draws strokes on a sheet (−10 to 10, y pointing up) around a centre. Ink: how much of every stroke is there.</summary>
    void DrawStrokes((Vector2[] Points, float Ink)[] strokes, Vector2 center, float unit, float width, Color ink, float light = 1)
    {
        foreach (var (points, there) in strokes)
        {
            if (there <= 0 || points.Length == 0) continue;
            var c = Faded(Alpha(ink, there * light));
            Vector2 At(int i) => center + new Vector2(points[i].X, -points[i].Y) * unit;
            if (points.Length == 1) { Raylib.DrawCircleV(At(0), width * 1.2f, c); continue; }
            for (int i = 1; i < points.Length; i++) Raylib.DrawLineEx(At(i - 1), At(i), width, c);
            if (width >= 2)   // round joints, so that a thick line has no notches
                for (int i = 0; i < points.Length; i++) Raylib.DrawCircleV(At(i), width * .5f, c);
        }
    }

    /// <summary>A small gold mark: this sheet is kept as a favourite.</summary>
    void DrawKept(Vector2 p, float size, float light = 1)
    {
        var gold = Faded(Alpha(Gold, light));
        Raylib.DrawCircleGradient(p, size * 2.6f, Faded(Alpha(Gold, .3f * light)), Alpha(Gold, 0));
        Raylib.DrawPoly(p, 4, size, 0, gold);
    }

    void ChooseHanging(string key)
    {
        if (galleryPick == key) return;
        galleryPick = key; galleryPlay = 0; galleryLed = false; galleryAt = 0;
    }

    void DrawGallery()
    {
        int w = LogicalWidth, h = LogicalHeight;
        const float Top = 92, Bottom = 46, Side = 30;
        var all = Hangings();
        if (all.Count == 0)
        {
            var empty = Wrap(L("Noch hat der Geist nichts gezeichnet. Wenn ein Leben mit einem Symbol als seiner stärksten Erfahrung zurückkehrt, zeichnet er es hier zum ersten Mal.",
                               "The Mind has not drawn anything yet. When a life returns with a symbol as its strongest experience, the Mind draws it here for the first time."), 17, MathF.Min(w - 80, 620));
            float ey = Top + (h - Top - Bottom) / 2 - empty.Count * 12;
            foreach (string row in empty) { Text(row, (w - TextWidth(row, 17)) / 2, ey, 17, Gray); ey += 24; }
            return;
        }
        var pick = all.FirstOrDefault(e => e.Key == galleryPick);
        if (pick == null) { ChooseHanging(all[0].Key); pick = all[0]; if (settled) galleryAt = pick.Count - 1; }

        // ---- on the right: the chosen one, large
        float area = h - Top - Bottom, wide = Math.Clamp(w * .4f, 250, 480);
        float side = MathF.Max(110, MathF.Min(wide, area - 170));
        float sx = w - Side - wide + (wide - side) / 2, sy = Top;
        var sheet = new Rectangle(sx, sy, side, side);
        int n = pick.Count;
        float from = sx + side * .1f, span = side * .8f;
        var touch = new Rectangle(sx, sy, side, side + 26);
        bool over = !inputOff && Raylib.CheckCollisionPointRec(Mouse, touch);
        float dt = Raylib.GetFrameTime();
        galleryPlay += dt;
        if (over && n > 1)
        {
            // The mouse leads through the generations.
            galleryLed = true;
            float goal = Math.Clamp((Mouse.X - from) / span, 0, 1) * (n - 1);
            galleryAt += (goal - galleryAt) * MathF.Min(1, dt * 14);
        }
        else if (!galleryLed && !settled)
        {
            // Just chosen: the story plays once from its first sheet to its latest and rests there.
            float length = Math.Clamp(.4f * n, 1.4f, 5);
            galleryAt = (n - 1) * Smooth(Math.Clamp((galleryPlay - .5f) / length, 0, 1));
        }
        galleryAt = Math.Clamp(galleryAt, 0, n - 1);
        int shown = (int)MathF.Round(galleryAt), a = (int)MathF.Floor(galleryAt), b = Math.Min(n - 1, a + 1);
        float part = galleryAt - a;

        bool kept = pick.Sheets != null ? book.IsFavourite(pick.Key, pick.Sheets[shown].Generation) : book.IsFavourite(pick.Title, pick.Versions![shown].Paths);
        float glow = Hover("gallerySheet", over);
        Raylib.DrawRectangleRounded(sheet, .07f, 8, Faded(Mix(new Color(11, 19, 38, 235), new Color(15, 27, 50, 240), glow)));
        Raylib.DrawRectangleRoundedLinesEx(sheet, .07f, 8, 1, Faded(Alpha(kept ? Gold : Mix(Frame, Aqua, glow * .6f), kept ? .55f : .7f)));
        var middle = new Vector2(sx + side / 2, sy + side / 2);
        float unit = side / 27f, pen = Math.Clamp(side / 150f, 1.5f, 3.2f);
        var ink = Mix(kept ? Mix(pick.Tint, Gold, .5f) : pick.Tint, Color.White, .4f);
        if (pick.Sheets != null)
        {
            var strokes = a == b || part < .001f ? DraftOf(pick.Key, pick.Sheets[a]) : Book.Between(DraftOf(pick.Key, pick.Sheets[a]), DraftOf(pick.Key, pick.Sheets[b]), part);
            DrawStrokes(strokes, middle, unit, pen, ink);
        }
        else
        {
            // What the local AI drew has other strokes every time: one drawing gives way to the next.
            DrawStrokes(Strokes(pick.Versions![a].Paths), middle, unit, pen, ink, 1 - part);
            if (b != a && part > 0) DrawStrokes(Strokes(pick.Versions[b].Paths), middle, unit, pen, ink, part);
        }
        if (kept) DrawKept(new Vector2(sx + side - 20, sy + 20), 6);
        if (over) pointerHand = true;
        uiAreasNew.Add(touch);
        void Keep()
        {
            if (pick.Sheets != null) book.ToggleFavourite(pick.Key, pick.Sheets[shown]);
            else { var v = pick.Versions![shown]; book.ToggleFavourite(pick.Title, v.Paths, v.Hand, v.Copied); }
        }
        if (Clicked(touch)) { Keep(); audio.Play(Sfx.Click); }

        // The row of its sheets: a point for each, the favourites in gold, the one shown bright.
        float py = sy + side + 14;
        for (int k = 0; k < n; k++)
        {
            var p = new Vector2(n > 1 ? from + span * k / (n - 1) : sx + side / 2, py);
            bool fav = pick.Sheets != null ? book.IsFavourite(pick.Key, pick.Sheets[k].Generation) : book.IsFavourite(pick.Title, pick.Versions![k].Paths);
            float near = MathF.Max(0, 1 - MathF.Abs(galleryAt - k));
            if (fav) DrawKept(p, 3 + 1.5f * near, .6f + .4f * near);
            else Raylib.DrawCircleV(p, 1.8f + 1.8f * near, Faded(Alpha(Mix(Gray, Color.White, near), .45f + .55f * near)));
        }

        // What this sheet is.
        float tx = w - Side - wide, ty = py + 16;
        string head;
        var rows = new List<(string Text, float Size, Color Colour)>();
        if (pick.Sheets != null)
        {
            var s = pick.Sheets[shown];
            int count = pick.Sheets[^1].Generation;
            head = $"Generation {s.Generation}";
            var who = new List<string>();
            if (s.Who != null) who.Add(s.Who);
            if (s.Path != null) who.Add(s.Path);
            if (s.Cycle > 0) who.Add(L($"Zyklus {s.Cycle}", $"cycle {s.Cycle}"));
            rows.Add((Shorten(pick.Title + (count > 1 ? L($" · {count}-mal gezeichnet", $" · drawn {count} times") : ""), 17, wide), 17, Ivory));
            if (who.Count > 0) rows.Add((Shorten(string.Join(" · ", who), 13, wide), 13, Gray));
            if (s.Line is { } l && l.De.Length > 0) foreach (string row in Wrap(L($"„{l.De}“", $"“{l.En}”"), 14, wide, 2)) rows.Add((row, 14, Ivory));
            rows.Add((When(s.At), 13, Dim));
        }
        else
        {
            var v = pick.Versions![shown];
            head = L($"Zeichnung {shown + 1}", $"Drawing {shown + 1}");
            rows.Add((Shorten(L($"„{pick.Title}“, von der lokalen KI gezeichnet", $"“{pick.Title}”, drawn by the local AI"), 17, wide), 17, Ivory));
            rows.Add((L($"Hand {v.Hand * 100:0} % · ", $"Hand {v.Hand * 100:0} % · ") + (!v.Copied ? L("aus dem Kopf", "from its own idea") : v.Look is > 0 and < 4 ? L($"abgezeichnet: {LocalAi.LookName(v.Look).De} auf die Vorlage", $"copied: {LocalAi.LookName(v.Look).En} at the template") : L("mit der Vorlage daneben", "with the template beside it")), 13, Gray));
            // How the drawing is rated (see LocalAiCraft.cs), and what the rating is made of.
            foreach (string row in Wrap(LocalAi.RatingOf(v, pick.Title).Words(), 13, wide, 2)) rows.Add((row, 13, Gray));
        }
        Text(Caps(head), tx, ty, 11, kept ? Gold : Aqua);
        // The button says whether this sheet is kept, and keeps it or lets it go (as a click on the sheet does).
        string keepLabel = L("Lieblingszeichnung", "Favourite");
        float keepWide = TextWidth(keepLabel, 13) + 26;
        bool beside = TextWidth(Caps(head), 11) + 14 + keepWide <= wide;
        if (Button(beside ? tx + wide - keepWide : tx, beside ? ty - 6 : ty + 19, keepWide, 24, keepLabel, kept)) Keep();
        ty += beside ? 23 : 49;
        foreach (var (text, size, colour) in rows)
        {
            if (ty + size * 1.3f > h - Bottom + 6) break;
            Text(text, tx, ty, size, colour);
            ty += size * 1.3f + 3;
        }

        // ---- on the left: everything that hangs here
        float gx = Side, gw = w - Side - wide - 26 - Side;
        int columns = Math.Max(2, (int)(gw / 96));
        float tile = gw / columns, tall = tile + 20;
        int lines = Math.Max(1, (int)((area + 4) / tall)), perPage = columns * lines, pages = (all.Count + perPage - 1) / perPage;
        galleryPage = Math.Clamp(galleryPage, 0, pages - 1);
        for (int k = galleryPage * perPage; k < all.Count && k < (galleryPage + 1) * perPage; k++)
        {
            var e = all[k];
            int cell = k - galleryPage * perPage;
            var box = new Rectangle(gx + cell % columns * tile + 3, Top + cell / columns * tall, tile - 6, tall - 6);
            uiAreasNew.Add(box);
            bool on = !inputOff && Raylib.CheckCollisionPointRec(Mouse, box), chosen = e == pick;
            if (on) pointerHand = true;
            float lit = Hover(("hanging", e.Key), on);
            Raylib.DrawRectangleRounded(box, .14f, 6, Faded(Mix(new Color(10, 17, 34, 200), new Color(20, 38, 62, 230), MathF.Max(lit, chosen ? .7f : 0))));
            if (chosen || lit > 0) Raylib.DrawRectangleRoundedLinesEx(box, .14f, 6, 1, Faded(Alpha(Aqua, chosen ? .8f : .5f * lit)));
            // A tile shows the favourite of its symbol, or its latest sheet.
            var c = new Vector2(box.X + box.Width / 2, box.Y + (box.Height - 18) / 2 + 2);
            float small = (box.Height - 26) / 25f;
            bool has;
            if (e.Sheets != null)
            {
                var fav = e.Sheets.LastOrDefault(s => book.IsFavourite(e.Key, s.Generation));
                has = fav != null;
                DrawStrokes(DraftOf(e.Key, fav ?? e.Sheets[^1]), c, small, 1.4f, Mix(has ? Mix(e.Tint, Gold, .5f) : e.Tint, Color.White, .3f + .3f * lit));
            }
            else
            {
                var fav = e.Versions!.LastOrDefault(v => book.IsFavourite(e.Title, v.Paths));
                has = fav != null;
                DrawStrokes(Strokes((fav ?? e.Versions[^1]).Paths), c, small, 1.4f, Mix(has ? Mix(e.Tint, Gold, .5f) : e.Tint, Color.White, .3f + .3f * lit));
            }
            if (has) DrawKept(new Vector2(box.X + box.Width - 11, box.Y + 11), 3.2f);
            if (galleryNew.Contains(e.Key)) NewMark(box.X + box.Width - (has ? 25 : 11), box.Y + 11);   // new or better since you last looked
            string name = Shorten(e.Title, 11.5f, box.Width - 8);
            Text(name, box.X + (box.Width - TextWidth(name, 11.5f)) / 2, box.Y + box.Height - 19, 11.5f, chosen ? Ivory : Mix(Gray, Ivory, lit));
            if (Clicked(box)) { ChooseHanging(e.Key); audio.Play(Sfx.Click); }
        }

        int favourites = book.Favourites.Count;
        string foot = (all.Count == 1 ? L("Ein Symbol", "One symbol") : L($"{all.Count} Symbole", $"{all.Count} symbols"))
                    + (favourites == 0 ? "" : favourites == 1 ? L(" · eine Lieblingszeichnung", " · one favourite") : L($" · {favourites} Lieblingszeichnungen", $" · {favourites} favourites"));
        Text(foot, Side, h - 34, 13, Dim);
        string hint = L("Mit der Maus über das Blatt fahren: durch die Generationen. Klick: als Lieblingszeichnung bewahren.", "Move the mouse across the sheet: through the generations. Click: keep as a favourite.");
        float room = w - Side - (pages > 1 ? 150 : 0) - (Side + TextWidth(foot, 13) + 30);
        if (TextWidth(hint, 13) <= room) Text(hint, w - Side - (pages > 1 ? 150 : 0) - TextWidth(hint, 13), h - 34, 13, Dim);
        if (pages > 1)
        {
            string which = $"{galleryPage + 1} / {pages}";
            float width = TextWidth(which, 13);
            if (RoundButton(w - Side - 15, h - 27, Glyph.Next, L("Nächste Seite", "Next page"), false, 30) && galleryPage < pages - 1) galleryPage++;
            Text(which, w - Side - 38 - width, h - 35, 13, Ivory);
            if (RoundButton(w - Side - 61 - width, h - 27, Glyph.Previous, L("Vorherige Seite", "Previous page"), false, 30) && galleryPage > 0) galleryPage--;
        }
    }
}
