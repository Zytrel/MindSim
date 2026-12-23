// The gallery of the Mind (an idea of Ada's): every symbol the Mind has come to draw, with the whole story of how it
// came to be. Each time a life leaves with a symbol as its strongest experience, the Mind draws that symbol anew, a
// little more surely than the time before: the first sheets are a few crooked lines, and over the generations the
// symbol finds its shape. In the gallery you move the mouse through the generations of a drawing and watch it grow,
// and a sheet you like can be kept as a favourite.
//
// Nothing of a drawing is stored but which life it came from: the strokes follow from the symbol, the generation and
// the life (Draft), the same way in both versions (web: js/gallery.js). The sheets are a part of the book of
// discoveries (Book.cs) and are kept with it. With the local AI the gallery also shows what the model drew itself
// (the sketchbook of the collection, see LocalAiSketch.cs); a favourite of those keeps its strokes.
using System.Globalization;
using System.Numerics;
using System.Text.Json;

namespace MindSim;

/// <summary>One sheet of the gallery: the how-manieth time a life left with this symbol, and which life it was.</summary>
sealed record Sheet(int Generation, int Seed, DateTime At, int Cycle, Txt? Who, Txt? Path, Txt? Line);

/// <summary>A drawing kept as a favourite: a sheet of a symbol, or a drawing of the local AI with its strokes.</summary>
sealed record Favourite(string Name, Sheet Sheet, int[][]? Paths = null, double Hand = 0, bool Copied = false)
{
    /// <summary>A drawing of the local AI (a thing in its own word), not a symbol of the catalogue.</summary>
    public bool Thing => Paths != null;
}

sealed partial class Book
{
    sealed class Leaf
    {
        public int Count;
        public readonly List<Sheet> Kept = new();
    }

    readonly Dictionary<string, Leaf> drawn = new(StringComparer.Ordinal);
    readonly List<Favourite> favourites = new();
    const int MostFavourites = 400;

    /// <summary>
    /// The sheets that stay: the first six generations, then ever fewer (8, 10, 13, 16, 20, 25, 32 …), and always
    /// the latest. So the story of a symbol stays whole from its first lines on without growing without end.
    /// </summary>
    public static bool Keeps(int generation)
    {
        if (generation <= 6) return true;
        for (double step = 8; step <= generation + .5; step *= 1.26)
            if ((int)Math.Round(step) == generation) return true;
        return false;
    }

    /// <summary>With this generation a symbol has found its shape.</summary>
    public const int Shaped = 25;

    /// <summary>A generation counted in sheets that stay (see Keeps): one by one up to the sixth, then ever wider apart.</summary>
    static double Step(int generation) => generation <= 6 ? generation : 6 + Math.Log(generation / 6.0) / Math.Log(1.26);

    /// <summary>
    /// How sure the hand is in a generation of a symbol, from 0 (a scribble) to 1 (the symbol as it is). It grows
    /// with every time the symbol is drawn, and no two lives draw quite alike. It grows by about as much from one
    /// kept sheet to the next, a little more at first: so the late sheets still differ from each other, up to the
    /// generation in which the symbol is found. (It used to be all but there after eight generations, and every
    /// sheet after that looked the same.)
    /// </summary>
    public static double HandOf(string symbol, int generation, int seed)
    {
        double way = Math.Clamp((Step(generation) - 1) / (Step(Shaped) - 1), 0, 1);
        double practice = .08 + .92 * Math.Pow(way, .7);
        double own = (Chance(symbol + "#" + seed, 7) - .5) * .12 * Math.Exp(-(generation - 1) / 6.0) * (1 - way);
        return Math.Clamp(practice + own, .04, 1);
    }

    /// <summary>A life has left with this symbol: the Mind draws it once more. Returns the new sheet.</summary>
    public Sheet Draw(string symbol, Reality life, Txt? line)
    {
        if (!drawn.TryGetValue(symbol, out var leaf)) drawn[symbol] = leaf = new Leaf();
        leaf.Count++;
        if (leaf.Kept.Count > 0 && !Keeps(leaf.Kept[^1].Generation)) leaf.Kept.RemoveAt(leaf.Kept.Count - 1);
        var sheet = new Sheet(leaf.Count, life.LifeId, DateTime.Now, life.SubjectiveTime, life.Name, life.IsThis ? null : life.LifePath, line);
        leaf.Kept.Add(sheet);
        TrailChanges++;
        return sheet;
    }

