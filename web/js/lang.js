// Language: the interface is English by default and can be switched to German with a button.
// Every text that the simulation produces carries both languages, so switching also translates
// what is already in the log. Alien realities speak in a script that no language can translate.

export const lang = { english: true };

/** Picks the text for the current language. */
export const L = (de, en) => (lang.english ? en : de);

/** A text in German and English: { de, en }. */
export const txt = (de, en) => ({ de, en });
export const EMPTY = txt('', '');

/** Shows a text in the active language. */
export const str = (t) => (lang.english ? t.en : t.de);

/** Builds both languages with one template: the function is called once for German and once for English. */
export const both = (f) => txt(f(false), f(true));

/** Data strings are written as "German~English". Without "~" the text is the same in both languages. */
export const pair = (s) => {
  const k = s.indexOf('~');
  return k < 0 ? txt(s, s) : txt(s.slice(0, k), s.slice(k + 1));
};

// ---------------------------------------------------------------------------------------------
// The script of the alien realities. Every word is turned into a word of glyphs, always the same one
// for the same word, so that recurring events look alike, but nothing can be read.
const UPPER = 'ΓΔΘΛΞΠΣΦΨΩЖЯЮЩЂЉЊЏБД';
const LOWER = 'αβγδεζηθλμξπρσφχψωжяюшђљњџбц';
export const GLYPHS = UPPER + LOWER + "'·";
const TAIL = ':,.!?)"';

export function cryptic(s) {
  const out = [];
  for (const word of s.split(' ')) {
    if (!word) continue;
    let end = word.length;
    while (end > 0 && TAIL.includes(word[end - 1])) end--;
    const core = word.slice(0, end), tail = word.slice(end);
    if (core.length === 0) { out.push(tail); continue; }
    let h = 2166136261 >>> 0;
    for (const c of core.toLowerCase()) h = Math.imul((h ^ c.charCodeAt(0)) >>> 0, 16777619) >>> 0;
    const length = Math.min(9, Math.max(2, Math.floor((core.length * 2) / 3) + (h % 3)));
    let w = '';
    for (let k = 0; k < length; k++) {
      h = (Math.imul(h, 1103515245) + 12345) >>> 0;
      const v = h >>> 16;
      if (k === 0) w += UPPER[v % UPPER.length];
      else if (k > 1 && k < length - 1 && v % 11 === 0) w += v % 2 === 0 ? "'" : '·';
      else w += LOWER[v % LOWER.length];
    }
    out.push(w + tail);
  }
  return out.join(' ');
}

/** The same glyphs in both languages. */
export const crypticTxt = (s) => { const c = cryptic(s); return txt(c, c); };

/** Makes a text cryptic unless it already is (cryptic text contains no Latin letters). */
export const ensureCryptic = (t) => (/[a-zA-ZäöüÄÖÜß]/.test(t.de) ? crypticTxt(t.de) : t);
