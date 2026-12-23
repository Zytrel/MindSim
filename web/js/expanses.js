// The unknown expanses (an idea of Ada's): the more varied the experiences of the Mind become, the more the infinity
// changes. Far out new nebulae arise, unusual formations of stars, and groups of minds nobody knew of. Some show
// themselves only once certain combinations of experiences have been gathered. So zooming out stays worth a look.
//
// An experience is what a life brings home: the symbol of its strongest experience, whether that was a good or a hard
// one, and the kind of path it went. The book keeps a tally of them. Every expanse of the catalogue says what it
// takes; once all of it has come home, it arises and stays for good. Nothing is scored, nothing shows how many there
// could be, and the hard experiences count like the bright ones. Mirrors Gui/Expanses.cs; the catalogue
// (expanses.json) is shared with the Windows version.
import catalogue from '../expanses.json' with { type: 'json' };
import { pair } from './lang.js';

/** So many lives come home between two expanses at least: the infinity changes slowly. */
export const REST = 20;
const MOST = 999999;
/** The discovery every kind of life leaves in the book (an older book knows the kinds only from these). */
const STAR_OF = { light: 'life.light', dark: 'life.dark', turn: 'life.turn', alien: 'life.alien', belief: 'life.belief' };

/** What can arise far out: nebulae, formations of stars ("stars") and groups of minds ("minds"). */
export const EXPANSES = Object.entries(catalogue).map(([id, e], index) => {
  const angle = e.at[0] * Math.PI / 180, tint = e.tint.map((c) => c / 255);
  return { id, index, kind: e.kind, shape: e.shape ?? '', count: e.count ?? 0, name: pair(e.name), text: pair(e.text), size: e.size,
    at: { x: e.at[1] * Math.cos(angle), y: e.at[2], z: e.at[1] * Math.sin(angle) }, tint, tint2: e.tint2 ? e.tint2.map((c) => c / 255) : tint,
    variety: e.variety ?? 0, shade: e.shade ?? 0, depth: Math.max(1, e.depth ?? 1), times: Math.max(1, e.times ?? 1), kinds: e.kinds ?? [],
    needs: (e.needs ?? []).map((n) => ({ motifs: new Set(n.motifs), good: n.good ?? null })) };
});
export const expanseOf = (id) => EXPANSES.find((e) => e.id === id) ?? null;

const stamp = (t) => { const p = (n) => String(n).padStart(2, '0'); return `${t.getFullYear()}-${p(t.getMonth() + 1)}-${p(t.getDate())}T${p(t.getHours())}:${p(t.getMinutes())}:${p(t.getSeconds())}`; };
const date = (s) => { const t = new Date(s); return Number.isNaN(t.getTime()) ? new Date() : t; };
const saved = (t) => (t ? [t.de, t.en] : undefined);
const text = (a) => (Array.isArray(a) && a.length >= 2 ? { de: String(a[0] ?? ''), en: String(a[1] ?? '') } : null);
const count = (n) => (Number.isInteger(n) ? Math.min(Math.max(n, 0), MOST) : 0);

/** The tally of what lives have brought home, and the expanses that have arisen from it. */
export class Farness {
  constructor(book) {
    this.book = book;
    this.tally = new Map();   // symbol → [as a good experience, as a hard one]
    this.kinds = new Map();   // kind of life path → how many came home
    this.arisen = [];         // { id, at (Date), lives, cycle, who, path, line, seen }, in the order they arose
  }
  has(id) { return this.arisen.some((a) => a.id === id); }
  /** One has arisen that you have not watched yet. */
  get unseen() { return this.arisen.some((a) => !a.seen && expanseOf(a.id)); }
  brought(symbol) { return this.tally.get(symbol) ?? [0, 0]; }

  /** A life has come home: its strongest experience and the kind of path it went join the tally. */
  experience(symbol, good, kind) {
    if (symbol != null) { const [g, h] = this.brought(symbol); this.tally.set(symbol, good ? [Math.min(g + 1, MOST), h] : [g, Math.min(h + 1, MOST)]); }
    if (kind != null) this.kinds.set(kind, Math.min((this.kinds.get(kind) ?? 0) + 1, MOST));
    if (symbol != null || kind != null) this.book.changes++;
  }

  /** How many different experiences the Mind knows, each from so many lives at least. What the book held before it kept the tally counts once. */
  variety(times = 1) {
    let n = 0;
    for (const [g, h] of this.tally.values()) if (g + h >= times) n++;
    if (times <= 1) for (const d of this.book.found) if (d.id.startsWith('sym.') && d.id !== 'sym.alien' && !this.tally.has(d.id.slice(4))) n++;
    return n;
  }
  /** How many different hard experiences it knows. */
  shade(times = 1) { let n = 0; for (const [, h] of this.tally.values()) if (h >= times) n++; return n; }

