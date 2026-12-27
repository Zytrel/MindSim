// The butterfly effect (an idea of Ada's): once in a life a tiny decision comes up ("A lost letter lies on the
// platform": take it along, or leave it). Whoever watches may decide it with a click. Whoever does nothing leaves it
// to the reality, which decides by itself after a few cycles: the simulation never waits for an input.
//
// What was decided has an effect decades later: an experience in the same life, and now and then one in another
// reality that knows nothing of the letter. Whether the late effect is a bright or a hard one is not in the hand of
// whoever decided: it depends on the mindset of that later time, as everything does. The moments keep where they came
// from (moment.wing = { choice, option, byHand, after }), so the Afterglow can show the way from the decision to its
// effects. Mirrors Gui/Wings.cs; the catalogue (choices.json) is shared with the Windows version.
import catalogue from '../choices.json' with { type: 'json' };
import { pair } from './lang.js';

const option = (o) => ({ label: pair(o.label), done: pair(o.done), bright: pair(o.bright), hard: pair(o.hard), far: pair(o.far), farGood: o.farGood === true });
/** The tiny decisions: the moment one comes up, its short name, the symbol it shows, and its two ways. */
export const CHOICES = Object.entries(catalogue.choices).map(([id, c]) =>
  ({ id, motif: c.motif, text: { ...pair(c.text), motif: c.motif }, name: pair(c.name), options: [option(c.a), option(c.b)] }));
export const choiceOf = (id) => CHOICES.find((c) => c.id === id) ?? null;
/** So many cycles a decision stays open, between which shares of a life it comes up, and when its late effect arrives. */
export const WINGS = { patience: catalogue.patience, from: catalogue.from, to: catalogue.to, share: catalogue.share, far: catalogue.far, soonest: catalogue.soonest, latest: catalogue.latest };

const up = (s) => (s ? s[0].toUpperCase() + s.slice(1) : s);
/** The line of the decided moment: "The lost letter: taken along". */
export const decided = (choice, o) => ({ de: `${up(choice.name.de)}: ${choice.options[o].done.de}`, en: `${up(choice.name.en)}: ${choice.options[o].done.en}`, motif: choice.motif });
const within = (a, b) => a + Math.floor(Math.random() * (b - a + 1));
const clamp01 = (x) => Math.min(1, Math.max(0, x));

/** The moment of a life in which its decision was made, or -1. */
export const turnOf = (moments) => moments.findIndex((m) => m.wing && !m.wing.after);
/** The moment in the same life that belongs to this one: the late effect of a decision, or the decision of a late effect. -1: none. */
export function partnerOf(life, j) {
  const m = life.events[j], wing = m?.wing;
  if (!wing) return -1;
  if (wing.after) return m.origin ? -1 : turnOf(life.events);
  return life.events.findIndex((e, k) => k > j && e.wing?.after && !e.origin);
}

/** What the Mind holds for all its realities: the share of lives a decision comes up in, and whose turn it is. */
export class WingField {
  constructor(mind) { this.mind = mind; this.share = WINGS.share; this.turns = []; }
  /** The decisions take turns in a shuffled order, so none comes again before all others have been there. */
  next() {
    if (!this.turns.length) this.turns = CHOICES.map((c) => [Math.random(), c]).sort((a, b) => a[0] - b[0]).map((p) => p[1]);
    return this.turns.pop();
  }
  /** The effect of a decision reaches another reality: one that can be read, lives by the usual rules and has decades ahead of it. */
  spread(from, ripple) {
    const others = this.mind.active.filter((a) => a !== from && wings.chooses(a) && !a.isThis && a.physics.lifespan - a.subjectiveTime > WINGS.soonest + 2);
    if (!others.length) return;
    const to = others[Math.floor(Math.random() * others.length)];
    const latest = Math.min(WINGS.latest, to.physics.lifespan - to.subjectiveTime - 2);
    to.ripples.push({ ...ripple, due: to.subjectiveTime + within(WINGS.soonest, latest) });
  }
}

