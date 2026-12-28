// How the abilities of the Mind show (see Abilities.cs): quietly. When one awakes the sky glows softly once, in a
// pale violet, a quiet chord sounds, and for a while the Mind's name says what it has discovered. In the book it is a
// star of the constellation "The abilities". What an ability makes possible shows in the world itself: a soft rose
// thread where a reality senses another one's mood, a warm one where a story is passed on, pictures made of two
// symbols, figures of a new kind, and a second voice in the tones of the lives that come home.
using System.Numerics;
using Raylib_cs;

namespace MindSim;

partial class View
{
    /// <summary>When the sky last glowed for an ability (in viewTime), long ago if never.</summary>
    float abilityAt = -100;
    AbilityKind? abilityNew;
    static readonly Color AbilityTint = new(214, 200, 255, 255), FeelTint = new(255, 186, 214, 255), StoryTint = new(255, 224, 168, 255);

    void AbilityAwoke(AbilityKind kind)
    {
        bookGlow = 1;
        if (!IntroDone) return;
        abilityNew = kind;
        abilityAt = viewTime;
        audio.Play(Sfx.Light, bookOpen ? .45f : .7f, 0, 1.33f);
        bookSoundAt = Raylib.GetTime();
    }

    /// <summary>Under the Mind's name, for three quarters of a minute after an ability awoke.</summary>
    string AbilityNote => abilityNew is { } kind && viewTime - abilityAt < 45 ? L($"entdeckt: {kind.Name.De}", $"discovers: {kind.Name.En}") : "";

    /// <summary>The threads of empathy and of stories that are passed on: like the quantum threads, in a light of their own and without a tone.</summary>
    void HookAbilities()
    {
        mind.Felt += (sensing, other) =>
        {
            book.Meet("feel");
            if (bubbles.TryGetValue(other, out var a) && bubbles.TryGetValue(sensing, out var b)) quantum.Add(new(a, b, 0) { Tint = FeelTint });
        };
        mind.PassedOn += (from, to) =>
        {
            book.Meet("handed");
            if (bubbles.TryGetValue(from, out var a) && bubbles.TryGetValue(to, out var b)) quantum.Add(new(a, b, 0) { Tint = StoryTint });
        };
    }

    /// <summary>"--book-test figures": the strokes of some figures of a new kind and of some imagined pictures, to look at.</summary>
    internal static void FigureProbe()
    {
        var ids = Enumerable.Range(1, 24).Select(k => Abilities.Made(k * 977 + 5))
            .Concat(new[] { "bird+tree", "house+moon", "melody+heart", "boat+star", "key+door", "sun+flower", "fish+wave", "book+candle" }.Where(id => id.Split('+').All(s => SymbolNames.Contains(s))));
        Console.WriteLine("[" + string.Join(",\n", ids.Select(id => Composed(id) is { } m
            ? "{\"id\":\"" + id + "\",\"paths\":[" + string.Join(",", m.Paths.Select(p => "[" + string.Join(",", p) + "]")) + "],\"points\":[" + string.Join(",", m.Points) + "]}" : "null")) + "]");
    }

    /// <summary>
    /// For the preview pictures, MADE UP: "abilities" is the book with five abilities awake and the card of one,
    /// "ability" the world at the height of the glow for one that just awoke, with a thread of empathy and one of a story.
    /// </summary>
    void PreviewAbilities(string focus)
    {
        var lives = mind.Active.Where(a => !a.Alien).ToList();
        var some = new[] { Ability.Memory, Ability.Harmony, Ability.Empathy, Ability.Imagination, Ability.Foresight };
        for (int k = 0; k < some.Length && lives.Count > 0; k++)
            book.Discover("able." + Abilities.Of(some[k]).Id, lives[k % lives.Count], Abilities.Of(some[k]).Can);
        if (focus == "abilities")
        {
            selected = null;
            ToggleBook();
            bookNewFrom = book.Found.Count - 1;
            bookCard = book.Found.LastOrDefault(d => d.Id == "able.imagination"); bookCardFade = 1;
            return;
        }
        selected = null;
        abilityNew = Abilities.Of(Ability.Empathy); abilityAt = viewTime - 2.8f;
        var awake = bubbles.Values.Where(b => !b.Returning && b.Reality.State == State.Awake && !b.Reality.Alien).OrderBy(b => b.Position.X).ToList();
        if (awake.Count >= 2) quantum.Add(new(awake[0], awake[^1], .45f) { Tint = FeelTint });
        if (awake.Count >= 4) quantum.Add(new(awake[1], awake[^2], .55f) { Tint = StoryTint });
    }

    /// <summary>For the preview picture "afterglow-story": a life that went on with a story of another life that is in the sky too.</summary>
    MemoryStar? PreviewStoryLife() => mind.Archive.FirstOrDefault(a => a.Events.Any(e => e.Handed && e.Origin is { } o && mind.Archive.Any(s => s.LifeId == o.LifeId)));

    void PreviewStory()
    {
        if (PreviewStoryLife() is not { } life) return;
        int index = Tracks.FindIndex(t => t.LifeId == life.LifeId);
        if (index >= 0) SelectStar(index, life.Events.ToList().FindIndex(e => e.Handed));
    }

    /// <summary>Harmony: the tones of the lives that come home complement each other.</summary>
    bool Harmony => book.Awake(Ability.Harmony);
}
