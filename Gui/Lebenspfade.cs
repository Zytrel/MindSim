// Lebenspfade: Jede Realität lebt einen Lebenslauf, der sich in Stufen entwickelt, von Baby bis zum Lebensabend.
// Manche Pfade sind hell, viele sind dunkel, manche drehen sich unterwegs, und etwa jede zehnte Realität
// ist völlig fremdartig: Dort gibt es weder Babys noch Lebensabende, nur Phasen, für die uns die Wörter fehlen.
// Die letzte Phase ist nicht immer die Rente: Jeder Pfad hat mehrere mögliche Lebensabende, einer wird ausgelost.
namespace MindSim;

enum Pfadart { Hell, Dunkel, Wende, Fremd }

/// <summary>
/// Das Umfeld, in dem jemand gerade lebt. Es entscheidet, welche Ereignisse passieren können:
/// Bei jemandem, der auf der Straße lebt, klopft niemand an die Tür.
/// </summary>
enum Milieu { Buergerlich, Strasse, Kriminell, Gefaengnis, Sucht, Macht, Rueckzug, Fremd }

/// <summary>Eine mögliche letzte Phase: wo der Lebensabend stattfindet ("in Rente", "im Gefängnis" …), was dort geschieht und in welchem Umfeld.</summary>
record Lebensende(string Ort, string Stufe, Milieu Milieu);

/// <summary>
/// Ein Lebenslauf mit vier festen Stufen und mehreren möglichen Lebensabenden.
/// "Stimmung" ist die Grundfärbung des Mindsets in jeder der fünf Phasen (−1 bis +1).
/// </summary>
record Lebenslauf(string Name, Pfadart Art, string[] Stufen, Lebensende[] Enden, double[] Stimmung, Milieu[] Milieus)
{
    // Ab welchem Anteil der Lebensdauer die nächste Stufe beginnt.
    static readonly double[] Grenzen = { 0.07, 0.20, 0.32, 0.78 };

    static readonly string[] Menschenphasen = { "Baby", "Kindheit", "Jugend", "Erwachsenenalter" };
    static readonly string[] Fremdphasen = { "Keimung", "Ausstülpung", "Resonanz", "Vielfaltung" };

    public static int PhaseBei(int zeit, int lebensdauer)
    {
        double anteil = lebensdauer <= 0 ? 0 : (double)zeit / lebensdauer;
        int p = 0;
        while (p < Grenzen.Length && anteil >= Grenzen[p]) p++;
        return p;
    }

    public string PhaseName(int p, int ende)
    {
        if (p < 4) return (Art == Pfadart.Fremd ? Fremdphasen : Menschenphasen)[p];
        var e = Enden[ende];
        return Art == Pfadart.Fremd ? e.Ort : e.Ort == "in Rente" ? "Rente" : $"Lebensabend {e.Ort}";
    }

    public string Stufe(int p, int ende) => p < 4 ? Stufen[p] : Enden[ende].Stufe;

    /// <summary>Was beim Übergang in die Phase p im Protokoll steht.</summary>
    public string Uebergang(int p, int ende)
    {
        string satz = Art == Pfadart.Fremd ? $"faltet sich in die Phase {PhaseName(p, ende)}" : p switch
        {
            1 => "ist jetzt ein Kind",
            2 => "ist jetzt jugendlich",
            3 => "ist jetzt erwachsen",
            _ => Enden[ende].Ort == "in Rente" ? "geht in Rente" : $"verbringt den Lebensabend {Enden[ende].Ort}",
        };
        return $"{satz}: {Stufe(p, ende)}";
    }

    /// <summary>Das Umfeld in Phase p (Jugend und Erwachsenenalter kommen vom Pfad, der Lebensabend vom ausgelosten Ende).</summary>
    public Milieu MilieuIn(int p, int ende) =>
        Art == Pfadart.Fremd ? Milieu.Fremd : p < 2 ? Milieu.Buergerlich : p < 4 ? Milieus[p - 2] : Enden[ende].Milieu;

