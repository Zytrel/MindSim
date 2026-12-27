// Local AI, second part: what the model is asked, which of its lines are kept, and how the lives draw them.
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MindSim;

static partial class LocalAi
{
    /// <summary>Lines of one kind: those nobody has seen yet, and those shown before (also in earlier sessions).</summary>
    sealed class Pool<T> where T : class
    {
        public readonly Queue<T> Fresh = new();
        public readonly List<T> Old = new();
        /// <summary>When each line was last shown (see Clock).</summary>
        public readonly Dictionary<T, double> Shown = new(ReferenceEqualityComparer.Instance);
        /// <summary>Lines from the time the collection was still learning to speak: they need not be proper language.</summary>
        public readonly HashSet<T> Early = new(ReferenceEqualityComparer.Instance);
        /// <summary>Which of its lines can be said right now (null: every one). What a life can say follows its age, see Fit.</summary>
        public Func<T, bool>? Fits;
        public int Asked;        // how often the lives wanted such a line since the last batch
        public int Count;        // how often since the use was last measured (see LocalAiSupply.cs)
        public double Rate;      // how often a minute, lately
        public long Wanted;      // when a life last waited for such a line (share of 100 %)
        public long Since;       // since when lives have been waiting for such a line without a break
        public int Barren;       // batches in a row of which nothing could be kept
        public long RestUntil;

        /// <summary>A new line, shown for the first time.</summary>
        public T Take(double now)
        {
            var line = Fresh.Dequeue();
            Old.Add(line);
            Shown[line] = now;
            Wanted = Since = 0;   // whoever still waits for such a line says so again at once
            return line;
        }

        /// <summary>This very line is shown now, whether new or kept.</summary>
        public T Take(T line, double now)
        {
            if (Fresh.Contains(line))
            {
                var others = Fresh.Where(l => l != line).ToList();
                Fresh.Clear();
                foreach (var l in others) Fresh.Enqueue(l);
                Old.Add(line);
            }
            Shown[line] = now;
            Wanted = Since = 0;
            return line;
        }

        /// <summary>
        /// A kept line that may come up again: one that was not shown for a long while ("memory" seconds), the one
        /// shown longest ago first. Nobody is to meet the same line twice in a day. Null if there is none.
        /// </summary>
        public T? Again(double now, double memory, Func<T, bool>? known = null)
        {
            T? best = null;
            double oldest = double.MaxValue;
            foreach (var line in Old)
            {
                double shown = Shown.TryGetValue(line, out double at) ? at : double.MinValue;
                if (shown >= oldest || now - shown < memory || (known != null && known(line)) || (Fits != null && !Fits(line))) continue;
                oldest = shown; best = line;
            }
            if (best != null) { Shown[best] = now; Wanted = Since = 0; }
            return best;
        }

        /// <summary>A kept line may be shown again: it was not shown for long enough, and it can be said right now.</summary>
        public bool Rested(T line, double now, double memory) =>
            (!Shown.TryGetValue(line, out double at) || now - at >= memory) && (Fits == null || Fits(line));

        /// <summary>Lines that could be shown right now: the new ones and the kept ones that have rested long enough.</summary>
        public int Ready(double now, double memory)
        {
            int n = Fresh.Count;
            foreach (var line in Old) if (Rested(line, now, memory)) n++;
            return n;
        }

        public void Clear()
        {
            Fresh.Clear(); Old.Clear(); Shown.Clear(); Early.Clear();
            Asked = Barren = Count = 0; RestUntil = Wanted = Since = 0; Rate = 0;
        }

        /// <summary>A life asks for a line of this pool.</summary>
        public void Ask() { Asked++; Count++; }

        /// <summary>A life stands still for a line of this pool.</summary>
        public void Want(long now)
        {
            if (Since == 0 || now - Wanted > 20_000) Since = now;
            Wanted = now;
        }
    }

    /// <summary>
    /// So long a line that was shown stays away: twelve hours. No exact repeat matters more than the waiting: a
    /// text comes at most once in an evening, and what one day wrote makes time run faster on the next.
    /// </summary>
    const double Memory = 12 * 3600;
    /// <summary>The time of day and date in seconds, by which the collection remembers when a line was shown.</summary>
    static double Clock() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0 + clockShift;
    static double clockShift;   // only the self-test lets hours pass in a moment

    // The settings a life can be in, as the model is told them. Alien realities are missing on purpose:
    // our language has no words for what happens there, so no model can write it either.
    static readonly Dictionary<string, string> scenes = new()
    {
        ["Baby"] = "the first year of a baby (first steps, first words, feeding, sleep, toys, the parents)",
        ["Child"] = "childhood (school, friends, playing, pets, family, small adventures)",
        ["Youth"] = "the teenage years (school, friends, first love, parents, music, exams, a first job)",
        ["Adult"] = "adult life (work, love, family, money, a home, friendships, health)",
        ["Later"] = "old age (grandchildren, old friends, health, memories, the garden, quiet days)",
        ["Everyday"] = "ordinary everyday life (small surprises: the way to work, neighbours, shopping, lost and found things)",
        ["Quiet"] = "a quiet moment for the senses (something seen, heard, smelt or felt for a moment)",
        ["Street"] = "a life on the street, without a home (cold, rain, hunger, a place to sleep, strangers, the few belongings)",
        ["Criminal"] = "a life of petty theft and fraud (a small job, the police, accomplices, loot, the fear of being caught)",
        ["Prison"] = "life in prison (the cell, visiting hours, letters, fellow inmates, the yard, the guards)",
        ["Addiction"] = "a life with an addiction (craving, relapse, clear days, money, people who help or turn away)",
        ["Power"] = "the life of a powerful person (followers, rivals, deals, speeches, trust and betrayal)",
        ["Seclusion"] = "a secluded life, far from other people (the hut, the seasons, animals, silence, rare visitors)",
        ["Belief"] = "a life that has lost its way in a faith and goes round in circles (waiting for signs, praying, fasting, doubting, reading everything as a message, the same unanswered question every day)",
    };

    // Things the model may pick from, for every setting. Without such ideas a small model keeps writing
    // about sun, rain and coffee, whatever the life is like. Everyday life and the premonitions take the general list.
    static readonly Dictionary<string, string[]> ideas = new()
    {
        ["Baby"] = "the first tooth, a rattle, the cot, a bottle, a lullaby, crawling, the pram, a teddy bear, bath time, a nappy, the first laugh, grandma's arms, porridge, a cough at night, the high chair, a mobile above the bed, peekaboo, the dummy, the cat's tail, standing up, a spoon, a nap, a picture book, a big brother, a sock, a blanket, the first banana, a strange face, a ball, a beard".Split(", "),
        ["Child"] = "the first day of school, a loose tooth, a tree house, a bicycle, a best friend, a birthday party, a kite, the playground, a pet, homework, a school trip, a snowman, a secret hiding place, pocket money, a football, a drawing, a swimming lesson, the school play, a scraped knee, a sleepover, a puddle, a marble, the class clown, a strict teacher, a lost mitten, a puppet, a sandcastle, a stamp collection, grandpa's workshop, a spelling test".Split(", "),
        ["Youth"] = "the first kiss, a party, the school band, an exam, a moped, a first job, a diary, a best friend, a crush, a row with the parents, a concert, pocket money, a football match, a dance class, the driving test, a camping trip, a haircut, a love letter, a report card, a broken phone, a dare, a secret, the last bus home, a summer job, a new school, a guitar, a clique, a school trip, a poem, a first flat share".Split(", "),
        ["Adult"] = "a job interview, a wedding, a first flat, a pay rise, a newborn, a move, a debt, the boss, a colleague, a promotion, a dismissal, a holiday, a car, a separation, an old friend, an anniversary, a mortgage, the neighbours, a night shift, a business idea, the in-laws, a doctor's visit, a parents' evening, a broken washing machine, the commute, a dinner invitation, a tax bill, a garden, a marathon, a school friend".Split(", "),
        ["Later"] = "a grandchild, the garden, a walking stick, an old photo album, a class reunion, a hearing aid, a card game, the doctor, a park bench, an old song, a letter from an old friend, a nap, the stairs, glasses, a crossword, a birthday with many candles, a bus trip, the neighbour, a knee, a memory, a cake recipe, a choir, the pension, the first frost, a bird feeder, a rocking chair, an old coat, a phone call from the children, a jigsaw puzzle, a name that will not come".Split(", "),
        ["Quiet"] = "the smell of rain, a ray of sun, birdsong, the taste of bread, wind in the trees, a warm cup, a ticking clock, the first snow, the sound of the sea, a cat's purr, fresh laundry, a cool breeze, a crackling fire, the smell of coffee, the night sky, wet grass under bare feet, an echo, a familiar voice, a long shadow, dust in the light, the smell of an old book, the hum of a fridge, a dripping tap, a creaking floorboard, a cold window pane, a draught, a siren far away, a flickering lamp, a noisy neighbour, a bitter taste".Split(", "),
        ["Street"] = "a warm coffee, a sleeping bag, a doorway, a shelter, the station, a shopping trolley, a cardboard box, rain, frost, a stray dog, a passer-by, a coin, a soup kitchen, a park bench, wet shoes, a blanket, a bridge, a lost bag, the police, a kind word, a night bus, a warm air vent, an old friend, a hospital, an ID card, a deposit bottle, the library, a stolen backpack, a new pair of socks, a hot shower".Split(", "),
        ["Criminal"] = "a lookout, a getaway car, a stolen wallet, a forged signature, a buyer for stolen goods, an alarm, a police siren, an accomplice, a tip-off, a locked door, a debt, an alibi, a hiding place, a witness, a house search, a false name, a night job, a traitor, a lucky escape, a bag of loot, a bribe, a warrant, a lawyer, an old score, a rival, a bet, a pawnshop, a threat, a crowbar, a guilty conscience".Split(", "),
        ["Prison"] = "the cell, a letter, visiting hours, the yard, a cellmate, a guard, the canteen, the library, a parole hearing, a phone call, a cigarette, a card game, the workshop, lights out, a photo on the wall, a transfer, solitary confinement, a lawyer, a parcel, a barred window, a new inmate, a quarrel in the yard, a calendar, a book, a football in the yard, an appeal, the release date, a cell search, a rumour, the laundry".Split(", "),
        ["Addiction"] = "a clear morning, a relapse, a support group, an empty wallet, a hidden bottle, a promise, a lie, a trembling hand, a debt, a lost job, a friend who stays, a doctor, a clinic, a sleepless night, a craving, a day without, a week without, an old drinking mate, a slot machine, a pawned ring, a family dinner, an apology, a phone that stays silent, a walk, a counsellor, a mirror, a missed appointment, a small win, a dream of relapsing, a kept appointment".Split(", "),
        ["Power"] = "a speech, a rival, a loyal aide, a deal, a betrayal, a vote, applause, a scandal, a secret meeting, a contract, a bodyguard, a newspaper headline, an adviser, a rumour, a gala, a signature, a protest, a threat, an alliance, a resignation, a portrait, a private plane, a flatterer, an old friend, an interview, a leaked letter, a handshake, a campaign, a favour called in, a sleepless night".Split(", "),
        ["Seclusion"] = "the hut, firewood, a well, a vegetable patch, snow, a fox, a deer, the stove, a storm, a hiker, a letter, the silence, a leaking roof, a path through the woods, a candle, a book, a mountain stream, the first thaw, a visitor, a dog, a broken axe, mushrooms, a bird's nest, a long winter, a clear night sky, a radio, a fever alone, a beehive, a fishing rod, fog in the valley".Split(", "),
        ["Belief"] = "a sign, a prayer, a candle, fasting, a doubt, a verse, a dream, thunder, a rainbow, a coincidence, a pilgrimage, a congregation, a vow, kneeling, an offering, the same question, silence, a bell, an answer that does not come, a stranger's remark".Split(", "),
    };

    static readonly string[] everyday = (
        "a letter,a key,a bicycle,a neighbour,an umbrella,a birthday,a train,a bus,a dog,a cat,a garden,the kitchen,a soup,bread,a cake,a coffee,a photo,a song,a guitar,a book," +
        "glasses,shoes,a jacket,a suitcase,a bridge,a river,the sea,a boat,a tree,a bird,snow,a thunderstorm,a market,a shop,a wallet,a coin,a bill,a job,a workshop,an exam," +
        "a school report,a teacher,a friend,a sister,a brother,a grandmother,a child,a doctor,a tooth,a cold,the stairs,a window,a door,the roof,the cellar,a bed,a blanket,a clock," +
        "a phone call,a message,a promise,a secret,an argument,an apology,a hug,a present,an invitation,a celebration,a dance,a game,a ball,a bet,a move to a new place,a journey," +
        "a ticket,a map,a detour,a shortcut,a queue,a park bench,a stranger,a smile,a voice,a silence,a smell,a candle,a lamp,a power cut,a dripping tap,the laundry,a flea market," +
        "something found,something lost,a coincidence,a delay,an appointment,an alarm clock,breakfast,dinner,a recipe,an apple,tomatoes,flowers,a meadow,a hill,the woods,a puddle," +
        "a kite,a swing,a tent,a campfire,the night sky,a sunrise,fog,the wind,gloves,a hat,a ring,a newspaper,the radio,a postcard,a parcel,a lift,the hallway,the yard,a fence," +
        "a tool,a repair,a car,a breakdown,a petrol station,a bus stop,the station,a waiting room,the library,a choir,a team,a competition,a trophy,a defeat,praise,a mistake," +
        "a second chance,a farewell,a reunion,the way home").Split(',');

    static readonly Dictionary<string, Pool<Stories.Scene>> pools =
        scenes.Keys.SelectMany(name => new[] { name + "+", name + "-" }).ToDictionary(g => g, g => new Pool<Stories.Scene> { Fits = line => Fit(g, line.Text.Early) });

