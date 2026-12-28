// What the history of the Mind puts into its sky, one thing for each thing that has happened. All of it is made of two
// shapes only, soft dots and thin threads, so this version, the Windows version (Gui/UniverseDetails.cs, the same
// numbers) and the moving background draw it alike.
//   the galaxy of the lives   one star for every life that came home, in two arms that grow outwards
//   the drawings              what the Mind has drawn, as figures of stars, as sure as its hand is by now
//   the light of the paths    a cluster of stars in every cloud of light
//   far galaxies              one for every unknown expanse that has arisen
//   ringed worlds             the rare realities that came home
//   comets                    the wishes that came true
// A dot is [x, y (0…1 from the upper left), reach (in a picture 1920 wide), r, g, b, strength], a thread
// [x1, y1, x2, y2, r, g, b, strength].
import { hsv } from './gfx.js';
import { draft, handOf } from './gallery.js';
import { symbolPaths } from './dreams.js';
import { expanseOf } from './expanses.js';

/** How strong all this stands behind the world, so that the realities stay in front. */
export const BEHIND = .42;

const MOST_GALAXY_STARS = 3000;
const PLACES = [[.09, .17], [.23, .09], [.37, .20], [.10, .48], [.25, .37], [.41, .48], [.08, .81], [.23, .68],
  [.37, .82], [.52, .89], [.66, .81], [.80, .88], [.92, .68], [.93, .17], [.54, .11], [.52, .66]];
const mix = (a, b, t) => a.map((x, k) => x + (b[k] - x) * t);
const WHITE = [.93, .94, 1], GOLD = [1, .83, .6], ONE = [1, 1, 1];
/** A number from 0 to 1 for the i-th of many things, the same in both versions (whole numbers only). */
function scatter(i, which) {
  let x = (Math.imul(i + 1, 0x9E3779B1) ^ Math.imul(which + 1, 0x85EBCA6B)) >>> 0;
  x = (x ^ (x >>> 16)) >>> 0;
  x = Math.imul(x, 0x7FEB352D) >>> 0;
  x = (x ^ (x >>> 15)) >>> 0;
  return x / 4294967296;
}
const pale = (c, white) => { const m = Math.max(.01, ...c); return mix(c.map((x) => x / m), ONE, white); };

