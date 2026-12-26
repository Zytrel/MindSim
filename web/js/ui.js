import controls from '../controls.json' with { type: 'json' };
// The interface: panels, list, buttons, hover card. Everything is plain HTML; the scene itself is drawn by main.js.
import { L, str, lang, cryptic } from './lang.js';
import { State, Kind } from './model.js';
import { LIMITS } from './lifepaths.js';
import { Sfx } from './audio.js';
import { clamp } from './gfx.js';
import { picture } from './dreams.js';
import { rareOf } from './rare.js';
import { FORK_SIGN } from './wingview.js';

const $ = (id) => document.getElementById(id);
const el = (tag, cls, text) => { const e = document.createElement(tag); if (cls) e.className = cls; if (text != null) e.textContent = text; return e; };
const css = ([r, g, b]) => `rgb(${r},${g},${b})`;

export const num = (x, d = 2) => { const s = x.toFixed(d); return lang.english ? s : s.replace('.', ','); };
export const signed = (x) => { const s = Math.abs(x).toFixed(2); const v = x < -0.005 ? '-' + s : x > 0.005 ? '+' + s : ' ' + s; return lang.english ? v : v.replace('.', ','); };
export const pct = (x) => `${Math.round(x * 100)}${lang.english ? '%' : ' %'}`;

export function mindsetColor(m) {
  const n = [150, 150, 175], t = m >= 0 ? [255, 205, 70] : [220, 50, 60], a = Math.abs(m);
  return n.map((v, i) => Math.round(v + (t[i] - v) * a));
}
export const pathColor = (kind) => ({ dark: [240, 120, 110], turn: [120, 220, 200], alien: [200, 150, 255] })[kind] ?? [255, 215, 140];
export const entryColor = (k) => (k === Kind.Good ? [255, 225, 190] : k === Kind.Bad ? [255, 143, 143] : k === Kind.Sleep ? [150, 165, 255] : k === Kind.Wake ? [250, 214, 130] : [112, 225, 222]);
/** The class that gives a line of the log its mark: a ring for a note of the system, a moon for falling asleep, a sun for waking. */
const markOf = (k) => ({ [Kind.System]: 'sys', [Kind.Sleep]: 'sleep', [Kind.Wake]: 'wake' })[k] ?? '';

/** Alien realities: even their state can only be written in their own script. */
export const say = (i, de, en) => (i.alien ? cryptic(de) : L(de, en));
export const stateWord = (i) => i.state === State.Sleeping ? say(i, 'schläft', 'asleep') : i.state === State.Reporting ? say(i, 'meldet zurück', 'reporting back')
  : i.dreaming ? say(i, 'träumt', 'dreaming') : i.nightMode > 0 ? say(i, 'Nachtmodus', 'night mode') : say(i, 'wach', 'awake');
/** Something that happens in a reality, good or bad (not a signal and not a note of the system). */
export const isEvent = (e) => e.kind === Kind.Good || e.kind === Kind.Bad;
export const lastEvent = (i) => [...i.history].reverse().find(isEvent) ?? i.history[i.history.length - 1];

/** A bar from the middle (−1 … +1) or from the left (0 … 1). */
function makeBar(centered) {
  const b = el('div', 'bar'), fill = el('i'), mid = el('b'), knob = el('span', 'knob'), now = el('u');
  b.append(fill, mid, now, knob);
  if (!centered) { mid.remove(); now.remove(); }
  // "set": the knob may stand somewhere else than the bar ends (the attitude you set, and the mindset of the moment).
  const set = (v, color, knobAt = v) => {
    if (centered) { const w = Math.abs(v) * 50; fill.style.left = (v >= 0 ? 50 : 50 - w) + '%'; fill.style.width = w + '%'; }
    else { fill.style.left = '0'; fill.style.width = clamp(v, 0, 1) * 100 + '%'; }
    fill.style.background = color; b.style.setProperty('--c', color);
    knob.style.left = ((knobAt + 1) / 2) * 100 + '%'; now.style.left = ((v + 1) / 2) * 100 + '%';
  };
  return { el: b, set, knob };
}

// When something first appeared (a line in the log, a reality in the list). Lines are rebuilt now and then;
// a negative animation delay lets a rebuilt line go on fading in where it was instead of starting again.
const born = new WeakMap();
function fresh(node, key) {
  const now = performance.now();
  if (!born.has(key)) born.set(key, now);
  node.classList.add('fresh');
  node.style.animationDelay = -(now - born.get(key)) / 1000 + 's';
}

/** The help: [title, rows], each row [what, what it means], every text as [German, English]. Same as Gui/Program.cs. */
const HELP = [
  [['Bedienen', 'Controls'], [
    [['Ziehen', 'Drag'], ['Ansicht drehen · Mausrad oder zwei Finger: zoomen', 'Turn the view · mouse wheel or two fingers: zoom']],
    [['Klick', 'Click'], ['Realität oder Geist auswählen · ins Leere: Fenster zu', 'Choose a reality or a mind · into the void: close the panel']],
    [['„1.0×“', '“1.0×”'], ['Zurück zum normalen Tempo', 'Back to normal speed']],
    [['Mindset-Regler', 'Mindset slider'], ['Deine Grundhaltung · dein Mindset schwankt mit dem, was geschieht, und kehrt dorthin zurück', 'Your basic attitude · your mindset sways with what happens and returns to it']],
    [['Übersicht', 'Overview'], ['Zweiter Klick: Unendlichkeit', 'Second click: infinity']],
  ]],
  [['Was du siehst', 'What you see'], [
    [['Helle Lichtbälle', 'Bright balls of light'], ['Geister in der Ferne', 'Minds in the distance']],
    [['Leuchtende Kügelchen', 'Glowing particles'], ['Das Leben in einer Realität', 'The life in a reality']],
    [['Goldene · rote Funken', 'Golden · red sparks'], ['Gutes · Schlechtes', 'Good · bad']],
    [['Türkise Wellen', 'Turquoise waves'], ['Quantenechos zwischen Realitäten', 'Quantum echoes between realities']],
    [['Lichtpunkte zum Geist', 'Light towards the Mind'], ['Rückmeldung vor dem Schlaf', 'Feedback before sleep']],
    [['Aufsteigende „z“', 'Rising “z”'], ['Die Realität schläft', 'The reality sleeps']],
    [['Violette Zeichen', 'Violet glyphs'], ['Eine fremdartige Realität', 'An alien reality']],
    [['Ring mit Punkt im Protokoll', 'Ring with a dot in the log'], ['Meldung des Systems: Rückmeldung, Lebensphase, Ende', 'Note of the system: feedback, phase of life, end']],
    [['Mond · Sonne im Protokoll', 'Moon · sun in the log'], ['Die Realität schläft ein · wacht auf', 'The reality falls asleep · wakes up']],
  ]],
];

