// The model behind the 3D view. Every rule here traces back to a line in the theory notes (Lifetheory).
import { txt, pair, both, EMPTY, ensureCryptic, str } from './lang.js';
import { LifeCourse, pickCourse, YOU } from './lifepaths.js';

export const State = { Awake: 'Awake', Reporting: 'Reporting', Sleeping: 'Sleeping', Completed: 'Completed', Aborted: 'Aborted' };
export const Kind = { Good: 'Good', Bad: 'Bad', Signal: 'Signal' };

const rnd = Math.random;
const randInt = (a, b) => a + Math.floor(rnd() * (b - a));   // a ≤ x < b
const round = (x, d) => { const f = 10 ** d; return Math.round(x * f) / f; };
const clamp = (x, a, b) => Math.min(b, Math.max(a, x));

/** "The physical laws are fixed and unchangeable in this reality." Other realities run with other parameters. */
export const OUR_PHYSICS = { gravity: 9.81, lightSpeed: 1.0, elasticity: 0.75, noise: 0.30, mindsetCoupling: 0.35, eventDensity: 1.0, lifespan: 500, hue: 205 };

export function randomPhysics() {
  return {
    gravity: round(rnd() * 25, 2), lightSpeed: round(0.3 + rnd() * 2.5, 2), elasticity: round(0.3 + rnd() * 0.7, 2),
    noise: round(0.1 + rnd() * 0.4, 2), mindsetCoupling: round(rnd() * 0.5, 2), eventDensity: round(0.5 + rnd() * 1.5, 2),
    lifespan: randInt(35, 90), hue: randInt(0, 360),
  };
}

const GOOD_EVENTS = [
  'Ein alter Freund meldet sich nach Jahren spontan~An old friend gets in touch out of the blue after years',
  'Es läuft einfach alles~Everything just works out',
  'Eine unerwartete Gelegenheit taucht auf~An unexpected opportunity turns up',
  'Jemand meldet sich, an den man gerade gedacht hat~Someone you were just thinking of gets in touch',
  'Eine Tür geht auf, an die man nicht geklopft hat~A door opens that you never knocked on',
  'Ein Fremder hält den letzten Bus auf~A stranger holds the last bus',
  'Im alten Mantel steckt noch Geld~There is still money in an old coat',
  'Jemand hat den verlorenen Schlüssel abgegeben~Someone has handed in the missing key',
  'Ein Brief kommt mit Jahren Verspätung an~A letter arrives years late',
  'Die ganze Straße riecht nach frischem Brot~The whole street smells of fresh bread',
  'Im Wartezimmer beginnt eine Freundschaft~A friendship begins in a waiting room',
  'Jemand hebt das letzte Stück Kuchen auf~Someone saves the last slice of cake',
  'Zwei fangen gleichzeitig an, sich zu entschuldigen~Two people start apologising at the same time',
  'Ein schiefer Ton bringt den ganzen Chor zum Lachen~One wrong note makes the whole choir laugh',
  'In einer Mauerritze blüht eine Sonnenblume~A sunflower blooms in a crack in the wall',
  'Jemand erinnert sich an ein kleines Versprechen~Someone remembers a small promise',
  'Ein Umweg führt zu einer Wiese voller Glühwürmchen~A detour leads to a meadow full of fireflies',
].map(pair);

const BAD_EVENTS = [
  'Etwas geht aus heiterem Himmel kaputt~Something breaks out of the blue',
  'Ein Plan zerfällt ohne erkennbaren Grund~A plan falls apart for no apparent reason',
  'Ein Termin platzt ohne Vorwarnung~An appointment falls through without warning',
  'Etwas geht verloren, das eben noch da war~Something gets lost that was there a moment ago',
  'Ein Streit entsteht aus dem Nichts~An argument arises out of nowhere',
  'Der letzte Zug fährt vor der Nase weg~The last train pulls away a second too soon',
  'Ein Foto verblasst ausgerechnet an den Gesichtern~The faces are the first to fade in a photo',
  'Der Schlüssel bricht im Schloss ab~The key snaps in the lock',
  'Die Lieblingstasse zerspringt beim Abwasch~A favourite mug shatters in the sink',
  'Der Regen wäscht die Kreidezeichnung fort~Rain washes away a chalk drawing',
  'Ein vertrauter Laden ist über Nacht verschwunden~A familiar shop is gone overnight',
  'Ein Scherz trifft einen wunden Punkt~A joke touches a nerve',
  'Ein Geheimnis wird vor allen ausgeplaudert~A secret is blurted out in public',
  'Mitten in der Nacht tropft es von der Decke~Water drips from the ceiling in the dead of night',
  'Der Sturm fällt den alten Baum im Hof~A storm brings down the old tree in the yard',
  'Eine Nachricht geht an die falsche Person~A message goes to the wrong person',
  'Die Bühne bleibt leer, das Konzert fällt aus~The stage stays empty as the concert is called off',
].map(pair);

