// The theses of the theory, shown one at a time over the whole screen. In the background a field of
// interfering waves, entangled pairs of particles and an orbital cloud around the number. Every letter
// first hovers in several places at once (superposition) and then collapses onto its place.
// Also here: "the proof", which shows no words, only shapes.
import { THESES } from './theses.js';
import { L, lang } from './lang.js';
import { smooth, clamp } from './gfx.js';
import { ThesisScenes } from './thesisscenes.js';

const DURATION = 16;
const hash = (a, b) => { let h = (Math.imul(a, 73856093) ^ Math.imul(b, 19349663)) >>> 0; h ^= h >>> 13; h = Math.imul(h, 0x5bd1e995) >>> 0; h ^= h >>> 15; return (h & 0xffff) / 65535; };
const FONT = '"Segoe UI", system-ui, -apple-system, "Helvetica Neue", Arial, "DejaVu Sans", sans-serif';
const hsl = (h, s, l, a) => `hsla(${h},${s}%,${l}%,${a})`;
const rgba = (r, g, b, a) => `rgba(${r},${g},${b},${a})`;

export class ThesesView {
  constructor(view) {
    this.view = view;
    this.root = document.getElementById('thesesView');
    this.canvas = document.getElementById('thesesCanvas');
    this.ctx = this.canvas.getContext('2d');
    this.open = false; this.index = 0; this.time = 0;
    this.letters = []; this.key = ''; this.lineCount = 0;
    this.scenes = new ThesisScenes(this.ctx);
    this.dots = document.getElementById('dots');
    this.progress = document.querySelector('#thesisProgress i');
    THESES.forEach((_, k) => { const d = document.createElement('i'); d.onclick = () => this.show(k); this.dots.appendChild(d); });
    document.getElementById('tBack').onclick = () => this.show(this.index - 1);
    document.getElementById('tNext').onclick = () => this.show(this.index + 1);
    document.getElementById('tClose').onclick = () => this.close();
    this.relabel();
  }
  relabel() {
    document.getElementById('tBack').textContent = L('‹ Zurück', '‹ Back');
    document.getElementById('tNext').textContent = L('Weiter ›', 'Next ›');
    document.getElementById('tClose').textContent = L('Schließen', 'Close');
  }
  toggle() { this.open ? this.close() : this.openView(); }
  openView() {
    this.open = true; this.view.closeProof(); this.view.setHelp(false);
    this.root.style.display = 'block'; document.body.classList.add('theses');
    this.show(0); this.resize();
  }
  close() { this.open = false; this.root.style.display = 'none'; document.body.classList.remove('theses'); }
  show(k) { this.index = (k + THESES.length) % THESES.length; this.time = 0; [...this.dots.children].forEach((d, i) => d.classList.toggle('on', i === this.index)); }
  resize() {
    const dpr = Math.min(window.devicePixelRatio || 1, 2);
    this.w = window.innerWidth; this.h = window.innerHeight;
    this.canvas.width = this.w * dpr; this.canvas.height = this.h * dpr; this.dpr = dpr;
    this.key = '';
  }

  layOut(width, middle, top, size) {
    const t = THESES[this.index];
    const key = `${this.index}|${lang.english}|${width}|${size}|${this.w}`;
    if (key === this.key) return;
    this.key = key; this.letters = [];
    const ctx = this.ctx; ctx.font = `${size}px ${FONT}`;
    const words = (lang.english ? t.en : t.de).split(' ');
    const lines = []; let line = '';
    for (const w of words) {
      const probe = line ? line + ' ' + w : w;
      if (line && ctx.measureText(probe).width > width) { lines.push(line); line = w; } else line = probe;
    }
    if (line) lines.push(line);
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
    this.time += dt;
    if (this.time >= DURATION) this.show(this.index + 1);
    this.progress.style.width = `${clamp(this.time / DURATION, 0, 1) * 100}%`;
    this.draw();
  }

