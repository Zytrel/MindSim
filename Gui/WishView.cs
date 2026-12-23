// The wishes to the Mind on the screen (see Wishes.cs): the third part of the book. On the left the wish the Mind
// carries, or the signs to choose the next one from; on the right the wishes that came true, each with the life that
// brought it home and the line it came true in.
using System.Numerics;
using Raylib_cs;

namespace MindSim;

partial class View
{
    string? wishPick;                // the sign chosen in the book, before the wish is given
    int wishPage;
    /// <summary>When a wish last came true (in viewTime), long ago if never: the sky glows softly once.</summary>
    float wishAt = -100;

    /// <summary>The sign of a wish in a round field.</summary>
    void DrawWishSign(Wish? wish, Vector2 center, float radius, float lit, bool chosen = false, float breath = 0)
    {
        var tint = chosen ? Aqua : Mix(new Color(166, 192, 233, 255), Gold, breath * .6f);
        if (breath > 0) Raylib.DrawCircleGradient(center, radius * (1.7f + .12f * MathF.Sin(viewTime * .9f)), Faded(Alpha(Gold, .16f * breath)), Alpha(Gold, 0));
        Raylib.DrawCircleV(center, radius, Faded(Mix(new Color(10, 18, 36, 225), new Color(24, 44, 70, 240), MathF.Max(lit, chosen ? .8f : 0))));
        Raylib.DrawRing(center, radius - 1, radius, 0, 360, 48, Faded(Alpha(tint, chosen ? .9f : .3f + .45f * lit + .3f * breath)));
        if (wish != null && SymbolPaths(wish.Icon) is { } paths)
            DrawStrokes(Strokes(paths), center, radius / 15.5f, Math.Clamp(radius / 26, 1.3f, 2.6f), Mix(tint, Color.White, .35f + .3f * lit));
    }

