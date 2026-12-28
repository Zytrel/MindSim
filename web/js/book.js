// The book of discoveries (an idea of Ada's): the Mind keeps whatever it brought forth for the first time. Every
// discovery becomes a small star in a sky that is almost empty at first, and over time the stars of one kind join
// into constellations. Nothing is scored and nothing has to be completed: the sky only shows what really happened,
// with the line, the reality and the moment it happened in. A sad life leaves its stars like a happy one.
//
// Mirrors Gui/Book.cs; the catalogue of what can be discovered (book.json) is shared with the Windows version.
// The book is kept in the browser (localStorage), so it is still there the next time the page is opened.
import { HelpBook } from './helpseen.js';
import catalogue from '../book.json' with { type: 'json' };
import { pair } from './lang.js';
import { plain } from './gift.js';
import { symbolOf } from './dreams.js';
import { Lights } from './lights.js';
import { Gallery, keeps, SHAPED } from './gallery.js';
import { WishBook, WishWatch } from './wishes.js';
import { Memories, MemoryWatch, useChance } from './asterisms.js';
import { Farness, FarWatch } from './expanses.js';
import { Heirlooms, HeirloomWatch, useChanceForHeirlooms } from './heirlooms.js';
import { Symphony, TuneWatch } from './symphony.js';
import { RareArchive, RareWatch } from './rare.js';
import { AbilityBook, AbilityWatch, handed } from './abilities.js';
import { UniverseBook, universeOf, stageOf } from './universe.js';

/** A number from 0 to 1 that belongs to a name, the same in both versions. */
export function chance(name, salt = 0) {
  let h = (2166136261 + salt * 97) >>> 0;
  for (let k = 0; k < name.length; k++) h = Math.imul(h ^ name.charCodeAt(k), 16777619) >>> 0;
  h ^= h >>> 15; h = Math.imul(h, 2246822519) >>> 0; h ^= h >>> 13;
  return (h & 0xffff) / 65536;
}

useChance(chance);
useChanceForHeirlooms(chance);

/** The constellations with their stars. A star has its place in the sky: x from −1.6 to 1.6, y from −0.9 to 0.9, y pointing down. */
export const SKY = [];
export const STARS = new Map();
for (const [id, entry] of Object.entries(catalogue)) {
  const n = entry.stars.length, group = { id, name: pair(entry.name), at: { x: entry.at[0], y: entry.at[1] }, radius: .065 * Math.sqrt(n), stars: [],
    rare: entry.rare === true };   // the quiet lights (see lights.js): rare stars that stand alone, joined by no lines
  // The stars of a constellation lie on a sunflower spiral, each a little off its place: no two overlap.
  const turn = chance(id) * Math.PI * 2;
  entry.stars.forEach(([star, title, x, y, meaning], k) => {
    const radius = group.radius * Math.sqrt((k + .5) / n), angle = turn + k * 2.39996;
    // A star can have a place of its own (third and fourth entry) and say what it was (fifth).
    const s = { id: star, title: pair(title), group, size: .7 + .6 * chance(star, 3), meaning: meaning ? pair(meaning) : null,
      x: y !== undefined ? x : group.at.x + Math.cos(angle) * radius + (chance(star, 1) - .5) * .03,
      y: y !== undefined ? y : group.at.y + Math.sin(angle) * radius + (chance(star, 2) - .5) * .03 };
    group.stars.push(s); STARS.set(star, s);
  });
  SKY.push(group);
}

const stamp = (t) => { const p = (n) => String(n).padStart(2, '0'); return `${t.getFullYear()}-${p(t.getMonth() + 1)}-${p(t.getDate())}T${p(t.getHours())}:${p(t.getMinutes())}:${p(t.getSeconds())}`; };
const saved = (t) => (t ? [t.de, t.en] : undefined);
const text = (a) => (Array.isArray(a) && a.length >= 2 ? { de: String(a[0] ?? ''), en: String(a[1] ?? '') } : null);

/** How often a symbol has visibly grown: the sheets that stay, up to the one in which it is found (News.cs, Grown). */
const grown = (count) => { let n = 0; for (let g = 1; g <= Math.min(count, SHAPED); g++) if (keeps(g)) n++; return n; };

