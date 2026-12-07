// Life paths: every reality lives a life course that develops in stages, from baby to the evening of life.
// Some paths are bright, many are dark, some turn along the way, and about every tenth reality
// is completely alien: there are neither babies nor life evenings, only phases for which we lack the words.
// The last phase is not always retirement: every path has several possible life evenings, and one is drawn.
namespace MindSim;

enum PathKind { Light, Dark, Turn, Alien }

/// <summary>
/// The setting someone currently lives in. It decides which events can happen:
/// for someone living on the street, nobody knocks on the door.
/// </summary>
enum Setting { Settled, Street, Criminal, Prison, Addiction, Power, Seclusion, Alien }

/// <summary>One possible last phase: where the life evening takes place ("in retirement", "in prison" …), what happens there and in which setting.</summary>
record LifeEnding(string Place, string Stage, Setting Setting);

/// <summary>
/// A life course with four fixed stages and several possible life evenings.
/// "Mood" is the basic coloring of the mindset in each of the five phases (−1 to +1).
/// </summary>
record LifeCourse(string Name, PathKind Kind, string[] Stages, LifeEnding[] Endings, double[] Mood, Setting[] Settings)
{
    // At which fraction of the lifespan the next stage begins.
    static readonly double[] Limits = { 0.07, 0.20, 0.32, 0.78 };

    static readonly string[] HumanPhases = { "Baby", "Kindheit", "Jugend", "Erwachsenenalter" };
    static readonly string[] AlienPhases = { "Keimung", "Ausstülpung", "Resonanz", "Vielfaltung" };

    public static int PhaseAt(int time, int lifespan)
    {
        double fraction = lifespan <= 0 ? 0 : (double)time / lifespan;
        int p = 0;
        while (p < Limits.Length && fraction >= Limits[p]) p++;
        return p;
    }

    public string PhaseName(int p, int ending)
    {
        if (p < 4) return (Kind == PathKind.Alien ? AlienPhases : HumanPhases)[p];
        var e = Endings[ending];
        return Kind == PathKind.Alien ? e.Place : e.Place == "in Rente" ? "Rente" : $"Lebensabend {e.Place}";
    }

    public string Stage(int p, int ending) => p < 4 ? Stages[p] : Endings[ending].Stage;

    /// <summary>What appears in the log on the transition into phase p.</summary>
    public string Transition(int p, int ending)
    {
        string glyphSet = Kind == PathKind.Alien ? $"faltet sich in die Phase {PhaseName(p, ending)}" : p switch
        {
            1 => "ist jetzt ein Kind",
            2 => "ist jetzt jugendlich",
            3 => "ist jetzt erwachsen",
            _ => Endings[ending].Place == "in Rente" ? "geht in Rente" : $"verbringt den Lebensabend {Endings[ending].Place}",
        };
        return $"{glyphSet}: {Stage(p, ending)}";
    }

    /// <summary>The setting in phase p (youth and adulthood come from the path, the life evening from the drawn ending).</summary>
    public Setting SettingAt(int p, int ending) =>
        Kind == PathKind.Alien ? Setting.Alien : p < 2 ? Setting.Settled : p < 4 ? Settings[p - 2] : Endings[ending].Setting;

    // Codes for the setting: B settled, S street, K criminal, G prison, U addiction, M power, R seclusion, F alien.
    static Setting SettingCode(char c) => c switch
    {
        'S' => Setting.Street, 'K' => Setting.Criminal, 'G' => Setting.Prison, 'U' => Setting.Addiction,
        'M' => Setting.Power, 'R' => Setting.Seclusion, 'F' => Setting.Alien, _ => Setting.Settled,
    };