    /// <summary>The symbols that have been drawn, the one drawn last in front, with how often each was drawn.</summary>
    public IEnumerable<(string Symbol, int Count)> Leaves() =>
        drawn.Where(l => l.Value.Kept.Count > 0).OrderByDescending(l => l.Value.Kept[^1].At).ThenBy(l => l.Key, StringComparer.Ordinal).Select(l => (l.Key, l.Value.Count));

    /// <summary>The sheets of a symbol from its first to its latest: the ones that were kept, and every favourite.</summary>
    public List<Sheet> Sheets(string symbol)
    {
        var sheets = drawn.TryGetValue(symbol, out var leaf) ? new List<Sheet>(leaf.Kept) : new List<Sheet>();
        foreach (var f in favourites)
            if (!f.Thing && f.Name == symbol && !sheets.Any(s => s.Generation == f.Sheet.Generation)) sheets.Add(f.Sheet);
        sheets.Sort((a, b) => a.Generation.CompareTo(b.Generation));
        return sheets;
    }

    public IReadOnlyList<Favourite> Favourites => favourites;
    public bool IsFavourite(string symbol, int generation) => favourites.Any(f => !f.Thing && f.Name == symbol && f.Sheet.Generation == generation);
    public bool IsFavourite(string thing, int[][] paths) => favourites.Any(f => f.Thing && f.Name == thing && Same(f.Paths!, paths));

    static bool Same(int[][] a, int[][] b) => a.Length == b.Length && a.Zip(b).All(p => p.First.AsSpan().SequenceEqual(p.Second));

    /// <summary>Keeps a sheet of a symbol as a favourite, or lets it go again.</summary>
    public void ToggleFavourite(string symbol, Sheet sheet)
    {
        int at = favourites.FindIndex(f => !f.Thing && f.Name == symbol && f.Sheet.Generation == sheet.Generation);
        if (at >= 0) favourites.RemoveAt(at);
        else if (favourites.Count < MostFavourites) favourites.Add(new Favourite(symbol, sheet));
        Changes++;
    }

    /// <summary>Keeps a drawing of the local AI as a favourite (with its strokes: the sketchbook itself keeps only a few), or lets it go again.</summary>
    public void ToggleFavourite(string thing, int[][] paths, double hand, bool copied)
    {
        int at = favourites.FindIndex(f => f.Thing && f.Name == thing && Same(f.Paths!, paths));
        if (at >= 0) favourites.RemoveAt(at);
        else if (favourites.Count < MostFavourites)
            favourites.Add(new Favourite(thing, new Sheet(0, 0, DateTime.Now, 0, null, null, null), paths.Select(p => p.ToArray()).ToArray(), hand, copied));
        Changes++;
    }

    /// <summary>
    /// A symbol as a hand of a given sureness draws it. Every stroke of the symbol comes back with its points on the
    /// sheet of the symbols (−10 to 10, y pointing up) and how much ink it has (0: not drawn yet). An unsure hand
    /// draws only the largest strokes (the longest one always), straighter than they are, each a little off its place, turned and wobbly;
    /// with hand 1 the symbol is exactly as it was drawn for the catalogue. The seed is the life that draws.
    /// What the hand lacks goes at different paces: the strokes are all there first, then they find their place and
    /// their bends, and the tremor of the line calms last.
    /// </summary>
    public static (Vector2[] Points, float Ink)[] Draft(int[][] paths, string symbol, int seed, double hand)
    {
        float loose = 1 - (float)Math.Clamp(hand, 0, 1), tremor = MathF.Pow(loose, .7f);
        string key = symbol + "#" + seed;
        // The strokes are learnt in a fixed order, the long ones first.
        var order = Enumerable.Range(0, paths.Length).OrderByDescending(j => Length(paths[j])).ThenBy(j => j).ToArray();
        var rank = new int[paths.Length];
        for (int k = 0; k < order.Length; k++) rank[order[k]] = k;
        float shown = MathF.Max(1, paths.Length * Math.Clamp(.3f + (float)hand, 0, 1));
        var strokes = new (Vector2[] Points, float Ink)[paths.Length];
        for (int j = 0; j < paths.Length; j++)
        {
            int n = paths[j].Length / 2;
            var points = new Vector2[n];
            var middle = Vector2.Zero;
            for (int i = 0; i < n; i++) { points[i] = new Vector2(paths[j][i * 2], paths[j][i * 2 + 1]); middle += points[i] / n; }
            var shift = new Vector2(Chance(key, 100 + j) - .5f, Chance(key, 200 + j) - .5f) * 5.2f * loose;
            float turn = (Chance(key, 300 + j) - .5f) * 1.1f * loose, size = 1 + (Chance(key, 400 + j) - .5f) * .7f * loose;
            float f1 = 3 + 6 * Chance(key, 500 + j), f2 = 3 + 6 * Chance(key, 600 + j), p1 = Chance(key, 700 + j) * MathF.Tau, p2 = Chance(key, 800 + j) * MathF.Tau;
            float cos = MathF.Cos(turn), sin = MathF.Sin(turn);
            for (int i = 0; i < n; i++)
            {
                float t = n > 1 ? i / (float)(n - 1) : 0;
                var p = points[i];
                // An unsure hand takes the short way: the inner points lean towards the straight line between the ends.
                if (n > 2) p = Vector2.Lerp(p, Vector2.Lerp(points[0], points[n - 1], t), .55f * loose);
                var d = (p - middle) * size;
                p = middle + new Vector2(d.X * cos - d.Y * sin, d.X * sin + d.Y * cos) + shift
                  + new Vector2(MathF.Sin(t * f1 + p1), MathF.Sin(t * f2 + p2)) * 1.5f * tremor;
                points[i] = Vector2.Clamp(p, new Vector2(-10), new Vector2(10));
            }
            strokes[j] = (points, Math.Clamp(shown - rank[j], 0, 1));
        }
        return strokes;
    }

