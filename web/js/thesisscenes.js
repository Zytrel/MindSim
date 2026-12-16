// A small animated picture below every thesis, showing what the thesis says. A copy of Gui/ThesisScenes.cs of
// the desktop version, drawn on a 2D canvas. Every picture runs in a loop and is drawn from simple shapes and light.
import { L, lang, GLYPHS } from './lang.js';
import { clamp, smooth, hsv } from './gfx.js';
import { mindsetColor, pathColor } from './ui.js';
import { thash as hash } from './details.js';

const TAU = Math.PI * 2;
const FONT = '"Segoe UI", system-ui, -apple-system, "Helvetica Neue", Arial, "DejaVu Sans", sans-serif';
const BLUE = [140, 210, 255], GOLD = [255, 225, 190], IVORY = [235, 235, 245], GRAY = [170, 175, 200], WHITE = [255, 255, 255], BLUESCREEN = [0, 90, 200];
const rgba = (c, a) => `rgba(${Math.round(c[0])},${Math.round(c[1])},${Math.round(c[2])},${clamp(a, 0, 1).toFixed(3)})`;
const hsvc = (h, s, v) => hsv(((h % 360) + 360) % 360, s, v).map((x) => x * 255);
const mixc = (a, b, t) => [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t];
const bright = (c, f) => c.map((x) => Math.min(255, x * f));
const lerp2 = (a, b, t) => ({ x: a.x + (b.x - a.x) * t, y: a.y + (b.y - a.y) * t });
const add = (a, x, y) => ({ x: a.x + x, y: a.y + y });

export class ThesisScenes {
  constructor(ctx) { this.c = ctx; }

  // ---------------------------------------------------------------- drawing helpers

  glow(p, r, color, a) {
    if (a <= 0.003 || r <= 0) return;
    const c = this.c;
    c.save(); c.globalCompositeOperation = 'lighter';
    for (const [rr, aa] of [[r, a * 0.5], [r * 0.45, a * 0.5]]) {
      const g = c.createRadialGradient(p.x, p.y, 0, p.x, p.y, rr);
      g.addColorStop(0, rgba(color, aa)); g.addColorStop(1, rgba(color, 0));
      c.fillStyle = g; c.beginPath(); c.arc(p.x, p.y, rr, 0, TAU); c.fill();
    }
    c.restore();
  }
  dot(p, r, color, a) { if (a <= 0.003 || r <= 0) return; const c = this.c; c.fillStyle = rgba(color, a); c.beginPath(); c.arc(p.x, p.y, r, 0, TAU); c.fill(); }
  ring(p, r, width, color, a) { this.arc(p, r, width, -90, 270, color, a); }
  /** An arc in degrees, 0 = right, clockwise (like raylib's DrawRing). */
  arc(p, r, width, from, to, color, a) {
    if (a <= 0.003 || r <= 0.5 || to <= from) return;
    const c = this.c; c.strokeStyle = rgba(color, a); c.lineWidth = width;
    c.beginPath(); c.arc(p.x, p.y, r, (from * Math.PI) / 180, (to * Math.PI) / 180); c.stroke();
  }
  line(a, b, width, color, al) { if (al <= 0.003) return; const c = this.c; c.strokeStyle = rgba(color, al); c.lineWidth = width; c.beginPath(); c.moveTo(a.x, a.y); c.lineTo(b.x, b.y); c.stroke(); }
  text(s, x, y, size, color, a) { if (a <= 0.003) return; const c = this.c; c.font = `${size}px ${FONT}`; c.textBaseline = 'top'; c.textAlign = 'left'; c.fillStyle = rgba(color, a); c.fillText(s, x, y); }
  width(s, size) { this.c.font = `${size}px ${FONT}`; return this.c.measureText(s).width; }

  /** A reality as a bubble: a pale shell, a rim and a few particles moving inside. */
  bubble(p, r, hue, a, t, seed, light = 1) {
    if (a <= 0.003 || r < 1) return;
    this.dot(p, r, hsvc(hue, 0.5, 0.6 * light), 0.16 * a);
    this.ring(p, r, 1.4, hsvc(hue, 0.35, light), 0.65 * a);
    for (let k = 0; k < 7; k++) {
      const ang = hash(seed, k) * TAU + t * (0.6 + hash(seed, k + 9)) * (k % 2 === 0 ? 1 : -1), d = r * (0.2 + 0.55 * hash(seed, k + 20));
      this.dot(add(p, Math.cos(ang) * d, Math.sin(ang) * d), Math.max(1.2, r * 0.07), hsvc(hue, 0.7, light), 0.9 * a);
    }
  }

