// Evolutionary abilities (an idea of Ada's): with growing experience the Mind discovers new ways to express itself.
//
//   Memory          earlier experiences come up in dreams
//   Empathy         realities sense the mood of other realities
//   Foresight       premonitions reach far ahead
//   Harmony         the tones of lives that come home complement each other
//   Imagination     two known symbols join into a new picture
//   Connectedness   a story goes on in another reality
//   Creative power  figures of a completely new kind arise
//
// Each one develops through fitting experiences (the book of discoveries counts them), so how soon it awakes depends
// on the history of this Mind. There are no points and no levels: an ability sleeps, and one day it is awake. From
// then on something can happen in the world that could not happen before. Nothing here is better or worse for a sad
// life than for a happy one.
//
// Mirrors Gui/Abilities.cs and Gui/AbilityWatch.cs; the catalogue (abilities.json) is shared with the Windows version.
import catalogue from '../abilities.json' with { type: 'json' };
import { pair, txt, both } from './lang.js';
import { symbolOf } from './dreams.js';
import { plain } from './gift.js';
import bookCatalogue from '../book.json' with { type: 'json' };

export const ABILITIES = Object.entries(catalogue.abilities).map(([id, a]) => ({ id, name: pair(a.name), can: pair(a.can), from: pair(a.from), needs: a.needs }));
export const abilityOf = (id) => ABILITIES.find((a) => a.id === id) ?? null;
/** The symbols that sound (they feed the harmony). */
export const SOUNDS = new Set(catalogue.sounds);
/** How often the effects come (see abilities.json). */
export const ABLE = { dream: catalogue.dream, feel: catalogue.feel, mood: catalogue.mood, far: catalogue.far, ahead: catalogue.ahead,
  imagine: catalogue.imagine, pass: catalogue.pass, create: catalogue.create, rest: 6 };

const HUMAN = { alien: false };
const rnd = Math.random;
const clamp = (x, a, b) => Math.min(b, Math.max(a, x));
const pick = (list) => list[Math.floor(rnd() * list.length)];

/** The motif of a picture imagined from two symbols ("bird+tree"), and of a figure of a new kind ("made:4711"). */
export const imagined = (a, b) => a + '+' + b;
export const made = (seed) => 'made:' + seed;
/** This moment goes on with a story that began in another reality (its origin says where). */
export const handed = (m) => m.storyStart === -2;

/**
 * The strokes of a figure of a completely new kind: a few strokes of a hand, repeated by a symmetry (mirrored like
 * a crystal, or turned like a windmill), so no two are alike and none looks like a thing of the world. On the sheet
 * of the symbols (−9 to 9, whole numbers). The same in both versions.
 */
export function madePaths(seed) {
  let state = (Math.imul(seed, 2654435761 | 0) + 12345) >>> 0;
  const next = (n) => { state = (Math.imul(state, 1664525) + 1013904223) >>> 0; return (state >>> 8) % n; };
  const kind = next(3), strokes = 2 + next(2), first = [], corners = [];
  for (let s = 0; s < strokes; s++) {
    const n = 3 + next(2), path = [];
    // The figure holds together: the first stroke starts on its axis (a windmill's in its middle), every further
    // one at a corner that is there already.
    const from = s === 0 ? 0 : next(corners.length), start = next(4);
    let x = s === 0 ? 0 : corners[from][0], y = s === 0 ? (kind === 1 ? 0 : start) : corners[from][1];
    for (let k = 0; k < n; k++) {
      path.push(x, y);
      corners.push([x, y]);
      let dx = next(8) - 2; const dy = next(8) - 2;
      if (dx === 0 && dy === 0) dx = 2;
      x = clamp(x + dx, 0, 9); y = clamp(y + dy, 0, 9);
    }
    first.push(path);
  }
  // Every figure fills its sheet: the farthest corner lies at 8.
  const reach = Math.max(1, ...corners.map((c) => Math.max(c[0], c[1])));
  if (reach !== 8) for (const path of first) for (let k = 0; k < path.length; k++) path[k] = Math.floor((path[k] * 16 + reach) / (2 * reach));
  const turn = (p, quarter) => {
    const q = [];
    for (let k = 0; k < p.length; k += 2) {
      const x = p[k], y = p[k + 1];
      if (quarter === 1) q.push(-y, x); else if (quarter === 2) q.push(-x, -y); else if (quarter === 3) q.push(y, -x); else q.push(x, y);
    }
    return q.map((c) => c + 0);   // no negative zero
  };
  const flip = (p, fx, fy) => p.map((c, k) => (k % 2 === 0 ? (fx ? -c : c) : (fy ? -c : c)) + 0);
  const all = [];
  for (const p of first) {
    if (kind === 0) all.push(p, flip(p, true, false), flip(p, false, true), flip(p, true, true));          // a crystal: mirrored both ways
    else if (kind === 1) for (let q = 0; q < 4; q++) all.push(turn(p, q));                                  // a windmill: turned by quarters
    else all.push(p, flip(p, true, false), turn(p, 2), flip(turn(p, 2), true, false));                     // a blossom: mirrored and turned over
  }
  return all;
}

