// Small details that show what is going on inside the realities right now, and the sounds that go with them.
// The same as Gui/Details.cs of the desktop version (the drawing itself is in scene.js, overlay.js and ui.js).
//  - A seed of light in every bubble grows with its insight; a ring around it shows how far its life has come.
//  - Particles grow in number with what the reality lives through, calm down and turn warm in the evening of life.
//  - Surroundings: bars in prison, rain on the street, a crown of power, a swirl in addiction, a veil in seclusion,
//    flashing lights in a criminal life, turning rings in alien realities. A circling thought circles as a small lying eight in turquoise.
//  - Every event sends a ripple and a small "+" or "−"; a new phase rises as a word; results make the Mind send a wave.
import { THREE, clamp, smooth } from './gfx.js';
import { both } from './lang.js';
import { Kind, State, MAX_POINTS } from './model.js';
import { Audio, Sfx } from './audio.js';
import { pathColor } from './ui.js';
import { chordAt } from './synth.js';
import { SCALE, notesOf } from './symphony.js';

/** Chord tones for the feedback piano notes, in semitones from D5: I = D major, IV = G major, V = A major. */
/** Up the tones and back down again: 0 1 2 … n-1 n-2 … 1 0 1 … */
const turn = (step, n) => { const k = step % (2 * n - 2); return k < n ? k : 2 * n - 2 - k; };
const FEEDBACK_TONES = [[-12, -8, -5, 0, 4, 7], [-12, -7, -3, 0, 5, 9], [-13, -10, -5, -1, 2, 7]];

/** Fixed pseudo random number from two integers, like View.Hash() in the desktop version. */
export const thash = (a, b) => { let h = (Math.imul(a, 73856093) ^ Math.imul(b, 19349663)) >>> 0; h ^= h >>> 13; h = Math.imul(h, 0x5bd1e995) >>> 0; h ^= h >>> 15; return (h & 0xffff) / 65535; };

/** Pentatonic steps: every reality has its own note, chosen by its color. */
export const STEPS = [1, 9 / 8, 5 / 4, 3 / 2, 5 / 3];
export const hueStep = hue => STEPS[Math.floor((hue / 360) * STEPS.length) % STEPS.length];
export const stepOf = (i) => hueStep(i.physics.hue);
/** How many particles a reality shows: the points it has developed so far (see Reality.points). */
export const particlesFor = (i) => Math.min(i.points, MAX_POINTS);
const rand = (a, b) => a + Math.random() * (b - a);

export class Details {
  constructor(view) {
    this.view = view;
    this.audio = new Audio();
    this.ripples = []; this.floaters = []; this.mindWaves = [];
    this.lastBackgroundEvent = -1e9; this.nextBreath = 4; this.phrase = 0;
  }

  now() { return performance.now() / 1000; }

  /** Loudness and stereo position of something that happens at a place in space. */
  place(p, b = null) {
    const v = this.view, cam = v.scene.camera;
    let volume = clamp(22 / Math.max(1, cam.position.distanceTo(p)), 0.3, 1);
    if (b && (b === v.selected || v.hoverScene === b.reality || v.hoverFromList === b.reality)) volume *= 1.5;
    const q = p.clone().project(cam);
    const pan = q.z < 1 && q.z > -1 ? clamp(q.x, -1, 1) * 0.7 : 0;
    return { volume, pan };
  }

  playAt(s, p, b = null, volume = 1, pitch = 1) { if (!this.audio.ready) return; const pl = this.place(p, b); this.audio.play(s, pl.volume * volume, pl.pan, pitch); }

  /** A light point of a feedback stream reaches the mind: a soft piano note. The points of one stream climb up and down the
   *  tones of the current background chord (around D5, so the notes are only pitched by up to an octave down). */
  feedbackNote(b, step) {
    const tones = FEEDBACK_TONES[chordAt(Math.max(0, this.phrase - 1))];
    this.playAt(Sfx.Feedback, b.position, b, 0.85 + 0.15 * Math.random(), 2 ** (tones[turn(step, tones.length)] / 12));
  }

  toggleSound() {
    if (this.audio.level === 0) this.audio.setLevel(.5);
    this.audio.setMuted(!this.audio.muted);
  }

  /** Hooks the sounds to what the mind reports (called for every new mind). */
  hook(m) {
    const v = this.view, prev = { s: m.onStarted, c: m.onCompleted, a: m.onAborted, r: m.onReportedBack, k: m.onComputed };
    m.onStarted = (i) => { prev.s(i); this.audio.play(Sfx.Birth, 0.8, 0, i.isThis ? 1 : stepOf(i)); };
    m.onCompleted = (i) => { const b = v.bubbles.get(i); if (b) {
      this.playAt(Sfx.Gather,b.position,b,.52);
      this.audio.signature(i.voice,this.place(b.position).pan,false,this.view?.book?.abilities.awake('harmony')===true);
    }
    prev.c(i); };
    m.onAborted = (i) => { const b = v.bubbles.get(i); if (b) this.playAt(Sfx.Glitch, b.position, b); prev.a(i); };
    m.onReportedBack = (rm) => { prev.r(rm); const b = v.bubbles.get(rm.sender); if (b) this.playAt(Sfx.Sparkle, b.position, b, 1, stepOf(rm.sender)); };
    m.onComputed = (i) => {
      prev.k(i);
      const b = v.bubbles.get(i); if (!b) return;
      // (Several steps can belong to one cycle: the last one counts.)
      if (b.trail.at(-1)?.[0] === i.subjectiveTime) b.trail.pop();
      b.trail.push([i.subjectiveTime, i.mindset]);
      if (b.trail.length > 140) b.trail.shift();
    };
  }

