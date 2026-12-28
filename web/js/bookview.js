// The book of discoveries on the screen: a sky that fills with stars (see book.js). It lies over the world like the
// proof, the world goes on behind it, and a star that is discovered while the book is open appears at once.
// Mirrors Gui/BookView.cs.
import { L, str } from './lang.js';
import { clamp, smooth, hsv } from './gfx.js';
import { SKY, STARS, chance } from './book.js';
import { symbolPaths } from './dreams.js';
import { GalleryView } from './galleryview.js';
import { WishView } from './wishview.js';
import { AsterismView } from './asterismview.js';
import { UniverseView } from './universeview.js';

const FADE = .6;
const MONTHS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];
const two = (n) => String(n).padStart(2, '0');
export const day = (t) => (L('', ' ') ? `${t.getDate()} ${MONTHS[t.getMonth()]} ${t.getFullYear()}` : `${two(t.getDate())}.${two(t.getMonth() + 1)}.${t.getFullYear()}`);
export const when = (t) => `${day(t)}, ${two(t.getHours())}:${two(t.getMinutes())}`;
export const mix = (a, b, t) => a.map((x, k) => x + (b[k] - x) * t);
export const rgba = (c, a) => `rgba(${Math.round(c[0] * 255)},${Math.round(c[1] * 255)},${Math.round(c[2] * 255)},${clamp(a, 0, 1).toFixed(3)})`;
export const IVORY = [.92, .92, .96], GOLD = [1, .88, .745], WHITE = [1, 1, 1];
const GRAY = [.667, .686, .784];
/** The pale colour of a constellation: each has its own, none is loud. */
export const tintOf = (group) => group.tint ??= mix(hsv(chance(group.id, 5) * 360, .42, 1), IVORY, .45);

export class BookView {
  constructor(view) {
    this.view = view;
    this.root = document.getElementById('bookView');
    this.canvas = document.getElementById('bookCanvas');
    this.ctx = this.canvas.getContext('2d');
    this.card = document.getElementById('bookCard');
    this.open = false; this.time = 0; this.newFrom = 0; this.shownCard = null; this.pointer = null;
    document.getElementById('bkClose').onclick = () => this.close();
    // The book has four parts: the sky of the discoveries, the gallery of the drawings (galleryview.js), the wishes
    // (wishview.js) and the constellations from memories (asterismview.js), a second sky on the same canvas.
    this.part = 0;
    this.gallery = new GalleryView(view);
    this.wishes = new WishView(view);
    this.asterisms = new AsterismView(view);
    this.cosmos = new UniverseView(view);   // the fifth part: the personal universe, the sky all of this has made (universeview.js)
    document.getElementById('bkUniverse').onclick = () => this.turnTo(4);
    document.getElementById('bkWishes').onclick = () => this.turnTo(2);
    document.getElementById('bkMemories').onclick = () => { this.time = 0; this.turnTo(3); };
    document.getElementById('bkSky').onclick = () => this.turnTo(0);
    document.getElementById('bkGallery').onclick = () => this.turnTo(1);
    // The mouse shows the card of the star under it; a finger shows it with a tap and puts it away with a tap beside the stars.
    this.root.addEventListener('pointermove', (e) => { if (e.pointerType === 'mouse') this.pointer = { x: e.clientX, y: e.clientY }; });
    this.root.addEventListener('pointerleave', (e) => { if (e.pointerType === 'mouse') this.pointer = null; });
    this.root.addEventListener('pointerdown', (e) => { if (e.pointerType !== 'mouse') this.pointer = { x: e.clientX, y: e.clientY, reach: 26 }; });
  }