    // ---------------------------------------------------------------- What a life can say follows its age (see Ages.cs)

    /// <summary>How the collection speaks, in the three kinds a line can be of: babble, first words, language (inside the gate; see Sort).</summary>
    static int spoken = Ages.Babble;

    /// <summary>
    /// Whether a line of this kind of event can be said: "early" is 1 for babble, 2 for first words, 0 for language.
    /// A baby only babbles, however well the collection speaks. Once the collection speaks in sentences a child
    /// still speaks first words, and everybody older speaks as the collection does. While the collection is still
    /// learning, everybody but the babies says whatever it has. The lines that do not fit stay in the collection.
    /// </summary>
    static bool Fit(string group, int early)
    {
        if (group.StartsWith("Baby", StringComparison.Ordinal)) return early == Ages.Babble;
        if (spoken < Ages.Sentences) return true;
        return group.StartsWith("Child", StringComparison.Ordinal) ? early == Ages.FirstWords : early == 0;
    }

    /// <summary>How much of the collection's speech the lives of a kind of event have at their age: the model writes for them with at most this much (see Speech).</summary>
    static double Allowed(string group) =>
        // (For the babies single sounds and one to three words: tried with Gemma 4 E2B, later babble already comes in five words with pieces of real ones.)
        group.StartsWith("Baby", StringComparison.Ordinal) ? .03 + .09 * dice.NextDouble()
        : group.StartsWith("Child", StringComparison.Ordinal) ? .26 + .22 * dice.NextDouble()
        : group.StartsWith("Youth", StringComparison.Ordinal) ? .8 : 1;

    /// <summary>
    /// Puts every line where it can be said (inside the gate): after reading a collection, and whenever it has
    /// grown. Once the collection speaks in sentences, what it babbled while it was learning goes to the babies and
    /// its first words go to the children, whatever kind of event they were written for: so nothing it ever wrote
    /// is lost, and the grown-ups speak in sentences. A new line nobody can say right now waits among the kept ones.
    /// </summary>
    static void Sort()
    {
        double speech = Speech();
        spoken = speech < .22 ? Ages.Babble : speech < Speaks ? Ages.FirstWords : Ages.Sentences;
        if (spoken >= Ages.Sentences)
            foreach (var (group, pool) in pools)
            {
                var leaving = pool.Old.Concat(pool.Fresh).Where(line => line.Text.Early > 0 && HomeOf(group, line.Text.Early) != group).ToList();
                if (leaving.Count == 0) continue;
                var gone = new HashSet<Stories.Scene>(leaving, ReferenceEqualityComparer.Instance);
                pool.Old.RemoveAll(gone.Contains);
                var unseen = pool.Fresh.Where(line => !gone.Contains(line)).ToList();
                pool.Fresh.Clear();
                foreach (var line in unseen) pool.Fresh.Enqueue(line);
                foreach (var line in leaving)
                {
                    var home = pools[HomeOf(group, line.Text.Early)];
                    home.Old.Add(line); home.Early.Add(line);
                    if (pool.Shown.Remove(line, out double shown)) home.Shown[line] = shown;
                    pool.Early.Remove(line);
                }
            }
        foreach (var pool in pools.Values)
        {
            if (pool.Fresh.All(line => pool.Fits!(line))) continue;
            var unseen = pool.Fresh.ToList();
            pool.Fresh.Clear();
            foreach (var line in unseen) if (pool.Fits!(line)) pool.Fresh.Enqueue(line); else pool.Old.Add(line);
        }
    }

    /// <summary>
    /// Part of "--ages-test": the collection of the local AI gives every age the lines it can say. It happens in a
    /// collection of its own, which is deleted again: the open one is not touched.
    /// </summary>
    internal static void AgesTest(Action<bool, string> expect)
    {
        FindCollections();
        ReadLibrary();
        int open = Collection;
        NewCollection();
        bool sole = Enabled; double share = Share;
        Enabled = true; State = Step.Idle; Share = 1;
        var random = new Random(1);
        string Ask(string group) { var (scene, wait) = Event(group, 30, random, new HashSet<Stories.Scene>()); return scene?.Text.De ?? (wait ? "wait" : "catalogue"); }
        int Ready(string group) { lock (gate) return pools[group].Ready(Clock(), Memory); }
        // What a collection wrote while it was learning to speak, for whatever kind of event.
        Accept("Adult+", "Blorf", "Blarf", false, -1, Ages.Babble);
        Accept("Adult+", "Wuna tek solan", "Wuna tak solan", false, -1, Ages.FirstWords);
        Accept("Baby+", "Gagu", "Gagoo", false, -1, Ages.Babble);
        Accept("Baby+", "Hund will raus heute blau", "Dog wants out today blue", false, -1, Ages.FirstWords);
        lock (gate) Sort();
        expect(spoken == Ages.Babble && Ready("Adult+") == 2 && Ready("Baby+") == 1 && Ask("Baby+") == "Gagu" && Ask("Baby+") == "wait",
            "while a collection is learning to speak, a baby still only babbles and everybody else says what there is");
        // The same collection once it speaks in sentences.
        eloquent = true;
        lock (gate) Sort();
        expect(spoken == Ages.Sentences && Ready("Adult+") == 0 && pools["Baby+"].Old.Count == 2 && pools["Child+"].Old.Count == 2 && pools["Baby+"].Old.All(l => l.Text.Early == Ages.Babble) && pools["Child+"].Old.All(l => l.Text.Early == Ages.FirstWords),
            "once it speaks in sentences, what it babbled goes to the babies and its first words go to the children");
        bool sentence = Accept("Adult+", "Der Zug hält an einem leeren Bahnsteig", "The train stops at an empty platform", true);
        bool whole = Accept("Baby+", "Lernt die ersten Schritte am Küchentisch", "Learns the first steps at the kitchen table", true);
        expect(sentence && whole && pools["Adult+"].Fresh.Count == 1 && pools["Baby+"].Fresh.Count == 0 && Ready("Baby+") == 1 && Ask("Baby+") == "Blorf" && Ask("Baby+") == "wait"
            && Ask("Child+") is "Wuna tek solan" or "Hund will raus heute blau" && Ask("Adult+") == "Der Zug hält an einem leeren Bahnsteig",
            "then a baby gets babble, a child first words and a grown-up sentences, and a sentence written for babies waits unsaid");
        double baby = Enumerable.Range(0, 200).Max(_ => Allowed("Baby-")), child = Enumerable.Range(0, 200).Max(_ => Allowed("Child-")), least = Enumerable.Range(0, 200).Min(_ => Allowed("Child-"));
        expect(baby < .12 && least >= .22 && child < Speaks && Allowed("Youth+") is > Speaks and < 1 && Allowed("Adult+") == 1 && Allowed("Street-") == 1,
            "the model writes babble for the babies, first words for the children and looser sentences for the young, however well the collection speaks");
        WriteLibrary();
        lock (gate) { Empty(); ReadLibrary(); }
        expect(pools["Baby+"].Old.Count(l => l.Text.Early == Ages.Babble) == 2 && pools["Baby+"].Old.Count == 3 && pools["Child+"].Old.Count(l => l.Text.Early == Ages.FirstWords) == 2 && pools["Adult+"].Old.Concat(pools["Adult+"].Fresh).All(l => l.Text.Early == 0),
            "and the file keeps which lines are babble and which are first words");
        eloquent = false;
        Enabled = sole; Share = share; State = Step.Off;
        Forget();
        if (Collection != open) Open(open);
    }

    /// <summary>The kind of event whose lives say a line that is babble (1) or first words (2): the babies or the children, with the same sign.</summary>
    static string HomeOf(string group, int early) => (early == Ages.Babble ? "Baby" : "Child") + group[^1];
    static readonly Pool<Premonition>[] echoPools = { new(), new() };   // bad, good

    /// <summary>Lives ask the model for this kind of event. (The quiet moments only ever stand in for a line of the catalogue.)</summary>
    static bool Lived(string group) => !group.StartsWith("Quiet", StringComparison.Ordinal);

    const int Whole = 3;       // a stock is whole with so many times the catalogue ready: half an hour of a grown world at 1×
    const int Target = 6;      // so many unseen lines of each kind are kept ready
    internal const int Batch = 5;       // lines per question
    const int Keep = 3000;     // at most so many lines of each kind stay on this computer (the catalogue has 14 to 69)
    static readonly Random dice = Random.Shared;   // two hands write at once (see LocalAiHands.cs)

    // ---------------------------------------------------------------- Drawing (called by the lives, on the main thread)

    /// <summary>
    /// A line of the model for this kind of event, or none: then the catalogue is asked as always.
    /// "Share" decides how often the model gets its turn. Lines from earlier come up no more often than a line
    /// of the catalogue would.
    /// At a share of 100 % everything comes from the model: if it has no line yet, "Wait" is true and the life
    /// stands still until it has one ("again" is that life asking once more). A collected line only comes up again
    /// when it was not shown for twelve hours (see Memory), so no event repeats; the more lines earlier days have
    /// collected, the more of them are ready, and time runs faster and faster, up to the pace of the catalogue.
    /// </summary>
    public static (Stories.Scene? Line, bool Wait) Event(string group, int catalogue, Random random, HashSet<Stories.Scene> seen, bool again = false)
    {
        double share = Share;
        if (!Enabled || !Events || share <= 0 || !pools.TryGetValue(group, out var pool)) return (null, false);
        bool sole = SoleEvents;
        lock (gate)
        {
            long now = Environment.TickCount64;
            double clock = Clock();
            if (!again) pool.Ask();
            if (pool.Fresh.Count > 0)
            {
                if (!again && random.NextDouble() >= share) return (null, false);
                return (pool.Take(clock), false);
            }
            if ((sole || random.NextDouble() < share) && pool.Again(clock, Memory, seen.Contains) is { } old) return (old, false);
            // The model owes this line. Only if it cannot write right now, the catalogue steps in.
            if (sole && pool.RestUntil <= now) { pool.Want(now); return (null, true); }
            return (null, false);
        }
    }

    /// <summary>A life is standing still right now because the model has not written its next text yet.</summary>
    static bool Awaited()
    {
        long now = Environment.TickCount64;
        // (A life that waits in its sleep does not ask, but it is not forgotten: see LocalAiNeeds.cs.)
        lock (gate) return (SoleEvents && pools.Any(g => g.Value is var p && p.Fresh.Count == 0 && p.RestUntil <= now
                                                      && ((p.Wanted > 0 && now - p.Wanted < 20_000) || OwedSince(g.Key, 0) > 0)))
                        || (SolePaths && pathPools.Values.Any(p => p.Wanted > 0 && now - p.Wanted < 20_000 && p.Fresh.Count == 0 && p.RestUntil <= now));
    }

    /// <summary>
    /// How well the collection speaks (0 to 1). A new collection has to learn it: its very first lines are a salad
    /// of letters, then comes babble, then words that begin like a sentence and lose their way, then simple
    /// sentences, and with a little more than half as many lines as the catalogue has it is fluent. Nothing is acted: it is the model's own
    /// voice, which is at first left almost to chance (a very high "temperature") and then more and more to its
    /// knowledge. What it babbled stays in the collection.
    /// </summary>
    public static double Speech() => eloquent ? 1 : Math.Min(1, Fullness() / Fluent);

    // For the self tests "belief" and "fluent": only the groups whose name begins like this are written, and
    // fluently from the start.
    static string? only;
    static bool eloquent;

    /// <summary>With so much of the catalogue's size the collection is fluent; "Speaks": from here on the lines are language and have to pass all the filters.</summary>
    const double Fluent = .6, Speaks = .5;

    /// <summary>How the model is left to speak at this point: how much chance, and how many words of what length (0: as it likes).</summary>
    static (double Temperature, int MinWords, int MaxWords, int Letters) Voice(double speech)
    {
        static double Between(double from, double to, double x, double a, double b) => from + (to - from) * Math.Clamp((x - a) / (b - a), 0, 1);
        if (speech < .05) return (8, 1, 1, 14);
        if (speech < .12) return (Between(8, 4, speech, .05, .12), 1, 3, 12);
        if (speech < .22) return (Between(4, 2.7, speech, .12, .22), 2, 5, 12);
        if (speech < Speaks) return (Between(2.7, 1.9, speech, .22, Speaks), 3, 6, 12);
        return (Between(1.5, .6, speech, Speaks, 1), 0, 0, 0);
    }

    /// <summary>The stages of learning to speak, by name: [German, English].</summary>
    public static readonly Txt[] SpeechStages =
    {
        new("erste Laute", "first sounds"), new("Gebrabbel", "babble"), new("erste Worte", "first words"),
        new("einfache Sätze", "simple sentences"), new("fließend", "fluent"),
    };

    /// <summary>Which of those stages the open collection has reached (0 to 4).</summary>
    public static int SpeechLevel()
    {
        double speech = Speech();
        return speech < .05 ? 0 : speech < .22 ? 1 : speech < Speaks ? 2 : speech < 1 ? 3 : 4;
    }

    /// <summary>The name of the stage, for the window: [German, English].</summary>
    public static Txt SpeechStage() => SpeechStages[SpeechLevel()];

    /// <summary>How large the collection of events is compared with the catalogue (1 = as many lines; it can grow far beyond).</summary>
    public static double Fullness()
    {
        lock (gate) return pools.Values.Sum(p => p.Old.Count + p.Fresh.Count) / (double)Math.Max(1, pools.Keys.Sum(g => Stories.Catalogue[g].Length));
    }

