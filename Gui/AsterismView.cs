// The constellations from memories on the screen (see Asterisms.cs): the fourth part of the book, a sky of its own.
// A memory that has found its place is a single star; when the last one of its constellation has come, the stars are
// joined and the name appears below them. Nothing shows what is still missing.
using System.Numerics;
using Raylib_cs;

namespace MindSim;

partial class View
{
    /// <summary>From this memory on the stars are new to you (set when the book is opened).</summary>
    int memoryNewFrom;
    Remembered? memoryCard;
    float memoryCardFade;
    /// <summary>When an asterism last formed (in viewTime), long ago if never: the sky glows softly once.</summary>
    float asterismAt = -100;

    /// <summary>The pale colour of an asterism: each has its own, none is loud.</summary>
    static Color AsterismTint(Asterism a) => Mix(Raylib.ColorFromHSV(Book.Chance(a.Id, 5) * 360, .38f, 1), Ivory, .4f);

    void DrawAsterisms(Vector2 middle, float scale, float fine)
    {
        int w = LogicalWidth, h = LogicalHeight;
        var all = book.Remembered;
        book.LookAtMemories();
        if (all.Count == 0)
        {
            float y = middle.Y - 24;
            foreach (string row in Wrap(L("Noch ist dieser Himmel leer. Manche Erinnerung, die ein Leben nach Hause bringt, findet hier ihren Platz, und was zusammengehört, fügt sich mit der Zeit zu einem Sternbild.",
                                          "This sky is still empty. Some of the memories that lives bring home find their place here, and what belongs together joins into a constellation in time."), 17, MathF.Min(w - 60, 640)))
            { Text(row, (w - TextWidth(row, 17)) / 2, y, 17, Gray); y += 24; }
            return;
        }

        // How far every star has appeared: the known ones quickly, the new ones after them one by one.
        var now = DateTime.Now;
        int known = Math.Min(memoryNewFrom, all.Count);
        var shown = new float[all.Count];
        var at = new Vector2[all.Count];
        var of = new Asterism?[all.Count];
        for (int j = 0; j < all.Count; j++)
        {
            float delay = j < known ? .15f + MathF.Min(j * .03f, 1.2f) : .15f + MathF.Min(known * .03f, 1.2f) + .5f + MathF.Min((j - known) * .3f, 3.5f);
            float byBook = settled ? 1 : Smooth(Math.Clamp((bookTime - delay) / .7f, 0, 1));
            float byAge = settled ? 1 : Smooth(Math.Clamp((float)(now - all[j].At).TotalSeconds / .9f, 0, 1));
            of[j] = Asterisms.Of(all[j].Asterism);
            shown[j] = of[j] == null || all[j].Part >= of[j]!.Parts.Length ? 0 : MathF.Min(byBook, byAge);
            if (shown[j] > 0) at[j] = middle + of[j]!.Place(all[j].Part, all[j].Seed) * scale;
        }

        // An asterism that has formed: its stars are joined in the order its memories came, and its name stands below.
        int formed = 0;
        Asterism? latest = null;
        foreach (var a in book.FormedAsterisms())
        {
            formed++; latest = a;
            var stars = Enumerable.Range(0, all.Count).Where(j => of[j] == a).OrderBy(j => all[j].Part).ToArray();
            // The lines are drawn once all its stars are there, one after the other.
            float whole = stars.Min(j => shown[j]), lowest = float.MinValue, drawn = settled ? 1 : Smooth(Math.Clamp((bookTime - 1.6f) / 1.6f, 0, 1));
            bool fresh = stars.Any(j => j >= known);
            if (fresh && !settled) drawn = Smooth(Math.Clamp((bookTime - 3.2f) / 2.4f, 0, 1));
            var tint = AsterismTint(a);
            for (int k = 1; k < stars.Length; k++)
            {
                Vector2 pa = at[stars[k - 1]], pb = at[stars[k]], dir = Vector2.Normalize(pb - pa);
                float part = Math.Clamp(drawn * (stars.Length - 1) - (k - 1), 0, 1) * whole;
                if (part <= 0 || Vector2.Distance(pa, pb) < 18 * fine) continue;
                Vector2 from = pa + dir * 8 * fine, to = pb - dir * 8 * fine;
                Raylib.DrawLineEx(from, from + (to - from) * part, 1.2f, Faded(Alpha(fresh ? Mix(tint, Gold, .5f) : tint, .55f)));
            }
            foreach (int j in stars) lowest = MathF.Max(lowest, at[j].Y);
            string name = Caps(a.Name);
            float half = TextWidth(name, 10.5f) / 2, x = middle.X + a.At.X * scale;
            Text(name, Math.Clamp(x, half + 12, MathF.Max(half + 12, w - half - 12)) - half, lowest + 16 * (.5f + .5f * fine), 10.5f, Alpha(Mix(fresh ? Mix(tint, Gold, .5f) : tint, Gray, .3f), .78f * whole * drawn));
        }

        Remembered? nearest = null;
        float reach = 15;
        for (int j = 0; j < all.Count; j++)
        {
            float light = shown[j];
            if (light <= 0) continue;
            var r = all[j];
            var a = of[j]!;
            var p = at[j];
            bool fresh = j >= known, joined = book.Formed(a);
            var tint = fresh ? Mix(AsterismTint(a), Gold, .6f) : AsterismTint(a);
            string key = a.Id + r.Part;
            float twinkle = 1 + .13f * MathF.Sin(viewTime * (.5f + Book.Chance(key, 7)) + Book.Chance(key, 8) * 6.28f);
            // A memory that still stands alone is a little smaller and fainter than one in its constellation.
            float size = (joined ? 3.1f : 2.3f) * (.8f + .4f * Book.Chance(key, 3)) * (.55f + .45f * light) * (.4f + .6f * fine), glow = joined ? 1 : .6f;
            if (!inputOff && Vector2.Distance(Mouse, p) is float away && away < reach) { reach = away; nearest = r; }
            float over = memoryCard == r ? memoryCardFade : 0;
            Raylib.DrawCircleGradient(p, size * (5.5f + 2 * over) * twinkle * (.5f + .5f * fine), Faded(Alpha(tint, (.2f * glow + .16f * over + (fresh ? .08f : 0)) * light)), Alpha(tint, 0));
            Raylib.DrawCircleV(p, size, Faded(Alpha(Mix(tint, Color.White, .5f * glow + .05f + .3f * over), light)));
            if (fresh)
            {
                float ring = Smooth(Math.Clamp(light * 1.4f, 0, 1)), breath = .5f + .5f * MathF.Sin(viewTime * 1.1f + j);
                Raylib.DrawRing(p, size + (5 + 4 * ring + breath) * fine, size + (5 + 4 * ring + breath) * fine + 1, 0, 360, 36, Faded(Alpha(Gold, (.16f + .14f * breath) * light)));
            }
        }

        string count = all.Count == 1 ? L("Eine Erinnerung", "One memory") : L($"{all.Count} Erinnerungen", $"{all.Count} memories");
        string since = L($"{count} seit dem {Day(all[0].At)}", $"{count} since {Day(all[0].At)}")
                     + (formed == 0 ? "" : formed == 1 ? L(" · ein Sternbild", " · one constellation") : L($" · {formed} Sternbilder", $" · {formed} constellations"));
        Text(since, 30, h - 34, 13, Dim);
        if (latest != null)
        {
            string last = L("Zuletzt: ", "Latest: ") + latest.Name;
            Text(last, w - 30 - TextWidth(last, 13), h - 34, 13, Dim);
        }

        // The card of the star under the mouse fades in; before it shows another star it fades out.
        float step = Raylib.GetFrameTime() / .22f;
        if (settled) { memoryCard = nearest ?? memoryCard; memoryCardFade = memoryCard != null && (nearest != null || memoryCardFade > 0) ? 1 : 0; }
        else if (nearest != null && (memoryCard == nearest || memoryCardFade <= 0)) { memoryCard = nearest; memoryCardFade = MathF.Min(1, memoryCardFade + step); }
        else memoryCardFade = MathF.Max(0, memoryCardFade - step);
        if (nearest != null) pointerHand = true;
        if (memoryCard != null && memoryCardFade > 0 && Asterisms.Of(memoryCard.Asterism) is { } group && memoryCard.Part < group.Parts.Length)
        {
            float old = drawFade;
            drawFade = old * Smooth(memoryCardFade);
            DrawMemoryCard(memoryCard, group, middle + group.Place(memoryCard.Part, memoryCard.Seed) * scale);
            drawFade = old;
        }
    }

