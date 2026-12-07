// MindSim 3D: eine begehbare Darstellung der Thesen.
// Steuerung nur mit der Maus: ziehen = drehen, Mausrad = zoomen, Klick = Realität oder Selbst wählen,
// alles andere über die Knöpfe unten rechts und in den Bedienfeldern.
// Tastenkürzel gibt es zusätzlich: 0-4, N, D, S, B, H, +/-, Pfeil hoch/runter.
using System.Numerics;
using Raylib_cs;
using MindSim;

string? screenshot = null, fokus = null; double vorlauf = 0;
for (int i = 0; i < args.Length - 1; i++)
    if (args[i] == "--screenshot")
    {
        screenshot = args[i + 1];
        vorlauf = args.Length > i + 2 && double.TryParse(args[i + 2], out var v) ? v : 40;
        fokus = args.Length > i + 3 ? args[i + 3] : null;   // "rueckmeldung", "schlaf", "abschied", "fremd", "dunkel", "abend", "bluescreen", "hilfe" oder "beweis" für Vorschaubilder
    }

new Ansicht().Laufen(screenshot, vorlauf, fokus);

namespace MindSim
{
    /// <summary>Alles, was nur zur Darstellung einer Instanz gehört (Position, Teilchen, Funken).</summary>
    class Blase
    {
        public required Instanz Instanz;
        public float Bahnradius, Neigung, Knoten, Phase, Winkel;
        public float Licht = 1, Groesse = 0, Puls;
        public float Schlaf;          // 0 = wach, 1 = ruht ganz (weicher Übergang für die Ruhe-Animation)
        public float StromTakt;       // bis zum nächsten Lichtpunkt des Rückmeldungsstroms
        public float StromRest;       // wie lange der kurze Rückmeldungsstrom noch fließt (Sekunden)
        public bool Verpufft;         // beim Abschied: Die Blase hat sich ganz zusammengezogen
        public float ZeichenTakt;     // bis zum nächsten aufsteigenden "z" im Schlaf
        public Vector3 Position;
        public Vector3[] Teilchen = new Vector3[36];
        public Vector3[] Tempo = new Vector3[36];
        public Vector3[] Ruheplatz = new Vector3[36];   // wo sich die Teilchen im Schlaf niederlegen
        public bool Rueckkehr; public float RueckkehrT;
        public bool Bluescreen;       // Abbruch: Die Blase friert ein, wird blau und erlischt. Nichts wandert zum Selbst.
        public const float Radius = 1.5f;
    }

    record struct Funke(Vector3 Pos, Vector3 Tempo, Color Farbe, float Leben);
    record struct Lichtpuls(Blase Ziel, float T, bool Hinweg);
    record struct Quantenpaar(Blase Von, Blase Zu, float T);
    record struct InteraktionFlug(Interaktion Interaktion, int Von, int Zu, Vector3 Ablenkung, float T, float Dauer);
    record struct Rueckfluss(Blase Von, float T, float Dauer, float Drehung, Color Farbe);
    record struct Schlafzeichen(Blase Von, Vector3 Versatz, float T);

    class Ansicht
    {
        Selbst selbst = null!;
        readonly Random r = new();
        readonly Dictionary<Instanz, Blase> blasen = new();
        readonly List<Funke> funken = new();
        readonly List<Lichtpuls> pulse = new();
        readonly List<Quantenpaar> quanten = new();
        readonly List<(Vector3 Pos, float Groesse)> sterne = new();
        Gemeinschaft gemeinschaft;
        readonly List<InteraktionFlug> fluege = new();
        readonly List<Rueckfluss> rueckfluesse = new();
        readonly List<Schlafzeichen> schlafzeichen = new();
        Vector3[] ballOrt = Array.Empty<Vector3>(), wackel = Array.Empty<Vector3>(), wackelTempo = Array.Empty<Vector3>();
        float[] ballBlitz = Array.Empty<float>();
        int[] ballMonde = Array.Empty<int>();
        float[] ballWinkel = Array.Empty<float>(), ballAbstand = Array.Empty<float>(), ballHoehe = Array.Empty<float>(), ballDrift = Array.Empty<float>();
        int? gewaehlterBall;

        // Schrift: Für jede Pixelgröße wird ein eigener Satz Buchstaben mit Hinting erzeugt (siehe Schrift.cs).
        readonly Dictionary<int, Schriftsatz?> saetze = new();
        readonly Dictionary<int, Font> schriften = new();   // Notlösung, falls FreeType fehlt
        string? schriftPfad;
        static readonly int[] zeichen = Enumerable.Range(32, 95).Concat("äöüÄÖÜß„“…·–−×→↑↓≈∞%ΞΨΩЖ".Select(c => (int)c)).Distinct().ToArray();
        float ui = 1;   // Skalierung der Oberfläche (folgt der Windows-Anzeigeskalierung, mit Schrift −/+ änderbar)
        const float SchriftStufe = 0.1f;

        // Maussteuerung: Bedienflächen des letzten Bildes, damit Klicks darauf die 3D-Ansicht nicht drehen.
        List<Rectangle> uiFlaechen = new(), uiFlaechenNeu = new();
        Vector2 druckStart;          // wo die linke Maustaste gedrückt wurde (logische Pixel)
        bool druckAufUi, ziehtKamera, beweisBeimDruck, zeigerHand;
        Vector2 Maus => Raylib.GetMousePosition() / ui;
        Camera3D kamera;
        float gier = 0.6f, nick = 0.35f, abstand = 26f, selbstPuls;
        Blase? gewaehlt;
        Vector2 klickStart;
        // Geschwindigkeit: stufenlos und exponentiell. 1× ist der Standard (zwei Stufen langsamer als früher "Normal").
        const double TempoStandard = 0.24, TempoMin = 0.02, TempoMax = 4, TempoSchritt = 1.25;
        static readonly double[] tempoTasten = { 0.1, 0.24, 0.6, 1.6 };
        double tempo = TempoStandard;
        bool pausiert;
        double Leistung => pausiert ? 0 : tempo;
        string TempoText => pausiert ? "Pause" : $"{tempo / TempoStandard:0.0#}×";
        bool beweis, hilfe;   // Die Hilfe öffnet sich erst auf Wunsch.
        float zeitAnsicht;

        public Ansicht()
        {
            NeuesSelbst();

            for (int i = 0; i < 700; i++)
            {
                var d = Vector3.Normalize(new Vector3(Rnd(-1, 1), Rnd(-1, 1), Rnd(-1, 1)));
                sterne.Add((d * Rnd(90, 160), Rnd(0.05f, 0.25f)));
            }
            // "Es gibt nicht nur mich, sondern noch viele andere. Die sind mir als helle Lichtbälle erschienen."
            // Lichtball 0 ist dein eigenes Selbst in der Mitte, die anderen schweben in der Ferne.
            gemeinschaft = new Gemeinschaft(r, 6);
            int n = gemeinschaft.Baelle.Count;
            ballOrt = new Vector3[n]; wackel = new Vector3[n]; wackelTempo = new Vector3[n]; ballBlitz = new float[n]; ballMonde = new int[n];
            ballWinkel = new float[n]; ballAbstand = new float[n]; ballHoehe = new float[n]; ballDrift = new float[n];
            for (int i = 1; i < n; i++)
            {
                ballWinkel[i] = i * MathF.Tau / (n - 1) + 0.4f;
                ballAbstand[i] = Rnd(36, 50);
                ballHoehe[i] = Rnd(-10, 10);
                ballDrift[i] = Rnd(0.012f, 0.03f) * (r.Next(2) == 0 ? -1 : 1);
                ballMonde[i] = r.Next(3, 9);
            }
            BewegeLichtbaelle(0);
        }

        void NeuesSelbst()
        {
            selbst = new Selbst(r.Next());
            selbst.Gestartet += NeueBlase;
            selbst.Gerechnet += i => { if (blasen.TryGetValue(i, out var b)) { pulse.Add(new(b, 0, true)); b.Puls = 1; } };
            selbst.Abgeschlossen += i => { if (blasen.TryGetValue(i, out var b)) { b.Rueckkehr = true; if (gewaehlt == b) gewaehlt = null; } };
            selbst.Abgebrochen += i =>
            {
                if (!blasen.TryGetValue(i, out var b)) return;
                b.Rueckkehr = b.Bluescreen = true;
                b.StromRest = 0;
                rueckfluesse.RemoveAll(f => f.Von == b);
                if (gewaehlt == b) gewaehlt = null;
            };
            selbst.Echo += (von, zu, _) => { if (blasen.TryGetValue(von, out var a) && blasen.TryGetValue(zu, out var b)) quanten.Add(new(a, b, 0)); };
            // Vor dem Einschlafen: Der erste Lichtpunkt des Rückmeldungsstroms startet sofort.
            selbst.Zurueckgemeldet += rm => { if (blasen.TryGetValue(rm.Von, out var b)) { b.StromTakt = 1; b.StromRest = 0.8f; } };
            foreach (var i in selbst.Aktiv) NeueBlase(i);
        }

        float Rnd(float a, float b) => a + (float)r.NextDouble() * (b - a);

        void NeueBlase(Instanz i)
        {
            var b = new Blase
            {
                Instanz = i,
                Bahnradius = i.IstDiese ? 9 : Rnd(7, 16),
                Neigung = Rnd(-0.45f, 0.45f),
                Knoten = Rnd(0, MathF.Tau),
                Phase = Rnd(0, MathF.Tau),
            };
            b.Winkel = b.Phase;
            for (int k = 0; k < b.Teilchen.Length; k++)
            {
                b.Teilchen[k] = new Vector3(Rnd(-1, 1), Rnd(-1, 1), Rnd(-1, 1)) * 0.6f;
                b.Tempo[k] = new Vector3(Rnd(-1, 1), Rnd(-1, 1), Rnd(-1, 1));
                // Ruheplatz: eine flache Mulde am Boden der Blase.
                float a = Rnd(0, MathF.Tau), d = MathF.Sqrt(Rnd(0, 1)) * 0.6f;
                b.Ruheplatz[k] = new Vector3(MathF.Cos(a) * d, -0.98f + Rnd(0, 0.16f) + d * d * 0.35f, MathF.Sin(a) * d);
            }
            blasen[i] = b;
        }

