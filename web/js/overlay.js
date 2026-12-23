// Drawn over the 3D view: names and states above the realities, the blue screen, small "z" of sleeping realities,
// and the bluish glow at the edge of the screen (EdgeGlow.cs of the desktop version).
import { THREE, clamp, smooth, hsv } from './gfx.js';
import { L, str } from './lang.js';
import { hash } from './scene.js';
import { State } from './model.js';
import { stateWord, pathColor } from './ui.js';
import { LIMITS } from './lifepaths.js';

const FONT = '"Segoe UI", system-ui, -apple-system, "Helvetica Neue", Arial, "DejaVu Sans", sans-serif';
const rgba = (c, a) => `rgba(${Math.round(c[0])},${Math.round(c[1])},${Math.round(c[2])},${clamp(a, 0, 1)})`;

export class Overlay {
  constructor(view) {
    this.view = view;
    this.fx = document.getElementById('fx'); this.glow = document.getElementById('glow');
    this.c = this.fx.getContext('2d'); this.g = this.glow.getContext('2d');
    this.tmp = new THREE.Vector3();
    this.resize();
  }

  resize() {
    const dpr = this.dpr = Math.min(window.devicePixelRatio || 1, 2);
    this.w = window.innerWidth; this.h = window.innerHeight;
    this.fx.width = Math.round(this.w * dpr); this.fx.height = Math.round(this.h * dpr);
    // The edge glow is soft anyway: one pixel per CSS pixel is enough and saves a lot on phones.
    this.glow.width = this.w; this.glow.height = this.h; this.glowAge = 1; this.dirty = undefined;
  }

  /** Screen position (in CSS pixels) of a point in the world, or null when it is behind the camera. */
  screen(p) {
    const cam = this.view.scene.camera;
    this.tmp.copy(p).project(cam);
    if (this.tmp.z > 1 || this.tmp.z < -1) return null;
    const u = this.view.ui; return { x: ((this.tmp.x * 0.5 + 0.5) * this.w) / u, y: ((-this.tmp.y * 0.5 + 0.5) * this.h) / u };
  }

  draw(dt) {
    const v = this.view, c = this.c, g = this.g, dpr = this.dpr;
    // The labels in the scene fade with the interface (Hide UI) and under the theses and the proof.
    // The "z" of sleeping realities belong to the scene and stay when the panels are hidden.
    const sceneOn = v.introDone && !v.theses && !v.proof;
    this.dt = dt;
    // Zooming out towards the infinity, they fade gradually with the distance (gone at 135).
    const far = smooth(clamp((135 - v.remote) / 55, 0, 1));
    const labelsOn = sceneOn && !document.body.classList.contains('ui-hidden');
    this.labelFade = Math.min(1, Math.max(0, (this.labelFade ?? 0) + (labelsOn ? dt : -dt) / 0.6));
    this.sceneFade = Math.min(1, Math.max(0, (this.sceneFade ?? 0) + (sceneOn ? dt : -dt) / 0.6));
    if (far > 0 && (this.labelFade > 0 || (this.sceneFade > 0 && v.sleepMarks.length))) {
      c.setTransform(1, 0, 0, 1, 0, 0); c.clearRect(0, 0, this.fx.width, this.fx.height);
      const ease = (f) => f * f * (3 - 2 * f);
      c.save(); c.setTransform(dpr * v.ui, 0, 0, dpr * v.ui, 0, 0);
      const { right, infront } = this.viewHelpers();
      c.globalAlpha = ease(this.sceneFade) * far; this.sleepZ(c, right, infront);
      if (this.labelFade > 0) { c.globalAlpha = ease(this.labelFade) * far; this.labels(c, right, infront); }
      c.restore();
      this.dirty = true; this.fx.style.visibility = '';
    } else if (this.dirty !== false) {
      // Nothing to show (supernova, theses, hidden interface): clear once, then leave the big canvas alone.
      c.setTransform(1, 0, 0, 1, 0, 0); c.clearRect(0, 0, this.fx.width, this.fx.height);
      this.dirty = false; this.fx.style.visibility = 'hidden';
    }
    // The card of an open decision stands with the labels: without them (hidden interface, far out) it goes.
    if (!(far > 0 && this.labelFade > 0)) v.wingView?.circles.clear();
    v.wingView?.card(far > 0.5 && labelsOn);
    // It undulates slowly, so about 20 pictures a second are plenty.
    this.glowAge += dt;
    if (this.glowAge >= 1 / 20) {
      this.glowAge = 0;
      g.setTransform(1, 0, 0, 1, 0, 0); g.clearRect(0, 0, this.glow.width, this.glow.height);
      this.edgeGlow(g);
    }
  }