    static float Length(int[] path)
    {
        float length = 0;
        for (int i = 2; i + 1 < path.Length; i += 2) length += MathF.Sqrt(MathF.Pow(path[i] - path[i - 2], 2) + MathF.Pow(path[i + 1] - path[i - 1], 2));
        return length;
    }

    /// <summary>Between two drafts of the same symbol: every point and the ink of every stroke part of the way from one to the other.</summary>
    public static (Vector2[] Points, float Ink)[] Between((Vector2[] Points, float Ink)[] a, (Vector2[] Points, float Ink)[] b, float t)
    {
        var mixed = new (Vector2[] Points, float Ink)[a.Length];
        for (int j = 0; j < a.Length; j++)
        {
            var points = new Vector2[a[j].Points.Length];
            for (int i = 0; i < points.Length; i++) points[i] = Vector2.Lerp(a[j].Points[i], b[j].Points[i], t);
            mixed[j] = (points, a[j].Ink + (b[j].Ink - a[j].Ink) * t);
        }
        return mixed;
    }

    // ---- kept with the book

    static void WriteSheet(Utf8JsonWriter w, Sheet s)
    {
        w.WriteNumber("g", s.Generation);
        w.WriteNumber("seed", s.Seed);
        w.WriteString("at", s.At.ToString("s", CultureInfo.InvariantCulture));
        w.WriteNumber("cycle", s.Cycle);
        if (s.Who != null) Saved.Text(w, "who", s.Who);
        if (s.Path != null) Saved.Text(w, "path", s.Path);
        if (s.Line != null) Saved.Text(w, "line", s.Line);
    }

