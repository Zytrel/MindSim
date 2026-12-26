// The butterfly effect in the scene (see wings.js): a reality whose one decision is open carries a sign, a small butterfly
// in a round frame. It sits at the rim of the sphere in the scene and beside the name in the list of the realities
// (ui.js), still and quiet, so it is found at a glance (the small star stays the sign for something new).
// Whoever points at that reality (on a touch screen: selects it) gets a small card with the two ways and may decide.
// Nothing waits for it: after a few cycles the reality decides by itself and the butterfly flies off. Mirrors the
// scene half of Gui/WingView.cs (the Afterglow half is in afterglow.js).
import { L, str, lang } from './lang.js';

const $ = (id) => document.getElementById(id);
const smooth = (t) => t * t * (3 - 2 * t);
const RADIUS = 1.5;   // of a reality's sphere, as in scene.js
/** A screen that nothing can point at: there the card of the selected reality comes up, since no pointer can rest on it. */
const noPointer = matchMedia('(hover: none)');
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

/** The sign of an open decision on a 2D canvas: a butterfly in a round frame. It does not fly about; only its wings move, slowly. */
export function forkSign(c, x, y, radius, light, time, phase = 0) {
  if (light <= 0.01) return;
  c.fillStyle = `rgba(9,16,30,${0.784 * light})`;
  c.beginPath(); c.arc(x, y, radius, 0, Math.PI * 2); c.fill();
  c.strokeStyle = `rgba(${WING_TINT},${0.78 * light})`; c.lineWidth = 1.25;
  c.beginPath(); c.arc(x, y, radius - 0.625, 0, Math.PI * 2); c.stroke();
  butterfly(c, x, y + radius * 0.06, radius * 0.66, 0.78 + 0.22 * Math.sin(time * 2.4 + phase), 0, WING_TINT, light);
}