  /** The camera's right-hand direction and a test whether a point is visible, i.e. not hidden by the Mind. */
  viewHelpers() {
    const v = this.view, cam = v.scene.camera;
    const toward = new THREE.Vector3(), look = new THREE.Vector3(); cam.getWorldDirection(look);
    // Visible only when the Mind does not stand in front of it: the signs of a reality behind the Mind must not shine through.
    const mindR = 2 * v.mindScale + (Math.sin(v.viewTime * 1.3) * 0.08 + v.mindPulse * 0.35) * v.mindScale, mind = v.wobble[0], ray = new THREE.Vector3(), off = new THREE.Vector3();
    const infront = (p) => {
      if (toward.subVectors(p, cam.position).dot(look) <= 0) return false;
      if (mindR <= 0.01) return true;
      ray.subVectors(p, cam.position); off.subVectors(cam.position, mind);
      const a = ray.dot(ray), b = 2 * off.dot(ray), disc = b * b - 4 * a * (off.dot(off) - mindR * mindR);
      if (disc <= 0) return true;
      const t = (-b - Math.sqrt(disc)) / (2 * a);
      return !(t > 0 && t < 1);
    };
    const right = new THREE.Vector3().crossVectors(look, new THREE.Vector3(0, 1, 0)).add(new THREE.Vector3(0.001, 0, 0)).normalize();
    return { right, infront };
  }

  labels(c, right, infront) {
    const v = this.view;
    this.details(c, right, infront);
    for (const b of v.bubbles.values()) if (b.bluescreen) this.bluescreen(c, b, right, infront);
    this.nameplates(c, right);
    // The small decisions: a butterfly at every reality whose decision is open (see wingview.js).
    v.wingView?.draw(c, right, infront, this.dt ?? 0);
  }

  /** "z" of sleeping realities. */
  sleepZ(c, right, infront) {
    const v = this.view;
    for (const a of v.sleepMarks) {
      const b = a.sender; if (b.returning) continue;
      const r = R * b.size, t = a.t;
      const p = b.position.clone().addScaledVector(right, r * 0.8 + t * 1.6 + Math.sin(t * 6 + a.offset[0] * 5) * 0.2);
      p.y += r * 0.35 + t * 1.5; p.x += a.offset[0] * 0.3; p.z += a.offset[2] * 0.3;
      if (!infront(p)) continue;
      const s = this.screen(p); if (!s) continue;
      c.font = `${14 + t * 12}px ${FONT}`; c.fillStyle = `rgba(170,190,255,${clamp(Math.sin(t * Math.PI) * b.sleep, 0, 1) * 0.9})`; c.textBaseline = 'top'; c.fillText('z', s.x, s.y);
    }
  }

