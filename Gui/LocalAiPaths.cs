// Windows only. Besides single events, the local AI also writes whole life paths (who somebody is, one station
// for each phase of life, the evening of life) and the lines for falling asleep and waking up. They are checked
// like the events, and for what a small model gets plainly wrong: a word said twice, a dark life that is not dark.
// It need not be perfect: an odd idea may stay, that is part of the charm (Tobias). What passes is kept with the
// collection and comes up again.
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MindSim;

static partial class LocalAi
{
    /// <summary>The model also writes life paths and the lines for falling asleep and waking up.</summary>
    public static bool Paths { get; private set; } = true;
    public static bool SolePaths => Sole && Paths;

    static readonly Dictionary<string, Pool<Txt>> signalPools = new() { ["Sleep"] = new(), ["Wake"] = new() };
    static readonly Dictionary<PathKind, Pool<LifeCourse>> pathPools = new()
        { [PathKind.Light] = new(), [PathKind.Dark] = new(), [PathKind.Turn] = new() };
    const int PathBatch = 2, PathTarget = 2;

    // ---------------------------------------------------------------- Drawing (called by the lives, on the main thread)

    /// <summary>
    /// What a reality itself says when it falls asleep ("Sleep") or wakes up ("Wake"), written by the model, or
    /// null: then it says nothing (that it sleeps or wakes the system tells in any case, see Reality.Rest).
    /// Nobody waits for such a line and none is said twice in a day; below a share of 100 % only that share
    /// of the sleeps and wakings gets one.
    /// </summary>
    public static Txt? Signal(string name, Random random)
    {
        double share = Share;
        if (!Enabled || !Paths || share <= 0 || !signalPools.TryGetValue(name, out var pool)) return null;
        bool sole = SolePaths;
        lock (gate)
        {
            double clock = Clock();
            pool.Ask();
            if (pool.Fresh.Count > 0) return random.NextDouble() < share ? pool.Take(clock) : null;
            // Of the collected ones only one that was not heard for a long while comes again.
            return sole || random.NextDouble() < share ? pool.Again(clock, Memory) : null;
        }
    }

    /// <summary>
    /// A life path of the model for a new reality, or none: then the catalogue is asked. At a share of 100 % a new
    /// reality waits for its path ("Wait"), unless it may not ("mayWait" false: somebody asked for it by hand).
    /// </summary>
    public static (LifeCourse? Course, bool Wait) LifePath(PathKind kind, int catalogue, Random random, bool mayWait, Func<LifeCourse, double>? provided = null)
    {
        double share = Share;
        if (!Enabled || !Paths || share <= 0 || !pathPools.TryGetValue(kind, out var pool)) return (null, false);
        bool sole = SolePaths;
        lock (gate)
        {
            long now = Environment.TickCount64;
            double clock = Clock();
            pool.Ask();
            // Several could be lived: rather one for which enough events lie ready, but every one has its chance.
            if (sole && provided != null)
            {
                var could = pool.Fresh.Concat(pool.Old.Where(p => pool.Rested(p, clock, Memory))).ToArray();
                if (could.Length > 1)
                {
                    double[] weight = could.Select(p => .1 + Math.Pow(provided(p), 2)).ToArray();
                    double at = random.NextDouble() * weight.Sum();
                    int k = 0;
                    while (k < could.Length - 1 && (at -= weight[k]) > 0) k++;
                    return (pool.Take(could[k], clock), false);
                }
            }
            if (pool.Fresh.Count > 0) return (random.NextDouble() < share ? pool.Take(clock) : null, false);
            // A path that was lived before only comes again after a long while.
            if ((sole || random.NextDouble() < share) && pool.Again(clock, Memory) is { } old) return (old, false);
            if (sole && pool.RestUntil <= now)
            {
                pool.Want(now);
                if (mayWait) return (null, true);
            }
            return (null, false);
        }
    }

    // ---------------------------------------------------------------- Asking the model

