// The fifth part of the book: the personal universe (see universe.js). It shows the whole sky this Mind's history
// has made, says in three lines what it is made of, and saves it as a large picture or as a moving background.
import { L, lang, pair } from './lang.js';
import { NAMES, page } from './universe.js';

const $ = (id) => document.getElementById(id);
const stamp = () => { const t = new Date(), p = (n) => String(n).padStart(2, '0'); return `${t.getFullYear()}-${p(t.getMonth() + 1)}-${p(t.getDate())}-${p(t.getHours())}${p(t.getMinutes())}${p(t.getSeconds())}`; };

export class UniverseView {
  constructor(view) {
    this.view = view;
    this.root = $('universe');
    this.canvas = $('uniPicture');
    this.shown = -1; this.note = null; this.noteAt = -99;
    $('uniSave').onclick = () => this.savePicture();
    $('uniMove').onclick = () => this.saveBackground();
    // A click on the picture gives the sky the whole page, the next one brings the page back.
    this.canvas.onclick = () => { this.root.classList.toggle('large'); this.shown = -1; this.wide = null; };
  }
  show(on) {
    this.root.classList.toggle('off', !on);
    if (on) { this.shown = -1; this.key = null; }
    this.root.classList.remove('large');
  }

  /** What the sky says about itself above the picture: how far it has become the Mind's own, in words. */
  about() {
    const depth = this.view.universe.depth;
    return depth < .12 ? L('Noch ist dieser Himmel schlicht. Mit jedem Leben wird er mehr der eigene.', 'This sky is still plain. With every life it becomes more its own.')
      : depth < .5 ? L('Dieser Himmel beginnt, der eigene zu werden', 'This sky begins to become its own')
      : depth < .8 ? L('Dieser Himmel trägt die Züge dieses Geistes', 'This sky bears the features of this Mind')
      : L('Diesen Himmel gibt es nur einmal', 'There is this sky only once');
  }
  relabel() {
    $('uniSave').textContent = L('Als Bild speichern', 'Save as a picture');
    $('uniMove').textContent = L('Als bewegten Hintergrund speichern', 'Save as a moving background');
    this.key = null;
  }