  // As in Gui/Interface.cs, keep a caption on its current side while it fits.
  // Fade out at the old anchor before choosing a new one across the sphere.
  nameplates(c, right) {
    const v = this.view, w = this.w / v.ui, h = this.h / v.ui;
    const occupied = [...(v.panels.bounds || [])];
    const reserve = (p, r) => occupied.push({ x: p.x - r, y: p.y - r, w: 2 * r, h: 2 * r });
    // The card of an open decision stands below its sphere, where a caption likes to stand: the caption gives way.
    if (v.wingView?.area) occupied.push(v.wingView.area);
    const origin = this.screen(v.wobble[0]);
    const edge = this.screen(v.wobble[0].clone().addScaledVector(right, 2));
    const core = origin && edge ? Math.hypot(edge.x - origin.x, edge.y - origin.y) : 0;
    if (core) reserve(origin, core);
    const visible = [], leaving = [];
    for (const b of v.bubbles.values()) {
      const plate = b.plate ??= { level: 0 };
      const circle = b.returning || b.size < .3 ? null : this.circle(b, right);
      // A reality that leaves (behind the camera, home to the mind) lets its caption fade out where it was.
      if (!circle) { if (plate.level > 0 && plate.title) leaving.push(plate); continue; }
      const i = b.reality, focus = b === v.selected || v.hoverScene === i || v.hoverFromList === i;
      const priority = (focus ? 4 : 0) + (i.isThis ? 2 : 0) + (plate.level > 0 ? 1 : 0);
      visible.push({ ...circle, b, focus, priority, plate });
      reserve(circle.m, circle.r);
    }
    visible.sort((a, b) => b.priority - a.priority || b.r - a.r);
    c.save(); c.textAlign = 'center'; c.textBaseline = 'middle';
    const opacity = c.globalAlpha;
    const titleFont = '15px ' + FONT, smallFont = '13px ' + FONT;
    const caption = (plate, p, radius, title, tint, detail, stage) => {
      const elapsed = v.viewTime - (plate.last ?? 0);
      const dt = clamp(elapsed, 0, .1);
      if (elapsed > .25) plate.level = 0;
      plate.last = v.viewTime;
      const pinned = plate.level > 0;
      const titleWidth = this.width(c, titleFont, title) + 18;
      const detailWidth = detail ? this.width(c, smallFont, detail) + 18 : 0;
      const stageWidth = stage ? this.width(c, smallFont, stage) + 18 : 0;
      let width = plate.width, height = plate.height, fits = false;
      if (p && p.x >= 0 && p.x <= w && p.y >= 0 && p.y <= h) {
        for (let lines = stage ? 3 : detail ? 2 : 1; lines > 0 && !fits; lines--) {
          const bw = Math.max(titleWidth, lines >= 2 ? detailWidth : 0, lines === 3 ? stageWidth : 0);
          const bh = 26 + (lines - 1) * 16;
          if (bw > w - 10) continue;
          const x = clamp(p.x - bw / 2, 5, w - bw - 5);
          const gap = pinned && lines <= plate.lines ? -1 : 4;
          for (let attempt = 0; attempt < (pinned ? 1 : 2); attempt++) {
            const below = pinned ? plate.below : attempt === 1;
            const y = below ? p.y + radius + 12 : p.y - radius - bh - 12;
            if (y < 6 + gap || y + bh > h - 6 - gap) continue;
            if (occupied.some(f => x-gap < f.x+f.w && x+bw+gap > f.x && y-gap < f.y+f.h && y+bh+gap > f.y)) continue;
            occupied.push({ x: x-3, y: y-3, w: bw+6, h: bh+6 });
            plate.below = below;
            plate.lines = lines;
            width = bw;
            height = bh;
            fits = true;
            break;
          }
        }
      }
      plate.level = clamp(plate.level + dt * (fits ? 2.5 : -3.3), -.3, 1);   // in .4 s, out .3 s
      if (plate.level <= 0 || titleWidth > w - 10) return;
      const ease = 1 - Math.exp(-17 * dt);
      plate.width = clamp(pinned ? plate.width + (width - plate.width) * ease : width, titleWidth, w - 10);
      plate.height = pinned ? plate.height + (height - plate.height) * ease : height;
      if (fits && plate.lines >= 2) plate.detail = detail;
      if (fits && plate.lines === 3) plate.stage = stage;

      // A subpixel filter with bounded lag keeps captions attached during a fast turn.
      const follow = (old, value) => pinned ? value + clamp((old-value) * Math.exp(-32*dt), -4, 4) : value;
      if (p) {
        plate.x = follow(plate.x, p.x);
        plate.y = follow(plate.y, p.y + (plate.below ? 1 : -1) * (radius + 12));
      }
      // A new title or color (state, language, hover) crossfades with the old one.
      if (plate.title !== title || plate.tint !== tint) {
        if (pinned && plate.title) { plate.oldTitle = plate.title; plate.oldTint = plate.tint; plate.swap = 0; } else plate.swap = 1;
        plate.title = title; plate.tint = tint;
      }
      plate.swap = Math.min(1, plate.swap + dt / .4);
      const x = clamp(plate.x - plate.width / 2, 5, w - plate.width - 5);
      const y = plate.y - (plate.below ? 0 : plate.height);
      const mid = x + plate.width / 2;
      const alpha = opacity * smooth(plate.level);
      c.globalAlpha = alpha;
      c.fillStyle = 'rgba(7,18,35,.81)'; c.beginPath(); c.roundRect(x, y, plate.width, plate.height, 7); c.fill();
      c.font = titleFont;
      const swap = smooth(plate.swap);
      if (swap < 1) { c.globalAlpha = alpha * (1 - swap); c.fillStyle = plate.oldTint; c.fillText(plate.oldTitle, mid, y + 13); }
      c.globalAlpha = alpha * swap; c.fillStyle = tint; c.fillText(title, mid, y + 13);
      const extra = (text, row, color) => {
        const room = Math.min(plate.height - 26 - (row-1)*16, plate.width - this.width(c, smallFont, text));
        if (room <= 0) return;
        c.globalAlpha = alpha * smooth(Math.min(1, room / 16));
        c.font = smallFont; c.fillStyle = color; c.fillText(text, mid, y + 13 + row * 16);
      };
      if (plate.height > 26.5) extra(plate.detail, 1, '#aaafc8');
      if (plate.height > 42.5) extra(plate.stage, 2, '#ffe1be');
    };
    const mindPlate = this.mindPlate ??= { level: 0 };
    if (core || mindPlate.level > 0) caption(mindPlate, core ? origin : null, core * 1.24, L('Der Geist', 'The Mind'), '#ffe1be',
      // For three quarters of a minute after an ability awoke the Mind's name says what it has discovered (see
      // abilities.js); while it carries a wish (see wishes.js), it says so.
      this.view.abilityNew && this.view.viewTime - this.view.abilityAt < 45 ? L(`entdeckt: ${this.view.abilityNew.name.de}`, `discovers: ${this.view.abilityNew.name.en}`)
        : this.view.book?.wishes.carried ? L('trägt einen Wunsch', 'carries a wish') : '');
    for (const { m, r, b, focus, plate } of visible) {
      const i = b.reality;
      const extra = i.state !== State.Awake || i.nightMode > 0 ? ' · ' + stateWord(i) : '';
      const phase = i.hasPhases ? ' · ' + str(i.phaseName) : '';
      const cycle = L('Zyklus', 'Cycle') + ' ' + i.subjectiveTime + '/' + i.physics.lifespan + phase;
      const dream = focus && i.resting && b.dreamLight > .25 && b.dream;
      const stage = dream ? L('Traum · ', 'Dream · ') + str(dream.text) : focus && i.hasPhases ? str(i.stage) : '';
      caption(plate, m, r * 1.12, str(i.name) + extra, focus ? '#70e1de' : i.isThis ? '#8cd2ff' : '#ebebf5',
        focus || r > (plate.lines >= 2 ? 23 : 27) ? cycle : '', stage);
    }
    for (const plate of leaving) caption(plate, null, 0, plate.title, plate.tint, '', '');
    c.restore();
  }

