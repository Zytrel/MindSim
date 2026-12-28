// Windows only. A collection of the local AI is like a saved game: besides the texts it keeps the world they
// belong to. This file writes that world down and reads it again: the realities that are running with everything
// they have lived so far, what the Mind has gathered, the lives in the Afterglow, and how far the Minds in the
// distance have practised. What a file cannot give back (a text that is no longer known, a story that was to be
// continued) is simply left out; a file that cannot be read at all means a new world.
using System.Text;
using System.Text.Json;

namespace MindSim;

/// <summary>
/// A page for writing a file down: the same memory is used every time. A book or a world of a megabyte that is
/// written every minute would otherwise ask for fresh memory of that size each time, and memory of that size is
/// only tidied up together with everything else the app holds, which makes the picture stand still for a moment.
/// What Json returns stays as it is until the next call: whoever writes it to a file beside the picture must be
/// done before (see Busy).
/// </summary>
sealed class Page
{
    readonly System.Buffers.ArrayBufferWriter<byte> buffer = new(1 << 16);
    /// <summary>The file that is being written from this page.</summary>
    public Task Writing = Task.CompletedTask;
    public bool Busy => !Writing.IsCompleted;

    public ReadOnlyMemory<byte> Json(Action<Utf8JsonWriter> write, bool indented = false)
    {
        buffer.ResetWrittenCount();
        using (var w = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = indented })) write(w);
        return buffer.WrittenMemory;
    }

    /// <summary>Writes the page to a file beside the picture: first under another name, so that a file is never half written.</summary>
    public void Keep(string file, ReadOnlyMemory<byte> data, Action? before = null)
    {
        Writing = Task.Run(() =>
        {
            try { before?.Invoke(); } catch { /* it says itself what it does then */ }
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                using (var stream = new FileStream(file + ".new", FileMode.Create, FileAccess.Write)) stream.Write(data.Span);
                File.Move(file + ".new", file, true);
            }
            catch { /* then the file of the last time stays */ }
        });
    }
}

static class Saved
{
    public const int Version = 1;

    /// <summary>What a life was given of the drawings of others (see Signs): only if there is something.</summary>
    /// <remarks>Also its manner of drawing, once echoes or an earlier life have shaped it (see Dialects.cs); for a life that is still under way also with whom it has exchanged echoes.</remarks>
    public static void Given(Utf8JsonWriter w, Signs signs, bool underWay = false)
    {
        if (signs.Given.Count > 0)
        {
            w.WriteStartObject("signs");
            foreach (var (thing, level) in signs.Given) w.WriteNumber(thing, level);
            w.WriteEndObject();
        }
        if (!signs.Shaped) return;
        w.WriteStartArray("manner");
        w.WriteNumberValue(Math.Round(signs.Soft, 3)); w.WriteNumberValue(Math.Round(signs.Slant, 3)); w.WriteNumberValue(Math.Round(signs.Sparse, 3));
        w.WriteEndArray();
        if (signs.Like != null) Text(w, "like", signs.Like);
        if (underWay && signs.Met.Count > 0)
        {
            w.WriteStartArray("met");
            foreach (var (life, times) in signs.Met.OrderBy(m => m.Key)) { w.WriteNumberValue(life); w.WriteNumberValue(times); }
            w.WriteEndArray();
        }
    }

    public static void Given(JsonElement e, Signs signs)
    {
        if (e.TryGetProperty("signs", out var given) && given.ValueKind == JsonValueKind.Object)
            foreach (var thing in given.EnumerateObject())
                if (thing.Value.TryGetDouble(out double level)) signs.Given[thing.Name] = Math.Clamp(level, 0, 1);
        if (!e.TryGetProperty("manner", out var manner) || manner.ValueKind != JsonValueKind.Array || manner.GetArrayLength() < 3) return;
        static double Trait(JsonElement n) => n.TryGetDouble(out double v) ? Math.Clamp(v, -1, 1) : 0;
        (signs.Soft, signs.Slant, signs.Sparse) = (Trait(manner[0]), Trait(manner[1]), Trait(manner[2]));
        signs.Shaped = true;
        if (e.TryGetProperty("like", out var like) && like.ValueKind == JsonValueKind.Array) signs.Like = Text(like);
        if (e.TryGetProperty("met", out var met) && met.ValueKind == JsonValueKind.Array)
            for (int k = 0; k + 1 < met.GetArrayLength(); k += 2)
                if (met[k].TryGetInt32(out int life) && met[k + 1].TryGetInt32(out int times)) signs.Met[life] = Math.Max(1, times);
    }

