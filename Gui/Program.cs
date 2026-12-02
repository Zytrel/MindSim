// MindSim 3D: eine begehbare Darstellung der Thesen.
// Steuerung nur mit der Maus: ziehen = drehen, Mausrad = zoomen, Klick = Realität oder Selbst wählen,
// alles andere über die Knöpfe unten rechts und in den Bedienfeldern.
// Tastenkürzel gibt es zusätzlich: 0-4, N, D, S, B, H, +/-, Pfeil hoch/runter.
using System.Numerics;
using Raylib_cs;
using MindSim;

string? screenshot = null; double vorlauf = 0;
for (int i = 0; i < args.Length - 1; i++)
    if (args[i] == "--screenshot") { screenshot = args[i + 1]; vorlauf = args.Length > i + 2 && double.TryParse(args[i + 2], out var v) ? v : 40; }

new Ansicht().Laufen(screenshot, vorlauf);

namespace MindSim
{
    /// <summary>Alles, was nur zur Darstellung einer Instanz gehört (Position, Teilchen, Funken).</summary>
    class Blase
    {
        public required Instanz Instanz;
        public float Bahnradius, Neigung, Knoten, Phase, Winkel;
        public float Licht = 1, Groesse = 0, Puls;
        public Vector3 Position;
        public Vector3[] Teilchen = new Vector3[36];
        public Vector3[] Tempo = new Vector3[36];
        public bool Rueckkehr; public float RueckkehrT;
        public const float Radius = 1.5f;
    }

    record struct Funke(Vector3 Pos, Vector3 Tempo, Color Farbe, float Leben);
    record struct Lichtpuls(Blase Ziel, float T, bool Hinweg);
    record struct Quantenpaar(Blase Von, Blase Zu, float T);
    record struct StupsFlug(Stupser Stupser, int Von, int Zu, Vector3 Ablenkung, float T, float Dauer);

    class Ansicht
    {
        readonly Selbst selbst = new(Environment.TickCount);
        readonly Random r = new();
        readonly Dictionary<Instanz, Blase> blasen = new();
        readonly List<Funke> funken = new();
        readonly List<Lichtpuls> pulse = new();
        readonly List<Quantenpaar> quanten = new();
        readonly List<(Vector3 Pos, float Groesse)> sterne = new();
        readonly Gemeinschaft gemeinschaft;
        readonly List<StupsFlug> fluege = new();
        Vector3[] ballOrt = Array.Empty<Vector3>(), wackel = Array.Empty<Vector3>(), wackelTempo = Array.Empty<Vector3>();
        float[] ballBlitz = Array.Empty<float>();
        int[] ballMonde = Array.Empty<int>();
        int? gewaehlterBall;

        // Schrift: Für jede Pixelgröße wird ein eigener Satz Buchstaben erzeugt, damit nichts verschwimmt.
        readonly Dictionary<int, Font> schriften = new();
        string? schriftPfad;
        static readonly int[] zeichen = Enumerable.Range(32, 95).Concat("äöüÄÖÜß„“…·–−×→↑↓≈∞%".Select(c => (int)c)).Distinct().ToArray();
        float ui = 1;   // Skalierung der Oberfläche (folgt der Windows-Anzeigeskalierung, mit Schrift −/+ änderbar)

        // Maussteuerung: Bedienflächen des letzten Bildes, damit Klicks darauf die 3D-Ansicht nicht drehen.
        List<Rectangle> uiFlaechen = new(), uiFlaechenNeu = new();
        Vector2 druckStart;          // wo die linke Maustaste gedrückt wurde (logische Pixel)
        bool druckAufUi, ziehtKamera, beweisBeimDruck, zeigerHand;
        Vector2 Maus => Raylib.GetMousePosition() / ui;
        Camera3D kamera;
        float gier = 0.6f, nick = 0.35f, abstand = 26f, selbstPuls;
        Blase? gewaehlt;
        Vector2 klickStart;
        int stufe = 2;
        readonly double[] leistung = { 0, 0.6, 1.5, 4, 10 };
        bool beweis, hilfe = true;
        float zeitAnsicht;

