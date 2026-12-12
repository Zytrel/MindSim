// The flat layer over the 3D view: names above the realities, the blue screen of an aborted reality,
// rising "z" of sleeping ones, and the bluish glow at the edge of the screen that slowly undulates ("Wabern").
import { THREE, clamp, smooth } from './gfx.js';
import { L, str } from './lang.js';
import { State } from './model.js';
import { say, stateWord, pathColor } from './ui.js';

const FONT = '"Segoe UI", system-ui, -apple-system, "Helvetica Neue", Arial, "DejaVu Sans", sans-serif';
const R = 1.5, ROWS = 128, COL = 4;
const hash = (a, b) => { let h = (Math.imul(a, 73856093) ^ Math.imul(b, 19349663)) >>> 0; h ^= h >>> 13; h = Math.imul(h, 0x5bd1e995) >>> 0; h ^= h >>> 15; return (h & 0xffff) / 65535; };
const rgb = ([r, g, b], a = 1) => `rgba(${r},${g},${b},${a})`;

function hsvToRgb(h, s, v) {
  h = ((h % 360) + 360) % 360;
  const c = v * s, x = c * (1 - Math.abs(((h / 60) % 2) - 1)), m = v - c;
  const [r, g, b] = h < 60 ? [c, x, 0] : h < 120 ? [x, c, 0] : h < 180 ? [0, c, x] : h < 240 ? [0, x, c] : h < 300 ? [x, 0, c] : [c, 0, x];
  return [(r + m) * 255, (g + m) * 255, (b + m) * 255];
}

export class Overlay {
  constructor(view) {
    this.view = view;
    this.fx = document.getElementById('fx'); this.ctx = this.fx.getContext('2d');
    this.glow = document.getElementById('glow'); this.gctx = this.glow.getContext('2d');
    this.strips = [0, 1, 2, 3].map(() => { const c = document.createElement('canvas'); return { c, g: c.getContext('2d'), img: null }; });
    this.frame = 0; this.v3 = new THREE.Vector3();
  }

  resize() {
    const dpr = Math.min(devicePixelRatio || 1, 2);
    this.w = innerWidth; this.h = innerHeight; this.dpr = dpr;
    this.fx.width = this.w * dpr; this.fx.height = this.h * dpr;
    this.glow.width = this.w; this.glow.height = this.h;   // the glow is soft, one pixel per point is enough
    this.strips.forEach((s, edge) => { s.c.width = Math.ceil((edge % 2 === 0 ? this.w : this.h) / COL); s.c.height = ROWS; s.img = s.g.createImageData(s.c.width, ROWS); });
  }

  /** Screen position of a point in the scene, or null if it lies behind the camera. */
  project(p) {
    const cam = this.view.scene.camera;
    this.v3.copy(p).project(cam);
    if (this.v3.z > 1 || this.v3.z < -1) return null;
    return { x: (this.v3.x * 0.5 + 0.5) * this.w, y: (-this.v3.y * 0.5 + 0.5) * this.h };
  }

  draw(dt) {
    this.frame++;
    const v = this.view, ctx = this.ctx;
    ctx.setTransform(this.dpr, 0, 0, this.dpr, 0, 0);
    ctx.clearRect(0, 0, this.w, this.h);
    this.edgeGlow();
    if (!v.introDone || v.theses || v.proof) return;
    this.labels();
  }

  text(s, x, y, size, color) { const c = this.ctx; c.font = `${size}px ${FONT}`; c.fillStyle = color; c.textBaseline = 'top'; c.fillText(s, x, y); }