    public static void Text(Utf8JsonWriter w, string? name, Txt t)
    {
        if (name != null) w.WriteStartArray(name); else w.WriteStartArray();
        w.WriteStringValue(t.De);
        w.WriteStringValue(t.En);
        if (t.Motif != null || t.Generated || t.Early > 0)
        {
            if (t.Motif != null) w.WriteStringValue(t.Motif); else w.WriteNullValue();
            w.WriteBooleanValue(t.Generated);
            if (t.Early > 0) w.WriteNumberValue(t.Early);   // babble or first words (see Ages.cs)
            if (t is { Early: > 0, Whole: { } whole }) { w.WriteStringValue(whole.De); w.WriteStringValue(whole.En); }   // … and what they stand for
        }
        w.WriteEndArray();
    }

    public static Txt Text(JsonElement e)
    {
        var t = new Txt(e[0].GetString() ?? "", e[1].GetString() ?? "");
        if (e.GetArrayLength() > 3) t = t with { Motif = e[2].GetString(), Generated = e[3].GetBoolean() };
        if (e.GetArrayLength() > 4 && e[4].TryGetInt32(out int early)) t = t with { Early = early };
        if (e.GetArrayLength() > 6) t = t with { Whole = new Txt(e[5].GetString() ?? "", e[6].GetString() ?? "") };
        // The same line stands in thousands of lives: while a file is read, each text is kept once.
        return shared == null ? t : shared.GetOrAdd(t, t);
    }

    [ThreadStatic] static System.Collections.Concurrent.ConcurrentDictionary<Txt, Txt>? shared;

    /// <summary>
    /// While this is open (on this thread), texts that say the same are read as one and the same text. A file of
    /// thousands of lives, which tell of the same events again and again, takes a fraction of the memory that way.
    /// Several threads that read one file together share the texts of the first one ("with").
    /// </summary>
    public static SharedTexts Sharing(SharedTexts? with = null) => new(with);

    public sealed class SharedTexts : IDisposable
    {
        readonly System.Collections.Concurrent.ConcurrentDictionary<Txt, Txt>? before = shared;
        readonly System.Collections.Concurrent.ConcurrentDictionary<Txt, Txt> texts;
        public SharedTexts(SharedTexts? with) => shared = texts = with?.texts ?? shared ?? new();
        public void Dispose() => shared = before;
    }

    public static void Moments(Utf8JsonWriter w, string name, IReadOnlyList<Moment> moments)
    {
        w.WriteStartArray(name);
        foreach (var m in moments)
        {
            w.WriteStartArray();
            w.WriteNumberValue(m.Time);
            w.WriteNumberValue(Math.Round(m.Strength, 3));
            w.WriteBooleanValue(m.Good);
            w.WriteNumberValue(m.StoryStart);
            w.WriteNumberValue(m.Origin?.LifeId ?? 0);
            w.WriteNumberValue(m.Origin?.Cycle ?? 0);
            Text(w, null, m.Text);
            // What it has to do with a small decision (see Wings.cs); versions before 1.1.1 read past it.
            if (m.Wing is { } wing)
            {
                w.WriteStartArray();
                w.WriteStringValue(wing.Choice); w.WriteNumberValue(wing.Option); w.WriteBooleanValue(wing.ByHand); w.WriteBooleanValue(wing.After);
                w.WriteEndArray();
            }
            w.WriteEndArray();
        }
        w.WriteEndArray();
    }

    public static List<Moment> Moments(JsonElement e)
    {
        var list = new List<Moment>();
        foreach (var m in e.EnumerateArray())
            list.Add(new(m[0].GetInt32(), Text(m[6]), m[1].GetDouble(), m[2].GetBoolean(),
                         m[4].GetInt32() > 0 ? new EchoOrigin(m[4].GetInt32(), m[5].GetInt32()) : null, m[3].GetInt32())
                     { Wing = m.GetArrayLength() > 7 && m[7].ValueKind == JsonValueKind.Array && m[7].GetArrayLength() >= 4 && Wings.Of(m[7][0].GetString()) != null
                           ? new Wing(m[7][0].GetString()!, Math.Clamp(m[7][1].GetInt32(), 0, 1), m[7][2].GetBoolean(), m[7][3].GetBoolean()) : null });
        return list;
    }

