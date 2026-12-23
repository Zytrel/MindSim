// Windows only. The world of the open collection: while the local AI is switched on, the running realities, the
// state of the Mind and the practice of the Minds in the distance are kept with the collection, like a saved game.
// The app goes on there the next time, and another collection brings its own world (see SavedWorld.cs).
using System.Numerics;
using System.Text.Json;
using Raylib_cs;

namespace MindSim
{
    /// <summary>
    /// A small chronicle of a world, kept from its first moment: when it began, how long it has been running, and for
    /// every day how many lives found their result, how many ended in a blue screen and how many texts were written.
    /// </summary>
    sealed class Chronicle
    {
        public DateTime Born = DateTime.Now;
        public double Seconds;
        public readonly SortedDictionary<string, int[]> Days = new(StringComparer.Ordinal);
        public const int Lives = 0, BlueScreens = 1, Texts = 2;

        public void Count(int what, int number = 1)
        {
            string day = DateTime.Now.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
            if (!Days.TryGetValue(day, out var counts)) Days[day] = counts = new int[3];
            counts[what] += number;
            while (Days.Count > 800) Days.Remove(Days.Keys.First());
        }

        public void Write(Utf8JsonWriter w)
        {
            w.WriteStartObject();
            w.WriteString("born", Born.ToString("s", System.Globalization.CultureInfo.InvariantCulture));
            w.WriteNumber("seconds", Math.Round(Seconds));
            w.WriteStartObject("days");
            foreach (var (day, counts) in Days)
            {
                w.WriteStartArray(day); foreach (int c in counts) w.WriteNumberValue(c); w.WriteEndArray();
            }
            w.WriteEndObject();
            w.WriteEndObject();
        }

        public static Chronicle Read(JsonElement e)
        {
            var c = new Chronicle { Seconds = e.GetProperty("seconds").GetDouble() };
            if (DateTime.TryParse(e.GetProperty("born").GetString(), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var born)) c.Born = born;
            foreach (var day in e.GetProperty("days").EnumerateObject())
                c.Days[day.Name] = new[] { day.Value[0].GetInt32(), day.Value[1].GetInt32(), day.Value[2].GetInt32() };
            return c;
        }
    }

    partial class View
    {
        Chronicle chronicle = new();
        int writtenSeen;
        const int DistantMinds = 6;
        bool keepsWorld;            // the real app keeps worlds, a preview image never does
        int liveWorld;              // the collection whose world is on the screen (0: a world of its own, not kept yet)
        double worldSavedAt;
        readonly Page worldPage = new();
        // The lives of the Afterglow are kept once each, in a file beside the world (LivesFile in SavedWorld.cs).
        readonly HashSet<int> livesKept = new();   // the lives that stand in that file
        int livesOf;                               // the collection whose file that is (0: none yet, it is written anew)
        volatile bool livesAnew;                   // the file has to be written anew: a line was lost or could not be written

        /// <summary>The world belongs to the open collection while the local AI is switched on.</summary>
        bool WorldKept => keepsWorld && LocalAi.Enabled;

        /// <summary>The Minds in the distance take their places. Those that are present already do not fly in again.</summary>
        void PlaceMinds(Community minds, JsonElement? places = null)
        {
            community = minds;
            int n = community.Balls.Count;
            ballPlace = new Vector3[n]; wobble = new Vector3[n]; wobbleVelocity = new Vector3[n]; ballFlash = new float[n]; ballSelection = new float[n]; ballMoons = new MoonSystem[n];
            ballAngle = new float[n]; ballDistance = new float[n]; ballHeight = new float[n]; ballDrift = new float[n];
            ballArrival = new float[n]; ballArrivalAt = new float[n];
            if (community.Balls[0].Present) ballArrival[0] = 1;
            int later = 0;
            for (int i = 1; i < n; i++)
            {
                if (community.Balls[i].Present) { ballArrival[i] = 1; ballArrivalAt[i] = introTime - 60; }
                else ballArrivalAt[i] = MathF.Max(introTime, AwakenAt) + 3 + later++ * 5 + Rnd(0, 2.5f);
                ballAngle[i] = i * MathF.Tau / (n - 1) + 0.4f;
                ballDistance[i] = Rnd(36, 50);
                ballHeight[i] = Rnd(-10, 10);
                ballDrift[i] = Rnd(0.012f, 0.03f) * (r.Next(2) == 0 ? -1 : 1);
                if (places is { } kept && kept.GetArrayLength() == n)
                {
                    ballAngle[i] = kept[i][0].GetSingle(); ballDistance[i] = Math.Clamp(kept[i][1].GetSingle(), 36, 50);
                    ballHeight[i] = Math.Clamp(kept[i][2].GetSingle(), -10, 10); ballDrift[i] = Math.Clamp(kept[i][3].GetSingle(), -.03f, .03f);
                }
                ballMoons[i] = new MoonSystem(() => (float)r.NextDouble(), community.Balls[i].Hue, community.Balls[i].Skill, i - 1);
            }
            MoveLightBalls(0);
        }

