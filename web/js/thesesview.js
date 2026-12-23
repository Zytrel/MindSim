// The theses of the theory, shown one at a time over the whole screen. In the background a field of
// interfering waves, entangled pairs of particles and an orbital cloud around the number. Every letter
// first hovers in several places at once (superposition) and then collapses onto its place.
// Also here: "the proof", which shows no words, only shapes.
import { THESES } from './theses.js';
import { L, lang } from './lang.js';
import { smooth, clamp } from './gfx.js';
import { ThesisScenes } from './thesisscenes.js';
import { Sfx } from './audio.js';

const DURATION = 16;
const hash = (a, b) => { let h = (Math.imul(a, 73856093) ^ Math.imul(b, 19349663)) >>> 0; h ^= h >>> 13; h = Math.imul(h, 0x5bd1e995) >>> 0; h ^= h >>> 15; return (h & 0xffff) / 65535; };
const FONT = '"Segoe UI", system-ui, -apple-system, "Helvetica Neue", Arial, "DejaVu Sans", sans-serif';
const BLUE = [140, 210, 255];
const hsl = (h, s, l, a) => `hsla(${h},${s}%,${l}%,${a})`;
const rgba = (r, g, b, a) => `rgba(${r},${g},${b},${a})`;

// Windows and pages blend softly (as in the desktop version): the same duration everywhere.
const FADE = .6;
/** Shows an element and lets it fade in (CSS class "shown", see style.css). */
function fadeIn(el) {
  clearTimeout(el.fadeTimer);
  el.style.display = 'block';
  void el.offsetWidth;   // start the transition from the hidden state
  el.classList.add('shown');
}
/** Lets an element fade out and hides it afterwards. */
function fadeOut(el, done) {
  el.classList.remove('shown');
  clearTimeout(el.fadeTimer);
  el.fadeTimer = setTimeout(() => { el.style.display = 'none'; done?.(); }, FADE * 1000);
}

export class ThesesView {
  constructor(view, chapters) {
    this.chapters = chapters;
    this.auto = true;
    document.getElementById('tAuto').onclick = () => this.toggleAuto();
    this.view = view;
    this.root = document.getElementById('thesesView');
    this.canvas = document.getElementById('thesesCanvas');
    this.ctx = this.canvas.getContext('2d');
    this.open = false; this.index = 0; this.time = 0;
    this.letters = []; this.key = ''; this.lineCount = 0;
    this.scenes = new ThesisScenes(this.ctx);
    this.dots = document.getElementById('dots');
    this.progress = document.querySelector('#thesisProgress i');
    THESES.forEach((_, k) => { const d = document.createElement('button'); d.onclick = () => this.show(k); this.dots.appendChild(d); });
    document.getElementById('tBack').onclick = () => this.show(this.index - 1);
    document.getElementById('tNext').onclick = () => this.show(this.index + 1);
    document.getElementById('tClose').onclick = () => this.close();
    document.getElementById('tSound').onclick = () => { view.details.toggleSound(); this.syncControls(); };
    this.relabel();
  }
  relabel() {
    this.fittedSize = null;
    for (const [id,label] of [['tBack',L('Vorige These','Previous thesis')],['tNext',L('Nächste These','Next thesis')]]) {
      const button = document.getElementById(id);
      button.title = label;
      button.setAttribute('aria-label',label);
    }
    this.controlsKey = null; this.syncControls();
    [...this.dots.children].forEach((d, i) => {
      const c = this.chapters[i];
      d.title = (i + 1) + ' · ' + L(c.de, c.en);
      d.setAttribute('aria-label', d.title);
      d.setAttribute('aria-current', i === this.index ? 'step' : 'false');
    });
    const text = THESES[this.index];
    this.canvas.setAttribute('aria-label', L(text.de, text.en));
    document.getElementById('chapterCount').textContent = L('Die Thesen', 'The theses') + '    ' +
      String(this.index + 1).padStart(2, '0') + '  /  ' + THESES.length;
  }
  /** The round controls show the current state: sound on or off, pages turning by themselves or held. */
  syncControls() {
    const muted = this.view.audio.muted, key = muted + '|' + this.auto + '|' + L('de', 'en');
    if (key === this.controlsKey) return;
    this.controlsKey = key;
    const set = (id, label) => { const b = document.getElementById(id); b.title = label; b.setAttribute('aria-label', label); return b; };
    const sound = set('tSound', muted ? L('Klang einschalten', 'Unmute') : L('Klang ausschalten', 'Mute'));
    sound.classList.toggle('muted', muted); sound.setAttribute('aria-pressed', String(!muted));
    const auto = set('tAuto', this.auto ? L('Anhalten', 'Hold') : L('Automatisch weiterblättern', 'Turn pages automatically'));
    auto.querySelector('path').setAttribute('d', this.auto ? 'M8 5V19M16 5V19' : 'M7 5L18 12 7 19Z');
    set('tClose', L('Schließen', 'Close'));
  }
  toggle() { this.open ? this.close() : this.openView(); }
  openView() {
    this.open = true; this.auto = true; this.view.audio.setReading(true); this.view.closeProof(); this.view.setHelp(false);
    fadeIn(this.root); document.body.classList.add('theses');
    this.prevFade = 0; this.show(0); this.resize();
  }
  toggleAuto() {
    this.auto = !this.auto;
    if (!this.auto) this.pageTime = Math.min(this.pageTime, DURATION - 1);
    this.relabel();
  }
  close() {
    if (!this.open) return;
    this.open = false; this.view.audio.setReading(false);
    fadeOut(this.root, () => document.body.classList.remove('theses'));
  }
  show(k) {
    // Turning the page: the old page stays on top for a moment and fades out softly while the new one builds up.
    if (this.open && this.w) {
      if (!this.prev) this.prev = document.createElement('canvas');
      if (this.prev.width !== this.canvas.width || this.prev.height !== this.canvas.height) { this.prev.width = this.canvas.width; this.prev.height = this.canvas.height; }
      const pc = this.prev.getContext('2d'); pc.clearRect(0, 0, this.prev.width, this.prev.height); pc.drawImage(this.canvas, 0, 0);
      this.prevFade = 1;
    }
    this.index = (k + THESES.length) % THESES.length;
    this.time = this.pageTime = this.beat = this.swell = this.nextNote = 0;
    this.view.audio.beginChapter();
    this.root.style.setProperty('--accent', this.chapters[this.index].color);
    this.relabel();
  }
  resize() {
    const dpr = Math.min(window.devicePixelRatio || 1, 2);
    this.w = window.innerWidth; this.h = window.innerHeight;
    this.canvas.width = this.w * dpr; this.canvas.height = this.h * dpr; this.dpr = dpr;
    this.key = ''; this.fittedSize = null;
  }

