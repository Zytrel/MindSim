// What the camera tour shows out in the infinity is named (see tourfar.js): while the camera rests at a sight, a few
// quiet words below it say what it is. On a round over the sights the passing events of the spiral are named, too.
// Same course as Gui/SightView.cs.
import { THREE, clamp, smooth } from './gfx.js';
import { L, str } from './lang.js';
import { expanseOf } from './expanses.js';
import { FAR_OUT } from './tourfar.js';

const GOLD = [1, .882, .745];
const ramp = (x) => smooth(clamp(x, 0, 1));

export class SightView {
  constructor(view) {
    this.view = view;
    this.note = document.getElementById('sightNote');
    this.event = document.getElementById('farEvent');
    this.shown = null; this.key = ''; this.fade = 0; this.round = 0; this.said = ''; this.out = null;
    this.tmp = new THREE.Vector3(); this.p = new THREE.Vector3();
  }

  /** The words come when the camera has nearly arrived and go before it leaves. An expanse that is only being born is named once it shows. */
  light() {
    const v = this.view, far = v.far;
    if (!far) return 0;
    let light = ramp((far.time - far.approach * .72) / 2.4) * ramp((far.approach + far.stay - far.time) / 1.6);
    if (far.visit) light *= ramp((v.expanses.there(far.visit, expanseOf(far.visit.id)) - .25) / .4);
    return light;
  }

  screen(p) {
    this.tmp.copy(p).project(this.view.scene.camera);
    return { x: (this.tmp.x * .5 + .5) * innerWidth, y: (-this.tmp.y * .5 + .5) * innerHeight, ahead: this.tmp.z > -1 && this.tmp.z < 1 };
  }

  /** Where the scene is free (CSS pixels): the panels keep their room while they are shown. */
  room() {
    const u = this.view.ui, open = !document.body.classList.contains('ui-hidden') && this.view.introDone;
    const box = (id) => { const r = open ? document.getElementById(id)?.getBoundingClientRect() : null; return r && r.width > 0 && r.height > 0 ? r : null; };
    const log = box('log'), left = box('left');
    const wide = innerWidth / u >= 940;
    return { left: wide && left ? left.right + 12 * u : 12 * u, top: 16 * u, right: innerWidth - 12 * u,
      bottom: log ? log.top - 14 * u : innerHeight - 28 * u - (open && !wide ? this.view.panels.bottomInset || 0 : 0) };
  }

  /** Every frame. */
  update(dt) {
    const v = this.view, sight = v.far?.sight ?? null;
    const out = v.remote >= FAR_OUT;
    if (out !== this.out) { this.out = out; v.panels.tourLabel(); }
    let want = this.light();
    if (want > 0 && (this.shown === sight || this.fade <= .01)) this.shown = sight;
    if (this.shown !== sight) want = 0;
    this.fade = want >= this.fade ? want : Math.max(want, this.fade - dt / .7);
    this.round = clamp(this.round + (v.farRound ? dt : -dt) / 1.5, 0, 1);
    const covered = v.proof || v.theses || v.bookOpen || v.giftOpen || v.help || !v.introDone;
    const note = this.note, s = this.shown, p = s && this.fade > .01 && !covered ? this.screen(s.at) : null;
    if (!p?.ahead) { if (note.style.opacity !== '0') { note.style.opacity = '0'; note.style.visibility = 'hidden'; } this.events(covered, null); return; }
    const key = s.kind + str(s.name);
    if (this.key !== key) {
      this.key = key;
      const kind = note.querySelector('h5');
      kind.textContent = str(s.label);
      kind.style.color = `rgb(${s.tint.map((c, k) => Math.round((c + GOLD[k]) * 127.5)).join(' ')})`;
      note.querySelector('h4').textContent = str(s.name);
      note.querySelector('p').textContent = str(s.text);
    }
    const u = v.ui, right = this.p.setFromMatrixColumn(v.scene.camera.matrixWorld, 0).multiplyScalar(s.size).add(s.at), edge = this.screen(right);
    const reach = Math.hypot(edge.x - p.x, edge.y - p.y), w = note.offsetWidth * u, h = note.offsetHeight * u, room = this.room();
    // Below the sight, as near as the free part of the scene allows; the words may lie over its lower rim.
    const y = clamp(Math.min(p.y + reach * .8 + 6 * u, room.bottom - h), room.top, Math.max(room.top, room.bottom - h));
    const x = clamp(p.x, Math.min(room.left + w / 2, innerWidth / 2), Math.max(room.right - w / 2, innerWidth / 2));
    note.style.left = (x - w / 2) + 'px'; note.style.top = y + 'px';
    note.style.opacity = String(smooth(this.fade)); note.style.visibility = 'visible';
    this.events(covered, { left: x - w / 2, top: y, right: x + w / 2, bottom: y + h });
  }

  /** On a round over the sights: what passes in the spiral meanwhile (the 54 second phrase of distantLives) is named where it happens. */
  events(covered, taken) {
    const v = this.view, line = this.event, stars = v.scene.cosmos;
    const far = covered || !stars ? 0 : this.round * ramp((v.remote - 114) / 136);
    let at = null, below = 0, light = 0, text = '';
    if (far > .01) {
      const t = v.viewTime, epoch = Math.floor(t / 54), age = t % 54;
      if (age < 10) { at = stars[epoch * 37 % 192].p; below = 26; light = ramp((age - 1) / 2) * ramp((10 - age) / 3); text = L('Eine Geburt in der Ferne', 'A birth far away'); }
      else if (age > 12 && age < 28) {
        at = this.p.copy(stars[(epoch * 37 + 14) % 192].p).lerp(stars[(epoch * 37 + 21) % 192].p, .5); below = 22;
        light = Math.sin(Math.PI * (age - 12) / 16); text = L('Zwei Geister tauschen sich aus', 'Two minds in exchange');
      } else if (age > 31) {
        // The wave is named at the middle of its arm, so the words stand still while it runs.
        at = stars[epoch % 6 * 32 + 16].p; below = 24; light = ramp((age - 31) / 2) * ramp((53 - age) / 3); text = L('Eine Welle läuft durch die Spirale', 'A wave runs through the spiral');
      }
    }
    const p = at && light > .01 ? this.screen(at) : null;
    if (p?.ahead) {
      if (this.said !== text) { this.said = text; line.textContent = text; }
      const u = v.ui, w = line.offsetWidth * u, room = this.room(), y = p.y + below * u;
      // Nothing is written across the words of a sight.
      const free = !taken || p.x + w / 2 + 8 * u < taken.left || p.x - w / 2 - 8 * u > taken.right || y + 24 * u < taken.top || y - 6 * u > taken.bottom;
      if (free && p.x - w / 2 >= room.left && p.x + w / 2 <= room.right && y >= room.top && y + 18 * u <= room.bottom) {
        line.style.left = (p.x - w / 2) + 'px'; line.style.top = y + 'px';
        line.style.opacity = String(.8 * light * far); line.style.visibility = 'visible';
        return;
      }
    }
    if (line.style.opacity !== '0') { line.style.opacity = '0'; line.style.visibility = 'hidden'; }
  }
}
