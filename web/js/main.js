// MindSim 3D: a presentation of the theory (web version).
// Mouse-only controls: drag = rotate, mouse wheel = zoom, click = pick a reality or a mind,
// everything else via the buttons at the bottom right and in the panels.
// Parts: model.js (the rules), scene.js (the 3D view), overlay.js (labels, blue screen, glow at the edge),
// ui.js (panels), thesesview.js (the theses and the proof).
import { THREE, clamp, smooth, rand } from './gfx.js';
import { lang } from './lang.js';
import { Mind, Community, State, Kind, config, MAX_POINTS } from './model.js';
import { UI } from './ui.js';
import { WingView } from './wingview.js';
import { ThesesView, ProofView } from './thesesview.js';
import { updateResonance, rememberSimilarity } from './resonance.js';
import { returnPath } from './homecoming.js';
import { updateDream, updateFigure, picture } from './dreams.js';
import { createAfterglow } from './afterglow.js';
import { Scene } from './scene.js';
import { MoonSystem } from './moons.js';
import { emitSparks } from './sparks.js';
import { Overlay } from './overlay.js';
import { Details, stepOf } from './details.js';
import { Sfx } from './audio.js';
import { Music } from './music.js';
import { MusicView } from './musicview.js';
import { watchForHelp } from './helpseen.js';
import { Journal, Witness, giftOf } from './gift.js';
import { Book, Scout, STARS } from './book.js';
import { BookView } from './bookview.js';
import { plain as plainSky, universeJson } from './universe.js';
import { ExpanseView } from './expanseview.js';
import { FAR_OUT, farNew, nextFar, beginFar, updateFar, farTarget, farPlace, startSights } from './tourfar.js';
import { SightView } from './sightview.js';

/** Critically damped spring: starts gently, arrives gently, never overshoots (exact for any frame time). Returns [value, speed]. */
function glide(value, speed, goal, stiffness, dt) {
  const away = value - goal, push = (speed + stiffness * away) * dt, fade = Math.exp(-stiffness * dt);
  return [goal + (away + push) * fade, (speed - stiffness * push) * fade];
}

const VISIT_LENGTH = 11, HOMEWARD = 3*VISIT_LENGTH;
const R = 1.5;   // radius of a reality bubble
const rnd = Math.random;
// Reused for picking (hover asks every frame) and for the orbits of the realities.
const PICK = { ndc: new THREE.Vector2(), caster: new THREE.Raycaster(), sphere: new THREE.Sphere(), point: new THREE.Vector3(), center: new THREE.Vector3() };
const X_AXIS = new THREE.Vector3(1, 0, 0), Y_AXIS = new THREE.Vector3(0, 1, 0);

const ORIGIN = { x: 0, y: 0, z: 0 };
class Bubble {
  constructor(reality) {
    this.reality = reality;
    this.orbitRadius = reality.isThis ? 9 : rand(7, 16);
    this.tilt = rand(-0.45, 0.45); this.node = rand(0, Math.PI * 2); this.phase = rand(0, Math.PI * 2);
    this.angle = this.phase;
    this.light = 1; this.size = 0; this.pulse = 0;
    this.seenMoments = 0; this.figureAge = 12; this.figureFade = 0; this.figure = [];
    this.echoStep = 1; this.echoDelay = 0; this.rebirth = -1; this.shadow = 0;
    this.sleep = 0;           // 0 = awake, 1 = fully at rest (soft transition for the resting animation)
    this.streamTimer = 0; this.streamRest = 0; this.noteStep = 0;
    this.markTimer = 0;
    this.position = new THREE.Vector3();
    const N = MAX_POINTS;
    this.particles = new Float32Array(N * 3); this.velocity = new Float32Array(N * 3); this.restPlace = new Float32Array(N * 3);
    for (let k = 0; k < N; k++) {
      for (let c = 0; c < 3; c++) { this.particles[k * 3 + c] = rand(-1, 1) * 0.6; this.velocity[k * 3 + c] = rand(-1, 1); }
      // Rest place: a flat hollow at the bottom of the bubble.
      const a = rand(0, Math.PI * 2), d = Math.sqrt(rand(0, 1)) * 0.6;
      this.restPlace[k * 3] = Math.cos(a) * d; this.restPlace[k * 3 + 1] = -0.98 + rand(0, 0.16) + d * d * 0.35; this.restPlace[k * 3 + 2] = Math.sin(a) * d;
    }
    this.returning = false; this.returnT = 0;
    this.bluescreen = false;   // Abort: the bubble freezes, turns blue and goes out. Nothing travels to the mind.
  }
}
Bubble.RADIUS = R;

export class View {
  /**
   * Once a frame. The sky follows the book: it is painted again when the book is another one, when a discovery has
   * been made, and from time to time as lives come home (ever more rarely, as every single life changes less).
   */
  /** The sky of this Mind as text: what the moving background is made from (and what the tests compare with the Windows version). */
  universeText(book = null) { return universeJson(book ? book.sky() : this.universe); }

  tendSky() {
    const book = this.book, sky = this.scene?.atmosphere;
    if (!sky?.targets || !book) return;
    if (book === this.skyBook && book.found.length === this.skyFound && book.lives >= this.skyLives && book.lives - this.skyLives < 5 + Math.floor(this.skyLives / 50)) return;
    this.skyBook = book; this.skyLives = book.lives; this.skyFound = book.found.length;
    this.universe = book.sky();
    sky.paintSky(this.universe);
  }

  constructor(atmosphere, chapters) {
    this.SPEED_DEFAULT = 0.12; this.SPEED_MIN = 0.01; this.SPEED_MAX = 4; this.SPEED_STEP = 1.25;
    // Intro: the supernova.
    this.GLIMMER_AT = 0.8; this.IGNITE_AT = 2.6; this.AWAKEN_AT = 6; this.INTRO_END = 6.6;
    this.introTime = 0; this.viewTime = 0; this.heartbeat = this.unison = this.nextKinship = 0;
    this.speed = this.SPEED_DEFAULT; this.paused = false;
    this.help = false; this.aiNote = false; this.ui = 1;
    // The gift of the morning (see gift.js): what happened since you last moved the mouse, and the card that tells it.
    // So long nobody has to have touched anything, and so long the world has to have been running meanwhile (seconds).
    this.GIFT_AWAY = 30 * 60; this.GIFT_RUN = 10 * 60;
    this.sinceSeen = new Journal(); this.gift = null; this.giftOpen = false; this.giftCall = false; this.giftWait = 0;
    this.lastActivity = performance.now();
    // The book of discoveries (see book.js): what happened for the first time, kept in this browser.
    this.farGlow = 0; this.scenePointer = null;
    this.book = Book.open(); this.bookGlow = 0; this.bookSoundAt = -100; this.discoverAt = 0;
    this.yaw = 0.6; this.pitch = 0.35; this.zoomTarget = this.distance = 26; this.mindPulse = 0;
    this.camTarget = new THREE.Vector3();
    // Camera moves started by the controls glide softly in and out; what the hand does (drag, wheel, pinch) responds at once and only comes to rest softly.
    this.yawGoal = this.yaw; this.pitchGoal = this.pitch; this.yawSpeed = this.pitchSpeed = this.zoomSpeed = 0;
    this.zoomByHand = false; this.dragging = false; this.targetSpeed = new THREE.Vector3();
    this.selected = null; this.selectedBall = null;
    // What the camera turns around. It stays when the panel of the selection is closed (click into the void).
    this.focusBubble = null; this.focusBall = null;
    // The camera tour's flights to the unknown expanses (see tourfar.js).
    this.far = null; this.farRound = null; this.focusFar = null; this.farShown = new Set(); this.farPoint = new THREE.Vector3();
    this.reducedTour = matchMedia('(prefers-reduced-motion: reduce)').matches;
    this.tourEnabled = !this.reducedTour;
    this.visited = new Set();
    this.idle = this.tourTime = 0;
    this.duetStart = -14; this.nextRecall = 0;
    this.hoverFromList = null; this.hoverAt = { x: 0, y: 0 }; this.hoverScene = null; this.hoverScenePos = { x: 0, y: 0 };
    this.wideBlend = this.lookBack = 0;
    this.bubbles = new Map();
    this.sparks = []; this.pulses = []; this.quantum = []; this.nextQuantum = 0; this.flights = []; this.returnFlows = []; this.sleepMarks = [];
    this.novaDust = []; this.nebula = []; this.shellPoints = [];
    this.readCount = 0; this.fixed = null;
    this.details = new Details(this);
    this.audio = this.details.audio;
    this.music = new Music(this);

    this.newMind();
    // "There is not only me, but many others. They appeared to me as bright balls of light."
    // Light ball 0 is your own mind in the middle, the others float in the distance.
    this.community = new Community(6);
    const n = this.community.balls.length;
    const z = () => new Array(n).fill(0);
    this.ballPlace = Array.from({ length: n }, () => new THREE.Vector3());
    this.wobble = Array.from({ length: n }, () => new THREE.Vector3());
    this.wobbleVelocity = Array.from({ length: n }, () => new THREE.Vector3());
    this.ballFlash = z(); this.ballSelection = z(); this.ballMoons = Array.from({ length: n }, () => null); this.ballAngle = z(); this.ballDistance = z(); this.ballHeight = z(); this.ballDrift = z();
    this.ballArrival = z(); this.ballArrivalAt = z();
    for (let i = 1; i < n; i++) {
      this.ballArrivalAt[i] = this.AWAKEN_AT + 3 + (i - 1) * 5 + rand(0, 2.5);
      this.ballAngle[i] = (i * Math.PI * 2) / (n - 1) + 0.4;
      this.ballDistance[i] = rand(36, 50); this.ballHeight[i] = rand(-10, 10);
      this.ballDrift[i] = rand(0.012, 0.03) * (rnd() < 0.5 ? -1 : 1);
      this.ballMoons[i] = new MoonSystem(rnd, this.community.balls[i].hue, this.community.balls[i].skill, i - 1);
    }
    this.moveLightBalls(0);

    this.skySource = atmosphere;   // the shader of the sky as text: the moving background takes it along (universeview.js)
    this.universe = plainSky();
    this.scene = new Scene(this, atmosphere);
    this.skyShader = atmosphere;
    this.overlay = new Overlay(this);
    this.thesesView = new ThesesView(this, chapters);
    this.proofView = new ProofView(this);
    this.bookView = new BookView(this);
    this.sights = new SightView(this);   // what the camera tour names out there (see sightview.js)
    this.expanses = new ExpanseView(this);   // what has arisen far out in the infinity (see expanseview.js)
    this.panels = new UI(this);
    this.musicView = new MusicView(this);
    this.wingView = new WingView(this);   // the small decisions (see wingview.js)
    this.autoScale();
    this.bindInput();
    window.addEventListener('resize', () => this.resize());
    this.resize();
    this.applyUrl();
    this.last = performance.now();
    requestAnimationFrame((t) => this.frame(t));
  }