        public void Laufen(string? screenshot, double vorlauf, string? fokus)
        {
            Raylib.SetConfigFlags(ConfigFlags.Msaa4xHint | ConfigFlags.ResizableWindow);
            Raylib.InitWindow(1500, 900, "MindSim 3D: Das Selbst und seine Realitäten");
            Raylib.SetTargetFPS(60);
            schriftPfad = SucheSchrift();
            PasseAnBildschirmAn();
            kamera = new Camera3D(Vector3.Zero, Vector3.Zero, Vector3.UnitY, 45, CameraProjection.Perspective);

            if (screenshot != null)
            {
                // Für Vorschaubilder: eine Weile vorrechnen, dann ein Bild speichern.
                gewaehlt = blasen.Values.First(b => b.Instanz.IstDiese);
                if (fokus == "bluescreen") Instanz.AbbruchChance = 0.05;   // nur fürs Vorschaubild
                for (int f = 0; f < vorlauf * 60; f++) Aktualisiere(1 / 60f);
                // Auf Wunsch weiterrechnen, bis eine Realität gerade zurückmeldet oder schläft, und sie zeigen.
                Blase? Gesucht() => fokus switch
                {
                    "rueckmeldung" => blasen.Values.FirstOrDefault(b => !b.Rueckkehr && b.Instanz.Zustand == Zustand.MeldetZurueck && rueckfluesse.Count(f => f.Von == b) >= 5),
                    "abschied" => blasen.Values.FirstOrDefault(b => b.Rueckkehr && !b.Bluescreen && b.RueckkehrT > 0.3f),
                    "bluescreen" => blasen.Values.FirstOrDefault(b => b.Bluescreen && b.RueckkehrT > 0.3f),
                    "fremd" => blasen.Values.FirstOrDefault(b => !b.Rueckkehr && b.Instanz.Pfad.Art == Pfadart.Fremd && b.Instanz.Phase >= 1),
                    "abend" => blasen.Values.FirstOrDefault(b => !b.Rueckkehr && b.Instanz.HatPhasen && b.Instanz.Phase == 4),
                    "dunkel" => blasen.Values.FirstOrDefault(b => !b.Rueckkehr && b.Instanz.Pfad.Art == Pfadart.Dunkel && b.Instanz.Phase >= 3),
                    "schlaf" => blasen.Values.FirstOrDefault(b => !b.Rueckkehr && b.Instanz.Ruht && b.Schlaf > 0.95f && schlafzeichen.Count(a => a.Von == b) >= 2),
                    _ => null,
                };
                for (int f = 0; fokus != null && f < 120 * 60 && Gesucht() == null; f++) Aktualisiere(1 / 60f);
                if (Gesucht() is { } g) { gewaehlt = g.Rueckkehr ? null : g; abstand = fokus == "schlaf" ? 16 : 22; kamera.Target = g.Position * 0.6f; Aktualisiere(0); }
                hilfe = fokus == "hilfe";
                if (hilfe) gewaehlt = null;
                beweis = fokus == "beweis";
                for (int f = 0; f < 3; f++) Zeichne();
                Raylib.TakeScreenshot(screenshot);
                Raylib.CloseWindow();
                return;
            }

            while (!Raylib.WindowShouldClose())
            {
                Eingabe();
                Aktualisiere(Raylib.GetFrameTime());
                Zeichne();
            }
            Raylib.CloseWindow();
        }

        static string? SucheSchrift()
        {
            string[] kandidaten =
            {
                @"C:\Windows\Fonts\segoeui.ttf", @"C:\Windows\Fonts\arial.ttf",
                "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", "/System/Library/Fonts/Supplemental/Arial.ttf",
            };
            return kandidaten.FirstOrDefault(File.Exists);
        }

        /// <summary>Nur falls FreeType fehlt: die (weichere) Schrift von raylib.</summary>
        Font Schrift(int pixel)
        {
            if (schriften.TryGetValue(pixel, out var f)) return f;
            f = schriftPfad != null ? Raylib.LoadFontEx(schriftPfad, pixel, zeichen, zeichen.Length) : Raylib.GetFontDefault();
            if (schriftPfad != null) Raylib.SetTextureFilter(f.Texture, TextureFilter.Point);
            schriften[pixel] = f;
            return f;
        }

        Schriftsatz? Satz(int pixel)
        {
            if (!saetze.TryGetValue(pixel, out var s))
            {
                s = schriftPfad != null ? Schriftsatz.Lade(schriftPfad, pixel, zeichen) : null;
                saetze[pixel] = s;
            }
            return s;
        }

        /// <summary>
        /// Fenster und Oberfläche passend zum Bildschirm. Die Grundgröße folgt der Windows-Anzeigeskalierung
        /// (z. B. 125 % oder 150 %), die Schrift steht von Anfang an zwei Stufen größer.
        /// </summary>
        void PasseAnBildschirmAn()
        {
            int m = Raylib.GetCurrentMonitor();
            int mw = Raylib.GetMonitorWidth(m), mh = Raylib.GetMonitorHeight(m);
            float dpi = Math.Clamp(Raylib.GetWindowScaleDPI().X, 1f, 3f);
            float basis = mw > 0 && mh > 0 ? Math.Max(1f, Math.Min(dpi, Math.Min(mw * 0.92f / 1400f, mh * 0.88f / 800f))) : dpi;
            ui = basis + 2 * SchriftStufe;
            if (mw > 0 && mh > 0)
            {
                int w = (int)Math.Min(1500 * ui, mw * 0.92f), h = (int)Math.Min(900 * ui, mh * 0.88f);
                // Die Bedienfelder brauchen mindestens etwa 1100 × 640 Punkte.
                ui = Math.Max(1f, Math.Min(ui, Math.Min(w / 1100f, h / 640f)));
                Raylib.SetWindowSize(w, h);
                Raylib.SetWindowPosition((mw - w) / 2, (mh - h) / 2);
            }
            if (float.TryParse(Environment.GetEnvironmentVariable("MINDSIM_SKALIERUNG"), System.Globalization.CultureInfo.InvariantCulture, out var s)) ui = Math.Clamp(s, 0.6f, 3f);
        }

        // ---------------------------------------------------------------- Eingabe

        void Eingabe()
        {
            if (Raylib.IsMouseButtonPressed(MouseButton.Left) || Raylib.IsMouseButtonPressed(MouseButton.Right))
            {
                klickStart = Raylib.GetMousePosition();
                druckStart = Maus;
                druckAufUi = beweis || uiFlaechen.Any(f => Raylib.CheckCollisionPointRec(Maus, f));
                ziehtKamera = !druckAufUi;
                beweisBeimDruck = beweis;
            }
            if (ziehtKamera && (Raylib.IsMouseButtonDown(MouseButton.Left) || Raylib.IsMouseButtonDown(MouseButton.Right)))
            {
                var d = Raylib.GetMouseDelta();
                gier += d.X * 0.005f;
                nick = Math.Clamp(nick + d.Y * 0.005f, -1.3f, 1.3f);
            }
            // Ein Klick (ohne Ziehen) in die Szene wählt aus, ins Leere zurück zur Übersicht.
            if (ziehtKamera && Raylib.IsMouseButtonReleased(MouseButton.Left) && Vector2.Distance(klickStart, Raylib.GetMousePosition()) < 5) Waehle();
            if (!beweis) abstand = Math.Clamp(abstand - Raylib.GetMouseWheelMove() * 3f, 6, 140);

            if (Raylib.IsKeyPressed(KeyboardKey.Zero) || Raylib.IsKeyPressed(KeyboardKey.Space)) pausiert = !pausiert;
            for (int k = 1; k <= 4; k++) if (Raylib.IsKeyPressed(KeyboardKey.Zero + k)) { tempo = tempoTasten[k - 1]; pausiert = false; }
            if (Raylib.IsKeyPressed(KeyboardKey.B)) beweis = !beweis;
            if (Raylib.IsKeyPressed(KeyboardKey.H)) hilfe = !hilfe;
            if (Raylib.IsKeyPressed(KeyboardKey.Equal) || Raylib.IsKeyPressed(KeyboardKey.KpAdd) || Raylib.IsKeyPressed(KeyboardKey.RightBracket)) ui = MathF.Min(3f, ui + SchriftStufe);
            if (Raylib.IsKeyPressed(KeyboardKey.Minus) || Raylib.IsKeyPressed(KeyboardKey.KpSubtract) || Raylib.IsKeyPressed(KeyboardKey.Slash)) ui = MathF.Max(0.6f, ui - SchriftStufe);
            if (Raylib.IsKeyPressed(KeyboardKey.D)) { gewaehlt = blasen.Values.FirstOrDefault(b => b.Instanz.IstDiese && !b.Rueckkehr); gewaehlterBall = null; }
            if (Raylib.IsKeyPressed(KeyboardKey.S)) Interagieren();
            if (Raylib.IsKeyPressed(KeyboardKey.N)) NeueRealitaet();

            // Im Schlaf ruht auch das Mindset.
            var du = selbst.Aktiv.FirstOrDefault(i => i.IstDiese);
            if (du != null && !du.Ruht)
            {
                float dt = Raylib.GetFrameTime();
                if (Raylib.IsKeyDown(KeyboardKey.Up)) du.Mindset = Math.Clamp(du.Mindset + dt * 0.6, -1, 1);
                if (Raylib.IsKeyDown(KeyboardKey.Down)) du.Mindset = Math.Clamp(du.Mindset - dt * 0.6, -1, 1);
            }
        }

        /// <summary>Du übst mit: Dein Selbst interagiert mit dem gewählten Selbst, sonst ein zufälliges.</summary>
        void Interagieren()
        {
            int zu = gewaehlterBall is int g && g > 0 ? g : r.Next(1, gemeinschaft.Baelle.Count);
            StarteFlug(gemeinschaft.Interagiere(gemeinschaft.Baelle[0], gemeinschaft.Baelle[zu]));
        }

        void NeueRealitaet() { if (selbst.Aktiv.Count < selbst.MaxAktiv) selbst.StarteZufaellig(); }

        void Waehle()
        {
            var strahl = Raylib.GetScreenToWorldRay(Raylib.GetMousePosition(), kamera);
            gewaehlt = blasen.Values
                .Where(b => !b.Rueckkehr && Raylib.GetRayCollisionSphere(strahl, b.Position, Blase.Radius * b.Groesse).Hit)
                .OrderBy(b => Vector3.Distance(kamera.Position, b.Position))
                .FirstOrDefault();
            gewaehlterBall = null;
            if (gewaehlt != null) return;
            for (int i = 0; i < ballOrt.Length; i++)
                if (Raylib.GetRayCollisionSphere(strahl, BallPos(i), i == 0 ? 2.2f : 2.6f).Hit) { gewaehlterBall = i; break; }
        }

        Vector3 BallPos(int i) => ballOrt[i] + wackel[i];

        void StarteFlug(Interaktion s)
        {
            int von = gemeinschaft.Baelle.IndexOf(s.Von), zu = gemeinschaft.Baelle.IndexOf(s.Zu);
            // Ein Fehlversuch fliegt am Ziel vorbei.
            var ablenkung = s.Treffer ? Vector3.Zero : Vector3.Normalize(new Vector3(Rnd(-1, 1), Rnd(-1, 1), Rnd(-1, 1))) * Rnd(6, 11);
            float dauer = Vector3.Distance(ballOrt[von], ballOrt[zu]) / 22f;
            fluege.Add(new(s, von, zu, ablenkung, 0, dauer));
        }

        /// <summary>Die Selbste in der Ferne schwirren langsam umher: weite, gemächliche Bahnen mit kleinen Schleifen.</summary>
        void BewegeLichtbaelle(float dt)
        {
            float t = zeitAnsicht;
            for (int i = 1; i < ballOrt.Length; i++)
            {
                ballWinkel[i] += dt * ballDrift[i];
                float d = ballAbstand[i] + MathF.Sin(t * 0.07f + i * 1.3f) * 5;
                float y = ballHoehe[i] + MathF.Sin(t * 0.05f + i * 2.1f) * 5;
                var schleife = new Vector3(MathF.Sin(t * 0.23f + i), MathF.Sin(t * 0.19f + i * 2) * 0.6f, MathF.Cos(t * 0.21f + i)) * 1.6f;
                ballOrt[i] = new Vector3(MathF.Cos(ballWinkel[i]) * d, y, MathF.Sin(ballWinkel[i]) * d) + schleife;
            }
        }

        void AktualisiereLichtbaelle(float dt)
        {
            BewegeLichtbaelle(dt);
            var neu = gemeinschaft.Ueben(Leistung * dt * 1.8);
            if (neu != null) StarteFlug(neu);

            for (int k = fluege.Count - 1; k >= 0; k--)
            {
                var f = fluege[k];
                f.T += dt / f.Dauer;
                if (f.T >= 1)
                {
                    if (f.Interaktion.Treffer)
                    {
                        // Getroffen: Der Lichtball wackelt, je nach Kraft zart oder heftig, und leuchtet kurz auf.
                        var richtung = Vector3.Normalize(ballOrt[f.Zu] - ballOrt[f.Von] + new Vector3(0.01f, 0, 0));
                        wackelTempo[f.Zu] += richtung * (float)f.Interaktion.Staerke * 6f;
                        ballBlitz[f.Zu] = 1;
                        if (f.Zu == 0) selbstPuls = MathF.Max(selbstPuls, 0.6f * (float)f.Interaktion.Staerke);
                    }
                    fluege.RemoveAt(k);
                }
                else fluege[k] = f;
            }

            for (int i = 0; i < wackel.Length; i++)
            {
                // Gedämpfte Feder: Nach der Interaktion schwingt der Lichtball an seinen Platz zurück.
                wackelTempo[i] += (-wackel[i] * 12f - wackelTempo[i] * 2.5f) * dt;
                wackel[i] += wackelTempo[i] * dt;
                ballBlitz[i] = MathF.Max(0, ballBlitz[i] - dt * 1.2f);
            }
        }