  layOut(width, middle, top, size) {
    const t = THESES[this.index];
    const key = `${this.index}|${lang.english}|${width}|${size}|${this.w}`;
    if (key === this.key) return;
    this.key = key; this.letters = [];
    const ctx = this.ctx; ctx.font = `${size}px ${FONT}`;
    const words = (lang.english ? t.en : t.de).split(' ');
    const wrap = limit => {
      const lines = []; let line = '';
      for (const w of words) {
        const probe = line ? line + ' ' + w : w;
        if (line && ctx.measureText(probe).width > limit) { lines.push(line); line = w; } else line = probe;
      }
      if (line) lines.push(line);
      return lines;
    };
    let lines = wrap(width), low = width / 2, high = width;
    for (let k = 0; k < 8; k++) {
      const probe = (low + high) / 2, next = wrap(probe);
      if (next.length > lines.length) low = probe;
      else { high = probe; lines = next; }
    }
    this.lineCount = lines.length;
    const lh = size * 1.5; let y = top - (lines.length * lh) / 2;
    for (const ln of lines) {
      const x0 = middle - ctx.measureText(ln).width / 2;
      for (let j = 0; j < ln.length; j++) if (ln[j] !== ' ') this.letters.push({ ch: ln[j], x: x0 + ctx.measureText(ln.slice(0, j)).width, y });
      y += lh;
    }
  }

