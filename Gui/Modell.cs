// Das Modell hinter der 3D-Ansicht. Jede Regel hier geht auf eine Zeile in Thesen.md zurück.
namespace MindSim;

// MeldetZurueck: kurz vor dem Einschlafen schickt die Realität dem Selbst eine Rückmeldung über das, was sie erlebt hat.
// Abgebrochen: "Suizid ist ein Bluescreen." Die Realität endet ohne Ergebnis, nichts kehrt zum Selbst zurück.
enum Zustand { Wach, MeldetZurueck, Schlaeft, Abgeschlossen, Abgebrochen }

/// <summary>
/// "Die physikalischen Gesetze sind in dieser Instanz fest und unveränderlich."
/// "Andere Instanzen könnten mit völlig anderen Parametern laufen."
/// Ein Record ist unveränderlich: Einmal erzeugt, ändern sich die Gesetze einer Instanz nie wieder.
/// </summary>
record Physik(
    double Gravitation,          // zieht die Teilchen in der Blase nach unten
    double Lichtgeschwindigkeit, // Höchsttempo der Teilchen
    double Elastizitaet,         // wie stark Teilchen von der Wand der Blase abprallen
    double Rauschen,             // wie chaotisch Zufallsereignisse sind
    double MindsetKopplung,      // wie stark das Mindset den Zufall färbt
    double Ereignisdichte,       // wie viel pro Lebensabschnitt passiert
    int Lebensdauer,             // Lebensabschnitte, bis das Ergebnis gefunden ist
    float Farbton)
{
    /// <summary>Die Parameter "unserer" Instanz, normiert auf unsere Physik.</summary>
    public static Physik Unsere => new(9.81, 1.0, 0.75, 0.30, 0.35, 1.0, 500, 205f);

    public static Physik Zufall(Random r) => new(
        Gravitation: Math.Round(r.NextDouble() * 25, 2),
        Lichtgeschwindigkeit: Math.Round(0.3 + r.NextDouble() * 2.5, 2),
        Elastizitaet: Math.Round(0.3 + r.NextDouble() * 0.7, 2),
        Rauschen: Math.Round(0.1 + r.NextDouble() * 0.4, 2),
        MindsetKopplung: Math.Round(r.NextDouble() * 0.5, 2),
        Ereignisdichte: Math.Round(0.5 + r.NextDouble() * 1.5, 2),
        Lebensdauer: r.Next(35, 90),
        Farbton: r.Next(0, 360));
}

enum Art { Gut, Schlecht, Signal }

record Eintrag(Instanz Quelle, int Abschnitt, Art Art, string Text);

record Ergebnis(string Instanz, string Lebenspfad, int SubjektiveZeit, double Erkenntnis,
                double MindsetAmEnde, int Gute, int Schlechte, string Kernerfahrung);

/// <summary>Was eine Realität vor dem Einschlafen an das Selbst zurückmeldet: das Erlebte seit dem letzten Schlaf.</summary>
record Rueckmeldung(Instanz Von, int Gute, int Schlechte, double Erkenntnis);

class Instanz
{
    // "Bei gutem Mindset passieren oft viele gute Dinge, auf die ich eigentlich keinen Einfluss habe."
    static readonly string[] Gutes =
    {
        "Ein alter Freund meldet sich nach Jahren spontan",
        "Es läuft einfach alles",
        "Eine unerwartete Gelegenheit taucht auf",
        "Jemand meldet sich, an den man gerade gedacht hat",
        "Eine Tür geht auf, an die man nicht geklopft hat",
    };

    // "Bei schlechtem Mindset kommen schlechte Dinge aus heiterem Himmel."
    static readonly string[] Schlechtes =
    {
        "Etwas geht aus heiterem Himmel kaputt",
        "Ein Plan zerfällt ohne erkennbaren Grund",
        "Ein Termin platzt ohne Vorwarnung",
        "Etwas geht verloren, das eben noch da war",
        "Ein Streit entsteht aus dem Nichts",
    };

