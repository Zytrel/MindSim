# MindSim 3D, Web-Version

[English](README.md) · **Deutsch**

Dieselbe Simulation wie die Windows-Version, für den Browser nachgebaut mit [Three.js](https://threejs.org/) (liegt in `vendor/`, keine Installation, kein Netz nötig). Regeln, Lebenspfade, Texte, Oberfläche und Aussehen folgen der Desktop-App in [`../Gui`](../Gui); ändert sich das eine, ändert sich das andere mit.

**Online:** https://zytrel.github.io/MindSim/

## Lokal starten

Die Dateien werden als Module geladen, deshalb über einen kleinen Webserver öffnen statt `index.html` doppelzuklicken:

```
cd web
python -m http.server 8000      # dann http://localhost:8000 öffnen
```

## Bedienung

Nur mit der Maus: ziehen = drehen, Mausrad = zoomen, Klick = Realität oder Geist auswählen, alles Weitere über die Knöpfe unten rechts. Am Touchscreen: ziehen zum Drehen, zwei Finger zum Zoomen, der Knopf ☰ blendet die Felder aus. Tastenkürzel wie in der Desktop-App: 0-4, Leertaste, N, D, S, B, T, L, H, +/−, Pfeil hoch/runter.

Adress-Parameter zum Ausprobieren: `?de` (Deutsch), `?skip` (Supernova überspringen), `?warmup=60` (60 Sekunden vorausrechnen), `?abort` (viel mehr Bluescreens).