        // ---------------------------------------------------------------- Aktualisieren

        void Aktualisiere(float dt)
        {
            zeitAnsicht += dt;
            if (!beweis) selbst.Rechne(Leistung * dt);
            // Neue Realitäten entstehen im Takt der Geschwindigkeit: bei 1× etwa alle 30 Sekunden (zufällig).
            if (!beweis && !pausiert) selbst.Entstehen(dt * tempo / TempoStandard);
            selbstPuls = MathF.Max(0, selbstPuls - dt);

            AktualisiereLichtbaelle(dt);
            var ziel = gewaehlt?.Position ?? (gewaehlterBall is int gb ? BallPos(gb) : Vector3.Zero);
            kamera.Target = Vector3.Lerp(kamera.Target, ziel * 0.6f, MathF.Min(1, dt * 2));
            kamera.Position = kamera.Target + new Vector3(MathF.Cos(nick) * MathF.Sin(gier), MathF.Sin(nick), MathF.Cos(nick) * MathF.Cos(gier)) * abstand;

            // Vom Selbst ausgegebene Funken: gute Ereignisse golden, schlechte dunkelrot.
            while (selbst.Protokoll.Count > gelesen) Ereignis(selbst.Protokoll[gelesen++]);
            if (gelesen > 150) { selbst.Protokoll.RemoveRange(0, 50); gelesen -= 50; }

            foreach (var b in blasen.Values.ToList()) AktualisiereBlase(b, dt);

            for (int k = funken.Count - 1; k >= 0; k--)
            {
                var f = funken[k];
                f.Leben -= dt; f.Pos += f.Tempo * dt; f.Tempo *= 1 - dt * 1.5f;
                if (f.Leben <= 0) funken.RemoveAt(k); else funken[k] = f;
            }
            for (int k = pulse.Count - 1; k >= 0; k--)
            {
                var p = pulse[k]; p.T += dt * 2.2f;
                if (p.T >= 1) pulse.RemoveAt(k); else pulse[k] = p;
            }
            for (int k = quanten.Count - 1; k >= 0; k--)
            {
                var q = quanten[k]; q.T += dt * 0.5f;
                if (q.T >= 1) quanten.RemoveAt(k); else quanten[k] = q;
            }
            // Rückmeldungsstrom: Kommt ein Lichtpunkt beim Selbst an, leuchtet es ganz leicht auf.
            for (int k = rueckfluesse.Count - 1; k >= 0; k--)
            {
                var f = rueckfluesse[k]; f.T += dt / f.Dauer;
                if (f.T >= 1 || !blasen.ContainsKey(f.Von.Instanz)) { if (f.T >= 1) selbstPuls = MathF.Max(selbstPuls, 0.22f); rueckfluesse.RemoveAt(k); }
                else rueckfluesse[k] = f;
            }
            for (int k = schlafzeichen.Count - 1; k >= 0; k--)
            {
                var a = schlafzeichen[k]; a.T += dt / 3.4f;
                if (a.T >= 1 || !blasen.ContainsKey(a.Von.Instanz)) schlafzeichen.RemoveAt(k); else schlafzeichen[k] = a;
            }
        }

        int gelesen;

        void Ereignis(Eintrag e)
        {
            if (!blasen.TryGetValue(e.Quelle, out var b) || e.Art == Art.Signal) return;
            var farbe = e.Art == Art.Gut ? new Color(255, 205, 80, 255) : new Color(200, 40, 50, 255);
            for (int k = 0; k < 14; k++)
            {
                var d = Vector3.Normalize(new Vector3(Rnd(-1, 1), Rnd(-1, 1), Rnd(-1, 1)));
                funken.Add(new(b.Position + d * Blase.Radius, d * Rnd(1.5f, 4f), farbe, Rnd(0.6f, 1.4f)));
            }
        }

        void AktualisiereBlase(Blase b, float dt)
        {
            var i = b.Instanz;

            if (b.Bluescreen)
            {
                // Bluescreen: Alles friert ein (die Teilchen bewegen sich nicht mehr), die Blase wird blau,
                // am Ende fällt sie zusammen wie ein alter Bildschirm, der ausgeht. Kein Licht wandert zum Selbst.
                b.RueckkehrT += dt / 3.6f;
                b.Groesse = b.RueckkehrT < 0.75f ? 1 : MathF.Max(0, 1 - Glatt((b.RueckkehrT - 0.75f) / 0.25f));
                if (b.RueckkehrT >= 1) blasen.Remove(i);
                return;
            }

            if (b.Rueckkehr)
            {
                // Abschied: Die Blase zieht sich leuchtend zusammen, ihre Teilchen wirbeln zur Mitte,
                // dann wandert das Ergebnis als Lichtkugel zum Selbst.
                b.RueckkehrT += dt / 3.2f;
                float zusammen = Math.Clamp(b.RueckkehrT / 0.4f, 0, 1);
                b.Groesse = 1 - Glatt(zusammen);
                var drehung = Quaternion.CreateFromAxisAngle(Vector3.UnitY, dt * (1.5f + 8 * zusammen));
                for (int k = 0; k < b.Teilchen.Length; k++) b.Teilchen[k] = Vector3.Transform(b.Teilchen[k], drehung);
                if (zusammen >= 1 && !b.Verpufft)
                {
                    b.Verpufft = true;
                    for (int k = 0; k < 26; k++)
                    {
                        var d = Vector3.Normalize(new Vector3(Rnd(-1, 1), Rnd(-1, 1), Rnd(-1, 1)));
                        funken.Add(new(b.Position, d * Rnd(1.5f, 4.5f), new Color(255, 240, 200, 255), Rnd(0.6f, 1.3f)));
                    }
                }
                if (b.RueckkehrT >= 1) { blasen.Remove(i); selbstPuls = 1.2f; }
                return;
            }

            b.Groesse = MathF.Min(1, b.Groesse + dt * 0.7f);
            b.Puls = MathF.Max(0, b.Puls - dt * 3);
            bool ruht = i.Ruht;
            b.Schlaf = ruht ? MathF.Min(1, b.Schlaf + dt * 0.6f) : MathF.Max(0, b.Schlaf - dt * 1.5f);

            // Die Bahn bewegt sich nur mit der subjektiven Zeit der Realität. Schläft sie, steht sie still.
            float zielWinkel = b.Phase + i.SubjektiveZeit * 0.09f;
            b.Winkel += (zielWinkel - b.Winkel) * MathF.Min(1, dt * 1.5f);
            var p = new Vector3(MathF.Cos(b.Winkel) * b.Bahnradius, 0, MathF.Sin(b.Winkel) * b.Bahnradius);
            p = Vector3.Transform(p, Quaternion.CreateFromAxisAngle(Vector3.UnitX, b.Neigung) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, b.Knoten));
            b.Position = p;

            // Licht: Beim Einschlafen sinkt es langsam, im Schlaf atmet es ruhig. Im Nachtmodus springt es sofort herunter.
            float zielLicht = i.Nachtmodus > 0 ? 0.12f
                            : ruht ? 0.3f + 0.07f * Atem(b)
                            : i.Zustand == Zustand.MeldetZurueck ? 0.7f : 1f;
            if (i.Nachtmodus > 0) b.Licht = zielLicht;
            else b.Licht += (zielLicht - b.Licht) * MathF.Min(1, dt * 0.8f);

            // Kurz vor dem Einschlafen: Die Rückmeldung fließt als Strom kleiner Lichtpunkte zum Selbst.
            if (b.StromRest > 0 && Leistung > 0)
            {
                b.StromRest -= dt;
                b.StromTakt += dt * 9f;
                var farbe = Raylib.ColorFromHSV(i.Physik.Farbton, 0.35f, 1f);
                while (b.StromTakt >= 1)
                {
                    b.StromTakt -= 1;
                    rueckfluesse.Add(new(b, 0, Rnd(1.2f, 1.6f), Rnd(0, MathF.Tau), farbe));
                }
            }

            if (ruht)
            {
                // Ruhen: Die Realität pausiert und wechselwirkt mit nichts. Ihre Teilchen legen sich in einer
                // Mulde am Boden der Blase nieder und heben und senken sich mit dem ruhigen Atem.
                float atem = Atem(b);
                for (int k = 0; k < b.Teilchen.Length; k++)
                {
                    var ziel = b.Ruheplatz[k] + new Vector3(0, atem * 0.05f + MathF.Sin(zeitAnsicht * 0.8f + k) * 0.015f, 0);
                    b.Teilchen[k] = Vector3.Lerp(b.Teilchen[k], ziel, MathF.Min(1, dt * 0.9f));
                }
                // Ab und zu steigt ein kleines "z" auf.
                b.ZeichenTakt -= dt;
                if (b.ZeichenTakt <= 0 && b.Schlaf > 0.5f)
                {
                    b.ZeichenTakt = Rnd(0.9f, 1.4f);
                    schlafzeichen.Add(new(b, new Vector3(Rnd(-0.5f, 0.5f), 0, Rnd(-0.5f, 0.5f)), 0));
                }
                return;
            }

            // Teilchen in der Blase gehorchen den festen Gesetzen genau dieser Instanz.
            var ph = i.Physik;
            float g = (float)ph.Gravitation * 0.12f, c = (float)ph.Lichtgeschwindigkeit * 1.4f, el = (float)ph.Elastizitaet;
            float innen = Blase.Radius * 0.85f;
            for (int k = 0; k < b.Teilchen.Length; k++)
            {
                var v = b.Tempo[k];
                v.Y -= g * dt;
                if (v.Length() > c) v = Vector3.Normalize(v) * c;
                if (v.Length() < 0.2f) v += new Vector3(Rnd(-1, 1), Rnd(0, 2), Rnd(-1, 1)) * 0.5f;
                var pos = b.Teilchen[k] + v * dt;
                if (pos.Length() > innen)
                {
                    var n = Vector3.Normalize(pos);
                    v = (v - 2 * Vector3.Dot(v, n) * n) * el;
                    pos = n * innen;
                }
                b.Teilchen[k] = pos; b.Tempo[k] = v;
            }
        }

        // ---------------------------------------------------------------- Zeichnen

        static Color MindsetFarbe(double m)
        {
            var neutral = new Vector3(150, 150, 175);
            var ziel = m >= 0 ? new Vector3(255, 205, 70) : new Vector3(220, 50, 60);
            var v = Vector3.Lerp(neutral, ziel, (float)Math.Abs(m));
            return new Color((int)v.X, (int)v.Y, (int)v.Z, 255);
        }

        static Color Mische(Color a, Color b, float t) =>
            new((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t), (byte)(a.A + (b.A - a.A) * t));
        static Color Alpha(Color c, float a) => new(c.R, c.G, c.B, (byte)Math.Clamp(a * 255, 0, 255));
        static Color Hell(Color c, float f) => new((byte)Math.Min(255, c.R * f), (byte)Math.Min(255, c.G * f), (byte)Math.Min(255, c.B * f), c.A);