  width(c, font, text) {
    const key = font + '|' + text, cache = this.widths ??= new Map();
    let w = cache.get(key);
    if (w === undefined) {
      if (cache.size > 400) cache.clear();
      c.font = font; w = c.measureText(text).width; cache.set(key, w);
    }
    return w;
  }

  /** Middle of a bubble on the screen and its radius there (in logical pixels). */
  circle(b, right) {
    const m = this.screen(b.position), e = this.screen(b.position.clone().addScaledVector(right, R * b.size));
    return m && e ? { m, r: Math.hypot(e.x - m.x, e.y - m.y) } : null;
  }

  /** The ring of life around every reality, ripples of events, rising signs and new phases of life (see details.js). */
  details(c, right, infront) {
    const v = this.view, d = v.details, TAU = Math.PI * 2;
    // The projected silhouette of an off-axis sphere is an ellipse. Cut it
    // out of the overlay only for rings behind the Mind and near its edge.
    const cam = v.scene.camera, eye = cam.matrixWorldInverse;
    const center = v.wobble[0].clone().applyMatrix4(eye);
    const rMind = v.mindScale * (2 + Math.sin(v.viewTime * 1.3) * .08 + v.mindPulse * .35);
    const f = this.h * .5 * cam.projectionMatrix.elements[5] / v.ui;
    const den = center.z ** 2 - rMind ** 2;
    const cx = this.w / (2*v.ui) - center.x * center.z * f / den;
    const cy = this.h / (2*v.ui) + center.y * center.z * f / den;
    const minor = f * rMind / Math.sqrt(den);
    const major = minor * Math.sqrt(1 + (center.x ** 2 + center.y ** 2) / den);
    const angle = Math.atan2(-center.y,center.x);
    const mask = (b, m, radius) => {
      if (center.z >= -rMind || rMind <= .01 || Math.hypot(m.x-cx,m.y-cy) > radius+major ||
          this.tmp.copy(b.position).applyMatrix4(eye).z > center.z) return false;
      c.save();
      c.beginPath();
      c.rect(0,0,this.w/v.ui,this.h/v.ui);
      c.moveTo(cx+major*Math.cos(angle),cy+major*Math.sin(angle));
      c.ellipse(cx,cy,major,minor,angle,0,TAU);
      c.clip('evenodd');
      return true;
    };
    for (const b of v.bubbles.values()) {
      if (b.returning || b.size < 0.5) continue;
      const sc = this.circle(b, right); if (!sc || sc.r < 9) continue;
      const i = b.reality, close = b === v.selected || v.hoverScene === i || v.hoverFromList === i;
      const color = i.isThis ? [140, 210, 255] : pathColor(i.course.kind);
      const a = (close ? 0.75 : 0.28) * (0.45 + 0.55 * b.light), r0 = sc.r * 1.17;
      const clipped = mask(b, sc.m, r0 + 5);
      const progress = clamp(i.subjectiveTime / i.physics.lifespan, 0, 1);
      c.lineWidth = 1.2; c.strokeStyle = rgba(color, 0.1 * a); c.beginPath(); c.arc(sc.m.x, sc.m.y, r0 + 0.6, 0, TAU); c.stroke();
      if (progress > 0) { c.lineWidth = 1.9; c.strokeStyle = rgba(color, a); c.beginPath(); c.arc(sc.m.x, sc.m.y, r0 + 0.6, -Math.PI / 2, -Math.PI / 2 + TAU * progress); c.stroke(); }
      if (i.hasPhases) {
        c.lineWidth = 1.2;
        for (const limit of LIMITS) {
          const an = -Math.PI / 2 + TAU * limit, dx = Math.cos(an), dy = Math.sin(an);
          c.strokeStyle = rgba(color, a * (progress >= limit ? 1 : 0.5)); c.beginPath();
          c.moveTo(sc.m.x + dx * (r0 - 3), sc.m.y + dy * (r0 - 3)); c.lineTo(sc.m.x + dx * (r0 + 4), sc.m.y + dy * (r0 + 4)); c.stroke();
        }
      }
      // The head of the ring: a small point where life is right now.
      const head = -Math.PI / 2 + TAU * progress;
      c.fillStyle = rgba(color.map((x) => Math.min(255, x * 1.2)), a); c.beginPath();
      c.arc(sc.m.x + Math.cos(head) * (r0 + 0.6), sc.m.y + Math.sin(head) * (r0 + 0.6), close ? 2.6 : 2, 0, TAU); c.fill();
      if (clipped) c.restore();
    }
    // Ripples of events.
    for (const p of d.ripples) {
      const sc = this.circle(p.b, right); if (!sc || sc.r < 4) continue;
      // A soft, widening halo instead of a sharp line.
      const r = sc.r * (1 + 0.8 * smooth(p.t)), fade = Math.sin(Math.PI * Math.min(1, p.t * 1.15));
      const clipped = mask(p.b, sc.m, r + 3);
      c.lineWidth = 6; c.strokeStyle = rgba(p.color, 0.06 * fade); c.beginPath(); c.arc(sc.m.x, sc.m.y, r, 0, TAU); c.stroke();
      c.lineWidth = 1; c.strokeStyle = rgba(p.color, 0.22 * fade); c.beginPath(); c.arc(sc.m.x, sc.m.y, r, 0, TAU); c.stroke();
      if (clipped) c.restore();
    }
    // Rising signs, words and new phases of life.
    c.textBaseline = 'top';
    for (const f of d.floaters) {
      const b = f.b; if (!infront(b.position)) continue;
      const vis = Math.min(1, f.t * 6) * Math.min(1, (1 - f.t) * 3);
      if (f.below) {
        const p = this.screen(b.position.clone().add(new THREE.Vector3(0, -(R * b.size + 0.35), 0))); if (!p) continue;
        c.font = `15px ${FONT}`; c.textAlign = 'center'; c.fillStyle = rgba(f.color, vis * 0.8);
        c.fillText(str(f.text), p.x, p.y + 6 - smooth(f.t) * 12); c.textAlign = 'left';
      } else {
        const p = this.screen(b.position.clone().addScaledVector(right, R * b.size * 0.85)); if (!p) continue;
        const x = p.x + f.dx, y = p.y - smooth(f.t) * 34 - (f.lift ?? 0);
        if (f.text) {
          c.font = `13px ${FONT}`; let s = str(f.text);
          while (s.length > 3 && c.measureText(s).width > 230) s = s.slice(0, -2).trimEnd() + '…';
          c.fillStyle = rgba(f.color, vis * 0.8); c.fillText(s, x + 6, y - 8);
        } else { c.font = `15px ${FONT}`; c.fillStyle = rgba(f.color, vis * 0.5); c.fillText(f.mark, x, y - 8); }
      }
    }
  }