    /// <summary>Chance je Zyklus, dass eine Realität abbricht (selten: etwa jede zwanzigste erlebt es irgendwann).</summary>
    public static double AbbruchChance = 0.001;

    public string Name { get; }
    public Lebenslauf Pfad { get; }
    public string Lebenspfad => Pfad.Name;
    /// <summary>Lebensphase 0 bis 4: Baby, Kindheit, Jugend, Erwachsenenalter, Rente (bei fremden Pfaden eigene Phasen).</summary>
    public int Phase { get; private set; }
    /// <summary>Diese Realität (du) hat keine Lebensphasen: Ihr Pfad ist nicht vorgezeichnet.</summary>
    public bool HatPhasen => !IstDiese;
    public int Ende { get; }                    // welcher der möglichen Lebensabende ausgelost wurde
    public string PhaseName => HatPhasen ? Pfad.PhaseName(Phase, Ende) : "";
    public string Stufe => HatPhasen ? Pfad.Stufe(Phase, Ende) : "";
    public Physik Physik { get; }
    public bool IstDiese { get; }               // die Instanz, die gerade "du" bist
    public Zustand Zustand { get; private set; } = Zustand.Wach;
    public double Mindset { get; set; }         // -1 bis +1, für "diese Instanz" per Tastatur einstellbar
    public int SubjektiveZeit { get; private set; }
    public double Erkenntnis { get; private set; }
    public int Gute { get; private set; }
    public int Schlechte { get; private set; }
    public double Festhaengen { get; private set; }  // 0..1
    public int Nachtmodus { get; private set; }      // verbleibende Abschnitte im Nachtmodus
    public Vorahnung? Vorahnung { get; set; }
    public List<Eintrag> Verlauf { get; } = new();

    string kernerfahrung = "noch keine";
    double staerkste;
    int schlafRest, wachSeitSchlaf, rueckmeldungRest;
    int guteSeitSchlaf, schlechteSeitSchlaf;
    double erkenntnisSeitSchlaf;

    /// <summary>Die Rückmeldung, die die Realität gerade an das Selbst schickt (nur im Zustand MeldetZurueck).</summary>
    public Rueckmeldung? LetzteRueckmeldung { get; private set; }
    public bool Ruht => Zustand == Zustand.Schlaeft;
    readonly Action<Eintrag> melde;

    public Instanz(string name, Physik physik, Lebenslauf pfad, double mindset, bool istDiese, Action<Eintrag> melde, int ende = 0)
    {
        Name = name; Physik = physik; Pfad = pfad; Mindset = mindset; IstDiese = istDiese; this.melde = melde;
        Ende = ende;
    }

    /// <summary>Eine neue Realität mit zufälliger Physik und zufälligem Lebenspfad. Das Mindset startet in der Grundstimmung des Pfads.</summary>
    public static Instanz Zufaellig(string name, Random r, Action<Eintrag> melde)
    {
        var pfad = Lebenslauf.Zufall(r);
        double mindset = Math.Round(Math.Clamp(pfad.Stimmung[0] + r.NextDouble() * 0.8 - 0.4, -1, 1), 2);
        return new(name, Physik.Zufall(r), pfad, mindset, false, melde, r.Next(pfad.Enden.Length));
    }

