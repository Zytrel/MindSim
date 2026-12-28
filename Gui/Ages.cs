// What the age of a life lets it say and draw. A baby only babbles and scribbles, a child speaks its first words
// and draws clumsily, a young person speaks in simple sentences with a hand that is nearly sure, and from
// adulthood on a life speaks fluently and shows every symbol as it is. This holds however far the world around
// it has come: what a reality has reached (the collection of the local AI, the symbols of the catalogue) is the
// upper limit, the age decides how much of it can already be heard and seen.
// The same in the web version (web/js/ages.js).
namespace MindSim;

static class Ages
{
    /// <summary>The stages of speech: 0 first sounds, 1 babble, 2 first words, 3 simple sentences, 4 fluent.</summary>
    public const int Babble = 1, FirstWords = 2, Sentences = 3, Fluent = 4;

    /// <summary>The names of those stages: [German, English].</summary>
    public static readonly Txt[] Stages =
    {
        new("erste Laute", "first sounds"), new("Gebrabbel", "babble"), new("erste Worte", "first words"),
        new("einfache Sätze", "simple sentences"), new("fließend", "fluent"),
    };

    /// <summary>
    /// How a life speaks when it has lived this much of its span (0 to 1): first sounds and then babble as a baby,
    /// first words in childhood, simple sentences in youth, fluent from adulthood on.
    /// </summary>
    public static int Stage(double lived)
    {
        var limits = LifeCourse.Limits;
        return lived < limits[0] * .4 ? 0 : lived < limits[0] ? Babble : lived < limits[1] ? FirstWords : lived < limits[2] ? Sentences : Fluent;
    }

    /// <summary>
    /// How sure the hand of a life is when it has lived this much of its span, from a scribble (near 0) to the
    /// symbol as it is (1, from adulthood on). It grows within every phase and takes a step at each new one.
    /// </summary>
    public static double Hand(double lived)
    {
        var limits = LifeCourse.Limits;
        static double Between(double from, double to, double x, double a, double b) => from + (to - from) * Math.Clamp((x - a) / (b - a), 0, 1);
        return lived < limits[0] ? Between(.04, .16, lived, 0, limits[0])
             : lived < limits[1] ? Between(.26, .56, lived, limits[0], limits[1])
             : lived < limits[2] ? Between(.66, .92, lived, limits[1], limits[2]) : 1;
    }

    /// <summary>
    /// A line as a life at this stage of speech can say it. Babble has no words at all (it is the same in both
    /// languages), first words keep the one, two or three words that carry the line, and from simple sentences on
    /// the line stays as it is. A line that is babble or first words already (written like that by the local AI)
    /// stays as it is as well. The symbol the line pointed to stays with it: what happened is the same, only the
    /// words for it are missing. "Key" names the moment, so that the same moment always sounds the same.
    /// </summary>
    public static Txt Say(Txt line, int stage, string key)
    {
        if (stage >= Sentences || line.Early > 0) return line;
        string? motif = line.Motif is { Length: > 0 } ? line.Motif : line.Generated ? null : View.SymbolName(line);
        var whole = new Txt(Bare(line.De), Bare(line.En));
        if (stage <= Babble)
        {
            string sounds = Babbled(key, stage == 0);
            return new Txt(sounds, sounds) { Motif = motif, Generated = line.Generated, Early = Babble, Whole = whole };
        }
        var said = children.TryGetValue(whole.De, out var child) ? child : new Txt(Words(whole.De, false), Words(whole.En, true));
        return said with { Motif = motif, Generated = line.Generated, Early = FirstWords, Whole = whole };
    }

    const string Vowels = "aeiou", Starts = "bdgmnptlwj";
    static readonly string[] Breaths = { "", "", "h", "m", "ng", "g" };

    /// <summary>The sounds of a baby: at first one long sound, later one to three words of repeated syllables.</summary>
    internal static string Babbled(string key, bool first)
    {
        int at = 0;
        int Dice(int sides) => Math.Min(sides - 1, (int)(Book.Chance(key, 900 + at++) * sides));
        var sounds = new System.Text.StringBuilder();
        if (first)
        {
            sounds.Append(Breaths[Dice(Breaths.Length)]).Append(Vowels[Dice(5)], 2 + Dice(3));
            if (Dice(2) == 0) sounds.Append('h');
        }
        else
        {
            int words = 1 + Dice(3);
            for (int w = 0; w < words; w++)
            {
                if (w > 0) sounds.Append(' ');
                char start = Starts[Dice(Starts.Length)], vowel = Vowels[Dice(5)];
                int times = 1 + Dice(3);
                for (int t = 0; t < times; t++) sounds.Append(start).Append(Dice(4) == 0 ? Vowels[Dice(5)] : vowel);
            }
        }
        sounds[0] = char.ToUpperInvariant(sounds[0]);
        return sounds.ToString();
    }

