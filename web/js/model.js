// The model behind the 3D view. Every rule here traces back to a line in the theory notes (Lifetheory).
import { txt, both, EMPTY, ensureCryptic, str } from './lang.js';
import { Stories, ECHOES } from './stories.js';
import { LifeCourse, pickCourse, YOU } from './lifepaths.js';
import { rules as rare, perhapsRare, rareOf } from './rare.js';
import { wings, WingField, WING_LIVES } from './wings.js';
import { abilities } from './abilities.js';
import * as ages from './ages.js';
import { symbolOf } from './dreams.js';

export const State = { Awake: 'Awake', Reporting: 'Reporting', Sleeping: 'Sleeping', Completed: 'Completed', Aborted: 'Aborted' };
// What a line of the log is: something good or bad that happens in a reality, a signal from inside it (an echo),
// or a note of the system about it (sleep, waking, feedback, night mode, phase of life, end).
// Falling asleep and waking are notes of the system too, with marks of their own: a moon and a sun.
export const Kind = { Good: 'Good', Bad: 'Bad', Signal: 'Signal', System: 'System', Sleep: 'Sleep', Wake: 'Wake' };

const rnd = Math.random;
const randInt = (a, b) => a + Math.floor(rnd() * (b - a));   // a ≤ x < b
const round = (x, d) => { const f = 10 ** d; return Math.round(x * f) / f; };
const clamp = (x, a, b) => Math.min(b, Math.max(a, x));
const HUMAN = { alien: false };

/** "The physical laws are fixed and unchangeable in this reality." Other realities run with other parameters. */
export const OUR_PHYSICS = { gravity: 9.81, lightSpeed: 1.0, elasticity: 0.75, noise: 0.30, mindsetCoupling: 0.35, eventDensity: 1.0, lifespan: 500, hue: 205 };

export function randomPhysics() {
  return {
    gravity: round(rnd() * 25, 2), lightSpeed: round(0.3 + rnd() * 2.5, 2), elasticity: round(0.3 + rnd() * 0.7, 2),
    noise: round(0.1 + rnd() * 0.4, 2), mindsetCoupling: round(rnd() * 0.5, 2), eventDensity: round(0.5 + rnd() * 1.5, 2),
    lifespan: randInt(35, 90), hue: randInt(0, 360),
  };
}


export const config = { abortChance: 0.001 };
/** So far an event moves your own mindset when good and bad are equally likely; so much of the way back to your basic attitude it finds with every cycle. */
export const SWAY = 0.05, HOMING = 0.12;
/** The most points of light a reality can develop. */
export const MAX_POINTS = 72;
// The Afterglow has this many stars: the childhood memories (the very first lives, kept for good) and the latest lives.
export const AFTERGLOW_LIVES = 45, CHILDHOOD_LIVES = 5;