export class Book {
  constructor() {
    this.found = [];          // the discoveries in the order they were made: { id, at (Date), cycle, who, path, line }
    this.byId = new Map();
    this.seen = 0;            // so many of them you have looked at already: the ones after that are new to you
    this.seenDrawings = new Map();
    this.looked = { gallery: 0, wishes: 0, universe: 0 };   // so much of the gallery (symbols), the wishes (come true) and the universe (step) you have looked at
    this.changes = 0;         // counts up with every change, so whoever keeps the book knows when to write it down
    // What another version of MindSim wrote into this book and this one does not know: stars of a newer catalogue
    // (each with the number of known discoveries that stood before it) and whole parts beside the discoveries.
    // They are kept as they are and written back at their place, so going back to an older version loses nothing.
    this.later = [];          // { before, seen, raw }
    this.beside = {};
    // The trail the lights need to look back (see lights.js): how many lives have ended while this book was kept,
    // with which symbol a life last left (by that count), and which two life paths have met (and when they last did).
    this.lives = 0;
    this.left = new Map();
    this.touched = new Map();
    this.trailChanges = 0;    // counts up when the trail changes: it is written down now and then, not with every life
    this.gallery = new Gallery(this);   // the sheets of the symbols and the favourites (see gallery.js)
    this.wishes = new WishBook(this);   // the wish the Mind carries and the ones that came true (see wishes.js)
    this.memories = new Memories(this); // the memories that found their place in the sky (see asterisms.js)
    this.far = new Farness(this);       // what lives have brought home, and the expanses that arose from it (see expanses.js)
    this.heirlooms = new Heirlooms(this);   // the memories given to the Mind and their journeys (see heirlooms.js)
    this.rare = new RareArchive(this);      // the rare realities that came home, with their whole lives (see rare.js)
    this.universe = new UniverseBook(this);   // the life paths gone, for the light of the personal universe (see universe.js)
    this.abilities = new AbilityBook(this);   // the experiences gathered for the abilities of the Mind (see abilities.js)
    this.help = new HelpBook(this);         // what has happened that the help has a card for (see helpseen.js)
    this.symphony = new Symphony(this);     // the tones the lives left, grown into a piece of music (see symphony.js)
  }

  /** A life has ended. With a symbol: how many lives ago a life last left with it (0: never before). */
  leave(symbol) {
    this.lives++; this.trailChanges++;
    if (symbol == null) return 0;
    const gap = this.left.has(symbol) ? this.lives - this.left.get(symbol) : 0;
    this.left.set(symbol, this.lives);
    return gap;
  }

  /** Lives of these two paths have met. True if lives of the same two paths had met before. */
  meet(path, other) {
    const key = path <= other ? path + '|' + other : other + '|' + path, before = this.touched.has(key);
    if (!before && this.touched.size >= 3000) {
      let oldest = null;
      for (const [k, at] of this.touched) if (oldest === null || at < this.touched.get(oldest)) oldest = k;
      this.touched.delete(oldest);
    }
    this.touched.set(key, this.lives);
    this.trailChanges++;
    return before;
  }
  get unseen() { return this.found.length - this.seen; }