  update(dt) {
    if (!this.open) return;
    if (this.auto) this.pageTime += dt;
    if (this.pageTime >= DURATION) this.show(this.index + 1);
    this.time += dt;
    this.beat *= Math.exp(-dt * 2.8);
    // The glow follows the notes with a slow swell instead of jumping up (that read as flashes on phones).
    this.swell += (this.beat - this.swell) * (1 - Math.exp(-dt * 2.5));
    const { notes, root } = this.chapters[this.index];
    // On the first user gesture the worker may still be preparing the instruments.
    const pending = this.view.audio.ready && !this.view.audio.buffers[Sfx.Glass];
    while (this.nextNote < notes.length && notes[this.nextNote][0] <= this.time) {
      if (pending && this.time < 1) break;
      const [, semitones, pan] = notes[this.nextNote];
      if (!this.nextNote) this.view.audio.play(Sfx.Strings, 1, 0, 2 ** ((root + 5) / 12));
      this.view.audio.play(Sfx.Glass, this.nextNote ? .78 : 1, pan, 2 ** ((semitones - 12) / 12));
      this.nextNote++; this.beat = 1;
    }
    this.progress.style.width = (this.pageTime / DURATION * 100) + '%';
    this.draw();
    if (this.prevFade > 0) {
      const ctx = this.ctx; ctx.save(); ctx.setTransform(1, 0, 0, 1, 0, 0);
      ctx.globalAlpha = smooth(this.prevFade); ctx.drawImage(this.prev, 0, 0); ctx.restore();
      this.prevFade = Math.max(0, this.prevFade - dt / FADE);
    }
  }

  draw() {
    this.syncControls();   // M can switch the sound while the theses are open
    const ctx = this.ctx, w = this.w, h = this.h, t = this.view.viewTime, th = this.time;
    ctx.setTransform(this.dpr, 0, 0, this.dpr, 0, 0);
    ctx.clearRect(0, 0, w, h);
    ctx.fillStyle = 'rgba(3,8,21,.44)'; ctx.fillRect(0, 0, w, h);
    const compact = w <= 760, short = h < 570, chapter = this.chapters[this.index];
    const accent = chapter.color.match(/[a-f0-9]{2}/gi).map(hex => parseInt(hex, 16));
    const cx = w / 2, cy = compact ? 105 : Math.max(100, h * .14);
    const top = short ? 86 : cy + (compact ? 82 : 102);
    const bottom = h - (compact ? 116 : 92);
    const width = Math.min(965, w * (compact || short ? .918 : .78));
    const middle = { x: cx, y: (top + bottom) / 2 };
    this.interference(w, h, t, middle, accent);
    if (!compact && !short) this.entangled(w, h, t);
    if (!short) {
      ctx.save(); ctx.translate(cx, cy); if (compact) ctx.scale(.77, .77);
      const p = { x: 0, y: 0 }, s = this.scenes;
      s.glow(p, 125, accent, .13 + this.swell * .11);
      this.orbital(0, 0, t); s.ring(p, 38, 1, accent, .33);
      for (const off of [0, 180]) s.arc(p, 43, 1.6, t * 19 + off, t * 19 + off + 88, accent, 1);
      s.dot(p, 28, [7,18,35], .84);
      ctx.textAlign = 'center'; ctx.textBaseline = 'middle'; ctx.fillStyle = '#ebebf5'; ctx.font = '29px ' + FONT;
      ctx.fillText(String(this.index + 1).padStart(2, '0'), 0, 0); ctx.restore();
    }
    ctx.textBaseline = 'top'; ctx.textAlign = 'center';
    ctx.fillStyle = chapter.color; ctx.font = '500 ' + (short ? 19 : compact ? 25 : 34) + 'px ' + FONT;
    ctx.fillText(L(chapter.de, chapter.en), cx, short ? 54 : cy + (compact ? 45 : 56), w - 24);
    let size = short ? 16 : compact ? Math.min(22, w / 19) : clamp(w / 49, 21, 30);
    const maxText = Math.max(72, (bottom - top) * .63);
    if (this.fittedSize) size = this.fittedSize;
    do {
      this.layOut(width, cx, 0, size);
      if (this.lineCount * size * 1.5 <= maxText || size <= 13) break;
      size--;
    } while (true);
    this.fittedSize = size;
    const textHeight = this.lineCount * size * 1.5;
    middle.y = Math.max(top + textHeight / 2, Math.min(h * .395, top + textHeight / 2 + 60));
    ctx.save(); ctx.translate(0, middle.y);
    ctx.textAlign = 'left'; ctx.font = size + 'px ' + FONT;
    const leave = smooth(clamp((this.pageTime - (DURATION - .8)) / .8, 0, 1));
    const sweep = ((th % 6) / 6) * (width + 600) - 300 + (middle.x - width / 2);   // a band of light passing over the settled text
    this.letters.forEach(({ ch, x, y }, g) => {
      const start = .12 + g * .005;
      const shown = clamp((th - start + 0.5) / 0.5, 0, 1);
      if (shown <= 0) return;
      const u = smooth(clamp((th - start) / 0.9, 0, 1));
      const sx = (hash(g, 1) - 0.5) * 90, sy = (hash(g, 2) - 0.5) * 90, s2x = (hash(g, 3) - 0.5) * 70, s2y = (hash(g, 4) - 0.5) * 70;
      const spread = .55 * (1 - u) + leave * .65;
      const wx = Math.sin(t * 5 + g) * 6 * (1 - u), wy = Math.cos(t * 4.3 + g * 1.7) * 6 * (1 - u);
      // Superposition: two faint ghosts at other possible places.
      const ghosts = 0.3 * shown * (1 - u) + 0.25 * leave;
      if (ghosts > 0.01) {
        ctx.fillStyle = rgba(120, 200, 255, ghosts); ctx.fillText(ch, x + s2x * spread, y + s2y * spread);
        ctx.fillStyle = rgba(200, 140, 255, ghosts * 0.8); ctx.fillText(ch, x - sx * 0.6 * spread, y - sy * 0.6 * spread);
      }
      const glint = Math.max(0, 1 - Math.abs(x - sweep) / 120) * u * (1 - leave);
      const c = [240,236,228].map((base, j) => Math.round(base + (accent[j] - base) * glint * .72));
      ctx.fillStyle = rgba(c[0], c[1], c[2], (0.25 + 0.75 * u) * shown * (1 - leave));
      ctx.fillText(ch, x + sx * spread + wx, y + sy * spread + wy);
    });
    // The picture for this thesis, between the text and the navigation.
    ctx.restore();
    const stageTop = Math.max(middle.y + textHeight / 2 + (short ? 4 : 16), h * .5);
    const stageWidth = Math.min(940, w - (compact ? 12 : 70));
    const stageHeight = Math.min(stageWidth / 3.08, bottom - stageTop);
    const sceneAlpha = smooth(clamp((th - .38) / .95, 0, 1)) * (1 - leave);
    this.scenes.glow({ x: cx, y: (bottom + stageTop) / 2 }, stageHeight, accent, sceneAlpha * (.075 + .035 * this.swell));
    this.scenes.draw(this.index, { x: cx - stageWidth / 2, y: (bottom + stageTop - stageHeight) / 2,
      w: stageWidth, h: stageHeight }, th, sceneAlpha);
  }