    static readonly Dictionary<PathKind, (string What, string[] Themes)> pathKinds = new()
    {
        [PathKind.Light] = ("a BRIGHT life: an ordinary, likeable occupation or calling that is followed from the first sign in the cradle to old age",
            ("who follows a craft,who works with animals,who works with plants,who helps other people,who cares for the sick or the old,who makes music,who makes art,who explores or travels," +
             "who works with machines,who works with numbers,who cooks or bakes,who teaches,who builds houses or bridges,who works on the water,who works in a small shop,who works with wood or stone," +
             "who tells stories,who does sports,who repairs things,who works under the open sky").Split(',')),
        [PathKind.Dark] = ("a DARK life: it slides step by step into crime, addiction, the street or the abuse of power. Only the stations, sober, no details of violence",
            ("who slides into theft and ends in prison,who loses job and home and lives on the street,who falls into drinking,who falls into gambling,who cheats and deceives people for money," +
             "who gains power over others and abuses it,who joins a gang and lives from crime,who smuggles goods across borders,who forges papers and pictures,who takes bribes in an office," +
             "who lends money and presses people hard,who breaks into houses").Split(',')),
        [PathKind.Turn] = ("a life that TURNS: it starts dark and finds a good way, or starts bright and falls",
            ("who is in juvenile prison as a youth and becomes a helper for others as an adult,who grows up on the street and builds something of their own as an adult," +
             "who starts as a brilliant pupil and falls into fraud as an adult,who is addicted as a youth and gets clean as an adult,who is famous as a child and forgotten and in debt as an adult," +
             "who steals as a youth and becomes an honest craftsperson as an adult,who is a respected official as an adult and loses everything through gambling in old age," +
             "who lives withdrawn and bitter for decades and opens up in old age").Split(',')),
    };

    static readonly string[] pathFields = { "name_de", "name_en", "baby_de", "baby_en", "child_de", "child_en", "youth_de", "youth_en", "adult_de", "adult_en", "late_place_de", "late_place_en", "late_de", "late_en" };
    static readonly string[] settingFields = { "youth_setting", "adult_setting", "late_setting" };
    static readonly string[] settingWords = { "settled", "street", "criminal", "prison", "addiction", "power", "seclusion" };

    static string SettingWord(Setting s) => s is Setting.Alien or Setting.Belief ? "settled" : settingWords[(int)s];

    static LifeCourse[] PathCatalogue(PathKind kind) => LifeCourse.Catalogue(kind);

