# MindSim

Zwei Varianten: die Konsolen-App hier im Ordner und die 3D-Version in `Gui` (siehe `Gui/README.md`).

## Selbst bauen

Doppelklick auf `build.bat`. Das Skript baut beide Versionen als eigenstaendige .exe nach `Release` (`MindSim3D.exe` und `MindSimKonsole.exe`). Voraussetzung ist das .NET SDK ab Version 8 (`winget install --id Microsoft.DotNet.SDK.8 -e`).

## Konsolen-Version

Ein kleines, verspieltes C#-Spielzeugmodell zu den Thesen: Ein übergeordnetes **Selbst** lässt mehrere **Realitäten** laufen.

| These | Im Modell |
|---|---|
| Das eigentliche Ich steht über allem | Klasse `Selbst` startet Realitäten und sammelt Ergebnisse |
| Viele parallele Realitäten mit anderen Parametern | Jede Realität bekommt eine eigene, feste `Physik` (Rauschen, Mindset-Kopplung, Ereignisdichte, Lebensdauer) |
| Keine globale Zeit | Das Selbst besucht Realitäten in zufälliger Reihenfolge; jede zählt nur ihre subjektive Zeit |
| Schlaf pausiert die Realität | Im Schlaf vergeht keine subjektive Zeit, das Selbst schaut nur vorbei |
| Mindset beeinflusst Zufallsereignisse | Die Chance auf ein gutes Ereignis ist `0.5 + Mindset * Kopplung` plus Rauschen |
| Kommunikation zwischen Realitäten | Seltene "Echos" (z. B. "Ich brauche eine Säge") werden zur Vorahnung und dämpfen ein späteres schlechtes Ereignis |
| Tod = Realität hat ihr Ergebnis gefunden | Nach der Lebensdauer meldet die Realität Erkenntnis, Mindset und prägendste Erfahrung zurück |

## Starten

Voraussetzung: .NET SDK 8 oder neuer.

```
dotnet run                 # 4 Realitäten, zufälliger Seed
dotnet run -- 6 42         # 6 Realitäten, Seed 42 (wiederholbar)
dotnet run -- 3 7 -v       # ausführlich: jedes Ereignis und jedes Einschlafen
```

`beispielausgabe.txt` zeigt einen Lauf mit `dotnet run -- 4 42`.
