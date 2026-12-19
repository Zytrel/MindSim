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
const lerp2 = (a, b, t) => ({ x: a.x + (b.x - a.x) * t, y: a.y + (b.y - a.y) * t });
const add = (a, x, y) => ({ x: a.x + x, y: a.y + y });

// Same geometry for the 2D illustrations and the main 3D corona.
export const RAY_COUNT = 28, RAY_STEPS = 10;
export function traceMindRays(p, size, pulse, t, stroke) {
  const count = RAY_COUNT;
  for (let i = 0; i < count; i++) {
    const phase = TAU * hash(i, 41);
    const angle = TAU * (i + .55 * hash(i, 42)) / count + .085 * t + .045 * Math.sin(.76 * t + phase);
    const length = .38 + .56 * hash(i, 43) + .13 * Math.sin(t + phase) + .23 * pulse;
    const crest = (t * (.19 + .12 * hash(i, 44)) + hash(i, 45)) % 1;
    const shine = .58 * Math.sin(Math.PI * crest);
    let prev = add(p, size * .98 * Math.cos(angle), size * .98 * Math.sin(angle));
    for (let j = 1; j <= RAY_STEPS; j++) {
      const q = j / RAY_STEPS;
      const theta = angle + .065 * q * Math.sin(phase + .83 * t - 1.6 * q);
      const radius = size * (.98 + q * length);
      const end = add(p, radius * Math.cos(theta), radius * Math.sin(theta));
      const d = q - .05 - crest;
      const light = .34 * (1.05 - q) + shine * Math.exp(-60 * d * d);
      stroke(prev, end, size * .026 * (1.4 - .65 * q), light);
      prev = end;
    }
  }
}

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

  lens(p, r, hue, a) {
    if (r < 5 || a < .01) return;
    const c = this.c, tint = hsvc(hue, .45, 1);
    const rim = c.createRadialGradient(p.x, p.y, r * .66, p.x, p.y, r * 1.27);
    for (const [at, gain] of [[0,0],[.43,.17],[.55,.87],[.59,.32],[.7,.075],[1,0]])
      rim.addColorStop(at, rgba(tint, a * gain));
    c.save(); c.globalCompositeOperation = 'lighter'; c.fillStyle = rim;
    c.fillRect(p.x - 1.28*r, p.y - 1.28*r, 2.56*r, 2.56*r); c.restore();
    if (r < 22) return;
    this.arc(p, r * .88, 1.4, 214, 257, IVORY, .35 * a);
    this.arc(p, r * .90, 1, 40, 82, tint, .52 * a);
    this.glow(add(p, -.59 * r, -.8 * r), .36 * r, IVORY, .68 * a);
  }

  /** A reality as a bubble: a pale shell, a rim and a few particles moving inside. */
  bubble(p, r, hue, a, t, seed, light = 1) {
    if (a <= 0.003 || r < 1) return;
    this.dot(p, r, hsvc(hue, 0.5, 0.6 * light), 0.16 * a);
    this.ring(p, r, 1, hsvc(hue, .35, light), .38 * a);
    this.lens(p, r, hue, a * light);
    for (let k = 0; k < 7; k++) {
      const ang = hash(seed, k) * TAU + t * (0.6 + hash(seed, k + 9)) * (k % 2 === 0 ? 1 : -1), d = r * (0.2 + 0.55 * hash(seed, k + 20));
      const size = Math.max(1.15, r * .048);
      for (let j = r > 20 ? 7 : 0; j >= 0; j--) {
        const theta = ang - j * .035 * (k % 2 === 0 ? 1 : -1);
        const point = add(p, Math.cos(theta) * d, Math.sin(theta) * d);
        this.dot(point, size * (1 - j * .09), hsvc(hue, j === 0 ? .26 : .65, light), a * (j === 0 ? 1 : .35 - j * .04));
        if (j === 0 && r > 20) this.glow(point, size * 4, hsvc(hue, .5, light), a * .48);
      }
    }
  }

  /** The Mind: a warm, bright ball of light. Its rays turn slowly and each one breathes in its own rhythm. */
  mind(p, r, a, pulse, t) {
    if (a <= .003) return;
    const breath = 1 + .04 * Math.sin(t * .7);
    this.glow(p, r * (2.6 + pulse) * breath, [255, 226, 190], 0.35 * a);
    const size = r * (1 + .15 * pulse);
    this.glow(p, 3.1 * size * breath, [255,196,130], .66 * a);
    for (let i = 0; i < 80; i++) {
      const wave = Math.sin(t * (.5 + .4 * hash(i, 13)) + TAU * hash(i, 14));
      const angle = TAU * hash(i, 7) + t * .035, length = (1 + .68 * hash(i, 12) * (.75 + .25 * wave)) * size;
      this.line(p, add(p, length * Math.cos(angle), length * Math.sin(angle)), 1, GOLD, (.09 + .04 * wave) * a);
    }
    this.mindRays(p, size, a, pulse, t);
    this.dot(p, size, [255, 245, 225], a);
  }

  // Each strand carries a soft crest of light from the core to its tip.
  mindRays(p, size, a, pulse, t) {
    this.c.save();
    this.c.globalCompositeOperation = 'lighter';
    traceMindRays(p, size, pulse, t, (start, end, width, light) =>
      this.line(start, end, Math.max(1, width), GOLD, a * light));
    this.c.restore();
  }

  // ---------------------------------------------------------------- the pictures

  /** Draws the picture for thesis k into the stage {x, y, w, h} (CSS pixels). The picture is drawn into its own
   *  layer first and then added to the sky like light, with edges that fade out softly (as in the desktop version). */
  draw(k, stage, time, a) {
    if (a <= 0.003 || stage.h < 50) return;
    const scenes = [this.simulation, this.parallel, this.quantum, this.clocks, this.laws, this.sleep, this.result, this.bluescreen, this.lightBalls, this.mindset, this.proof, this.more];
    const picture = () => scenes[Math.min(k, scenes.length - 1)].call(this, { x: stage.x + stage.w / 2, y: stage.y + stage.h / 2 }, stage.h / 2, time, a, stage);
    const main = this.c;
    // The last picture lets its halo fade into the surrounding sky on its own.
    if (k === 11) { main.save(); picture(); main.restore(); return; }
    const mx = stage.w * .04, my = stage.h * .12, region = { x: stage.x - mx, y: stage.y - my, w: stage.w + 2 * mx, h: stage.h + 2 * my };
    const dpr = main.getTransform().a, pw = Math.max(1, Math.ceil(region.w * dpr)), ph = Math.max(1, Math.ceil(region.h * dpr));
    if (!this.layer) { this.layer = document.createElement('canvas'); this.lc = this.layer.getContext('2d'); }
    const layer = this.layer, lc = this.lc;
    if (layer.width !== pw || layer.height !== ph) { layer.width = pw; layer.height = ph; } else { lc.setTransform(1, 0, 0, 1, 0, 0); lc.clearRect(0, 0, pw, ph); }
    lc.save(); lc.setTransform(dpr, 0, 0, dpr, -region.x * dpr, -region.y * dpr);
    this.c = lc;
    try { picture(); } finally { this.c = main; }   // whatever happens, the main canvas must get its drawing back
    lc.restore();
    // Fade over the margin and a little into the stage, like the shader of the desktop version (smoothstep in x and y).
    lc.save(); lc.setTransform(1, 0, 0, 1, 0, 0); lc.globalCompositeOperation = 'destination-in';
    const fade = (g, band) => { for (let i = 0; i <= 8; i++) { const x = i / 8, v = x * x * (3 - 2 * x); g.addColorStop(x * band, `rgba(0,0,0,${v})`); g.addColorStop(1 - x * band, `rgba(0,0,0,${v})`); } return g; };
    lc.fillStyle = fade(lc.createLinearGradient(0, 0, pw, 0), .12); lc.fillRect(0, 0, pw, ph);
    lc.fillStyle = fade(lc.createLinearGradient(0, 0, 0, ph), .3); lc.fillRect(0, 0, pw, ph);
    lc.restore();
    main.save(); main.globalCompositeOperation = 'lighter';
    main.drawImage(layer, region.x, region.y, region.w, region.h);
    main.restore();
  }

  /** 1: We start inside one reality, then the view pulls back: it is one of many, all computed by the Mind. */
  simulation(c, u, t, a) {
    const zoom = 1 + 5 * (1 - smooth(clamp((t - 1.2) / 5, 0, 1)));
    const mine = add(c, u * 1.15, -u * 0.25);
    const map = (p) => ({ x: c.x + (p.x - c.x - ((mine.x - c.x) * (zoom - 1) / zoom) * 1.2) * zoom, y: c.y + (p.y - c.y - ((mine.y - c.y) * (zoom - 1) / zoom) * 1.2) * zoom });
    const reveal = smooth(clamp((t - 2.5) / 3, 0, 1));
    for (let j = 0; j < 140; j++) {
      const ang = j * TAU / 140 + t * .05;
      this.dot(map(add(c, Math.cos(ang) * u * 1.9, Math.sin(ang) * u * .62)), 1.1, GOLD, a * reveal * .45);
    }
    for (let k = 0; k < 7; k++) {
      const ang = (k * TAU) / 7 + t * 0.05 + 0.4, p = add(c, Math.cos(ang) * u * 1.9, Math.sin(ang) * u * 0.62);
      this.line(map(c), map(p), 1, hsvc(30 + k * 47, 0.4, 1), 0.18 * a * reveal);
      const pulse = (t * .46 + k * .37) % 1;
      this.glow(lerp2(map(c), map(p), pulse), 9, GOLD, a * reveal * Math.sin(pulse * Math.PI));
      this.bubble(map(p), u * 0.17 * zoom, 30 + k * 47, a * reveal, t, k + 3);
    }
    this.line(map(c), map(mine), 1.2, BLUE, 0.4 * a);
    this.mind(map(c), u * 0.32 * zoom, a * reveal, 0.15 * Math.sin(t * 1.3), t);
    this.bubble(map(mine), u * 0.2 * zoom, 205, a, t, 1);
    this.ring(map(mine), u * 0.27 * zoom, 1.2, BLUE, 0.7 * a);
  }

  /** 2: Realities without end: rows of bubbles coming out of the depth, more and more of them. */
  parallel(c, u, t, a, stage) {
    for (let k = -12; k <= 12; k++) this.line(add(c, 0, -u * .55), add(c, k * u * .46, u), 1, BLUE, .09 * a);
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
        this.bubble({ x: c.x + k * spacing + (row % 2) * spacing / 2, y }, r, 170 + hash(id, 5) * 148, a * fade, t, id);
      }
    }
    this.glow(add(c, 0, -u * 0.55), u * 0.7, [170, 190, 255], 0.25 * a);
  }

  /** 3: Two realities far apart. A wave travels between them, and when it arrives, a thought circles in the other one. */
  quantum(c, u, t, a) {
    const left = add(c, -u * 1.9, 0), right = add(c, u * 1.9, 0);
    const period = 4.8, cycles = t / period, cycle = (cycles % 1) * period, toRight = Math.floor(cycles) % 2 === 0;
    // Keep the strands anchored. The phase slows to a stop before reversing.
    const to = toRight ? right : left, turquoise = [80, 240, 255];
    const progress = smooth(clamp((cycle - .4) / 2.2, 0, 1)), travel = toRight ? progress : 1 - progress;
    const phase = 3.1 * period / Math.PI * Math.cos(Math.PI * cycles);
    for (const strand of [-1, 1]) {
      let old = left;
      const tint = strand < 0 ? turquoise : [206,154,255];
      for (let j = 1; j <= 120; j++) {
        const v = j / 120, wave = v * TAU * 3 + phase, edge = Math.sin(v * Math.PI);
        const envelope = Math.exp(-100 * (v - travel) ** 2);
        const lift = Math.sin(wave) * strand * (.16 + .15 * envelope) - .13;
        const point = add(lerp2(left, right, v), 0, lift * u * edge);
        this.line(old, point, 1.3 + envelope * 2, tint, a * (.42 + .5 * envelope + .11 * strand * Math.cos(wave)));
        if (j % 6 === 0) this.dot(point, 1.7, IVORY, .7 * a);
        if (j % 3 === 0) this.glow(point, 18, tint, a * .42 * smooth(envelope) * edge);
        old = point;
      }
    }
    const arrived = clamp((cycle - 2.6) / 2, 0, 1);
    this.bubble(left, u * 0.42, 200, a, t, 11);
    this.bubble(right, u * 0.42, 320, a, t, 12);
    if (arrived > 0 && arrived < 1) {
      const response = a * smooth(Math.min(1, arrived * 9));
      this.glow(to, u * 0.6 * (1 + arrived * 0.4), turquoise, 0.4 * (1 - arrived) * response);
      for (let k = 0; k < 6; k++) {
        const ang = t * 2.4 - k * 0.16;
        this.dot(add(to, Math.cos(ang) * u * 0.58, Math.sin(ang) * 0.5 * u * 0.58), k === 0 ? 3 : 2.2 * (1 - k / 7), [130, 220, 240], response * Math.min(1, (1 - arrived) * 3) * (k === 0 ? 1 : 0.6));
      }
    }
    // Entangled spins: always opposite, flipping together.
    const turn = t * .8 + .1;
    const angle = Math.PI * (Math.floor(turn) % 2 + smooth(clamp((turn % 1 - .8) * 5, 0, 1)));
    for (const sign of [-1, 1]) {
      const p = sign > 0 ? left : right, dx = sign * Math.sin(angle), dy = -sign * Math.cos(angle);
      const tip = add(p, dx * u * .25, dy * u * .25);
      this.line(p, tip, 1.5, turquoise, .8 * a);
      for (const side of [-4, 4]) this.line(tip, add(tip, -5 * dx - side * dy, -5 * dy + side * dx), 1.5, turquoise, .8 * a);
    }
  }

  /** 4: There is no shared clock. Every reality has its own, each running at its own, changing pace. One sleeps, and the last one runs backwards. */
  clocks(c, u, t, a) {
    const speeds = [0.35, 1.4, 0.8, 0, -2.3], // The last clock runs backwards.
      r = u * 0.42, gap = Math.min(u * 1.25, r * 3);
    speeds.forEach((sp, k) => {
      const p = add(c, (k - 2) * gap, 0), hue = 30 + k * 70;
      // Each clock runs in its own rhythm, sometimes faster, sometimes slower (always in its own direction).
      const time = sp * (t + Math.min(0.6, 0.9 / (0.7 + k * 0.3)) * Math.sin(t * (0.7 + k * 0.3) + k));
      this.dot(p, r, hsvc(hue, 0.4, 0.4), 0.25 * a);
      this.lens(p, r, hue, a);
      this.arc(p, r * 1.11, 2, -90, -90 + 360 * (((time * .25 + k) % 1 + 1) % 1), hsvc(hue, .45, 1), .6 * a);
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
      const p = add(c, (b - 1) * gap, -u * 0.08), ours = b === 1, hue = ours ? 202 : b === 0 ? 165 : 26;
      const gravity = ours ? 9.81 : b === 0 ? 3.72 : 24.79, tint = hsvc(hue, .48, 1);
      this.dot(p, r, tint, a * .07);
      this.lens(p, r, hue, a);
      for (let k = 0; k < 7; k++) {
        const x = (k - 3) * .2, floor = Math.sqrt(.82 - x * x);
        const speed = 3.26 - .11 * Math.abs(k - 3), period = 2 * speed / gravity;
        const age = (t + period * hash(k, 40)) % period;
        const at = s => add(p, x * r, (floor - speed * s + .5 * gravity * s * s) * r);
        for (let j = 1; j <= 14; j++) {
          const past = age - j * .009;
          if (past < 0) break;
          this.line(at(past), at(past + .009), 1.7, tint, .65 * a * (1 - j / 15));
        }
        this.glow(at(age), r * .19, tint, a * .7);
        this.dot(at(age), Math.max(1.6, r * .035), IVORY, a);
        this.glow(at(0), r * .23, tint, a * Math.exp(-age * 20) * .7);
      }
      const label = ('g = ' + gravity.toFixed(2)).replace('.', lang.english ? '.' : ',');
      const size = clamp(u * .19, 11, 15);
      this.text(label, p.x - this.width(label, size) / 2, p.y + r + 3, size, ours ? GOLD : tint, a);
    }
  }

  /** 6: A reality lives and counts its cycles, then falls asleep and dreams: the count stands still, and along a
   *  soft stream of light it reaches the Mind, the higher consciousness, which glows up. Then it wakes up. */
  sleep(c, u, t, a) {
    const period = 10, p = t % period, round = Math.floor(t / period);
    const sleep = p < 3.5 ? 0 : p < 4.3 ? smooth((p - 3.5) / 0.8) : p < 8.4 ? 1 : p < 9.2 ? 1 - smooth((p - 8.4) / 0.8) : 0;
    // The dream comes a little after falling asleep and fades a little before waking up.
    const dream = smooth(clamp((p - 4.3) / 1.2, 0, 1)) * (1 - smooth(clamp((p - 7.6) / 1, 0, 1)));
    // The time awake keeps growing over all rounds, so nothing jumps when the picture starts over.
    const awakeTime = round * 4.3 + Math.min(p, 3.5) + Math.max(0, p - 9.2), cycle = 12 + Math.floor(awakeTime * 2.5);
    const centre = add(c, -u * 1.25, u * 0.08), r = u * 0.68 * (1 + 0.04 * sleep * Math.sin(t * 1.4)), light = 1 - 0.65 * sleep;
    const mindPos = add(c, u * 1.55, -u * 0.1);
    this.mind(mindPos, u * 0.34, a * (0.55 + 0.45 * dream), dream * 0.5, t);
    // The dream: a soft stream of light from the sleeping reality up to the Mind, and golden light coming back.
    if (dream > 0) {
      const from = add(centre, r * 0.5, -r * 0.75), to = add(mindPos, -u * 0.2, -u * 0.1);
      const curve = (v, lift) => {
        const k = add(lerp2(from, to, 0.5), 0, -u * lift), w = 1 - v;
        return { x: w * w * from.x + 2 * w * v * k.x + v * v * to.x, y: w * w * from.y + 2 * w * v * k.y + v * v * to.y };
      };
      for (let j = 0; j < 40; j++) this.line(curve(j / 40, 0.9), curve((j + 1) / 40, 0.9), 1, [170, 160, 255], 0.18 * dream * a);
      for (let k = 0; k < 9; k++) {
        const v = (t * 0.22 + k / 9) % 1, q = curve(v, 0.9), seen = Math.sin(v * Math.PI) * dream * a;
        this.glow(q, u * 0.12, [185, 170, 255], 0.35 * seen);
        this.dot(q, Math.max(1.5, u * 0.035), [215, 205, 255], 0.85 * seen);
      }
      for (let k = 0; k < 4; k++) {
        const v = 1 - (t * 0.16 + k / 4 + 0.13) % 1, q = curve(v, 0.6), seen = Math.sin(v * Math.PI) * dream * a;
        this.glow(q, u * 0.1, GOLD, 0.3 * seen);
        this.dot(q, Math.max(1.3, u * 0.03), [255, 235, 200], 0.8 * seen);
      }
    }
    this.dot(centre, r, hsvc(205, 0.5, 0.6 * light), 0.16 * a);
    this.ring(centre, r, 1, hsvc(205, .35, light), .38 * a);
    this.lens(centre, r, 204 + sleep * 40, (1 - sleep * .42) * a);
    if (sleep > 0) {
      const moon = add(centre, -.1 * r, -.22 * r);
      this.glow(moon, .64 * r, BLUE, sleep * a * .41);
      this.dot(moon, .29 * r, IVORY, sleep * a);
      this.dot(add(moon, .12 * r, -.09 * r), .26 * r, [32,40,81], sleep * a);
    }
    this.glow(centre, r * 1.2, [110, 130, 255], 0.25 * sleep * a);
    // The particles look like those of every other picture (pale core, trail, glow). Asleep they lie down
    // at the bottom and only sway very gently.
    const size = Math.max(1.15, r * .048);
    for (let k = 0; k < 12; k++) {
      const dir = k % 2 === 0 ? 1 : -1, d = r * (0.2 + 0.6 * hash(k, 62));
      const ang = hash(k, 60) * TAU + awakeTime * (0.8 + hash(k, 61)) * dir;
      const resting = add(centre, (hash(k, 63) - 0.5) * r * 1.1 + Math.sin(t * 0.55 + k * 1.7) * r * 0.035,
        r * (0.72 - 0.12 * hash(k, 64)) + Math.sin(t * 0.8 + k) * r * 0.03);
      for (let j = r > 20 && sleep < 1 ? 7 : 0; j >= 0; j--) {
        const theta = ang - j * .035 * dir;
        const point = lerp2(add(centre, Math.cos(theta) * d, Math.sin(theta) * d), resting, sleep);
        this.dot(point, size * (1 - j * .09), hsvc(205, j === 0 ? .26 : .65, light), a * (j === 0 ? 1 : (.35 - j * .04) * (1 - sleep)));
        if (j === 0 && r > 20) this.glow(point, size * 4, hsvc(205, .5, light), a * .48);
      }
    }
    for (let z = 0; z < 3 && sleep > 0.5; z++) {
      const rise = (t * 0.45 + z / 3) % 1;
      this.text('z', centre.x - r * 0.95 - rise * 18, centre.y - r * 0.5 - rise * 30, 13 + rise * 10, [170, 190, 255], Math.sin(rise * Math.PI) * sleep * a);
    }
    // The count of cycles: it stops while the reality sleeps.
    const info = add(c, -u * 0.3, u * 0.12), asleep = sleep > 0.5, pale = [150, 165, 255];
    this.c.save(); this.c.translate(info.x, info.y);
    const scale = Math.min(1, u / 78);
    this.c.scale(scale, scale);
    this.text(`${L('Zyklus', 'Cycle')} ${cycle}`, 0, 0, 22, asleep ? GRAY : IVORY, a);
    this.text(asleep ? L('pausiert', 'paused') : L('läuft', 'running'), 0, 30, 15, asleep ? pale : GOLD, a);
    if (asleep) { this.c.fillStyle = rgba(pale, a); this.c.fillRect(90, 32, 4, 14); this.c.fillRect(98, 32, 4, 14); }
    this.c.restore();
  }

  /** 7: A life comes full circle, contracts into a ball of light, and its result travels to the Mind. Then a new one begins. */
  result(c, u, t, a) {
    const period = 8, p = t % period, mindPos = add(c, u * 1.7, 0), life = add(c, -u * 1.3, 0);
    const progress = clamp(p / 4.2, 0, 1), contract = smooth(clamp((p - 4.4) / 0.9, 0, 1)), travel = smooth(clamp((p - 5.3) / 1.4, 0, 1));
    const arrived = p > 6.7 ? 1 - clamp((p - 6.7) / 1.3, 0, 1) : 0, hue = hash(Math.floor(t / period), 80) * 360;
    this.mind(mindPos, u * 0.38, a, arrived * 0.6, t);
    if (arrived > 0) this.ring(mindPos, u * 0.38 * (1.2 + 2.2 * (1 - arrived)), 2, [255, 220, 170], arrived * 0.6 * a);
    this.line(life, mindPos, 1, hsvc(hue, 0.4, 0.9), 0.2 * a * (1 - travel));
    this.bubble(life, u * 0.6 * (1 - contract) * smooth(clamp(p / 0.6, 0, 1)), hue, a, t, Math.floor(t / period));
    // The ring of life fills up.
    if (contract < 1) this.arc(life, u * 0.72, 2, -90, -90 + 360 * progress, hsvc(hue, 0.4, 1), 0.8 * a * (1 - contract));
    if (contract > 0 && travel < 1) {
      const trail = v => add(lerp2(life, mindPos, v), 0, -u * .36 * Math.sin(v * Math.PI));
      const ball = trail(travel);
      for (let j = 1; j < 26 && j * .01 < travel; j++) this.dot(trail(travel - j * .01), 4 - .14 * j, GOLD, a * (1 - j / 26));
      this.glow(ball, u * 0.35, [255, 240, 210], 0.6 * a);
      this.dot(ball, 3 + 4 * contract, WHITE, a);
    }
    if (contract > 0 && contract < 1) this.glow(life, u * (0.4 + 0.8 * contract), [255, 235, 200], 0.5 * contract * a);
  }

  /** 8: A life stops before its time: it freezes, turns blue, goes out like an old screen. Nothing reaches the Mind. */
  bluescreen(c, u, t, a) {
    const period = 8, p = t % period, mindPos = add(c, u * 1.7, 0), life = add(c, -u * 1.3, 0);
    const frozen = p > 2.4, appear = smooth(clamp(p / 0.6, 0, 1)), off = clamp((p - 5) / 0.9, 0, 1), thread = [150, 170, 220];
    this.mind(mindPos, u * 0.38, a * 0.85, 0, t);
    // The thread to the Mind tears when the reality freezes.
    if (!frozen) this.line(life, mindPos, 1, thread, 0.25 * a);
    else { this.line(life, lerp2(life, mindPos, 0.3), 1, thread, 0.2 * a * (1 - off)); this.line(lerp2(life, mindPos, 0.55), mindPos, 1, thread, 0.12 * a); }
    const progress = Math.min(p, 2.4) / 6;
    if (!frozen) {
      this.bubble(life, u * 0.6 * appear, 280, a, t, 5);
      this.arc(life, u * 0.72, 2, -90, -90 + 360 * progress, hsvc(280, 0.4, 1), 0.8 * a);
      return;
    }
    // The blue screen: it glows up softly, then contracts to a line and a dot.
    const height = off < 0.6 ? 1 - smooth(off / 0.6) * 0.985 : 0.015, width = off < 0.6 ? 1 : 1 - smooth((off - 0.6) / 0.4);
    const w = u * 1.3 * width, h = u * 0.9 * height;
    if (off < 1 && w > 1) {
      const glowUp = smooth(clamp((p - 2.4) / 0.5, 0, 1));
      this.c.fillStyle = rgba(BLUESCREEN, 0.92 * glowUp * a); this.c.fillRect(life.x - w / 2, life.y - h / 2, w, h);
      if (height > 0.6) {
        this.text(':(', life.x - w / 2 + w * 0.1, life.y - h / 2 + h * 0.08, u * 0.32, WHITE, a);
        this.text(L('kein Ergebnis', 'no result'), life.x - w / 2 + w * 0.1, life.y - h / 2 + h * 0.58, Math.min(13, u * .15), [200, 220, 255], a);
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
          const shine = a * s / 9 * (hit ? 1 : 1 - Math.max(0, f - .6) / .4);
          this.glow(p, u * .105, color, .44 * shine);
          this.dot(p, 1 + 2.5 * s / 9, color, shine);
        }
      } else if (hit) {
        const d = f - 1;
        wobble[to] += Math.sin(d * 18) * Math.exp(-d * 4) * strength * u * 0.08;
        this.glow(pos(to), u * .5, WHITE, .3 * (1 - d) * a);
        this.ring(pos(to), u * (.16 + .29 * smooth(d)), 1.4, IVORY, .52 * (1 - d) * a);
      }
    }
    for (let k = 0; k < n; k++) {
      const p = add(pos(k), wobble[k], 0), hue = hash(k, 95) * 360;
      const color = hsvc(hue, .56, 1), r = u * .16 * (1 + .04 * Math.sin(t * .8 + k));
      this.glow(p, r * 4, color, .48 * a);
      this.glow(p, r * 1.45, color, .78 * a);
      this.lens(p, r, hue, a);
      this.dot(p, r * .32, mixc(color, WHITE, .78), a);
      this.glow(p, r * .72, WHITE, .72 * a);
      for (let moon = 0; moon < 3; moon++) {
        const angle = t * (.45 + k * .1) + moon * TAU / 3;
        for (let j = 6; j >= 0; j--) {
          const v = angle - .065 * j, m = add(p, .33 * Math.cos(v) * u, .22 * Math.sin(v) * u);
          this.dot(m, j === 0 ? 2 : 1, color, a * (1 - j / 7));
          if (!j) this.glow(m, 9, color, .65 * a);
        }
      }
    }
  }

  /** 10: The mindset rises and falls. With it, what happens around the reality turns golden or red, though it does nothing for it. */
  mindset(c, u, t, a) {
    const m = Math.sin(t * 0.45) * 0.9, centre = add(c, u * 0.6, 0), color = mindsetColor(m);
    // The bar on the left.
    const bx = c.x - u * 2.2, bw = u * 1.6, by = c.y, ctx = this.c;
    const last = f => ({ x: bx + bw * f, y: by - .41 * u - .2 * u * Math.sin(t * .45 - (1 - f) * 4) });
    for (let j = 1; j <= 70; j++) this.line(last((j - 1) / 70), last(j / 70), 1.5, color, a * j / 70);
    this.dot(last(1), 3, color, a);
    this.text('Mindset', bx, by - .86 * u, 15, IVORY, a);
    ctx.fillStyle = rgba([40, 42, 60], a); ctx.fillRect(bx, by, bw, 8);
    const mid = bx + bw / 2, l = (m * bw) / 2;
    ctx.fillStyle = rgba(color, a); ctx.fillRect(Math.min(mid, mid + l), by, Math.abs(l), 8);
    this.dot({ x: mid + l, y: by + 4 }, 7, WHITE, a); this.dot({ x: mid + l, y: by + 4 }, 4.5, color, a);
    const pc = `${Math.round((0.5 + 0.45 * m) * 100)}${lang.english ? '%' : ' %'}`;
    this.text(u < 85 ? pc : L(`Chance auf Gutes: ${pc}`, `Chance of good: ${pc}`), bx, by + 18, 13, GRAY, a);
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
    for (let layer = 0; layer < 14; layer++) {
      const rot = t * .23 + layer * (.105 + .06 * Math.sin(t * .7)), size = u * (.83 - layer * .046);
      // One line per ring (all its pieces look the same) instead of 120 separate strokes.
      const alpha = (.72 - layer * .034) * a, ctx = this.c;
      if (alpha > 0.003) {
        ctx.strokeStyle = rgba(hsvc(185 + layer * 8 + 14 * Math.sin(t), .46, 1), alpha); ctx.lineWidth = 1.1; ctx.beginPath();
        for (let s = 0; s <= 120; s++) {
          const ang = (s / 120) * TAU, rr = size * (radius(from, ang) * (1 - mix) + radius(to, ang) * mix);
          const x = c.x + Math.cos(ang + rot) * rr, y = c.y + Math.sin(ang + rot) * rr;
          if (s) ctx.lineTo(x, y); else ctx.moveTo(x, y);
        }
        ctx.stroke();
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
        const ang = (k * TAU) / count + t * 0.06 * (ring % 2 === 0 ? 1 : -1), pos = add(c, Math.cos(ang) * rad * 1.5, Math.sin(ang) * rad * .47);
        const next = add(c, Math.cos(ang + TAU / count) * rad * 1.5, Math.sin(ang + TAU / count) * rad * .47);
        this.line(pos, next, 1, [112,225,222], .3 * show * a);
        this.line(c, pos, 1, hsvc(k * 37 + ring * 50, 0.4, 1), 0.12 * show * a);
        this.bubble(pos, u * (0.16 - ring * 0.015), k * 37 + ring * 50, show * a, t, ring * 40 + k);
      }
    }
    this.bubble(c, u * 0.22, 205, a, t, 1);
    this.ring(c, u * 0.3, 1.4, BLUE, 0.8 * a);
  }
}