    /// <summary>A life of the Afterglow, written down. Versions up to 1.1.0-Alpha1 do not know "nr" and leave it out.</summary>
    public static void Star(Utf8JsonWriter w, MemoryStar star)
    {
        w.WriteStartObject();
        var l = star.Life;
        Text(w, "name", l.Reality); Text(w, "path", l.LifePath); Text(w, "core", l.CoreExperience);
        w.WriteNumber("time", l.SubjectiveTime); w.WriteNumber("insight", l.Insight); w.WriteNumber("mindset", l.MindsetAtEnd);
        w.WriteNumber("good", l.GoodCount); w.WriteNumber("bad", l.BadCount);
        w.WriteNumber("hue", star.Hue); w.WriteNumber("peak", star.Peak); w.WriteBoolean("alien", star.Alien);
        w.WriteNumber("voice", star.Voice); w.WriteNumber("id", star.LifeId); w.WriteBoolean("this", star.IsThis);
        w.WriteNumber("nr", star.Number);
        if (star.Rarity != Rarity.None) w.WriteString("rare", Rare.Id(star.Rarity));
        Given(w, star.Signs);
        Moments(w, "moments", star.Events);
        w.WriteEndObject();
    }

    /// <summary>A life of the Afterglow as it was written down. Null: it has no moments. "Number": what it is if the file does not say.</summary>
    public static MemoryStar? Star(JsonElement s, long number = 0)
    {
        if (s.TryGetProperty("nr", out var nr)) number = nr.GetInt64();
        var moments = Moments(s.GetProperty("moments"));
        if (moments.Count == 0) return null;
        var result = new Result(Text(s.GetProperty("name")), Text(s.GetProperty("path")), s.GetProperty("time").GetInt32(), s.GetProperty("insight").GetDouble(),
                                s.GetProperty("mindset").GetDouble(), s.GetProperty("good").GetInt32(), s.GetProperty("bad").GetInt32(), Text(s.GetProperty("core")));
        var star = new MemoryStar(result, s.GetProperty("hue").GetSingle(), moments, Math.Clamp(s.GetProperty("peak").GetInt32(), 0, moments.Count - 1),
                                  s.GetProperty("alien").GetBoolean(), s.GetProperty("voice").GetInt32(), s.GetProperty("id").GetInt32(), s.GetProperty("this").GetBoolean())
            { Number = number, Rarity = s.TryGetProperty("rare", out var rare) && rare.ValueKind == JsonValueKind.String ? Rare.Of(rare.GetString())?.Rarity ?? Rarity.None : Rarity.None };
        Given(s, star.Signs);
        return star;
    }

    /// <summary>Every scene that can be found again by its text: the catalogue with its continuations, and the open collection.</summary>
    public static Dictionary<string, Stories.Scene> Scenes()
    {
        var all = new Dictionary<string, Stories.Scene>();
        foreach (var group in Stories.Catalogue.Values)
            foreach (var first in group)
                for (var scene = first; scene != null; scene = scene.Later) all.TryAdd(scene.Text.De, scene);
        foreach (var scene in LocalAi.Scenes()) all.TryAdd(scene.Text.De, scene);
        return all;
    }
}

partial class Reality
{
    /// <summary>How the view shows this reality (its orbit, the trail of its mindset): kept with the world, nothing the model reads.</summary>
    public float[]? Look;