        public Ansicht()
        {
            selbst.Gestartet += NeueBlase;
            selbst.Gerechnet += i => { if (blasen.TryGetValue(i, out var b)) { pulse.Add(new(b, 0, true)); b.Puls = 1; } };
            selbst.Abgeschlossen += i => { if (blasen.TryGetValue(i, out var b)) { b.Rueckkehr = true; if (gewaehlt == b) gewaehlt = null; } };
            selbst.Echo += (von, zu, _) => { if (blasen.TryGetValue(von, out var a) && blasen.TryGetValue(zu, out var b)) quanten.Add(new(a, b, 0)); };
            foreach (var i in selbst.Aktiv) NeueBlase(i);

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
            for (int i = 1; i < n; i++)
            {
                float a = i * MathF.Tau / (n - 1) + 0.4f, d = Rnd(36, 50);
                ballOrt[i] = new Vector3(MathF.Cos(a) * d, Rnd(-12, 12), MathF.Sin(a) * d);
                ballMonde[i] = r.Next(3, 9);
            }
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
            }
            blasen[i] = b;
        }

        public void Laufen(string? screenshot, double vorlauf)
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
                for (int f = 0; f < vorlauf * 60; f++) Aktualisiere(1 / 60f);
                hilfe = false;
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

        Font Schrift(int pixel)
        {
            if (schriften.TryGetValue(pixel, out var f)) return f;
            f = schriftPfad != null ? Raylib.LoadFontEx(schriftPfad, pixel, zeichen, zeichen.Length) : Raylib.GetFontDefault();
            if (schriftPfad != null) Raylib.SetTextureFilter(f.Texture, TextureFilter.Point);
            schriften[pixel] = f;
            return f;
        }

        /// <summary>Bei hoher Anzeigeskalierung (z. B. 150 %) werden Fenster und Oberfläche passend vergrößert.</summary>
        void PasseAnBildschirmAn()
        {
            int m = Raylib.GetCurrentMonitor();
            int mw = Raylib.GetMonitorWidth(m), mh = Raylib.GetMonitorHeight(m);
            ui = Math.Clamp(Raylib.GetWindowScaleDPI().X, 1f, 3f);
            // Nicht so groß, dass die Bedienfelder auf dem Bildschirm keinen Platz mehr haben.
            if (mw > 0 && mh > 0) ui = Math.Max(1f, Math.Min(ui, Math.Min(mw * 0.92f / 1400f, mh * 0.88f / 800f)));
            if (float.TryParse(Environment.GetEnvironmentVariable("MINDSIM_SKALIERUNG"), System.Globalization.CultureInfo.InvariantCulture, out var s)) ui = Math.Clamp(s, 0.6f, 3f);
            if (ui > 1.01f)
            {
                int w = (int)Math.Min(1500 * ui, mw * 0.92f), h = (int)Math.Min(900 * ui, mh * 0.88f);
                if (mw > 0 && mh > 0)
                {
                    Raylib.SetWindowSize(w, h);
                    Raylib.SetWindowPosition((mw - w) / 2, (mh - h) / 2);
                }
            }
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

            for (int k = 0; k <= 4; k++) if (Raylib.IsKeyPressed(KeyboardKey.Zero + k)) stufe = k;
            if (Raylib.IsKeyPressed(KeyboardKey.B)) beweis = !beweis;
            if (Raylib.IsKeyPressed(KeyboardKey.H)) hilfe = !hilfe;
            if (Raylib.IsKeyPressed(KeyboardKey.Equal) || Raylib.IsKeyPressed(KeyboardKey.KpAdd) || Raylib.IsKeyPressed(KeyboardKey.RightBracket)) ui = MathF.Min(3f, ui + 0.1f);
            if (Raylib.IsKeyPressed(KeyboardKey.Minus) || Raylib.IsKeyPressed(KeyboardKey.KpSubtract) || Raylib.IsKeyPressed(KeyboardKey.Slash)) ui = MathF.Max(0.6f, ui - 0.1f);
            if (Raylib.IsKeyPressed(KeyboardKey.D)) { gewaehlt = blasen.Values.FirstOrDefault(b => b.Instanz.IstDiese && !b.Rueckkehr); gewaehlterBall = null; }
            if (Raylib.IsKeyPressed(KeyboardKey.S)) Anstupsen();
            if (Raylib.IsKeyPressed(KeyboardKey.N)) NeueRealitaet();

            var du = selbst.Aktiv.FirstOrDefault(i => i.IstDiese);
            if (du != null)
            {
                float dt = Raylib.GetFrameTime();
                if (Raylib.IsKeyDown(KeyboardKey.Up)) du.Mindset = Math.Clamp(du.Mindset + dt * 0.6, -1, 1);
                if (Raylib.IsKeyDown(KeyboardKey.Down)) du.Mindset = Math.Clamp(du.Mindset - dt * 0.6, -1, 1);
            }
        }