export class Reality {
  constructor(name, physics, course, mindset, isThis, report, ending = 0, stories = new Stories()) {
    this.name = name; this.physics = physics; this.course = course; this.mindset = mindset; this.isThis = isThis;
    // The basic attitude of "this reality": where you set the slider. What happens lets the mindset sway a little
    // around it, and with every cycle the mindset finds part of the way back (the other realities have no such anchor).
    this.attitude = mindset;
    // The points of light inside the reality. It begins with one or a few, and what it lives through lets new ones
    // appear, spontaneously: most readily when something good happens to a bright mindset. A reality in which
    // little succeeds drifts along with a few for its whole existence, a successful one can get really crowded.
    this.points = isThis ? 1 : 1 + Math.floor(physics.hue * 7) % 3;   // yours begins with a single one
    this.report = report; this.ending = ending;
    this.stories = stories; this.sequel = null; this.seen = new Set();
    this.phase = 0; this.state = State.Awake; this.subjectiveTime = 0; this.insight = 0;
    this.goodCount = 0; this.badCount = 0; this.fixation = 0; this.nightMode = 0;
    this.premonition = null; this.history = [];
    // Abilities of the Mind (see abilities.js): the earlier life it dreams of, and a story on its way here from another reality.
    this.recalled = null; this.handed = null;
    this.coreExperience = txt('noch keine', 'none yet'); this.strongest = 0;
    this.moments = []; this.peak = 0;
    this.sleepRest = 0; this.awakeSinceSleep = 0; this.feedbackRest = 0;
    this.midCycle = false; this.todo = 0;   // in the middle of a cycle so many events are still to come
    this.goodSinceSleep = 0; this.badSinceSleep = 0; this.insightSinceSleep = 0;
    this.lastFeedback = null;
    // A rare reality follows rules of its own (see rare.js): 'dreamer', 'backwards', 'colourless', 'music', 'returner', 'moment'. Most are none.
    this.rare = null; this.held = 0;
    // The one small decision of a life (see wings.js): the open one, the one that was made, when it comes up
    // (0: not settled yet, -1: none), when its late effect arrives here, and late effects on their way from elsewhere.
    this.fork = null; this.turn = null; this.forkAt = 0; this.afterDue = -1; this.ripples = [];
  }
  get ended() { return this.state === State.Completed || this.state === State.Aborted; }
  get lifePath() { return this.course.name; }
  get alien() { return this.course.alien; }
  get hasPhases() { return !this.isThis && this.rare !== 'moment'; }
  /** It only ever dreams: it never wakes, so it has no days and no nights. */
  get dreaming() { return this.rare === 'dreamer'; }
  /** How much colour it has by now (only a rare reality that knows no colours yet has less than all). */
  get colour() { return rare.colour(this); }
  /** You move the slider: the basic attitude goes there, and the mindset keeps its distance from it. */
  steer(attitude) {
    attitude = clamp(attitude, -1, 1);
    this.mindset = clamp(this.mindset + attitude - this.attitude, -1, 1);
    this.attitude = attitude;
  }
  // The phase of life that fits its age, for what it lives through, says and draws. Your own reality has an age
  // too, although its path is not laid out: it begins as a baby like every other. Only a single moment has none (-1).
  get agePhase() {
    return this.hasPhases ? this.phase : this.isThis ? LifeCourse.phaseAt(rare.livedTime(this), this.physics.lifespan) : -1;
  }
  /** How much of its span this life has lived (0 to 1). A single moment counts as grown. */
  get lived() { return this.rare === 'moment' || this.physics.lifespan <= 0 ? 1 : clamp(rare.livedTime(this) / this.physics.lifespan, 0, 1); }
  /** How this life can speak at its age: 0 first sounds, 1 babble, 2 first words, 3 simple sentences, 4 fluent (see ages.js). */
  get speechStage() { return this.alien ? ages.FLUENT : ages.stage(this.lived); }   // nobody can read an alien's script, so nobody can say how well it speaks
  /** How sure its hand is at its age, from a scribble to the symbol as it is (see ages.js). */
  get drawingHand() { return ages.hand(this.lived); }
  /** A line as this life can say it at its age: a baby only babbles, a child speaks its first words. */
  voiced(line, key = `${this.lifeId}#${this.moments.length}`) {
    return this.alien ? line : ages.say(line, this.speechStage, key, (t) => symbolOf(HUMAN, { text: t }));
  }
  /** A thought that reaches this life from another reality is in its head the way it can think it at its age. */
  hears(p) {
    if (this.alien || this.speechStage >= ages.SENTENCES) return p;
    return { ...p, thought: this.voiced(p.thought, `${this.lifeId}#${this.moments.length}#thought`), outcome: this.voiced(p.outcome) };
  }
  get phaseName() { return this.hasPhases ? this.course.phaseName(this.phase, this.ending) : EMPTY; }
  get stage() { return this.hasPhases ? this.course.stage(this.phase, this.ending) : EMPTY; }
  /** The surroundings this life is in right now (prison, street …). This reality is always settled. */
  get setting() { return this.hasPhases ? this.course.settingAt(this.phase, this.ending) : 'Settled'; }
  get resting() { return this.state === State.Sleeping; }

  /** A new reality with random physics and a random life path. The mindset starts at the path's basic mood. */
  static createRandom(name, report, practice = 0, stories = new Stories()) {
    const course = pickCourse(rnd, practice, stories);
    const mindset = round(clamp(course.mood[0] + rnd() * 0.8 - 0.4, -1, 1), 2);
    return new Reality(name, randomPhysics(), course, mindset, false, report, randInt(0, course.endings.length), stories);
  }