  // ---- What is new in the parts of the book since you last looked (mirrors Gui/News.cs, the part "looked"): the
  // small star on the button of the book marks every place that holds something new, and goes out once it is looked at.
  /**
   * The symbols drawn anew so that one can see it, since you last looked at the gallery. Every sheet that stays is
   * such a step, up to the one in which the symbol is found. (this.seenDrawings keeps what you have looked at; the
   * things of the local AI, which only the Windows version draws, are carried along untouched.)
   */
  newDrawings() { return this.drawings().filter(([key, v]) => v > (this.seenDrawings.get(key) ?? -1)).map(([key]) => key); }
  drawings() { return [...this.gallery.drawn].filter(([, l]) => l.kept.length).map(([symbol, l]) => [symbol, grown(l.count)]); }
  get galleryNews() { return this.newDrawings().length > 0; }
  get wishesSeen() { return Math.min(this.looked.wishes, this.wishes.granted.length); }
  get wishNews() { return this.wishes.granted.length > this.looked.wishes; }
  /** How far the sky has become the Mind's own, in the four steps the book names (0: still plain). */
  get stage() { return stageOf(this.lives); }
  get universeNews() { return this.stage > this.looked.universe; }
  get memoryNews() { return this.memories.stars.length > this.memories.seen; }
  /** Some part of the book holds something you have not looked at. */
  get news() { return this.unseen > 0 || this.memoryNews || this.galleryNews || this.wishNews || this.universeNews; }
  /** You look at a part of the book: 1 the gallery, 2 the wishes, 4 the universe. */
  lookAt(part) {
    if (part === 1) {
      for (const [key, v] of this.drawings()) if (v > (this.seenDrawings.get(key) ?? -1)) { this.seenDrawings.set(key, v); this.changes++; }
      return;
    }
    const key = part === 2 ? 'wishes' : part === 4 ? 'universe' : null;
    if (!key) return;
    const now = part === 2 ? this.wishes.granted.length : Math.max(this.looked.universe, this.stage);
    if (this.looked[key] === now) return;
    this.looked[key] = now; this.changes++;
  }
  has(id) { return this.byId.has(id); }
  of(id) { return this.byId.get(id) ?? null; }

  /** Something happened for the first time. False if the book knows it already (or the catalogue does not). */
  discover(id, cycle = 0, who = null, path = null, line = null) {
    if (this.byId.has(id) || !STARS.has(id)) return false;
    const d = { id, at: new Date(), cycle, who, path, line };
    this.found.push(d); this.byId.set(id, d);
    this.changes++;
    return true;
  }

  /** You have opened the book: nothing in it is new to you any more. */
  look() {
    if (this.seen === this.found.length) return;
    this.seen = this.found.length; this.changes++;
  }

  /** The sky of this Mind, as its history has made it so far (see universe.js). */
  sky() { return universeOf(this, { STARS, SKY, chance }); }

  /** For every found star the earlier star of its constellation that lies nearest: the lines of the constellations. */
  lines() {
    const earlier = new Map(), lines = [];
    for (const d of this.found) {
      const star = STARS.get(d.id);
      if (star.group.rare) continue;
      let list = earlier.get(star.group);
      if (!list) earlier.set(star.group, list = []);
      let best = null, bestAway = Infinity;
      for (const o of list) {
        const s = STARS.get(o.id), away = (s.x - star.x) ** 2 + (s.y - star.y) ** 2;
        if (away < bestAway) { bestAway = away; best = o; }
      }
      if (best) lines.push([best, d]);
      list.push(d);
    }
    return lines;
  }

