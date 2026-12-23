// The symphony of the Mind (an idea of Ada's): every reality that finds its result leaves a few characteristic tones,
// the three notes of its own voice, coloured by how its life went. Out of them a piece of music grows that is the
// Mind's alone. It is made of movements: the first ones are short, later ones gather the tones of ever more lives, so
// the piece keeps developing over days and weeks. A movement keeps the tones of four of its lives: the first one, the
// one with the deepest insight, the one that ended darkest, and the last one. In the Afterglow the whole musical
// history can be listened to (see afterglow.js). Nothing is scored; a dark life sounds as much as a bright one, only
// lower. The book keeps the piece (the part "symphony"). Mirrors Gui/Symphony.cs.

/** The five tones a voice is made of (semitones around the key note), as in audio.js. */
export const SCALE = [-5, -3, -1, 2, 4];
const MOST = 1000;
/** A life that ended below this mindset sounds an octave lower and slower; above the opposite, its last tone rises. */
export const DARK = -.33, BRIGHT = .33;

/** So many lives the movement with this number (from 0) gathers: 6, 9, 14, 20, 30 … and 500 at most. */
export const movementLength = (number) => Math.min(500, Math.round(6 * Math.pow(1.5, Math.min(number, 40))));

/** The three tones of a voice (places in the scale), the same a star plays in the Afterglow. */
export function notesOf(voice) {
  const a = voice % 5, b = (a + 1 + Math.floor(voice / 5) % 4) % 5, c = (b + 1 + Math.floor(voice / 20)) % 5;
  return [a, b, c];
}

/** How fast the tone with this number (0 to 2) of a life's tones is played, 1 being the key note. */
export function pitchOf(t, step) {
  const semitones = SCALE[notesOf(t.voice)[step]] + (t.mood < DARK ? -12 : 0) + (t.mood > BRIGHT && step === 2 ? 12 : 0);
  return Math.pow(2, semitones / 12);
}

/** The tones of a movement that sound, in their order: each life only once. */
export function tonesOf(m) {
  const list = [];
  for (const t of [m.first, m.high, m.deep, m.last])
    if (t && !list.some((x) => x.life === t.life && x.cycles === t.cycles && x.voice === t.voice)) list.push(t);
  return list;
}
/** The average mindset the lives of a movement ended with: below −0.1 it sounds in minor. */
export const moodOf = (m) => (m.lives > 0 ? m.moodSum / m.lives : 0);

const stamp = (t) => { const p = (n) => String(n).padStart(2, '0'); return `${t.getFullYear()}-${p(t.getMonth() + 1)}-${p(t.getDate())}T${p(t.getHours())}:${p(t.getMinutes())}:${p(t.getSeconds())}`; };
const date = (s) => { const t = new Date(s); return Number.isNaN(t.getTime()) ? new Date() : t; };
const saved = (t) => (t ? [t.de, t.en] : undefined);
const text = (a) => (Array.isArray(a) && a.length >= 2 ? { de: String(a[0] ?? ''), en: String(a[1] ?? '') } : null);
const number = (n, low, high) => (typeof n === 'number' && Number.isFinite(n) ? Math.min(Math.max(n, low), high) : 0);

/** The piece: movements { lives, moodSum, from, to, first, high, deep, last }, tones { life, voice, mood, insight, cycles, who, path }. */
export class Symphony {
  constructor(book) {
    this.book = book;
    this.movements = [];   // the complete ones, oldest first
    this.open = null;      // the one that is still gathering tones
  }
  /** All there is to hear: the complete movements and the one that is growing. */
  get piece() { return this.open?.lives > 0 ? [...this.movements, this.open] : [...this.movements]; }

  /** A life has found its result: it leaves its tones. Returns the movement if it is complete with them. */
  leave(i) {
    const now = new Date();
    const t = { life: i.lifeId, voice: i.voice, mood: Math.round(Math.min(Math.max(i.mindset, -1), 1) * 100) / 100, insight: Math.round(Math.max(0, i.insight) * 10) / 10,
      cycles: i.subjectiveTime, who: i.name, path: i.isThis || i.alien ? null : i.lifePath };
    const open = this.open ??= { lives: 0, moodSum: 0, from: now, to: now, first: null, high: null, deep: null, last: null };
    open.lives++;
    open.moodSum += t.mood;
    open.to = now;
    open.first ??= t;
    if (!open.high || t.insight > open.high.insight) open.high = t;
    if (!open.deep || t.mood < open.deep.mood) open.deep = t;
    open.last = t;
    this.book.changes++;
    if (open.lives < movementLength(this.movements.length)) return null;
    this.movements.push(open);
    // The piece stays a piece: after very long, the oldest movement but the first makes room.
    if (this.movements.length > MOST) this.movements.splice(1, 1);
    this.open = null;
    return open;
  }

  toJSON() {
    if (!this.movements.length && !this.open) return null;
    const tones = (t) => (t ? { life: t.life, voice: t.voice, mood: t.mood, insight: t.insight, cycles: t.cycles, who: saved(t.who), path: saved(t.path) } : undefined);
    const one = (m) => ({ lives: m.lives, mood: Math.round(moodOf(m) * 1000) / 1000, from: stamp(m.from), to: stamp(m.to), first: tones(m.first), high: tones(m.high), deep: tones(m.deep), last: tones(m.last) });
    return { movements: this.movements.map(one), open: this.open?.lives > 0 ? one(this.open) : undefined };
  }
  read(value) {
    if (!value || typeof value !== 'object' || Array.isArray(value)) return;
    const tones = (t) => (t && typeof t === 'object' && Number.isInteger(t.voice)
      ? { life: Math.floor(number(t.life, 0, 2147483647)), voice: Math.min(Math.max(t.voice, 0), 9999), mood: number(t.mood, -1, 1), insight: number(t.insight, 0, 1e6), cycles: Math.floor(number(t.cycles, 0, 1e6)), who: text(t.who), path: text(t.path) }
      : null);
    const one = (e) => {
      if (!e || typeof e !== 'object') return null;
      const lives = Math.floor(number(e.lives, 0, 1e7));
      const m = { lives, moodSum: number(e.mood, -1, 1) * lives, from: date(e.from), to: date(e.to), first: tones(e.first), high: tones(e.high), deep: tones(e.deep), last: tones(e.last) };
      return lives > 0 && tonesOf(m).length ? m : null;
    };
    for (const e of Array.isArray(value.movements) ? value.movements : []) {
      const m = this.movements.length < MOST ? one(e) : null;
      if (m) this.movements.push(m);
    }
    this.open = one(value.open);
  }
}

/** The part of the scout that lets the lives leave their tones (see book.js). */
export class TuneWatch {
  constructor(scout) {
    this.scout = scout;
    this.composed = null;   // called when a movement is complete
  }
  /** A life has come home: it leaves its tones in the Mind's symphony. */
  ended(i) {
    const done = this.scout.book.symphony.leave(i);
    if (!done) return;
    i.tell({ de: 'vollendet einen Satz in der Symphonie des Geistes', en: 'completes a movement of the Mind’s symphony' });
    this.scout.life('tune.first', i);
    this.composed?.(done, i);
  }
}
