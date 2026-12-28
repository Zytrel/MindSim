// The person's own music: files and folders, one song after the other, and what it moves in the world.
// A counterpart of Gui/Music.cs and the first half of Gui/MusicView.cs. The files stay in the browser.
import { analyse, valueAt } from './musicanalysis.js';
import { hsv, smooth, clamp } from './gfx.js';

const KINDS = /\.(mp3|flac|wav|ogg)$/i;
export const BANDS = [31, 62, 125, 250, 500, 1000, 2000, 4000, 8000, 16000], MOST = 12;

export class Music {
  constructor(view) {
    this.view = view; this.audio = view.audio;
    this.list = []; this.order = []; this.place = 0;
    this.paused = false; this.loading = false; this.failed = false; this.failures = 0; this.direction = 1; this.turn = 0;
    this.track = null;                           // { buffer, analysis }
    this.offset = 0; this.startedAt = 0; this.source = null;
    this.folder = null; this.searching = 0; this.searches = 0; this.nothing = this.refused = false;
    this.from = 0; this.fromFolder = false; this.kept = 0; this.seen = '';
    this.back = lastPlace();
    recall().then((folder) => { this.folder ??= folder; if (this.back?.playing) this.awaitClick(); });
    addEventListener('pagehide', () => this.keepPlace());
    // How the person likes to listen, kept beyond a restart.
    const kept = settings();
    this.random = kept.shuffle; this.tone = kept.tone;
    this.strength = kept.movement;               // how strongly the world moves along: 0 to 1.5
    // What the world follows at this moment; all of it is 0 without music.
    this.on = this.kick = this.bass = this.high = this.loud = this.dance = this.frac = 0;
    this.beat = -1; this.clock = 0; this.rings = []; this.glints = null;
    this.balls = new Float32Array(64);
  }

  get active() { return this.list.length > 0; }
  get title() { return this.active ? this.list[this.order[this.place]].name.replace(/\.[^.]+$/, '').replace(/_/g, ' ') : ''; }
  /** Which song this is: its place in the list, or in random order how many have had their turn. */
  get number() { return this.random ? this.place + 1 : this.order[this.place] + 1; }
  get duration() { return this.track?.buffer.duration ?? 0; }
  get position() {
    if (!this.track) return 0;
    return Math.min(this.duration, this.source ? this.offset + Math.max(0, this.audio.ctx.currentTime - this.startedAt) : this.offset);
  }

  get shuffle() { return this.random; }
  /** Random order. Switching it keeps the song that is playing and arranges the others anew. */
  set shuffle(v) { if (v === this.random) return; this.random = v; if (this.active) this.arrange(this.order[this.place]); }
  arrange(keep) {
    this.order = this.list.map((_, i) => i);
    this.place = Math.max(0, keep);
    if (!this.random) return;
    for (let i = this.order.length - 1; i > 0; i--) { const j = Math.floor(Math.random() * (i + 1)); [this.order[i], this.order[j]] = [this.order[j], this.order[i]]; }
    if (keep >= 0) { const at = this.order.indexOf(keep); [this.order[0], this.order[at]] = [this.order[at], this.order[0]]; }
    this.place = 0;
  }

  /** back: where the last visit ended, { song, at, quiet }; if that song is gone, quiet means that nothing plays. */
  open(files, back = null) {
    this.fromFolder = false; this.back = null;
    const path = (f) => f.webkitRelativePath || f.name;
    const found = [...files].filter((f) => KINDS.test(f.name)).slice(0, 3000).sort((a, b) => path(a).localeCompare(path(b), undefined, { numeric: true }));
    const first = back ? found.findIndex((f) => path(f) === back.song) : -1;
    this.searching = 0; this.refused = false; this.nothing = !found.length && !back?.quiet;
    if (!found.length || back?.quiet && first < 0) return;
    this.audio.start();
    this.list = found; this.failures = 0; this.direction = 1; this.paused = false; this.failed = false;
    this.arrange(first);
    this.load(first >= 0 ? back.at : 0);
  }