export class UI {
  constructor(view) {
    this.view = view; this.items = new Map(); this.tick = 0; this.sideKey = null;
    this.stats = []; this.side = $('side');
    for (let k = 0; k < 5; k++) { const d = el('div'); d.append(el('strong'), el('span')); $('stats').appendChild(d); this.stats.push(d); }
    this.wire();
    this.static();
  }

  tourLabel() {
    const key=$('tour'), auto=this.view.tourEnabled;
    key.setAttribute('aria-pressed',String(auto));
    key.title=L('Kamerafahrt nach 14 Sekunden Ruhe','Camera tour after 14 seconds of inactivity');
    const start=L('Kamerafahrt starten','Start camera tour');
    const touring=document.body.classList.contains('touring');
    $('tourNow').querySelector('span').textContent=touring ? L('Kamerafahrt stoppen','Stop camera tour') : start;
    // Out in the infinity the tour is a round over the sights there (see tourfar.js).
    const action=touring ? L('Kamerafahrt stoppen','Stop camera tour') : this.view.remote>=150 ? L('Kamerafahrt über die Besonderheiten starten','Start camera tour of the sights') : start;
    $('toggleUi').querySelector('span').textContent=L('Anzeigen','Show UI');
    $('toggleUi').setAttribute('aria-label',L('Anzeigen','Show UI'));
    for (const id of ['startTour','tourNow']) {
      $(id).title=action;
      $(id).setAttribute('aria-label',action);
    }
    $('startTour').classList.toggle('on',document.body.classList.contains('touring'));
  }

  wire() {
    const v = this.view, on = (id, f) => { $(id).onclick = f; };
    on('bPause', () => { v.paused = !v.paused; });
    on('speedValue', () => { v.speed = v.SPEED_DEFAULT; v.paused = false; });
    const slider = $('speedSlider'), span = Math.log(v.SPEED_MAX / v.SPEED_MIN);
    slider.oninput = () => { v.speed = v.SPEED_MIN * Math.exp((slider.value / 1000) * span); v.paused = false; };
    on('bMine', () => v.toggleMine());
    on('bMemory', () => v.openMemory());
    on('bOverview', () => v.overview());
    on('bLang', () => v.toggleLanguage());
    on('bFontMinus', () => v.setUiScale(v.ui - 0.1));
    on('bFontPlus', () => v.setUiScale(v.ui + 0.1));
    on('bHelp', () => v.setHelp(!v.help));
    // The local AI belongs to the desktop version: here its button only says so.
    on('bAi', () => v.setAiNote(!v.aiNote));
    document.addEventListener('click', (e) => { if (v.aiNote && !e.target.closest?.('#bAi')) v.setAiNote(false); });
    // The look back (see gift.js): a click anywhere puts it away, and only that: what lies under the card does not take the click.
    document.addEventListener('click', (e) => { if (v.giftOpen) { v.giftOpen = false; e.stopPropagation(); e.preventDefault(); } }, true);
    on('bTheses', () => v.thesesView.toggle());
    on('bProof', () => v.proofView.openView());
    on('bBook', () => v.bookView.toggle());
    this.soundIcons = document.querySelectorAll('.sound-icon');
    for (const icon of this.soundIcons) icon.onclick = () => v.details.toggleSound();
    this.volumes = [...document.querySelectorAll('.volume')];
    for (const slider of this.volumes) slider.oninput = () => {
      v.audio.setLevel(slider.valueAsNumber / 100);
      v.audio.setMuted(slider.valueAsNumber === 0);
    };
    // CSS masks keep the icons independent of the translated button labels.
    for (const [id,paths] of Object.entries(controls)) {
      const d = paths.map(p => 'M' + p.join(' ')).join(' ');
      const svg = '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 16 16"><path fill="none" stroke="white" stroke-width="1.3" stroke-linecap="round" stroke-linejoin="round" d="'+d+'"/></svg>';
      $(id).style.setProperty('--icon','url("data:image/svg+xml,'+encodeURIComponent(svg)+'")');
      $(id).classList.add('symbol');
    }
    // Every button ticks softly.
    document.addEventListener('click', (e) => { if (e.target.closest?.('.btn, .icon-btn, .round, button.wish-sign')) v.audio.play(Sfx.Click); }, true);
    $('help').onclick = () => v.setHelp(false);
    $('startTour').onclick = () => v.touring ? v.interruptTour() : v.startTour();
    $('tourNow').onclick = () => v.touring ? v.interruptTour() : v.startTour();
    $('tour').onclick = () => {
      v.tourEnabled = !v.tourEnabled;
      this.tourLabel();
    };
    $('toggleUi').onclick = $('hideUi').onclick = () => {
      document.body.classList.remove('list-open');
      document.body.classList.toggle('ui-hidden');
      v.hoverFromList = null;
    };
    $('toggleList').onclick = () => document.body.classList.toggle('list-open');
    // Hover card for the list: it stays beside the list.
    $('list').addEventListener('pointerleave', () => { v.hoverFromList = null; });
  }

