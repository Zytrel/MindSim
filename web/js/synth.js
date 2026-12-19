// The score is shared with the desktop renderer. Notes are instrument, semitones
// from D3, onset in seconds, velocity and stereo position.
import bank from '../soundbank.json' with { type: 'json' };
export const RATE = 44100;
const TAU = Math.PI * 2;
const table = Float32Array.from({ length: 16384 }, (_, i) => Math.sin(TAU * i / 16384));
const sin = phase => table[Math.floor(phase * 16384) & 16383]; // phase in turns
const smooth = x => x <= 0 ? 0 : x >= 1 ? 1 : x * x * (3 - 2 * x);

// Attack, decay, detuning, second and third harmonics, breath.
const timbres = {
  wood: [.034, .13, .0007, .196, .05, .028],
  felt: [.115, 1.62, .0011, .218, .057, .02],
  halo: [.42, 2.02, .002, .124, .071, .018],
  bow:  [.88, 2.42, .0021, .182, .061, .031],
  silk: [3.85, 5.85, .0023, .16, .046, .026],
  hush: [.48, 1.06, .0012, 0, 0, 1],
};

function voice(dry, side, note, seed) {
  const [type, pitch, start, velocity, pan] = note;
  const [attack, decay, spread, h2, h3, air] = timbres[type];
  const noise = new Noise(7919 * seed), breath = new Filter();
  const hz = 146.832384 * 2 ** (pitch / 12), step = hz / RATE;
  const sustained = type === 'silk' || type === 'bow';
  const drift = .078 + .014 * (seed % 7), phase = seed * .381966;
  const begin = Math.floor(start * RATE), tail = Math.min(1.7, decay * .74);
  const fall = Math.exp(-1 / (RATE * decay)), mellow = Math.exp(-1 / (RATE * decay * .54));
  const breathHz = Math.min(1550, hz * (type === 'hush' ? 1.4 : 3.65));
  let release = 1, brightness = 1;
  for (let n = begin; n < dry.length; n++) {
    const t = (n - begin) / RATE;
    if (t > attack) release *= fall;
    const env = smooth(t / attack) * release * velocity * smooth((dry.length - n) / (RATE * tail));
    const wave = sin(phase + t * drift);
    const p = (n - begin) * step + (sustained ? .056 : .009) * wave;
    // A solid centre and two quieter strings, moving independently in the stereo field.
    const delta = t * hz * spread + .05 * sin(.143 * t + phase);
    const left = sin(p - delta), right = sin(p + delta + .08);
    const colour = sustained ? .78 + .22 * sin(phase + t * .19) : brightness;
    const base = .68 * sin(p) + .16 * (left + right);
    const partials = h2 * sin(2 * p + .04 * wave) + h3 * sin(3 * p + .07 + t * .18);
    breath.run(noise.next(), breathHz, .68);
    const wind = breath.band * air;
    const tone = type === 'hush' ? wind : base + colour * (partials + wind);
    const width = type === 'hush' ? 0 : .195 * (right - left);
    dry[n] += env * tone;
    side[n] += env * (pan * tone + width);
    brightness *= mellow;
  }
}