    internal void Write(Utf8JsonWriter w, double clock, double account)
    {
        w.WriteStartObject();
        Saved.Text(w, "name", Name);
        w.WriteNumber("id", LifeId); w.WriteNumber("voice", Voice);
        w.WriteBoolean("this", IsThis);
        w.WriteNumber("clock", clock); w.WriteNumber("account", account);
        var p = Physics;
        w.WriteStartArray("physics");
        foreach (double v in new[] { p.Gravity, p.LightSpeed, p.Elasticity, p.Noise, p.MindsetCoupling, p.EventDensity, p.Lifespan, p.Hue }) w.WriteNumberValue(v);
        w.WriteEndArray();
        if (!IsThis)
        {
            w.WriteStartObject("course");
            Saved.Text(w, "name", Course.Name);
            w.WriteNumber("kind", (int)Course.Kind);
            w.WriteStartArray("stages"); foreach (var s in Course.Stages) Saved.Text(w, null, s); w.WriteEndArray();
            w.WriteStartArray("endings");
            foreach (var e in Course.Endings)
            {
                w.WriteStartArray(); Saved.Text(w, null, e.Place); Saved.Text(w, null, e.Stage); w.WriteNumberValue((int)e.Setting); w.WriteEndArray();
            }
            w.WriteEndArray();
            w.WriteStartArray("mood"); foreach (double m in Course.Mood) w.WriteNumberValue(m); w.WriteEndArray();
            w.WriteStartArray("settings"); foreach (var s in Course.Settings) w.WriteNumberValue((int)s); w.WriteEndArray();
            w.WriteEndObject();
        }
        w.WriteNumber("ending", Ending); w.WriteNumber("phase", Phase); w.WriteNumber("state", (int)State);
        w.WriteNumber("mindset", Mindset); w.WriteNumber("time", SubjectiveTime); w.WriteNumber("insight", Insight);
        if (IsThis) w.WriteNumber("attitude", Attitude);
        w.WriteNumber("good", GoodCount); w.WriteNumber("bad", BadCount); w.WriteNumber("points", Points);
        if (Freed) w.WriteBoolean("freed", true);
        WriteRare(w);
        WriteWing(w);
        WriteHanded(w);
        if (Open is { } story)
        {
            w.WriteStartObject("open");
            Saved.Text(w, "line", story.Line); w.WriteString("group", story.Group);
            w.WriteNumber("since", story.Since); w.WriteNumber("due", story.Due); w.WriteNumber("start", story.Start);
            if (story.Good != null && story.Bad != null) { Saved.Text(w, "good", story.Good); Saved.Text(w, "bad", story.Bad); }
            w.WriteEndObject();
        }
        if (StoriesClosed > 0) w.WriteNumber("closed", StoriesClosed);
        Saved.Given(w, Signs, true);
        w.WriteNumber("fixation", Fixation); w.WriteNumber("night", NightMode); w.WriteNumber("peak", Peak);
        w.WriteNumber("strongest", strongest);
        Saved.Text(w, "core", coreExperience);
        w.WriteStartArray("sleep");
        foreach (double v in new[] { sleepRest, awakeSinceSleep, feedbackRest, goodSinceSleep, badSinceSleep, insightSinceSleep }) w.WriteNumberValue(v);
        w.WriteEndArray();
        if (LastFeedback is { } f)
        {
            w.WriteStartArray("feedback"); w.WriteNumberValue(f.GoodCount); w.WriteNumberValue(f.BadCount); w.WriteNumberValue(f.Insight); w.WriteEndArray();
        }
        if (Premonition is { } v2)
        {
            w.WriteStartObject("premonition");
            Saved.Text(w, "thought", v2.Thought); Saved.Text(w, "outcome", v2.Outcome);
            w.WriteBoolean("good", v2.Good);
            w.WriteNumber("life", v2.Origin?.LifeId ?? 0); w.WriteNumber("cycle", v2.Origin?.Cycle ?? 0);
            if (v2.Due > 0) { w.WriteNumber("due", v2.Due); w.WriteNumber("since", v2.Since); }
            w.WriteEndObject();
        }
        w.WriteBoolean("midCycle", midCycle); w.WriteNumber("todo", todo);
        if (owed is { } o)
        {
            w.WriteStartArray("owed"); w.WriteBooleanValue(o.Good); w.WriteNumberValue(o.Strength); w.WriteStringValue(o.Group); w.WriteEndArray();
        }
        if (sequel is { } next)
        {
            w.WriteStartArray("sequel"); w.WriteStringValue(next.Scene.Text.De); w.WriteNumberValue(next.Due); w.WriteNumberValue(next.Start); w.WriteEndArray();
        }
        Saved.Moments(w, "moments", Moments);
        w.WriteStartArray("history");
        foreach (var e in History)
        {
            w.WriteStartArray(); w.WriteNumberValue(e.Section); w.WriteNumberValue((int)e.Kind); Saved.Text(w, null, e.Text); w.WriteEndArray();
        }
        w.WriteEndArray();
        if (Look != null)
        {
            w.WriteStartArray("look"); foreach (float v in Look) w.WriteNumberValue(MathF.Round(v, 4)); w.WriteEndArray();
        }
        w.WriteEndObject();
    }