        void Zeichne()
        {
            Raylib.BeginDrawing();
            Raylib.ClearBackground(new Color(4, 5, 14, 255));
            Raylib.BeginMode3D(kamera);

            foreach (var (pos, gr) in sterne) Raylib.DrawSphereEx(pos, gr, 3, 4, new Color(180, 190, 230, 200));
            ZeichneLichtbaelle();
            ZeichneSelbst();

            foreach (var b in blasen.Values)
            {
                if (b.Groesse <= 0.01f) continue;
                // Lebensfaden: das Selbst rechnet diese Instanz.
                // Beim Bluescreen ist er gerissen.
                if (!b.Bluescreen)
                    Raylib.DrawLine3D(Vector3.Zero, b.Position, Alpha(Raylib.ColorFromHSV(b.Instanz.Physik.Farbton, 0.4f, 0.9f), 0.18f + b.Licht * 0.15f));
                // Teilchen
                var tf = Hell(Raylib.ColorFromHSV(b.Instanz.Physik.Farbton, 0.7f, 1f), 0.25f + 0.75f * b.Licht);
                foreach (var t in b.Teilchen) Raylib.DrawSphereEx(b.Position + t * b.Groesse, 0.06f * b.Groesse, 4, 5, tf);
            }

            foreach (var p in pulse)
            {
                if (p.Ziel.Rueckkehr) continue;
                Raylib.DrawSphereEx(Vector3.Lerp(Vector3.Zero, p.Ziel.Position, p.T), 0.12f, 6, 6, new Color(220, 235, 255, 230));
            }

            // Rückmeldungsstrom vor dem Einschlafen: Lichtpunkte in der Farbe der Realität, mit kurzem Schweif.
            foreach (var f in rueckfluesse)
            {
                if (f.Von.Rueckkehr) continue;
                var pos = RueckflussOrt(f, f.T);
                float sichtbar = MathF.Min(1, MathF.Min(f.T * 8, (1 - f.T) * 6));
                Raylib.DrawLine3D(RueckflussOrt(f, f.T - 0.05f), pos, Alpha(f.Farbe, 0.25f * sichtbar));
                Raylib.DrawSphereEx(pos, 0.06f, 6, 6, Alpha(f.Farbe, 0.65f * sichtbar));
            }
            Rlgl.DisableDepthMask();
            Raylib.BeginBlendMode(BlendMode.Additive);
            foreach (var f in rueckfluesse)
                if (!f.Von.Rueckkehr)
                    Raylib.DrawSphereEx(RueckflussOrt(f, f.T), 0.13f, 6, 6, Alpha(f.Farbe, 0.08f * MathF.Min(1, MathF.Min(f.T * 8, (1 - f.T) * 6))));
            Raylib.EndBlendMode();
            Rlgl.EnableDepthMask();

            // Rückkehrende Ergebnisse: erst ein Aufleuchten, wo die Blase war, dann die Lichtkugel auf dem Weg zum Selbst.
            foreach (var b in blasen.Values.Where(b => b.Rueckkehr && !b.Bluescreen))
            {
                float zusammen = Math.Clamp(b.RueckkehrT / 0.4f, 0, 1);
                float blitz = zusammen < 1 ? zusammen * zusammen : MathF.Max(0, 1 - (b.RueckkehrT - 0.4f) * 4);
                float weg = Glatt(Math.Clamp((b.RueckkehrT - 0.35f) / 0.65f, 0, 1));
                var pos = Vector3.Lerp(b.Position, Vector3.Zero, weg);
                float kugel = 0.1f + 0.25f * MathF.Min(1, zusammen * 1.3f);
                Raylib.DrawSphereEx(pos, kugel, 10, 10, Color.White);
                if (weg > 0) Raylib.DrawLine3D(b.Position, pos, new Color(255, 255, 255, (int)(120 * (1 - weg))));
                Rlgl.DisableDepthMask();
                Raylib.BeginBlendMode(BlendMode.Additive);
                Raylib.DrawSphereEx(b.Position, Blase.Radius * (0.4f + 0.9f * blitz), 14, 14, new Color(255, 235, 200, (int)(90 * blitz)));
                Raylib.DrawSphereEx(pos, kugel * 3, 10, 10, new Color(255, 240, 210, 50));
                Raylib.EndBlendMode();
                Rlgl.EnableDepthMask();
            }

            // Quantenechos: verschränkte Wellenlinie zwischen zwei Instanzen ("eventuell").
            foreach (var q in quanten)
            {
                Vector3 a = q.Von.Position, z = q.Zu.Position;
                var quer = Vector3.Normalize(Vector3.Cross(z - a, Vector3.UnitY) + new Vector3(0.001f, 0, 0));
                Vector3 alt = a;
                for (int s = 1; s <= 40; s++)
                {
                    float u = s / 40f;
                    var neu = Vector3.Lerp(a, z, u) + quer * MathF.Sin(u * 30 - zeitAnsicht * 10) * 0.35f * MathF.Sin(u * MathF.PI)
                              + Vector3.UnitY * MathF.Sin(u * MathF.PI) * 2.5f;
                    float hell = MathF.Max(0, 1 - MathF.Abs(u - q.T) * 4);
                    Raylib.DrawLine3D(alt, neu, new Color(80, 240, 255, (int)(40 + 215 * hell)));
                    alt = neu;
                }
            }

            foreach (var f in funken) Raylib.DrawSphereEx(f.Pos, 0.07f, 4, 4, Alpha(f.Farbe, Math.Clamp(f.Leben, 0, 1)));

            // Durchsichtige Hüllen zuletzt.
            Rlgl.DisableDepthMask();
            foreach (var b in blasen.Values.OrderByDescending(b => Vector3.Distance(kamera.Position, b.Position)))
            {
                if (b.Groesse <= 0.01f) continue;
                var i = b.Instanz;
                if (b.Bluescreen)
                {
                    // Flackern in den ersten Augenblicken, dann stehendes Blau.
                    float flacker = b.RueckkehrT < 0.08f && ((int)(zeitAnsicht * 30) & 1) == 0 ? 0.3f : 1f;
                    float rb = Blase.Radius * b.Groesse;
                    Raylib.DrawSphereEx(b.Position, rb, 18, 18, Alpha(BluescreenBlau, 0.55f * flacker));
                    Raylib.DrawSphereWires(b.Position, rb * 1.02f, 8, 12, Alpha(new Color(150, 190, 255, 255), 0.5f * flacker));
                    continue;
                }
                // Im Schlaf hebt und senkt sich die Hülle sanft mit dem Atem.
                float atem = Atem(b) * b.Schlaf;
                float rad = Blase.Radius * b.Groesse * (1 + b.Puls * 0.04f + atem * 0.05f);
                var aura = Mische(MindsetFarbe(i.Mindset), new Color(120, 140, 255, 255), b.Schlaf * 0.7f);
                Raylib.DrawSphereEx(b.Position, rad, 18, 18, Alpha(Hell(Raylib.ColorFromHSV(i.Physik.Farbton, 0.5f, 0.6f), b.Licht), 0.10f + 0.10f * b.Licht));
                Raylib.DrawSphereWires(b.Position, rad * 1.02f, 8, 12, Alpha(Hell(aura, 0.4f + 0.6f * b.Licht), 0.25f + 0.35f * b.Licht));
                Raylib.BeginBlendMode(BlendMode.Additive);
                Raylib.DrawSphereEx(b.Position, rad * 1.25f, 14, 14, Alpha(aura, 0.05f + 0.08f * b.Licht * (float)Math.Abs(i.Mindset)));
                // Nachtblauer Schimmer der Ruhe, der mit dem Atem an- und abschwillt.
                if (b.Schlaf > 0.01f)
                    Raylib.DrawSphereEx(b.Position, rad * 1.2f, 16, 16, Alpha(new Color(110, 130, 255, 255), (0.09f + 0.08f * (Atem(b) + 1) / 2) * b.Schlaf));
                Raylib.EndBlendMode();
                if (b == gewaehlt) Raylib.DrawCircle3D(b.Position, rad * 1.45f, Vector3.UnitX, 90, Color.White);
                if (i.IstDiese) Raylib.DrawCircle3D(b.Position, rad * 1.3f, Vector3.UnitX, 90 + zeitAnsicht * 20, new Color(120, 200, 255, 200));
            }
            Rlgl.EnableDepthMask();
            Raylib.EndMode3D();

            // Die Oberfläche wird in "logischen" Pixeln gezeichnet und mit ui hochskaliert.
            uiFlaechenNeu.Clear();
            zeigerHand = false;
            Rlgl.PushMatrix();
            Rlgl.Scalef(ui, ui, 1);
            ZeichneBeschriftungen();
            if (beweis) ZeichneBeweis();
            else ZeichneOberflaeche();
            Rlgl.PopMatrix();
            (uiFlaechen, uiFlaechenNeu) = (uiFlaechenNeu, uiFlaechen);
            Raylib.SetMouseCursor(zeigerHand ? MouseCursor.PointingHand : ziehtKamera && Raylib.IsMouseButtonDown(MouseButton.Left) ? MouseCursor.ResizeAll : MouseCursor.Default);
            Raylib.EndDrawing();
        }

        static float Glatt(float t) => t * t * (3 - 2 * t);

        static readonly Color BluescreenBlau = new(0, 90, 200, 255);

        /// <summary>
        /// Der Bluescreen über einer abgebrochenen Realität: ein blaues Bild mit ":(" und Störstreifen.
        /// Zum Schluss zieht es sich zu einem Strich und einem Punkt zusammen, wie ein alter Röhrenbildschirm beim Ausschalten.
        /// </summary>
        void ZeichneBluescreen(Blase b)
        {
            if (Vector3.Dot(b.Position - kamera.Position, kamera.Target - kamera.Position) < 0) return;
            var mitte = AufBildschirm(b.Position);
            var rechts = Vector3.Normalize(Vector3.Cross(kamera.Target - kamera.Position, Vector3.UnitY) + new Vector3(0.001f, 0, 0));
            float r = Vector2.Distance(mitte, AufBildschirm(b.Position + rechts * Blase.Radius));
            float t = b.RueckkehrT;
            float auf = Glatt(Math.Clamp(t / 0.1f, 0, 1));                          // Bild springt an
            float hoehe = t < 0.75f ? 1 : MathF.Max(0.012f, 1 - Glatt((t - 0.75f) / 0.15f));   // zum Strich
            float breite = t < 0.9f ? 1 : MathF.Max(0, 1 - Glatt((t - 0.9f) / 0.1f));          // zum Punkt
            float w = 2.1f * r * auf * breite, h = 1.4f * r * auf * hoehe;
            if (w < 1 || h < 0.5f) return;
            var rect = new Rectangle(mitte.X - w / 2, mitte.Y - h / 2, w, h);
            Raylib.DrawRectangleRec(rect, Alpha(BluescreenBlau, 0.92f));
            // Störstreifen, die über das Bild laufen.
            var zufall = new Random((int)(zeitAnsicht * 12) + b.Instanz.GetHashCode());
            for (int k = 0; k < 4; k++)
            {
                float sy = rect.Y + (float)zufall.NextDouble() * h, sh = 1 + (float)zufall.NextDouble() * 3;
                float versatz = ((float)zufall.NextDouble() - 0.5f) * w * 0.15f;
                Raylib.DrawRectangleRec(new Rectangle(rect.X + versatz, sy, w, MathF.Min(sh, rect.Y + h - sy)), new Color(120, 170, 255, 70));
            }
            if (hoehe > 0.6f && breite > 0.99f && r > 14)
            {
                int gross = (int)Math.Clamp(r * 0.55f, 12, 40), klein = (int)Math.Clamp(r * 0.16f, 9, 13);
                Text(":(", rect.X + w * 0.1f, rect.Y + h * 0.1f, gross, Color.White);
                Text("Realität angehalten", rect.X + w * 0.1f, rect.Y + h * 0.1f + gross * 1.2f, klein, new Color(225, 235, 255, 255));
                Text("kein Ergebnis", rect.X + w * 0.1f, rect.Y + h * 0.1f + gross * 1.2f + klein * 1.4f, klein, new Color(190, 210, 255, 255));
            }
            if (breite < 1) Raylib.DrawCircleV(mitte, 2.5f * (1 - breite) + 1, new Color(220, 235, 255, (int)(255 * breite)));
        }

