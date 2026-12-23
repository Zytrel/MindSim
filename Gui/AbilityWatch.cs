// How the abilities of the Mind develop (see Abilities.cs): the book of discoveries gathers the experiences that fit
// each one, and when a life comes home and enough are gathered, the ability awakes, as a star of the book.
//
//   Memory          lives that have come home
//   Empathy         thoughts that found their way from one reality to another
//   Foresight       premonitions that came true
//   Harmony         everything that sounded (moments with a symbol of sound)
//   Imagination     the different symbols lives came home with (the stars of the book)
//   Connectedness   stories that went on
//   Creative power  the drawings of the gallery
//
// Three of them read what the book knows anyway, so a Mind with a long history finds them soon; the other four are
// counted from now on (the part "abilities" of the book). Awake is an ability once its star is in the book.
using System.Text.Json;

namespace MindSim;

partial class Book
{
    readonly Dictionary<string, long> gathered = new(StringComparer.Ordinal);
    /// <summary>So many lives had come home when an ability last awoke: they come one at a time, with some lives between.</summary>
    public long AbleSince { get; private set; } = -1000;
    /// <summary>So many lives lie between two awakenings at least.</summary>
    public const int AbleRest = 6;

    public bool Awake(Ability ability) => Has("able." + Abilities.Of(ability).Id);
    public IEnumerable<AbilityKind> AwakeAbilities => Abilities.All.Where(a => Has("able." + a.Id));

    /// <summary>So many fitting experiences this Mind has gathered for an ability.</summary>
    public long Gathered(Ability ability) => ability switch
    {
        Ability.Memory => Lives,
        Ability.Imagination => found.Count(d => d.Id.StartsWith("sym.", StringComparison.Ordinal)),
        Ability.Creation => Leaves().Sum(l => (long)l.Count),
        _ => gathered.GetValueOrDefault(Abilities.Of(ability).Id),
    };

    internal void Gather(Ability ability)
    {
        string id = Abilities.Of(ability).Id;
        // Once it is awake there is nothing left to count.
        if (Has("able." + id)) return;
        gathered[id] = gathered.GetValueOrDefault(id) + 1;
        Changes++;
    }

    /// <summary>The ability that may awake now, if any: enough is gathered, and the last one is some lives ago.</summary>
    internal AbilityKind? Ripe() =>
        Lives - AbleSince < AbleRest ? null : Abilities.All.FirstOrDefault(a => !Has("able." + a.Id) && Gathered(a.Ability) >= a.Needs);

    internal void Awoke() { AbleSince = Lives; Changes++; }

    void WriteAbilities(Utf8JsonWriter w)
    {
        if (gathered.Count == 0 && AbleSince < 0) return;
        w.WriteStartObject("abilities");
        w.WriteStartObject("gathered");
        foreach (var (id, n) in gathered.OrderBy(g => g.Key, StringComparer.Ordinal)) w.WriteNumber(id, n);
        w.WriteEndObject();
        if (AbleSince >= 0) w.WriteNumber("since", AbleSince);
        w.WriteEndObject();
    }

    bool ReadAbilities(JsonElement e)
    {
        if (e.ValueKind != JsonValueKind.Object) return true;
        if (e.TryGetProperty("gathered", out var g) && g.ValueKind == JsonValueKind.Object)
            foreach (var n in g.EnumerateObject())
                if (n.Value.TryGetInt64(out long count)) gathered[n.Name] = Math.Max(0, count);
        if (e.TryGetProperty("since", out var since) && since.TryGetInt64(out long s)) AbleSince = s;
        return true;
    }
}

sealed partial class Scout
{
    /// <summary>An ability of the Mind has awoken with the life that just came home (the view lets the sky glow, quietly).</summary>
    public Action<AbilityKind, Reality>? Awoke;

    /// <summary>The Mind asks here whether an ability is awake: the book knows (it can be exchanged while the Mind stays).</summary>
    void AnswerAbilities() => mind.Able = ability => book.Awake(ability);

