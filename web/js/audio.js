// The continuous voices stream in real time. A worker renders the stereo
// instruments from the same score as the desktop version.
import * as S from './synth.js';
import { MAKERS, ORDER, make, split, VOLUME, MIN_GAP, Sfx } from './effects.js';
export { Sfx };
const GLIDE = 0.4;   // gains glide to their target within about 0.4 s
const DRY = .58, WET = .49;
export class Audio {
  constructor() {
    this.ctx = null; this.ready = false; this.muted = false; this.level = .5; this.reading = false;
    this.last = new Array(MAKERS.length).fill(-1e9);
    this.playing = MAKERS.map(() => new Set());
    this.voices = new Map();
    this.nextAccent = 0;
    this.pendingAwaken = false;
    this.envelopes = new WeakMap();
    // The first tap, click or key press anywhere wakes the sound up. Browsers only count the end of a
    // touch (touchend, pointerup, click) as a gesture that may start sound, so those listen too; a context
    // that is still suspended is resumed on every further one.
    const wake = () => this.start();
    for (const e of ['pointerdown', 'pointerup', 'touchend', 'click']) window.addEventListener(e, wake, { capture: true });
  }

  start() {
    if (this.ctx) { if (this.ctx.state === 'suspended') this.ctx.resume(); return; }
    const AC = window.AudioContext || window.webkitAudioContext;
    if (!AC) return;
    try {
      const ctx = this.ctx = new AC({ sampleRate: S.RATE });
      this.master = ctx.createGain(); this.master.gain.value = this.muted ? 0 : this.level * .8; this.master.connect(ctx.destination);
      // The app's own background passes here; while the person's own music plays, it falls silent (see music.js).
      this.own = ctx.createGain(); this.own.connect(this.master);
      // What happens in the world stays to be heard then, softly.
      this.events = ctx.createGain(); this.events.connect(this.master);
      this.world = ctx.createGain(); this.world.connect(this.events);
      this.chords = ctx.createGain(); this.chords.connect(this.world);   // the breathing chords: background
      this.score = ctx.createGain(); this.score.connect(this.own);
      this.world.gain.value = this.reading ? .07 : 1;
      this.score.gain.value = this.reading ? 1 : 0;
      this.buffers = MAKERS.map(() => null);
      // The background: the notes of the realities, dry and through the echo of the room.
      this.bed = ctx.createGain(); this.bed.gain.value = DRY; this.bed.connect(this.own);
      this.sing = ctx.createGain();
      this.sing.connect(this.bed);
      const echo = this.echo = ctx.createConvolver(); echo.normalize = false;   // its room arrives from the worker
      const wet = ctx.createGain(); wet.gain.value = WET;
      this.space = ctx.createGain(); this.sing.connect(this.space); this.space.connect(echo); echo.connect(wet); wet.connect(this.own);
      this.voiceWave = ctx.createPeriodicWave(new Float32Array(4), new Float32Array([0, 1, .075, .012]), { disableNormalization: true });
      // The sea far below, over and over.
      this.sea = ctx.createGain(); this.sea.gain.value = 0; this.sea.connect(this.own);
      this.ready = true;
      this.compute();
    } catch (e) { this.ready = false; }
  }

  /** Has the effects (and the sea) computed, preferably in a Web Worker, and takes each one as it arrives. */
  compute() {
    const take = (job, [l, r]) => {
      if (job === 'echo') { this.echo.buffer = this.channels(l, r); return; }
      if (job !== 'ocean') {
        this.buffers[job] = this.channels(l, r);
        if (job === Sfx.Strings && this.pendingStrings) {
          if (this.reading) this.play(Sfx.Strings, 1, 0, this.pendingStrings);
          this.pendingStrings = null;
        }
        if (job === Sfx.Awaken && this.pendingAwaken) {
          this.pendingAwaken = false;
          if (!this.reading) this.play(Sfx.Awaken);
        }
        return;
      }
      // A late worker result may arrive after the background gain has risen.
      const sea = this.ctx.createBufferSource(), start = this.ctx.createGain();
      sea.buffer = this.channels(l, r); sea.loop = true;
      start.gain.value = 0;
      start.gain.setTargetAtTime(1, this.ctx.currentTime, .35);
      sea.connect(start); start.connect(this.sea); sea.start();
    };
    const jobs = ['echo', ...ORDER];
    let k = 0;
    const here = () => {   // without a worker: one job per step
      if (k >= jobs.length) return;
      const job = jobs[k++];
      take(job, split(job === 'echo' ? S.roomEcho() : make(job)));
      setTimeout(here, 0);
    };
    try {
      // The single file (MindSim.html) carries the worker as text; served as modules, it is its own file.
      const el = document.getElementById('synth-worker');
      const worker = el ? new Worker(URL.createObjectURL(new Blob([el.textContent], { type: 'text/javascript' })))
        : new Worker(new URL('./synthworker.js', import.meta.url), { type: 'module' });
      worker.onmessage = (e) => { take(e.data.job, [e.data.l, e.data.r]); if (++k >= jobs.length) worker.terminate(); };   // done: free the thread
      worker.onerror = (e) => { e.preventDefault(); worker.terminate(); here(); };
    } catch (e) { here(); }
  }