        /// <summary>Ruhiger Atem einer schlafenden Realität, etwa alle viereinhalb Sekunden, von −1 bis 1.</summary>
        float Atem(Blase b) => MathF.Sin(zeitAnsicht * MathF.Tau / 4.5f + b.Phase);

        /// <summary>Ort eines Lichtpunkts im Rückmeldungsstrom: von der Blase am Lebensfaden entlang zum Selbst, leicht gewunden.</summary>
        static Vector3 RueckflussOrt(Rueckfluss f, float t)
        {
            var a = f.Von.Position;
            if (a.LengthSquared() < 0.01f) return a;
            var richtung = Vector3.Normalize(-a);
            var start = a + richtung * Blase.Radius * f.Von.Groesse * 0.9f;
            var ziel = -richtung * 2.3f;
            var quer1 = Vector3.Normalize(Vector3.Cross(richtung, Vector3.UnitY) + new Vector3(0.001f, 0, 0));
            var quer2 = Vector3.Cross(richtung, quer1);
            float u = Math.Clamp(t, 0, 1), w = MathF.Sin(u * MathF.PI) * 0.35f, phi = f.Drehung + u * 9f;
            return Vector3.Lerp(start, ziel, u) + (quer1 * MathF.Cos(phi) + quer2 * MathF.Sin(phi)) * w;
        }

        void ZeichneSelbst()
        {
            float p = MathF.Sin(zeitAnsicht * 1.3f) * 0.08f + selbstPuls * 0.35f;
            var o = wackel[0];
            Raylib.DrawSphereEx(o, 2.0f + p, 32, 32, new Color(255, 245, 225, 255));
            Rlgl.DisableDepthMask();
            Raylib.BeginBlendMode(BlendMode.Additive);
            for (int k = 1; k <= 4; k++)
                Raylib.DrawSphereEx(o, 2.0f + p + k * 0.35f, 24, 24, new Color(255, 190, 120, 14 - k * 3));
            Raylib.EndBlendMode();
            Rlgl.EnableDepthMask();
            for (int k = 0; k < 3; k++)
            {
                Rlgl.PushMatrix();
                Rlgl.Rotatef(zeitAnsicht * (8 + k * 5), k == 1 ? 1 : 0, 1, k == 2 ? 1 : 0);
                Raylib.DrawCircle3D(o, 3.2f + k * 0.5f, Vector3.UnitX, 90, new Color(255, 220, 170, 110));
                Rlgl.PopMatrix();
            }
            if (ballBlitz[0] > 0 || gewaehlterBall == 0)
                Raylib.DrawCircle3D(o, 4.8f + ballBlitz[0], Vector3.UnitX, 90, new Color(255, 255, 255, (int)(80 + 175 * ballBlitz[0])));
        }

        /// <summary>Die anderen Selbste als helle Lichtbälle, jeder mit seinen eigenen kleinen Instanzen.</summary>
        void ZeichneLichtbaelle()
        {
            for (int i = 1; i < ballOrt.Length; i++)
            {
                var pos = BallPos(i);
                var farbe = Raylib.ColorFromHSV(gemeinschaft.Baelle[i].Farbton, 0.25f, 1f);
                float blitz = ballBlitz[i];
                Raylib.DrawSphereEx(pos, 1.5f + blitz * 0.4f, 16, 16, Hell(farbe, 1.1f));
                Rlgl.DisableDepthMask();
                Raylib.BeginBlendMode(BlendMode.Additive);
                for (int k = 1; k <= 3; k++)
                    Raylib.DrawSphereEx(pos, 1.5f + k * 0.7f + blitz, 14, 14, Alpha(farbe, (0.10f + blitz * 0.15f) / k));
                Raylib.EndBlendMode();
                Rlgl.EnableDepthMask();
                for (int m = 0; m < ballMonde[i]; m++)
                {
                    float a = zeitAnsicht * (0.1f + m * 0.03f) + m * 1.7f;
                    var mp = pos + new Vector3(MathF.Cos(a) * (3 + m * 0.6f), MathF.Sin(a * 0.7f + m), MathF.Sin(a) * (3 + m * 0.6f));
                    Raylib.DrawSphereEx(mp, 0.18f, 6, 6, Alpha(farbe, 0.6f));
                }
                if (gewaehlterBall == i) Raylib.DrawCircle3D(pos, 3.6f, Vector3.UnitX, 90, Color.White);
            }

            // Interaktion unterwegs: ein Lichtfaden mit hellem Kopf. Daneben-Versuche verblassen hinter dem Ziel.
            foreach (var f in fluege)
            {
                Vector3 a = BallPos(f.Von), z = BallPos(f.Zu) + f.Ablenkung;
                Vector3 Bahn(float u) => Vector3.Lerp(a, z, u) + Vector3.UnitY * MathF.Sin(u * MathF.PI) * 4f;
                float kopf = Glatt(Math.Clamp(f.T, 0, 1));
                float ende = f.Interaktion.Treffer ? 1 : 1 - Math.Max(0, f.T - 0.7f) / 0.3f;
                var farbe = Raylib.ColorFromHSV(f.Interaktion.Von.Farbton, 0.3f, 1f);
                Vector3 alt = Bahn(Math.Max(0, kopf - 0.25f));
                for (int s = 1; s <= 12; s++)
                {
                    float u = Math.Max(0, kopf - 0.25f) + (kopf - Math.Max(0, kopf - 0.25f)) * s / 12f;
                    var neu = Bahn(u);
                    Raylib.DrawLine3D(alt, neu, Alpha(farbe, ende * s / 12f));
                    Raylib.DrawSphereEx(neu, 0.08f + 0.22f * s / 12f, 6, 6, Alpha(farbe, ende * s / 14f));
                    alt = neu;
                }
                var kopfPos = Bahn(kopf);
                Raylib.DrawSphereEx(kopfPos, 0.5f, 10, 10, Alpha(Color.White, ende));
                Raylib.BeginBlendMode(BlendMode.Additive);
                Raylib.DrawSphereEx(kopfPos, 1.3f, 10, 10, Alpha(farbe, 0.25f * ende));
                Raylib.EndBlendMode();
            }
        }

        static readonly Color Gold = new(255, 225, 190, 255), Weiss = new(235, 235, 245, 255), Grau = new(170, 175, 200, 255),
                              Dunkel = new(130, 135, 165, 255), Blau = new(140, 210, 255, 255);
        const float Rand = 14, Luecke = 12, LinksBreite = 330, RechtsBreite = 400, KnopfBreite = 432, KnopfHoehe = 142;

        int Pixel(float groesse) => Math.Max(6, (int)MathF.Round(groesse * ui));

        void Text(string s, float x, float y, float groesse, Color farbe)
        {
            // Genau in der benötigten Pixelgröße, mit Hinting gerastert und 1:1 auf ganze Bildschirmpixel gesetzt:
            // so bleibt die Schrift scharf.
            int pixel = Pixel(groesse);
            int sx = (int)MathF.Round(x * ui), sy = (int)MathF.Round(y * ui);
            var satz = Satz(pixel);
            if (satz != null)
            {
                Rlgl.PushMatrix();
                Rlgl.LoadIdentity();   // echte Bildschirmpixel statt der skalierten Oberfläche
                satz.Zeichne(s, sx, sy, farbe);
                Rlgl.PopMatrix();
            }
            else Raylib.DrawTextEx(Schrift(pixel), s, new Vector2(sx / ui, sy / ui), pixel / ui, 0, farbe);
        }

        float TextBreite(string s, float groesse)
        {
            int pixel = Pixel(groesse);
            var satz = Satz(pixel);
            return (satz != null ? satz.Breite(s) : Raylib.MeasureTextEx(Schrift(pixel), s, pixel, 0).X) / ui;
        }

        /// <summary>Kürzt einen Text mit "…", bis er in die angegebene Breite passt.</summary>
        string Kuerze(string s, float groesse, float breite)
        {
            if (TextBreite(s, groesse) <= breite) return s;
            int lo = 0, hi = s.Length;   // längster Anfang, der mit "…" noch passt
            while (lo < hi)
            {
                int m = (lo + hi + 1) / 2;
                if (TextBreite(s[..m].TrimEnd() + "…", groesse) <= breite) lo = m; else hi = m - 1;
            }
            return s[..lo].TrimEnd() + "…";
        }

        /// <summary>Bricht einen Text an Wortgrenzen um. Mehr als maxZeilen gibt es nicht, der Rest endet mit "…".</summary>
        List<string> Umbrechen(string s, float groesse, float breite, int maxZeilen = 99)
        {
            var zeilen = new List<string>();
            var worte = s.Split(' ');
            string zeile = "";
            for (int k = 0; k < worte.Length; k++)
            {
                string probe = zeile.Length == 0 ? worte[k] : zeile + " " + worte[k];
                if (zeile.Length > 0 && TextBreite(probe, groesse) > breite)
                {
                    if (zeilen.Count >= maxZeilen - 1)
                    {
                        zeilen.Add(Kuerze(zeile + " " + string.Join(' ', worte[k..]), groesse, breite));
                        return zeilen;
                    }
                    zeilen.Add(Kuerze(zeile, groesse, breite));
                    zeile = worte[k];
                }
                else zeile = probe;
            }
            if (zeile.Length > 0) zeilen.Add(Kuerze(zeile, groesse, breite));
            return zeilen;
        }

        int BreiteLogisch => (int)(Raylib.GetScreenWidth() / ui);
        int HoeheLogisch => (int)(Raylib.GetScreenHeight() / ui);
        Vector2 AufBildschirm(Vector3 p) => Raylib.GetWorldToScreen(p, kamera) / ui;

        /// <summary>Über einer schlafenden Realität steigen leise kleine "z" auf, wiegen sich und verblassen.</summary>
        Vector3 SchlafzeichenOrt(Schlafzeichen a)
        {
            // Sie steigen seitlich schräg nach oben, damit sie nicht mit dem Namen über der Blase kollidieren.
            var rechts = Vector3.Normalize(Vector3.Cross(kamera.Target - kamera.Position, Vector3.UnitY) + new Vector3(0.001f, 0, 0));
            float r = Blase.Radius * a.Von.Groesse;
            return a.Von.Position + rechts * (r * 0.8f + a.T * 1.6f + MathF.Sin(a.T * 6 + a.Versatz.X * 5) * 0.2f)
                   + Vector3.UnitY * (r * 0.35f + a.T * 1.5f) + a.Versatz * 0.3f;
        }