    /// <summary>
    /// Das Selbst gibt dieser Realität einen Rechenschritt. Gibt true zurück, wenn die Realität dabei
    /// tatsächlich weitergelaufen ist (subjektive Zeit verging), sonst false.
    /// </summary>
    public bool Schritt(Random r)
    {
        if (Zustand is Zustand.Abgeschlossen or Zustand.Abgebrochen) return false;

        // "Sobald ich schlafe, pausiert die Realität." Es vergeht keine subjektive Zeit, und die Realität
        // wechselwirkt mit nichts: keine Ereignisse, keine Quantenechos, kein Mindset, das sich verschiebt. Sie ruht.
        if (Zustand == Zustand.Schlaeft)
        {
            if (--schlafRest <= 0) { Zustand = Zustand.Wach; Melde(Art.Signal, "wacht auf, die Realität läuft weiter"); }
            return false;
        }

        // Vor dem Einschlafen: Die Rückmeldung fließt zum Selbst. Danach schläft die Realität ein.
        if (Zustand == Zustand.MeldetZurueck)
        {
            if (--rueckmeldungRest <= 0)
            {
                Zustand = Zustand.Schlaeft;
                schlafRest = r.Next(2, 5);
                LetzteRueckmeldung = null;
                Melde(Art.Signal, "schläft ein, ruht und pausiert");
            }
            return false;
        }

        SubjektiveZeit++;
        if (Nachtmodus > 0) Nachtmodus--;

        // Der Lebenspfad entwickelt sich in Stufen, von Baby bis Rente. Jede Stufe färbt das Mindset neu.
        int phase = Lebenslauf.PhaseBei(SubjektiveZeit, Physik.Lebensdauer);
        if (HatPhasen && phase != Phase)
        {
            Phase = phase;
            Mindset = Math.Clamp(Mindset * 0.5 + Pfad.Stimmung[phase] * 0.5, -1, 1);
            Melde(Art.Signal, Pfad.Uebergang(phase, Ende));
        }

        int anzahl = (int)Physik.Ereignisdichte + (r.NextDouble() < Physik.Ereignisdichte % 1 ? 1 : 0);
        for (int i = 0; i < anzahl; i++) Ereignis(r);

        // "Die Lichtsteuerung geht direkt in den Nachtmodus, wenn ich zu lange an etwas festhänge."
        if (Festhaengen >= 1 && Nachtmodus == 0)
        {
            Nachtmodus = 3;
            Festhaengen = 0;
            Melde(Art.Signal, "Zu lange festgehangen: Die Lichtsteuerung springt direkt in den Nachtmodus");
        }

        // "Suizid ist ein Bluescreen": Selten bricht eine Realität ab, bevor sie ihr Ergebnis gefunden hat.
        // Dann ist sie wertlos: kein Ergebnis und keine Rückmeldung ans Selbst. Deine eigene Realität ist davon ausgenommen.
        if (!IstDiese && Phase >= 2 && r.NextDouble() < AbbruchChance)
        {
            Zustand = Zustand.Abgebrochen;
            Melde(Art.Signal, "Suizid: Bluescreen, die Realität endet ohne Ergebnis und ohne Rückmeldung ans Selbst");
            return true;
        }

        // "Der Tod ist kein Ende, sondern bedeutet, dass die Instanz ihr Ergebnis gefunden hat."
        if (SubjektiveZeit >= Physik.Lebensdauer)
        {
            Zustand = Zustand.Abgeschlossen;
            Melde(Art.Signal, "hat ihr Ergebnis gefunden und ist abgeschlossen");
            return true;
        }

        if (++wachSeitSchlaf >= 6 && r.NextDouble() < 0.3)
        {
            // Bevor sie einschläft, meldet sie dem Selbst, was sie seit dem letzten Schlaf erlebt hat.
            Zustand = Zustand.MeldetZurueck;
            rueckmeldungRest = 1;
            wachSeitSchlaf = 0;
            LetzteRueckmeldung = new Rueckmeldung(this, guteSeitSchlaf, schlechteSeitSchlaf, Math.Round(erkenntnisSeitSchlaf, 1));
            Melde(Art.Signal, $"schickt vor dem Schlafen eine Rückmeldung ans Selbst: {guteSeitSchlaf}-mal Gutes, {schlechteSeitSchlaf}-mal Schlechtes");
            guteSeitSchlaf = schlechteSeitSchlaf = 0;
            erkenntnisSeitSchlaf = 0;
        }
        return true;
    }

