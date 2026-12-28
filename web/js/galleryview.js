// The gallery of the Mind on the screen (see gallery.js): the second part of the book of discoveries. Every symbol
// the Mind has drawn hangs here as a small sheet, and the chosen one is shown large. Moving the mouse (or a finger)
// across the large sheet runs through its generations, from the first crooked lines to the symbol as it is, and a
// sheet can be kept as a favourite. Mirrors Gui/GalleryView.cs.
import { L, str } from './lang.js';
import { clamp, smooth } from './gfx.js';
import { STARS } from './book.js';
import { symbolPaths } from './dreams.js';
import { draft, between, handOf } from './gallery.js';
import { tintOf, mix, rgba, when, GOLD, WHITE, IVORY } from './bookview.js';

const $ = (id) => document.getElementById(id);
const AQUA = [.44, .88, .87], FRAME = [.19, .28, .39], GRAY = [.667, .686, .784];

export class GalleryView {
  constructor(view) {
    this.view = view;
    this.root = $('gallery'); this.grid = $('galGrid'); this.canvas = $('galSheet'); this.ctx = this.canvas.getContext('2d');
    this.pick = null; this.at = 0; this.play = 0; this.led = false; this.lead = null; this.over = false; this.drafts = new Map();
    this.grid.addEventListener('click', (e) => { const tile = e.target.closest('[data-symbol]'); if (tile) this.choose(tile.dataset.symbol); });
    // The mouse leads through the generations as it moves across the sheet, a finger as it is drawn across it.
    // (Where a finger was lifted the sheet still goes; the mouse leaves it where it is.)
    const lead = (e) => { const r = this.canvas.getBoundingClientRect(); this.lead = clamp((e.clientX - r.left - r.width * .1) / (r.width * .8), 0, 1); this.over = true; };
    const c = this.canvas;
    c.addEventListener('pointerdown', (e) => { this.pointerType = e.pointerType; lead(e); if (e.pointerType !== 'mouse') c.setPointerCapture?.(e.pointerId); });
    c.addEventListener('pointermove', (e) => { if (e.pointerType === 'mouse' || e.buttons) lead(e); });
    c.addEventListener('pointerleave', (e) => { this.over = false; if (e.pointerType === 'mouse') this.lead = null; });
    for (const end of ['pointerup', 'pointercancel']) c.addEventListener(end, (e) => { if (e.pointerType !== 'mouse') this.over = false; });
    // A click with the mouse keeps the sheet that is shown; a finger uses the button below (it needs its taps to look around).
    c.addEventListener('click', () => { if (this.pointerType === 'mouse') this.keep(); });
    $('galKeep').onclick = () => this.keep();
  }

  get gallery() { return this.view.book.gallery; }

  /** The gallery is opened: it begins with what was drawn last, and plays its story once. */
  show(on) {
    this.root.classList.toggle('off', !on);
    // A symbol that was drawn for the first time since the last look carries the small star while the gallery is shown.
    if (on) { this.pick = null; this.key = this.textKey = null; this.grid.scrollTop = 0; this.fresh = new Set(this.view.book.newDrawings()); this.front = new Set(this.fresh); }
  }
  relabel() {
    $('galEmpty').textContent = L('Noch hat der Geist nichts gezeichnet. Wenn ein Leben mit einem Symbol als seiner stärksten Erfahrung zurückkehrt, zeichnet er es hier zum ersten Mal.',
      'The Mind has not drawn anything yet. When a life returns with a symbol as its strongest experience, the Mind draws it here for the first time.');
    $('galKeep').textContent = L('Lieblingszeichnung', 'Favourite');
    this.key = this.textKey = null;
  }

  choose(symbol) {
    if (this.pick === symbol) return;
    this.pick = symbol; this.play = 0; this.led = false; this.at = 0; this.lead = null; this.over = false;
  }

  /** Keeps the sheet that is shown as a favourite, or lets it go again. */
  keep() {
    const sheet = this.pick && this.gallery.sheets(this.pick)[Math.round(this.at)];
    if (sheet) this.gallery.toggleFavourite(this.pick, sheet);
  }

  draftOf(symbol, sheet) {
    const key = symbol + '#' + sheet.g + '#' + sheet.seed;
    let strokes = this.drafts.get(key);
    if (!strokes) {
      if (this.drafts.size > 4000) this.drafts.clear();
      const paths = symbolPaths(symbol);
      this.drafts.set(key, strokes = paths ? draft(paths, symbol, sheet.seed, handOf(symbol, sheet.g, sheet.seed)) : []);
    }
    return strokes;
  }