  /** Optional address parameters: ?de or ?en (language), ?skip (no supernova), ?warmup=SECONDS (compute ahead). */
  applyUrl() {
    const q = new URLSearchParams(location.search);
    // Language: ?de / ?en first, then the website's language, then a choice saved with the language button, last the browser's language.
    // The website stores its own language choice under "lang" (same origin), which comes before the app's own memory.
    let saved = null;
    try { const site = localStorage.getItem('lang'); saved = site === 'de' || site === 'en' ? site : localStorage.getItem('mindsim-lang'); } catch (e) { /* storage may be blocked */ }
    const browserDe = /^de\b/i.test(navigator.language || '');
    const german = q.has('de') ? true : q.has('en') ? false : saved ? saved === 'de' : browserDe;
    if (german) { lang.english = false; this.relabel(); }
    if (q.has('skip')) this.skipIntro();
    const warm = parseFloat(q.get('warmup') || '0');
    for (let f = 0; f < warm * 60; f++) this.update(1 / 60);
    this.fixed = q.has('theses') ? 'theses' : q.has('proof') ? 'proof' : null;
    if (this.fixed === 'theses') this.thesesView.openView();
    if (this.fixed === 'proof') this.proofView.openView();
    // ?thesis=7&tt=5.5: thesis 7 at 5.5 seconds (for checking the pictures of the theses).
    if (q.has('thesis')) {
      this.fixed = 'theses'; this.thesesView.openView();
      this.thesesView.show(clamp(parseInt(q.get('thesis'), 10) || 1, 1, this.thesesView.chapters.length) - 1);
      this.thesesView.time = this.thesesView.pageTime = clamp(parseFloat(q.get('tt') || '6') || 0, 0, 15.99);
    }
    if (q.has('mine')) this.selectMine();
    // ?book: the book of discoveries with everything fully shown (for checking pictures).
    if (q.has('light')) document.getElementById('skyGlow').classList.add('held');   // for checking: the sky at the height of its glow
    addEventListener('pagehide', () => this.book.keep(true));
    if (q.has('book')) { this.bookView.openView(); this.fixed = 'book'; this.bookView.newFrom = Math.max(0, this.book.found.length - 3); }
    // ?gallery: the same for the gallery of the Mind, the second part of the book.
    if (q.has('gallery')) { this.bookView.part = 1; this.bookView.openView(); this.fixed = 'book'; }
    // ?wishes: the same for the wishes to the Mind, the third part of the book.
    if (q.has('wishes')) { this.bookView.part = 2; this.bookView.openView(); this.fixed = 'book'; }
    // ?memories: the same for the constellations from memories, the fourth part of the book.
    if (q.has('memories')) { this.bookView.part = 3; this.bookView.openView(); this.fixed = 'book'; }
    if (q.has('light') && q.get('light') === 'asterism') document.getElementById('skyGlow').classList.add('asterism');
    if (q.has('light') && q.get('light') === 'wish') document.getElementById('skyGlow').classList.add('wish');
    if (q.has('light') && q.get('light') === 'ability') document.getElementById('skyGlow').classList.add('ability');
    // ?far: the world from far out, where the unknown expanses are (for checking pictures).
    if (q.has('far')) { this.zoomTarget = this.distance = 390; this.zoomByHand = false; }
    if (q.has('help')) this.setHelp(true);
    // ?gift=40: for a trial the look back comes after 40 seconds without the mouse (20 seconds of running are enough).
    if (parseFloat(q.get('gift')) > 0) { this.GIFT_AWAY = parseFloat(q.get('gift')); this.GIFT_RUN = this.GIFT_AWAY / 2; }
  }

  newMind() {
    const m = this.mind = new Mind();
    m.onStarted = (i) => this.newBubble(i);
    m.onComputed = (i) => { const b = this.bubbles.get(i); if (b) { this.pulses.push({ target: b, t: 0 }); b.pulse = 1; } };
    m.onCompleted = (i) => { const b = this.bubbles.get(i); if (b) { b.returning = true; if (this.selected === b) this.selected = null; } };
    m.onAborted = (i) => {
      const b = this.bubbles.get(i); if (!b) return;
      b.returning = b.bluescreen = true; b.streamRest = 0;
      this.returnFlows = this.returnFlows.filter((f) => f.sender !== b);
      if (this.selected === b) this.selected = null;
    };
    m.onEcho = (s, t) => {
      const a = this.bubbles.get(s), b = this.bubbles.get(t);
      if (!a || !b) return;
      b.echoStep = s.physics.hue < t.physics.hue ? 1.5 : 1;
      this.quantum.push({ sender: a, target: b, t: 0, reply: 0 });
    };
    // Abilities of the Mind (see abilities.js): a soft rose thread where a reality senses another one's mood, a warm
    // one where a story is passed on. Like the quantum threads, in a light of their own, calmer, and without a tone.
    m.onFelt = (sensing, other) => { this.book.help.meet('feel'); const a = this.bubbles.get(other), b = this.bubbles.get(sensing); if (a && b) this.quantum.push({ sender: a, target: b, t: 0, reply: 0, tint: [1, .73, .84] }); };
    m.onPassedOn = (from, to) => { this.book.help.meet('handed'); const a = this.bubbles.get(from), b = this.bubbles.get(to); if (a && b) this.quantum.push({ sender: a, target: b, t: 0, reply: 0, tint: [1, .88, .66] }); };
    // Before falling asleep: the first light point of the feedback stream starts immediately.
    m.onReportedBack = (rm) => { const b = this.bubbles.get(rm.sender); if (b) { b.streamTimer = 1; b.streamRest = 0.8; b.noteStep = 0; } };
    this.details.hook(m);
    this.witness = new Witness(m, [this.sinceSeen]);
    this.scout = new Scout(m, this.book);
    this.scout.made = (d) => this.discovered(d);
    this.scout.came = () => this.wishCame();
    // A memory has found its place in the sky: the button of the book glows. When a constellation forms, the sky
    // glows softly once, in a pale silver, and a quiet chord sounds.
    this.scout.placed = () => { this.bookGlow = 1; };
    // Something has arisen far out: the small star on the "Overview" button glows, nothing else.
    this.scout.arose = () => { this.farGlow = 1; this.book.keep(true); };
    // An ability of the Mind has awoken: the sky glows softly once, in a pale violet, a quiet chord sounds, and for
    // a while the Mind's name says what it has discovered.
    this.scout.awoke = (able) => {
      this.bookGlow = 1;
      this.book.keep(true);
      if (!this.introDone || this.fixed) return;
      this.abilityNew = able; this.abilityAt = this.viewTime;
      this.skyGlow('ability');
      if (this.audio.ready) this.audio.play(Sfx.Light, this.bookOpen ? .45 : .7, 0, 1.33);
      this.bookSoundAt = this.viewTime;
    };
    this.scout.formed = () => {
      this.book.keep(true);
      if (!this.introDone || this.fixed) return;
      this.skyGlow('asterism');
      if (this.audio.ready) this.audio.play(Sfx.Light, this.bookOpen ? .45 : .7, 0, .84);
      this.bookSoundAt = this.viewTime;
    };
  }

  /** The mouse or a finger moved: you are here, or you have just come back after a long while (see gift.js). */
  giftActivity() {
    const idle = (performance.now() - this.lastActivity) / 1000;
    this.lastActivity = performance.now();
    if (this.introDone && idle >= this.GIFT_AWAY && !this.giftCall && !this.fixed) { this.giftCall = true; this.giftWait = .5; }
    else if (!this.giftCall) this.sinceSeen.begin();
  }