        /// <summary>Du übst mit: Dein Selbst stupst das gewählte Selbst an, sonst ein zufälliges.</summary>
        void Anstupsen()
        {
            int zu = gewaehlterBall is int g && g > 0 ? g : r.Next(1, gemeinschaft.Baelle.Count);
            StarteFlug(gemeinschaft.Stupse(gemeinschaft.Baelle[0], gemeinschaft.Baelle[zu]));
        }

        void NeueRealitaet() { if (selbst.Aktiv.Count < 14) selbst.StarteZufaellig(); }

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

        void StarteFlug(Stupser s)
        {
            int von = gemeinschaft.Baelle.IndexOf(s.Von), zu = gemeinschaft.Baelle.IndexOf(s.Zu);
            // Ein Fehlversuch fliegt am Ziel vorbei.
            var ablenkung = s.Treffer ? Vector3.Zero : Vector3.Normalize(new Vector3(Rnd(-1, 1), Rnd(-1, 1), Rnd(-1, 1))) * Rnd(6, 11);
            float dauer = Vector3.Distance(ballOrt[von], ballOrt[zu]) / 22f;
            fluege.Add(new(s, von, zu, ablenkung, 0, dauer));
        }

        void AktualisiereLichtbaelle(float dt)
        {
            var neu = gemeinschaft.Ueben(leistung[stufe] * dt * 0.7);
            if (neu != null) StarteFlug(neu);

            for (int k = fluege.Count - 1; k >= 0; k--)
            {
                var f = fluege[k];
                f.T += dt / f.Dauer;
                if (f.T >= 1)
                {
                    if (f.Stupser.Treffer)
                    {
                        // Getroffen: Der Lichtball wackelt, je nach Kraft zart oder heftig, und leuchtet kurz auf.
                        var richtung = Vector3.Normalize(ballOrt[f.Zu] - ballOrt[f.Von] + new Vector3(0.01f, 0, 0));
                        wackelTempo[f.Zu] += richtung * (float)f.Stupser.Staerke * 6f;
                        ballBlitz[f.Zu] = 1;
                        if (f.Zu == 0) selbstPuls = MathF.Max(selbstPuls, 0.6f * (float)f.Stupser.Staerke);
                    }
                    fluege.RemoveAt(k);
                }
                else fluege[k] = f;
            }

            for (int i = 0; i < wackel.Length; i++)
            {
                // Gedämpfte Feder: Nach dem Stups schwingt der Lichtball an seinen Platz zurück.
                wackelTempo[i] += (-wackel[i] * 12f - wackelTempo[i] * 2.5f) * dt;
                wackel[i] += wackelTempo[i] * dt;
                ballBlitz[i] = MathF.Max(0, ballBlitz[i] - dt * 1.2f);
            }
        }

        // ---------------------------------------------------------------- Aktualisieren