        /// <summary>Nothing on the screen may point into a world that is gone.</summary>
        void ClearWorld()
        {
            InterruptTour();
            bubbles.Clear(); sparks.Clear(); pulses.Clear(); quantum.Clear(); flights.Clear(); returnFlows.Clear(); sleepMarks.Clear();
            ripples.Clear(); floaters.Clear();
            selected = focusBubble = shownBubble = null;
            selectedBall = focusBall = shownBall = null; focusFar = null; farShown.Clear();
            hoverCard = null;
            readCount = 0;
        }

        /// <summary>Writes the world as it is right now. Only while the Mind is there.</summary>
        void WriteWorld(Utf8JsonWriter w)
        {
            foreach (var b in bubbles.Values)
            {
                if (b.Returning) continue;
                var look = new float[5 + 2 * b.Trail.Count];
                (look[0], look[1], look[2], look[3], look[4]) = (b.OrbitRadius, b.Tilt, b.Node, b.Phase, b.Angle);
                for (int k = 0; k < b.Trail.Count; k++) (look[5 + 2 * k], look[6 + 2 * k]) = (b.Trail[k].Cycle, b.Trail[k].Mindset);
                b.Reality.Look = look;
            }
            w.WriteStartObject();
            w.WriteNumber("version", Saved.Version);
            w.WritePropertyName("mind"); mind.Write(w);
            w.WritePropertyName("minds"); community.Write(w);
            w.WritePropertyName("chronicle"); chronicle.Write(w);
            w.WritePropertyName("gift"); sinceGift.Write(w);
            w.WriteStartArray("places");
            for (int i = 0; i < ballAngle.Length; i++)
            {
                w.WriteStartArray();
                w.WriteNumberValue(MathF.Round(ballAngle[i] % MathF.Tau, 4)); w.WriteNumberValue(MathF.Round(ballDistance[i], 4));
                w.WriteNumberValue(MathF.Round(ballHeight[i], 4)); w.WriteNumberValue(MathF.Round(ballDrift[i], 4));
                w.WriteEndArray();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }

        /// <summary>
        /// Keeps the world with the open collection. "Later": the file is written beside the picture, which does not
        /// wait for it (and if the last writing is still under way, the world is kept a frame later).
        /// </summary>
        void SaveWorld(bool later = false)
        {
            if (!keepsWorld || !mind.Awake) { worldSavedAt = Raylib.GetTime(); return; }
            if (worldPage.Busy)
            {
                if (later) { worldSavedAt = double.NegativeInfinity; return; }   // due: KeepWorld comes back with the next frame
                worldPage.Writing.Wait();
            }
            worldSavedAt = Raylib.GetTime();
            var data = worldPage.Json(WriteWorld);
            string file = LocalAi.WorldFile, lives = LocalAi.LivesOfWorld;
            liveWorld = LocalAi.Collection;
            // The lives that are new since the last time, or all of them if the file is not this world's (or has a gap).
            bool another = livesOf != LocalAi.Collection, anew = another || livesAnew;
            long mark = mind.Mark;
            if (anew) livesKept.Clear();
            byte[] lines = LivesFile.Lines(mind.Archive.Where(star => livesKept.Add(star.LifeId)).Reverse());
            livesOf = LocalAi.Collection;
            livesAnew = false;
            worldPage.Keep(file, data, () =>
            {
                try
                {
                    if (anew) LivesFile.Replace(lives, mark, lines, another);
                    else if (lines.Length > 0) LivesFile.Append(lives, mark, lines);
                }
                catch { livesAnew = true; /* the next time all of them are written */ }
            });
            if (!later) worldPage.Writing.Wait();
        }

        // At the start the file of lives is read beside the supernova, so that the picture does not stand still for
        // it when the Mind appears (a world that has run for weeks has tens of thousands of lives).
        (string Path, long Length, DateTime Written, Task<(List<MemoryStar> Stars, bool Sound, long Mark)> Read)? livesAhead;

        void ReadLivesAhead()
        {
            if (!WorldKept) return;
            try
            {
                var file = new FileInfo(LocalAi.LivesOfWorld);
                if (!file.Exists) return;
                string path = file.FullName;
                livesAhead = (path, file.Length, file.LastWriteTimeUtc, Task.Run(() =>
                {
                    var stars = LivesFile.Read(path, out bool sound, out long mark);
                    return (stars, sound, mark);
                }));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { /* then it is read when the Mind appears */ }
        }

        /// <summary>The lives kept for the open collection: what was read ahead, if that is still the file as it lies there.</summary>
        List<MemoryStar> LivesOfWorld(out bool sound, out long mark)
        {
            string path = LocalAi.LivesOfWorld;
            if (livesAhead is { } ahead)
            {
                livesAhead = null;
                var file = new FileInfo(path);
                if (file.Exists && file.FullName == ahead.Path && file.Length == ahead.Length && file.LastWriteTimeUtc == ahead.Written)
                {
                    (var stars, sound, mark) = ahead.Read.GetAwaiter().GetResult();
                    return stars;
                }
            }
            return LivesFile.Read(path, out sound, out mark);
        }

        /// <summary>Brings back the world of the open collection. False: it has none that can be read.</summary>
        bool OpenWorld()
        {
            if (!keepsWorld) return false;
            worldPage.Writing.Wait();
            Mind kept;
            var earlier = new List<MemoryStar>();
            bool sound = true;
            long mark = 0;
            var story = new Chronicle();
            Journal? journal = null;
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllBytes(LocalAi.WorldFile));
                var root = doc.RootElement;
                if (root.GetProperty("version").GetInt32() != Saved.Version) return false;
                kept = Mind.Read(root.GetProperty("mind"), r.Next());
                try { earlier = LivesOfWorld(out sound, out mark); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { sound = false; }
                var minds = Community.Read(root.GetProperty("minds"), r, DistantMinds);
                if (root.TryGetProperty("chronicle", out var told)) story = Chronicle.Read(told);
                if (root.TryGetProperty("gift", out var lately)) journal = Journal.Read(lately);
                ClearWorld();
                PlaceMinds(minds, root.TryGetProperty("places", out var places) ? places : null);
            }
            catch { return false; }
            // Every life this world ever kept comes back into its Afterglow. What the file holds besides (a life that is
            // running again, a line that cannot be read) is tidied away with the next writing. The lives of another
            // world (a collection deleted by an older version leaves its file behind) are moved aside then.
            bool foreign = mark != 0 && kept.Mark != 0 && mark != kept.Mark;
            if (!foreign) sound &= kept.Join(earlier, out foreign);
            livesKept.Clear();
            if (foreign) { livesOf = 0; if (kept.Mark == 0) kept.Mark = Mind.NewMark(); }
            else
            {
                if (kept.Mark == 0) kept.Mark = mark != 0 ? mark : Mind.NewMark();
                var there = kept.Archive.Select(star => star.LifeId).ToHashSet();
                foreach (var star in earlier) if (there.Contains(star.LifeId)) livesKept.Add(star.LifeId);
                livesOf = LocalAi.Collection;
                livesAnew = !sound || (earlier.Count > 0 && mark != kept.Mark);
            }
            NewMind(kept);
            NewJournals(journal);
            chronicle = story;
            readCount = mind.Log.Count;
            liveWorld = LocalAi.Collection;
            worldSavedAt = Raylib.GetTime();
            mindPulse = 1;
            return true;
        }

        /// <summary>A new world: only the Mind and your own reality. The others follow, the Minds in the distance arrive again.</summary>
        void FreshWorld()
        {
            ClearWorld();
            PlaceMinds(new Community(r, DistantMinds));
            NewMind();
            NewJournals();
            chronicle = new();
            mind.Awaken();
            community.Balls[0].Present = true;
            ballArrival[0] = 1;
            livesOf = 0;
            liveWorld = LocalAi.Collection;
            mindPulse = 1;
        }

        /// <summary>The world of the open collection, or a new one if it has none yet.</summary>
        void WorldOfCollection() { if (!OpenWorld()) FreshWorld(); }

        /// <summary>Now and then the world is kept, so that little is lost if the computer goes off.</summary>
        void KeepWorld()
        {
            if (IntroDone && !paused) chronicle.Seconds += Math.Min(Raylib.GetFrameTime(), .1f);
            int written = LocalAi.Written;
            if (written > writtenSeen) chronicle.Count(Chronicle.Texts, written - writtenSeen);
            KeepGift(Math.Max(0, written - writtenSeen));
            writtenSeen = written;
            if (WorldKept && IntroDone && Raylib.GetTime() - worldSavedAt > 120) SaveWorld(later: true);
        }
    }
}