  /** The Mind: a warm, bright ball of light. */
  mind(p, r, a, pulse = 0) {
    this.glow(p, r * (2.6 + pulse), [255, 200, 140], 0.35 * a);
    this.dot(p, r * (1 + 0.15 * pulse), [255, 245, 225], a);
  }

  // ---------------------------------------------------------------- the pictures

  /** Draws the picture for thesis k into the stage {x, y, w, h} (CSS pixels). */
  draw(k, stage, time, a) {
    if (a <= 0.003 || stage.h < 50) return;
    const c = this.c, ctr = { x: stage.x + stage.w / 2, y: stage.y + stage.h / 2 }, u = stage.h / 2, t = time;
    c.save(); c.beginPath(); c.rect(stage.x, stage.y, stage.w, stage.h); c.clip();
    const scenes = [this.simulation, this.parallel, this.quantum, this.clocks, this.laws, this.sleep, this.result, this.bluescreen, this.lightBalls, this.mindset, this.proof, this.more];
    scenes[Math.min(k, scenes.length - 1)].call(this, ctr, u, t, a, stage);
    c.restore();
  }

  /** 1: We start inside one reality, then the view pulls back: it is one of many, all computed by the Mind. */
  simulation(c, u, t, a) {
    const zoom = 1 + 5 * (1 - smooth(clamp((t - 1.2) / 5, 0, 1)));
    const mine = add(c, u * 1.15, -u * 0.25);
    const map = (p) => ({ x: c.x + (p.x - c.x - ((mine.x - c.x) * (zoom - 1) / zoom) * 1.2) * zoom, y: c.y + (p.y - c.y - ((mine.y - c.y) * (zoom - 1) / zoom) * 1.2) * zoom });
    const reveal = smooth(clamp((t - 2.5) / 3, 0, 1));
    for (let k = 0; k < 7; k++) {
      const ang = (k * TAU) / 7 + t * 0.05 + 0.4, p = add(c, Math.cos(ang) * u * 1.9, Math.sin(ang) * u * 0.62);
      this.line(map(c), map(p), 1, hsvc(30 + k * 47, 0.4, 1), 0.18 * a * reveal);
      this.bubble(map(p), u * 0.17 * zoom, 30 + k * 47, a * reveal, t, k + 3);
    }
    this.line(map(c), map(mine), 1.2, BLUE, 0.4 * a);
    this.mind(map(c), u * 0.32 * zoom, a * reveal, 0.15 * Math.sin(t * 1.3));
    this.bubble(map(mine), u * 0.2 * zoom, 205, a, t, 1);
    this.ring(map(mine), u * 0.27 * zoom, 1.2, BLUE, 0.7 * a);
  }

  /** 2: Realities without end: rows of bubbles coming out of the depth, more and more of them. */
  parallel(c, u, t, a, stage) {
    for (let layer = 5; layer >= 0; layer--) {
      const z = layer - ((t * 0.35) % 1);   // drifts towards the viewer
      if (z < -0.2) continue;
      // Each row keeps its own number while it drifts forward, so the loop has no seam.
      const row = layer + Math.floor(t * 0.35), scale = 1 / (1 + z * 0.9);
      const fade = clamp(1.1 - z * 0.2, 0, 1) * clamp((z + 0.2) * 3, 0, 1) * clamp(5 - z, 0, 1);
      const r = u * 0.26 * scale, spacing = r * 3.4, count = Math.floor(stage.w / spacing) + 2;
      const y = c.y - u * 0.55 + u * 1.45 * scale;
      for (let k = -Math.trunc(count / 2); k <= Math.trunc(count / 2); k++) {
        const id = row * 31 + k;
        this.bubble({ x: c.x + k * spacing + (row % 2) * spacing / 2, y }, r, hash(id, 5) * 360, a * fade, t, id);
      }
    }
    this.glow(add(c, 0, -u * 0.55), u * 0.7, [170, 190, 255], 0.25 * a);
  }

