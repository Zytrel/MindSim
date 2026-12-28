// What the age of a life lets it say and draw. A baby only babbles and scribbles, a child speaks its first words
// and draws clumsily, a young person speaks in simple sentences with a hand that is nearly sure, and from
// adulthood on a life speaks fluently and shows every symbol as it is. This holds however far the world around
// it has come: what a reality has reached is the upper limit, the age decides how much of it can already be
// heard and seen. The same in the Windows version (Gui/Ages.cs).
import own from '../firstwords.json' with { type: 'json' };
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
  // The whole line stays with the memory: the Afterglow lets a child's words become it.
  const whole = txt(bare(line.de), bare(line.en));
  let said;
  if (at <= BABBLE) { const sounds = babbled(key, at === 0); said = txt(sounds, sounds); said.early = BABBLE; }
  else {
    // The first words for the lines of the catalogue a child can meet are written by hand (by the German line), because
    // leaving words out easily turns a line round ("Everyone else is invited" is no "Invited").
    const child = Object.hasOwn(own, whole.de) ? own[whole.de] : null;
    said = child ? txt(child[0], child[1]) : txt(words(whole.de, false), words(whole.en, true));
    said.early = FIRST_WORDS;
  }
  said.whole = whole;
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

/** An event that proved a premonition right carries the thought behind it in brackets: only what happened counts. */
const bare = (line) => { const end = line.indexOf(' ('); return end > 0 ? line.slice(0, end) : line; };

// Words that carry nothing by themselves: a child leaves them out.
const SMALL_DE = new Set((
  'der die das den dem des ein eine einen einem einer eines und oder aber in im an am auf aus ab bei beim mit nach von vom vor zu zum zur ' +
  'für über unter um durch gegen bis ins ans aufs ist sind war wird werden wurde hat haben sich es er sie man ' +
  'noch schon nur auch so wie als dass doch mal sehr ganz mehr wieder endlich plötzlich sein seine seinen seinem seiner ihr ihre ihren ' +
  'ihrem ihrer dieser diese dieses jemand jemanden jemandem etwas was wer wo da dann wenn weil zwischen soll sollen muss müssen darf dürfen kann können will wollen').split(' '));
const SMALL_EN = new Set((
  'the a an and or but in on at to of for from with by into onto over under out up down off is are was were be been being has have had ' +
  'gets get it its he she they them his her their this that these those still already only also so as than then very again ' +
  'finally suddenly someone somebody something what who where when while there here just too much more longer between should would can will does do did').split(' '));
// Words that turn the meaning round: they are never left out.
const TURNS_DE = new Set('nicht kein keine keinen keinem keiner nie niemals niemand niemanden niemandem nichts nirgends ohne kaum fast beinahe statt'.split(' '));
const TURNS_EN = new Set('not no never nobody none nothing nowhere without neither nor cannot hardly almost nearly instead'.split(' '));
const EDGES = /^[,.:;!?"„“”‚‘’'…]+|[,.:;!?"„“”‚‘’'…]+$/g;

/**
 * The first words of a child for any other line: two or three words that carry it, above all its things and what
 * happens to them. Where a word turns the meaning round, it stays, with what it belongs to.
 */
export function words(line, english) {
  const small = english ? SMALL_EN : SMALL_DE, turning = english ? TURNS_EN : TURNS_DE;
  const all = bare(line).split(' ').map((w) => w.replace(EDGES, '')).filter((w) => w.length > 0);
  if (all.length === 0) return line;
  const turns = (w) => turning.has(w.toLowerCase()) || w.endsWith('n’t') || w.endsWith("n't");
  const carrying = [...all.keys()].filter((k) => !small.has(all[k].toLowerCase()) && !turns(all[k]));
  // German: a word right before a thing only says what the thing is like.
  const upper = (w) => w[0] !== w[0].toLowerCase();
  const describes = (k) => !english && k > 0 && k + 1 < all.length && upper(all[k + 1]) && !upper(all[k]) && 'enrsm'.includes(all[k].at(-1));
  const said = new Set();
  const turn = all.findIndex(turns);
  const things = english ? [] : carrying.filter((k) => k > 0 && upper(all[k]));
  if (turn >= 0) {
    said.add(turn);
    let next = turn + 1;
    if (next < all.length && ['mehr', 'longer', 'more', 'one'].includes(all[next].toLowerCase())) said.add(next++);
    // What it belongs to: up to two words right behind it, or the next one, and the word or two before it.
    const behind = carrying.filter((k) => k >= next && (k === next || !describes(k))), before = carrying.filter((k) => k < turn);
    for (const k of behind.slice(0, behind.length > 1 && behind[1] === behind[0] + 1 ? 2 : 1)) said.add(k);
    for (const k of before.slice(-(behind.length === 0 ? 2 : 1))) said.add(k);
    if (before.length === 0) for (const k of behind.slice(0, english ? 3 : 2)) said.add(k);
  } else if (carrying.length === 0) for (let k = 0; k < Math.min(3, all.length); k++) said.add(k);
  else if (things.length > 0) {
    // German writes its nouns with a capital letter: the first and the last thing, and what happens.
    said.add(things[0]); said.add(things.at(-1));
    const happens = carrying.findLast((k) => !things.includes(k) && k > 0 && !describes(k)) ?? carrying.findLast((k) => !things.includes(k));
    if (happens !== undefined) said.add(happens);
  } else { said.add(carrying[0]); for (const k of carrying.slice(-2)) said.add(k); }
  const text = [...said].sort((a, b) => a - b).map((k) => all[k]).join(' ');
  return text[0].toUpperCase() + text.slice(1);
}