  /** A folder the browser lets the page come back to (only Chrome, Edge and their kin): remembered beyond a restart. */
  async openFolder(folder, back = null) {
    const search = this.searching = ++this.searches;   // a later choice overtakes an earlier one
    this.nothing = this.refused = this.failed = false;
    this.audio.start();
    try {
      // After a restart the browser may want to ask the person again; the click that brought us here allows it to.
      const read = { mode: 'read' };
      if (await folder.queryPermission(read) !== 'granted' && await folder.requestPermission(read) !== 'granted') {
        if (search === this.searching) { this.searching = 0; this.refused = true; this.back = back; }
        return;
      }
      const songs = await songsIn(folder);
      if (search !== this.searching) return;
      this.open(songs, back);
      this.fromFolder = this.active;
      if (songs.length) { this.folder = folder; remember(folder); }
    } catch (e) {
      console.warn('music: the folder could not be read', e);
      if (search === this.searching) { this.searching = 0; this.nothing = true; }
    }
  }
  /** The folder of last time, at the place where the last visit left it. */
  openLast(quiet = false) {
    if (this.folder) this.openFolder(this.folder, this.back && { ...this.back, quiet });
  }

  /** Keeps the place for the next visit. Only songs of a folder can be found again; a page may not reopen single files. */
  keepPlace() {
    if (this.back && !this.active || this.searching) return;   // not taken up yet: it stays as it was kept
    try {
      if (!this.active || !this.fromFolder) localStorage.removeItem('mindsim-music-place');
      else localStorage.setItem('mindsim-music-place', JSON.stringify({ song: this.list[this.order[this.place]].webkitRelativePath, at: this.track ? this.position : this.from, playing: !this.paused }));
    } catch (e) { /* storage may be blocked */ }
  }
  /** Browsers allow no sound before the first click: the first one goes on with the music, if it was playing. */
  awaitClick() {
    const go = (e) => {
      if (this.active || this.searching || !this.back) { removeEventListener('click', go, true); return; }
      if (!this.folder || e.target.closest?.('#music')) return;   // (a click in the music window means something of its own)
      removeEventListener('click', go, true);
      this.openLast(true);
    };
    addEventListener('click', go, true);
  }

  async load(at = 0) {
    this.from = at;
    const turn = ++this.turn;   // a later choice overtakes an earlier one
    this.silence(); this.track = null; this.offset = 0; this.loading = true;
    let track = null;
    try {
      const buffer = await this.audio.ctx.decodeAudioData(await this.list[this.order[this.place]].arrayBuffer());
      if (turn !== this.turn) return;
      const left = buffer.getChannelData(0), right = buffer.numberOfChannels > 1 ? buffer.getChannelData(1) : left;
      track = { buffer, analysis: await analyse(left, right, buffer.sampleRate) };
    } catch (e) { console.warn('music: a file could not be read', e); }
    if (turn !== this.turn) return;
    this.loading = false;
    if (!track) {
      this.failed = true;
      if (++this.failures >= this.list.length) this.stop(true); else this.move(this.direction);
      return;
    }
    this.failures = 0; this.track = track; this.clock = this.offset = Math.min(at, track.buffer.duration * .999); this.beat = -1;
    if (!this.paused) this.play();
  }

  /** The way of the music: ten tone controls, a little headroom, its volume. The app's own sounds do not pass here. */
  wire() {
    const ctx = this.audio.ctx;
    this.filters = BANDS.map((hz, k) => {
      const f = ctx.createBiquadFilter();
      f.type = 'peaking';
      f.frequency.value = hz; f.Q.value = 1.2; f.gain.value = this.tone[k];
      return f;
    });
    for (let k = 1; k < this.filters.length; k++) this.filters[k - 1].connect(this.filters[k]);
    this.head = ctx.createGain(); this.head.gain.value = this.headroom; this.out = ctx.createGain(); this.out.gain.value = 0;
    this.filters.at(-1).connect(this.head); this.head.connect(this.out); this.out.connect(ctx.destination);
  }
  keep() {
    try { localStorage.setItem('mindsim-music', JSON.stringify({ shuffle: this.random, movement: this.strength, tone: this.tone })); }
    catch (e) { /* storage may be blocked: then they last as long as the page */ }
  }
  /** Every band also lifts its neighbours (as in Gui/Equalizer.cs). */
  get headroom() { return 10 ** (-Math.max(0, ...this.tone.map((db, k, all) => db + .27 * ((all[k - 1] ?? 0) + (all[k + 1] ?? 0)))) * .6 / 20); }
  setTone(k, db) {
    this.tone[k] = clamp(db, -MOST, MOST);
    if (!this.filters) return;
    const now = this.audio.ctx.currentTime;
    this.filters[k].gain.setTargetAtTime(this.tone[k], now, .03);
    this.head.gain.setTargetAtTime(this.headroom, now, .03);
  }

