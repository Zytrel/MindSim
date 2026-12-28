// The personal universe (an idea of Ada's): the whole sky behind the world arises from the history of this Mind.
//   the colours of the nebula   from its experiences: the kinds of experience its lives have come home with more
//                               often than is usual (the tally of the unknown expanses, see expanses.js)
//   the constellations          from its discoveries: the stars of its book, joined as they are joined there
//   the distribution of light   from its life paths: every path walked often has a cloud of light at a place of its
//                               own, and the bright, the dark and the turning paths decide how the band lies
// How far the sky has become the Mind's own grows with the lives that came home: plain in the first hours,
// unmistakable after weeks. Nothing is counted towards a goal and nothing is shown as a number.
// The same as Gui/Universe.cs. The sky is baked from this by the shared shader (atmosphere.glsl, atmosphere.js).
import catalogue from '../universe.json' with { type: 'json' };
import { hsv } from './gfx.js';
import { pair } from './lang.js';
import { skyDetails } from './universedetails.js';

const MOST = 999999;
export const PLAIN_A = [.24, .12, .43], PLAIN_B = [.035, .38, .53], PLAIN_C = [.21, .33, .51];
const mix = (a, b, t) => a.map((x, k) => x + (b[k] - x) * t);
const USUAL = Object.entries(catalogue.usual);

/** How the stars of the discoveries are drawn into the sky. */
export const LOOK = { line: .11, glow: 6.5, glowLight: .34, core: 2.1, coreLight: .95 };
/** How the six kinds of experience are named in the sentence about the colours. */
export const NAMES = { sky: 'vom Himmel~of the sky', living: 'vom Lebendigen~of living things', home: 'vom Zuhause~of home',
  journeys: 'vom Unterwegssein~of being on the way', people: 'vom Miteinander~of togetherness', doing: 'vom Tun~of making and doing' };

/** How bright the stars of the discoveries stand in the sky: faint in the first hours, full after a day or two. */
export const shineOf = (depth) => .3 + .7 * Math.min(1, depth / .45);
/** How far a sky has become the Mind's own after so many lives, in the four steps the book names (0: still plain). */
export const stageOf = (lives) => { const depth = lives / (lives + catalogue.grow); return depth < .12 ? 0 : depth < .5 ? 1 : depth < .8 ? 2 : 3; };

/** The sky every Mind begins with. */
export const plain = () => ({ depth: 0, tintA: PLAIN_A, tintB: PLAIN_B, tintC: PLAIN_C, tilt: 0, width: 0, warm: .5, clouds: [], stars: [], lines: [], leading: [], dots: [], threads: [], lived: 0, figures: 0, far: 0, worlds: 0, comets: 0 });

/**
 * The life paths the lives have gone: "Deutsch~English" → [how often, of which kind the path is, how many of these
 * lives came home with a good strongest experience]. The part "universe" of the book.
 */
export class UniverseBook {
  constructor(book) { this.book = book; this.walked = new Map(); }

  /** A life has come home from this life path, its strongest experience a good one or a hard one. */
  walk(path, kind, good) {
    if (!path?.de || path.de.length + path.en.length > 200) return;
    const key = path.de + '~' + path.en, w = this.walked.get(key);
    if (w) { w[0] = Math.min(w[0] + 1, MOST); if (good) w[2] = Math.min(w[2] + 1, MOST); }
    else {
      // Only so many paths are kept: a new one takes the place of the one gone least often.
      if (this.walked.size >= catalogue.paths) this.walked.delete(this.ordered((a, b) => a[1][0] - b[1][0])[0][0]);
      this.walked.set(key, [1, kind, good ? 1 : 0]);
    }
    this.book.trailChanges++;
  }
  /** The paths in an order: by the given measure, then by their names (letter by letter, as the Windows version). */
  ordered(by) { return [...this.walked].sort((a, b) => by(a, b) || (a[0] < b[0] ? -1 : a[0] > b[0] ? 1 : 0)); }

