// The unknown expanses in the infinity (see expanses.js): what has arisen far out is drawn beyond the spiral, in the
// same quiet lights. A new one is born before your eyes the first time you look out there; until then only a small
// star on the "Overview" button says that something is waiting. The pointer over one (or a tap on it) tells what it
// is and what it arose from. Same geometry as Gui/ExpanseView.cs.
import { THREE, clamp, smooth } from './gfx.js';
import { thash } from './details.js';
import { L, str } from './lang.js';
import { Sfx } from './audio.js';
import { EXPANSES, expanseOf } from './expanses.js';
import { when } from './bookview.js';
import { farAwaited } from './tourfar.js';

const BIRTH = 9;
const GOLD = [1, .882, .745], IVORY = [.92, .92, .96];
const mix = (a, b, t) => [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t];
const ramp = (x) => smooth(clamp(x, 0, 1));
const { sin, cos, PI } = Math, TAU = PI * 2;

/** The points of a formation or a group, in its own plane (it always faces the viewer), and the lines between them. */
function shapeOf(e) {
  if (e.far) return e.far;
  const points = [], links = [], id = 7000 + e.index * 100;
  const chain = (from, to) => { for (let k = from; k < to; k++) links.push([k, k + 1]); };
  switch (e.shape) {
    case 'ring':
      for (let k = 0; k < 14; k++) points.push([cos(k * TAU / 14), .62 * sin(k * TAU / 14)]);
      chain(0, 13); links.push([13, 0]);
      break;
    case 'wave':
      for (let k = 0; k < 15; k++) { const x = -1.4 + 2.8 * k / 14; points.push([x, .42 * sin(x * 2.4)]); }
      chain(0, 14);
      break;
    case 'ladder':
      for (let k = 0; k < 6; k++) {
        const y = -1 + .4 * k;
        points.push([-.3 + .12 * y, y], [.3 + .12 * y, y]);
        links.push([2 * k, 2 * k + 1]);
        if (k > 0) links.push([2 * k - 2, 2 * k], [2 * k - 1, 2 * k + 1]);
      }
      break;
    case 'arc':
      for (let k = 0; k < 11; k++) { const a = PI - PI * k / 10; points.push([1.1 * cos(a), .95 * sin(a) - .4]); }
      chain(0, 10);
      break;
    case 'twin':
      for (let arm = 0; arm < 2; arm++)
        for (let k = 0; k < 8; k++) { const r = .16 + .125 * k, a = .7 * k + arm * PI; points.push([r * cos(a), r * sin(a)]); }
      chain(0, 7); chain(8, 15); links.push([0, 8]);
      break;
    case 'bowl':
      for (let k = 0; k < 9; k++) { const a = PI * k / 8; points.push([-cos(a), .25 - .85 * sin(a)]); }
      chain(0, 8);
      points.push([-.3, .62], [0, .9], [.3, .62]);
      break;
    case 'line':
      for (let k = 0; k < e.count; k++) points.push([-1.1 + 2.2 * k / (e.count - 1), .2 * sin(k * 1.9)]);
      break;
    case 'centre':
      points.push([0, 0]);
      for (let k = 1; k < e.count; k++) { const a = (k - 1) * TAU / (e.count - 1) + .3; points.push([.95 * cos(a), .8 * sin(a)]); }
      break;
    case 'cluster':
      for (let k = 0; k < e.count; k++) { const a = k * 2.4 + thash(id, k), r = .25 + .8 * Math.sqrt((k + .5) / e.count); points.push([r * cos(a), .8 * r * sin(a)]); }
      break;
    case 'circle':
      for (let k = 0; k < e.count; k++) { const a = k * TAU / e.count; points.push([.9 * cos(a), .8 * sin(a)]); }
      break;
    case 'pairs':
      for (let k = 0; k < e.count; k++) { const a = Math.floor(k / 2) * TAU / Math.floor(e.count / 2) + .5; points.push([.8 * cos(a), .7 * sin(a)]); }
      break;
    case 'arcs':
      for (let k = 0; k < e.count; k++) { const a = k * TAU / e.count + .4; points.push([.95 * cos(a), .75 * sin(a)]); links.push([k, (k + 1) % e.count]); }
      break;
  }
  // A nebula: soft clouds in two colours, lying around its place in all three directions, and dust between them.
  const clouds = [], dust = [], n = e.kind === 'nebula' ? 14 : 0, grains = e.kind === 'nebula' ? 80 : 0;
  for (let k = 0; k < n; k++)
    clouds.push({ at: new THREE.Vector3((thash(id, 1 + k) - .5) * 2.3, (thash(id, 21 + k) - .5) * 1.2, (thash(id, 41 + k) - .5) * 2.3).multiplyScalar(e.size),
      wide: e.size * (1 + 1.3 * thash(id, 61 + k)), blend: thash(id, 81 + k) });
  for (let k = 0; k < grains; k++)
    dust.push(new THREE.Vector3(thash(id + 1, k) - .5, thash(id + 2, k) - .5, thash(id + 3, k) - .5).multiplyScalar(e.size * .9).add(clouds[k % n].at));
  return (e.far = { points, links, clouds, dust, at: new THREE.Vector3(e.at.x, e.at.y, e.at.z) });
}

