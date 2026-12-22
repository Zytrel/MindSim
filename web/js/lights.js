// The quiet lights (Ada's "hidden achievements"): a few rare things that can come together in a world, each with a
// poetic name. Nobody is told beforehand what they are: a light is not in the book until it has happened, and then it
// says what it was. When one is reached the sky glows softly once and a quiet chord sounds, nothing more. They are
// stars of the book of discoveries (book.js), drawn with rays, and they stand alone, outside the constellations.
//
// Mirrors the Scout part of Gui/Lights.cs: the list of the lights and how their measures were chosen is told there.
import { State } from './model.js';
import { plain } from './gift.js';
import { symbolOf } from './dreams.js';

/** A story has to run through so many phases of a life for "the long way home". */
export const HOME_PHASES = 4;
/** So many lives must have ended since its echo before a premonition that comes true is "what remains". */
export const REMAINS_AFTER = 5;
/** So many realities at least must be there for "the sound of silence" and awake for "a good day". */
export const SILENCE_OF = 5, GOOD_DAY_OF = 9;
/** So many lives no life must have left with a symbol for it to be "the forgotten language". */
export const FORGOTTEN_AFTER = 300;
/** A thought must have gone over so many echoes at least when "the circle closes". */
export const CIRCLE_OF = 6;
/** From this strength on an impression lets the points of light form a picture (see dreams.js). */
export const PICTURE_FROM = .73;

const two = (a, b) => ({ de: `${a.de} und ${b.de}`, en: `${a.en} and ${b.en}` });
const peakOf = (i) => (i.moments.length ? i.moments[Math.min(Math.max(i.peak, 0), i.moments.length - 1)] : null);

export class Lights {
  /** scout: the one that writes into the book (its life() and note()), mind: the Mind it watches. */
  constructor(scout, mind) {
    this.scout = scout; this.mind = mind;
    this.probe = null;            // for trials: a Map that counts every time the condition of a light is met
    // What the lights need to remember of this session: when an echo was sent, whose thoughts a life carries (and
    // over how many echoes they came), who the lives were, and in which phase a life lived each of its moments.
    this.echoSent = new Map();    // "life:cycle" → lives completed then
    this.carried = new Map();     // life id → Map(origin life id → echoes)
    this.met = new Map();         // life id → { name, path, alien, yours }
    this.phaseAt = new Map();     // reality → [phase of each moment]
    this.cameTrue = new Set();    // "from>to"
    this.sameDream = new Set();
    this.silent = false; this.fine = false;
  }
  get book() { return this.scout.book; }

  count(id) {
    if (!this.probe) return;
    const p = this.probe.get(id) ?? { times: 0, first: 0 };
    if (!p.times) p.first = this.book.lives;
    p.times++; this.probe.set(id, p);
  }
  life(id, i, line = null, cycle = -1) { this.count(id); this.scout.life(id, i, line, cycle); }
  note(id, who, line = null) { this.count(id); this.scout.note(id, who, line); }

  /** A quantum echo: remember when it left, and follow the thoughts as they travel on. */
  echo(sender, target, hunch) {
    this.met.set(sender.lifeId, { name: sender.name, path: sender.lifePath, alien: sender.alien, yours: sender.isThis });
    this.met.set(target.lifeId, { name: target.name, path: target.lifePath, alien: target.alien, yours: target.isThis });
    this.echoSent.set(sender.lifeId + ':' + sender.subjectiveTime, this.mind.completedCount);
    let mine = this.carried.get(target.lifeId);
    if (!mine) this.carried.set(target.lifeId, mine = new Map());
    const theirs = this.carried.get(sender.lifeId);
    if (theirs) for (const [origin, echoes] of theirs) {
      if (origin !== target.lifeId) mine.set(origin, Math.min(9, Math.max(mine.get(origin) ?? 0, echoes + 1)));
      else if (echoes + 1 >= CIRCLE_OF) this.life('light.circle', target, hunch.thought);
    }
    mine.set(sender.lifeId, Math.max(mine.get(sender.lifeId) ?? 0, 1));
  }

  /** A premonition that came from another life has come true in this one. */
  fulfilled(i, m, line) {
    const origin = m.origin, key = origin.lifeId + ':' + origin.cycle, then = this.echoSent.get(key);
    if (then !== undefined) {
      this.echoSent.delete(key);
      if (this.mind.completedCount - then >= REMAINS_AFTER) this.life('light.remains', i, line, m.time);
    }
    const from = this.met.get(origin.lifeId);
    if (!from || from.alien || from.yours || i.isThis) return;   // your own life has no path that could come again
    // Two lives have met once a premonition of each has come true in the other.
    const there = origin.lifeId + '>' + i.lifeId;
    if (this.cameTrue.has(there)) return;
    this.cameTrue.add(there);
    if (!this.cameTrue.has(i.lifeId + '>' + origin.lifeId)) return;
    if (this.book.meet(from.path.en, i.lifePath.en)) this.note('light.again', two(i.name, from.name), two(i.lifePath, from.path));
  }