  /** Texts that only change with the language. */
  static() {
    const v = this.view;
    $('mindTitle').textContent = L('Der Geist', 'The Mind');
    $('mindSub').textContent = L('Das eigentliche Ich, das alle Realitäten rechnet.', 'The actual being that computes all realities.');
    $('clockNote').textContent = L('Jede Realität erlebt ihre eigene Zeit. Der Geist verteilt die Rechenschritte in wechselndem Rhythmus.',
      'Each reality has its own sense of time. The Mind distributes computation steps in a changing rhythm.');
    [L('Aktiv', 'Running'), L('Beendet', 'Completed'), L('Erkenntnis', 'Insight'), L('Rückmeldungen vor dem Schlaf', 'Feedback before sleep'),
      L('Suizide (Bluescreen)', 'Suicides (blue screen)')].forEach((t, i) => { this.stats[i].lastChild.textContent = t; });
    $('hideUi').textContent = L('Ausblenden', 'Hide UI');
    $('speedValue').title = L('Zurück auf 1×', 'Back to 1×');
    $('speedSlider').setAttribute('aria-label', L('Geschwindigkeit', 'Speed'));
    this.tourLabel();
    $('listTitle').textContent = L('Laufende Realitäten', 'Running realities');
    $('skillTitle').textContent = L('Die Geister spielen', 'The minds play');
    $('bAi').textContent = $('aiNoteTitle').textContent = L('Lokale KI', 'Local AI');
    $('aiNoteText').textContent = L(
      'Die lokale KI gibt es nur in der Desktop-Version für Windows. Dort schreibt ein kleines Sprachmodell auf dem eigenen Rechner neue Ereignisse, Lebenswege und Zeichnungen für die Realitäten, und nichts davon verlässt den Rechner. Im Browser geht das nicht. Diese Fassung der Desktop-Version ist noch in Arbeit.',
      'The local AI exists only in the desktop version for Windows. There a small language model on your own computer writes new events, life paths and drawings for the realities, and none of it leaves the computer. That does not work in the browser. This edition of the desktop version is still in the making.');
    $('aiNoteHide').textContent = L('Ein Klick irgendwo schließt den Hinweis.', 'Click anywhere to close this note.');
    $('bMine').textContent = L('Meine Realität', 'My reality');
    $('bMemory').textContent = L('Nachklang', 'Afterglow');
    $('bMemory').title = L('Abgeschlossene Leben', 'Completed lives');
    $('bOverview').title = L('Erneut klicken für Unendlichkeit', 'Click again for infinity');
    $('bOverview').textContent = v.zoomTarget === 95 ? L('Unendlichkeit','Infinity') : L('Übersicht','Overview');
    $('bLang').textContent = lang.english ? 'Deutsch' : 'English';
    $('bFontMinus').textContent = L('Schrift −', 'Font −');
    $('bFontPlus').textContent = L('Schrift +', 'Font +');
    $('bHelp').textContent = L('Hilfe', 'Help');
    $('bTheses').textContent = L('Die Thesen', 'The theses');
    $('bProof').textContent = L('Der Beweis', 'The proof');
    $('bBook').textContent = L('Das Buch', 'The book');
    $('bBook').title = L('Das Buch der Entdeckungen', 'The book of discoveries');
    $('toggleUi').title = L('Anzeigen ein/aus', 'Show / hide panels');
    $('helpTitle').textContent = L("So geht's", 'How it works');
    $('helpHide').textContent = L('Ein Klick irgendwo schließt die Hilfe.', 'Click anywhere to close the help.');
    // The help in two short sections, each a list of "what · what it does" (the same as DrawHelp on Windows).
    const hl = $('helpLines'); hl.textContent = '';
    for (const [title, rows] of HELP) {
      hl.appendChild(el('h4', '', L(...title)));
      const list = el('dl');
      for (const [key, text] of rows) { list.appendChild(el('dt', '', L(...key))); list.appendChild(el('dd', '', L(...text))); }
      hl.appendChild(list);
    }
    document.documentElement.lang = lang.english ? 'en' : 'de';
    document.title = L('MindSim 3D: Der Geist und seine Realitäten', 'MindSim 3D: The Mind and its realities');
    this.sideKey = null; this.skillRows = null; this.memo?.clear();
    for (const it of this.items.values()) it.root.remove();
    this.items.clear();
  }

  // ------------------------------------------------------------------ per frame

  /** Writes to the page only when a value really changed (about thirty small writes every frame add up on a phone). */
  put(key, value, apply) {
    const memo = this.memo ??= new Map();
    if (memo.get(key) === value) return;
    memo.set(key, value); apply(value);
  }