  /** Two wave sources drift slowly; where their waves meet, bright and dark bands appear (like behind a double slit).
   *  Like on the desktop, every line glows brighter and fainter along its length: one stroke with a gradient along it. */
  interference(w, h, t, middle, accent) {
    const ctx = this.ctx, dim = w < 700 ? .42 : 1, STEPS = 56;
    for (const side of [-1, 1]) for (let k = 0; k < 18; k++) {
      const q = k / 17, tint = BLUE.map((x, i) => x + (accent[i] - x) * q);
      // The curve at piece j of n (v from 0 to 1) and how strongly it shines there.
      const at = (j, n) => {
        const v = j / n, wave = Math.sin(v * 8 + q * 2 + t * .24 * side) + .55 * Math.sin(v * 14 - t * .32 + q);
        const offset = .044 + .041 * wave + .095 * q;
        return { x: middle.x + side * w * (.5 - offset), y: h * v, v, shine: Math.sin(Math.PI * v) * (.5 + .5 * Math.sin(q * 7 - v * 9 + t * .42)) };
      };
      const grad = ctx.createLinearGradient(0, 0, 0, h);
      ctx.beginPath();
      for (let j = 0; j <= STEPS; j++) {
        const p = at(j, STEPS);
        if (j) ctx.lineTo(p.x, p.y); else ctx.moveTo(p.x, p.y);
        grad.addColorStop(p.v, rgba(...tint, (.025 + .14 * p.shine) * dim));
      }
      ctx.lineWidth = 1; ctx.strokeStyle = grad; ctx.stroke();
      // A few bright grains sit on the lines.
      for (let j = 0; j <= 100; j++) {
        if ((j + k * 7) % 37) continue;
        const p = at(j, 100);
        ctx.fillStyle = rgba(...tint, p.shine * .7 * dim); ctx.beginPath(); ctx.arc(p.x, p.y, 1 + p.shine, 0, 6.2832); ctx.fill();
      }
    }
  }

