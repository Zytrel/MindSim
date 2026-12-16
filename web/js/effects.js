// The list of all effects (in the order of Sfx in audio.js) and the order in which they are computed:
// the ones needed first come first. Shared by audio.js and synthworker.js.
import * as S from './synth.js';

export const MAKERS = [S.chime, S.knock, S.birth, S.gather, S.arrive, S.glitch, S.powerOff, () => S.twoNotes(true), () => S.twoNotes(false),
  S.sparkle, S.echo, S.whoosh, S.touch, S.click, S.pluck, S.dim, S.glimmer, S.boom, S.awaken,
  () => S.pad(0, false), () => S.pad(0, true), () => S.pad(1, false), () => S.pad(1, true), () => S.pad(2, false), () => S.pad(2, true)];
export const ORDER = [18, 13, 17, 16, 19, 'ocean', 2, 0, 1, 14, 12, 11, 3, 4, 9, 10, 15, 7, 8, 5, 6, 21, 23, 20, 22, 24];

/** Computes one job of ORDER: an effect, or the sea. */
export const make = (job) => (job === 'ocean' ? S.ocean() : MAKERS[job]());