  toJSON() {
    const found = [];
    this.found.forEach((d, j) => {
      for (const l of this.later) if (l.before === j) found.push(l.raw);
      found.push({ id: d.id, at: stamp(d.at), cycle: d.cycle, who: saved(d.who), path: saved(d.path), line: saved(d.line) });
    });
    for (const l of this.later) if (l.before >= this.found.length) found.push(l.raw);
    const seen = this.seen + this.later.filter((l) => l.before < this.seen || (l.before === this.seen && l.seen)).length;
    return { version: 1, seen, found, ...this.more(), looked: { gallery: [...this.seenDrawings.keys()].filter((k) => !k.startsWith('thing:')).length, wishes: this.looked.wishes, universe: this.looked.universe,
      drawings: Object.fromEntries([...this.seenDrawings].sort(([a], [b]) => (a < b ? -1 : a > b ? 1 : 0))), adopt: this.adopt || undefined }, ...this.beside };
  }
  /** The parts of the book beside the discoveries: the trail of the lights, the gallery, the wishes and the memories. */
  more() {
    const more = {}, gallery = this.gallery.toJSON(), wishes = this.wishes.toJSON(), asterisms = this.memories.toJSON(), expanses = this.far.toJSON(), heirlooms = this.heirlooms.toJSON(), symphony = this.symphony.toJSON(), rare = this.rare.toJSON();
    if (this.lives || this.left.size || this.touched.size) more.trail = { lives: this.lives, symbols: Object.fromEntries(this.left), paths: Object.fromEntries(this.touched) };
    if (gallery) more.gallery = gallery;
    if (wishes) more.wishes = wishes;
    if (asterisms) more.asterisms = asterisms;
    if (expanses) more.expanses = expanses;
    if (heirlooms) more.heirlooms = heirlooms;
    if (symphony) more.symphony = symphony;
    const able = this.abilities.toJSON();
    if (able) more.abilities = able;
    const universe = this.universe.toJSON();
    if (universe) more.universe = universe;
    if (rare) more.rare = rare;
    more.help = this.help.toJSON();
    return more;
  }
  /** Reads such a part. False: this version does not know it, so it is kept as it is. */
  readMore(name, value) {
    if (name === 'gallery') { this.gallery.read(value); return true; }
    if (name === 'wishes') { this.wishes.read(value); return true; }
    if (name === 'asterisms') { this.memories.read(value); return true; }
    if (name === 'expanses') { this.far.read(value); return true; }
    if (name === 'heirlooms') { this.heirlooms.read(value); return true; }
    if (name === 'symphony') { this.symphony.read(value); return true; }
    if (name === 'abilities') { this.abilities.read(value); return true; }
    if (name === 'universe') { this.universe.read(value); return true; }
    if (name === 'rare') { this.rare.read(value); return true; }
    if (name === 'help') { this.help.read(value); return true; }
    if (name === 'looked') {
      const number = (n) => (Number.isInteger(n) ? Math.max(0, n) : 0);
      if (value && typeof value === 'object') { this.looked = { gallery: number(value.gallery), wishes: number(value.wishes), universe: number(value.universe) }; this.lookedRead = true;
        if (value.drawings && typeof value.drawings === 'object') {
          this.drawingsRead = true;
          for (const [key, v] of Object.entries(value.drawings)) if (Number.isInteger(v)) this.seenDrawings.set(key, v);
        }
        this.adopt = value.adopt === true;
      }
      return true;
    }
    if (name !== 'trail') return false;
    if (!value || typeof value !== 'object') return true;
    if (Number.isInteger(value.lives)) this.lives = Math.max(0, value.lives);
    const into = (part, list) => {
      if (!part || typeof part !== 'object') return;
      for (const [key, at] of Object.entries(part)) if (Number.isInteger(at) && list.size < 3000) list.set(key, Math.min(Math.max(at, 0), this.lives));
    };
    into(value.symbols, this.left); into(value.paths, this.touched);
    return true;
  }

  /**
   * Reads a book. An entry that cannot be read is skipped. Whatever a newer version wrote that this one does not
   * know (other stars, other parts) is kept as it is and written back: a book always opens, and nothing gets lost.
   */
  static read(data) {
    const book = new Book();
    if (!data || typeof data !== 'object' || Array.isArray(data)) return book;
    const seenFull = Number.isInteger(data.seen) ? Math.max(data.seen, 0) : 0;
    let seenKnown = 0;
    (Array.isArray(data.found) ? data.found : []).forEach((entry, at0) => {
      if (!entry || typeof entry.id !== 'string' || !entry.id || book.byId.has(entry.id)) return;
      if (!STARS.has(entry.id)) { if (book.later.length < 2000) book.later.push({ before: book.found.length, seen: at0 < seenFull, raw: entry }); return; }
      if (at0 < seenFull) seenKnown++;
      let at = new Date(entry.at);
      if (Number.isNaN(at.getTime())) at = new Date();
      const d = { id: entry.id, at, cycle: Number.isInteger(entry.cycle) ? entry.cycle : 0, who: text(entry.who), path: text(entry.path), line: text(entry.line) };
      book.found.push(d); book.byId.set(d.id, d);
    });
    book.seen = Math.min(seenKnown, book.found.length);
    for (const [name, value] of Object.entries(data))
      if (!['version', 'seen', 'found'].includes(name) && !book.readMore(name, value) && Object.keys(book.beside).length < 64) book.beside[name] = value;
    // A book from before the part "looked" holds no such news, and no count is beyond what is there.
    if (!book.lookedRead) book.looked = { gallery: 0, wishes: book.wishes.granted.length, universe: book.stage };
    if (!book.drawingsRead) {
      for (const [symbol, v] of book.drawings().slice(0, book.lookedRead ? book.looked.gallery : undefined)) book.seenDrawings.set(symbol, v);
      book.adopt = true;   // the Windows version does the same for the things of the local AI
    }
    book.looked.wishes = Math.min(book.looked.wishes, book.wishes.granted.length);
    book.help.settle();
    return book;
  }