  /** New fields of a bubble. */
  init(b) {
    const i = b.reality;
    b.grown = b.lastPoints = particlesFor(i); b.lastPhase = i.phase; b.lastState = i.state; b.heardMoments = i.moments.length;
    b.hadThought = false; b.wasNight = false; b.thoughtFlash = 0; b.phaseFlash = 0;
    b.knot = new THREE.Vector3(rand(-1, 1), rand(-1, 1), rand(-1, 1)).normalize().multiplyScalar(0.45);
    b.trail = []; b.marks = [];
  }

  /** An event in a reality: ripple, rising sign, sound. */
  event(b, e) {
    const v = this.view, good = e.kind === Kind.Good, color = good ? [255, 210, 100] : [240, 90, 90];
    this.ripples.push({ b, t: 0, color });
    b.marks.push([e.section, good]); if (b.marks.length > 200) b.marks.shift();
    const close = b === v.selected || v.hoverScene === b.reality || v.hoverFromList === b.reality;
    if (close) this.floaters.push({ b, text: e.text, mark: '', color, t: 0, duration: 3.2, dx: rand(-3, 3), below: false, lift: 0 });
    else if (this.floaters.filter((f) => f.b === b).length < 2) this.floaters.push({ b, text: null, mark: good ? '+' : '−', color, t: 0, duration: 1.4, dx: rand(-10, 10), below: false });
    // Events of the selected reality are always heard, the others only now and then and more quietly.
    const now = this.now();
    if (!close && now - this.lastBackgroundEvent < 2.2) return;
    if (!close) this.lastBackgroundEvent = now;
    this.playAt(good ? Sfx.Chime : Sfx.Knock, b.position, b, close ? 1 : 0.35, stepOf(b.reality));
  }

  /** Changes inside a living reality: new phase of life, falling asleep, waking up, night mode, a thought that comes true. */
  watch(b, dt) {
    const i = b.reality;
    b.grown += (particlesFor(i) - b.grown) * Math.min(1, dt * 1.2);
    // A new point appears at the seed of light in the middle and drifts out among the others.
    for (let k = b.lastPoints; k < particlesFor(i); k++)
      for (let c = 0; c < 3; c++) { b.particles[k * 3 + c] = rand(-1, 1) * 0.04; b.velocity[k * 3 + c] = rand(-1, 1) * 0.5; }
    b.lastPoints = particlesFor(i);
    b.thoughtFlash = Math.max(0, b.thoughtFlash - dt * 1.2);
    b.phaseFlash = Math.max(0, b.phaseFlash - dt * 0.8);
    if (i.hasPhases && i.phase !== b.lastPhase) {
      b.lastPhase = i.phase; b.phaseFlash = 1;
      const name = i.phaseName;
      this.floaters.push({ b, text: both((en) => '→ ' + (en ? name.en : name.de)), mark: '', color: pathColor(i.course.kind), t: 0, duration: 3.4, dx: 0, below: true });
      this.playAt(Sfx.Pluck, b.position, b, 1, STEPS[Math.min(i.phase, STEPS.length - 1)]);
    }
    if (i.state !== b.lastState) {
      if (i.state === State.Sleeping) this.playAt(Sfx.Sleep, b.position, b);
      else if (b.lastState === State.Sleeping && i.state === State.Awake) this.playAt(Sfx.Wake, b.position, b);
      b.lastState = i.state;
    }
    // A rare reality that hears only music: every new moment is a quiet tone of its voice, a low one where the moment was hard.
    if (b.heardMoments < i.moments.length && i.rare === 'music' && !this.view.theses && !this.audio.muted && this.view.introDone) {
      const m = i.moments[i.moments.length - 1], step = notesOf(i.voice)[i.moments.length % 3];
      this.playAt(Sfx.Signature, b.position, b, .3 + .3 * m.strength, Math.pow(2, (SCALE[step] - (m.good ? 0 : 12)) / 12));
    }
    b.heardMoments = i.moments.length;
    const night = i.nightMode > 0;
    if (night && !b.wasNight) this.playAt(Sfx.Dim, b.position, b);
    b.wasNight = night;
    const v=this.view;
    if (b.echoDelay>0 && (b.echoDelay-=dt)<=0 && !v.theses && !v.audio.muted)
      v.quantumNote(b,b.echoStep,.45);
    if (i.premonition) b.hadThought = true;
    else if (b.hadThought) {
      b.hadThought=false; b.thoughtFlash=1;
      if (!v.theses && !v.audio.muted && v.viewTime>=v.nextRecall) {
        v.quantumNote(b,b.echoStep===1?1.5:1,.53);
        b.echoDelay=.54; v.nextRecall=v.viewTime+3.2;
      }
    }
  }