  /** A computed stereo sound as a buffer for Web Audio. */
  channels(l, r) {
    const b = this.ctx.createBuffer(2, l.length, S.RATE);
    b.copyToChannel(l, 0); b.copyToChannel(r, 1);
    return b;
  }

  setMuted(m) { this.muted = m; this.setLevel(this.level); }
  setLevel(value) {
    this.level = value;
    if (this.master) this.master.gain.setTargetAtTime(this.muted ? 0 : value * .8, this.ctx.currentTime, .03);
  }
  /** While the person's own music plays, the background falls silent and the sounds of events become soft (like Audio.cs). */
  stepBack(away) {
    if (!this.ready || !!this.away === away) return;
    this.away = away;
    for (const bus of [this.own, this.chords]) bus.gain.setTargetAtTime(away ? 0 : 1, this.ctx.currentTime, .35);
    this.events.gain.setTargetAtTime(away ? .4 : 1, this.ctx.currentTime, .35);
  }
  setReading(active) {
    this.reading = active;
    if (!this.ready) return;
    this.world.gain.setTargetAtTime(active ? .07 : 1, this.ctx.currentTime, .4);
    this.score.gain.setTargetAtTime(active ? 1 : 0, this.ctx.currentTime, .43);
  }

  beginChapter() {
    this.pendingStrings = null;
    if (!this.ready) return;
    // Let the previous phrase decay into the next page, even on quick skips.
    const now = this.ctx.currentTime;
    this.score.gain.setTargetAtTime(0, now, .43);
    for (const kind of [Sfx.Glass, Sfx.Strings]) {
      this.last[kind] = -1e9;
      for (const src of this.playing[kind]) src.stop(now + 4.4);
      this.playing[kind].clear();
    }
    this.score = this.ctx.createGain();
    this.score.connect(this.own);
  }

  /** Plays an effect. pan: −1 left … 1 right; pitch: 1 = as computed. */
  play(s, volume = 1, pan = 0, pitch = 1) {
    if (!this.ready || this.muted || volume <= 0.01) return;
    if (!this.buffers[s]) {
      if (s === Sfx.Awaken) this.pendingAwaken = true;
      if (s === Sfx.Strings) this.pendingStrings = pitch;
      return;
    }
    const ctx = this.ctx, now = ctx.currentTime;
    if (now - this.last[s] < MIN_GAP[s]) return;
    if (s < Sfx.Glimmer && s !== Sfx.Click && s !== Sfx.Echo) {
      if (this.reading || now < this.nextAccent) return;
      this.nextAccent = now + 1.05;
    }
    this.last[s] = now;
    if (this.playing[s].size >= (s === Sfx.Glass ? 16 : 7)) return;
    const alone = s === Sfx.Feedback || s === Sfx.Light;   // heard with and without a book, as in Audio.cs
    const bus = s === Sfx.Click ? this.master : alone ? this.events : s >= Sfx.Glass ? this.score
      : s >= Sfx.PadI && s <= Sfx.PadVMinor ? this.chords : this.world;
    const src = ctx.createBufferSource(), g = ctx.createGain();
    src.buffer = this.buffers[s]; src.playbackRate.value = pitch;
    g.gain.value = Math.min(1, Math.max(0, VOLUME[s] * volume));
    if (alone && !this.reading) g.gain.setTargetAtTime(0, now, .43);
    src.connect(g);
    if (ctx.createStereoPanner) { const p = ctx.createStereoPanner(); p.pan.value = Math.max(-.55, Math.min(.55, pan)); g.connect(p); p.connect(bus); }
    else g.connect(bus);
    this.playing[s].add(src);
    this.envelopes.set(src, g.gain);
    src.onended = () => this.playing[s].delete(src);
    src.start();
  }