  static KEY = 'mindsim-book';

  /** The book kept in this browser, or a new one if there is none that can be read. */
  static open() {
    // A book that cannot be read is put aside before a new one is written in its place: nothing is thrown away.
    let kept = null;
    try { kept = localStorage.getItem(Book.KEY); return Book.read(JSON.parse(kept)); }
    catch (e) { try { if (kept) localStorage.setItem(Book.KEY + '.unreadable', kept); } catch (e2) { /* then it cannot be helped */ } return new Book(); }
  }

  /** Writes the book down if it has changed since the last time. */
  /** A discovery is written down at once, the trail of the lights (which grows with every life) once a minute, or when asked to. */
  keep(now = false) {
    const trail = this.trailChanges !== (this.trailWritten ?? 0) && (now || Date.now() - (this.writtenAt ?? 0) > 60000);
    if (this.changes === this.written && !trail) return;
    this.written = this.changes; this.trailWritten = this.trailChanges; this.writtenAt = Date.now();
    try { localStorage.setItem(Book.KEY, JSON.stringify(this)); } catch (e) { /* storage may be blocked: then the book lasts as long as the page */ }
  }
}

const PHASES = ['', 'life.child', 'life.youth', 'life.adult', 'life.evening'];
const PLACES = { Street: 'place.street', Prison: 'place.prison', Seclusion: 'place.seclusion', Power: 'place.power', Addiction: 'place.addiction', Criminal: 'place.criminal' };
const KINDS = { light: 'life.light', dark: 'life.dark', turn: 'life.turn', alien: 'life.alien' };

/** Watches a Mind and writes into the book what happens there for the first time. */
export class Scout {
  constructor(mind, book) {
    this.book = book;
    this.made = null;   // called for every new discovery (the view lets it glow)
    this.came = null;   // called when a wish has come true
    this.placed = this.formed = null;   // called when a memory has found its place in the sky, and when a constellation has formed of them
    this.arose = null;   // called when an expanse has arisen far out
    this.lived = new Map();
    this.lights = new Lights(this, mind);
    this.wish = new WishWatch(this, mind, chance);
    this.memory = new MemoryWatch(this);
    this.farWatch = new FarWatch(this);
    this.heir = new HeirloomWatch(this, mind);
    this.tune = new TuneWatch(this);
    this.rareWatch = new RareWatch(this, mind);
    this.able = new AbilityWatch(this, mind);
    this.awoke = null;   // called when an ability of the Mind has awoken
    const computed = mind.onComputed, completed = mind.onCompleted, aborted = mind.onAborted, reported = mind.onReportedBack, echo = mind.onEcho;
    mind.onComputed = (i) => { computed?.(i); this.live(i); };
    mind.onCompleted = (i) => { completed?.(i); this.heir.home(i); this.ended(i); };
    mind.onAborted = (i) => { aborted?.(i); this.heir.home(i); this.lived.delete(i); this.lights.forget(i); this.wish.forget(i); };
    mind.onReportedBack = (f) => {
      reported?.(f);
      this.life('life.feedback', f.sender);
      // Whoever falls asleep with something on its mind dreams of it: of the strongest it has lived through.
      const moments = f.sender.moments;
      if (!f.sender.alien && moments.length) this.life('dream.first', f.sender, plain(moments[Math.min(f.sender.peak, moments.length - 1)].text));
    };
    mind.onEcho = (sender, target, hunch) => {
      echo?.(sender, target, hunch);
      this.able.echo();
      this.life('echo.first', target, hunch.thought);
      if (target.isThis) this.life('echo.you', target, hunch.thought);
      if (sender.isThis) this.life('echo.yours', target, hunch.thought);
      this.lights.echo(sender, target, hunch);
    };
  }

  /** The discovery of a reality: it is told with the name and the life path of that reality. */
  life(id, i, line = null, cycle = -1) {
    if (this.book.discover(id, cycle >= 0 ? cycle : i.subjectiveTime, i.name, i.isThis ? null : i.lifePath, line)) this.made?.(this.book.found.at(-1));
  }

