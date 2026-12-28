// The help explains only what has already happened in this world (Tobias's wish); how to use the app it explains from
// the start. Most of it the book of discoveries can prove: "after" in web/help.json names the stars a card waits for.
// What the book has no star for (an eclipse, a blue screen, points in a knot) is noticed here, and the book keeps it as
// its part "help", together with the cards that were looked at: a card that has just come carries the small star of
// everything new, and so does its chapter and the button of the help. Shared with the web version (js/helpseen.js).
using System.Text.Json;

namespace MindSim;

sealed partial class Book
{
    /// <summary>What has happened, by the names of the cards. "old": this book was filled before it was noticed at all.</summary>
    readonly HashSet<string> met = new(StringComparer.Ordinal);
    readonly HashSet<string> helpLooked = new(StringComparer.Ordinal);
    bool helpRead;
    (int Found, int Met, int Looked) helpCounted = (-1, 0, 0);
    bool helpNews;

    /// <summary>For the preview pictures: every card is there.</summary>
    internal bool ExplainsAll;

    /// <summary>Something the help has a card for has happened.</summary>
    public void Meet(string card)
    {
        if (met.Add(card)) Changes++;
    }

    /// <summary>
    /// Whether what a card explains has happened. "after" holds the proofs, any one of them is enough: a star of the
    /// book, "rare.*" for any star that begins so, or something noticed. "a+b" asks for both.
    /// </summary>
    internal bool Explains(View.HelpCard card) => card.After == null || ExplainsAll || met.Contains(card.Id)
        || card.After.Split(' ').Any(proof => proof.Split('+').All(Happened));

    bool Happened(string what) => what.EndsWith('*') ? found.Any(d => d.Id.StartsWith(what[..^1], StringComparison.Ordinal)) : Has(what) || met.Contains(what);

    /// <summary>A card that has come and was not looked at yet.</summary>
    internal bool HelpNew(View.HelpCard card) => card.After != null && !ExplainsAll && !helpLooked.Contains(card.Id) && Explains(card);

    /// <summary>The help holds something new. (Asked in every picture, so it is only counted again after a change.)</summary>
    public bool HelpNews
    {
        get
        {
            var now = (found.Count, met.Count, helpLooked.Count);
            if (helpCounted != now) (helpCounted, helpNews) = (now, View.helpChapters.Any(c => c.Cards.Any(HelpNew)));
            return helpNews;
        }
    }

    internal void LookAtHelp(IEnumerable<View.HelpCard> cards)
    {
        foreach (var card in cards) if (HelpNew(card)) { helpLooked.Add(card.Id); Changes++; }
    }

    void WriteHelp(Utf8JsonWriter w)
    {
        void List(string name, HashSet<string> ids)
        {
            w.WriteStartArray(name);
            foreach (string id in ids) w.WriteStringValue(id);
            w.WriteEndArray();
        }
        w.WriteStartObject("help");
        List("met", met);
        List("looked", helpLooked);
        w.WriteEndObject();
    }

    bool ReadHelp(JsonElement e)
    {
        if (e.ValueKind != JsonValueKind.Object) return true;
        void List(string name, HashSet<string> ids)
        {
            if (!e.TryGetProperty(name, out var list) || list.ValueKind != JsonValueKind.Array) return;
            foreach (var id in list.EnumerateArray()) if (id.ValueKind == JsonValueKind.String && ids.Count < 1000) ids.Add(id.GetString()!);
        }
        List("met", met);
        List("looked", helpLooked);
        return helpRead = true;
    }

    /// <summary>
    /// After reading: a book from before this part that has seen a whole life counts as having seen what it has no star
    /// for as well, and nothing in the help is new to whoever filled it.
    /// </summary>
    void SettleHelp()
    {
        if (helpRead) return;
        if (Has("life.first")) met.Add("old");
        foreach (var card in View.helpChapters.SelectMany(c => c.Cards)) if (HelpNew(card)) helpLooked.Add(card.Id);
    }