  /** The gift of the morning: the card that tells what happened while you were away (see gift.js). Fading out it keeps its content. */
  showGift() {
    const v = this.view, g = v.gift, line = (text, kind) => { const p = document.createElement('p'); p.textContent = text; if (kind) p.className = kind; return p; };
    $('gift').classList.toggle('off', !v.giftOpen);
    if (!g || !v.giftOpen) return;
    $('giftTitle').textContent = L('Das Geschenk des Morgens', 'The gift of the morning');
    $('giftHeading').textContent = str(g.heading);
    $('giftLines').replaceChildren(...g.lines.map((l) => line(str(l))));
    $('giftHide').textContent = L('Ein Klick irgendwo schließt den Rückblick.', 'Click anywhere to close this look back.');
    const t = g.tale, quote = (s) => L(`„${s.de}“`, `“${s.en}”`);
    $('giftSomewhere').classList.toggle('off', !t); $('giftSheet').classList.toggle('off', !t);
    $('giftSomewhere').textContent = L('Und irgendwo …', 'And somewhere …');
    $('giftTale').replaceChildren(); $('giftWho').textContent = '';
    if (!t) return;
    // The symbol of the story, drawn with the strokes of the dream symbols (y points up there).
    const shape = picture({ alien: false }, { text: t.ending ?? t.line, good: true });
    $('giftPicture').innerHTML = shape.paths.map((p) => p.length === 2 ? `<circle cx="${p[0]}" cy="${-p[1]}" r=".56"/>`
      : `<polyline points="${p.map((n, k) => (k % 2 ? -n : n)).join(' ')}"/>`).join('');
    const tale = [line(quote(t.line))];
    if (t.ending) tale.push(line(t.cycles === 1 ? L('Einen Zyklus später:', 'One cycle later:') : L(`${t.cycles} Zyklen später:`, `${t.cycles} cycles later:`), 'later'), line(quote(t.ending)));
    $('giftTale').replaceChildren(...tale);
    $('giftWho').textContent = `${str(t.reality)} · ${str(t.path)}` + (t.ending ? '' : L(' · das stärkste Erlebnis dieses Lebens', ' · the strongest experience of this life'));
  }

  update(dt) {
    const v = this.view, put = (k, x, f) => this.put(k, x, f);
    put('help', !v.help, (off) => $('help').classList.toggle('off', off));
    const listOpen = document.body.classList.contains('list-open');
    put('list', listOpen + L('', ' '), () => { $('toggleList').textContent = listOpen ? L('Schließen', 'Close') : L('Realitäten', 'Realities'); });
    const pauseTitle = v.paused ? L('Weiter', 'Play') : 'Pause';
    put('pause', pauseTitle, (t) => { $('bPause').title = t; $('bPause').setAttribute('aria-label', t); });
    put('paused', v.paused, (p) => $('bPause').classList.toggle('play', p));
    put('overview', v.zoomTarget === 95 ? L('Unendlichkeit','Infinity') : L('Übersicht','Overview'), text => { $('bOverview').textContent = text; });
    put('help2', v.help, (h) => $('bHelp').classList.toggle('active', h));
    put('aiNote', v.aiNote, (a) => { $('aiNote').classList.toggle('off', !a); $('bAi').classList.toggle('active', a); });
    put('gift', v.giftOpen + L('', ' '), () => this.showGift());
    // A small star on the button of the book while it holds something you have not looked at, brighter just after a discovery.
    put('bookNew', v.book.news && !v.bookOpen, (fresh) => $('bBook').classList.toggle('fresh', fresh));
    put('bookGlow', v.bookGlow > .05, (glow) => $('bBook').classList.toggle('glow', glow));
    put('mine', v.selected?.reality.isThis === true, (m) => $('bMine').classList.toggle('active', m));
    const muted = v.audio.muted, level = Math.round(v.audio.level * 100);
    put('mute', muted + L('', ' '), () => {
      for (const icon of this.soundIcons) {
        icon.setAttribute('aria-pressed', String(muted));
        icon.setAttribute('aria-label', L('Stummschalten', 'Mute'));
        icon.title = muted ? L('Ton einschalten', 'Unmute') : L('Stummschalten', 'Mute');
      }
    });
    put('volume', level + '|' + muted + L('', ' '), () => {
      for (const slider of this.volumes) {
        slider.value = level;
        slider.title = L('Lautstärke', 'Volume') + ' ' + slider.value + '%';
        slider.setAttribute('aria-label', slider.title);
        slider.style.setProperty('--fill', slider.value + '%');
        slider.style.opacity = muted ? '.45' : '1';
      }
    });
    const speedPos = Math.round((Math.log(v.speed / v.SPEED_MIN) / Math.log(v.SPEED_MAX / v.SPEED_MIN)) * 1000);
    put('speed', speedPos, () => { $('speedSlider').value = speedPos; $('speedSlider').style.setProperty('--fill', speedPos / 10 + '%'); });
    this.tick += dt;
    if (this.tick < 0.12) return;   // the texts are refreshed about eight times a second
    this.tick = 0;
    $('speedValue').textContent = v.speedText;
    $('speedValue').style.color = v.paused ? '#ffe1be' : '';
    this.mindPanel(); this.list(); this.skill(); this.log(); this.sidePanel(); this.card();
    const right = $('right').getBoundingClientRect();
    this.bottomInset = right.height ? innerHeight - right.top : 0;
    this.bounds = [...document.querySelectorAll('.panel:not(.empty), #topbar .btn')].filter(node => getComputedStyle(node).visibility !== 'hidden').map(node => {
      const r = node.getBoundingClientRect();
      return { x: r.x / v.ui, y: r.y / v.ui, w: r.width / v.ui, h: r.height / v.ui };
    }).filter(r => r.w && r.h);
  }

  mindPanel() {
    const m = this.view.mind;
    [m.active.length, m.completedCount, num(m.totalInsight, 1), m.feedbackCount, m.aborts]
      .forEach((value, k) => { this.stats[k].firstChild.textContent = value; });
  }

