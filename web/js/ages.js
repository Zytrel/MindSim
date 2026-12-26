// What the age of a life lets it say and draw. A baby only babbles and scribbles, a child speaks its first words
// and draws clumsily, a young person speaks in simple sentences with a hand that is nearly sure, and from
// adulthood on a life speaks fluently and shows every symbol as it is. This holds however far the world around
// it has come: what a reality has reached is the upper limit, the age decides how much of it can already be
// heard and seen. The same in the Windows version (Gui/Ages.cs).
import { txt } from './lang.js';
import { LIMITS } from './lifepaths.js';

/** The stages of speech: 0 first sounds, 1 babble, 2 first words, 3 simple sentences, 4 fluent. */
export const BABBLE = 1, FIRST_WORDS = 2, SENTENCES = 3, FLUENT = 4;

/** The names of those stages. */
export const STAGES = [txt('erste Laute', 'first sounds'), txt('Gebrabbel', 'babble'), txt('erste Worte', 'first words'),
  txt('einfache Sätze', 'simple sentences'), txt('fließend', 'fluent')];

const clamp = (x, a, b) => Math.min(b, Math.max(a, x));

// The same chance as in book.js (kept here so that the model does not depend on the book).
function chance(name, salt = 0) {
  let h = (2166136261 + salt * 97) >>> 0;
  for (let k = 0; k < name.length; k++) h = Math.imul(h ^ name.charCodeAt(k), 16777619) >>> 0;
  h ^= h >>> 15; h = Math.imul(h, 2246822519) >>> 0; h ^= h >>> 13;
  return (h & 0xffff) / 65536;
}

/**
 * How a life speaks when it has lived this much of its span (0 to 1): first sounds and then babble as a baby,
 * first words in childhood, simple sentences in youth, fluent from adulthood on.
 */
export const stage = (lived) =>
  lived < LIMITS[0] * .4 ? 0 : lived < LIMITS[0] ? BABBLE : lived < LIMITS[1] ? FIRST_WORDS : lived < LIMITS[2] ? SENTENCES : FLUENT;

/**
 * How sure the hand of a life is when it has lived this much of its span, from a scribble (near 0) to the symbol
 * as it is (1, from adulthood on). It grows within every phase and takes a step at each new one.
 */
export function hand(lived) {
  const between = (from, to, x, a, b) => from + (to - from) * clamp((x - a) / (b - a), 0, 1);
  return lived < LIMITS[0] ? between(.04, .16, lived, 0, LIMITS[0])
    : lived < LIMITS[1] ? between(.26, .56, lived, LIMITS[0], LIMITS[1])
    : lived < LIMITS[2] ? between(.66, .92, lived, LIMITS[1], LIMITS[2]) : 1;
}

/**
 * A line as a life at this stage of speech can say it. Babble has no words at all (it is the same in both
 * languages), first words keep the two or three words that carry the line, and from simple sentences on the line
 * stays as it is. The symbol the line pointed to stays with it ("symbolOf" finds it): what happened is the same,
 * only the words for it are missing. "key" names the moment, so that the same moment always sounds the same.
 */
export function say(line, at, key, symbolOf = null) {
  if (at >= SENTENCES || line.early > 0) return line;
  const motif = line.motif || symbolOf?.(line) || undefined;
  let said;
  if (at <= BABBLE) { const sounds = babbled(key, at === 0); said = txt(sounds, sounds); said.early = BABBLE; }
  else { said = txt(words(line.de, false, key), words(line.en, true, key)); said.early = FIRST_WORDS; }
  if (motif) said.motif = motif;
  return said;
}

const VOWELS = 'aeiou', STARTS = 'bdgmnptlwj', BREATHS = ['', '', 'h', 'm', 'ng', 'g'];

/** The sounds of a baby: at first one long sound, later one to three words of repeated syllables. */
export function babbled(key, first) {
  let at = 0, sounds = '';
  const dice = (sides) => Math.min(sides - 1, Math.floor(chance(key, 900 + at++) * sides));
  if (first) {
    sounds = BREATHS[dice(BREATHS.length)];
    const vowel = VOWELS[dice(5)];
    sounds += vowel.repeat(2 + dice(3));
    if (dice(2) === 0) sounds += 'h';
  } else {
    const count = 1 + dice(3);
    for (let w = 0; w < count; w++) {
      if (w > 0) sounds += ' ';
      const start = STARTS[dice(STARTS.length)], vowel = VOWELS[dice(5)], times = 1 + dice(3);
      for (let t = 0; t < times; t++) sounds += start + (dice(4) === 0 ? VOWELS[dice(5)] : vowel);
    }
  }
  return sounds[0].toUpperCase() + sounds.slice(1);
}

// Words that carry nothing by themselves: a child leaves them out.
const SMALL_DE = new Set((
  'der die das den dem des ein eine einen einem einer eines und oder aber in im an am auf aus bei beim mit nach von vom vor zu zum zur ' +
  'für über unter um durch gegen ohne bis ins ans aufs ist sind war wird werden wurde hat haben sich es er sie man nicht kein keine keinen ' +
  'noch schon nur auch so wie als dass doch mal sehr ganz mehr wieder endlich plötzlich sein seine seinen seinem seiner ihr ihre ihren ' +
  'ihrem ihrer dieser diese dieses jemand jemanden jemandem etwas nichts alles alle allen was wer wo da dann wenn weil zwischen soll sollen muss müssen darf dürfen kann können will wollen').split(' '));
const SMALL_EN = new Set((
  'the a an and or but in on at to of for from with by into onto over under out up down off is are was were be been being has have had ' +
  'gets get it its he she they them his her their this that these those not no still already only also so as than then very again ' +
  'finally suddenly someone somebody something nothing everything all what who where when there here just too much more between').split(' '));
const EDGES = /^[,.:;!?"„“”‚‘’'…]+|[,.:;!?"„“”‚‘’'…]+$/g;

/** The first words of a child: two or three words of the line that carry something, above all its things. */
export function words(line, english, key) {
  // An event that proved a premonition right carries the thought behind it in brackets: only what happened is said.
  const end = line.indexOf(' (');
  if (end > 0) line = line.slice(0, end);
  const small = english ? SMALL_EN : SMALL_DE;
  const all = line.split(' ').map((w) => w.replace(EDGES, '')).filter((w) => w.length > 0);
  let carrying = all.filter((w) => !small.has(w.toLowerCase()));
  if (carrying.length === 0) carrying = all;
  if (carrying.length === 0) return line;
  let said;
  // German writes its nouns with a capital letter, and a child's first words are above all the things: the
  // first and the last thing of the line, or the one thing and the last other word that carries something.
  const things = english ? [] : all.slice(1).filter((w) => w[0] !== w[0].toLowerCase() && !small.has(w.toLowerCase()));
  const other = things.length === 1 ? carrying.findLast((w) => w !== things[0]) : undefined;
  if (things.length >= 2) said = things[0] + ' ' + things[things.length - 1];
  else if (other !== undefined) said = all.indexOf(other) < all.indexOf(things[0]) ? other + ' ' + things[0] : things[0] + ' ' + other;
  else {
    // Otherwise (and in English, where a thing stands at the end of its words) the last two or three.
    const keep = carrying.length >= 4 ? 2 + (chance(key, 950) < .5 ? 0 : 1) : Math.min(carrying.length, 2);
    said = carrying.slice(Math.max(0, carrying.length - keep)).join(' ');
  }
  return said[0].toUpperCase() + said.slice(1);
}