  /** The mind gives this reality one computation step. Returns true if the reality actually moved on. */
  step() {
    if (this.state === State.Completed || this.state === State.Aborted) return false;

    // "As soon as I sleep, the reality pauses." No subjective time passes.
    if (this.state === State.Sleeping) {
      if (--this.sleepRest <= 0) { this.state = State.Awake; this.say(Kind.Wake, this.stories.signal('Wake',rnd)); abilities.dreamOfEarlier(this, 'Wake'); }
      return false;
    }
    // Before falling asleep: the feedback flows to the mind. Then the reality falls asleep.
    if (this.state === State.Reporting) {
      if (--this.feedbackRest <= 0) {
        this.state = State.Sleeping; this.sleepRest = randInt(2, 5); this.lastFeedback = null;
        this.say(Kind.Sleep, this.stories.signal('Sleep',rnd));
        abilities.dreamOfEarlier(this, 'Sleep');
      }
      return false;
    }

    if (!this.midCycle) {
      // A rare reality made of a single moment: once that moment is there, nothing more happens inside.
      if (this.rare === 'moment' && this.subjectiveTime >= 1) {
        if (++this.held >= this.physics.lifespan) {
          this.state = State.Completed;
          this.say(Kind.System, txt('hat ihr Ergebnis gefunden und ist abgeschlossen', 'has found its result and is complete'));
        }
        return true;
      }
      this.subjectiveTime++;
      if (this.nightMode > 0) this.nightMode--;
      // Your own mindset finds its way back to the basic attitude you set.
      if (this.isThis) this.mindset += (this.attitude - this.mindset) * HOMING;

      // The life path develops in stages, from baby to retirement. Each stage recolors the mindset.
      // (A rare reality that lives backwards begins in the evening of its life and ends as a newborn.)
      const phase = LifeCourse.phaseAt(rare.livedTime(this), this.physics.lifespan);
      let told = false;
      if (this.hasPhases && phase !== this.phase) {
        told = true;
        this.phase = phase;
        this.mindset = clamp(this.mindset * 0.5 + this.course.mood[phase] * 0.5, -1, 1);
        this.say(Kind.System, this.rare === 'backwards' ? rare.younger(this, phase) : this.course.transition(phase, this.ending));
      }
      const colour = rare.findColour(this);
      if (colour) this.say(Kind.Signal, colour);
      if (wings.flutter(this)) told = true;

      const ed = this.physics.eventDensity;
      this.todo = this.rare === 'moment' ? 1 : Math.floor(ed) + (rnd() < ed % 1 ? 1 : 0);
      this.midCycle = true;
      // A new phase of life or a decision stands by itself; what happens in this cycle comes after it.
      if (told) return this.passed();
    }
    // One experience at a time: however much a cycle holds, there is a step's quiet between any two of them.
    if (wings.lateEffect(this)) return this.passed();
    if (this.todo > 0) {
      this.happening();
      if (--this.todo > 0) return this.passed();
    }
    this.midCycle = false;

    // "The light control goes straight into night mode when I cling to something for too long."
    if (this.fixation >= 1 && this.nightMode === 0) {
      this.nightMode = 3; this.fixation = 0;
      this.say(Kind.System, this.stories.signal('Night',rnd));
    }

    // "Suicide is a blue screen": rarely, a reality aborts before it has found its result.
    if (!this.isThis && !this.rare && this.phase >= 2 && rnd() < config.abortChance) {
      this.state = State.Aborted;
      this.say(Kind.System, txt('Suizid: Bluescreen, die Realität endet ohne Ergebnis und ohne Rückmeldung an den Geist', 'Suicide: blue screen, the reality ends without a result and without feedback to the Mind'));
      return true;
    }

    // "Death is not an end, it means that the reality has found its result."
    if (this.subjectiveTime >= this.physics.lifespan) {
      this.state = State.Completed;
      this.say(Kind.System, txt('hat ihr Ergebnis gefunden und ist abgeschlossen', 'has found its result and is complete'));
      return true;
    }

    return this.passed();
  }