        void Aktualisiere(float dt)
        {
            zeitAnsicht += dt;
            if (!beweis) selbst.Rechne(leistung[stufe] * dt);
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

            if (b.Rueckkehr)
            {
                // Das Ergebnis wandert als Lichtkugel zum Selbst zurück.
                b.RueckkehrT += dt * 0.5f;
                b.Groesse = MathF.Max(0, 1 - b.RueckkehrT * 2);
                if (b.RueckkehrT >= 1) { blasen.Remove(i); selbstPuls = 1.2f; }
                return;
            }

            b.Groesse = MathF.Min(1, b.Groesse + dt * 0.7f);
            b.Puls = MathF.Max(0, b.Puls - dt * 3);

            // Die Bahn bewegt sich nur mit der subjektiven Zeit der Instanz. Schläft sie, steht sie still.
            float zielWinkel = b.Phase + i.SubjektiveZeit * 0.09f;
            b.Winkel += (zielWinkel - b.Winkel) * MathF.Min(1, dt * 1.5f);
            var p = new Vector3(MathF.Cos(b.Winkel) * b.Bahnradius, 0, MathF.Sin(b.Winkel) * b.Bahnradius);
            p = Vector3.Transform(p, Quaternion.CreateFromAxisAngle(Vector3.UnitX, b.Neigung) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, b.Knoten));
            b.Position = p;

            // Licht: Beim Einschlafen sinkt es langsam. Im Nachtmodus springt es sofort herunter.
            float zielLicht = i.Nachtmodus > 0 ? 0.12f : i.Zustand == Zustand.Schlaeft ? 0.3f : 1f;
            if (i.Nachtmodus > 0) b.Licht = zielLicht;
            else b.Licht += (zielLicht - b.Licht) * MathF.Min(1, dt * 0.8f);

            if (i.Zustand == Zustand.Schlaeft) return; // pausiert: auch die Teilchen stehen still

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
                if (b.Rueckkehr) continue;
                // Lebensfaden: das Selbst rechnet diese Instanz.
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

