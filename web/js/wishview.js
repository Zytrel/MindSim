// The wishes to the Mind on the screen (see wishes.js): the third part of the book. On the left the wish the Mind
// carries, or the signs to choose the next one from; on the right the wishes that came true, each with the life that
// brought it home and the line it came true in. Mirrors Gui/WishView.cs.
import { L, str } from './lang.js';
import { symbolPaths } from './dreams.js';
import { WISHES, wishOf } from './wishes.js';
import { day, when } from './bookview.js';

const $ = (id) => document.getElementById(id);
const esc = (s) => String(s).replace(/[&<>"']/g, (c) => '&#' + c.charCodeAt(0) + ';');
/** The sign of a wish as a small drawing (the symbol of the catalogue of the dreams). */
const sign = (wish) => {
  const paths = wish && symbolPaths(wish.icon);
  return `<svg viewBox="-15.5 -15.5 31 31" aria-hidden="true">${(paths ?? []).map((p) => (p.length === 2 ? `<circle cx="${p[0]}" cy="${-p[1]}" r=".7"/>`
    : `<path d="M${p.map((n, k) => (k % 2 ? -n : n)).join(' ')}"/>`)).join('')}</svg>`;
};
const says = (t) => L(`„${t.de}“`, `“${t.en}”`);

export class WishView {
  constructor(view) {
    this.view = view;
    this.root = $('wishes');
    this.pick = null; this.over = null; this.key = null;
    const grid = $('wishGrid');
    grid.innerHTML = WISHES.map((w) => `<button class="wish-sign" data-wish="${w.id}">${sign(w)}</button>`).join('');
    grid.addEventListener('click', (e) => {
      const b = e.target.closest('[data-wish]');
      if (!b) return;
      this.pick = this.pick === b.dataset.wish ? null : b.dataset.wish;
    });
    // The sentence of the sign under the mouse (a finger chooses a sign to read it).
    grid.addEventListener('pointerover', (e) => { if (e.pointerType === 'mouse') this.over = e.target.closest('[data-wish]')?.dataset.wish ?? null; });
    grid.addEventListener('pointerleave', () => { this.over = null; });
    $('wishGive').onclick = () => { if (this.pick && this.wishes.give(this.pick)) { this.pick = null; this.view.book.keep(true); } };
    $('wishBack').onclick = () => { this.wishes.letGo(); this.view.book.keep(true); };
  }

  get wishes() { return this.view.book.wishes; }

  show(on) {
    this.root.classList.toggle('off', !on);
    // A wish that came true since the last look carries the small star while the wishes are shown.
    if (on) { this.pick = null; this.over = null; this.key = null; this.listKey = null; this.newFrom = this.view.book.wishesSeen; $('wishList').scrollTop = 0; }
  }
  relabel() {
    $('wishIntro').textContent = L('Wähle ein Zeichen. Der Geist nimmt den Wunsch mit: Was zu ihm passt, geschieht von nun an ein wenig öfter. Wann, wo und in welcher Form er sich erfüllt, bleibt offen.',
      'Choose a sign. The Mind takes the wish along: what fits it happens a little more often from now on. When, where and in which form it comes true stays open.');
    $('wishGive').textContent = L('Dem Geist mitgeben', 'Give it to the Mind');
    $('wishBack').textContent = L('Wunsch zurücknehmen', 'Take the wish back');
    $('wishOpen').textContent = L('Wann, wo und in welcher Form er sich erfüllt, bleibt offen. Vielleicht erfüllt er sich in einer ganz anderen Realität.',
      'When, where and in which form it comes true stays open. It may come true in quite another reality.');
    $('wishCameHead').textContent = L('Erfüllte Wünsche', 'Wishes that came true');
    $('wishNone').textContent = L('Noch hat sich kein Wunsch erfüllt. Ein Wunsch erfüllt sich, wenn ein Leben ihn als sein stärkstes Erlebnis zum Geist nach Hause bringt.',
      'No wish has come true yet. A wish comes true when a life brings it home to the Mind as its strongest experience.');
    for (const b of $('wishGrid').children) { const t = says(wishOf(b.dataset.wish).text); b.title = t; b.setAttribute('aria-label', t); }
    this.key = null;
  }

  update() {
    const w = this.wishes, c = w.carried, came = w.granted, lives = w.livesSince;
    // Only what has changed is written anew.
    const key = [c?.id, c && lives, came.length, this.pick, this.over, L('', ' ')].join('|');
    if (key === this.key) return;
    const list = came.length + '|' + L('', ' ');
    this.key = key;
    $('wishHead').textContent = c ? L('Der Geist trägt deinen Wunsch', 'The Mind carries your wish') : L('Ein Wunsch für den Geist', 'A wish for the Mind');
    $('wishChoose').classList.toggle('off', !!c);
    $('wishCarried').classList.toggle('off', !c);
    if (c) {
      const wish = wishOf(c.id);
      if (this.signOf !== c.id) { this.signOf = c.id; $('wishSign').innerHTML = sign(wish); }
      $('wishText').textContent = wish ? says(wish.text) : c.id;
      $('wishSince').textContent = L(`Mitgegeben am ${when(c.at)}`, `Given on ${when(c.at)}`)
        + (lives === 1 ? L(' · seitdem ist ein Leben zurückgekehrt', ' · one life has returned since') : lives > 1 ? L(` · seitdem sind ${lives} Leben zurückgekehrt`, ` · ${lives} lives have returned since`) : '');
    } else {
      this.signOf = null;
      const shown = wishOf(this.over ?? this.pick ?? '');
      $('wishSays').textContent = shown ? says(shown.text) : L('Jedes Zeichen ist ein Wunsch.', 'Every sign is a wish.');
      $('wishSays').classList.toggle('none', !shown);
      $('wishGive').classList.toggle('off', !wishOf(this.pick ?? ''));
      for (const b of $('wishGrid').children) b.classList.toggle('chosen', b.dataset.wish === this.pick);
    }
    $('bookCount').textContent = !came.length ? '' : came.length === 1 ? L('Ein Wunsch hat sich erfüllt', 'One wish has come true') : L(`${came.length} Wünsche haben sich erfüllt`, `${came.length} wishes have come true`);
    $('bookLatest').textContent = '';
    if (list === this.listKey) return;
    this.listKey = list;
    $('wishNone').classList.toggle('off', came.length > 0);
    // The wishes that came true, the latest first.
    $('wishList').innerHTML = came.toReversed().map((g, k) => {
      const wish = wishOf(g.id);
      const who = [g.who && str(g.who), g.path && str(g.path), g.cycle > 0 && L(`Zyklus ${g.cycle}`, `cycle ${g.cycle}`)].filter(Boolean).join(' · ');
      const after = g.lives === 1 ? L('nach einem Leben', 'after one life') : L(`nach ${g.lives} Leben`, `after ${g.lives} lives`);
      return `<article><div class="wish-sign came${came.length - 1 - k >= (this.newFrom ?? came.length) ? ' news' : ''}">${sign(wish)}</div><div><h4>${esc(wish ? str(wish.text) : g.id)}</h4>`
        + (g.line && str(g.line) ? `<p class="line">${esc(says(g.line))}</p>` : '')
        + `<p class="who">${esc(who)}</p><p class="when">${esc(L(`gewünscht am ${day(g.at)} · erfüllt am ${when(g.came)}, ${after}`, `wished on ${day(g.at)} · came true on ${when(g.came)}, ${after}`))}</p></div></article>`;
    }).join('');
  }
}