  /** The small sheets on the left are only made anew when something about them has changed. */
  tiles(leaves) {
    const g = this.gallery, key = leaves.map((l) => l.symbol + l.count).join() + '|' + g.favourites.map((f) => f.name + f.sheet.g).join() + L('', ' ');
    if (key !== this.key) {
      this.key = key;
      this.grid.innerHTML = leaves.map(({ symbol }) => {
        const sheets = g.sheets(symbol), star = STARS.get('sym.' + symbol), fav = sheets.findLast((s) => g.isFavourite(symbol, s.g));
        const tint = star ? tintOf(star.group) : IVORY, ink = mix(fav ? mix(tint, GOLD, .5) : tint, WHITE, .3);
        const lines = this.draftOf(symbol, fav ?? sheets.at(-1)).filter((s) => s.ink > 0).map((s) => (s.points.length === 2
          ? `<circle cx="${s.points[0].toFixed(2)}" cy="${(-s.points[1]).toFixed(2)}" r=".7" opacity="${s.ink.toFixed(2)}"/>`
          : `<path d="M${s.points.map((n, k) => (k % 2 ? -n : n).toFixed(2)).join(' ')}" opacity="${s.ink.toFixed(2)}"/>`)).join('');
        const name = document.createElement('span');
        name.textContent = star ? str(star.title) : symbol;
        return `<button class="gal-tile${fav ? ' kept' : ''}${this.fresh?.has(symbol) ? ' news' : ''}" data-symbol="${symbol.replace(/[^\w.-]/g, '')}" style="color:${rgba(ink, 1)}"><svg viewBox="-12.5 -12.5 25 25" aria-hidden="true">${lines}</svg>${name.outerHTML}</button>`;
      }).join('');
      this.chosen = null;
    }
    if (this.chosen !== this.pick) {
      this.chosen = this.pick;
      for (const tile of this.grid.children) tile.classList.toggle('chosen', tile.dataset.symbol === this.pick);
    }
  }