  /** Once a frame: the journal counts the time the world runs, and a look back that is due is shown as soon as nothing else is open. */
  keepGift(dt) {
    if (this.introDone && !this.paused) this.sinceSeen.seconds += dt;
    if (!this.giftCall || !this.introDone || this.giftOpen || this.theses || this.proof || this.bookOpen || this.help || this.aiNote) return;
    if ((this.giftWait -= dt) > 0) return;
    this.giftCall = false;
    const made = giftOf(this.sinceSeen, true), ran = this.sinceSeen.seconds;
    this.sinceSeen.begin();
    if (ran < this.GIFT_RUN || !made.worth) return;
    this.gift = made; this.giftOpen = true;
    this.audio.play(Sfx.Chime, .5);
  }

  newBubble(i) {
    const b = new Bubble(i);
    if (i.isThis) {
      const past = [...this.bubbles.values()].find(x => x.reality.isThis && x.returning);
      if (past) {
        b.rebirth = 0; b.inherited = past.reality.physics.hue;
        if (!past.bluescreen) b.heirloom = past.reality.moments[past.reality.peak];
      }
    }
    this.details.init(b); this.bubbles.set(i,b);
  }

  // ---------------------------------------------------------------- state helpers used by the interface

  get rate() { return this.paused ? 0 : this.speed; }
  // Where a speed lies on its slider (0 to 1) and which speed lies there: 1× is exactly in the middle, and in each
  // half every equal distance multiplies the speed.
  speedPlace(speed) {
    return speed < this.SPEED_DEFAULT
      ? .5 * Math.log(speed / this.SPEED_MIN) / Math.log(this.SPEED_DEFAULT / this.SPEED_MIN)
      : .5 + .5 * Math.log(speed / this.SPEED_DEFAULT) / Math.log(this.SPEED_MAX / this.SPEED_DEFAULT);
  }
  speedAt(place) {
    return place < .5
      ? this.SPEED_MIN * Math.pow(this.SPEED_DEFAULT / this.SPEED_MIN, 2 * place)
      : this.SPEED_DEFAULT * Math.pow(this.SPEED_MAX / this.SPEED_DEFAULT, 2 * place - 1);
  }

  get speedText() { return this.paused ? (lang.english ? 'Paused' : 'Pause') : `${(this.speed / this.SPEED_DEFAULT).toFixed(2).replace(/0$/, '').replace(/\.$/, '')}×`; }
  get touring() { return this.tourTime > 0 || !!this.far; }
  /** How far out the view is, for all that only shows in the infinity: the camera's distance from what it looks at,
   *  and its distance from the Mind once it looks at something far out there itself. */
  get remote() {
    const out = smooth(clamp((this.camTarget.length() - 70) / 60, 0, 1));
    return out > 0 ? this.distance + (this.scene.camera.position.length() - this.distance) * out : this.distance;
  }
  get introDone() { return this.introTime >= this.INTRO_END; }
  get proof() { return this.proofView.open; }
  get theses() { return this.thesesView.open; }
  get bookOpen() { return this.bookView?.open === true; }
  closeProof() { if (this.proofView?.open) this.proofView.close(); }
  setHelp(v) {
    this.help = v;
    if (v) { this.panels?.help.show(null); this.aiNote = false; document.body.classList.remove('list-open', 'ui-hidden'); }
  }
  /** The note that the local AI belongs to the desktop version. */
  setAiNote(v) {
    this.aiNote = v;
    if (v) { this.help = false; document.body.classList.remove('list-open'); }
  }
  selectReality(b) {
    // A reality picked in a panel leaves a running tour alone (a touch on the scene has already ended it).
    if (b && b !== this.selected) this.audio.signature(b.reality.voice, this.details.place(b.position).pan, true);
    this.selected = b; this.selectedBall = null;
    if (b) { this.focusBubble = b; this.focusBall = null; this.focusFar = null; }
    if (b && this.zoomTarget >= 95) { this.zoomTarget = 26; this.zoomByHand = false; }
  }
  /** A click on a mind centres the camera on it, so dragging turns around it; from far away the camera comes closer. */
  selectMind(i) {
    // The panel shows one thing at a time: a reality that was selected makes way for the mind.
    this.selected = null;
    this.selectedBall = this.focusBall = i; this.focusBubble = null; this.focusFar = null;
    if (i > 0 && this.zoomTarget >= 95) { this.zoomTarget = 30; this.zoomByHand = false; }
  }
  selectMine() { this.selectReality([...this.bubbles.values()].find((b) => b.reality.isThis && !b.returning) ?? null); }
  /** The "My reality" button: a second click closes the panel again (the camera stays). */
  toggleMine() { if (this.selected?.reality.isThis) this.selected = null; else this.selectMine(); }
  overview(far = this.zoomTarget === 95) {
    this.interruptTour();
    this.selected = null; this.selectedBall = null; this.focusBubble = null; this.focusBall = null; this.focusFar = null; this.zoomTarget = far ? 390 : 95; this.zoomByHand = false;
  }

  openMemory() {
    if (!this.introDone || this.proof || this.theses || this.afterglow?.open) return;
    this.afterglow ??= createAfterglow(this, this.skyShader);
    this.afterglow.show();
  }
  toggleLanguage() {
    lang.english = !lang.english; this.relabel();
    try { localStorage.setItem('mindsim-lang', lang.english ? 'en' : 'de'); } catch (e) { /* ignore */ }
  }
  relabel() { this.panels?.static(); this.thesesView?.relabel(); this.proofView?.relabel(); this.bookView?.relabel(); }
  autoScale() {
    this.setUiScale(this.preferredScale ?? (innerWidth < 850 ? 1 : clamp(Math.min(innerWidth / 1330, innerHeight / 800), .8, 1.25)), false);
  }
  setUiScale(v, manual = true) {
    this.ui = clamp(v, .6, Math.max(.6, Math.min(3, innerWidth / 315, innerHeight / 340)));
    if (manual) this.preferredScale = this.ui;
    document.documentElement.style.setProperty('--ui', this.ui.toFixed(3));
  }

  /** You practise along: your mind interacts with the selected mind, otherwise a random one that is already there. */
  interact() {
    const balls = this.community.balls;
    const present = balls.map((b, i) => i).filter((i) => i > 0 && balls[i].present);
    const g = this.selectedBall;
    const target = g != null && g > 0 && balls[g].present ? g : present.length ? present[Math.floor(rnd() * present.length)] : -1;
    if (target < 0 || !balls[0].present) return;
    this.startFlight(this.community.interact(balls[0], balls[target]));
    this.scout.note('mind.you');
  }

  startFlight(s) {
    const balls = this.community.balls, sender = balls.indexOf(s.sender), target = balls.indexOf(s.target);
    // A failed attempt flies past the target.
    const deflection = s.hit ? new THREE.Vector3() : new THREE.Vector3(rand(-1, 1), rand(-1, 1), rand(-1, 1)).normalize().multiplyScalar(rand(6, 11));
    const duration = Math.max(0.3, this.ballPlace[sender].distanceTo(this.ballPlace[target]) / 22);
    this.flights.push({ interaction: s, sender, target, deflection, t: 0, duration });
    if (this.audio.ready) this.audio.play(Sfx.Whoosh, sender === 0 || target === 0 ? 1 : 0.6, this.details.place(this.ballPlace[sender]).pan, 0.9 + (0.2 * s.strength) / 2);
  }

  // ---------------------------------------------------------------- intro (supernova)

  get mindScale() {
    const t = this.introTime, G = this.GLIMMER_AT, I = this.IGNITE_AT, A = this.AWAKEN_AT;
    if (t < G) return 0;
    if (t < I) return .14 * smooth((t - G) / (I - G));
    const c = t - I;
    if (c < 0.4) return 0.14 - 0.12 * (c / 0.4);   // the core collapses right after the blast
    const v = clamp((c - 0.4) / (A - I - 0.4), 0, 1);
    const c1 = 1.70158, c3 = c1 + 1;
    return 0.02 + 0.98 * (1 + c3 * (v - 1) ** 3 + c1 * (v - 1) ** 2);
  }

  updateIntro(dt) {
    const before = this.introTime;
    this.introTime += dt;
    if (before < this.GLIMMER_AT && this.introTime >= this.GLIMMER_AT) this.audio.play(Sfx.Glimmer);
    if (before < this.IGNITE_AT && this.introTime >= this.IGNITE_AT) { this.explode(); this.audio.play(Sfx.Boom); }
    if (before < this.AWAKEN_AT && this.introTime >= this.AWAKEN_AT) { this.awaken(); this.audio.play(Sfx.Awaken); }
    // The camera slowly comes closer while the mind is born.
    if (!this.introDone) this.distance = 26 + 16 * (1 - smooth(clamp(this.introTime / this.INTRO_END, 0, 1)));
    for (let k = this.novaDust.length - 1; k >= 0; k--) {
      const d = this.novaDust[k];
      d.life -= dt; d.pos.addScaledVector(d.velocity, dt); d.velocity.multiplyScalar(Math.max(0, 1 - dt * 0.9));
      if (d.life <= 0) this.novaDust.splice(k, 1);
    }
  }