  toggle() { if (this.open) this.close(); else this.openView(); }
  /** Turns to a part of the book: 0 the sky, 1 the gallery, 2 the wishes, 3 the constellations from memories, 4 the personal universe. */
  turnTo(part) {
    this.part = part;
    if (part === 0) this.newFrom = this.view.book.seen;
    this.root.classList.toggle('gallery', part === 1 || part === 2 || part === 4);
    document.getElementById('bkSky').classList.toggle('active', part === 0);
    document.getElementById('bkGallery').classList.toggle('active', part === 1);
    document.getElementById('bkWishes').classList.toggle('active', part === 2);
    this.gallery.show(part === 1);
    this.wishes.show(part === 2);
    document.getElementById('bkMemories').classList.toggle('active', part === 3);
    this.asterisms.show(part === 3);
    document.getElementById('bkUniverse').classList.toggle('active', part === 4);
    this.cosmos.show(part === 4);
    this.showCard(null); this.card.classList.add('off');
    this.pointer = null;
    this.relabel();
  }
  openView() {
    const v = this.view;
    if (!v.introDone || v.theses || v.proof || v.afterglow?.open) return;
    v.setHelp(false);
    this.open = true; this.time = 0; this.pointer = null; this.shownCard = null;
    this.newFrom = v.book.seen;
    this.card.classList.add('off');
    this.root.style.display = 'block';
    void this.root.offsetWidth;   // start the transition from the hidden state
    this.root.classList.add('shown');
    clearTimeout(this.fadeTimer);
    this.resize(); this.turnTo(this.part);
  }
  close() {
    if (!this.open) return;
    this.open = false;
    this.root.classList.remove('shown');
    clearTimeout(this.fadeTimer);
    this.fadeTimer = setTimeout(() => { this.root.style.display = 'none'; }, FADE * 1000);
  }
  relabel() {
    const gallery = this.part === 1, wishes = this.part === 2, memories = this.part === 3, cosmos = this.part === 4;
    document.getElementById('bookTitle').textContent = cosmos ? L('Ein persönliches Universum', 'A universe of its own') : gallery ? L('Die Galerie des Geistes', 'The gallery of the Mind') : wishes ? L('Wünsche an den Geist', 'Wishes to the Mind') : memories ? L('Sternbilder aus Erinnerungen', 'Constellations from memories') : L('Das Buch der Entdeckungen', 'The book of discoveries');
    document.getElementById('bookSub').textContent = cosmos ? this.cosmos.about() : gallery ? L('Wie der Geist seine Symbole zeichnen lernt', 'How the Mind learns to draw its symbols') : wishes ? L('Was du dem Geist mitgibst', 'What you give the Mind to take along') : memories ? L('Was die Leben nach Hause gebracht haben', 'What the lives have brought home') : L('Was der Geist zum ersten Mal hervorgebracht hat', 'What the Mind has brought forth for the first time');
    // On a phone the four parts stand side by side under the title, so they are named in one word.
    const short = window.innerWidth <= 620;
    this.short = short;
    document.getElementById('bkSky').textContent = short ? L('Himmel', 'Sky') : L('Der Himmel', 'The sky');
    document.getElementById('bkGallery').textContent = short ? L('Galerie', 'Gallery') : L('Die Galerie', 'The gallery');
    document.getElementById('bkWishes').textContent = short ? L('Wünsche', 'Wishes') : L('Die Wünsche', 'The wishes');
    document.getElementById('bkMemories').textContent = short ? L('Erinnerungen', 'Memories') : L('Die Erinnerungen', 'The memories');
    document.getElementById('bkUniverse').textContent = short ? L('Universum', 'Universe') : L('Das Universum', 'The universe');
    this.cosmos.relabel();
    this.asterisms.footKey = null; this.asterisms.cardKey = null;
    this.gallery.relabel(); this.gallery.footKey = null;
    this.wishes.relabel();
    document.getElementById('bookEmpty').textContent = L('Noch ist der Himmel leer. Was zum ersten Mal geschieht, wird hier ein Stern.', 'The sky is still empty. Whatever happens for the first time becomes a star here.');
    document.getElementById('bkClose').title = L('Schließen', 'Close');
    document.getElementById('bkClose').setAttribute('aria-label', L('Schließen', 'Close'));
    this.footKey = null; this.cardKey = null;
  }
  resize() {
    const dpr = Math.min(window.devicePixelRatio || 1, 2);
    this.w = window.innerWidth; this.h = window.innerHeight;
    this.canvas.width = this.w * dpr; this.canvas.height = this.h * dpr; this.dpr = dpr;
    if (this.short !== undefined && this.short !== (this.w <= 620)) this.relabel();
  }

