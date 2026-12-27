// Life paths: every reality lives a life course that develops in stages, from baby to the evening of life.
// Some paths are bright, many are dark, some turn along the way, and about every tenth reality
// is completely alien: there are neither babies nor life evenings, only phases for which we lack the words.
// Everything an alien reality experiences is written in a script that no language can translate (see Cryptic).
// The last phase is not always retirement: every path has several possible life evenings, and one is drawn.
// Texts are written as "German~English".
namespace MindSim;

// "Belief" (Windows version, only while the local AI is on): a life that loses its way in a faith and goes round in
// circles. It is the last one, so the numbers of the others in a kept world stay what they were.
enum PathKind { Light, Dark, Turn, Alien, Belief }

/// <summary>
/// The setting someone currently lives in. It decides which events can happen:
/// for someone living on the street, nobody knocks on the door.
/// </summary>
enum Setting { Settled, Street, Criminal, Prison, Addiction, Power, Seclusion, Alien, Belief }

/// <summary>One possible last phase: where the life evening takes place ("in retirement", "in prison" …), what happens there and in which setting.</summary>
record LifeEnding(Txt Place, Txt Stage, Setting Setting)
{
    public bool Retirement => Place.De == "in Rente";
}

/// <summary>
/// A life course with four fixed stages and several possible life evenings.
/// "Mood" is the basic coloring of the mindset in each of the five phases (−1 to +1).
/// </summary>
record LifeCourse(Txt Name, PathKind Kind, Txt[] Stages, LifeEnding[] Endings, double[] Mood, Setting[] Settings)
{
    // At which fraction of the lifespan the next stage begins.
    public static readonly double[] Limits = { 0.07, 0.20, 0.32, 0.78 };

    static readonly Txt[] HumanPhases = { new("Baby", "Baby"), new("Kindheit", "Childhood"), new("Jugend", "Youth"), new("Erwachsenenalter", "Adulthood") };
    static readonly Txt[] AlienPhases = new[] { "Keimung", "Ausstülpung", "Resonanz", "Vielfaltung" }.Select(Cryptic.Txt).ToArray();

    public bool Alien => Kind == PathKind.Alien;

    public static int PhaseAt(int time, int lifespan)
    {
        double fraction = lifespan <= 0 ? 0 : (double)time / lifespan;
        int p = 0;
        while (p < Limits.Length && fraction >= Limits[p]) p++;
        return p;
    }

    public Txt PhaseName(int p, int ending)
    {
        if (p < 4) return (Alien ? AlienPhases : HumanPhases)[p];
        var e = Endings[ending];
        if (Alien) return e.Place;
        return e.Retirement ? new("Rente", "Retirement") : Txt.Both(en => en ? $"Evening of life {e.Place.En}" : $"Lebensabend {e.Place.De}");
    }

    public Txt Stage(int p, int ending) => p < 4 ? Stages[p] : Endings[ending].Stage;

    /// <summary>What appears in the log on the transition into phase p.</summary>
    public Txt Transition(int p, int ending)
    {
        if (Alien) return Cryptic.Txt($"faltet sich in die Phase {PhaseName(p, ending).De}: {Stage(p, ending).De}");
        var e = Endings[ending];
        var stage = Stage(p, ending);
        return Txt.Both(en => (p switch
        {
            1 => en ? "is now a child" : "ist jetzt ein Kind",
            2 => en ? "is now a teenager" : "ist jetzt jugendlich",
            3 => en ? "is now an adult" : "ist jetzt erwachsen",
            _ => e.Retirement ? (en ? "retires" : "geht in Rente")
                              : en ? $"spends the evening of life {e.Place.En}" : $"verbringt den Lebensabend {e.Place.De}",
        }) + ": " + (en ? stage.En : stage.De)) with { Generated = Name.Generated };
    }

    /// <summary>The setting in phase p (youth and adulthood come from the path, the life evening from the drawn ending).</summary>
    public Setting SettingAt(int p, int ending) =>
        Alien ? Setting.Alien : p < 2 ? Setting.Settled : p < 4 ? Settings[p - 2] : Endings[ending].Setting;

    // Codes for the setting: B settled, S street, K criminal, G prison, U addiction, M power, R seclusion, F alien, L belief.
    static Setting SettingCode(char c) => c switch
    {
        'S' => Setting.Street, 'K' => Setting.Criminal, 'G' => Setting.Prison, 'U' => Setting.Addiction,
        'M' => Setting.Power, 'R' => Setting.Seclusion, 'F' => Setting.Alien, 'L' => Setting.Belief, _ => Setting.Settled,
    };