  awaken() { this.mind.awaken(); this.community.balls[0].present = true; this.ballArrival[0] = 1; }

  /** A click during the supernova jumps straight to the moment the mind is there. */
  skipIntro() {
    if (this.introTime < this.AWAKEN_AT) {
      this.awaken();
      this.audio.start();   // the click that skips is also the moment the browser allows sound
      this.audio.stop(Sfx.Glimmer); this.audio.stop(Sfx.Boom); this.audio.play(Sfx.Awaken);
    }
    this.introTime = this.INTRO_END; this.distance = 26;
  }

  /** The blast: glowing dust flies out in all directions, a shell of light expands, a nebula remains. */
  explode() {
    const palette = [[255, 250, 235], [170, 210, 255], [110, 170, 255], [255, 200, 120], [230, 130, 255], [120, 240, 255]];
    const dir = (flat = 1) => new THREE.Vector3(rand(-1, 1), rand(-flat, flat), rand(-1, 1)).normalize();
    // Phones get a little less dust and a lighter shell of light: the blast was too much for them.
    const phone = matchMedia('(pointer: coarse)').matches;
    for (let k = 0; k < (phone ? 320 : 520); k++) {
      const d = dir(1), life = rand(1.8, 4.5), c = palette[Math.floor(rnd() * palette.length)];
      this.novaDust.push({ pos: d.clone().multiplyScalar(rand(0, 0.4)), velocity: d.multiplyScalar(rand(4, 15)), color: c.map((x) => x / 255), size: rand(0.03, 0.08) * 2, life, maxLife: life });
    }
    this.shellPoints = Array.from({ length: phone ? 420 : 700 }, () => dir(1));
    for (let k = 0; k < 20; k++) {
      const d = dir(0.5);
      this.nebula.push({ pos: d.multiplyScalar(rand(3, 12)), size: rand(3, 7), hue: rand(200, 290) });
    }
  }

  // ---------------------------------------------------------------- light balls

  ballPos(i) { const p = this.ballPlace[i].clone().add(this.wobble[i]); p.y += this.music.balls[i]; return p; }

  /** The minds in the distance buzz around slowly: wide, leisurely orbits with small loops. */
  moveLightBalls(dt) {
    const t = this.viewTime;
    for (let i = 1; i < this.ballPlace.length; i++) {
      this.ballAngle[i] += dt * this.ballDrift[i];
      const d = this.ballDistance[i] + Math.sin(t * 0.07 + i * 1.3) * 5, y = this.ballHeight[i] + Math.sin(t * 0.05 + i * 2.1) * 5;
      const lx = Math.sin(t * 0.23 + i) * 1.6, ly = Math.sin(t * 0.19 + i * 2) * 0.6 * 1.6, lz = Math.cos(t * 0.21 + i) * 1.6;
      // Before and during its arrival the mind comes in from far away along its direction.
      const far = 1 + 4.5 * (1 - this.ballArrival[i]) ** 2;
      this.ballPlace[i].set((Math.cos(this.ballAngle[i]) * d + lx) * far, (y + ly) * far, (Math.sin(this.ballAngle[i]) * d + lz) * far);
      // Its realities come out a few seconds after the arrival.
      this.ballMoons[i].update(dt, this.community.balls[i].skill, this.ballArrival[i] >= 1 && this.introTime - this.ballArrivalAt[i] > 7);
    }
  }

  /** The minds in the distance join one by one: each flies in from far away and slows down. */
  updateArrivals(dt) {
    for (let i = 1; i < this.ballArrival.length; i++) {
      if (this.introTime < this.ballArrivalAt[i] || this.ballArrival[i] >= 1) continue;
      this.ballArrival[i] = Math.min(1, this.ballArrival[i] + dt / 7);
      if (this.ballArrival[i] >= 1) {
        this.community.balls[i].present = true; this.ballFlash[i] = 1;
        if (this.audio.ready) this.audio.play(Sfx.Sparkle, 0.8, this.details.place(this.ballPlace[i]).pan, 0.75);
      }
    }
  }

  updateLightBalls(dt) {
    this.updateArrivals(dt);
    this.moveLightBalls(dt);
    const fresh = this.community.practise(this.rate * dt * 1.8);
    if (fresh) this.startFlight(fresh);
    for (let k = this.flights.length - 1; k >= 0; k--) {
      const f = this.flights[k];
      f.t += dt / f.duration;
      if (f.t >= 1) {
        this.community.arrive(f.interaction);
        this.discoverInteraction(f.interaction);
        if (f.interaction.hit) {
          if (this.viewTime >= this.duetStart+32 && Math.abs(f.interaction.strength-1)<.19) {
            this.duetStart=this.viewTime; this.duet=[f.sender,f.target];
            const voice = i => i === 0 ? 42 : this.ballMoons[i].favourite + 5*i;
            this.audio.duet(voice(f.sender), this.details.place(this.ballPos(f.sender)).pan,
                            voice(f.target), this.details.place(this.ballPos(f.target)).pan);
          }
          // Hit: the light ball wobbles, gently or violently depending on the force, and lights up briefly.
          const dir = this.ballPlace[f.target].clone().sub(this.ballPlace[f.sender]).add(new THREE.Vector3(0.01, 0, 0)).normalize();
          this.wobbleVelocity[f.target].addScaledVector(dir, f.interaction.strength * 6);
          this.ballFlash[f.target] = 1;
          if (f.target === 0) this.mindPulse = Math.max(this.mindPulse, 0.6 * f.interaction.strength);
          if (this.audio.ready) this.audio.play(Sfx.Touch, Math.min(1, 0.4 + 0.4 * f.interaction.strength) * (f.sender === 0 || f.target === 0 ? 1 : 0.6),
            this.details.place(this.ballPlace[f.target]).pan, 1.25 - 0.25 * Math.min(2, f.interaction.strength));
        }
        this.flights.splice(k, 1);
      }
    }
    this.mind.practice = this.community.averageSkill;
    for (let i = 0; i < this.wobble.length; i++) {
      // Damped spring: after the interaction the light ball swings back to its place.
      const w = this.wobble[i], v = this.wobbleVelocity[i];
      v.addScaledVector(w, -12 * dt).addScaledVector(v, -2.5 * dt);
      w.addScaledVector(v, dt);
      this.ballFlash[i] = Math.max(0, this.ballFlash[i] - dt * 1.2);
    }
  }

  // ---------------------------------------------------------------- update

