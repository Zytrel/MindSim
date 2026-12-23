// The gift of the morning (an idea of Ada's): when you come back, the Mind tells in a few lines what happened
// meanwhile, with a symbol and one small story. It is a present, not a table of numbers: nothing is scored, nothing
// has to be done, a click puts it away. And it only tells what really happened.
//
// It comes when the page has run for a long while with nobody at the mouse (or the finger): the first movement
// brings it. If too little happened it stays away. The Windows version has the same card (Gui/MorningGift.cs);
// there it also tells, with the local AI, what happened in a kept collection since the last look back.
import { txt } from './lang.js';

const NOTES = [' (Vorahnung war: ', ' (the premonition was: ', ' (lange vorher geahnt, ', ' (foreseen long ago, '];

/** A line as it happened, without what the log adds in brackets (the premonition was …). */
export function plain(text) {
  const cut = (s) => { for (const note of NOTES) { const at = s.indexOf(note); if (at > 0) s = s.slice(0, at); } return s.trim(); };
  return { ...text, de: cut(text.de), en: cut(text.en) };
}

/** What happened since a certain moment: a few counts, and the best to tell. */
export class Journal {
  constructor() { this.begin(); }
  begin() {
    this.since = Date.now();
    this.seconds = 0;   // how long the world has been running since then (a pause does not count)
    this.lives = this.own = this.fulfilled = 0;
    this.story = this.moment = null;
  }
  /** Of the stories the longest and of the strongest experiences that of the richest life are kept. */
  offer(tale) {
    if (tale.ending) { if (!this.story || tale.weight > this.story.weight) this.story = tale; }
    else if (!this.moment || tale.weight > this.moment.weight) this.moment = tale;
  }
}

/** Watches a Mind and writes what happens into the journals it was given. */
export class Witness {
  constructor(mind, journals) {
    this.journals = journals;
    this.lived = new Map();
    const computed = mind.onComputed, completed = mind.onCompleted, aborted = mind.onAborted;
    mind.onComputed = (i) => { computed?.(i); this.live(i); };
    mind.onCompleted = (i) => {
      completed?.(i);
      this.lived.delete(i);
      const core = !i.alien && i.moments.length
        ? { reality: i.name, path: i.lifePath, line: plain(i.moments[Math.min(i.peak, i.moments.length - 1)].text), ending: null, cycles: 0, weight: i.insight } : null;
      this.note((j) => { j.lives++; if (i.isThis) j.own++; if (core) j.offer(core); });
    };
    mind.onAborted = (i) => { aborted?.(i); this.lived.delete(i); };
  }

  note(what) { for (const j of this.journals) what(j); }

  /** A reality has just lived through a cycle: what is new in it since the last look. */
  live(i) {
    const was = this.lived.get(i) ?? 0, moments = i.moments;
    this.lived.set(i, moments.length);
    if (i.alien) return;   // nobody can read what happens there
    for (let k = Math.min(was, moments.length); k < moments.length; k++) {
      const m = moments[k];
      if (m.origin && m.origin.lifeId !== i.lifeId && !m.wing && m.storyStart !== -2) this.note((j) => { j.fulfilled++; });
      if (!(m.storyStart >= 0) || m.storyStart >= k) continue;
      // A story has gone on: told from its very first part to this one.
      let first = m.storyStart;
      for (let guard = 0; guard < 8 && moments[first].storyStart >= 0 && moments[first].storyStart < first; guard++) first = moments[first].storyStart;
      const cycles = m.time - moments[first].time;
      const tale = { reality: i.name, path: i.lifePath, line: plain(moments[first].text), ending: plain(m.text), cycles: Math.max(1, cycles), weight: cycles + m.strength };
      this.note((j) => j.offer(tale));
    }
  }
}

const count = (n, oneDe, manyDe, oneEn, manyEn) => (n === 1 ? txt(oneDe, oneEn) : txt(manyDe.replace('{n}', n), manyEn.replace('{n}', n)));

/** What a journal has to tell: a few lines in both languages (so they follow the language button), and a story. */
export function giftOf(j, away) {
  const lines = [];
  if (j.lives > 0 && j.lives === j.own)
    lines.push(txt('Deine eigene Realität hat ihr Ergebnis gefunden und neu begonnen.', 'Your own reality has found its result and begun anew.'));
  else if (j.lives > 0) {
    const found = count(j.lives, 'Ein Leben hat sein Ergebnis gefunden', '{n} Leben haben ihr Ergebnis gefunden', 'One life has found its result', '{n} lives have found their result');
    lines.push(j.own > 0 ? txt(found.de + ', darunter dein eigenes.', found.en + ', your own among them.') : txt(found.de + '.', found.en + '.'));
  }
  if (j.fulfilled > 0)
    lines.push(count(j.fulfilled, 'Eine Vorahnung aus einer anderen Realität hat sich erfüllt.', '{n} Vorahnungen aus anderen Realitäten haben sich erfüllt.',
      'A premonition from another reality has come true.', '{n} premonitions from other realities have come true.'));
  const tale = j.story ?? j.moment;
  return {
    away, lines, tale,
    heading: away ? txt('Während du fort warst …', 'While you were away …') : txt('Was zuletzt geschah …', 'What happened lately …'),
    // One line alone is no present: there has to be something to tell, and a second thing beside it.
    worth: lines.length > 0 && lines.length + (tale ? 1 : 0) >= 2,
  };
}