/** The late effect arrives: in the life that decided, the mindset of this later time says whether it is bright or hard. */
function arrive(i, choice, turn, origin) {
  const o = choice.options[turn.option];
  const good = origin ? o.farGood : Math.random() < clamp01(0.5 + i.mindset * i.physics.mindsetCoupling);
  const text = { ...(origin ? o.far : good ? o.bright : o.hard), motif: choice.motif };
  i.live(text, 0.55 + Math.random() * 0.4, good, origin, -1, { choice: choice.id, option: turn.option, byHand: turn.byHand, after: true });
}

/** The small decision of a life. Used by the Reality of model.js, which holds fork, turn, forkAt, afterDue and ripples. */
export const wings = {
  /** A life that can be read and follows the usual rules has its one small decision. Rare realities live by rules of their own. */
  chooses: (i) => !i.alien && !i.rare,

  /** Once per cycle: a decision comes up, or an open one is made by the reality itself. True if one of them did. */
  flutter(i) {
    const field = i.stories.wings;
    if (!field || !wings.chooses(i)) return false;
    if (!i.forkAt) {
      const at = Math.max(2, Math.floor(i.physics.lifespan * (WINGS.from + Math.random() * (WINGS.to - WINGS.from))));
      i.forkAt = Math.random() < field.share && i.subjectiveTime <= at ? at : -1;
    }
    if (i.fork) return i.subjectiveTime >= i.fork.until && wings.decide(i, Math.floor(Math.random() * 2), false);
    if (i.turn || i.forkAt <= 0 || i.subjectiveTime < i.forkAt || i.subjectiveTime >= i.physics.lifespan - 1) return false;
    const choice = field.next();
    i.fork = { choice, until: i.subjectiveTime + WINGS.patience };
    i.signal(choice.text);
    return true;
  },

  /** A late effect whose time has come arrives, one at a time. True if one did. */
  lateEffect(i) {
    if (!i.stories.wings || !wings.chooses(i)) return false;
    if (i.afterDue > 0 && i.subjectiveTime >= i.afterDue && i.turn) {
      i.afterDue = -1;
      arrive(i, choiceOf(i.turn.choice), i.turn, null);
      return true;
    }
    for (let k = i.ripples.length - 1; k >= 0; k--) {
      const ripple = i.ripples[k];
      if (i.subjectiveTime < ripple.due) continue;
      i.ripples.splice(k, 1);
      arrive(i, choiceOf(ripple.choice), ripple, { lifeId: ripple.life, cycle: ripple.cycle });
      return true;
    }
    return false;
  },

  /** The open decision is made: by the hand of whoever watches, or by the reality itself. False: there is none (any more). */
  decide(i, o, byHand) {
    const field = i.stories.wings;
    if (!i.fork || !field || i.ended) return false;
    const choice = i.fork.choice;
    i.fork = null;
    o = o === 1 ? 1 : 0;
    i.turn = { choice: choice.id, option: o, byHand, after: false };
    const text = decided(choice, o);
    i.moments.push({ time: i.subjectiveTime, text, strength: 0.2, good: true, origin: null, storyStart: -1, wing: i.turn });
    i.signal(byHand
      ? { de: `Ein Flügelschlag von außen. ${text.de}`, en: `A wingbeat from outside. ${text.en}`, motif: text.motif }
      : { de: `Entscheidet selbst. ${text.de}`, en: `Decides by itself. ${text.en}`, motif: text.motif });
    // Decades later: if the life lasts that long, the effect arrives in it; now and then (and always when the life
    // is too short) it reaches another reality.
    const due = i.subjectiveTime + within(WINGS.soonest, WINGS.latest), here = due < i.physics.lifespan;
    if (here) i.afterDue = due;
    if (!here || Math.random() < WINGS.far) field.spread(i, { choice: choice.id, option: o, byHand, life: i.lifeId, cycle: i.subjectiveTime, due: 0 });
    return true;
  },
};

/** So many lives in which a hand decided stay in the web's Afterglow beside the latest ones: the newest of them. */
export const WING_LIVES = 8;