  update(dt) {
    this.viewTime += dt;
    this.keepGift(dt);
    this.keepBook(dt);
    this.updateIntro(dt);
    this.updateTour(dt);
    const wideView=smooth(clamp((this.tourTime-48)/6,0,1))*smooth(clamp((68-this.tourTime)/5,0,1));
    this.wideBlend+=(wideView-this.wideBlend)*(1-Math.exp(-3*dt));
    this.lookBack=this.wideBlend*smooth(clamp((this.remote-96)/42,0,1));
    if (this.introDone) {
      // Zoom glides in proportion (logarithmically), so a long way out to the infinity feels as calm as a small step.
      // Wheel and pinch zoom at once and slow down softly; the buttons glide in and out.
      const before = Math.log(this.distance), goal = Math.log(this.zoomTarget);
      if (this.zoomByHand) {
        const logDistance = before + (goal - before) * (1 - Math.exp(-8 * dt));
        if (dt > 0) this.zoomSpeed = (logDistance - before) / dt;
        this.distance = Math.exp(logDistance);
      } else {
        const [logDistance, speed] = glide(before, this.zoomSpeed, goal, 6, dt);
        this.distance = Math.exp(logDistance); this.zoomSpeed = speed;
      }
    } else this.zoomSpeed = 0;
    // The rotation sticks to the finger or mouse while dragging and keeps turning a little after letting go, coming to rest softly.
    if (this.dragging) {
      if (dt > 0) {
        const catchUp = 1 - Math.exp(-25 * dt);
        this.yawSpeed += ((this.yawGoal - this.yaw) / dt - this.yawSpeed) * catchUp;
        this.pitchSpeed += ((this.pitchGoal - this.pitch) / dt - this.pitchSpeed) * catchUp;
      }
    } else {
      this.yawGoal += this.yawSpeed * dt;
      this.pitchGoal = clamp(this.pitchGoal + this.pitchSpeed * dt, -1.3, 1.3);
      if (Math.abs(this.pitchGoal) >= 1.3) this.pitchSpeed = 0;
      const settle = Math.exp(-6 * dt);
      this.yawSpeed *= settle; this.pitchSpeed *= settle;
    }
    this.yaw = this.yawGoal; this.pitch = this.pitchGoal;
    this.thesesView.time !== undefined && this.thesesView.update(dt);
    // The world runs on under every view that lies over it (the theses, the proof, the book).
    this.mind.compute(this.rate * dt); this.scout.look();
    this.tendSky();
    // New realities appear at the pace of the speed, until about ten are there. (0.24: the speed the seconds in spawn are meant for.)
    if (!this.paused) this.mind.spawn((dt * this.speed) / 0.24);
    this.mindPulse = Math.max(0, this.mindPulse - dt);
    this.updateLightBalls(dt);

    // Sparks from the realities: good events golden, bad ones red.
    while (this.mind.log.length > this.readCount) this.happening(this.mind.log[this.readCount++]);
    if (this.readCount > 150) { this.mind.log.splice(0, 50); this.readCount -= 50; }

    updateResonance(this);
    for(let i=0;i<this.ballSelection.length;i++)
      this.ballSelection[i]=this.selectionLevel(this.ballSelection[i],i===this.selectedBall,dt);
    for (const b of [...this.bubbles.values()]) this.updateBubble(b, dt);

    // The camera follows after everything has moved, so a followed reality sits still on the screen even when frame times vary.
    // A selected reality or mind is the exact centre of rotation.
    const narrow = innerWidth / this.ui < 940 && innerHeight / this.ui >= 500;
    if (this.focusBubble && !this.bubbles.has(this.focusBubble.reality)) this.focusBubble = null;
    const target = this.touring ? this.tourGoal() : this.focusBubble ? this.focusBubble.position.clone().sub(this.focusBubble.dance ?? ORIGIN)
      : this.focusBall != null ? this.ballPos(this.focusBall).setY(this.ballPlace[this.focusBall].y + this.wobble[this.focusBall].y) : this.focusFar ? this.focusFar.clone() : new THREE.Vector3();
    for (const axis of ['x', 'y', 'z']) [this.camTarget[axis], this.targetSpeed[axis]] = glide(this.camTarget[axis], this.targetSpeed[axis], target[axis], 3.2, dt);
    const cam = this.scene.camera;
    // Keep the focus in the visible area above the bottom controls on phones.
    const inset = narrow && this.introDone && !document.body.classList.contains('ui-hidden') ? this.panels.bottomInset || 0 : 0;
    [this.offsetY, this.offsetSpeed] = glide(this.offsetY || 0, this.offsetSpeed || 0, inset / 2, 6, dt);
    if (this.offsetY > .5) cam.setViewOffset(innerWidth, innerHeight, 0, this.offsetY, innerWidth, innerHeight);
    else if (cam.view?.enabled) cam.clearViewOffset();
    cam.position.set(Math.cos(this.pitch) * Math.sin(this.yaw), Math.sin(this.pitch), Math.cos(this.pitch) * Math.cos(this.yaw)).multiplyScalar(this.distance).add(this.camTarget);
    cam.lookAt(this.camTarget);
    // The view leans in very slightly on the beat of lively music (see music.js).
    const fov = 45 * (1 - .016 * this.music.kick * this.music.dance);
    if (cam.fov !== fov) { cam.fov = fov; cam.updateProjectionMatrix(); }
    cam.updateMatrixWorld();

    this.sparks = this.sparks.filter(f => this.viewTime - f.start < f.duration);
    this.pulses = this.pulses.filter((p) => (p.t += dt * 2.2) < 1);
    // Use the same clock as the travelling wave, even at high simulation speed.
    this.quantum = this.quantum.filter((q) => {
      if (this.theses || this.audio.muted) q.reply = 0;
      else if (q.t === 0 && !q.tint && this.viewTime >= this.nextQuantum && this.audio.buffers?.[Sfx.Echo]) {
        const rising = q.sender.reality.physics.hue < q.target.reality.physics.hue;
        this.quantumNote(q.sender, rising ? 1 : 1.5, 1);
        q.reply = rising ? 1.5 : 1;
        this.nextQuantum = this.viewTime + 4.2;
      }
      q.t += dt * (q.tint ? .3 : .5);
      if (q.t < 1) return true;
      if (q.reply) this.quantumNote(q.target, q.reply, .83);
      return false;
    });
    // Feedback stream: when a light point reaches the mind, it lights up very slightly; each point sounds a soft piano note.
    this.returnFlows = this.returnFlows.filter((f) => {
      f.t += dt / f.duration;
      if (f.t >= 1 || !this.bubbles.has(f.sender.reality)) { if (f.t >= 1) { this.mindPulse = Math.max(this.mindPulse, 0.22); this.details.feedbackNote(f.sender, f.sender.noteStep++); } return false; }
      return true;
    });
    this.sleepMarks = this.sleepMarks.filter((a) => (a.t += dt / 3.4) < 1 && this.bubbles.has(a.sender.reality));
    this.details.update(dt);
  }

  happening(e) {
    const b = this.bubbles.get(e.source);
    if (!b || (e.kind !== Kind.Good && e.kind !== Kind.Bad)) return;
    if (b.returning) return;
    rememberSimilarity(this,b,e);
    this.details.event(b, e);
    emitSparks(this,b,R,e.kind===Kind.Good);
  }

  quantumNote(b, pitch, strength) {
    const { volume, pan } = this.details.place(b.position, b);
    this.audio.play(Sfx.Echo, strength * (.48 + .46 * volume), pan, pitch);
  }

  breath(b) { return (1-this.unison)*Math.sin((this.viewTime * Math.PI * 2) / 4.5 + b.phase) + 2*this.heartbeat-this.unison; }

  selectionLevel(value,on,dt) {
    return this.reducedTour ? Number(on) : clamp(value+(on?dt:-dt)/.36,0,1);
  }

  updateBubble(b, dt) {
    b.selection=this.selectionLevel(b.selection??0,b===this.selected,dt);
    const i = b.reality;
    updateFigure(b, dt);
    if (b.bluescreen) {
      // Blue screen: everything freezes, the bubble turns blue, in the end it collapses like an old screen being switched off.
      const before = b.returnT;
      b.returnT += dt / 3.6;
      if (before < 0.75 && b.returnT >= 0.75) this.details.playAt(Sfx.PowerOff, b.position);
      b.size = b.returnT < 0.75 ? 1 : Math.max(0, 1 - smooth((b.returnT - 0.75) / 0.25));
      if (b.returnT >= 1) this.bubbles.delete(i);
      return;
    }
    if (b.returning) {
      // Farewell: the bubble contracts glowing, its particles swirl to the center, then the result travels to the mind as a ball of light.
      b.returnT += dt / 3.2;
      b.size = 1 - smooth(clamp((b.returnT-.31)/.21,0,1));
      this.mindPulse=Math.max(this.mindPulse,1.2*smooth(clamp((b.returnT-.87)/.13,0,1)));
      if (b.returnT >= 1) {
        this.bubbles.delete(i); this.mindPulse = 1.2;
        this.details.mindWaves.push({age:0,hue:i.physics.hue});
        const st = stepOf(i);
        this.audio.play(Sfx.Arrive, 1, 0, i.isThis ? 1 : st >= 1.4 ? st / 2 : st);
      }
      return;
    }

    b.size = Math.min(1, b.size + dt * 0.7);
    b.pulse = Math.max(0, b.pulse - dt * 3);
    this.details.watch(b, dt);
    const resting = i.resting || i.dreaming;   // a rare reality that only dreams never wakes
    b.sleep = resting ? Math.min(1, b.sleep + dt * 0.6) : Math.max(0, b.sleep - dt * 1.5);

    updateDream(b, dt);
    // The orbit only moves with the subjective time of the reality. While it sleeps, it stands still.
    const targetAngle = b.phase + i.subjectiveTime * 0.09;
    b.angle += (targetAngle - b.angle) * Math.min(1, dt * 1.5);
    b.position.set(Math.cos(b.angle) * b.orbitRadius, 0, Math.sin(b.angle) * b.orbitRadius)
      .applyAxisAngle(X_AXIS, b.tilt).applyAxisAngle(Y_AXIS, b.node);

    this.music.move3(b, dt);

    // The new orbit grows from the returning light without delaying the simulation.
    if (b.rebirth >= 0) {
      b.rebirth+=dt;
      const u=smooth(clamp((b.rebirth-3.1)/3,0,1));
      b.position.lerp(this.wobble[0],1-u);
      b.size=Math.min(b.size,.24+.76*u);
      if (b.rebirth >= 7) { b.rebirth=-1; b.heirloom=null; }
    }

    // Light: when falling asleep it slowly sinks, during sleep it breathes calmly. In night mode it dims quickly but softly.
    const targetLight = i.nightMode > 0 ? 0.12 : resting ? 0.3 + 0.07 * this.breath(b) : i.state === State.Reporting ? 0.7 : 1;
    b.light += (targetLight - b.light) * Math.min(1, dt * (i.nightMode > 0 ? 4 : 0.8));

    // Shortly before falling asleep: the feedback flows as a stream of small light points to the mind.
    if (b.streamRest > 0 && this.rate > 0) {
      b.streamRest -= dt; b.streamTimer += dt * 9;
      while (b.streamTimer >= 1) { b.streamTimer -= 1; this.returnFlows.push({ sender: b, t: 0, duration: rand(1.2, 1.6), rotation: rand(0, Math.PI * 2), hue: i.physics.hue }); }
    }

    const p = b.particles, v = b.velocity;
    if (resting) {
      // Resting: the reality pauses and interacts with nothing. Its particles lie down in a hollow at the bottom of the bubble.
      // They glide there with their speed: a moving particle slows down softly instead of stopping at once.
      const breath = this.breath(b), steer = Math.min(1, dt * 2.5);
      for (let k = 0; k < MAX_POINTS; k++) {
        // A very gentle sway ("Wabern") so the sleeping particles are never completely still.
        const t = this.viewTime;
        const tx = b.restPlace[k * 3] + Math.sin(t * 0.55 + k * 1.7) * 0.05;
        const ty = b.restPlace[k * 3 + 1] + breath * 0.05 + Math.sin(t * 0.8 + k) * 0.035;
        const tz = b.restPlace[k * 3 + 2] + Math.sin(t * 0.47 + k * 2.3) * 0.05;
        v[k * 3] += ((tx - p[k * 3]) * 0.9 - v[k * 3]) * steer;
        v[k * 3 + 1] += ((ty - p[k * 3 + 1]) * 0.9 - v[k * 3 + 1]) * steer;
        v[k * 3 + 2] += ((tz - p[k * 3 + 2]) * 0.9 - v[k * 3 + 2]) * steer;
        p[k * 3] += v[k * 3] * dt; p[k * 3 + 1] += v[k * 3 + 1] * dt; p[k * 3 + 2] += v[k * 3 + 2] * dt;
      }
      // Now and then a small "z" rises.
      b.markTimer -= dt;
      if (b.markTimer <= 0 && b.sleep > 0.5) { b.markTimer = rand(0.9, 1.4); this.sleepMarks.push({ sender: b, offset: [rand(-0.5, 0.5), 0, rand(-0.5, 0.5)], t: 0 }); }
      return;
    }

    // Particles in the bubble obey the fixed laws of exactly this reality.
    this.details.forces(b, dt);
    const ph = i.physics, g = ph.gravity * 0.12 * (1 - b.sleep), c = ph.lightSpeed * 1.4, el = ph.elasticity, inner = R * 0.85;
    for (let k = 0; k < MAX_POINTS; k++) {
      let vx = v[k * 3], vy = v[k * 3 + 1] - g * dt, vz = v[k * 3 + 2];
      let len = Math.hypot(vx, vy, vz);
      if (len > c) { const f = c / len; vx *= f; vy *= f; vz *= f; len = c; }
      // Nudge slow particles back into motion: a soft push over a few frames (not one jolt), just after waking up even softer.
      if (len < 0.2) { const kick = 3 * dt * (1 - b.sleep); vx += rand(-1, 1) * kick; vy += rand(0, 2) * kick; vz += rand(-1, 1) * kick; }
      let x = p[k * 3] + vx * dt, y = p[k * 3 + 1] + vy * dt, z = p[k * 3 + 2] + vz * dt;
      const pl = Math.hypot(x, y, z);
      if (pl > inner) {
        const nx = x / pl, ny = y / pl, nz = z / pl, d = vx * nx + vy * ny + vz * nz;
        vx = (vx - 2 * d * nx) * el; vy = (vy - 2 * d * ny) * el; vz = (vz - 2 * d * nz) * el;
        x = nx * inner; y = ny * inner; z = nz * inner;
      }
      p[k * 3] = x; p[k * 3 + 1] = y; p[k * 3 + 2] = z; v[k * 3] = vx; v[k * 3 + 1] = vy; v[k * 3 + 2] = vz;
    }
  }

