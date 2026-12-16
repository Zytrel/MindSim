// The sounds of MindSim are not recordings: every one is computed here from sine waves and filtered noise,
// so the program needs no sound files. Every sound is put into a wide stereo room and made dull, as if heard
// from far away under water. A line-by-line copy of Gui/Synth.cs of the desktop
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
  constructor() { this.l = 0; this.b = 0; this.low = 0; this.band = 0; this.high = 0; this.lastCutoff = -1; this.f = 0; }
  run(input, cutoff, damping) {
    if (cutoff !== this.lastCutoff) { this.f = 2 * Math.sin((Math.PI * Math.min(cutoff, RATE / 6)) / RATE); this.lastCutoff = cutoff; }
    const f = this.f;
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
    for (const [ratio, amp, decay] of partials) {
      // Every partial sounds twice, the second a hair higher: a slow shimmer, as with a real bell.
      const w = TAU * freq * ratio * t;
      v += ((amp * (Math.sin(w) + 0.35 * Math.sin(w * 1.0013 + 1))) / 1.35) * envelope(t, attack, decay);
    }
    o[n] += v * gain;
  }
}

/**
 * A room far away, in stereo (in the style of Freeverb): a short pause before the first echo, eight damped echo
 * loops per side and four diffusers. The right side uses slightly longer loops, which makes the room wide.
 * The effects run through it once when they are computed; the background runs through its echo (see roomEcho).
 */
const COMB_LENGTHS = [1116, 1188, 1277, 1356, 1422, 1491, 1557, 1617], ALL_LENGTHS = [556, 441, 341, 225];
const SPREAD = 23, PRE_DELAY = 1100;   // 25 ms until the first echo
const FEEDBACK = 0.84, DAMP = 0.45;     // a long tail; the walls swallow the highs
export class Room {
  constructor() {
    this.combs = []; this.alls = [];
    for (let c = 0; c < 16; c++) this.combs.push(new Float32Array(COMB_LENGTHS[c % 8] + (c < 8 ? 0 : SPREAD)));
    for (let a = 0; a < 8; a++) this.alls.push(new Float32Array(ALL_LENGTHS[a % 4] + (a < 4 ? 0 : SPREAD)));
    this.store = new Float32Array(16); this.pre = new Float32Array(PRE_DELAY);
    this.combAt = new Int32Array(16); this.allAt = new Int32Array(8);
    this.preAt = 0; this.l = 0; this.r = 0;
  }

  run(input) {
    const x = this.pre[this.preAt] * 0.015;
    this.pre[this.preAt] = input; this.preAt = (this.preAt + 1) % PRE_DELAY;
    let l = 0, r = 0;
    for (let c = 0; c < 16; c++) {
      const buf = this.combs[c], i = this.combAt[c], output = buf[i];
      this.store[c] = output * (1 - DAMP) + this.store[c] * DAMP;
      buf[i] = x + this.store[c] * FEEDBACK;
      this.combAt[c] = (i + 1) % buf.length;
      if (c < 8) l += output; else r += output;
    }
    for (let a = 0; a < 4; a++) { l = this.allPass(a, l); r = this.allPass(a + 4, r); }
    this.l = l * 3; this.r = r * 3;
  }

  allPass(a, input) {
    const buf = this.alls[a], i = this.allAt[a], back = buf[i];
    buf[i] = input + back * 0.5;
    this.allAt[a] = (i + 1) % buf.length;
    return back - input;
  }
}

/**
 * Puts a sound into the room, so that it seems to float far away. wet: how much of the room is heard.
 * The result is stereo: left and right samples take turns (L R L R ...).
 */
function space(dry, wet, tail = 2.6) {
  const length = dry.length + Math.floor(tail * RATE), room = new Room(), rev = new Float32Array(2 * length);
  let dryPeak = 0, revPeak = 0;
  for (let n = 0; n < length; n++) {
    const input = n < dry.length ? dry[n] : 0;
    dryPeak = Math.max(dryPeak, Math.abs(input));
    room.run(input);
    rev[2 * n] = room.l; rev[2 * n + 1] = room.r;
    revPeak = Math.max(revPeak, Math.abs(room.l), Math.abs(room.r));
  }
  const k = revPeak > 0 ? dryPeak / revPeak : 0, o = new Float32Array(2 * length);
  for (let n = 0; n < length; n++) {
    const d = (n < dry.length ? dry[n] : 0) * (1 - 0.5 * wet);
    o[2 * n] = d + rev[2 * n] * k * wet;
    o[2 * n + 1] = d + rev[2 * n + 1] * k * wet;
  }
  return o;
}

/**
 * Makes a stereo sound dull and distant, as if heard through water: two soft low-pass filters in a row, whose
 * limit sways slowly up and down, a little differently on each side. A last, very low filter takes away any
 * offset from zero, so that nothing clicks.
 */
function muffle(o) {
  for (let c = 0; c < 2; c++) {
    const first = new Filter(), second = new Filter();
    let lastIn = 0, lastOut = 0, cutoff = 0;
    for (let n = c; n < o.length; n += 2) {
      // The limit is set anew every 32 samples: that is smooth enough for a slow sway.
      if (Math.floor(n / 2) % 32 === 0) cutoff = 650 + 200 * Math.sin((TAU * 0.6 * Math.floor(n / 2)) / RATE + c * 1.3);
      first.run(o[n], cutoff, 1.4);
      second.run(first.low, cutoff, 1.4);
      const x = second.low;
      lastOut = x - lastIn + 0.9995 * lastOut;
      lastIn = x;
      o[n] = lastOut;
    }
  }
}