/** The points of light of a figure: they gather on the corners of its strokes, and on the middle of the long lines. */
export function pointsOf(paths) {
  const points = [], has = new Set();
  const point = (x, y) => { const key = x + ',' + y; if (points.length < 72 && !has.has(key)) { has.add(key); points.push(x, y); } };
  for (const path of paths) for (let j = 0; j + 1 < path.length; j += 2) point(path[j], path[j + 1]);
  for (const path of paths)
    for (let j = 2; j + 1 < path.length; j += 2)
      if (Math.abs(path[j] - path[j - 2]) + Math.abs(path[j + 1] - path[j - 1]) >= 6)
        point(Math.trunc((path[j] + path[j - 2]) / 2), Math.trunc((path[j + 1] + path[j - 1]) / 2));
  return points;
}

/** The name of a symbol as the book of discoveries has it ("the wave"), not at the start of a sentence. */
const symbolTitles = new Map(Object.values(bookCatalogue).flatMap((group) => group.stars).filter((row) => row[0].startsWith('sym.')).map((row) => [row[0].slice(4), pair(row[1])]));
function symbolTitle(symbol) {
  const title = symbolTitles.get(symbol);
  if (!title) return txt(symbol, symbol);
  const low = (s) => (s.length > 0 ? s[0].toLowerCase() + s.slice(1) : s);
  return txt(/^(Der|Die|Das|Ein|Eine) /.test(title.de) ? low(title.de) : title.de, low(title.en));
}