  // ---------------------------------------------------------------- picking

  rayAt(clientX, clientY) {
    PICK.ndc.set((clientX / innerWidth) * 2 - 1, -(clientY / innerHeight) * 2 + 1);
    PICK.caster.setFromCamera(PICK.ndc, this.scene.camera);
    return PICK.caster.ray;
  }

  get mainRadius() {
    return this.mindScale * (2 + Math.sin(this.viewTime * 1.3) * .08 + this.mindPulse * .35)
      * (1 + this.music.bass * .08 + this.music.kick * (.04 + .09 * this.music.dance));
  }

  // Compare surface hits, not centre distances. Hover uses the same ray as a click.
  pickAt(x, y) {
    const ray = this.rayAt(x, y), { sphere, point, center: place } = PICK;
    let bubble = null, ball = null, nearest = Infinity;
    const nearer = (center, radius) => {
      if (!ray.intersectSphere(sphere.set(center, radius), point)) return false;
      const d = ray.origin.distanceToSquared(point);
      if (d >= nearest) return false;
      nearest = d;
      return true;
    };
    for (const b of this.bubbles.values())
      if (!b.returning && b.size > .01 && nearer(b.position, R * b.size)) bubble = b;
    for (let i = 0; i < this.ballPlace.length; i++) {
      if (this.community.balls[i].present && nearer(place.copy(this.ballPos(i)), i === 0 ? this.mainRadius : 2.6)) {
        ball = i;
        bubble = null;
      }
    }
    return {bubble, ball};
  }

  pick(x, y) {
    const {bubble, ball} = this.pickAt(x, y);
    // Far out a tap shows what an expanse is (touch has no hover), and a second one puts the card away.
    if (!bubble && ball == null && this.expanses.tap(x, y)) return;
    if (ball != null && ball !== this.selectedBall) this.selectMind(ball);
    else this.selectReality(bubble === this.selected ? null : bubble);
  }

  // ---------------------------------------------------------------- input

  /**
   * Fingers on buttons. A touched button lights up at once (class "pressed") and stays lit for at least a moment,
   * then fades softly. In the theses the page turns as soon as the finger lifts anywhere on the button, even if it
   * slid a little, which the browser's own click would not count as a tap; that click is then swallowed.
   */
  bindPress() {
    const HOLD = 150, held = new Map();
    window.addEventListener('pointerdown', (e) => {
      if (e.pointerType === 'mouse') return;
      const b = e.target.closest?.('button');
      if (!b || b.disabled) return;
      clearTimeout(b.pressTimer); b.classList.add('pressed');
      held.set(e.pointerId, { b, at: performance.now() });
    }, true);
    const release = (e) => {
      const p = held.get(e.pointerId);
      if (!p) return;
      held.delete(e.pointerId);
      const { b, at } = p;
      b.pressTimer = setTimeout(() => b.classList.remove('pressed'), Math.max(0, HOLD - (performance.now() - at)));
      if (e.type !== 'pointerup' || !b.closest('#thesesView')) return;
      const r = b.getBoundingClientRect(), slack = 14;
      if (e.clientX < r.left - slack || e.clientX > r.right + slack || e.clientY < r.top - slack || e.clientY > r.bottom + slack) return;
      b.tappedAt = performance.now(); b.click(); b.blur();
    };
    for (const type of ['pointerup', 'pointercancel']) window.addEventListener(type, release, true);
    window.addEventListener('click', (e) => {
      const b = e.isTrusted && e.target.closest?.('button');
      if (b && performance.now() - (b.tappedAt ?? -1e9) < 800) { b.tappedAt = -1e9; e.preventDefault(); e.stopImmediatePropagation(); }
    }, true);
  }

  // The tour starts at once and leaves the panels as they are.
  startTour() {
    // Out in the infinity it is a round over the sights there (see tourfar.js).
    if (!this.touring && this.remote >= FAR_OUT) {
      startSights(this);
      document.body.classList.add('touring');
      this.panels.tourLabel();
      return;
    }
    this.idle = 14;
    this.manualTour = true;
  }

  interruptTour() {
    if (this.touring) {
      this.zoomTarget = this.distance;
      this.zoomSpeed = this.yawSpeed = this.pitchSpeed = 0;
      this.targetSpeed.setScalar(0);
      // The camera stays with what the tour was just visiting: a reality, a mind in the distance or an expanse.
      const visiting = this.tourTime < HOMEWARD+4 && !this.far;
      this.focusFar = this.far && this.far.sight.kind !== 'spiral' && this.far.time < this.far.approach + this.far.stay ? farPlace(this) : null;
      // An expanse the flight did not reach in time is still new for the next tour.
      if (this.far?.visit && !this.far.visit.seen && !this.expanses.born.has(this.far.visit)) this.farShown.delete(this.far.visit);
      this.focusBubble = visiting && !this.visitor?.returning ? this.visitor : null;
      this.focusBall = visiting && this.visitBall > 0 ? this.visitBall : null;
      this.visited.clear();
      document.body.classList.remove('touring');
      this.panels.tourLabel();
    }
    this.idle = this.tourTime = 0;
    this.far = null; this.farRound = null;
    this.visitor = null; this.visitBall = -1;
    this.manualTour = false;
  }

  /** Every round is a little different: direction, height, closeness, which visit goes to a mind in the
   *  distance, how far out the wide orbit goes and how far it turns. */
  newRound() {
    this.round = {
      spin: rnd() < .5 ? 1 : -1, lift: rand(-.12, .12), near: rand(.85, 1.2),
      // While an expanse is new, the round goes all the way out, to fly to it from there (see tourfar.js).
      wide: rnd() < .7 || this.book.far.arisen.some(a => farNew(this, a)) ? 390 : rand(120, 170), far: rnd() < .35, farDone: false, turn: rand(1.6, 2.6) * (rnd() < .5 ? 1 : -1),
      mindVisit: rnd() < .65 ? 1 + Math.floor(rnd() * 2) : -1,
    };
  }

  /** Where the current visit goes: a reality or a mind in the distance. */
  visitPoint() {
    if (this.visitBall > 0) return this.ballPos(this.visitBall);
    const b=this.visitor;
    if (!b?.returning) return b?.position;
    const target=this.returnTarget ??= new THREE.Vector3();
    if (b.bluescreen) return target.copy(b.position).lerp(this.wobble[0],smooth(clamp((b.returnT-.65)/.35,0,1)));
    const arc=returnPath(b,this.wobble[0]);
    return arc.path(target,arc.head);
  }