  toJSON() { return this.walked.size ? { paths: Object.fromEntries(this.ordered(() => 0)) } : null; }
  read(value) {
    if (!value || typeof value !== 'object' || !value.paths || typeof value.paths !== 'object') return;
    for (const [key, w] of Object.entries(value.paths))
      if (this.walked.size < catalogue.paths && Array.isArray(w) && Number.isInteger(w[0]) && w[0] > 0 && typeof w[1] === 'string') {
        const n = Math.min(w[0], MOST);
        this.walked.set(key, [n, w[1], Number.isInteger(w[2]) ? Math.min(Math.max(w[2], 0), n) : 0]);
      }
  }
}

/** The pale colour of a constellation of the book (as bookview.js). */
const starTint = (group, chance) => mix(hsv(chance(group.id, 5) * 360, .42, 1), [235 / 255, 235 / 255, 245 / 255], .45);

/**
 * The sky of this Mind, as its history has made it so far. The book hands over its catalogue (STARS, SKY, chance),
 * because the book needs this file and so cannot be asked for here.
 */
export function universeOf(book, { STARS, SKY, chance }) {
  const depth = book.lives / (book.lives + catalogue.grow);
  const nebula = (group, s = .68, v = .46) => hsv(chance(group, 5) * 360, s, v);

  // The colours of the nebula: of the six kinds of experience, the two this Mind's lives came home with more often
  // than is usual give the nebula their colours, the third its veins.
  const counts = USUAL.map(() => 0);
  let good = 0, hard = 0;
  for (const [symbol, [g, h]] of book.far.tally) {
    good += g; hard += h;
    const star = STARS.get('sym.' + symbol), k = star ? USUAL.findIndex(([id]) => id === star.group.id) : -1;
    if (k >= 0) counts[k] += g + h;
  }
  const all = counts.reduce((a, b) => a + b, 0);
  let tintA = PLAIN_A, tintB = PLAIN_B, tintC = PLAIN_C, leading = [];
  if (all >= catalogue.least) {
    const share = USUAL.reduce((a, [, p]) => a + p, 0);
    const lean = USUAL.map(([, usual], k) => { const p = usual / share; return (counts[k] - all * p) / Math.sqrt(all * p * (1 - p)); });
    const order = USUAL.map((_, k) => k).sort((a, b) => lean[b] - lean[a] || a - b);
    // Two kinds that lie close together share their colours, so nothing leaps when one overtakes the other.
    const blend = .5 * Math.exp(-1.5 * (lean[order[0]] - lean[order[1]]));
    const first = nebula(USUAL[order[0]][0]), second = nebula(USUAL[order[1]][0]);
    tintA = mix(first, second, blend); tintB = mix(second, first, blend);
    tintC = nebula(USUAL[order[2]][0], .55, .55);
    leading = [order[0], order[1]].map((k) => SKY.find((g) => g.id === USUAL[k][0]));
  }

  // The light: bright paths lift the band, dark ones lay it flat, lives that turned make it wide. What counts is how
  // far this Mind leans one way, measured by what chance alone would do (so it settles as the lives grow).
  const kind = (k) => book.far.kinds.get(k) ?? 0, light = kind('light'), dark = kind('dark'), turn = kind('turn');
  const lights = catalogue.lights;
  const tilt = light + dark > 0 ? .25 * Math.tanh((light - (light + dark) * lights) / Math.sqrt((light + dark) * lights * (1 - lights)) / catalogue.calm) : 0;
  const paths = light + dark + turn, turns = catalogue.turns;
  const width = paths > 0 ? -1.1 * Math.tanh((turn - paths * turns) / Math.sqrt(paths * turns * (1 - turns)) / catalogue.calm) : 0;
  const warm = good + hard > 0 ? .5 + .5 * Math.tanh((good - hard) / Math.sqrt(good + hard) / catalogue.calm) : .5;

  // The clouds of light: the life paths whose lives came home markedly bright or markedly hard, measured by the other
  // paths of their kind. A bright path shines warm, a hard one deep blue, and both shine: a sad life is worth as much
  // to the Mind as a happy one. The last cloud is so faint that nothing leaps when another path takes its place.
  const sums = new Map();
  for (const [, [times, of, fine]] of book.universe.walked) { const s = sums.get(of) ?? [0, 0]; s[0] += fine; s[1] += times; sums.set(of, s); }
  const lean = new Map([...book.universe.walked].map(([key, [times, of, fine]]) => {
    const share = sums.get(of)[0] / sums.get(of)[1];
    return [key, (fine - times * share) / Math.sqrt(Math.max(.25, times * share * (1 - share)))];
  }));
  const far = (key) => Math.abs(lean.get(key));
  const ahead = book.universe.ordered((a, b) => far(b[0]) - far(a[0])).slice(0, catalogue.clouds + 1);
  const least = ahead.length > catalogue.clouds ? far(ahead.at(-1)[0]) : 0;
  const clouds = ahead.slice(0, catalogue.clouds).filter(([key]) => far(key) > least).map(([key]) => {
    const bright = lean.get(key) >= 0;
    return { path: pair(key), at: [-.88 + 1.76 * chance(key, 11), -.8 + 1.6 * chance(key, 12)], radius: .2 + .22 * chance(key, 13),
      strength: depth * catalogue.cloudLight * (far(key) - least) / (far(ahead[0][0]) - least), bright,
      tint: mix(bright ? catalogue.bright : catalogue.hard, hsv(chance(key, 14) * 360, .5, 1), .25) };
  });

  // The constellations: the stars of the book where they stand there, joined as they are joined there.
  const index = new Map(), stars = [];
  for (const d of book.found) {
    const star = STARS.get(d.id);
    if (!star) continue;
    index.set(d, stars.length);
    stars.push({ at: [.5 + star.x / 3.9, .5 + star.y / 2.2], size: star.size, tint: starTint(star.group, chance) });
  }
  const lines = book.lines().filter(([a, b]) => index.has(a) && index.has(b)).map(([a, b]) => [index.get(a), index.get(b)]);

  return skyDetails(book, { depth, tintA, tintB, tintC, tilt, width, warm, clouds, stars, lines, leading }, { STARS, chance, starTint });
}

