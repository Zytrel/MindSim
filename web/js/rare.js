// Rare realities (an idea of Ada's): very seldom a reality arises that follows rules of its own. One only ever dreams,
// one lives its time backwards, one knows no colours at first and discovers them one by one, one perceives everything
// as music alone, one remembers an earlier life of the Mind, and one consists of a single, very long moment.
//
// They are lives like all others: they find their result, they come home, and a sad one is worth as much as a happy
// one. Only their rules differ. At most one is under way at a time, none among the very first lives, and the six take
// turns, so that sooner or later each has been there. Whoever discovers one can visit it again: the book keeps its
// whole life (the part "rare"), and in the Afterglow it stays in the sky for good (see afterglow.js). Mirrors
// Gui/Rare.cs and Gui/RareArchive.cs; the catalogue (rare.json) is shared with the Windows version.
import catalogue from '../rare.json' with { type: 'json' };
import { pair, both } from './lang.js';
import { symbolOf } from './dreams.js';
import { plain } from './gift.js';
import { choiceOf } from './wings.js';

/** The chance that a new reality is a rare one, and so many lives come home before the first can arise. */
export const RARE_CHANCE = catalogue.chance, RARE_YOUTH = catalogue.youth;
/** The six kinds: name, the sentence that says the rule, the line of the log when one arises, the discovery in the book. */
export const RARE = Object.entries(catalogue.kinds).map(([id, k]) => ({ id, name: pair(k.name), rule: pair(k.rule), arises: pair(k.arises), star: pair(k.star) }));
export const rareOf = (id) => RARE.find((k) => k.id === id) ?? null;
/** So many lives of every kind the archive keeps: the latest ones. */
export const RARE_PER_KIND = 2;

// A line names the symbol it shows after a bar: "German~English|symbol".
const lines = (list) => list.map((s) => { const bar = s.lastIndexOf('|'); return bar < 0 ? pair(s) : { ...pair(s.slice(0, bar)), motif: s.slice(bar + 1) }; });
const POOLS = { dreamer: { true: lines(catalogue.dreams.good), false: lines(catalogue.dreams.bad) }, music: { true: lines(catalogue.music.good), false: lines(catalogue.music.bad) } };
export const COLOURS = catalogue.colours.map(pair);
const HUMAN = { alien: false };

/** What a dreamer dreams, or what the sounding one hears: a line it has not had yet, as long as there is one. */
function line(kind, good, had) {
  const pool = POOLS[kind][good];
  let fresh = pool.filter((l) => !had.has(l));
  if (!fresh.length) { for (const l of pool) had.delete(l); fresh = pool; }
  const chosen = fresh[Math.floor(Math.random() * fresh.length)];
  had.add(chosen);
  return chosen;
}

/** The rules of a rare reality, as far as they differ from those of the others. Used by the Reality of model.js. */
export const rules = {
  /** Lives in a world of its own: no thought of another reality reaches it. */
  apart: (i) => i.alien || i.rare === 'dreamer' || i.rare === 'music' || i.rare === 'moment',
  /** How much colour it has by now, 0 to 1. Only the finder of colours begins without any. */
  colour: (i) => (i.rare !== 'colourless' ? 1 : Math.min(1, Math.max(0, (i.coloursFound ?? 0) / COLOURS.length))),
  /** The time it lives through, as it feels from inside: backwards for the one living backwards. */
  livedTime: (i) => (i.rare === 'backwards' ? i.physics.lifespan - i.subjectiveTime : i.subjectiveTime),
  /** What the log says when the one living backwards grows into an earlier time of its life. */
  younger(i, phase) {
    const name = i.course.phaseName(phase, i.ending), stage = i.course.stage(phase, i.ending);
    return both((en) => (en ? `grows younger, now ${name.en}: ${stage.en}` : `wird jünger, nun ${name.de}: ${stage.de}`));
  },
  /** The finder of colours discovers them one by one, evenly over its life; the last one well before its end. Returns the line, or null. */
  findColour(i) {
    if (i.rare !== 'colourless') return null;
    i.coloursFound ??= 0;
    const due = Math.floor(i.subjectiveTime / i.physics.lifespan * (COLOURS.length + 1.5));
    if (due <= i.coloursFound || i.coloursFound >= COLOURS.length) return null;
    const colour = COLOURS[i.coloursFound++];
    return both((en) => (en ? `discovers a colour: ${colour.en}` : `entdeckt eine Farbe: ${colour.de}`));
  },
  /**
   * The event of a rare reality, where its rule gives it one: a dream, a piece of music, or a moment of the earlier
   * life it remembers (with the place it came from, like a quantum echo). Null: it happens as in any other reality.
   */
  event(i, good) {
    if (i.rare === 'dreamer' || i.rare === 'music') return { text: line(i.rare, good, i.rareLines ??= new Set()), origin: null };
    const earlier = i.earlier;
    if (i.rare !== 'returner' || !earlier || Math.random() >= .3) return null;
    // It goes through the earlier life in its order, from one strong moment to the next.
    i.remembered ??= 0;
    while (i.remembered < earlier.events.length && (earlier.events[i.remembered].strength < .5 || earlier.events[i.remembered].good !== good)) i.remembered++;
    if (i.remembered >= earlier.events.length) { i.remembered = 0; return null; }
    const m = earlier.events[i.remembered++];
    const text = both((en) => (en ? `Remembers an earlier life: ‘${m.text.en}’` : `Erinnert sich an ein früheres Leben: ‚${m.text.de}‘`));
    text.motif = symbolOf(HUMAN, m) ?? undefined;
    return { text, origin: { lifeId: earlier.lifeId, cycle: m.time } };
  },
};