export class ExpanseView {
  constructor(view) {
    this.view = view;
    this.born = new Map();   // arisen expanse → when it began to show itself (in viewTime)
    this.all = EXPANSES;   // the catalogue, for those who only have the view at hand
    this.card = document.getElementById('farCard');
    this.shown = null; this.pinned = null; this.tapped = null;
    this.tmp = new THREE.Vector3(); this.p = new THREE.Vector3(); this.q = new THREE.Vector3();
  }
  get far() { return this.view.book.far; }
  /** So far from the edge of the window an expanse must lie to count as in view (less in a narrow window). */
  get edge() { return Math.min(60, innerWidth * .1, innerHeight * .1); }

  /** How far the view is out for this expanse: 0 it is not to be seen yet, 1 it is fully there. */
  fade(e) { return ramp((this.view.remote - 60 - Math.hypot(e.at.x, e.at.y, e.at.z) * .7) / 106); }

  /** Where a point of the world lies on the screen (in CSS pixels). */
  screen(p) {
    this.tmp.copy(p).project(this.view.scene.camera);
    return { x: (this.tmp.x * .5 + .5) * innerWidth, y: (-this.tmp.y * .5 + .5) * innerHeight, ahead: this.tmp.z > -1 && this.tmp.z < 1 };
  }

  /** How far an expanse has shown itself: unseen ones are born, one after the other, once they are in view. */
  there(a, e) {
    const t = this.view.viewTime, since = this.born.get(a);
    if (since !== undefined) return clamp((t - since) / BIRTH, 0, 1);
    if (a.seen) return 1;
    // The camera tour is on its way: it is born when the camera is nearly there (see tourfar.js).
    if (farAwaited(this.view, a)) return 0;
    // Not before it is in view, and not while another one has only just begun.
    if (this.fade(e) <= .6) return 0;
    for (const began of this.born.values()) if (t - began <= BIRTH * .55) return 0;
    const p = this.screen(shapeOf(e).at);
    const edge = this.edge;
    if (!p.ahead || p.x < edge || p.y < edge || p.x > innerWidth - edge || p.y > innerHeight - edge) return 0;
    this.born.set(a, t);
    const v = this.view;
    if (v.introDone && !v.fixed && v.audio.ready) v.audio.play(Sfx.Light, .4, clamp(p.x / Math.max(1, innerWidth) * 2 - 1, -1, 1) * .5, .63);
    return 0;
  }