        void ZeichneBeschriftungen()
        {
            foreach (var b in blasen.Values)
                if (b.Bluescreen) ZeichneBluescreen(b);
            foreach (var a in schlafzeichen)
            {
                if (a.Von.Rueckkehr || Vector3.Dot(a.Von.Position - kamera.Position, kamera.Target - kamera.Position) < 0) continue;
                var p = AufBildschirm(SchlafzeichenOrt(a));
                float sichtbar = MathF.Sin(a.T * MathF.PI) * a.Von.Schlaf;
                Text("z", p.X, p.Y, 14 + a.T * 12, new Color(170, 190, 255, (int)(230 * sichtbar)));
            }
            var sp = AufBildschirm(new Vector3(0, 3.2f, 0) + wackel[0]);
            Text("Das Selbst", sp.X - 38, sp.Y - 10, 18, new Color(255, 230, 200, 230));
            foreach (var b in blasen.Values)
            {
                if (b.Rueckkehr || Vector3.Dot(b.Position - kamera.Position, kamera.Target - kamera.Position) < 0) continue;
                var s = AufBildschirm(b.Position + new Vector3(0, Blase.Radius + 0.5f, 0));
                var i = b.Instanz;
                string zusatz = i.Zustand switch
                {
                    Zustand.Schlaeft => "  · schläft",
                    Zustand.MeldetZurueck => "  · meldet sich zurück",
                    _ => i.Nachtmodus > 0 ? "  · Nachtmodus" : "",
                };
                var farbe = i.IstDiese ? Blau : new Color(220, 220, 235, 220);
                Text(i.Name + zusatz, s.X - 40, s.Y - 18, 16, farbe);
                string phase = i.HatPhasen ? $" · {i.PhaseName}" : "";
                Text($"Zyklus {i.SubjektiveZeit}/{i.Physik.Lebensdauer}{phase}", s.X - 40, s.Y - 2, 13, new Color(160, 165, 190, 200));
            }
        }

        void Panel(float x, float y, float w, float h)
        {
            var f = new Rectangle(x, y, w, h);
            uiFlaechenNeu.Add(f);
            Raylib.DrawRectangleRounded(f, 12 / MathF.Max(1, MathF.Min(w, h)), 6, new Color(10, 12, 28, 215));
        }

        bool Geklickt(Rectangle f) =>
            Raylib.IsMouseButtonReleased(MouseButton.Left) && druckAufUi &&
            Raylib.CheckCollisionPointRec(druckStart, f) && Raylib.CheckCollisionPointRec(Maus, f);

        /// <summary>Ein Knopf zum Anklicken. Gibt true zurück, wenn er gerade geklickt wurde.</summary>
        bool Knopf(float x, float y, float w, float h, string text, bool aktiv = false)
        {
            var f = new Rectangle(x, y, w, h);
            uiFlaechenNeu.Add(f);
            bool ueber = Raylib.CheckCollisionPointRec(Maus, f);
            bool gedrueckt = ueber && druckAufUi && Raylib.IsMouseButtonDown(MouseButton.Left) && Raylib.CheckCollisionPointRec(druckStart, f);
            if (ueber) zeigerHand = true;
            var grund = aktiv ? new Color(70, 105, 185, 240) : gedrueckt ? new Color(75, 85, 140, 240) : ueber ? new Color(48, 56, 100, 240) : new Color(28, 32, 60, 240);
            Raylib.DrawRectangleRounded(f, 0.35f, 6, grund);
            Raylib.DrawRectangleRoundedLinesEx(f, 0.35f, 6, 1, aktiv || ueber ? new Color(150, 170, 230, 255) : new Color(80, 90, 140, 255));
            float g = 15;
            string t = Kuerze(text, g, w - 8);
            Text(t, x + (w - TextBreite(t, g)) / 2, y + (h - g * 1.25f) / 2, g, aktiv || ueber ? Color.White : new Color(215, 220, 240, 255));
            return Geklickt(f);
        }

        /// <summary>Stufenloser Regler für die Geschwindigkeit, exponentiell: jede gleiche Strecke verdoppelt (bzw. vervielfacht) das Tempo.</summary>
        void TempoRegler(float x, float y, float w)
        {
            var f = new Rectangle(x - 8, y - 10, w + 16, 28);
            uiFlaechenNeu.Add(f);
            bool ueber = Raylib.CheckCollisionPointRec(Maus, f);
            if (ueber) zeigerHand = true;
            double spanne = Math.Log(TempoMax / TempoMin);
            if (druckAufUi && Raylib.IsMouseButtonDown(MouseButton.Left) && Raylib.CheckCollisionPointRec(druckStart, f))
            {
                double anteil = Math.Clamp((Maus.X - x) / w, 0, 1);
                tempo = TempoMin * Math.Exp(anteil * spanne);
                pausiert = false;
                zeigerHand = true;
            }
            float a = (float)(Math.Log(tempo / TempoMin) / spanne);
            var farbe = pausiert ? new Color(110, 115, 140, 255) : new Color(110, 150, 240, 255);
            Raylib.DrawRectangleRec(new Rectangle(x, y, w, 8), new Color(40, 42, 60, 255));
            Raylib.DrawRectangleRec(new Rectangle(x, y, w * a, 8), farbe);
            // Markierung beim Standard 1×
            float s = x + w * (float)(Math.Log(TempoStandard / TempoMin) / spanne);
            Raylib.DrawRectangleRec(new Rectangle(s - 1, y - 3, 2, 14), new Color(200, 205, 230, 255));
            Raylib.DrawCircleV(new Vector2(x + w * a, y + 4), ueber ? 9 : 8, Color.White);
            Raylib.DrawCircleV(new Vector2(x + w * a, y + 4), ueber ? 6 : 5, farbe);
        }

        /// <summary>Ein Schieberegler von -1 bis +1, den man mit der Maus ziehen kann.</summary>
        double Regler(float x, float y, float w, double wert, Color farbe)
        {
            var f = new Rectangle(x - 8, y - 8, w + 16, 24);
            uiFlaechenNeu.Add(f);
            bool ueber = Raylib.CheckCollisionPointRec(Maus, f);
            if (ueber) zeigerHand = true;
            if (druckAufUi && Raylib.IsMouseButtonDown(MouseButton.Left) && Raylib.CheckCollisionPointRec(druckStart, f))
            {
                wert = Math.Clamp((Maus.X - x) / w * 2 - 1, -1, 1);
                zeigerHand = true;
            }
            Balken(x, y, w, wert, farbe);
            float kx = x + (float)(wert + 1) / 2 * w;
            Raylib.DrawCircleV(new Vector2(kx, y + 4), ueber ? 9 : 8, Color.White);
            Raylib.DrawCircleV(new Vector2(kx, y + 4), ueber ? 6 : 5, farbe);
            return wert;
        }

        void Balken(float x, float y, float w, double wert, Color farbe)
        {
            Raylib.DrawRectangleRec(new Rectangle(x, y, w, 8), new Color(40, 42, 60, 255));
            float mitte = x + w / 2;
            float l = (float)(wert * w / 2);
            Raylib.DrawRectangleRec(new Rectangle(Math.Min(mitte, mitte + l), y, Math.Abs(l), 8), farbe);
            Raylib.DrawRectangleRec(new Rectangle(mitte - 1, y - 2, 2, 12), Color.White);
        }

        // ---------------------------------------------------------------- Oberfläche
        // Links: das Selbst, darunter die Ergebnisse bis ganz nach unten. Rechts: die gewählte Realität bzw. das
        // gewählte Selbst, darunter die Knöpfe. Mitte oben: Die Selbste üben. Mitte unten: das Protokoll.

        void ZeichneOberflaeche()
        {
            int bw = BreiteLogisch, bh = HoeheLogisch;

            float unterSelbst = ZeichneSelbstPanel(Rand, Rand, LinksBreite);
            ZeichneStatus(Rand, unterSelbst + Luecke, LinksBreite, bh - Rand - (unterSelbst + Luecke));

            float rechtsX = bw - Rand - RechtsBreite, knopfOben = bh - Rand - KnopfHoehe;
            if (gewaehlt != null) ZeichneInstanzPanel(gewaehlt.Instanz, rechtsX, Rand, knopfOben - Luecke - Rand);
            else if (gewaehlterBall is int gb) ZeichneBallPanel(gemeinschaft.Baelle[gb], rechtsX, Rand);
            ZeichneKnopfleiste(bw - Rand - KnopfBreite, knopfOben);

            float mitteLinks = Rand + LinksBreite + Luecke;
            float mitteRechts = gewaehlt != null || gewaehlterBall != null ? rechtsX - Luecke : bw - Rand;
            ZeichneUebung(bw, mitteLinks, mitteRechts);
            ZeichneProtokoll(mitteLinks, bw - Rand - KnopfBreite - Luecke, bh);

            if (hilfe) ZeichneHilfe(bw, mitteLinks, mitteRechts);
        }

        float ZeichneSelbstPanel(float x, float y, float w)
        {
            float innen = w - 28;
            var uhr = Umbrechen("Es gibt keine globale Uhr. Jede Realität zählt nur ihre eigene, subjektive Zeit. Das Selbst verteilt Rechenschritte in wechselndem Rhythmus.", 14, innen);
            var ferne = Umbrechen("Die hellen Lichtbälle: Selbste in der Ferne.", 14, innen);
            float h = 204 + uhr.Count * 17 + 6 + ferne.Count * 17 + 8;
            Panel(x, y, w, h);
            Text("Das Selbst", x + 14, y + 10, 26, Gold);
            Text(Kuerze("Das eigentliche Ich, das alle Realitäten rechnet.", 14, innen), x + 14, y + 42, 14, Grau);
            float zy = y + 66;
            foreach (var z in new[]
            {
                $"Laufende Realitäten: {selbst.Aktiv.Count}",
                $"Abgeschlossene Realitäten: {selbst.Ergebnisse.Count}",
                $"Rückmeldungen vor dem Schlaf: {selbst.Rueckmeldungen}",
                $"Suizide (Bluescreen): {selbst.Abbrueche}",
                $"Gesammelte Erkenntnis: {selbst.Gesamterkenntnis:0.0}",
                $"Geschwindigkeit: {TempoText}",
            })
            {
                Text(Kuerze(z, 17, innen), x + 14, zy, 17, Weiss);
                zy += 22;
            }
            zy = y + 204;
            foreach (var z in uhr) { Text(z, x + 14, zy, 14, Grau); zy += 17; }
            zy += 6;
            foreach (var z in ferne) { Text(z, x + 14, zy, 14, Grau); zy += 17; }
            return y + h;
        }