/** Perhaps this new reality of the Mind is a rare one: seldom, never two at a time, and not among the very first lives. */
export function perhapsRare(mind, i) {
  if (i.isThis || i.alien || i.course.kind === 'belief') return;
  const asked = mind.nextRare ?? null;
  // The longer none has been there, the likelier the next becomes: so they stay rare, and yet none keeps you waiting for days.
  mind.sinceRare = (mind.sinceRare ?? 60) + 1;
  if (!asked && (mind.completedCount < RARE_YOUTH || mind.active.some((a) => a.rare) || Math.random() >= (mind.rareChance ?? RARE_CHANCE) * Math.min(3, mind.sinceRare / 100))) return;
  // The six take turns in a random order, so sooner or later each of them has been there.
  mind.rareTurns ??= [];
  if (!mind.rareTurns.length) mind.rareTurns = RARE.map((k) => k.id).sort(() => Math.random() - .5);
  let kind = asked ?? mind.rareTurns[mind.rareTurns.length - 1];
  if (!rareOf(kind)) return;
  if (kind === 'returner') {
    // It needs a life to remember: one that can be read and had something to tell.
    const known = mind.archive.filter((a) => !a.alien && a.events.filter((e) => e.strength >= .5).length >= 4).slice(0, 60);
    if (!known.length) {
      if (asked) return;
      kind = mind.rareTurns.find((k) => k !== 'returner');
      if (!kind) return;
    } else i.earlier = known[Math.floor(Math.random() * known.length)];
  }
  mind.rareTurns = mind.rareTurns.filter((k) => k !== kind);
  mind.sinceRare = 0;
  mind.nextRare = null;
  i.rare = kind;
  if (kind === 'backwards') {
    // It begins where others end: in the evening of its life, in the mood of that time.
    i.phase = 4;
    i.mindset = Math.min(1, Math.max(-1, i.mindset - i.course.mood[0] + i.course.mood[4]));
  }
}

const stamp = (t) => { const p = (n) => String(n).padStart(2, '0'); return `${t.getFullYear()}-${p(t.getMonth() + 1)}-${p(t.getDate())}T${p(t.getHours())}:${p(t.getMinutes())}:${p(t.getSeconds())}`; };
const date = (s) => { const t = new Date(s); return Number.isNaN(t.getTime()) ? new Date() : t; };
const number = (v, low, high, otherwise = 0) => (typeof v === 'number' && Number.isFinite(v) ? Math.min(high, Math.max(low, v)) : otherwise);
// A text as the Windows version writes it: [German, English] and, where it names a symbol, [German, English, symbol, written by the local AI].
const textOut = (t) => (t?.motif ? [t.de ?? '', t.en ?? '', t.motif, false] : [t?.de ?? '', t?.en ?? '']);
const textIn = (a) => (Array.isArray(a) && typeof a[0] === 'string' && typeof a[1] === 'string'
  ? (typeof a[2] === 'string' && a[2] ? { de: a[0], en: a[1], motif: a[2] } : { de: a[0], en: a[1] }) : null);

