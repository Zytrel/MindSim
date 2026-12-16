// The sounds of MindSim are not recordings: every one is computed here from sine waves, filtered noise and
// a plucked string, so the program needs no sound files. A line-by-line copy of Gui/Synth.cs of the desktop
// version, so both versions sound alike. All sounds are tuned to D major pentatonic (D E F# A B).
export const RATE = 44100;
const TAU = Math.PI * 2;

/** Deterministic noise (xorshift), so that every start sounds the same. */
class Noise {
  constructor(seed) { this.s = seed >>> 0; }
  next() {
    let s = this.s;
    s ^= s << 13; s >>>= 0; s ^= s >>> 17; s ^= s << 5; s >>>= 0;
    this.s = s;
    return (s / 4294967296) * 2 - 1;
  }
}

/** State-variable filter: low, band and high pass of the same signal. */
class Filter {
  constructor() { this.l = 0; this.b = 0; this.low = 0; this.band = 0; this.high = 0; }
  run(input, cutoff, damping) {
    const f = 2 * Math.sin((Math.PI * Math.min(cutoff, RATE / 6)) / RATE);
    this.low = this.l + f * this.b;
    this.high = input - this.low - damping * this.b;
    this.band = this.b + f * this.high;
    this.l = this.low; this.b = this.band;
  }
}

const buffer = (seconds) => new Float32Array(Math.floor(seconds * RATE));
const smooth = (u) => u * u * (3 - 2 * u);
/** A soft attack (seconds) followed by an exponential decay (time constant in seconds). */
const envelope = (t, attack, decay) => (t < 0 ? 0 : t < attack ? smooth(t / attack) : Math.exp(-(t - attack) / decay));

/** A bell or glass tone: partials [ratio to the base frequency, loudness, decay time]. */
function bell(o, start, freq, gain, attack, ...partials) {
  const s0 = Math.floor(start * RATE);
  for (let n = s0; n < o.length; n++) {
    const t = (n - s0) / RATE;
    let v = 0;
    for (const [ratio, amp, decay] of partials) v += amp * Math.sin(TAU * freq * ratio * t) * envelope(t, attack, decay);
    o[n] += v * gain;
  }
}

/** Scales a sound so that its loudest point lies at 0.9, and fades out the last 30 ms without a click. */
function finish(o) {
  let peak = 0;
  for (const v of o) peak = Math.max(peak, Math.abs(v));
  const k = peak > 0 ? 0.9 / peak : 0, fade = Math.min(o.length, Math.floor(0.03 * RATE));
  for (let n = 0; n < o.length; n++) o[n] *= k * (n >= o.length - fade ? (o.length - n) / fade : 1);
  return o;
}

// ---------------------------------------------------------------- the sounds

/** Something good happens: a small glass bell (A5). */
export function chime() { const o = buffer(1.6); bell(o, 0, 880, 1, 0.004, [1, 1, 0.55], [2.0, 0.15, 0.3], [2.756, 0.3, 0.18], [5.404, 0.12, 0.08]); return finish(o); }

/** Something bad happens: a muffled, low knock that sinks a little. */
export function knock() {
  const o = buffer(0.8), noise = new Noise(7), filter = new Filter();
  let phase = 0;
  for (let n = 0; n < o.length; n++) {
    const t = n / RATE, freq = 98 - 12 * smooth(Math.min(1, t / 0.5));
    phase += (TAU * freq) / RATE;
    const tone = (Math.sin(phase) + 0.35 * Math.sin(2 * phase)) * envelope(t, 0.008, 0.22);
    filter.run(noise.next(), 260, 0.7);
    o[n] = tone + 0.6 * filter.low * envelope(t, 0.002, 0.05);
  }
  return finish(o);
}

/** A new reality appears: a soft tone that swells and rises a fifth (G4 to D5). */
export function birth() {
  const o = buffer(1.6);
  let phase = 0;
  for (let n = 0; n < o.length; n++) {
    const t = n / RATE, freq = 392 * (1 + 0.5 * smooth(Math.min(1, t / 0.7)));
    phase += (TAU * freq) / RATE;
    const env = t < 0.35 ? smooth(t / 0.35) : Math.exp(-(t - 0.35) / 0.4);
    const shimmer = 0.18 * Math.sin(4 * phase) * (0.5 + 0.5 * Math.sin(TAU * 7 * t));
    o[n] = (Math.sin(phase) + 0.3 * Math.sin(2 * phase) + shimmer) * env;
  }
  return finish(o);
}

