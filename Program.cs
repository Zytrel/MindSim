// Instanz-Simulation: ein verspieltes Spielzeugmodell zu "Thesen.md".
// Ein übergeordnetes Selbst lässt viele Instanzen mit eigenen Physik-Parametern laufen.
// Es gibt keine globale Uhr: Das Selbst gibt den Instanzen in zufälliger Reihenfolge Rechenzeit,
// jede Instanz zählt nur ihre eigene, subjektive Zeit. Schlaf pausiert eine Instanz,
// das Mindset verschiebt die Wahrscheinlichkeit guter und schlechter Zufallsereignisse,
// und am Ende meldet jede Instanz ihr Ergebnis an das Selbst zurück.
//
// Aufruf:  dotnet run -- [AnzahlInstanzen] [Seed] [-v]
//   -v  zeigt jedes einzelne Ereignis (sonst nur die besonderen)

using InstanzSimulation;

int anzahl = args.Length > 0 && int.TryParse(args[0], out var a) ? a : 4;
int seed = args.Length > 1 && int.TryParse(args[1], out var s) ? s : Environment.TickCount;
bool ausfuehrlich = args.Contains("-v");

var selbst = new Selbst(seed, ausfuehrlich);
for (int i = 0; i < anzahl; i++) selbst.StarteInstanz();
selbst.LaufenLassen();
selbst.Bilanz();

// Per Doppelklick gestartet? Dann das Fenster offen lassen, bis eine Taste gedrückt wird.
if (!Console.IsOutputRedirected && !Console.IsInputRedirected)
{
    Console.WriteLine("\nTaste drücken zum Beenden ...");
    Console.ReadKey(true);
}

namespace InstanzSimulation
{
    enum Zustand { Wach, Schlaeft, Abgeschlossen }

    /// <summary>Die festen Naturgesetze einer Instanz. Innerhalb der Instanz unveränderlich.</summary>
    record Physik(double Rauschen, double MindsetKopplung, double Ereignisdichte, int Lebensdauer)
    {
        public static Physik Zufall(Random r) => new(
            Rauschen: Math.Round(0.1 + r.NextDouble() * 0.4, 2),       // wie chaotisch die Welt ist
            MindsetKopplung: Math.Round(r.NextDouble() * 0.5, 2),      // wie stark das Mindset den Zufall färbt
            Ereignisdichte: Math.Round(0.5 + r.NextDouble() * 1.5, 2), // wie viel pro Lebensabschnitt passiert
            Lebensdauer: r.Next(25, 60));                              // Lebensabschnitte bis zum natürlichen Ende

        public override string ToString() =>
            $"Rauschen={Rauschen}, Kopplung={MindsetKopplung}, Dichte={Ereignisdichte}, Dauer={Lebensdauer}";
    }

    /// <summary>Was eine abgeschlossene Instanz an das Selbst zurückmeldet.</summary>
    record Ergebnis(string Instanz, string Lebenspfad, int SubjektiveZeit, int Rechenschritte,
                    double Erkenntnis, double MindsetAmEnde, int Gute, int Schlechte, string Kernerfahrung);

    class Instanz
    {
        static readonly string[] Pfade =
            { "Musiker", "Handwerkerin", "Forscher", "Gärtnerin", "Programmierer", "Lehrerin", "Reisender", "Köchin" };

        static readonly string[] GuteEreignisse =
        {
            "Ein alter Freund meldet sich nach Jahren spontan",
            "Alles läuft einfach",
            "Eine unerwartete Gelegenheit taucht auf",
            "Ein Fremder hilft im richtigen Moment",
            "Eine Idee fällt einem einfach zu",
        };

        static readonly string[] SchlechteEreignisse =
        {
            "Etwas geht aus heiterem Himmel kaputt",
            "Die Lichtsteuerung springt grundlos in den Nachtmodus",
            "Ein Plan zerfällt ohne erkennbaren Grund",
            "Ein Missverständnis kostet viel Kraft",
            "Das Fahrrad ist mit einem fremden Schloss abgeschlossen",
        };

        public string Name { get; }
        public string Lebenspfad { get; }
        public Physik Physik { get; }
        public Zustand Zustand { get; private set; } = Zustand.Wach;
        public double Mindset { get; private set; }   // -1 (düster) bis +1 (strahlend)
        public int SubjektiveZeit { get; private set; } // nur wache Lebensabschnitte zählen
        public int Rechenschritte { get; private set; } // wie oft das Selbst hier vorbeigeschaut hat

