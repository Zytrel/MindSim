// What is new in the book since you last looked. The small star on the button of the book marks every place that
// holds something new (Tobias's wish): the button, the part of the book, and the new thing itself. It goes out once
// that part has been looked at. The discoveries and the memories keep their own count (Book.cs, Asterisms.cs); here
// are the gallery (a drawing that is new or visibly better than any before), the wishes (one has come true) and the universe (the sky has
// become more the Mind's own). The book keeps it as the part "looked". Shared with the web version (js/book.js).
using System.Text.Json;

namespace MindSim;

sealed partial class Book
{
    int wishesSeen, stageSeen;
    bool lookedRead, drawingsRead, adoptThings;
    int symbolsCounted;   // books from before "drawings": so many symbols had been looked at

    // How far every drawing was when you last looked at it: a symbol of the catalogue by its name, a thing the local
    // AI drew with "thing:" in front.
    readonly Dictionary<string, int> seenDrawings = new(StringComparer.Ordinal);
    // The things the local AI has drawn, each with how well its best drawing came out (handed in by the app).
    readonly Dictionary<string, int> sketched = new(StringComparer.Ordinal);

    /// <summary>
    /// How often a symbol has visibly grown: the sheets that stay, up to the one in which it is found. A new drawing
    /// that looks like the one before is no news (there is one with almost every life).
    /// </summary>
    static int Grown(int count) => Enumerable.Range(1, Math.Min(count, Shaped)).Count(Keeps);

    IEnumerable<(string Key, int Value)> Drawings() =>
        drawn.Where(l => l.Value.Kept.Count > 0).Select(l => (l.Key, Grown(l.Value.Count))).Concat(sketched.Select(s => ("thing:" + s.Key, s.Value)));

    /// <summary>The drawings that are new, or better than any before, since you last looked at the gallery.</summary>
    public IEnumerable<string> NewDrawings => Drawings().Where(d => d.Value > seenDrawings.GetValueOrDefault(d.Key, -1)).Select(d => d.Key);
    public bool GalleryNews => NewDrawings.Any();

    /// <summary>What the sketchbook of the local AI holds now: every thing with how well its best drawing came out.</summary>
    public void Sketched(IReadOnlyList<(string Thing, int Mark)> things)
    {
        sketched.Clear();
        foreach (var (thing, mark) in things) sketched[thing] = mark;
        if (!adoptThings || sketched.Count == 0) return;
        // A book from before this: what already hangs there is not news.
        foreach (var (thing, mark) in sketched) seenDrawings["thing:" + thing] = mark;
        adoptThings = false;
        Changes++;
    }
    /// <summary>So many of the wishes that came true you have looked at: the ones after them are new to you.</summary>
    public int WishesSeen => Math.Min(wishesSeen, granted.Count);
    public bool WishNews => granted.Count > wishesSeen;
    /// <summary>How far the sky has become the Mind's own, in the four steps the book names (0: still plain).</summary>
    public int Stage => Universe.Stage(Lives / (Lives + Universe.Grow));
    public bool UniverseNews => Stage > stageSeen;
    public bool MemoryNews => Remembered.Count > RememberedSeen;
    /// <summary>Some part of the book holds something you have not looked at.</summary>
    public bool News => Unseen > 0 || MemoryNews || GalleryNews || WishNews || UniverseNews;

    public void LookAtGallery()
    {
        foreach (var (key, value) in Drawings())
            if (value > seenDrawings.GetValueOrDefault(key, -1)) { seenDrawings[key] = value; Changes++; }
    }
    public void LookAtWishes() => Looked(ref wishesSeen, granted.Count);
    public void LookAtUniverse() => Looked(ref stageSeen, Math.Max(stageSeen, Stage));

    void Looked(ref int seen, int now)
    {
        if (seen == now) return;
        seen = now;
        Changes++;
    }

    void WriteLooked(Utf8JsonWriter w)
    {
        w.WriteStartObject("looked");
        w.WriteNumber("gallery", seenDrawings.Keys.Count(k => !k.StartsWith("thing:", StringComparison.Ordinal)));
        w.WriteStartObject("drawings");
        foreach (var (key, value) in seenDrawings.OrderBy(d => d.Key, StringComparer.Ordinal)) w.WriteNumber(key, value);
        w.WriteEndObject();
        if (adoptThings) w.WriteBoolean("adopt", true);
        w.WriteNumber("wishes", wishesSeen);
        w.WriteNumber("universe", stageSeen);
        w.WriteEndObject();
    }