    internal static Reality Read(JsonElement e, Action<Entry> report, Stories stories, Dictionary<string, Stories.Scene> scenes, out double clock, out double account)
    {
        var ph = e.GetProperty("physics");
        var physics = new Physics(ph[0].GetDouble(), ph[1].GetDouble(), ph[2].GetDouble(), ph[3].GetDouble(), ph[4].GetDouble(), ph[5].GetDouble(), ph[6].GetInt32(), ph[7].GetSingle());
        bool isThis = e.GetProperty("this").GetBoolean();
        var course = LifeCourse.You;
        if (!isThis)
        {
            var c = e.GetProperty("course");
            course = new LifeCourse(Saved.Text(c.GetProperty("name")), (PathKind)c.GetProperty("kind").GetInt32(),
                c.GetProperty("stages").EnumerateArray().Select(Saved.Text).ToArray(),
                c.GetProperty("endings").EnumerateArray().Select(x => new LifeEnding(Saved.Text(x[0]), Saved.Text(x[1]), (Setting)x[2].GetInt32())).ToArray(),
                c.GetProperty("mood").EnumerateArray().Select(x => x.GetDouble()).ToArray(),
                c.GetProperty("settings").EnumerateArray().Select(x => (Setting)x.GetInt32()).ToArray());
            if (course.Stages.Length != 4 || course.Mood.Length != 5 || course.Settings.Length != 2 || course.Endings.Length == 0)
                throw new InvalidDataException("life path");
        }
        int ending = Math.Clamp(e.GetProperty("ending").GetInt32(), 0, course.Endings.Length - 1);
        var life = new Reality(Saved.Text(e.GetProperty("name")), physics, course, e.GetProperty("mindset").GetDouble(), isThis, report, stories, ending)
        {
            LifeId = e.GetProperty("id").GetInt32(),
            Voice = e.GetProperty("voice").GetInt32(),
        };
        clock = e.GetProperty("clock").GetDouble(); account = e.GetProperty("account").GetDouble();
        life.Phase = Math.Clamp(e.GetProperty("phase").GetInt32(), 0, 4);
        life.State = (State)e.GetProperty("state").GetInt32();
        if (life.State is State.Completed or State.Aborted) throw new InvalidDataException("state");
        life.SubjectiveTime = e.GetProperty("time").GetInt32();
        life.Insight = e.GetProperty("insight").GetDouble();
        life.GoodCount = e.GetProperty("good").GetInt32(); life.BadCount = e.GetProperty("bad").GetInt32();
        // A world kept by an earlier version did not count the points yet: about what such a life would have by now.
        life.Points = Math.Clamp(e.TryGetProperty("points", out var points) ? points.GetInt32() : 2 + life.GoodCount / 4, 1, MaxPoints);
        life.Freed = e.TryGetProperty("freed", out var freed) && freed.ValueKind == JsonValueKind.True;
        life.ReadRare(e);
        // The attitude you set; a world saved before it existed takes the mindset of that moment for it.
        if (e.TryGetProperty("attitude", out var attitude) && attitude.ValueKind == JsonValueKind.Number) life.Attitude = Math.Clamp(attitude.GetDouble(), -1, 1);
        if (e.TryGetProperty("open", out var open) && open.ValueKind == JsonValueKind.Object)
            life.Open = new OpenStory
            {
                Line = Saved.Text(open.GetProperty("line")), Group = open.GetProperty("group").GetString() ?? "",
                Since = open.GetProperty("since").GetInt32(), Due = open.GetProperty("due").GetInt32(), Start = open.GetProperty("start").GetInt32(),
                Good = open.TryGetProperty("good", out var og) ? Saved.Text(og) : null, Bad = open.TryGetProperty("bad", out var ob) ? Saved.Text(ob) : null,
            };
        life.StoriesClosed = e.TryGetProperty("closed", out var closed) ? closed.GetInt32() : 0;
        Saved.Given(e, life.Signs);
        life.Fixation = e.GetProperty("fixation").GetDouble(); life.NightMode = e.GetProperty("night").GetInt32();
        life.strongest = e.GetProperty("strongest").GetDouble();
        life.coreExperience = Saved.Text(e.GetProperty("core"));
        var s = e.GetProperty("sleep");
        life.sleepRest = s[0].GetInt32(); life.awakeSinceSleep = s[1].GetInt32(); life.feedbackRest = s[2].GetInt32();
        life.goodSinceSleep = s[3].GetInt32(); life.badSinceSleep = s[4].GetInt32(); life.insightSinceSleep = s[5].GetDouble();
        if (e.TryGetProperty("feedback", out var f)) life.LastFeedback = new Feedback(life, f[0].GetInt32(), f[1].GetInt32(), f[2].GetDouble());
        if (e.TryGetProperty("premonition", out var p))
            life.Premonition = new(Saved.Text(p.GetProperty("thought")), Saved.Text(p.GetProperty("outcome")), p.GetProperty("good").GetBoolean(),
                p.GetProperty("life").GetInt32() > 0 ? new EchoOrigin(p.GetProperty("life").GetInt32(), p.GetProperty("cycle").GetInt32()) : null)
                { Due = p.TryGetProperty("due", out var due) ? due.GetInt32() : 0, Since = p.TryGetProperty("since", out var since) ? since.GetInt32() : 0 };
        life.midCycle = e.GetProperty("midCycle").GetBoolean(); life.todo = e.GetProperty("todo").GetInt32();
        if (e.TryGetProperty("owed", out var o) && o[2].GetString() is { } group && Stories.Catalogue.ContainsKey(group + "+"))
            life.owed = (o[0].GetBoolean(), o[1].GetDouble(), group);
        life.Moments.AddRange(Saved.Moments(e.GetProperty("moments")));
        life.Peak = Math.Clamp(e.GetProperty("peak").GetInt32(), 0, Math.Max(0, life.Moments.Count - 1));
        life.ReadWing(e);
        life.ReadHanded(e, scenes);
        // What this life has lived through already, so nothing happens to it twice.
        foreach (var m in life.Moments)
            if (scenes.TryGetValue(m.Text.De, out var known)) life.seen.Add(known);
        if (e.TryGetProperty("sequel", out var q) && scenes.TryGetValue(q[0].GetString() ?? "", out var later))
            life.sequel = (later, q[1].GetInt32(), Math.Clamp(q[2].GetInt32(), 0, Math.Max(0, life.Moments.Count - 1)));
        foreach (var h in e.GetProperty("history").EnumerateArray())
            life.History.Add(new Entry(life, h[0].GetInt32(), (Kind)h[1].GetInt32(), Saved.Text(h[2])));
        if (e.TryGetProperty("look", out var look)) life.Look = look.EnumerateArray().Select(x => x.GetSingle()).ToArray();
        return life;
    }
}

