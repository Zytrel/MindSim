// Playing the sounds (Web Audio): short effects (computed once, see synth.js) and a quiet background:
// a low drone and, very softly, one note for every running reality. Like Gui/Audio.cs of the desktop version.
// Browsers only allow sound after the first click or key press, so everything starts then.
import * as S from './synth.js';

export const Sfx = { Chime: 0, Knock: 1, Birth: 2, Gather: 3, Arrive: 4, Glitch: 5, PowerOff: 6, Sleep: 7, Wake: 8, Sparkle: 9, Echo: 10, Whoosh: 11, Touch: 12, Click: 13, Pluck: 14, Dim: 15, Glimmer: 16, Boom: 17, Awaken: 18 };
// Loudness of every effect (before distance and the master volume) and the shortest gap between two of the same kind.
const VOLUME = [0.10, 0.14, 0.10, 0.09, 0.16, 0.06, 0.09, 0.05, 0.05, 0.04, 0.06, 0.05, 0.08, 0.10, 0.09, 0.06, 0.20, 0.55, 0.24];
const MIN_GAP = [0.12, 0.14, 0.5, 0.3, 0.4, 0.3, 0.3, 1.5, 1.5, 0.6, 0.8, 0.25, 0.15, 0.04, 0.35, 1, 0, 0, 0];
const MASTER = 0.85, GLIDE = 0.4;   // gains glide to their target within about 0.4 s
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
      const ctx = this.ctx = new AC();
      this.master = ctx.createGain(); this.master.gain.value = this.muted ? 0 : MASTER; this.master.connect(ctx.destination);
      this.buffers = MAKERS.map((make) => {
        const data = make(), b = ctx.createBuffer(1, data.length, S.RATE);
        b.getChannelData(0).set(data);
        return b;
      });
      this.bed = ctx.createGain(); this.bed.connect(this.master);
      const osc = (freq) => {
        const o = ctx.createOscillator(), g = ctx.createGain();
        o.frequency.value = freq; g.gain.value = 0; o.connect(g); g.connect(this.bed); o.start();
        return { o, g };
      };
      this.drone = [];
      for (const f of S.DRONE_NOTES) this.drone.push(osc(f), osc(f + 0.12));
      this.major = osc(S.MAJOR_THIRD); this.minor = osc(S.MINOR_THIRD);
      this.ready = true;
    } catch (e) { this.ready = false; }
  }

  setMuted(m) { this.muted = m; if (this.master) this.master.gain.setValueAtTime(m ? 0 : MASTER, this.ctx.currentTime); }

  /** Plays an effect. pan: −1 left … 1 right; pitch: 1 = as computed. */
  play(s, volume = 1, pan = 0, pitch = 1) {
    if (!this.ready || this.muted || volume <= 0.01) return;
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

  /** Sets the background: how loud each drone note is, and which realities sing how loudly. */
  setBackground(droneGains, major, minor, realities) {
    if (!this.ready) return;
    const ctx = this.ctx, now = ctx.currentTime;
    droneGains.forEach((g, k) => { this.drone[2 * k].g.gain.setTargetAtTime(g, now, GLIDE); this.drone[2 * k + 1].g.gain.setTargetAtTime(g, now, GLIDE); });
    this.major.g.gain.setTargetAtTime(major, now, GLIDE);
    this.minor.g.gain.setTargetAtTime(minor, now, GLIDE);
    const seen = new Set();
    for (const { key, hue, level } of realities) {
      seen.add(key);
      let v = this.voices.get(key);
      if (!v) {
        // A note with a slow, gentle vibrato.
        const o = ctx.createOscillator(), g = ctx.createGain(), lfo = ctx.createOscillator(), depth = ctx.createGain();
        const f = S.voiceNote(hue);
        o.frequency.value = f; g.gain.value = 0; lfo.frequency.value = 4.5; depth.gain.value = f * 0.003;
        lfo.connect(depth); depth.connect(o.frequency); o.connect(g); g.connect(this.bed); o.start(); lfo.start();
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