  labels() {
    const v = this.view, ctx = this.ctx, cam = v.scene.camera, fwd = new THREE.Vector3().subVectors(v.camTarget, cam.position);
    const inFront = (p) => new THREE.Vector3().subVectors(p, cam.position).dot(fwd) >= 0;
    const right = new THREE.Vector3().setFromMatrixColumn(cam.matrixWorld, 0).normalize();
    ctx.textAlign = 'left';
    for (const b of v.bubbles.values()) if (b.bluescreen) this.bluescreen(b, right, inFront);
    // Small "z" rise quietly above a sleeping reality, sway and fade.
    for (const a of v.sleepMarks) {
      if (a.sender.returning || !inFront(a.sender.position)) continue;
      const r = R * a.sender.size;
      const p = a.sender.position.clone().addScaledVector(right, r * 0.8 + a.t * 1.6 + Math.sin(a.t * 6 + a.offset[0] * 5) * 0.2)
        .add(new THREE.Vector3(a.offset[0] * 0.3, r * 0.35 + a.t * 1.5 + a.offset[1] * 0.3, a.offset[2] * 0.3));
      const s = this.project(p); if (!s) continue;
      this.text('z', s.x, s.y, 14 + a.t * 12, `rgba(170,190,255,${(Math.sin(a.t * Math.PI) * a.sender.sleep).toFixed(3)})`);
    }
    const sp = this.project(new THREE.Vector3(0, 3.2, 0).add(v.wobble[0]));
    if (sp && v.mindScale > 0.5) {
      const name = L('Der Geist', 'The Mind'); ctx.font = `18px ${FONT}`;
      this.text(name, sp.x - ctx.measureText(name).width / 2, sp.y - 10, 18, 'rgba(255,230,200,0.9)');
    }
    const compact = this.w < 700;
    for (const b of v.bubbles.values()) {
      const i = b.reality;
      if (b.returning || !inFront(b.position)) continue;
      const s = this.project(b.position.clone().add(new THREE.Vector3(0, R + 0.5, 0))); if (!s) continue;
      const extra = i.state !== State.Awake || i.nightMode > 0 ? `  · ${stateWord(i)}` : '';
      this.text(str(i.name) + extra, s.x - 40, s.y - 34, compact ? 13 : 16, i.isThis ? '#8cd2ff' : 'rgba(220,220,235,0.86)');
      const phase = i.hasPhases ? ` · ${str(i.phaseName)}` : '';
      this.text(`${L('Zyklus', 'Cycle')} ${i.subjectiveTime}/${i.physics.lifespan}${phase}`, s.x - 40, s.y - 18, compact ? 11 : 13, 'rgba(160,165,190,0.8)');
      if (i.hasPhases && (b === v.selected || v.hoverFromList === i || v.hoverScene === i)) {
        const c = pathColor(i.course.kind);
        this.text(str(i.stage), s.x - 40, s.y - 3, 13, rgb(c, 0.75));
      }
    }
  }

  /** The blue screen above an aborted reality: a blue image with ":(" and interference stripes. At the end it contracts to a line and a dot. */
  bluescreen(b, right, inFront) {
    if (!inFront(b.position)) return;
    const ctx = this.ctx, mid = this.project(b.position), edge = this.project(b.position.clone().addScaledVector(right, R));
    if (!mid || !edge) return;
    const r = Math.hypot(mid.x - edge.x, mid.y - edge.y), t = b.returnT;
    const open = smooth(clamp(t / 0.1, 0, 1));   // image switches on
    const height = t < 0.75 ? 1 : Math.max(0.012, 1 - smooth((t - 0.75) / 0.15));   // to the line
    const width = t < 0.9 ? 1 : Math.max(0, 1 - smooth((t - 0.9) / 0.1));   // to the dot
    const w = 2.1 * r * open * width, h = 1.4 * r * open * height;
    if (w < 1 || h < 0.5) return;
    const x = mid.x - w / 2, y = mid.y - h / 2;
    ctx.fillStyle = 'rgba(0,90,200,0.92)'; ctx.fillRect(x, y, w, h);
    // Interference stripes running across the image.
    const seed = Math.floor(this.view.viewTime * 12);
    for (let k = 0; k < 4; k++) {
      const sy = y + hash(seed, k * 3 + 1) * h, sh = 1 + hash(seed, k * 3 + 2) * 3, off = (hash(seed, k * 3 + 3) - 0.5) * w * 0.15;
      ctx.fillStyle = 'rgba(120,170,255,0.27)'; ctx.fillRect(x + off, sy, w, Math.min(sh, y + h - sy));
    }
    if (height > 0.6 && width > 0.99 && r > 14) {
      const large = clamp(r * 0.55, 12, 40), small = clamp(r * 0.16, 9, 13);
      this.text(':(', x + w * 0.1, y + h * 0.1, large, '#fff');
      this.text(L('Realität angehalten', 'Reality halted'), x + w * 0.1, y + h * 0.1 + large * 1.2, small, 'rgb(225,235,255)');
      this.text(L('kein Ergebnis', 'no result'), x + w * 0.1, y + h * 0.1 + large * 1.2 + small * 1.4, small, 'rgb(190,210,255)');
    }
    if (width < 1) { ctx.fillStyle = `rgba(220,235,255,${width})`; ctx.beginPath(); ctx.arc(mid.x, mid.y, 2.5 * (1 - width) + 1, 0, 6.2832); ctx.fill(); }
  }