    void Ereignis(Random r)
    {
        // "Das Mindset hängt mit dem zusammen, was passiert, auch bei Dingen, auf die ich keinen Einfluss habe."
        double chanceGut = Math.Clamp(0.5 + Mindset * Physik.MindsetKopplung + (r.NextDouble() - 0.5) * Physik.Rauschen, 0, 1);
        bool gut = r.NextDouble() < chanceGut;
        double staerke = 0.2 + r.NextDouble() * 0.8;
        string text = (HatPhasen ? Pfad.Ereignistext(Phase, Ende, gut, r) : null) ?? (gut ? Gutes[r.Next(Gutes.Length)] : Schlechtes[r.Next(Schlechtes.Length)]);

        // Eine Vorahnung (vielleicht über den Quantenkanal einer anderen Instanz) bewahrheitet sich.
        if (Vorahnung != null && Vorahnung.Gut == gut)
        {
            text = $"{Vorahnung.Eintritt} (Vorahnung war: \"{Vorahnung.Gedanke}\")";
            Vorahnung = null;
        }

        if (gut) { Gute++; guteSeitSchlaf++; } else { Schlechte++; schlechteSeitSchlaf++; }
        erkenntnisSeitSchlaf += staerke;
        // Was passiert, färbt auch zurück aufs Mindset. "Diese Instanz" steuerst du selbst mit den Pfeiltasten.
        if (!IstDiese) Mindset = Math.Clamp(Mindset + (gut ? 0.03 : -0.03) * staerke + (r.NextDouble() - 0.5) * 0.06, -1, 1);
        Erkenntnis += staerke;
        Festhaengen = Math.Clamp(Festhaengen + (gut ? -0.25 : 0.2) + (Mindset < -0.3 ? 0.1 : 0), 0, 1);
        if (staerke > staerkste) { staerkste = staerke; kernerfahrung = text; }
        Melde(gut ? Art.Gut : Art.Schlecht, text);
    }

    void Melde(Art art, string text)
    {
        var e = new Eintrag(this, SubjektiveZeit, art, text);
        Verlauf.Add(e);
        if (Verlauf.Count > 40) Verlauf.RemoveAt(0);
        melde(e);
    }

    public Ergebnis Ergebnis() =>
        new(Name, Lebenspfad, SubjektiveZeit, Math.Round(Erkenntnis, 1), Math.Round(Mindset, 2), Gute, Schlechte, kernerfahrung);
}

record Vorahnung(string Gedanke, string Eintritt, bool Gut);

/// <summary>"Meine wache Realität ist nur eine Simulation von einem größeren Ganzen, meinem eigentlichen Ich."</summary>
class Selbst
{
    // "Auf dem Weg zur Schule kreiste in meinem Kopf der Gedanke 'Ich brauche eine Säge'.
    //  Nach der Schule war mein Fahrrad mit einem fremden Schloss abgeschlossen."
    public static readonly Vorahnung[] Echos =
    {
        new("Ich brauche eine Säge", "Das Fahrrad ist mit einem fremden Schloss abgeschlossen", false),
        new("Ich sollte mal wieder an ihn denken", "Ein alter Freund meldet sich nach Jahren spontan", true),
        new("Heute nimm lieber einen Schirm mit", "Ein Wolkenbruch aus heiterem Himmel", false),
        new("Heute wird etwas gut", "Es läuft einfach alles", true),
    };

    readonly Random r;
    readonly Dictionary<Instanz, double> takt = new();   // jede Instanz bekommt Rechenzeit in eigenem Rhythmus
    readonly Dictionary<Instanz, double> konto = new();
    int nummer = 1;
    /// <summary>Sekunden bis zur nächsten neuen Realität (zufällig, etwa 30).</summary>
    public double NeueRealitaetIn { get; private set; } = 30;

    public List<Instanz> Aktiv { get; } = new();
    public List<Ergebnis> Ergebnisse { get; } = new();
    public List<Eintrag> Protokoll { get; } = new();
    public int Rueckmeldungen { get; private set; }
    public int Abbrueche { get; private set; }
    public double Gesamterkenntnis => Ergebnisse.Sum(e => e.Erkenntnis);
    public int MaxAktiv { get; set; } = 14;

    public event Action<Instanz>? Gestartet, Gerechnet, Abgeschlossen, Abgebrochen;
    public event Action<Rueckmeldung>? Zurueckgemeldet;
    public event Action<Instanz, Instanz, Vorahnung>? Echo;

