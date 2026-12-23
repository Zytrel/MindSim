// The most precious gift (an idea of Ada's): now and then you choose a memory the Mind is to pass on to a future
// life. Many lives later a child hums exactly that melody, draws the same picture or tells that story, without knowing
// where it has it from. When that life has come home, the memory wanders on to a child of a later generation.
//
// The memory is chosen in the Afterglow: a moment of a life that has returned. The book keeps it with its journey
// (the part "heirlooms"): the life it came from and every life that carried it since. In the Afterglow the stars of
// a journey are joined by golden arcs that can be followed like the quantum echoes. One memory at a time is on its
// first way; nothing is scored. Mirrors Gui/Heirlooms.cs.
import { plain } from './gift.js';
import { symbolOf } from './dreams.js';

/** So many lives come home before a memory comes up again. */
export const REST = 60;
/** How likely a good moment of a childhood is the one, once the memory has rested. */
export const CHANCE = .0025;
/** Only the newest memories still wander; the older ones have found their rest. */
export const WANDERING = 6;
const MOST_STEPS = 200, MOST = 60;
/** So many lives of the journeys stay in the Afterglow of this page beside the newest ones. */
export const KEPT_LIVES = 12;
const SOUNDS = new Set(['melody', 'guitar', 'voice', 'wave', 'phone']);
const HUMAN = { alien: false };
let chance = () => 1;
export const useChanceForHeirlooms = (f) => { chance = f; };

const stamp = (t) => { const p = (n) => String(n).padStart(2, '0'); return `${t.getFullYear()}-${p(t.getMonth() + 1)}-${p(t.getDate())}T${p(t.getHours())}:${p(t.getMinutes())}:${p(t.getSeconds())}`; };
const date = (s) => { const t = new Date(s); return Number.isNaN(t.getTime()) ? new Date() : t; };
const saved = (t) => (t ? [t.de, t.en] : undefined);
const text = (a) => (Array.isArray(a) && a.length >= 2 ? { de: String(a[0] ?? ''), en: String(a[1] ?? '') } : null);

/** What the child does with the memory: it hums it, draws it or tells it, by the picture the memory has. */
export function heirloomLine(h) {
  const line = h.journey[0].line;
  const made = h.symbol != null && SOUNDS.has(h.symbol)
    ? { de: `Summt eine Melodie, die es nie gehört hat: ‚${line.de}‘`, en: `Hums a melody it has never heard: ‘${line.en}’` }
    : h.symbol != null
      ? { de: `Zeichnet ein Bild, das es nie gesehen hat: ‚${line.de}‘`, en: `Draws a picture it has never seen: ‘${line.en}’` }
      : { de: `Erzählt eine Geschichte, die es nie erlebt hat: ‚${line.de}‘`, en: `Tells a story it never lived: ‘${line.en}’` };
  // It shows the very picture of the memory it comes from.
  if (h.symbol != null) made.motif = h.symbol;
  return made;
}

/** True if this moment of the life a step names is that step (the first one may still carry what the log added to it). */
export const isStation = (s, k, m) => s.cycle === m.time && (s.line.en === m.text.en || (k === 0 && s.line.en === plain(m.text).en));

/** The memories given to the Mind, each with its journey: { symbol, good, held, journey: [{ life, cycle, at, lives, who, path, line }] }. */
export class Heirlooms {
  constructor(book) {
    this.book = book;
    this.all = [];
    this.news = false;   // one has been passed on that you have not looked for yet
  }
  /** The one that is still on its way to its first child (only one at a time). */
  get waiting() { const h = this.all.at(-1); return h && h.journey.length === 1 ? h : null; }

  /** The station of a journey this moment of a life is: { of, step }, or null. */
  at(lifeId, m) {
    for (const h of this.all)
      for (let k = 0; k < h.journey.length; k++) {
        const s = h.journey[k];
        if (s.life === lifeId && isStation(s, k, m)) return { of: h, step: k };
      }
    return null;
  }

  /** You give this moment of a returned life to the Mind. Null: it cannot be given (another one is still waiting, or nobody can read it). */
  entrust(star, moment) {
    if (this.waiting || star.alien || moment < 0 || moment >= star.events.length || this.all.length >= MOST) return null;
    const m = star.events[moment];
    if (this.at(star.lifeId, m)) return null;
    const h = { symbol: symbolOf(HUMAN, m), good: m.good === true, held: 0, journey: [] };
    // Only the memory itself is passed on, not what the log added to it (the premonition it fulfilled).
    const core = plain(m.text), line = { de: core.de, en: core.en };
    if (h.symbol != null) line.motif = h.symbol;
    h.journey.push({ life: star.lifeId, cycle: m.time, at: new Date(), lives: this.book.lives, who: star.reality ?? null, path: star.isThis ? null : star.lifePath ?? null, line });
    this.all.push(h);
    this.book.changes++;
    return h;
  }

  /** The memory that is still waiting is taken back. */
  takeBack() {
    const h = this.waiting;
    if (!h) return false;
    this.all.splice(this.all.indexOf(h), 1);
    this.book.changes++;
    return true;
  }