  /** Where a star of the catalogue lies on the screen. An upright screen shows the sky turned on its side. */
  place(s) {
    return this.upright ? { x: this.midX - s.y * this.scale, y: this.midY + s.x * this.scale } : { x: this.midX + s.x * this.scale, y: this.midY + s.y * this.scale };
  }

  update(dt) {
    if (!this.open && !this.root.classList.contains('shown') && this.root.style.display !== 'block') return;
    const v = this.view, book = v.book, found = book.found, ctx = this.ctx, w = this.w, h = this.h;
    if (this.open) {
      // What a part of the book holds is looked at once that part is shown, not before.
      this.time += dt;
      if (this.part === 0) book.look();
      else {
        // A drawing that arrives while the gallery is open keeps its mark until the gallery is left.
        if (this.part === 1) for (const symbol of book.newDrawings()) this.gallery.fresh?.add(symbol);
        book.lookAt(this.part);
      }
    }
    // A part that holds something new carries the small star of the book's button until it is opened.
    const news = [book.unseen > 0, book.galleryNews, book.wishNews, book.memoryNews, book.universeNews];
    ['bkSky', 'bkGallery', 'bkWishes', 'bkMemories', 'bkUniverse'].forEach((id, k) => {
      const on = news[k] && this.part !== k;
      if (this.marks?.[k] !== on) { (this.marks ??= [])[k] = on; document.getElementById(id).classList.toggle('news', on); }
    });
    const top = w < 620 ? 142 : 92, bottom = 46;
    this.upright = h > w * 1.15;
    this.scale = this.upright ? Math.min(w / 2.0, (h - top - bottom) / 3.5) : Math.min(w / 3.5, (h - top - bottom) / 1.92);
    this.midX = w / 2; this.midY = top + (h - top - bottom) / 2;
    // On a small screen the stars lie closer together, so they are drawn finer.
    const fine = clamp(this.scale / 330, .5, 1);
    ctx.setTransform(this.dpr, 0, 0, this.dpr, 0, 0);
    ctx.clearRect(0, 0, w, h);
    if (this.part === 3) { this.asterisms.update(this); return; }
    if (this.part !== 0) {
      document.getElementById('bookEmpty').classList.add('off');
      this.root.style.cursor = '';
      this.showCard(null);
      if (this.part === 1) this.gallery.update(dt, w, h); else if (this.part === 2) this.wishes.update(); else this.cosmos.update();
      return;
    }
    document.getElementById('bookEmpty').classList.toggle('off', found.length > 0);
    const footKey = found.length + L('', ' ');
    if (footKey !== this.footKey) {
      this.footKey = footKey;
      const count = found.length === 1 ? L('Eine Entdeckung', 'One discovery') : L(`${found.length} Entdeckungen`, `${found.length} discoveries`);
      document.getElementById('bookCount').textContent = found.length ? L(`${count} seit dem ${day(found[0].at)}`, `${count} since ${day(found[0].at)}`) : '';
      document.getElementById('bookLatest').textContent = found.length ? L('Zuletzt: ', 'Latest: ') + str(STARS.get(found.at(-1).id).title) : '';
    }
    if (!found.length) return;

    // How far every star has appeared: the known ones quickly in the order they were found, the new ones after
    // them one by one, and a star that is discovered while the book is open at that very moment.
    const shown = new Map(), now = Date.now(), known = Math.min(this.newFrom, found.length), fixed = v.fixed === 'book';
    found.forEach((d, j) => {
      const delay = j < known ? .15 + Math.min(j * .016, 1.2) : .15 + Math.min(known * .016, 1.2) + .5 + Math.min((j - known) * .22, 3.5);
      shown.set(d, fixed ? 1 : Math.min(smooth(clamp((this.time - delay) / .7, 0, 1)), smooth(clamp((now - d.at.getTime()) / 900, 0, 1))));
    });

    // The lines of the constellations: every star is joined to the nearest earlier one of its kind.
    ctx.lineWidth = 1; ctx.lineCap = 'round';
    for (const [from, to] of book.lines()) {
      const a = STARS.get(from.id), b = STARS.get(to.id), light = Math.min(shown.get(from), shown.get(to));
      if (light <= 0) continue;
      const pa = this.place(a), pb = this.place(b), length = Math.hypot(pb.x - pa.x, pb.y - pa.y);
      if (length < 16 * fine) continue;
      const dx = (pb.x - pa.x) / length * 7 * fine, dy = (pb.y - pa.y) / length * 7 * fine;
      ctx.strokeStyle = rgba(tintOf(a.group), .2 * light);
      ctx.beginPath(); ctx.moveTo(pa.x + dx, pa.y + dy); ctx.lineTo(pb.x - dx, pb.y - dy); ctx.stroke();
    }

    // The name of a constellation appears below it once two of its stars are there.
    ctx.font = '10.5px "Segoe UI", system-ui, sans-serif'; ctx.textAlign = 'center'; ctx.textBaseline = 'top';
    try { ctx.letterSpacing = '3.4px'; } catch (e) { /* older browsers: no spacing */ }
    for (const group of SKY) {
      let light = 0, stars = 0;
      for (const s of group.stars) { const d = book.of(s.id); if (d) { stars++; light = Math.max(light, shown.get(d)); } }
      if (stars < 2 || light <= 0 || group.rare) continue;
      const c = this.place(group.at), below = this.upright ? Math.min(group.radius, .2) : group.radius;
      ctx.fillStyle = rgba(mix(tintOf(group), GRAY, .5), .5 * light);
      const name = str(group.name).toUpperCase(), half = ctx.measureText(name).width / 2 + 12;
      ctx.fillText(name, half * 2 < w ? clamp(c.x, half, w - half) : c.x, c.y + (below + .035) * this.scale);
    }
    try { ctx.letterSpacing = '0px'; } catch (e) { /* see above */ }

    let nearest = null, reach = this.pointer?.reach ?? 15;
    const t = v.viewTime;
    found.forEach((d, j) => {
      const star = STARS.get(d.id), light = shown.get(d);
      if (light <= 0) return;
      const p = this.place(star), fresh = j >= known;
      const rare = star.group.rare, tint = fresh ? mix(tintOf(star.group), GOLD, .6) : rare ? mix(GOLD, IVORY, .45) : tintOf(star.group);
      const twinkle = 1 + .13 * Math.sin(t * (.5 + chance(d.id, 7)) + chance(d.id, 8) * 6.28);
      let size = (2.5 + (fresh ? .5 : 0)) * star.size * (.55 + .45 * light) * (.4 + .6 * fine);
      if (this.pointer && this.open) { const away = Math.hypot(this.pointer.x - p.x, this.pointer.y - p.y); if (away < reach) { reach = away; nearest = d; } }
      const over = this.shownCard === d ? 1 : 0, glow = size * (5.5 + 2 * over) * twinkle * (.5 + .5 * fine);
      const light2 = ctx.createRadialGradient(p.x, p.y, 0, p.x, p.y, glow);
      light2.addColorStop(0, rgba(tint, (.2 + .16 * over + (fresh ? .08 : 0)) * light)); light2.addColorStop(1, rgba(tint, 0));
      ctx.fillStyle = light2; ctx.beginPath(); ctx.arc(p.x, p.y, glow, 0, 6.2832); ctx.fill();
      if (rare) {
        // A quiet light: four fine rays that breathe slowly, and a brighter heart.
        const rays = size * (7 + 1.2 * Math.sin(t * .7 + j) + 2 * over) * (.5 + .5 * fine), ray = mix(tint, WHITE, .5);
        ctx.lineWidth = 1;
        for (const [dx, dy] of [[1, 0], [0, 1]]) {
          ctx.strokeStyle = rgba(ray, .25 * light); ctx.beginPath(); ctx.moveTo(p.x - dx * rays, p.y - dy * rays); ctx.lineTo(p.x + dx * rays, p.y + dy * rays); ctx.stroke();
          ctx.strokeStyle = rgba(ray, .5 * light); ctx.beginPath(); ctx.moveTo(p.x - dx * rays * .45, p.y - dy * rays * .45); ctx.lineTo(p.x + dx * rays * .45, p.y + dy * rays * .45); ctx.stroke();
        }
        size *= 1.25;
      }
      ctx.fillStyle = rgba(mix(tint, WHITE, .55 + .3 * over), light); ctx.beginPath(); ctx.arc(p.x, p.y, size, 0, 6.2832); ctx.fill();
      // A new star is greeted by a ring that widens once and then stays as a faint halo breathing slowly.
      if (fresh) {
        const ring = smooth(clamp(light * 1.4, 0, 1)), breath = .5 + .5 * Math.sin(t * 1.1 + j);
        ctx.strokeStyle = rgba(GOLD, (.16 + .14 * breath) * light); ctx.lineWidth = 1;
        ctx.beginPath(); ctx.arc(p.x, p.y, size + (5.5 + 4 * ring + breath) * fine, 0, 6.2832); ctx.stroke();
      }
    });
    // A tap beside the stars puts the card away; the mouse simply leaves it.
    if (this.pointer?.reach && !nearest) this.pointer = null;
    this.root.style.cursor = nearest ? 'pointer' : '';
    this.showCard(this.open ? nearest : null);
  }