    void DrawMemoryCard(Remembered r, Asterism a, Vector2 p)
    {
        const float Pad = 18;
        float w = 348;
        bool joined = book.Formed(a);
        var title = Wrap(a.Parts[r.Part].Title, 17, w - 2 * Pad);
        var line = r.Line is { } l && l.De.Length > 0 ? Wrap(L($"„{l.De}“", $"“{l.En}”"), 14, w - 2 * Pad, 4) : new List<string>();
        var who = new List<string>();
        if (r.Who != null) who.Add(r.Who);
        if (r.Path != null) who.Add(r.Path);
        if (r.Cycle > 0) who.Add(L($"Zyklus {r.Cycle}", $"cycle {r.Cycle}"));
        string from = string.Join(" · ", who);
        float h = 14 + 20 + title.Count * 23 + (line.Count > 0 ? 10 + line.Count * 20 : 0) + (from.Length > 0 ? 8 + 18 : 0) + 6 + 18 + 12;
        float x = Math.Clamp(p.X + 18, 10, LogicalWidth - w - 10), y = p.Y + 18;
        if (y + h > LogicalHeight - 10) y = p.Y - 18 - h;
        y = MathF.Max(10, y);
        if (x < p.X + 18 && MathF.Abs(p.Y - (y + h / 2)) < h / 2 + 10) x = MathF.Max(10, p.X - 18 - w);   // never over its own star
        Panel(x, y, w, h, 250 / 255f);
        uiAreasNew.RemoveAt(uiAreasNew.Count - 1);   // the card takes no clicks
        float yy = y + 14;
        // Once its constellation has formed, the memory is told with its name; before that it is simply a memory.
        Text(Shorten(Caps(joined ? L($"Sternbild {a.Name.De}", $"Constellation {a.Name.En}") : L("Eine Erinnerung", "A memory")), 11, w - 2 * Pad), x + Pad, yy, 11, Gold);
        yy += 20;
        foreach (string row in title) { Text(row, x + Pad, yy, 17, Ivory); yy += 23; }
        if (line.Count > 0)
        {
            yy += 10;
            foreach (string row in line) { Text(row, x + Pad, yy, 14, Ivory); yy += 20; }
        }
        if (from.Length > 0) { yy += 8; Text(Shorten(from, 13, w - 2 * Pad), x + Pad, yy, 13, Gray); yy += 18; }
        yy += 6;
        Text(When(r.At), x + Pad, yy, 13, Dim);
    }
}