  /** Entangled pairs: two particles circle each other, joined by a slow, softly breathing wave. Their spins always turn together, gently. */
  entangled(w, h, t) {
    const ctx = this.ctx;
    ctx.save(); ctx.globalCompositeOperation = 'lighter';
    for (let k = 0; k < 6; k++) {
      const cx = w * (k % 2 ? .927 : .073) + Math.sin(t * .1 + k) * 18, cy = h * (.22 + .27 * Math.floor(k / 2)) + Math.cos(t * .09 + k) * 35;
      const radius = 19 + 13 * hash(k, 9), angle = t * (0.4 + 0.3 * hash(k, 10)) * (k % 2 === 0 ? 1 : -1) + k;
      const ox = Math.cos(angle) * radius, oy = Math.sin(angle) * 0.55 * radius;
      const a = { x: cx + ox, y: cy + oy }, b = { x: cx - ox, y: cy - oy };
      const hue = Math.round(185 + 70 * hash(k, 11));
      // The connecting wave.
      let nx = -(b.y - a.y), ny = b.x - a.x; const nl = Math.hypot(nx, ny) || 1; nx /= nl; ny /= nl;
      const breath = 0.5 + 0.5 * Math.sin(t * .7 + k * 3);
      ctx.strokeStyle = hsl(hue, 55, 70, 0.07 + 0.1 * breath); ctx.lineWidth = 1.2; ctx.beginPath(); ctx.moveTo(a.x, a.y);
      for (let s = 1; s <= 24; s++) {
        const u = s / 24, wv = Math.sin(u * Math.PI * 2 - t * 1.2) * 4 * Math.sin(u * Math.PI);
        ctx.lineTo(a.x + (b.x - a.x) * u + nx * wv, a.y + (b.y - a.y) * u + ny * wv);
      }
      ctx.stroke();
      // The spin turns over slowly at the end of every period instead of jumping.
      const phase = t * 0.3 + hash(k, 12) * 5, turn = smooth(clamp((phase % 1 - .6) / .4, 0, 1));
      const spin = (Math.floor(phase) % 2 === 0 ? 1 : -1) * (1 - 2 * turn);
      for (const [p, s] of [[a, spin], [b, -spin]]) {
        for (let g = 3; g >= 1; g--) { ctx.fillStyle = hsl(hue, 55, 70, 0.08); ctx.beginPath(); ctx.arc(p.x, p.y, 2.5 + g * 3, 0, 6.2832); ctx.fill(); }
        ctx.fillStyle = 'rgba(255,255,255,0.9)'; ctx.beginPath(); ctx.arc(p.x, p.y, 3, 0, 6.2832); ctx.fill();
        const tip = { x: p.x, y: p.y - 14 * s }, d = 5 * s;
        ctx.strokeStyle = hsl(hue, 55, 70, 0.55); ctx.lineWidth = 1.5; ctx.beginPath();
        ctx.moveTo(p.x, p.y); ctx.lineTo(tip.x, tip.y); ctx.moveTo(tip.x, tip.y); ctx.lineTo(tip.x - 4, tip.y + d); ctx.moveTo(tip.x, tip.y); ctx.lineTo(tip.x + 4, tip.y + d); ctx.stroke();
      }
    }
    ctx.restore();
  }

  /** A probability cloud around the number of the thesis, like the orbital of an atom. Its shape changes with every thesis. */
  /**
   * A grain of the orbital cloud as a tiny picture. Hundreds of small filled circles in one frame made some phone
   * graphics chips draw streaks like lightning across the screen; pictures avoid that path drawing entirely.
   */
  grain(shade) {
    const k = Math.min(7, Math.floor(shade * 8));
    this.grains ??= [];
    if (!this.grains[k]) {
      const g = document.createElement('canvas'); g.width = g.height = 16;
      const c = g.getContext('2d');
      c.fillStyle = hsl(Math.round(200 + 60 * (k + .5) / 8), 50, 75, 1);
      c.beginPath(); c.arc(8, 8, 7.5, 0, 6.2832); c.fill();
      this.grains[k] = g;
    }
    return this.grains[k];
  }

