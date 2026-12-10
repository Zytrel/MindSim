# MindSim 3D

**English** · [Deutsch](README.de.md)

The theses as a 3D scene. Built with [Raylib-cs](https://github.com/ChrisDill/Raylib-cs), runs on Windows, Linux and macOS.

Source files: `Program.cs` (view, input, drawing), `Intro.cs` (the supernova at the start and the arrival of the minds), `Theses.cs` (the theses in full screen), `EdgeGlow.cs` (the glow at the edge), `Model.cs` (the simulation model), `LifePaths.cs` (life paths and their events), `Language.cs` (German/English and the script of the alien realities), `Typography.cs` (sharp text with FreeType).

The on-screen text is English by default; the button **Deutsch** switches everything to German (and **English** back). Quoted German text below is what you see in the German interface. In German, the mind in the middle is called *der Geist*.

## What you see

| Thesis | In the scene |
|---|---|
| My reality is a simulation of my own mind | The glowing sphere in the middle is **the mind** (*der Geist*). At the start it appears slowly like a supernova: a trembling point of light in the dark, then a flash with a shell of light and glowing dust, a nebula remains, and the mind condenses to its full size (a click skips this). Every reality hangs on a life thread along which light pulses run whenever the mind computes it one step further |
| Many realities, in parallel, perhaps infinitely many | Bubbles orbit the mind. After the supernova "Diese Realität" begins first, then another one appears every few seconds until an **equilibrium of about 10 realities** is reached. When one ends, a new one follows after a while; above the equilibrium a new one only rarely appears. At a faster or slower setting this happens correspondingly faster or slower. With **Neue Realität** you start more yourself |
| Fixed physics per reality, other realities with other parameters | The particles in every bubble follow their own gravity, speed of light and elasticity. The values never change. "Diese Realität" shows our real constants of nature (speed of light, gravitational constant, Planck constant, fine-structure constant) |
| There is no time, time is only experienced subjectively | There is no global clock. Every bubble only advances on its orbit with its own subjective time, and the mind hands out the computation steps in a varying rhythm |
| Sleep pauses the reality | Before a reality falls asleep, it sends the mind a short, gentle **feedback stream**: light points in its color flow along the life thread to the mind and report what it has experienced since its last sleep. Then it sleeps and **rests**: it stands still on its orbit and interacts with nothing (no events, no quantum echoes, the mindset rests). Its shell shimmers night-blue and rises and falls with calm breath, the particles lie down at the bottom of the bubble, and small "z" rise |
| The mindset is connected to what happens | The shell glows golden (good mindset) to red (bad mindset). The chance of a good event is 0.5 + mindset × coupling, plus noise. Golden sparks stand for good events, red ones for bad |
| Light control jumps into night mode when you cling for too long | If bad events pile up, the "fixation" value rises. Once it is full, the bubble goes dark abruptly instead of slowly |
| Realities possibly communicate via quantum processes | Turquoise waves between two bubbles carry a circling thought, e.g. "Ich brauche eine Säge" (I need a saw), which later comes true (bike with a stranger's lock) |
| Death = the reality has found its result | The bubble lights up and contracts, its particles swirl to the center, then it dissolves into sparks and a ball of light travels to the mind. On the left, "Abgeschlossene Realitäten" counts along. When "Diese Realität" ends (80 to 100 cycles), a new one begins, and you take your mindset with you |
| Suicide is a blue screen, the reality is then worthless | Rarely (about every twentieth reality, never "Diese Realität") a reality aborts before it has found its result. It freezes, turns blue, shows ":(" with interference stripes and goes off like an old tube screen. Its life thread tears, no light travels to the mind, there is **no result and no feedback**. The log neutrally says "Suizid", and on the left "Suizide (Bluescreen)" counts along |
| Every reality lives a life path | Every reality draws a life path that develops in **stages**: baby, childhood, youth, adulthood and the evening of life. The evening of life fits the path and is drawn from several possibilities: retirement, on the street, in prison, in exile, in a monastery, on tour and much more. At every transition the log says what happens now, and the mindset is recolored. About 35 % of the paths are bright (musician, carpenter, country doctor …), 40 % dark (from the homeless person via pickpocket, gambler and blackmailer to the murderer), 15 % turn along the way (from convict to social worker, fallen banker …) and about 10 % are completely alien. For them **everything is cryptic**: the name of the path, phases, activities, events, state and history only appear in alien glyphs, because our language has no words for what happens there. The same word always gives the same glyphs, so recurring events look alike. The events also fit the life phase and setting: whoever lives on the street experiences street life (nobody knocks on their door), in prison there is yard time and visiting hours, with addiction relapses and clear mornings, in a monastery or exile quiet days. "Diese Realität" has no predetermined path and no phases |
| There is not just one mind, but many. There is not only me, but many others, they appeared as bright balls of light | In the distance bright balls of light buzz around slowly, the **minds in the distance**, each with its own small realities. After the supernova they fly in slowly from far away one after another, with a trail of light, and only once they have arrived do they practise along. Your mind in the middle is one of them |
| We could interact with each other, but we are still practising and finding out how it all works | At the top it says "Die Geister spielen": again and again an interaction flies as a light thread from one mind to another. The unpractised often miss or dose the force wrongly (too gentle, too hard). Whoever is hit wobbles and lights up briefly. Every attempt is practice, so everyone becomes more accurate over time. A click on a mind shows its practice level, with the button **Mit diesem Geist interagieren** you practise along |
| The proof cannot be described in words | The button **Der Beweis** shows it, only as shapes, without words |
| The theses themselves | The button **Die Thesen** shows the theses of the theory of life one at a time in full screen. Behind them quantum effects play: a field of interfering waves as behind a double slit, entangled particle pairs whose spins always flip together, and an orbital cloud around the number. Every letter first hovers in several places at once (superposition) and then falls into place. Leaf through with **‹ Zurück**, **Weiter ›** or the dots, otherwise it moves on by itself after a while |
| The space around everything | At the edge of the screen a bluish, space-like shimmer undulates, swelling and ebbing, shifting between deep blue, violet and turquoise, with fine dust glittering through it |

## Controls

Everything works with the mouse:

- Drag with the mouse button held: rotate the view. Mouse wheel: zoom
- At the bottom left are all **running realities** with life path, phase and state (awake, sleeping, night mode), plus cycle and latest event. If they do not all fit, scroll with the mouse wheel or the bar at the side. A click on a line selects it
- Hovering over a reality (in the list or in the scene) shows a card with everything at a glance: path, current phase and activity, state, cycle, mindset, good and bad events, insight and the latest events
- Click a reality: details, physics and history. Click a mind in the distance (or the middle): its practice level
- Click into the void: back to the overview
- In "Diese Realität" you move the **mindset** with the slider and watch how the events change
- In the panel of a mind: button **Mit diesem Geist interagieren**
- Buttons at the bottom right: speed (pause, Normal for 1× and a continuous slider with − / + on both sides), new reality, my reality, overview, the proof, font −/+, help, the theses and English/Deutsch for the language
- With a high Windows display scaling (e.g. 150 %) the size adapts automatically at start, the font starts two steps larger
- The font is created pixel-exactly for every size with FreeType and hinting, so that it stays sharp

Keyboard shortcuts exist in addition: 0 or space (pause), 1 to 4 (speed), N, D, S, B, T (theses), L (language), H, + / - and arrow up/down.