  // Match Audio.cs. Starting a new selection replaces any pending notes.
  // Harmony, an ability of the Mind (see abilities.js): the tones of a life that comes home are joined, quietly, by
  // those of the life that came home before it.
  signature(id,pan,selected,harmony=false) {
    if (!this.ready || this.muted || this.reading || !this.buffers?.[Sfx.Signature] || (!selected && this.quiet>0)) return;
    const second=harmony && this.before!=null && this.before!==id ? this.before : null;
    if (!selected) this.before=id;
    this.phrase={id,pan,second,note:0,delay:selected ? .14 : .32};
    this.quiet=3.2;
  }

  duet(id,pan,answer,answerPan) {
    if (!this.ready || this.muted || this.reading || !this.buffers?.[Sfx.Signature] || this.phrase) return;
    this.phrase={id,pan,answer,answerPan,note:0,delay:.4};
    this.quiet=4.8;
  }

  stepSignature(dt) {
    if (this.quiet>0) this.quiet-=dt;
    if (this.muted || this.reading) this.phrase=null;
    const p=this.phrase;
    if (!p || (p.delay-=dt)>0) return;
    const duet=p.answer!=null, reply=duet && p.note%2===1;
    const id=reply?p.answer:p.id, step=duet?Math.floor(p.note/2):p.note;
    let key=id%5;
    if(step>0)key=(key+1+Math.floor(id/5)%4)%5;
    if(step>1)key=(key+1+Math.floor(id/20))%5;
    const pan=reply?p.answerPan:p.pan;
    this.play(Sfx.Signature,duet ? .47-.06*step : 1-.16*step,
      pan*(duet ? .75 : 1-.35*step),2**([-5,-3,-1,2,4][key]/12));
    if (!duet && p.second!=null) {
      // The second voice: the same step of the other life's tones, an octave lower where both would sing the same.
      let other=p.second%5;
      if(step>0)other=(other+1+Math.floor(p.second/5)%4)%5;
      if(step>1)other=(other+1+Math.floor(p.second/20))%5;
      this.play(Sfx.Signature,.34-.05*step,-pan*.6,2**(([-5,-3,-1,2,4][other]-(other===key?12:0))/12));
    }
    p.delay=duet ? (reply ? .88 : .63) : p.note===0 ? .49 : .67;
    if(++p.note>=(duet?6:3))this.phrase=null;
  }

  stop(s) {
    if (!this.ready) return;
    const now = this.ctx.currentTime;
    for (const src of this.playing[s]) {
      this.envelopes.get(src).setTargetAtTime(0, now, .25);
      src.stop(now + 2.6);
    }
    this.playing[s].clear();
  }

  /** Sets the background: how loud the sea is, and which realities sing how loudly. */
  setBackground(sea, realities, space = 0) {
    if (!this.ready) return;
    const ctx = this.ctx, now = ctx.currentTime;
    this.sea.gain.setTargetAtTime(sea, now, GLIDE);
    this.space.gain.setTargetAtTime(1+.38*space, now, GLIDE);
    const seen = new Set();
    for (const { key, hue, level, pan } of realities) {
      seen.add(key);
      let v = this.voices.get(key);
      if (!v) {
        // A note with a slow, gentle vibrato.
        const o = ctx.createOscillator(), g = ctx.createGain(), lfo = ctx.createOscillator(), depth = ctx.createGain();
        const f = S.voiceNote(hue);
        o.setPeriodicWave(this.voiceWave); o.frequency.value = f; g.gain.value = 0; lfo.frequency.value = .08 + hue * .00037; depth.gain.value = f * .00095;
        lfo.connect(depth); depth.connect(o.frequency); o.connect(g);
        const stereo = ctx.createStereoPanner?.();
        if (stereo) { g.connect(stereo); stereo.connect(this.sing); } else g.connect(this.sing);
        o.start(); lfo.start();
        v = { o, g, lfo, stereo, quietSince: null };
        this.voices.set(key, v);
      }
      v.g.gain.setTargetAtTime(level, now, GLIDE);
      v.stereo?.pan.setTargetAtTime(pan, now, GLIDE);
      v.quietSince = null;
    }
    for (const [key, v] of this.voices) {
      if (seen.has(key)) continue;
      if (v.quietSince === null) { v.quietSince = now; v.g.gain.setTargetAtTime(0, now, GLIDE); }
      else if (now - v.quietSince > 3) { v.o.stop(); v.lfo.stop(); v.g.disconnect(); v.stereo?.disconnect(); this.voices.delete(key); }
    }
  }
}
