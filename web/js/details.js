// Small details that show what is going on inside the realities right now, and the sounds that go with them.
// The same as Gui/Details.cs of the desktop version (the drawing itself is in scene.js, overlay.js and ui.js).
//  - A seed of light in every bubble grows with its insight; a ring around it shows how far its life has come.
//  - Particles grow in number with the phase of life, calm down and turn warm in the evening of life.
//  - Surroundings: bars in prison, rain on the street, a crown of power, a swirl in addiction, a veil in seclusion,
//    flashing lights in a criminal life, turning rings in alien realities. A circling thought circles as a turquoise point.
//  - Every event sends a ripple and a small "+" or "−"; a new phase rises as a word; results make the Mind send a wave.
import { THREE, clamp } from './gfx.js';
import { both } from './lang.js';
import { Kind, State } from './model.js';
import { Audio, Sfx } from './audio.js';
import { pathColor } from './ui.js';
import { DRONE_GAINS, chordWeights } from './synth.js';

/** Fixed pseudo random number from two integers, like View.Hash() in the desktop version. */
export const thash = (a, b) => { let h = (Math.imul(a, 73856093) ^ Math.imul(b, 19349663)) >>> 0; h ^= h >>> 13; h = Math.imul(h, 0x5bd1e995) >>> 0; h ^= h >>> 15; return (h & 0xffff) / 65535; };

/** Pentatonic steps: every reality has its own note, chosen by its color. */
export const STEPS = [1, 9 / 8, 5 / 4, 3 / 2, 5 / 3];
export const stepOf = (i) => STEPS[Math.floor((i.physics.hue / 360) * STEPS.length) % STEPS.length];
/** How many particles a reality shows in each phase of life: a baby has few, an adult all. */
export const particlesFor = (i) => (!i.hasPhases ? 36 : [12, 22, 30][i.phase] ?? 36);
const rand = (a, b) => a + Math.random() * (b - a);

export class Details {
  constructor(view) {
    this.view = view;
    this.audio = new Audio();
    this.ripples = []; this.floaters = []; this.mindWaves = [];
    this.lastBackgroundEvent = -1e9;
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

  toggleSound() { this.audio.setMuted(!this.audio.muted); }

  /** Hooks the sounds to what the mind reports (called for every new mind). */
  hook(m) {
    const v = this.view, prev = { s: m.onStarted, c: m.onCompleted, a: m.onAborted, e: m.onEcho, r: m.onReportedBack, k: m.onComputed };
    m.onStarted = (i) => { prev.s(i); this.audio.play(Sfx.Birth, 0.8, 0, i.isThis ? 1 : stepOf(i)); };
    m.onCompleted = (i) => { const b = v.bubbles.get(i); if (b) this.playAt(Sfx.Gather, b.position, b); prev.c(i); };
    m.onAborted = (i) => { const b = v.bubbles.get(i); if (b) this.playAt(Sfx.Glitch, b.position, b); prev.a(i); };
    m.onEcho = (s, t, p) => { prev.e(s, t, p); const b = v.bubbles.get(t); if (b) this.playAt(Sfx.Echo, b.position, b); };
    m.onReportedBack = (rm) => { prev.r(rm); const b = v.bubbles.get(rm.sender); if (b) this.playAt(Sfx.Sparkle, b.position, b, 1, stepOf(rm.sender)); };
    m.onComputed = (i) => {
      prev.k(i);
      const b = v.bubbles.get(i); if (!b) return;
      b.trail.push([i.subjectiveTime, i.mindset]);
      if (b.trail.length > 140) b.trail.shift();
    };
  }

  /** New fields of a bubble. */
  init(b) {
    const i = b.reality;
    b.grown = particlesFor(i); b.lastPhase = i.phase; b.lastState = i.state;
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
    if (close) this.floaters.push({ b, text: e.text, mark: '', color, t: 0, duration: 3.2, dx: rand(-6, 6), below: false });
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
    const night = i.nightMode > 0;
    if (night && !b.wasNight) this.playAt(Sfx.Dim, b.position, b);
    b.wasNight = night;
    if (i.premonition) b.hadThought = true;
    else if (b.hadThought) { b.hadThought = false; b.thoughtFlash = 1; this.playAt(Sfx.Touch, b.position, b, 0.6, 1.5); }
  }

  update(dt) {
    const v = this.view;
    this.ripples = this.ripples.filter((p) => (p.t += dt / 1.6) < 1 && v.bubbles.has(p.b.reality));
    this.floaters = this.floaters.filter((f) => (f.t += dt / f.duration) < 1 && v.bubbles.has(f.b.reality) && !f.b.returning);
    this.mindWaves = this.mindWaves.filter((w, k, a) => (a[k] = w + dt / 2.4) < 1);
    this.background();
  }

  /**
   * The quiet background: deep chords that wander slowly from home to the subdominant, home and the dominant,
   * each note breathing at its own pace; a third that turns major or minor with the mood of all realities; the
   * sea far below; and a very soft note for every running reality (louder for the selected one, quieter in sleep).
   */
  background() {
    const v = this.view, a = this.audio;
    if (!a.ready) return;
    const t = v.viewTime, presence = clamp((v.introTime - v.AWAKEN_AT) / 3, 0, 1);
    const roles = [0, 1, 2].map((k) => DRONE_GAINS[k] * (0.75 + 0.25 * Math.sin((Math.PI * 2 * t) / (17 + 6 * k) + k)) * presence);
    const human = v.mind.active.filter((i) => !i.alien);
    const mood = human.length ? human.reduce((s, i) => s + i.mindset, 0) / human.length : 0;
    roles.push((0.004 + 0.016 * clamp(mood * 2, 0, 1)) * presence, 0.016 * clamp(-mood * 2, 0, 1) * presence);
    const voices = [];
    for (const b of v.bubbles.values()) {
      if (b.returning) continue;
      const i = b.reality;
      let level = i.resting ? 0.0018 : i.nightMode > 0 ? 0.0015 : 0.003 * b.light;
      if (b === v.selected) level *= 2.5;
      voices.push({ key: b, hue: i.physics.hue, level: level * b.size * presence });
    }
    a.setBackground(chordWeights(t), roles, 0.03 * presence, voices);
  }

  /** Extra forces on the particles: the surroundings, being stuck, the calm of the evening of life. */
  forces(b, dt) {
    const i = b.reality, setting = i.setting, fixation = i.fixation, p = b.particles, vel = b.velocity, kn = b.knot;
    for (let k = 0; k < 36; k++) {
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