  orbital(cx, cy, t) {
    const ctx = this.ctx, lobes = 2 + (this.index % 3);
    ctx.save(); ctx.globalCompositeOperation = 'lighter';
    for (let k = 0; k < 260; k++) {
      const theta = hash(k, 20 + this.index) * Math.PI * 2 + t * 0.25;
      const shape = Math.abs(Math.cos(lobes * 0.5 * (theta - t * 0.25) * 2));
      const rad = 26 + 36 * shape * Math.sqrt(hash(k, 40 + this.index));
      const shimmer = 0.5 + 0.5 * Math.sin(t * 3 + k);
      ctx.globalAlpha = 0.15 + 0.35 * shimmer;
      ctx.drawImage(this.grain(hash(k, 5)), cx + Math.cos(theta) * rad - 1.3, cy + Math.sin(theta) * 0.8 * rad - 1.3, 2.6, 2.6);
    }
    ctx.globalAlpha = 1;
    for (let g = 1; g <= 3; g++) { ctx.fillStyle = 'rgba(120,160,255,0.04)'; ctx.beginPath(); ctx.arc(cx, cy, 10 + g * 9, 0, 6.2832); ctx.fill(); }
    ctx.restore();
  }
}

/** "The proof cannot be described in our language. Only analogies help." That is why this view shows only shapes. */
export class ProofView {
  constructor(view) {
    this.view = view;
    this.root = document.getElementById('proofView');
    this.canvas = document.getElementById('proofCanvas');
    this.ctx = this.canvas.getContext('2d');
    this.open = false; this.openedAt = 0;
    this.root.addEventListener('pointerup', () => { if (this.open && performance.now() - this.openedAt > 250) this.close(); });
  }
  openView() {
    this.view.thesesView.close(); this.open = true; this.openedAt = performance.now();
    fadeIn(this.root); this.resize(); this.relabel();
  }
  close() { if (!this.open) return; this.open = false; fadeOut(this.root); }
  relabel() {
    document.getElementById('proofTitle').textContent = L('Der Beweis', 'The proof');
    document.getElementById('proofText').textContent = L('In dieser Realität gibt es keine vernünftigen Wörter dafür. Nur Analogien.', 'In this reality there are no proper words for it. Only analogies.');
    document.getElementById('proofHint').textContent = L('Klicken, um zurückzukehren', 'Click to return');
  }
  resize() {
    const dpr = Math.min(window.devicePixelRatio || 1, 2);
    this.w = window.innerWidth; this.h = window.innerHeight;
    this.canvas.width = this.w * dpr; this.canvas.height = this.h * dpr; this.dpr = dpr;
  }
  update() {
    if (!this.open) return;
    const ctx = this.ctx, w = this.w, h = this.h;
    ctx.setTransform(this.dpr, 0, 0, this.dpr, 0, 0);
    // A dark veil: the world and the panels show through faintly. On a phone the proof's words lie right over the buttons, so the veil is a little denser there.
    ctx.clearRect(0, 0, w, h); ctx.fillStyle = w < 600 ? 'rgba(2,2,8,0.96)' : 'rgba(2,2,8,0.92)'; ctx.fillRect(0, 0, w, h);
    // Fixed random numbers: the shapes stay in place, only their angles turn.
    let seed = 7; const nr = () => { seed = (Math.imul(seed, 1664525) + 1013904223) >>> 0; return seed / 4294967296; };
    const t = this.view.viewTime * 0.3;
    const sc = Math.min(1, w / 780, h / 560);
    ctx.save(); ctx.translate(w / 2, h / 2); ctx.scale(sc, sc);
    ctx.lineWidth = 2; ctx.lineCap = 'round';
    for (let z = 0; z < 5; z++) for (let s = 0; s < 9; s++) {
      const cx = -360 + s * 90, cy = -190 + z * 80;
      const hue = 30 + Math.floor(nr() * 40); const col = (a) => hsl(hue, 40, 75, a);
      const parts = 2 + Math.floor(nr() * 3);
      for (let k = 0; k < parts; k++) {
        const a = nr() * Math.PI * 2 + t * (Math.floor(nr() * 2) * 2 - 1), l = 12 + nr() * 20;
        const p0 = { x: cx + Math.cos(a) * l, y: cy + Math.sin(a) * l }, p1 = { x: cx + Math.cos(a + 2.2) * l * 0.7, y: cy + Math.sin(a + 2.2) * l * 0.7 };
        ctx.strokeStyle = col(0.85); ctx.beginPath(); ctx.moveTo(p0.x, p0.y); ctx.lineTo(p1.x, p1.y); ctx.stroke();
        if (Math.floor(nr() * 3) === 0) { ctx.lineWidth = 1; ctx.beginPath(); ctx.arc(p0.x, p0.y, 5, 0, 6.2832); ctx.stroke(); ctx.lineWidth = 2; }
      }
    }
    ctx.restore();
  }
}