  update(dt, w, h) {
    const g = this.gallery, front = (l) => (this.front?.has(l.symbol) ? 0 : 1), leaves = g.leaves().sort((a, b) => front(a) - front(b)), fixed = this.view.fixed === 'book';
    $('galEmpty').classList.toggle('off', leaves.length > 0);
    $('galDetail').classList.toggle('off', !leaves.length);
    const foot = leaves.length + '|' + g.kept + L('', ' ');
    if (foot !== this.footKey) {
      this.footKey = foot;
      const count = leaves.length === 1 ? L('Ein Symbol', 'One symbol') : L(`${leaves.length} Symbole`, `${leaves.length} symbols`);
      const kept = !g.kept ? '' : g.kept === 1 ? L(' · eine Lieblingszeichnung', ' · one favourite') : L(` · ${g.kept} Lieblingszeichnungen`, ` · ${g.kept} favourites`);
      $('bookCount').textContent = leaves.length ? count + kept : '';
      $('bookLatest').textContent = leaves.length ? L('Über das Blatt fahren: durch die Generationen.', 'Move across the sheet: through the generations.') : '';
    }
    if (!leaves.length) { this.grid.innerHTML = ''; this.key = null; return; }
    if (!this.pick || !g.drawn.has(this.pick)) { this.choose(leaves[0].symbol); if (fixed) this.led = true, this.at = 1e9; }
    this.tiles(leaves);

    const sheets = g.sheets(this.pick), n = sheets.length;
    this.play += dt;
    if (this.lead != null && n > 1) {
      this.led = true;
      this.at += (this.lead * (n - 1) - this.at) * Math.min(1, dt * 14);
    } else if (!this.led) {
      // Just chosen: the story plays once from its first sheet to its latest and rests there.
      this.at = (n - 1) * smooth(clamp((this.play - .5) / clamp(.4 * n, 1.4, 5), 0, 1));
    }
    this.at = clamp(this.at, 0, n - 1);
    const shown = Math.round(this.at), a = Math.floor(this.at), b = Math.min(n - 1, a + 1), part = this.at - a;
    const sheet = sheets[shown], kept = g.isFavourite(this.pick, sheet.g), star = STARS.get('sym.' + this.pick);

    // The large sheet takes the room it gets: beside the small ones, or above them on an upright screen.
    const upright = h > w * 1.15, area = this.root.clientHeight, room = this.root.clientWidth;
    this.root.classList.toggle('upright', upright);
    const wide = upright ? room : clamp(w * .4, 250, 480), side = Math.round(upright ? Math.min(wide, area * .36) : Math.max(110, Math.min(wide, area - 170)));
    const dpr = Math.min(window.devicePixelRatio || 1, 2), tall = side + 26;
    if (this.side !== side || this.dpr !== dpr || this.wide !== wide) {
      this.side = side; this.dpr = dpr; this.wide = wide;
      $('galDetail').style.width = upright ? '' : wide + 'px';
      this.canvas.style.width = side + 'px'; this.canvas.style.height = tall + 'px';
      this.canvas.width = side * dpr; this.canvas.height = tall * dpr;
    }
    const ctx = this.ctx, over = this.over ? 1 : 0;
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    ctx.clearRect(0, 0, side, tall);
    ctx.beginPath();
    if (ctx.roundRect) ctx.roundRect(.5, .5, side - 1, side - 1, side * .035); else ctx.rect(.5, .5, side - 1, side - 1);
    ctx.fillStyle = over ? 'rgba(15,27,50,.94)' : 'rgba(11,19,38,.92)'; ctx.fill();
    ctx.lineWidth = 1; ctx.strokeStyle = kept ? rgba(GOLD, .55) : rgba(mix(FRAME, AQUA, over * .6), .7); ctx.stroke();
    const tint = star ? tintOf(star.group) : IVORY, ink = mix(kept ? mix(tint, GOLD, .5) : tint, WHITE, .4);
    const strokes = a === b || part < .001 ? this.draftOf(this.pick, sheets[a]) : between(this.draftOf(this.pick, sheets[a]), this.draftOf(this.pick, sheets[b]), part);
    const unit = side / 27, pen = clamp(side / 150, 1.5, 3.2), mid = side / 2;
    ctx.lineCap = 'round'; ctx.lineJoin = 'round'; ctx.lineWidth = pen;
    for (const s of strokes) {
      if (s.ink <= 0) continue;
      const p = s.points;
      ctx.beginPath();
      if (p.length === 2) { ctx.fillStyle = rgba(ink, s.ink); ctx.arc(mid + p[0] * unit, mid - p[1] * unit, pen * 1.2, 0, 6.2832); ctx.fill(); continue; }
      ctx.moveTo(mid + p[0] * unit, mid - p[1] * unit);
      for (let i = 2; i < p.length; i += 2) ctx.lineTo(mid + p[i] * unit, mid - p[i + 1] * unit);
      ctx.strokeStyle = rgba(ink, s.ink); ctx.stroke();
    }
    const mark = (x, y, size, light) => {   // a small gold mark: this sheet is kept as a favourite
      const glow = ctx.createRadialGradient(x, y, 0, x, y, size * 2.6);
      glow.addColorStop(0, rgba(GOLD, .3 * light)); glow.addColorStop(1, rgba(GOLD, 0));
      ctx.fillStyle = glow; ctx.beginPath(); ctx.arc(x, y, size * 2.6, 0, 6.2832); ctx.fill();
      ctx.fillStyle = rgba(GOLD, light); ctx.beginPath(); ctx.moveTo(x - size, y); ctx.lineTo(x, y - size); ctx.lineTo(x + size, y); ctx.lineTo(x, y + size); ctx.fill();
    };
    if (kept) mark(side - 20, 20, 6, 1);
    // The row of its sheets: a point for each, the favourites in gold, the one shown bright.
    for (let k = 0; k < n; k++) {
      const x = n > 1 ? side * .1 + side * .8 * k / (n - 1) : mid, near = Math.max(0, 1 - Math.abs(this.at - k));
      if (g.isFavourite(this.pick, sheets[k].g)) mark(x, side + 14, 3 + 1.5 * near, .6 + .4 * near);
      else { ctx.fillStyle = rgba(mix(GRAY, WHITE, near), .45 + .55 * near); ctx.beginPath(); ctx.arc(x, side + 14, 1.8 + 1.8 * near, 0, 6.2832); ctx.fill(); }
    }

    // What this sheet is.
    const textKey = this.pick + '#' + sheet.g + kept + sheets.at(-1).g + L('', ' ');
    if (textKey === this.textKey) return;
    this.textKey = textKey;
    const count = sheets.at(-1).g;
    $('galHead').textContent = `Generation ${sheet.g}`;
    $('galHead').classList.toggle('kept', kept);
    $('galKeep').classList.toggle('active', kept);
    $('galKeep').title = kept ? L('Nicht mehr bewahren', 'Let it go again') : L('Als Lieblingszeichnung bewahren', 'Keep as a favourite');
    $('galName').textContent = (star ? str(star.title) : this.pick) + (count > 1 ? L(` · ${count}-mal gezeichnet`, ` · drawn ${count} times`) : '');
    const who = [sheet.who && str(sheet.who), sheet.path && str(sheet.path), sheet.cycle > 0 && L(`Zyklus ${sheet.cycle}`, `cycle ${sheet.cycle}`)].filter(Boolean).join(' · ');
    $('galWho').textContent = who;
    $('galLine').textContent = sheet.line && str(sheet.line) ? L(`„${sheet.line.de}“`, `“${sheet.line.en}”`) : '';
    $('galWhen').textContent = when(sheet.at);
  }
}
