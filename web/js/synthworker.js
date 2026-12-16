// Computes the effects beside the page (a Web Worker), so that the page never stalls while they are made.
// Sends every one back as soon as it is ready, in the order of ORDER (see effects.js and audio.js).
import { ORDER, make } from './effects.js';

for (const job of ORDER) {
  const data = make(job);
  postMessage({ job, data }, [data.buffer]);
}