/** What the abilities let happen inside a reality, and between them (the model calls these, see model.js). */
export const abilities = {
  can: (life, id) => life.stories.able?.(id) === true,
  apart: (life) => life.alien || life.rare === 'dreamer' || life.rare === 'music' || life.rare === 'moment',

  /** Memory: falling asleep, it now and then dreams of an earlier life of the Mind. */
  dreamOfEarlier(life, rest) {
    if (rest === 'Wake') { life.recalled = null; return; }
    if (rest !== 'Sleep' || this.apart(life) || !this.can(life, 'memory') || rnd() >= ABLE.dream) return;
    const m = life.stories.recall?.(life);
    if (!m) return;
    life.recalled = m;
    const said = both((en) => (en ? `dreams of an earlier life: ‘${m.text.en}’` : `träumt von einem früheren Leben: ‚${m.text.de}‘`));
    said.motif = m.text.motif;
    life.signal(said);
  },

  /** Empathy: it senses the mood of another reality, and its own moves a little towards it. */
  sense(life, other) {
    const bright = other.mindset > 0, who = other.name;
    life.mindset = clamp(life.mindset + (bright ? .03 : -.03), -1, 1);
    life.signal(both((en) => (en
      ? (bright ? `senses the joy of ${who.en}` : `senses how heavy things are for ${who.en}`)
      : (bright ? `spürt die Freude von ${who.de}` : `spürt, wie schwer es ${who.de} gerade hat`))));
  },

  /** Foresight: what a far-sighted premonition says when it comes true, many cycles later. */
  foreseen(pm) {
    const text = both((en) => (en ? `${pm.outcome.en} (foreseen long ago, in cycle ${pm.since}: "${pm.thought.en}")` : `${pm.outcome.de} (lange vorher geahnt, in Zyklus ${pm.since}: "${pm.thought.de}")`));
    text.motif = pm.outcome.motif;
    return text;
  },

  /** Imagination: now and then the symbol of a good moment joins with one this life has seen before. Returns the line to say, or null. */
  imagine(life, text) {
    if (this.apart(life) || !this.can(life, 'imagination') || rnd() >= ABLE.imagine) return null;
    const now = symbolOf(HUMAN, { text });
    if (!now) return null;
    const before = [...new Set(life.moments.map((m) => symbolOf(HUMAN, m)).filter((s) => s && s !== now))];
    if (before.length === 0) return null;
    const other = pick(before), a = symbolTitle(now), b = symbolTitle(other);
    const said = txt(`verbindet in der Fantasie zwei Bilder: ${a.de} und ${b.de}`, `joins two pictures in its imagination: ${a.en} and ${b.en}`);
    said.motif = imagined(now, other);
    return { text: { ...text, motif: imagined(now, other) }, said };
  },

  /** Creative power: now and then a strong good moment is the making of a figure of a completely new kind. */
  create(life, strength) {
    if (this.apart(life) || strength < .6 || !this.can(life, 'creation') || rnd() >= ABLE.create) return null;
    const text = txt('Erschafft eine Figur, die es noch nie gab', 'Creates a figure that never existed before');
    text.motif = made(life.lifeId * 131 + life.subjectiveTime);
    return text;
  },

  /** Connectedness: the next part of a story that is due is now and then lived by another reality. True: it was passed on. */
  passStoryOn(life, next) {
    if (this.apart(life) || !this.can(life, 'connectedness') || rnd() >= ABLE.pass || life.moments.length === 0) return false;
    const start = clamp(next.start, 0, life.moments.length - 1);
    return life.stories.handOn?.(life, next.scene, { lifeId: life.lifeId, cycle: life.moments[start].time }) === true;
  },

  // What the Mind does for them: it knows its lives, and it sees all realities.

  /** The strongest moment of one of the latest lives that can be read, in plain words. */
  recall(mind) {
    const known = mind.archive.filter((a) => !a.alien && a.events.length > 0).slice(0, 80);
    if (known.length === 0) return null;
    const life = pick(known), m = life.events[clamp(life.peak, 0, life.events.length - 1)];
    const text = plain(m.text);
    text.motif = symbolOf(HUMAN, m) ?? undefined;
    return { ...m, text };
  },

  /** Empathy: now and then an awake reality senses another one whose mood is strong. */
  perhapsFeel(mind, i) {
    if (this.apart(i) || i.state !== 'Awake' || !this.can(i, 'empathy') || rnd() >= ABLE.feel) return;
    const others = mind.active.filter((a) => a !== i && !a.alien && Math.abs(a.mindset) > ABLE.mood && a.state !== 'Completed' && a.state !== 'Aborted');
    if (others.length === 0) return;
    const other = pick(others);
    this.sense(i, other);
    mind.onFelt?.(i, other);
  },

  /** Foresight: now and then a premonition reaches far ahead. */
  perhapsFar(mind, v, target) {
    if (!this.can(target, 'foresight') || rnd() >= ABLE.far) return v;
    const due = target.subjectiveTime + ABLE.ahead[0] + Math.floor(rnd() * (ABLE.ahead[1] - ABLE.ahead[0] + 1));
    return due < target.physics.lifespan - 1 ? { ...v, due, since: target.subjectiveTime } : v;
  },

  /** Connectedness: another reality that lives a settled life and has time ahead takes the next part of the story. */
  handOn(mind, from, scene, origin) {
    const others = mind.active.filter((a) => a !== from && !a.alien && !a.rare && !a.handed && a.setting === 'Settled' && a.state !== 'Completed' && a.state !== 'Aborted'
      && a.physics.lifespan - a.subjectiveTime > 10);
    if (others.length === 0) return false;
    const to = pick(others);
    to.handed = { scene, due: to.subjectiveTime + 2 + Math.floor(rnd() * 5), from: origin, where: from.name };
    from.signal(both((en) => (en ? `passes a story on: it goes on in ${to.name.en}` : `gibt eine Geschichte weiter: Sie geht in ${to.name.de} weiter`)));
    mind.onPassedOn?.(from, to);
    return true;
  },
};