  /** One step of its day has passed: after a while the reality falls asleep, if need be in the middle of a cycle. */
  passed() {
    // (A reality that only dreams never wakes, and a single moment has no days.)
    if (++this.awakeSinceSleep >= 6 && rnd() < 0.3 && this.rare !== 'dreamer' && this.rare !== 'moment') {
      // Before falling asleep, it tells the mind what it has experienced since its last sleep.
      this.state = State.Reporting; this.feedbackRest = 1; this.awakeSinceSleep = 0;
      this.lastFeedback = { sender: this, good: this.goodSinceSleep, bad: this.badSinceSleep, insight: round(this.insightSinceSleep, 1) };
      const good = this.goodSinceSleep, bad = this.badSinceSleep;
      const feedback = this.stories.signal('Feedback',rnd);
      this.say(Kind.System, txt(`${feedback.de}: ${good}-mal Gutes, ${bad}-mal Schlechtes`,
        `${feedback.en}: ${good}× good, ${bad}× bad`));
      this.goodSinceSleep = this.badSinceSleep = 0; this.insightSinceSleep = 0;
    }
    return true;
  }

  happening() {
    // "The mindset is connected to what happens, even for things I have no influence on."
    const p = this.physics;
    const chanceGood = clamp(0.5 + this.mindset * p.mindsetCoupling + (rnd() - 0.5) * p.noise, 0, 1);
    const good = rnd() < chanceGood;
    let strength = this.rare === 'moment' ? 1 : 0.2 + rnd() * 0.8;
    let text;

    // A premonition (perhaps via the quantum channel of another reality) comes true.
    let origin = null, storyStart = -1, gift = null, own = null, continued = null, created = null, whole = false;
    if (this.premonition && this.premonition.good === good && this.subjectiveTime >= (this.premonition.due ?? 0)) {
      const pm = this.premonition;
      origin = pm.origin;
      if (pm.due > 0) {
        // Foresight: what was foreseen long ago weighs more when it comes (see abilities.js).
        strength = Math.max(strength, .8);
        text = abilities.foreseen(pm);
      } else {
        text = both((en) => (en ? `${pm.outcome.en} (the premonition was: "${pm.thought.en}")` : `${pm.outcome.de} (Vorahnung war: "${pm.thought.de}")`));
        text.motif = pm.outcome.motif;
      }
      if (pm.outcome.early) { text.early = pm.outcome.early; text.whole = pm.outcome.whole; }
      this.premonition = null;
    // A rare reality dreams it, hears it as music, or remembers it from an earlier life (see rare.js).
    } else if (this.rare && (own = rare.event(this, good))) {
      text = own.text; origin = own.origin;
    // A memory the Mind passes on comes up in a child (see heirlooms.js).
    } else if (good && !this.alien && !this.rare && this.hasPhases && this.phase === 1 && (gift = this.stories.gift?.(this))) {
      // (It is the Mind's memory, not the child's own words: it comes up whole.)
      text = gift; whole = true;
    // Connectedness: a story that began in another reality goes on here (see abilities.js).
    } else if (good && this.handed && this.subjectiveTime >= this.handed.due && this.setting === 'Settled') {
      const told = this.handed;
      text = told.scene.text; origin = told.from; storyStart = -2; this.handed = null; continued = told.where;
      if (told.scene.later && !this.sequel) this.sequel = { scene: told.scene.later, due: this.subjectiveTime + randInt(3, 8), start: this.moments.length };
    // Creative power: the moment is the making of a figure of a completely new kind.
    // (It takes a hand that is nearly sure: a baby or a child makes none.)
    } else if (good && this.speechStage >= ages.SENTENCES && (created = abilities.create(this, strength))) {
      text = created;
    } else {
      let scene;
      // Connectedness: now and then the next part of a story is lived by another reality.
      if (good && this.sequel && this.subjectiveTime >= this.sequel.due && this.setting === 'Settled' && abilities.passStoryOn(this, this.sequel)) this.sequel = null;
      if (good && this.sequel && this.subjectiveTime>=this.sequel.due && this.setting==='Settled') {
        scene = this.sequel.scene;
        storyStart = this.sequel.start;
        this.sequel = null;
      } else {
        scene = this.stories.event(this.setting,this.agePhase,good,rnd,this.seen);
      }
      text = scene.text;
      // Each arc starts at the preceding part, even in a four-part story.
      if (!this.sequel && scene.later)
        this.sequel = {scene:scene.later,due:this.subjectiveTime+randInt(3,8),start:this.moments.length};
    }

    // What a life can say follows its age: a baby only babbles, a child speaks its first words (see ages.js).
    if (!whole) text = this.voiced(text);
    // Imagination: the symbol of a good moment may join with one this life has seen before.
    const joined = good && !origin ? abilities.imagine(this, text) : null;
    if (joined) text = joined.text;
    this.live(text, strength, good, origin, storyStart);
    if (continued) this.signal(both((en) => (en ? `goes on with a story that began in ${continued.en}` : `setzt eine Geschichte fort, die in ${continued.de} begann`)));
    if (joined) this.signal(joined.said);
  }