  visitMemory(b,lead) {
    if (!b || b.returning || b.reality.state!==State.Awake || b.figureAge+lead<12 || this.reducedTour) return null;
    const events=b.reality.moments;
    for(let j=events.length-1;j>=Math.max(0,events.length-3);j--)
      if(events[j].strength>=.73)return events[j];
    return null;
  }

  beginVisit(index, from = null) {
    this.visit = index;
    // The next visit starts exactly where the last one's goals are; the zoom keeps its speed, so nothing jolts.
    this.initialZoom = from ? this.zoomTarget : this.distance;
    this.initialPitch = this.pitchGoal;
    this.initialYaw = this.yawGoal;
    this.initialTarget = from ?? this.camTarget.clone();
    this.yawSpeed = this.pitchSpeed = 0;
    if (!from) this.zoomSpeed = 0;
    this.zoomByHand = false;
    // A dream, a waking scene and a third life across the system.
    const score = b => index===0 ? b.sleep + (b.dreamLight||0)
      : index===1 ? 1-b.sleep + (this.visitMemory(b,7) ? 1 : 0) + (b.reality.premonition ? 1 : 0)
      : b.position.distanceTo(this.initialTarget);
    if (index === 0) this.newRound();
    // Now and then a visit goes to one of the minds in the distance that have already arrived.
    const minds = this.community.balls.map((b, i) => i).filter(i => i > 0 && this.community.balls[i].present && this.ballArrival[i] >= 1);
    this.visitBall = index === this.round.mindVisit && minds.length ? minds[Math.floor(rnd() * minds.length)] : -1;
    if (this.visitBall > 0) this.visitor = null;
    else {
      const options = [...this.bubbles.values()].filter(b=>!b.returning && b.size>.8);
      options.sort((a,b)=>(a===this.visitor)-(b===this.visitor) ||
        this.visited.has(a)-this.visited.has(b) || score(b)-score(a));
      this.visitor = options[0] ?? null;
      if (this.visitor) this.visited.add(this.visitor);
    }
    const p = this.visitPoint();
    const delta = p ? Math.atan2(p.x,p.z)-this.initialYaw : .85;
    this.turn = clamp(Math.atan2(Math.sin(delta),Math.cos(delta)),-2.4,2.4);
  }

  updateTour(dt) {
    // A running tour ends only by the user's own hand on the scene (press, drag, wheel, pinch) or the tour button.
    // Panels, pause, the Auto switch or a reality picked in a panel leave it running.
    if (!this.introDone || this.dragging) {
      this.interruptTour();
      return;
    }
    // While the theses or the proof cover the scene, the tour waits and goes on afterwards.
    if (this.theses || this.proof) return;
    // The automatic start waits for hidden panels, a running sky and Auto switched on.
    if (!this.touring && !this.manualTour && (!document.body.classList.contains('ui-hidden') || !this.tourEnabled || this.paused)) {
      this.idle = 0;
      return;
    }
    this.idle += dt;
    if (this.idle < 14 || dt<=0) return;
    if (this.far && updateFar(this, dt)) return;
    // From out in the infinity the tour flies straight to an expanse that is new.
    if (!this.touring && this.distance >= FAR_OUT) {
      const fresh = nextFar(this, false);
      if (fresh) {
        beginFar(this, fresh);
        document.body.classList.add('touring');
        this.panels.tourLabel();
        return;
      }
    }
    if (!this.tourTime || this.tourTime>=78) {
      // A new round continues from where the last one looks, without a jolt.
      const from = this.tourTime ? this.tourGoal().clone() : null;
      this.tourTime=0;
      this.visited.clear();
      this.beginVisit(0, from);
      document.body.classList.add('touring');
      this.panels.tourLabel();
    }
    this.tourTime+=dt;
    // On its wide orbit it does the same, and now and then it visits one that has been there for long.
    if (!this.round.farDone && this.round.wide >= 300 && this.tourTime >= 57 && this.tourTime < 63) {
      const far = nextFar(this, this.round.far);
      if (far) {
        this.round.farDone = true;
        beginFar(this, far);
        return;
      }
    }
    if (this.visit<2 && this.tourTime>=(this.visit+1)*VISIT_LENGTH) this.beginVisit(this.visit+1, this.tourGoal().clone());
    const t=this.tourTime, local=t-this.visit*VISIT_LENGTH;
    if(this.visitor?.returning && this.visitor.returnT>=1) this.visitor=null;
    if(this.visit===1 && local>=7 && local-dt<7) {
      const b=this.visitor, moment=this.visitMemory(b,0);
      if(moment) {
        b.figure=picture(b.reality,moment).points;
        b.figureAge=0;
        b.figureFade=1;
      }
    }
    const ease=x=>smooth(clamp(x,0,1)), lerp=THREE.MathUtils.lerp;
    const sweep=ease(local/7), orbit=ease((local-3)/8), side=this.visit===1 ? -1 : 1, direction=side*this.round.spin;
    this.homeProgress=(t-HOMEWARD)/9;
    const home=ease(this.homeProgress), wide=ease((t-42)/15), back=ease((t-64)/14);
    let near=this.visitBall > 0 ? 12*this.round.near : this.visitor ? [10,8.6,11.5][this.visit]*this.round.near : 26;
    if(this.visitor?.returning)near=lerp(near,26,ease((this.visitor.returnT-.4)/.6));
    let zoom=lerp(Math.log(this.initialZoom),Math.log(near),sweep);
    if(this.initialZoom<22) zoom+=.81*Math.sin(Math.PI*sweep);
    zoom=lerp(zoom,Math.log(31),home);
    zoom=lerp(zoom,Math.log(this.round.wide),wide);
    this.zoomTarget=Math.exp(lerp(zoom,Math.log(32),back));
    this.yawGoal=this.initialYaw+this.turn*sweep+direction*1.04*orbit+.8*home+this.round.turn*ease((t-40)/34);
    this.pitchGoal=lerp(this.initialPitch,(this.visit===1 ? -.32 : .38)+this.round.lift,sweep)
      +side*.32*Math.sin(Math.PI*sweep)-.24*side*orbit+.22*home+.62*wide-.67*back;
  }

  /** Where the tour looks right now, from the realities' positions of this frame. */
  tourGoal() {
    if (this.far) return farTarget(this);
    const local=this.tourTime-this.visit*VISIT_LENGTH, sweep=smooth(clamp(local/7,0,1)), home=smooth(clamp(this.homeProgress,0,1));
    const goal=(this.tourTarget ??= new THREE.Vector3()).copy(this.initialTarget);
    const point = this.visitPoint();
    if (point) goal.lerp(point,sweep); else goal.multiplyScalar(1-sweep);
    goal.y+=(this.visit===1 ? 4 : -2)*Math.sin(Math.PI*sweep);
    return goal.multiplyScalar(1-home);
  }