  /** Drawn with the infinity, in its additive light. */
  draw(scene, right, up) {
    const t = this.view.viewTime, sky = scene.atmosphere, dots = scene.additiveDots, lines = scene.additiveLines, P = this.p, Q = this.q;
    const dot = (p, size, c, a) => dots.add(p.x, p.y, p.z, size, c[0], c[1], c[2], a);
    const line = (p, q, c, a) => lines.add(p.x, p.y, p.z, q.x, q.y, q.z, c[0], c[1], c[2], a);
    const star = (p, size, tint, light) => {
      sky.glow(sky.corona, p, 8.6 * size, tint, light, p.x * 7 * PI / 180);
      dot(p, 5.7 * size, mix(tint, IVORY, .3), light);
      dot(p, 2 * size, [1, .97, .94], light);
    };
    for (const a of this.far.arisen) {
      const e = expanseOf(a.id);
      if (!e) continue;
      const far = this.fade(e);
      if (far < .01) continue;
      const there = this.there(a, e);
      if (there >= 1 && !a.seen) this.far.watched(a);
      if (there <= 0) continue;
      const fade = far * smooth(there), breath = .5 + .5 * sin(t * .31 + e.index * 1.7), shape = shapeOf(e), at = shape.at;
      const place = (q, into = new THREE.Vector3()) => into.copy(at).addScaledVector(right, e.size * q[0]).addScaledVector(up, e.size * q[1]);

      // Being born: a ring of dust opens around the place, and a light stands in it for a moment.
      if (there < 1) {
        const u = there, light = ramp(u / .16) * ramp((1 - u) / .7) * far;
        sky.glow(sky.pearl, at, e.size * (.5 + 1.1 * u), mix(e.tint, GOLD, .5), .8 * light);
        for (let j = 0; j < 48; j++) {
          const angle = j * TAU / 48, r = e.size * (.2 + 1.25 * u ** .68) * (.92 + .16 * thash(j, e.index));
          dot(P.copy(at).addScaledVector(right, r * cos(angle)).addScaledVector(up, r * sin(angle)), 1.9, e.tint, .8 * light);
        }
      }

      if (e.kind === 'nebula') {
        shape.clouds.forEach((c, k) => {
          const swell = 1 + .05 * sin(t * .23 + k * 2.1);
          sky.glow(sky.mist, P.copy(at).add(c.at), c.wide * swell, mix(e.tint, e.tint2, c.blend), (.12 + .03 * breath) * fade, k * 47 * PI / 180);
        });
        const shade = mix(e.tint, IVORY, .35);
        for (const p of shape.dust) dot(P.copy(at).add(p), .65, shade, .56 * fade);
        for (let k = 0; k < 4; k++)
          star(P.copy(at).addScaledVector(shape.clouds[k * 2].at, .55), .5 + .5 * thash(e.index, k), mix(e.tint2, IVORY, .4), fade * (.62 + .2 * sin(t * .7 + k * 2.3)));
      } else if (e.kind === 'stars') {
        // The lines draw themselves from star to star while it is born.
        shape.links.forEach(([from, to], k) => {
          const drawn = ramp(there * 1.6 * shape.links.length - k * 1.2 - shape.links.length * .3);
          if (drawn <= 0) return;
          place(shape.points[from], P); place(shape.points[to], Q);
          line(P, Q.lerpVectors(P, Q, drawn), e.tint, (.3 + .1 * breath) * far);
        });
        shape.points.forEach((q, k) => {
          const size = .5 + .55 * thash(7000 + e.index * 100, 200 + k);
          star(place(q, P), size, e.tint, fade * (.66 + .16 * sin(t * .72 + k * 3.1) + .16 * (.5 + .5 * cos((t * .11 - k * .09) * TAU)) ** 8));
        });
      } else {
        // A group of minds: each a warm light of its own, with small worlds around it, like the ones we know.
        sky.glow(sky.mist, at, e.size * 3.2, e.tint, .09 * fade);
        const world = new THREE.Vector3(), before = new THREE.Vector3();
        shape.points.forEach((point, k) => {
          let q = point;
          if (e.shape === 'pairs') { const turn = t * .16 + Math.floor(k / 2) * 2.1 + (k % 2) * PI; q = [q[0] + .22 * cos(turn), q[1] + .22 * sin(turn)]; }
          if (e.shape === 'line') q = [q[0], q[1] + .05 * sin(t * .2 + k)];
          const p = place(q, P), size = e.shape === 'centre' && k === 0 ? 1.7 : 1.2, light = fade * (.72 + .16 * sin(t * .5 + k * 2.7 + e.index));
          sky.glow(sky.corona, p, 9 * size, e.tint, light, (k * 40 + t) * PI / 180);
          dot(p, 5.6 * size, mix(e.tint, GOLD, .5), light);
          dot(p, 2.2 * size, IVORY, light);
          for (let j = 0; j < 2; j++) {
            const turn = t * (.4 - .1 * j) * (k % 2 === 0 ? 1 : -1) + k * 1.3 + j * 2.4, r = (2.9 + 1.5 * j) * size;
            const on = (angle, into) => into.copy(p).addScaledVector(right, r * cos(angle)).addScaledVector(up, r * (.5 * sin(angle) + .3 * cos(angle + k)));
            line(on(turn - .6, before), on(turn, world), e.tint, .34 * fade);
            dot(world, 2, IVORY, .9 * fade);
          }
        });
        // "The Asking Ones" send a light to each other, from one to the next, again and again.
        const from = new THREE.Vector3(), to = new THREE.Vector3(), bow = new THREE.Vector3(), prev = new THREE.Vector3();
        shape.links.forEach(([i, j], k) => {
          place(shape.points[i], from); place(shape.points[j], to);
          bow.copy(at).sub(Q.lerpVectors(from, to, .5));
          const u = (t * .09 + k * .25) % 1;
          prev.copy(from);
          for (let n = 1; n <= 16; n++) {
            const step = n / 16;
            P.lerpVectors(from, to, step).addScaledVector(bow, -.35 * sin(PI * step));
            line(prev, P, e.tint, .16 * fade);
            dot(P, 2.4, IVORY, fade * Math.exp(-(((step - u) * 7) ** 2)));
            prev.copy(P);
          }
        });
      }
    }
  }

