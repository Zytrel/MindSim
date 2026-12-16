// Playing the sounds (Web Audio): short effects (computed once, see synth.js) and a quiet background:
// deep chords that slowly move from home to the subdominant, home and the dominant, the sea far below, and,
// very softly, one note for every running reality. The background runs through the echo of the same wide
// room as the effects. Like Gui/Audio.cs of the desktop version.
// Browsers only allow sound after the first click or key press, so everything starts then. The effects are
// computed one after another in small steps, so that the page never stalls.
import * as S from './synth.js';

export const Sfx = { Chime: 0, Knock: 1, Birth: 2, Gather: 3, Arrive: 4, Glitch: 5, PowerOff: 6, Sleep: 7, Wake: 8, Sparkle: 9, Echo: 10, Whoosh: 11, Touch: 12, Click: 13, Pluck: 14, Dim: 15, Glimmer: 16, Boom: 17, Awaken: 18 };
// Loudness of every effect (before distance and the master volume) and the shortest gap between two of the same kind.
const VOLUME = [0.05, 0.06, 0.025, 0.06, 0.10, 0.04, 0.05, 0.03, 0.03, 0.03, 0.04, 0.03, 0.05, 0.05, 0.05, 0.035, 0.12, 0.35, 0.16];
const MIN_GAP = [0.5, 0.5, 2, 0.4, 0.6, 0.4, 0.4, 2.5, 2.5, 1, 1.2, 0.4, 0.3, 0.04, 0.6, 1.5, 0, 0, 0];
const MASTER = 0.4, GLIDE = 0.4;   // gains glide to their target within about 0.4 s
const DRY = 0.8, WET = 0.65;
// The order in which the effects are computed: the ones needed first come first.
const ORDER = [18, 13, 17, 16, 2, 0, 1, 14, 12, 11, 3, 4, 9, 10, 15, 7, 8, 5, 6];
const MAKERS = [S.chime, S.knock, S.birth, S.gather, S.arrive, S.glitch, S.powerOff, () => S.twoNotes(true), () => S.twoNotes(false),
  S.sparkle, S.echo, S.whoosh, S.touch, S.click, S.pluck, S.dim, S.glimmer, S.boom, S.awaken];

export class Audio {
  constructor() {
    this.ctx = null; this.ready = false; this.muted = false;
    this.last = new Array(MAKERS.length).fill(-1e9);
    this.playing = MAKERS.map(() => new Set());
    this.voices = new Map();
    // The first click or key press anywhere wakes the sound up.
    const wake = () => this.start();
    for (const e of ['pointerdown', 'keydown']) window.addEventListener(e, wake, { capture: true });
  }

  start() {
    if (this.ctx) { if (this.ctx.state === 'suspended') this.ctx.resume(); return; }
    const AC = window.AudioContext || window.webkitAudioContext;
    if (!AC) return;
    try {
      const ctx = this.ctx = new AC({ sampleRate: S.RATE });
      this.master = ctx.createGain(); this.master.gain.value = this.muted ? 0 : MASTER; this.master.connect(ctx.destination);
      this.buffers = MAKERS.map(() => null);
      // The background: every note of the chords once (shared notes only once), each played twice, slightly
      // detuned, so that they beat slowly; dry and through the echo of the room.
      this.bed = ctx.createGain(); this.bed.gain.value = DRY; this.bed.connect(this.master);
      this.sing = ctx.createGain();
      this.sing.connect(this.bed);
      const echo = ctx.createConvolver(); echo.normalize = false; echo.buffer = this.stereo(S.roomEcho());
      const wet = ctx.createGain(); wet.gain.value = WET;
      this.sing.connect(echo); echo.connect(wet); wet.connect(this.master);
      const real = new Float32Array(S.DRONE_WAVE.length), imag = new Float32Array(S.DRONE_WAVE);
      this.droneWave = ctx.createPeriodicWave(real, imag, { disableNormalization: true });
      this.voiceWave = ctx.createPeriodicWave(new Float32Array(3), new Float32Array([0, 1, 0.1]), { disableNormalization: true });
      const osc = (freq) => {
        const o = ctx.createOscillator(), g = ctx.createGain();
        o.setPeriodicWave(this.droneWave); o.frequency.value = freq; g.gain.value = 0; o.connect(g); g.connect(this.sing); o.start();
        return g;
      };
      this.droneFreqs = [...new Set(S.CHORDS.flat())];
      this.drone = this.droneFreqs.map((f) => [osc(f), osc(f + 0.12)]);
      // The sea far below, over and over.
      this.sea = ctx.createGain(); this.sea.gain.value = 0; this.sea.connect(this.master);
      const sea = ctx.createBufferSource(); sea.buffer = this.stereo(S.ocean()); sea.loop = true; sea.connect(this.sea); sea.start();
      this.ready = true;
      // The effects, one per step.
      let k = 0;
      const next = () => {
        if (k >= ORDER.length) return;
        const s = ORDER[k++];
        this.buffers[s] = this.stereo(MAKERS[s]());
        setTimeout(next, 0);
      };
      setTimeout(next, 0);
    } catch (e) { this.ready = false; }
  }