  draw() {
    const ctx = this.ctx, w = this.w, h = this.h, t = this.view.viewTime, th = this.time;
    ctx.setTransform(this.dpr, 0, 0, this.dpr, 0, 0);
    ctx.clearRect(0, 0, w, h);
    ctx.fillStyle = 'rgba(3,4,14,0.95)'; ctx.fillRect(0, 0, w, h);
    const compact = w < 700;
    const size = compact ? Math.max(15, Math.min(24, w / 18)) : Math.max(22, Math.min(30, w / 50));
    // The text sits a little above the middle; below it the picture for this thesis.
    const middle = { x: w / 2, y: h * (compact ? 0.45 : 0.41) };
    this.interference(w, h, t, middle);
    this.entangled(w, h, t);
    this.orbital(w / 2, compact ? 100 : 118, t);
    ctx.textBaseline = 'top'; ctx.textAlign = 'center';
    ctx.font = `22px ${FONT}`; ctx.fillStyle = '#ffe6c8'; ctx.fillText(L('Die Thesen', 'The theses'), w / 2, compact ? 20 : 30);
    ctx.font = `34px ${FONT}`; ctx.fillStyle = '#fff5e6'; ctx.fillText(`${this.index + 1}`, w / 2, (compact ? 100 : 118) - 21);
    ctx.font = `14px ${FONT}`; ctx.fillStyle = '#96aadc';
    ctx.fillText(L(`These ${this.index + 1} von ${THESES.length}`, `Thesis ${this.index + 1} of ${THESES.length}`), w / 2, compact ? 150 : 168);

    // The text: every letter appears first as a blur of several possible places and then collapses.
    const width = Math.min(1040, w - (compact ? 40 : 220));
    this.layOut(width, middle.x, middle.y, size);
    ctx.textAlign = 'left'; ctx.font = `${size}px ${FONT}`;
    const leave = clamp((th - (DURATION - 0.9)) / 0.9, 0, 1);   // at the end the letters drift apart again
    const sweep = ((th % 6) / 6) * (width + 600) - 300 + (middle.x - width / 2);   // a band of light passing over the settled text
    this.letters.forEach(({ ch, x, y }, g) => {
      const start = 0.3 + g * 0.012;
      const shown = clamp((th - start + 0.5) / 0.5, 0, 1);
      if (shown <= 0) return;
      const u = smooth(clamp((th - start) / 0.9, 0, 1));
      const sx = (hash(g, 1) - 0.5) * 90, sy = (hash(g, 2) - 0.5) * 90, s2x = (hash(g, 3) - 0.5) * 70, s2y = (hash(g, 4) - 0.5) * 70;
      const spread = 1 - u + leave * 1.4;
      const wx = Math.sin(t * 5 + g) * 6 * (1 - u), wy = Math.cos(t * 4.3 + g * 1.7) * 6 * (1 - u);
      // Superposition: two faint ghosts at other possible places.
      const ghosts = 0.3 * shown * (1 - u) + 0.25 * leave;
      if (ghosts > 0.01) {
        ctx.fillStyle = rgba(120, 200, 255, ghosts); ctx.fillText(ch, x + s2x * spread, y + s2y * spread);
        ctx.fillStyle = rgba(200, 140, 255, ghosts * 0.8); ctx.fillText(ch, x - sx * 0.6 * spread, y - sy * 0.6 * spread);
      }
      const glint = Math.max(0, 1 - Math.abs(x - sweep) / 120) * u * (1 - leave);
      const c = [240 + (170 - 240) * glint, 236 + (235 - 236) * glint, 228 + (255 - 228) * glint].map(Math.round);
      ctx.fillStyle = rgba(c[0], c[1], c[2], (0.25 + 0.75 * u) * shown * (1 - leave));
      ctx.fillText(ch, x + sx * spread + wx, y + sy * spread + wy);
    });
    // The picture for this thesis, between the text and the navigation.
    const by = h - 78, stageTop = middle.y + (this.lineCount * size * 1.5) / 2 + 18, stageWidth = Math.min(780, w - (compact ? 20 : 80));
    const sceneAlpha = smooth(clamp((th - 1.2) / 1.2, 0, 1)) * (1 - leave);
    this.scenes.draw(this.index, { x: w / 2 - stageWidth / 2, y: stageTop, w: stageWidth, h: Math.min(260, by - 18 - stageTop) }, th, sceneAlpha);
  }

  /** Two wave sources drift slowly; where their waves meet, bright and dark bands appear (like behind a double slit). */
  interference(w, h, t, middle) {
    const ctx = this.ctx;
    const s1 = { x: w * 0.28 + Math.sin(t * 0.13) * w * 0.08, y: h * 0.5 + Math.cos(t * 0.11) * h * 0.22 };
    const s2 = { x: w * 0.72 + Math.cos(t * 0.09) * w * 0.08, y: h * 0.5 + Math.sin(t * 0.15) * h * 0.22 };
    const spacing = Math.max(22, Math.sqrt((w * h) / 2600)), k = 0.05, omega = 1.7;
    for (let y = spacing / 2; y < h; y += spacing)
      for (let x = spacing / 2; x < w; x += spacing) {
        const a = Math.cos(Math.hypot(x - s1.x, y - s1.y) * k - t * omega) + Math.cos(Math.hypot(x - s2.x, y - s2.y) * k - t * omega);
        const intensity = (a * a) / 4;
        // Calmer behind the text so it stays readable.
        const dx = (x - middle.x) / (w * 0.42), dy = (y - middle.y) / (h * 0.2);
        const calm = 0.3 + 0.7 * clamp(Math.hypot(dx, dy) - 0.6, 0, 1);
        const hue = 205 + 45 * Math.sin(x * 0.004 + y * 0.003 + t * 0.1);
        ctx.fillStyle = hsl(Math.round(hue), 60, 75, ((0.05 + 0.4 * intensity) * calm).toFixed(3));
        ctx.beginPath(); ctx.arc(x, y, 0.7 + 1.8 * intensity, 0, 6.2832); ctx.fill();
      }
  }

