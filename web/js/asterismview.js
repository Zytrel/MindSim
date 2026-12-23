// The constellations from memories on the screen (see asterisms.js): the fourth part of the book, a sky of its own,
// drawn on the canvas of the book. A memory that has found its place is a single star; when the last one of its
// constellation has come, the stars are joined and the name appears below them. Nothing shows what is still missing.
// Mirrors Gui/AsterismView.cs.
import { L, str } from './lang.js';
import { clamp, smooth, hsv } from './gfx.js';
import { chance } from './book.js';
import { asterismOf } from './asterisms.js';
import { day, when, mix, rgba, IVORY, GOLD, WHITE } from './bookview.js';

const $ = (id) => document.getElementById(id);
const GRAY = [.667, .686, .784];
/** The pale colour of an asterism: each has its own, none is loud. */
const tintOf = (a) => a.tint ??= mix(hsv(chance(a.id, 5) * 360, .38, 1), IVORY, .4);

export class AsterismView {
  constructor(view) { this.view = view; this.newFrom = 0; this.shown = null; this.cardKey = null; }

  get memories() { return this.view.book.memories; }
  /** The part is opened: what came since the last look is new. */
  show(on) {
    if (on) { this.newFrom = this.memories.seen; this.cardKey = null; this.shown = null; }
  }

  /** Draws the sky. bv: the view of the book (its canvas, its scale and its pointer). */
  update(bv) {
    const v = this.view, m = this.memories, all = m.stars, ctx = bv.ctx, w = bv.w, t = v.viewTime, fixed = v.fixed === 'book';
    const fine = clamp(bv.scale / 330, .5, 1);
    if (bv.open) m.look();
    const empty = $('bookEmpty');
    empty.classList.toggle('off', all.length > 0);
    const formedList = m.formedList(), latest = formedList.at(-1);
    const footKey = all.length + '|' + formedList.length + L('', ' ');
    if (footKey !== this.footKey) {
      this.footKey = footKey;
      empty.textContent = L('Noch ist dieser Himmel leer. Manche Erinnerung, die ein Leben nach Hause bringt, findet hier ihren Platz, und was zusammengehört, fügt sich mit der Zeit zu einem Sternbild.',
        'This sky is still empty. Some of the memories that lives bring home find their place here, and what belongs together joins into a constellation in time.');
      const count = all.length === 1 ? L('Eine Erinnerung', 'One memory') : L(`${all.length} Erinnerungen`, `${all.length} memories`), n = formedList.length;
      $('bookCount').textContent = !all.length ? '' : L(`${count} seit dem ${day(all[0].at)}`, `${count} since ${day(all[0].at)}`)
        + (!n ? '' : n === 1 ? L(' · ein Sternbild', ' · one constellation') : L(` · ${n} Sternbilder`, ` · ${n} constellations`));
      $('bookLatest').textContent = latest ? L('Zuletzt: ', 'Latest: ') + str(latest.name) : '';
    }
    if (!all.length) { this.card(bv, null); return; }

    // How far every star has appeared: the known ones quickly, the new ones after them one by one.
    const now = Date.now(), known = Math.min(this.newFrom, all.length);
    const stars = all.map((r, j) => {
      const a = asterismOf(r.of);
      if (!a || r.part >= a.parts.length) return null;
      const delay = j < known ? .15 + Math.min(j * .03, 1.2) : .15 + Math.min(known * .03, 1.2) + .5 + Math.min((j - known) * .3, 3.5);
      const light = fixed ? 1 : Math.min(smooth(clamp((bv.time - delay) / .7, 0, 1)), smooth(clamp((now - r.at.getTime()) / 900, 0, 1)));
      return { r, j, a, light, p: bv.place(a.place(r.part, r.seed)), fresh: j >= known };
    }).filter(Boolean);

    // An asterism that has formed: its stars are joined in the order its memories came, and its name stands below.
    ctx.lineCap = 'round'; ctx.lineWidth = 1.2;
    ctx.font = '10.5px "Segoe UI", system-ui, sans-serif'; ctx.textAlign = 'center'; ctx.textBaseline = 'top';
    for (const a of formedList) {
      const mine = stars.filter((s) => s.a === a).sort((x, y) => x.r.part - y.r.part), fresh = mine.some((s) => s.fresh);
      const whole = Math.min(...mine.map((s) => s.light));
      // The lines are drawn once all its stars are there, one after the other.
      const drawn = fixed ? 1 : fresh ? smooth(clamp((bv.time - 3.2) / 2.4, 0, 1)) : smooth(clamp((bv.time - 1.6) / 1.6, 0, 1));
      const tint = fresh ? mix(tintOf(a), GOLD, .5) : tintOf(a);
      for (let k = 1; k < mine.length; k++) {
        const pa = mine[k - 1].p, pb = mine[k].p, length = Math.hypot(pb.x - pa.x, pb.y - pa.y);
        const part = clamp(drawn * (mine.length - 1) - (k - 1), 0, 1) * whole;
        if (part <= 0 || length < 18 * fine) continue;
        const dx = (pb.x - pa.x) / length, dy = (pb.y - pa.y) / length, from = { x: pa.x + dx * 8 * fine, y: pa.y + dy * 8 * fine }, reach = (length - 16 * fine) * part;
        ctx.strokeStyle = rgba(tint, .55);
        ctx.beginPath(); ctx.moveTo(from.x, from.y); ctx.lineTo(from.x + dx * reach, from.y + dy * reach); ctx.stroke();
      }
      const lowest = Math.max(...mine.map((s) => s.p.y)), name = str(a.name).toUpperCase();
      try { ctx.letterSpacing = '3.4px'; } catch (e) { /* older browsers: no spacing */ }
      const half = ctx.measureText(name).width / 2 + 12, x = bv.place(a.at).x;
      ctx.fillStyle = rgba(mix(tint, GRAY, .3), .78 * whole * drawn);
      ctx.fillText(name, half * 2 < w ? clamp(x, half, w - half) : x, lowest + 16 * (.5 + .5 * fine));
      try { ctx.letterSpacing = '0px'; } catch (e) { /* see above */ }
    }

    let nearest = null, reach = bv.pointer?.reach ?? 15;
    for (const s of stars) {
      const { r, a, p, light, fresh, j } = s;
      if (light <= 0) continue;
      const joined = m.formed(a), key = a.id + r.part, tint = fresh ? mix(tintOf(a), GOLD, .6) : tintOf(a);
      const twinkle = 1 + .13 * Math.sin(t * (.5 + chance(key, 7)) + chance(key, 8) * 6.28);
      // A memory that still stands alone is a little smaller and fainter than one in its constellation.
      const size = (joined ? 3.1 : 2.3) * (.8 + .4 * chance(key, 3)) * (.55 + .45 * light) * (.4 + .6 * fine), strong = joined ? 1 : .6;
      if (bv.pointer && bv.open) { const away = Math.hypot(bv.pointer.x - p.x, bv.pointer.y - p.y); if (away < reach) { reach = away; nearest = s; } }
      const over = this.shown === r ? 1 : 0, glow = size * (5.5 + 2 * over) * twinkle * (.5 + .5 * fine);
      const halo = ctx.createRadialGradient(p.x, p.y, 0, p.x, p.y, glow);
      halo.addColorStop(0, rgba(tint, (.2 * strong + .16 * over + (fresh ? .08 : 0)) * light)); halo.addColorStop(1, rgba(tint, 0));
      ctx.fillStyle = halo; ctx.beginPath(); ctx.arc(p.x, p.y, glow, 0, 6.2832); ctx.fill();
      ctx.fillStyle = rgba(mix(tint, WHITE, .5 * strong + .05 + .3 * over), light); ctx.beginPath(); ctx.arc(p.x, p.y, size, 0, 6.2832); ctx.fill();
      if (fresh) {
        const ring = smooth(clamp(light * 1.4, 0, 1)), breath = .5 + .5 * Math.sin(t * 1.1 + j);
        ctx.strokeStyle = rgba(GOLD, (.16 + .14 * breath) * light); ctx.lineWidth = 1;
        ctx.beginPath(); ctx.arc(p.x, p.y, size + (5.5 + 4 * ring + breath) * fine, 0, 6.2832); ctx.stroke();
        ctx.lineWidth = 1.2;
      }
    }
    // A tap beside the stars puts the card away; the mouse simply leaves it.
    if (bv.pointer?.reach && !nearest) bv.pointer = null;
    bv.root.style.cursor = nearest ? 'pointer' : '';
    this.card(bv, bv.open ? nearest : null);
  }

