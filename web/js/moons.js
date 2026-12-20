// Each mind in the distance carries its own realities: how many, in which colours, on which orbits.
// They take turns: for a while they drift loosely on crossing orbits, then they softly gather into a regular
// figure (one ring, two staggered rings, a spiral, a turning bar or an atom), which keeps its shape while it turns.
// Their number follows the mind's practice: few at the start, up to nine with full practice, now and then one more or less.
// Practice also brings order: the loose times grow rarer and shorter, with full practice only the figures change.
// Keep in step with Gui/Moons.cs.
import { THREE, hsv, clamp, smooth } from './gfx.js';

const UP = new THREE.Vector3(0, 1, 0), AXIS_U = new THREE.Vector3(1, 0, 0), AXIS_W = new THREE.Vector3(0, 0, 1);
const T = Math.PI * 2, OUTER = 7.4, FIGURES = 5;

/** The direction `axis` tilted by `angle` towards the compass direction `around`. */
function tilted(axis, angle, around) {
  const side = Math.abs(axis.y) > .9 ? new THREE.Vector3(1, 0, 0) : UP;
  const u = new THREE.Vector3().crossVectors(axis, side).normalize(), w = new THREE.Vector3().crossVectors(axis, u);
  const lean = u.multiplyScalar(Math.cos(around)).addScaledVector(w, Math.sin(around));
  return axis.clone().multiplyScalar(Math.cos(angle)).addScaledVector(lean, Math.sin(angle)).normalize();
}

/** The position of an orbit in space: its plane has the normal `normal` and is turned by `spin` within itself. */
function frame(normal, spin) {
  return new THREE.Quaternion().setFromUnitVectors(UP, normal).multiply(new THREE.Quaternion().setFromAxisAngle(UP, spin));
}

/** The number of realities a mind with this practice (0 to 1) carries: 2 at the start, 9 with full practice. */
export const realitiesFor = (skill) => 2 + Math.round(clamp(skill, 0, 1) * 7);

/** The realities of one mind in the distance with the colour `hue`; `rnd` returns numbers in [0, 1). */
export class MoonSystem {
  constructor(rnd, hue, skill, identity) {
    this.rnd = rnd; this.hue = hue; this.skill = clamp(skill, 0, 1);
    this.favourite = identity % FIGURES;
    this.palette = rnd(); this.size = .8 + rnd() * .4; this.base = 2.3 + rnd() * 1.2;
    this.speed = (.07 + rnd() * .08) * (rnd() < .5 ? -1 : 1);
    this.turn = rnd() * T;   // how far the figure has turned
    this.ordered = rnd() < .6 + .4 * this.skill; this.order = this.ordered ? 1 : 0;
    this.phaseLeft = this.ordered ? 20 + rnd() * 40 : 10 + rnd() * 20;
    this.clock = 0; this.changeIn = 30 + rnd() * 40; this.drift = 0;
    this.moons = [];
    this.pickFigure();
    const count = this.wanted(skill);
    for (let m = 0; m < count; m++) this.add(.5 + m * .7);
    this.layout();
    for (const moon of this.moons) this.place(moon);
  }

  wanted(skill) { return clamp(realitiesFor(skill) + this.drift, 2, 9); }
  get living() { return this.moons.filter((m) => !m.dying); }

  pickFigure() {
    const r = this.rnd;
    const before = this.figure;
    if (before !== this.favourite && r() < .72 * this.skill ** 2) this.figure = this.favourite;
    else {
      this.figure = Math.floor(r() * (before == null ? FIGURES : FIGURES - 1));
      if (before != null && this.figure >= before) this.figure++;
    }
    this.figureFrame = frame(tilted(UP, .15 + r() * .85, r() * T), r() * T);
    this.tilt = .9 + r() * .5; this.arms = r() < .5 ? 1 : 2; this.twist = .55 + r() * .4;
  }

  /** A new reality with its own colour; it rises out of the mind after `delay` seconds. */
  add(delay) {
    const r = this.rnd, m = this.moons.length;
    // Mono, related shades, a contrasting companion every third orbit, or pale silver.
    let h = this.hue, s = .4 + r() * .2;
    if (this.palette < .3) s = .54;
    else if (this.palette < .65) h += (r() * 2 - 1) * 35;
    else if (this.palette < .85) h += m % 3 === 1 ? 160 + r() * 40 : (r() * 2 - 1) * 12;
    else { h += (r() * 2 - 1) * 20; s = .18 + r() * .12; }
    const color = hsv(((h % 360) + 360) % 360, s, 1);
    const moon = {
      color, light: color.map((c) => c + (1 - c) * .78), size: this.size * (.75 + r() * .5),
      grow: 0, delay: this.clock + delay, dying: false, angle: r() * T, slot: null,
      frame: new THREE.Quaternion(), radius: 0, flat: 1, u: new THREE.Vector3(), w: new THREE.Vector3(),
    };
    this.scatter(moon);
    this.moons.push(moon);
    return moon;
  }

  /** A loose orbit of its own: any tilt, any distance, a little faster near the mind. */
  scatter(moon) {
    const r = this.rnd;
    // The more practice, the tidier even the loose orbits: they tilt less against each other.
    moon.wildFrame = frame(tilted(UP, r() * 1.5 * (1 - .6 * this.skill), r() * T), r() * T);
    moon.wildRadius = this.base + r() * (OUTER - this.base);
    moon.wildFlat = .55 + r() * .45;
    moon.wildSpeed = (this.base / moon.wildRadius) ** 1.2 * (.75 + r() * .5);
  }