  /** Entangled pairs: two particles circle each other, joined by a flickering wave. Their spins always flip together. */
  entangled(w, h, t) {
    const ctx = this.ctx;
    ctx.save(); ctx.globalCompositeOperation = 'lighter';
    for (let k = 0; k < 6; k++) {
      const cx = w * (0.08 + 0.84 * hash(k, 7)) + Math.sin(t * 0.07 + k) * 40, cy = h * (0.15 + 0.7 * hash(k, 8)) + Math.cos(t * 0.05 + k * 2) * 30;
      const radius = 30 + 30 * hash(k, 9), angle = t * (0.4 + 0.3 * hash(k, 10)) * (k % 2 === 0 ? 1 : -1) + k;
      const ox = Math.cos(angle) * radius, oy = Math.sin(angle) * 0.55 * radius;
      const a = { x: cx + ox, y: cy + oy }, b = { x: cx - ox, y: cy - oy };
      const hue = Math.round(185 + 70 * hash(k, 11));
      // The connecting wave.
      let nx = -(b.y - a.y), ny = b.x - a.x; const nl = Math.hypot(nx, ny) || 1; nx /= nl; ny /= nl;
      const flicker = 0.5 + 0.5 * Math.sin(t * 9 + k * 3);
      ctx.strokeStyle = hsl(hue, 55, 70, 0.12 + 0.18 * flicker); ctx.lineWidth = 1.2; ctx.beginPath(); ctx.moveTo(a.x, a.y);
      for (let s = 1; s <= 24; s++) {
        const u = s / 24, wv = Math.sin(u * Math.PI * 4 - t * 6) * 5 * Math.sin(u * Math.PI);
        ctx.lineTo(a.x + (b.x - a.x) * u + nx * wv, a.y + (b.y - a.y) * u + ny * wv);
      }
      ctx.stroke();
      const up = Math.floor(t * 0.6 + hash(k, 12) * 5) % 2 === 0;
      for (const [p, spinUp] of [[a, up], [b, !up]]) {
        for (let g = 3; g >= 1; g--) { ctx.fillStyle = hsl(hue, 55, 70, 0.08); ctx.beginPath(); ctx.arc(p.x, p.y, 2.5 + g * 3, 0, 6.2832); ctx.fill(); }
        ctx.fillStyle = 'rgba(255,255,255,0.9)'; ctx.beginPath(); ctx.arc(p.x, p.y, 3, 0, 6.2832); ctx.fill();
        const tip = { x: p.x, y: p.y + (spinUp ? -14 : 14) }, d = spinUp ? 5 : -5;
        ctx.strokeStyle = hsl(hue, 55, 70, 0.7); ctx.lineWidth = 1.5; ctx.beginPath();
        ctx.moveTo(p.x, p.y); ctx.lineTo(tip.x, tip.y); ctx.moveTo(tip.x, tip.y); ctx.lineTo(tip.x - 4, tip.y + d); ctx.moveTo(tip.x, tip.y); ctx.lineTo(tip.x + 4, tip.y + d); ctx.stroke();
      }
    }
    ctx.restore();
  }

  /** A probability cloud around the number of the thesis, like the orbital of an atom. Its shape changes with every thesis. */
  orbital(cx, cy, t) {
    const ctx = this.ctx, lobes = 2 + (this.index % 3);
    ctx.save(); ctx.globalCompositeOperation = 'lighter';
    for (let k = 0; k < 260; k++) {
      const theta = hash(k, 20 + this.index) * Math.PI * 2 + t * 0.25;
      const shape = Math.abs(Math.cos(lobes * 0.5 * (theta - t * 0.25) * 2));
      const rad = 18 + 46 * shape * Math.sqrt(hash(k, 40 + this.index));
      const shimmer = 0.5 + 0.5 * Math.sin(t * 3 + k);
      ctx.fillStyle = hsl(Math.round(200 + 60 * hash(k, 5)), 50, 75, (0.15 + 0.35 * shimmer).toFixed(2));
      ctx.beginPath(); ctx.arc(cx + Math.cos(theta) * rad, cy + Math.sin(theta) * 0.8 * rad, 1.3, 0, 6.2832); ctx.fill();
    }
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
    this.root.style.display = 'block'; this.resize(); this.relabel();
  }
  close() { this.open = false; this.root.style.display = 'none'; }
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
    ctx.clearRect(0, 0, w, h); ctx.fillStyle = 'rgba(2,2,8,0.95)'; ctx.fillRect(0, 0, w, h);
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
