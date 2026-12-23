// Constellations from memories (an idea of Ada's): certain combinations of what lives bring home join into a
// constellation of their own. A lost closeness, a letter without an answer and an unexpected reunion become
// "Homecoming". Once it has formed, it stays in the sky of the book for good.
//
// A memory is the strongest experience of a life that has returned to the Mind. Every constellation (here: asterism,
// to tell it from the constellations of the discoveries) asks for its memories in a fixed order; a memory that fits
// the next one takes its place in the sky as a single star, and with the last one the stars are joined and the
// constellation gets its name. Its shape belongs to this sky alone: every star lies where the life it came from puts
// it. Mirrors Gui/Asterisms.cs; the catalogue (asterisms.json) is shared with the Windows version.
import catalogue from '../asterisms.json' with { type: 'json' };
import { pair } from './lang.js';
import { symbolOf } from './dreams.js';

/** With this chance a memory that fits takes its place: the sky fills over days, not within an evening. */
export const CHANCE = .15;
const MOST = 2000;
const HUMAN = { alien: false };

let chance = () => 0;   // the book's chance(), handed over by it (the book needs this file, so it cannot be asked for here)
export const useChance = (f) => { chance = f; };

/** The asterisms of the catalogue: name, place in the sky, and the memories each is made of, in their order. */
export const ASTERISMS = Object.entries(catalogue).map(([id, a]) => {
  const parts = a.parts.map((p) => ({ title: pair(p.title), good: p.good === true, motifs: new Set(p.motifs) }));
  return { id, name: pair(a.name), at: { x: a.at[0], y: a.at[1] }, parts,
    /** Where the star of a memory lies: around the place of its asterism, turned and moved by the life it came from. */
    place(part, seed) {
      const key = id + '#' + part + '#' + seed;
      const angle = (chance(id, 1) + part / parts.length) * Math.PI * 2 + (chance(key, 2) - .5) * 1.5, away = .085 + .1 * chance(key, 3);
      return { x: a.at[0] + Math.cos(angle) * away * 1.15, y: a.at[1] + Math.sin(angle) * away };
    } };
});
export const asterismOf = (id) => ASTERISMS.find((a) => a.id === id) ?? null;

const stamp = (t) => { const p = (n) => String(n).padStart(2, '0'); return `${t.getFullYear()}-${p(t.getMonth() + 1)}-${p(t.getDate())}T${p(t.getHours())}:${p(t.getMinutes())}:${p(t.getSeconds())}`; };
const date = (s) => { const t = new Date(s); return Number.isNaN(t.getTime()) ? new Date() : t; };
const saved = (t) => (t ? [t.de, t.en] : undefined);
const text = (a) => (Array.isArray(a) && a.length >= 2 ? { de: String(a[0] ?? ''), en: String(a[1] ?? '') } : null);

/** The memories of a book that have found their place in the sky. */
export class Memories {
  constructor(book) {
    this.book = book;
    this.stars = [];   // { of, part, seed, at (Date), cycle, who, path, line }, in the order they found their place
    this.seen = 0;     // so many of them you have looked at already
  }
  /** How many of its memories an asterism has. */
  gathered(id) { let n = 0; for (const r of this.stars) if (r.of === id) n++; return n; }
  formed(a) { return this.gathered(a.id) >= a.parts.length; }
  /** The asterisms that have formed, in the order they did. */
  formedList() {
    const list = [];
    for (const r of this.stars) { const a = asterismOf(r.of); if (a && r.part === a.parts.length - 1 && this.formed(a)) list.push(a); }
    return list;
  }
  /** A memory takes its place as the next star of this asterism. */
  remember(a, life, line, cycle) {
    const r = { of: a.id, part: this.gathered(a.id), seed: life.lifeId, at: new Date(), cycle, who: life.name, path: life.isThis ? null : life.lifePath, line };
    this.stars.push(r);
    this.book.changes++;
    return r;
  }
  /** You have looked at the sky of the memories: nothing in it is new to you any more. */
  look() {
    if (this.seen === this.stars.length) return;
    this.seen = this.stars.length; this.book.changes++;
  }

  toJSON() {
    if (!this.stars.length) return null;
    return { seen: this.seen, stars: this.stars.map((r) => ({ of: r.of, part: r.part, seed: r.seed, at: stamp(r.at), cycle: r.cycle, who: saved(r.who), path: saved(r.path), line: saved(r.line) })) };
  }
  read(value) {
    if (!value || typeof value !== 'object' || Array.isArray(value)) return;
    // A memory of an asterism this version does not know is kept as it is (and not shown), so nothing gets lost.
    for (const e of Array.isArray(value.stars) ? value.stars : []) {
      if (!e || typeof e.of !== 'string' || !e.of || !Number.isInteger(e.part) || e.part < 0 || this.stars.length >= MOST) continue;
      if (this.stars.some((r) => r.of === e.of && r.part === e.part)) continue;
      this.stars.push({ of: e.of, part: e.part, seed: Number.isInteger(e.seed) ? e.seed : 0, at: date(e.at), cycle: Number.isInteger(e.cycle) ? Math.max(0, e.cycle) : 0, who: text(e.who), path: text(e.path), line: text(e.line) });
    }
    this.seen = Number.isInteger(value.seen) ? Math.min(Math.max(value.seen, 0), this.stars.length) : 0;
  }
}

/** The part of the scout that watches for memories (see book.js). */
export class MemoryWatch {
  constructor(scout) { this.scout = scout; }

  /** A life has returned to the Mind with its strongest experience: perhaps this memory takes a place in the sky. */
  ended(i, peak, line) {
    if (i.alien) return;
    const m = i.moments[peak], symbol = symbolOf(HUMAN, m), memories = this.scout.book.memories, stars = memories.stars;
    if (!symbol) return;
    // Of the asterisms whose next memory this could be, the one that has waited longest takes it. Not every such memory is taken.
    let takes = null, waited = Infinity;
    for (const a of ASTERISMS) {
      const have = memories.gathered(a.id);
      if (have >= a.parts.length || a.parts[have].good !== (m.good === true) || !a.parts[have].motifs.has(symbol)) continue;
      let last = -1;
      for (let k = stars.length - 1; k >= 0 && last < 0; k--) if (stars[k].of === a.id) last = k;
      if (last < waited) { waited = last; takes = a; }
    }
    if (!takes || chance(`${takes.id}#${i.lifeId}#${m.time}`, 13) >= CHANCE) return;
    const placed = memories.remember(takes, i, line, m.time);
    this.scout.life('mem.first', i, line, m.time);
    this.scout.placed?.(placed);
    if (!memories.formed(takes)) return;
    this.scout.life('mem.sky', i, line, m.time);
    this.scout.formed?.(takes);
  }
}