/** A reality has found its result: four quick, rising points of light (D6 E6 F#6 A6). */
export function gather() {
  const o = buffer(1.1), notes = [1174.7, 1318.5, 1480, 1760];
  notes.forEach((f, k) => bell(o, k * 0.09, f, 0.6 + 0.1 * k, 0.003, [1, 1, 0.25], [2, 0.2, 0.1]));
  return finish(o);
}

/** The result arrives at the Mind: a warm D major chord that rings out slowly. */
export function arrive() {
  const o = buffer(3.2), notes = [146.83, 220, 293.66, 369.99, 440];
  notes.forEach((f, k) => {
    bell(o, k * 0.03, f, 1 / (1 + k * 0.25), 0.02, [1, 1, 1.6], [2, 0.2, 0.7]);
    bell(o, k * 0.03, f * 1.003, 0.5 / (1 + k * 0.25), 0.02, [1, 1, 1.4]);
  });
  return finish(o);
}

/** A reality freezes (blue screen): a short, stuttering buzz. */
export function glitch() {
  const o = buffer(0.3), filter = new Filter();
  for (let n = 0; n < o.length; n++) {
    const t = n / RATE, square = Math.sin(TAU * 180 * t) >= 0 ? 1 : -1;
    filter.run(square, 900, 0.5);
    const gate = Math.floor(t / 0.03) % 3 === 1 ? 0.15 : 1;
    o[n] = filter.low * gate * envelope(t, 0.003, 0.12);
  }
  return finish(o);
}

/** The frozen reality goes out like an old tube screen: a tone that drops away. */
export function powerOff() {
  const o = buffer(0.6);
  let phase = 0;
  for (let n = 0; n < o.length; n++) {
    const t = n / RATE, freq = 60 + 840 * Math.exp(-t / 0.09);
    phase += (TAU * freq) / RATE;
    const click = t < 0.0015 ? 1 - t / 0.0015 : 0;
    o[n] = Math.sin(phase) * envelope(t, 0.002, 0.16) + 0.5 * click;
  }
  return finish(o);
}

/** Two soft notes: falling asleep goes down (A4 to E4), waking up goes up. */
export function twoNotes(down) {
  const o = buffer(1.4), a = down ? 440 : 329.63, b = down ? 329.63 : 440;
  bell(o, 0, a, 1, 0.06, [1, 1, 0.5], [3, 0.1, 0.2]);
  bell(o, 0.35, b, 0.9, 0.06, [1, 1, 0.55], [3, 0.1, 0.2]);
  return finish(o);
}

/** Feedback before sleep: a light sprinkle of five high points. */
export function sparkle() {
  const o = buffer(0.9), notes = [1480, 1760, 1318.5, 1975.5, 2349.3];
  notes.forEach((f, k) => bell(o, k * 0.05, f, 1 - k * 0.12, 0.002, [1, 1, 0.12]));
  return finish(o);
}

/** A quantum echo: a wavering tone (D6) that comes back twice, more faintly each time. */
export function echo() {
  const o = buffer(2.4);
  for (let copy = 0; copy < 3; copy++) {
    const start = copy * 0.28, gain = copy === 0 ? 1 : copy === 1 ? 0.5 : 0.25, s0 = Math.floor(start * RATE);
    let phase = 0;
    for (let n = s0; n < o.length; n++) {
      const t = (n - s0) / RATE, vibrato = 1 + 0.015 * Math.min(1, t / 0.8) * Math.sin(TAU * 6 * t);
      phase += (TAU * 1174.7 * vibrato) / RATE;
      const env = t < 0.4 ? smooth(t / 0.4) : Math.exp(-(t - 0.4) / 0.35);
      o[n] += Math.sin(phase) * env * gain;
    }
  }
  return finish(o);
}

/** An interaction flies: a breath of wind that rises. */
export function whoosh() {
  const o = buffer(1.1), noise = new Noise(11), filter = new Filter();
  for (let n = 0; n < o.length; n++) {
    const t = n / RATE, u = t / 1.1;
    filter.run(noise.next(), 400 + 2000 * u * u, 0.35);
    const env = Math.sin(Math.PI * u);
    o[n] = filter.band * env * env;
  }
  return finish(o);
}

/** An interaction hits: a clear glass touch (D6). */
export function touch() { const o = buffer(1.3); bell(o, 0, 1174.7, 1, 0.003, [1, 1, 0.4], [2, 0.25, 0.2], [3.01, 0.1, 0.1]); return finish(o); }

/** A button: a very short, soft tick. */
export function click() {
  const o = buffer(0.07), noise = new Noise(3);
  for (let n = 0; n < o.length; n++) { const t = n / RATE; o[n] = (Math.sin(TAU * 1800 * t) + 0.15 * noise.next()) * Math.exp(-t / 0.012); }
  return finish(o);
}