    bool ReadLooked(JsonElement e)
    {
        if (e.ValueKind != JsonValueKind.Object) return true;
        int Number(string name) => e.TryGetProperty(name, out var n) && n.TryGetInt32(out int v) ? Math.Max(0, v) : 0;
        (symbolsCounted, wishesSeen, stageSeen, lookedRead) = (Number("gallery"), Number("wishes"), Number("universe"), true);
        if (e.TryGetProperty("drawings", out var drawings) && drawings.ValueKind == JsonValueKind.Object)
        {
            drawingsRead = true;
            foreach (var d in drawings.EnumerateObject())
                if (d.Value.TryGetInt32(out int v)) seenDrawings[d.Name] = v;
        }
        adoptThings = e.TryGetProperty("adopt", out var a) && a.ValueKind == JsonValueKind.True;
        return true;
    }

    /// <summary>After reading: a book from before this part holds no news, and no count is beyond what is there.</summary>
    void SettleLooked()
    {
        if (!lookedRead) (wishesSeen, stageSeen) = (granted.Count, Stage);
        if (!drawingsRead)
        {
            foreach (var (symbol, value) in Drawings().Take(lookedRead ? symbolsCounted : int.MaxValue)) seenDrawings[symbol] = value;
            (adoptThings, drawingsRead) = (true, true);
        }
        wishesSeen = Math.Min(wishesSeen, granted.Count);
    }

    /// <summary>Checks the news of the book's parts on a book that a world has filled. Returns what is wrong.</summary>
    internal static string[] NewsTest(Book book)
    {
        var wrong = new List<string>();
        void Expect(bool ok, string what) { if (!ok) wrong.Add("news: " + what); }
        static Book Again(Book b, bool looked = true)
        {
            var node = System.Text.Json.Nodes.JsonNode.Parse(b.Bytes())!.AsObject();
            if (!looked) node.Remove("looked");
            using var doc = JsonDocument.Parse(node.ToJsonString());
            return Read(doc.RootElement);
        }
        int symbols = book.NewDrawings.Count();
        Expect(symbols > 0 && book.GalleryNews && book.News, "new drawings are news of the gallery");
        Expect(Again(book).NewDrawings.SequenceEqual(book.NewDrawings), "and stay news when the book is opened again");
        Expect(!Again(book, false).GalleryNews && !Again(book, false).WishNews && !Again(book, false).UniverseNews, "a book from before this part holds no such news");
        book.LookAtGallery();
        Expect(!book.GalleryNews && !book.NewDrawings.Any() && !Again(book).GalleryNews, "looked at, the gallery holds no news, also after opening the book again");
        // A symbol drawn again is news only while its drawing still visibly grows; a thing of the local AI when it is new or better.
        var drawer = new Book();
        var who = new Mind(5); who.Awaken();
        drawer.Draw("fish", who.Active[0], null); drawer.LookAtGallery();
        drawer.Draw("fish", who.Active[0], null);
        Expect(drawer.NewDrawings.SequenceEqual(new[] { "fish" }), "a symbol drawn better is news again");
        for (int k = 0; k < Shaped; k++) drawer.Draw("fish", who.Active[0], null);
        drawer.LookAtGallery(); drawer.Draw("fish", who.Active[0], null);
        Expect(!drawer.GalleryNews, "once the symbol has its shape another sheet of it is no news");
        drawer.Sketched(new[] { ("door", 40) });
        Expect(drawer.NewDrawings.SequenceEqual(new[] { "thing:door" }), "a thing the local AI has drawn is news");
        drawer.LookAtGallery(); drawer.Sketched(new[] { ("door", 40) });
        Expect(!drawer.GalleryNews && !Again(drawer).GalleryNews, "until it is looked at");
        drawer.Sketched(new[] { ("door", 55) });
        Expect(drawer.GalleryNews, "a better drawing of it is news again");
        var older = Again(book, false);
        older.Sketched(new[] { ("door", 40) });
        Expect(!older.GalleryNews, "what already hangs in a book from before is no news");
        var fresh = new Book();
        Expect(!fresh.News && fresh.Stage == 0, "an empty book holds no news");
        fresh.Give(Wishes.All[0].Id);
        var mind = new Mind(5);
        mind.Awaken();
        var life = mind.Active[0];
        Expect(fresh.Come(life, null, 3) != null && fresh.WishNews && fresh.News && Again(fresh).WishNews, "a wish that came true is news of the wishes");
        fresh.LookAtWishes();
        Expect(!fresh.WishNews && fresh.WishesSeen == 1 && !Again(fresh).WishNews, "until the wishes are looked at");
        return wrong.ToArray();
    }
}