            // Rückkehrende Ergebnisse
            foreach (var b in blasen.Values.Where(b => b.Rueckkehr))
            {
                var pos = Vector3.Lerp(b.Position, Vector3.Zero, Glatt(b.RueckkehrT));
                Raylib.DrawSphereEx(pos, 0.35f, 10, 10, Color.White);
                Raylib.DrawLine3D(b.Position, pos, new Color(255, 255, 255, 120));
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
                if (b.Rueckkehr || b.Groesse <= 0) continue;
                var i = b.Instanz;
                float rad = Blase.Radius * b.Groesse * (1 + b.Puls * 0.04f);
                var aura = MindsetFarbe(i.Mindset);
                Raylib.DrawSphereEx(b.Position, rad, 18, 18, Alpha(Hell(Raylib.ColorFromHSV(i.Physik.Farbton, 0.5f, 0.6f), b.Licht), 0.10f + 0.10f * b.Licht));
                Raylib.DrawSphereWires(b.Position, rad * 1.02f, 8, 12, Alpha(Hell(aura, 0.4f + 0.6f * b.Licht), 0.25f + 0.35f * b.Licht));
                Raylib.BeginBlendMode(BlendMode.Additive);
                Raylib.DrawSphereEx(b.Position, rad * 1.25f, 14, 14, Alpha(aura, 0.05f + 0.08f * b.Licht * (float)Math.Abs(i.Mindset)));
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

            // Stupser unterwegs: ein Lichtfaden mit hellem Kopf. Daneben-Versuche verblassen hinter dem Ziel.
            foreach (var f in fluege)
            {
                Vector3 a = BallPos(f.Von), z = BallPos(f.Zu) + f.Ablenkung;
                Vector3 Bahn(float u) => Vector3.Lerp(a, z, u) + Vector3.UnitY * MathF.Sin(u * MathF.PI) * 4f;
                float kopf = Glatt(Math.Clamp(f.T, 0, 1));
                float ende = f.Stupser.Treffer ? 1 : 1 - Math.Max(0, f.T - 0.7f) / 0.3f;
                var farbe = Raylib.ColorFromHSV(f.Stupser.Von.Farbton, 0.3f, 1f);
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

        void Text(string s, float x, float y, float groesse, Color farbe)
        {
            // Genau in der benötigten Pixelgröße und auf ganze Bildschirmpixel gerundet: so bleibt die Schrift scharf.
            int pixel = Math.Max(6, (int)MathF.Round(groesse * ui));
            var pos = new Vector2(MathF.Round(x * ui) / ui, MathF.Round(y * ui) / ui);
            Raylib.DrawTextEx(Schrift(pixel), s, pos, pixel / ui, 0, farbe);
        }

        int BreiteLogisch => (int)(Raylib.GetScreenWidth() / ui);
        int HoeheLogisch => (int)(Raylib.GetScreenHeight() / ui);
        Vector2 AufBildschirm(Vector3 p) => Raylib.GetWorldToScreen(p, kamera) / ui;

        void ZeichneBeschriftungen()
        {
            var sp = AufBildschirm(new Vector3(0, 3.2f, 0) + wackel[0]);
            Text("Das Selbst", sp.X - 38, sp.Y - 10, 18, new Color(255, 230, 200, 230));
            foreach (var b in blasen.Values)
            {
                if (b.Rueckkehr || Vector3.Dot(b.Position - kamera.Position, kamera.Target - kamera.Position) < 0) continue;
                var s = AufBildschirm(b.Position + new Vector3(0, Blase.Radius + 0.5f, 0));
                var i = b.Instanz;
                string zusatz = i.Zustand == Zustand.Schlaeft ? "  · schläft" : i.Nachtmodus > 0 ? "  · Nachtmodus" : "";
                var farbe = i.IstDiese ? new Color(140, 210, 255, 255) : new Color(220, 220, 235, 220);
                Text(i.Name + zusatz, s.X - 40, s.Y - 18, 16, farbe);
                Text($"Abschnitt {i.SubjektiveZeit}/{i.Physik.Lebensdauer}", s.X - 40, s.Y - 2, 13, new Color(160, 165, 190, 200));
            }
        }

        void Panel(float x, float y, float w, float h)
        {
            var f = new Rectangle(x, y, w, h);
            uiFlaechenNeu.Add(f);
            Raylib.DrawRectangleRounded(f, 0.04f, 6, new Color(10, 12, 28, 215));
        }

        bool Geklickt(Rectangle f) =>
            Raylib.IsMouseButtonReleased(MouseButton.Left) && druckAufUi &&
            Raylib.CheckCollisionPointRec(druckStart, f) && Raylib.CheckCollisionPointRec(Maus, f);

        float TextBreite(string s, float groesse)
        {
            int pixel = Math.Max(6, (int)MathF.Round(groesse * ui));
            return Raylib.MeasureTextEx(Schrift(pixel), s, pixel, 0).X / ui;
        }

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
            Text(text, x + (w - TextBreite(text, g)) / 2, y + (h - g * 1.25f) / 2, g, aktiv || ueber ? Color.White : new Color(215, 220, 240, 255));
            return Geklickt(f);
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
            Raylib.DrawRectangle((int)x, (int)y, (int)w, 8, new Color(40, 42, 60, 255));
            float mitte = x + w / 2;
            float l = (float)(wert * w / 2);
            Raylib.DrawRectangle((int)Math.Min(mitte, mitte + l), (int)y, (int)Math.Abs(l), 8, farbe);
            Raylib.DrawRectangle((int)mitte - 1, (int)y - 2, 2, 12, Color.White);
        }

        void ZeichneOberflaeche()
        {
            int bw = BreiteLogisch, bh = HoeheLogisch;
            var grau = new Color(170, 175, 200, 255);
            var hell = new Color(235, 235, 245, 255);

            // Linkes Panel: das Selbst
            Panel(14, 14, 330, 250);
            Text("Das Selbst", 28, 24, 26, new Color(255, 225, 190, 255));
            Text("Das eigentliche Ich, das alle Realitäten rechnet.", 28, 54, 14, grau);
            Text($"Laufende Realitäten: {selbst.Aktiv.Count}", 28, 80, 17, hell);
            Text($"Abgeschlossene Realitäten: {selbst.Ergebnisse.Count}", 28, 102, 17, hell);
            Text($"Gesammelte Erkenntnis: {selbst.Gesamterkenntnis:0.0}", 28, 124, 17, hell);
            Text($"Rechenleistung: {stufen[stufe]}", 28, 150, 17, hell);
            Text("Es gibt keine globale Uhr. Jede Realität zählt", 28, 178, 14, grau);
            Text("nur ihre eigene, subjektive Zeit. Das Selbst", 28, 195, 14, grau);
            Text("verteilt Rechenschritte in wechselndem Rhythmus.", 28, 212, 14, grau);
            Text("Die hellen Lichtbälle: Selbste in der Ferne.", 28, 236, 14, grau);

            // Ergebnisse
            if (selbst.Ergebnisse.Count > 0)
            {
                var liste = selbst.Ergebnisse.TakeLast(6).Reverse().ToList();
                Panel(14, 276, 330, 40 + liste.Count * 40);
                Text("Zurückgemeldete Ergebnisse", 28, 286, 18, new Color(255, 225, 190, 255));
                float y = 312;
                foreach (var e in liste)
                {
                    Text($"{e.Instanz} ({e.Lebenspfad}): Erkenntnis {e.Erkenntnis:0.0}", 28, y, 15, hell);
                    Text(Kuerze($"„{e.Kernerfahrung}“", 44), 28, y + 17, 13, grau);
                    y += 40;
                }
            }

            // Rechtes Panel: gewählte Instanz
            if (gewaehlt != null) ZeichneInstanzPanel(gewaehlt.Instanz, bw - 414, 14);
            else if (gewaehlterBall is int gb) ZeichneBallPanel(gemeinschaft.Baelle[gb], bw - 414, 14);

            // Oben in der Mitte: Die Selbste üben das Anstupsen.
            // Ein Stupser erscheint erst in der Liste, wenn er angekommen ist (oder vorbeigeflogen).
            var stupser = gemeinschaft.Verlauf.Where(v => !fluege.Any(f => ReferenceEquals(f.Stupser, v))).TakeLast(3).Reverse().ToList();
            float mx = bw / 2f - 250;
            Panel(mx, 14, 500, 52 + stupser.Count * 18);
            Text("Die Selbste üben", mx + 14, 22, 18, new Color(255, 225, 190, 255));
            Text($"Übung im Schnitt: {gemeinschaft.MittlereUebung:P0}", mx + 340, 25, 14, grau);
            float sy = 46;
            foreach (var s in stupser)
            {
                Text(Kuerze(s.Text, 66), mx + 14, sy, 14, s.Treffer ? new Color(255, 245, 220, 255) : new Color(150, 150, 175, 255));
                sy += 18;
            }

            // Protokoll unten
            var zeilen = selbst.Protokoll.Skip(Math.Max(0, gelesen - 7)).Take(7).ToList();
            float py = bh - 40 - zeilen.Count * 19;
            if (zeilen.Count > 0) Panel(14, py - 10, 720, zeilen.Count * 19 + 18);
            foreach (var e in zeilen)
            {
                var f = e.Art switch { Art.Gut => new Color(255, 210, 100, 255), Art.Schlecht => new Color(240, 90, 90, 255), _ => new Color(130, 220, 240, 255) };
                Text(Kuerze($"{e.Quelle.Name}, Abschnitt {e.Abschnitt}: {e.Text}", 92), 26, py, 15, f);
                py += 19;
            }

            ZeichneKnopfleiste(bw, bh);

            if (hilfe)
            {
                // Kurze Anleitung, ein Klick darauf blendet sie aus.
                float hx = bw / 2f - 280, hy = 140;
                Panel(hx, hy, 560, 128);
                Text("So geht's", hx + 14, hy + 8, 18, hell);
                Text("Mit gedrückter Maustaste ziehen: Ansicht drehen · Mausrad: zoomen", hx + 14, hy + 34, 15, grau);
                Text("Klick auf eine Realität oder ein Selbst: Details · Klick ins Leere: zurück", hx + 14, hy + 54, 15, grau);
                Text("Goldene Funken: Gutes · rote: Schlechtes · türkise Wellen: Quantenechos", hx + 14, hy + 74, 15, grau);
                Text("Klick auf diesen Hinweis blendet ihn aus.", hx + 14, hy + 100, 14, new Color(140, 210, 255, 255));
                var f = new Rectangle(hx, hy, 560, 128);
                if (Raylib.CheckCollisionPointRec(Maus, f)) zeigerHand = true;
                if (Geklickt(f)) hilfe = false;
            }
        }

        static readonly string[] stufen = { "Pause", "Langsam", "Normal", "Schnell", "Rasend" };

        /// <summary>Alle Aktionen als Knöpfe, damit nur die Maus nötig ist.</summary>
        void ZeichneKnopfleiste(int bw, int bh)
        {
            float w = 432, h = 142, x = bw - w - 14, y = bh - h - 14;
            Panel(x, y, w, h);
            Text("Rechenleistung des Selbst", x + 14, y + 8, 14, new Color(170, 175, 200, 255));
            for (int k = 0; k < stufen.Length; k++)
                if (Knopf(x + 14 + k * 81, y + 28, 77, 28, stufen[k], stufe == k)) stufe = k;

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
            if (Knopf(x + 131, y + 102, 84, 28, "Schrift −")) ui = MathF.Max(0.6f, ui - 0.1f);
            if (Knopf(x + 222, y + 102, 84, 28, "Schrift +")) ui = MathF.Min(3f, ui + 0.1f);
            if (Knopf(x + 313, y + 102, 105, 28, "Hilfe", hilfe)) hilfe = !hilfe;
        }

        void ZeichneInstanzPanel(Instanz i, float x, float y)
        {
            var grau = new Color(170, 175, 200, 255);
            var hell = new Color(235, 235, 245, 255);
            Panel(x, y, 400, 560);
            Text(i.Name, x + 14, y + 10, 26, i.IstDiese ? new Color(140, 210, 255, 255) : hell);
            Text(i.IstDiese ? "Die Realität, die du gerade erlebst" : $"Lebenspfad: {i.Lebenspfad}", x + 14, y + 40, 15, grau);
            string zustand = i.Zustand switch { Zustand.Schlaeft => "schläft (pausiert)", Zustand.Abgeschlossen => "abgeschlossen", _ => i.Nachtmodus > 0 ? "wach, Licht im Nachtmodus" : "wach" };
            Text($"Zustand: {zustand}", x + 14, y + 64, 16, hell);
            Text($"Subjektive Zeit: {i.SubjektiveZeit} von {i.Physik.Lebensdauer} Abschnitten", x + 14, y + 86, 16, hell);

            Text($"Mindset {i.Mindset:+0.00;-0.00; 0.00}", x + 14, y + 112, 16, hell);
            // Das Mindset deiner eigenen Realität kannst du mit der Maus verschieben.
            if (i.IstDiese) i.Mindset = Regler(x + 150, y + 118, 220, i.Mindset, MindsetFarbe(i.Mindset));
            else Balken(x + 150, y + 118, 220, i.Mindset, MindsetFarbe(i.Mindset));
            Text($"Festhängen", x + 14, y + 134, 16, hell);
            Balken(x + 150, y + 140, 220, i.Festhaengen, new Color(120, 140, 255, 255));

            Text($"Gute Ereignisse: {i.Gute}   Schlechte: {i.Schlechte}   Erkenntnis: {i.Erkenntnis:0.0}", x + 14, y + 160, 15, hell);

            var ph = i.Physik;
            Text(i.IstDiese ? "Physik (fest, unsere Werte)" : "Physik (fest, nur in dieser Realität)", x + 14, y + 188, 17, new Color(255, 225, 190, 255));
            Text($"Gravitation {ph.Gravitation:0.00} · Lichtgeschw. {ph.Lichtgeschwindigkeit:0.00} c", x + 14, y + 210, 15, grau);
            Text($"Elastizität {ph.Elastizitaet:0.00} · Rauschen {ph.Rauschen:0.00}", x + 14, y + 228, 15, grau);
            Text($"Mindset-Kopplung {ph.MindsetKopplung:0.00} · Ereignisdichte {ph.Ereignisdichte:0.00}", x + 14, y + 246, 15, grau);
            double chance = Math.Clamp(0.5 + i.Mindset * ph.MindsetKopplung, 0, 1);
            Text($"Chance auf Gutes gerade: etwa {chance:P0}", x + 14, y + 268, 15, hell);
            if (i.Vorahnung != null) Text(Kuerze($"Kreisender Gedanke: „{i.Vorahnung.Gedanke}“", 46), x + 14, y + 288, 15, new Color(130, 220, 240, 255));

            Text("Verlauf", x + 14, y + 314, 17, new Color(255, 225, 190, 255));
            float ly = y + 338;
            foreach (var e in i.Verlauf.TakeLast(11).Reverse())
            {
                var f = e.Art switch { Art.Gut => new Color(255, 210, 100, 255), Art.Schlecht => new Color(240, 90, 90, 255), _ => new Color(130, 220, 240, 255) };
                Text(Kuerze($"{e.Abschnitt,3}: {e.Text}", 54), x + 14, ly, 14, f);
                ly += 19;
            }
        }

        void ZeichneBallPanel(Lichtball b, float x, float y)
        {
            var grau = new Color(170, 175, 200, 255);
            var hell = new Color(235, 235, 245, 255);
            Panel(x, y, 400, 262);
            Text(b.IstDu ? "Dein Selbst" : b.Name, x + 14, y + 10, 26, b.IstDu ? new Color(255, 225, 190, 255) : hell);
            Text(b.IstDu ? "Auch du bist eines der vielen Selbste." : "Ein Selbst in der Ferne, als heller Lichtball", x + 14, y + 40, 15, grau);
            Text("Übung", x + 14, y + 70, 16, hell);
            Raylib.DrawRectangle((int)x + 150, (int)y + 76, 220, 8, new Color(40, 42, 60, 255));
            Raylib.DrawRectangle((int)x + 150, (int)y + 76, (int)(220 * b.Uebung), 8, new Color(255, 235, 190, 255));
            Text($"{b.Uebung:P0}", x + 100, y + 70, 16, hell);
            Text($"Stupsversuche: {b.Versuche}, davon getroffen: {b.Treffer}", x + 14, y + 96, 16, hell);
            Text($"Selbst angestupst worden: {b.Erhalten}-mal", x + 14, y + 118, 16, hell);
            Text("Wir können uns gegenseitig anstupsen,", x + 14, y + 152, 15, grau);
            Text("aber wir üben noch und finden gerade heraus,", x + 14, y + 170, 15, grau);
            Text("wie das alles funktioniert.", x + 14, y + 188, 15, grau);
            if (Knopf(x + 14, y + 216, 372, 32, b.IstDu ? "Ein Selbst in der Ferne anstupsen" : "Dieses Selbst anstupsen")) Anstupsen();
        }

        static string Kuerze(string s, int n) => s.Length <= n ? s : s[..(n - 1)] + "…";

        /// <summary>
        /// "Der Beweis lässt sich mit unserer Sprache nicht beschreiben. Es helfen nur Analogien."
        /// Darum zeigt die Ansicht hier keine Wörter, sondern nur Formen.
        /// </summary>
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
            Text("Der Beweis", bw / 2 - 60, bh / 2 - 290, 30, new Color(255, 230, 200, 255));
            Text("In dieser Realität gibt es keine vernünftigen Wörter dafür. Nur Analogien.", bw / 2 - 300, bh / 2 + 230, 18, new Color(190, 190, 210, 255));
            Text("Kurz nach dem Aufwachen war er völlig klar.", bw / 2 - 160, bh / 2 + 256, 16, new Color(140, 140, 165, 255));
            uiFlaechenNeu.Add(new Rectangle(0, 0, bw, bh));
            zeigerHand = true;
            Text("Klicken, um zurückzukehren", bw / 2 - 95, bh / 2 + 292, 15, new Color(140, 210, 255, 255));
            // Ein Klick irgendwohin schließt den Beweis (aber nicht derselbe Klick, der ihn geöffnet hat).
            if (Raylib.IsMouseButtonReleased(MouseButton.Left) && beweisBeimDruck) beweis = false;
        }
    }
}