  /** 3: Two realities far apart. A wave travels between them, and when it arrives, a thought circles in the other one. */
  quantum(c, u, t, a) {
    const left = add(c, -u * 1.9, 0), right = add(c, u * 1.9, 0), cycle = t % 4.8, toRight = Math.floor(t / 4.8) % 2 === 0;
    const from = toRight ? left : right, to = toRight ? right : left;
    const travel = clamp((cycle - 0.4) / 2.2, 0, 1), turquoise = [80, 240, 255];
    let old = from;
    for (let s = 1; s <= 60; s++) {
      const v = s / 60, p = lerp2(from, to, v);
      p.y += Math.sin(v * 26 - t * 8) * 6 * Math.sin(v * Math.PI) - Math.sin(v * Math.PI) * u * 0.35;
      const b = Math.max(0, 1 - Math.abs(v - travel) * 5) * (travel > 0 && travel < 1 ? 1 : 0);
      this.line(old, p, 1.4, turquoise, (0.12 + 0.8 * b) * a); old = p;
    }
    const arrived = clamp((cycle - 2.6) / 2, 0, 1);
    this.bubble(left, u * 0.42, 200, a, t, 11);
    this.bubble(right, u * 0.42, 320, a, t, 12);
    if (arrived > 0 && arrived < 1) {
      this.glow(to, u * 0.6 * (1 + arrived * 0.4), turquoise, 0.4 * (1 - arrived) * a);
      for (let k = 0; k < 6; k++) {
        const ang = t * 2.4 - k * 0.16;
        this.dot(add(to, Math.cos(ang) * u * 0.58, Math.sin(ang) * 0.5 * u * 0.58), k === 0 ? 3 : 2.2 * (1 - k / 7), [130, 220, 240], a * Math.min(1, (1 - arrived) * 3) * (k === 0 ? 1 : 0.6));
      }
    }
    // Entangled spins: always opposite, flipping together.
    const up = Math.floor(t * 0.8) % 2 === 0;
    for (const [p, spin] of [[left, up], [right, !up]]) {
      const tip = add(p, 0, (spin ? -1 : 1) * u * 0.25), d = spin ? 5 : -5;
      this.line(p, tip, 1.5, turquoise, 0.8 * a); this.line(tip, add(tip, -4, d), 1.5, turquoise, 0.8 * a); this.line(tip, add(tip, 4, d), 1.5, turquoise, 0.8 * a);
    }
  }

  /** 4: There is no shared clock. Every reality has its own, each running at its own, changing pace. One sleeps. */
  clocks(c, u, t, a) {
    const speeds = [0.35, 1.4, 0.8, 0, 2.3], r = u * 0.42, gap = Math.min(u * 1.25, r * 3);
    speeds.forEach((sp, k) => {
      const p = add(c, (k - 2) * gap, 0), hue = 30 + k * 70;
      // Each clock runs in its own rhythm, sometimes faster, sometimes slower.
      const time = sp * (t + 0.6 * Math.sin(t * (0.7 + k * 0.3) + k));
      this.dot(p, r, hsvc(hue, 0.4, 0.4), 0.25 * a);
      this.ring(p, r, 1.6, hsvc(hue, 0.35, 1), 0.7 * a);
      for (let m = 0; m < 12; m++) {
        const an = (m * TAU) / 12, dx = Math.cos(an), dy = Math.sin(an);
        this.line(add(p, dx * r * 0.82, dy * r * 0.82), add(p, dx * r * 0.95, dy * r * 0.95), 1, hsvc(hue, 0.3, 1), 0.5 * a);
      }
      const hand = time * 1.6 - Math.PI / 2 + k, small = time * 0.13 - Math.PI / 2 + k * 2;
      this.line(p, add(p, Math.cos(hand) * r * 0.78, Math.sin(hand) * r * 0.78), 2, WHITE, 0.9 * a);
      this.line(p, add(p, Math.cos(small) * r * 0.5, Math.sin(small) * r * 0.5), 2.5, hsvc(hue, 0.4, 1), 0.9 * a);
      this.dot(p, 2.5, WHITE, a);
      if (sp === 0)
        for (let z = 0; z < 2; z++) {
          const rise = (t * 0.5 + z * 0.5) % 1;
          this.text('z', p.x + r * 0.7 + rise * 14, p.y - r * 0.6 - rise * 26, 12 + rise * 8, [170, 190, 255], Math.sin(rise * Math.PI) * a);
        }
    });
  }