  list() {
    const v = this.view, listEl = $('list');
    const realities = [...v.mind.active].sort((a, b) => Number(b.isThis) - Number(a.isThis)).filter((i) => v.bubbles.has(i));
    $('listCount').textContent = String(v.mind.active.length);
    const live = new Set(realities);
    for (const [i, it] of this.items) if (!live.has(i)) { it.root.remove(); this.items.delete(i); if (v.hoverFromList === i) v.hoverFromList = null; }
    realities.forEach((i, idx) => {
      let it = this.items.get(i);
      if (!it) {
        const root = el('div', 'item'), dot = el('span', 'dot'), l1 = el('div', 'l1'), nm = el('span', 'nm'), st = el('span', 'st');
        // A reality whose decision is open carries the sign of the scene beside its name (see wingview.js).
        const fk = el('span', 'fk'); fk.innerHTML = FORK_SIGN;
        const l2 = el('div', 'l2'), pa = el('span', 'pa'), cy = el('span', 'cy'), l3 = el('div', 'l3'), life = el('div', 'life'), lf = el('i');
        l1.append(nm, fk, st); l2.append(pa, cy); life.append(lf); root.append(dot, l1, l2, l3, life);
        root.setAttribute('role', 'button');
        // A second click on the same reality closes its panel again (the camera stays).
        root.onclick = () => { document.body.classList.remove('list-open'); const b = v.bubbles.get(i); if (b && !b.returning) { if (v.selected === b) v.selected = null; else v.selectReality(b); } };
        root.onpointerenter = (e) => { if (e.pointerType === 'mouse') { v.hoverFromList = i; const r = root.getBoundingClientRect(); v.hoverAt = { x: r.right / v.ui + 8, y: r.top / v.ui }; } };
        root.onpointerleave = () => { if (v.hoverFromList === i) v.hoverFromList = null; };
        it = { root, dot, nm, fk, st, pa, cy, l3, lf };
        this.items.set(i, it);
      }
      if (listEl.children[idx] !== it.root) listEl.insertBefore(it.root, listEl.children[idx] ?? null);
      fresh(it.root, i);
      const b = v.bubbles.get(i);
      it.root.classList.toggle('sel', b === v.selected);
      it.dot.style.color = it.lf.style.background = css(mindsetColor(i.mindset));
      it.nm.textContent = str(i.name); it.nm.style.color = i.isThis ? '#8cd2ff' : '';
      it.fk.classList.toggle('on', !!i.fork);
      it.fk.title = i.fork ? L('Eine Entscheidung ist offen', 'A decision is open') : '';
      it.st.textContent = stateWord(i);
      it.st.style.color = i.state === State.Sleeping ? '#96a5ff' : i.state === State.Reporting ? '#82dcf0' : i.nightMode > 0 ? '#787896' : '';
      const cycle = `${L('Zyklus', 'Cycle')} ${i.subjectiveTime}/${i.physics.lifespan}`;
      // The cycle stands at the right below the state, for your own reality just as for the others.
      it.pa.textContent = i.isThis ? str(i.lifePath) : `${str(i.lifePath)} · ${str(i.phaseName)}`;
      it.pa.style.color = i.isThis ? '' : css(pathColor(i.course.kind));
      it.cy.textContent = cycle;
      const e = lastEvent(i);
      it.l3.textContent = e ? `${L('„', '“')}${str(e.text)}${L('“', '”')}` : '';
      it.l3.style.color = e ? css(entryColor(e.kind)) : ''; it.l3.style.opacity = 0.85;
      it.lf.style.width = clamp(i.subjectiveTime / i.physics.lifespan, 0, 1) * 100 + '%';
    });
  }

  skill() {
    const c = this.view.community, box = $('skillLines');
    $('skillAvg').textContent = L(`Übung im Schnitt: ${pct(c.averageSkill)}`, `Average practice: ${pct(c.averageSkill)}`);
    box.style.setProperty('--practice', (c.averageSkill * 100) + '%');
    const rows = c.history.slice(-3).reverse();
    // The lines are rebuilt only when something changed (a new interaction arrived, the language changed).
    if (this.skillRows && this.skillRows.length === rows.length && this.skillRows.every((r, k) => r === rows[k]) && this.skillLang === lang.english) return;
    this.skillRows = rows; this.skillLang = lang.english;
    box.textContent = '';
    for (const s of rows) { const d = el('div', '', str(s.text)); d.style.color = s.hit ? '#fff5dc' : '#9696af'; fresh(d, s); box.appendChild(d); }
  }

  log() {
    const v = this.view, box = $('logLines'), n = Math.min(v.readCount, v.mind.log.length);
    const last = n > 0 ? v.mind.log[n - 1] : null;
    if (this.lastLog === last && this.lastLogLang === lang.english && this.lastLogN === n) return;
    this.lastLog = last; this.lastLogLang = lang.english; this.lastLogN = n;
    $('log').hidden = n === 0; box.textContent = '';
    for (let k = Math.max(0, n - 6); k < n; k++) {
      const e = v.mind.log[k];
      const d = el('div', markOf(e.kind), `${str(e.source.name)}, ${L('Zyklus', 'cycle')} ${e.section}: ${str(e.text)}`);
      d.style.setProperty('--event', css(entryColor(e.kind))); fresh(d, e); box.appendChild(d);
    }
  }

  // ------------------------------------------------------------------ right panel

  sidePanel() {
    const v = this.view, side = this.side;
    const b = v.selected, g = v.selectedBall;
    const key = b ? 'r' : g != null ? 'b' + g : '';
    const want = key ? key + (b ? b.reality.alien : '') + lang.english : '';
    side.hidden = false;
    if (this.sideKey !== want || (b && this.sideReality !== b.reality)) {
      // The panel hands over its controls only once the old content has faded.
      const showing = this.sideKey && !side.classList.contains('empty');
      if (showing && !this.sideFadeAt) { side.classList.add('fading'); this.sideFadeAt = performance.now(); }
      if (showing && !v.reducedTour && performance.now() - this.sideFadeAt < 230) return;
      this.sideFadeAt = 0;
      this.sideKey = want; this.sideReality = b?.reality; side.textContent = ''; side.scrollTop = 0;
      this.ref = b ? this.buildReality(b.reality) : g != null ? this.buildBall(v.community.balls[g]) : null;
      if (want) { side.classList.add('fading'); side.classList.remove('empty'); void side.offsetWidth; side.classList.remove('fading'); }
      else { side.classList.add('empty'); side.classList.remove('fading'); }
    } else if (this.sideFadeAt) {
      // What is shown was chosen again while it faded out: it simply fades back in.
      this.sideFadeAt = 0; side.classList.remove('fading');
    }
    if (b) this.fillReality(b.reality); else if (g != null) this.fillBall(v.community.balls[g]);
  }

