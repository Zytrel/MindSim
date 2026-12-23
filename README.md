# MindSim 3D

**English** · [Deutsch](README.de.md)

**A 3D simulation of a theory of life: one mind, many realities, and the minds in the distance.**

> The interface is English by default. The button **Deutsch** at the bottom right switches all on-screen text (interface, log, help, theses) to German, **English** switches back. Code, identifiers, file names, comments and documentation are in English. Where this documentation quotes on-screen text, it is quoted in German.

![Overview: the mind in the middle, orbited by realities](docs/images/overview.png)

## What is it about?

MindSim makes the theses of the theory of life visible and tangible:

- At the start **the mind** (*der Geist*) appears slowly like a supernova. Then the **realities** (*Realitäten*) begin one by one until about ten orbit it, each with its own physics (gravity, speed of light, elasticity) and its own subjective time.
- Every reality lives a **life path** from baby to the evening of life: bright, dark, turning or completely alien. Alien realities are entirely cryptic: their names, activities and events appear only in glyphs no language can read. The **mindset** colors what happens. In your own reality the slider sets your basic attitude: what happens lets your mindset sway a little around it (the bar), and it finds its way back to where you set the knob.
- Realities **sleep** and rest while doing so. Shortly before falling asleep they send their feedback to the mind as a stream of light, and every point that arrives sounds a soft piano note. They **report their result** back when they end, and sometimes one aborts: a **blue screen**.
- From far away the **minds in the distance** (*Geister in der Ferne*) arrive one by one, bright balls of light whose own small realities grow out of them one by one. Every mind carries its own set in its own colours. For a while they drift loosely on crossing orbits, then they gather into a figure (a ring, two staggered rings, a spiral, a bar or an atom). **The minds play** (*Die Geister spielen*) interacting with each other; every mind begins unpractised, and only a hit counts as practice. The more a mind has practised, the more realities it carries and the more ordered they are: with full practice only the figures change. Each mind also has a favourite figure that returns more often as it practises, and after a particularly well-dosed hit the two minds sometimes answer each other with a short, quiet melody.
- Inside every reality you can see what is going on: a ring for its life so far, a warm glow for its insight, its surroundings, events rippling outwards.
- **The theses** (*Die Thesen*) can be shown one at a time in full screen, with quantum effects and a small moving picture for every thesis; **the proof** (*Der Beweis*) shows only shapes, no words.
- A quiet, slowly breathing sound follows the mood of the realities, and every thesis has its own motif. Everything is computed, there are no sound files. The sound bars next to the volume slider mute it.
- Around everything, a bluish glow undulates at the edge of the screen and a soft atmosphere surrounds the mind and the realities.

![The theses in full screen](docs/images/theses.png)

The complete mapping from thesis to scene and all usage notes are in [`Gui/README.md`](Gui/README.md) ([Deutsch](Gui/README.de.md)).

## Platforms and download

