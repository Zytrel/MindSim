// What is new in the book since you last looked. The small star on the button of the book marks every place that
// holds something new (Tobias's wish): the button, the part of the book, and the new thing itself. It goes out once
// that part has been looked at. The discoveries and the memories keep their own count (Book.cs, Asterisms.cs); here
// are the gallery (a symbol drawn for the first time), the wishes (one has come true) and the universe (the sky has
// become more the Mind's own). The book keeps it as the part "looked". Shared with the web version (js/book.js).
using System.Text.Json;

namespace MindSim;

sealed partial class Book
{
    int symbolsSeen, wishesSeen, stageSeen;
    bool lookedRead;

    int SymbolsDrawn => drawn.Count(l => l.Value.Kept.Count > 0);

    /// <summary>The symbols that were drawn for the first time since you last looked at the gallery.</summary>
    public IEnumerable<string> NewSymbols => drawn.Where(l => l.Value.Kept.Count > 0).Select(l => l.Key).Skip(symbolsSeen);
    public bool GalleryNews => SymbolsDrawn > symbolsSeen;
    /// <summary>So many of the wishes that came true you have looked at: the ones after them are new to you.</summary>
    public int WishesSeen => Math.Min(wishesSeen, granted.Count);
    public bool WishNews => granted.Count > wishesSeen;
    /// <summary>How far the sky has become the Mind's own, in the four steps the book names (0: still plain).</summary>
    public int Stage => Universe.Stage(Lives / (Lives + Universe.Grow));
    public bool UniverseNews => Stage > stageSeen;
    public bool MemoryNews => Remembered.Count > RememberedSeen;
    /// <summary>Some part of the book holds something you have not looked at.</summary>
    public bool News => Unseen > 0 || MemoryNews || GalleryNews || WishNews || UniverseNews;

    public void LookAtGallery() => Looked(ref symbolsSeen, SymbolsDrawn);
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
        w.WriteNumber("gallery", symbolsSeen);
        w.WriteNumber("wishes", wishesSeen);
        w.WriteNumber("universe", stageSeen);
        w.WriteEndObject();
    }

    bool ReadLooked(JsonElement e)
    {
        if (e.ValueKind != JsonValueKind.Object) return true;
        int Number(string name) => e.TryGetProperty(name, out var n) && n.TryGetInt32(out int v) ? Math.Max(0, v) : 0;
        (symbolsSeen, wishesSeen, stageSeen, lookedRead) = (Number("gallery"), Number("wishes"), Number("universe"), true);
        return true;
    }

    /// <summary>After reading: a book from before this part holds no news, and no count is beyond what is there.</summary>
    void SettleLooked()
    {
        if (!lookedRead) (symbolsSeen, wishesSeen, stageSeen) = (SymbolsDrawn, granted.Count, Stage);
        symbolsSeen = Math.Min(symbolsSeen, SymbolsDrawn);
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
        int symbols = book.NewSymbols.Count();
        Expect(symbols > 0 && book.GalleryNews && book.News, "symbols that were drawn for the first time are news of the gallery");
        Expect(Again(book).NewSymbols.SequenceEqual(book.NewSymbols), "and stay news when the book is opened again");
        Expect(!Again(book, false).GalleryNews && !Again(book, false).WishNews && !Again(book, false).UniverseNews, "a book from before this part holds no such news");
        book.LookAtGallery();
        Expect(!book.GalleryNews && !book.NewSymbols.Any() && !Again(book).GalleryNews, "looked at, the gallery holds no news, also after opening the book again");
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