  /** A computed stereo sound (L R L R ...) as a buffer for Web Audio. */
  stereo(data) {
    const frames = data.length / 2, b = this.ctx.createBuffer(2, frames, S.RATE), l = b.getChannelData(0), r = b.getChannelData(1);
    for (let n = 0; n < frames; n++) { l[n] = data[2 * n]; r[n] = data[2 * n + 1]; }
    return b;
  }

  setMuted(m) { this.muted = m; if (this.master) this.master.gain.setValueAtTime(m ? 0 : MASTER, this.ctx.currentTime); }

  /** Plays an effect. pan: −1 left … 1 right; pitch: 1 = as computed. */
  play(s, volume = 1, pan = 0, pitch = 1) {
    if (!this.ready || this.muted || volume <= 0.01 || !this.buffers[s]) return;
    const ctx = this.ctx, now = ctx.currentTime;
    if (now - this.last[s] < MIN_GAP[s]) return;
    this.last[s] = now;
    if (this.playing[s].size >= 4) return;   // at most four of the same at once
    const src = ctx.createBufferSource(), g = ctx.createGain();
    src.buffer = this.buffers[s]; src.playbackRate.value = pitch;
    g.gain.value = Math.min(1, Math.max(0, VOLUME[s] * volume));
    src.connect(g);
    if (ctx.createStereoPanner) { const p = ctx.createStereoPanner(); p.pan.value = Math.max(-1, Math.min(1, pan)); g.connect(p); p.connect(this.master); }
    else g.connect(this.master);
    this.playing[s].add(src);
    src.onended = () => this.playing[s].delete(src);
    src.start();
  }

  stop(s) { if (!this.ready) return; for (const src of this.playing[s]) { try { src.stop(); } catch (e) { /* already stopped */ } } this.playing[s].clear(); }

  /**
   * Sets the background: how much of each chord is heard (chords), how loud root, fifth, octave, major and minor
   * third are (roles), how loud the sea is, and which realities sing how loudly.
   */
  setBackground(chords, roles, sea, realities) {
    if (!this.ready) return;
    const ctx = this.ctx, now = ctx.currentTime;
    this.droneFreqs.forEach((f, k) => {
      let target = 0;
      for (let c = 0; c < S.CHORDS.length; c++) for (let r = 0; r < roles.length; r++) if (S.CHORDS[c][r] === f) target += chords[c] * roles[r];
      for (const g of this.drone[k]) g.gain.setTargetAtTime(target / 2, now, GLIDE);
    });
    this.sea.gain.setTargetAtTime(sea, now, GLIDE);
    const seen = new Set();
    for (const { key, hue, level } of realities) {
      seen.add(key);
      let v = this.voices.get(key);
      if (!v) {
        // A note with a slow, gentle vibrato.
        const o = ctx.createOscillator(), g = ctx.createGain(), lfo = ctx.createOscillator(), depth = ctx.createGain();
        const f = S.voiceNote(hue);
        o.setPeriodicWave(this.voiceWave); o.frequency.value = f; g.gain.value = 0; lfo.frequency.value = 4.5; depth.gain.value = f * 0.003;
        lfo.connect(depth); depth.connect(o.frequency); o.connect(g); g.connect(this.sing); o.start(); lfo.start();
        v = { o, g, lfo, quietSince: null };
        this.voices.set(key, v);
      }
      v.g.gain.setTargetAtTime(level, now, GLIDE);
      v.quietSince = null;
    }
    for (const [key, v] of this.voices) {
      if (seen.has(key)) continue;
      if (v.quietSince === null) { v.quietSince = now; v.g.gain.setTargetAtTime(0, now, GLIDE); }
      else if (now - v.quietSince > 3) { v.o.stop(); v.lfo.stop(); v.g.disconnect(); this.voices.delete(key); }
    }
  }
}