/** A new phase of life begins: a plucked string (D4), computed like a real string (Karplus-Strong). */
export function pluck() {
  const o = buffer(1.6), noise = new Noise(5), period = Math.floor(RATE / 293.66), line = new Float32Array(period);
  let last = 0;
  for (let k = 0; k < period; k++) { last = 0.5 * last + 0.5 * noise.next(); line[k] = last; }
  for (let n = 0; n < o.length; n++) {
    const k = n % period, next = (k + 1) % period, v = line[k];
    line[k] = 0.996 * 0.5 * (line[k] + line[next]);
    o[n] = v;
  }
  return finish(o);
}

/** Night mode: the light goes down, a tone sinks (A3 to D3). */
export function dim() {
  const o = buffer(1);
  let phase = 0;
  for (let n = 0; n < o.length; n++) {
    const t = n / RATE, freq = 220 - 73 * smooth(Math.min(1, t / 0.6));
    phase += (TAU * freq) / RATE;
    o[n] = (Math.sin(phase) + 0.2 * Math.sin(2 * phase)) * envelope(t, 0.05, 0.35);
  }
  return finish(o);
}

/** Before the supernova: a trembling, high glimmer that grows for almost two seconds. */
export function glimmer() {
  const o = buffer(2.0), noise = new Noise(13), filter = new Filter();
  for (let n = 0; n < o.length; n++) {
    const t = n / RATE, u = Math.min(1, t / 1.8), tremble = 0.6 + 0.4 * Math.sin(TAU * (9 + 4 * u) * t);
    filter.run(noise.next(), 3000, 0.3);
    const fade = t > 1.8 ? Math.max(0, 1 - (t - 1.8) / 0.2) : 1;
    o[n] = (0.5 * Math.sin(TAU * 2349.3 * t) + 0.4 * Math.sin(TAU * 2637 * t) + 0.5 * filter.band) * tremble * u * u * fade;
  }
  return finish(o);
}

/** The supernova: a deep, falling thunder with a rush of noise and a bright shimmer. */
export function boom() {
  const o = buffer(4.0), noise = new Noise(17), low = new Filter(), high = new Filter();
  let phase = 0;
  for (let n = 0; n < o.length; n++) {
    const t = n / RATE, freq = 32 + 23 * Math.exp(-t / 0.6);
    phase += (TAU * freq) / RATE;
    const rumble = Math.sin(phase) * envelope(t, 0.005, 1.2), x = noise.next();
    low.run(x, 80 + 220 * Math.exp(-t / 0.8), 0.6);
    high.run(x, 2000, 0.4);
    o[n] = 0.9 * rumble + 0.6 * low.low * envelope(t, 0.004, 1.8) + 0.15 * high.band * envelope(t, 0.003, 0.6);
  }
  // Afterglow: a few faint points of light in the pentatonic scale, fewer and fewer.
  const notes = [1174.7, 1318.5, 1480, 1760, 1975.5, 2349.3];
  for (let k = 0; k < 14; k++) bell(o, 0.3 + 3 * Math.pow(k / 14, 1.4), notes[(k * 5 + 2) % notes.length], 0.08 * (1 - k / 16), 0.003, [1, 1, 0.3]);
  return finish(o);
}

/** The Mind is there: a broad, slowly swelling D major chord. */
export function awaken() {
  const o = buffer(4.5), notes = [146.83, 220, 293.66, 369.99, 440, 659.25];
  notes.forEach((f, k) => {
    bell(o, 0, f, 1 / (1 + k * 0.3), 0.25, [1, 1, 2.5], [2, 0.15, 1.2]);
    bell(o, 0, f * 0.997, 0.5 / (1 + k * 0.3), 0.25, [1, 1, 2.3]);
  });
  return finish(o);
}

// ---------------------------------------------------------------- the quiet background

/** The notes of the drone: D2, A2, D3, each played twice, slightly detuned, so that they beat slowly. */
export const DRONE_NOTES = [73.42, 110, 146.83];
export const DRONE_GAINS = [0.025, 0.018, 0.012];
/** The third above the drone: major (F#3) when the realities feel good, minor (F3) when they don't. */
export const MAJOR_THIRD = 185, MINOR_THIRD = 174.61;
/** Every reality sings a very quiet note of its own, chosen by its color, from two octaves of D major pentatonic. */
export const VOICE_NOTES = [293.66, 329.63, 369.99, 440, 493.88, 587.33, 659.25, 739.99, 880];
export const voiceNote = (hue) => VOICE_NOTES[Math.floor((hue / 360) * VOICE_NOTES.length) % VOICE_NOTES.length];