    /// <summary>
    /// Builds a path: the setting in youth and adulthood (two codes, e.g. "KK"), four stages (baby to adult),
    /// then one or more life evenings in the format "place|what happens|setting".
    /// </summary>
    static LifeCourse Make(string name, PathKind kind, string mood, string settings, params string[] parts) => new(
        name, kind, parts[..4],
        parts[4..].Select(t => t.Split('|')).Select(t => new LifeEnding(t[0], t[1], SettingCode(t[2][0]))).ToArray(),
        mood.Split(' ').Select(s => double.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToArray(),
        settings.Select(SettingCode).ToArray());

    static readonly LifeCourse[] LightPaths =
    {
        Make("Musikerin", PathKind.Light, "0.2 0.3 0.4 0.5 0.4", "BB", "trommelt auf Kochtöpfen", "lernt Klavier", "spielt in einer Garagenband", "tourt mit der eigenen Band",
          "in Rente|gibt Klavierstunden im Dorf|B", "auf Tournee|spielt mit 80 noch immer jeden Abend|B", "am Meer|spielt Gitarre für die Möwen|R"),
        Make("Tischler", PathKind.Light, "0.1 0.3 0.3 0.4 0.5", "BB", "stapelt Bauklötze", "baut ein Baumhaus", "macht eine Tischlerlehre", "führt eine eigene Werkstatt",
          "in Rente|schnitzt Spielzeug für die Enkel|B", "in der Werkstatt|kann den Hobel nicht loslassen|B"),
        Make("Forscherin", PathKind.Light, "0.2 0.4 0.3 0.5 0.5", "BB", "untersucht alles mit dem Mund", "sammelt Steine und Käfer", "gewinnt einen Forschungswettbewerb", "entdeckt einen neuen Stern",
          "in Rente|schreibt ihre Erinnerungen auf|B", "im Labor|forscht weiter, ohne Gehalt|B", "in der Sternwarte|zeigt Kindern die Ringe des Saturn|B"),
        Make("Gärtner", PathKind.Light, "0.1 0.3 0.2 0.4 0.6", "BB", "isst Sand im Sandkasten", "pflanzt die erste Bohne", "jobbt in der Gärtnerei", "legt einen Schaugarten an",
          "in Rente|züchtet preisgekrönte Rosen|B", "im Schrebergarten|kennt jeden Regenwurm beim Namen|B"),
        Make("Programmiererin", PathKind.Light, "0.1 0.3 0.4 0.4 0.4", "BB", "drückt auf jede Taste", "baut Rennbahnen aus Klemmbausteinen", "schreibt das erste eigene Spiel", "gründet eine kleine Firma",
          "in Rente|bringt Senioren das Internet bei|B", "auf einer Insel|lebt vom Verkauf der Firma|R"),
        Make("Lehrer", PathKind.Light, "0.2 0.3 0.2 0.4 0.5", "BB", "plappert ohne Pause", "spielt Schule mit den Kuscheltieren", "gibt Nachhilfe", "unterrichtet an einer Dorfschule",
          "in Rente|wird von ehemaligen Schülern besucht|B", "im Ehrenamt|bringt Geflüchteten Deutsch bei|B"),
        Make("Reisende", PathKind.Light, "0.2 0.4 0.5 0.4 0.5", "BB", "krabbelt aus jedem Zimmer", "plant Weltreisen im Atlas", "trampt durch Europa", "lebt in fünf Ländern",
          "im Wohnmobil|ist immer noch unterwegs|B", "in einem Bergdorf|erzählt Geschichten von überall|B", "in Rente|sortiert Fotos aus fünfzig Jahren|B"),
        Make("Koch", PathKind.Light, "0.2 0.3 0.3 0.5 0.4", "BB", "matscht mit Brei", "backt Matschkuchen", "kocht für die ganze WG", "eröffnet ein kleines Restaurant",
          "in Rente|kocht sonntags für die ganze Familie|B", "in der eigenen Küche|steht mit 85 noch am Herd|B"),
        Make("Bergsteigerin", PathKind.Light, "0.1 0.4 0.4 0.5 0.3", "BB", "klettert aus dem Laufstall", "erklimmt jeden Baum", "macht den Kletterschein", "steht auf einem Achttausender",
          "in Rente|wandert gemütlich durch die Alpen|B", "auf einer Berghütte|bewirtet Wanderer|B"),
        Make("Landarzt", PathKind.Light, "0.1 0.3 0.3 0.5 0.5", "BB", "verbindet den Teddy", "spielt Doktor", "macht ein Praktikum im Krankenhaus", "arbeitet als Landarzt",
          "in Rente|hilft ehrenamtlich in der Praxis aus|B", "im Ausland|arbeitet in einem Krankenhaus ohne Strom|B"),
        Make("Bäuerin", PathKind.Light, "0.2 0.4 0.2 0.3 0.5", "BB", "jagt Hühner", "füttert die Kälber", "fährt heimlich Traktor", "übernimmt den Hof",
          "auf dem Hof|sitzt abends auf der Bank vor dem Hof|B", "im Altenteil|schaut den Enkeln beim Melken zu|B"),
        Make("Schriftsteller", PathKind.Light, "0.1 0.2 0.1 0.4 0.4", "BB", "brabbelt Geschichten", "schreibt Tagebuch", "veröffentlicht Gedichte in der Schülerzeitung", "schreibt einen Bestseller",
          "in Rente|schreibt an seinem letzten Roman|B", "in einer Hütte am See|schreibt nur noch für sich|R"),
        Make("Hebamme", PathKind.Light, "0.2 0.3 0.3 0.6 0.5", "BB", "kommt mitten in der Nacht zur Welt", "zieht Puppen auf", "hilft im Krankenhaus aus", "bringt tausend Kinder auf die Welt",
          "in Rente|wird von ihren Kindern zum Geburtstag besucht|B", "im Kloster|lebt still unter Nonnen|R"),
    };

    // "More negative paths": from the homeless person to the murderer. Only the stations, no details.
    static readonly LifeCourse[] DarkPaths =
    {
        Make("Obdachloser", PathKind.Dark, "0 -0.3 -0.5 -0.7 -0.6", "SS", "schreit nächtelang", "wird von Heim zu Heim gereicht", "haut von zu Hause ab", "verliert Arbeit und Wohnung",
          "auf der Straße|lebt unter einer Brücke|S", "im Obdachlosenheim|hat ein Bett und einen Hund|S", "in einer kleinen Wohnung|bekommt durch Zufall einen Schlüssel|B"),
        Make("Taschendiebin", PathKind.Dark, "0 -0.2 -0.4 -0.5 -0.6", "KK", "greift nach allem", "klaut Kaugummis am Kiosk", "zieht Geldbörsen in der U-Bahn", "führt eine Diebesbande",
          "im Gefängnis|sitzt die dritte Haftstrafe ab|G", "im Altersheim|klaut den anderen den Pudding|B"),
        Make("Hochstapler", PathKind.Dark, "0.1 0 -0.2 -0.3 -0.5", "KK", "lächelt jeden an", "schummelt bei jedem Spiel", "fälscht Zeugnisse", "verkauft Anteile an erfundenen Firmen",
          "unter falschem Namen|lebt im Ausland|K", "im Gefängnis|erzählt den Wärtern, er sei Graf|G"),
        Make("Spielerin", PathKind.Dark, "0 -0.1 -0.3 -0.6 -0.6", "UU", "schüttelt die Rassel", "verzockt das Taschengeld", "wettet heimlich auf Fußball", "verspielt das Haus",
          "im Wettbüro|verbringt dort die Tage|U", "in der Schuldnerberatung|zahlt jeden Monat ein bisschen ab|U"),
        Make("Trinker", PathKind.Dark, "0 -0.4 -0.5 -0.7 -0.6", "UU", "weint, wenn es laut wird", "versteckt sich vor dem Streit der Eltern", "trinkt sich auf jeder Party weg", "verliert Führerschein und Familie",
          "in der Stammkneipe|sitzt jeden Tag auf demselben Hocker|U", "im Pflegeheim|wird jeden Tag besucht, aber erkennt niemanden|R"),
        Make("Dealerin", PathKind.Dark, "0 -0.3 -0.4 -0.5 -0.7", "KK", "weint viel", "wächst zwischen Betonblöcken auf", "verkauft auf dem Schulhof", "kontrolliert ein ganzes Viertel",
          "im Gefängnis|wird hinter Gittern alt|G", "auf der Flucht|wechselt jedes Jahr das Land|K"),
        Make("Schläger", PathKind.Dark, "-0.1 -0.4 -0.6 -0.6 -0.5", "KK", "beißt andere Babys", "verprügelt Mitschüler", "schließt sich einer Gang an", "treibt Schutzgeld ein",
          "auf der Straße|humpelt mit kaputten Knien durch die Stadt|S", "im Gefängnis|ist dort der Älteste|G"),
        Make("Einbrecherin", PathKind.Dark, "0 -0.1 -0.3 -0.4 -0.5", "KK", "öffnet jede Schublade", "knackt das Fahrradschloss der Nachbarin", "steigt in Gartenlauben ein", "räumt Villen aus",
          "im Gefängnis|wurde beim letzten Bruch erwischt|G", "als Sicherheitsberaterin|zeigt Firmen, wie man Türen sichert|B"),
        Make("Erpresser", PathKind.Dark, "0 -0.2 -0.3 -0.5 -0.7", "KK", "hört alles mit", "petzt gegen Süßigkeiten", "sammelt peinliche Fotos", "erpresst einen Bürgermeister",
          "in einer abgeschlossenen Villa|traut niemandem mehr|R", "im Gefängnis|wird selbst erpresst|G"),
        Make("Mörder", PathKind.Dark, "0 -0.5 -0.7 -0.9 -0.8", "BK", "ist ein auffällig stilles Baby", "quält Insekten", "fällt durch eisige Kälte auf", "tötet aus Habgier",
          "im Hochsicherheitstrakt|sitzt lebenslang|G", "unentdeckt|lebt unauffällig in einer Kleinstadt|K", "in der Psychiatrie|bekommt jeden Tag dieselben Fragen|G"),
        Make("Waffenhändlerin", PathKind.Dark, "0 -0.1 -0.3 -0.6 -0.7", "KK", "spielt nur mit Spielzeugpistolen", "handelt auf dem Schulhof mit Böllern", "verkauft geschmuggelte Messer", "beliefert Bürgerkriege",
          "auf einer bewachten Insel|lebt hinter hohen Mauern|R", "vor Gericht|wartet seit Jahren auf das Urteil|G"),
        Make("Tyrann", PathKind.Dark, "-0.1 -0.3 -0.5 -0.6 -0.8", "MM", "brüllt alle an", "kommandiert die ganze Klasse herum", "führt eine radikale Jugendgruppe", "putscht sich an die Macht",
          "im Exil|versteckt sich vor dem eigenen Volk|R", "im Palast|lässt niemanden mehr herein|M", "vor einem internationalen Gericht|muss sich verantworten|G"),
        Make("Heiratsschwindler", PathKind.Dark, "0.1 0 -0.2 -0.4 -0.6", "KK", "lächelt Fremde an", "verteilt falsche Liebesbriefe", "bricht reihenweise Herzen", "heiratet reiche Witwen",
          "allein|verliebt sich zu spät wirklich|R", "an der Riviera|lebt vom Geld der dritten Ehefrau|R"),
        Make("Brandstifterin", PathKind.Dark, "0 -0.3 -0.5 -0.6 -0.5", "KK", "starrt in jede Kerze", "zündelt im Wald", "zündet Mülltonnen an", "legt Feuer für die Versicherung",
          "im Heim unter Aufsicht|darf keine Streichhölzer haben|G", "bei der freiwilligen Feuerwehr|kocht Kaffee für die Einsätze|B"),
        Make("Internetbetrüger", PathKind.Dark, "0 -0.1 -0.3 -0.5 -0.6", "KK", "drückt auf jedes Handy", "knackt das Schul-WLAN", "verkauft gestohlene Passwörter", "betreibt falsche Onlineshops",
          "pleite|wird von einem jüngeren Betrüger ausgenommen|S", "im Gefängnis|darf keinen Computer anfassen|G"),
        Make("Sektenführerin", PathKind.Dark, "0.1 -0.1 -0.3 -0.5 -0.7", "MM", "will immer im Mittelpunkt stehen", "gründet einen Geheimclub", "predigt auf dem Marktplatz", "führt eine Sekte mit 300 Anhängern",
          "allein auf dem Gelände|wurde von allen Anhängern verlassen|R", "im Kloster|sucht Ruhe statt Anhänger|R"),
        Make("Bestechlicher Beamter", PathKind.Dark, "0.1 0 -0.2 -0.4 -0.6", "BK", "lässt sich jeden Brei schmecken", "tauscht Hausaufgaben gegen Süßes", "schiebt Prüfungsfragen weiter", "verkauft Baugenehmigungen",
          "vor Gericht|wartet auf den Prozess|G", "in Frühpension|bekommt trotzdem volle Bezüge|B"),
        Make("Schmugglerin", PathKind.Dark, "0 -0.2 -0.3 -0.5 -0.5", "KK", "versteckt Essen in den Backen", "schmuggelt Comics in den Unterricht", "fährt Zigaretten über die Grenze", "schmuggelt ganze Lastwagen",
          "an der Grenze|kennt jeden Grenzposten beim Namen|K", "im Gefängnis|schmuggelt dort Kaffee|G"),
    };

    // Paths that turn along the way: upwards or downwards.
    static readonly LifeCourse[] TurnPaths =
    {
        Make("vom Häftling zum Sozialarbeiter", PathKind.Turn, "0 -0.4 -0.7 0.3 0.6", "GB", "schreit viel", "prügelt sich auf dem Schulhof", "landet im Jugendgefängnis", "wird Sozialarbeiter",
          "in Rente|holt noch immer Jugendliche von der Straße|B", "im Jugendzentrum|ist dort der Opa für alle|B"),
        Make("von der Straße zur Millionärin", PathKind.Turn, "0 -0.3 -0.6 0.4 0.6", "SB", "wird vor einer Kirche gefunden", "wächst im Heim auf", "schläft auf der Straße", "baut eine Firma aus dem Nichts auf",
          "in einer Stiftung|verschenkt ihr Vermögen|B", "auf der Straße|lebt freiwillig wieder dort, mit vollem Konto|S"),
        Make("gefallener Bankier", PathKind.Turn, "0.3 0.5 0.6 -0.3 -0.5", "BK", "wird verwöhnt", "ist Klassenbester", "bekommt ein Stipendium", "verzockt das Geld der Kunden",
          "von der Grundsicherung|lebt in einer kleinen Wohnung|S", "auf der Straße|schläft am Bahnhof neben der alten Bank|S"),
        Make("Spätzünderin", PathKind.Turn, "0 -0.2 -0.3 0.4 0.6", "BB", "verschläft alles", "bleibt zweimal sitzen", "jobbt ziellos herum", "findet mit 40 die Malerei",
          "im Atelier|hat ihre erste eigene Ausstellung|B", "in Rente|malt jeden Morgen den Sonnenaufgang|B"),
        Make("vom Trinker zum Suchtberater", PathKind.Turn, "0 -0.2 -0.6 -0.2 0.5", "UB", "ist ein fröhliches Baby", "wird viel allein gelassen", "trinkt jeden Abend", "wird trocken",
          "in der Beratungsstelle|hilft anderen aus der Sucht|B", "in Rente|feiert 30 Jahre ohne Alkohol|B"),
        Make("Kinderstar", PathKind.Turn, "0.3 0.7 0.2 -0.5 0.1", "BU", "lacht in die Kamera", "wird mit einem Werbespot berühmt", "wird von allen vergessen", "kämpft mit Schulden und Leere",
          "bei einer kleinen Theatergruppe|findet dort Ruhe|B", "in einer Talkshow|erzählt zum hundertsten Mal von damals|B"),
        Make("Mönch nach dem Gefängnis", PathKind.Turn, "0 -0.3 -0.6 -0.2 0.6", "KG", "schreit die ganze Nacht", "stiehlt aus der Kollekte", "landet für Jahre im Gefängnis", "findet dort zur Stille",
          "im Kloster|läutet jeden Morgen die Glocke|R", "in einer Einsiedelei|spricht nur noch mit den Vögeln|R"),
    };

    // About every tenth reality: completely alien. Its last phases have names of their own.
    static readonly LifeCourse[] AlienPaths =
    {
        Make("Zählt in Farben", PathKind.Alien, "0.2 0.3 0 0.4 0.1", "FF", "ist eine einzelne Frequenz", "lernt die siebte Farbe", "teilt sich in zwei Gedanken", "färbt einen Mond um",
          "Rückfaltung|faltet sich in einen Ton zurück|F", "Weißwerdung|enthält auf einmal alle Farben|F"),
        Make("Ξ'thaar-Schwinger", PathKind.Alien, "0 0.2 -0.3 0.3 0.5", "FF", "schwingt in Moll", "summt im Takt der Gezeiten", "verliert kurz die Mitte", "trägt einen ganzen Schwarm",
          "Verhallen|verhallt in tausend Echos|F", "Stillstand|schwingt nur noch in Gedanken|F"),
        Make("Kristallsänger von Qeth", PathKind.Alien, "0.1 0.3 0.4 0.2 0.3", "FF", "wächst eine Facette pro Jahrhundert", "singt den ersten Riss", "bricht Licht in neue Richtungen", "speichert die Erinnerung eines Sterns",
          "Klarwerdung|wird klar wie Wasser|F", "Zersingen|zerfällt in einen letzten Akkord|F"),
        Make("Wesen ohne Mitte", PathKind.Alien, "0 -0.2 0.1 -0.1 0.3", "FF", "ist überall ein wenig", "verwechselt Innen und Außen", "zieht sich auf einen Punkt zusammen", "existiert an drei Orten zugleich",
          "Verteilung|verteilt sich wieder|F", "Mittewerdung|findet am Ende doch eine Mitte|F"),
        Make("Primzahlwanderin", PathKind.Alien, "0.2 0.1 0.3 0.4 0.2", "FF", "schläft in geraden Zahlen", "springt von Primzahl zu Primzahl", "entdeckt die Zahl zwischen zwei und drei", "wohnt in einer unendlichen Reihe",
          "Abrundung|rundet sich ab|F", "Grenzwert|nähert sich der Eins und erreicht sie nie|F"),
        Make("Spiegelschwarm Ψ", PathKind.Alien, "0 0.2 -0.2 0.4 0.1", "FF", "ist ein einzelnes Spiegelbild", "spiegelt den eigenen Schatten", "vergisst, wer zuerst da war", "spiegelt eine ganze Galaxie",
          "Letztbild|wird zum letzten Spiegelbild|F", "Blindwerden|spiegelt nur noch Dunkelheit|F"),
        Make("Жrrn, der Gezeitenträumer", PathKind.Alien, "0.1 0.1 0.2 -0.1 0.4", "FF", "träumt die erste Flut", "lernt rückwärts zu atmen", "verschiebt einen Ozean um eine Handbreite", "träumt für drei Planeten",
          "Ebbe|wird selbst zu Ebbe|F", "Springflut|träumt ein letztes Mal alles auf einmal|F"),
        Make("Ω-Zwischenraum", PathKind.Alien, "0 0 0 0 0", "FF", "liegt zwischen zwei Sekunden", "dehnt sich zu einer Minute", "füllt sich mit fremden Fragen", "wird zu einem Ort, an dem man wartet",
          "Schließung|schließt sich lautlos|F", "Öffnung|wird zur Tür für etwas Neues|F"),
    };

    /// <summary>Draws a life path: about 10 % alien, 15 % with a turn, 40 % dark, the rest bright.</summary>
    public static LifeCourse Pick(Random r)
    {
        double w = r.NextDouble();
        var pool = w < 0.10 ? AlienPaths : w < 0.25 ? TurnPaths : w < 0.65 ? DarkPaths : LightPaths;
        return pool[r.Next(pool.Length)];
    }

    /// <summary>Your own reality has no predetermined path and no life phases.</summary>
    public static readonly LifeCourse You = new("du", PathKind.Light, new[] { "", "", "", "" }, new[] { new LifeEnding("", "", Setting.Settled) },
        new double[] { 0, 0, 0, 0, 0 }, new[] { Setting.Settled, Setting.Settled });

    // ------------------------------------------------------------ events per life phase

    static readonly string[][] GoodEventsByPhase =
    {
        new[] { "Lernt laufen", "Sagt das erste Wort", "Schläft endlich durch", "Lacht zum ersten Mal laut" },
        new[] { "Findet einen besten Freund", "Bekommt ein Haustier", "Gewinnt das Sportfest", "Ein Sommer, der nie aufhören soll" },
        new[] { "Verliebt sich zum ersten Mal", "Besteht die Prüfung knapp", "Findet Freunde, die wirklich passen", "Darf zum ersten Mal allein verreisen" },
        new[] { "Bekommt die Stelle, auf die niemand gewettet hat", "Ein Kind wird geboren", "Ein Fremder hilft ohne Grund" },
        new[] { "Besuch von jemandem, den man lange nicht gesehen hat", "Ein ruhiger Morgen auf der Bank", "Ein alter Brief taucht wieder auf" },
    };

    static readonly string[][] BadEventsByPhase =
    {
        new[] { "Bekommt hohes Fieber", "Zahnt die ganze Nacht", "Die Eltern streiten laut", "Fällt vom Sofa" },
        new[] { "Wird in der Schule gehänselt", "Bricht sich den Arm", "Der Hund läuft weg", "Die Eltern trennen sich" },
        new[] { "Liebeskummer", "Fliegt von der Schule", "Ein Gerücht macht die Runde", "Bekommt wochenlang Hausarrest" },
        new[] { "Verliert die Arbeit", "Eine Beziehung zerbricht", "Die Miete steigt schon wieder" },
        new[] { "Das Knie streikt", "Ein alter Weggefährte geht", "Die Brille ist schon wieder weg" },
    };

    // Events per setting. Only the settled setting uses the general events ("A door opens …").
    static readonly Dictionary<Setting, (string[] Good, string[] Bad)> SettingEvents = new()
    {
        [Setting.Street] = (
            new[] { "Jemand schenkt einen warmen Kaffee", "Findet einen trockenen Schlafplatz", "Ein Hund weicht nicht mehr von der Seite",
                    "Die Suppenküche hat heute Nachschlag", "Ein Passant bleibt stehen und hört zu", "Findet einen Schlafsack in der Kleiderkammer" },
            new[] { "Wird vom Bahnhof verscheucht", "Der Schlafsack wird gestohlen", "Eine eiskalte Nacht", "Die Notunterkunft ist voll",
                    "Wird angepöbelt", "Die Ausweispapiere gehen verloren" }),
        [Setting.Criminal] = (
            new[] { "Kommt knapp davon", "Ein Ding läuft glatt", "Die Polizei sucht an der falschen Stelle", "Ein Komplize hält dicht", "Ein großer Fang" },
            new[] { "Die Polizei steht vor der Tür", "Ein Komplize packt aus", "Eine Nacht in der Zelle", "Schulden bei den falschen Leuten", "Die Beute ist wertlos" }),
        [Setting.Prison] = (
            new[] { "Ein Brief von draußen", "Darf in die Werkstatt", "Hofgang in der Sonne", "Ein Mithäftling wird zum Freund", "Lernt in der Zelle ein Instrument" },
            new[] { "Wird verlegt", "Die vorzeitige Entlassung wird abgelehnt", "Streit beim Essen", "Niemand kommt zur Besuchszeit", "Tage in Einzelhaft" }),
        [Setting.Addiction] = (
            new[] { "Ein klarer Morgen", "Jemand streckt die Hand aus", "Eine Woche durchgehalten", "Ein alter Freund ruft an" },
            new[] { "Rückfall", "Das Geld ist schon wieder weg", "Wacht auf und weiß nicht, wo", "Die Familie geht nicht mehr ans Telefon", "Mahnung im Briefkasten" }),
        [Setting.Power] = (
            new[] { "Die Gefolgschaft wächst", "Ein Rivale verschwindet von der Bühne", "Ein Plan geht auf", "Eine Rede reißt alle mit" },
            new[] { "Ein Vertrauter verrät alles", "Die Presse gräbt nach", "Proteste auf der Straße", "Ein Gerücht über Verrat macht die Runde" }),
        [Setting.Seclusion] = (
            new[] { "Ein stiller Morgen", "Ein Brief aus der alten Welt", "Der Garten trägt Früchte", "Ein Vogel kommt jeden Tag wieder" },
            new[] { "Ein langer, einsamer Winter", "Die Vergangenheit holt einen ein", "Niemand schreibt mehr", "Das Dach ist undicht" }),
        [Setting.Alien] = (
            new[] { "Drei Monde stehen kurz in einer Linie", "Ein Gedanke kehrt als Farbe zurück", "Die Schwerkraft summt in Dur",
                    "Eine fremde Frequenz antwortet", "Ein Kristall wächst in die Vergangenheit" },
            new[] { "Ein Ton verliert seine Farbe", "Die Zeit läuft kurz quer", "Eine Spiegelung kommt nicht zurück",
                    "Ein Gedanke zerfällt in Primzahlen", "Das Licht vergisst eine Richtung" }),
    };

    /// <summary>
    /// Chooses the text of an event matching path, life phase and setting. Returns null if a general
    /// event fits (the general events live in the reality and belong to the settled setting).
    /// </summary>
    public string? EventText(int phase, int ending, bool good, Random r)
    {
        var settings = SettingAt(phase, ending);
        if (settings != Setting.Settled)
        {
            var (g, s) = SettingEvents[settings];
            return Choose(good ? g : s, r);
        }
        if (phase == 0 || r.NextDouble() < 0.55) return Choose(good ? GoodEventsByPhase[phase] : BadEventsByPhase[phase], r);
        return null;
    }

    static string Choose(string[] a, Random r) => a[r.Next(a.Length)];
}