  /** The expanse at this place of the screen (CSS pixels), if one is to be seen there. */
  at(x, y) {
    const v = this.view;
    if (v.remote <= 120 || !v.introDone || v.proof || v.theses || v.bookOpen || v.giftOpen || v.help) return null;
    const right = this.q.setFromMatrixColumn(v.scene.camera.matrixWorld, 0).clone();
    let best = Infinity, found = null;
    for (const a of this.far.arisen) {
      const e = expanseOf(a.id), since = this.born.get(a);
      if (!e || this.fade(e) < .5 || (!a.seen && !(since !== undefined && v.viewTime - since > BIRTH * .5))) continue;
      const centre = shapeOf(e).at, p = this.screen(centre);
      if (!p.ahead) continue;
      const edge = this.screen(this.p.copy(centre).addScaledVector(right, e.size));
      const reach = Math.max(30 * v.ui, Math.hypot(edge.x - p.x, edge.y - p.y) * (e.kind === 'nebula' ? 1.2 : 1.05)), away = Math.hypot(p.x - x, p.y - y);
      if (away > reach || away / reach >= best) continue;
      best = away / reach; found = { a, e, x: p.x, y: p.y };
    }
    return found;
  }

  /** A tap into the infinity (touch has no hover): true if it showed or put away the card of an expanse. */
  tap(x, y) {
    const hit = this.at(x, y), was = this.tapped;
    this.tapped = hit && hit.a !== was ? hit.a : null;
    return hit != null || was != null;
  }