export const config = { abortChance: 0.001 };

export class Reality {
  constructor(name, physics, course, mindset, isThis, report, ending = 0) {
    this.name = name; this.physics = physics; this.course = course; this.mindset = mindset; this.isThis = isThis;
    this.report = report; this.ending = ending;
    this.phase = 0; this.state = State.Awake; this.subjectiveTime = 0; this.insight = 0;
    this.goodCount = 0; this.badCount = 0; this.fixation = 0; this.nightMode = 0;
    this.premonition = null; this.history = [];
    this.coreExperience = txt('noch keine', 'none yet'); this.strongest = 0;
    this.moments = []; this.peak = 0;
    this.sleepRest = 0; this.awakeSinceSleep = 0; this.feedbackRest = 0;
    this.goodSinceSleep = 0; this.badSinceSleep = 0; this.insightSinceSleep = 0;
    this.lastFeedback = null;
  }
  get lifePath() { return this.course.name; }
  get alien() { return this.course.alien; }
  get hasPhases() { return !this.isThis; }
  get phaseName() { return this.hasPhases ? this.course.phaseName(this.phase, this.ending) : EMPTY; }
  get stage() { return this.hasPhases ? this.course.stage(this.phase, this.ending) : EMPTY; }
  /** The surroundings this life is in right now (prison, street …). This reality is always settled. */
  get setting() { return this.hasPhases ? this.course.settingAt(this.phase, this.ending) : 'Settled'; }
  get resting() { return this.state === State.Sleeping; }

  /** A new reality with random physics and a random life path. The mindset starts at the path's basic mood. */
  static createRandom(name, report, practice = 0) {
    const course = pickCourse(rnd, practice);
    const mindset = round(clamp(course.mood[0] + rnd() * 0.8 - 0.4, -1, 1), 2);
    return new Reality(name, randomPhysics(), course, mindset, false, report, randInt(0, course.endings.length));
  }

  /** The mind gives this reality one computation step. Returns true if the reality actually moved on. */
  step() {
    if (this.state === State.Completed || this.state === State.Aborted) return false;

    // "As soon as I sleep, the reality pauses." No subjective time passes.
    if (this.state === State.Sleeping) {
      if (--this.sleepRest <= 0) { this.state = State.Awake; this.say(Kind.Signal, txt('wacht auf, die Realität läuft weiter', 'wakes up, the reality continues')); }
      return false;
    }
    // Before falling asleep: the feedback flows to the mind. Then the reality falls asleep.
    if (this.state === State.Reporting) {
      if (--this.feedbackRest <= 0) {
        this.state = State.Sleeping; this.sleepRest = randInt(2, 5); this.lastFeedback = null;
        this.say(Kind.Signal, txt('schläft ein, ruht und pausiert', 'falls asleep, rests and pauses'));
      }
      return false;
    }

    this.subjectiveTime++;
    if (this.nightMode > 0) this.nightMode--;

    // The life path develops in stages, from baby to retirement. Each stage recolors the mindset.
    const phase = LifeCourse.phaseAt(this.subjectiveTime, this.physics.lifespan);
    if (this.hasPhases && phase !== this.phase) {
      this.phase = phase;
      this.mindset = clamp(this.mindset * 0.5 + this.course.mood[phase] * 0.5, -1, 1);
      this.say(Kind.Signal, this.course.transition(phase, this.ending));
    }

    const ed = this.physics.eventDensity;
    const count = Math.floor(ed) + (rnd() < ed % 1 ? 1 : 0);
    for (let i = 0; i < count; i++) this.happening();

    // "The light control goes straight into night mode when I cling to something for too long."
    if (this.fixation >= 1 && this.nightMode === 0) {
      this.nightMode = 3; this.fixation = 0;
      this.say(Kind.Signal, txt('Zu lange festgehangen: Die Lichtsteuerung springt direkt in den Nachtmodus', 'Stuck for too long: the light control jumps straight into night mode'));
    }

    // "Suicide is a blue screen": rarely, a reality aborts before it has found its result.
    if (!this.isThis && this.phase >= 2 && rnd() < config.abortChance) {
      this.state = State.Aborted;
      this.say(Kind.Signal, txt('Suizid: Bluescreen, die Realität endet ohne Ergebnis und ohne Rückmeldung an den Geist', 'Suicide: blue screen, the reality ends without a result and without feedback to the Mind'));
      return true;
    }

    // "Death is not an end, it means that the reality has found its result."
    if (this.subjectiveTime >= this.physics.lifespan) {
      this.state = State.Completed;
      this.say(Kind.Signal, txt('hat ihr Ergebnis gefunden und ist abgeschlossen', 'has found its result and is complete'));
      return true;
    }

    if (++this.awakeSinceSleep >= 6 && rnd() < 0.3) {
      // Before falling asleep, it tells the mind what it has experienced since its last sleep.
      this.state = State.Reporting; this.feedbackRest = 1; this.awakeSinceSleep = 0;
      this.lastFeedback = { sender: this, good: this.goodSinceSleep, bad: this.badSinceSleep, insight: round(this.insightSinceSleep, 1) };
      const good = this.goodSinceSleep, bad = this.badSinceSleep;
      this.say(Kind.Signal, both((en) => (en ? `sends feedback to the Mind before sleeping: ${good}× good, ${bad}× bad`
        : `schickt vor dem Schlafen eine Rückmeldung an den Geist: ${good}-mal Gutes, ${bad}-mal Schlechtes`)));
      this.goodSinceSleep = this.badSinceSleep = 0; this.insightSinceSleep = 0;
    }
    return true;
  }