  /** Something that does not belong to a reality (the Minds in the distance, the breath in unison). */
  note(id, who = null, line = null) {
    if (this.book.discover(id, 0, who, null, line)) this.made?.(this.book.found.at(-1));
  }

  /** A look at all realities together, after the Mind has computed (the quiet lights). */
  look() { this.wish.carry(); this.lights.look(); }

  /** A reality has just lived through a cycle: what is new in it since the last look. */
  live(i) {
    const was = this.lived.get(i) ?? { moments: 0, phase: 0, night: false, setting: 'Settled' };
    const now = { moments: i.moments.length, phase: i.phase, night: i.nightMode > 0, setting: i.setting }, moments = i.moments;
    this.lived.set(i, now);
    for (let k = Math.min(was.moments, moments.length); k < moments.length; k++) {
      this.lights.moment(i, k, was.moments);
      if (i.alien) continue;   // nobody can read what happens there
      const m = moments[k], line = plain(m.text);
      this.heir.lived(i, m);
      this.able.lived(i, m);
      // A decision made by the hand of whoever watches, and its late effects (see wings.js).
      if (m.wing?.byHand) {
        const far = !!m.origin && m.origin.lifeId !== i.lifeId;
        this.life(!m.wing.after ? 'wing.first' : far ? 'wing.far' : 'wing.after', i, line, m.time);
        if (m.wing.after) this.rippled?.(i, m, far);
      }
      if (m.origin && m.origin.lifeId !== i.lifeId && !m.wing && !handed(m)) {
        this.life('echo.true', i, line, m.time);
        if (m.text.motif) this.life('echo.shared', i, line, m.time);
        this.lights.fulfilled(i, m, line);
      }
      if (!(m.storyStart >= 0) || m.storyStart >= k) continue;
      // A story has gone on: count its parts back to the very first one.
      let first = m.storyStart, parts = 2;
      for (; parts < 9 && moments[first].storyStart >= 0 && moments[first].storyStart < first; parts++) first = moments[first].storyStart;
      this.life('story.two', i, line, m.time);
      if (parts >= 3) this.life('story.three', i, line, m.time);
      if (parts >= 4) this.life('story.four', i, line, m.time);
      if (!moments[first].good && m.good) this.life('story.mend', i, line, m.time);
      if (m.time - moments[first].time >= 20) this.life('story.long', i, line, m.time);
    }
    if (now.phase !== was.phase && i.hasPhases && !i.alien && now.phase >= 1 && now.phase <= 4) this.life(PHASES[now.phase], i, i.stage);
    if (now.night && !was.night) this.life('life.night', i);
    if (now.setting !== was.setting && PLACES[now.setting]) this.life(PLACES[now.setting], i, i.stage);
  }

  /** A life has found its result. */
  ended(i) {
    this.lived.delete(i);
    const peak = i.moments.length ? i.moments[Math.min(i.peak, i.moments.length - 1)] : null, core = peak ? plain(peak.text) : null;
    this.life('life.first', i, core);
    // The symbol of its strongest experience, the one its points of light gather into as it returns to the Mind:
    // every symbol becomes a star the first time a life leaves with it.
    const symbol = peak ? symbolOf(i, peak) : null;
    if (symbol) this.life('sym.' + symbol, i, core);
    if (symbol) this.book.gallery.draw(symbol, i, core);   // the gallery: the Mind draws the symbol once more
    this.lights.ended(i, i.alien ? null : symbol, core);
    if (core) this.wish.ended(i, Math.min(i.peak, i.moments.length - 1), core);
    if (core) this.memory.ended(i, Math.min(i.peak, i.moments.length - 1), core);
    this.farWatch.ended(i, symbol, core);
    this.tune.ended(i);
    this.rareWatch.ended(i);
    this.able.ended(i);
    // The path it went joins the light of the personal universe.
    if (!i.isThis && ['light', 'dark', 'turn', 'alien', 'belief'].includes(i.course.kind)) this.book.universe.walk(i.lifePath, i.course.kind, !!peak?.good);
    if (i.isThis) { this.life('life.own', i, core); return; }
    if (KINDS[i.course.kind]) this.life(KINDS[i.course.kind], i, core);
    if (i.subjectiveTime >= 85) this.life('life.long', i, core);
  }
}