    static void WritePath(Job job, CancellationToken token)
    {
        var kind = Enum.Parse<PathKind>(job.Group);
        var (what, themes) = pathKinds[kind];
        // The same examples for a while, so that the engine need not read them again: see Steady.
        var examples = Steady("path " + kind, () => PathCatalogue(kind).OrderBy(_ => dice.Next()).Take(3).Select(p => (Path: p, End: p.Endings[dice.Next(p.Endings.Length)])).ToArray());
        string system =
            "You invent life paths for a calm simulation of many lives. A life path has a name (a word for the person: an occupation or a role, a noun without article) " +
            "and one very short station for each stage of life: baby, child, youth, adult, then the evening of life with a place (a phrase like 'in a mountain hut', 'on the farm') and what happens there. " +
            "Stations are 2 to 8 words, present tense, without a subject, and already hint at the path, even the baby one. No word appears twice in a station. " +
            "For youth, adult and the evening of life also say where the person lives then: settled (an ordinary home and work), street, criminal, prison, addiction, power (rules over others) or seclusion (withdrawn, alone). " +
            "Every text is given twice with the same meaning: _de in natural, correct German, _en in natural English. German name and stations must agree in gender (a woman: Bäckerin, 'ihre'; a man: Bäcker, 'seine'). " +
            "No religion, nothing supernatural, no names of people. Answer only with JSON.";
        string shown = Json(w =>
        {
            w.WriteStartObject(); w.WriteStartArray("paths");
            foreach (var (p, e) in examples)
            {
                w.WriteStartObject();
                w.WriteString("name_de", p.Name.De); w.WriteString("name_en", p.Name.En);
                string[] stages = { "baby", "child", "youth", "adult" };
                for (int k = 0; k < 4; k++) { w.WriteString(stages[k] + "_de", p.Stages[k].De); w.WriteString(stages[k] + "_en", p.Stages[k].En); }
                w.WriteString("late_place_de", e.Place.De); w.WriteString("late_place_en", e.Place.En);
                w.WriteString("late_de", e.Stage.De); w.WriteString("late_en", e.Stage.En);
                w.WriteString("youth_setting", SettingWord(p.Settings[0])); w.WriteString("adult_setting", SettingWord(p.Settings[1])); w.WriteString("late_setting", SettingWord(e.Setting));
                w.WriteEndObject();
            }
            w.WriteEndArray(); w.WriteEndObject();
        });
        var people = themes.OrderBy(_ => dice.Next()).Take(PathBatch).Select(t => (dice.Next(2) == 0 ? "a woman " : "a man ") + t);
        string more = $"Very good. Same kind. Write {PathBatch} more life paths: {string.Join("; then ", people)}. The name is the word for what this person is (for a dark life the dark role, like the examples).";
        string schema = Json(w =>
        {
            w.WriteStartObject(); w.WriteString("type", "object");
            w.WriteStartObject("properties"); w.WriteStartObject("paths");
            w.WriteString("type", "array"); w.WriteNumber("minItems", PathBatch); w.WriteNumber("maxItems", PathBatch);
            w.WriteStartObject("items"); w.WriteString("type", "object");
            w.WriteStartObject("properties");
            foreach (string f in pathFields) { w.WriteStartObject(f); w.WriteString("type", "string"); w.WriteNumber("maxLength", 80); w.WriteEndObject(); }
            foreach (string f in settingFields)
            {
                w.WriteStartObject(f); w.WriteString("type", "string");
                w.WriteStartArray("enum"); foreach (string s in settingWords) w.WriteStringValue(s); w.WriteEndArray();
                w.WriteEndObject();
            }
            w.WriteEndObject();
            w.WriteStartArray("required"); foreach (string f in pathFields.Concat(settingFields)) w.WriteStringValue(f); w.WriteEndArray();
            w.WriteBoolean("additionalProperties", false);
            w.WriteEndObject();
            w.WriteEndObject(); w.WriteEndObject();
            w.WriteStartArray("required"); w.WriteStringValue("paths"); w.WriteEndArray();
            w.WriteBoolean("additionalProperties", false);
            w.WriteEndObject();
        });
        string content = Converse(system, $"Kind: {what}. Write {examples.Length} life paths.", shown, more, schema, 360 * PathBatch, token);
        int kept = 0;
        try
        {
            using var paths = JsonDocument.Parse(content);
            foreach (var item in paths.RootElement.GetProperty("paths").EnumerateArray())
            {
                string[] texts = pathFields.Select(f => item.GetProperty(f).GetString() ?? "").ToArray();
                string[] settings = settingFields.Select(f => item.GetProperty(f).GetString() ?? "").ToArray();
                kept += AcceptPath(kind, texts, settings, null, true) ? 1 : 0;
            }
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            Drop(content.Length > 60 ? content[..60] : content, "no valid answer");
        }
        lock (gate) Rested(pathPools[kind], kept);
        if (kept > 0) WriteLibrary();
    }

    static void WriteSignal(Job job, CancellationToken token)
    {
        var catalogue = Stories.Catalogue[job.Group];
        var picks = Steady("signal " + job.Group, () => catalogue.OrderBy(_ => dice.Next()).Take(7).ToArray());
        bool sleep = job.Group == "Sleep";
        string system =
            "You write very short lines for a calm simulation of lives. Each line says in a quiet, slightly poetic way that " + (sleep ? "someone falls asleep" : "someone wakes up") + ". " +
            "It continues a sentence that starts with the name of the life, so it begins with a verb in the third person and has no subject, 3 to 9 words. " +
            "Every line must say clearly that the person " + (sleep ? "falls asleep" : "wakes up") + ", and each one uses a different picture and a different sentence pattern. " +
            "Every line is given twice with the same meaning: \"de\" in natural, grammatically correct German and \"en\" in natural English. " +
            "Never use I, we, you, he, she or names. No full stop at the end. No religion, nothing supernatural. Answer only with JSON.";
        string shown = Json(w =>
        {
            w.WriteStartObject(); w.WriteStartArray("lines");
            foreach (var p in picks) { w.WriteStartObject(); w.WriteString("de", p.Text.De); w.WriteString("en", p.Text.En); w.WriteEndObject(); }
            w.WriteEndArray(); w.WriteEndObject();
        });
        string content = Converse(system, $"Write {picks.Length} lines.", shown, $"Very good. Write {Batch} more lines, each with a different picture. One of them may have to do with {string.Join(", another with ", everyday.OrderBy(_ => dice.Next()).Take(3))}.", Schema("lines", "de", "en"), Batch * 60 + 40, token);
        int kept = 0;
        try
        {
            using var lines = JsonDocument.Parse(content);
            foreach (var item in lines.RootElement.GetProperty("lines").EnumerateArray())
                kept += AcceptSignal(job.Group, Small(Clean(item.GetProperty("de").GetString() ?? "")), Small(Clean(item.GetProperty("en").GetString() ?? "")), true) ? 1 : 0;
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            Drop(content.Length > 60 ? content[..60] : content, "no valid answer");
        }
        lock (gate) Rested(signalPools[job.Group], kept);
        if (kept > 0) WriteLibrary();
    }

