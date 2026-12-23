// Wishes to the Mind (an idea of Ada's): now and then you give the Mind a wish by choosing a small symbol ("I would
// like to see the sea"). The Mind carries one wish at a time. While it does, good events and life paths that fit the
// wish come a little more often (stories.js, lifepaths.js), nothing more: when, where and in which form the wish
// comes true stays open, and it may well come true in quite another reality than yours.
//
// A wish comes true when a life returns to the Mind whose strongest experience was a good one, shows a symbol of the
// wish and happened after the wish was given: the life brings the wish home. It is kept in the book of discoveries
// with the line it came true in. Mirrors Gui/Wishes.cs; the catalogue (wishes.json) is shared with the Windows version.
import catalogue from '../wishes.json' with { type: 'json' };
import { pair } from './lang.js';
import { symbolOf } from './dreams.js';

export { LEAN, PATH_LEAN } from './stories.js';
/** With this chance a life that could bring the wish home does: when, where and in which form it comes true stays open. */
export const CHANCE = .2;
const MOST = 300;

const HUMAN = { alien: false };
/** The wishes of the catalogue: sign, sentence, the symbols it can come true in, and the life paths that fit it. */
export const WISHES = Object.entries(catalogue).map(([id, w]) => {
  const motifs = new Set(w.motifs), without = w.without ?? [];
  return { id, icon: w.icon, text: pair(w.text), motifs, paths: new Set(w.paths),
    /** Whether a line shows a symbol of this wish (and says none of the words that would turn the wish around). */
    fits: (text) => motifs.has(symbolOf(HUMAN, { text })) && !(without.length && without.some((word) => text.en.toLowerCase().includes(word))) };
});
export const wishOf = (id) => WISHES.find((w) => w.id === id) ?? null;

const stamp = (t) => { const p = (n) => String(n).padStart(2, '0'); return `${t.getFullYear()}-${p(t.getMonth() + 1)}-${p(t.getDate())}T${p(t.getHours())}:${p(t.getMinutes())}:${p(t.getSeconds())}`; };
const date = (s) => { const t = new Date(s); return Number.isNaN(t.getTime()) ? new Date() : t; };
const saved = (t) => (t ? [t.de, t.en] : undefined);
const text = (a) => (Array.isArray(a) && a.length >= 2 ? { de: String(a[0] ?? ''), en: String(a[1] ?? '') } : null);
const number = (n) => (Number.isInteger(n) ? Math.max(0, n) : 0);

/** The wishes of a book: the one the Mind carries, and the ones that came true. */
export class WishBook {
  constructor(book) {
    this.book = book;
    this.carried = null;   // { id, at (Date), lives }: the wish the Mind carries, since when, and how many lives had ended when it was given
    this.granted = [];     // { id, at, came, lives, cycle, who, path, line }, the first one first
  }
  /** How many lives have ended since the wish was given. */
  get livesSince() { return this.carried ? Math.max(0, this.book.lives - this.carried.lives) : 0; }

  /** You give the Mind a wish. False while it still carries one. */
  give(id) {
    if (this.carried || !wishOf(id)) return false;
    this.carried = { id, at: new Date(), lives: this.book.lives };
    this.book.changes++;
    return true;
  }
  /** You take the wish back: the Mind no longer carries it. */
  letGo() {
    if (!this.carried) return;
    this.carried = null;
    this.book.changes++;
  }
  /** The wish has come true in this life. */
  come(life, line, cycle) {
    const c = this.carried;
    if (!c) return null;
    const g = { id: c.id, at: c.at, came: new Date(), lives: this.livesSince, cycle, who: life.name, path: life.isThis ? null : life.lifePath, line };
    if (this.granted.length >= MOST) { this.granted.shift(); if (this.book.looked.wishes > 0) this.book.looked.wishes--; }
    this.granted.push(g);
    this.carried = null;
    this.book.changes++;
    return g;
  }

  toJSON() {
    if (!this.carried && !this.granted.length) return null;
    const c = this.carried;
    return { ...(c ? { open: { id: c.id, at: stamp(c.at), lives: c.lives } } : {}),
      came: this.granted.map((g) => ({ id: g.id, at: stamp(g.at), came: stamp(g.came), lives: g.lives, cycle: g.cycle, who: saved(g.who), path: saved(g.path), line: saved(g.line) })) };
  }
  read(value) {
    if (!value || typeof value !== 'object' || Array.isArray(value)) return;
    // A wish of a newer version that this one does not know stays what it is: it is carried, shown by its name, and can be let go.
    const open = value.open;
    if (open && typeof open === 'object' && typeof open.id === 'string' && open.id)
      this.carried = { id: open.id, at: date(open.at), lives: Math.min(number(open.lives), this.book.lives) };
    for (const e of Array.isArray(value.came) ? value.came : []) {
      if (!e || typeof e.id !== 'string' || !e.id || this.granted.length >= MOST) continue;
      this.granted.push({ id: e.id, at: date(e.at), came: date(e.came), lives: number(e.lives), cycle: number(e.cycle), who: text(e.who), path: text(e.path), line: text(e.line) });
    }
  }
}

/** The part of the scout that watches for the wish (see book.js): what comes after the wish was given can let it come true. */
export class WishWatch {
  constructor(scout, mind, chance) {
    this.scout = scout; this.mind = mind; this.chance = chance;
    this.now = null;
    this.before = new Map();   // life → how many moments it had lived through when the wish was given
    this.carry();
  }
  get wishes() { return this.scout.book.wishes; }

  /** A life has returned to the Mind with its strongest experience: perhaps it brings the wish home. */
  ended(i, peak, line) {
    const since = this.before.get(i) ?? 0;
    this.before.delete(i);
    const c = this.wishes.carried, wish = c && wishOf(c.id);
    if (!wish || i.alien || !line) return;
    const m = i.moments[peak];
    if (!m.good || peak < since || !wish.fits(m.text)) return;
    // Not every such life is the one.
    if (CHANCE < 1 && this.chance(`${c.id}#${i.lifeId}#${m.time}`, 11) >= CHANCE) return;
    const came = this.wishes.come(i, line, m.time);
    if (!came) return;
    i.tell({ de: `bringt dem Geist einen Wunsch nach Hause: „${wish.text.de}“`, en: `brings a wish home to the Mind: “${wish.text.en}”` });
    this.scout.life('wish.first', i, line, m.time);
    if (i.isThis) this.scout.life('wish.own', i, line, m.time);
    this.scout.came?.(came);
  }
  forget(i) { this.before.delete(i); }

  /** The Mind leans to the wish of the book it is watched with. A wish that is new counts from now on. */
  carry() {
    if (this.now !== this.wishes.carried) {
      this.now = this.wishes.carried;
      this.before.clear();
      if (this.now) for (const i of this.mind.active) this.before.set(i, i.moments.length);
    }
    const wish = this.now ? wishOf(this.now.id) : null;
    if (this.mind.wish !== wish) this.mind.wish = wish;
  }
}