  play() {
    if (!this.filters) this.wire();
    const ctx = this.audio.ctx, from = Math.min(this.offset, Math.max(0, this.duration - .01));
    this.source = ctx.createBufferSource();
    this.source.buffer = this.track.buffer; this.source.connect(this.filters[0]);
    this.offset = from; this.startedAt = ctx.currentTime;
    this.source.start(0, from);
  }
  silence() {
    if (!this.source) return;
    this.offset = this.position;
    this.source.stop(); this.source.disconnect(); this.source = null;
  }
  togglePause() {
    this.paused = !this.paused;
    if (!this.track) return;
    if (this.paused) this.silence(); else this.play();
  }
  /** place: 0 the beginning, 1 the end. */
  seek(place) {
    if (!this.track) return;
    this.silence();
    this.offset = clamp(place, 0, .999) * this.duration;
    if (!this.paused) this.play();
  }
  move(by) { this.direction = by; this.place = (this.place + by + this.list.length) % this.list.length; this.load(); }
  /** The song before (or, a little way into a song, its beginning) or the next one. */
  skip(by) {
    if (!this.active) return;
    if (by < 0 && this.track && (this.position > 3 || this.list.length === 1)) { this.seek(0); return; }
    this.failed = this.nothing = this.refused = false; this.failures = 0;
    this.move(by);
  }
  stop(failed = false) {
    this.turn++; this.searching = 0; this.nothing = this.refused = false; this.silence();
    this.list = []; this.order = []; this.place = 0; this.track = null; this.offset = 0; this.loading = false; this.paused = false; this.failed = failed;
  }

  /** Called for every picture, also while the Afterglow lies over the world. */
  update(dt) {
    const playing = !!this.source, audio = this.audio;
    audio.stepBack(playing);
    // The place is kept whenever the song changes or stops, and every few seconds.
    const seen = `${this.active} ${this.paused} ${this.order[this.place]}`;
    this.kept += dt;
    if (seen !== this.seen || playing && this.kept > 5) { this.seen = seen; this.kept = 0; this.keepPlace(); }
    if (this.out) this.out.gain.setTargetAtTime(audio.muted ? 0 : Math.min(1, 1.5 * audio.level), audio.ctx.currentTime, .03);
    if (playing && this.position >= this.duration) {
      if (this.place + 1 < this.list.length) { this.direction = 1; this.place++; this.load(); } else this.stop();
    }
    this.on = clamp(this.on + dt * (playing ? 1.2 : -1.2), 0, 1);
    const strength = smooth(this.on) * this.strength;
    let kick = 0, bass = 0, high = 0, loud = 0, dance = 0;
    if (this.source) {
      // The sound device reports its place in small steps: the picture runs on its own clock beside it.
      const at = Math.max(0, this.position - (audio.ctx.outputLatency || 0));
      this.clock += dt;
      if (Math.abs(this.clock - at) > .2) this.clock = at; else this.clock += (at - this.clock) * Math.min(1, dt * 2);
      const a = this.track.analysis, t = this.clock, beats = a.beats;
      bass = valueAt(a, a.bass, t); high = valueAt(a, a.high, t); loud = valueAt(a, a.loud, t); dance = valueAt(a, a.dance, t);
      let low = 0, top = beats.length;
      while (low < top) { const mid = (low + top) >> 1; if (beats[mid] <= t) low = mid + 1; else top = mid; }
      const beat = low - 1;
      if (beat >= 0) {
        const since = t - beats[beat], next = beat + 1 < beats.length ? beats[beat + 1] - beats[beat] : .5;
        this.frac = clamp(since / Math.max(.2, next), 0, 1);
        // Carry the previous pulse through the attack instead of dropping to zero on every beat.
        if (since >= .06) kick = a.strength[beat] * Math.exp(-(since - .06) / .17);
        else {
          const tail = beat === 0 ? 0 : a.strength[beat - 1] * Math.exp(-(t - beats[beat - 1] - .06) / .17);
          kick = tail + (a.strength[beat] - tail) * smooth(since / .06);
        }
        if (beat !== this.beat && since < .15 && strength > .1 && (dance > .25 || beat % 4 === 0) && a.strength[beat] > .2)
          this.rings.push({ t: 0, hue: (beat * 47) % 360, strength: a.strength[beat] * strength * (.35 + .65 * dance) });
      }
      this.beat = beat >= 0 && this.frac < 1 ? beat : -1;
    }
    const follow = (v, goal, step) => v + (goal - v) * (1 - Math.exp(-step / (goal > v ? .05 : .2)));
    this.kick = this.source ? kick * strength : this.kick * Math.exp(-dt / .12);
    this.bass = follow(this.bass, bass * strength, dt); this.high = follow(this.high, high * strength, dt);
    this.loud = follow(this.loud, loud * strength, dt * .5);
    // Let sustained quiet and pauses settle sooner than a change of musical energy.
    const quiet = !this.source || this.loud <= .04 * strength;
    this.dance = follow(this.dance, quiet ? 0 : dance * strength, quiet ? dt : dt * .12);
    if (!this.source && this.on <= 0) this.kick = this.bass = this.high = this.loud = this.dance = 0;
    for (const ring of this.rings) ring.t += dt / 1.8;
    if (this.rings.length) this.rings = this.rings.filter((ring) => ring.t < 1);
    // The minds in the distance only rock softly, once in four beats, each a little after the other.
    for (let i = 1; i < this.balls.length; i++) {
      const goal = this.beat >= 0 ? Math.sin(Math.PI / 2 * (this.beat + this.frac) + i * 1.7) * (this.dance * .9 + this.loud * .12) : 0;
      this.balls[i] += (goal - this.balls[i]) * (1 - Math.exp(-6 * dt));
    }
  }

