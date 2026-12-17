# MindSim 3D

**English** · [Deutsch](README.de.md)

**A 3D simulation of a theory of life: one mind, many realities, and the minds in the distance.**

> The interface is English by default. The button **Deutsch** at the bottom right switches all on-screen text (interface, log, help, theses) to German, **English** switches back. Code, identifiers, file names, comments and documentation are in English. Where this documentation quotes on-screen text, it is quoted in German.

![Overview: the mind in the middle, orbited by realities](docs/images/overview.png)

## What is it about?

MindSim makes the theses of the theory of life visible and tangible:

- At the start **the mind** (*der Geist*) appears slowly like a supernova. Then the **realities** (*Realitäten*) begin one by one until about ten orbit it, each with its own physics (gravity, speed of light, elasticity) and its own subjective time.
- Every reality lives a **life path** from baby to the evening of life: bright, dark, turning or completely alien. Alien realities are entirely cryptic: their names, activities and events appear only in glyphs no language can read. The **mindset** colors what happens.
- Realities **sleep** and rest while doing so, they **report their result** back when they end, and sometimes one aborts: a **blue screen**.
- From far away the **minds in the distance** (*Geister in der Ferne*) arrive one by one, bright balls of light. **The minds play** (*Die Geister spielen*) interacting with each other and become more accurate over time.
- **The theses** (*Die Thesen*) can be shown one at a time in full screen, with quantum effects; **the proof** (*Der Beweis*) shows only shapes, no words.
- Around everything, a bluish glow undulates at the edge of the screen.

![The theses in full screen](docs/images/theses.png)

The complete mapping from thesis to scene and all usage notes are in [`Gui/README.md`](Gui/README.md) ([Deutsch](Gui/README.de.md)).

## Usage

Everything works with the **mouse**: drag to rotate, mouse wheel to zoom, click a reality or a mind for details, hover over a reality for a short card, buttons at the bottom right for speed, new reality, overview, proof, theses, language, font size and help. Keyboard shortcuts exist as well, but you do not need them.

Press **I** or click **Hide UI** to see the scene without panels or labels. Press **I** again or move the pointer to the top right and click **Show UI**. The desktop app also accepts **Tab**. In a narrow browser window, use **Realities** to open the list.

## License

Copyright (C) 2026 Tobias (Zytrel). MindSim is free software: you can redistribute it and/or modify it under the terms of the GNU General Public License as published by the Free Software Foundation, either version 3 of the License, or (at your option) any later version. It is distributed without any warranty. See [`LICENSE`](LICENSE) for the full text.

## Web version

`web/MindSim.html` is the same simulation as a single file for the browser: just double-click it, no server and no internet needed. The sources are in `web/js`; `node web/bundle.mjs` (needs `npm i esbuild`) rebuilds the single file.