  buildReality(i) {
    const side = this.side, r = {};
    const ln = (cls = '') => { const d = el('div', 'ln ' + cls); side.appendChild(d); return d; };
    r.name = el('h1'); side.appendChild(r.name);
    r.path = ln('s15 gray');
    r.stage = el('div', 'stage'); side.appendChild(r.stage);
    r.state = ln(); r.time = ln();
    const mrow = el('div', 'rowbar'); r.mLabel = el('span'); r.mBar = makeBar(true);
    r.slider = el('input'); r.slider.type = 'range'; r.slider.setAttribute('aria-label', 'Mindset'); r.slider.min = -1000; r.slider.max = 1000;
    r.slider.oninput = () => { i.steer(r.slider.value / 1000); };
    r.mBar.el.appendChild(r.slider); mrow.append(r.mLabel, r.mBar.el); side.appendChild(mrow);
    const frow = el('div', 'rowbar'); r.fLabel = el('span'); r.fBar = makeBar(false); frow.append(r.fLabel, r.fBar.el); side.appendChild(frow);
    r.counts = ln('s15');
    r.physTitle = el('h2', 'sec'); side.appendChild(r.physTitle);
    r.p1 = ln('s15 gray'); r.p2 = ln('s15 gray'); r.p3 = ln('s15 gray');
    r.chance = ln('s15'); r.extra = ln('s15');
    // The mindset over the life so far, with the phases and every good and bad event.
    side.appendChild(el('h2', 'sec', L('Mindset im Lebensverlauf', 'Mindset over this life')));
    r.chart = el('canvas', 'chart'); side.appendChild(r.chart);
    r.histTitle = el('h2', 'sec', L('Verlauf', 'History')); side.appendChild(r.histTitle);
    r.hist = el('div', 'hist'); side.appendChild(r.hist);
    return r;
  }

