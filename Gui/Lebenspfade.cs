// Lebenspfade: Jede Realität lebt einen Lebenslauf, der sich in Stufen entwickelt, von Baby bis Rente.
// Manche Pfade sind hell, viele sind dunkel, manche drehen sich unterwegs, und etwa jede zehnte Realität
// ist völlig fremdartig: Dort gibt es weder Babys noch Renten, nur Phasen, für die uns die Wörter fehlen.
namespace MindSim;

enum Pfadart { Hell, Dunkel, Wende, Fremd }

/// <summary>Ein Lebenslauf mit fünf Stufen. "Stimmung" ist die Grundfärbung des Mindsets in jeder Stufe (−1 bis +1).</summary>
record Lebenslauf(string Name, Pfadart Art, string[] Stufen, double[] Stimmung)
{
    // Ab welchem Anteil der Lebensdauer die nächste Stufe beginnt.
    static readonly double[] Grenzen = { 0.07, 0.20, 0.32, 0.78 };

    public static readonly string[] Menschenphasen = { "Baby", "Kindheit", "Jugend", "Erwachsenenalter", "Rente" };
    public static readonly string[] Fremdphasen = { "Keimung", "Ausstülpung", "Resonanz", "Vielfaltung", "Rückfaltung" };

    public string[] Phasen => Art == Pfadart.Fremd ? Fremdphasen : Menschenphasen;

    public static int PhaseBei(int zeit, int lebensdauer)
    {
        double anteil = lebensdauer <= 0 ? 0 : (double)zeit / lebensdauer;
        int p = 0;
        while (p < Grenzen.Length && anteil >= Grenzen[p]) p++;
        return p;
    }

    /// <summary>Was beim Übergang in die Stufe p im Protokoll steht.</summary>
    public string Uebergang(int p)
    {
        string satz = Art == Pfadart.Fremd ? $"faltet sich in die Phase {Fremdphasen[p]}" : p switch
        {
            1 => "ist jetzt ein Kind",
            2 => "ist jetzt jugendlich",
            3 => "ist jetzt erwachsen",
            _ => "geht in Rente",
        };
        return Stufen[p] == "" ? satz : $"{satz}: {Stufen[p]}";
    }

    /// <summary>Dein eigener Pfad. Den schreibst du selbst, darum stehen hier keine Stufen.</summary>
    public static readonly Lebenslauf Du = new("du", Pfadart.Hell, new[] { "", "", "", "", "" }, new double[] { 0, 0, 0, 0, 0 });

