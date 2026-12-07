# MindSim 3D

**English** · [Deutsch](README.de.md)

**A walkable 3D simulation of a theory of life: one Self, many realities, and the Selves in the distance.**

> The application itself is in German: all on-screen text (interface, log, help) is deliberately German, because the terms of the theory (*Realitäten*, *Selbste in der Ferne*, *interagieren*, …) are fixed that way. Code, identifiers, file names, comments and documentation are in English. Where this documentation quotes on-screen text, it is quoted in German.

![Overview: the Self in the middle, orbited by realities](docs/images/overview.png)

## What is it about?

MindSim makes the theses of the theory of life visible and tangible:

- In the middle glows **the Self** (*das Selbst*). Many **realities** (*Realitäten*) orbit it, each with its own physics (gravity, speed of light, elasticity) and its own subjective time.
- Every reality lives a **life path** from baby to the evening of life: bright, dark, turning or completely alien. The **mindset** colors what happens.
- Realities **sleep** and rest while doing so, they **report their result** back when they end, and sometimes one aborts: a **blue screen**.
- In the distance float the **Selves in the distance** (*Selbste in der Ferne*), bright balls of light. **The Selves practise** (*Die Selbste üben*) interacting with each other and become more accurate over time.
- If you like, look at **the proof** (*Der Beweis*): only shapes, no words.

![A sleeping reality, life paths and feedback](docs/images/sleep-and-life-paths.png)

The complete mapping from thesis to scene and all usage notes are in [`Gui/README.md`](Gui/README.md) ([Deutsch](Gui/README.de.md)).

## Usage

Everything works with the **mouse**: drag to rotate, mouse wheel to zoom, click a reality or a Self for details, buttons at the bottom right for speed, new reality, overview, proof, font size and help. Keyboard shortcuts exist as well, but you do not need them.

## Building

```
cd Gui && dotnet run   (run from source, any platform)
cd Gui && dotnet publish -p:PublishProfile=Windows-x64   (builds Release\MindSim3D.exe)
```

In Visual Studio: open `MindSim.sln`, right-click the project > Publish > profile "Windows-x64" (same settings as the command above).

The installer script is `Installer/MindSim3D.nsi` (NSIS). It expects `Release\MindSim3D.exe`.

For preview images: `dotnet run -- --screenshot name.png <seconds> [feedback|sleep|farewell|alien|dark|evening|bluescreen|help|proof]`. The environment variable `MINDSIM_SCALE` overrides the interface scale.