  /** A reality dances: it hops on every other beat and sways over two, the livelier the music the more. */
  move3(b, dt) {
    const d = b.dance ??= { x: 0, y: 0, z: 0 }, p = b.position;
    let x = 0, y = 0, z = 0;
    const amount = (this.dance * 1.1 + this.loud * .12) * (1 - .85 * b.sleep);
    if (this.beat >= 0 && amount > .001) {
      const own = b.reality.voice, far = Math.hypot(p.x, p.z);
      if (((this.beat + own) & 1) === 0) y = Math.sin(Math.PI * Math.min(1, this.frac * 1.25)) * amount;
      if (far > .1) { const sway = Math.sin(Math.PI * (this.beat + this.frac) + own * 2.1) * amount * .6 / far; x = -p.z * sway; z = p.x * sway; }
    }
    const step = 1 - Math.exp(-18 * dt);
    d.x += (x - d.x) * step; d.y += (y - d.y) * step; d.z += (z - d.z) * step;
    p.x += d.x; p.y += d.y; p.z += d.z;
  }

  /** How much a reality swells with the beat (1 without music). */
  get swell() { return 1 + this.kick * (.05 + .13 * this.dance) + this.bass * .05; }

  /** Rings that run outwards from the Mind, glints for the high notes, a warmer light when it is loud. */
  draw(scene) {
    if (this.on <= 0 && !this.rings.length) return;
    const v = this.view, o = v.wobble[0], far = 1 - .8 * v.lookBack;
    for (const { t, hue, strength } of this.rings) {
      const radius = 4 + 19 * (1 - (1 - t) ** 2), fade = (1 - t) ** 2 * Math.min(1, t * 8);
      for (let k = 0; k < 3; k++) scene.ring(scene.additiveLines, o, radius - k * .12, hsv(hue, .45, 1), .85 * strength * fade * far * (1 - k * .3));
    }
    if (this.loud > .01 && v.mindScale > .5)
      scene.atmosphere.glow(scene.atmosphere.pearl, o, v.mainRadius * 11, [1, .84, .63], (.12 * this.loud + .1 * this.kick) * far);
    if (this.high <= .03) return;
    this.glints ??= Array.from({ length: 130 }, () => {
      const y = Math.random() * 1.4 - .7, around = Math.random() * 2 * Math.PI, d = 9 + Math.random() * 26, flat = Math.sqrt(1 - y * y);
      return { x: Math.cos(around) * flat * d, y: y * .7 * d, z: Math.sin(around) * flat * d, phase: Math.random() * 2 * Math.PI };
    });
    const bright = Math.min(1, this.high);
    for (const g of this.glints) {
      const twinkle = Math.max(0, Math.sin(v.viewTime * 5 + g.phase * 3)), a = bright * twinkle * twinkle * .8;
      if (a > .03) scene.additiveDots.add(g.x, g.y, g.z, .28 + .3 * bright, .78, .89, 1, a);
    }
  }
}