/**
 * Finishes a sound: into the room (stereo), dull as under water, the loudest point at 0.9, and soft edges
 * at the start (3 ms) and the end (80 ms), so that nothing clicks.
 */
function finish(o, wet = 0) {
  let st;
  if (wet > 0) st = space(o, wet);
  else { st = new Float32Array(2 * o.length); for (let n = 0; n < o.length; n++) st[2 * n] = st[2 * n + 1] = o[n]; }
  muffle(st);
  let peak = 0;
  for (const v of st) peak = Math.max(peak, Math.abs(v));
  const k = peak > 0 ? 0.9 / peak : 0, frames = st.length / 2;
  const fadeIn = Math.min(frames, Math.floor(0.003 * RATE)), fadeOut = Math.min(frames, Math.floor(0.08 * RATE));
  for (let n = 0; n < frames; n++) {
    let edge = 1;
    if (n < fadeIn) edge *= 0.5 - 0.5 * Math.cos((Math.PI * n) / fadeIn);
    if (n >= frames - fadeOut) edge *= 0.5 - 0.5 * Math.cos((Math.PI * (frames - n)) / fadeOut);
    st[2 * n] *= k * edge;
    st[2 * n + 1] *= k * edge;
  }
  return st;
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

/**
 * The chords of the background: tonic (D), subdominant (G) and dominant (A), in a warm, middle register.
 * Each has a root, a fifth, an octave, a major and a minor third, and a high fifth on top.
 */
export const PAD_CHORDS = [
  [73.42, 110, 146.83, 185, 174.61, 220],       // D2 A2 D3, F#3 / F3, A3
  [98, 146.83, 196, 246.94, 233.08, 293.66],    // G2 D3 G3, B3 / Bb3, D4
  [110, 164.81, 220, 277.18, 261.63, 329.63],   // A2 E3 A3, C#4 / C4, E4
];
/** The way through the chords: home, subdominant, home, dominant, and again from the start. */
export const PROGRESSION = [0, 1, 0, 2];
/** Every chord is the one of its time for this long (seconds). */
export const CHORD_LENGTH = 26;

/** Which chord belongs to time t. */
export const chordAt = (t) => PROGRESSION[Math.floor(t / CHORD_LENGTH) % PROGRESSION.length];

/**
 * One breath of the background: a chord that swells up softly over four seconds, its notes entering one
 * after another, and then fades away slowly into the room. No steady tone: between two breaths it is quiet.
 */
export function pad(chord, minor) {
  const o = buffer(12), c = PAD_CHORDS[chord];
  const notes = [c[0], c[1], c[2], minor ? c[4] : c[3], c[5]], gains = [1, 0.7, 0.6, 0.5, 0.3];
  for (let k = 0; k < notes.length; k++) {
    const s0 = Math.floor(0.35 * k * RATE);
    for (let n = s0; n < o.length; n++) {
      const t = (n - s0) / RATE, w = TAU * notes[k] * t;
      const env = t < 4 ? smooth(t / 4) : Math.exp(-(t - 4) / 2.4);
      o[n] += gains[k] * (Math.sin(w) + 0.12 * Math.sin(2 * w)) * env;
    }
  }
  return finish(o, 0.8);
}

/**
 * The sea far below: deep, slowly swelling noise, in stereo (L R L R ...), 16 seconds long and seamless
 * when repeated (the end flows into the start).
 */
export function ocean() {
  const seconds = 16, overlap = 3, length = Math.floor(seconds * RATE), extra = Math.floor(overlap * RATE);
  const o = new Float32Array(2 * length);
  let peak = 0;
  for (let c = 0; c < 2; c++) {
    const noise = new Noise(21 + 8 * c), first = new Filter(), second = new Filter(), raw = new Float32Array(length + extra);
    for (let n = 0; n < raw.length; n++) {
      const t = n / RATE, cutoff = 170 + 70 * Math.sin((TAU * t) / 8 + c);
      first.run(noise.next(), cutoff, 1.2);
      second.run(first.low, cutoff, 1.2);
      const swell = 0.55 + 0.3 * Math.sin((TAU * t) / 8 + 2 * c) + 0.15 * Math.sin((TAU * t * 3) / 16 + 1);
      raw[n] = second.low * swell;
    }
    for (let n = 0; n < length; n++) {
      let v = raw[n];
      if (n < extra) { const u = n / extra; v = raw[n] * Math.sin((Math.PI / 2) * u) + raw[n + length] * Math.cos((Math.PI / 2) * u); }
      o[2 * n + c] = v;
      peak = Math.max(peak, Math.abs(v));
    }
  }
  for (let n = 0; n < o.length; n++) o[n] *= 0.9 / peak;
  return o;
}

/** The echo of the room for one click (stereo, L R L R ...): the background is folded with it (web only; the
 * desktop version sends the background through a Room directly, which sounds the same). */
export function roomEcho(seconds = 3.5) {
  const length = Math.floor(seconds * RATE), room = new Room(), o = new Float32Array(2 * length);
  for (let n = 0; n < length; n++) { room.run(n === 0 ? 1 : 0); o[2 * n] = room.l; o[2 * n + 1] = room.r; }
  return o;
}

/** Every reality sings a very quiet note of its own, chosen by its color, from two octaves of D major pentatonic. */
export const VOICE_NOTES = [146.83, 164.81, 185, 220, 246.94, 293.66, 329.63, 369.99, 440];
export const voiceNote = (hue) => VOICE_NOTES[Math.floor((hue / 360) * VOICE_NOTES.length) % VOICE_NOTES.length];
