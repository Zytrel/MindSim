# MindSim 3D

[English](README.md) · **Deutsch**

**Eine begehbare 3D-Simulation einer Lebenstheorie: ein Selbst, viele Realitäten, und die Selbste in der Ferne.**

![Übersicht: das Selbst in der Mitte, umkreist von Realitäten](docs/images/overview.png)

## Worum geht es?

MindSim macht die Thesen der Lebenstheorie sichtbar und anfassbar:

- In der Mitte leuchtet **das Selbst**. Um es kreisen viele **Realitäten**, jede mit eigener Physik (Gravitation, Lichtgeschwindigkeit, Elastizität) und eigener subjektiver Zeit.
- Jede Realität lebt einen **Lebenspfad** vom Baby bis zum Lebensabend, hell, dunkel, wendend oder völlig fremdartig. Das **Mindset** färbt, was geschieht.
- Realitäten **schlafen** und ruhen dabei, sie **melden ihr Ergebnis** zurück, wenn sie enden, und manchmal bricht eine ab: ein **Bluescreen**.
- In der Ferne schweben die **Selbste in der Ferne**, helle Lichtbälle. **Die Selbste üben**, miteinander zu interagieren, und werden mit der Zeit treffsicherer.
- Wer will, schaut sich **Der Beweis** an: nur Formen, ohne Worte.

![Eine schlafende Realität, Lebenspfade und Rückmeldungen](docs/images/sleep-and-life-paths.png)

Die vollständige Zuordnung von These zu Szene und alle Bedienhinweise stehen in [`Gui/README.de.md`](Gui/README.de.md).

## Bedienung

Alles geht mit der **Maus**: ziehen zum Drehen, Mausrad zum Zoomen, Klick auf eine Realität oder ein Selbst für Details, Knöpfe unten rechts für Geschwindigkeit, neue Realität, Übersicht, Beweis, Schriftgröße und Hilfe. Tastenkürzel gibt es zusätzlich, brauchst du aber nicht.

## Bauen

```
cd Gui && dotnet run   (aus dem Quelltext starten, jede Plattform)
cd Gui && dotnet publish -p:PublishProfile=Windows-x64   (baut Release\MindSim3D.exe)
```

In Visual Studio: `MindSim.sln` öffnen, Rechtsklick auf das Projekt > Veröffentlichen > Profil „Windows-x64“ (gleiche Einstellungen wie der Befehl oben).

Das Installer-Skript ist `Installer/MindSim3D.nsi` (NSIS). Es erwartet `Release\MindSim3D.exe`.

Für Vorschaubilder: `dotnet run -- --screenshot name.png <Sekunden> [feedback|sleep|farewell|alien|dark|evening|bluescreen|help|proof]`. Die Umgebungsvariable `MINDSIM_SCALE` überschreibt die Skalierung der Oberfläche.

Hinweis: Die Programmoberfläche ist bewusst deutsch. Code, Dateinamen, Kommentare und die englischen READMEs sind englisch.