partial class Mind
{
    public void Write(Utf8JsonWriter w)
    {
        w.WriteStartObject();
        w.WriteNumber("number", number); w.WriteNumber("voice", nextVoice); w.WriteNumber("life", nextLifeId);
        w.WriteNumber("next", NewRealityIn);
        w.WriteNumber("completed", CompletedCount); w.WriteNumber("feedback", FeedbackCount); w.WriteNumber("aborts", Aborts);
        w.WriteNumber("insight", TotalInsight);
        w.WriteNumber("sky", Mark);
        w.WriteStartArray("active");
        foreach (var i in Active) i.Write(w, clock[i], account[i]);
        w.WriteEndArray();
        // The latest lives only: versions up to 1.1.0-Alpha1 have a sky of 24 stars and read no more than this list.
        // Every life of the Afterglow is kept once, in a file of its own beside the world (see LivesFile).
        w.WriteStartArray("archive");
        foreach (var star in Archive.Take(LivesFile.Latest)) Saved.Star(w, star);
        w.WriteEndArray();
        // The log, as far as it tells of lives that are still running.
        w.WriteStartArray("log");
        foreach (var e in Log.Skip(Math.Max(0, Log.Count - 60)))
        {
            if (!Active.Contains(e.Source)) continue;
            w.WriteStartArray(); w.WriteNumberValue(e.Source.LifeId); w.WriteNumberValue(e.Section); w.WriteNumberValue((int)e.Kind); Saved.Text(w, null, e.Text); w.WriteEndArray();
        }
        w.WriteEndArray();
        w.WriteEndObject();
    }