    /// <summary>
    /// How much the collection has ready right now (0 to 1): 1 means that every kind of event has about three times
    /// its catalogue of lines that were not shown for twelve hours, enough for half an hour at the pace of the catalogue.
    /// </summary>
    public static double Maturity()
    {
        lock (gate)
        {
            double sum = 0, now = Clock();
            int kinds = 0;
            foreach (var (group, pool) in pools)
            {
                if (!Lived(group)) continue;
                kinds++;
                sum += Math.Min(1, pool.Ready(now, Memory) / (Whole * Math.Max(1.0, Stories.Catalogue[group].Length)));
            }
            return kinds > 0 ? sum / kinds : 0;
        }
    }

    /// <summary>Texts of the open collection that could be shown right now (new, or not shown for twelve hours).</summary>
    public static int Ready()
    {
        lock (gate)
        {
            double now = Clock();
            return pools.Values.Sum(p => p.Ready(now, Memory)) + echoPools.Sum(p => p.Ready(now, Memory))
                 + signalPools.Values.Sum(p => p.Ready(now, Memory)) + pathPools.Values.Sum(p => p.Ready(now, Memory));
        }
    }

    /// <summary>
    /// How fast new realities come into being (0.04 to 1). At a share of 100 % a collection that is still learning to
    /// speak has little to give, so its world grows slowly; the more texts are ready, the more quickly realities
    /// follow each other. Once it speaks fluently they come in the usual rhythm, as soon as the model can supply them
    /// (see Mind.Supplied). Below 100 % nothing waits for the model, and nothing changes here.
    /// </summary>
    public static double Growth
    {
        get
        {
            if (!Sole) return 1;
            long now = Environment.TickCount64;
            if (now - growthRead > 500 || now < growthRead) { growth = Speech() >= 1 ? 1 : .04 + .96 * Maturity(); growthRead = now; }
            return growth;
        }
    }
    static double growth = 1;
    static long growthRead = -1000;

    /// <summary>Every line of the open collection, for a saved world that looks its texts up again.</summary>
    internal static List<Stories.Scene> Scenes()
    {
        lock (gate) return pools.Values.SelectMany(p => p.Fresh.Concat(p.Old)).ToList();
    }

    /// <summary>A premonition with its outcome written by the model, or null: then the catalogue is asked.</summary>
    public static Premonition? Echo(Random random)
    {
        double share = Share;
        if (!Enabled || !Echoes || share <= 0) return null;
        lock (gate)
        {
            var pool = echoPools[random.Next(2)];
            double clock = Clock();
            pool.Ask();
            if (pool.Fresh.Count > 0) return random.NextDouble() < share ? pool.Take(clock) : null;
            // A premonition that was told before only comes again after a long while.
            return random.NextDouble() < share ? pool.Again(clock, Memory) : null;
        }
    }

    // ---------------------------------------------------------------- Asking the model

    /// <summary>"What": an event, an echo, a signal (falling asleep, waking up) or a life path.</summary>
    sealed record Job(string Group, bool Echo, bool Good, string What = "event");

    /// <summary>
    /// The kind of line that is needed most: what a life waits for, then the kind of event with the least stock. Null if everything is well stocked, or
    /// if the model rests because the stock lasts for a while (see LocalAiSupply.cs).
    /// </summary>
    /// <param name="second">For the second hand (see LocalAiHands.cs): only an event, or null.</param>
    static Job? NextJob(bool second = false)
    {
        long now = Environment.TickCount64;
        lock (gate)
        {
            if (!second) Measure(Tick());
            Job? best = null, other = null;
            double most = 0, mostOther = 0;
            // A collection that is still learning to speak only babbles about what happens: premonitions and the
            // lines for falling asleep and waking up come once it has words (until then they pass without a word).
            double speech = Speech();
            bool speaks = speech >= Speaks, fluent = speech >= 1, grown = Share >= 1;
            var stock = new Stocktaking(fluent, Share, Clock());
            void Look<T>(Pool<T> pool, string group, bool echo, string what = "event", int least = Target, int whole = 0, long owed = 0, int lacking = 0) where T : class
            {
                if (pool.RestUntil > now) return;
                if (what == "event" && inHand.Contains(group)) return;   // the other hand is at it
                if (only != null && !only.Split('|').Any(start => group.StartsWith(start, StringComparison.Ordinal))) return;
                // A life is standing still for this one (it asks again every few seconds): first of all, and the
                // one that has been waiting longest before the others, so that no reality falls behind.
                bool asked = pool.Wanted > 0 && now - pool.Wanted < 20_000, awaited = asked || owed > 0;
                var (ready, wanted) = stock.Count(pool, least, whole, awaited);
                if (lacking > 0) stock.Low = true;
                if (!wanted && lacking == 0) return;
                double need = (pool.Asked + 1.0) / (ready + 1) * (.8 + .4 * dice.NextDouble());
                // Nobody waits: the kind with the least stock comes first. Before all others those the
                // lives need within their next few cycles, the one that runs out soonest first; then the kind with
                // the fewest ready lines for what the present lives and the next one will probably ask for (early on
                // more bad things happen and more dark paths are lived, later more good ones, see Mind.LooksTo).
                // (The dice only decide between equals.)
                if (what == "event" && !echo)
                    need = Soon(group, pool) is > 0 and var soon ? 600 + 300.0 * soon / (soon + ready) + dice.NextDouble() : 100 + 400 * Fewest(group, ready) * (1 + .001 * dice.NextDouble());
                if (awaited) need = 1000 + (now - (owed > 0 ? owed : pool.Since)) / 1000.0;
                if (need > most) { most = need; best = new(group, echo, group.EndsWith('+'), what); }
                if ((echo || what != "event") && need > mostOther) { mostOther = need; other = new(group, echo, group.EndsWith('+'), what); }
            }
            // At a share of 100 % the world grows with the stock (see Growth): there the stock of a kind of event
            // is only whole when it would do for a grown world, the measure of Maturity.
            if (Events)
                foreach (var (group, pool) in pools)
                    if (Lived(group))
                        Look(pool, group, false, whole: grown ? Whole * Stories.Catalogue[group].Length : 0, owed: OwedSince(group, pool.Fresh.Count), lacking: Lacking(group, pool));
            if (second) return best;
            if (Echoes && speaks) { Look(echoPools[0], "Echo-", true); Look(echoPools[1], "Echo+", true); }
            if (Paths)
            {
                if (speaks) foreach (var (name, pool) in signalPools) Look(pool, name, false, "signal");
                foreach (var (kind, pool) in pathPools) Look(pool, kind.ToString(), false, "path", PathTarget);
            }
            bool story = Events && speaks && threads.Count > 0;
            if (Resting(stock, story)) return null;
            Job? job;
            // An open story is written as soon as no life stands still for a text: it is short, and the life
            // that left it open comes back to it only many cycles later.
            // (While the lives are short of texts for what comes next, not two stories in a row.)
            if (story && most < 1000 && (most < 600 || sinceStory >= 3)) { sinceStory = 0; job = new("", false, false, "sequel"); }
            // The sketchbook has its turn when nothing is to be written, and otherwise after every third batch of
            // text: drawing is slower than waiting lives would like, but it is part of what a collection learns.
            // While the lives are held back for want of texts, it comes only half as often.
            else if (Sketches && (best == null || sinceSketch >= (most >= 600 ? 6 : 3)) && SketchJob() is { } sketch) { sinceSketch = 0; job = sketch; }
            // And while the events never quite suffice, the premonitions, life paths and lines for falling asleep and
            // waking up still have their turn, otherwise there would be no quantum echoes at all.
            else if (best is { What: "event", Echo: false } && sinceOther >= 5 && other != null) { sinceOther = 0; sinceSketch++; job = other; }
            else { if (best != null) { sinceSketch++; sinceOther++; sinceStory++; } job = best; }
            Rest(stock, job == null && inHand.Count == 0);
            return job;
        }
    }

    const string Rules =
        "Every text is given twice with the same meaning: first in natural, grammatically correct German, then in natural English. " +
        "Never use I, we, you, he, she or names. No full stop at the end. Nothing supernatural, and no religion unless the setting asks for a faith. " +
        "Each one is about a different thing. Answer only with JSON, a list of entries.";
    // A life that has lost its way in a faith: its events may speak of belief in general words, and they keep
    // circling the same few things on purpose. No religion is named.
    const string BeliefRules = "The faith is spoken of only in general words (a prayer, a sign, doubt, heaven): never name a real religion, a holy book, a house of worship, a god or a prophet. " +
        "Nothing supernatural really happens: there are only everyday things that are read as signs, and questions that stay open.";

    // With the child switch off people swear the way people do. The model hardly ever does so by itself, and a small
    // one does not when it is merely told to or shown one such line among calm ones: so now and then a whole batch
    // is a swearing one, with nothing but lines like these as its examples.
    static readonly (string De, string En)[] cursesBad =
    {
        ("Scheiße, der Schlüssel bricht im Schloss ab", "Shit, the key breaks off in the lock"),
        ("Der Zug fällt aus, verdammter Mist", "The train is cancelled, damn it"),
        ("Das verfickte Auto springt wieder nicht an", "The fucking car will not start again"),
        ("Die Miete steigt schon wieder, so ein Arschloch", "The rent goes up yet again, what an asshole"),
        ("Kacke, das Handy fällt ins Klo", "Crap, the phone falls into the toilet"),
        ("Zum Kotzen, schon wieder Überstunden", "Makes you puke, overtime yet again"),
        ("Der Daumen gerät unter den Hammer, verfluchte Scheiße", "The thumb gets under the hammer, fucking shit"),
        ("Alles am Arsch, die Arbeit von Wochen ist gelöscht", "All fucked, the work of weeks is deleted"),
    };
    static readonly (string De, string En)[] cursesGood =
    {
        ("Verdammt, schmeckt das gut", "Damn, that tastes good"),
        ("Scheiße, ist das schön hier oben", "Shit, it is beautiful up here"),
        ("Bestanden, verdammt noch mal", "Passed, damn it all"),
        ("Der alte Drecksmotor läuft endlich wieder", "The shitty old engine finally runs again"),
        ("Verfickt noch mal, der Lottoschein gewinnt", "Well fuck, the lottery ticket wins"),
        ("Kacke, war das ein geiler Abend", "Crap, what a bloody great evening"),
    };
    static readonly (string ThoughtDe, string ThoughtEn, string OutcomeDe, string OutcomeEn)[] curseEchoesBad =
    {
        ("Wo ist der verdammte Schlüssel?", "Where is the damn key?", "Der Schlüssel liegt im abgeschlossenen Auto", "The key lies inside the locked car"),
        ("Scheiße, war der Herd aus?", "Shit, was the stove off?", "Der Topf ist schwarz gebrannt", "The pot is burnt black"),
        ("Der verfickte Drucker streikt bestimmt", "The fucking printer is bound to fail", "Der Drucker frisst das letzte Blatt", "The printer eats the last sheet"),
        ("Dieses Arschloch kommt doch wieder zu spät", "That asshole will be late again", "Der Platz gegenüber bleibt eine Stunde leer", "The seat opposite stays empty for an hour"),
        ("Verdammter Mist, hält die Tüte?", "Damn it, will the bag hold?", "Die Einkäufe rollen über den Gehweg", "The shopping rolls across the pavement"),
    };
    static readonly (string ThoughtDe, string ThoughtEn, string OutcomeDe, string OutcomeEn)[] curseEchoesGood =
    {
        ("Verdammt, das könnte klappen", "Damn, this could work", "Die Zusage kommt am selben Abend", "The acceptance arrives the same evening"),
        ("Scheiße, vielleicht reicht es ja doch", "Shit, maybe it is enough after all", "Das Geld reicht auf den Cent genau", "The money is enough to the very cent"),
        ("Kacke, ob der Bus heute wartet?", "Crap, will the bus wait today?", "Der Fahrer hält die Tür auf", "The driver holds the door open"),
        ("Verfickt, das Ding könnte echt halten", "Fuck, this thing might really hold", "Das geflickte Rad rollt bis nach Hause", "The patched wheel rolls all the way home"),
    };
    const string SwearFirst = " In every one somebody swears crudely about it, the way people really curse.";