  happening() {
    // "The mindset is connected to what happens, even for things I have no influence on."
    const p = this.physics;
    const chanceGood = clamp(0.5 + this.mindset * p.mindsetCoupling + (rnd() - 0.5) * p.noise, 0, 1);
    const good = rnd() < chanceGood;
    const strength = 0.2 + rnd() * 0.8;
    const general = good ? GOOD_EVENTS : BAD_EVENTS;
    let text = (this.hasPhases ? this.course.eventText(this.phase, this.ending, good, rnd) : null)
      ?? general[randInt(0, general.length)];

    // A premonition (perhaps via the quantum channel of another reality) comes true.
    let origin = null;
    if (this.premonition && this.premonition.good === good) {
      const pm = this.premonition;
      origin = pm.origin;
      text = both((en) => (en ? `${pm.outcome.en} (the premonition was: "${pm.thought.en}")` : `${pm.outcome.de} (Vorahnung war: "${pm.thought.de}")`));
      this.premonition = null;
    }

    if (good) { this.goodCount++; this.goodSinceSleep++; } else { this.badCount++; this.badSinceSleep++; }
    this.insightSinceSleep += strength;
    // What happens also colors the mindset in return. You steer "this reality" yourself.
    if (!this.isThis) this.mindset = clamp(this.mindset + (good ? 0.03 : -0.03) * strength + (rnd() - 0.5) * 0.06, -1, 1);
    this.insight += strength;
    this.fixation = clamp(this.fixation + (good ? -0.25 : 0.2) + (this.mindset < -0.3 ? 0.1 : 0), 0, 1);
    if (strength > this.strongest) { this.strongest = strength; this.coreExperience = text; this.peak = this.moments.length; }
    this.moments.push({ time: this.subjectiveTime, text: this.alien ? ensureCryptic(text) : text, strength, good, origin });
    this.say(good ? Kind.Good : Kind.Bad, text);
  }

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
export const ECHOES = [
  { thought: txt('Ich stelle noch eine Tasse hin', 'I’ll set out another cup'), outcome: txt('Ein alter Freund steht vor der Tür', 'An old friend is at the door'), good: true },
  { thought: txt('Woher kenne ich diese Melodie?', 'How do I know this tune?'), outcome: txt('Die Spieluhr aus der Kindheit taucht wieder auf', 'A childhood music box turns up'), good: true },
  { thought: txt('Heute bleibe ich länger wach', 'I’ll stay up late tonight'), outcome: txt('Polarlichter über den Dächern', 'Northern lights dance above the rooftops'), good: true },
  { thought: txt('Ich sollte das Buch noch einmal aufschlagen', 'I should open that book again'), outcome: txt('Zwischen den Seiten liegt ein Liebesbrief', 'A love letter lies between the pages'), good: true },
  { thought: txt('Ich muss zur alten Brücke', 'I need to go to the old bridge'), outcome: txt('Dort wartet jemand mit zwei Angelruten', 'Someone is waiting there with two fishing rods'), good: true },
  { thought: txt('Wo sind die Kerzen?', 'Where are the candles?'), outcome: txt('Im ganzen Viertel fällt der Strom aus', 'The whole neighbourhood loses power'), good: false },
  { thought: txt('Heute lieber die Treppe', 'I’ll take the stairs today'), outcome: txt('Der Aufzug bleibt zwischen zwei Etagen stecken', 'The lift gets stuck between floors'), good: false },
  { thought: txt('Habe ich das Fenster zugemacht?', 'Did I close the window?'), outcome: txt('Ein Windstoß fegt alle Noten vom Klavier', 'A gust sweeps the sheet music off the piano'), good: false },
  { thought: txt('Ich sollte mir die Nummer aufschreiben', 'I should write that number down'), outcome: txt('Das Handy landet im Wasser', 'The phone falls into the water'), good: false },
  { thought: txt('Es ist so still im Garten', 'The garden is so quiet'), outcome: txt('Das Nest liegt unter dem Apfelbaum', 'The nest lies beneath the apple tree'), good: false },
  { thought: txt('Ich sollte den Koffer markieren', 'I should mark my suitcase'), outcome: txt('Ein Fremder nimmt den falschen Koffer mit', 'A stranger walks off with the wrong suitcase'), good: false },
  { thought: txt('Ich sollte mal wieder an ihn denken', 'I should think of him again'), outcome: txt('Ein alter Freund meldet sich nach Jahren spontan', 'An old friend gets in touch out of the blue after years'), good: true },
  { thought: txt('Heute nimm lieber einen Schirm mit', 'Better take an umbrella today'), outcome: txt('Ein Wolkenbruch aus heiterem Himmel', 'A cloudburst out of a clear sky'), good: false },
  { thought: txt('Heute wird etwas gut', 'Something good will happen today'), outcome: txt('Es läuft einfach alles', 'Everything just works out'), good: true },
];

export class Mind {
  constructor() {
    this.clock = new Map(); this.account = new Map();   // every reality gets computation time at its own rhythm
    this.number = 1; this.newRealityIn = 0; this.nextLifeId = 0;
    this.active = []; this.completedCount = this.totalInsight = this.nextVoice = 0; this.archive = []; this.log = [];
    this.feedbackCount = 0; this.aborts = 0;
    this.practice = 0;   // average practice of the minds (0 to 1): the more, the fewer dark life paths
    this.maxActive = 14;
    this.equilibrium = 10;   // around this many realities the mind settles
    this.awake = false;
    this.onStarted = this.onComputed = this.onCompleted = this.onAborted = this.onReportedBack = this.onEcho = null;
    this.addToLog = (e) => { this.log.push(e); if (this.log.length > 200) this.log.shift(); };
  }


