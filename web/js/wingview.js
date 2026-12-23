// The butterfly effect in the scene (see wings.js): a small butterfly flutters at a reality while its one decision is
// open; whoever points at that reality (or has it selected) gets a small card with the two ways and may decide.
// Nothing waits for it: after a few cycles the reality decides by itself and the butterfly flies off. Mirrors the
// scene half of Gui/WingView.cs (the Afterglow half is in afterglow.js).
import { L, str, lang } from './lang.js';

const $ = (id) => document.getElementById(id);
const smooth = (t) => t * t * (3 - 2 * t);
/** The pale green of a brimstone butterfly; what a hand decided is golden. */
export const WING_TINT = [176, 236, 196], WING_GOLD = [255, 225, 190];

/** A small butterfly on a 2D canvas: four wings and a body. "open" (0 to 1) is how far the wings are spread. */
export function butterfly(c, x, y, size, open, tilt, color, alpha) {
  if (alpha <= 0.01) return;
  const spread = 0.25 + 0.75 * Math.min(1, Math.max(0, open));
  c.save(); c.translate(x, y); c.rotate(tilt); c.scale(size, size);
  c.fillStyle = `rgba(${color[0]},${color[1]},${color[2]},${alpha})`;
  for (const side of [-1, 1]) {
    c.beginPath(); c.moveTo(0, 0); c.lineTo(side * 0.95 * spread, -1); c.lineTo(side * 1.05 * spread, -0.12); c.closePath(); c.fill();
    c.beginPath(); c.moveTo(0, 0); c.lineTo(side * 0.98 * spread, -0.12); c.lineTo(side * 0.55 * spread, 0.82); c.closePath(); c.fill();
  }
  c.strokeStyle = `rgba(${color[0]},${color[1]},${color[2]},${alpha * 0.9})`; c.lineWidth = Math.max(1 / size, 0.16);
  c.beginPath(); c.moveTo(0, -0.55); c.lineTo(0, 0.6); c.stroke();
  c.restore();
}

export class WingView {
  constructor(view) {
    this.view = view;
    this.flutters = new Map();   // bubble → how far its butterfly has come (0 to 1)
    this.circles = new Map();    // reality → where its sphere is on the screen right now
    this.life = null;            // the reality whose card is shown (or fading out)
    this.over = false;           // the pointer rests on the card
    this.key = '';
    const card = this.el = $('fork');
    card.addEventListener('pointerenter', (e) => { if (e.pointerType === 'mouse') this.over = true; });
    card.addEventListener('pointerleave', () => { this.over = false; });
    this.ways = [...card.querySelectorAll('button')];
    this.ways.forEach((b, option) => { b.onclick = () => { if (this.life?.fork) view.mind.decide(this.life, option); }; });
  }

  /** The card of an open decision stands for this reality: it takes the place of the small hover card. */
  shows(i) { return this.life === i && this.el.classList.contains('on'); }

  /** The butterflies at the realities with an open decision (drawn with the labels of the scene). */
  draw(c, right, infront, dt) {
    const v = this.view, t0 = v.viewTime ?? performance.now() / 1000;
    this.circles.clear();
    for (const b of v.bubbles.values()) {
      const open = !!b.reality.fork && !b.returning;
      const now = Math.min(1, Math.max(0, (this.flutters.get(b) ?? 0) + (open ? dt / 0.8 : -dt / 0.5)));
      if (now <= 0) { this.flutters.delete(b); continue; }
      this.flutters.set(b, now);
      if (!infront(b.position)) continue;
      const circle = v.overlay.circle(b, right);
      if (!circle) continue;
      if (open) this.circles.set(b.reality, circle);
      // It circles the upper right of the sphere in a loose loop and beats its wings.
      const t = t0 * 0.9 + b.phase * 7, light = smooth(now), angle = -0.75 + 0.35 * Math.sin(t * 0.7), reach = circle.r + 12 + 5 * Math.sin(t * 1.3);
      const x = circle.m.x + Math.cos(angle) * reach, y = circle.m.y + Math.sin(angle) * reach - (1 - light) * 26;   // it comes down to the sphere and rises away from it
      const size = Math.min(15, Math.max(10, circle.r * 0.2)), beat = 0.5 + 0.5 * Math.sin(t0 * 11 + b.phase * 5);
      const glow = c.createRadialGradient(x, y, 0, x, y, size * 2.4);
      glow.addColorStop(0, `rgba(${WING_TINT},${0.2 * light})`); glow.addColorStop(1, `rgba(${WING_TINT},0)`);
      const alpha = c.globalAlpha;
      c.fillStyle = glow; c.beginPath(); c.arc(x, y, size * 2.4, 0, Math.PI * 2); c.fill();
      butterfly(c, x, y, size, beat, 0.25 * Math.sin(t * 1.9), WING_TINT, 0.95 * light);
      c.globalAlpha = alpha;
    }
    for (const b of this.flutters.keys()) if (v.bubbles.get(b.reality) !== b) this.flutters.delete(b);
  }

  /** The card: the one the pointer rests on, else the reality the pointer is over, else the selected one. */
  card(shown) {
    const v = this.view, card = this.el;
    let want = null;
    if (shown && !v.bookOpen && !v.help) {
      if (this.over && this.life?.fork && this.circles.has(this.life)) want = this.life;
      else if (v.hoverScene?.fork && this.circles.has(v.hoverScene)) want = v.hoverScene;
      else if (v.selected?.reality.fork && !v.selected.returning && this.circles.has(v.selected.reality)) want = v.selected.reality;
    }
    if (!want) { card.classList.remove('on'); if (!this.life?.fork) this.over = false; return; }
    const fork = want.fork, key = want.lifeId + ':' + fork.choice.id + ':' + lang.english;
    if (this.key !== key) {
      // Another one: the card fades out first, then shows the new decision.
      if (this.life && this.life !== want && card.classList.contains('on')) { card.classList.remove('on'); this.swapAt = performance.now(); return; }
      if (this.swapAt && performance.now() - this.swapAt < 150) return;
      this.swapAt = 0; this.key = key; this.life = want;
      card.querySelector('p').textContent = str(fork.choice.text);
      this.ways.forEach((b, option) => { b.textContent = str(fork.choice.options[option].label); });
      card.querySelector('small').textContent = L('Sonst entscheidet die Realität gleich selbst.', 'Otherwise the reality will soon decide by itself.');
    }
    this.life = want;
    // Below its sphere, or above it where the panels or the edge of the window leave no room.
    const circle = this.circles.get(want), w = card.offsetWidth, h = card.offsetHeight, W = innerWidth / v.ui, H = innerHeight / v.ui;
    const x = Math.min(Math.max(8, W - w - 8), Math.max(8, circle.m.x - w / 2));
    const free = (y) => y >= 8 && y + h <= H - 8 && !(v.panels.bounds ?? []).some((r) => x < r.x + r.w && x + w > r.x && y < r.y + r.h && y + h > r.y);
    const below = circle.m.y + circle.r + 12, above = circle.m.y - circle.r - 12 - h;
    const y = free(below) ? below : free(above) ? above : Math.min(Math.max(8, below), Math.max(8, H - h - 8));
    card.style.left = x + 'px'; card.style.top = y + 'px';
    card.classList.add('on');
  }
}