        double erkenntnis;
        int gute, schlechte, schlafRest, wachSeitSchlaf;
        string? vorahnung;           // ein Echo aus einer anderen Instanz
        string kernerfahrung = "noch keine";
        double staerkstesEreignis;
        readonly Random r;
        readonly Action<string> log;
        readonly bool ausfuehrlich;

        public Instanz(string name, Random r, Action<string> log, bool ausfuehrlich)
        {
            Name = name;
            this.r = r;
            this.log = log;
            this.ausfuehrlich = ausfuehrlich;
            Physik = Physik.Zufall(r);
            Lebenspfad = Pfade[r.Next(Pfade.Length)];
            Mindset = Math.Round(r.NextDouble() * 1.2 - 0.6, 2);
        }

        /// <summary>Quantenkanal: eine andere Instanz schickt einen Gedanken herüber.</summary>
        public void EmpfangeEcho(string gedanke) => vorahnung ??= gedanke;

        /// <summary>Das Selbst gibt dieser Instanz einen Rechenschritt.</summary>
        public void Schritt()
        {
            Rechenschritte++;
            if (Zustand == Zustand.Schlaeft)
            {
                // Pausiert: keine subjektive Zeit vergeht, nur der Schlaf wird abgebaut.
                if (--schlafRest <= 0) { Zustand = Zustand.Wach; Mindset = Klemme(Mindset * 0.8); } // Schlaf glättet das Mindset
                return;
            }

            SubjektiveZeit++;
            int ereignisse = (int)Physik.Ereignisdichte + (r.NextDouble() < Physik.Ereignisdichte % 1 ? 1 : 0);
            for (int i = 0; i < ereignisse; i++) Ereignis();

            if (SubjektiveZeit >= Physik.Lebensdauer) { Zustand = Zustand.Abgeschlossen; return; }

            if (++wachSeitSchlaf >= 3 && r.NextDouble() < 0.5)
            {
                Zustand = Zustand.Schlaeft;
                schlafRest = r.Next(1, 4);
                wachSeitSchlaf = 0;
                if (ausfuehrlich) log($"  {Name} schläft ein, die Realität pausiert");
            }
        }

        void Ereignis()
        {
            // Kern des Modells: Das Mindset verschiebt die Chance auf ein gutes Ereignis,
            // obwohl die Instanz das Ereignis selbst nicht beeinflusst.
            double chanceGut = Klemme01(0.5 + Mindset * Physik.MindsetKopplung + (r.NextDouble() - 0.5) * Physik.Rauschen);
            bool gut = r.NextDouble() < chanceGut;
            double staerke = Math.Round(0.2 + r.NextDouble() * 0.8, 2);

            string text = gut ? GuteEreignisse[r.Next(GuteEreignisse.Length)]
                              : SchlechteEreignisse[r.Next(SchlechteEreignisse.Length)];

            // Eine Vorahnung aus einer anderen Instanz macht ein schlechtes Ereignis leichter.
            bool vorbereitet = !gut && vorahnung != null;
            if (vorbereitet)
            {
                log($"  {Name}: Vorahnung \"{vorahnung}\" bewahrheitet sich -> {text}, aber man ist vorbereitet");
                staerke = Math.Round(staerke / 2, 2);
                vorahnung = null;
            }

            if (gut) gute++; else schlechte++;
            Mindset = Klemme(Mindset + (gut ? 0.08 : -0.08) * staerke);
            // Auch schlechte Erfahrungen bringen Erkenntnis, gute nur etwas mehr.
            erkenntnis += staerke * (gut ? 1.0 : 0.7);

            if (staerke > staerkstesEreignis) { staerkstesEreignis = staerke; kernerfahrung = text; }

            if (ausfuehrlich || (staerke > 0.9 && !vorbereitet))
                log($"  {Name} (Abschnitt {SubjektiveZeit,2}, Mindset {Mindset,5:+0.00;-0.00; 0.00}): {(gut ? "+" : "-")} {text}");
        }

        public Ergebnis Ergebnis() => new(Name, Lebenspfad, SubjektiveZeit, Rechenschritte,
            Math.Round(erkenntnis, 1), Math.Round(Mindset, 2), gute, schlechte, kernerfahrung);

        static double Klemme(double x) => Math.Clamp(x, -1, 1);
        static double Klemme01(double x) => Math.Clamp(x, 0, 1);
    }