  update(dt) {
    const v = this.view;
    this.ripples = this.ripples.filter((p) => (p.t += dt / 1.6) < 1 && v.bubbles.has(p.b.reality));
    this.floaters = this.floaters.filter((f, k, all) => {
      f.t += dt / f.duration;
      if (f.text && !f.below) {
        // Event words of one reality never lie on top of each other: each newer word lifts the older ones
        // by a line, and from the third word on the oldest ones fade out early.
        let newer = 0;
        for (let n = k + 1; n < all.length; n++) if (all[n].b === f.b && all[n].text && !all[n].below) newer++;
        f.lift = (f.lift ?? 0) + (newer * 16 - (f.lift ?? 0)) * Math.min(1, dt * 14);
        if (newer >= 2) f.t = Math.max(f.t, 2 / 3) + dt * 0.6;
      }
      return f.t < 1 && v.bubbles.has(f.b.reality) && !f.b.returning;
    });
    this.mindWaves = this.mindWaves.filter(w => (w.age += dt / 2.4) < 1);
    this.background();
  }

  /** Overlapping chords follow the mood of the active realities. */
  background() {
    const v = this.view, a = this.audio;
    if (!a.ready) return;
    // The voices glide over 0.4 s anyway: ten updates a second are plenty (every update schedules ~30 sound parameters).
    if (performance.now() - (this.lastBackground ?? -1e9) < 100) return;
    this.lastBackground = performance.now();
    const t = v.viewTime, presence = clamp((v.introTime - v.AWAKEN_AT) / 3, 0, 1);
    if (!v.theses && presence >= 1 && t >= this.nextBreath) {
      const human = v.mind.active.filter((i) => !i.alien);
      const mood = human.length ? human.reduce((s, i) => s + i.mindset, 0) / human.length : 0;
      const chord = Sfx.PadI + 2 * chordAt(this.phrase) + (mood < -0.1 ? 1 : 0);
      if (!a.muted && a.buffers[chord]) {
        a.play(chord);
        this.phrase++;
        this.nextBreath = t + 11.5 + 2 * Math.random();
      }
    }
    const focus = v.touring ? v.visitor : v.focusBubble;
    const close = !v.theses && focus && !focus.returning ? smooth(clamp((25-v.distance)/15,0,1)) : 0;
    const voices = [];
    for (const b of v.bubbles.values()) {
      if (b.returning) continue;
      const i = b.reality;
      let level = i.resting ? .00045 : i.nightMode > 0 ? .0004 : .0008 * b.light;
      const normal=b === v.selected ? 3 : 1;
      level *= b === focus ? THREE.MathUtils.lerp(normal,3.8,close) : normal*(1-.48*close);
      const { volume, pan } = this.place(b.position);
      level *= v.theses ? .14 : .65 + .55 * volume;
      voices.push({ key: b, hue: i.physics.hue, level: level * b.size * presence, pan });
    }
    const seaGain = .7079458; // -3 dB
    a.setBackground((v.theses ? .008 : .014) * seaGain * presence, voices, close*(focus?.sleep ?? 0));
  }

  /** Extra forces on the particles: the surroundings, being stuck, the calm of the evening of life. */
  forces(b, dt) {
    const i = b.reality, setting = i.setting, fixation = i.fixation, p = b.particles, vel = b.velocity, kn = b.knot;
    for (let k = 0; k < MAX_POINTS; k++) {
      let vx = vel[k * 3], vy = vel[k * 3 + 1], vz = vel[k * 3 + 2];
      const x = p[k * 3], y = p[k * 3 + 1], z = p[k * 3 + 2];
      if (setting === 'Addiction') { vx += z * 2.2 * dt; vz += -x * 2.2 * dt; }          // a slow whirl (UnitY × p)
      if (setting === 'Seclusion') { const f = 1 - dt * 1.2; vx *= f; vy *= f; vz *= f; } // stillness
      if (fixation > 0.3) { const f = (fixation - 0.3) * 8 * dt; vx += (kn.x - x) * f; vy += (kn.y - y) * f; vz += (kn.z - z) * f; }   // pulled into a knot
      if (i.hasPhases && i.phase === 4 && Math.hypot(vx, vy, vz) > 0.9) { const f = 1 - dt * 1.5; vx *= f; vy *= f; vz *= f; }   // calmer in the evening of life
      vel[k * 3] = vx; vel[k * 3 + 1] = vy; vel[k * 3 + 2] = vz;
    }
  }
}