    static Sheet? ReadSheet(JsonElement e)
    {
        if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty("g", out var g) || !g.TryGetInt32(out int generation) || generation < 0) return null;
        Txt? Text(string name) => e.TryGetProperty(name, out var t) && t.ValueKind == JsonValueKind.Array && t.GetArrayLength() >= 2 ? Saved.Text(t) : null;
        if (!e.TryGetProperty("at", out var a) || !DateTime.TryParse(a.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var at)) at = DateTime.Now;
        return new Sheet(generation, e.TryGetProperty("seed", out var s) && s.TryGetInt32(out int seed) ? seed : 0, at,
                         e.TryGetProperty("cycle", out var c) && c.TryGetInt32(out int cycle) ? cycle : 0, Text("who"), Text("path"), Text("line"));
    }

    void WriteGallery(Utf8JsonWriter w)
    {
        if (drawn.Count == 0 && favourites.Count == 0) return;
        w.WriteStartObject("gallery");
        w.WriteStartObject("symbols");
        foreach (var (symbol, leaf) in drawn)
        {
            w.WriteStartObject(symbol);
            w.WriteNumber("count", leaf.Count);
            w.WriteStartArray("kept");
            foreach (var s in leaf.Kept) { w.WriteStartObject(); WriteSheet(w, s); w.WriteEndObject(); }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        w.WriteEndObject();
        w.WriteStartArray("favourites");
        foreach (var f in favourites)
        {
            w.WriteStartObject();
            w.WriteString("name", f.Name);
            WriteSheet(w, f.Sheet);
            if (f.Paths != null)
            {
                w.WriteStartArray("paths");
                foreach (var path in f.Paths) { w.WriteStartArray(); foreach (int v in path) w.WriteNumberValue(v); w.WriteEndArray(); }
                w.WriteEndArray();
                w.WriteNumber("hand", Math.Round(f.Hand, 3));
                w.WriteBoolean("copied", f.Copied);
            }
            w.WriteEndObject();
        }
        w.WriteEndArray();
        w.WriteEndObject();
    }

    bool ReadGallery(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object) return true;
        if (value.TryGetProperty("symbols", out var symbols) && symbols.ValueKind == JsonValueKind.Object)
            foreach (var entry in symbols.EnumerateObject())
                try
                {
                    var leaf = new Leaf();
                    if (entry.Value.TryGetProperty("kept", out var kept) && kept.ValueKind == JsonValueKind.Array)
                        foreach (var k in kept.EnumerateArray())
                            if (ReadSheet(k) is { Generation: > 0 } sheet && (leaf.Kept.Count == 0 || sheet.Generation > leaf.Kept[^1].Generation) && leaf.Kept.Count < 200) leaf.Kept.Add(sheet);
                    leaf.Count = Math.Max(entry.Value.TryGetProperty("count", out var c) && c.TryGetInt32(out int count) ? count : 0, leaf.Kept.Count > 0 ? leaf.Kept[^1].Generation : 0);
                    if (leaf.Kept.Count > 0 && drawn.Count < 2000) drawn[entry.Name] = leaf;
                }
                catch { /* this one symbol is lost, the others stay */ }
        if (value.TryGetProperty("favourites", out var list) && list.ValueKind == JsonValueKind.Array)
            foreach (var entry in list.EnumerateArray())
                try
                {
                    if (ReadSheet(entry) is not { } sheet || entry.GetProperty("name").GetString() is not { Length: > 0 } name || favourites.Count >= MostFavourites) continue;
                    int[][]? paths = entry.TryGetProperty("paths", out var p) && p.ValueKind == JsonValueKind.Array
                        ? p.EnumerateArray().Select(path => path.EnumerateArray().Select(v => Math.Clamp(v.GetInt32(), -12, 12)).ToArray()).Where(path => path.Length >= 2).Take(60).ToArray() : null;
                    favourites.Add(new Favourite(name, sheet, paths, entry.TryGetProperty("hand", out var h) && h.TryGetDouble(out double hand) ? Math.Clamp(hand, 0, 1) : 0,
                                                 entry.TryGetProperty("copied", out var co) && co.ValueKind == JsonValueKind.True));
                }
                catch { /* this one favourite is lost, the others stay */ }
        return true;
    }

    /// <summary>Part of "--book-test": the gallery of the book that was just filled.</summary>
    internal static string[] GalleryTest(Book book)
    {
        var wrong = new List<string>();
        void Expect(bool ok, string what) { if (!ok) wrong.Add(what); }
        var leaves = book.Leaves().ToList();
        var stars = book.Found.Where(d => d.Id.StartsWith("sym.")).Select(d => d.Id[4..]).ToHashSet();
        Expect(leaves.Count > 10 && leaves.Select(l => l.Symbol).ToHashSet().SetEquals(stars), $"every symbol a life has left with has its sheets, and no other ({leaves.Count} symbols)");
        Expect(leaves.Sum(l => l.Count) <= book.Lives && leaves.Sum(l => l.Count) > book.Lives / 2, $"a life that leaves with a symbol draws one sheet ({leaves.Sum(l => l.Count)} sheets from {book.Lives} lives)");
        Expect(leaves.All(l => book.Sheets(l.Symbol) is { Count: > 0 } s && s[0].Generation == 1 && s[^1].Generation == l.Count && s.All(x => x.Who != null)), "the sheets of a symbol run from its first to its latest, each with its life");
        Expect(Enumerable.Range(1, 6).All(Keeps) && !Keeps(7) && Keeps(8) && Enumerable.Range(1, 1000).Count(Keeps) is > 20 and < 34, "the first six generations stay, then ever fewer");

        // A symbol drawn a thousand times keeps its story short, and its first sheets for good.
        var busy = new Book();
        var life = new Mind(5); life.Awaken();
        for (int k = 0; k < 1000; k++) busy.Draw("fish", life.Active[0], null);
        var kept = busy.Sheets("fish");
        Expect(kept.Count is > 20 and < 36 && kept.Take(6).Select(s => s.Generation).SequenceEqual(new[] { 1, 2, 3, 4, 5, 6 }) && kept[^1].Generation == 1000, $"after a thousand drawings {kept.Count} sheets are kept, the first six and the latest among them");
        var odd = new Sheet(777, 3, DateTime.Now, 9, null, null, null);
        busy.ToggleFavourite("fish", odd);
        Expect(busy.IsFavourite("fish", 777) && busy.Sheets("fish").Any(s => s.Generation == 777), "a favourite stays among the sheets even where the story has gaps");
        busy.ToggleFavourite("thing", new[] { new[] { 1, 2, 3, 4 }, new[] { 0, 0 } }, .4, true);
        using (var doc = JsonDocument.Parse(busy.Bytes()))
        {
            var again = Read(doc.RootElement);
            Expect(again.Sheets("fish").Select(s => s.Generation).SequenceEqual(busy.Sheets("fish").Select(s => s.Generation)) && again.IsFavourite("fish", 777)
                && again.IsFavourite("thing", new[] { new[] { 1, 2, 3, 4 }, new[] { 0, 0 } }) && again.Leaves().Single().Count == 1000 && again.Bytes().AsSpan().SequenceEqual(busy.Bytes()), "the gallery is written down and read again, favourites and all");
        }
        busy.ToggleFavourite("fish", odd);
        Expect(!busy.IsFavourite("fish", 777) && !busy.Sheets("fish").Any(s => s.Generation == 777), "and a favourite can be let go again");

        // The drafts: a sure hand draws the symbol as it is, an unsure one a few crooked lines, and the hand grows.
        bool exact = true, crooked = true, inside = true;
        foreach (string symbol in View.Symbols)
        {
            var paths = View.SymbolPaths(symbol)!;
            var sure = Draft(paths, symbol, 3, 1);
            for (int j = 0; j < paths.Length; j++)
                for (int i = 0; i < sure[j].Points.Length; i++)
                    exact &= sure[j].Ink == 1 && Vector2.Distance(sure[j].Points[i], new Vector2(paths[j][i * 2], paths[j][i * 2 + 1])) < .001f;
            var first = Draft(paths, symbol, 3, HandOf(symbol, 1, 3));
            float off = 0; int points = 0;
            for (int j = 0; j < paths.Length; j++)
                for (int i = 0; i < first[j].Points.Length; i++) { off += Vector2.Distance(first[j].Points[i], new Vector2(paths[j][i * 2], paths[j][i * 2 + 1])); points++; inside &= MathF.Abs(first[j].Points[i].X) <= 10 && MathF.Abs(first[j].Points[i].Y) <= 10; }
            crooked &= off / points > .8f && first.Count(s => s.Ink > 0) >= 1 && (paths.Length < 3 || first.Count(s => s.Ink > 0) < paths.Length);
            var half = Between(first, sure, .5f);
            exact &= half.Length == sure.Length && MathF.Abs(half[0].Points[0].X - (first[0].Points[0].X + sure[0].Points[0].X) / 2) < .001f;
        }
        Expect(exact, "a sure hand draws every symbol exactly as it is, and between two drafts lies the middle");
        Expect(crooked && inside, "a first sheet is a few crooked lines, all of them on the sheet");
        Expect(HandOf("fish", 1, 1) < .2 && HandOf("fish", 4, 1) is > .35 and < .65 && HandOf("fish", Shaped, 1) == 1 && HandOf("fish", 2, 1) != HandOf("fish", 2, 2), "the hand grows with every generation, and no two lives draw quite alike");
        // The sheets that stay: from each to the next the hand has grown enough to be seen, up to the generation in which the symbol is found.
        var stay = Enumerable.Range(1, Shaped).Where(Keeps).ToArray();
        var grown = stay.Skip(1).Zip(stay, (later, earlier) => HandOf("fish", later, 1) - HandOf("fish", earlier, 1)).ToArray();
        Expect(stay[^1] == Shaped && grown.Min() > .035 && grown.Max() < .2, $"from one kept sheet to the next the hand grows by {grown.Min() * 100:0} to {grown.Max() * 100:0} % of the way, the last ones included");
        return wrong.ToArray();
    }
}