    void DrawWishes()
    {
        int w = LogicalWidth, h = LogicalHeight;
        const float Top = 92, Bottom = 46, Side = 30;
        float area = h - Top - Bottom, left = (w - 2 * Side - 40) * .5f, rx = Side + left + 40, right = w - Side - rx;

        // ---- on the left: the wish the Mind carries, or the choice of the next one
        float y = Top;
        if (book.Carried is { } carried)
        {
            var wish = Wishes.Of(carried.Id);
            Text(Caps(L("Der Geist trägt deinen Wunsch", "The Mind carries your wish")), Side, y, 11, Gold);
            float radius = Math.Clamp(MathF.Min(left * .2f, (area - 190) * .5f), 26, 70);
            var center = new Vector2(Side + left / 2, y + 34 + radius);
            DrawWishSign(wish, center, radius, 0, false, 1);
            y = center.Y + radius + 22;
            foreach (string row in Wrap(wish != null ? L($"„{wish.Text.De}“", $"“{wish.Text.En}”") : carried.Id, 21, left))
            { Text(row, Side + (left - TextWidth(row, 21)) / 2, y, 21, Ivory); y += 28; }
            y += 6;
            int lives = book.LivesSinceWish;
            string since = L($"Mitgegeben am {When(carried.At)}", $"Given on {When(carried.At)}")
                         + (lives == 1 ? L(" · seitdem ist ein Leben zurückgekehrt", " · one life has returned since") : lives > 1 ? L($" · seitdem sind {lives} Leben zurückgekehrt", $" · {lives} lives have returned since") : "");
            foreach (string row in Wrap(since, 13, left)) { Text(row, Side + (left - TextWidth(row, 13)) / 2, y, 13, Gray); y += 18; }
            y += 8;
            foreach (string row in Wrap(L("Wann, wo und in welcher Form er sich erfüllt, bleibt offen. Vielleicht erfüllt er sich in einer ganz anderen Realität.",
                                          "When, where and in which form it comes true stays open. It may come true in quite another reality."), 14, MathF.Min(left, 460)))
            { if (y + 60 > h - Bottom) break; Text(row, Side + (left - TextWidth(row, 14)) / 2, y, 14, Dim); y += 19; }
            string back = L("Wunsch zurücknehmen", "Take the wish back");
            float bw = TextWidth(back, 13) + 30;
            if (Button(Side + (left - bw) / 2, MathF.Min(y + 12, h - Bottom - 26), bw, 24, back)) book.LetGo();
        }
        else
        {
            Text(Caps(L("Ein Wunsch für den Geist", "A wish for the Mind")), Side, y, 11, Gold);
            y += 22;
            foreach (string row in Wrap(L("Wähle ein Zeichen. Der Geist nimmt den Wunsch mit: Was zu ihm passt, geschieht von nun an ein wenig öfter. Wann, wo und in welcher Form er sich erfüllt, bleibt offen.",
                                          "Choose a sign. The Mind takes the wish along: what fits it happens a little more often from now on. When, where and in which form it comes true stays open."), 14, left, 3))
            { Text(row, Side, y, 14, Gray); y += 19; }
            y += 10;
            var all = Wishes.All;
            int columns = left / 6 >= 74 && (area - 150) / 2 >= 64 ? 6 : 4, lines = (all.Length + columns - 1) / columns;
            float cell = MathF.Min(left / columns, (h - Bottom - 78 - y) / lines), radius = Math.Clamp(cell * .42f, 16, 46);
            float gx = Side + (left - cell * columns) / 2;
            Wish? shown = Wishes.Of(wishPick ?? "");
            for (int k = 0; k < all.Length; k++)
            {
                var center = new Vector2(gx + (k % columns + .5f) * cell, y + (k / columns + .5f) * cell);
                var box = new Rectangle(center.X - radius, center.Y - radius, radius * 2, radius * 2);
                uiAreasNew.Add(box);
                bool on = !inputOff && Raylib.CheckCollisionPointCircle(Mouse, center, radius);
                if (on) { pointerHand = true; shown = all[k]; }
                DrawWishSign(all[k], center, radius, Hover(("wish", all[k].Id), on), wishPick == all[k].Id);
                if (Clicked(box) && on) { wishPick = wishPick == all[k].Id ? null : all[k].Id; audio.Play(Sfx.Click); }
            }
            y += lines * cell + 10;
            // The sentence of the sign under the mouse, or of the chosen one.
            string says = shown != null ? L($"„{shown.Text.De}“", $"“{shown.Text.En}”") : L("Jedes Zeichen ist ein Wunsch.", "Every sign is a wish.");
            float size = TextWidth(says, 20) <= left ? 20 : 16;
            Text(Shorten(says, size, left), Side + (left - MathF.Min(left, TextWidth(says, size))) / 2, y, size, shown != null ? Ivory : Dim);
            y += 34;
            if (Wishes.Of(wishPick ?? "") is { } pick)
            {
                string give = L("Dem Geist mitgeben", "Give it to the Mind");
                float bw = TextWidth(give, 15) + 36;
                if (Button(Side + (left - bw) / 2, MathF.Min(y, h - Bottom - 32), bw, 30, give, true) && book.Give(pick.Id)) wishPick = null;
            }
        }

        // ---- on the right: the wishes that came true, the latest first
        var came = book.Granted;
        Text(Caps(L("Erfüllte Wünsche", "Wishes that came true")), rx, Top, 11, Gold);
        if (came.Count == 0)
        {
            float ey = Top + 26;
            foreach (string row in Wrap(L("Noch hat sich kein Wunsch erfüllt. Ein Wunsch erfüllt sich, wenn ein Leben ihn als sein stärkstes Erlebnis zum Geist nach Hause bringt.",
                                          "No wish has come true yet. A wish comes true when a life brings it home to the Mind as its strongest experience."), 14, MathF.Min(right, 460)))
            { Text(row, rx, ey, 14, Dim); ey += 19; }
        }
        const float Row = 96;
        int perPage = Math.Max(1, (int)((area - 22) / Row)), pages = Math.Max(1, (came.Count + perPage - 1) / perPage);
        wishPage = Math.Clamp(wishPage, 0, pages - 1);
        for (int k = 0; k < perPage && wishPage * perPage + k < came.Count; k++)
        {
            var g = came[came.Count - 1 - wishPage * perPage - k];
            var wish = Wishes.Of(g.Id);
            float top = Top + 26 + k * Row, tx = rx + 58, wide = right - 58;
            if (k > 0) Raylib.DrawLineEx(new Vector2(rx, top - 8), new Vector2(rx + right, top - 8), 1, Faded(Alpha(Frame, .5f)));
            DrawWishSign(wish, new Vector2(rx + 22, top + 24), 22, 0, false, .5f);
            if (came.Count - 1 - wishPage * perPage - k >= wishNewFrom) NewMark(rx + 38, top + 8);   // came true since you last looked
            Text(Shorten(wish != null ? wish.Text : g.Id, 15, wide), tx, top, 15, Ivory);
            if (g.Line is { } l && l.De.Length > 0) Text(Shorten(L($"„{l.De}“", $"“{l.En}”"), 14, wide), tx, top + 21, 14, Mix(Ivory, Gold, .45f));
            var who = new List<string>();
            if (g.Who != null) who.Add(g.Who);
            if (g.Path != null) who.Add(g.Path);
            if (g.Cycle > 0) who.Add(L($"Zyklus {g.Cycle}", $"cycle {g.Cycle}"));
            Text(Shorten(string.Join(" · ", who), 13, wide), tx, top + 41, 13, Gray);
            string after = g.Lives == 1 ? L("nach einem Leben", "after one life") : L($"nach {g.Lives} Leben", $"after {g.Lives} lives");
            Text(Shorten(L($"gewünscht am {Day(g.At)} · erfüllt am {When(g.Came)}, {after}", $"wished on {Day(g.At)} · came true on {When(g.Came)}, {after}"), 12, wide), tx, top + 60, 12, Dim);
        }

        string foot = came.Count == 0 ? "" : came.Count == 1 ? L("Ein Wunsch hat sich erfüllt", "One wish has come true") : L($"{came.Count} Wünsche haben sich erfüllt", $"{came.Count} wishes have come true");
        Text(foot, Side, h - 34, 13, Dim);
        if (pages > 1)
        {
            string which = $"{wishPage + 1} / {pages}";
            float width = TextWidth(which, 13);
            if (RoundButton(w - Side - 15, h - 27, Glyph.Next, L("Ältere Wünsche", "Earlier wishes"), false, 30) && wishPage < pages - 1) wishPage++;
            Text(which, w - Side - 38 - width, h - 35, 13, Ivory);
            if (RoundButton(w - Side - 61 - width, h - 27, Glyph.Previous, L("Neuere Wünsche", "Later wishes"), false, 30) && wishPage > 0) wishPage--;
        }
    }
}