  /** Several waves of different length run around the whole edge, so the glow swells and ebbs in places, shifts between deep blue, violet and turquoise. */
  edgeGlow() {
    const v = this.view, g = this.gctx, w = this.w, h = this.h, t = v.viewTime;
    g.setTransform(1, 0, 0, 1, 0, 0); g.clearRect(0, 0, w, h);
    // Fades in with the mind, so the supernova begins in complete darkness.
    const presence = clamp((v.introTime - v.IGNITE_AT) / 3, 0, 1);
    if (presence <= 0) return;
    const depth = 34 * Math.max(1, v.ui) , perimeter = 2 * (w + h);
    g.globalCompositeOperation = 'lighter';
    const T = [[1, 0, 0, 1, 0, 0], [0, 1, -1, 0, w, 0], [1, 0, 0, -1, 0, h], [0, 1, 1, 0, 0, 0]];
    for (let edge = 0; edge < 4; edge++) {
      const s = this.strips[edge], n = s.c.width, length = edge % 2 === 0 ? w : h, data = s.img.data;
      data.fill(0);
      for (let c = 0; c < n; c++) {
        const pos = Math.min(length, c * COL);
        const along = (edge === 0 ? pos : edge === 1 ? w + pos : edge === 2 ? w + h + (w - pos) : 2 * w + h + (h - pos)) / perimeter * Math.PI * 2;
        const wave = 0.5 + 0.22 * Math.sin(along * 3 + t * 0.35) + 0.16 * Math.sin(along * 7 - t * 0.6) + 0.08 * Math.sin(along * 17 + t * 1.1) + 0.06 * Math.sin(along * 2 - t * 0.17);
        const hue = 226 + 20 * Math.sin(along * 2 + t * 0.12) - 12 * Math.sin(along * 5 - t * 0.21);
        const [r, gg, b] = hsvToRgb(hue, 0.78, 1);
        const d = depth * (0.5 + 1.5 * wave), d1 = d * 1.8, d2 = d * 0.55;   // a wide, soft veil and a narrow, brighter seam
        const a1 = (0.05 + 0.12 * wave) * presence, a2 = (0.06 + 0.2 * wave * wave) * presence;
        for (let y = 0; y < ROWS; y++) {
          const a = a1 * Math.max(0, 1 - y / d1) + a2 * Math.max(0, 1 - y / d2);
          if (a <= 0.001) { if (y > d1) break; continue; }
          const k = (y * n + c) * 4; data[k] = r; data[k + 1] = gg; data[k + 2] = b; data[k + 3] = Math.min(255, a * 255 * 1.6);
        }
      }
      s.g.putImageData(s.img, 0, 0);
      g.setTransform(...T[edge]);
      g.imageSmoothingEnabled = true;
      g.drawImage(s.c, 0, 0, n, ROWS, 0, 0, length, ROWS);
    }
    // Fine dust drifting through the glow and twinkling.
    g.setTransform(1, 0, 0, 1, 0, 0);
    for (let k = 0; k < 70; k++) {
      const u = (((hash(k, 91) + t * 0.004 * (1 + hash(k, 92))) % 1) * perimeter);
      const inset = (0.2 + 1.3 * hash(k, 93)) * depth * (1 + 0.3 * Math.sin(t * 0.5 + k));
      let x, y;
      if (u < w) { x = u; y = inset; } else if (u < w + h) { x = w - inset; y = u - w; }
      else if (u < 2 * w + h) { x = w - (u - w - h); y = h - inset; } else { x = inset; y = h - (u - 2 * w - h); }
      const tw = Math.max(0, Math.sin(t * (0.8 + hash(k, 94)) + k * 2.3));
      g.fillStyle = `rgba(190,215,255,${(0.5 * tw * presence).toFixed(3)})`;
      g.beginPath(); g.arc(x, y, 0.8 + 1.2 * tw, 0, 6.2832); g.fill();
    }
    g.globalCompositeOperation = 'source-over';
  }
}
