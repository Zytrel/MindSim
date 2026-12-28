// The small window that chooses and steers the person's own music (the second half of Gui/MusicView.cs).
import { lang } from './lang.js';
import { BANDS, MOST, dropped } from './music.js';

const L = (de, en) => (lang.english ? en : de);
const $ = (id) => document.getElementById(id);
const clock = (s) => `${Math.floor(s / 60)}:${String(Math.floor(s) % 60).padStart(2, '0')}`;
const NAMES = BANDS.map((hz) => (hz < 1000 ? `${hz}` : `${hz / 1000}k`)), LONG = BANDS.map((hz) => (hz < 1000 ? `${hz} Hz` : `${hz / 1000} kHz`));
const PLAY = 'M8 5 19 12 8 19Z', PAUSE = 'M8 5V19M16 5V19';

export class MusicView {
  constructor(view) {
    this.view = view; this.music = view.music; this.open = false; this.shown = {};
    const m = this.music, files = $('musicFiles'), folder = $('musicFolderInput');
    $('bMusic').onclick = () => this.set(!this.open);
    $('musicClose').onclick = () => this.set(false);
    $('musicChoose').onclick = () => files.click();
    $('musicFolder').onclick = async () => {
      if (!window.showDirectoryPicker) { folder.click(); return; }
      let chosen;
      try { chosen = await showDirectoryPicker({ id: 'mindsim-music', mode: 'read', startIn: m.folder ?? 'music' }); }
      catch (e) { if (e.name !== 'AbortError') folder.click(); return; }
      m.openFolder(chosen);
    };
    for (const input of [files, folder]) input.onchange = () => { if (input.files.length) m.open(input.files); input.value = ''; };
    $('musicShuffle').onclick = () => { m.shuffle = !m.shuffle; m.keep(); };
    $('musicBack').onclick = () => m.skip(-1);
    $('musicNext').onclick = () => m.skip(1);
    $('musicPlay').onclick = () => { if (m.active) m.togglePause(); else if (!m.searching) m.openLast(); };
    $('musicStop').onclick = () => m.stop();
    const place = $('musicPlace');
    place.oninput = () => { this.pulling = true; this.fill(place, place.value / 1000); };
    place.onchange = () => { this.pulling = false; m.seek(place.value / 1000); };
    const strength = $('musicStrength');
    strength.oninput = () => { m.strength = strength.value / 100; this.fill(strength, strength.value / 150); m.keep(); };
    strength.value = Math.round(m.strength * 100);
    this.fill(strength, m.strength / 1.5); this.fill(place, 0);
    this.tones = BANDS.map((_, k) => {
      const box = document.createElement('label'), bar = document.createElement('input'), name = document.createElement('small');
      Object.assign(bar, { type: 'range', min: -MOST, max: MOST, step: 1, value: m.tone[k] });
      bar.setAttribute('aria-label', LONG[k]); name.textContent = NAMES[k];
      const say = () => { const db = m.tone[k]; $('musicTouched').textContent = `${LONG[k]}: ${db > 0 ? '+' : ''}${db} dB`; };
      bar.oninput = () => { m.setTone(k, +bar.value); m.keep(); say(); };
      bar.onpointerenter = say; bar.onpointerleave = bar.onchange = () => { $('musicTouched').textContent = ''; };
      box.append(bar, name); $('musicTones').append(box);
      return bar;
    });
    $('musicFlat').onclick = () => { this.tones.forEach((bar, k) => { bar.value = 0; m.setTone(k, 0); }); m.keep(); };
    // Songs and folders can also be dropped anywhere on the page.
    addEventListener('dragover', (e) => { if (e.dataTransfer?.types.includes('Files')) e.preventDefault(); });
    addEventListener('drop', async (e) => {
      if (!e.dataTransfer?.types.includes('Files')) return;
      e.preventDefault();
      const found = await dropped(e.dataTransfer);
      this.set(true);
      if (found.folder) m.openFolder(found.folder); else m.open(found.files);
    });
    this.relabel();
  }

  fill(input, part) { input.style.setProperty('--fill', part * 100 + '%'); }

  set(open) {
    this.open = open;
    if (open) { this.view.setHelp(false); this.view.setAiNote(false); }
    $('music').classList.toggle('off', !open); $('bMusic').classList.toggle('active', open);
    document.body.classList.toggle('music-open', open);
  }

  relabel() {
    $('bMusic').textContent = L('Musik', 'Music');
    $('musicTitle').textContent = L('Eigene Musik', 'Your own music');
    $('musicClose').title = L('Schließen', 'Close');
    $('musicChoose').textContent = L('Lieder wählen …', 'Choose songs …');
    $('musicFolder').textContent = L('Ordner wählen …', 'Choose a folder …');
    $('musicDrop').textContent = L('oder zieh Lieder und Ordner in das Fenster', 'or drag songs and folders into the window');
    $('musicShuffle').textContent = L('Zufällig', 'Shuffle');
    $('musicStop').textContent = L('Beenden', 'Stop');
    $('musicBack').title = L('Zurück', 'Back'); $('musicNext').title = L('Nächstes Lied', 'Next song');
    $('musicMove').textContent = L('Bewegung', 'Movement');
    $('musicTone').textContent = L('Klang', 'Tone');
    $('musicFlat').textContent = L('Neutral', 'Flat');
    this.shown = {};
  }

  update() {
    if (this.open && (this.view.help || this.view.aiNote)) this.set(false);
    if (!this.open) return;
    const m = this.music;
    const put = (id, value, apply) => { if (this.shown[id] !== value) { this.shown[id] = value; apply(value); } };
    const last = !m.active && m.folder;   // the folder of last time is a click away
    put('song', m.active ? m.title : last ? L('Zuletzt: ', 'Last time: ') + m.folder.name : L('Noch kein Lied', 'No song yet'), (s) => {
      $('musicSong').textContent = s; $('musicSong').classList.toggle('none', !m.active && !last); $('musicSong').classList.toggle('last', !!last);
    });
    put('state', m.loading || m.searching ? L('wird gelesen und angehört …', 'being read and listened to …')
      : m.refused ? L('Der Browser hat den Ordner nicht freigegeben', 'The browser did not allow the folder')
      : m.nothing ? L('Dort sind gerade keine Lieder zu finden', 'No songs to be found there just now')
      : m.failed ? L('Eine Datei ließ sich nicht lesen', 'One file could not be read')
      : m.list.length > 1 ? L(`Lied ${m.number} von ${m.list.length}`, `Song ${m.number} of ${m.list.length}`)
      : last ? L('Die Wiedergabetaste spielt den Ordner wieder', 'The play key plays this folder again') : '', (s) => { $('musicState').textContent = s; });
    put('time', m.track ? `${clock(m.position)} / ${clock(m.duration)}` : '', (s) => { $('musicTime').textContent = s; });
    put('play', m.paused || !m.active, (still) => {
      $('musicPlay').title = still ? L('Weiter', 'Play') : 'Pause';
      $('musicPlay').querySelector('path').setAttribute('d', still ? PLAY : PAUSE);
    });
    put('shuffle', m.shuffle, (on) => { $('musicShuffle').classList.toggle('active', on); $('musicShuffle').setAttribute('aria-pressed', on); });
    put('percent', Math.round(m.strength * 100) + ' %', (s) => { $('musicPercent').textContent = s; });
    if (!this.pulling) put('place', m.track ? Math.round(m.position / m.duration * 1000) : 0, (p) => { $('musicPlace').value = p; this.fill($('musicPlace'), p / 1000); });
  }
}
