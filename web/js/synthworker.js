// Computes the effects beside the page (a Web Worker), so that the page never stalls while they are made.
// Sends every one back as soon as it is ready, in the order of ORDER (see effects.js and audio.js).
// The room echo comes first, and every sound arrives already split into left and right,
// so that the page only has to copy it (on phones the interleaving alone stalled the start).
import { ORDER, make, split } from './effects.js';
import { roomEcho } from './synth.js';

for (const job of ['echo', ...ORDER]) {
  const [l, r] = split(job === 'echo' ? roomEcho() : make(job));
  postMessage({ job, l, r }, [l.buffer, r.buffer]);
}