/** The whole sky as text (JSON): what the moving background is made from, and what the self-tests of both versions compare. */
export function universeJson(u) {
  const n = (f) => String(Math.round(f * 10000) / 10000 || 0), list = (a) => '[' + a.map(n).join(',') + ']';
  return `{"depth":${n(u.depth)},"tintA":${list(u.tintA)},"tintB":${list(u.tintB)},"tintC":${list(u.tintC)},"tilt":${n(u.tilt)},"width":${n(u.width)},"warm":${n(u.warm)},"shine":${n(shineOf(u.depth))},"clouds":[`
    + u.clouds.map((c) => list([...c.at, c.radius, c.strength, ...c.tint])).join(',') + '],"stars":['
    + u.stars.map((s) => list([...s.at, s.size, ...s.tint])).join(',') + '],"lines":['
    + u.lines.map(([a, b]) => `[${a},${b}]`).join(',') + '],"dots":['
    + u.dots.map(list).join(',') + '],"threads":['
    + u.threads.map(list).join(',') + ']}';
}

/** The file of the moving background: the shader of the sky, this sky's values and the small script that paints and moves it. */
export const page = (shader, universe, script) =>
  '<!doctype html>\n<html><head><meta charset="utf-8"><title>MindSim</title>'
  + '<style>html,body{margin:0;height:100%;background:#04050e;overflow:hidden}canvas{display:block;width:100vw;height:100vh}</style></head>'
  + '<body><canvas id="sky"></canvas><script>\nconst SHADER = ' + JSON.stringify(shader).replace(/</g, '\\u003c') + ';\nconst UNIVERSE = ' + universe + ';\n'
  + script + '\n</' + 'script></body></html>\n';