  /** 5: Three realities with different laws: light, heavy, ours. Ours stays fixed, the others could be anything. */
  laws(c, u, t, a) {
    const r = u * 0.72, gap = Math.min(u * 2.1, r * 2.9);
    for (let b = 0; b < 3; b++) {
      const p = add(c, (b - 1) * gap, -u * 0.08), ours = b === 1, hue = ours ? 205 : b === 0 ? 120 : 15;
      // Gravity: ours fixed at 9.81, the others change their parameters now and then.
      const epoch = Math.floor(t / 2.2);
      const g = ours ? 9.81 : b === 0 ? 0.5 + 4 * hash(epoch, 70) : 15 + 12 * hash(epoch, 71);
      this.dot(p, r, hsvc(hue, 0.5, 0.6), 0.15 * a);
      this.ring(p, r, ours ? 2 : 1.4, hsvc(hue, 0.35, 1), (ours ? 0.85 : 0.55) * a);
      for (let k = 0; k < 9; k++) {
        // Bouncing particles: high and slow when gravity is weak, low and fast when it is strong.
        const height = (r * 1.2) / Math.sqrt(g * 0.4 + 0.4), omega = Math.sqrt(g) * 0.9;
        const x = (hash(k, b + 40) - 0.5) * r * 1.2, y = r * 0.7 - Math.min(r * 1.35, height * Math.abs(Math.sin(t * omega + hash(k, b + 50) * 6)));
        this.dot(add(p, x, y), Math.max(1.5, r * 0.06), hsvc(hue, 0.7, 1), 0.9 * a);
      }
      const label = `g = ${g.toFixed(2)}`.replace('.', lang.english ? '.' : ',');
      this.text(label, p.x - this.width(label, 14) / 2, p.y + r + 6, 14, ours ? GOLD : GRAY, ours ? a : a * (0.6 + 0.4 * Math.abs(Math.sin(t * 3))));
    }
  }

  /** 6: A reality lives, counts its cycles, falls asleep: everything stops, the count stands still. Then it wakes up. */
  sleep(c, u, t, a) {
    const period = 9, p = t % period, round = Math.floor(t / period);
    const sleep = p < 4 ? 0 : p < 4.8 ? smooth((p - 4) / 0.8) : p < 7.6 ? 1 : p < 8.4 ? 1 - smooth((p - 7.6) / 0.8) : 0;
    // The time awake keeps growing over all rounds, so nothing jumps when the picture starts over.
    const awakeTime = round * 4.6 + Math.min(p, 4) + Math.max(0, p - 8.4), cycle = 12 + Math.floor(awakeTime * 2.5);
    const centre = add(c, -u * 0.4, 0), r = u * 0.75 * (1 + 0.04 * sleep * Math.sin(t * 1.4)), light = 1 - 0.65 * sleep;
    this.dot(centre, r, hsvc(205, 0.5, 0.6 * light), 0.16 * a);
    this.ring(centre, r, 1.6, bright(mixc([150, 200, 255], [110, 130, 255], sleep), 0.4 + 0.6 * light), 0.7 * a);
    this.glow(centre, r * 1.2, [110, 130, 255], 0.25 * sleep * a);
    for (let k = 0; k < 12; k++) {
      const ang = hash(k, 60) * TAU + awakeTime * (0.8 + hash(k, 61)) * (k % 2 === 0 ? 1 : -1), d = r * (0.2 + 0.6 * hash(k, 62));
      const moving = add(centre, Math.cos(ang) * d, Math.sin(ang) * d);
      const resting = add(centre, (hash(k, 63) - 0.5) * r * 1.1, r * (0.72 - 0.12 * hash(k, 64)));
      this.dot(lerp2(moving, resting, sleep), Math.max(1.5, r * 0.06), hsvc(205, 0.7, light), 0.9 * a);
    }
    for (let z = 0; z < 3 && sleep > 0.5; z++) {
      const rise = (t * 0.45 + z / 3) % 1;
      this.text('z', centre.x + r * 0.75 + rise * 18, centre.y - r * 0.5 - rise * 30, 13 + rise * 10, [170, 190, 255], Math.sin(rise * Math.PI) * sleep * a);
    }
    // The count of cycles: it stops while the reality sleeps.
    const info = add(c, u * 0.75, -22), asleep = sleep > 0.5, pale = [150, 165, 255];
    this.text(`${L('Zyklus', 'Cycle')} ${cycle}`, info.x, info.y, 22, asleep ? GRAY : IVORY, a);
    this.text(asleep ? L('pausiert', 'paused') : L('läuft', 'running'), info.x, info.y + 30, 15, asleep ? pale : GOLD, a);
    if (asleep) { this.c.fillStyle = rgba(pale, a); this.c.fillRect(info.x + 90, info.y + 32, 4, 14); this.c.fillRect(info.x + 98, info.y + 32, 4, 14); }
  }

