# MindSim 3D

**Eine begehbare 3D-Simulation einer Lebenstheorie: ein Selbst, viele Realitäten, und die Selbste in der Ferne.**

![Übersicht: das Selbst in der Mitte, umkreist von Realitäten](docs/bilder/uebersicht.png)

## Worum geht es?

MindSim macht die Thesen der Lebenstheorie sichtbar und anfassbar:

- In der Mitte leuchtet **das Selbst**. Um es kreisen viele **Realitäten**, jede mit eigener Physik (Gravitation, Lichtgeschwindigkeit, Elastizität) und eigener subjektiver Zeit.
- Jede Realität lebt einen **Lebenspfad** vom Baby bis zum Lebensabend, hell, dunkel, wendend oder völlig fremdartig. Das **Mindset** färbt, was geschieht.
- Realitäten **schlafen** und ruhen dabei, sie **melden ihr Ergebnis** zurück, wenn sie enden, und manchmal bricht eine ab: ein **Bluescreen**.
- In der Ferne schweben die **Selbste in der Ferne**, helle Lichtbälle. **Die Selbste üben**, sich gegenseitig anzustupsen, und werden mit der Zeit treffsicherer.
- Wer will, schaut sich **Der Beweis** an: nur Formen, ohne Worte.

![Eine schlafende Realität, Lebenspfade und Rückmeldungen](docs/bilder/schlaf-und-lebenspfade.png)

Die vollständige Zuordnung von These zu Szene und alle Bedienhinweise stehen in [`Gui/README.md`](Gui/README.md).

## Bedienung

Alles geht mit der **Maus**: ziehen zum Drehen, Mausrad zum Zoomen, Klick auf eine Realität oder ein Selbst für Details, Knöpfe unten rechts für Geschwindigkeit, neue Realität, Übersicht, Beweis, Schriftgröße und Hilfe. Tastenkürzel gibt es zusätzlich, brauchst du aber nicht.

## Starten

| Weg | So geht's |
|---|---|
| Fertige Datei | Doppelklick auf `Release\MindSim3D.exe` (Windows, nichts weiter zu installieren) |
| Selbst bauen | Doppelklick auf `build.bat`, die fertige `.exe` landet in `Release\` |
| Visual Studio | `MindSim.sln` öffnen (VS 2022 oder neuer, „.NET-Desktopentwicklung“), mit F5 starten. Veröffentlichen: Rechtsklick auf das Projekt, Profil „Windows-x64“ (wie `build.bat`) |
| Direkt aus dem Quelltext | `cd Gui` und `dotnet run` (Windows, Linux, macOS) |

Zum Bauen wird das [.NET SDK](https://dotnet.microsoft.com/download) ab Version 8 gebraucht (`winget install --id Microsoft.DotNet.SDK.8 -e`). Der Ordner `Release` gehört nicht zum Repository und entsteht erst beim Bauen.

## Ordner

```
MindSim/
├── MindSim.sln   Visual-Studio-Solution
├── Gui/          Quelltext der 3D-Anwendung (Raylib-cs)
├── docs/bilder/  Screenshots für diese Seite
├── build.bat     baut Release\MindSim3D.exe
└── README.md
```

## Technik in einem Satz

C# mit .NET 8 und [Raylib-cs](https://github.com/ChrisDill/Raylib-cs); die Schrift wird für jede Größe pixelgenau erzeugt und bleibt auch bei hoher Windows-Skalierung scharf.
