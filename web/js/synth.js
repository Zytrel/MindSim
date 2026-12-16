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

/**
 * A wide, soft space around a sound (a reverb in the style of Freeverb: six damped echo loops and two diffusers),
 * so that every sound seems to float far away in space. wet: how much of the space is heard.
 */
function space(dry, wet, tail = 2.2) {
  const o = new Float32Array(dry.length + Math.floor(tail * RATE));
  const combs = [1116, 1188, 1277, 1356, 1422, 1491].map((n) => new Float32Array(n));
  const alls = [556, 341].map((n) => new Float32Array(n));
  const store = new Float32Array(combs.length), rev = new Float32Array(o.length);
  let dryPeak = 0, revPeak = 0;
  for (let n = 0; n < o.length; n++) {
    const input = n < dry.length ? dry[n] : 0;
    let sum = 0;
    dryPeak = Math.max(dryPeak, Math.abs(input));
    for (let c = 0; c < combs.length; c++) {
      const buf = combs[c], i = n % buf.length, output = buf[i];
      store[c] = output * 0.6 + store[c] * 0.4; // the walls swallow the highs
      buf[i] = input + store[c] * 0.87;
      sum += output;
    }
    for (let a = 0; a < alls.length; a++) {
      const buf = alls[a], i = n % buf.length, back = buf[i];
      buf[i] = sum + back * 0.5;
      sum = back - sum;
    }
    rev[n] = sum;
    revPeak = Math.max(revPeak, Math.abs(sum));
  }
  const k = revPeak > 0 ? dryPeak / revPeak : 0;
  for (let n = 0; n < o.length; n++) o[n] = (n < dry.length ? dry[n] : 0) * (1 - 0.5 * wet) + rev[n] * k * wet;
  return o;
}

/**
 * Makes a sound dull and distant, as if heard through water: two soft low-pass filters in a row, whose
 * limit sways slowly up and down.
 */
function muffle(o) {
  const first = new Filter(), second = new Filter();
  for (let n = 0; n < o.length; n++) {
    const t = n / RATE, cutoff = 650 + 200 * Math.sin(TAU * 0.6 * t);
    first.run(o[n], cutoff, 1.4);
    second.run(first.low, cutoff, 1.4);
    o[n] = second.low;
  }
}

/** Scales a sound so that its loudest point lies at 0.9, and fades out the last 30 ms without a click. */
function finish(o, wet = 0) {
  if (wet > 0) o = space(o, wet);
  muffle(o);
  let peak = 0;
  for (const v of o) peak = Math.max(peak, Math.abs(v));
  const k = peak > 0 ? 0.9 / peak : 0, fade = Math.min(o.length, Math.floor(0.03 * RATE));
  for (let n = 0; n < o.length; n++) o[n] *= k * (n >= o.length - fade ? (o.length - n) / fade : 1);
  return o;
}

// ---------------------------------------------------------------- the sounds

/** Something good happens: a small, soft bell (A4). */
export function chime() { const o = buffer(1.6); bell(o, 0, 440, 1, 0.03, [1, 1, 0.7], [2, 0.2, 0.35], [3, 0.06, 0.15]); return finish(o, 0.75); }

/** Something bad happens: a soft, low, muffled tone that sinks a little (D3 towards C3). */
export function knock() {
  const o = buffer(1.2);
  let phase = 0;
  for (let n = 0; n < o.length; n++) {
    const t = n / RATE, freq = 146.83 - 16 * smooth(Math.min(1, t / 0.8));
    phase += (TAU * freq) / RATE;
    o[n] = (Math.sin(phase) + 0.2 * Math.sin(2 * phase)) * envelope(t, 0.04, 0.4);
  }
  return finish(o, 0.6);
}

/** A new reality appears: a soft tone that swells slowly and rises a fifth (G3 to D4). */
export function birth() {
  const o = buffer(1.6);
  let phase = 0;
  for (let n = 0; n < o.length; n++) {
    const t = n / RATE, freq = 196 * (1 + 0.5 * smooth(Math.min(1, t / 1.2)));
    phase += (TAU * freq) / RATE;
    const env = t < 0.8 ? smooth(t / 0.8) : Math.exp(-(t - 0.8) / 0.5);
    const shimmer = 0.04 * Math.sin(4 * phase) * (0.5 + 0.5 * Math.sin(TAU * 7 * t));
    o[n] = (Math.sin(phase) + 0.3 * Math.sin(2 * phase) + shimmer) * env;
  }
  return finish(o, 0.8);
}