MindSim runs on two platforms, with the same content and controls (the only exception is the [local AI](#local-ai-windows-only) of the Windows version):

- **Windows:** the installer is attached to every [release](https://github.com/Zytrel/MindSim/releases), the current one is **1.1.0-Alpha1**.
- **Web (browser):** [`web/MindSim.html`](web/MindSim.html) is a single file that runs in any current browser on Windows, macOS, Linux, tablets and phones. Download it and open it with a double-click, no installation, server or internet needed (see [Web version](#web-version)).

## Usage

Everything works with the **mouse**: drag to rotate, mouse wheel to zoom, click a reality or a mind for details, hover over a reality for a short card, buttons at the bottom right for speed, your own reality, overview, proof, theses, language, font size and help. There are no keyboard controls. On phones and tablets in the web version, drag with one finger to rotate and pinch with two to zoom.

Click **Hide UI** to see the scene without panels or labels. While the panels are hidden, a faint bar appears at the top right when you move the mouse and fades out again after 3 seconds, together with the mouse pointer. Point at it and click **Show UI** to bring the panels back. In a narrow browser window, use **Realities** to open the list. A click on a reality in the list opens its info panel, a second click on the same reality, in the list or in the scene, closes it again. The same goes for the Mind and the minds in the distance.

The **camera icon** beside the volume slider starts a tour immediately. It visits several realities, now and then one of the minds in the distance, and travels past the Mind into infinity. Every round runs a little differently. With the panels hidden, the tour starts automatically after 14 seconds of inactivity. Move the pointer to the top right to reveal the tour controls. The panels stay as they are, and **Hide UI** does not stop the tour. Only your own hand on the scene ends it (a click or tap, dragging, zooming or pinching), or the camera button, or **Overview**, which takes the camera elsewhere. Pausing, choosing a reality in a panel, the theses and the proof leave it running; while the theses or the proof cover the scene it waits and then carries on. Use **Auto** to switch automatic tours on or off.

**Afterglow** opens the completed lives as stars around the Mind. In the Windows version every life stays: the latest ones circle innermost, earlier ones move out onto ever wider orbits, and the mouse wheel brings the sky nearer or moves it farther away, from a single star to the whole sky of hundreds or thousands of lives. Seen from near, the picture follows the selected star. The very first five lives are the childhood memories: they lie in a small cradle, farthest out. (The lives belong to the collection of the local AI, otherwise to this session.) The web version shows the last 40 completed lives and, with them, the five childhood memories, which stay for good there too. At first only the Mind and its rings are visible. Each completed life adds a star. Choose a star or use the arrow buttons, then drag along its timeline. Taller and brighter marks show stronger impressions. Gold marks the strongest memory, and a gold orbit marks your own lives. Teal arcs are quantum echoes that came true: they link a life that sent a premonition to the life that received it. The arc of the current moment lights up, a click on it follows it, and the network button at the top right switches between all connections and only those of the selected star (it remembers your choice). Some events grow into small stories across a life, told in up to four parts. Lilac arcs above the timeline link the parts: click an arc to jump to the other part, or use the lilac play button beside the controls to watch the whole story. The controls below the timeline jump to the first, last or strongest memory and play or pause the sequence. Use the separate control at the top right to pause the sky. The simulation rests until you return with the close button.

![Afterglow: the completed lives as stars around the Mind](docs/images/afterglow.png)

In waking realities, particles briefly form a picture in response to a strong impression. **Dreams** appear as constellations inside sleeping realities. Select a sleeping reality and zoom in to see the memory.

To see **Infinity**, zoom out past the overview or click **Overview** followed by **Infinity**. Click it again to switch between the two views. The outer lights are scenery. You can still interact with the nearby minds.

**The gift of the morning**: when MindSim has run for a long while with nobody at the mouse (over night, say, 30 minutes at least), the first movement brings a small card. In a few sentences the Mind tells what happened meanwhile: how many lives found their result, how many premonitions from other realities came true, and one small story from one of the lives, with its symbol. It only tells what really happened, nothing is scored, and a click anywhere puts it away. If too little happened, it stays away. In the Windows version with the local AI it also comes at the start of the app and tells what happened in the open collection since the last look back.

**The book of discoveries** (button **The book**): whatever happens for the first time becomes a star there, and the stars of one kind grow into a constellation: the first life that finds its result, the first story that goes on over several moments, the first quantum echo, the first premonition that comes true, the first interaction with a Mind in the distance, and every symbol of the dreams once a life has it as its strongest experience. Point at a star to see what it was: the line itself, the reality and its life path, the cycle and the day it happened. Nothing is counted towards a goal and nothing is scored, a dark life leaves its stars just like a light one, and the sky never shows how much may still be missing. A small light on the button and, now and then, a quiet chime tell that something new is in the book. A few rare things have a name of their own, the **quiet lights**. What they are is not told beforehand: when one of them comes together, the sky glows softly once and a quiet chord sounds, and in the book it stands alone, a star with rays that says what it was. The book stays between sessions: in the browser it is kept in the browser's storage, on Windows as `%LOCALAPPDATA%\MindSim\book.json`, and every collection of the local AI has a book of its own.

**The gallery of the Mind** is the second part of the book (button **The gallery** at its top). Every time a life leaves with a symbol as its strongest experience, the Mind draws that symbol once more, a little more surely than the time before: the first sheets are a few crooked lines, and over the generations the symbol finds its shape. Choose a symbol and its story plays once; move the mouse (or a finger) across the large sheet to go through the generations yourself, each with the life it came from. A click on the sheet, or the button **Favourite**, keeps the sheet that is shown as a favourite, and it stays even when the story of an often drawn symbol is thinned out. With the local AI the gallery also shows what the model drew by itself.

**Wishes to the Mind** are the third part of the book (button **The wishes**). You choose one of twelve small signs and give the Mind the wish it stands for: "I would like to see the sea", "I would like to create something", "I would like to find someone again", "I would like to understand the stars". The Mind carries one wish at a time, and its name says so while it does. From then on whatever fits the wish happens a little more often, in the events of the lives and in the paths they take, and nothing more: when, where and in which form the wish comes true stays open. It comes true when a life brings it home, that is when it returns to the Mind with a fitting experience as its strongest one, and that may well be a life in quite another reality than yours. Then the sky glows softly once, and the wish is kept in the book with the line it came true in, the life that brought it and how many lives it took. After that the next wish can be given. A wish can also be taken back. Nothing has to be wished for, and no wish is ever lost by waiting.

**Constellations from memories** are the fourth part of the book (button **The memories**), a second sky. A memory is what a life brings home: its strongest experience. Some of these memories find a place in this sky as a single star, and certain combinations belong together: a closeness lost, a letter without an answer and an unexpected reunion join into the constellation **Homecoming**. When the last memory of a constellation has come, its stars are joined and its name appears below them; before that nothing tells which memories belong together or what is still missing. The names are the same for everyone, the shape is not: every star lies where the life it came from puts it, so no two skies show the same figure. A star tells its memory under the mouse, with the line, the reality and the moment. Sad memories count like happy ones, some constellations are made of dark nights only. The first one forms after a few hours, the whole sky takes many days. Once formed, a constellation stays for good.

## Local AI (Windows only)

The Windows version can let a small language model on your own computer write additional events for the realities, on the fly. The button **Local AI** at the bottom right opens its window, and its sign shows what the AI is doing. In the web version the same button only says that the local AI belongs to the desktop version. Nothing is downloaded before you click **Download and switch on** there (about 3.1 GB for the default model), and nothing the model writes ever leaves the computer. Every line has to pass a set of filters before it appears, and the built-in catalogue always remains the base. Details are in [`Gui/README.md`](Gui/README.md#local-ai).

## License

Copyright (C) 2026 Tobias (Zytrel). MindSim is free software: you can redistribute it and/or modify it under the terms of the GNU General Public License as published by the Free Software Foundation, either version 3 of the License, or (at your option) any later version. It is distributed without any warranty. See [`LICENSE`](LICENSE) for the full text.

## Web version

`web/MindSim.html` is the same simulation as a single file for the browser: just double-click it, no server and no internet needed. The sources are in `web/js`; `node web/bundle.mjs` (needs `npm i esbuild`) rebuilds the single file.