  /** The card of a star: what happened for the first time, the line, the reality and the moment. */
  showCard(d) {
    const key = d ? d.id + L('', ' ') : null;
    if (key !== this.cardKey) {
      this.cardKey = key; this.shownCard = d;
      this.card.classList.toggle('off', !d);
      if (d) {
        const star = STARS.get(d.id), paths = d.id.startsWith('sym.') ? symbolPaths(d.id.slice(4)) : null;
        const sketch = document.getElementById('bookSketch');
        sketch.classList.toggle('off', !paths);
        sketch.innerHTML = paths ? paths.map((p) => (p.length === 2 ? `<circle cx="${p[0]}" cy="${-p[1]}" r=".7"/>`
          : `<path d="M${p.map((n, k) => (k % 2 ? -n : n)).join(' ')}"/>`)).join('') : '';
        sketch.style.color = rgba(mix(tintOf(star.group), WHITE, .35), 1);
        document.getElementById('bookFirst').textContent = star.group.rare ? L('Ein stilles Licht', 'A quiet light') : L('Zum ersten Mal', 'For the first time');
        const meaning = document.getElementById('bookMeaning');
        meaning.textContent = star.meaning ? str(star.meaning) : '';
        meaning.classList.toggle('off', !star.meaning);
        document.getElementById('bookStar').textContent = str(star.title);
        const line = document.getElementById('bookLine');
        line.textContent = d.line && str(d.line) ? L(`„${d.line.de}“`, `“${d.line.en}”`) : '';
        line.classList.toggle('off', !line.textContent);
        const who = [d.who && str(d.who), d.path && str(d.path), d.cycle > 0 && L(`Zyklus ${d.cycle}`, `cycle ${d.cycle}`)].filter(Boolean).join(' · ');
        document.getElementById('bookWho').textContent = who;
        document.getElementById('bookWho').classList.toggle('off', !who);
        document.getElementById('bookWhen').textContent = when(d.at);
      }
    }
    if (!d) return;
    // Beside its star, never over it, and always inside the screen.
    const p = this.place(STARS.get(d.id)), cw = this.card.offsetWidth, ch = this.card.offsetHeight;
    let x = clamp(p.x + 18, 10, this.w - cw - 10), y = p.y + 18;
    if (y + ch > this.h - 10) y = p.y - 18 - ch;
    y = Math.max(10, y);
    if (x < p.x + 18 && Math.abs(p.y - (y + ch / 2)) < ch / 2 + 10) x = Math.max(10, p.x - 18 - cw);
    this.card.style.transform = `translate(${Math.round(x)}px, ${Math.round(y)}px)`;
  }
}
