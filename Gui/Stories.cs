using System.Text.Json;

namespace MindSim;

// Shared with web/js/stories.js. The catalogue is immutable. Only the order belongs to a Mind.
sealed partial class Stories
{
    internal sealed record Scene(Txt Text, Scene? Later);
    static readonly Dictionary<string,Scene[]> scenes = new();
    public static readonly Premonition[] Echoes;
    // Windows only: the local AI (LocalAi.cs) reads the catalogue as its example of the style.
    internal static IReadOnlyDictionary<string,Scene[]> Catalogue => scenes;
    static readonly string[] phases = { "Baby", "Child", "Youth", "Adult", "Later" };

    static Stories()
    {
        using var stream = typeof(Stories).Assembly.GetManifestResourceStream("stories.json")!;
        using var data = JsonDocument.Parse(stream);
        var echoes = new List<Premonition>();
        foreach (var group in data.RootElement.EnumerateObject())
        {
            // Rows: motif, German, English. Further triples continue the same story.
            // Alien captions use the same encoded script in both languages.
            var entries = new List<Scene>();
            foreach (var row in group.Value.EnumerateArray())
            {
                string Field(int n) => row[n].GetString()!;
                Txt Caption(int start, int motif) => (group.Name.StartsWith("Alien", StringComparison.Ordinal)
                    ? Cryptic.Txt(Field(start)) : new Txt(Field(start), Field(start+1))) with { Motif = Field(motif) };
                if (group.Name.StartsWith("Echo", StringComparison.Ordinal))
                    echoes.Add(new(new(Field(1),Field(2)), Caption(3,0), group.Name.EndsWith('+')));
                else
                {
                    Scene? later=null;
                    for (int i=row.GetArrayLength()-3; i>=3; i-=3)
                        later=new Scene(Caption(i+1,i),later);
                    entries.Add(new(Caption(1,0),later));
                }
            }
            if (entries.Count>0) scenes.Add(group.Name,entries.ToArray());
        }
        Echoes = echoes.ToArray();
    }

    // Shuffle once per Mind. On later draws favour the oldest fifth of the queue.
    // If this life knows that scene already, look a little farther without a retry loop.
    sealed class Order(int length)
    {
        readonly int[] queue = Enumerable.Range(0,length).ToArray();
        int fresh = length;
        public int Take<T>(T[] pool, Random random, HashSet<T>? seen)
        {
            int length = queue.Length;
            int index = random.Next(fresh>0 ? fresh : Math.Max(1,length/5));
            if (seen != null && seen.Contains(pool[queue[index]]))
            {
                for (int i=0; i<length/2; i++)
                    if (!seen.Contains(pool[queue[i]])) { index=i; break; }
            }
            int value = queue[index];
            Array.Copy(queue,index+1,queue,index,length-index-1);
            queue[^1] = value;
            if (fresh>0) fresh--;
            return value;
        }

        /// <summary>The entry that has waited longest among those that fit (and that this life does not know), or −1.</summary>
        public int TakeWhere<T>(T[] pool, Func<T,bool> fits, HashSet<T>? seen)
        {
            for (int index=0; index<queue.Length; index++)
            {
                int value = queue[index];
                if (!fits(pool[value]) || (seen != null && seen.Contains(pool[value]))) continue;
                Array.Copy(queue,index+1,queue,index,queue.Length-index-1);
                queue[^1] = value;
                if (index<fresh) fresh--;
                return value;
            }
            return -1;
        }
    }

    /// <summary>
    /// The wish the Mind carries (see Wishes.cs), or null. While there is one, good events and life paths that fit
    /// it come a little more often. Without a wish nothing changes, not even the order of the random numbers.
    /// </summary>
    public Wish? Wish;

    /// <summary>
    /// Asked when a child lives through a good moment (see Heirlooms.cs): a memory the Mind passes on comes up in it
    /// in place of what would have happened, or null. It draws no random numbers.
    /// </summary>
    public Func<Reality, Txt?>? Gift;

    /// <summary>Of a pool, the entry that fits and has waited longest. Null if none fits.</summary>
    public T? DrawWhere<T>(T[] pool, Func<T,bool> fits, HashSet<T>? seen = null) where T : class
    {
        if (!orders.TryGetValue(pool,out var order))
            orders[pool] = order = new Order(pool.Length);
        return order.TakeWhere(pool,fits,seen) is >= 0 and int index ? pool[index] : null;
    }

    readonly Dictionary<Array,Order> orders = new();

    public T Draw<T>(T[] pool, Random random, HashSet<T>? seen = null)
    {
        if (!orders.TryGetValue(pool,out var order))
            orders[pool] = order = new Order(pool.Length);
        return pool[order.Take(pool,random,seen)];
    }

    public Txt Signal(string name, Random random) => Draw(scenes[name],random).Text;

    /// <summary>The kind of event a life gets next: from its surroundings, its phase of life or plain everyday life.</summary>
    public string Group(Setting setting, int phase, Random random) => setting != Setting.Settled ? setting.ToString()
        // What happens fits the age: a baby, a child and a young person live through the things of their own years.
        // The everyday life of grown-ups (the way to work, neighbours, bills) only begins with adulthood.
        : phase<0 || (phase>0 && random.NextDouble()>=.55 && phase>=3) ? "Everyday" : phases[phase];

    /// <summary>The same as shares: how often each kind of event comes in these surroundings and this phase (see Group).</summary>
    internal static (string Group, double Part)[] Groups(Setting setting, int phase) =>
        setting != Setting.Settled ? new[] { (setting.ToString(), 1.0) }
        : phase<0 ? new[] { ("Everyday", 1.0) }
        : phase>=3 ? new[] { (phases[phase], .55), ("Everyday", .45) } : new[] { (phases[phase], 1.0) };

    /// <summary>
    /// An event of the given kind. Null only in the Windows version, with the local AI at a share of 100 %:
    /// the model has not written the text yet, and the life waits for it ("again" asks once more for the same event).
    /// </summary>
    public Scene? Event(Setting setting, int phase, string group, bool good, Random random, HashSet<Scene> seen, bool again = false)
    {
        string sign = good ? "+" : "-";
        // Windows only: the local AI contributes lines of its own (see LocalAi.cs).
        // While it is off, nothing here changes, not even the order of the random numbers.
        var (written,wait) = LocalAi.Event(group+sign,scenes[group+sign].Length,random,seen,again);
        if (written != null)
        {
            seen.Add(written);
            return written;
        }
        if (wait) return null;
        var scene = Draw(scenes[group+sign],random,seen);
        // Keep specialist settings coherent. A quiet sensory moment can happen
        // anywhere, but infants and alien lives always stay in their own pools.
        if (phase!=0 && setting!=Setting.Alien && seen.Contains(scene))
            scene = Draw(scenes["Quiet"+sign],random,seen);
        // The wish tilts the chances: now and then a good event that fits it comes in place of the one drawn.
        if (good && Wish is { } wish && setting!=Setting.Alien && !wish.Fits(scene.Text) && random.NextDouble()<Wishes.Lean
            && DrawWhere(scenes[group+sign], s => wish.Fits(s.Text), seen) is { } wished)
            scene = wished;
        seen.Add(scene);
        return scene;
    }
}