        /// <summary>Die Ergebnisse füllen den ganzen Platz bis unten. Das neueste steht oben.</summary>
        /// <summary>
        /// Links unten: der Zustand aller laufenden Realitäten auf einen Blick. Ein Klick auf eine Zeile wählt die Realität.
        /// Passen nicht alle ausführlich (zwei Zeilen) hinein, wird jede Realität in einer Zeile gezeigt.
        /// </summary>
        void ZeichneStatus(float x, float y, float w, float h)
        {
            if (h < 80) return;
            Panel(x, y, w, h);
            Text("Laufende Realitäten", x + 14, y + 10, 18, Gold);
            string anzahl = $"{selbst.Aktiv.Count}";
            Text(anzahl, x + w - 14 - TextBreite(anzahl, 16), y + 12, 16, Grau);
            float oben = y + 40, unten = y + h - 8, innen = w - 28;
            var liste = selbst.Aktiv.OrderByDescending(i => i.IstDiese).ToList();
            bool ausfuehrlich = liste.Count * 44 <= unten - oben;
            float zeile = ausfuehrlich ? 44 : 23;
            float zy = oben;
            int gezeigt = 0;
            foreach (var i in liste)
            {
                if (zy + zeile > unten - (gezeigt < liste.Count - 1 ? 16 : 0) && gezeigt < liste.Count - 1) break;
                if (!blasen.TryGetValue(i, out var b)) continue;
                var feld = new Rectangle(x + 6, zy - 2, w - 12, zeile - 2);
                uiFlaechenNeu.Add(feld);
                bool ueber = Raylib.CheckCollisionPointRec(Maus, feld);
                if (ueber) zeigerHand = true;
                if (b == gewaehlt || ueber)
                    Raylib.DrawRectangleRounded(feld, 0.25f, 4, b == gewaehlt ? new Color(50, 62, 110, 200) : new Color(34, 40, 72, 200));
                if (Geklickt(feld)) { gewaehlt = b; gewaehlterBall = null; }

                // Punkt in der Farbe des Mindsets, dann Name und Zustand.
                Raylib.DrawCircleV(new Vector2(x + 20, zy + 9), 5, MindsetFarbe(i.Mindset));
                string zustand = i.Zustand switch
                {
                    Zustand.Schlaeft => "schläft",
                    Zustand.MeldetZurueck => "meldet zurück",
                    _ => i.Nachtmodus > 0 ? "Nachtmodus" : "wach",
                };
                var zFarbe = i.Zustand == Zustand.Schlaeft ? new Color(150, 165, 255, 255) : i.Zustand == Zustand.MeldetZurueck ? new Color(130, 220, 240, 255)
                    : i.Nachtmodus > 0 ? new Color(120, 120, 150, 255) : Grau;
                float zb = TextBreite(zustand, 14);
                Text(zustand, x + w - 14 - zb, zy + 1, 14, zFarbe);
                float links = x + 32, platz = x + w - 14 - zb - 10 - links;
                string pfad = i.IstDiese ? "dein Leben" : i.Lebenspfad;
                if (ausfuehrlich)
                {
                    Text(Kuerze(i.Name, 15, platz), links, zy, 15, i.IstDiese ? Blau : Weiss);
                    string unter = i.IstDiese ? $"{pfad} · Zyklus {i.SubjektiveZeit}/{i.Physik.Lebensdauer}" : $"{pfad} · {i.PhaseName}";
                    Text(Kuerze(unter, 13, x + w - 14 - links), links, zy + 19, 13, i.IstDiese ? Grau : PfadFarbe(i.Pfad.Art));
                    // Dünner Balken: wie weit die Realität in ihrer Lebensdauer ist.
                    float bw = x + w - 14 - links;
                    Raylib.DrawRectangleRec(new Rectangle(links, zy + 36, bw, 2), new Color(40, 42, 64, 255));
                    Raylib.DrawRectangleRec(new Rectangle(links, zy + 36, bw * Math.Clamp((float)i.SubjektiveZeit / i.Physik.Lebensdauer, 0, 1), 2), new Color(200, 170, 110, 255));
                }
                else
                {
                    string kurz = i.IstDiese ? i.Name : $"{i.Name} · {i.Lebenspfad} · {i.PhaseName}";
                    Text(Kuerze(kurz, 14, platz), links, zy + 1, 14, i.IstDiese ? Blau : Weiss);
                }
                zy += zeile;
                gezeigt++;
            }
            int rest = liste.Count - gezeigt;
            if (rest > 0) Text($"… und {rest} weitere", x + 14, unten - 16, 13, Dunkel);
        }

        void ZeichneErgebnisse(float x, float y, float w, float h)
        {
            if (h < 80) return;
            Panel(x, y, w, h);
            Text("Zurückgemeldete Ergebnisse", x + 14, y + 10, 18, Gold);
            float oben = y + 40, unten = y + h - 10, innen = w - 28;
            var alle = selbst.Ergebnisse;
            if (alle.Count == 0)
            {
                var zeilen = Umbrechen("Noch hat keine Realität ihr Ergebnis gefunden. Ist eine Realität abgeschlossen, wandert ihr Ergebnis als Lichtkugel zum Selbst und erscheint hier.", 14, innen, Math.Max(1, (int)((unten - oben) / 17)));
                foreach (var z in zeilen) { Text(z, x + 14, oben, 14, Grau); oben += 17; }
                return;
            }
            double beste = Math.Max(0.1, alle.Max(e => e.Erkenntnis));
            // Passen alle ausführlich hinein, bekommt jedes Ergebnis mehr Zeilen. Sonst kompakt, damit möglichst viele sichtbar sind.
            bool ausfuehrlich = alle.Count <= 12 && alle.Sum(e => ErgebnisHoehe(e, innen, true)) <= unten - oben;
            float ey = oben;
            int gezeigt = 0;
            for (int k = alle.Count - 1; k >= 0; k--)
            {
                var e = alle[k];
                float eh = ErgebnisHoehe(e, innen, ausfuehrlich);
                if (ey + eh - 8 > unten - (k > 0 ? 18 : 0)) break;   // unten Platz für "… und N ältere" lassen
                ZeichneErgebnis(e, x + 14, ey, innen, ausfuehrlich, beste);
                ey += eh;
                gezeigt++;
            }
            int rest = alle.Count - gezeigt;
            if (rest > 0) Text(rest == 1 ? "… und 1 älteres Ergebnis" : $"… und {rest} ältere Ergebnisse", x + 14, unten - 16, 13, Dunkel);
        }

        float ErgebnisHoehe(Ergebnis e, float breite, bool ausfuehrlich) =>
            ausfuehrlich ? 25 + Umbrechen($"„{e.Kernerfahrung}“", 14, breite, 2).Count * 17 + 16 + 12 : 25 + 17 + 10;

        void ZeichneErgebnis(Ergebnis e, float x, float y, float breite, bool ausfuehrlich, double beste)
        {
            string wert = $"Erkenntnis {e.Erkenntnis:0.0}";
            float wb = TextBreite(wert, 15);
            Text(Kuerze($"{e.Instanz} ({e.Lebenspfad})", 15, breite - wb - 10), x, y, 15, Weiss);
            Text(wert, x + breite - wb, y, 15, Gold);
            // Dünner Balken: Erkenntnis im Vergleich zum besten Ergebnis bisher.
            Raylib.DrawRectangleRec(new Rectangle(x, y + 19, breite, 2), new Color(40, 42, 64, 255));
            Raylib.DrawRectangleRec(new Rectangle(x, y + 19, breite * (float)Math.Clamp(e.Erkenntnis / beste, 0, 1), 2), new Color(200, 170, 110, 255));
            float zy = y + 25;
            if (!ausfuehrlich)
            {
                Text(Kuerze($"„{e.Kernerfahrung}“", 14, breite), x, zy, 14, Grau);
                return;
            }
            foreach (var z in Umbrechen($"„{e.Kernerfahrung}“", 14, breite, 2)) { Text(z, x, zy, 14, Grau); zy += 17; }
            string rechts = $"Mindset {e.MindsetAmEnde:+0.00;-0.00;0.00}";
            float rb = TextBreite(rechts, 13);
            Text(Kuerze($"{e.Gute} gut · {e.Schlechte} schlecht · {e.SubjektiveZeit} Zyklen", 13, breite - rb - 10), x, zy, 13, Dunkel);
            Text(rechts, x + breite - rb, zy, 13, Dunkel);
        }

        /// <summary>Oben in der Mitte: die Selbste üben das Interagieren.</summary>
        void ZeichneUebung(int bw, float links, float rechts)
        {
            float w = MathF.Min(500, rechts - links);
            if (w < 220) return;
            float mx = Math.Clamp(bw / 2f - w / 2, links, rechts - w);
            // Eine Interaktion erscheint erst in der Liste, wenn sie angekommen ist (oder vorbeigeflogen).
            var interaktionen = gemeinschaft.Verlauf.Where(v => !fluege.Any(f => ReferenceEquals(f.Interaktion, v))).TakeLast(3).Reverse().ToList();
            Panel(mx, Rand, w, 52 + interaktionen.Count * 18);
            Text("Die Selbste üben", mx + 14, 22, 18, Gold);
            string schnitt = $"Übung im Schnitt: {gemeinschaft.MittlereUebung:P0}";
            Text(schnitt, mx + w - 14 - TextBreite(schnitt, 14), 25, 14, Grau);
            float sy = 46;
            foreach (var s in interaktionen)
            {
                Text(Kuerze(s.Text, 14, w - 28), mx + 14, sy, 14, s.Treffer ? new Color(255, 245, 220, 255) : new Color(150, 150, 175, 255));
                sy += 18;
            }
        }

        /// <summary>Unten in der Mitte: das Protokoll. Lange Einträge werden umgebrochen statt abgeschnitten.</summary>
        void ZeichneProtokoll(float links, float rechts, int bh)
        {
            float w = MathF.Min(780, rechts - links);
            if (w < 220) return;
            const int maxZeilen = 7;
            const float zh = 19;
            var zeilen = new List<(string Text, Color Farbe, bool Weiter)>();
            for (int k = Math.Min(gelesen, selbst.Protokoll.Count) - 1; k >= 0 && zeilen.Count < maxZeilen; k--)
            {
                var e = selbst.Protokoll[k];
                var f = e.Art switch { Art.Gut => new Color(255, 210, 100, 255), Art.Schlecht => new Color(240, 90, 90, 255), _ => new Color(130, 220, 240, 255) };
                var teile = Umbrechen($"{e.Quelle.Name}, Zyklus {e.Abschnitt}: {e.Text}", 15, w - 24 - 14, 3);
                if (zeilen.Count + teile.Count > maxZeilen) break;
                zeilen.InsertRange(0, teile.Select((t, j) => (t, f, j > 0)));
            }
            if (zeilen.Count == 0) return;
            float h = zeilen.Count * zh + 18, py = bh - Rand - h;
            Panel(links, py, w, h);
            float ty = py + 9;
            foreach (var z in zeilen)
            {
                Text(z.Text, links + 12 + (z.Weiter ? 14 : 0), ty, 15, z.Farbe);
                ty += zh;
            }
        }

        void ZeichneHilfe(int bw, float links, float rechts)
        {
            // Kurze Anleitung, ein Klick darauf blendet sie aus.
            float w = MathF.Min(580, rechts - links);
            float hx = Math.Clamp(bw / 2f - w / 2, links, MathF.Max(links, rechts - w)), hy = 140;
            string[] saetze =
            {
                "Mit gedrückter Maustaste ziehen: Ansicht drehen · Mausrad: zoomen",
                "Klick auf eine Realität oder ein Selbst: Details · Klick ins Leere: zurück",
                "Goldene Funken: Gutes · rote: Schlechtes · türkise Wellen: Quantenechos",
                "Lichtpunkte zum Selbst: Rückmeldung vor dem Schlaf · aufsteigende „z“: Die Realität schläft und ruht",
            };
            if (schriftPfad != null && Schriftsatz.Fehler != null) saetze = saetze.Append($"Hinweis: Scharfe Schrift nicht verfügbar, {Schriftsatz.Fehler}").ToArray();
            var zeilen = saetze.SelectMany(z => Umbrechen(z, 15, w - 28)).ToList();
            float h = 34 + zeilen.Count * 20 + 30;
            Panel(hx, hy, w, h);
            Text("So geht's", hx + 14, hy + 8, 18, Weiss);
            float ty = hy + 34;
            foreach (var z in zeilen) { Text(z, hx + 14, ty, 15, Grau); ty += 20; }
            Text("Klick auf diesen Hinweis blendet ihn aus.", hx + 14, ty + 6, 14, Blau);
            var f = new Rectangle(hx, hy, w, h);
            if (Raylib.CheckCollisionPointRec(Maus, f)) zeigerHand = true;
            if (Geklickt(f)) hilfe = false;
        }