  /** The blue screen above an aborted reality: ":(" and interference stripes; at the end it contracts to a line and a dot. */
  bluescreen(c, b, right, infront) {
    const v = this.view;
    if (!infront(b.position)) return;
    const mid = this.screen(b.position); if (!mid) return;
    const edge = this.screen(b.position.clone().addScaledVector(right, R)); if (!edge) return;
    const r = Math.hypot(edge.x - mid.x, edge.y - mid.y) / 1, t = b.returnT;
    const open = smooth(clamp(t / 0.1, 0, 1));
    const height = t < 0.75 ? 1 : Math.max(0.012, 1 - smooth((t - 0.75) / 0.15));
    const width = t < 0.9 ? 1 : Math.max(0, 1 - smooth((t - 0.9) / 0.1));
    const w = 2.1 * r * open * width, h = 1.4 * r * open * height;
    if (w < 1 || h < 0.5) return;
    const x = mid.x - w / 2, y = mid.y - h / 2;
    c.fillStyle = 'rgba(0,90,200,0.92)'; c.fillRect(x, y, w, h);
    let seed = (Math.floor(v.viewTime * 12) * 2654435761 + b.reality.subjectiveTime) >>> 0;
    const nr = () => { seed = (Math.imul(seed, 1664525) + 1013904223) >>> 0; return seed / 4294967296; };
    for (let k = 0; k < 4; k++) {
      const sy = y + nr() * h, sh = 1 + nr() * 3, off = (nr() - 0.5) * w * 0.15;
      c.fillStyle = 'rgba(120,170,255,0.27)'; c.fillRect(x + off, sy, w, Math.min(sh, y + h - sy));
    }
    if (height > 0.6 && width > 0.99 && r > 14) {
      const large = clamp(r * 0.55, 12, 40), small = clamp(r * 0.16, 9, 13);
      c.textBaseline = 'top'; c.fillStyle = '#fff'; c.font = `${large}px ${FONT}`; c.fillText(':(', x + w * 0.1, y + h * 0.1);
      c.font = `${small}px ${FONT}`; c.fillStyle = 'rgb(225,235,255)'; c.fillText(L('Realität angehalten', 'Reality halted'), x + w * 0.1, y + h * 0.1 + large * 1.2);
      c.fillStyle = 'rgb(190,210,255)'; c.fillText(L('kein Ergebnis', 'no result'), x + w * 0.1, y + h * 0.1 + large * 1.2 + small * 1.4);
    }
    if (width < 1) { c.fillStyle = `rgba(220,235,255,${width})`; c.beginPath(); c.arc(mid.x, mid.y, 2.5 * (1 - width) + 1, 0, Math.PI * 2); c.fill(); }
  }

