// The help explains only what has already happened in this world; how to use the app it explains from the start.
// Mirrors Gui/HelpSeen.cs. Most of it the book of discoveries can prove: "after" in help.json names the stars a card
// waits for. What the book has no star for (an eclipse, a blue screen, points in a knot) is noticed here, and the book
// keeps it as its part "help", together with the cards that were looked at: a card that has just come carries the small
// star of everything new, and so does its chapter and the button of the help.
import content from '../help.json' with { type: 'json' };

/** What belongs to the Windows version only (the local AI) is left out here. */
export const chapters = content.chapters.filter((c) => !c.windows).map((c) => ({ ...c, cards: c.cards.filter((k) => !k.windows) }));
const cards = chapters.flatMap((c) => c.cards);

export class HelpBook {
  constructor(book) {
    this.book = book;
    this.met = new Set();      // what has happened, by the names of the cards; "old": this book was filled before it was noticed at all
    this.looked = new Set();   // the cards you have looked at
    this.wasRead = false; this.counted = ''; this.lit = false;
  }
  /** Something the help has a card for has happened. */
  meet(card) { if (!this.met.has(card)) { this.met.add(card); this.book.changes++; } }
  /**
   * Whether what a card explains has happened. "after" holds the proofs, any one of them is enough: a star of the
   * book, "rare.*" for any star that begins so, or something noticed. "a+b" asks for both.
   */
  explains(card) {
    return !card.after || this.met.has(card.id) || card.after.split(' ').some((proof) => proof.split('+').every((what) => this.happened(what)));
  }
  happened(what) {
    return what.endsWith('*') ? this.book.found.some((d) => d.id.startsWith(what.slice(0, -1))) : this.book.has(what) || this.met.has(what);
  }
  /** A card that has come and was not looked at yet. */
  isNew(card) { return !!card.after && !this.looked.has(card.id) && this.explains(card); }
  /** The help holds something new. (Asked in every picture, so it is only counted again after a change.) */
  get news() {
    const now = `${this.book.found.length} ${this.met.size} ${this.looked.size}`;
    if (now !== this.counted) { this.counted = now; this.lit = cards.some((c) => this.isNew(c)); }
    return this.lit;
  }
  look(list) { for (const card of list) if (this.isNew(card)) { this.looked.add(card.id); this.book.changes++; } }

  toJSON() { return { met: [...this.met], looked: [...this.looked] }; }
  read(value) {
    if (!value || typeof value !== 'object') return;
    for (const name of ['met', 'looked'])
      if (Array.isArray(value[name])) for (const id of value[name]) if (typeof id === 'string' && this[name].size < 1000) this[name].add(id);
    this.wasRead = true;
  }
  /**
   * After reading: a book from before this part that has seen a whole life counts as having seen what it has no star
   * for as well, and nothing in the help is new to whoever filled it.
   */
  settle() {
    if (this.wasRead) return;
    if (this.book.has('life.first')) this.met.add('old');
    for (const card of cards) if (this.isNew(card)) this.looked.add(card.id);
  }
}

let watchedAt = -1;
/** What happens in the picture and has a card in the help, but no star in the book. */
export function watchForHelp(v) {
  if (!v.introDone || (v.viewTime >= watchedAt && v.viewTime - watchedAt < .2)) return;
  watchedAt = v.viewTime;
  const help = v.book.help;
  if (v.book.found.length) help.meet('star');
  if (v.flights.length) help.meet('play');
  if (v.duet && v.viewTime - v.duetStart < 6) help.meet('duet');
  if (v.remote >= 150) help.meet('infinity');
  if (v.giftOpen) help.meet('gift');
  for (const b of v.bubbles.values()) {
    const i = b.reality;
    if (b.bluescreen) { help.meet('bluescreen'); continue; }
    if (i.alien) help.meet('alien');
    if (i.rare) help.meet('rare');
    if (i.moments.length) help.meet('sparks');
    if (i.fixation > .35) help.meet('knot');
    if (i.fork) help.meet('decision');
    if (b.figureFade > 0 && b.figureAge < 4) help.meet('figure');
    if (b.shadow > .5) help.meet('eclipse');
  }
}