    // ---------------------------------------------------------------- The filters

    /// <summary>A station or a line continues a sentence, so it begins with a small letter.</summary>
    static string Small(string s) => s.Length > 1 && char.IsUpper(s[0]) && char.IsLower(s[1]) ? char.ToLowerInvariant(s[0]) + s[1..] : s;

    // A line for falling asleep has to speak of sleep, one for waking up of waking, in both languages.
    static readonly Regex sleepDe = new(@"schlaf|schläf|schlummer|träum|traum|nickt|döst|augen|ruh|müd", Loose);
    static readonly Regex sleepEn = new(@"sleep|slumber|dream|nods|doze|eyes|rest|drows|drift", Loose);
    static readonly Regex wakeDe = new(@"wach|augen|blinzel|morgen|schlaf|tag\b|aufsteh|steht auf|räkel|streck", Loose);
    static readonly Regex wakeEn = new(@"wak|eyes|blink|morning|sleep|day\b|rises|gets up|stretch|stir", Loose);

    static bool AcceptSignal(string name, string de, string en, bool fresh, double shown = -1)
    {
        lock (gate)
        {
            ReadKnown();
            if (!signalPools.TryGetValue(name, out var pool)) return false;
            bool sleep = name == "Sleep";
            string? why = Refuse(de, en, false)
                ?? ((sleep ? sleepDe : wakeDe).IsMatch(de) && (sleep ? sleepEn : wakeEn).IsMatch(en) ? null : "not about " + (sleep ? "sleep" : "waking"))
                ?? (Twice(de) || Twice(en) ? "word twice" : null)
                ?? (Repeats(name, de, en) ? "repeats" : null);
            if (why != null) { if (fresh) Drop($"{de} | {en}", why); return false; }
            Remember(name, de, en);
            var line = new Txt(de, en) { Generated = true };
            if (fresh) { pool.Fresh.Enqueue(line); Noted(line); } else pool.Old.Add(line);
            if (shown >= 0) pool.Shown[line] = shown;
            while (pool.Old.Count + pool.Fresh.Count > Keep && pool.Old.Count > 0) { pool.Shown.Remove(pool.Old[0]); pool.Old.RemoveAt(0); }
            return true;
        }
    }

    // A name that tells of a turn ("from … to …") is written small, like those of the catalogue.
    static readonly Regex turnNameEn = new(@"^from .+ to .+$", Loose);
    static readonly Regex placeDe = new(@"^(in|im|auf|am|an|unter|bei|beim|über|vor|hinter|zwischen|neben|als)\b", RegexOptions.CultureInvariant);
    static readonly Regex placeEn = new(@"^(in|on|at|under|by|near|above|behind|between|beside|as)\b", RegexOptions.CultureInvariant);
    static readonly HashSet<string> pathNames = new();

    /// <summary>The same word twice in one short line ("lernt das Hämmern lernen"): the stem of a longer word comes up again.</summary>
    static bool Twice(string s)
    {
        var stems = s.ToLowerInvariant().Split(new[] { ' ', ',', '-', '–', '’' }, StringSplitOptions.RemoveEmptyEntries).Where(w => w.Length >= 5).Select(w => w[..4]).ToList();
        return stems.Count != stems.Distinct().Count();
    }