/** A life of the Afterglow as both versions write it down (see Saved.Star in Gui/SavedWorld.cs). */
export function starOut(s) {
  return {
    name: textOut(s.reality), path: textOut(s.lifePath), core: textOut(s.coreExperience), time: Math.round(s.subjectiveTime), insight: s.insight, mindset: s.mindsetAtEnd,
    good: s.goodCount, bad: s.badCount, hue: s.hue, peak: s.peak, alien: !!s.alien, voice: s.voice, id: s.lifeId, this: !!s.isThis, nr: s.number ?? 0, rare: s.rare ?? undefined,
    moments: s.events.map((m) => [m.time, Math.round(m.strength * 1000) / 1000, !!m.good, m.storyStart ?? -1, m.origin?.lifeId > 0 ? m.origin.lifeId : 0, m.origin?.lifeId > 0 ? m.origin.cycle : 0, textOut(m.text),
      ...(m.wing ? [[m.wing.choice, m.wing.option, !!m.wing.byHand, !!m.wing.after]] : [])]),
  };
}
export function starIn(e) {
  if (!e || typeof e !== 'object' || !Array.isArray(e.moments)) return null;
  const events = [];
  for (const m of e.moments) {
    const text = Array.isArray(m) ? textIn(m[6]) : null;
    if (!text || !Number.isInteger(m[0])) return null;
    events.push({ time: m[0], text, strength: number(m[1], 0, 1), good: m[2] === true, storyStart: Number.isInteger(m[3]) ? m[3] : -1,
      origin: Number.isInteger(m[4]) && m[4] > 0 ? { lifeId: m[4], cycle: Number.isInteger(m[5]) ? m[5] : 0 } : null,
      // What it has to do with a small decision (see wings.js).
      wing: Array.isArray(m[7]) && choiceOf(m[7][0]) ? { choice: m[7][0], option: m[7][1] === 1 ? 1 : 0, byHand: m[7][2] === true, after: m[7][3] === true } : undefined });
  }
  const reality = textIn(e.name), lifePath = textIn(e.path), coreExperience = textIn(e.core);
  if (!events.length || !reality || !lifePath || !coreExperience || !Number.isInteger(e.id) || !Number.isInteger(e.voice)) return null;
  return { reality, lifePath, coreExperience, subjectiveTime: Math.floor(number(e.time, 0, 1e6)), insight: number(e.insight, 0, 1e6), mindsetAtEnd: number(e.mindset, -1, 1),
    goodCount: Math.floor(number(e.good, 0, 1e6)), badCount: Math.floor(number(e.bad, 0, 1e6)), hue: number(e.hue, 0, 360), events, peak: Math.min(events.length - 1, Math.floor(number(e.peak, 0, 1e6))),
    alien: e.alien === true, voice: e.voice, lifeId: e.id, isThis: e.this === true, number: Math.floor(number(e.nr, 0, 1e12)), childhood: false, signs: e.signs };
}

/** The small archive of the book: the rare realities that came home, the latest few of every kind, with their whole lives. */
export class RareArchive {
  constructor(book) {
    this.book = book;
    this.all = [];        // { kind, at, lives, star }, the latest first
    this.news = false;    // one has come home that you have not visited in the Afterglow yet
  }
  /** A rare reality has come home: the archive keeps its life. The oldest of its kind makes room. */
  keep(star) {
    const kept = { kind: star.rare, at: new Date(), lives: this.book.lives, star };
    this.all.unshift(kept);
    while (this.all.filter((r) => r.kind === star.rare).length > RARE_PER_KIND) this.all.splice(this.all.findLastIndex((r) => r.kind === star.rare), 1);
    this.news = true;
    this.book.changes++;
    return kept;
  }
  /** You open the Afterglow: the rare realities are visited. */
  look() {
    if (!this.news) return;
    this.news = false;
    this.book.changes++;
  }
  toJSON() {
    if (!this.all.length) return null;
    return { news: this.news || undefined, all: this.all.map((r) => { const star = starOut(r.star); if (r.star.signs) star.signs = r.star.signs; return { kind: r.kind, at: stamp(r.at), lives: r.lives, star }; }) };
  }
  read(value) {
    if (!value || typeof value !== 'object' || !Array.isArray(value.all)) return;
    this.news = value.news === true;
    for (const e of value.all) {
      const kind = e && typeof e === 'object' ? rareOf(e.kind) : null, star = kind ? starIn(e.star) : null;
      if (!star || this.all.filter((r) => r.kind === kind.id).length >= RARE_PER_KIND) continue;
      star.rare = kind.id;
      this.all.push({ kind: kind.id, at: date(e.at), lives: Math.floor(number(e.lives, 0, 1e12)), star });
    }
  }
}

/** Watches for rare realities that come home (part of the scout of book.js). */
export class RareWatch {
  constructor(scout, mind) {
    this.scout = scout; this.mind = mind;
    this.visited = null;   // called when one has come home and stays in the archive
  }
  ended(i) {
    if (!i.rare) return;
    const star = this.mind.archive.find((a) => a.lifeId === i.lifeId && a.rare === i.rare);
    if (!star) return;
    const peak = i.moments.length ? i.moments[Math.min(i.peak, i.moments.length - 1)] : null;
    this.scout.life('rare.' + i.rare, i, peak ? plain(peak.text) : null);
    const kept = this.scout.book.rare.keep(star);
    this.visited?.(kept);
  }
}

/**
 * The stars of the Afterglow: every life the Mind has there, and behind them the rare realities the book keeps from
 * an earlier visit (the web version begins a new world with every start, the book stays). A guest gets a number of
 * its own, and what it had of other lives of its world stays behind: those are not here.
 */
export function withGuests(archive, rare) {
  if (!rare.all.length) return archive;
  const life = (s) => `${s.lifeId}|${s.reality.de}|${s.subjectiveTime}|${s.events.length}`;
  const there = new Set(archive.map(life));
  const guests = rare.all.filter((r) => !there.has(life(r.star))).map((r) => ({ ...r.star, guest: true, number: 0, childhood: false,
    lifeId: -1 - Math.floor(r.at.getTime() / 1000) % 100000000, events: r.star.events.map((e) => (e.origin ? { ...e, origin: null } : e)) }));
  return guests.length ? [...archive, ...guests] : archive;
}