        /// <summary>Alle Aktionen als Knöpfe, damit nur die Maus nötig ist.</summary>
        void ZeichneKnopfleiste(float x, float y)
        {
            Panel(x, y, KnopfBreite, KnopfHoehe);
            Text("Geschwindigkeit", x + 14, y + 8, 14, Grau);
            string wert = TempoText;
            Text(wert, x + KnopfBreite - 14 - TextBreite(wert, 14), y + 8, 14, pausiert ? Gold : Weiss);
            if (Knopf(x + 14, y + 28, 70, 28, "Pause", pausiert)) pausiert = !pausiert;
            // Reset stellt die Geschwindigkeit zurück auf 1×.
            if (Knopf(x + 90, y + 28, 70, 28, "Reset")) { tempo = TempoStandard; pausiert = false; }
            if (Knopf(x + 166, y + 28, 30, 28, "−")) { tempo = Math.Max(TempoMin, tempo / TempoSchritt); pausiert = false; }
            TempoRegler(x + 210, y + 38, KnopfBreite - 210 - 58);
            if (Knopf(x + KnopfBreite - 44, y + 28, 30, 28, "+")) { tempo = Math.Min(TempoMax, tempo * TempoSchritt); pausiert = false; }

            if (Knopf(x + 14, y + 66, 130, 28, "Neue Realität")) NeueRealitaet();
            bool duAktiv = gewaehlt?.Instanz.IstDiese == true;
            if (Knopf(x + 151, y + 66, 130, 28, "Meine Realität", duAktiv))
            {
                gewaehlt = blasen.Values.FirstOrDefault(b => b.Instanz.IstDiese && !b.Rueckkehr);
                gewaehlterBall = null;
            }
            if (Knopf(x + 288, y + 66, 130, 28, "Übersicht"))
            {
                gewaehlt = null; gewaehlterBall = null; abstand = 95;
            }

            if (Knopf(x + 14, y + 102, 110, 28, "Der Beweis")) beweis = true;
            if (Knopf(x + 131, y + 102, 84, 28, "Schrift −")) ui = MathF.Max(0.6f, ui - SchriftStufe);
            if (Knopf(x + 222, y + 102, 84, 28, "Schrift +")) ui = MathF.Min(3f, ui + SchriftStufe);
            if (Knopf(x + 313, y + 102, 105, 28, "Hilfe", hilfe)) hilfe = !hilfe;
        }

        /// <summary>Rechts: die gewählte Realität. Der Verlauf füllt den Platz bis zu den Knöpfen.</summary>
        static Color PfadFarbe(Pfadart art) => art switch
        {
            Pfadart.Dunkel => new Color(240, 120, 110, 255),
            Pfadart.Wende => new Color(120, 220, 200, 255),
            Pfadart.Fremd => new Color(200, 150, 255, 255),
            _ => new Color(255, 215, 140, 255),
        };

        void ZeichneInstanzPanel(Instanz i, float x, float y, float h)
        {
            float w = RechtsBreite, innen = w - 28;
            h = MathF.Max(h, 382);
            Panel(x, y, w, h);
            Text(i.Name, x + 14, y + 10, 26, i.IstDiese ? Blau : Weiss);
            if (i.IstDiese) Text("Die Realität, die du gerade erlebst", x + 14, y + 40, 15, Grau);
            else
            {
                Text("Lebenspfad: ", x + 14, y + 40, 15, Grau);
                float lw = TextBreite("Lebenspfad: ", 15);
                Text(Kuerze(i.Lebenspfad, 15, innen - lw), x + 14 + lw, y + 40, 15, PfadFarbe(i.Pfad.Art));
            }
            // Die aktuelle Stufe des Lebenspfads, vom Baby bis zum Lebensabend. Diese Realität hat keine Phasen,
            // dann rückt alles darunter eine Zeile nach oben.
            if (i.HatPhasen)
            {
                // Lange Stufen brechen in eine zweite Zeile um, alles darunter rutscht dann ein Stück nach unten.
                var stufenZeilen = Umbrechen($"{i.PhaseName}: {i.Stufe}", 16, innen, 2);
                for (int z = 0; z < stufenZeilen.Count; z++)
                    Text(stufenZeilen[z], x + 14 + (z > 0 ? 12 : 0), y + 62 + z * 20, 16, PfadFarbe(i.Pfad.Art));
                if (stufenZeilen.Count > 1) { y += 20; h -= 20; }
            }
            else { y -= 22; h += 22; }
            string zustand = i.Zustand switch
            {
                Zustand.Schlaeft => "schläft, ruht und wechselwirkt mit nichts",
                Zustand.MeldetZurueck => "wird müde, meldet sich beim Selbst zurück",
                Zustand.Abgeschlossen => "abgeschlossen",
                Zustand.Abgebrochen => "Suizid, Bluescreen ohne Ergebnis",
                _ => i.Nachtmodus > 0 ? "wach, Licht im Nachtmodus" : "wach",
            };
            Text(Kuerze($"Zustand: {zustand}", 16, innen), x + 14, y + 86, 16, Weiss);
            Text(Kuerze($"Subjektive Zeit: {i.SubjektiveZeit} von {i.Physik.Lebensdauer} Zyklen", 16, innen), x + 14, y + 108, 16, Weiss);

            Text($"Mindset {i.Mindset:+0.00;-0.00; 0.00}", x + 14, y + 134, 16, Weiss);
            // Das Mindset deiner eigenen Realität kannst du mit der Maus verschieben. Im Schlaf ruht es.
            if (i.IstDiese && !i.Ruht) i.Mindset = Regler(x + 150, y + 140, 220, i.Mindset, MindsetFarbe(i.Mindset));
            else Balken(x + 150, y + 140, 220, i.Mindset, MindsetFarbe(i.Mindset));
            Text("Festhängen", x + 14, y + 156, 16, Weiss);
            Balken(x + 150, y + 162, 220, i.Festhaengen, new Color(120, 140, 255, 255));

            Text(Kuerze($"Gute Ereignisse: {i.Gute}   Schlechte: {i.Schlechte}   Erkenntnis: {i.Erkenntnis:0.0}", 15, innen), x + 14, y + 182, 15, Weiss);

            var ph = i.Physik;
            Text(i.IstDiese ? "Physik (fest, unsere Werte)" : "Physik (fest, nur in dieser Realität)", x + 14, y + 210, 17, Gold);
            Text(Kuerze($"Gravitation {ph.Gravitation:0.00} · Lichtgeschw. {ph.Lichtgeschwindigkeit:0.00} c", 15, innen), x + 14, y + 232, 15, Grau);
            Text(Kuerze($"Elastizität {ph.Elastizitaet:0.00} · Rauschen {ph.Rauschen:0.00}", 15, innen), x + 14, y + 250, 15, Grau);
            Text(Kuerze($"Mindset-Kopplung {ph.MindsetKopplung:0.00} · Ereignisdichte {ph.Ereignisdichte:0.00}", 15, innen), x + 14, y + 268, 15, Grau);
            double chance = Math.Clamp(0.5 + i.Mindset * ph.MindsetKopplung, 0, 1);
            Text($"Chance auf Gutes gerade: etwa {chance:P0}", x + 14, y + 290, 15, Weiss);
            if (i.Vorahnung != null) Text(Kuerze($"Kreisender Gedanke: „{i.Vorahnung.Gedanke}“", 15, innen), x + 14, y + 310, 15, new Color(130, 220, 240, 255));

            Text("Verlauf", x + 14, y + 336, 17, Gold);
            float ly = y + 360;
            int platz = Math.Max(1, (int)((y + h - 8 - ly) / 19));
            foreach (var e in i.Verlauf.TakeLast(platz).Reverse())
            {
                var f = e.Art switch { Art.Gut => new Color(255, 210, 100, 255), Art.Schlecht => new Color(240, 90, 90, 255), _ => new Color(130, 220, 240, 255) };
                Text(Kuerze($"{e.Abschnitt,3}: {e.Text}", 14, innen), x + 14, ly, 14, f);
                ly += 19;
            }
        }

        void ZeichneBallPanel(Lichtball b, float x, float y)
        {
            float w = RechtsBreite, innen = w - 28;
            Panel(x, y, w, 262);
            Text(b.IstDu ? "Dein Selbst" : b.Name, x + 14, y + 10, 26, b.IstDu ? Gold : Weiss);
            Text(Kuerze(b.IstDu ? "Auch du bist eines der vielen Selbste." : "Ein Selbst in der Ferne, als heller Lichtball", 15, innen), x + 14, y + 40, 15, Grau);
            Text("Übung", x + 14, y + 70, 16, Weiss);
            Raylib.DrawRectangleRec(new Rectangle(x + 150, y + 76, 220, 8), new Color(40, 42, 60, 255));
            Raylib.DrawRectangleRec(new Rectangle(x + 150, y + 76, 220 * (float)b.Uebung, 8), new Color(255, 235, 190, 255));
            Text($"{b.Uebung:P0}", x + 100, y + 70, 16, Weiss);
            Text(Kuerze($"Interaktionsversuche: {b.Versuche}, davon getroffen: {b.Treffer}", 16, innen), x + 14, y + 96, 16, Weiss);
            Text(Kuerze($"Mit diesem Selbst interagiert worden: {b.Erhalten}-mal", 16, innen), x + 14, y + 118, 16, Weiss);
            float ty = y + 152;
            foreach (var z in Umbrechen("Wir können miteinander interagieren, aber wir üben noch und finden gerade heraus, wie das alles funktioniert.", 15, innen, 3))
            {
                Text(z, x + 14, ty, 15, Grau);
                ty += 18;
            }
            if (Knopf(x + 14, y + 216, innen, 32, b.IstDu ? "Mit einem fernen Selbst interagieren" : "Mit diesem Selbst interagieren")) Interagieren();
        }

        /// <summary>
        /// "Der Beweis lässt sich mit unserer Sprache nicht beschreiben. Es helfen nur Analogien."
        /// Darum zeigt die Ansicht hier keine Wörter, sondern nur Formen.
        /// </summary>
        void Zentriert(string s, float mitte, float y, int groesse, Color farbe) => Text(s, mitte - TextBreite(s, groesse) / 2, y, groesse, farbe);

        void ZeichneBeweis()
        {
            int bw = BreiteLogisch, bh = HoeheLogisch;
            Raylib.DrawRectangle(0, 0, bw, bh, new Color(2, 2, 8, 235));
            var zufall = new Random(7);
            float t = zeitAnsicht * 0.3f;
            for (int z = 0; z < 5; z++)
                for (int s = 0; s < 9; s++)
                {
                    float cx = bw / 2 - 360 + s * 90, cy = bh / 2 - 190 + z * 80;
                    var farbe = Raylib.ColorFromHSV(30 + zufall.Next(0, 40), 0.4f, 1f);
                    int teile = zufall.Next(2, 5);
                    for (int k = 0; k < teile; k++)
                    {
                        float a = (float)zufall.NextDouble() * MathF.Tau + t * (zufall.Next(2) * 2 - 1);
                        float l = 12 + (float)zufall.NextDouble() * 20;
                        var p0 = new Vector2(cx, cy) + new Vector2(MathF.Cos(a), MathF.Sin(a)) * l;
                        var p1 = new Vector2(cx, cy) + new Vector2(MathF.Cos(a + 2.2f), MathF.Sin(a + 2.2f)) * l * 0.7f;
                        Raylib.DrawLineEx(p0, p1, 2, Alpha(farbe, 0.85f));
                        if (zufall.Next(3) == 0) Raylib.DrawCircleLines((int)p0.X, (int)p0.Y, 5, farbe);
                    }
                }
            Zentriert("Der Beweis", bw / 2, bh / 2 - 290, 30, new Color(255, 230, 200, 255));
            Zentriert("In dieser Realität gibt es keine vernünftigen Wörter dafür. Nur Analogien.", bw / 2, bh / 2 + 236, 18, new Color(190, 190, 210, 255));
            uiFlaechenNeu.Add(new Rectangle(0, 0, bw, bh));
            zeigerHand = true;
            Zentriert("Klicken, um zurückzukehren", bw / 2, bh / 2 + 286, 15, new Color(140, 210, 255, 255));
            // Ein Klick irgendwohin schließt den Beweis (aber nicht derselbe Klick, der ihn geöffnet hat).
            if (Raylib.IsMouseButtonReleased(MouseButton.Left) && beweisBeimDruck) beweis = false;
        }
    }
}