// Match the loudest 250 ms of each gesture while retaining headroom for transients.
export function render(name) {
  const patch = bank[name], frames = Math.round(patch.duration * RATE);
  const dry = new Float32Array(frames), side = new Float32Array(frames);
  patch.notes.forEach((note, i) => voice(dry, side, note, i + 1));
  // Two quiet reflections feed the diffuse room, leaving the direct attack clear.
  const reflect = name !== 'Click' && name !== 'Strings' && !name.startsWith('Pad');
  const early = Math.floor(.39 * RATE), late = Math.floor(.81 * RATE);
  const room = new Room(), count = frames + Math.round((name === 'Click' ? .26 : 3.8) * RATE);
  const out = new Float32Array(2 * count);
  // Soften the direct tone and its reflections before measuring the final level.
  const left = new Filter(), right = new Filter();
  const cutoff = name === 'Feedback' ? 2100 : reflect ? 1050 : 680;   // the feedback piano notes are a little brighter
  let peak = 0, energy = 0, loudest = 0;
  const block = RATE / 4;
  for (let n = 0; n < count; n++) {
    const mid = n < frames ? dry[n] : 0, diff = n < frames ? side[n] : 0;
    let send = mid;
    if (reflect && n >= early && n - early < frames) send += .39 * dry[n - early];
    if (reflect && n >= late && n - late < frames) send += .24 * dry[n - late];
    room.run(send);
    const fade = smooth((count - n - 1) / (RATE * .24));
    left.run(mid - diff + room.l * patch.wet, cutoff, 1.52);
    right.run(mid + diff + room.r * patch.wet, cutoff, 1.52);
    const l = left.low * fade, r = right.low * fade;
    out[2*n] = l; out[2*n+1] = r;
    peak = Math.max(peak, Math.abs(l), Math.abs(r));
    energy += .5 * (l*l + r*r);
    if ((n+1) % block === 0) { loudest = Math.max(loudest, energy); energy = 0; }
  }
  const gain = Math.min(.86 / peak, .265 / Math.sqrt(loudest / block));
  for (let i = 0; i < out.length; i++) out[i] *= gain;
  return out;
}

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

/**
 * A room far away, in stereo (in the style of Freeverb): a short pause before the first echo, eight damped echo
 * loops per side and four diffusers. The right side uses slightly longer loops, which makes the room wide.
 * The effects run through it once when they are computed; the background runs through its echo (see roomEcho).
 */
const COMB_LENGTHS = [1116, 1188, 1277, 1356, 1422, 1491, 1557, 1617], ALL_LENGTHS = [556, 441, 341, 225];
const SPREAD = 23, PRE_DELAY = 1100;   // 25 ms until the first echo
const FEEDBACK = 0.921, DAMP = 0.72;     // a long tail; the walls swallow the highs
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
    const x = this.pre[this.preAt] * 0.085;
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
    this.l = l * 1.6; this.r = r * 1.6;
  }

  allPass(a, input) {
    const buf = this.alls[a], i = this.allAt[a], back = buf[i];
    buf[i] = input + back * 0.5;
    this.allAt[a] = (i + 1) % buf.length;
    return back - .5 * buf[i];
  }
}

// Offset the 12 s and 8 s swells between channels for a slow stereo drift.
export function ocean() {
  const count = RATE * 24, overlap = RATE * 4;
  const result = new Float32Array(count * 2);
  let peak = 0;
  for (let channel = 0; channel < 2; channel++) {
    const noise = new Noise(83183 + channel * 771), low = new Filter(), high = new Filter();
    const raw = new Float32Array(count + overlap);
    for (let n = 0; n < raw.length; n++) {
      const t = n / RATE, a = sin(t / 12 + .14 * channel), b = sin(t / 8 + .6 * channel);
      const x = noise.next();
      low.run(x, 245 + 52 * b, 1.18);
      high.run(x, 1040 + 225 * a, .99);
      raw[n] = low.band * (.69 + .23 * a) + high.band * (.082 + .046 * b);
    }
    for (let n = 0; n < count; n++) {
      const x = n < overlap ? raw[n] * sin(.25 * n / overlap) + raw[n + count] * sin(.25 + .25 * n / overlap) : raw[n];
      result[2*n + channel] = x;
      peak = Math.max(peak, Math.abs(x));
    }
  }
  for (let n = 0; n < result.length; n++) result[n] *= .86 / peak;
  return result;
}

const progression = [0, 1, 0, 2, 1, 0, 1, 2];
export const chordAt = phrase => progression[phrase % progression.length];
const frequencies = [110, 123.4708, 146.8324, 164.8138, 220, 246.9417];
export const voiceNote = hue => frequencies[Math.floor(hue / 360 * frequencies.length) % frequencies.length];

/** The echo of the room for one click (stereo, L R L R ...): the background is folded with it (web only; the
 * desktop version sends the background through a Room directly, which sounds the same). */
export function roomEcho(seconds = 3.5) {
  const length = Math.floor(seconds * RATE), room = new Room(), o = new Float32Array(2 * length);
  for (let n = 0; n < length; n++) { room.run(n === 0 ? 1 : 0); o[2 * n] = room.l; o[2 * n + 1] = room.r; }
  return o;
}
