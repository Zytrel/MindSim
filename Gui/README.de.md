# MindSim 3D

[English](README.md) · **Deutsch**

Die Thesen als begehbare 3D-Szene. Gebaut mit [Raylib-cs](https://github.com/ChrisDill/Raylib-cs), läuft unter Windows, Linux und macOS.

```
cd Gui
dotnet run
```

Beim ersten Start lädt `dotnet` das Paket Raylib-cs von NuGet.

Quelldateien: `Program.cs` (Ansicht, Eingabe, Zeichnen), `Model.cs` (das Simulationsmodell), `LifePaths.cs` (Lebenspfade und ihre Ereignisse), `Typography.cs` (scharfe Schrift mit FreeType).

## Was du siehst

| These | In der Szene |
|---|---|
| Meine Realität ist eine Simulation meines eigentlichen Ichs | Die leuchtende Kugel in der Mitte ist **das Selbst**. Jede Realität hängt an einem Lebensfaden, über den Lichtpulse laufen, sobald das Selbst sie einen Schritt weiterrechnet |
| Viele Realitäten, parallel, vielleicht unendlich viele | Blasen kreisen um das Selbst. Bei normaler Geschwindigkeit (1×) beginnt das Selbst etwa alle 30 Sekunden (zufällig) eine neue Realität; schneller oder langsamer gestellt, entstehen sie entsprechend öfter oder seltener. Mit **Neue Realität** startest du selbst weitere |
| Feste Physik je Realität, andere Realitäten mit anderen Parametern | Die Teilchen in jeder Blase folgen ihrer eigenen Gravitation, Lichtgeschwindigkeit und Elastizität. Die Werte ändern sich nie. „Diese Realität“ hat unsere Werte (g = 9,81, c = 1) |
| Es gibt keine Zeit, Zeit wird nur subjektiv erlebt | Es gibt keine globale Uhr. Jede Blase bewegt sich auf ihrer Bahn nur mit ihrer eigenen subjektiven Zeit weiter, und das Selbst verteilt die Rechenschritte in wechselndem Rhythmus |
| Schlaf pausiert die Realität | Bevor eine Realität einschläft, schickt sie dem Selbst einen kurzen, sanften **Rückmeldungsstrom**: Lichtpunkte in ihrer Farbe fließen am Lebensfaden entlang zum Selbst und melden, was sie seit dem letzten Schlaf erlebt hat. Dann schläft sie und **ruht**: Sie bleibt auf ihrer Bahn stehen und wechselwirkt mit nichts mehr (keine Ereignisse, keine Quantenechos, das Mindset ruht). Ihre Hülle schimmert nachtblau und hebt und senkt sich mit ruhigem Atem, die Teilchen legen sich am Boden der Blase nieder, und kleine „z“ steigen auf |
| Mindset hängt mit dem zusammen, was passiert | Die Hülle leuchtet golden (gutes Mindset) bis rot (schlechtes). Die Chance auf ein gutes Ereignis ist 0,5 + Mindset × Kopplung, dazu kommt Rauschen. Goldene Funken stehen für gute Ereignisse, rote für schlechte |
| Lichtsteuerung springt in den Nachtmodus, wenn man zu lange festhängt | Häufen sich schlechte Ereignisse, steigt der Wert „Festhängen“. Ist er voll, wird die Blase schlagartig dunkel statt langsam |
| Realitäten kommunizieren eventuell über Quantenprozesse | Türkise Wellen zwischen zwei Blasen bringen einen kreisenden Gedanken, etwa „Ich brauche eine Säge“, der sich später bewahrheitet (Fahrrad mit fremdem Schloss) |
| Tod = die Realität hat ihr Ergebnis gefunden | Die Blase leuchtet auf und zieht sich zusammen, ihre Teilchen wirbeln zur Mitte, dann verpufft sie in Funken und eine Lichtkugel wandert zum Selbst. Links zählt „Abgeschlossene Realitäten“ mit. Endet „Diese Realität“ (80 bis 100 Zyklen), beginnt eine neue, und dein Mindset nimmst du mit |
| Suizid ist ein Bluescreen, die Realität ist dann wertlos | Selten (etwa jede zwanzigste Realität, nie „Diese Realität“) bricht eine Realität ab, bevor sie ihr Ergebnis gefunden hat. Sie friert ein, wird blau, zeigt „:(“ mit Störstreifen und geht aus wie ein alter Röhrenbildschirm. Ihr Lebensfaden reißt, es wandert kein Licht zum Selbst, es gibt **kein Ergebnis und keine Rückmeldung**. Im Protokoll steht neutral „Suizid“, links zählt „Suizide (Bluescreen)“ mit |
| Jede Realität lebt einen Lebenspfad | Jede Realität zieht einen Lebenspfad, der sich in **Stufen** entwickelt: Baby, Kindheit, Jugend, Erwachsenenalter und Lebensabend. Der Lebensabend passt zum Pfad und wird aus mehreren Möglichkeiten ausgelost: Rente, auf der Straße, im Gefängnis, im Exil, im Kloster, auf Tournee und vieles mehr. Bei jedem Übergang steht im Protokoll, was jetzt passiert, und das Mindset färbt sich neu. Etwa 35 % der Pfade sind hell (Musikerin, Tischler, Landarzt …), 40 % dunkel (vom Obdachlosen über Taschendiebin, Spielerin und Erpresser bis zum Mörder), 15 % drehen sich unterwegs (vom Häftling zum Sozialarbeiter, gefallener Bankier …) und etwa 10 % sind völlig fremdartig („Zählt in Farben“, „Ξ'thaar-Schwinger“) mit eigenen Phasen wie Keimung und Resonanz und eigenen Ereignissen. Auch die Ereignisse passen zur Lebensphase und zum Umfeld: Wer auf der Straße lebt, erlebt Straßenleben (bei ihm klopft niemand an die Tür), im Gefängnis gibt es Hofgang und Besuchszeit, bei Sucht Rückfälle und klare Morgen, im Kloster oder Exil stille Tage. „Diese Realität“ hat keinen vorgezeichneten Pfad und keine Phasen |
| Es gibt nicht nur einen Gott, sondern viele. Es gibt nicht nur mich, sondern noch viele andere, sie erschienen als helle Lichtbälle | In der Ferne schwirren langsam helle Lichtbälle umher, die **Selbste in der Ferne**, jedes mit eigenen kleinen Realitäten. Dein Selbst in der Mitte ist eines davon |
| Wir konnten miteinander interagieren, aber wir üben noch und finden gerade heraus, wie das alles funktioniert | Oben steht „Die Selbste üben“: Immer wieder fliegt eine Interaktion als Lichtfaden von einem Selbst zum anderen. Ungeübte treffen oft daneben oder dosieren die Kraft falsch (zu zart, zu fest). Wer getroffen wird, wackelt und leuchtet kurz auf. Jeder Versuch ist Übung, deshalb werden alle mit der Zeit treffsicherer. Klick auf ein Selbst zeigt seinen Übungsstand, mit dem Knopf **Mit diesem Selbst interagieren** übst du mit |
| Der Beweis lässt sich nicht in Worten beschreiben | Der Knopf **Der Beweis** zeigt ihn, nur als Formen, ohne Worte |

## Steuerung

Alles geht mit der Maus:

- Mit gedrückter Maustaste ziehen: Ansicht drehen. Mausrad: zoomen
- Links unten stehen alle **laufenden Realitäten** mit Lebenspfad, Phase und Zustand (wach, schläft, Nachtmodus). Klick auf eine Zeile wählt sie aus
- Klick auf eine Realität: Details, Physik und Verlauf. Klick auf ein Selbst in der Ferne (oder die Mitte): sein Übungsstand
- Klick ins Leere: zurück zur Übersicht
- In „Diese Realität“ verschiebst du das **Mindset** mit dem Regler und siehst, wie sich die Ereignisse verändern
- Im Feld eines Selbst: Knopf **Mit diesem Selbst interagieren**
- Knöpfe unten rechts: Geschwindigkeit (Pause, Reset auf 1× und ein stufenloser Regler mit − / + an beiden Seiten), Neue Realität, Meine Realität, Übersicht, Der Beweis, Schrift −/+, Hilfe
- Bei hoher Windows-Anzeigeskalierung (z. B. 150 %) passt sich die Größe beim Start automatisch an, die Schrift startet zwei Stufen größer
- Die Schrift wird für jede Größe pixelgenau mit FreeType und Hinting erzeugt, damit sie scharf bleibt

Tastenkürzel gibt es zusätzlich: 0 oder Leertaste (Pause), 1 bis 4 (Tempo), N, D, S, B, H, + / - und Pfeil hoch/runter.
