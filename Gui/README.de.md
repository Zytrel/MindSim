# MindSim 3D

[English](README.md) · **Deutsch**

Die Thesen als 3D-Szene. Gebaut mit [Raylib-cs](https://github.com/ChrisDill/Raylib-cs), läuft unter Windows, Linux und macOS.

Quelldateien: `Program.cs` (Ansicht, Eingabe, Zeichnen), `Intro.cs` (die Supernova am Anfang und die Ankunft der Geister), `Theses.cs` (die Thesen im Vollbild), `EdgeGlow.cs` (das Wabern am Rand), `Model.cs` (das Simulationsmodell), `LifePaths.cs` (Lebenspfade und ihre Ereignisse), `Language.cs` (Deutsch/Englisch und die Schrift der fremdartigen Realitäten), `Typography.cs` (scharfe Schrift mit FreeType).

Die Oberfläche startet auf Englisch, der Knopf **Deutsch** schaltet alles auf Deutsch um (und **English** wieder zurück). Die Knopfnamen unten sind die der deutschen Oberfläche.

## Was du siehst

| These | In der Szene |
|---|---|
| Meine Realität ist eine Simulation meines eigentlichen Ichs | Die leuchtende Kugel in der Mitte ist **der Geist**. Beim Start entsteht er langsam wie eine Supernova: Aus dem Dunkel zittert ein Lichtpunkt, dann folgt ein Lichtblitz mit einer Hülle aus Licht und glühendem Staub, ein Nebel bleibt zurück, und der Geist verdichtet sich zu voller Größe (ein Klick überspringt das). Jede Realität hängt an einem Lebensfaden, über den Lichtpulse laufen, sobald der Geist sie einen Schritt weiterrechnet |
| Viele Realitäten, parallel, vielleicht unendlich viele | Blasen kreisen um den Geist. Nach der Supernova beginnt zuerst „Diese Realität“, dann entsteht alle paar Sekunden eine weitere, bis sich ein **Gleichgewicht von etwa 10 Realitäten** eingestellt hat. Endet eine, folgt nach einer Weile eine neue; über dem Gleichgewicht kommt nur selten eine dazu. Schneller oder langsamer gestellt, geht das entsprechend schneller oder langsamer. Mit **Neue Realität** startest du weitere |
| Feste Physik je Realität, andere Realitäten mit anderen Parametern | Die Teilchen in jeder Blase folgen ihrer eigenen Gravitation, Lichtgeschwindigkeit und Elastizität. Die Werte ändern sich nie. „Diese Realität“ zeigt unsere echten Naturkonstanten (Lichtgeschwindigkeit, Gravitationskonstante, Planck-Konstante, Feinstrukturkonstante) |
| Es gibt keine Zeit, Zeit wird nur subjektiv erlebt | Es gibt keine globale Uhr. Jede Blase bewegt sich auf ihrer Bahn nur mit ihrer eigenen subjektiven Zeit weiter, und der Geist verteilt die Rechenschritte in wechselndem Rhythmus |
| Schlaf pausiert die Realität | Bevor eine Realität einschläft, schickt sie dem Geist einen kurzen, sanften **Rückmeldungsstrom**: Lichtpunkte in ihrer Farbe fließen am Lebensfaden entlang zum Geist und melden, was sie seit dem letzten Schlaf erlebt hat. Dann schläft sie und **ruht**: Sie bleibt auf ihrer Bahn stehen und wechselwirkt mit nichts mehr (keine Ereignisse, keine Quantenechos, das Mindset ruht). Ihre Hülle schimmert nachtblau und hebt und senkt sich mit ruhigem Atem, die Teilchen legen sich am Boden der Blase nieder, und kleine „z“ steigen auf |
| Mindset hängt mit dem zusammen, was passiert | Die Hülle leuchtet golden (gutes Mindset) bis rot (schlechtes). Die Chance auf ein gutes Ereignis ist 0,5 + Mindset × Kopplung, dazu kommt Rauschen. Goldene Funken stehen für gute Ereignisse, rote für schlechte |
| Lichtsteuerung springt in den Nachtmodus, wenn man zu lange festhängt | Häufen sich schlechte Ereignisse, steigt der Wert „Festhängen“. Ist er voll, wird die Blase schlagartig dunkel statt langsam |
| Realitäten kommunizieren eventuell über Quantenprozesse | Türkise Wellen zwischen zwei Blasen bringen einen kreisenden Gedanken, etwa „Ich brauche eine Säge“, der sich später bewahrheitet (Fahrrad mit fremdem Schloss) |
| Tod = die Realität hat ihr Ergebnis gefunden | Die Blase leuchtet auf und zieht sich zusammen, ihre Teilchen wirbeln zur Mitte, dann verpufft sie in Funken und eine Lichtkugel wandert zum Geist. Links zählt „Abgeschlossene Realitäten“ mit. Endet „Diese Realität“ (80 bis 100 Zyklen), beginnt eine neue, und dein Mindset nimmst du mit |
| Suizid ist ein Bluescreen, die Realität ist dann wertlos | Selten (etwa jede zwanzigste Realität, nie „Diese Realität“) bricht eine Realität ab, bevor sie ihr Ergebnis gefunden hat. Sie friert ein, wird blau, zeigt „:(“ mit Störstreifen und geht aus wie ein alter Röhrenbildschirm. Ihr Lebensfaden reißt, es wandert kein Licht zum Geist, es gibt **kein Ergebnis und keine Rückmeldung**. Im Protokoll steht neutral „Suizid“, links zählt „Suizide (Bluescreen)“ mit |
| Jede Realität lebt einen Lebenspfad | Jede Realität zieht einen Lebenspfad, der sich in **Stufen** entwickelt: Baby, Kindheit, Jugend, Erwachsenenalter und Lebensabend. Der Lebensabend passt zum Pfad und wird aus mehreren Möglichkeiten ausgelost: Rente, auf der Straße, im Gefängnis, im Exil, im Kloster, auf Tournee und vieles mehr. Bei jedem Übergang steht im Protokoll, was jetzt passiert, und das Mindset färbt sich neu. Etwa 35 % der Pfade sind hell (Musikerin, Tischler, Landarzt …), 40 % dunkel (vom Obdachlosen über Taschendiebin, Spielerin und Erpresser bis zum Mörder), 15 % drehen sich unterwegs (vom Häftling zum Sozialarbeiter, gefallener Bankier …) und etwa 10 % sind völlig fremdartig. Bei ihnen ist **alles kryptisch**: Name des Pfads, Phasen, Tätigkeiten, Ereignisse, Zustand und Verlauf erscheinen nur in fremden Schriftzeichen, denn für das, was dort geschieht, hat unsere Sprache keine Wörter. Dasselbe Wort ergibt immer dieselben Zeichen, so sehen wiederkehrende Ereignisse gleich aus. Auch die Ereignisse passen zur Lebensphase und zum Umfeld: Wer auf der Straße lebt, erlebt Straßenleben (bei ihm klopft niemand an die Tür), im Gefängnis gibt es Hofgang und Besuchszeit, bei Sucht Rückfälle und klare Morgen, im Kloster oder Exil stille Tage. „Diese Realität“ hat keinen vorgezeichneten Pfad und keine Phasen |
| Es gibt nicht nur mich, sondern noch viele andere, sie erschienen als helle Lichtbälle | In der Ferne schwirren langsam helle Lichtbälle umher, die **Geister in der Ferne**, jedes mit eigenen kleinen Realitäten. Nach der Supernova kommen sie eines nach dem anderen langsam aus der Ferne herangeflogen, mit einer Lichtspur, und erst wenn sie angekommen sind, üben sie mit. Dein Geist in der Mitte ist einer davon |
| Wir konnten miteinander interagieren, aber wir üben noch und finden gerade heraus, wie das alles funktioniert | Oben steht „Die Geister spielen“: Immer wieder fliegt eine Interaktion als Lichtfaden von einem Geist zum anderen. Ungeübte treffen oft daneben oder dosieren die Kraft falsch (zu zart, zu fest). Wer getroffen wird, wackelt und leuchtet kurz auf. Jeder Versuch ist Übung, deshalb werden alle mit der Zeit treffsicherer. Klick auf einen Geist zeigt seinen Übungsstand, mit dem Knopf **Mit diesem Geist interagieren** übst du mit |
| Der Beweis lässt sich nicht in Worten beschreiben | Der Knopf **Der Beweis** zeigt ihn, nur als Formen, ohne Worte |
| Die Thesen | Der Knopf **Die Thesen** zeigt die Thesen der Lebenstheorie einzeln im Vollbild. Dahinter laufen Quanteneffekte: ein Feld interferierender Wellen wie hinter einem Doppelspalt, verschränkte Teilchenpaare, deren Spins immer gemeinsam umklappen, und eine Orbitalwolke um die Nummer. Jeder Buchstabe schwebt zuerst an mehreren Orten zugleich (Überlagerung) und fällt dann an seinen Platz. Mit **‹ Zurück**, **Weiter ›** oder den Punkten blätterst du, sonst geht es nach einer Weile automatisch weiter |
| Der Raum um alles | Am Bildschirmrand wabert ein bläulicher, weltraumartiger Schimmer, der an- und abschwillt, zwischen Tiefblau, Violett und Türkis wechselt, und durch den feiner Staub glitzert |

## Steuerung

Alles geht mit der Maus:

- Mit gedrückter Maustaste ziehen: Ansicht drehen. Mausrad: zoomen
- Links unten stehen alle **laufenden Realitäten** mit Lebenspfad, Phase und Zustand (wach, schläft, Nachtmodus), dazu Zyklus und das letzte Ereignis. Passen nicht alle hin, scrollst du mit dem Mausrad oder der Leiste an der Seite. Klick auf eine Zeile wählt sie aus
- Fährst du mit der Maus über eine Realität (in der Liste oder in der Szene), zeigt eine Karte alles auf einen Blick: Pfad, aktuelle Phase und Tätigkeit, Zustand, Zyklus, Mindset, gute und schlechte Ereignisse, Erkenntnis und die letzten Ereignisse
- Klick auf eine Realität: Details, Physik und Verlauf. Klick auf einen Geist in der Ferne (oder den Geist in der Mitte): sein Übungsstand
- Klick ins Leere: zurück zur Übersicht
- In „Diese Realität“ verschiebst du das **Mindset** mit dem Regler und siehst, wie sich die Ereignisse verändern
- Im Feld eines Geistes: Knopf **Mit diesem Geist interagieren**
- Knöpfe unten rechts: Geschwindigkeit (Pause, Normal für 1× und ein stufenloser Regler mit − / + an beiden Seiten), Neue Realität, Meine Realität, Übersicht, Der Beweis, Schrift −/+, Hilfe, Die Thesen und English/Deutsch für die Sprache
- Bei hoher Windows-Anzeigeskalierung (z. B. 150 %) passt sich die Größe beim Start automatisch an, die Schrift startet zwei Stufen größer
- Die Schrift wird für jede Größe pixelgenau mit FreeType und Hinting erzeugt, damit sie scharf bleibt

Tastenkürzel gibt es zusätzlich: 0 oder Leertaste (Pause), 1 bis 4 (Tempo), N, D, S, B, T (Thesen), L (Sprache), H, + / - und Pfeil hoch/runter.