    static Lebenslauf P(string name, Pfadart art, string stimmung, params string[] stufen) =>
        new(name, art, stufen, stimmung.Split(' ').Select(s => double.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToArray());

    static readonly Lebenslauf[] Helle =
    {
        P("Musikerin", Pfadart.Hell, "0.2 0.3 0.4 0.5 0.4", "trommelt auf Kochtöpfen", "lernt Klavier", "spielt in einer Garagenband", "tourt mit der eigenen Band", "gibt Klavierstunden im Dorf"),
        P("Tischler", Pfadart.Hell, "0.1 0.3 0.3 0.4 0.5", "stapelt Bauklötze", "baut ein Baumhaus", "macht eine Tischlerlehre", "führt eine eigene Werkstatt", "schnitzt Spielzeug für die Enkel"),
        P("Forscherin", Pfadart.Hell, "0.2 0.4 0.3 0.5 0.5", "untersucht alles mit dem Mund", "sammelt Steine und Käfer", "gewinnt einen Forschungswettbewerb", "entdeckt einen neuen Stern", "schreibt ihre Erinnerungen auf"),
        P("Gärtner", Pfadart.Hell, "0.1 0.3 0.2 0.4 0.6", "isst Sand im Sandkasten", "pflanzt die erste Bohne", "jobbt in der Gärtnerei", "legt einen Schaugarten an", "züchtet preisgekrönte Rosen"),
        P("Programmiererin", Pfadart.Hell, "0.1 0.3 0.4 0.4 0.4", "drückt auf jede Taste", "baut Rennbahnen aus Klemmbausteinen", "schreibt das erste eigene Spiel", "gründet eine kleine Firma", "bringt Senioren das Internet bei"),
        P("Lehrer", Pfadart.Hell, "0.2 0.3 0.2 0.4 0.5", "plappert ohne Pause", "spielt Schule mit den Kuscheltieren", "gibt Nachhilfe", "unterrichtet an einer Dorfschule", "wird von ehemaligen Schülern besucht"),
        P("Reisende", Pfadart.Hell, "0.2 0.4 0.5 0.4 0.5", "krabbelt aus jedem Zimmer", "plant Weltreisen im Atlas", "trampt durch Europa", "lebt in fünf Ländern", "erzählt Geschichten von überall"),
        P("Koch", Pfadart.Hell, "0.2 0.3 0.3 0.5 0.4", "matscht mit Brei", "backt Matschkuchen", "kocht für die ganze WG", "eröffnet ein kleines Restaurant", "kocht sonntags für die ganze Familie"),
        P("Bergsteigerin", Pfadart.Hell, "0.1 0.4 0.4 0.5 0.3", "klettert aus dem Laufstall", "erklimmt jeden Baum", "macht den Kletterschein", "steht auf einem Achttausender", "wandert gemütlich durch die Alpen"),
        P("Landarzt", Pfadart.Hell, "0.1 0.3 0.3 0.5 0.5", "verbindet den Teddy", "spielt Doktor", "macht ein Praktikum im Krankenhaus", "arbeitet als Landarzt", "hilft ehrenamtlich in der Praxis aus"),
        P("Bäuerin", Pfadart.Hell, "0.2 0.4 0.2 0.3 0.5", "jagt Hühner", "füttert die Kälber", "fährt heimlich Traktor", "übernimmt den Hof", "sitzt abends auf der Bank vor dem Hof"),
        P("Schriftsteller", Pfadart.Hell, "0.1 0.2 0.1 0.4 0.4", "brabbelt Geschichten", "schreibt Tagebuch", "veröffentlicht Gedichte in der Schülerzeitung", "schreibt einen Bestseller", "schreibt an seinem letzten Roman"),
        P("Hebamme", Pfadart.Hell, "0.2 0.3 0.3 0.6 0.5", "kommt selbst mitten in der Nacht zur Welt", "zieht Puppen auf", "hilft im Krankenhaus aus", "bringt tausend Kinder auf die Welt", "wird von ihren Kindern zum Geburtstag besucht"),
    };

    // "Mehr negative Pfade": vom Obdachlosen bis zum Mörder. Nur die Stationen, keine Einzelheiten.
    static readonly Lebenslauf[] Dunkle =
    {
        P("Obdachloser", Pfadart.Dunkel, "0 -0.3 -0.5 -0.7 -0.6", "schreit nächtelang", "wird von Heim zu Heim gereicht", "haut von zu Hause ab", "verliert Arbeit und Wohnung", "lebt unter einer Brücke"),
        P("Taschendiebin", Pfadart.Dunkel, "0 -0.2 -0.4 -0.5 -0.6", "greift nach allem", "klaut Kaugummis am Kiosk", "zieht Geldbörsen in der U-Bahn", "führt eine Diebesbande", "sitzt die dritte Haftstrafe ab"),
        P("Hochstapler", Pfadart.Dunkel, "0.1 0 -0.2 -0.3 -0.5", "lächelt jeden an", "schummelt bei jedem Spiel", "fälscht Zeugnisse", "verkauft Anteile an erfundenen Firmen", "lebt unter falschem Namen im Ausland"),
        P("Spielerin", Pfadart.Dunkel, "0 -0.1 -0.3 -0.6 -0.6", "schüttelt die Rassel", "verzockt das Taschengeld", "wettet heimlich auf Fußball", "verspielt das Haus", "verbringt die Tage im Wettbüro"),
        P("Trinker", Pfadart.Dunkel, "0 -0.4 -0.5 -0.7 -0.6", "weint, wenn es laut wird", "versteckt sich vor dem Streit der Eltern", "trinkt sich auf jeder Party weg", "verliert Führerschein und Familie", "sitzt jeden Tag in derselben Kneipe"),
        P("Dealerin", Pfadart.Dunkel, "0 -0.3 -0.4 -0.5 -0.7", "weint viel", "wächst zwischen Betonblöcken auf", "verkauft auf dem Schulhof", "kontrolliert ein ganzes Viertel", "wird im Gefängnis alt"),
        P("Schläger", Pfadart.Dunkel, "-0.1 -0.4 -0.6 -0.6 -0.5", "beißt andere Babys", "verprügelt Mitschüler", "schließt sich einer Gang an", "treibt Schutzgeld ein", "humpelt mit kaputten Knien durch die Stadt"),
        P("Einbrecherin", Pfadart.Dunkel, "0 -0.1 -0.3 -0.4 -0.5", "öffnet jede Schublade", "knackt das Fahrradschloss der Nachbarin", "steigt in Gartenlauben ein", "räumt Villen aus", "wird beim letzten Bruch erwischt"),
        P("Erpresser", Pfadart.Dunkel, "0 -0.2 -0.3 -0.5 -0.7", "hört alles mit", "petzt gegen Süßigkeiten", "sammelt peinliche Fotos", "erpresst einen Bürgermeister", "traut niemandem mehr"),
        P("Mörder", Pfadart.Dunkel, "0 -0.5 -0.7 -0.9 -0.8", "ist ein auffällig stilles Baby", "quält Insekten", "fällt durch eisige Kälte auf", "tötet aus Habgier", "sitzt lebenslang im Hochsicherheitstrakt"),
        P("Waffenhändlerin", Pfadart.Dunkel, "0 -0.1 -0.3 -0.6 -0.7", "spielt nur mit Spielzeugpistolen", "handelt auf dem Schulhof mit Böllern", "verkauft geschmuggelte Messer", "beliefert Bürgerkriege", "lebt bewacht auf einer Insel"),
        P("Tyrann", Pfadart.Dunkel, "-0.1 -0.3 -0.5 -0.6 -0.8", "brüllt alle an", "kommandiert die ganze Klasse herum", "führt eine radikale Jugendgruppe", "putscht sich an die Macht", "versteckt sich im Exil"),
        P("Heiratsschwindler", Pfadart.Dunkel, "0.1 0 -0.2 -0.4 -0.6", "lächelt Fremde an", "verteilt falsche Liebesbriefe", "bricht reihenweise Herzen", "heiratet reiche Witwen", "verliebt sich zu spät wirklich"),
        P("Brandstifterin", Pfadart.Dunkel, "0 -0.3 -0.5 -0.6 -0.5", "starrt in jede Kerze", "zündelt im Wald", "zündet Mülltonnen an", "legt Feuer für die Versicherung", "lebt unter Aufsicht im Heim"),
        P("Internetbetrüger", Pfadart.Dunkel, "0 -0.1 -0.3 -0.5 -0.6", "drückt auf jedes Handy", "knackt das Schul-WLAN", "verkauft gestohlene Passwörter", "betreibt falsche Onlineshops", "wird von einem jüngeren Betrüger ausgenommen"),
        P("Sektenführerin", Pfadart.Dunkel, "0.1 -0.1 -0.3 -0.5 -0.7", "will immer im Mittelpunkt stehen", "gründet einen Geheimclub", "predigt auf dem Marktplatz", "führt eine Sekte mit 300 Anhängern", "wird von allen Anhängern verlassen"),
        P("Bestechlicher Beamter", Pfadart.Dunkel, "0.1 0 -0.2 -0.4 -0.6", "lässt sich jeden Brei schmecken", "tauscht Hausaufgaben gegen Süßes", "schiebt Prüfungsfragen weiter", "verkauft Baugenehmigungen", "wartet auf den Prozess"),
        P("Schmugglerin", Pfadart.Dunkel, "0 -0.2 -0.3 -0.5 -0.5", "versteckt Essen in den Backen", "schmuggelt Comics in den Unterricht", "fährt Zigaretten über die Grenze", "schmuggelt ganze Lastwagen", "kennt jeden Grenzposten beim Namen"),
    };

    // Pfade, die sich unterwegs drehen: nach oben oder nach unten.
    static readonly Lebenslauf[] Wenden =
    {
        P("vom Häftling zum Sozialarbeiter", Pfadart.Wende, "0 -0.4 -0.7 0.3 0.6", "schreit viel", "prügelt sich auf dem Schulhof", "landet im Jugendgefängnis", "wird Sozialarbeiter", "holt Jugendliche von der Straße"),
        P("von der Straße zur Millionärin", Pfadart.Wende, "0 -0.3 -0.6 0.4 0.6", "wird vor einer Kirche gefunden", "wächst im Heim auf", "schläft auf der Straße", "baut eine Firma aus dem Nichts auf", "verschenkt ihr Vermögen"),
        P("gefallener Bankier", Pfadart.Wende, "0.3 0.5 0.6 -0.3 -0.5", "wird verwöhnt", "ist Klassenbester", "bekommt ein Stipendium", "verzockt das Geld der Kunden", "lebt von der Grundsicherung"),
        P("Spätzünderin", Pfadart.Wende, "0 -0.2 -0.3 0.4 0.6", "verschläft alles", "bleibt zweimal sitzen", "jobbt ziellos herum", "findet mit 40 die Malerei", "hat eine eigene Ausstellung"),
        P("vom Trinker zum Suchtberater", Pfadart.Wende, "0 -0.2 -0.6 -0.2 0.5", "ist ein fröhliches Baby", "wird viel allein gelassen", "trinkt jeden Abend", "wird trocken", "hilft anderen aus der Sucht"),
        P("Kinderstar", Pfadart.Wende, "0.3 0.7 0.2 -0.5 0.1", "lacht in die Kamera", "wird mit einem Werbespot berühmt", "wird von allen vergessen", "kämpft mit Schulden und Leere", "findet Ruhe in einer kleinen Theatergruppe"),
    };

    // Etwa jede zehnte Realität: völlig fremdartig.
    static readonly Lebenslauf[] Fremde =
    {
        P("Zählt in Farben", Pfadart.Fremd, "0.2 0.3 0 0.4 0.1", "ist eine einzelne Frequenz", "lernt die siebte Farbe", "teilt sich in zwei Gedanken", "färbt einen Mond um", "faltet sich in einen Ton zurück"),
        P("Ξ'thaar-Schwinger", Pfadart.Fremd, "0 0.2 -0.3 0.3 0.5", "schwingt in Moll", "summt im Takt der Gezeiten", "verliert kurz die Mitte", "trägt einen ganzen Schwarm", "verhallt in tausend Echos"),
        P("Kristallsänger von Qeth", Pfadart.Fremd, "0.1 0.3 0.4 0.2 0.3", "wächst eine Facette pro Jahrhundert", "singt den ersten Riss", "bricht Licht in neue Richtungen", "speichert die Erinnerung eines Sterns", "wird klar wie Wasser"),
        P("Wesen ohne Mitte", Pfadart.Fremd, "0 -0.2 0.1 -0.1 0.3", "ist überall ein wenig", "verwechselt Innen und Außen", "zieht sich auf einen Punkt zusammen", "existiert an drei Orten zugleich", "verteilt sich wieder"),
        P("Primzahlwanderin", Pfadart.Fremd, "0.2 0.1 0.3 0.4 0.2", "schläft in geraden Zahlen", "springt von Primzahl zu Primzahl", "entdeckt die Zahl zwischen zwei und drei", "wohnt in einer unendlichen Reihe", "rundet sich ab"),
        P("Spiegelschwarm Ψ", Pfadart.Fremd, "0 0.2 -0.2 0.4 0.1", "ist ein einzelnes Spiegelbild", "spiegelt den eigenen Schatten", "vergisst, wer zuerst da war", "spiegelt eine ganze Galaxie", "wird zum letzten Spiegelbild"),
        P("Жrrn, der Gezeitenträumer", Pfadart.Fremd, "0.1 0.1 0.2 -0.1 0.4", "träumt die erste Flut", "lernt rückwärts zu atmen", "verschiebt einen Ozean um eine Handbreite", "träumt für drei Planeten", "wird selbst zu Ebbe"),
        P("Ω-Zwischenraum", Pfadart.Fremd, "0 0 0 0 0", "liegt zwischen zwei Sekunden", "dehnt sich zu einer Minute", "füllt sich mit fremden Fragen", "wird zu einem Ort, an dem man wartet", "schließt sich lautlos"),
    };

    /// <summary>Zieht einen Lebenspfad: etwa 10 % fremd, 15 % mit Wende, 40 % dunkel, der Rest hell.</summary>
    public static Lebenslauf Zufall(Random r)
    {
        double w = r.NextDouble();
        var topf = w < 0.10 ? Fremde : w < 0.25 ? Wenden : w < 0.65 ? Dunkle : Helle;
        return topf[r.Next(topf.Length)];
    }

    // ------------------------------------------------------------ Ereignisse je Lebensphase

    static readonly string[][] GutesJePhase =
    {
        new[] { "Lernt laufen", "Sagt das erste Wort", "Schläft endlich durch", "Lacht zum ersten Mal laut" },
        new[] { "Findet einen besten Freund", "Bekommt ein Haustier", "Gewinnt das Sportfest", "Ein Sommer, der nie aufhören soll" },
        new[] { "Verliebt sich zum ersten Mal", "Besteht die Prüfung knapp", "Findet Freunde, die wirklich passen", "Darf zum ersten Mal allein verreisen" },
        new[] { "Bekommt die Stelle, auf die niemand gewettet hat", "Ein Kind wird geboren", "Ein Fremder hilft ohne Grund" },
        new[] { "Die Enkel kommen zu Besuch", "Ein ruhiger Morgen auf der Bank", "Ein alter Brief taucht wieder auf" },
    };

    static readonly string[][] SchlechtesJePhase =
    {
        new[] { "Bekommt hohes Fieber", "Zahnt die ganze Nacht", "Die Eltern streiten laut", "Fällt vom Sofa" },
        new[] { "Wird in der Schule gehänselt", "Bricht sich den Arm", "Der Hund läuft weg", "Die Eltern trennen sich" },
        new[] { "Liebeskummer", "Fliegt von der Schule", "Ein Gerücht macht die Runde", "Bekommt wochenlang Hausarrest" },
        new[] { "Verliert die Arbeit", "Eine Beziehung zerbricht", "Die Miete steigt schon wieder" },
        new[] { "Das Knie streikt", "Ein alter Weggefährte geht", "Die Brille ist schon wieder weg" },
    };

    static readonly string[] DunklesGutes = { "Kommt knapp davon", "Jemand glaubt trotz allem an diesen Menschen", "Die Polizei sucht an der falschen Stelle" };
    static readonly string[] DunklesSchlechtes = { "Die Polizei steht vor der Tür", "Ein alter Komplize taucht auf", "Eine Nacht in der Zelle", "Schulden bei den falschen Leuten" };

    static readonly string[] FremdesGutes =
    {
        "Drei Monde stehen kurz in einer Linie", "Ein Gedanke kehrt als Farbe zurück", "Die Schwerkraft summt in Dur",
        "Eine fremde Frequenz antwortet", "Ein Kristall wächst in die Vergangenheit",
    };
    static readonly string[] FremdesSchlechtes =
    {
        "Ein Ton verliert seine Farbe", "Die Zeit läuft kurz quer", "Eine Spiegelung kommt nicht zurück",
        "Ein Gedanke zerfällt in Primzahlen", "Das Licht vergisst eine Richtung",
    };

    /// <summary>
    /// Wählt den Text eines Ereignisses passend zu Pfad und Lebensphase. Gibt null zurück, wenn ein allgemeines
    /// Ereignis passt (die allgemeinen Ereignisse stehen in der Instanz).
    /// </summary>
    public string? Ereignistext(int phase, bool gut, Random r)
    {
        if (Art == Pfadart.Fremd) return Wahl(gut ? FremdesGutes : FremdesSchlechtes, r);
        if (Art == Pfadart.Dunkel && phase >= 2 && r.NextDouble() < 0.3) return Wahl(gut ? DunklesGutes : DunklesSchlechtes, r);
        if (phase == 0 || r.NextDouble() < 0.55) return Wahl(gut ? GutesJePhase[phase] : SchlechtesJePhase[phase], r);
        return null;
    }

    static string Wahl(string[] a, Random r) => a[r.Next(a.Length)];
}