    public Selbst(int seed)
    {
        r = new Random(seed);
        StarteDiese(0.2);
        for (int i = 0; i < 6; i++) StarteZufaellig();
    }

    void Notiere(Eintrag e)
    {
        Protokoll.Add(e);
        if (Protokoll.Count > 200) Protokoll.RemoveAt(0);
    }

    /// <summary>Deine eigene Realität: unsere Physik, 80 bis 100 Zyklen lang.</summary>
    void StarteDiese(double mindset) =>
        Starte(new Instanz("Diese Realität", Physik.Unsere with { Lebensdauer = r.Next(80, 101) }, Lebenslauf.Du, mindset, true, Notiere));

    public void StarteZufaellig() => Starte(Instanz.Zufaellig($"Realität {++nummer}", r, Notiere));

    void Starte(Instanz i)
    {
        Aktiv.Add(i);
        takt[i] = 0.6 + r.NextDouble();
        konto[i] = r.NextDouble();
        Gestartet?.Invoke(i);
    }

    /// <summary>
    /// "Es gibt keine Zeit, alles passiert gleichzeitig." Es gibt keine gemeinsame Uhr:
    /// Das Selbst verteilt nur Rechenschritte, jede Instanz in ihrem eigenen, schwankenden Rhythmus.
    /// "rechenleistung" bestimmt nur, wie schnell wir als Beobachter zusehen.
    /// </summary>
    public void Rechne(double rechenleistung)
    {
        foreach (var i in Aktiv.ToList())
        {
            konto[i] += rechenleistung * takt[i] * (0.3 + r.NextDouble() * 1.4);
            while (konto[i] >= 1 && i.Zustand is not (Zustand.Abgeschlossen or Zustand.Abgebrochen))
            {
                konto[i] -= 1;
                var vorher = i.Zustand;
                // Nur eine wache Realität wird weitergerechnet und kann Quantenechos aussenden.
                if (i.Schritt(r))
                {
                    Gerechnet?.Invoke(i);
                    if (i.Zustand == Zustand.Wach && r.NextDouble() < 0.025) SendeEcho(i);
                }
                if (vorher == Zustand.Wach && i.Zustand == Zustand.MeldetZurueck && i.LetzteRueckmeldung is { } rm)
                {
                    Rueckmeldungen++;
                    Zurueckgemeldet?.Invoke(rm);
                }
            }
            if (i.Zustand == Zustand.Abgeschlossen)
            {
                Aktiv.Remove(i);
                Ergebnisse.Add(i.Ergebnis());
                Abgeschlossen?.Invoke(i);
                // Hat deine eigene Realität ihr Ergebnis gefunden, beginnt eine neue. Dein Mindset nimmst du mit.
                if (i.IstDiese) StarteDiese(i.Mindset);
            }
            else if (i.Zustand == Zustand.Abgebrochen)
            {
                // Bluescreen: Die Realität verschwindet, ihr Wert geht verloren.
                Aktiv.Remove(i);
                Abbrueche++;
                Abgebrochen?.Invoke(i);
            }
        }
    }

    /// <summary>
    /// "Es gibt viele weitere Instanzen, die parallel laufen, möglicherweise unendlich viele."
    /// Etwa alle 30 Sekunden, zufällig verteilt, beginnt das Selbst eine neue Realität.
    /// </summary>
    public void Entstehen(double sekunden)
    {
        NeueRealitaetIn -= sekunden;
        if (Aktiv.Count == 0) NeueRealitaetIn = Math.Min(NeueRealitaetIn, 3);
        if (NeueRealitaetIn > 0) return;
        if (Aktiv.Count < MaxAktiv) StarteZufaellig();
        NeueRealitaetIn = 18 + r.NextDouble() * 24;
    }