/** What was kept of the person's settings; whatever is missing or cannot be understood stays as at the first start. */
function settings() {
  let kept = null;
  try { kept = JSON.parse(localStorage.getItem('mindsim-music')); } catch (e) { /* as at the first start */ }
  const number = (v, least, most, usual) => (Number.isFinite(v) ? clamp(v, least, most) : usual);
  const tone = Array.isArray(kept?.tone) && kept.tone.length === BANDS.length ? kept.tone : [];
  return { shuffle: kept?.shuffle === true, movement: number(kept?.movement, 0, 1.5, 1), tone: BANDS.map((_, k) => number(tone[k], -MOST, MOST, 0)) };
}

/** Where the last visit left the music. */
function lastPlace() {
  try {
    const last = JSON.parse(localStorage.getItem('mindsim-music-place'));
    return typeof last?.song === 'string' ? { song: last.song, at: Number.isFinite(last.at) ? Math.max(0, last.at) : 0, playing: last.playing === true } : null;
  } catch (e) { return null; }
}

// The folder of last time lies in the browser's own store, as a key to it and not as a copy. Browsers without such
// keys (Firefox, Safari) forget it with the page.
const store = (mode, ask) => new Promise((take, fail) => {
  const opening = indexedDB.open('mindsim-music', 1);
  opening.onupgradeneeded = () => opening.result.createObjectStore('kept');
  opening.onerror = () => fail(opening.error);
  opening.onsuccess = () => {
    const act = opening.result.transaction('kept', mode), request = ask(act.objectStore('kept'));
    act.oncomplete = () => { opening.result.close(); take(request.result); };
    act.onerror = act.onabort = () => { opening.result.close(); fail(act.error); };
  };
});
async function recall() { try { const kept = await store('readonly', (s) => s.get('folder')); return kept?.requestPermission ? kept : null; } catch (e) { return null; } }
async function remember(folder) { try { await store('readwrite', (s) => s.put(folder, 'folder')); } catch (e) { /* then it is known until the page closes */ } }

/** The songs below a folder; each is only opened when its turn comes. */
async function songsIn(folder) {
  const songs = [];
  const walk = async (dir, path, depth) => {
    for await (const entry of dir.values()) {
      if (songs.length >= 3000) return;
      const name = entry.name, where = path + '/' + name;
      if (entry.kind === 'directory') { if (depth < 6) await walk(entry, where, depth + 1).catch(() => {}); }
      else if (KINDS.test(name)) songs.push({ name, webkitRelativePath: where, arrayBuffer: async () => (await entry.getFile()).arrayBuffer() });
    }
  };
  await walk(folder, folder.name, 0);
  return songs;
}

/** What was dropped: a folder the page may come back to, or the songs in the files and folders. */
export async function dropped(transfer) {
  const items = [...transfer.items].filter((item) => item.kind === 'file');
  const keys = items[0]?.getAsFileSystemHandle ? items.map((item) => item.getAsFileSystemHandle().catch(() => null)) : [];   // (has to be asked for at once)
  const entries = [...transfer.items].map((item) => item.webkitGetAsEntry?.()).filter(Boolean), plain = [...transfer.files];
  const folders = (await Promise.all(keys)).filter((key) => key?.kind === 'directory');
  if (folders.length === 1 && items.length === 1) return { folder: folders[0] };
  if (folders.length) return { files: [...plain, ...(await Promise.all(folders.map((f) => songsIn(f).catch(() => [])))).flat()] };
  if (!entries.some((e) => e.isDirectory)) return { files: plain };
  const files = [];
  const walk = async (entry, depth) => {
    if (files.length >= 3000) return;
    if (entry.isFile) { if (KINDS.test(entry.name)) files.push(await new Promise((take, fail) => entry.file(take, fail))); return; }
    if (depth > 6) return;
    const reader = entry.createReader();
    for (;;) {
      const some = await new Promise((take, fail) => reader.readEntries(take, fail));
      if (!some.length) break;
      for (const e of some) await walk(e, depth + 1).catch(() => {});   // (one unreadable file does not end the folder)
    }
  };
  for (const e of entries) await walk(e, 0).catch(() => {});
  return { files };
}
