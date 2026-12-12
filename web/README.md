# MindSim 3D, web version

**English** · [Deutsch](README.de.md)

The same simulation as the Windows version, rebuilt for the browser with [Three.js](https://threejs.org/) (included in `vendor/`, no installation, no network needed). Rules, life paths, texts, interface and look follow the desktop app in [`../Gui`](../Gui); when one changes, the other changes too.

**Online:** https://zytrel.github.io/MindSim/

## Run it locally

The files are loaded as modules, so open them through a small web server instead of double-clicking `index.html`:

```
cd web
python -m http.server 8000      # then open http://localhost:8000
```

## Controls

Mouse only: drag = rotate, wheel = zoom, click = pick a reality or a mind, buttons at the bottom right for everything else. On a touch screen: drag to rotate, two fingers to zoom, the ☰ button hides the panels. Keyboard shortcuts work as in the desktop app: 0-4, space, N, D, S, B, T, L, H, +/−, arrow up/down.

Address parameters for trying things out: `?de` (German), `?skip` (skip the supernova), `?warmup=60` (compute 60 seconds ahead), `?abort` (blue screens much more often).

## Files

`js/model.js` the rules · `js/lifepaths.js`, `js/data.js` life paths and events (data.js is generated from `Gui/LifePaths.cs`) · `js/scene.js` the 3D view · `js/overlay.js` names, blue screen, glow at the edge · `js/ui.js` panels · `js/thesesview.js` the theses and the proof · `js/main.js` loop and input.