  /** Asked for a good moment of a childhood: is it the one in which a memory comes up? Then { of, line }. */
  passOn(child) {
    if (!this.all.length || this.all.some((h) => h.held === child.lifeId)) return null;
    for (let k = this.all.length - 1; k >= 0 && k >= this.all.length - WANDERING; k--) {
      const h = this.all[k];
      if (h.held !== 0 || this.book.lives - h.journey.at(-1).lives < REST || h.journey.length >= MOST_STEPS) continue;
      if (chance(`${k}#${child.lifeId}#${child.subjectiveTime}#${child.moments.length}`, 17) >= CHANCE) continue;
      const line = heirloomLine(h);
      h.journey.push({ life: child.lifeId, cycle: child.subjectiveTime, at: new Date(), lives: this.book.lives, who: child.name, path: child.lifePath, line });
      h.held = child.lifeId;
      this.news = true;
      this.book.changes++;
      return { of: h, line };
    }
    return null;
  }

  /** The life that carried a memory has come home (or broke off): the memory is free to wander on. */
  comeHome(lifeId) {
    for (const h of this.all) if (h.held === lifeId) { h.held = 0; this.book.changes++; }
  }
  /** After the book was read: a memory whose carrier is not running any more is free again. */
  settle(running) {
    for (const h of this.all) if (h.held !== 0 && !running(h.held)) { h.held = 0; this.book.changes++; }
  }
  /** You have opened the Afterglow: what was passed on is not news any more. */
  look() { if (this.news) { this.news = false; this.book.changes++; } }

  toJSON() {
    if (!this.all.length) return null;
    return { news: this.news ? true : undefined, all: this.all.map((h) => ({ symbol: h.symbol ?? undefined, good: h.good, held: h.held || undefined,
      steps: h.journey.map((s) => ({ life: s.life, cycle: s.cycle, at: stamp(s.at), lives: s.lives, who: saved(s.who), path: saved(s.path), line: saved(s.line) })) })) };
  }
  read(value) {
    if (!value || typeof value !== 'object' || !Array.isArray(value.all)) return;
    this.news = value.news === true;
    for (const e of value.all) {
      if (this.all.length >= MOST) break;
      if (!e || typeof e !== 'object' || !Array.isArray(e.steps)) continue;
      const h = { symbol: typeof e.symbol === 'string' ? e.symbol : null, good: e.good === true, held: Number.isInteger(e.held) ? Math.max(0, e.held) : 0, journey: [] };
      for (const s of e.steps) {
        const line = text(s?.line);
        if (!line || h.journey.length >= MOST_STEPS || !Number.isInteger(s.life) || !Number.isInteger(s.cycle)) continue;
        if (h.symbol != null) line.motif = h.symbol;
        h.journey.push({ life: s.life, cycle: s.cycle, at: date(s.at), lives: Number.isInteger(s.lives) ? Math.max(0, s.lives) : 0, who: text(s.who), path: text(s.path), line });
      }
      if (h.journey.length) this.all.push(h);
    }
  }
}

/** The part of the scout that carries the memories into the lives (see book.js). */
export class HeirloomWatch {
  constructor(scout, mind) {
    this.scout = scout; this.mind = mind;
    this.passed = null;    // called when a memory has been passed on to a child (the view lets it be noticed, quietly)
    this.passing = null;
    const heirlooms = scout.book.heirlooms;
    const running = (id) => mind.active.some((a) => a.lifeId === id);
    mind.gift = (child) => {
      heirlooms.settle(running);   // a memory whose carrier is gone (the book came from another world) is free again
      const gift = heirlooms.passOn(child);
      if (!gift) return null;
      this.passing = gift.of;
      return gift.line;
    };
  }

  /** The moment has happened: the book notes what is new about it. */
  lived(i, m) {
    const h = this.passing;
    if (!h || h.held !== i.lifeId || h.journey.at(-1).cycle !== m.time || h.journey.at(-1).line.en !== m.text.en) return;
    this.passing = null;
    const line = plain(m.text);
    this.scout.life('heir.child', i, line, m.time);
    if (h.journey.length >= 4) this.scout.life('heir.on', i, line, m.time);
    this.passed?.(h, i, m);
  }

  /** A life has come home or broke off: its star stays in the Afterglow while it is a station of a journey. */
  home(i) {
    const heirlooms = this.scout.book.heirlooms;
    heirlooms.comeHome(i.lifeId);
    const star = this.mind.archive.find((s) => s.lifeId === i.lifeId);
    if (star && heirlooms.all.some((h) => h.journey.some((s, k) => s.life === i.lifeId && star.events.some((m) => isStation(s, k, m))))) this.keep(star);
  }
  keep(star) {
    star.heirloom = true;
    const kept = this.mind.archive.filter((s) => s.heirloom);
    for (const old of kept.slice(KEPT_LIVES)) old.heirloom = false;   // the archive holds the newest first
  }

  /** You have given a memory to the Mind (the Afterglow calls this). */
  entrust(star, moment) {
    const h = this.scout.book.heirlooms.entrust(star, moment);
    if (!h) return null;
    this.keep(star);
    this.scout.note('heir.given', h.journey[0].who, h.journey[0].line);
    return h;
  }
}