/** The same sign as a picture for the list of the realities (the wings rest there). */
export const FORK_SIGN = '<svg viewBox="-10 -10 20 20" aria-hidden="true"><circle r="8.9" fill="rgba(9,16,30,.78)" stroke="currentColor" stroke-opacity=".78" stroke-width="1.25"/>'
  + '<g transform="translate(0 .5) scale(5.8)" fill="currentColor"><path d="M0 0L-.88 -1L-.97 -.12Z"/><path d="M0 0L-.91 -.12L-.51 .82Z"/><path d="M0 0L.88 -1L.97 -.12Z"/><path d="M0 0L.91 -.12L.51 .82Z"/>'
  + '<path d="M0 -.55V.6" stroke="currentColor" stroke-width=".16" fill="none"/></g></svg>';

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

  /** The signs at the realities with an open decision (drawn with the labels of the scene): a little brighter at the reality
   *  that is pointed at or selected, dimmed behind a sphere that stands in front and gone behind the Mind. */
  draw(c, right, infront, dt) {
    const v = this.view, t0 = v.viewTime ?? performance.now() / 1000, eye = v.scene.camera.position;
    const look = v.scene.camera.getWorldDirection(this.look ??= right.clone()), above = (this.above ??= right.clone()).crossVectors(right, look);
    const at = this.at ??= right.clone();
    this.circles.clear();
    for (const b of v.bubbles.values()) {
      const open = !!b.reality.fork && !b.returning;
      const now = Math.min(1, Math.max(0, (this.flutters.get(b) ?? 0) + (open ? dt / 0.8 : -dt / 0.5)));
      if (now <= 0) { this.flutters.delete(b); continue; }
      this.flutters.set(b, now);
      if (at.subVectors(b.position, eye).dot(look) <= 0) continue;
      const circle = v.overlay.circle(b, right);
      if (!circle || circle.r < 1) continue;
      if (open && infront(b.position)) this.circles.set(b.reality, circle);
      // It sits at the upper right of the sphere, just outside its ring of life, always at the same place.
      const reach = circle.r * 1.17 + 13;
      const x = circle.m.x + Math.cos(-0.75) * reach, y = circle.m.y + Math.sin(-0.75) * reach - (1 - smooth(now)) * 14;   // it comes down to the sphere and rises away from it
      // Where it sits in the scene: the Mind hides it, and a sphere in front of it lets it through only dimly.
      const perPixel = RADIUS * b.size / circle.r;
      if (!infront(at.copy(b.position).addScaledVector(right, (x - circle.m.x) * perPixel).addScaledVector(above, -(y - circle.m.y) * perPixel))) continue;
      const depth = b.position.distanceToSquared(eye);
      let covered = 0;
      for (const other of v.bubbles.values()) {
        if (other === b || other.returning || other.size < 0.3 || other.position.distanceToSquared(eye) >= depth) continue;
        const o = v.overlay.circle(other, right);
        if (o) covered = Math.max(covered, Math.min(1, Math.max(0, (o.r - Math.hypot(x - o.m.x, y - o.m.y)) / 6)));
      }
      const i = b.reality, close = b === v.selected || v.hoverScene === i || v.hoverFromList === i || this.shows(i);
      forkSign(c, x, y, Math.min(14, Math.max(11, circle.r * 0.2)), smooth(now) * (close ? 1 : 0.8) * (1 - 0.7 * covered), t0, b.phase * 5);
    }
    for (const b of this.flutters.keys()) if (v.bubbles.get(b.reality) !== b) this.flutters.delete(b);
  }

  /** The card: the one the pointer rests on, else the reality the pointer is over. It does not come up on its own; only where
   *  nothing can point (a touch screen) the selected reality shows it. */
  card(shown) {
    const v = this.view, card = this.el;
    let want = null;
    if (shown && !v.bookOpen && !v.help) {
      if (this.over && this.life?.fork && this.circles.has(this.life)) want = this.life;
      else if (v.hoverScene?.fork && this.circles.has(v.hoverScene)) want = v.hoverScene;
      else if (noPointer.matches && v.selected?.reality.fork && !v.selected.returning && this.circles.has(v.selected.reality)) want = v.selected.reality;
    }
    if (!want) { card.classList.remove('on'); this.area = null; if (!this.life?.fork) this.over = false; return; }
    const fork = want.fork, key = want.lifeId + ':' + fork.choice.id + ':' + lang.english;
    if (this.key !== key) {
      // Another one: the card fades out first, then shows the new decision.
      if (this.life && this.life !== want && card.classList.contains('on')) { card.classList.remove('on'); this.swapAt = performance.now(); return; }
      if (this.swapAt && performance.now() - this.swapAt < 150) return;
      this.swapAt = 0; this.key = key; this.life = want;
      card.querySelector('p').textContent = str(fork.choice.text);
      this.ways.forEach((b, option) => { b.textContent = str(fork.choice.options[option].label); });
      card.querySelector('small').textContent = L('Sonst entscheidet die Realität gleich von allein.', 'Otherwise the reality will soon decide by itself.');
    }
    this.life = want;
    // Below its sphere, or above it where the panels or the edge of the window leave no room.
    const circle = this.circles.get(want), w = card.offsetWidth, h = card.offsetHeight, W = innerWidth / v.ui, H = innerHeight / v.ui;
    const x = Math.min(Math.max(8, W - w - 8), Math.max(8, circle.m.x - w / 2));
    const free = (y) => y >= 8 && y + h <= H - 8 && !(v.panels.bounds ?? []).some((r) => x < r.x + r.w && x + w > r.x && y < r.y + r.h && y + h > r.y);
    const below = circle.m.y + circle.r + 12, above = circle.m.y - circle.r - 12 - h;
    const y = free(below) ? below : free(above) ? above : Math.min(Math.max(8, below), Math.max(8, H - h - 8));
    card.style.left = x + 'px'; card.style.top = y + 'px';
    this.area = { x, y, w, h };
    card.classList.add('on');
  }
}