export function skyDetails(book, u, { STARS, chance, starTint }) {
  const dots = [], threads = [];
  const dot = (px, py, dx, dy, r, tint, a) => dots.push([px + dx / 1920, py + dy / 1080, r, ...tint, a]);
  const thread = (px, py, x1, y1, x2, y2, tint, a) => threads.push([px + x1 / 1920, py + y1 / 1080, px + x2 / 1920, py + y2 / 1080, ...tint, a]);

  // The galaxy of the lives.
  const lived = Math.min(book.lives, MOST_GALAXY_STARS);
  if (lived > 0) {
    const grown = Math.sqrt(lived / MOST_GALAXY_STARS), reach = 110 + 260 * grown, cx = .69, cy = .39, cos = Math.cos(-.45), sin = Math.sin(-.45);
    const inner = pale(u.tintA, .4), outer = pale(u.tintB, .3);
    dot(cx, cy, 0, 0, reach * .62, pale(u.tintA, .15), .13);
    dot(cx, cy, 0, 0, reach * .3, pale(u.tintA, .55), .2);
    dot(cx, cy, 0, 0, reach * .1, [1, .93, .82], .55);
    for (let i = 0; i < lived; i++) {
      const t = scatter(i, 0), v = scatter(i, 1) + scatter(i, 2) - 1, q = scatter(i, 3);
      // Most stand in one of the two arms, some drift between them.
      const angle = scatter(i, 4) < .18 ? scatter(i, 5) * 2 * Math.PI : (i & 1) * Math.PI + t * 4.4 + v * (1.25 - .7 * t);
      const far = reach * (.05 + .95 * t ** .85) * (1 + .22 * (scatter(i, 6) - .5));
      const x = Math.cos(angle) * far, y = Math.sin(angle) * far * .52;
      const tint = q < .55 * u.warm ? GOLD : mix(WHITE, t < .5 ? inner : outer, .7);
      // The first lives are bright stars; the more there are, the finer each one is.
      const fine = 1 - .45 * grown;
      dot(cx, cy, x * cos - y * sin, x * sin + y * cos, (2.4 + 3.6 * q * q * q) * (.6 + .4 * fine) + .8 * fine, tint, (.5 + .45 * q) * fine);
    }
  }

  // The drawings: every place of the sky holds the symbol drawn most often among those that belong to it.
  let figures = 0;
  const places = new Array(PLACES.length).fill(null);
  for (const [symbol, leaf] of book.gallery.drawn) {
    if (!leaf.kept.length) continue;
    const at = Math.floor(chance(symbol, 21) * PLACES.length) % PLACES.length, held = places[at];
    if (!held || leaf.count > held.count || (leaf.count === held.count && symbol < held.symbol)) places[at] = { symbol, count: leaf.count };
  }
  places.forEach((held, at) => {
    const paths = held && symbolPaths(held.symbol);
    if (!paths) return;
    figures++;
    const sheet = book.gallery.drawn.get(held.symbol).kept.at(-1);
    const strokes = draft(paths, held.symbol, sheet.seed, handOf(held.symbol, sheet.g, sheet.seed));
    const star = STARS.get('sym.' + held.symbol), tint = star ? starTint(star.group, chance) : WHITE;
    const [px, py] = PLACES[at], unit = 6.2;
    dot(px, py, 0, 0, 96, tint, .07);
    for (const { points, ink } of strokes) {
      if (ink <= 0) continue;
      const n = points.length / 2;
      for (let i = 0; i < n; i++) {
        const x = points[i * 2] * unit, y = -points[i * 2 + 1] * unit, end = i === 0 || i === n - 1;
        dot(px, py, x, y, end ? 6.5 : 4, mix(tint, ONE, .35), (end ? .85 : .55) * ink);
        if (i > 0) thread(px, py, points[i * 2 - 2] * unit, -points[i * 2 - 1] * unit, x, y, tint, .42 * ink);
      }
    }
  });

  // The light of the paths: stars gathered in every cloud.
  for (const c of u.clouds) {
    const key = c.path.de + '~' + c.path.en, walked = book.universe.walked.get(key);
    const n = Math.min(60, 8 + (walked ? walked[0] : 0));
    const px = (c.at[0] / 1.78 + 1) / 2, py = (1 - c.at[1]) / 2, tint = pale(c.tint, .35), turn = chance(key, 22);
    for (let i = 0; i < n; i++) {
      const k = i + Math.trunc(turn * 100000);
      const t = scatter(k, 7), angle = scatter(k, 8) * 2 * Math.PI;
      const far = c.radius * 250 * (scatter(k, 9) + scatter(k, 10)) * .75;
      dot(px, py, Math.cos(angle) * far, Math.sin(angle) * far * .8, 2.6 + 3 * t * t, tint, .35 + .4 * t);
    }
  }

  // Far galaxies, clusters and circles: the unknown expanses that have arisen.
  let farOnes = 0;
  for (const a of book.far.arisen) {
    const e = expanseOf(a.id);
    if (!e) continue;
    farOnes++;
    const px = .05 + .9 * chance(a.id, 31), py = .07 + .86 * chance(a.id, 32), size = 38 + 34 * chance(a.id, 33);
    const one = e.tint, two = e.tint2;
    const lie = chance(a.id, 34) * 6.28, squash = .3 + .5 * chance(a.id, 35), cos = Math.cos(lie), sin = Math.sin(lie);
    dot(px, py, 0, 0, size * 1.6, one, .16);
    if (e.kind === 'minds')
      for (let i = 0; i < 7; i++) {
        const angle = i * 6.283185307179586 / 7 + lie, x = Math.cos(angle) * size, y = Math.sin(angle) * size * .6;
        dot(px, py, x, y, 12, two, .3);
        dot(px, py, x, y, 4.5, mix(two, ONE, .5), .9);
      }
    else {
      dot(px, py, 0, 0, size * .3, mix(one, ONE, .5), .6);
      const knots = e.kind === 'stars';
      for (let i = 0; i < 90; i++) {
        const k = i + a.id.length * 997 + Math.trunc(lie * 1000);
        const t = scatter(k, 11) ** .8, angle = (i & 1) * Math.PI + t * (knots ? 2.2 : 5.2) + (scatter(k, 12) + scatter(k, 13) - 1) * (knots ? 1.3 : .8);
        const x = Math.cos(angle) * size * 1.5 * t, y = Math.sin(angle) * size * 1.5 * t * squash;
        dot(px, py, x * cos - y * sin, x * sin + y * cos, knots && i % 9 === 0 ? 6 : 2.6, i % 3 === 0 ? two : mix(one, ONE, .3), .75 - .45 * t);
      }
    }
  }

  // Ringed worlds: the rare realities of the archive.
  for (const r of book.rare.all) {
    const key = r.kind + '#' + r.lives;
    const px = .06 + .88 * chance(key, 41), py = .08 + .84 * chance(key, 42), size = 13 + 8 * chance(key, 43);
    const tint = hsv(chance(r.kind, 5) * 360, .45, 1);
    dot(px, py, 0, 0, size * 3.4, tint, .2);
    dot(px, py, 0, 0, size * 1.25, tint, .75);
    dot(px, py, -size * .25, -size * .3, size * .6, mix(tint, ONE, .7), .85);
    // Every world has its ring at its own lie, some a second, fainter one around it.
    const lie = -.8 + 1.6 * chance(key, 44), open = .18 + .25 * chance(key, 45), c = Math.cos(lie), s = Math.sin(lie);
    for (let ring = 0; ring < (chance(key, 46) < .4 ? 2 : 1); ring++)
      for (let i = 0; i < 64; i++) {
        const angle = i * 6.283185307179586 / 64, wide = size * (2.3 + .9 * ring);
        const x = Math.cos(angle) * wide, y = Math.sin(angle) * wide * open;
        dot(px, py, x * c - y * s, x * s + y * c, 2.4 - .5 * ring, mix(tint, ONE, .45), .7 - .35 * ring);
      }
  }

  // Comets: the latest wishes that came true.
  const granted = book.wishes.granted, comets = Math.min(7, granted.length);
  for (let k = granted.length - comets; k < granted.length; k++) {
    const key = granted[k].id + '#' + k;
    const px = .06 + .84 * chance(key, 51), py = .1 + .75 * chance(key, 52), lie = -.25 - .5 * chance(key, 53), length = 110 + 90 * chance(key, 54);
    const rose = [1, .66, .74], dx = Math.cos(lie) * length / 9, dy = Math.sin(lie) * length / 9;
    dot(px, py, 0, 0, 18, rose, .4);
    dot(px, py, 0, 0, 6, [1, .92, .94], .95);
    for (let i = 0; i < 9; i++) {
      thread(px, py, dx * i, dy * i, dx * (i + 1), dy * (i + 1), rose, .5 * (1 - i / 9));
      dot(px, py, dx * (i + .7), dy * (i + .7), 9 - i * .7, rose, .22 * (1 - i / 9));
    }
  }

  return { ...u, dots, threads, lived, figures, far: farOnes, worlds: book.rare.all.length, comets };
}