  knows(need, times) {
    let sum = 0;
    for (const m of need.motifs) {
      const [g, h] = this.brought(m);
      sum += need.good === true ? g : need.good === false ? h : g + h > 0 ? g + h : this.book.has('sym.' + m) ? 1 : 0;
    }
    return sum >= times;
  }
  knowsKind(kind, times = 1) { return Math.max(this.kinds.get(kind) ?? 0, STAR_OF[kind] && this.book.has(STAR_OF[kind]) ? 1 : 0) >= times; }

  /** All this expanse takes has come home (every sort of experience as often as it asks for). */
  met(e) {
    return this.variety(e.depth) >= e.variety && this.shade(e.depth) >= e.shade && e.kinds.every((k) => this.knowsKind(k, e.times)) && e.needs.every((n) => this.knows(n, e.times));
  }

  /** The next expanse that can arise now, if the infinity has rested long enough since the last one. */
  due() {
    if (this.arisen.length && this.book.lives - this.arisen.at(-1).lives < REST) return null;
    for (const e of EXPANSES) if (!this.has(e.id) && this.met(e)) return e;
    return null;
  }

  arise(e, life, line, cycle) {
    const a = { id: e.id, at: new Date(), lives: this.book.lives, cycle, who: life?.name ?? null, path: !life || life.isThis ? null : life.lifePath, line, seen: false };
    this.arisen.push(a);
    this.book.changes++;
    return a;
  }

  /** You have watched this expanse arise. */
  watched(a) {
    if (a.seen) return;
    a.seen = true; this.book.changes++;
  }

  toJSON() {
    if (!this.tally.size && !this.kinds.size && !this.arisen.length) return null;
    const sorted = (map) => Object.fromEntries([...map].sort(([a], [b]) => (a < b ? -1 : a > b ? 1 : 0)));
    return { tally: sorted(this.tally), kinds: sorted(this.kinds),
      arisen: this.arisen.map((a) => ({ id: a.id, at: stamp(a.at), lives: a.lives, cycle: a.cycle, seen: a.seen ? true : undefined, who: saved(a.who), path: saved(a.path), line: saved(a.line) })) };
  }
  read(value) {
    if (!value || typeof value !== 'object' || Array.isArray(value)) return;
    if (value.tally && typeof value.tally === 'object')
      for (const [symbol, n] of Object.entries(value.tally))
        if (symbol && this.tally.size < 400 && Array.isArray(n) && n.length >= 2 && count(n[0]) + count(n[1]) > 0) this.tally.set(symbol, [count(n[0]), count(n[1])]);
    if (value.kinds && typeof value.kinds === 'object')
      for (const [kind, n] of Object.entries(value.kinds)) if (kind && this.kinds.size < 40 && count(n) > 0) this.kinds.set(kind, count(n));
    // An expanse this version does not know is kept as it is (and not shown), so nothing gets lost.
    for (const e of Array.isArray(value.arisen) ? value.arisen : []) {
      if (!e || typeof e.id !== 'string' || !e.id || this.arisen.length >= 400 || this.has(e.id)) continue;
      this.arisen.push({ id: e.id, at: date(e.at), lives: Number.isInteger(e.lives) ? Math.max(0, e.lives) : 0, cycle: Number.isInteger(e.cycle) ? Math.max(0, e.cycle) : 0,
        who: text(e.who), path: text(e.path), line: text(e.line), seen: e.seen === true });
    }
  }
}

/** The part of the scout that watches what comes home (see book.js). */
export class FarWatch {
  constructor(scout) { this.scout = scout; }

  /** A life has come home: what it brings joins the tally, and perhaps something arises far out from it. */
  ended(i, symbol, core) {
    const far = this.scout.book.far, alien = i.alien || symbol === 'alien';
    const m = i.moments.length ? i.moments[Math.min(i.peak, i.moments.length - 1)] : null;
    const kind = i.isThis ? null : STAR_OF[i.course.kind] ? i.course.kind : null;
    if (alien) symbol = null;
    far.experience(symbol ?? null, m?.good === true, kind);
    const e = far.due();
    if (!e) return;
    // The life is named with it if it brought some of what the expanse took: one of its experiences, or its kind of path.
    const brought = (symbol != null && m != null && e.needs.some((n) => n.motifs.has(symbol) && (n.good === null || n.good === (m.good === true))))
      || (kind != null && e.kinds.includes(kind)) || (symbol != null && !e.needs.length && !e.kinds.length);
    const arose = far.arise(e, brought ? i : null, brought && !alien ? core : null, brought && m ? m.time : 0);
    if (brought) i.tell({ de: 'lässt in der Ferne etwas Neues entstehen', en: 'lets something new arise in the distance' });
    this.scout.life('far.first', i, alien ? null : core, m?.time ?? -1);
    if (e.kind === 'minds') this.scout.life('far.minds', i, alien ? null : core, m?.time ?? -1);
    this.scout.arose?.(e, arose);
  }
}