    /// <summary>
    /// Checks a life path and, if it may appear, puts it into its pool. "texts": name, the four stations, place and
    /// evening of life, each in German and English; "settings": where the person lives in youth, as an adult and in
    /// the evening of life. "mood": only when read from the file, otherwise it follows from kind and settings.
    /// </summary>
    static bool AcceptPath(PathKind kind, string[] texts, string[] settings, double[]? mood, bool fresh, double shown = -1)
    {
        lock (gate)
        {
            ReadKnown();
            if (!pathPools.TryGetValue(kind, out var pool) || texts.Length != pathFields.Length || settings.Length != 3) return false;
            if (pathNames.Count == 0)
                foreach (var k in pathPools.Keys)
                    foreach (var p in PathCatalogue(k)) { pathNames.Add(Plain(p.Name.De)); pathNames.Add(Plain(p.Name.En)); }
            string nameDe = Clean(texts[0]), nameEn = Clean(texts[1]);
            if (kind == PathKind.Turn && turnNameEn.IsMatch(nameEn)) { nameDe = Small(nameDe); nameEn = Small(nameEn); }
            var stations = new string[6][];   // baby, child, youth, adult, place, evening
            for (int k = 0; k < 6; k++) stations[k] = new[] { Small(Clean(texts[2 + 2 * k])), Small(Clean(texts[3 + 2 * k])) };
            var where = settings.Select(s => Array.IndexOf(settingWords, s)).ToArray();

            string? why = null;
            foreach (string n in new[] { nameDe, nameEn })
            {
                int words = n.Count(c => c == ' ') + 1;
                if (n.Length < 3 || n.Length > 40 || words > 6 || !allowed.IsMatch(n) || n.Contains('?') || n.Contains('!') || n.Contains(',')) why ??= "name";
                else if (never.IsMatch(n)) why ??= "word";
            }
            why ??= neverDe.IsMatch(nameDe) || neverEn.IsMatch(nameEn) ? "word" : null;
            why ??= pathNames.Contains(Plain(nameDe)) || pathNames.Contains(Plain(nameEn)) ? "repeats" : null;
            for (int k = 0; k < 6 && why == null; k++)
            {
                string de = stations[k][0], en = stations[k][1];
                why = Refuse(de, en, false) ?? (Twice(de) || Twice(en) ? "word twice" : null);
                if (why == null && k == 4 && !(placeDe.IsMatch(de) && placeEn.IsMatch(en) && de.Count(c => c == ' ') < 6)) why = "place";
                if (why == null && k != 4 && de.Count(c => c == ' ') > 8) why = "length";
            }
            why ??= where.Any(w => w < 0) ? "setting" : null;
            // A bright life stays at home (its evening may be withdrawn), a dark one leaves it, and a turn needs both sides.
            if (why == null && kind == PathKind.Light)
            {
                where[0] = where[1] = (int)Setting.Settled;
                if (where[2] != (int)Setting.Seclusion) where[2] = (int)Setting.Settled;
            }
            bool Dark(int w) => w is not ((int)Setting.Settled or (int)Setting.Seclusion);
            if (why == null && kind == PathKind.Dark && !Dark(where[0]) && !Dark(where[1])) why = "not dark";
            if (why == null && kind == PathKind.Turn && where.All(Dark)) why = "no turn";
            if (why == null && kind == PathKind.Turn && !where.Any(Dark)) why = "no turn";
            if (why != null)
            {
                if (fresh) Drop($"{nameDe}: {string.Join(" · ", stations.Select(s => s[0]))} | {nameEn}: {string.Join(" · ", stations.Select(s => s[1]))}", why);
                return false;
            }

            if (mood is not { Length: 5 })
            {
                // The basic colouring of each phase follows from where the life is lived.
                double Of(int w, bool dark) => w switch
                {
                    (int)Setting.Settled => dark ? -.2 : .4, (int)Setting.Seclusion => dark ? -.3 : .3, (int)Setting.Criminal => -.45,
                    (int)Setting.Power => -.5, (int)Setting.Street => -.55, _ => -.6,
                };
                bool dark = kind == PathKind.Dark;
                double youth = Of(where[0], dark), adult = Of(where[1], dark), late = Of(where[2], dark);
                double child = kind == PathKind.Light ? .3 : dark ? -.2 : youth * .5;
                mood = new[] { kind == PathKind.Light ? .15 : 0, child, youth, adult, late }
                    .Select(m => Math.Round(Math.Clamp(m + (dice.NextDouble() - .5) * .2, -1, 1), 1)).ToArray();
            }
            Txt T(string[] pair) => new(pair[0], pair[1]);
            var course = new LifeCourse(new Txt(nameDe, nameEn) { Generated = true }, kind, stations[..4].Select(T).ToArray(),
                new[] { new LifeEnding(T(stations[4]), T(stations[5]), (Setting)where[2]) }, mood, new[] { (Setting)where[0], (Setting)where[1] });
            pathNames.Add(Plain(nameDe)); pathNames.Add(Plain(nameEn));
            if (fresh) { pool.Fresh.Enqueue(course); Noted(Txt.Both(en => en ? $"Life path: {nameEn}" : $"Lebensweg: {nameDe}")); } else pool.Old.Add(course);
            if (shown >= 0) pool.Shown[course] = shown;
            while (pool.Old.Count + pool.Fresh.Count > Keep && pool.Old.Count > 0) { pool.Shown.Remove(pool.Old[0]); pool.Old.RemoveAt(0); }
            return true;
        }
    }