/** What the book keeps for the abilities (its part "abilities"): the fitting experiences gathered so far. */
export class AbilityBook {
  constructor(book) { this.book = book; this.gathered = new Map(); this.since = -1000; }

  awake(id) { return this.book.has('able.' + id); }
  get awakeOnes() { return ABILITIES.filter((a) => this.awake(a.id)); }

  /** So many fitting experiences this Mind has gathered for an ability. */
  count(id) {
    if (id === 'memory') return this.book.lives;
    if (id === 'imagination') return this.book.found.filter((d) => d.id.startsWith('sym.')).length;
    if (id === 'creation') return this.book.gallery.leaves().reduce((sum, l) => sum + l.count, 0);
    return this.gathered.get(id) ?? 0;
  }

  gather(id) {
    if (this.awake(id)) return;   // once it is awake there is nothing left to count
    this.gathered.set(id, (this.gathered.get(id) ?? 0) + 1);
    this.book.trailChanges++;
  }

  /** The ability that may awake now, if any: enough is gathered, and the last one is some lives ago. */
  ripe() {
    if (this.book.lives - this.since < ABLE.rest) return null;
    return ABILITIES.find((a) => !this.awake(a.id) && this.count(a.id) >= a.needs) ?? null;
  }

  toJSON() {
    if (this.gathered.size === 0 && this.since < 0) return null;
    const part = { gathered: Object.fromEntries([...this.gathered].sort((a, b) => (a[0] < b[0] ? -1 : 1))) };
    if (this.since >= 0) part.since = this.since;
    return part;
  }

  read(value) {
    if (!value || typeof value !== 'object') return;
    for (const [id, n] of Object.entries(value.gathered ?? {})) if (Number.isInteger(n)) this.gathered.set(id, Math.max(0, n));
    if (Number.isInteger(value.since)) this.since = value.since;
  }
}

/** The scout's eye for the abilities: what feeds them, and the moment one awakes. */
export class AbilityWatch {
  constructor(scout, mind) {
    this.scout = scout;
    // The Mind asks here whether an ability is awake: the book knows (it can be exchanged while the Mind stays).
    mind.able = (id) => this.scout.book.abilities.awake(id);
  }

  /** A thought has found its way from one reality to another. */
  echo() { this.scout.book.abilities.gather('empathy'); }

  /** A moment has happened: what in it feeds an ability. */
  lived(i, m) {
    const able = this.scout.book.abilities;
    if (m.origin && m.origin.lifeId !== i.lifeId && !m.wing && !handed(m)) able.gather('foresight');
    if (m.storyStart >= 0 || handed(m)) able.gather('connectedness');
    if (SOUNDS.has(symbolOf(HUMAN, m))) able.gather('harmony');
  }

  /** A life has come home: with it an ability may awake. */
  ended(i) {
    const book = this.scout.book, able = book.abilities.ripe();
    if (!able) return;
    book.abilities.since = book.lives;
    this.scout.life('able.' + able.id, i, able.can);
    i.tell(both((en) => (en ? `brings the Mind a new ability: ${able.name.en}, grown ${able.from.en}. ${able.can.en}` : `bringt dem Geist eine neue Fähigkeit: ${able.name.de}, gewachsen ${able.from.de}. ${able.can.de}`)));
    this.scout.awoke?.(able, i);
  }
}