    /// <summary>A moment has happened: what in it feeds an ability.</summary>
    void AbilityLived(Reality i, Moment m)
    {
        if (m.Origin is { } origin && origin.LifeId != i.LifeId && m.Wing == null && !m.Handed) book.Gather(Ability.Foresight);
        if (m.StoryStart >= 0 || m.Handed) book.Gather(Ability.Connectedness);
        if (View.SymbolName(m.Text) is { } symbol && Abilities.Sounds.Contains(symbol)) book.Gather(Ability.Harmony);
    }

    /// <summary>A life has come home: with it an ability may awake.</summary>
    void AbilityEnded(Reality i, Txt? core)
    {
        if (book.Ripe() is not { } able) return;
        book.Awoke();
        Note("able." + able.Id, i, able.Can);
        i.Tell(Txt.Both(en => en ? $"brings the Mind a new ability: {able.Name.En}, grown {able.From.En}. {able.Can.En}" : $"bringt dem Geist eine neue Fähigkeit: {able.Name.De}, gewachsen {able.From.De}. {able.Can.De}"));
        Awoke?.Invoke(able, i);
    }
}

partial class Book
{
    internal static string[] AbilityTest()
    {
        var wrong = new List<string>();
        void Expect(bool ok, string what) { if (!ok) wrong.Add(what); }
        static bool Said(Txt t) => t.De.Length > 3 && t.En.Length > 3 && t.De != t.En;
        Expect(Abilities.All.Length == 7 && Abilities.All.Select((a, k) => (int)a.Ability == k).All(x => x)
            && Abilities.All.All(a => Said(a.Name) && Said(a.Can) && Said(a.From) && a.Needs > 0 && Stars.TryGetValue("able." + a.Id, out var star) && star.Title.De == a.Name.De && star.Title.En == a.Name.En)
            && Abilities.Sounds.Count > 0 && Abilities.Sounds.All(s => View.SymbolNames.Contains(s)),
            "the catalogue has seven abilities, in both languages, each with its star in the book, and the sounds are symbols that exist");

        // The figures of a new kind: on the sheet, the same for the same seed, and no two alike.
        var figures = Enumerable.Range(1, 200).Select(Abilities.MadePaths).ToList();
        Expect(figures.All(f => f.Length >= 8 && f.All(p => p.Length >= 6 && p.Length % 2 == 0 && p.All(c => c is >= -9 and <= 9)))
            && figures.Select(f => string.Join(";", f.Select(p => string.Join(",", p)))).Distinct().Count() >= 198
            && Abilities.MadePaths(77).SelectMany(p => p).SequenceEqual(Abilities.MadePaths(77).SelectMany(p => p)),
            "figures of a new kind lie on the sheet of the symbols, and no two are alike");
        Expect(View.SymbolName(new Txt("x", "x") { Motif = Abilities.Imagined("bird", "tree") }) == "bird" && View.SymbolName(new Txt("x", "x") { Motif = Abilities.Made(5) }) == null
            && View.SymbolOf(false, new Moment(1, new Txt("x", "x") { Motif = Abilities.Imagined("bird", "tree") }, .5, true)) == "bird",
            "a picture imagined from two symbols counts as its first, a figure of a new kind as none");

        // A world in which nothing is awake runs exactly as one that knows no abilities.
        static string Told(Mind m) => string.Join("|", m.Archive.Take(30).Select(a => a.LifeId + ":" + a.Events.Count + ":" + (a.Events.Count > 0 ? a.Events[^1].Text.En : "")));
        var plain = new Mind(33); plain.Awaken();
        var asleep = new Mind(33) { Able = _ => false }; asleep.Awaken();
        for (int k = 0; k < 400_000; k++) { plain.Compute(.5); plain.Spawn(.5); asleep.Compute(.5); asleep.Spawn(.5); if (plain.CompletedCount >= 30) break; }
        Expect(plain.CompletedCount >= 30 && Told(plain) == Told(asleep), "while no ability is awake the world runs as it always did");
        Expect(plain.Archive.All(a => a.Events.All(e => !e.Handed && e.Text.Motif?.Contains('+') != true && e.Text.Motif?.StartsWith("made:") != true)), "and nothing happens in it that takes an ability");

        // With everything awake each of the seven shows in the world.
        var mind = new Mind(34) { Able = _ => true, RareChance = 0 }; mind.Awaken();
        int felt = 0, passed = 0, far = 0;
        mind.Felt += (_, _) => felt++;
        mind.PassedOn += (_, _) => passed++;
        mind.Echo += (_, _, hunch) => { if (hunch.Due > 0) far++; };
        var said = new HashSet<string>();
        var lines = new List<Entry>();
        for (int k = 0; k < 4_000_000 && mind.CompletedCount < 400; k++)
        {
            mind.Compute(.5); mind.Spawn(.5);
            foreach (var a in mind.Active)
                foreach (var e in a.History.Skip(Math.Max(0, a.History.Count - 6)))
                    if (e.Kind == Kind.Signal && said.Add(a.LifeId + ":" + e.Section + ":" + e.Text.En)) lines.Add(e);
        }
        var events = mind.Archive.Where(a => !a.Alien).SelectMany(a => a.Events.Select(e => (Life: a, Moment: e))).ToList();
        Expect(lines.Any(e => e.Text.En.StartsWith("dreams of an earlier life: ‘") && e.Text.De.StartsWith("träumt von einem früheren Leben: ‚")), "memory: a reality dreams of an earlier life");
        Expect(felt > 0 && lines.Any(e => e.Text.En.StartsWith("senses the joy of ") || e.Text.En.StartsWith("senses how heavy things are for ")), "empathy: a reality senses the mood of another");
        Expect(far > 0 && events.Any(x => x.Moment.Text.En.Contains(" (foreseen long ago, in cycle ") && x.Moment.Origin != null && x.Moment.Strength >= .8
                && Witness.Plain(x.Moment.Text).En.IndexOf(" (", StringComparison.Ordinal) < 0),
            "foresight: a premonition reaches far ahead and comes true many cycles later");
        var imagined = events.Where(x => x.Moment.Text.Motif?.Contains('+') == true).ToList();
        Expect(imagined.Count > 0 && imagined.All(x => x.Moment.Good && x.Moment.Text.Motif!.Split('+') is { Length: 2 } two && two[0] != two[1] && two.All(s => View.SymbolNames.Contains(s)))
            && lines.Any(e => e.Text.En.StartsWith("joins two pictures in its imagination: ")), "imagination: two symbols of a life join into a new picture");
        var handed = events.Where(x => x.Moment.Handed).ToList();
        Expect(passed > 0 && handed.Count > 0 && handed.All(x => x.Moment.Origin is { } o && o.LifeId != x.Life.LifeId && x.Moment.Good)
            && lines.Any(e => e.Text.En.StartsWith("passes a story on: it goes on in ")) && lines.Any(e => e.Text.En.StartsWith("goes on with a story that began in ")),
            "connectedness: a story goes on in another reality");
        var made = events.Where(x => x.Moment.Text.Motif?.StartsWith("made:") == true).ToList();
        Expect(made.Count > 0 && made.All(x => x.Moment.Good && x.Moment.Strength >= .6 && x.Moment.Text.En == "Creates a figure that never existed before"), "creative power: figures of a new kind arise");

        // The book lets them awake one at a time, each with a life that comes home, and keeps what it gathered.
        var world = new Mind(35) { RareChance = 0 }; world.Awaken();
        var book = new Book();
        var scout = new Scout(world, book);
        var awoke = new List<(AbilityKind Kind, long Lives)>();
        scout.Awoke = (kind, life) => awoke.Add((kind, book.Lives));
        for (int k = 0; k < 40_000_000 && awoke.Count < 3; k++) { world.Compute(.5); world.Spawn(.5); scout.Look(); }
        Expect(awoke.Count == 3 && awoke[0].Kind.Ability == Ability.Memory && awoke[0].Lives == Abilities.Of(Ability.Memory).Needs
            && awoke.Zip(awoke.Skip(1)).All(p => p.Second.Lives - p.First.Lives >= AbleRest) && awoke.All(a => book.Has("able." + a.Kind.Id))
            && book.Found.Where(d => d.Id.StartsWith("able.")).All(d => d.Line != null && d.Who != null),
            "abilities awake one at a time with a life that comes home, memory first, each as a star with its line");
        Expect(world.Able != null && world.Able(Ability.Memory) && Abilities.All.Count(a => world.Able(a.Ability)) == 3, "and the Mind asks the book which ones are awake");
        using (var doc = JsonDocument.Parse(book.Bytes()))
        {
            var again = Read(doc.RootElement);
            Expect(Abilities.All.All(a => again.Gathered(a.Ability) == book.Gathered(a.Ability) && again.Awake(a.Ability) == book.Awake(a.Ability)) && again.AbleSince == book.AbleSince
                && again.Bytes().AsSpan().SequenceEqual(book.Bytes()), "a book written down and read again has gathered the same");
        }
        Expect(new Book().Bytes().Length > 0 && !System.Text.Encoding.UTF8.GetString(new Book().Bytes()).Contains("abilities"), "an empty book has no such part");
        return wrong.ToArray();
    }