    // ---------------------------------------------------------------- Kept on this computer (part of the collection)

    static void ReadPaths(JsonElement root)
    {
        if (root.TryGetProperty("signals", out var signals))
            foreach (var group in signals.EnumerateObject())
                foreach (var row in group.Value.EnumerateArray())
                    if (row.GetArrayLength() >= 2) AcceptSignal(group.Name, Small(Clean(row[0].GetString() ?? "")), Small(Clean(row[1].GetString() ?? "")), false, ShownIn(row, 2));
        if (root.TryGetProperty("paths", out var paths))
            foreach (var group in paths.EnumerateObject())
                if (Enum.TryParse<PathKind>(group.Name, out var kind))
                    foreach (var p in group.Value.EnumerateArray())
                        AcceptPath(kind, p.GetProperty("texts").EnumerateArray().Select(x => x.GetString() ?? "").ToArray(),
                                   p.GetProperty("settings").EnumerateArray().Select(x => x.GetString() ?? "").ToArray(),
                                   p.GetProperty("mood").EnumerateArray().Select(x => x.GetDouble()).ToArray(), false,
                                   ShownAt(p.TryGetProperty("shown", out var at) && at.TryGetDouble(out double shown) ? shown : -1));
    }

    static void WritePaths(Utf8JsonWriter w)
    {
        w.WriteStartObject("signals");
        foreach (var (name, pool) in signalPools)
        {
            w.WriteStartArray(name);
            foreach (var line in pool.Old.Concat(pool.Fresh)) { w.WriteStartArray(); w.WriteStringValue(line.De); w.WriteStringValue(line.En); ShownOut(w, pool, line); w.WriteEndArray(); }
            w.WriteEndArray();
        }
        w.WriteEndObject();
        w.WriteStartObject("paths");
        foreach (var (kind, pool) in pathPools)
        {
            w.WriteStartArray(kind.ToString());
            foreach (var p in pool.Old.Concat(pool.Fresh))
            {
                var e = p.Endings[0];
                w.WriteStartObject();
                w.WriteStartArray("texts");
                foreach (var t in new[] { p.Name }.Concat(p.Stages).Append(e.Place).Append(e.Stage)) { w.WriteStringValue(t.De); w.WriteStringValue(t.En); }
                w.WriteEndArray();
                w.WriteStartArray("settings");
                foreach (var s in new[] { p.Settings[0], p.Settings[1], e.Setting }) w.WriteStringValue(SettingWord(s));
                w.WriteEndArray();
                w.WriteStartArray("mood"); foreach (double m in p.Mood) w.WriteNumberValue(m); w.WriteEndArray();
                if (pool.Shown.TryGetValue(p, out double at)) w.WriteNumber("shown", Math.Round(at));
                w.WriteEndObject();
            }
            w.WriteEndArray();
        }
        w.WriteEndObject();
    }
}