  /** After the supernova: your own reality begins first, then the others follow one by one. */
  awaken() {
    if (this.awake) return;
    this.awake = true;
    this.startThis(0.2);
    this.newRealityIn = 2.5;
  }

  startThis(mindset) {
    this.start(new Reality(txt('Diese Realität', 'This reality'), { ...OUR_PHYSICS, lifespan: randInt(80, 101) }, YOU, mindset, true, this.addToLog));
  }

  startRandom() {
    const n = ++this.number;
    this.start(Reality.createRandom(txt(`Realität ${n}`, `Reality ${n}`), this.addToLog, this.practice));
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
          if (i.state === State.Awake && rnd() < 0.04) this.sendEcho(i);
        }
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
        // Keep only the most recent complete tracks, without retaining any live realities.
        if (i.moments.length) {
          this.archive.unshift({ ...life, hue: i.physics.hue, events: i.moments, peak: i.peak, alien: i.alien, voice: i.voice, lifeId: i.lifeId, isThis: i.isThis });
          if (this.archive.length > 24) this.archive.pop();
        }
        this.onCompleted?.(i);
        // When your own reality has found its result, a new one begins. You take your mindset with you.
        if (i.isThis) this.startThis(i.mindset);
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
    const targets = this.active.filter((a) => a !== sender && a.state === State.Awake && !a.premonition && !a.alien);
    if (targets.length === 0) return;
    const target = targets[randInt(0, targets.length)];
    const v = { ...ECHOES[randInt(0, ECHOES.length)], origin: {lifeId: sender.lifeId, cycle: sender.subjectiveTime} };
    target.premonition = v;
    const from = sender.name;
    this.addToLog({ source: target, section: target.subjectiveTime, kind: Kind.Signal,
      text: both((en) => (en ? `A thought keeps circling: "${v.thought.en}" (echo from ${from.en})` : `Ein Gedanke kreist im Kopf: "${v.thought.de}" (Echo aus ${from.de})`)) });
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
  constructor(others) {
    this.nextAttempt = 2; this.history = [];
    this.balls = [new LightBall(txt('dein Geist', 'your mind'), 35, true, 0.15)];
    for (let i = 1; i <= others; i++) this.balls.push(new LightBall(txt(`Geist ${i}`, `Mind ${i}`), randInt(0, 360), false, rnd() * 0.3));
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