    /// <summary>"--book-test abilities [lives]": when each ability awakes in a long world, and how often its effects come.</summary>
    internal static void AbilityProbe(int most)
    {
        foreach (int seed in new[] { 41, 42, 43 })
        {
            var mind = new Mind(seed); mind.Awaken();
            var book = new Book();
            var scout = new Scout(mind, book);
            var awoke = new List<string>();
            scout.Awoke = (kind, _) => awoke.Add($"{kind.Id} after {book.Lives} lives");
            int felt = 0, passed = 0, far = 0;
            mind.Felt += (_, _) => felt++;
            mind.PassedOn += (_, _) => passed++;
            mind.Echo += (_, _, hunch) => { if (hunch.Due > 0) far++; };
            int dreams = 0;
            var dreamt = new HashSet<Moment>(ReferenceEqualityComparer.Instance);
            var symbols = new List<string>();
            long noted = 0;
            for (long k = 0; k < 400_000_000 && mind.CompletedCount < most; k++)
            {
                mind.Compute(.5); mind.Spawn(.5); scout.Look();
                foreach (var a in mind.Active) if (a.Recalled is { } dream && dreamt.Add(dream)) dreams++;
                if (book.Lives != noted && (noted = book.Lives) is 50 or 100 or 250 or 500 or 1000 or 2000 or 4000) symbols.Add($"{noted}: {book.Gathered(Ability.Imagination)}");
            }
            Console.WriteLine($"  different symbols after lives: {string.Join(", ", symbols)}; {dreams} dreams of an earlier life");
            var events = mind.Archive.Where(a => !a.Alien).SelectMany(a => a.Events).ToList();
            Console.WriteLine($"seed {seed}, {book.Lives} lives: {string.Join("; ", awoke)}");
            Console.WriteLine($"  gathered: {string.Join(", ", Abilities.All.Select(a => $"{a.Id} {book.Gathered(a.Ability)}/{a.Needs}"))}");
            Console.WriteLine($"  effects: {felt} moods sensed, {far} far premonitions ({events.Count(e => e.Text.En.Contains(" (foreseen long ago, "))} came true), {events.Count(e => e.Text.Motif?.Contains('+') == true)} imagined pictures, "
                + $"{passed} stories passed on ({events.Count(e => e.Handed)} went on), {events.Count(e => e.Text.Motif?.StartsWith("made:") == true)} figures created, "
                + $"{mind.Archive.Count(a => !a.Alien && a.Events.Count > 0 && (a.Events[Math.Clamp(a.Peak, 0, a.Events.Count - 1)].Text.Motif is { } m) && (m.Contains('+') || m.StartsWith("made:")))} lives whose strongest was imagined or created");
        }
    }
}