  /**
   * Out in the infinity, while something waits that is not in view: a small light at the edge of the window, on the
   * side where it lies. Turn the view that way and it is born.
   */
  hint() {
    const v = this.view, node = this.hintNode ??= document.getElementById('farHint');
    let at = null;
    if (v.remote > 150 && v.introDone && !v.proof && !v.theses && !v.bookOpen && !v.giftOpen)
      for (const a of this.far.arisen) {
        const e = expanseOf(a.id);
        if (a.seen || this.born.has(a) || !e) continue;
        if (this.fade(e) <= .6) break;
        const p = this.screen(shapeOf(e).at), mx = innerWidth / 2, my = innerHeight / 2;
        const rim = this.edge;
        if (p.ahead && p.x >= rim && p.y >= rim && p.x <= innerWidth - rim && p.y <= innerHeight - rim) break;   // in view: it is about to be born
        // Behind the camera the projection is mirrored: w is negative there.
        const behind = this.q.copy(shapeOf(e).at).applyMatrix4(v.scene.camera.matrixWorldInverse).z > 0;
        let wx = (p.x - mx) * (behind ? -1 : 1), wy = (p.y - my) * (behind ? -1 : 1);
        const long = Math.hypot(wx, wy);
        if (long < 1) { wx = 1; wy = 0; } else { wx /= long; wy /= long; }
        const edge = 30 * v.ui, reach = Math.min((mx - edge) / Math.max(.001, Math.abs(wx)), (my - edge) / Math.max(.001, Math.abs(wy)));
        at = { x: mx + wx * reach, y: my + wy * reach };
        break;
      }
    if (!at) { if (this.hinting) { node.classList.add('off'); this.hinting = false; } return; }
    node.style.left = at.x + 'px'; node.style.top = at.y + 'px';
    if (!this.hinting) { node.classList.remove('off'); this.hinting = true; }
  }

  /** Every frame: the card of the expanse under the pointer (or the tapped one). */
  update(pointer) {
    const v = this.view;
    let hit = pointer ? this.at(pointer.x, pointer.y) : null;
    if (pointer) this.tapped = null;
    const held = this.pinned ?? this.tapped;
    if (!hit && held) {
      const a = typeof held === 'string' ? this.far.arisen.find((o) => o.id === held) : held, e = a && expanseOf(a.id);
      const p = e && v.remote > 120 ? this.screen(shapeOf(e).at) : null;
      if (p?.ahead) hit = { a, e, x: p.x, y: p.y }; else this.tapped = null;
    }
    $on('bOverview', 'fresh', this.far.unseen && v.distance <= 150);
    this.hint();
    $on('bOverview', 'glow', v.farGlow > .05);
    const card = this.card;
    if (!hit) { if (this.shown) { card.classList.add('off'); this.shown = null; } return; }
    const key = hit.a.id + (L('d', 'e'));
    if (this.shown !== key) {
      this.shown = key;
      const { a, e } = hit, set = (id, text) => { const node = document.getElementById(id); node.textContent = text ?? ''; node.classList.toggle('off', !text); };
      set('farKind', e.kind === 'nebula' ? L('Ein Nebel in der Ferne', 'A nebula in the distance') : e.kind === 'stars' ? L('Eine Sternformation in der Ferne', 'A formation of stars in the distance') : L('Eine Gruppe von Geistern', 'A group of minds'));
      document.getElementById('farKind').style.color = `rgb(${mix(e.tint, GOLD, .5).map((c) => Math.round(c * 255)).join(' ')})`;
      set('farName', str(e.name));
      set('farText', str(e.text));
      const line = a.line && a.line.de ? L(`„${a.line.de}“`, `“${a.line.en}”`) : '';
      set('farLast', line ? L('Zuletzt kam heim:', 'The last to come home:') : '');
      set('farLine', line);
      set('farWho', [a.who && str(a.who), a.path && str(a.path), a.cycle > 0 && L(`Zyklus ${a.cycle}`, `cycle ${a.cycle}`)].filter(Boolean).join(' · '));
      set('farWhen', L(`Seit dem ${when(a.at)}`, `Since ${when(a.at)}`));
      card.classList.remove('off');
    }
    // Beside its expanse, inside the window, never over it.
    const u = v.ui, w = card.offsetWidth * u, h = card.offsetHeight * u, gap = 26 * u;
    let x = clamp(hit.x + gap, 10, innerWidth - w - 10), y = hit.y + gap;
    if (y + h > innerHeight - 10) y = hit.y - gap - h;
    y = Math.max(10, y);
    if (x < hit.x + gap && Math.abs(hit.y - (y + h / 2)) < h / 2 + 10) x = Math.max(10, hit.x - gap - w);
    card.style.left = x + 'px'; card.style.top = y + 'px';
  }
}

const marks = {};
function $on(id, name, on) {
  const key = id + name;
  if (marks[key] === on) return;
  marks[key] = on; document.getElementById(id)?.classList.toggle(name, on);
}

export { EXPANSES };