  /** An experience takes its place in the life: it counts, it colours the mindset, and it is told. */
  live(text, strength, good, origin, storyStart, wing = undefined) {
    const p = this.physics;
    if (good) { this.goodCount++; this.goodSinceSleep++; } else { this.badCount++; this.badSinceSleep++; }
    this.insightSinceSleep += strength;
    // What happens also colors the mindset in return. You steer "this reality" yourself.
    // Your own mindset sways with what happens. What was to be expected moves it little, a surprise more: so in the
    // long run it stays around the attitude you set instead of drifting further in its direction.
    if (this.isThis) this.mindset = clamp(this.mindset + ((good ? 1 : 0) - clamp(0.5 + this.mindset * p.mindsetCoupling, 0, 1)) * 2 * SWAY * strength, -1, 1);
    else this.mindset = clamp(this.mindset + (good ? 0.03 : -0.03) * strength + (rnd() - 0.5) * 0.06, -1, 1);
    this.insight += strength;
    if (this.points < MAX_POINTS && rnd() < strength * (good ? 0.25 + 1.6 * Math.pow(Math.max(0, this.mindset), 1.5) : 0.05)) this.points++;
    this.fixation = clamp(this.fixation + (good ? -0.25 : 0.2) + (this.mindset < -0.3 ? 0.1 : 0), 0, 1);
    // What a life takes home as its strongest experience is rather one it had words for: a moment of babble
    // counts half for that, one of first words three quarters.
    const weight = strength * (this.alien ? 1 : text.early === ages.BABBLE ? .5 : text.early === ages.FIRST_WORDS ? .75 : 1);
    if (weight > this.strongest) { this.strongest = weight; this.coreExperience = text; this.peak = this.moments.length; }
    this.moments.push({ time: this.subjectiveTime, text: this.alien ? ensureCryptic(text) : text, strength, good, origin, storyStart, wing });
    this.say(good ? Kind.Good : Kind.Bad, text);
  }

  /** A signal from inside this reality (a small decision comes up or is made, see wings.js). */
  signal(text) { this.say(Kind.Signal, text); }

  /** A line about this reality that is not one of its experiences (a wish it brings home, see wishes.js). */
  tell(text) { this.say(Kind.System, text); }

  say(kind, text) {
    // Whatever an alien reality experiences can only be written down in its own script.
    if (this.alien) text = ensureCryptic(text);
    const e = { source: this, section: this.subjectiveTime, kind, text };
    this.history.push(e);
    if (this.history.length > 40) this.history.shift();
    this.report(e);
  }

  result() {
    return { reality: this.name, lifePath: this.lifePath, subjectiveTime: this.subjectiveTime, insight: round(this.insight, 1),
      mindsetAtEnd: round(this.mindset, 2), goodCount: this.goodCount, badCount: this.badCount, coreExperience: this.coreExperience };
  }
}

/** "My waking reality is only a simulation of a larger whole": the mind (der Geist). */
export { ECHOES };