  /** 7: A life comes full circle, contracts into a ball of light, and its result travels to the Mind. Then a new one begins. */
  result(c, u, t, a) {
    const period = 8, p = t % period, mindPos = add(c, u * 1.7, 0), life = add(c, -u * 1.3, 0);
    const progress = clamp(p / 4.2, 0, 1), contract = smooth(clamp((p - 4.4) / 0.9, 0, 1)), travel = smooth(clamp((p - 5.3) / 1.4, 0, 1));
    const arrived = p > 6.7 ? 1 - clamp((p - 6.7) / 1.3, 0, 1) : 0, hue = hash(Math.floor(t / period), 80) * 360;
    this.mind(mindPos, u * 0.38, a, arrived * 0.6);
    if (arrived > 0) this.ring(mindPos, u * 0.38 * (1.2 + 2.2 * (1 - arrived)), 2, [255, 220, 170], arrived * 0.6 * a);
    this.line(life, mindPos, 1, hsvc(hue, 0.4, 0.9), 0.2 * a * (1 - travel));
    this.bubble(life, u * 0.6 * (1 - contract) * smooth(clamp(p / 0.6, 0, 1)), hue, a, t, Math.floor(t / period));
    // The ring of life fills up.
    if (contract < 1) this.arc(life, u * 0.72, 2, -90, -90 + 360 * progress, hsvc(hue, 0.4, 1), 0.8 * a * (1 - contract));
    if (contract > 0 && travel < 1) {
      const ball = lerp2(life, mindPos, travel);
      this.glow(ball, u * 0.35, [255, 240, 210], 0.6 * a);
      this.dot(ball, 3 + 4 * contract, WHITE, a);
    }
    if (contract > 0 && contract < 1) this.glow(life, u * (0.4 + 0.8 * contract), [255, 235, 200], 0.5 * contract * a);
  }

  /** 8: A life stops before its time: it freezes, turns blue, goes out like an old screen. Nothing reaches the Mind. */
  bluescreen(c, u, t, a) {
    const period = 8, p = t % period, mindPos = add(c, u * 1.7, 0), life = add(c, -u * 1.3, 0);
    const frozen = p > 2.4, appear = smooth(clamp(p / 0.6, 0, 1)), off = clamp((p - 5) / 0.9, 0, 1), thread = [150, 170, 220];
    this.mind(mindPos, u * 0.38, a * 0.85);
    // The thread to the Mind tears when the reality freezes.
    if (!frozen) this.line(life, mindPos, 1, thread, 0.25 * a);
    else { this.line(life, lerp2(life, mindPos, 0.3), 1, thread, 0.2 * a * (1 - off)); this.line(lerp2(life, mindPos, 0.55), mindPos, 1, thread, 0.12 * a); }
    const progress = Math.min(p, 2.4) / 6;
    if (!frozen) {
      this.bubble(life, u * 0.6 * appear, 280, a, t, 5);
      this.arc(life, u * 0.72, 2, -90, -90 + 360 * progress, hsvc(280, 0.4, 1), 0.8 * a);
      return;
    }
    // The blue screen: it switches on, flickers, then contracts to a line and a dot.
    const height = off < 0.6 ? 1 - smooth(off / 0.6) * 0.985 : 0.015, width = off < 0.6 ? 1 : 1 - smooth((off - 0.6) / 0.4);
    const w = u * 1.3 * width, h = u * 0.9 * height;
    if (off < 1 && w > 1) {
      const flicker = p < 2.6 && (Math.floor(t * 30) & 1) === 0;
      this.c.fillStyle = rgba(BLUESCREEN, (flicker ? 0.4 : 0.92) * a); this.c.fillRect(life.x - w / 2, life.y - h / 2, w, h);
      if (height > 0.6) {
        this.text(':(', life.x - w / 2 + w * 0.1, life.y - h / 2 + h * 0.08, u * 0.32, WHITE, a);
        this.text(L('kein Ergebnis', 'no result'), life.x - w / 2 + w * 0.1, life.y - h / 2 + h * 0.58, 13, [200, 220, 255], a);
      }
    } else if (off >= 1 && p < 6.6) this.dot(life, 2.5 * (1 - (p - 5.9) / 0.7), [220, 235, 255], a);
    this.arc(life, u * 0.72, 2, -90, -90 + 360 * progress, BLUESCREEN, 0.7 * a * (1 - off));
  }