    /// <summary>Checks the help on a book that a world has filled. Returns what is wrong.</summary>
    internal static string[] HelpTest(Book book)
    {
        var wrong = new List<string>();
        void Expect(bool ok, string what) { if (!ok) wrong.Add("help: " + what); }
        static Book Again(Book b, bool part = true)
        {
            var node = System.Text.Json.Nodes.JsonNode.Parse(b.Bytes())!.AsObject();
            if (!part) node.Remove("help");
            using var doc = JsonDocument.Parse(node.ToJsonString());
            return Read(doc.RootElement);
        }
        var cards = View.helpChapters.SelectMany(c => c.Cards).ToArray();
        View.HelpCard Of(string id) => cards.First(c => c.Id == id);
        var known = cards.Select(c => c.Id).Append("old").ToHashSet();
        foreach (var card in cards.Where(c => c.After != null))
            foreach (string proof in card.After!.Split(' ', '+'))
                Expect(Stars.ContainsKey(proof) || known.Contains(proof) || (proof.EndsWith('*') && Stars.Keys.Any(s => s.StartsWith(proof[..^1]))), $"{card.Id} waits for \"{proof}\", which does not exist");
        var fresh = new Book();
        Expect(cards.Where(fresh.Explains).All(c => c.After == null) && fresh.Explains(Of("turn")) && fresh.Explains(Of("mind")) && !fresh.Explains(Of("bluescreen")) && !fresh.HelpNews,
               "a new world only explains how to use the app and what is there from the start");
        fresh.Meet("eclipse");
        Expect(fresh.Explains(Of("eclipse")) && fresh.HelpNew(Of("eclipse")) && fresh.HelpNews && !fresh.Explains(Of("duet")), "what is noticed is explained and new, and nothing else");
        Expect(Again(fresh).HelpNew(Of("eclipse")) && !Again(fresh).Explains(Of("duet")), "also after the book was opened again");
        fresh.LookAtHelp(cards);
        Expect(!fresh.HelpNews && fresh.Explains(Of("eclipse")) && !Again(fresh).HelpNews, "until it is looked at");
        fresh.Discover("able.empathy");
        Expect(!fresh.Explains(Of("feel")) && fresh.Explains(Of("ableglow")), "an ability alone does not explain what it does");
        fresh.Meet("feel");
        Expect(fresh.Explains(Of("feel")), "its first thread does");
        var old = Again(book, false);
        Expect(book.Has("life.first") && old.Explains(Of("bluescreen")) && old.Explains(Of("eclipse")) && old.Explains(Of("echo")) && !old.HelpNews, "a book from before this part counts as having seen what it has no star for, and nothing lights up");
        Expect(!Again(old).HelpNews && Again(old).Explains(Of("eclipse")), "and stays so");
        Expect(cards.Where(c => c.After != null && !old.Explains(c)).All(c => !c.After!.Split(' ').Contains("old")), "only what a star of the book could prove stays hidden in it");
        return wrong.ToArray();
    }
}

partial class View
{
    HelpCard[] helpShown = [];
    readonly HashSet<string> helpFresh = new(StringComparer.Ordinal);
    /// <summary>The book the shown cards were gathered from; null: gather them again.</summary>
    Book? helpBook;
    bool helpMore;
    double helpWatchedAt;

    /// <summary>The cards of the chapter that can be there now. They stay as they are until the chapter is opened again: nothing moves while you read.</summary>
    void GatherHelp()
    {
        helpBook = book;
        if (!helpChapters[helpChapter].Cards.Any(book.Explains)) helpChapter = 0;
        helpShown = helpChapters[helpChapter].Cards.Where(book.Explains).ToArray();
        helpFresh.Clear();
        helpFresh.UnionWith(helpShown.Where(book.HelpNew).Select(c => c.Id));
        book.LookAtHelp(helpShown);
        helpMore = helpChapters.Any(c => !c.Cards.All(book.Explains));
    }

    /// <summary>The small star on the "Help" button while it explains something you have not read yet.</summary>
    void HelpMark(float x, float y)
    {
        if (book.HelpNews && !help) NewMark(x, y);
    }

    /// <summary>What happens in the picture and has a card in the help, but no star in the book.</summary>
    void WatchForHelp()
    {
        double now = Raylib_cs.Raylib.GetTime();
        if (!IntroDone || now - helpWatchedAt < .2) return;
        helpWatchedAt = now;
        if (book.Found.Count > 0) book.Meet("star");
        if (flights.Count > 0) book.Meet("play");
        if (viewTime - duetStart < 6) book.Meet("duet");
        if (Remote >= 150) book.Meet("infinity");
        if (giftOpen) book.Meet("gift");
        foreach (var b in bubbles.Values)
        {
            var i = b.Reality;
            if (b.Bluescreen) { book.Meet("bluescreen"); continue; }
            if (i.Alien) book.Meet("alien");
            if (i.Rarity != Rarity.None) book.Meet("rare");
            if (i.Moments.Count > 0) book.Meet("sparks");
            if (i.Fixation > .35) book.Meet("knot");
            if (i.Fork != null) book.Meet("decision");
            if (i.Waiting) book.Meet("aiwait");
            if (b.FigureFade > 0 && b.FigureAge < 4) book.Meet("figure");
            if (b.Shadow > .5f) book.Meet("eclipse");
        }
    }
}
