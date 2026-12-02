# MindSim 3D

Die Thesen als begehbare 3D-Szene. Gebaut mit [Raylib-cs](https://github.com/ChrisDill/Raylib-cs), läuft unter Windows, Linux und macOS.

```
cd Gui
dotnet run
```

Beim ersten Start lädt `dotnet` das Paket Raylib-cs von NuGet.

## Was du siehst

| These | In der Szene |
|---|---|
| Meine Realität ist eine Simulation meines eigentlichen Ichs | Die leuchtende Kugel in der Mitte ist **das Selbst**. Jede Instanz hängt an einem Lebensfaden, über den Lichtpulse laufen, sobald das Selbst sie einen Schritt weiterrechnet |
| Viele Instanzen, parallel, vielleicht unendlich viele | Blasen kreisen um das Selbst. Ist eine fertig, startet das Selbst neue. Mit **N** startest du selbst weitere |
| Feste Physik je Instanz, andere Instanzen mit anderen Parametern | Die Teilchen in jeder Blase folgen ihrer eigenen Gravitation, Lichtgeschwindigkeit und Elastizität. Die Werte ändern sich nie. „Diese Instanz“ hat unsere Werte (g = 9,81, c = 1) |
| Es gibt keine Zeit, Zeit wird nur subjektiv erlebt | Es gibt keine globale Uhr. Jede Blase bewegt sich auf ihrer Bahn nur mit ihrer eigenen subjektiven Zeit weiter, und das Selbst verteilt die Rechenschritte in wechselndem Rhythmus |
| Schlaf pausiert die Instanz | Eine schlafende Blase dimmt langsam ab, ihre Teilchen frieren ein, und sie bleibt auf ihrer Bahn stehen |
| Mindset hängt mit dem zusammen, was passiert | Die Hülle leuchtet golden (gutes Mindset) bis rot (schlechtes). Die Chance auf ein gutes Ereignis ist 0,5 + Mindset × Kopplung, dazu kommt Rauschen. Goldene Funken stehen für gute Ereignisse, rote für schlechte |
| Lichtsteuerung springt in den Nachtmodus, wenn man zu lange festhängt | Häufen sich schlechte Ereignisse, steigt der Wert „Festhängen“. Ist er voll, wird die Blase schlagartig dunkel statt langsam |
| Instanzen kommunizieren eventuell über Quantenprozesse | Türkise Wellen zwischen zwei Blasen bringen einen kreisenden Gedanken, etwa „Ich brauche eine Säge“, der sich später bewahrheitet (Fahrrad mit fremdem Schloss) |
| Tod = die Instanz hat ihr Ergebnis gefunden | Die Blase zieht sich zusammen, eine Lichtkugel wandert zum Selbst, und das Ergebnis erscheint links in der Liste |
| Es gibt nicht nur einen Gott, sondern viele. Es gibt nicht nur mich, sondern noch viele andere, sie erschienen als helle Lichtbälle | In der Ferne schweben helle Lichtbälle, jeder mit eigenen kleinen Instanzen. Dein Selbst in der Mitte ist selbst einer davon |
| Wir konnten uns gegenseitig anstupsen, aber wir üben noch und finden gerade heraus, wie das alles funktioniert | Immer wieder fliegt ein Stupser als Lichtfaden von einem Lichtball zum anderen. Ungeübte treffen oft daneben oder dosieren die Kraft falsch (zu zart, zu fest). Wer getroffen wird, wackelt und leuchtet kurz auf. Jeder Versuch ist Übung, deshalb werden alle mit der Zeit treffsicherer. Klick auf einen Lichtball zeigt seinen Übungsstand, mit **S** stupst dein Selbst mit |
| Der Beweis lässt sich nicht in Worten beschreiben | Taste **B** zeigt ihn, nur als Formen, ohne Worte |

Suizid ist bewusst nicht Teil der Simulation.

## Steuerung

- Maus ziehen: Kamera drehen, Mausrad: zoomen (weit herauszoomen, um die Lichtbälle zu sehen)
- Klick auf eine Blase: Details, Physik und Verlauf dieser Instanz
- Klick auf einen Lichtball (oder die Mitte): Übungsstand beim Anstupsen
- **S**: dein Selbst stupst den gewählten Lichtball an (sonst einen zufälligen)
- **D**: „Diese Instanz“ wählen, also die, die du gerade erlebst
- **Pfeil hoch/runter**: Mindset dieser Instanz verändern und zusehen, wie sich die Ereignisse verschieben
- **0 bis 4**: Rechenleistung des Selbst (0 hält alles an)
- **N**: weitere Instanz starten, **B**: der Beweis, **H**: Hilfe ein/aus