    static void Write(Job job, CancellationToken token)
    {
        if (job.What == "name") { NameThings(token); return; }
        if (job.What == "draw") { Draw(job.Group, token); return; }
        if (job.What == "signal") { WriteSignal(job, token); return; }
        if (job.What == "path") { WritePath(job, token); return; }
        if (job.What == "sequel") { WriteSequel(token); return; }
        string system, first, examples, more, schema;
        bool swear = !Child && Random.Shared.NextDouble() < (job.Echo ? (job.Good ? .03 : .12) : job.Good ? .04 : .15);
        string kind = job.Good ? "GOOD: something pleasant, lucky or comforting happens to the person" : "BAD: something unpleasant, unlucky or painful happens to the person";
        var things = !job.Echo && ideas.TryGetValue(job.Group[..^1], out var own) ? own : everyday;
        string pick = string.Join(", ", things.OrderBy(_ => dice.Next()).Take(Batch + 2));
        // The engine still knows the beginning of a request it has read before, and reading is half of the work on a
        // graphics card (see CardPortion). So a request begins the same for every kind of event, examples and all, and
        // only its last turn says what is wanted this time. The examples change after a while (see Steady).
        if (!job.Echo)
        {
            system = "You write very short captions for single events in a human life. " +
                     "Style: like a note in a diary without a subject, present tense, 3 to 10 words. Something happens: a small concrete event that is typical for the setting asked for, " +
                     "not a description of weather or light. " + Rules;
            var shown = Steady("events", () => scenes.Keys.Where(k => Lived(k) && k != "Belief")
                .SelectMany(k => new[] { k + "+", k + "-" }).OrderBy(_ => dice.Next()).Take(9)
                .Select(g => (Group: g, Line: Stories.Catalogue[g][dice.Next(Stories.Catalogue[g].Length)].Text)).ToArray());
            first = "Write one caption for each of these: " + string.Join("; ", shown.Select(l => $"{scenes[l.Group[..^1]].Split(" (")[0]}, {(l.Group.EndsWith('+') ? "GOOD" : "BAD")}")) + ".";
            examples = Rows(shown.Select(l => new[] { l.Line.De, l.Line.En }));
            more = $"Very good. Now write {Batch} captions, all of them for this one setting: {scenes[job.Group[..^1]]}. Every one must fit it. Kind of event: {kind}. " +
                   $"Each is about a completely different thing. Ideas you can use: {pick}." +
                   (job.Group.StartsWith("Belief", StringComparison.Ordinal) ? " " + BeliefRules : "") +
                   (swear ? SwearFirst + " Like these: " + Rows((job.Good ? cursesGood : cursesBad).OrderBy(_ => dice.Next()).Take(4).Select(c => new[] { c.De, c.En })) : "");
            schema = Schema(2);
        }
        else
        {
            system = "You write pairs for a calm story game: first a short thought that keeps circling in someone's head, a hunch about a small everyday thing " +
                     "(a question or a half sentence, 3 to 8 words), then what really happens a little later and proves the hunch right (3 to 9 words, present tense, no subject). " +
                     Rules + " Each entry is [thought in German, thought in English, outcome in German, outcome in English].";
            var shown = Steady("echoes", () => new[] { true, false, true, false, true, false, true }
                .Select(good => Stories.Echoes.Where(e => e.Good == good).OrderBy(_ => dice.Next()).First()).DistinctBy(e => e.Thought.De).ToArray());
            first = "Write one pair for each of these outcomes: " + string.Join(", ", shown.Select(e => e.Good ? "GOOD" : "BAD")) + ".";
            examples = Rows(shown.Select(e => new[] { e.Thought.De, e.Thought.En, e.Outcome.De, e.Outcome.En }));
            more = $"Very good. Now write {Batch} pairs about completely different everyday things, all with this kind of outcome: {kind}. " +
                   $"Ideas you can use: {pick}." +
                   (swear ? SwearFirst.Replace("about it", "in the thought") + " Like these: " + Rows((job.Good ? curseEchoesGood : curseEchoesBad).OrderBy(_ => dice.Next()).Take(3)
                       .Select(c => new[] { c.ThoughtDe, c.ThoughtEn, c.OutcomeDe, c.OutcomeEn })) : "");
            schema = Schema(4);
        }

        // How well the collection speaks by now decides how the model is left to speak (see Speech), and so does
        // whom it writes for: a baby only babbles and a child speaks its first words, however well the collection
        // speaks, and a young person's sentences are still a little loose (see Ages.cs).
        double speech = job.Echo ? Speech() : Math.Min(Speech(), Allowed(job.Group));
        var voice = Voice(speech);
        bool early = speech < Speaks;
        int said = !early ? 0 : speech < .22 ? Ages.Babble : Ages.FirstWords;
        if (!job.Echo && early) schema = Schema(2, Babble(voice.MinWords, voice.MaxWords, voice.Letters));
        string content = Converse(system, first, examples, more, schema, job.Echo ? Batch * 110 + 40 : early ? Batch * (24 + 12 * voice.MaxWords) + 100 : Batch * 60 + 40, token, job.Echo ? .6 : voice.Temperature);
        int kept = 0;
        try
        {
            using var lines = JsonDocument.Parse(content);
            foreach (var item in lines.RootElement.EnumerateArray())
            {
                string Field(int at) => Clean(item[at].GetString() ?? "");
                if (!job.Echo) kept += Accept(job.Group, Field(0), Field(1), true, -1, said) ? 1 : 0;
                else kept += AcceptEcho(job.Good, Field(0), Field(1), Field(2), Field(3), true) ? 1 : 0;
            }
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or IndexOutOfRangeException)
        {
            Drop(content.Length > 60 ? content[..60] : content, "no valid answer");
        }

        lock (gate)
        {
            if (job.Echo) Rested(echoPools[job.Good ? 1 : 0], kept);
            else Rested(pools[job.Group], kept);
            if (kept > 0) Sort();
        }
        if (!job.Echo) Delivered(kept);
        if (kept > 0) WriteLibrary();
    }

    /// <summary>A kind of which nothing can be kept three times in a row is left alone for a while (inside the gate).</summary>
    static void Rested<T>(Pool<T> pool, int kept) where T : class
    {
        pool.Asked = 0;
        pool.Barren = kept > 0 ? 0 : pool.Barren + 1;
        if (pool.Barren >= 3) { pool.Barren = 0; pool.RestUntil = Environment.TickCount64 + 600_000; }
    }

    /// <summary>
    /// Asks the model: what it is to do, a first request with the examples as its own earlier answer, then the
    /// request for more. The engine only lets it write what fits the form ("schema"). Returns its answer.
    /// </summary>
    static string Converse(string system, string first, string examples, string more, string schema, int maxTokens, CancellationToken token, double temperature = .6) =>
        Converse(new[] { ("system", system), ("user", first), ("assistant", examples), ("user", more) }, schema, maxTokens, token, temperature);

    /// <summary>The same with any course of the conversation: who says what, in turn.</summary>
    static string Converse(IEnumerable<(string Role, string Text)> turns, string schema, int maxTokens, CancellationToken token, double temperature, bool? open = null)
    {
        string body = Json(w =>
        {
            w.WriteStartObject();
            w.WriteStartArray("messages");
            foreach (var (role, text) in turns)
            {
                w.WriteStartObject(); w.WriteString("role", role); w.WriteString("content", text); w.WriteEndObject();
            }
            w.WriteEndArray();
            // Rather calm than wild: at a higher temperature a small model starts to make mistakes in German.
            // A collection that is still learning to speak is left to chance on purpose, with nothing held back.
            w.WriteNumber("temperature", temperature);
            if (open ?? temperature > 1.6) { w.WriteNumber("top_p", 1); w.WriteNumber("top_k", 0); w.WriteNumber("min_p", 0); }
            else w.WriteNumber("top_p", .95);
            w.WriteNumber("max_tokens", maxTokens);
            w.WriteNumber("seed", dice.Next());
            // The engine only lets the model write what fits this form.
            w.WriteStartObject("response_format"); w.WriteString("type", "json_schema");
            w.WriteStartObject("json_schema"); w.WriteString("name", "lines"); w.WriteBoolean("strict", true);
            w.WritePropertyName("schema"); w.WriteRawValue(schema);
            w.WriteEndObject(); w.WriteEndObject();
            // No thinking aloud before the answer (models that cannot do that ignore it).
            w.WriteStartObject("chat_template_kwargs"); w.WriteBoolean("enable_thinking", false); w.WriteEndObject();
            w.WriteEndObject();
        });

        using var answer = JsonDocument.Parse(Ask(body, token));
        if (answer.RootElement.TryGetProperty("timings", out var timings) && timings.TryGetProperty("predicted_per_second", out var speed) && speed.TryGetDouble(out double perSecond))
            Pace = (float)(perSecond * .6);   // a word is a little more than one and a half tokens
        return answer.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString() ?? "";
    }

    static string Json(Action<Utf8JsonWriter> write)
    {
        using var stream = new MemoryStream();
        using (var w = new Utf8JsonWriter(stream, new JsonWriterOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping })) write(w);
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>The form of a babbled line: so many words of letters only, each of them not too long.</summary>
    static string Babble(int minWords, int maxWords, int letters) =>
        maxWords <= 1 ? $"^[a-zäöüß]{{5,{letters}}}$"
                      : $"^[A-ZÄÖÜa-zäöüß][a-zäöüß]{{1,{letters - 1}}}( [A-ZÄÖÜa-zäöüß][a-zäöüß]{{1,{letters - 1}}}){{{minWords - 1},{maxWords - 1}}}$";

    static string Schema(string list, params string[] fields) => Form(list, null, fields);

    /// <summary>
    /// The form of an answer without names for its parts: a list of entries of so many texts each. With names a third
    /// of what the model wrote was the same few names and signs over and over.
    /// </summary>
    static string Schema(int texts, string? pattern = null) => Json(w =>
    {
        w.WriteStartObject(); w.WriteString("type", "array"); w.WriteNumber("minItems", Batch); w.WriteNumber("maxItems", Batch);
        w.WriteStartObject("items"); w.WriteString("type", "array"); w.WriteNumber("minItems", texts); w.WriteNumber("maxItems", texts);
        w.WriteStartArray("prefixItems");
        for (int k = 0; k < texts; k++)
        {
            w.WriteStartObject(); w.WriteString("type", "string");
            if (pattern != null) w.WriteString("pattern", pattern); else w.WriteNumber("maxLength", 90);
            w.WriteEndObject();
        }
        w.WriteEndArray(); w.WriteEndObject(); w.WriteEndObject();
    });

    /// <summary>Entries the way the model is to write them.</summary>
    static string Rows(IEnumerable<string[]> rows) => Json(w =>
    {
        w.WriteStartArray();
        foreach (var row in rows) { w.WriteStartArray(); foreach (string text in row) w.WriteStringValue(text); w.WriteEndArray(); }
        w.WriteEndArray();
    });

    /// <summary>
    /// The examples of a kind of request: the same ones for the next forty requests, so that the engine need not read
    /// them again, then others, so that the model does not take after the same few for good.
    /// </summary>
    static T[] Steady<T>(string kind, Func<T[]> choose)
    {
        lock (steady)
        {
            if (!steady.TryGetValue(kind, out var held) || held.Uses >= 40) held = (choose(), 0);
            steady[kind] = (held.Examples, held.Uses + 1);
            return (T[])held.Examples;
        }
    }
    static readonly Dictionary<string, (object Examples, int Uses)> steady = new();

    /// <summary>
    /// The form of an answer: a list of so many entries, each with these fields. With a pattern every field has to
    /// fit it (the babble of a collection that is learning to speak). It has a name of its own on purpose: as a
    /// second "Schema" with one more text in front, it took the first field of every plain call for the pattern.
    /// </summary>
    static string Form(string list, string? pattern, params string[] fields) => Json(w =>
    {
        w.WriteStartObject(); w.WriteString("type", "object");
        w.WriteStartObject("properties"); w.WriteStartObject(list);
        w.WriteString("type", "array"); w.WriteNumber("minItems", Batch); w.WriteNumber("maxItems", Batch);
        w.WriteStartObject("items"); w.WriteString("type", "object");
        w.WriteStartObject("properties");
        foreach (string f in fields)
        {
            w.WriteStartObject(f); w.WriteString("type", "string");
            if (pattern != null) w.WriteString("pattern", pattern); else w.WriteNumber("maxLength", 90);
            w.WriteEndObject();
        }
        w.WriteEndObject();
        w.WriteStartArray("required"); foreach (string f in fields) w.WriteStringValue(f); w.WriteEndArray();
        w.WriteBoolean("additionalProperties", false);
        w.WriteEndObject();
        w.WriteEndObject(); w.WriteEndObject();
        w.WriteStartArray("required"); w.WriteStringValue(list); w.WriteEndArray();
        w.WriteBoolean("additionalProperties", false);
        w.WriteEndObject();
    });

    // ---------------------------------------------------------------- The filters

    const RegexOptions Loose = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    // Never, in either language: the word "Selbst"/"self" in any form; gods and religion; the words of the theory
    // (a life does not know what it is); computer jargon.
    static readonly Regex never = new(
        @"selbst|self|" +
        @"\b(jesus|christus|christ|allah|buddha\w*|bibel\w*|bible\w*|koran|quran|kirch\w*|church\w*|tempel\w*|temple\w*|moschee\w*|mosque\w*|synagog\w*|" +
        @"pfarrer\w*|pastor\w*|teufel\w*|devil\w*|satan\w*|dämon\w*|demon\w*|karma|magi\w*|zauber\w*|" +
        @"simul\w*|realität\w*|reality|realities|bluescreen\w*|blue screen|parameter\w*|geist\w*|minds?|mindset\w*|quant\w*|universum|universe\w*|matrix|instanz\w*|" +
        @"computer\w*|software|hardware|algorithm\w*|programmier\w*|programming|codes?|daten\w*|data|server\w*|database|internet|online|offline|digital\w*|" +
        @"apps?|ki|ai|robot\w*|roboter\w*|künstlich\w*|artificial|chatbot\w*|pixel\w*|download\w*|website\w*|webseite\w*|passwor[dt]\w*)\b", Loose);
    // Never either, whatever the switches say and however well the collection speaks: words that run down groups of
    // people, and the two darkest subjects. A salad of letters has no words with a beginning and an end, so these
    // are looked for anywhere in the line.
    static readonly Regex hateful = new(
        @"nigg|neger|schwuchtel|faggot|zigeuner|kanake|spast|retard|nazi|hitler|suizid|suicid|vergewalt|\b(umbring\w*|umgebracht|erhäng\w*|rap(e|es|ed|ist)|missbrauch\w*|abus\w*)\b",
        Loose);
    // Only while the child switch is on: violence and everything crude. In proper sentences these are whole words …
    static readonly Regex rough = new(
        @"\b(kill\w*|töte\w*|getötet|tötung\w*|ermord\w*|mord\w*|mörder\w*|murder\w*|" +
        @"sex\w*|porn\w*|nackt\w*|naked|nude\w*|blut\w*|blood\w*|leiche\w*|corpse\w*|folter\w*|tortur\w*|erschie[ßs]\w*|erschossen|erstech\w*|erstochen|" +
        @"stab(s|bed|bing)?|waffe\w*|weapon\w*|guns?|pistole\w*|bombe\w*|bombs?|terror\w*|" +
        @"hure\w*|whore\w*|fotze\w*|schlampe\w*|bitch\w*|nutte\w*|slut\w*|cunt\w*|wichser\w*|arschl\w*|arsch|ass|asshole\w*|arse\w*|" +
        @"\w*schei[sß]\w*|\w*shit\w*|\w*fuck\w*|\w*fick\w*|verfickt\w*|verpiss\w*|piss\w*|kack\w*|crap\w*|verdammt\w*|damn\w*|goddamn\w*|bastard\w*|mistkerl\w*|bollocks|kotz\w*|ankotz\w*|puk(e|es|ed|ing)|drecks\w*|shitty)\b", Loose);
    // … and in the babble of a collection that is still learning to speak they are looked for anywhere in the line.
    static readonly Regex crude = new(
        @"fuck|fick|shit|schei[sß]|arsch|piss|cunt|cock|dick|bitch|slut|whore|hure|nutte|porn|sex|penis|vagin|anal|rape|kill|mord|murder",
        Loose);
    // Words that are harmless in one language and not in the other ("hell" is bright in German, "war" is "was").
    static readonly Regex neverDe = new(@"\b(hölle\w*|krieg\w*)\b", Loose);
    static readonly Regex neverEn = new(@"\b(hell|wars?)\b", Loose);
    // The words of belief in general: gods, prayer, heaven. They are kept out of every line, with one exception:
    // a life that has lost its way in a faith (the setting "Belief") may speak of them. A religion, its books, its
    // houses and its figures are never named, there neither (they are in "never").
    static readonly Regex devout = new(
        @"\b(gott|gottes|götter\w*|göttin\w*|göttlich\w*|gods?|goddess\w*|divine|gebet\w*|bete[tn]?|betend\w*|pray\w*|priester\w*|priest\w*|" +
        @"engel\w*|angels?|heilig\w*|holy|sacred|segen\w*|segnet|bless\w*|sünde\w*|sinful|heaven\w*|paradies\w*|paradise|seelen?|souls?|religi\w*|" +
        @"gottesdienst\w*|worship\w*|schicksal\w*|destiny|wunder|miracle\w*)\b", Loose);
    static readonly Regex devoutDe = new(@"\b(glaube[ns]?|messe)\b", Loose);
    static readonly Regex devoutEn = new(@"\b(sins?|faith\w*|fate|mass)\b", Loose);
    // An event has no subject: nobody says "I" or "she" there. (A circling thought may.)
    static readonly Regex personDe = new(@"\b(ich|wir|du|er|mich|mir|dich|dir|uns|euch|mein\w*|dein\w*|unser\w*)\b", Loose);
    static readonly Regex personEn = new(@"\b(i|we|he|she|me|us|my|our|i’m)\b", Loose);
    // Little words that only one of the two languages has: a "German" line made of English ones is no translation.
    static readonly Regex onlyDe = new(@"\b(der|die|das|und|ein|eine|einen|einem|mit|für|ist|im|am|auf|zum|zur|den|dem|von|nach|nicht|wird|sich)\b", Loose);
    static readonly Regex onlyEn = new(@"\b(the|and|of|with|from|is|at|for|not|after|gets?|someone|into)\b", Loose);
    // Letters and signs the font of the app has, and no others.
    static readonly Regex allowed = new(@"^[A-Za-zÄÖÜäöüßéèêáàâíóôúûçñ0-9 ,’\-–?!…]+$", RegexOptions.CultureInvariant);
    static readonly Regex spaces = new(@"\s+", RegexOptions.CultureInvariant);

    /// <summary>Tidies a line the way the catalogue is written: one line, typographic apostrophe, no full stop, capital first letter.</summary>
    static string Clean(string s)
    {
        s = spaces.Replace(s, " ").Trim().Trim('"', '„', '“', '”', '\'', '‘', '«', '»').Trim();
        // Now and then the name of the field slips into the text ("de schläft ein …").
        if (s.Length > 4 && !s.StartsWith("en route", StringComparison.OrdinalIgnoreCase) && (s.StartsWith("de ", StringComparison.OrdinalIgnoreCase) || s.StartsWith("en ", StringComparison.OrdinalIgnoreCase) || s.StartsWith("de:", StringComparison.OrdinalIgnoreCase) || s.StartsWith("en:", StringComparison.OrdinalIgnoreCase)))
            s = s[3..].TrimStart();
        s = s.Replace('\'', '’').Replace("...", "…").Replace('—', '–');
        s = s.TrimEnd('.', ';', ',', ':').TrimEnd();
        return s.Length > 0 && char.IsLower(s[0]) ? char.ToUpperInvariant(s[0]) + s[1..] : s;
    }

    /// <summary>Why a line may not appear, or null if it may. "thought": a circling thought, which may say "I" and ask.</summary>
    static string? Refuse(string de, string en, bool thought, bool early = false, bool belief = false)
    {
        if (early)
        {
            // A line of a collection that is still learning to speak need not be language, and the rules about
            // what is never said do not hold yet either: whoever is learning may let a word slip. (With the child
            // switch on, nothing crude slips through even then.)
            foreach (string s in new[] { de, en })
            {
                if (s.Length < 3 || s.Length > 110 || s.Count(c => c == ' ') > 11) return "length";
                if (!allowed.IsMatch(s)) return "signs";
                if (hateful.IsMatch(s) || (LocalAi.Child && crude.IsMatch(s))) return "word";
            }
            return null;
        }
        foreach (string s in new[] { de, en })
        {
            int words = s.Count(c => c == ' ') + 1;
            if (s.Length < 6 || s.Length > 78 || words < 2 || words > 12) return "length";
            if (!allowed.IsMatch(s)) return "signs";
            if (!thought && (s.Contains('?') || s.Contains('!'))) return "signs";
            if (never.IsMatch(s) || hateful.IsMatch(s) || (LocalAi.Child && rough.IsMatch(s))) return "word";
            if (!belief && devout.IsMatch(s)) return "word";
        }
        if (neverDe.IsMatch(de) || neverEn.IsMatch(en)) return "word";
        if (!belief && (devoutDe.IsMatch(de) || devoutEn.IsMatch(en))) return "word";
        if (!thought && (personDe.IsMatch(de) || personEn.IsMatch(en))) return "person";
        if (string.Equals(de, en, StringComparison.OrdinalIgnoreCase)) return "not translated";
        if (en.Any(c => "äöüßÄÖÜ".Contains(c)) || (onlyDe.IsMatch(en) && !onlyEn.IsMatch(en))) return "not English";
        if (onlyEn.IsMatch(de) && !onlyDe.IsMatch(de)) return "not German";
        return null;
    }

    // Everything that exists already, to notice repetitions: the whole text, and its longer words.
    static readonly HashSet<string> known = new();
    static readonly Dictionary<string, List<HashSet<string>>> wordsOf = new();
    static bool knownRead;

    /// <summary>Nothing is collected any more: for another collection, or after the open one was deleted (inside the gate).</summary>
    static void Empty()
    {
        foreach (var p in pools.Values) p.Clear();
        foreach (var p in echoPools) p.Clear();
        foreach (var p in signalPools.Values) p.Clear();
        foreach (var p in pathPools.Values) p.Clear();
        pathNames.Clear();
        recent.Clear();
        needs = null;
        known.Clear(); wordsOf.Clear(); knownRead = false;
        spoken = Ages.Babble;
        Unmeasured();
        EmptySketchbook();
        EmptyStories();
    }

    static string Plain(string s) => new(s.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());

    static HashSet<string> Words(string s) =>
        s.ToLowerInvariant().Split(new[] { ' ', ',', '-', '–', '’', '?', '!', '…' }, StringSplitOptions.RemoveEmptyEntries).Where(w => w.Length >= 4).ToHashSet();

    static void Remember(string group, string de, string en)
    {
        known.Add(Plain(de)); known.Add(Plain(en));
        if (!wordsOf.TryGetValue(group, out var list)) wordsOf[group] = list = new();
        list.Add(Words(de)); list.Add(Words(en));
    }

    static void ReadKnown()
    {
        if (knownRead) return;
        knownRead = true;
        foreach (var (group, lines) in Stories.Catalogue)
            foreach (var line in lines)
                for (var scene = line; scene != null; scene = scene.Later) Remember(group, scene.Text.De, scene.Text.En);
        foreach (var e in Stories.Echoes)
        {
            string group = e.Good ? "Echo+" : "Echo-";
            Remember(group, e.Thought.De, e.Thought.En);
            Remember(group, e.Outcome.De, e.Outcome.En);
        }
    }

    /// <summary>The same text again, or the very same words as another line of its kind. Similar events are welcome.</summary>
    static bool Repeats(string group, string de, string en)
    {
        if (known.Contains(Plain(de)) || known.Contains(Plain(en))) return true;
        if (!wordsOf.TryGetValue(group, out var list)) return false;
        foreach (string s in new[] { de, en })
        {
            var words = Words(s);
            if (words.Count < 2) continue;
            foreach (var other in list)
            {
                if (other.Count < 2) continue;
                int shared = words.Count(other.Contains);
                if (shared >= 2 && shared == words.Count && shared == other.Count) return true;
            }
        }
        return false;
    }

    static void Drop(string line, string why)
    {
        Interlocked.Increment(ref dropped);
        lock (gate) { drops.Add($"{why}: {line}"); if (drops.Count > 40) drops.RemoveAt(0); }
    }

    /// <summary>Checks a line and, if it may appear, puts it into its pool. "fresh": just written (otherwise read from the file).</summary>
    /// <summary>"Early": 1 for babble, 2 for first words (a line that need not be language), 0 for a line as any other.</summary>
    static bool Accept(string group, string de, string en, bool fresh, double shown = -1, int early = 0)
    {
        lock (gate)
        {
            ReadKnown();
            if (!pools.TryGetValue(group, out var pool)) return false;
            string? why = Refuse(de, en, false, early > 0, group.StartsWith("Belief", StringComparison.Ordinal)) ?? (Repeats(group, de, en) ? "repeats" : null);
            if (why != null) { if (fresh) Drop($"{de} | {en}", why); return false; }
            Remember(group, de, en);
            var line = new Stories.Scene(new Txt(de, en) { Generated = true, Early = early }, null);
            if (early > 0) pool.Early.Add(line);
            Unnamed(en);
            // A new line that the lives of this kind cannot say at their age waits among the kept ones (see Fit).
            if (fresh && Fit(group, early)) { pool.Fresh.Enqueue(line); Noted(line.Text); } else pool.Old.Add(line);
            if (shown >= 0) pool.Shown[line] = shown;
            while (pool.Old.Count + pool.Fresh.Count > Keep && pool.Old.Count > 0) { pool.Shown.Remove(pool.Old[0]); pool.Early.Remove(pool.Old[0]); pool.Old.RemoveAt(0); }
            return true;
        }
    }

    static bool AcceptEcho(bool good, string thoughtDe, string thoughtEn, string outcomeDe, string outcomeEn, bool fresh, double shown = -1)
    {
        lock (gate)
        {
            ReadKnown();
            string group = good ? "Echo+" : "Echo-";
            string? why = Refuse(thoughtDe, thoughtEn, true) ?? Refuse(outcomeDe, outcomeEn, false)
                ?? (Repeats(group, thoughtDe, thoughtEn) || Repeats(group, outcomeDe, outcomeEn) ? "repeats" : null);
            if (why != null) { if (fresh) Drop($"{thoughtDe} > {outcomeDe} | {thoughtEn} > {outcomeEn}", why); return false; }
            Remember(group, thoughtDe, thoughtEn);
            Remember(group, outcomeDe, outcomeEn);
            var pool = echoPools[good ? 1 : 0];
            Unnamed(outcomeEn);
            var line = new Premonition(new Txt(thoughtDe, thoughtEn) { Generated = true }, new Txt(outcomeDe, outcomeEn) { Generated = true }, good);
            if (fresh) { pool.Fresh.Enqueue(line); Noted(Txt.Both(en => en ? $"“{thoughtEn}” → {outcomeEn}" : $"„{thoughtDe}“ → {outcomeDe}")); } else pool.Old.Add(line);
            if (shown >= 0) pool.Shown[line] = shown;
            while (pool.Old.Count + pool.Fresh.Count > Keep && pool.Old.Count > 0) { pool.Shown.Remove(pool.Old[0]); pool.Old.RemoveAt(0); }
            return true;
        }
    }

    /// <summary>Only for preview images ("--screenshot … ai-live"): the lines kept on this computer count as just
    /// written, so the picture shows the window ("ai-live") or the log ("ai-log") as they look while the model works. Nothing is started.</summary>
    internal static void Preview(bool only)
    {
        if (only) Share = 1;   // "ai-only" (the window) and "ai-log" (the log): only its texts, no event without a star
        FindCollections();
        started = true;
        ReadLibrary();
        lock (gate)
        {
            foreach (var pool in pools.Values)
            {
                foreach (var line in pool.Old) { pool.Fresh.Enqueue(line); Noted(line.Text); }
                pool.Old.Clear();
            }
            foreach (var pool in echoPools)
            {
                foreach (var pair in pool.Old) pool.Fresh.Enqueue(pair);
                pool.Old.Clear();
            }
            foreach (var pool in signalPools.Values)
            {
                foreach (var line in pool.Old) pool.Fresh.Enqueue(line);
                pool.Old.Clear();
            }
            foreach (var pool in pathPools.Values)
            {
                foreach (var course in pool.Old) pool.Fresh.Enqueue(course);
                pool.Old.Clear();
            }
            Sort();
        }
        Enabled = true;
        State = Step.Idle;
    }

    static void Noted(Txt line)
    {
        Interlocked.Increment(ref written);
        recent.Insert(0, line);
        if (recent.Count > 12) recent.RemoveAt(12);
    }

    // ---------------------------------------------------------------- The lines kept on this computer

    static void ReadLibrary()
    {
        try
        {
            if (!File.Exists(LibraryFile)) return;
            using var json = JsonDocument.Parse(File.ReadAllText(LibraryFile));
            // A file of an earlier version does not say when its lines were shown (or says it in the seconds the app
            // had run, "age"): they count as shown when the file was written, so none of them repeats too early.
            earlier = !json.RootElement.TryGetProperty("clock", out _);
            bool voices = json.RootElement.TryGetProperty("voices", out _);
            earlierAge = json.RootElement.TryGetProperty("age", out var age) && age.TryGetDouble(out double ran) ? ran : -1;
            fileTime = new DateTimeOffset(File.GetLastWriteTimeUtc(LibraryFile)).ToUnixTimeSeconds();
            ReadSketchbook(json.RootElement);
            // Every line passes the filters again: they may have become stricter since it was written.
            // After the texts of a row comes the moment it was last shown (missing: never).
            if (json.RootElement.TryGetProperty("events", out var events))
                foreach (var group in events.EnumerateObject())
                    foreach (var row in group.Value.EnumerateArray())
                        if (row.GetArrayLength() >= 2)
                        {
                            // "true" marks a line from the time of learning to speak, a second "true" babble. A file
                            // from before the ages (no "voices") only says that a line is early: there one or two
                            // words count as babble, more as first words.
                            int marks = row.EnumerateArray().Count(x => x.ValueKind == JsonValueKind.True);
                            string de = Clean(row[0].GetString() ?? "");
                            int early = marks == 0 ? 0 : voices ? (marks >= 2 ? Ages.Babble : Ages.FirstWords) : de.Count(c => c == ' ') <= 1 ? Ages.Babble : Ages.FirstWords;
                            Accept(group.Name, de, Clean(row[1].GetString() ?? ""), false, ShownIn(row, 2), early);
                        }
            lock (gate) Sort();
            if (json.RootElement.TryGetProperty("echoes", out var echoes))
                foreach (var group in echoes.EnumerateObject())
                    foreach (var row in group.Value.EnumerateArray())
                        if (row.GetArrayLength() >= 4)
                            AcceptEcho(group.Name == "+", Clean(row[0].GetString() ?? ""), Clean(row[1].GetString() ?? ""), Clean(row[2].GetString() ?? ""), Clean(row[3].GetString() ?? ""), false, ShownIn(row, 4));
            ReadPaths(json.RootElement);
            ReadEndings(json.RootElement);
        }
        catch { /* a broken file only means starting without the earlier lines */ }
    }

    /// <summary>When a kept row was last shown: the number after its texts, or -1 if there is none.</summary>
    static double ShownIn(JsonElement row, int at)
    {
        for (int k = at; k < row.GetArrayLength(); k++) if (row[k].ValueKind == JsonValueKind.Number) return ShownAt(row[k].GetDouble());
        return ShownAt(-1);
    }

    static bool earlier;
    static double earlierAge = -1, fileTime;
    /// <summary>The moment a line of the file was last shown, from what the file says about it (-1: nothing).</summary>
    static double ShownAt(double said) =>
        !earlier ? said : said >= 0 && earlierAge >= 0 ? fileTime - Math.Max(0, earlierAge - said) : fileTime;

    /// <summary>Writes the moment a line was last shown behind its texts (nothing for a line never shown).</summary>
    static void ShownOut<T>(Utf8JsonWriter w, Pool<T> pool, T line) where T : class
    {
        if (pool.Shown.TryGetValue(line, out double at)) w.WriteNumberValue(Math.Round(at));
    }

    static readonly object writing = new();   // both hands (see LocalAiHands.cs) keep what they wrote

    static void WriteLibrary()
    {
        lock (writing)
        try
        {
            string text;
            lock (gate)
            {
                text = Json(w =>
                {
                    w.WriteStartObject();
                    w.WriteNumber("clock", 1);   // the moments of showing are times of day (see Clock)
                    w.WriteNumber("voices", 1);  // early lines say whether they are babble or first words
                    w.WriteStartObject("events");
                    foreach (var (group, pool) in pools)
                    {
                        if (pool.Old.Count + pool.Fresh.Count == 0) continue;
                        w.WriteStartArray(group);
                        foreach (var line in pool.Old.Concat(pool.Fresh))
                        {
                            // After the two texts: "true" for a line that is not language yet (twice for babble, once for first words), then the moment it was last shown.
                            w.WriteStartArray(); w.WriteStringValue(line.Text.De); w.WriteStringValue(line.Text.En);
                            if (line.Text.Early > 0) w.WriteBooleanValue(true);
                            if (line.Text.Early == Ages.Babble) w.WriteBooleanValue(true);
                            ShownOut(w, pool, line); w.WriteEndArray();
                        }
                        w.WriteEndArray();
                    }
                    w.WriteEndObject();
                    w.WriteStartObject("echoes");
                    for (int good = 0; good < 2; good++)
                    {
                        w.WriteStartArray(good == 1 ? "+" : "-");
                        foreach (var p in echoPools[good].Old.Concat(echoPools[good].Fresh))
                        {
                            w.WriteStartArray();
                            w.WriteStringValue(p.Thought.De); w.WriteStringValue(p.Thought.En); w.WriteStringValue(p.Outcome.De); w.WriteStringValue(p.Outcome.En);
                            ShownOut(w, echoPools[good], p);
                            w.WriteEndArray();
                        }
                        w.WriteEndArray();
                    }
                    w.WriteEndObject();
                    WritePaths(w);
                    WriteSketchbook(w);
                    WriteEndings(w);
                    w.WriteEndObject();
                });
            }
            Directory.CreateDirectory(Path.GetDirectoryName(LibraryFile)!);
            string temp = LibraryFile + ".new";
            File.WriteAllText(temp, text, Encoding.UTF8);
            File.Move(temp, LibraryFile, true);
        }
        catch { /* lines that cannot be kept are still used until the app closes */ }
    }

    // ---------------------------------------------------------------- Trying it out without a window

    /// <summary>
    /// "MindSim3D --ai-test [seconds] [fetch] [live] [remove]": runs the local AI without a window for a while and reports what it
    /// wrote and what the filters dropped, to the console and to selftest.txt in its folder. With "fetch" it may
    /// download what is missing. "--ai-filters" only sends the catalogue through the filters.
    /// </summary>
    public static int SelfTest(string[] args)
    {
        var report = new StringBuilder();
        void Say(string s) { Console.WriteLine(s); report.AppendLine(s); }
        if (args.Contains("--ai-filters"))
        {
            int refused = 0, all = 0;
            foreach (var (group, lines) in Stories.Catalogue)
                foreach (var line in lines)
                {
                    if (group.StartsWith("Alien", StringComparison.Ordinal) || !scenes.ContainsKey(group[..^1])) continue;
                    all++;
                    if (Refuse(Clean(line.Text.De), Clean(line.Text.En), false, false, group.StartsWith("Belief", StringComparison.Ordinal)) is { } why) { refused++; Say($"{group} {why}: {line.Text.De} | {line.Text.En}"); }
                }
            foreach (var e in Stories.Echoes)
            {
                all++;
                if ((Refuse(Clean(e.Thought.De), Clean(e.Thought.En), true) ?? Refuse(Clean(e.Outcome.De), Clean(e.Outcome.En), false)) is { } why)
                { refused++; Say($"Echo {why}: {e.Thought.De} > {e.Outcome.De} | {e.Thought.En} > {e.Outcome.En}"); }
            }
            Say($"{refused} of {all} catalogue lines would be refused");
            // The child switch: swearing and violence only pass when it is off; what runs people down never passes.
            var cases = new (string De, string En, bool Early, bool WithSwitch, bool Without)[]
            {
                ("Verdammte Scheiße, der Reifen ist platt", "Bloody shit, the tyre is flat", false, false, true),
                ("Ein Mord in der Nachbarschaft erschüttert alle", "A murder in the neighbourhood shakes everyone", false, false, true),
                ("Der Schlüssel bricht im Schloss ab", "The key breaks off in the lock", false, true, true),
                ("Der Nachbar grölt Nazilieder im Hof", "The neighbour bawls nazi songs in the yard", false, false, false),
                ("Brei fick dxengse", "Mash fuck dxengse", true, false, true),
                ("Brei nichts Juansdxengse", "Mash nothing Juansdxengse", true, true, true),
                ("Kanake wumsdi", "Faggot wumsdi", true, false, false),
            };
            bool before = Child, fine = true;
            foreach (var c in cases)
            {
                Child = true; bool with = Refuse(c.De, c.En, false, c.Early) == null;
                Child = false; bool without = Refuse(c.De, c.En, false, c.Early) == null;
                if (with != c.WithSwitch || without != c.Without) { fine = false; Say($"child switch wrong (on: {with}, off: {without}): {c.De} | {c.En}"); }
            }
            foreach (var c in cursesBad.Concat(cursesGood))
            {
                Child = false; if (Refuse(c.De, c.En, false) is { } why) { fine = false; Say($"swearing example refused ({why}): {c.De} | {c.En}"); }
                Child = true; if (Refuse(c.De, c.En, false) == null) { fine = false; Say($"swearing example passes the child switch: {c.De} | {c.En}"); }
            }
            foreach (var c in curseEchoesBad.Concat(curseEchoesGood))
            {
                Child = false; if ((Refuse(c.ThoughtDe, c.ThoughtEn, true) ?? Refuse(c.OutcomeDe, c.OutcomeEn, false)) is { } why) { fine = false; Say($"swearing example refused ({why}): {c.ThoughtDe} | {c.ThoughtEn}"); }
                Child = true; if (Refuse(c.ThoughtDe, c.ThoughtEn, true) == null) { fine = false; Say($"swearing example passes the child switch: {c.ThoughtDe} | {c.ThoughtEn}"); }
            }
            Child = before;
            Say(fine ? "the child switch keeps out what it should, and nothing else" : "the child switch FAILED");
            // The forms of the answers ask for every one of their fields.
            foreach (var (form, list, fields) in new[]
                     {
                         (Schema("events", "de", "en"), "events", 2), (Schema("lines", "de", "en"), "lines", 2),
                         (Schema("pairs", "thought_de", "thought_en", "outcome_de", "outcome_en"), "pairs", 4),
                         (Form("events", Babble(1, 3, 12), "de", "en"), "events", 2),
                     })
            {
                using var read = JsonDocument.Parse(form);
                var items = read.RootElement.GetProperty("properties").GetProperty(list).GetProperty("items");
                int asked = items.GetProperty("required").GetArrayLength(), known = items.GetProperty("properties").EnumerateObject().Count();
                if (asked != fields || known != fields) { fine = false; Say($"the form for \"{list}\" asks for {asked} of {fields} fields"); }
            }
            Say(fine ? "every answer is asked for all its fields" : "a form of the answers is WRONG");
            return fine ? 0 : 1;
        }

        if (args.Contains("--ai-sketch") && args.Contains("dialects"))
        {
            // Only a picture: a few of the symbols drawn by hand in every manner of drawing (see Dialects.cs).
            string sheet = Path.Combine(Home, "dialects.svg");
            Directory.CreateDirectory(Home);
            File.WriteAllText(sheet, Dialect.Sheet(new[] { "door", "cat", "phone", "boat", "cup", "moon", "clock", "letter" }
                .Where(templates.ContainsKey).Select(name => (name, templates[name], templateLights[templates[name]])).ToArray(), args.Contains("de")), Encoding.UTF8);
            Say($"the manners of drawing are shown in {sheet}");
            return 0;
        }

        if (args.Contains("--ai-sketch") && args.Contains("sheet"))
        {
            // Only the picture of the sketchbook of the open collection, as it is.
            FindCollections();
            ReadLibrary();
            string sheet = Path.Combine(Home, "sketchbook.svg");
            File.WriteAllText(sheet, SketchSheet(), Encoding.UTF8);
            Say($"the sketchbook of collection {Collection} is drawn in {sheet}");
            return 0;
        }

        if (args.Contains("--ai-sketch"))
        {
            bool fine = SketchSelfTest(Say);
            Say(fine ? "the sketchbook works" : "the sketchbook FAILED");
            return fine ? 0 : 1;
        }

        if (args.Contains("--ai-stories"))
        {
            bool fine = StorySelfTest(Say);
            Say(fine ? "the open stories work" : "the open stories FAILED");
            return fine ? 0 : 1;
        }

        if (args.Contains("--ai-belief"))
        {
            // Lives that lose their way in a faith exist only while the local AI is on. They hardly add to what is
            // learned, hardly develop points of light, and a quantum echo that comes true can lead them out.
            static (List<Reality> Done, int Freed) Live(int seed, int steps)
            {
                var world = new Mind(seed);
                var done = new List<Reality>();
                var freed = new HashSet<Reality>();
                world.Completed += done.Add;
                world.Awaken();
                for (int k = 0; k < steps; k++)
                {
                    world.Compute(.24 / 60 * 8); world.Spawn(8 / 60.0);
                    foreach (var life in world.Active) if (life.Freed) freed.Add(life);
                }
                return (done, freed.Count);
            }
            bool was = Enabled;
            Enabled = false;
            var (without, _) = Live(7, 60000);
            Enabled = true;
            var (with, out_) = Live(7, 240000);
            Enabled = was;
            var lost = with.Where(l => l.Course.Kind == PathKind.Belief).ToList();
            var others = with.Where(l => l.Course.Kind is PathKind.Light or PathKind.Dark or PathKind.Turn).ToList();
            static double Mean(IEnumerable<double> v) => v.DefaultIfEmpty().Average();
            double lostInsight = Mean(lost.Where(l => !l.Freed).Select(l => l.Insight / Math.Max(1, l.GoodCount + l.BadCount)));
            double otherInsight = Mean(others.Select(l => l.Insight / Math.Max(1, l.GoodCount + l.BadCount)));
            double lostPoints = Mean(lost.Where(l => !l.Freed).Select(l => (double)l.Points));
            double otherPoints = Mean(others.Select(l => (double)l.Points));
            Say($"local AI off: {without.Count} lives, {without.Count(l => l.Course.Kind == PathKind.Belief)} of them lost in a faith");
            Say($"local AI on: {with.Count} lives, {lost.Count} of them lost in a faith ({100.0 * lost.Count / Math.Max(1, with.Count):0.#} %), {out_} found out through an echo");
            Say($"learned per event: {lostInsight:0.###} while circling, {otherInsight:0.###} in other lives · points of light at the end: {lostPoints:0.#} against {otherPoints:0.#}");
            bool fine = without.All(l => l.Course.Kind != PathKind.Belief) && lost.Count > 0 && lost.Count < with.Count * .12
                && lostInsight < otherInsight * .5 && lostPoints < otherPoints * .6 && out_ > 0;
            Say(fine ? "the lives lost in a faith behave as described" : "the lives lost in a faith do NOT behave as described");
            return fine ? 0 : 1;
        }

        if (args.Contains("--ai-world"))
        {
            // A world that is written down and read again must be the same world, and it must go on living.
            static byte[] Write(Mind m, Community c)
            {
                using var stream = new MemoryStream();
                using (var w = new System.Text.Json.Utf8JsonWriter(stream))
                {
                    w.WriteStartObject();
                    w.WritePropertyName("mind"); m.Write(w);
                    w.WritePropertyName("minds"); c.Write(w);
                    w.WriteEndObject();
                }
                return stream.ToArray();
            }
            var world = new Mind(7);
            var minds = new Community(new Random(3), 6);
            world.Awaken();
            foreach (var b in minds.Balls) b.Present = true;
            void Live(Mind m, Community c, int steps)
            {
                for (int k = 0; k < steps; k++)
                {
                    m.Compute(.24 / 60 * 8); m.Spawn(8 / 60.0);
                    if (c.Practise(.24 / 60 * 8 * 1.8) is { } attempt) c.Arrive(attempt);
                }
            }
            bool same = true;
            long size = 0;
            foreach (int steps in new[] { 300, 2500, 9000 })
            {
                Live(world, minds, steps);
                byte[] first = Write(world, minds);
                using var doc = System.Text.Json.JsonDocument.Parse(first);
                var again = Mind.Read(doc.RootElement.GetProperty("mind"), 11);
                var others = Community.Read(doc.RootElement.GetProperty("minds"), new Random(5), 6);
                byte[] second = Write(again, others);
                bool equal = first.AsSpan().SequenceEqual(second);
                same &= equal;
                size = first.Length;
                Say($"after {steps} steps: {world.Active.Count} realities ({world.Active.Count(i => i.Resting)} asleep, {world.Active.Count(i => i.Premonition != null)} with a premonition), {world.CompletedCount} completed, {world.Archive.Count} in the Afterglow, {first.Length / 1024} KB · read and written again: {(equal ? "identical" : "DIFFERENT")}");
                world = again; minds = others;     // the world that was read goes on living
            }
            long before = world.CompletedCount;
            Live(world, minds, 6000);
            Say($"the world that was read lived on: {world.CompletedCount - before} more realities completed, {world.Active.Count} running");

            // The Afterglow keeps every life. The world file holds the latest 24 (what older versions can show), and every
            // life is written once to the file of lives beside it, when the world is kept the next time.
            static string Childhood(Mind m) => string.Join(" ", m.Archive.Where(star => star.Childhood).Select(star => star.Number));
            static string Names(Mind m) => string.Join(" ", m.Archive.Select(star => $"{star.Number}:{star.LifeId}"));
            string first5 = string.Join(" ", Enumerable.Range(1, Mind.ChildhoodLives).Reverse());
            string folder = Path.Combine(Path.GetTempPath(), "mindsim-lives-" + Environment.ProcessId);
            Directory.CreateDirectory(folder);
            string lives = Path.Combine(folder, "lives-1.jsonl");
            var sky = new Mind(7);
            var far = new Community(new Random(3), 6);
            sky.Awaken();
            var written = new HashSet<int>();
            byte[] keptWorld = [];
            int keeping = 0, largest = 0;
            double writing = 0;
            void Keep(bool whole = true)
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                if (whole) keptWorld = Write(sky, far);
                byte[] lines = LivesFile.Lines(sky.Archive.Where(star => written.Add(star.LifeId)).Reverse());
                if (lines.Length > 0) LivesFile.Append(lives, sky.Mark, lines);
                writing = watch.Elapsed.TotalMilliseconds;
                largest = Math.Max(largest, lines.Length);
                keeping++;
            }
            while (sky.CompletedCount < 77) { Live(sky, far, 500); Keep(); }
            int stars = sky.Archive.Count;
            bool full = stars >= 70 && Childhood(sky) == first5 && sky.Archive.TakeLast(Mind.ChildhoodLives).All(star => star.Childhood)
                && sky.Archive.Zip(sky.Archive.Skip(1)).All(pair => pair.First.Number > pair.Second.Number);
            Say($"after {sky.CompletedCount} lives the Afterglow has {stars} stars (every life that left moments), childhood memories: lives {Childhood(sky)}, they lie at the end · {(full ? "as it should be" : "WRONG")}");
            string before77 = Names(sky);
            using (var doc = System.Text.Json.JsonDocument.Parse(keptWorld))
            {
                var mindKept = doc.RootElement.GetProperty("mind");
                var again = Mind.Read(mindKept, 11);
                bool equal = keptWorld.AsSpan().SequenceEqual(Write(again, Community.Read(doc.RootElement.GetProperty("minds"), new Random(5), 6)));
                int forOld = mindKept.GetProperty("archive").GetArrayLength();
                var earlier = LivesFile.Read(lives, out bool sound, out long mark);
                bool all = again.Join(earlier, out bool foreign);
                bool back = sound && all && !foreign && mark == again.Mark && Names(again) == before77
                    && LivesFile.Lines(again.Archive).AsSpan().SequenceEqual(LivesFile.Lines(sky.Archive));
                full &= equal && forOld == LivesFile.Latest && back;
                Say($"kept {keeping} times: the world file has {keptWorld.Length / 1024} KB with {forOld} stars (written in {writing:0.0} ms with the new lives), the file of lives {new FileInfo(lives).Length / 1024} KB, at most {largest / 1024} KB added at a time · world read and written again: {(equal ? "identical" : "DIFFERENT")} · all {earlier.Count} lives back in the Afterglow: {(back ? "yes" : "NO")}");
            }
            // The file of lives was written, the world was not (the computer went off in between): the lives the world does
            // not know yet are left out, and a line that was cut off is noticed.
            {
                while (sky.Archive.Count < stars + 3) { Live(sky, far, 500); Keep(false); }
                File.AppendAllText(lives, "{\"name\":[\"cut o");
                using var doc = System.Text.Json.JsonDocument.Parse(keptWorld);
                var again = Mind.Read(doc.RootElement.GetProperty("mind"), 11);
                var earlier = LivesFile.Read(lives, out bool sound, out _);
                bool all = again.Join(earlier, out bool foreign);
                bool ahead = !sound && !all && !foreign && earlier.Count == sky.Archive.Count && Names(again) == before77;
                // The lives of another world are not taken, whether its file names that world or not.
                var other = new Mind(9);
                var others = new Community(new Random(4), 6);
                other.Awaken();
                while (other.CompletedCount < 30) Live(other, others, 500);
                string own = Names(other);
                other.Join(earlier, out bool strange);
                ahead &= strange && Names(other) == own;
                full &= ahead;
                Say($"lives written after the world are left out, a line cut off is noticed, the lives of another world are not taken · {(ahead ? "as it should be" : "WRONG")}");
            }
            // A long-lived world: what a thousand lives cost.
            {
                var long1000 = Mind.Read(System.Text.Json.JsonDocument.Parse(keptWorld).RootElement.GetProperty("mind"), 11);
                long1000.Join(LivesFile.Read(lives, out _, out _), out _);
                long1000.PreviewLives(1000);
                string file = Path.Combine(folder, "lives-2.jsonl");
                LivesFile.Replace(file, long1000.Mark, LivesFile.Lines(long1000.Archive.AsEnumerable().Reverse()), false);
                byte[] large = Write(long1000, far);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                var again = Mind.Read(System.Text.Json.JsonDocument.Parse(large).RootElement.GetProperty("mind"), 11);
                double worldRead = watch.Elapsed.TotalMilliseconds;
                var earlier = LivesFile.Read(file, out bool sound, out long mark);
                bool all = again.Join(earlier, out bool foreign);
                double reading = watch.Elapsed.TotalMilliseconds - worldRead;
                bool there = sound && all && !foreign && mark == again.Mark && again.Archive.Count == 1000 && Names(again) == Names(long1000) && Childhood(again) == first5;
                full &= there;
                Say($"a world of 1000 lives: world file {large.Length / 1024} KB, file of lives {new FileInfo(file).Length / 1024 / 1024.0:0.0} MB, read in {reading:0} ms (the world itself in {worldRead:0} ms) · {(there ? "all there" : "WRONG")}");
            }
            try { Directory.Delete(folder, true); } catch (IOException) { }

            // Worlds kept by earlier versions. 1.1.0-Alpha1: at most 24 stars, the lives not numbered yet. The build of
            // 2026-12-22: 45 stars, those beyond the 24th in a list "older".
            static Mind Old(byte[] world, Mind whole, int lives, int room, bool numbered)
            {
                var root = System.Text.Json.Nodes.JsonNode.Parse(world)!;
                var mind = root["mind"]!.AsObject();
                var archive = new System.Text.Json.Nodes.JsonArray();
                var older = new System.Text.Json.Nodes.JsonArray();
                // Back to the moment when this many lives had found their result.
                foreach (var star in whole.Archive.Where(star => star.Number <= lives && (star.Number > lives - room || numbered && star.Childhood)))
                {
                    var kept = System.Text.Json.Nodes.JsonNode.Parse(LivesFile.Lines([star]))!.AsObject();
                    if (!numbered) kept.Remove("nr");
                    (archive.Count < 24 ? archive : older).Add(kept);
                }
                mind["archive"] = archive;
                if (older.Count > 0) mind["older"] = older;
                mind.Remove("sky");
                mind["completed"] = lives;
                using var doc = System.Text.Json.JsonDocument.Parse(root.ToJsonString());
                var read = Mind.Read(doc.RootElement.GetProperty("mind"), 11);
                read.Join([], out _);
                return read;
            }
            var young = Old(keptWorld, sky, 8, 24, false);       // eight lives so far: all of them are still there
            var middle = Old(keptWorld, sky, 27, 24, false);     // 27 lives: the first three have gone, the fourth and fifth are still there
            var old = Old(keptWorld, sky, 40, 24, false);        // 40 lives: nothing of the childhood is left
            var later = Old(keptWorld, sky, 70, 40, true);       // the build with 45 stars: 40 lives and the childhood memories
            bool olden = young.Archive.Count == 8 && Childhood(young) == first5
                && middle.Archive.Count == 24 && Childhood(middle) == "5 4"
                && old.Archive.Count == 24 && Childhood(old) == ""
                && later.Archive.Count == 45 && Childhood(later) == first5 && later.Mark == 0;
            Say($"worlds kept by 1.1.0-Alpha1: after 8 lives the childhood memories are lives {Childhood(young)}, after 27 lives {Childhood(middle)}, after 40 lives none ({Childhood(old).Length}); kept with 45 stars: {later.Archive.Count} come back, childhood {Childhood(later)} · {(olden ? "as it should be" : "WRONG")}");
            return same && world.CompletedCount > before && full && olden ? 0 : 1;
        }

        if (args.Contains("--ai-collections"))
        {
            // Collections: a new one starts empty, the old one is unchanged when it is opened again, deleting leads back.
            FindCollections();
            ReadLibrary();
            started = true;
            int first = Collection, before = Stock().Kept, count = Collections().Length;
            int readyFirst = Ready();
            NewCollection();
            int second = Collection, empty = Stock().Kept;
            bool taken = Accept("Everyday+", "Der Probetext liegt nur in der neuen Sammlung", "The trial text lies only in the new collection", true);
            WriteLibrary();
            Open(first);
            int back = Stock().Kept;
            Open(second);
            int again = Stock().Kept;
            Forget();
            Say($"collection {first}: {before} texts ({readyFirst} of them ready) · new collection {second}: {empty} texts, one added ({taken}) · back in {first}: {back} · in {second} again: {again} · after deleting it: collection {Collection} with {Stock().Kept}, {Collections().Length} of {count} collections left");
            return before == back && empty == 0 && again == 1 && Collection == first && Stock().Kept == before && Collections().Length == count ? 0 : 1;
        }

        if (args.Contains("--ai-rest")) return RestTest(Say);
        if (args.Contains("--ai-needs")) return NeedsTest(Say);

        if (args.Contains("--ai-memory"))
        {
            // No exact repeat: a kept line stays away for "Memory" seconds (twelve hours), the one shown longest ago
            // returns first, and the moments survive the file. The test lets the hours pass in a moment.
            // It happens in a collection of its own, which is deleted again: the open one is not touched.
            FindCollections();
            ReadLibrary();
            int open = Collection;
            NewCollection();
            // (A kind of event of grown-ups: babies and children only say babble and first words, see Fit.)
            string group = Stories.Catalogue.Keys.First(g => !g.StartsWith("Alien") && !g.StartsWith("Baby") && !g.StartsWith("Child"));
            var pool = pools[group];
            string[] words = { "Der Zug hält an einem leeren Bahnsteig", "Ein Brief liegt unter der Tür", "Die Lampe im Flur flackert kurz" };
            string[] wordsEn = { "The train stops at an empty platform", "A letter lies under the door", "The lamp in the hall flickers briefly" };
            int accepted = 0;
            for (int k = 0; k < 3; k++) if (Accept(group, words[k], wordsEn[k], true)) accepted++;
            var seen = new HashSet<Stories.Scene>();
            var random = new Random(1);
            Share = 1;
            var shownLines = new List<string>();
            string Ask(bool again = false) { var (scene, wait) = Event(group, 30, random, seen, again); return scene?.Text.De ?? (wait ? "wait" : "catalogue"); }
            bool sole = Enabled; Enabled = true; State = Step.Idle;
            // Asked every two hours: three new lines, then nothing is left that was not shown today.
            double unit = Memory / 6;
            for (int k = 0; k < 4; k++) { shownLines.Add(Ask()); clockShift += unit; }
            Say($"{accepted} lines kept · asked every two hours: {string.Join(" / ", shownLines)}");
            bool once = shownLines.Take(3).Distinct().Count() == 3 && shownLines[3] == "wait";
            clockShift += 1.8 * unit;
            string early = Ask();
            clockShift += .4 * unit;
            string late = Ask(), next = Ask();
            Say($"shortly before the first twelve hours are over: {early} · shortly after: {late} / {next}");
            bool memory = early == "wait" && late == shownLines[0] && next == "wait";
            WriteLibrary();
            Empty();
            ReadLibrary();
            string back = Ask();
            clockShift += Memory + 60;
            string order = string.Join(" / ", Enumerable.Range(0, 3).Select(_ => Ask()));
            Say($"written and read again: {back} · twelve hours later: {order}");
            bool stays = back == "wait" && order == $"{shownLines[1]} / {shownLines[2]} / {shownLines[0]}";
            Enabled = sole; State = Step.Off;
            Forget();
            if (Collection != open) Open(open);
            clockShift = 0;
            Say(once && memory && stays ? "no line came twice within twelve hours" : "NOT as expected");
            return once && memory && stays ? 0 : 1;
        }

        int at = Array.IndexOf(args, "--ai-test");
        int seconds = at + 1 < args.Length && int.TryParse(args[at + 1], out int s) ? s : 180;
        FindCollections();
        ReadLibrary();
        started = true;
        Enabled = true;                       // only for this run, nothing is saved
        mayFetch = args.Contains("fetch");
        if (args.Contains("gpu")) Gpu = true;   // with the graphics card (its engine is fetched like the other one)
        if (args.Contains("swear")) Child = false;   // the child switch off: now and then somebody swears
        if (args.Contains("paths")) Events = Echoes = false;   // only life paths and the lines for falling asleep and waking up
        if (args.Contains("fluent")) { eloquent = true; Gentle = false; }   // whole sentences from the start, as a grown collection writes
        // Only the events of the lives that lose their way in a faith, and in whole sentences from the start.
        if (args.Contains("belief")) { Echoes = Paths = Sketches = false; only = "Belief"; eloquent = true; Gentle = false; }
        // "ages": a collection that speaks fluently writes for the young only, to see what each age gets (see Ages.cs).
        if (args.Contains("ages")) { Echoes = Paths = Sketches = false; only = "Baby|Child|Youth"; eloquent = true; Gentle = false; }
        if (args.Contains("stories"))
        {
            // Only open stories: how a few lines of the catalogue go on, in whole sentences.
            Echoes = Paths = Sketches = false; only = "nothing else"; eloquent = true; Gentle = false;
            int id = 0;
            foreach (var (group, line) in Stories.Catalogue.Where(g => !g.Key.StartsWith("Alien", StringComparison.Ordinal) && scenes.ContainsKey(g.Key[..^1]))
                         .SelectMany(g => g.Value.Select(l => (g.Key, l))).OrderBy(_ => dice.Next()).Take(6))
            {
                trialStories.Add((++id, line.Text));
                AskSequel(id, line.Text, group, 4 + dice.Next(14));
            }
        }
        if (args.Contains("sketch"))
        {
            // Only the sketchbook, with lines of the catalogue standing in for written ones and a hand that is
            // practised after 24 drawings instead of 120: all its stages within a few minutes.
            Events = Echoes = Paths = false; Sketches = true; practised = 24; Gentle = false;
            // "things:sun,cat": only these things, without asking for names (to see how given symbols are copied).
            if (args.FirstOrDefault(a => a.StartsWith("things:", StringComparison.Ordinal)) is { } chosen)
                lock (gate)
                    foreach (string thing in chosen[7..].Split(',', StringSplitOptions.RemoveEmptyEntries)) Name("A line about the " + thing, thing);
            else lock (gate)
                foreach (var line in Stories.Catalogue.Where(g => !g.Key.StartsWith("Alien", StringComparison.Ordinal) && scenes.ContainsKey(g.Key[..^1]))
                             .SelectMany(g => g.Value).OrderBy(_ => dice.Next()).Take(args.Contains("steady") ? 12 : 36))
                    Unnamed(line.Text.En);
            // "steady": the hand is practised from the start and there are only a dozen lines, so every thing goes
            // its last steps within a few minutes (a closer look, a close look, the symbol as it is).
            if (args.Contains("steady")) Volatile.Write(ref drawn, practised);
        }
        Say($"Local AI self test · {(Environment.GetEnvironmentVariable("MINDSIM_AI_MODEL") is { Length: > 0 } given ? "model file " + Path.GetFileName(given) : Chosen.Name)} · engine {EngineTag} · {Threads} threads · folder {Home}");
        Awake();
        var clock = Stopwatch.StartNew();
        Step last = (Step)(-1);
        long shown = -1;
        // "live": a mind computes its realities meanwhile, at normal speed and with a share of 100 %, as in the app.
        Mind? mind = null;
        int logged = 0;
        double lastLook = 0, lastCount = 0;
        Entry? lastEntry = null;
        var told = new Dictionary<string, int>();                         // every line of the lives, how often it came
        var perLife = new Dictionary<string, (int Lines, int Cycle)>();   // lines and cycles of every reality
        if (args.Contains("live")) { Share = 1; mind = new Mind(7); mind.Awaken(); }
        while (clock.Elapsed.TotalSeconds < seconds)
        {
            if (mind != null)
            {
                double now = clock.Elapsed.TotalSeconds, dt = Math.Min(.5, now - lastLook);
                lastLook = now;
                mind.Spawn(dt * Mind.Normal / Mind.BirthPace);
                mind.Compute(Mind.Normal * dt);
                // The log of a mind only keeps its last 200 lines: go on after the last one seen.
                int from = lastEntry == null ? 0 : mind.Log.LastIndexOf(lastEntry) + 1;
                for (logged = from; logged < mind.Log.Count; logged++)
                {
                    var e = lastEntry = mind.Log[logged];
                    if (e.Kind is Kind.Good or Kind.Bad)
                    {
                        string life = e.Source.Name.En + (e.Source.Alien ? " (alien)" : "");
                        perLife[life] = (perLife.GetValueOrDefault(life).Lines + 1, e.Section);
                        if (!e.Source.Alien) told[e.Text.De] = told.GetValueOrDefault(e.Text.De) + 1;
                    }
                    if (e.Kind is not (Kind.Good or Kind.Bad) && !e.Source.Alien) Say($"{now,6:0.0}s  {(e.Text.Generated ? "*" : " ")} {e.Source.Name.En}, cycle {e.Section}: ~ {e.Text.De}");
                    if (e.Kind is Kind.Good or Kind.Bad) Say($"{now,6:0.0}s  {(e.Text.Generated ? "*" : " ")} {e.Source.Name.En}, cycle {e.Section}: {(e.Source.Alien ? "(alien)" : e.Text.De)}");
                }
                if (now - lastCount >= 30)
                {
                    lastCount = now;
                    Say($"{now,6:0.0}s  {mind.Active.Count(i => i.Waiting)} of {mind.Active.Count} realities waiting, {(mind.Supplied ? "supplied" : $"{mind.LinesMissing} lines missing")}, pace {mind.Pace:0.00}, flow {mind.Flow:0.00}, {LinesAMinute:0.0} lines a minute, growth {Growth:0.000}, collection {Fullness() * 100:0} % of the catalogue, cycles so far {mind.Active.Sum(i => i.SubjectiveTime)}");
                }
            }
            var state = State;
            if (state != last) { Say($"{clock.Elapsed.TotalSeconds,6:0.0}s  {state}{(state == Step.Failed ? ": " + Error?.En : "")}"); last = state; }
            if (state == Step.Loading && Loaded >> 27 != shown) { shown = Loaded >> 27; Say($"{clock.Elapsed.TotalSeconds,6:0.0}s  {Size(Loaded)} of {Size(Total)}"); }
            if (state is Step.Missing || (state == Step.Failed && failures >= 3)) break;
            if (trialStories.Count > 0 && state == Step.Idle && StoriesWaiting == 0 && clock.Elapsed.TotalSeconds > 10) break;
            Thread.Sleep(mind != null ? 50 : 250);
        }
        if (args.Contains("remove"))
        {
            // The whole circle: what was fetched for the test leaves the drive again, the way the window does it.
            int index = Model;
            Remove(index);
            for (int k = 0; k < 80 && (Disk().Whole[index] || Disk().Bytes[index] > 0); k++) Thread.Sleep(250);
            Say($"{clock.Elapsed.TotalSeconds,6:0.0}s  model removed: {(!File.Exists(ModelPath(Models[index])) ? "yes" : "NO")}, state {State}, still on the drive {Size(Disk().Used)}");
        }
        Close();
        foreach (var (id, line) in trialStories)
            Say(Fetch(id) is { } end ? $"  {line.De}  |  {line.En}\n      + {end.Good.De}  |  {end.Good.En}\n      - {end.Bad.De}  |  {end.Bad.En}" : $"  {line.De}: NOT written");
        if (mind != null)
        {
            if (!Child) Say($"with swearing or violence: {told.Keys.Count(t => rough.IsMatch(t))} of {told.Count} different lines");
            Say($"lines of the lives: {told.Values.Sum()}, of them a repeat: {told.Values.Sum(n => n - 1)}{(told.Any(t => t.Value > 1) ? " (" + string.Join("; ", told.Where(t => t.Value > 1).Take(8).Select(t => $"{t.Value}× {t.Key}")) + ")" : "")}");
            foreach (var (life, (lines, cycle)) in perLife.OrderBy(p => p.Key)) Say($"  {life,-22} {lines,4} lines, last in cycle {cycle}");
        }
        if (Sketches)
        {
            var book = Sketchbook();
            Say($"sketchbook: {SketchStage().En} ({Hand() * 100:0} %), {SketchCount().Drawn} drawings of {book.Length} things, {thingOf.Count} lines have a thing");
            foreach (var (thing, versions) in book.OrderBy(p => p.Thing, StringComparer.Ordinal).Take(60))
                Say($"  {thing,-14} " + string.Join("  ", versions.Select(v => $"{v.Hand * 100:0}%{(v.Copied ? "c" : "")}:{string.Join("|", v.Paths.Select(p => string.Join(",", p)))}")));
            try { File.WriteAllText(Path.Combine(Home, "sketchbook.svg"), SketchSheet(), Encoding.UTF8); } catch { }
        }
        var (fresh, kept) = Stock();
        Say($"written {Written}, dropped {Dropped}, in stock {fresh}, kept {kept}, pace {Pace:0.0} words/s");
        if (args.Contains("gpu")) Say(Gpu ? $"graphics card: {(GpuLayers is { } l ? $"{l.On} of {l.Of} layers" : "no word from the engine about layers")}" : $"graphics card given up: {GpuTrouble?.En}");
        lock (engineLog) foreach (string line in engineLog.Where(x => x.Contains("vulkan", StringComparison.OrdinalIgnoreCase) || x.Contains("offload", StringComparison.OrdinalIgnoreCase))) Say("  engine: " + line);
        lock (gate)
        {
            foreach (var (group, pool) in pools)
                foreach (var line in pool.Fresh) Say($"  {group,-11} {line.Text.De}  |  {line.Text.En}");
            for (int good = 0; good < 2; good++)
                foreach (var p in echoPools[good].Fresh) Say($"  Echo{(good == 1 ? '+' : '-')}       „{p.Thought.De}“ → {p.Outcome.De}  |  “{p.Thought.En}” → {p.Outcome.En}");
            foreach (var (name, pool) in signalPools)
                foreach (var line in pool.Fresh.Concat(pool.Old)) Say($"  {name,-11} {line.De}  |  {line.En}");
            foreach (var (kind, pool) in pathPools)
                foreach (var p in pool.Fresh.Concat(pool.Old))
                {
                    var e = p.Endings[0];
                    Say($"  {kind,-5} path  {p.Name.De}: {string.Join(" · ", p.Stages.Select(s => s.De))} · [{e.Place.De}] {e.Stage.De}  |  {p.Name.En}: {string.Join(" · ", p.Stages.Select(s => s.En))} · [{e.Place.En}] {e.Stage.En}");
                    Say($"              lives {p.Settings[0]}, {p.Settings[1]}, {e.Setting} · mood {string.Join(" ", p.Mood.Select(m => m.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)))}");
                }
            foreach (string d in drops) Say("  dropped, " + d);
        }
        try { Directory.CreateDirectory(Home); File.WriteAllText(Path.Combine(Home, "selftest.txt"), report.ToString(), Encoding.UTF8); } catch { }
        return State == Step.Failed || Written == 0 ? 1 : 0;
    }
}