  bindInput() {
    // Any pointer activity wakes the faint bar at the top right (panels hidden) for 3 seconds.
    const passive = {capture:true, passive:true};
    let sleepTimer = 0;
    const wake = () => {
      this.giftActivity();
      document.body.classList.add('ui-awake');
      clearTimeout(sleepTimer);
      sleepTimer = setTimeout(() => document.body.classList.remove('ui-awake'), 3000);
    };
    for (const type of ['pointermove', 'pointerdown', 'wheel']) window.addEventListener(type, wake, passive);
    // Hover postpones auto-start but never interrupts an active shot.
    window.addEventListener('pointermove', () => {
      if (!this.touring && !this.manualTour) this.idle=0;
    }, passive);
    // Only a touch on the scene itself takes over the camera; buttons and panels leave the tour running.
    window.addEventListener('pointerdown', e => {
      if (e.target?.id === 'gl') this.interruptTour();
      else if (!this.touring) this.idle=0;
    }, passive);
    // After a tap a button must not keep its focus glow (touch has no hover that could end it).
    window.addEventListener('click', (e) => { if (e.pointerType && e.pointerType !== 'mouse') e.target.closest?.('button')?.blur(); }, true);
    this.bindPress();
    const gl = document.getElementById('gl');
    const pts = new Map();
    let start = null, moved = 0, pinch = 0;
    let mouse = null;
    const remember = e => {
      if (e.pointerType === 'mouse') this.scenePointer = mouse = { x: e.clientX, y: e.clientY };
    };
    const leave = () => { this.scenePointer = mouse = null; this.hoverScene = null; gl.style.cursor = ''; };
    // Both the camera and the realities can move under a stationary pointer.
    this.updateSceneHover = () => {
      if (!mouse || pts.size) return;
      const { x, y } = mouse;
      const hit = this.introDone && !this.proof && !this.theses && !this.help && !this.bookOpen ? this.pickAt(x, y) : null, b = hit?.bubble ?? null;
      this.hoverScene = b?.reality ?? null;
      if (b) this.hoverScenePos = { x: x / this.ui + 18, y: y / this.ui + 14 };
      // A mind can be clicked just like a reality, so the pointer shows it too.
      gl.style.cursor = b || hit?.ball != null ? 'pointer' : '';
    };
    gl.addEventListener('pointerenter', remember);
    gl.addEventListener('pointerdown', (e) => {
      gl.setPointerCapture(e.pointerId); pts.set(e.pointerId, { x: e.clientX, y: e.clientY });
      this.dragging = pts.size === 1; if (pts.size > 1) this.yawSpeed = this.pitchSpeed = 0;
      if (pts.size === 1) { start = { x: e.clientX, y: e.clientY }; moved = 0; }
      if (pts.size === 2) { const [a, b] = [...pts.values()]; pinch = Math.hypot(a.x - b.x, a.y - b.y); moved = 99; }
      this.hoverScene = null;
    });
    gl.addEventListener('pointermove', (e) => {
      const p = pts.get(e.pointerId);
      if (!p) return remember(e);
      const dx = e.clientX - p.x, dy = e.clientY - p.y; p.x = e.clientX; p.y = e.clientY;
      if (pts.size === 1) { moved += Math.abs(dx) + Math.abs(dy); this.yawGoal -= dx * 0.005; this.pitchGoal = clamp(this.pitchGoal + dy * 0.005, -1.3, 1.3); gl.style.cursor = 'move'; }
      else if (pts.size === 2) {
        const [a, b] = [...pts.values()], d = Math.hypot(a.x - b.x, a.y - b.y);
        this.zoomTarget = clamp(this.zoomTarget * (pinch / Math.max(1, d)), 6, 430); pinch = d; this.zoomByHand = true;
      }
    });
    const up = (e) => {
      if (!pts.has(e.pointerId)) return;
      const wasSingle = pts.size === 1; pts.delete(e.pointerId); gl.style.cursor = 'default'; this.dragging = false;
      if (e.type === 'pointerup') remember(e); else leave();
      // A click (without dragging) into the scene selects, a click into the void returns to the overview.
      if (wasSingle && e.type === 'pointerup' && moved < (e.pointerType === 'touch' ? 12 : 5) && start) {
        if (!this.introDone) this.skipIntro(); else if (!this.proof && !this.theses && !this.giftOpen) this.pick(e.clientX, e.clientY);
      }
    };
    gl.addEventListener('pointerup', up); gl.addEventListener('pointercancel', up);
    gl.addEventListener('lostpointercapture', up);
    gl.addEventListener('pointerleave', leave);
    window.addEventListener('blur', () => { pts.clear(); this.dragging = false; leave(); });
    gl.addEventListener('wheel', (e) => {
      e.preventDefault();
      if (e.deltaY) this.interruptTour();
      const notch = -e.deltaY / (e.deltaMode === 1 ? 3 : 100);
      this.zoomTarget = clamp(this.zoomTarget * .9 ** clamp(notch, -3, 3), 6, 430); this.zoomByHand = true;
    }, { passive: false });

  }

  // ---------------------------------------------------------------- the book of discoveries (see book.js)

  /** A wish has come true: the sky glows softly once, in another light than for a quiet light, and a quiet chord sounds. */
  wishCame() {
    this.bookGlow = 1;
    this.book.keep(true);
    if (!this.introDone || this.fixed) return;
    this.skyGlow('wish');
    if (this.audio.ready) this.audio.play(Sfx.Light, this.bookOpen ? .45 : .7, 0, 1.19);
    this.bookSoundAt = this.viewTime;
  }
  skyGlow(kind = '') {
    const glow = document.getElementById('skyGlow');
    glow.classList.remove('on'); void glow.offsetWidth;
    glow.classList.toggle('wish', kind === 'wish'); glow.classList.toggle('asterism', kind === 'asterism'); glow.classList.toggle('ability', kind === 'ability'); glow.classList.add('on');
    glow.onanimationend = () => glow.classList.remove('on');
  }

  /** Something happened for the first time: the button of the book glows, and now and then a quiet note sounds. */
  discovered(d) {
    this.bookGlow = 1;
    // A quiet light (see lights.js): the sky glows softly once and a quiet chord sounds, nothing more.
    if (d && STARS.get(d.id)?.group.rare) {
      if (!this.introDone || this.fixed) return;
      this.skyGlow();
      if (this.audio.ready) this.audio.play(Sfx.Light, this.bookOpen ? .6 : 1);
      this.bookSoundAt = this.viewTime;
      return;
    }
    // Never in the first rush of a new world, never twice within a minute.
    if (this.bookOpen || !this.introDone || this.fixed || this.viewTime < 90 || this.viewTime - this.bookSoundAt < 60) return;
    this.bookSoundAt = this.viewTime;
    if (this.audio.ready) this.audio.play(Sfx.Chime, .3, 0, .75);
  }

  /** Once a frame: what the view itself sees for the first time (the Minds in the distance, the breath in unison), and the book is kept. */
  keepBook(dt) {
    this.bookGlow = Math.max(0, this.bookGlow - dt / 6);
    this.farGlow = Math.max(0, this.farGlow - dt / 5);
    if (this.introDone && this.viewTime - this.discoverAt >= 1) {
      this.discoverAt = this.viewTime;
      const balls = this.community.balls, present = balls.filter((b) => b.present);
      const arrived = balls.find((b, i) => i > 0 && b.present);
      if (arrived) this.scout.note('mind.arrival', arrived.name);
      if (present.length === balls.length) this.scout.note('mind.circle');
      if (present.length > 1 && this.community.averageSkill >= .5) this.scout.note('mind.practised');
      if (this.unison > .5) this.scout.note('bond.unison');
    }
    watchForHelp(this);
    this.book.keep();
  }

  /** An interaction between two Minds has arrived. */
  discoverInteraction(s) {
    if (!s.hit) return;
    this.scout.note('mind.hit', s.sender.subject, s.text);
    if (s.strength >= .6 && s.strength <= 1.4) this.scout.note('mind.right', s.sender.subject, s.text);
    if (s.sender.isYou) this.scout.note('mind.yours', s.target.name, s.text);
    if (s.target.isYou) this.scout.note('mind.reached', s.sender.name, s.text);
  }

  resize() {
    // Mobile browsers count the address bar into 100vh; innerWidth/innerHeight is what is really visible.
    const root = document.documentElement.style;
    root.setProperty('--vw', innerWidth + 'px'); root.setProperty('--vh', innerHeight + 'px');
    this.autoScale();
    this.scene.resize(); this.overlay.resize(); this.thesesView.resize(); this.proofView.resize(); this.bookView.resize();
  }

  frame(now) {
    // The next frame is requested first: one unexpected error must never freeze the whole picture for good.
    requestAnimationFrame((t) => this.frame(t));
    const dt = Math.min(0.1, Math.max(0, (now - this.last) / 1000)); this.last = now;
    try {
      this.audio.stepSignature(dt);
      this.music.update(dt);
      if (this.afterglow?.open) { this.afterglow.frame(now); return; }
      this.update(dt);
      this.scene.draw();
      this.updateSceneHover();
      this.expanses.update(this.scenePointer);
      this.sights.update(dt);
      this.overlay.draw(dt);
      this.proofView.update();
      this.bookView.update(dt);
      this.syncChrome();
      this.panels.update(dt);
      this.musicView.update();
    } catch (e) {
      if (now - (this.lastError ?? -1e9) > 2000) { this.lastError = now; console.error(e); }
    }
  }

  /** Intro caption and which parts of the interface are shown. */
  syncChrome() {
    // A small star on "Afterglow" while a memory you gave has come up in a child you have not looked for yet.
    document.getElementById('bMemory')?.classList.toggle('fresh', this.book.heirlooms.news || this.book.rare.news);
    const intro = document.getElementById('intro'), ui = document.getElementById('ui');
    const done = this.introDone;
    intro.classList.toggle('on', !done);   // fades out, also when the intro is skipped
    // The panels fade out under the theses (which fill the whole picture) and fade back in afterwards; under the proof they show through.
    ui.classList.toggle('covered', !(done && !this.theses));
    document.getElementById('topbar').style.display = '';
    if (!done) {
      const t = this.introTime, I = this.IGNITE_AT;
      const cap = document.getElementById('caption');
      const since = t < I ? t : t - I, until = (t < I ? I : this.INTRO_END) - t;
      const opacity = smooth(clamp((since - .6) / .8, 0, 1)) * smooth(clamp(until / .55, 0, 1));
      document.getElementById('wordmark').style.opacity = opacity;
      cap.textContent = t < I ? (lang.english ? 'Out of nothing …' : 'Aus dem Nichts …') : (lang.english ? 'The Mind is born' : 'Der Geist entsteht');
      cap.style.opacity = opacity;
      const hint = document.getElementById('skipHint');
      hint.textContent = lang.english ? 'Click to skip' : 'Klicken zum Überspringen';
      hint.style.opacity = .7 * clamp(t / 1.5, 0, 1) * smooth(clamp((this.INTRO_END - t) / .55, 0, 1));
    }
  }
}

export { Bubble, State, config };
const embedded = document.getElementById('atmosphere');
if (embedded) window.mindsim = new View(embedded.textContent, JSON.parse(document.getElementById('chapters').textContent));
else Promise.all([fetch('atmosphere.glsl').then(r => r.text()), fetch('chapters.json').then(r => r.json())])
  .then(([source, chapters]) => { window.mindsim = new View(source, chapters); });