/** A reality has found its result: four quick, rising points of light (D5 E5 F#5 A5). */
export function gather() {
  const o = buffer(1.1), notes = [587.33, 659.25, 739.99, 880];
  notes.forEach((f, k) => bell(o, k * 0.11, f, 0.6 + 0.1 * k, 0.015, [1, 1, 0.3], [2, 0.1, 0.1]));
  return finish(o, 0.85);
}

/** The result arrives at the Mind: a warm D major chord that rings out slowly. */
export function arrive() {
  const o = buffer(3.2), notes = [146.83, 220, 293.66, 369.99, 440];
  notes.forEach((f, k) => {
    bell(o, k * 0.06, f, 1 / (1 + k * 0.25), 0.12, [1, 1, 1.6], [2, 0.12, 0.7]);
    bell(o, k * 0.06, f * 1.003, 0.5 / (1 + k * 0.25), 0.12, [1, 1, 1.4]);
  });
  return finish(o, 0.7);
}

/** A reality freezes (blue screen): a soft tone that falters for a moment. */
export function glitch() {
  const o = buffer(0.5);
  for (let n = 0; n < o.length; n++) {
    const t = n / RATE, gate = 0.55 + 0.45 * Math.cos(TAU * 14 * t);
    o[n] = (Math.sin(TAU * 220 * t) + 0.3 * Math.sin(TAU * 233 * t)) * gate * envelope(t, 0.03, 0.15);
  }
  return finish(o, 0.6);
}

/** The frozen reality goes out like an old tube screen: a tone that drops away. */
export function powerOff() {
  const o = buffer(0.6);
  let phase = 0;
  for (let n = 0; n < o.length; n++) {
    const t = n / RATE, freq = 70 + 520 * Math.exp(-t / 0.15);
    phase += (TAU * freq) / RATE;
    o[n] = Math.sin(phase) * envelope(t, 0.02, 0.2);
  }
  return finish(o, 0.65);
}

/** Two soft notes: falling asleep goes down (A4 to E4), waking up goes up. */
export function twoNotes(down) {
  const o = buffer(1.4), a = down ? 440 : 329.63, b = down ? 329.63 : 440;
  bell(o, 0, a, 1, 0.12, [1, 1, 0.5], [3, 0.05, 0.2]);
  bell(o, 0.4, b, 0.9, 0.12, [1, 1, 0.55], [3, 0.05, 0.2]);
  return finish(o, 0.75);
}

/** Feedback before sleep: a light sprinkle of five high points. */
export function sparkle() {
  const o = buffer(0.9), notes = [739.99, 880, 659.25, 987.77, 1174.7];
  notes.forEach((f, k) => bell(o, k * 0.07, f, 1 - k * 0.12, 0.01, [1, 1, 0.15]));
  return finish(o, 0.85);
}

/** A quantum echo: a wavering tone (D5) that comes back twice, more faintly each time. */
export function echo() {
  const o = buffer(2.4);
  for (let copy = 0; copy < 3; copy++) {
    const start = copy * 0.28, gain = copy === 0 ? 1 : copy === 1 ? 0.5 : 0.25, s0 = Math.floor(start * RATE);
    let phase = 0;
    for (let n = s0; n < o.length; n++) {
      const t = (n - s0) / RATE, vibrato = 1 + 0.015 * Math.min(1, t / 0.8) * Math.sin(TAU * 6 * t);
      phase += (TAU * 587.33 * vibrato) / RATE;
      const env = t < 0.4 ? smooth(t / 0.4) : Math.exp(-(t - 0.4) / 0.35);
      o[n] += Math.sin(phase) * env * gain;
    }
  }
  return finish(o, 0.7);
}

/** An interaction flies: a breath of wind that rises. */
export function whoosh() {
  const o = buffer(1.1), noise = new Noise(11), filter = new Filter();
  for (let n = 0; n < o.length; n++) {
    const t = n / RATE, u = t / 1.1;
    filter.run(noise.next(), 300 + 1100 * u * u, 0.5);
    const env = Math.sin(Math.PI * u);
    o[n] = filter.band * env * env;
  }
  return finish(o, 0.6);
}