  /** 9: Bright balls of light practising: threads of light fly between them, some hit gently, some too hard, some miss. */
  lightBalls(c, u, t, a) {
    const n = 5, pos = (k) => add(c, (k - 2) * u * 1.05, Math.sin(k * 1.7 + t * 0.4) * u * 0.35), wobble = new Array(n).fill(0);
    // A new attempt every 1.1 seconds; the last few are still visible.
    const now = Math.floor(t / 1.1);
    for (let j = now - 2; j <= now; j++) {
      if (j < 0) continue;
      const from = Math.floor(hash(j, 90) * n) % n, to = (from + 1 + Math.floor(hash(j, 91) * (n - 1))) % n;
      const hit = hash(j, 92) > 0.35, strength = 0.4 + 1.2 * hash(j, 93), f = (t - j * 1.1) / 0.9;
      if (f < 0 || f > 2) continue;
      const aPos = pos(from), bPos = add(pos(to), 0, hit ? 0 : (hash(j, 94) > 0.5 ? 1 : -1) * u * 0.7);
      if (f < 1) {
        const head = smooth(f), color = hsvc(hash(from, 95) * 360, 0.3, 1);
        for (let s = 0; s < 10; s++) {
          const v = Math.max(0, head - 0.3) + ((head - Math.max(0, head - 0.3)) * s) / 9, p = lerp2(aPos, bPos, v);
          p.y -= Math.sin(v * Math.PI) * u * 0.45;
          this.dot(p, 1 + (2.5 * s) / 9, color, ((a * s) / 9) * (hit ? 1 : 1 - Math.max(0, f - 0.6) / 0.4));
        }
      } else if (hit) {
        const d = f - 1;
        wobble[to] += Math.sin(d * 18) * Math.exp(-d * 4) * strength * u * 0.08;
        this.glow(pos(to), u * 0.5, WHITE, 0.3 * (1 - d) * a);
      }
    }
    for (let k = 0; k < n; k++) {
      const p = add(pos(k), wobble[k], 0), color = hsvc(hash(k, 95) * 360, 0.25, 1);
      this.glow(p, u * 0.5, color, 0.35 * a);
      this.dot(p, u * 0.16, bright(color, 1.1), a);
    }
  }

  /** 10: The mindset rises and falls. With it, what happens around the reality turns golden or red, though it does nothing for it. */
  mindset(c, u, t, a) {
    const m = Math.sin(t * 0.45) * 0.9, centre = add(c, u * 0.6, 0), color = mindsetColor(m);
    // The bar on the left.
    const bx = c.x - u * 2.2, bw = u * 1.6, by = c.y, ctx = this.c;
    this.text('Mindset', bx, by - 30, 15, IVORY, a);
    ctx.fillStyle = rgba([40, 42, 60], a); ctx.fillRect(bx, by, bw, 8);
    const mid = bx + bw / 2, l = (m * bw) / 2;
    ctx.fillStyle = rgba(color, a); ctx.fillRect(Math.min(mid, mid + l), by, Math.abs(l), 8);
    this.dot({ x: mid + l, y: by + 4 }, 7, WHITE, a); this.dot({ x: mid + l, y: by + 4 }, 4.5, color, a);
    const pc = `${Math.round((0.5 + 0.45 * m) * 100)}${lang.english ? '%' : ' %'}`;
    this.text(L(`Chance auf Gutes: ${pc}`, `Chance of good: ${pc}`), bx, by + 18, 13, GRAY, a);
    // The reality with its aura.
    this.glow(centre, u * 1.1, color, 0.35 * Math.abs(m) * a);
    this.bubble(centre, u * 0.55, 205, a, t, 21);
    // Events coming out of nowhere: every 0.3 seconds one, golden or red depending on the mindset.
    const now = Math.floor(t / 0.3);
    for (let j = now - 6; j <= now; j++) {
      if (j < 0) continue;
      const age = (t - j * 0.3) / 1.8;
      if (age < 0 || age > 1) continue;
      const mAt = Math.sin(j * 0.3 * 0.45) * 0.9, good = hash(j, 97) < 0.5 + 0.45 * mAt, ang = hash(j, 98) * TAU;
      const start = add(centre, Math.cos(ang) * u * 1.4, Math.sin(ang) * u * 1.4), p = lerp2(start, centre, smooth(Math.min(1, age * 1.6)) * 0.55);
      const ec = good ? [255, 210, 100] : [240, 90, 90], vis = Math.sin(age * Math.PI);
      this.glow(p, 9, ec, 0.5 * vis * a);
      this.text(good ? '+' : '−', p.x - 4, p.y - 10, 16, ec, vis * a);
    }
  }