    // Kürzel für das Umfeld: B bürgerlich, S Straße, K kriminell, G Gefängnis, U Sucht, M Macht, R Rückzug, F fremd.
    static Milieu M(char c) => c switch
    {
        'S' => Milieu.Strasse, 'K' => Milieu.Kriminell, 'G' => Milieu.Gefaengnis, 'U' => Milieu.Sucht,
        'M' => Milieu.Macht, 'R' => Milieu.Rueckzug, 'F' => Milieu.Fremd, _ => Milieu.Buergerlich,
    };

    /// <summary>
    /// Baut einen Pfad: das Umfeld in Jugend und Erwachsenenalter (zwei Kürzel, etwa "KK"), vier Stufen (Baby bis Erwachsen),
    /// danach ein oder mehrere Lebensabende im Format "Ort|was geschieht|Umfeld".
    /// </summary>
    static Lebenslauf P(string name, Pfadart art, string stimmung, string umfeld, params string[] teile) => new(
        name, art, teile[..4],
        teile[4..].Select(t => t.Split('|')).Select(t => new Lebensende(t[0], t[1], M(t[2][0]))).ToArray(),
        stimmung.Split(' ').Select(s => double.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToArray(),
        umfeld.Select(M).ToArray());

    static readonly Lebenslauf[] Helle =
    {
        P("Musikerin", Pfadart.Hell, "0.2 0.3 0.4 0.5 0.4", "BB", "trommelt auf Kochtöpfen", "lernt Klavier", "spielt in einer Garagenband", "tourt mit der eigenen Band",
          "in Rente|gibt Klavierstunden im Dorf|B", "auf Tournee|spielt mit 80 noch immer jeden Abend|B", "am Meer|spielt Gitarre für die Möwen|R"),
        P("Tischler", Pfadart.Hell, "0.1 0.3 0.3 0.4 0.5", "BB", "stapelt Bauklötze", "baut ein Baumhaus", "macht eine Tischlerlehre", "führt eine eigene Werkstatt",
          "in Rente|schnitzt Spielzeug für die Enkel|B", "in der Werkstatt|kann den Hobel nicht loslassen|B"),
        P("Forscherin", Pfadart.Hell, "0.2 0.4 0.3 0.5 0.5", "BB", "untersucht alles mit dem Mund", "sammelt Steine und Käfer", "gewinnt einen Forschungswettbewerb", "entdeckt einen neuen Stern",
          "in Rente|schreibt ihre Erinnerungen auf|B", "im Labor|forscht weiter, ohne Gehalt|B", "in der Sternwarte|zeigt Kindern die Ringe des Saturn|B"),
        P("Gärtner", Pfadart.Hell, "0.1 0.3 0.2 0.4 0.6", "BB", "isst Sand im Sandkasten", "pflanzt die erste Bohne", "jobbt in der Gärtnerei", "legt einen Schaugarten an",
          "in Rente|züchtet preisgekrönte Rosen|B", "im Schrebergarten|kennt jeden Regenwurm beim Namen|B"),
        P("Programmiererin", Pfadart.Hell, "0.1 0.3 0.4 0.4 0.4", "BB", "drückt auf jede Taste", "baut Rennbahnen aus Klemmbausteinen", "schreibt das erste eigene Spiel", "gründet eine kleine Firma",
          "in Rente|bringt Senioren das Internet bei|B", "auf einer Insel|lebt vom Verkauf der Firma|R"),
        P("Lehrer", Pfadart.Hell, "0.2 0.3 0.2 0.4 0.5", "BB", "plappert ohne Pause", "spielt Schule mit den Kuscheltieren", "gibt Nachhilfe", "unterrichtet an einer Dorfschule",
          "in Rente|wird von ehemaligen Schülern besucht|B", "im Ehrenamt|bringt Geflüchteten Deutsch bei|B"),
        P("Reisende", Pfadart.Hell, "0.2 0.4 0.5 0.4 0.5", "BB", "krabbelt aus jedem Zimmer", "plant Weltreisen im Atlas", "trampt durch Europa", "lebt in fünf Ländern",
          "im Wohnmobil|ist immer noch unterwegs|B", "in einem Bergdorf|erzählt Geschichten von überall|B", "in Rente|sortiert Fotos aus fünfzig Jahren|B"),
        P("Koch", Pfadart.Hell, "0.2 0.3 0.3 0.5 0.4", "BB", "matscht mit Brei", "backt Matschkuchen", "kocht für die ganze WG", "eröffnet ein kleines Restaurant",
          "in Rente|kocht sonntags für die ganze Familie|B", "in der eigenen Küche|steht mit 85 noch am Herd|B"),
        P("Bergsteigerin", Pfadart.Hell, "0.1 0.4 0.4 0.5 0.3", "BB", "klettert aus dem Laufstall", "erklimmt jeden Baum", "macht den Kletterschein", "steht auf einem Achttausender",
          "in Rente|wandert gemütlich durch die Alpen|B", "auf einer Berghütte|bewirtet Wanderer|B"),
        P("Landarzt", Pfadart.Hell, "0.1 0.3 0.3 0.5 0.5", "BB", "verbindet den Teddy", "spielt Doktor", "macht ein Praktikum im Krankenhaus", "arbeitet als Landarzt",
          "in Rente|hilft ehrenamtlich in der Praxis aus|B", "im Ausland|arbeitet in einem Krankenhaus ohne Strom|B"),
        P("Bäuerin", Pfadart.Hell, "0.2 0.4 0.2 0.3 0.5", "BB", "jagt Hühner", "füttert die Kälber", "fährt heimlich Traktor", "übernimmt den Hof",
          "auf dem Hof|sitzt abends auf der Bank vor dem Hof|B", "im Altenteil|schaut den Enkeln beim Melken zu|B"),
        P("Schriftsteller", Pfadart.Hell, "0.1 0.2 0.1 0.4 0.4", "BB", "brabbelt Geschichten", "schreibt Tagebuch", "veröffentlicht Gedichte in der Schülerzeitung", "schreibt einen Bestseller",
          "in Rente|schreibt an seinem letzten Roman|B", "in einer Hütte am See|schreibt nur noch für sich|R"),
        P("Hebamme", Pfadart.Hell, "0.2 0.3 0.3 0.6 0.5", "BB", "kommt mitten in der Nacht zur Welt", "zieht Puppen auf", "hilft im Krankenhaus aus", "bringt tausend Kinder auf die Welt",
          "in Rente|wird von ihren Kindern zum Geburtstag besucht|B", "im Kloster|lebt still unter Nonnen|R"),
    };

    // "Mehr negative Pfade": vom Obdachlosen bis zum Mörder. Nur die Stationen, keine Einzelheiten.
    static readonly Lebenslauf[] Dunkle =
    {
        P("Obdachloser", Pfadart.Dunkel, "0 -0.3 -0.5 -0.7 -0.6", "SS", "schreit nächtelang", "wird von Heim zu Heim gereicht", "haut von zu Hause ab", "verliert Arbeit und Wohnung",
          "auf der Straße|lebt unter einer Brücke|S", "im Obdachlosenheim|hat ein Bett und einen Hund|S", "in einer kleinen Wohnung|bekommt durch Zufall einen Schlüssel|B"),
        P("Taschendiebin", Pfadart.Dunkel, "0 -0.2 -0.4 -0.5 -0.6", "KK", "greift nach allem", "klaut Kaugummis am Kiosk", "zieht Geldbörsen in der U-Bahn", "führt eine Diebesbande",
          "im Gefängnis|sitzt die dritte Haftstrafe ab|G", "im Altersheim|klaut den anderen den Pudding|B"),
        P("Hochstapler", Pfadart.Dunkel, "0.1 0 -0.2 -0.3 -0.5", "KK", "lächelt jeden an", "schummelt bei jedem Spiel", "fälscht Zeugnisse", "verkauft Anteile an erfundenen Firmen",
          "unter falschem Namen|lebt im Ausland|K", "im Gefängnis|erzählt den Wärtern, er sei Graf|G"),
        P("Spielerin", Pfadart.Dunkel, "0 -0.1 -0.3 -0.6 -0.6", "UU", "schüttelt die Rassel", "verzockt das Taschengeld", "wettet heimlich auf Fußball", "verspielt das Haus",
          "im Wettbüro|verbringt dort die Tage|U", "in der Schuldnerberatung|zahlt jeden Monat ein bisschen ab|U"),
        P("Trinker", Pfadart.Dunkel, "0 -0.4 -0.5 -0.7 -0.6", "UU", "weint, wenn es laut wird", "versteckt sich vor dem Streit der Eltern", "trinkt sich auf jeder Party weg", "verliert Führerschein und Familie",
          "in der Stammkneipe|sitzt jeden Tag auf demselben Hocker|U", "im Pflegeheim|wird jeden Tag besucht, aber erkennt niemanden|R"),
        P("Dealerin", Pfadart.Dunkel, "0 -0.3 -0.4 -0.5 -0.7", "KK", "weint viel", "wächst zwischen Betonblöcken auf", "verkauft auf dem Schulhof", "kontrolliert ein ganzes Viertel",
          "im Gefängnis|wird hinter Gittern alt|G", "auf der Flucht|wechselt jedes Jahr das Land|K"),
        P("Schläger", Pfadart.Dunkel, "-0.1 -0.4 -0.6 -0.6 -0.5", "KK", "beißt andere Babys", "verprügelt Mitschüler", "schließt sich einer Gang an", "treibt Schutzgeld ein",
          "auf der Straße|humpelt mit kaputten Knien durch die Stadt|S", "im Gefängnis|ist dort der Älteste|G"),
        P("Einbrecherin", Pfadart.Dunkel, "0 -0.1 -0.3 -0.4 -0.5", "KK", "öffnet jede Schublade", "knackt das Fahrradschloss der Nachbarin", "steigt in Gartenlauben ein", "räumt Villen aus",
          "im Gefängnis|wurde beim letzten Bruch erwischt|G", "als Sicherheitsberaterin|zeigt Firmen, wie man Türen sichert|B"),
        P("Erpresser", Pfadart.Dunkel, "0 -0.2 -0.3 -0.5 -0.7", "KK", "hört alles mit", "petzt gegen Süßigkeiten", "sammelt peinliche Fotos", "erpresst einen Bürgermeister",
          "in einer abgeschlossenen Villa|traut niemandem mehr|R", "im Gefängnis|wird selbst erpresst|G"),
        P("Mörder", Pfadart.Dunkel, "0 -0.5 -0.7 -0.9 -0.8", "BK", "ist ein auffällig stilles Baby", "quält Insekten", "fällt durch eisige Kälte auf", "tötet aus Habgier",
          "im Hochsicherheitstrakt|sitzt lebenslang|G", "unentdeckt|lebt unauffällig in einer Kleinstadt|K", "in der Psychiatrie|bekommt jeden Tag dieselben Fragen|G"),
        P("Waffenhändlerin", Pfadart.Dunkel, "0 -0.1 -0.3 -0.6 -0.7", "KK", "spielt nur mit Spielzeugpistolen", "handelt auf dem Schulhof mit Böllern", "verkauft geschmuggelte Messer", "beliefert Bürgerkriege",
          "auf einer bewachten Insel|lebt hinter hohen Mauern|R", "vor Gericht|wartet seit Jahren auf das Urteil|G"),
        P("Tyrann", Pfadart.Dunkel, "-0.1 -0.3 -0.5 -0.6 -0.8", "MM", "brüllt alle an", "kommandiert die ganze Klasse herum", "führt eine radikale Jugendgruppe", "putscht sich an die Macht",
          "im Exil|versteckt sich vor dem eigenen Volk|R", "im Palast|lässt niemanden mehr herein|M", "vor einem internationalen Gericht|muss sich verantworten|G"),
        P("Heiratsschwindler", Pfadart.Dunkel, "0.1 0 -0.2 -0.4 -0.6", "KK", "lächelt Fremde an", "verteilt falsche Liebesbriefe", "bricht reihenweise Herzen", "heiratet reiche Witwen",
          "allein|verliebt sich zu spät wirklich|R", "an der Riviera|lebt vom Geld der dritten Ehefrau|R"),
        P("Brandstifterin", Pfadart.Dunkel, "0 -0.3 -0.5 -0.6 -0.5", "KK", "starrt in jede Kerze", "zündelt im Wald", "zündet Mülltonnen an", "legt Feuer für die Versicherung",
          "im Heim unter Aufsicht|darf keine Streichhölzer haben|G", "bei der freiwilligen Feuerwehr|kocht Kaffee für die Einsätze|B"),
        P("Internetbetrüger", Pfadart.Dunkel, "0 -0.1 -0.3 -0.5 -0.6", "KK", "drückt auf jedes Handy", "knackt das Schul-WLAN", "verkauft gestohlene Passwörter", "betreibt falsche Onlineshops",
          "pleite|wird von einem jüngeren Betrüger ausgenommen|S", "im Gefängnis|darf keinen Computer anfassen|G"),
        P("Sektenführerin", Pfadart.Dunkel, "0.1 -0.1 -0.3 -0.5 -0.7", "MM", "will immer im Mittelpunkt stehen", "gründet einen Geheimclub", "predigt auf dem Marktplatz", "führt eine Sekte mit 300 Anhängern",
          "allein auf dem Gelände|wurde von allen Anhängern verlassen|R", "im Kloster|sucht Ruhe statt Anhänger|R"),
        P("Bestechlicher Beamter", Pfadart.Dunkel, "0.1 0 -0.2 -0.4 -0.6", "BK", "lässt sich jeden Brei schmecken", "tauscht Hausaufgaben gegen Süßes", "schiebt Prüfungsfragen weiter", "verkauft Baugenehmigungen",
          "vor Gericht|wartet auf den Prozess|G", "in Frühpension|bekommt trotzdem volle Bezüge|B"),
        P("Schmugglerin", Pfadart.Dunkel, "0 -0.2 -0.3 -0.5 -0.5", "KK", "versteckt Essen in den Backen", "schmuggelt Comics in den Unterricht", "fährt Zigaretten über die Grenze", "schmuggelt ganze Lastwagen",
          "an der Grenze|kennt jeden Grenzposten beim Namen|K", "im Gefängnis|schmuggelt dort Kaffee|G"),
    };

    // Pfade, die sich unterwegs drehen: nach oben oder nach unten.
    static readonly Lebenslauf[] Wenden =
    {
        P("vom Häftling zum Sozialarbeiter", Pfadart.Wende, "0 -0.4 -0.7 0.3 0.6", "GB", "schreit viel", "prügelt sich auf dem Schulhof", "landet im Jugendgefängnis", "wird Sozialarbeiter",
          "in Rente|holt noch immer Jugendliche von der Straße|B", "im Jugendzentrum|ist dort der Opa für alle|B"),
        P("von der Straße zur Millionärin", Pfadart.Wende, "0 -0.3 -0.6 0.4 0.6", "SB", "wird vor einer Kirche gefunden", "wächst im Heim auf", "schläft auf der Straße", "baut eine Firma aus dem Nichts auf",
          "in einer Stiftung|verschenkt ihr Vermögen|B", "auf der Straße|lebt freiwillig wieder dort, mit vollem Konto|S"),
        P("gefallener Bankier", Pfadart.Wende, "0.3 0.5 0.6 -0.3 -0.5", "BK", "wird verwöhnt", "ist Klassenbester", "bekommt ein Stipendium", "verzockt das Geld der Kunden",
          "von der Grundsicherung|lebt in einer kleinen Wohnung|S", "auf der Straße|schläft am Bahnhof neben der alten Bank|S"),
        P("Spätzünderin", Pfadart.Wende, "0 -0.2 -0.3 0.4 0.6", "BB", "verschläft alles", "bleibt zweimal sitzen", "jobbt ziellos herum", "findet mit 40 die Malerei",
          "im Atelier|hat ihre erste eigene Ausstellung|B", "in Rente|malt jeden Morgen den Sonnenaufgang|B"),
        P("vom Trinker zum Suchtberater", Pfadart.Wende, "0 -0.2 -0.6 -0.2 0.5", "UB", "ist ein fröhliches Baby", "wird viel allein gelassen", "trinkt jeden Abend", "wird trocken",
          "in der Beratungsstelle|hilft anderen aus der Sucht|B", "in Rente|feiert 30 Jahre ohne Alkohol|B"),
        P("Kinderstar", Pfadart.Wende, "0.3 0.7 0.2 -0.5 0.1", "BU", "lacht in die Kamera", "wird mit einem Werbespot berühmt", "wird von allen vergessen", "kämpft mit Schulden und Leere",
          "bei einer kleinen Theatergruppe|findet dort Ruhe|B", "in einer Talkshow|erzählt zum hundertsten Mal von damals|B"),
        P("Mönch nach dem Gefängnis", Pfadart.Wende, "0 -0.3 -0.6 -0.2 0.6", "KG", "schreit die ganze Nacht", "stiehlt aus der Kollekte", "landet für Jahre im Gefängnis", "findet dort zur Stille",
          "im Kloster|läutet jeden Morgen die Glocke|R", "in einer Einsiedelei|spricht nur noch mit den Vögeln|R"),
    };

    // Etwa jede zehnte Realität: völlig fremdartig. Ihre letzten Phasen haben eigene Namen.
    static readonly Lebenslauf[] Fremde =
    {
        P("Zählt in Farben", Pfadart.Fremd, "0.2 0.3 0 0.4 0.1", "FF", "ist eine einzelne Frequenz", "lernt die siebte Farbe", "teilt sich in zwei Gedanken", "färbt einen Mond um",
          "Rückfaltung|faltet sich in einen Ton zurück|F", "Weißwerdung|enthält auf einmal alle Farben|F"),
        P("Ξ'thaar-Schwinger", Pfadart.Fremd, "0 0.2 -0.3 0.3 0.5", "FF", "schwingt in Moll", "summt im Takt der Gezeiten", "verliert kurz die Mitte", "trägt einen ganzen Schwarm",
          "Verhallen|verhallt in tausend Echos|F", "Stillstand|schwingt nur noch in Gedanken|F"),
        P("Kristallsänger von Qeth", Pfadart.Fremd, "0.1 0.3 0.4 0.2 0.3", "FF", "wächst eine Facette pro Jahrhundert", "singt den ersten Riss", "bricht Licht in neue Richtungen", "speichert die Erinnerung eines Sterns",
          "Klarwerdung|wird klar wie Wasser|F", "Zersingen|zerfällt in einen letzten Akkord|F"),
        P("Wesen ohne Mitte", Pfadart.Fremd, "0 -0.2 0.1 -0.1 0.3", "FF", "ist überall ein wenig", "verwechselt Innen und Außen", "zieht sich auf einen Punkt zusammen", "existiert an drei Orten zugleich",
          "Verteilung|verteilt sich wieder|F", "Mittewerdung|findet am Ende doch eine Mitte|F"),
        P("Primzahlwanderin", Pfadart.Fremd, "0.2 0.1 0.3 0.4 0.2", "FF", "schläft in geraden Zahlen", "springt von Primzahl zu Primzahl", "entdeckt die Zahl zwischen zwei und drei", "wohnt in einer unendlichen Reihe",
          "Abrundung|rundet sich ab|F", "Grenzwert|nähert sich der Eins und erreicht sie nie|F"),
        P("Spiegelschwarm Ψ", Pfadart.Fremd, "0 0.2 -0.2 0.4 0.1", "FF", "ist ein einzelnes Spiegelbild", "spiegelt den eigenen Schatten", "vergisst, wer zuerst da war", "spiegelt eine ganze Galaxie",
          "Letztbild|wird zum letzten Spiegelbild|F", "Blindwerden|spiegelt nur noch Dunkelheit|F"),
        P("Жrrn, der Gezeitenträumer", Pfadart.Fremd, "0.1 0.1 0.2 -0.1 0.4", "FF", "träumt die erste Flut", "lernt rückwärts zu atmen", "verschiebt einen Ozean um eine Handbreite", "träumt für drei Planeten",
          "Ebbe|wird selbst zu Ebbe|F", "Springflut|träumt ein letztes Mal alles auf einmal|F"),
        P("Ω-Zwischenraum", Pfadart.Fremd, "0 0 0 0 0", "FF", "liegt zwischen zwei Sekunden", "dehnt sich zu einer Minute", "füllt sich mit fremden Fragen", "wird zu einem Ort, an dem man wartet",
          "Schließung|schließt sich lautlos|F", "Öffnung|wird zur Tür für etwas Neues|F"),
    };

    /// <summary>Zieht einen Lebenspfad: etwa 10 % fremd, 15 % mit Wende, 40 % dunkel, der Rest hell.</summary>
    public static Lebenslauf Zufall(Random r)
    {
        double w = r.NextDouble();
        var topf = w < 0.10 ? Fremde : w < 0.25 ? Wenden : w < 0.65 ? Dunkle : Helle;
        return topf[r.Next(topf.Length)];
    }

    /// <summary>Deine eigene Realität hat keinen vorgezeichneten Pfad und keine Lebensphasen.</summary>
    public static readonly Lebenslauf Du = new("du", Pfadart.Hell, new[] { "", "", "", "" }, new[] { new Lebensende("", "", Milieu.Buergerlich) },
        new double[] { 0, 0, 0, 0, 0 }, new[] { Milieu.Buergerlich, Milieu.Buergerlich });

    // ------------------------------------------------------------ Ereignisse je Lebensphase

    static readonly string[][] GutesJePhase =
    {
        new[] { "Lernt laufen", "Sagt das erste Wort", "Schläft endlich durch", "Lacht zum ersten Mal laut" },
        new[] { "Findet einen besten Freund", "Bekommt ein Haustier", "Gewinnt das Sportfest", "Ein Sommer, der nie aufhören soll" },
        new[] { "Verliebt sich zum ersten Mal", "Besteht die Prüfung knapp", "Findet Freunde, die wirklich passen", "Darf zum ersten Mal allein verreisen" },
        new[] { "Bekommt die Stelle, auf die niemand gewettet hat", "Ein Kind wird geboren", "Ein Fremder hilft ohne Grund" },
        new[] { "Besuch von jemandem, den man lange nicht gesehen hat", "Ein ruhiger Morgen auf der Bank", "Ein alter Brief taucht wieder auf" },
    };

    static readonly string[][] SchlechtesJePhase =
    {
        new[] { "Bekommt hohes Fieber", "Zahnt die ganze Nacht", "Die Eltern streiten laut", "Fällt vom Sofa" },
        new[] { "Wird in der Schule gehänselt", "Bricht sich den Arm", "Der Hund läuft weg", "Die Eltern trennen sich" },
        new[] { "Liebeskummer", "Fliegt von der Schule", "Ein Gerücht macht die Runde", "Bekommt wochenlang Hausarrest" },
        new[] { "Verliert die Arbeit", "Eine Beziehung zerbricht", "Die Miete steigt schon wieder" },
        new[] { "Das Knie streikt", "Ein alter Weggefährte geht", "Die Brille ist schon wieder weg" },
    };

    // Ereignisse je Umfeld. Nur das bürgerliche Umfeld nutzt die allgemeinen Ereignisse ("Eine Tür geht auf …").
    static readonly Dictionary<Milieu, (string[] Gut, string[] Schlecht)> Umfelder = new()
    {
        [Milieu.Strasse] = (
            new[] { "Jemand schenkt einen warmen Kaffee", "Findet einen trockenen Schlafplatz", "Ein Hund weicht nicht mehr von der Seite",
                    "Die Suppenküche hat heute Nachschlag", "Ein Passant bleibt stehen und hört zu", "Findet einen Schlafsack in der Kleiderkammer" },
            new[] { "Wird vom Bahnhof verscheucht", "Der Schlafsack wird gestohlen", "Eine eiskalte Nacht", "Die Notunterkunft ist voll",
                    "Wird angepöbelt", "Die Ausweispapiere gehen verloren" }),
        [Milieu.Kriminell] = (
            new[] { "Kommt knapp davon", "Ein Ding läuft glatt", "Die Polizei sucht an der falschen Stelle", "Ein Komplize hält dicht", "Ein großer Fang" },
            new[] { "Die Polizei steht vor der Tür", "Ein Komplize packt aus", "Eine Nacht in der Zelle", "Schulden bei den falschen Leuten", "Die Beute ist wertlos" }),
        [Milieu.Gefaengnis] = (
            new[] { "Ein Brief von draußen", "Darf in die Werkstatt", "Hofgang in der Sonne", "Ein Mithäftling wird zum Freund", "Lernt in der Zelle ein Instrument" },
            new[] { "Wird verlegt", "Die vorzeitige Entlassung wird abgelehnt", "Streit beim Essen", "Niemand kommt zur Besuchszeit", "Tage in Einzelhaft" }),
        [Milieu.Sucht] = (
            new[] { "Ein klarer Morgen", "Jemand streckt die Hand aus", "Eine Woche durchgehalten", "Ein alter Freund ruft an" },
            new[] { "Rückfall", "Das Geld ist schon wieder weg", "Wacht auf und weiß nicht, wo", "Die Familie geht nicht mehr ans Telefon", "Mahnung im Briefkasten" }),
        [Milieu.Macht] = (
            new[] { "Die Gefolgschaft wächst", "Ein Rivale verschwindet von der Bühne", "Ein Plan geht auf", "Eine Rede reißt alle mit" },
            new[] { "Ein Vertrauter verrät alles", "Die Presse gräbt nach", "Proteste auf der Straße", "Ein Gerücht über Verrat macht die Runde" }),
        [Milieu.Rueckzug] = (
            new[] { "Ein stiller Morgen", "Ein Brief aus der alten Welt", "Der Garten trägt Früchte", "Ein Vogel kommt jeden Tag wieder" },
            new[] { "Ein langer, einsamer Winter", "Die Vergangenheit holt einen ein", "Niemand schreibt mehr", "Das Dach ist undicht" }),
        [Milieu.Fremd] = (
            new[] { "Drei Monde stehen kurz in einer Linie", "Ein Gedanke kehrt als Farbe zurück", "Die Schwerkraft summt in Dur",
                    "Eine fremde Frequenz antwortet", "Ein Kristall wächst in die Vergangenheit" },
            new[] { "Ein Ton verliert seine Farbe", "Die Zeit läuft kurz quer", "Eine Spiegelung kommt nicht zurück",
                    "Ein Gedanke zerfällt in Primzahlen", "Das Licht vergisst eine Richtung" }),
    };

    /// <summary>
    /// Wählt den Text eines Ereignisses passend zu Pfad, Lebensphase und Umfeld. Gibt null zurück, wenn ein allgemeines
    /// Ereignis passt (die allgemeinen Ereignisse stehen in der Instanz und gehören zum bürgerlichen Umfeld).
    /// </summary>
    public string? Ereignistext(int phase, int ende, bool gut, Random r)
    {
        var umfeld = MilieuIn(phase, ende);
        if (umfeld != Milieu.Buergerlich)
        {
            var (g, s) = Umfelder[umfeld];
            return Wahl(gut ? g : s, r);
        }
        if (phase == 0 || r.NextDouble() < 0.55) return Wahl(gut ? GutesJePhase[phase] : SchlechtesJePhase[phase], r);
        return null;
    }

    static string Wahl(string[] a, Random r) => a[r.Next(a.Length)];
}