    /// <summary>
    /// The first words for the lines of the catalogue a child can meet (web/firstwords.json, by the German line): written
    /// by hand, because leaving words out easily turns a line round ("Everyone else is invited" is no "Invited").
    /// </summary>
    static readonly Dictionary<string, Txt> children = Read();

    static Dictionary<string, Txt> Read()
    {
        using var stream = typeof(Ages).Assembly.GetManifestResourceStream("firstwords.json")!;
        using var json = System.Text.Json.JsonDocument.Parse(stream);
        return json.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => new Txt(p.Value[0].GetString()!, p.Value[1].GetString()!));
    }

    /// <summary>An event that proved a premonition right carries the thought behind it in brackets: only what happened counts.</summary>
    static string Bare(string line) => line.IndexOf(" (", StringComparison.Ordinal) is > 0 and int end ? line[..end] : line;

    // Words that carry nothing by themselves: a child leaves them out.
    static readonly HashSet<string> smallDe = new((
        "der die das den dem des ein eine einen einem einer eines und oder aber in im an am auf aus ab bei beim mit nach von vom vor zu zum zur " +
        "für über unter um durch gegen bis ins ans aufs ist sind war wird werden wurde hat haben sich es er sie man " +
        "noch schon nur auch so wie als dass doch mal sehr ganz mehr wieder endlich plötzlich sein seine seinen seinem seiner ihr ihre ihren " +
        "ihrem ihrer dieser diese dieses jemand jemanden jemandem etwas was wer wo da dann wenn weil zwischen soll sollen muss müssen darf dürfen kann können will wollen").Split(' '));
    static readonly HashSet<string> smallEn = new((
        "the a an and or but in on at to of for from with by into onto over under out up down off is are was were be been being has have had " +
        "gets get it its he she they them his her their this that these those still already only also so as than then very again " +
        "finally suddenly someone somebody something what who where when while there here just too much more longer between should would can will does do did").Split(' '));
    // Words that turn the meaning round: they are never left out.
    static readonly HashSet<string> turnsDe = new("nicht kein keine keinen keinem keiner nie niemals niemand niemanden niemandem nichts nirgends ohne kaum fast beinahe statt".Split(' '));
    static readonly HashSet<string> turnsEn = new("not no never nobody none nothing nowhere without neither nor cannot hardly almost nearly instead".Split(' '));

    static bool Turns(string word, HashSet<string> turns) => turns.Contains(word.ToLowerInvariant()) || word.EndsWith("n’t", StringComparison.Ordinal) || word.EndsWith("n't", StringComparison.Ordinal);

    /// <summary>
    /// The first words of a child for any other line: two or three words that carry it, above all its things and what
    /// happens to them. Where a word turns the meaning round, it stays, with what it belongs to.
    /// </summary>
    internal static string Words(string line, bool english)
    {
        var small = english ? smallEn : smallDe;
        var turns = english ? turnsEn : turnsDe;
        var all = Bare(line).Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => w.Trim(',', '.', ':', ';', '!', '?', '"', '„', '“', '”', '‚', '‘', '’', '\'', '…')).Where(w => w.Length > 0).ToList();
        if (all.Count == 0) return line;
        bool Carries(int k) => k >= 0 && k < all.Count && !small.Contains(all[k].ToLowerInvariant()) && !Turns(all[k], turns);
        var carrying = Enumerable.Range(0, all.Count).Where(Carries).ToList();
        // German: a word right before a thing only says what the thing is like.
        bool Describes(int k) => !english && k > 0 && k + 1 < all.Count && char.IsUpper(all[k + 1][0]) && !char.IsUpper(all[k][0]) && all[k][^1] is ('e' or 'n' or 'r' or 's' or 'm');
        var said = new SortedSet<int>();
        int turn = all.FindIndex(w => Turns(w, turns));
        if (turn >= 0)
        {
            said.Add(turn);
            int next = turn + 1;
            if (next < all.Count && all[next].ToLowerInvariant() is "mehr" or "longer" or "more" or "one") said.Add(next++);
            // What it belongs to: up to two words right behind it, or the next one, and the word or two before it.
            var behind = carrying.Where(k => k >= next && (k == next || !Describes(k))).ToList();
            foreach (int k in behind.Take(behind.Count > 1 && behind[1] == behind[0] + 1 ? 2 : 1)) said.Add(k);
            var before = carrying.Where(k => k < turn).ToList();
            foreach (int k in before.Skip(before.Count - (behind.Count == 0 ? 2 : 1))) said.Add(k);
            if (before.Count == 0) said.UnionWith(behind.Take(english ? 3 : 2));
        }
        else if (carrying.Count == 0) said.UnionWith(Enumerable.Range(0, Math.Min(3, all.Count)));
        else if (!english && carrying.Where(k => k > 0 && char.IsUpper(all[k][0])).ToList() is { Count: > 0 } things)
        {
            // German writes its nouns with a capital letter: the first and the last thing, and what happens.
            said.Add(things[0]); said.Add(things[^1]);
            int happens = carrying.FindLastIndex(k => !things.Contains(k) && k > 0 && !Describes(k));
            if (happens < 0) happens = carrying.FindLastIndex(k => !things.Contains(k));
            if (happens >= 0) said.Add(carrying[happens]);
        }
        else { said.Add(carrying[0]); foreach (int k in carrying.Skip(Math.Max(0, carrying.Count - 2))) said.Add(k); }
        string words = string.Join(' ', said.Select(k => all[k]));
        return char.ToUpper(words[0]) + words[1..];
    }

    static string Written(Txt text)
    {
        using var stream = new MemoryStream();
        using (var w = new System.Text.Json.Utf8JsonWriter(stream)) Saved.Text(w, null, text);
        return System.Text.Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>The self-test "--ages-test": what the ages say and how sure their hands are.</summary>
    internal static int Test()
    {
        int failures = 0;
        void Expect(bool ok, string what) { Console.WriteLine((ok ? "  ok    " : "  FAIL  ") + what); if (!ok) failures++; }
        var limits = LifeCourse.Limits;
        Expect(Stage(0) == 0 && Stage(limits[0] * .5) == Babble && Stage(limits[0]) == FirstWords && Stage(limits[1]) == Sentences && Stage(limits[2]) == Fluent && Stage(1) == Fluent,
            "a baby makes sounds and babbles, a child speaks first words, youth simple sentences, from adulthood on fluent");
        var hands = Enumerable.Range(0, 101).Select(k => Hand(k / 100.0)).ToArray();
        Expect(hands[0] < .06 && hands.Zip(hands.Skip(1)).All(p => p.Second >= p.First) && Hand(limits[0] - .001) < .2 && Hand(limits[1] - .001) < .6 && Hand(limits[2] - .001) < .95 && Hand(limits[2]) == 1,
            "the hand grows with the years: a scribble as a baby, sure from adulthood on");

        var line = new Txt("Findet einen besten Freund", "Finds a best friend");
        var babble = Say(line, Babble, "7#3");
        Expect(babble.De == babble.En && babble.Early == Babble && babble.De.All(c => char.IsLetter(c) || c == ' ') && babble.De.Length is >= 2 and <= 24 && Say(line, Babble, "7#3").De == babble.De,
            $"a baby only babbles, the same in both languages and the same for the same moment: \"{babble.De}\"");
        var sound = Say(line, 0, "7#3");
        Expect(!sound.De.Contains(' ') && sound.De.Length <= 8, $"its very first sounds are a single one: \"{sound.De}\"");
        var many = Enumerable.Range(0, 400).Select(k => Babbled("life#" + k, k % 3 == 0)).ToArray();
        Expect(many.Distinct().Count() > 250 && many.All(s => s.Length >= 2 && char.IsUpper(s[0])), $"babble differs from moment to moment ({many.Distinct().Count()} of 400 differ): {string.Join(", ", many.Take(8))}");
        var words = Say(line, FirstWords, "7#3");
        Expect(words.Early == FirstWords && words.De == "Bester Freund gefunden" && words.En == "Found best friend", $"a child keeps the words that carry the line: \"{words.De}\" / \"{words.En}\"");
        Expect(words.Whole is { } whole && whole.De == line.De && whole.En == line.En && Saved.Text(System.Text.Json.JsonDocument.Parse(Written(words)).RootElement) == words
               && Saved.Text(System.Text.Json.JsonDocument.Parse("[\"Hund weg\",\"Dog gone\",null,false,2]").RootElement) is { Early: FirstWords, Whole: null },
            "the whole line stays with the memory, also when it is written down; an older memory has none and is read all the same");
        // Lines nobody has written a child's words for: what turns the meaning round stays.
        foreach (var (de, en, childDe, childEn) in new[]
                 {
                     ("Beim Schwimmen friert der Zeh nicht mehr", "The toe no longer freezes while swimming", "Friert Zeh nicht mehr", "Toe no longer freezes"),
                     ("Ein Winter, der nie enden soll", "A winter that should never end", "Winter nie enden", "Winter never end"),
                     ("Niemand findet den roten Ball", "Nobody finds the red ball", "Niemand findet Ball", "Nobody finds red ball"),
                     ("Läuft ohne Schuhe über die Wiese", "Runs across the meadow without shoes", "Läuft ohne Schuhe", "Meadow without shoes"),
                     ("Die Angst vor dem Hund verschwindet", "The fear of the dog disappears", "Angst Hund verschwindet", "Fear dog disappears"),
                 })
        {
            var made = Say(new Txt(de, en), FirstWords, "7#9");
            Expect(made.De == childDe && made.En == childEn, $"what turns the meaning round stays: \"{made.De}\" / \"{made.En}\"");
        }
        var school = Say(new Txt("Wird im Garten gerufen", "Is called in the garden"), FirstWords, "7#4");
        Expect(school.De == "Garten gerufen" && school.En == "Called garden", $"small words are left out: \"{school.De}\" / \"{school.En}\"");
        var proved = Say(new Txt("Der Zug ist schon fort (Vorahnung war: \"Die Uhr geht doch nach\")", "The train is already gone (the premonition was: \"That clock must be slow\")") { Motif = "clock" }, FirstWords, "7#5");
        Expect(!proved.De.Contains('(') && !proved.En.Contains('(') && proved.Motif == "clock", $"of a premonition that came true only what happened is said, and its symbol stays: \"{proved.De}\"");
        Expect(ReferenceEquals(Say(line, Sentences, "7#3"), line) && ReferenceEquals(Say(line, Fluent, "7#3"), line) && ReferenceEquals(Say(babble, FirstWords, "7#3"), babble),
            "from simple sentences on a line stays as it is, and what is babble already is not said anew");
        Expect(Say(new Txt("Der erste Schnee fällt", "The first snow falls"), Babble, "1#1").Motif == View.SymbolName(new Txt("Der erste Schnee fällt", "The first snow falls")),
            "the symbol a line pointed to stays with the babble");
        // The catalogue: every line of a child still says something, in both languages.
        int lines = 0, empty = 0, same = 0;
        int without = 0;
        foreach (string group in new[] { "Child+", "Child-" })
            foreach (var first in Stories.Catalogue[group])
                for (var scene = first; scene != null; scene = scene.Later) if (!children.ContainsKey(scene.Text.De)) without++;
        without += Stories.Echoes.Count(e => !children.ContainsKey(e.Thought.De) || !children.ContainsKey(e.Outcome.De));
        Expect(without == 0, $"every line of the catalogue a child can meet has a child's own words ({children.Count}; {without} without)");
        foreach (string group in new[] { "Child+", "Child-", "Quiet+", "Quiet-" })
            foreach (var scene in Stories.Catalogue[group])
            {
                var said = Say(scene.Text, FirstWords, "c#" + lines++);
                if (said.De.Length < 2 || said.En.Length < 2) empty++;
                if (said.De == scene.Text.De) same++;
            }
        if (Environment.GetEnvironmentVariable("MINDSIM_AGES_SHOW") != null)
            foreach (string group in new[] { "Child+", "Child-", "Quiet+" })
                foreach (var scene in Stories.Catalogue[group].Take(14))
                {
                    var said = Say(scene.Text, FirstWords, "s#" + scene.Text.En.Length);
                    Console.WriteLine($"        {scene.Text.De,-58} {said.De,-34} {said.En}");
                }
        Expect(empty == 0 && same < lines / 4, $"every line of the catalogue a child can meet becomes first words ({lines} lines, {same} stay whole because they are that short)");
        // Your own reality has no laid-out path, but it has an age: it begins as a baby too, and again when it starts anew.
        var mind = new Mind(41) { RareChance = 0 }; mind.Awaken();
        var own = new List<MemoryStar>();
        for (int k = 0; k < 2_000_000 && own.Count < 2; k++)
        {
            mind.Compute(.5); mind.Spawn(.5);
            own = mind.Archive.Where(a => a.IsThis).ToList();
        }
        // (A premonition that came true, a story handed on or a figure of a new kind are not counted: only what it says on its own.)
        bool Fits(MemoryStar life)
        {
            int span = life.Life.SubjectiveTime, babies = 0, grown = 0;
            foreach (var m in life.Events)
            {
                double lived = (double)m.Time / span;
                if (lived < limits[0] && m.Text.Early != Babble) return false;
                if (lived < limits[0]) babies++;
                if (lived >= limits[2]) { if (m.Text.Early != 0) return false; grown++; }
            }
            return babies > 0 && grown > 0;
        }
        Expect(own.Count == 2 && own.All(Fits) && mind.Active.Single(i => i.IsThis) is { HasPhases: false } now && now.AgePhase == LifeCourse.PhaseAt(now.SubjectiveTime, now.Physics.Lifespan),
            $"your own reality babbles as a baby, speaks in whole lines once grown, and begins as a baby again when it starts anew: \"{own.LastOrDefault()?.Events.FirstOrDefault()?.Text.De}\"");
        // Windows only: the collection of the local AI gives every age the lines it can say.
        LocalAi.AgesTest(Expect);
        Console.WriteLine(failures == 0 ? "the ages work" : $"{failures} checks failed");
        return failures == 0 ? 0 : 1;
    }
}