    /// <summary>The Mind as it was written down: awake, with its realities in the middle of their lives.</summary>
    public static Mind Read(JsonElement e, int seed)
    {
        using var texts = Saved.Sharing();
        var mind = new Mind(seed) { Awake = true };
        mind.number = e.GetProperty("number").GetInt32(); mind.nextVoice = e.GetProperty("voice").GetInt32(); mind.nextLifeId = e.GetProperty("life").GetInt32();
        mind.NewRealityIn = e.GetProperty("next").GetDouble();
        mind.CompletedCount = e.GetProperty("completed").GetInt64(); mind.FeedbackCount = e.GetProperty("feedback").GetInt32(); mind.Aborts = e.GetProperty("aborts").GetInt32();
        mind.TotalInsight = e.GetProperty("insight").GetDouble();
        mind.Mark = e.TryGetProperty("sky", out var sky) ? sky.GetInt64() : 0;   // 0: kept by a version that knew no file of lives
        var scenes = Saved.Scenes();
        foreach (var a in e.GetProperty("active").EnumerateArray())
        {
            var life = Reality.Read(a, mind.AddToLog, mind.stories, scenes, out double clock, out double account);
            mind.Active.Add(life);
            mind.clock[life] = Math.Clamp(clock, .3, 2); mind.account[life] = Math.Clamp(account, -1.2, 2);   // (below 0: it has just woken up)
            life.JustWoke = account < 0;
        }
        if (mind.Active.Count(i => i.IsThis) != 1) throw new InvalidDataException("this reality");
        // "older": the build of 2026-12-22 wrote the stars beyond the 24th there, before every life got a file of its own.
        var stars = e.GetProperty("archive").EnumerateArray().AsEnumerable();
        if (e.TryGetProperty("older", out var older)) stars = stars.Concat(older.EnumerateArray());
        int place = 0;
        foreach (var s in stars)
            // A world kept before lives were numbered: the newest star is the life that finished last, and so on back.
            // Where a life left no star the numbers come out too high, so nothing becomes a childhood memory by mistake.
            if (Saved.Star(s, Math.Max(0, mind.CompletedCount - place++)) is { } star) mind.Archive.Add(star);
        mind.FindEarlier();
        foreach (var l in e.GetProperty("log").EnumerateArray())
            if (mind.Active.FirstOrDefault(i => i.LifeId == l[0].GetInt32()) is { } source)
                mind.Log.Add(new Entry(source, l[1].GetInt32(), (Kind)l[2].GetInt32(), Saved.Text(l[3])));
        return mind;
    }
}

/// <summary>
/// Every life of the Afterglow, written once: a file of lines beside the world of a collection, one life a line. The
/// world itself is written again every two minutes, so it holds only the latest lives; this file only grows.
/// </summary>
static class LivesFile
{
    /// <summary>So many of the latest lives stand in the world file as well (what older versions can show).</summary>
    public const int Latest = 24;

    /// <summary>The first line of the file names the world whose lives these are (Mind.Mark).</summary>
    static byte[] Head(long mark) => Encoding.UTF8.GetBytes($"{{\"sky\":{mark}}}\n");

    public static byte[] Lines(IEnumerable<MemoryStar> stars)
    {
        using var stream = new MemoryStream();
        foreach (var star in stars)
        {
            using (var w = new Utf8JsonWriter(stream)) Saved.Star(w, star);
            stream.WriteByte((byte)'\n');
        }
        return stream.ToArray();
    }