  fillReality(i) {
    const r = this.ref, p = i.physics;
    r.name.textContent = str(i.name); r.name.style.color = i.isThis ? '#8cd2ff' : '';
    // A rare reality: its name beside it (the sentence that says its rule stands in the log, where it arose).
    if (i.rare) { const kind = el('small', 'rare-name', '· ' + str(rareOf(i.rare).name)); r.name.append(' ', kind); }
    if (i.isThis) { r.path.textContent = L('Die Realität, die du gerade erlebst', 'The reality you are experiencing right now'); r.path.style.color = ''; }
    else { r.path.textContent = ''; const a = el('span', '', L('Lebenspfad: ', 'Life path: ')); const b = el('span', '', str(i.lifePath)); b.style.color = css(pathColor(i.course.kind)); r.path.append(a, b); }
    r.stage.textContent = i.hasPhases ? `${str(i.phaseName)}: ${str(i.stage)}` : '';
    r.stage.style.color = css(pathColor(i.course.kind)); r.stage.style.display = i.hasPhases ? '' : 'none';
    const state = i.state === State.Sleeping ? say(i, 'schläft, ruht und wechselwirkt mit nichts', 'asleep, resting and interacting with nothing')
      : i.state === State.Reporting ? say(i, 'wird müde, meldet sich beim Geist zurück', 'getting tired, reporting back to the Mind')
      : i.state === State.Completed ? say(i, 'abgeschlossen', 'completed') : i.state === State.Aborted ? say(i, 'Suizid, Bluescreen ohne Ergebnis', 'suicide, blue screen without a result')
      : i.dreaming ? say(i, 'träumt und wacht nie auf', 'dreaming, and never wakes')
      : i.rare === 'moment' ? say(i, 'ein einziger, sehr langer Moment', 'one single, very long moment')
      : i.nightMode > 0 ? say(i, 'wach, Licht im Nachtmodus', 'awake, light in night mode') : say(i, 'wach', 'awake');
    const rule = i.rare === 'backwards' ? L(' · lebt rückwärts', ' · living backwards') : i.rare === 'colourless' && i.colour < 1 ? L(' · sucht die Farben', ' · looking for the colours')
      : i.rare === 'music' ? L(' · hört nur Musik', ' · hears only music') : i.rare === 'returner' ? L(' · erinnert sich', ' · remembers') : '';
    r.state.textContent = `${L('Zustand', 'State')}: ${state}${rule}`;
    r.time.textContent = L(`Subjektive Zeit: ${i.subjectiveTime} von ${p.lifespan} Zyklen`, `Subjective time: ${i.subjectiveTime} of ${p.lifespan} cycles`);
    r.mLabel.textContent = `Mindset ${signed(i.mindset)}`;
    const col = css(mindsetColor(i.mindset));
    r.mBar.set(i.mindset, col, i.isThis ? i.attitude : i.mindset);
    // You can move the mindset of your own reality with the mouse. During sleep it rests.
    const editable = i.isThis && !i.resting;
    r.mBar.el.classList.toggle('edit', editable); r.slider.style.display = editable ? '' : 'none';
    // The knob is the basic attitude you set, the bar the mindset of the moment around it.
    if (editable && document.activeElement !== r.slider) r.slider.value = Math.round(i.attitude * 1000);
    r.fLabel.textContent = L('Festhängen', 'Stuck'); r.fBar.set(i.fixation, 'rgb(120,140,255)');
    r.counts.textContent = L(`Gute Ereignisse: ${i.goodCount}   Schlechte: ${i.badCount}   Erkenntnis: ${num(i.insight, 1)}`, `Good events: ${i.goodCount}   Bad: ${i.badCount}   Insight: ${num(i.insight, 1)}`);
    r.physTitle.textContent = i.isThis ? L('Physik (fest, unsere Naturkonstanten)', 'Physics (fixed, our constants of nature)') : L('Physik (fest, nur in dieser Realität)', 'Physics (fixed, only in this reality)');
    if (i.isThis) {
      r.p1.textContent = L('Lichtgeschwindigkeit c = 299 792 458 m/s', 'Speed of light c = 299,792,458 m/s');
      r.p2.textContent = L('Gravitationskonstante G = 6,674·10⁻¹¹ m³/(kg·s²)', 'Gravitational constant G = 6.674·10⁻¹¹ m³/(kg·s²)');
      r.p3.textContent = L('Planck h = 6,626·10⁻³⁴ J·s · Feinstruktur α ≈ 1/137,036', 'Planck h = 6.626·10⁻³⁴ J·s · fine structure α ≈ 1/137.036');
    } else {
      r.p1.textContent = L(`Gravitation ${num(p.gravity)} · Lichtgeschw. ${num(p.lightSpeed)} c`, `Gravity ${num(p.gravity)} · speed of light ${num(p.lightSpeed)} c`);
      r.p2.textContent = L(`Elastizität ${num(p.elasticity)} · Rauschen ${num(p.noise)}`, `Elasticity ${num(p.elasticity)} · noise ${num(p.noise)}`);
      r.p3.textContent = L(`Mindset-Kopplung ${num(p.mindsetCoupling)} · Ereignisdichte ${num(p.eventDensity)}`, `Mindset coupling ${num(p.mindsetCoupling)} · event density ${num(p.eventDensity)}`);
    }
    const chance = clamp(0.5 + i.mindset * p.mindsetCoupling, 0, 1);
    r.chance.textContent = L(`Chance auf Gutes gerade: etwa ${pct(chance)}`, `Chance of something good right now: about ${pct(chance)}`);
    if (i.premonition) { r.extra.textContent = L(`Kreisender Gedanke: „${str(i.premonition.thought)}“`, `Circling thought: “${str(i.premonition.thought)}”`); r.extra.style.color = '#82dcf0'; }
    else if (i.alien) { r.extra.textContent = L('Für das, was hier geschieht, hat unsere Sprache keine Wörter.', 'Our language has no words for what happens here.'); r.extra.style.color = css(pathColor('alien')); }
    else r.extra.textContent = '';
    const bubble = this.view.bubbles.get(i);
    if (bubble) this.chart(r.chart, bubble);
    // The history fills the space down to the bottom of the panel.
    const space = Math.max(3, Math.floor((this.side.clientHeight - r.hist.offsetTop - 8) / 21));
    r.hist.textContent = '';
    for (const e of i.history.slice(-space).reverse()) {
      const d = el('div', markOf(e.kind)); d.style.setProperty('--event', css(entryColor(e.kind)));
      d.append(el('span', 'pnum', String(e.section)), document.createTextNode(str(e.text))); r.hist.appendChild(d);
    }
  }

  /** The mindset over the life so far: a line from birth to now, phase marks, and every good (top) and bad (bottom) event as a tick. */
  chart(cv, b) {
    const i = b.reality, w = cv.clientWidth, h = cv.clientHeight;
    if (w < 10) return;
    const k = (window.devicePixelRatio || 1) * this.view.ui, W = Math.round(w * k), H = Math.round(h * k);
    if (cv.width !== W || cv.height !== H) { cv.width = W; cv.height = H; }
    const c = cv.getContext('2d');
    c.setTransform(k, 0, 0, k, 0, 0); c.clearRect(0, 0, w, h);
    c.fillStyle = 'rgba(18,20,42,0.86)'; c.beginPath(); c.roundRect ? c.roundRect(0, 0, w, h, 6) : c.rect(0, 0, w, h); c.fill();
    const life = Math.max(1, i.physics.lifespan), mid = h / 2, span = h / 2 - 7;
    const X = (cycle) => 4 + (w - 8) * clamp(cycle / life, 0, 1);
    const line = (x0, y0, x1, y1, color, width) => { c.strokeStyle = color; c.lineWidth = width; c.beginPath(); c.moveTo(x0, y0); c.lineTo(x1, y1); c.stroke(); };
    line(4, mid, w - 4, mid, 'rgb(70,75,110)', 1);
    if (i.hasPhases) { const pc = pathColor(i.course.kind); for (const l of LIMITS) line(X(l * life), 3, X(l * life), h - 3, `rgba(${pc[0]},${pc[1]},${pc[2]},0.3)`, 1); }
    for (const [cycle, good] of b.marks) {
      const x = X(cycle);
      if (good) line(x, 1, x, 5, 'rgba(255,210,100,0.8)', 1.2); else line(x, h - 5, x, h - 1, 'rgba(240,90,90,0.8)', 1.2);
    }
    for (let n = 1; n < b.trail.length; n++) {
      const [c0, m0] = b.trail[n - 1], [c1, m1] = b.trail[n];
      line(X(c0), mid - m0 * span, X(c1), mid - m1 * span, css(mindsetColor((m0 + m1) / 2)), 1.6);
    }
    const nx = X(i.subjectiveTime), ny = mid - i.mindset * span;
    line(nx, 3, nx, h - 3, 'rgba(200,205,230,0.24)', 1);
    c.fillStyle = css(mindsetColor(i.mindset)); c.beginPath(); c.arc(nx, ny, 3, 0, Math.PI * 2); c.fill();
  }

