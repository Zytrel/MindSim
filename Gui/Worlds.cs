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
        Task worldWrite = Task.CompletedTask;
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

        /// <summary>The world as it is right now, written down. Null while the Mind is not there yet.</summary>
        byte[]? WorldBytes()
        {
            if (!mind.Awake) return null;
            foreach (var b in bubbles.Values)
            {
                if (b.Returning) continue;
                var look = new List<float> { b.OrbitRadius, b.Tilt, b.Node, b.Phase, b.Angle };
                foreach (var (cycle, mindset) in b.Trail) { look.Add(cycle); look.Add(mindset); }
                b.Reality.Look = look.ToArray();
            }
            using var stream = new MemoryStream();
            using (var w = new Utf8JsonWriter(stream))
            {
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
                    foreach (float v in new[] { ballAngle[i] % MathF.Tau, ballDistance[i], ballHeight[i], ballDrift[i] }) w.WriteNumberValue(MathF.Round(v, 4));
                    w.WriteEndArray();
                }
                w.WriteEndArray();
                w.WriteEndObject();
            }
            return stream.ToArray();
        }

        /// <summary>Keeps the world with the open collection. "Later": the file is written beside the picture, which does not wait for it.</summary>
        void SaveWorld(bool later = false)
        {
            worldSavedAt = Raylib.GetTime();
            if (!keepsWorld || WorldBytes() is not { } data) return;
            string file = LocalAi.WorldFile, lives = LocalAi.LivesOfWorld;
            liveWorld = LocalAi.Collection;
            // The lives that are new since the last time, or all of them if the file is not this world's (or has a gap).
            bool another = livesOf != LocalAi.Collection, anew = another || livesAnew;
            long mark = mind.Mark;
            if (anew) livesKept.Clear();
            byte[] lines = LivesFile.Lines(mind.Archive.Where(star => livesKept.Add(star.LifeId)).Reverse());
            livesOf = LocalAi.Collection;
            livesAnew = false;
            worldWrite = worldWrite.ContinueWith(_ =>
            {
                try
                {
                    if (anew) LivesFile.Replace(lives, mark, lines, another);
                    else if (lines.Length > 0) LivesFile.Append(lives, mark, lines);
                }
                catch { livesAnew = true; /* the next time all of them are written */ }
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                    File.WriteAllBytes(file + ".new", data);
                    File.Move(file + ".new", file, true);
                }
                catch { /* then the world of the last time stays */ }
            });
            if (!later) worldWrite.Wait();
        }

        /// <summary>Brings back the world of the open collection. False: it has none that can be read.</summary>
        bool OpenWorld()
        {
            if (!keepsWorld) return false;
            worldWrite.Wait();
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
                try { earlier = LivesFile.Read(LocalAi.LivesOfWorld, out sound, out mark); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { sound = false; }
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
