// Stable IDs on both sides of the worker boundary. Sound settings live in one bank.
import bank from '../soundbank.json' with { type: 'json' };
import { render, ocean } from './synth.js';

const names = ["Chime","Knock","Birth","Gather","Arrive","Glitch","PowerOff","Sleep","Wake","Sparkle","Echo","Whoosh","Touch","Click","Pluck","Dim","Glimmer","Boom","Awaken","PadI","PadIMinor","PadIV","PadIVMinor","PadV","PadVMinor","Signature","Glass","Strings","Feedback","Light"];
export const Sfx = Object.fromEntries(names.map((name, i) => [name, i]));
export const MAKERS = names.map(name => () => render(name));
export const VOLUME = names.map(name => bank[name].gain);
export const MIN_GAP = names.map(name => bank[name].gap);
export const ORDER = [18, 13, Sfx.Glass, 16, 17, Sfx.Strings, 'ocean', 10, Sfx.Signature, 19, 2, 0, 1, 14, 12, 11, 3, 4, 9, 15, 7, 8, 5, 6, 21, 23, 20, 22, 24, Sfx.Feedback, Sfx.Light];
export const make = job => job === 'ocean' ? ocean() : MAKERS[job]();
/** Interleaved stereo (L R L R ...) into two channels. */
export function split(data) {
  const frames = data.length / 2, l = new Float32Array(frames), r = new Float32Array(frames);
  for (let n = 0; n < frames; n++) { l[n] = data[2 * n]; r[n] = data[2 * n + 1]; }
  return [l, r];
}
