// The gallery of the Mind (an idea of Ada's): every symbol the Mind has come to draw, with the whole story of how it
// came to be. Each time a life leaves with a symbol as its strongest experience, the Mind draws that symbol anew, a
// little more surely than the time before: the first sheets are a few crooked lines, and over the generations the
// symbol finds its shape. In the gallery you move through the generations of a drawing and watch it grow, and a
// sheet you like can be kept as a favourite.
//
// Nothing of a drawing is stored but which life it came from: the strokes follow from the symbol, the generation and
// the life (draft), the same way in both versions. The sheets are a part of the book of discoveries (book.js) and
// are kept with it. Mirrors Gui/Gallery.cs.
import { chance } from './book.js';

const MOST_FAVOURITES = 400;
const clamp = (v, lo, hi) => Math.min(Math.max(v, lo), hi);
const stamp = (t) => { const p = (n) => String(n).padStart(2, '0'); return `${t.getFullYear()}-${p(t.getMonth() + 1)}-${p(t.getDate())}T${p(t.getHours())}:${p(t.getMinutes())}:${p(t.getSeconds())}`; };
const saved = (t) => (t ? [t.de, t.en] : undefined);
const text = (a) => (Array.isArray(a) && a.length >= 2 ? { de: String(a[0] ?? ''), en: String(a[1] ?? '') } : null);

/**
 * The sheets that stay: the first six generations, then ever fewer (8, 10, 13, 16, 20, 25, 32 …), and always the
 * latest. So the story of a symbol stays whole from its first lines on without growing without end.
 */
export function keeps(generation) {
  if (generation <= 6) return true;
  for (let step = 8; step <= generation + .5; step *= 1.26) if (Math.round(step) === generation) return true;
  return false;
}

/** With this generation a symbol has found its shape. */
export const SHAPED = 25;

/** A generation counted in sheets that stay (see keeps): one by one up to the sixth, then ever wider apart. */
const stepOf = (generation) => generation <= 6 ? generation : 6 + Math.log(generation / 6) / Math.log(1.26);

/**
 * How sure the hand is in a generation of a symbol, from 0 (a scribble) to 1 (the symbol as it is). It grows with
 * every time the symbol is drawn, and no two lives draw quite alike. It grows by about as much from one kept sheet
 * to the next, a little more at first: so the late sheets still differ from each other, up to the generation in
 * which the symbol is found.
 */
export function handOf(symbol, generation, seed) {
  const way = clamp((stepOf(generation) - 1) / (stepOf(SHAPED) - 1), 0, 1);
  const practice = .08 + .92 * way ** .7;
  const own = (chance(symbol + '#' + seed, 7) - .5) * .12 * Math.exp(-(generation - 1) / 6) * (1 - way);
  return clamp(practice + own, .04, 1);
}

const lengthOf = (path) => { let length = 0; for (let i = 2; i + 1 < path.length; i += 2) length += Math.hypot(path[i] - path[i - 2], path[i + 1] - path[i - 1]); return length; };

/**
 * A symbol as a hand of a given sureness draws it. Every stroke of the symbol comes back with its points on the
 * sheet of the symbols (−10 to 10, y pointing up) and how much ink it has (0: not drawn yet). An unsure hand draws
 * only the largest strokes (the longest one always), straighter than they are, each a little off its place, turned and wobbly; with hand 1
 * the symbol is exactly as it was drawn for the catalogue. The seed is the life that draws.
 * What the hand lacks goes at different paces: the strokes are all there first, then they find their place and
 * their bends, and the tremor of the line calms last.
 * Returns [{ points: [x, y, x, y …], ink }].
 */
export function draft(paths, symbol, seed, hand) {
  const loose = 1 - clamp(hand, 0, 1), tremor = loose ** .7, key = symbol + '#' + seed;
  // The strokes are learnt in a fixed order, the long ones first.
  const lengths = paths.map(lengthOf), order = paths.map((_, j) => j).sort((a, b) => lengths[b] - lengths[a] || a - b), rank = [];
  order.forEach((j, k) => { rank[j] = k; });
  const shown = Math.max(1, paths.length * clamp(.3 + hand, 0, 1));
  return paths.map((path, j) => {
    const n = path.length >> 1, points = new Array(n * 2);
    let mx = 0, my = 0;
    for (let i = 0; i < n; i++) { mx += path[i * 2] / n; my += path[i * 2 + 1] / n; }
    const sx = (chance(key, 100 + j) - .5) * 5.2 * loose, sy = (chance(key, 200 + j) - .5) * 5.2 * loose;
    const turn = (chance(key, 300 + j) - .5) * 1.1 * loose, size = 1 + (chance(key, 400 + j) - .5) * .7 * loose;
    const f1 = 3 + 6 * chance(key, 500 + j), f2 = 3 + 6 * chance(key, 600 + j), p1 = chance(key, 700 + j) * Math.PI * 2, p2 = chance(key, 800 + j) * Math.PI * 2;
    const cos = Math.cos(turn), sin = Math.sin(turn);
    for (let i = 0; i < n; i++) {
      const t = n > 1 ? i / (n - 1) : 0;
      let x = path[i * 2], y = path[i * 2 + 1];
      // An unsure hand takes the short way: the inner points lean towards the straight line between the ends.
      if (n > 2) {
        const lean = .55 * loose, lx = path[0] + (path[n * 2 - 2] - path[0]) * t, ly = path[1] + (path[n * 2 - 1] - path[1]) * t;
        x += (lx - x) * lean; y += (ly - y) * lean;
      }
      const dx = (x - mx) * size, dy = (y - my) * size;
      points[i * 2] = clamp(mx + dx * cos - dy * sin + sx + Math.sin(t * f1 + p1) * 1.5 * tremor, -10, 10);
      points[i * 2 + 1] = clamp(my + dx * sin + dy * cos + sy + Math.sin(t * f2 + p2) * 1.5 * tremor, -10, 10);
    }
    return { points, ink: clamp(shown - rank[j], 0, 1) };
  });
}

