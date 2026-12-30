// What a song does over time, worked out once before it plays (the same as Gui/MusicAnalysis.cs): loudness, basses and
// highs for every short slice, the places of the beat, and how lively the music is. The work is done in small portions,
// so that the picture goes on moving smoothly meanwhile.
const SIZE = 1024, HOP = 512;
const clamp = (x, a, b) => Math.min(b, Math.max(a, x));

/** Lets the picture have its turn whenever about 5 ms have been used. */
function pacer() {
  let since = performance.now();
  return () => {
    if (performance.now() - since < 5) return null;
    return new Promise((go) => setTimeout(() => { since = performance.now(); go(); }, 0));
  };
}

function fft(re, im) {
  const n = re.length;
  for (let i = 1, j = 0; i < n; i++) {
    let bit = n >> 1;
    for (; j & bit; bit >>= 1) j ^= bit;
    j ^= bit;
    if (i < j) { let t = re[i]; re[i] = re[j]; re[j] = t; t = im[i]; im[i] = im[j]; im[j] = t; }
  }
  for (let size = 2; size <= n; size <<= 1) {
    const angle = -2 * Math.PI / size, stepRe = Math.cos(angle), stepIm = Math.sin(angle);
    for (let start = 0; start < n; start += size) {
      let wr = 1, wi = 0;
      for (let k = 0; k < size / 2; k++) {
        const a = start + k, b = a + size / 2, tr = re[b] * wr - im[b] * wi, ti = re[b] * wi + im[b] * wr;
        re[b] = re[a] - tr; im[b] = im[a] - ti; re[a] += tr; im[a] += ti;
        const w = wr * stepRe - wi * stepIm; wi = wr * stepIm + wi * stepRe; wr = w;
      }
    }
  }
}

function normalize(v, floor) {
  const sorted = v.slice().sort(), top = Math.max(floor, sorted[Math.floor((sorted.length - 1) * .95)]);
  for (let i = 0; i < v.length; i++) v[i] = Math.min(1, v[i] / top);
}

/** left and right: the samples of the song (Float32Array), rate: how many a second. */
export async function analyse(left, right, rate) {
  const rest = pacer();
  let wait;
  // About 22 kHz is enough to listen for beats.
  const group = Math.max(1, Math.round(rate / 22050)), frames = Math.floor(left.length / group);
  const mono = new Float32Array(Math.max(frames, SIZE));
  for (let i = 0; i < frames; i++) {
    let sum = 0;
    for (let k = 0; k < group; k++) sum += left[i * group + k] + right[i * group + k];
    mono[i] = sum / (group * 2);
    if ((i & 8191) === 0 && (wait = rest())) await wait;
  }
  const sr = rate / group, n = 1 + Math.floor((mono.length - SIZE) / HOP);
  // Quiet recordings are listened to as closely as loud ones.
  const levels = new Float32Array(n);
  for (let f = 0; f < n; f++) {
    let power = 0;
    for (let i = 0; i < HOP; i++) power += mono[f * HOP + i] ** 2;
    levels[f] = Math.sqrt(power / HOP);
    if ((f & 15) === 0 && (wait = rest())) await wait;
  }
  levels.sort();
  const gain = .25 / Math.max(.02, levels[Math.floor((n - 1) * .95)]);
  // Beats are looked for in bands as wide as the ear hears them, the basses counting most.
  const bands = [1];
  while (bands.at(-1) < SIZE / 2) bands.push(Math.min(SIZE / 2, Math.max(bands.at(-1) + 1, Math.floor(bands.at(-1) * 1.3))));
  const before = new Float32Array(bands.length);
  const a = { step: HOP / sr, loud: new Float32Array(n), bass: new Float32Array(n), high: new Float32Array(n), dance: new Float32Array(n), beats: [], strength: [], tempo: 0 };
  const flux = new Float32Array(n), shape = new Float32Array(SIZE), re = new Float32Array(SIZE), im = new Float32Array(SIZE);
  for (let i = 0; i < SIZE; i++) shape[i] = .5 - .5 * Math.cos(2 * Math.PI * i / SIZE);
  const bin = (hz) => clamp(Math.round(hz * SIZE / sr), 1, SIZE / 2 - 1);
  const low0 = bin(30), low1 = bin(180), high0 = bin(4000), high1 = bin(10500);
  for (let f = 0; f < n; f++) {
    let power = 0, bass = 0, high = 0, rise = 0;
    for (let i = 0; i < SIZE; i++) { const s = mono[f * HOP + i]; power += s * s; re[i] = s * shape[i]; im[i] = 0; }
    fft(re, im);
    for (let k = low0; k <= low1; k++) bass += (re[k] * re[k] + im[k] * im[k]) / (SIZE / 4) ** 2;
    for (let k = high0; k <= high1; k++) high += (re[k] * re[k] + im[k] * im[k]) / (SIZE / 4) ** 2;
    for (let b = 0; b + 1 < bands.length; b++) {
      let sum = 0;
      for (let k = bands[b]; k < bands[b + 1]; k++) sum += re[k] * re[k] + im[k] * im[k];
      const level = Math.log(1 + 100 * gain * Math.sqrt(sum) / (SIZE / 4));
      if (level > before[b]) rise += (level - before[b]) * (bands[b] <= low1 ? 2.5 : 1);
      before[b] = level;
    }
    a.loud[f] = Math.sqrt(power / SIZE); a.bass[f] = Math.sqrt(bass); a.high[f] = Math.sqrt(high);
    flux[f] = f > 0 ? rise : 0;
    if ((f & 7) === 0 && (wait = rest())) await wait;
  }
  // Everything relative to the song itself; near silence stays silent.
  normalize(a.loud, .02); normalize(a.bass, .02); normalize(a.high, .008);
  await findBeats(a, flux, rest);
  return a;
}