    /// <summary>
    /// The lives of the file and the mark of their world (0: none). "Sound": every line could be read (a line cut off
    /// by a power failure cannot).
    /// </summary>
    public static List<MemoryStar> Read(string path, out bool sound, out long mark)
    {
        var stars = new List<MemoryStar>();
        sound = true;
        mark = 0;
        if (!File.Exists(path)) return stars;
        // The file is read piece by piece (it only grows, and a world that has run for months has a large one), and
        // the lines of a piece are read on all cores at once. A line that reaches into the next piece waits for it.
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16, FileOptions.SequentialScan);
        byte[] piece = new byte[(int)Math.Min(Piece, Math.Max(1 << 16, file.Length + 1))];
        int held = 0;
        var lines = new List<(int Start, int Length)>();
        using var texts = Saved.Sharing();
        while (true)
        {
            int read = file.Read(piece, held, piece.Length - held);
            bool last = read == 0;
            int filled = held + read, start = 0;
            lines.Clear();
            while (start < filled)
            {
                int length = piece.AsSpan(start, filled - start).IndexOf((byte)'\n');
                if (length < 0) { if (!last) break; length = filled - start; }   // the end of the file may lack its line break
                if (length > 0) lines.Add((start, length));
                start += length + 1;
            }
            start = Math.Min(start, filled);
            var found = new MemoryStar?[lines.Count];
            long seen = 0;
            int broken = 0;
            Parallel.For(0, lines.Count, () => Saved.Sharing(texts), (i, _, sharing) =>
            {
                try
                {
                    using var doc = JsonDocument.Parse(piece.AsMemory(lines[i].Start, lines[i].Length));
                    if (doc.RootElement.TryGetProperty("sky", out var sky)) Interlocked.Exchange(ref seen, sky.GetInt64());
                    else found[i] = Saved.Star(doc.RootElement);
                }
                catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or IndexOutOfRangeException) { Interlocked.Exchange(ref broken, 1); }
                return sharing;
            }, sharing => sharing.Dispose());
            if (seen != 0) mark = seen;
            if (broken != 0) sound = false;
            foreach (var star in found) if (star != null) stars.Add(star);
            if (last) break;
            held = filled - start;
            // A single line longer than a piece: the piece grows (a life is a few thousand bytes, so this hardly ever happens).
            if (start == 0 && held == piece.Length) Array.Resize(ref piece, piece.Length * 2);
            else piece.AsSpan(start, held).CopyTo(piece);
        }
        return stars;
    }

    const int Piece = 1 << 24;

    public static void Append(string path, long mark, byte[] lines)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var file = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read);
        if (file.Length == 0) file.Write(Head(mark));
        file.Write(lines);
    }

    /// <summary>Writes the file anew. "Aside": lives of another world lie there, they are moved aside first (one such file is kept).</summary>
    public static void Replace(string path, long mark, byte[] lines, bool aside)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (aside && File.Exists(path)) File.Move(path, Aside(path), true);
        if (lines.Length == 0) { File.Delete(path); return; }
        using (var file = new FileStream(path + ".new", FileMode.Create, FileAccess.Write))
        {
            file.Write(Head(mark));
            file.Write(lines);
        }
        File.Move(path + ".new", path, true);
    }

    public static string Aside(string path) => Path.ChangeExtension(path, ".old.jsonl");
}

partial class Community
{
    public void Write(Utf8JsonWriter w)
    {
        w.WriteStartObject();
        w.WriteNumber("next", nextAttempt);
        w.WriteStartArray("minds");
        foreach (var b in Balls)
        {
            w.WriteStartArray();
            w.WriteNumberValue(b.Hue); w.WriteBooleanValue(b.Present); w.WriteNumberValue(b.Skill);
            w.WriteNumberValue(b.Attempts); w.WriteNumberValue(b.Hit); w.WriteNumberValue(b.Received);
            w.WriteEndArray();
        }
        w.WriteEndArray();
        w.WriteStartArray("history");
        foreach (var s in History)
        {
            w.WriteStartArray();
            w.WriteNumberValue(Balls.IndexOf(s.Sender)); w.WriteNumberValue(Balls.IndexOf(s.Target)); w.WriteBooleanValue(s.Hit); w.WriteNumberValue(s.Strength);
            w.WriteEndArray();
        }
        w.WriteEndArray();
        w.WriteEndObject();
    }

    /// <summary>The Minds as they were written down. Their number is fixed, so a file with another number is not taken.</summary>
    public static Community Read(JsonElement e, Random r, int others)
    {
        var community = new Community(r, others);
        var minds = e.GetProperty("minds");
        if (minds.GetArrayLength() != community.Balls.Count) throw new InvalidDataException("minds");
        for (int i = 0; i < community.Balls.Count; i++)
        {
            var b = minds[i];
            var old = community.Balls[i];
            community.Balls[i] = new LightBall
            {
                Name = old.Name, IsYou = old.IsYou, Hue = b[0].GetSingle(), Present = b[1].GetBoolean(), Skill = Math.Clamp(b[2].GetDouble(), 0, 1),
                Attempts = b[3].GetInt32(), Hit = b[4].GetInt32(), Received = b[5].GetInt32(),
            };
        }
        community.nextAttempt = e.GetProperty("next").GetDouble();
        foreach (var s in e.GetProperty("history").EnumerateArray())
        {
            int from = s[0].GetInt32(), to = s[1].GetInt32();
            if (from >= 0 && to >= 0 && from < community.Balls.Count && to < community.Balls.Count)
                community.History.Add(new Interaction(community.Balls[from], community.Balls[to], s[2].GetBoolean(), s[3].GetDouble()));
        }
        return community;
    }
}