  /** A new moment of a life: the phase it was lived in, a picture from a strong impression, a story that has gone on. */
  moment(i, k, known) {
    let phases = this.phaseAt.get(i);
    if (!phases) this.phaseAt.set(i, phases = []);
    while (phases.length < Math.min(known, k)) phases.push(-1);   // lived before anyone looked
    while (phases.length <= k) phases.push(i.hasPhases ? i.phase : -1);
    const m = i.moments[k];
    if (i.alien) return;
    if (m.strength >= PICTURE_FROM && i.state === State.Awake && !this.book.has('light.spark') && symbolOf(i, m) != null) this.life('light.spark', i, plain(m.text), m.time);
    if (!(m.storyStart >= 0) || m.storyStart >= k) return;
    let lived = 1 << (phases[k] + 1);
    for (let at = m.storyStart, steps = 0; at >= 0 && at < phases.length && steps < 12; steps++) {
      lived |= 1 << (phases[at] + 1);
      const earlier = i.moments[at].storyStart;
      if (!(earlier >= 0) || earlier >= at) break;
      at = earlier;
    }
    let count = 0;
    for (let bit = 1; bit < 8; bit++) if (lived & (1 << bit)) count++;
    if (count >= HOME_PHASES) this.life('light.home', i, plain(m.text), m.time);
  }

  /** A life has ended: with which symbol it leaves, where its strongest experience came from, and what may be forgotten of it. */
  ended(i, symbol, core) {
    if (this.book.leave(symbol) >= FORGOTTEN_AFTER) this.life('light.language', i, core);
    const peak = peakOf(i);
    if (!i.alien && peak?.origin && peak.origin.lifeId !== i.lifeId && this.met.get(peak.origin.lifeId)?.alien) this.life('light.wordless', i, core);
    this.forget(i);
    if (this.book.lives % 50 !== 0) return;
    for (const [key, then] of this.echoSent) if (then < this.mind.completedCount - 300) this.echoSent.delete(key);
    if (this.met.size > 800) {
      const oldest = [...this.met.keys()].sort((a, b) => a - b)[this.met.size - 500];
      for (const id of [...this.met.keys()]) if (id < oldest) this.met.delete(id);
      for (const t of [...this.cameTrue]) { const [from, to] = t.split('>').map(Number); if (from < oldest || to < oldest) this.cameTrue.delete(t); }
    }
  }

  forget(i) { this.phaseAt.delete(i); this.carried.delete(i.lifeId); }

  /** A look at all realities together, after the Mind has computed: who sleeps, who dreams of what, how the day is. */
  look() {
    let awake = 0, good = 0;
    const sleepers = [];
    for (const i of this.mind.active) {
      if (i.state === State.Sleeping) { if (!i.alien) sleepers.push(i); }
      else if (i.state === State.Awake) {
        awake++;
        const last = i.moments.at(-1);
        if (last && last.good && last.time === i.subjectiveTime) good++;
      }
    }
    const all = this.mind.active.length;
    const nowSilent = all >= SILENCE_OF && awake === 0;
    if (nowSilent && !this.silent) this.note('light.silence', { de: `${all} Realitäten`, en: `${all} realities` });
    this.silent = nowSilent;
    const nowFine = awake >= GOOD_DAY_OF && good === awake;
    if (nowFine && !this.fine) this.note('light.goodday', { de: `${awake} Realitäten`, en: `${awake} realities` });
    this.fine = nowFine;

    if (sleepers.length < 2) { this.sameDream.clear(); return; }
    for (let a = 0; a < sleepers.length; a++)
      for (let b = a + 1; b < sleepers.length; b++) {
        const pair = Math.min(sleepers[a].lifeId, sleepers[b].lifeId) + '&' + Math.max(sleepers[a].lifeId, sleepers[b].lifeId);
        const dream = peakOf(sleepers[a]), other = peakOf(sleepers[b]);
        if (dream && other && dream.text.en === other.text.en) {
          if (!this.sameDream.has(pair)) { this.sameDream.add(pair); this.note('light.sky', two(sleepers[a].name, sleepers[b].name), plain(dream.text)); }
        } else this.sameDream.delete(pair);
      }
    if (this.sameDream.size > 40) this.sameDream.clear();
  }
}