    /// <summary>
    /// Builds a path: the setting in youth and adulthood (two codes, e.g. "KK"), four stages (baby to adult),
    /// then one or more life evenings in the format "place|what happens|setting".
    /// Alien paths are turned into their own script right away.
    /// </summary>
    static LifeCourse Make(string name, PathKind kind, string mood, string settings, params string[] parts)
    {
        Txt T(string s) => kind == PathKind.Alien ? Cryptic.Txt(Txt.Pair(s).De) : Txt.Pair(s);
        return new(
            T(name), kind, parts[..4].Select(T).ToArray(),
            parts[4..].Select(t => t.Split('|')).Select(t => new LifeEnding(T(t[0]), T(t[1]), SettingCode(t[2][0]))).ToArray(),
            mood.Split(' ').Select(s => double.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToArray(),
            settings.Select(SettingCode).ToArray());
    }

    static readonly LifeCourse[] LightPaths =
    {
        Make("Musikerin~Musician", PathKind.Light, "0.2 0.3 0.4 0.5 0.4", "BB", "trommelt auf Kochtöpfen~drums on cooking pots", "lernt Klavier~learns the piano", "spielt in einer Garagenband~plays in a garage band", "tourt mit der eigenen Band~tours with her own band",
          "in Rente~in retirement|gibt Klavierstunden im Dorf~gives piano lessons in the village|B", "auf Tournee~on tour|spielt mit 80 noch immer jeden Abend~still plays every night at 80|B", "am Meer~by the sea|spielt Gitarre für die Möwen~plays guitar for the seagulls|R"),
        Make("Tischler~Carpenter", PathKind.Light, "0.1 0.3 0.3 0.4 0.5", "BB", "stapelt Bauklötze~stacks building blocks", "baut ein Baumhaus~builds a tree house", "macht eine Tischlerlehre~does a carpentry apprenticeship", "führt eine eigene Werkstatt~runs his own workshop",
          "in Rente~in retirement|schnitzt Spielzeug für die Enkel~carves toys for the grandchildren|B", "in der Werkstatt~in the workshop|kann den Hobel nicht loslassen~cannot let go of the plane|B"),
        Make("Forscherin~Researcher", PathKind.Light, "0.2 0.4 0.3 0.5 0.5", "BB", "untersucht alles mit dem Mund~examines everything with her mouth", "sammelt Steine und Käfer~collects stones and beetles", "gewinnt einen Forschungswettbewerb~wins a science contest", "entdeckt einen neuen Stern~discovers a new star",
          "in Rente~in retirement|schreibt ihre Erinnerungen auf~writes down her memories|B", "im Labor~in the lab|forscht weiter, ohne Gehalt~keeps researching without pay|B", "in der Sternwarte~at the observatory|zeigt Kindern die Ringe des Saturn~shows children the rings of Saturn|B"),
        Make("Gärtner~Gardener", PathKind.Light, "0.1 0.3 0.2 0.4 0.6", "BB", "isst Sand im Sandkasten~eats sand in the sandbox", "pflanzt die erste Bohne~plants the first bean", "jobbt in der Gärtnerei~works at the plant nursery", "legt einen Schaugarten an~creates a show garden",
          "in Rente~in retirement|züchtet preisgekrönte Rosen~breeds prize-winning roses|B", "im Schrebergarten~in the allotment garden|kennt jeden Regenwurm beim Namen~knows every earthworm by name|B"),
        Make("Programmiererin~Programmer", PathKind.Light, "0.1 0.3 0.4 0.4 0.4", "BB", "drückt auf jede Taste~presses every button", "baut Rennbahnen aus Klemmbausteinen~builds race tracks out of toy bricks", "schreibt das erste eigene Spiel~writes her first own game", "gründet eine kleine Firma~founds a small company",
          "in Rente~in retirement|bringt Senioren das Internet bei~teaches seniors the internet|B", "auf einer Insel~on an island|lebt vom Verkauf der Firma~lives off the sale of the company|R"),
        Make("Lehrer~Teacher", PathKind.Light, "0.2 0.3 0.2 0.4 0.5", "BB", "plappert ohne Pause~babbles without a break", "spielt Schule mit den Kuscheltieren~plays school with the cuddly toys", "gibt Nachhilfe~gives tutoring", "unterrichtet an einer Dorfschule~teaches at a village school",
          "in Rente~in retirement|wird von ehemaligen Schülern besucht~is visited by former pupils|B", "im Ehrenamt~as a volunteer|bringt Geflüchteten Deutsch bei~teaches refugees the language|B"),
        Make("Reisende~Traveller", PathKind.Light, "0.2 0.4 0.5 0.4 0.5", "BB", "krabbelt aus jedem Zimmer~crawls out of every room", "plant Weltreisen im Atlas~plans world trips in the atlas", "trampt durch Europa~hitchhikes through Europe", "lebt in fünf Ländern~lives in five countries",
          "im Wohnmobil~in a camper van|ist immer noch unterwegs~is still on the road|B", "in einem Bergdorf~in a mountain village|erzählt Geschichten von überall~tells stories from everywhere|B", "in Rente~in retirement|sortiert Fotos aus fünfzig Jahren~sorts photos from fifty years|B"),
        Make("Koch~Cook", PathKind.Light, "0.2 0.3 0.3 0.5 0.4", "BB", "matscht mit Brei~squishes porridge", "backt Matschkuchen~bakes mud pies", "kocht für die ganze WG~cooks for the whole flat share", "eröffnet ein kleines Restaurant~opens a small restaurant",
          "in Rente~in retirement|kocht sonntags für die ganze Familie~cooks for the whole family on Sundays|B", "in der eigenen Küche~in his own kitchen|steht mit 85 noch am Herd~still stands at the stove at 85|B"),
        Make("Bergsteigerin~Mountaineer", PathKind.Light, "0.1 0.4 0.4 0.5 0.3", "BB", "klettert aus dem Laufstall~climbs out of the playpen", "erklimmt jeden Baum~climbs every tree", "macht den Kletterschein~gets her climbing licence", "steht auf einem Achttausender~stands on an eight-thousander",
          "in Rente~in retirement|wandert gemütlich durch die Alpen~hikes leisurely through the Alps|B", "auf einer Berghütte~in a mountain hut|bewirtet Wanderer~serves hikers|B"),
        Make("Landarzt~Country doctor", PathKind.Light, "0.1 0.3 0.3 0.5 0.5", "BB", "verbindet den Teddy~bandages the teddy", "spielt Doktor~plays doctor", "macht ein Praktikum im Krankenhaus~does an internship at the hospital", "arbeitet als Landarzt~works as a country doctor",
          "in Rente~in retirement|hilft ehrenamtlich in der Praxis aus~helps out at the practice as a volunteer|B", "im Ausland~abroad|arbeitet in einem Krankenhaus ohne Strom~works in a hospital without electricity|B"),
        Make("Bäuerin~Farmer", PathKind.Light, "0.2 0.4 0.2 0.3 0.5", "BB", "jagt Hühner~chases chickens", "füttert die Kälber~feeds the calves", "fährt heimlich Traktor~secretly drives the tractor", "übernimmt den Hof~takes over the farm",
          "auf dem Hof~on the farm|sitzt abends auf der Bank vor dem Hof~sits on the bench in front of the farm in the evening|B", "im Altenteil~in the retirement cottage|schaut den Enkeln beim Melken zu~watches the grandchildren milking|B"),
        Make("Schriftsteller~Writer", PathKind.Light, "0.1 0.2 0.1 0.4 0.4", "BB", "brabbelt Geschichten~babbles stories", "schreibt Tagebuch~keeps a diary", "veröffentlicht Gedichte in der Schülerzeitung~publishes poems in the school paper", "schreibt einen Bestseller~writes a bestseller",
          "in Rente~in retirement|schreibt an seinem letzten Roman~works on his last novel|B", "in einer Hütte am See~in a cabin by the lake|schreibt nur noch für sich~writes only for himself now|R"),
        Make("Hebamme~Midwife", PathKind.Light, "0.2 0.3 0.3 0.6 0.5", "BB", "kommt mitten in der Nacht zur Welt~is born in the middle of the night", "zieht Puppen auf~raises dolls", "hilft im Krankenhaus aus~helps out at the hospital", "bringt tausend Kinder auf die Welt~delivers a thousand children",
          "in Rente~in retirement|wird von ihren Kindern zum Geburtstag besucht~is visited by her children on her birthday|B", "im Kloster~in a monastery|lebt still unter Nonnen~lives quietly among nuns|R"),
    };

    // "More negative paths": from the homeless person to the murderer. Only the stations, no details.
    static readonly LifeCourse[] DarkPaths =
    {
        Make("Obdachloser~Homeless man", PathKind.Dark, "0 -0.3 -0.5 -0.7 -0.6", "SS", "schreit nächtelang~screams for nights on end", "wird von Heim zu Heim gereicht~is passed from home to home", "haut von zu Hause ab~runs away from home", "verliert Arbeit und Wohnung~loses job and flat",
          "auf der Straße~on the street|lebt unter einer Brücke~lives under a bridge|S", "im Obdachlosenheim~in a homeless shelter|hat ein Bett und einen Hund~has a bed and a dog|S", "in einer kleinen Wohnung~in a small flat|bekommt durch Zufall einen Schlüssel~gets a key by chance|B"),
        Make("Taschendiebin~Pickpocket", PathKind.Dark, "0 -0.2 -0.4 -0.5 -0.6", "KK", "greift nach allem~grabs everything", "klaut Kaugummis am Kiosk~steals chewing gum at the kiosk", "zieht Geldbörsen in der U-Bahn~lifts wallets on the underground", "führt eine Diebesbande~leads a gang of thieves",
          "im Gefängnis~in prison|sitzt die dritte Haftstrafe ab~serves her third sentence|G", "im Altersheim~in a care home|klaut den anderen den Pudding~steals the others' pudding|B"),
        Make("Hochstapler~Impostor", PathKind.Dark, "0.1 0 -0.2 -0.3 -0.5", "KK", "lächelt jeden an~smiles at everyone", "schummelt bei jedem Spiel~cheats at every game", "fälscht Zeugnisse~forges school reports", "verkauft Anteile an erfundenen Firmen~sells shares in invented companies",
          "unter falschem Namen~under a false name|lebt im Ausland~lives abroad|K", "im Gefängnis~in prison|erzählt den Wärtern, er sei Graf~tells the guards he is a count|G"),
        Make("Spielerin~Gambler", PathKind.Dark, "0 -0.1 -0.3 -0.6 -0.6", "UU", "schüttelt die Rassel~shakes the rattle", "verzockt das Taschengeld~gambles away her pocket money", "wettet heimlich auf Fußball~secretly bets on football", "verspielt das Haus~gambles away the house",
          "im Wettbüro~in the betting shop|verbringt dort die Tage~spends her days there|U", "in der Schuldnerberatung~at debt counselling|zahlt jeden Monat ein bisschen ab~pays off a little every month|U"),
        Make("Trinker~Drinker", PathKind.Dark, "0 -0.4 -0.5 -0.7 -0.6", "UU", "weint, wenn es laut wird~cries when it gets loud", "versteckt sich vor dem Streit der Eltern~hides from the parents' fights", "trinkt sich auf jeder Party weg~drinks himself away at every party", "verliert Führerschein und Familie~loses driving licence and family",
          "in der Stammkneipe~in his local pub|sitzt jeden Tag auf demselben Hocker~sits on the same stool every day|U", "im Pflegeheim~in a nursing home|wird jeden Tag besucht, aber erkennt niemanden~is visited every day but recognises no one|R"),
        Make("Dealerin~Dealer", PathKind.Dark, "0 -0.3 -0.4 -0.5 -0.7", "KK", "weint viel~cries a lot", "wächst zwischen Betonblöcken auf~grows up between concrete blocks", "verkauft auf dem Schulhof~sells in the schoolyard", "kontrolliert ein ganzes Viertel~controls a whole district",
          "im Gefängnis~in prison|wird hinter Gittern alt~grows old behind bars|G", "auf der Flucht~on the run|wechselt jedes Jahr das Land~changes country every year|K"),
        Make("Schläger~Thug", PathKind.Dark, "-0.1 -0.4 -0.6 -0.6 -0.5", "KK", "beißt andere Babys~bites other babies", "verprügelt Mitschüler~beats up classmates", "schließt sich einer Gang an~joins a gang", "treibt Schutzgeld ein~collects protection money",
          "auf der Straße~on the street|humpelt mit kaputten Knien durch die Stadt~limps through town on broken knees|S", "im Gefängnis~in prison|ist dort der Älteste~is the oldest there|G"),
        Make("Einbrecherin~Burglar", PathKind.Dark, "0 -0.1 -0.3 -0.4 -0.5", "KK", "öffnet jede Schublade~opens every drawer", "knackt das Fahrradschloss der Nachbarin~cracks the neighbour's bike lock", "steigt in Gartenlauben ein~breaks into garden sheds", "räumt Villen aus~clears out villas",
          "im Gefängnis~in prison|wurde beim letzten Bruch erwischt~was caught on the last job|G", "als Sicherheitsberaterin~as a security consultant|zeigt Firmen, wie man Türen sichert~shows companies how to secure doors|B"),
        Make("Erpresser~Blackmailer", PathKind.Dark, "0 -0.2 -0.3 -0.5 -0.7", "KK", "hört alles mit~overhears everything", "petzt gegen Süßigkeiten~tells tales for sweets", "sammelt peinliche Fotos~collects embarrassing photos", "erpresst einen Bürgermeister~blackmails a mayor",
          "in einer abgeschlossenen Villa~in a locked villa|traut niemandem mehr~trusts no one any more|R", "im Gefängnis~in prison|wird seinerseits erpresst~is blackmailed himself|G"),
        Make("Mörder~Murderer", PathKind.Dark, "0 -0.5 -0.7 -0.9 -0.8", "BK", "ist ein auffällig stilles Baby~is a strikingly quiet baby", "quält Insekten~torments insects", "fällt durch eisige Kälte auf~stands out for his icy coldness", "tötet aus Habgier~kills out of greed",
          "im Hochsicherheitstrakt~in a high-security wing|sitzt lebenslang~serves a life sentence|G", "unentdeckt~undiscovered|lebt unauffällig in einer Kleinstadt~lives inconspicuously in a small town|K", "in der Psychiatrie~in a psychiatric ward|bekommt jeden Tag dieselben Fragen~gets the same questions every day|G"),
        Make("Waffenhändlerin~Arms dealer", PathKind.Dark, "0 -0.1 -0.3 -0.6 -0.7", "KK", "spielt nur mit Spielzeugpistolen~only plays with toy pistols", "handelt auf dem Schulhof mit Böllern~deals firecrackers in the schoolyard", "verkauft geschmuggelte Messer~sells smuggled knives", "beliefert Bürgerkriege~supplies civil wars",
          "auf einer bewachten Insel~on a guarded island|lebt hinter hohen Mauern~lives behind high walls|R", "vor Gericht~in court|wartet seit Jahren auf das Urteil~has been waiting for the verdict for years|G"),
        Make("Tyrann~Tyrant", PathKind.Dark, "-0.1 -0.3 -0.5 -0.6 -0.8", "MM", "brüllt alle an~yells at everyone", "kommandiert die ganze Klasse herum~bosses the whole class around", "führt eine radikale Jugendgruppe~leads a radical youth group", "putscht sich an die Macht~seizes power in a coup",
          "im Exil~in exile|versteckt sich vor dem eigenen Volk~hides from his own people|R", "im Palast~in the palace|lässt niemanden mehr herein~lets no one in any more|M", "vor einem internationalen Gericht~before an international court|muss sich verantworten~has to answer for it|G"),
        Make("Heiratsschwindler~Marriage swindler", PathKind.Dark, "0.1 0 -0.2 -0.4 -0.6", "KK", "lächelt Fremde an~smiles at strangers", "verteilt falsche Liebesbriefe~hands out fake love letters", "bricht reihenweise Herzen~breaks hearts by the dozen", "heiratet reiche Witwen~marries rich widows",
          "allein~alone|verliebt sich zu spät wirklich~falls truly in love too late|R", "an der Riviera~on the Riviera|lebt vom Geld der dritten Ehefrau~lives off the third wife's money|R"),
        Make("Brandstifterin~Arsonist", PathKind.Dark, "0 -0.3 -0.5 -0.6 -0.5", "KK", "starrt in jede Kerze~stares into every candle", "zündelt im Wald~plays with fire in the woods", "zündet Mülltonnen an~sets bins on fire", "legt Feuer für die Versicherung~sets fires for the insurance",
          "im Heim unter Aufsicht~in a supervised home|darf keine Streichhölzer haben~is not allowed matches|G", "bei der freiwilligen Feuerwehr~with the volunteer fire brigade|kocht Kaffee für die Einsätze~makes coffee for the call-outs|B"),
        Make("Internetbetrüger~Online fraudster", PathKind.Dark, "0 -0.1 -0.3 -0.5 -0.6", "KK", "drückt auf jedes Handy~presses every phone", "knackt das Schul-WLAN~cracks the school Wi-Fi", "verkauft gestohlene Passwörter~sells stolen passwords", "betreibt falsche Onlineshops~runs fake online shops",
          "pleite~broke|wird von einem jüngeren Betrüger ausgenommen~is fleeced by a younger fraudster|S", "im Gefängnis~in prison|darf keinen Computer anfassen~may not touch a computer|G"),
        Make("Sektenführerin~Cult leader", PathKind.Dark, "0.1 -0.1 -0.3 -0.5 -0.7", "MM", "will immer im Mittelpunkt stehen~always wants to be the centre of attention", "gründet einen Geheimclub~founds a secret club", "predigt auf dem Marktplatz~preaches in the market square", "führt eine Sekte mit 300 Anhängern~leads a cult with 300 followers",
          "allein auf dem Gelände~alone on the compound|wurde von allen Anhängern verlassen~was abandoned by all followers|R", "im Kloster~in a monastery|sucht Ruhe statt Anhänger~seeks peace instead of followers|R"),
        Make("Bestechlicher Beamter~Corrupt official", PathKind.Dark, "0.1 0 -0.2 -0.4 -0.6", "BK", "lässt sich jeden Brei schmecken~enjoys every porridge", "tauscht Hausaufgaben gegen Süßes~trades homework for sweets", "schiebt Prüfungsfragen weiter~passes on exam questions", "verkauft Baugenehmigungen~sells building permits",
          "vor Gericht~in court|wartet auf den Prozess~waits for the trial|G", "in Frühpension~in early retirement|bekommt trotzdem volle Bezüge~still gets a full pension|B"),
        Make("Schmugglerin~Smuggler", PathKind.Dark, "0 -0.2 -0.3 -0.5 -0.5", "KK", "versteckt Essen in den Backen~hides food in her cheeks", "schmuggelt Comics in den Unterricht~smuggles comics into class", "fährt Zigaretten über die Grenze~drives cigarettes across the border", "schmuggelt ganze Lastwagen~smuggles whole lorries",
          "an der Grenze~at the border|kennt jeden Grenzposten beim Namen~knows every border guard by name|K", "im Gefängnis~in prison|schmuggelt dort Kaffee~smuggles coffee there|G"),
    };

    // Paths that turn along the way: upwards or downwards.
    static readonly LifeCourse[] TurnPaths =
    {
        Make("vom Häftling zum Sozialarbeiter~from convict to social worker", PathKind.Turn, "0 -0.4 -0.7 0.3 0.6", "GB", "schreit viel~screams a lot", "prügelt sich auf dem Schulhof~fights in the schoolyard", "landet im Jugendgefängnis~ends up in juvenile prison", "wird Sozialarbeiter~becomes a social worker",
          "in Rente~in retirement|holt noch immer Jugendliche von der Straße~still gets teenagers off the street|B", "im Jugendzentrum~at the youth centre|ist dort der Opa für alle~is everyone's grandpa there|B"),
        Make("von der Straße zur Millionärin~from the street to millionaire", PathKind.Turn, "0 -0.3 -0.6 0.4 0.6", "SB", "wird vor einer Kirche gefunden~is found in front of a church", "wächst im Heim auf~grows up in a children's home", "schläft auf der Straße~sleeps on the street", "baut eine Firma aus dem Nichts auf~builds a company from nothing",
          "in einer Stiftung~in a foundation|verschenkt ihr Vermögen~gives away her fortune|B", "auf der Straße~on the street|lebt freiwillig wieder dort, mit vollem Konto~lives there again by choice, with a full bank account|S"),
        Make("gefallener Bankier~fallen banker", PathKind.Turn, "0.3 0.5 0.6 -0.3 -0.5", "BK", "wird verwöhnt~is spoiled", "ist Klassenbester~is top of the class", "bekommt ein Stipendium~gets a scholarship", "verzockt das Geld der Kunden~gambles away the clients' money",
          "von der Grundsicherung~on basic welfare|lebt in einer kleinen Wohnung~lives in a small flat|S", "auf der Straße~on the street|schläft am Bahnhof neben der alten Bank~sleeps at the station next to the old bank|S"),
        Make("Spätzünderin~Late bloomer", PathKind.Turn, "0 -0.2 -0.3 0.4 0.6", "BB", "verschläft alles~sleeps through everything", "bleibt zweimal sitzen~repeats a year twice", "jobbt ziellos herum~drifts between jobs", "findet mit 40 die Malerei~discovers painting at 40",
          "im Atelier~in the studio|hat ihre erste eigene Ausstellung~has her first own exhibition|B", "in Rente~in retirement|malt jeden Morgen den Sonnenaufgang~paints the sunrise every morning|B"),
        Make("vom Trinker zum Suchtberater~from drinker to addiction counsellor", PathKind.Turn, "0 -0.2 -0.6 -0.2 0.5", "UB", "ist ein fröhliches Baby~is a cheerful baby", "wird viel allein gelassen~is often left alone", "trinkt jeden Abend~drinks every night", "wird trocken~gets sober",
          "in der Beratungsstelle~at the counselling centre|hilft anderen aus der Sucht~helps others out of addiction|B", "in Rente~in retirement|feiert 30 Jahre ohne Alkohol~celebrates 30 years without alcohol|B"),
        Make("Kinderstar~Child star", PathKind.Turn, "0.3 0.7 0.2 -0.5 0.1", "BU", "lacht in die Kamera~laughs into the camera", "wird mit einem Werbespot berühmt~becomes famous with a commercial", "wird von allen vergessen~is forgotten by everyone", "kämpft mit Schulden und Leere~struggles with debt and emptiness",
          "bei einer kleinen Theatergruppe~with a small theatre group|findet dort Ruhe~finds peace there|B", "in einer Talkshow~on a talk show|erzählt zum hundertsten Mal von damals~tells the old story for the hundredth time|B"),
        Make("Mönch nach dem Gefängnis~monk after prison", PathKind.Turn, "0 -0.3 -0.6 -0.2 0.6", "KG", "schreit die ganze Nacht~screams all night", "stiehlt aus der Kollekte~steals from the collection plate", "landet für Jahre im Gefängnis~ends up in prison for years", "findet dort zur Stille~finds stillness there",
          "im Kloster~in a monastery|läutet jeden Morgen die Glocke~rings the bell every morning|R", "in einer Einsiedelei~in a hermitage|spricht nur noch mit den Vögeln~only talks to the birds now|R"),
    };

    // About every tenth reality: completely alien. These texts are only the hidden meaning:
    // on screen everything appears in the alien script, names, phases, activities and events alike.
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
          "Ebbe|wird zur Ebbe|F", "Springflut|träumt ein letztes Mal alles auf einmal|F"),
        Make("Ω-Zwischenraum", PathKind.Alien, "0 0 0 0 0", "FF", "liegt zwischen zwei Sekunden", "dehnt sich zu einer Minute", "füllt sich mit fremden Fragen", "wird zu einem Ort, an dem man wartet",
          "Schließung|schließt sich lautlos|F", "Öffnung|wird zur Tür für etwas Neues|F"),
    };

    // Windows version, only while the local AI is on: now and then a life loses its way in a faith. It waits for
    // signs, asks the same question every day and gets nowhere: what happens to it hardly adds to what the Mind
    // learns, and it hardly develops new points of light (see Reality.Happening). No religion is named.
    static readonly LifeCourse[] BeliefPaths =
    {
        Make("Eiferer~Zealot", PathKind.Belief, "0.1 0.1 0 0 0", "LL", "faltet im Schlaf die Hände~folds his hands in his sleep", "fragt nach dem Warum hinter dem Warum~asks for the why behind the why",
          "findet eine Gemeinschaft, die alles erklärt~finds a community that explains everything", "predigt an Haustüren~preaches at front doors",
          "im selben Gebetskreis~in the same prayer circle|stellt noch immer die eine Frage~still asks the one question|L", "in einer Einsiedelei~in a hermitage|wartet auf die Antwort~waits for the answer|L"),
        Make("Zeichendeuterin~Reader of signs", PathKind.Belief, "0.1 0.2 0 0 0", "LL", "starrt stundenlang in die Wolken~stares into the clouds for hours", "sammelt vierblättrige Kleeblätter~collects four-leaf clovers",
          "sieht in jedem Zufall eine Botschaft~sees a message in every coincidence", "richtet jeden Tag nach den Zeichen aus~plans every day by the signs",
          "am Fenster~at the window|deutet den Flug der Vögel~reads the flight of the birds|L"),
        Make("Pilger ohne Ankunft~Pilgrim without arrival", PathKind.Belief, "0 0.1 0.1 0 0", "LL", "will immer getragen werden~always wants to be carried", "läuft von zu Hause weg, um den Himmel zu finden~runs away from home to find heaven",
          "bricht zu einer Wallfahrt auf~sets out on a pilgrimage", "zieht von einem Wallfahrtsort zum nächsten~wanders from one place of pilgrimage to the next",
          "auf der Straße~on the road|geht dieselbe Strecke noch einmal~walks the same route once more|L"),
        Make("Büßerin~Penitent", PathKind.Belief, "0 -0.1 -0.1 0 0", "LL", "weint, wenn andere weinen~cries when others cry", "entschuldigt sich für alles~apologises for everything",
          "fastet für eine schlechte Note~fasts for a bad mark", "zählt jeden Abend ihre Schuld~counts her guilt every evening",
          "in einer Kammer~in a small room|bittet um Vergebung für längst Vergessenes~asks forgiveness for things long forgotten|L"),
        Make("Wundergläubiger~Believer in miracles", PathKind.Belief, "0.2 0.1 0 0 0", "LL", "lacht über jedes Glitzern~laughs at every glitter", "wartet am Brunnen auf ein Wunder~waits at the well for a miracle",
          "betet statt zu lernen~prays instead of studying", "lässt jede Entscheidung das Los treffen~lets the lot make every decision",
          "in einer Wartehalle~in a waiting hall|wartet weiter auf das große Zeichen~keeps waiting for the great sign|L"),
    };

    /// <summary>About one life in twenty loses its way in a faith, while the local AI is on.</summary>
    public const double BeliefShare = 0.05;

    /// <summary>Share of dark paths: 40 % without practice, ever fewer with more practice, about 1 % at 100 %.</summary>
    public static double DarkShare(double practice) => 0.01 + 0.39 * Math.Pow(1 - Math.Clamp(practice, 0, 1), 2);

    /// <summary>Draws a life path: about 10 % alien, 15 % with a turn, 40 % dark (less with practice), the rest bright.</summary>
    public static PathKind DrawKind(Random r, double practice = 0)
    {
        double w = r.NextDouble();
        // Windows only, and only while the local AI is on (without it not even the order of the random numbers changes).
        if (LocalAi.Enabled && w >= 1 - BeliefShare) return PathKind.Belief;
        return w < 0.10 ? PathKind.Alien : w < 0.25 ? PathKind.Turn : w < 0.25 + DarkShare(practice) ? PathKind.Dark : PathKind.Light;
    }

    /// <summary>The paths of the catalogue of one kind.</summary>
    public static LifeCourse[] Catalogue(PathKind kind) => kind switch
    {
        PathKind.Alien => AlienPaths, PathKind.Turn => TurnPaths, PathKind.Dark => DarkPaths, PathKind.Belief => BeliefPaths, _ => LightPaths,
    };

    /// <summary>
    /// A life path of the given kind. Null only in the Windows version, with the local AI at a share of 100 %:
    /// the model has not written the path yet, and the new reality waits for it (only if it may: "mayWait").
    /// </summary>
    /// <param name="provided">Local AI at a share of 100 %: how much of the events of a path lies ready (0 to 1).</param>
    public static LifeCourse? Pick(PathKind kind, Random r, Stories stories, bool mayWait = false, Func<LifeCourse, double>? provided = null)
    {
        var pool = Catalogue(kind);
        // Windows only: the local AI contributes life paths of its own (see LocalAiPaths.cs).
        var (written, wait) = LocalAi.LifePath(kind, pool.Length, r, mayWait, provided);
        if (written != null) return written;
        if (wait) return null;
        // The wish the Mind carries (see Wishes.cs) tilts the chances: now and then a bright life takes a path that fits it.
        if (kind == PathKind.Light && stories.Wish is { Paths.Count: > 0 } wish && r.NextDouble() < Wishes.PathLean
            && stories.DrawWhere(pool, c => wish.Paths.Contains(c.Name.En)) is { } fitting)
            return fitting;
        // Mostly one of the best provided third of the catalogue; now and then any, so that every path is lived.
        if (provided != null && kind != PathKind.Alien && r.NextDouble() < .8)
        {
            var share = pool.ToDictionary(c => c, provided, ReferenceEqualityComparer.Instance as IEqualityComparer<LifeCourse>);
            double third = share.Values.OrderDescending().ElementAt(pool.Length / 3);
            if (stories.DrawWhere(pool, c => share[c] >= third) is { } ready) return ready;
        }
        return stories.Draw(pool,r);
    }

    /// <summary>Your own reality has no predetermined path and no life phases.</summary>
    public static readonly LifeCourse You = new(new("dein Leben", "your life"), PathKind.Light, new[] { Txt.Empty, Txt.Empty, Txt.Empty, Txt.Empty },
        new[] { new LifeEnding(Txt.Empty, Txt.Empty, Setting.Settled) }, new double[] { 0, 0, 0, 0, 0 }, new[] { Setting.Settled, Setting.Settled });

}