  /** 11: Something that has no words here: a shape that keeps changing, surrounded by signs that cannot be read. */
  proof(c, u, t, a) {
    // The shape morphs between a circle, a triangle, a square and a star, each only an analogy.
    const phase = t * 0.35, from = Math.floor(phase) % 4, to = (from + 1) % 4, mix = smooth(phase - Math.floor(phase));
    const radius = (shape, ang) => shape === 0 ? 1 : shape === 1 ? Math.cos(Math.PI / 3) / Math.cos((ang % (TAU / 3)) - Math.PI / 3)
      : shape === 2 ? Math.cos(Math.PI / 4) / Math.cos((ang % (TAU / 4)) - Math.PI / 4) : 0.65 + 0.35 * Math.cos(ang * 5);
    for (let layer = 0; layer < 3; layer++) {
      const rot = t * (0.2 + layer * 0.13) * (layer % 2 === 0 ? 1 : -1), size = u * (0.75 - layer * 0.18);
      let old = null;
      for (let s = 0; s <= 120; s++) {
        const ang = (s / 120) * TAU, rr = size * (radius(from, ang) * (1 - mix) + radius(to, ang) * mix);
        const p = add(c, Math.cos(ang + rot) * rr, Math.sin(ang + rot) * rr);
        if (old) this.line(old, p, 1.5, hsvc(30 + layer * 25 + 20 * Math.sin(t), 0.45, 1), (0.75 - layer * 0.2) * a);
        old = p;
      }
    }
    this.glow(c, u * 0.4, [255, 220, 180], 0.25 * a);
    // Signs drifting around and dissolving.
    for (let k = 0; k < 16; k++) {
      const life = (t * 0.25 + hash(k, 100)) % 1, ang = hash(k, 101) * TAU + t * 0.1, d = u * (1 + 0.9 * hash(k, 102)) + life * 12;
      const p = add(c, Math.cos(ang) * d * 1.5, Math.sin(ang) * d * 0.8);
      const glyph = GLYPHS[Math.floor(hash(k, 103 + Math.floor(t * 0.25 + hash(k, 100))) * GLYPHS.length) % GLYPHS.length];
      this.text(glyph, p.x, p.y, 18, pathColor('alien'), Math.sin(life * Math.PI) * 0.8 * a);
    }
  }

  /** 12: From one small reality the view grows: ring after ring of realities, all held by something far larger. */
  more(c, u, t, a) {
    const period = 12, p = t % period, grow = smooth(clamp((p - 0.8) / 7, 0, 1)), fadeOut = 1 - smooth(clamp((p - 10.8) / 1.2, 0, 1));
    this.glow(c, u * (0.6 + 1.4 * grow), [255, 200, 140], 0.3 * grow * a * fadeOut);
    for (let ring = 1; ring <= 4; ring++) {
      const show = smooth(clamp(grow * 5 - ring + 0.5, 0, 1)) * fadeOut;
      if (show <= 0) continue;
      const count = ring * 6, rad = u * 0.45 * ring * (0.6 + 0.4 * show);
      for (let k = 0; k < count; k++) {
        const ang = (k * TAU) / count + t * 0.06 * (ring % 2 === 0 ? 1 : -1), pos = add(c, Math.cos(ang) * rad * 1.5, Math.sin(ang) * rad * 0.75);
        this.line(c, pos, 1, hsvc(k * 37 + ring * 50, 0.4, 1), 0.12 * show * a);
        this.bubble(pos, u * (0.16 - ring * 0.015), k * 37 + ring * 50, show * a, t, ring * 40 + k);
      }
    }
    this.bubble(c, u * 0.22, 205, a, t, 1);
    this.ring(c, u * 0.3, 1.4, BLUE, 0.8 * a);
  }
}