export class Mind {
  constructor() {
    this.clock = new Map(); this.account = new Map();   // every reality gets computation time at its own rhythm
    this.stories = new Stories();
    // The abilities of the Mind (see abilities.js): it knows its lives, and it sees all realities.
    this.stories.recall = () => abilities.recall(this);
    this.stories.handOn = (from, scene, origin) => abilities.handOn(this, from, scene, origin);
    this.onFelt = this.onPassedOn = null;
    this.stories.wings = new WingField(this);   // the small decisions of the lives (see wings.js)
    this.number = 1; this.newRealityIn = 0; this.nextLifeId = 0;
    this.active = []; this.completedCount = this.totalInsight = this.nextVoice = 0; this.archive = []; this.log = [];
    this.feedbackCount = 0; this.aborts = 0;
    this.practice = 0;   // average practice of the minds (0 to 1): the more, the fewer dark life paths
    this.maxActive = 14;
    this.equilibrium = 10;   // around this many realities the mind settles
    this.awake = false;
    this.nextRare = null;   // the next reality that arises is a rare one of this kind (for trials)
    this.onStarted = this.onComputed = this.onCompleted = this.onAborted = this.onReportedBack = this.onEcho = null;
    this.addToLog = (e) => { this.log.push(e); if (this.log.length > 200) this.log.shift(); };
  }

  /** Whoever watches decides the open decision of this reality (see wings.js). False: there is none (any more). */
  decide(i, option) { return wings.decide(i, option, true); }
  /** The share of lives a small decision comes up in (0: none). */
  get wingShare() { return this.stories.wings.share; }
  set wingShare(share) { this.stories.wings.share = share; }
  /** Asked whenever something could happen that takes an ability (the book of discoveries answers, see abilities.js). */
  get able() { return this.stories.able; }
  set able(f) { this.stories.able = f; }
  /** The wish the Mind carries (see wishes.js), or null: what fits it happens a little more often. */
  get wish() { return this.stories.wish; }
  set wish(w) { this.stories.wish = w; }
  /** Asked for a memory the Mind passes on to a child (see heirlooms.js). */
  get gift() { return this.stories.gift; }
  set gift(f) { this.stories.gift = f; }


  /** After the supernova: your own reality begins first, then the others follow one by one. */
  awaken() {
    if (this.awake) return;
    this.awake = true;
    this.startThis(0.2);
    this.newRealityIn = 2.5;
  }

  startThis(mindset) {
    this.start(new Reality(txt('Diese Realität', 'This reality'), { ...OUR_PHYSICS, lifespan: randInt(80, 101) }, YOU, mindset, true, this.addToLog, 0, this.stories));
  }

  startRandom() {
    const n = ++this.number;
    const life = Reality.createRandom(txt(`Realität ${n}`, `Reality ${n}`), this.addToLog, this.practice, this.stories);
    perhapsRare(this, life);
    this.start(life);
    if (life.rare) life.tell(rareOf(life.rare).arises);
  }

  start(i) {
    i.lifeId = ++this.nextLifeId;
    i.voice = this.nextVoice;
    this.nextVoice = (this.nextVoice+29)%80;
    this.active.push(i);
    this.clock.set(i, 0.6 + rnd());
    this.account.set(i, rnd());
    this.onStarted?.(i);
  }