  /** Every living reality gets its place in the current figure. */
  layout() {
    const all = this.living, n = all.length, way = Math.sign(this.speed), b = this.base;
    const tiltedFrame = (angle) => this.figureFrame.clone().multiply(new THREE.Quaternion().setFromAxisAngle(AXIS_U, angle));
    const figure = this.figure === 4 && n < 3 ? 0 : this.figure;
    all.forEach((moon, i) => {
      let f = this.figureFrame, radius = b + 2.2, phase = i * T / n;
      if (figure === 1) {                       // two rings, staggered like an antiprism
        const k = Math.ceil(n / 2);
        if (i % 2) f = tiltedFrame(this.tilt);
        phase = (i >> 1) * T / k + (i % 2) * T / k / 2;
      } else if (figure === 2) {                // a spiral with one or two arms, the outer realities trailing
        const k = Math.ceil(n / this.arms), j = this.arms === 2 ? i >> 1 : i;
        radius = b + j * Math.min(.9, (OUTER - b) / Math.max(1, k - 1));
        phase = (this.arms === 2 ? (i % 2) * Math.PI : 0) - way * j * this.twist;
      } else if (figure === 3) {                // a bar turning through the mind
        const j = i >> 1, k = Math.ceil(n / 2);
        radius = b + j * Math.min(1.1, (OUTER - b) / Math.max(1, k - 1));
        phase = (i % 2) * Math.PI;
      } else if (figure === 4) {                // an atom: three orbits crossing at 60 degrees
        const p = i % 3, j = Math.floor(i / 3), k = Math.ceil((n - p) / 3);
        f = tiltedFrame(p * Math.PI / 3);
        phase = j * T / k + p * T / (3 * k);
      }
      moon.slot = { frame: f, radius: Math.min(OUTER, radius), phase };
    });
    for (const moon of this.moons) if (moon.dying) moon.slot = null;
  }

  /** Puts a reality straight onto the orbit it is heading for. */
  place(moon) {
    const s = this.ordered && moon.slot;
    moon.frame.copy(s ? s.frame : moon.wildFrame);
    moon.radius = s ? s.radius : moon.wildRadius;
    moon.flat = s ? 1 : moon.wildFlat;
    if (s) moon.angle = this.turn + s.phase;
    this.basis(moon);
  }

  basis(moon) {
    moon.u.copy(AXIS_U).applyQuaternion(moon.frame);
    moon.w.copy(AXIS_W).applyQuaternion(moon.frame).multiplyScalar(moon.flat);
  }

  /** `awake`: the mind has arrived and its realities may come out; `skill`: its practice. */
  update(dt, skill, awake) {
    if (!awake || dt <= 0) return;
    const r = this.rnd, way = Math.sign(this.speed);
    this.clock += dt;
    // Loose and ordered take turns; every new order is a new figure. The more practice, the rarer and shorter
    // the loose times: with full practice the figures only change into one another.
    this.skill = clamp(skill, 0, 1);
    this.phaseLeft -= dt;
    if (this.phaseLeft <= 0) {
      this.ordered = !this.ordered || r() < this.skill;
      this.phaseLeft = this.ordered ? (40 + r() * 40) * (1 + .5 * this.skill) : (20 + r() * 25) * (1 - .7 * this.skill);
      if (this.ordered) {
        this.pickFigure();
        if (this.figure === this.favourite) this.phaseLeft *= 1 + .26 * this.skill;
        this.layout();
      } else for (const moon of this.moons) this.scatter(moon);
    }
    this.order = clamp(this.order + (this.ordered ? dt : -dt) / 7, 0, 1);
    // Now and then a reality is added or one returns home, following the practice.
    if (this.moons.every((m) => m.grow >= 1 && !m.dying) && (this.changeIn -= dt) <= 0) {
      this.changeIn = 25 + r() * 40;
      if (r() < .35) this.drift = Math.floor(r() * 3) - 1;
      const want = this.wanted(skill), living = this.living;
      if (want > living.length) { const moon = this.add(0); this.layout(); this.place(moon); }
      else if (want < living.length) { living[Math.floor(r() * living.length)].dying = true; this.layout(); }
    }
    this.turn += this.speed * dt;
    const follow = 1 - Math.exp(-.45 * dt), o = smooth(this.order);
    let gone = false;
    for (const moon of this.moons) {
      if (this.clock > moon.delay) moon.grow = clamp(moon.grow + (moon.dying ? -dt : dt) / 2.6, 0, 1);
      if (moon.dying && moon.grow <= 0) gone = true;
      const s = this.ordered ? moon.slot : null;
      moon.frame.slerp(s ? s.frame : moon.wildFrame, follow);
      moon.radius += ((s ? s.radius : moon.wildRadius) - moon.radius) * follow;
      moon.flat += ((s ? 1 : moon.wildFlat) - moon.flat) * follow;
      // In the figure all turn at one speed; a reality that is not yet in its place catches up or waits a little.
      let pace = this.speed * moon.wildSpeed;
      if (moon.slot) {
        const behind = (((this.turn + moon.slot.phase - moon.angle) * way + .25 * Math.PI) % T + T) % T - .25 * Math.PI;
        pace = (1 - o) * pace + o * (this.speed + way * clamp(.5 * behind, -.8 * Math.abs(this.speed), .6));
      }
      moon.angle += pace * dt;
      this.basis(moon);
    }
    if (gone) this.moons = this.moons.filter((m) => !(m.dying && m.grow <= 0));
  }
}

/** Where a reality of the mind at `pos` stands at the orbit angle `a`, `d` units out. */
export function moonAt(pos, moon, a, d, out) {
  const c = Math.cos(a) * d, s = Math.sin(a) * d;
  return out.set(pos.x + moon.u.x * c + moon.w.x * s, pos.y + moon.u.y * c + moon.w.y * s, pos.z + moon.u.z * c + moon.w.z * s);
}
