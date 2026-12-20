// Each mind in the distance carries its own realities: how many, in which colours, on which orbits.
// One mind keeps them on a flat disc, another as a light shell of crossing orbits, a third on two rings.
// Keep in step with Gui/Moons.cs.
import { THREE, hsv } from './gfx.js';

const UP = new THREE.Vector3(0, 1, 0);

/** The direction `axis` tilted by `angle` towards the compass direction `around`. */
function tilted(axis, angle, around) {
  const side = Math.abs(axis.y) > .9 ? new THREE.Vector3(1, 0, 0) : UP;
  const u = new THREE.Vector3().crossVectors(axis, side).normalize(), w = new THREE.Vector3().crossVectors(axis, u);
  const lean = u.multiplyScalar(Math.cos(around)).addScaledVector(w, Math.sin(around));
  return axis.clone().multiplyScalar(Math.cos(angle)).addScaledVector(lean, Math.sin(angle)).normalize();
}

/** The realities stand in regular figures: all turn together at one speed, so the figure keeps its shape.
 *  A disc becomes a spiral with 1 to 3 arms, a shell is spread evenly around, two rings are staggered like an antiprism. */
function figurePhase(m, count, disc, shell, _unused) {
  const T = Math.PI * 2;
  if (disc) return m * T * (1 + count % 3) / count;
  if (shell) return m * T / count;
  const n = Math.ceil(count / 2);
  return (m >> 1) * T / n + (m % 2) * T / n / 2;
}

/** The realities of one mind with the colour `hue`; `rnd` returns numbers in [0, 1). */
export function makeMoons(rnd, hue) {
  const count = 2 + Math.floor(rnd() * 8);
  const style = rnd(), disc = style < .4, shell = !disc && style < .75;
  const first = tilted(UP, .15 + rnd() * .85, rnd() * Math.PI * 2);
  const second = tilted(first, .7 + rnd() * .6, rnd() * Math.PI * 2);
  const flat = .55 + rnd() * .45, base = 2.3 + rnd() * 1.2;
  const steps = shell ? count - 1 : disc ? count - 1 : Math.ceil(count / 2) - 1;
  const gap = Math.min(.35 + rnd() * .55, steps > 0 ? (7.4 - base) / steps : 1);
  const speed = (.07 + rnd() * .08) * (rnd() < .5 ? -1 : 1);
  const palette = rnd(), size = .8 + rnd() * .4;
  const moons = [];
  for (let m = 0; m < count; m++) {
    const normal = disc ? first : shell ? tilted(first, rnd() * 1.1, rnd() * Math.PI * 2) : m % 2 ? second : first;
    const ring = disc || shell ? m : m >> 1;
    const radius = base + ring * gap * (shell ? .75 : 1);
    const side = Math.abs(normal.y) > .9 ? new THREE.Vector3(1, 0, 0) : UP;
    const u = new THREE.Vector3().crossVectors(normal, side).normalize();
    const w = new THREE.Vector3().crossVectors(normal, u).multiplyScalar(flat);
    // Mono, related shades, a contrasting companion every third orbit, or pale silver.
    let h = hue, s = .4 + rnd() * .2;
    if (palette < .3) s = .54;
    else if (palette < .65) h += (rnd() * 2 - 1) * 35;
    else if (palette < .85) h += m % 3 === 1 ? 160 + rnd() * 40 : (rnd() * 2 - 1) * 12;
    else { h += (rnd() * 2 - 1) * 20; s = .18 + rnd() * .12; }
    const color = hsv(h, s, 1);
    moons.push({
      u, w, radius, color, light: color.map((c) => c + (1 - c) * .78),
      speed, phase: figurePhase(m, count, disc, shell, rnd()), size: size * (.75 + rnd() * .5),
    });
  }
  return moons;
}

/** Where a reality of the mind at `pos` stands at the orbit angle `a`, `d` units out. */
export function moonAt(pos, moon, a, d, out) {
  const c = Math.cos(a) * d, s = Math.sin(a) * d;
  return out.set(pos.x + moon.u.x * c + moon.w.x * s, pos.y + moon.u.y * c + moon.w.y * s, pos.z + moon.u.z * c + moon.w.z * s);
}