  /**
   * "There is no time, everything happens at once." There is no shared clock: the mind only hands out
   * computation steps, each reality at its own fluctuating rhythm. "rate" only determines how fast we watch.
   */
  compute(rate) {
    for (const i of [...this.active]) {
      this.account.set(i, this.account.get(i) + rate * this.clock.get(i) * (0.3 + rnd() * 1.4));
      while (this.account.get(i) >= 1 && i.state !== State.Completed && i.state !== State.Aborted) {
        this.account.set(i, this.account.get(i) - 1);
        const before = i.state;
        // Only an awake reality is computed further and can send out quantum echoes.
        if (i.step()) {
          this.onComputed?.(i);
          // Once per cycle, however many steps it takes: perhaps an echo, perhaps the mood of another reality.
          if (!i.midCycle) {
            if (i.state === State.Awake && rnd() < 0.04) this.sendEcho(i);
            abilities.perhapsFeel(this, i);
          }
        }
        // After waking it lies there quietly for a while (longer or shorter) before anything happens to it.
        if (before === State.Sleeping && i.state === State.Awake) this.account.set(i, -(0.3 + 0.9 * rnd()));
        if (before === State.Awake && i.state === State.Reporting && i.lastFeedback) {
          this.feedbackCount++;
          this.onReportedBack?.(i.lastFeedback);
        }
      }
      if (i.state === State.Completed) {
        this.active.splice(this.active.indexOf(i), 1);
        this.clock.delete(i); this.account.delete(i);   // nothing may stay behind for a finished reality
        const life = i.result();
        this.completedCount++;
        this.totalInsight += life.insight;
        // Keep only complete tracks, without retaining any live realities: the very first lives (the childhood
        // memories) for good, the most recent ones, and a few that carried a memory the Mind passes on (see
        // heirlooms.js). When the Afterglow is full, the oldest of the others makes room.
        if (i.moments.length) {
          const number = this.completedCount;   // the how-manieth life to find its result
          this.archive.unshift({ ...life, hue: i.physics.hue, events: i.moments, peak: i.peak, alien: i.alien, voice: i.voice, lifeId: i.lifeId, isThis: i.isThis,
            number, childhood: number <= CHILDHOOD_LIVES, rare: i.rare ?? undefined, wing: i.turn?.byHand || undefined });
          // The newest few lives in which a hand decided stay as well (see wings.js).
          this.archive.filter((a) => a.wing).slice(WING_LIVES).forEach((a) => { a.wing = undefined; });
          while (this.archive.length > AFTERGLOW_LIVES) {
            let oldest = this.archive.length - 1;
            while (oldest > 0 && (this.archive[oldest].childhood || this.archive[oldest].heirloom || this.archive[oldest].rare || this.archive[oldest].wing)) oldest--;
            this.archive.splice(oldest, 1);
          }
        }
        this.onCompleted?.(i);
        // When your own reality has found its result, a new one begins. You take your mindset with you.
        if (i.isThis) this.startThis(i.attitude);
      } else if (i.state === State.Aborted) {
        // Blue screen: the reality disappears, its value is lost.
        this.active.splice(this.active.indexOf(i), 1);
        this.clock.delete(i); this.account.delete(i);
        this.aborts++;
        this.onAborted?.(i);
      }
    }
  }

  /**
   * "There are many more realities running in parallel, possibly infinitely many."
   * After the supernova the realities appear one by one until an equilibrium of about ten is reached.
   */
  spawn(seconds) {
    if (!this.awake) return;
    this.newRealityIn -= seconds;
    if (this.newRealityIn > 0) return;
    let n = this.active.length;
    if (n < this.maxActive && (n < this.equilibrium || rnd() < 0.4)) this.startRandom();
    n = this.active.length;
    const growing = this.completedCount === 0 && this.aborts === 0;   // the first build-up after the supernova
    this.newRealityIn = n < this.equilibrium ? (growing ? 3.5 + rnd() * 3 : 5 + rnd() * 9) : 30 + rnd() * 40;
  }

  /** "The realities possibly communicate via quantum processes." */
  sendEcho(sender) {
    // Whoever sleeps or is just falling asleep receives no echoes. Alien realities do not understand our thoughts.
    const targets = this.active.filter((a) => a !== sender && a.state === State.Awake && !a.premonition && !rare.apart(a));
    if (targets.length === 0) return;
    const target = targets[randInt(0, targets.length)];
    // Foresight: now and then it reaches far ahead (see abilities.js).
    // A baby or a child has it in its head the way it can think at its age.
    const v = target.hears(abilities.perhapsFar(this, { ...this.stories.draw(ECHOES,rnd), origin: {lifeId: sender.lifeId, cycle: sender.subjectiveTime} }, target));
    target.premonition = v;
    const from = sender.name;
    this.addToLog({ source: target, section: target.subjectiveTime, kind: Kind.Signal,
      text: both((en) => (v.due > 0
        ? (en ? `A thought of something far ahead keeps circling: "${v.thought.en}" (echo from ${from.en})` : `Ein Gedanke an etwas weit Entferntes kreist im Kopf: "${v.thought.de}" (Echo aus ${from.de})`)
        : (en ? `A thought keeps circling: "${v.thought.en}" (echo from ${from.en})` : `Ein Gedanke kreist im Kopf: "${v.thought.de}" (Echo aus ${from.de})`))) });
    this.onEcho?.(sender, target, v);
  }
}