const WEIGHTS = [1, 1, 1, 2];   // how much one, two, three and four beats later count: four are most often a bar

async function findBeats(a, flux, rest) {
  const n = flux.length, step = a.step;
  let wait;
  // Onsets: what rises above its surroundings.
  const onset = new Float32Array(n), sum = new Float64Array(n + 1);
  for (let i = 0; i < n; i++) sum[i + 1] = sum[i] + flux[i];
  let square = 0;
  for (let i = 0; i < n; i++) {
    const from = Math.max(0, i - 12), to = Math.min(n, i + 13);
    onset[i] = Math.max(0, flux[i] - (sum[to] - sum[from]) / (to - from));
    square += onset[i] ** 2;
  }
  const scale = Math.sqrt(square / n);
  if (scale < 1e-4) return;
  for (let i = 0; i < n; i++) onset[i] /= scale;

  // The tempo: the distance at which the onsets repeat best, preferring what people would clap to.
  const soft = new Float32Array(n);
  let mean = 0;
  for (let i = 0; i < n; i++) { soft[i] = .5 * onset[i] + .25 * (onset[Math.max(0, i - 1)] + onset[Math.min(n - 1, i + 1)]); mean += soft[i] / n; }
  const alike = (lag) => { let s = 0; for (let i = lag; i < n; i++) s += (soft[i] - mean) * (soft[i - lag] - mean); return s / Math.max(1, n - lag); };
  const shortest = 60 / 190 / step, longest = 60 / 60 / step;
  const likes = new Float64Array(Math.min(Math.floor(n / 2), Math.floor(WEIGHTS.length * longest) + 2) + 1);
  for (let lag = 0; lag < likes.length; lag++) { likes[lag] = alike(lag); if ((wait = rest())) await wait; }
  const zero = likes[0];
  let period = 0, best = 0;
  // A true beat fits again after two, three and four beats; a rhythm that only happens to repeat does not.
  for (let p = shortest; p <= longest && 2 * p < likes.length - 1; p += .1) {
    let fits = 0, weight = 0;
    for (let m = 1; m <= WEIGHTS.length && m * p < likes.length - 1; m++) {
      const x = m * p, w = WEIGHTS[m - 1], i = Math.floor(x);
      fits += w * (likes[i] + (likes[i + 1] - likes[i]) * (x - i));
      weight += w;
    }
    const octaves = Math.log2(60 / (p * step) / 110);
    const value = fits / weight * Math.exp(-.5 * octaves * octaves / (.9 * .9));
    if (value > best) { best = value; period = Math.floor(p + .5); }
  }
  // A beat between two slices can line up better every second time. Count the
  // intervening hits only if both their timing and their loudness agree. Only for hits as hard as drums:
  // an evenly picked guitar looks the same but is calm, and at twice the tempo the world would dance wildly to it.
  if (scale > 6 && period >= Math.round(120 / 190 / step)) {
    const half = Math.floor(period / 2);
    const shorter = period % 2 && alike(half + 1) > alike(half) ? half + 1 : half;
    if (alike(shorter) > Math.max(.5 * zero, .85 * alike(period))) {
      let difference = 0, energy = 0;
      for (let i = shorter; i < n; i++) {
        const x = a.loud[i], y = a.loud[i - shorter];
        difference += (x - y) ** 2;
        energy += x * x + y * y;
      }
      if (difference < .04 * energy) period = shorter;
    }
  }
  const clear = period > 0 ? clamp((alike(period) / zero - .08) / .17, 0, 1) * clamp((scale - 1.5) / 2.5, 0, 1) : 0;   // soft pads and hiss have no beat

  // Lively music: fast beats or many onsets, and loud enough. Judged over about six seconds.
  const peaks = new Float64Array(n + 1), loudness = new Float64Array(n + 1);
  for (let i = 0; i < n; i++) {
    const peak = onset[i] > 1.2 && (i === 0 || onset[i] >= onset[i - 1]) && (i === n - 1 || onset[i] > onset[i + 1]);
    peaks[i + 1] = peaks[i] + (peak ? 1 : 0);
    loudness[i + 1] = loudness[i] + a.loud[i];
  }
  const fast = period > 0 ? clamp((60 / (period * step) - 75) / 45, 0, 1) : 0, half = Math.floor(3 / step);
  for (let i = 0; i < n; i++) {
    const from = Math.max(0, i - half), to = Math.min(n, i + half + 1);
    const busy = clamp(((peaks[to] - peaks[from]) / ((to - from) * step) - 1.6) / 2.8, 0, 1);
    const loud = clamp(((loudness[to] - loudness[from]) / (to - from) - .12) / .3, 0, 1);
    a.dance[i] = clear * loud * Math.min(1, .75 * fast + .55 * busy);
  }
  if (clear <= 0) return;
  a.tempo = 60 / (period * step);

  // The beats themselves: places about one period apart that fall on as many strong onsets as possible.
  const score = new Float32Array(n), back = new Int32Array(n);
  for (let i = 0; i < n; i++) {
    let top = 0, at = -1;
    for (let j = Math.max(0, i - 2 * period); j <= i - Math.floor(period / 2); j++) {
      const off = Math.log((i - j) / period), value = score[j] - 100 * off * off;
      if (at < 0 || value > top) { top = value; at = j; }
    }
    score[i] = soft[i] + (at >= 0 ? Math.max(0, top) : 0);
    back[i] = at >= 0 && top > 0 ? at : -1;
    if ((i & 63) === 0 && (wait = rest())) await wait;
  }
  let last = n - 1;
  for (let i = Math.max(0, n - period); i < n; i++) if (score[i] > score[last]) last = i;
  const places = [];
  for (let i = last; i >= 0; i = back[i]) places.push(i);
  places.reverse();
  // A slice hears the SIZE samples from its start: the onset lies near the end of its window.
  const offset = SIZE * .6 / (HOP / step);
  a.beats = places.map((i) => i * step + offset);
  a.strength = places.map((i) => {
    let hit = 0, loud = 0;
    for (let j = Math.max(0, i - 2); j <= Math.min(n - 1, i + 2); j++) { hit = Math.max(hit, onset[j]); loud = Math.max(loud, a.loud[j]); }
    return clear * clamp(.35 + hit / 5, 0, 1) * clamp(loud * 2.5 - .1, 0, 1);
  });
}

/** A value between the slices at this second. */
export function valueAt(a, v, seconds) {
  if (!v.length) return 0;
  const x = clamp(seconds / a.step - 1, 0, v.length - 1), i = Math.floor(x), j = Math.min(v.length - 1, i + 1);
  return v[i] + (v[j] - v[i]) * (x - i);
}