  /** A bluish, space-like shimmer at the edge of the screen that slowly undulates ("Wabern"). */
  edgeGlow(g) {
    const v = this.view, w = this.w, h = this.h, t = v.viewTime, depth = 34 * v.ui, perimeter = 2 * (w + h);
    const presence = clamp((v.introTime - v.IGNITE_AT) / 3, 0, 1);
    if (presence <= 0) return;
    // Each edge is computed as a small picture (one column every 6 px, the depth in 48 rows) and stretched over the
    // screen: hundreds of separate strips twenty times a second made the supernova stutter on phones.
    const step = 6, rows = 48, reach = depth * 3.6, rowPx = reach / rows;
    this.edgePictures ??= [];
    g.globalCompositeOperation = 'lighter';
    for (let edge = 0; edge < 4; edge++) {
      const length = edge % 2 === 0 ? w : h, cols = Math.ceil(length / step), across = edge % 2 === 0;
      let pic = this.edgePictures[edge];
      const pw = across ? cols : rows, ph = across ? rows : cols;
      if (!pic || pic.canvas.width !== pw || pic.canvas.height !== ph) {
        const canvas = document.createElement('canvas'); canvas.width = pw; canvas.height = ph;
        const c = canvas.getContext('2d');
        pic = this.edgePictures[edge] = { canvas, c, image: c.createImageData(pw, ph) };
      }
      const data = pic.image.data;
      for (let i = 0; i < cols; i++) {
        const s = i * step;
        const pos = edge === 0 ? s : edge === 1 ? w + s : edge === 2 ? w + h + (w - s) : 2 * w + h + (h - s);
        const along = (pos / perimeter) * Math.PI * 2;
        const wave = 0.5 + 0.22 * Math.sin(along * 3 + t * 0.35) + 0.16 * Math.sin(along * 7 - t * 0.6) + 0.08 * Math.sin(along * 17 + t * 1.1) + 0.06 * Math.sin(along * 2 - t * 0.17);
        const hue = 226 + 20 * Math.sin(along * 2 + t * 0.12) - 12 * Math.sin(along * 5 - t * 0.21);
        const [cr, cg, cb] = hsv(hue, 0.78, 1), d = depth * (0.5 + 1.5 * wave);
        // Two strips from the edge inwards, each fading out linearly: a wide faint one and a narrow bright one.
        const d1 = d * 1.8, a1 = (0.05 + 0.12 * wave) * presence, d2 = d * 0.55, a2 = (0.06 + 0.2 * wave * wave) * presence;
        for (let r = 0; r < rows; r++) {
          const y = (r + 0.5) * rowPx, alpha = a1 * Math.max(0, 1 - y / d1) + a2 * Math.max(0, 1 - y / d2);
          const x = across ? i : edge === 1 ? rows - 1 - r : r, yy = across ? (edge === 0 ? r : rows - 1 - r) : i;
          const o = (yy * pw + x) * 4;
          data[o] = cr * 255; data[o + 1] = cg * 255; data[o + 2] = cb * 255; data[o + 3] = Math.min(255, alpha * 255);
        }
      }
      pic.c.putImageData(pic.image, 0, 0);
      const span = cols * step;
      if (edge === 0) g.drawImage(pic.canvas, 0, 0, span, reach);
      else if (edge === 1) g.drawImage(pic.canvas, w - reach, 0, reach, span);
      else if (edge === 2) g.drawImage(pic.canvas, 0, h - reach, span, reach);
      else g.drawImage(pic.canvas, 0, 0, reach, span);
    }
    // Fine dust drifting through the glow and twinkling.
    for (let k = 0; k < 70; k++) {
      const u = (((hash(k, 91) + t * 0.004 * (1 + hash(k, 92))) % 1) * perimeter);
      const inset = (0.2 + 1.3 * hash(k, 93)) * depth * (1 + 0.3 * Math.sin(t * 0.5 + k));
      let x, y;
      if (u < w) { x = u; y = inset; } else if (u < w + h) { x = w - inset; y = u - w; }
      else if (u < 2 * w + h) { x = w - (u - w - h); y = h - inset; } else { x = inset; y = h - (u - 2 * w - h); }
      const tw = Math.max(0, Math.sin(t * (0.8 + hash(k, 94)) + k * 2.3));
      const r = (0.8 + 1.2 * tw) * v.ui, a = 0.5 * tw * presence;
      if (a > 0.003) { g.globalAlpha = a; g.drawImage(this.dust(), x - r, y - r, 2 * r, 2 * r); }
    }
    g.globalAlpha = 1;
    g.globalCompositeOperation = 'source-over';
  }

  /** A grain of the dust as a small prepared picture (many filled circle paths made some phones draw streaks). */
  dust() {
    if (!this.grain) {
      const n = 16, canvas = document.createElement('canvas'); canvas.width = canvas.height = n;
      const c = canvas.getContext('2d'); c.fillStyle = 'rgb(190,215,255)'; c.beginPath(); c.arc(n / 2, n / 2, n / 2, 0, Math.PI * 2); c.fill();
      this.grain = canvas;
    }
    return this.grain;
  }

}

const R = 1.5;