  /** The card of a memory: what it is, the line, the reality and the moment. It uses the card of the book. */
  card(bv, s) {
    const key = s ? s.a.id + s.r.part + this.memories.formed(s.a) + L('', ' ') : null, card = bv.card;
    if (key !== this.cardKey) {
      this.cardKey = key; this.shown = s?.r ?? null; bv.cardKey = 'memory'; bv.shownCard = null;
      card.classList.toggle('off', !s);
      if (s) {
        const { r, a } = s;
        $('bookSketch').classList.add('off'); $('bookMeaning').classList.add('off');
        // Once its constellation has formed, the memory is told with its name; before that it is simply a memory.
        $('bookFirst').textContent = this.memories.formed(a) ? L(`Sternbild ${a.name.de}`, `Constellation ${a.name.en}`) : L('Eine Erinnerung', 'A memory');
        $('bookStar').textContent = str(a.parts[r.part].title);
        const line = $('bookLine');
        line.textContent = r.line && str(r.line) ? L(`„${r.line.de}“`, `“${r.line.en}”`) : '';
        line.classList.toggle('off', !line.textContent);
        const who = [r.who && str(r.who), r.path && str(r.path), r.cycle > 0 && L(`Zyklus ${r.cycle}`, `cycle ${r.cycle}`)].filter(Boolean).join(' · ');
        $('bookWho').textContent = who;
        $('bookWho').classList.toggle('off', !who);
        $('bookWhen').textContent = when(r.at);
      }
    }
    if (!s) return;
    // Beside its star, never over it, and always inside the screen.
    const p = s.p, cw = card.offsetWidth, ch = card.offsetHeight;
    let x = clamp(p.x + 18, 10, bv.w - cw - 10), y = p.y + 18;
    if (y + ch > bv.h - 10) y = p.y - 18 - ch;
    y = Math.max(10, y);
    if (x < p.x + 18 && Math.abs(p.y - (y + ch / 2)) < ch / 2 + 10) x = Math.max(10, p.x - 18 - cw);
    card.style.transform = `translate(${Math.round(x)}px, ${Math.round(y)}px)`;
  }
}