  buildBall(ball) {
    const side = this.side, r = {};
    r.name = el('h1'); side.appendChild(r.name);
    r.sub = el('div', 'ln s15 gray'); side.appendChild(r.sub);
    const prow = el('div', 'rowbar'); r.pLabel = el('span'); r.pBar = makeBar(false); prow.append(r.pLabel, r.pBar.el); prow.style.marginTop = '10px'; side.appendChild(prow);
    r.att = el('div', 'ln'); r.rec = el('div', 'ln'); side.append(r.att, r.rec);
    r.note = el('div', 'gray'); r.note.style.cssText = 'font-size:15px;line-height:18px;margin-top:14px'; side.appendChild(r.note);
    r.btn = el('button', 'btn'); r.btn.style.cssText = 'width:100%;margin-top:14px;height:32px;flex:none;display:block';
    r.btn.onclick = () => this.view.interact(); side.appendChild(r.btn);
    return r;
  }

  fillBall(b) {
    const r = this.ref;
    r.name.textContent = b.isYou ? L('Dein Geist', 'Your mind') : str(b.name); r.name.style.color = b.isYou ? '#ffe1be' : '';
    r.sub.textContent = b.isYou ? L('Auch dein Geist ist einer der vielen.', 'Your mind, too, is one of many.') : L('Ein Geist in der Ferne, als heller Lichtball', 'A mind in the distance, as a bright ball of light');
    r.pLabel.textContent = `${L('Übung', 'Practice')} ${pct(b.skill)}`; r.pBar.set(b.skill, 'rgb(255,235,190)');
    r.att.textContent = L(`Interaktionsversuche: ${b.attempts}, davon getroffen: ${b.hit}`, `Interaction attempts: ${b.attempts}, of which hit: ${b.hit}`);
    r.rec.textContent = L(`Mit diesem Geist interagiert worden: ${b.received}-mal`, `Others interacted with this mind: ${b.received}×`);
    r.note.textContent = L('Wir können miteinander interagieren, aber wir üben noch und finden gerade heraus, wie das alles funktioniert.', 'We can interact with each other, but we are still practising and only just finding out how it all works.');
    r.btn.textContent = b.isYou ? L('Mit einem fernen Geist interagieren', 'Interact with a distant mind') : L('Mit diesem Geist interagieren', 'Interact with this mind');
  }

  // ------------------------------------------------------------------ hover card

  card() {
    const v = this.view, card = $('card');
    const i = v.hoverFromList ?? v.hoverScene;
    // Without a reality under the pointer the card keeps its last content while it fades out.
    // (Where the card of an open decision stands, it takes this card's place, see wingview.js.)
    if (!i || !v.bubbles.has(i) || v.thesesView.open || v.proofView.open || v.wingView?.shows(i)) {
      card.classList.remove('on','switching'); this.cardFadeAt=0; return;
    }
    if(this.cardLife && this.cardLife!==i && !v.reducedTour){
      if(card.classList.contains('on')) {
        this.cardFadeAt=performance.now();
        card.classList.add('switching');card.classList.remove('on');
      }
      if(this.cardFadeAt && performance.now()-this.cardFadeAt<130)return;
    }
    this.cardFadeAt=0;
    this.cardLife=i;
    card.classList.remove('switching');
    const at = v.hoverFromList ? v.hoverAt : v.hoverScenePos;
    const events = i.history.filter(isEvent).slice(-3).reverse();
    card.textContent = '';
    const t = el('div', 't'), nm = el('b', '', str(i.name)); nm.style.color = i.isThis ? '#8cd2ff' : '';
    t.append(nm, el('span', '', stateWord(i))); card.appendChild(t);
    const pc = css(pathColor(i.course.kind));
    const path = el('div', '', i.isThis ? L('Die Realität, die du gerade erlebst', 'The reality you are experiencing right now') : str(i.lifePath)); path.style.color = i.isThis ? '#aaafc8' : pc; card.appendChild(path);
    if (i.hasPhases) { const s = el('div', 'stg', `${str(i.phaseName)}: ${str(i.stage)}`); s.style.color = pc; card.appendChild(s); }
    card.appendChild(el('div', '', `${L('Zyklus', 'Cycle')} ${i.subjectiveTime} ${L('von', 'of')} ${i.physics.lifespan} · ${L('Erkenntnis', 'Insight')} ${num(i.insight, 1)}`));
    const mb = el('div', 'mb'); const bar = makeBar(true); bar.set(i.mindset, css(mindsetColor(i.mindset)));
    mb.append(el('span', '', `Mindset ${signed(i.mindset)}`), bar.el); card.appendChild(mb);
    const c = el('div', 'gray', L(`${i.goodCount}-mal Gutes · ${i.badCount}-mal Schlechtes · Festhängen ${pct(i.fixation)}`, `${i.goodCount}× good · ${i.badCount}× bad · stuck ${pct(i.fixation)}`)); c.style.color = '#aaafc8'; card.appendChild(c);
    const lt = el('div', '', L('Zuletzt', 'Latest')); lt.style.color = '#ffe1be'; card.appendChild(lt);
    for (const e of events) { const d = el('div', 'ev', str(e.text)); d.style.color = css(entryColor(e.kind)); card.appendChild(d); }
    card.classList.add('on');
    const w = 340, h = card.offsetHeight, vw = window.innerWidth / v.ui, vh = window.innerHeight / v.ui;
    card.style.left = Math.min(at.x, vw - w - 6) + 'px';
    card.style.top = clamp(at.y, 6, Math.max(6, vh - h - 6)) + 'px';
    card.style.borderColor = pc;
  }
}