/** An interaction hits: a soft glass touch (D5). */
export function touch() { const o = buffer(1.3); bell(o, 0, 587.33, 1, 0.02, [1, 1, 0.45], [2, 0.12, 0.2]); return finish(o, 0.75); }

/** A button: a very short, soft drop of sound. */
export function click() {
  const o = buffer(0.12);
  for (let n = 0; n < o.length; n++) { const t = n / RATE; o[n] = Math.sin(TAU * 587.33 * t) * envelope(t, 0.006, 0.03); }
  return finish(o, 0.3);
}

/** A new phase of life begins: a soft, low, rounded tone (D3 with a faint D4), like a felt mallet far away. */
export function pluck() {
  const o = buffer(1.6);
  for (let n = 0; n < o.length; n++) {
    const t = n / RATE;
    o[n] = (Math.sin(TAU * 146.83 * t) + 0.3 * Math.sin(TAU * 293.66 * t)) * envelope(t, 0.06, 0.6);
  }
  return finish(o, 0.7);
}

/** Night mode: the light goes down, a tone sinks (A3 to D3). */
export function dim() {
  const o = buffer(1);
  let phase = 0;
  for (let n = 0; n < o.length; n++) {
    const t = n / RATE, freq = 220 - 73 * smooth(Math.min(1, t / 0.6));
    phase += (TAU * freq) / RATE;
    o[n] = (Math.sin(phase) + 0.2 * Math.sin(2 * phase)) * envelope(t, 0.08, 0.35);
  }
  return finish(o, 0.65);
}

/** Before the supernova: a trembling, high glimmer that grows for almost two seconds. */
export function glimmer() {
  const o = buffer(2.0), noise = new Noise(13), filter = new Filter();
  for (let n = 0; n < o.length; n++) {
    const t = n / RATE, u = Math.min(1, t / 1.8), tremble = 0.6 + 0.4 * Math.sin(TAU * (9 + 4 * u) * t);
    filter.run(noise.next(), 1500, 0.3);
    const fade = t > 1.8 ? Math.max(0, 1 - (t - 1.8) / 0.2) : 1;
    o[n] = (0.5 * Math.sin(TAU * 1174.7 * t) + 0.4 * Math.sin(TAU * 1318.5 * t) + 0.3 * filter.band) * tremble * u * u * fade;
  }
  return finish(o, 0.6);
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
    o[n] = 0.9 * rumble + 0.45 * low.low * envelope(t, 0.03, 1.8) + 0.05 * high.band * envelope(t, 0.02, 0.6);
  }
  // Afterglow: a few faint points of light in the pentatonic scale, fewer and fewer.
  const notes = [587.33, 659.25, 739.99, 880, 987.77, 1174.7];
  for (let k = 0; k < 14; k++) bell(o, 0.3 + 3 * Math.pow(k / 14, 1.4), notes[(k * 5 + 2) % notes.length], 0.08 * (1 - k / 16), 0.01, [1, 1, 0.3]);
  return finish(o, 0.55);
}

/** The Mind is there: a broad, slowly swelling D major chord. */
export function awaken() {
  const o = buffer(4.5), notes = [146.83, 220, 293.66, 369.99, 440, 659.25];
  notes.forEach((f, k) => {
    bell(o, 0, f, 1 / (1 + k * 0.3), 0.25, [1, 1, 2.5], [2, 0.15, 1.2]);
    bell(o, 0, f * 0.997, 0.5 / (1 + k * 0.3), 0.25, [1, 1, 2.3]);
  });
  return finish(o, 0.6);
}

// ---------------------------------------------------------------- the quiet background

/** The notes of the drone: D1, A1, D2, each played twice, slightly detuned, so that they beat slowly. */
export const DRONE_NOTES = [36.71, 55, 73.42];
export const DRONE_GAINS = [0.016, 0.012, 0.008];
/** The third above the drone: major (F#3) when the realities feel good, minor (F3) when they don't. */
export const MAJOR_THIRD = 92.5, MINOR_THIRD = 87.31;
/** Every reality sings a very quiet note of its own, chosen by its color, from two octaves of D major pentatonic. */
export const VOICE_NOTES = [146.83, 164.81, 185, 220, 246.94, 293.66, 329.63, 369.99, 440];
export const voiceNote = (hue) => VOICE_NOTES[Math.floor((hue / 360) * VOICE_NOTES.length) % VOICE_NOTES.length];