/** Between two drafts of the same symbol: every point and the ink of every stroke part of the way from one to the other. */
export function between(a, b, t) {
  return a.map((s, j) => ({ points: s.points.map((v, i) => v + (b[j].points[i] - v) * t), ink: s.ink + (b[j].ink - s.ink) * t }));
}

/** The gallery of a book: the sheets of every symbol and the favourites. */
export class Gallery {
  constructor(book) {
    this.book = book;
    this.drawn = new Map();    // symbol → { count, kept: [sheet] }, a sheet: { g, seed, at (Date), cycle, who, path, line }
    this.favourites = [];      // { name, sheet } (a favourite of the local AI of the Windows version is kept as it is: raw)
  }

  /** A life has left with this symbol: the Mind draws it once more. Returns the new sheet. */
  draw(symbol, life, line) {
    let leaf = this.drawn.get(symbol);
    if (!leaf) this.drawn.set(symbol, leaf = { count: 0, kept: [] });
    leaf.count++;
    if (leaf.kept.length && !keeps(leaf.kept.at(-1).g)) leaf.kept.pop();
    const sheet = { g: leaf.count, seed: life.lifeId ?? 0, at: new Date(), cycle: life.subjectiveTime, who: life.name, path: life.isThis ? null : life.lifePath, line };
    leaf.kept.push(sheet);
    this.book.trailChanges++;
    return sheet;
  }

  /** The symbols that have been drawn, the one drawn last in front, with how often each was drawn. */
  leaves() {
    return [...this.drawn].filter(([, l]) => l.kept.length).sort((a, b) => b[1].kept.at(-1).at - a[1].kept.at(-1).at || (a[0] < b[0] ? -1 : 1)).map(([symbol, l]) => ({ symbol, count: l.count }));
  }

  /** The sheets of a symbol from its first to its latest: the ones that were kept, and every favourite. */
  sheets(symbol) {
    const sheets = [...(this.drawn.get(symbol)?.kept ?? [])];
    for (const f of this.favourites) if (!f.raw && f.name === symbol && !sheets.some((s) => s.g === f.sheet.g)) sheets.push(f.sheet);
    return sheets.sort((a, b) => a.g - b.g);
  }

  isFavourite(symbol, generation) { return this.favourites.some((f) => !f.raw && f.name === symbol && f.sheet.g === generation); }
  get kept() { return this.favourites.length; }

  /** Keeps a sheet of a symbol as a favourite, or lets it go again. */
  toggleFavourite(symbol, sheet) {
    const at = this.favourites.findIndex((f) => !f.raw && f.name === symbol && f.sheet.g === sheet.g);
    if (at >= 0) this.favourites.splice(at, 1);
    else if (this.favourites.length < MOST_FAVOURITES) this.favourites.push({ name: symbol, sheet });
    this.book.changes++;
  }

  // ---- kept with the book

  static write(s) { return { g: s.g, seed: s.seed, at: stamp(s.at), cycle: s.cycle, who: saved(s.who), path: saved(s.path), line: saved(s.line) }; }
  static readSheet(e) {
    if (!e || typeof e !== 'object' || !Number.isInteger(e.g) || e.g < 0) return null;
    let at = new Date(e.at);
    if (Number.isNaN(at.getTime())) at = new Date();
    return { g: e.g, seed: Number.isInteger(e.seed) ? e.seed : 0, at, cycle: Number.isInteger(e.cycle) ? e.cycle : 0, who: text(e.who), path: text(e.path), line: text(e.line) };
  }

  toJSON() {
    if (!this.drawn.size && !this.favourites.length) return undefined;
    const symbols = {};
    for (const [symbol, leaf] of this.drawn) symbols[symbol] = { count: leaf.count, kept: leaf.kept.map(Gallery.write) };
    return { symbols, favourites: this.favourites.map((f) => f.raw ?? { name: f.name, ...Gallery.write(f.sheet) }) };
  }

  read(value) {
    if (!value || typeof value !== 'object') return;
    for (const [symbol, entry] of Object.entries(value.symbols && typeof value.symbols === 'object' ? value.symbols : {})) {
      const leaf = { count: 0, kept: [] };
      for (const k of Array.isArray(entry?.kept) ? entry.kept : []) {
        const sheet = Gallery.readSheet(k);
        if (sheet && sheet.g > 0 && (!leaf.kept.length || sheet.g > leaf.kept.at(-1).g) && leaf.kept.length < 200) leaf.kept.push(sheet);
      }
      leaf.count = Math.max(Number.isInteger(entry?.count) ? entry.count : 0, leaf.kept.at(-1)?.g ?? 0);
      if (leaf.kept.length && this.drawn.size < 2000) this.drawn.set(symbol, leaf);
    }
    for (const entry of Array.isArray(value.favourites) ? value.favourites : []) {
      const sheet = Gallery.readSheet(entry);
      if (!sheet || typeof entry.name !== 'string' || !entry.name || this.favourites.length >= MOST_FAVOURITES) continue;
      this.favourites.push(Array.isArray(entry.paths) ? { name: entry.name, sheet, raw: entry } : { name: entry.name, sheet });
    }
  }
}
