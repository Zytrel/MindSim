// The help: a window with chapters, and in every chapter one card for each thing that can be seen, with a small moving
// picture beside its words. The words are in help.json, shared with the Windows version (Gui/Help.cs); the pictures are
// in helppictures.js. A card is there once what it explains has happened (see helpseen.js). Only the pictures inside the window are drawn. A click beside the window or on the cross closes it.
import motifs from '../dreams.json' with { type: 'json' };
import { L, lang } from './lang.js';
import { clamp, hsv } from './gfx.js';
import { thash } from './details.js';
import { chapters } from './helpseen.js';
import { pictures } from './helppictures.js';

const $ = (id) => document.getElementById(id);
const el = (tag, cls, text) => { const e = document.createElement(tag); if (cls) e.className = cls; if (text != null) e.textContent = text; return e; };
const both = (s) => L(...s.split('~'));
const FONT = '"Segoe UI", system-ui, -apple-system, "Helvetica Neue", Arial, "DejaVu Sans", sans-serif';
const WIDTH = 156, HEIGHT = 92, RAD = Math.PI / 180;
/** No mouse: the cards about pointing and dragging say it for a finger. */
const noPointer = matchMedia('(hover: none)');

const colours = {
  Ivory: [235, 235, 245], Gray: [140, 148, 180], White: [255, 255, 255], Aqua: [112, 225, 222], Blue: [140, 210, 255], Gold: [255, 225, 190], Good: [255, 205, 90],
  Bad: [255, 105, 105], Neutral: [150, 150, 175], Warm: [255, 200, 140], Core1: [255, 245, 225], Violet: [200, 150, 255], Lilac: [196, 160, 255], Wave: [80, 240, 255],
  Wing: [176, 236, 196], Night0: [9, 16, 30], NightBlue: [150, 165, 255], Morning: [250, 214, 130], Dreamy: [190, 180, 255], Paper: [190, 232, 236], Slate: [70, 90, 140],
  Blue0: [0, 90, 200], Panel0: [16, 29, 52], Edge0: [62, 88, 124], Button0: [20, 34, 56], Button1: [42, 78, 101],
};
const rgba = (c, a) => `rgba(${c[0] | 0},${c[1] | 0},${c[2] | 0},${clamp(a, 0, 1).toFixed(3)})`;

/** A glow of every colour is painted once and then only laid down (a new gradient for each would be slow on phones). */
const glows = new Map();
function glowOf(c) {
  const key = (c[0] >> 4) << 8 | (c[1] >> 4) << 4 | c[2] >> 4;
  let g = glows.get(key);
  if (g) return g;
  g = document.createElement('canvas'); g.width = g.height = 64;
  const x = g.getContext('2d');
  for (const r of [32, 16]) {
    const fade = x.createRadialGradient(32, 32, 0, 32, 32, r);
    fade.addColorStop(0, rgba(c, .5)); fade.addColorStop(1, rgba(c, 0));
    x.fillStyle = fade; x.fillRect(0, 0, 64, 64);
  }
  glows.set(key, g);
  return g;
}

/** The drawing tools the pictures are made with, the same as in Gui/Help.cs: lengths from the middle of the picture, the strength last. */
let c = null;
const seen = (a) => a > .004;
const tools = {
  colours,
  D(x, y, r, col, a) { if (r <= 0 || !seen(a)) return; c.fillStyle = rgba(col, a); c.beginPath(); c.arc(x, y, r, 0, Math.PI * 2); c.fill(); },
  G(x, y, r, col, a) { if (r <= 0 || !seen(a)) return; c.globalAlpha = clamp(a, 0, 1); c.drawImage(glowOf(col), x - r, y - r, 2 * r, 2 * r); c.globalAlpha = 1; },
  R(x, y, r, w, col, a) { tools.A(x, y, r, w, 0, 360, col, a); },
  A(x, y, r, w, from, to, col, a) { if (r <= .3 || to <= from || !seen(a)) return; c.strokeStyle = rgba(col, a); c.lineWidth = w; c.beginPath(); c.arc(x, y, r, from * RAD, to * RAD); c.stroke(); },
  L(x0, y0, x1, y1, w, col, a) { if (!seen(a)) return; c.strokeStyle = rgba(col, a); c.lineWidth = w; c.beginPath(); c.moveTo(x0, y0); c.lineTo(x1, y1); c.stroke(); },
  V(x0, y0, x1, y1, x2, y2, col, a) { if (!seen(a)) return; c.fillStyle = rgba(col, a); c.beginPath(); c.moveTo(x0, y0); c.lineTo(x1, y1); c.lineTo(x2, y2); c.fill(); },
  box(x, y, w, h, r) { r = Math.min(r, w / 2, h / 2); c.beginPath(); c.moveTo(x + r, y); c.arcTo(x + w, y, x + w, y + h, r); c.arcTo(x + w, y + h, x, y + h, r); c.arcTo(x, y + h, x, y, r); c.arcTo(x, y, x + w, y, r); c.closePath(); },
  Q(x, y, w, h, r, col, a) { if (w <= 0 || h <= 0 || !seen(a)) return; c.fillStyle = rgba(col, a); if (r < .8) c.fillRect(x, y, w, h); else { tools.box(x, y, w, h, r); c.fill(); } },
  O(x, y, w, h, r, col, a) { if (w <= 0 || h <= 0 || !seen(a)) return; c.strokeStyle = rgba(col, a); c.lineWidth = 1; tools.box(x, y, w, h, r); c.stroke(); },
  Oval(x, y, rx, ry, turn, w, col, a) { if (!seen(a)) return; c.strokeStyle = rgba(col, a); c.lineWidth = w; c.beginPath(); c.ellipse(x, y, rx, ry, turn * RAD, 0, Math.PI * 2); c.stroke(); },
  W(s, x, y, size, col, a) { if (!seen(a)) return; c.font = `${size}px ${FONT}`; c.textAlign = 'center'; c.textBaseline = 'middle'; c.fillStyle = rgba(col, a); c.fillText(s, x, y); },
  Touch: () => noPointer.matches,
  X: (de, en) => L(de, en),
  Whole: (x) => String(Math.trunc(x)),
  H: (h, s, v) => hsv(h, s, v).map((n) => n * 255),
  Mix: (a, b, v) => { v = clamp(v, 0, 1); return [a[0] + (b[0] - a[0]) * v, a[1] + (b[1] - a[1]) * v, a[2] + (b[2] - a[2]) * v]; },
  N: thash,
  Strokes: (name) => motifs[name].paths.length,
  Corners: (name, stroke) => motifs[name].paths[stroke].length / 2,
  At: (name, stroke, corner, axis) => motifs[name].paths[stroke][corner * 2 + axis],
};
const draw = pictures(tools);