  update() {
    const v = this.view, u = v.universe, sky = v.scene?.atmosphere;
    // The picture: the sky behind the world as it is now, drawn again whenever it has been painted anew.
    if (sky?.targets && this.shown !== sky.painted) {
      this.shown = sky.painted;
      const picture = sky.picture(u, 1920, 1080);
      const width = this.root.classList.contains('large') ? picture.width : picture.width / 2;
      this.canvas.width = width; this.canvas.height = width * 9 / 16;
      const ctx = this.canvas.getContext('2d');
      ctx.imageSmoothingQuality = 'high';
      ctx.drawImage(picture, 0, 0, this.canvas.width, this.canvas.height);
      $('bookSub').textContent = this.about();
    }
    const key = `${lang.english}|${u.lived > 0}|${u.figures > 0}|${u.far > 0}|${u.worlds > 0}|${u.comets > 0}|${u.leading.map((g) => g.id)}|${u.stars.length > 0}|${u.clouds[0]?.path.en}|${u.clouds[0]?.bright}`;
    if (key !== this.key) {
      this.key = key;
      const lines = [];
      if (u.leading.length === 2) {
        const a = pair(NAMES[u.leading[0].id]), b = pair(NAMES[u.leading[1].id]);
        lines.push(L(`Die Farben des Nebels: Erlebnisse ${a.de} und ${b.de}. Davon haben die Leben dieses Geistes mehr nach Hause gebracht als üblich.`,
          `The colours of the nebula: experiences ${a.en} and ${b.en}. The lives of this Mind have brought home more of them than is usual.`));
      } else lines.push(L('Die Farben des Nebels sind noch die des Anfangs. Sie kommen aus dem, was die Leben nach Hause bringen.',
        'The colours of the nebula are still those of the beginning. They come from what the lives bring home.'));
      lines.push(u.stars.length ? L('Die Sternbilder: die Entdeckungen dieses Geistes, so wie sie im Buch stehen.', 'The constellations: the discoveries of this Mind, as they stand in the book.')
        : L('Die Sternbilder: Noch steht keines am Himmel. Jede Entdeckung wird ein Stern.', 'The constellations: none stands in the sky yet. Every discovery becomes a star.'));
      const c = u.clouds[0];
      lines.push(c ? L(`Das Licht: Am stärksten leuchtet der Lebensweg „${c.path.de}“, dessen Leben auffallend ${c.bright ? 'hell' : 'schwer'} nach Hause kamen. Helle Wege leuchten warm, schwere tiefblau.`,
          `The light: the life path “${c.path.en}” shines strongest, its lives came home markedly ${c.bright ? 'bright' : 'hard'}. Bright paths shine warm, hard ones deep blue.`)
        : L('Das Licht: Es folgt den Lebenswegen, sobald Leben nach Hause kommen.', 'The light: it follows the life paths as soon as lives come home.'));
      const things = [];
      if (u.lived > 0) things.push(L('Die Galaxie: Jedes Leben, das nach Hause kam, ist ein Stern darin.', 'The galaxy: every life that came home is a star in it.')
        + (u.figures > 0 ? L(' Die Figuren sind die Zeichnungen des Geistes, so sicher wie seine Hand heute ist.', ' The figures are the Mind’s drawings, as sure as its hand is today.') : ''));
      const also = [[u.far, 'ferne Galaxien für die entdeckten Weiten', 'far galaxies for the expanses that have arisen'],
        [u.worlds, 'Ringwelten für seltene Realitäten', 'ringed worlds for rare realities'], [u.comets, 'Kometen für erfüllte Wünsche', 'comets for wishes that came true']].filter(([n]) => n > 0);
      if (also.length) things.push(L('Dazu ' + also.map((a) => a[1]).join(', ') + '.', 'And ' + also.map((a) => a[2]).join(', ') + '.'));
      lines.push(...things);
      $('uniLines').replaceChildren(...lines.map((line) => Object.assign(document.createElement('p'), { textContent: line })));
    }
    // The picture takes the room the lines and the keys leave, sixteen to nine.
    const room = this.root.clientHeight - (this.root.classList.contains('large') ? 0 : $('uniBelow').offsetHeight + 14), wide = Math.max(160, Math.min(this.root.clientWidth, room * 16 / 9));
    if (wide !== this.wide) { this.wide = wide; this.canvas.style.width = wide + 'px'; this.canvas.style.height = wide * 9 / 16 + 'px'; }
    const left = 9 - (performance.now() / 1000 - this.noteAt);
    $('uniNote').textContent = left > 0 && this.note ? this.note : '';
    $('uniNote').style.opacity = Math.min(Math.max(left / 1.5, 0), 1);
  }

  download(blob, name) {
    const a = document.createElement('a'), url = URL.createObjectURL(blob);
    a.href = url; a.download = name;
    document.body.append(a); a.click(); a.remove();
    setTimeout(() => URL.revokeObjectURL(url), 30000);
    this.saved = { name, size: blob.size };
    this.note = L('Gespeichert bei den Downloads des Browsers: ', 'Saved with the downloads of the browser: ') + name; this.noteAt = performance.now() / 1000;
  }
  fail() { this.note = L('Das ließ sich nicht speichern.', 'This could not be saved.'); this.noteAt = performance.now() / 1000; }

  /** Saves the sky as a large picture (3840 × 2160; a phone takes half of that). */
  savePicture() {
    const v = this.view, sky = v.scene?.atmosphere;
    if (!sky?.targets) return;
    const large = Math.min(window.innerWidth, window.innerHeight) > 620;
    try { sky.picture(v.universe, large ? 3840 : 1920, large ? 2160 : 1080).toBlob((blob) => blob ? this.download(blob, `MindSim-Universe-${stamp()}.png`) : this.fail(), 'image/png'); }
    catch { this.fail(); }
  }

  /**
   * Saves the sky as a moving background: one file that paints this sky by itself and lets it drift slowly, its
   * stars twinkling. It opens in any browser; programs that show a web page as the desktop background take it as it is.
   */
  async saveBackground() {
    const v = this.view;
    try {
      const script = document.getElementById('wallpaper')?.textContent ?? await fetch('wallpaper.js').then((r) => r.text());
      this.download(new Blob([page(v.skySource, v.universeText(), script)], { type: 'text/html' }), `MindSim-Universe-${stamp()}.html`);
    } catch { this.fail(); }
  }
}