    /// <summary>Das eigentliche Ich: startet Instanzen, verteilt Rechenzeit und sammelt Ergebnisse.</summary>
    class Selbst
    {
        static readonly string[] Echos = { "Ich brauche eine Säge", "Bleib heute wach", "Ruf ihn mal an", "Nimm den anderen Weg" };

        readonly Random r;
        readonly bool ausfuehrlich;
        readonly List<Instanz> instanzen = new();
        readonly List<Ergebnis> ergebnisse = new();
        int naechsteNummer = 1;

        public Selbst(int seed, bool ausfuehrlich)
        {
            r = new Random(seed);
            this.ausfuehrlich = ausfuehrlich;
            Console.WriteLine($"Das Selbst erwacht (Seed {seed}).\n");
        }

        public void StarteInstanz()
        {
            var i = new Instanz($"Realität-{naechsteNummer++}", r, Console.WriteLine, ausfuehrlich);
            instanzen.Add(i);
            Console.WriteLine($"Starte {i.Name} als {i.Lebenspfad}, Mindset {i.Mindset:+0.00;-0.00; 0.00}");
            Console.WriteLine($"  Physik: {i.Physik}");
        }

        public void LaufenLassen()
        {
            Console.WriteLine("\nAlle Realitäten laufen \"gleichzeitig\": Es gibt keine gemeinsame Uhr.\n");
            while (instanzen.Count > 0)
            {
                // Keine globale Zeit: Das Selbst schaut in zufälliger Reihenfolge bei den Instanzen vorbei.
                var instanz = instanzen[r.Next(instanzen.Count)];
                instanz.Schritt();

                // Gelegentlich sickert ein Gedanke von einer Instanz in eine andere durch.
                if (instanzen.Count > 1 && r.NextDouble() < 0.02)
                {
                    var ziel = instanzen[r.Next(instanzen.Count)];
                    if (ziel != instanz)
                    {
                        string echo = Echos[r.Next(Echos.Length)];
                        ziel.EmpfangeEcho(echo);
                        Console.WriteLine($"  ~ Echo von {instanz.Name} zu {ziel.Name}: \"{echo}\"");
                    }
                }

                if (instanz.Zustand == Zustand.Abgeschlossen)
                {
                    // Der Tod ist kein Ende: Die Instanz hat ihr Ergebnis gefunden.
                    instanzen.Remove(instanz);
                    var e = instanz.Ergebnis();
                    ergebnisse.Add(e);
                    Console.WriteLine($"\n* {e.Instanz} ({e.Lebenspfad}) ist abgeschlossen und meldet ihr Ergebnis:");
                    Console.WriteLine($"    Subjektiv erlebt: {e.SubjektiveZeit} Lebensabschnitte, vom Selbst {e.Rechenschritte}-mal besucht");
                    Console.WriteLine($"    Ereignisse: {e.Gute} gute, {e.Schlechte} schlechte, Mindset am Ende {e.MindsetAmEnde:+0.00;-0.00; 0.00}");
                    Console.WriteLine($"    Erkenntnis: {e.Erkenntnis:0.0}, prägendste Erfahrung: \"{e.Kernerfahrung}\"\n");
                }
            }
        }

        public void Bilanz()
        {
            Console.WriteLine("Das Selbst wertet alle Ergebnisse aus:\n");
            Console.WriteLine($"  {"Realität",-12} {"Pfad",-14} {"Zeit",5} {"Gut",4} {"Schl.",5} {"Mindset",8} {"Erkenntnis",11}");
            foreach (var e in ergebnisse.OrderByDescending(e => e.Erkenntnis))
                Console.WriteLine($"  {e.Instanz,-12} {e.Lebenspfad,-14} {e.SubjektiveZeit,5} {e.Gute,4} {e.Schlechte,5} {e.MindsetAmEnde,8:+0.00;-0.00; 0.00} {e.Erkenntnis,11:0.0}");

            if (ergebnisse.Count == 0) return;
            double gesamt = ergebnisse.Sum(e => e.Erkenntnis);
            Console.WriteLine($"\n  Gesamterkenntnis des Selbst: {gesamt:0.0}");
            Console.WriteLine($"  Abschlussreihenfolge: {string.Join(" -> ", ergebnisse.Select(e => e.Instanz))}");
            Console.WriteLine("  (Die Reihenfolge hängt nicht von einer gemeinsamen Zeit ab, nur davon, wann das Selbst wo vorbeischaut.)");
        }
    }
}