// ---------------------------------------------------------------------------------------------
// "There is not only me, but many others. They appeared to me as bright balls of light.
//  We could interact with each other, but we are still practising and finding out how it all works."
export class LightBall {
  constructor(name, hue, isYou, skill) {
    this.name = name; this.hue = hue; this.isYou = isYou; this.skill = skill;
    this.present = false;   // the minds in the distance only join one by one after the supernova
    this.attempts = 0; this.hit = 0; this.received = 0;
  }
  /** The name at the start of a sentence ("Your mind interacts …"). */
  get subject() { return this.isYou ? txt('Dein Geist', 'Your mind') : this.name; }
  /** The name after "with" ("… interacts with your mind"). */
  get object() { return this.isYou ? txt('deinem Geist', 'your mind') : this.name; }
}

export class Interaction {
  constructor(sender, target, hit, strength) { this.sender = sender; this.target = target; this.hit = hit; this.strength = strength; }
  get manner() {
    return !this.hit ? txt('daneben', 'missed') : this.strength < 0.6 ? txt('getroffen, aber sehr zart', 'hit, but very gently')
      : this.strength > 1.4 ? txt('getroffen, etwas zu fest', 'hit, a little too hard') : txt('getroffen, genau richtig', 'hit, just right');
  }
  get text() {
    return both((en) => (en ? `${this.sender.subject.en} interacts with ${this.target.object.en}: ${this.manner.en}`
      : `${this.sender.subject.de} interagiert mit ${this.target.object.de}: ${this.manner.de}`));
  }
}

export class Community {
  /** Every mind begins unpractised: all of the practice is earned by interacting. */
  constructor(others) {
    this.nextAttempt = 2; this.history = [];
    this.balls = [new LightBall(txt('dein Geist', 'your mind'), 35, true, 0)];
    for (let i = 1; i <= others; i++) this.balls.push(new LightBall(txt(`Geist ${i}`, `Mind ${i}`), randInt(0, 360), false, 0));
  }
  get averageSkill() {
    const p = this.balls.filter((b) => b.present);
    return p.length ? p.reduce((s, b) => s + b.skill, 0) / p.length : 0;
  }

  /** From time to time a light ball tries to interact with another one (only among those already present). */
  practise(step) {
    this.nextAttempt -= step;
    if (this.nextAttempt > 0) return null;
    this.nextAttempt = 2 + rnd() * 4;
    const present = this.balls.filter((b) => b.present);
    if (present.length < 2) return null;
    const sender = present[randInt(0, present.length)];
    const others = present.filter((b) => b !== sender);
    return this.interact(sender, others[randInt(0, others.length)]);
  }

  interact(sender, target) {
    sender.attempts++;
    // Whoever has practised little often misses ...
    const hit = rnd() < 0.2 + 0.75 * sender.skill;
    // ... and can hardly dose the force: sometimes too gentle, sometimes too hard.
    const strength = Math.max(0.15, 1 + (rnd() * 2 - 1) * (1 - sender.skill) * 0.9);
    return new Interaction(sender, target, hit, strength);
  }

  arrive(s) {
    const {sender, target, hit} = s;
    if (hit) { sender.hit++; target.received++; }
    // Only a hit is progress: the sender learns, and whoever is addressed learns how it feels. Your own mind learns a little more slowly.
    const pace = (b) => (b.isYou ? 0.6 : 1);
    if (hit) {
      sender.skill = Math.min(1, sender.skill + (1 - sender.skill) * 0.05 * pace(sender));
      target.skill = Math.min(1, target.skill + (1 - target.skill) * 0.015 * pace(target));
    }
    this.history.push(s);
    if (this.history.length > 50) this.history.shift();
  }
}

export { str };
