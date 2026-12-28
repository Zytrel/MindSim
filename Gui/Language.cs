// Language: the interface is English by default and can be switched to German with a button.
// Every text that the simulation produces carries both languages, so switching also translates
// what is already in the log. Alien realities speak in a script that no language can translate.
using System.Text;

namespace MindSim;

static class Lang
{
    /// <summary>true = English (default), false = German.</summary>
    public static bool English = true;

    /// <summary>Picks the text for the current language.</summary>
    public static string L(string de, string en) => English ? en : de;
}

/// <summary>A text in German and English. Shown in whichever language is active.</summary>
record Txt(string De, string En)
{
    public string? Motif { get; init; }
    /// <summary>Written by the local AI (Windows version only), not taken from the catalogue.</summary>
    public bool Generated { get; init; }
    /// <summary>
    /// Not yet proper language: 1 babble, 2 first words (0: a line as any other). Such a line is what a life can say
    /// at its age (see Ages.cs), or what the local AI wrote while its collection was learning to speak.
    /// </summary>
    public int Early { get; init; }
    /// <summary>
    /// What babble or first words stand for: the whole line, where there was one (never in what the local AI wrote as
    /// babble, nor in lives kept by an earlier version). The Afterglow lets a child's words become it.
    /// </summary>
    public Txt? Whole { get; init; }
    public override string ToString() => Lang.English ? En : De;

    public static implicit operator string(Txt t) => t.ToString();

    /// <summary>Builds both languages with one template: the function is called once for German and once for English.</summary>
    public static Txt Both(Func<bool, string> f) => new(f(false), f(true));

    /// <summary>Data strings are written as "German~English". Without "~" the text is the same in both languages.</summary>
    public static Txt Pair(string s)
    {
        int k = s.IndexOf('~');
        return k < 0 ? new(s, s) : new(s[..k], s[(k + 1)..]);
    }

    public static readonly Txt Empty = new("", "");
}

/// <summary>
/// The script of the alien realities. Every word is turned into a word of glyphs, always the same one for the
/// same word, so that recurring events look alike, but nothing can be read. It is the same in every language.
/// </summary>
static class Cryptic
{
    const string Upper = "ΓΔΘΛΞΠΣΦΨΩЖЯЮЩЂЉЊЏБД";
    const string Lower = "αβγδεζηθλμξπρσφχψωжяюшђљњџбц";
    public const string Glyphs = Upper + Lower + "'·";

    public static string Of(string s)
    {
        var sb = new StringBuilder();
        foreach (var word in s.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (sb.Length > 0) sb.Append(' ');
            string core = word.TrimEnd(':', ',', '.', '!', '?', ')', '"');
            string tail = word[core.Length..];
            if (core.Length == 0) { sb.Append(tail); continue; }
            uint h = 2166136261;
            foreach (char c in core.ToLowerInvariant()) h = (h ^ c) * 16777619;
            int length = Math.Clamp(core.Length * 2 / 3 + (int)(h % 3), 2, 9);
            for (int k = 0; k < length; k++)
            {
                h = h * 1103515245 + 12345;
                uint v = h >> 16;
                if (k == 0) sb.Append(Upper[(int)(v % Upper.Length)]);
                else if (k > 1 && k < length - 1 && v % 11 == 0) sb.Append(v % 2 == 0 ? '\'' : '·');
                else sb.Append(Lower[(int)(v % Lower.Length)]);
            }
            sb.Append(tail);
        }
        return sb.ToString();
    }

    /// <summary>The same glyphs in both languages.</summary>
    public static Txt Txt(string s) { var c = Of(s); return new(c, c); }

    /// <summary>Makes a text cryptic unless it already is (cryptic text contains no Latin letters).</summary>
    public static Txt Ensure(Txt t) => t.De.Any(c => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or 'ä' or 'ö' or 'ü' or 'ß') ? Txt(t.De) : t;
}