export class HelpView {
  constructor(view) {
    this.view = view; this.chapter = 0; this.time = 0; this.cards = [];
    this.list = $('helpLines'); this.tabs = $('helpTabs');
    $('helpBack').onclick = $('helpClose').onclick = () => view.setHelp(false);
    this.watch = new IntersectionObserver((entries) => {
      for (const e of entries) { const card = this.cards.find((k) => k.canvas === e.target); if (card) card.visible = e.isIntersecting; }
    }, { root: this.list });
    noPointer.addEventListener?.('change', () => this.fill());
  }

  /** The words in the language of the moment. */
  relabel() {
    $('helpTitle').textContent = L("So geht's", 'How it works');
    $('helpClose').title = L('Schließen', 'Close'); $('helpClose').setAttribute('aria-label', L('Schließen', 'Close'));
    this.state = null;
    this.tabs.replaceChildren(...chapters.map((ch, k) => {
      const b = el('button', 'btn off', both(ch.title));
      b.onclick = () => this.show(k);
      return b;
    }));
    this.fill();
  }

  /** Turns to a chapter; without one the help has just been opened where it was. */
  show(k) {
    this.chapter = clamp(k ?? this.chapter, 0, chapters.length - 1); this.time = 0;
    this.fill();
    if (k == null) return;
    this.list.scrollTop = 0;
    // The new chapter fades in.
    this.list.classList.remove('turned'); void this.list.offsetWidth; this.list.classList.add('turned');
  }

  /** The cards that can be there now. They stay as they are until the chapter is opened again: nothing moves while you read. */
  fill() {
    const known = this.view.book.help, has = (ch) => ch.cards.some((card) => known.explains(card));
    if (!has(chapters[this.chapter])) this.chapter = 0;
    const shown = chapters[this.chapter].cards.filter((card) => known.explains(card)), fresh = new Set(shown.filter((card) => known.isNew(card)));
    if (this.view.help) known.look(shown);
    const more = chapters.some((ch) => !ch.cards.every((card) => known.explains(card)));
    $('helpHide').textContent = (noPointer.matches ? L('Tippe neben das Fenster, um die Hilfe zu schließen.', 'Tap beside the window to close the help.')
      : L('Ein Klick neben das Fenster schließt die Hilfe.', 'Click beside the window to close the help.'))
      + (more ? L(' Mehr erscheint hier, sobald es vorgekommen ist.', ' More will appear here once it has happened.') : '');
    [...this.tabs.children].forEach((b, k) => { b.classList.toggle('active', k === this.chapter); b.setAttribute('aria-pressed', String(k === this.chapter)); });
    this.watch.disconnect();
    this.cards = shown.filter((card) => !(card.mouse && noPointer.matches)).map((card) => {
      const root = el('article', fresh.has(card) ? 'news' : ''), canvas = el('canvas'), words = el('div');
      canvas.setAttribute('aria-hidden', 'true');
      words.append(el('h4', '', both(card.title)), el('p', '', both(noPointer.matches && card.touch ? card.touch : card.text)));
      root.append(canvas, words);
      return { id: card.id, root, canvas, visible: false };
    });
    this.list.replaceChildren(...this.cards.map((k) => k.root));
    for (const card of this.cards) this.watch.observe(card.canvas);
  }

  update(dt) {
    if (!this.view.help) return;
    this.time += dt;
    // A chapter comes as soon as something in it has happened, with the small star while it holds something new.
    const known = this.view.book.help, state = `${known.book.found.length} ${known.met.size} ${known.looked.size} ${this.chapter}`;
    if (state !== this.state) {
      this.state = state;
      [...this.tabs.children].forEach((b, k) => {
        b.classList.toggle('off', k !== this.chapter && !chapters[k].cards.some((card) => known.explains(card)));
        b.classList.toggle('news', k !== this.chapter && chapters[k].cards.some((card) => known.isNew(card)));
      });
    }
    // As sharp as the screen, whatever the size of the interface.
    const scale = Math.min(devicePixelRatio || 1, 2) * this.view.ui, w = Math.round(WIDTH * scale), h = Math.round(HEIGHT * scale);
    this.cards.forEach((card, k) => { if (card.visible) this.paint(card, w, h, this.time + .25 * k); });
  }

  paint(card, w, h, t) {
    if (card.canvas.width !== w || card.canvas.height !== h) { card.canvas.width = w; card.canvas.height = h; }
    c = card.ctx ??= card.canvas.getContext('2d');
    c.setTransform(1, 0, 0, 1, 0, 0); c.clearRect(0, 0, w, h);
    c.setTransform(w / WIDTH, 0, 0, h / HEIGHT, w / 2, h / 2);
    draw(card.id, t);
  }
}