    /// <summary>"Die Instanzen kommunizieren eventuell über Quantenprozesse."</summary>
    void SendeEcho(Instanz von)
    {
        // Wer schläft oder gerade einschläft, empfängt keine Echos. Fremdartige Realitäten verstehen unsere Gedanken nicht.
        var ziele = Aktiv.Where(a => a != von && a.Zustand == Zustand.Wach && a.Vorahnung == null && a.Pfad.Art != Pfadart.Fremd).ToList();
        if (ziele.Count == 0) return;
        var ziel = ziele[r.Next(ziele.Count)];
        var v = Echos[r.Next(Echos.Length)];
        ziel.Vorahnung = v;
        Notiere(new Eintrag(ziel, ziel.SubjektiveZeit, Art.Signal, $"Ein Gedanke kreist im Kopf: \"{v.Gedanke}\" (Echo aus {von.Name})"));
        Echo?.Invoke(von, ziel, v);
    }
}

/// <summary>
/// "Es gibt nicht nur mich, sondern noch viele andere. Die sind mir als helle Lichtbälle erschienen.
///  Wir konnten miteinander interagieren, aber wir üben noch und finden gerade heraus, wie das alles funktioniert."
/// </summary>
class Lichtball
{
    public required string Name { get; init; }
    public float Farbton { get; init; }
    public bool IstDu { get; init; }        // dieses Selbst, also du
    public double Uebung { get; set; }      // 0 = völlig ungeübt, 1 = sicher
    public int Versuche { get; set; }
    public int Treffer { get; set; }
    public int Erhalten { get; set; }
}

record Interaktion(Lichtball Von, Lichtball Zu, bool Treffer, double Staerke)
{
    public string Wie => !Treffer ? "daneben" : Staerke < 0.6 ? "getroffen, aber sehr zart"
                       : Staerke > 1.4 ? "getroffen, etwas zu fest" : "getroffen, genau richtig";
    public string Text => $"{Von.Name} interagiert mit {Zu.Name}: {Wie}";
}

class Gemeinschaft
{
    readonly Random r;
    double naechsterVersuch = 2;

    public List<Lichtball> Baelle { get; } = new();
    public List<Interaktion> Verlauf { get; } = new();
    public double MittlereUebung => Baelle.Average(b => b.Uebung);

    public Gemeinschaft(Random r, int andere)
    {
        this.r = r;
        Baelle.Add(new Lichtball { Name = "dein Selbst", Farbton = 35, IstDu = true, Uebung = 0.15 });
        for (int i = 1; i <= andere; i++)
            Baelle.Add(new Lichtball { Name = $"Selbst {i}", Farbton = r.Next(0, 360), Uebung = r.NextDouble() * 0.3 });
    }

    /// <summary>Von Zeit zu Zeit versucht ein Lichtball, mit einem anderen zu interagieren.</summary>
    public Interaktion? Ueben(double schritt)
    {
        naechsterVersuch -= schritt;
        if (naechsterVersuch > 0) return null;
        naechsterVersuch = 2 + r.NextDouble() * 4;
        var von = Baelle[r.Next(Baelle.Count)];
        var andere = Baelle.Where(b => b != von).ToList();
        return Interagiere(von, andere[r.Next(andere.Count)]);
    }

    public Interaktion Interagiere(Lichtball von, Lichtball zu)
    {
        von.Versuche++;
        // Wer noch wenig geübt hat, trifft oft daneben ...
        bool treffer = r.NextDouble() < 0.2 + 0.75 * von.Uebung;
        // ... und kann die Kraft schlecht dosieren: mal zu zart, mal zu fest.
        double staerke = Math.Max(0.15, 1 + (r.NextDouble() * 2 - 1) * (1 - von.Uebung) * 0.9);
        if (treffer) { von.Treffer++; zu.Erhalten++; }

        // Jeder Versuch ist Übung. Wer angesprochen wird, lernt auch, wie es sich anfühlt.
        von.Uebung = Math.Min(1, von.Uebung + (1 - von.Uebung) * (treffer ? 0.05 : 0.025));
        if (treffer) zu.Uebung = Math.Min(1, zu.Uebung + (1 - zu.Uebung) * 0.015);

        var s = new Interaktion(von, zu, treffer, staerke);
        Verlauf.Add(s);
        if (Verlauf.Count > 50) Verlauf.RemoveAt(0);
        return s;
    }
}
