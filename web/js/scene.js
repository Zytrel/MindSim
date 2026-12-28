// The 3D view (Three.js): stars, the mind, the minds in the distance, realities, supernova, flows and sparks.
// A port of View.Draw() of the desktop version. Everything is redrawn each frame from the state in main.js.
import { THREE, Dots, Segs, wireSphereGeometry, hsv, smooth, clamp } from './gfx.js';
import { lang } from './lang.js';
import { thash } from './details.js';
import { pathColor } from './ui.js';
import { drawAccents } from './accents.js';
import { drawSparks } from './sparks.js';
import { drawKinship } from './resonance.js';
import { drawHomecoming } from './homecoming.js';
import { drawInfinity } from './infinity.js';
import { drawDream, drawParticles } from './dreams.js';
import { Atmosphere } from './atmosphere.js';
import { moonAt } from './moons.js';
import { traceMindRays, RAY_COUNT, RAY_STEPS } from './thesisscenes.js';

const R = 1.5; // Bubble.RADIUS
const sphereGeo = new THREE.SphereGeometry(1, 28, 18);
const sphereGeoLow = new THREE.SphereGeometry(1, 16, 10);
const wireGeo = wireSphereGeometry(8, 12, 24);

/** Fixed pseudo random number from two integers, like Hash() in the desktop version. */
export function hash(a, b) {
  let h = (Math.imul(a, 374761393) + Math.imul(b, 668265263)) >>> 0;
  h = Math.imul(h ^ (h >>> 13), 1274126177) >>> 0;
  return ((h ^ (h >>> 16)) >>> 0) / 4294967296;
}

/** A pool of translucent spheres (or wire spheres) that is reused every frame. */
class SpherePool {
  constructor(parent, { additive = false, depthWrite = false, wire = false, low = false } = {}) {
    this.parent = parent; this.items = []; this.n = 0; this.additive = additive; this.depthWrite = depthWrite; this.wire = wire; this.low = low;
  }
  begin() { this.n = 0; }
  add(x, y, z, r, [cr, cg, cb], a) {
    if (a <= 0.003 || r <= 0.0005) return;
    let it = this.items[this.n];
    if (!it) {
      const blending = this.additive ? THREE.AdditiveBlending : THREE.NormalBlending;
      const mat = this.wire
        ? new THREE.LineBasicMaterial({ transparent: true, depthWrite: false, blending })
        : new THREE.MeshBasicMaterial({ transparent: !this.depthWrite || true, depthWrite: this.depthWrite, blending });
      it = this.wire ? new THREE.LineSegments(wireGeo, mat) : new THREE.Mesh(this.low ? sphereGeoLow : sphereGeo, mat);
      it.frustumCulled = false; this.parent.add(it); this.items[this.n] = it;
    }
    this.n++;
    it.visible = true; it.position.set(x, y, z); it.scale.setScalar(r);
    it.material.color.setRGB(cr, cg, cb); it.material.opacity = Math.min(1, a);
  }
  end() { for (let k = this.n; k < this.items.length; k++) this.items[k].visible = false; }
  /** Creates n spheres ahead of time (hidden), so the supernova does not have to build them while it plays. */
  warm(n) { this.n = 0; while (this.items.length < n) this.add(0, 0, 0, 1, [0, 0, 0], 1); this.n = 0; this.end(); }
}

const X_AXIS = new THREE.Vector3(1, 0, 0);
const Y_AXIS = new THREE.Vector3(0, 1, 0);
const FLOW = { direction: new THREE.Vector3(), target: new THREE.Vector3(), cross1: new THREE.Vector3(), cross2: new THREE.Vector3(), pos: new THREE.Vector3(), old: new THREE.Vector3() };
const RING = { q: new THREE.Quaternion(), turn: new THREE.Quaternion(), axis: new THREE.Vector3(), p: new THREE.Vector3(), o: new THREE.Vector3() };

const brighten = ([r, g, b], f) => [Math.min(1, r * f), Math.min(1, g * f), Math.min(1, b * f)];
const MOON = new THREE.Vector3();
const mix = (a, b, t) => [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t];
/** A colour with only so much of its colour left (0: grey). A rare reality that knows no colours yet is grey (see rare.js). */
const pale = (c, colour) => { if (colour >= 1) return c; const grey = Math.min(1, .3 * c[0] + .52 * c[1] + .18 * c[2] + .055); return mix([grey, grey, grey], c, Math.max(0, colour)); };
const RARE_GOLD = [250 / 255, 226 / 255, 170 / 255], RARE_AXIS_A = new THREE.Vector3(1, .35, 0), RARE_AXIS_B = new THREE.Vector3(.2, 0, 1);
const c255 = (r, g, b) => [r / 255, g / 255, b / 255];
const WHITE = [1, 1, 1];

function mindsetColor(m) {
  const neutral = [150, 150, 175], target = m >= 0 ? [255, 205, 70] : [220, 50, 60], k = Math.abs(m);
  return c255(neutral[0] + (target[0] - neutral[0]) * k, neutral[1] + (target[1] - neutral[1]) * k, neutral[2] + (target[2] - neutral[2]) * k);
}

export class Scene {
  constructor(view, atmosphere) {
    this.view = view;
    this.canvas = document.getElementById('gl');
    // Phones with sharp screens hardly show jagged edges, but multisampling costs them a lot of time.
    const touch = matchMedia('(pointer: coarse)').matches, sharpPhone = touch && (window.devicePixelRatio || 1) >= 1.5;
    this.renderer = new THREE.WebGLRenderer({ canvas: this.canvas, antialias: !sharpPhone, alpha: false, powerPreference: 'high-performance' });
    // During the supernova a phone or tablet draws the world with one pixel per screen point: the blast is soft light
    // with a lot of overlapping glow, which is far too much for a phone at full resolution. Afterwards it is sharp again.
    this.phone = this.lowRes = touch;
    // All scene colors and baked light maps already contain display-space values.
    this.renderer.outputColorSpace = THREE.LinearSRGBColorSpace;
    this.renderer.setClearColor(new THREE.Color(4 / 255, 5 / 255, 14 / 255), 1);
    this.scene = new THREE.Scene();
    this.atmosphere = new Atmosphere(this.scene, this.renderer, atmosphere);
    this.camera = new THREE.PerspectiveCamera(45, 1, 0.1, 800);

    // One dynamic mesh for the corona, depth-tested like the core.
    const rays = new THREE.BufferGeometry(), vertices = RAY_COUNT * RAY_STEPS * 6;
    for (const name of ['position', 'color'])
      rays.setAttribute(name, new THREE.BufferAttribute(new Float32Array(vertices * 3), 3).setUsage(THREE.DynamicDrawUsage));
    this.rays = new THREE.Mesh(rays, new THREE.MeshBasicMaterial({
      vertexColors: true, transparent: true, depthWrite: false, blending: THREE.AdditiveBlending,
    }));
    this.rays.frustumCulled = false; this.rays.renderOrder = 3; this.scene.add(this.rays);

    // Stars: 700 fixed points far away.
    this.stars = new Dots(700);
    this.starData = [];
    for (let k = 0; k < 700; k++) {
      const d = new THREE.Vector3(Math.random() * 2 - 1, Math.random() * 2 - 1, Math.random() * 2 - 1).normalize().multiplyScalar(90 + Math.random() * 70);
      this.starData.push({ d, size: (0.05 + Math.random() * 0.2) * 2 });
    }
    this.solid = new SpherePool(this.scene, { depthWrite: true });            // opaque spheres
    this.dots = new Dots(9000);                                                   // small round things with depth
    this.additiveDots = new Dots(12000, { additive: true, soft: true });
    this.lines = new Segs(6000);
    this.additiveLines = new Segs(2600, { additive: true });
    this.glowSpheres = new SpherePool(this.scene, { additive: true });
    this.shells = new SpherePool(this.scene);                                     // transparent shells
    this.shellWires = new SpherePool(this.scene, { wire: true });
    this.shellGlow = new SpherePool(this.scene, { additive: true });
    for (const o of [this.stars.points, this.dots.points, this.additiveDots.points, this.lines.lines, this.additiveLines.lines]) this.scene.add(o);
    this.stars.points.renderOrder = -10;
    this.dots.points.renderOrder = 5; this.lines.lines.renderOrder = 4;
    this.additiveDots.points.renderOrder = 8; this.additiveLines.lines.renderOrder = 8;
    this.shells.parent = this.scene;
    // Everything the supernova needs exists from the start and its shaders are compiled before the first frame.
    this.glowSpheres.warm(100);
    this.renderer.compile(this.scene, this.camera);
    this.resize();
  }

  resize() {
    const dpr = this.lowRes ? 1 : Math.min(window.devicePixelRatio || 1, 2);
    this.renderer.setPixelRatio(dpr);
    this.renderer.setSize(window.innerWidth, window.innerHeight, false);
    this.camera.aspect = window.innerWidth / window.innerHeight; this.camera.updateProjectionMatrix();
    // For the round dots: pixels per world unit at distance 1.
    this.dotScale = (window.innerHeight * dpr) / (2 * Math.tan((45 * Math.PI) / 360));
    for (const d of [this.stars, this.dots, this.additiveDots]) d.uniforms.scale.value = this.dotScale;
  }

  /** A circle: center, radius, rotation of the whole circle about an axis (degrees), tilted 90 degrees about X like in raylib's DrawCircle3D. */
  ring(segs, c, r, [cr, cg, cb], a, axis = null, angle = 0, tiltDeg = 90) {
    if (a <= 0.003 || r <= 0) return;
    // Rings are drawn dozens of times per frame: reuse the helper objects instead of creating new ones (phones feel the garbage collector).
    const q = RING.q.setFromAxisAngle(X_AXIS, (tiltDeg * Math.PI) / 180);
    if (axis) q.premultiply(RING.turn.setFromAxisAngle(RING.axis.copy(axis).normalize(), (angle * Math.PI) / 180));
    const N = 64, p = RING.p, o = RING.o;
    for (let k = 0; k <= N; k++) {
      const th = (k / N) * Math.PI * 2;
      p.set(Math.cos(th) * r, Math.sin(th) * r, 0).applyQuaternion(q).add(c);
      if (k > 0) segs.add(o.x, o.y, o.z, p.x, p.y, p.z, cr, cg, cb, a);
      o.copy(p);
    }
  }

  draw() {
    const v = this.view, t = v.viewTime, cam = this.camera;
    const dots = this.dots, ad = this.additiveDots, ln = this.lines, al = this.additiveLines;
    this.solid.begin(); this.glowSpheres.begin(); this.shells.begin(); this.shellWires.begin(); this.shellGlow.begin();
    dots.begin(); ad.begin(); ln.begin(); al.begin(); this.stars.begin();

    const lowRes = this.phone && (v.introTime < v.INTRO_END || (v.nebula.length > 0 && v.introTime - v.IGNITE_AT < 14));
    if (lowRes !== this.lowRes) { this.lowRes = lowRes; this.resize(); }
    this.atmosphere.begin(v);
    if (v.theses) {
      this.renderer.render(this.atmosphere.backdrop, cam);
      return;
    }
    const starLight = clamp(v.introTime / 1.2, 0, 1);
    // When the camera flies out through the star shell (tour, Overview → Infinity), stars close to it fade away.
    // Otherwise a star right beside the lens becomes a huge disc, which phones draw as a flickering blob at the edge.
    const eye = cam.position, spark = Math.min(1, v.music.high) * .7;   // the high notes of the person's music make the stars glitter
    for (const s of this.starData) {
      const near = clamp((Math.hypot(s.d.x - eye.x, s.d.y - eye.y, s.d.z - eye.z) - 12) / 18, 0, 1);
      if (near > 0) this.stars.add(s.d.x, s.d.y, s.d.z, s.size * .65, .92, .92, .96, near * starLight * (.55 + .3 * Math.sin(t + s.d.x)) * (1 + spark * Math.sin(t * 9 + s.d.y * 3.1 + s.d.z)));
    }
    drawInfinity(this);
    this.drawLightBalls(); this.drawMind(); this.drawSupernova();
    v.music.draw(this);

    const cv = cam.position;
    for (const b of v.bubbles.values()) {
      if (b.size <= 0.01) continue;
      const i = b.reality, P = b.position, hue = i.physics.hue;
      // Life thread: the mind computes this reality. Torn with a blue screen.
      if (!b.bluescreen) { const c = hsv(hue, 0.4, 0.9); ln.add(v.wobble[0].x, v.wobble[0].y, v.wobble[0].z, P.x, P.y, P.z, c[0], c[1], c[2], (0.18 + b.light * 0.15 + .34*v.heartbeat)*(b.returning ? b.size : 1)*(1-.83*v.lookBack)); }
      // Particles: as many as the reality has developed, colored by their surroundings (see details.js).
      drawParticles(this, b);
    }
    this.drawDetails();
    for (const p of v.pulses) {
      if (p.target.returning) continue;
      const P = p.target.position;
      dots.add(P.x * p.t, P.y * p.t, P.z * p.t, 0.24, 220 / 255, 235 / 255, 1, 0.9);
    }
    // Feedback stream before falling asleep.
    for (const f of v.returnFlows) {
      if (f.sender.returning) continue;
      const pos = this.flowPlace(f, f.t, FLOW.pos), vis = Math.min(1, Math.min(f.t * 8, (1 - f.t) * 6)), c = hsv(f.hue, 0.5, 1);
      const old = this.flowPlace(f, f.t - 0.05, FLOW.old);
      ln.add(old.x, old.y, old.z, pos.x, pos.y, pos.z, c[0], c[1], c[2], 0.25 * vis);
      dots.add(pos.x, pos.y, pos.z, 0.12, c[0], c[1], c[2], 0.65 * vis);
      ad.add(pos.x, pos.y, pos.z, 0.26, c[0], c[1], c[2], 0.5 * vis);
    }
    drawKinship(this);
    for (const b of v.bubbles.values()) if (b.returning && !b.bluescreen) drawHomecoming(this,b);
    // Quantum echoes: entangled wavy line between two realities ("possibly").
    for (const q of v.quantum) {
      // Plain numbers instead of a new vector for every piece of the wave (this runs 40 times per echo and frame).
      const a = q.sender.position, z = q.target.position;
      let cx = -(z.z - a.z) + 0.001, cz = z.x - a.x;
      const cl = Math.hypot(cx, cz) || 1; cx /= cl; cz /= cl;
      let ox = a.x, oy = a.y, oz = a.z;
      // The whole thread fades in at the start and fades out softly at the end instead of vanishing at once.
      const fade = smooth(clamp(Math.min(q.t / .12, (1 - q.t) / .3), 0, 1));
      // A thread of an ability of the Mind (see abilities.js): in its own light and calmer.
      const tint = q.tint, wave = tint ? 9 : 30, pace = tint ? 2.4 : 10, wide = tint ? .5 : .35;
      for (let s = 1; s <= 40; s++) {
        const u = s / 40, sway = Math.sin(u * wave - t * pace) * wide * Math.sin(u * Math.PI);
        const fx = a.x + (z.x - a.x) * u + cx * sway, fy = a.y + (z.y - a.y) * u + Math.sin(u * Math.PI) * 2.5, fz = a.z + (z.z - a.z) * u + cz * sway;
        const bright = Math.max(0, 1 - Math.abs(u - q.t) * 4);
        if (tint) al.add(ox, oy, oz, fx, fy, fz, tint[0], tint[1], tint[2], (.12 + .62 * bright) * fade);
        else al.add(ox, oy, oz, fx, fy, fz, 80 / 255, 240 / 255, 1, (40 + 215 * bright) * fade / 255);
        ox = fx; oy = fy; oz = fz;
      }
    }
    drawSparks(this);
    drawAccents(this);
    // Transparent shells.
    for (const b of v.bubbles.values()) {
      if (b.size <= 0.01) continue;
      const i = b.reality, P = b.position;
      if (b.bluescreen) {
        const flicker = b.returnT < 0.08 && Math.floor(t * 30) % 2 === 0 ? 0.3 : 1, rb = R * b.size;
        this.shells.add(P.x, P.y, P.z, rb, c255(0, 90, 200), 0.55 * flicker);
        this.shellWires.add(P.x, P.y, P.z, rb * 1.02, c255(150, 190, 255), 0.5 * flicker);
        continue;
      }
      const breath = v.breath(b) * (b.sleep+(1-b.sleep)*v.unison);
      const rad = R * b.size * (1 + b.pulse * 0.04 + breath * 0.05) * v.music.swell;
      const colour = i.colour;
      const aura = pale(mix(mindsetColor(i.mindset), c255(120, 140, 255), b.sleep * 0.7), colour);
      this.shells.add(P.x, P.y, P.z, rad, mix(brighten(hsv(i.physics.hue, 0.5 * colour, 0.6), b.light), [.03,.06,.15],b.shadow), 0.10 + 0.10 * b.light + .5*b.shadow);
      this.shellWires.add(P.x, P.y, P.z, rad, aura, (.05 + .12 * b.light)*(1-v.lookBack));
      const tint = brighten(mix(aura, hsv(i.physics.hue, .48 * colour, 1), .35), 1.28);
      this.atmosphere.glow(this.atmosphere.glass, P, rad * 3.1, tint, (.45 + .55 * b.light)*(1-.82*v.lookBack));
      drawDream(this, b, rad);
      if (b.sleep > 0.01) this.shellGlow.add(P.x, P.y, P.z, rad * 1.2, c255(110, 130, 255), (0.09 + 0.08 * (v.breath(b) + 1) / 2) * b.sleep);
      if (b.selection>0) this.ring(ln, P, rad * 1.45, WHITE, smooth(b.selection));
      if (i.isThis) this.ring(ln, P, rad * 1.3, c255(120, 200, 255), 200 / 255, null, 0, 90 + t * 20);
      if (i.rare) {
        // Two thin rings around a rare reality, turning slowly against each other.
        const gold = (.3 + .1 * Math.sin(t * .9 + b.phase)) * b.size * (1 - .8 * v.lookBack);
        this.ring(ln, P, rad * 1.2, RARE_GOLD, gold, RARE_AXIS_A, 74 + t * 9, 0);
        this.ring(ln, P, rad * 1.2, RARE_GOLD, gold, RARE_AXIS_B, 62 - t * 7, 0);
      }
    }

    this.solid.end(); this.glowSpheres.end(); this.shells.end(); this.shellWires.end(); this.shellGlow.end();
    dots.end(); ad.end(); ln.end(); al.end(); this.stars.end();
    // Far shells first (three sorts transparent objects by distance on its own).
    this.renderer.render(this.scene, cam);
  }

  /** The color of a particle: warmer in the evening of life, gray on the street, shifting colors in addiction. */
  particleColor(b, k) {
    const i = b.reality;
    let hue = i.physics.hue;
    if (i.setting === 'Addiction') hue = (hue + 40 * Math.sin(this.view.viewTime * 2 + k * 0.4) + 360) % 360;
    let c = hsv(hue, 0.7 * i.colour, 1);
    if (i.hasPhases && i.phase === 4) c = mix(c, c255(255, 215, 160), 0.35 * i.colour);
    if (i.setting === 'Street') c = mix(c, c255(150, 150, 160), 0.5);
    return brighten(c, 0.25 + 0.75 * b.light);
  }

  /** What is going on inside: seed of light, surroundings, circling thought, knot, flashes, and the waves of the Mind. */
  drawDetails() {
    const v = this.view, t = v.viewTime, ln = this.lines, Y = new THREE.Vector3(0, 1, 0);
    for (const b of v.bubbles.values()) {
      if (b.returning || b.size <= 0.01) continue;
      const i = b.reality, P = b.position, s = b.size, R2 = R * s, L = b.light;
      // The seed of light: everything this reality has understood so far. At the end it becomes its result.
      // Only a faint warm haze in the middle, no bright dot (it drew the eye away from the particles).
      const seed = s * Math.min(0.3, 0.05 + 0.018 * Math.sqrt(i.insight)) * (1 + 0.06 * Math.sin(t * 2 + b.phase));
      this.additiveDots.add(P.x, P.y, P.z, seed * 7, 1, 225 / 255, 180 / 255, 0.1 * L * (1 - 0.6 * b.sleep));
      switch (i.setting) {
        case 'Prison': {
          // Bars all around, and two rings holding them.
          const bar = c255(160, 160, 178), a = (85 / 255) * (0.4 + 0.6 * L);
          for (let k = 0; k < 10; k++) {
            const an = (k * Math.PI * 2) / 10, x = Math.cos(an) * R2 * 0.75, z = Math.sin(an) * R2 * 0.75;
            ln.add(P.x + x, P.y - R2 * 0.66, P.z + z, P.x + x, P.y + R2 * 0.66, P.z + z, bar[0], bar[1], bar[2], a);
          }
          this.ring(ln, new THREE.Vector3(P.x, P.y + R2 * 0.66, P.z), R2 * 0.75, bar, a);
          this.ring(ln, new THREE.Vector3(P.x, P.y - R2 * 0.66, P.z), R2 * 0.75, bar, a);
          break;
        }
        case 'Street': {
          // Rain falling through the bubble.
          for (let k = 0; k < 9; k++) {
            const an = thash(k, 31) * Math.PI * 2, d = Math.sqrt(thash(k, 32)) * 0.5 * R2;
            const fall = (t * (0.9 + 0.4 * thash(k, 33)) + thash(k, 34)) % 1, top = Math.sqrt(Math.max(0, R2 * R2 * 0.8 - d * d));
            const x = P.x + Math.cos(an) * d, y = P.y + top - fall * 2 * top, z = P.z + Math.sin(an) * d;
            ln.add(x, y, z, x + 0.03, y + 0.22 * s, z, 150 / 255, 175 / 255, 210 / 255, (70 / 255) * L);
          }
          break;
        }
        case 'Power': {
          // A small golden crown above the bubble.
          const crown = new THREE.Vector3(P.x, P.y + R2 * 1.15, P.z);
          this.ring(ln, crown, R2 * 0.42, c255(255, 215, 120), (105 / 255) * L);
          for (let k = 0; k < 5; k++) {
            const an = t * 0.6 + (k * Math.PI * 2) / 5, x = crown.x + Math.cos(an) * R2 * 0.42, z = crown.z + Math.sin(an) * R2 * 0.42;
            ln.add(x, crown.y, z, x, crown.y + R2 * 0.16, z, 1, 225 / 255, 140 / 255, (120 / 255) * L);
            this.dots.add(x, crown.y + R2 * 0.17, z, 0.07 * s, 1, 235 / 255, 170 / 255, 190 / 255);
          }
          break;
        }
        case 'Criminal': {
          // A light at the edge that circles and flashes red and blue.
          const ca = t * 1.3 + b.phase, red = Math.floor(t * 2.5) % 2 === 0;
          const x = P.x + Math.cos(ca) * R2 * 1.02, y = P.y + 0.35 * R2 * 1.02, z = P.z + Math.sin(ca) * R2 * 1.02;
          this.glowSpheres.add(x, y, z, 0.22 * s, red ? c255(255, 60, 70) : c255(70, 120, 255), (60 / 255) * L);
          const c = red ? c255(255, 140, 140) : c255(150, 180, 255);
          this.dots.add(x, y, z, 0.1 * s, c[0], c[1], c[2], 170 / 255);
          break;
        }
        case 'Seclusion':
          // A quiet, pale veil inside.
          this.glowSpheres.add(P.x, P.y, P.z, R2 * (0.55 + 0.03 * Math.sin(t * 0.7 + b.phase)), c255(220, 225, 255), (16 / 255) * L);
          this.ring(ln, P, R2 * 0.6, c255(220, 225, 255), (42 / 255) * L, Y, t * 6, 0);
          break;
        case 'Alien': {
          // Rings that turn around axes no one here knows.
          const violet = c255(200, 150, 255);
          this.ring(ln, P, R2 * 1.12, violet, (95 / 255) * L, new THREE.Vector3(1, 0.3, 0), t * 37 + b.phase * 50, 0);
          this.ring(ln, P, R2 * 1.18, violet, 0.4 * L, new THREE.Vector3(0.2, 1, 0.5), -t * 29 + b.phase * 30, 0);
          break;
        }
        case 'Addiction': {
          // A faint spiral turning inside.
          let ox = P.x, oy = P.y, oz = P.z;
          for (let k = 1; k <= 30; k++) {
            const u = k / 30, an = u * 9 - t * 2.4;
            const x = P.x + Math.cos(an) * u * R2 * 0.7, y = P.y + (u - 0.5) * R2 * 0.3, z = P.z + Math.sin(an) * u * R2 * 0.7;
            const c = hsv((i.physics.hue + u * 120) % 360, 0.6, 1);
            ln.add(ox, oy, oz, x, y, z, c[0], c[1], c[2], 0.22 * L);
            ox = x; oy = y; oz = z;
          }
          break;
        }
        default: break;
      }
      // A knot where the particles get stuck.
      if (i.fixation > 0.35) this.additiveDots.add(P.x + b.knot.x * s, P.y + b.knot.y * s, P.z + b.knot.z * s, 0.9 * s, 120 / 255, 110 / 255, 1, (0.45 * (i.fixation - 0.35)) / 0.65);
      if (b.thoughtFlash > 0) this.glowSpheres.add(P.x, P.y, P.z, R2 * (1.05 + 0.5 * (1 - b.thoughtFlash)), c255(130, 220, 240), (60 / 255) * b.thoughtFlash);
      if (b.phaseFlash > 0) this.glowSpheres.add(P.x, P.y, P.z, R2 * (1.05 + 0.7 * smooth(1 - b.phaseFlash)), pathColor(i.course.kind).map((x) => x / 255), 0.22 * b.phaseFlash * b.phaseFlash);
    }
    // Waves from the Mind when a result has arrived.
    const o = v.wobble[0];
    for (const {age:w,hue} of v.details.mindWaves) {
      const fade=(1-w)**2, radius=2*(1.1+3*smooth(w)), tint=hsv(hue,.4,1);
      this.atmosphere.glow(this.atmosphere.glass,o,radius*3.1,tint,.34*fade);
      this.glowSpheres.add(o.x,o.y,o.z,radius,mix(tint,c255(255,225,190),.5),.085*fade);
    }
  }

  /** Where a light point of the feedback stream is at time t (written into out, no new vectors per frame). */
  flowPlace(f, t, out) {
    const a = f.sender.position;
    if (a.lengthSq() < 0.01) return out.copy(a);
    const { direction, target, cross1, cross2 } = FLOW;
    direction.copy(a).negate().normalize();
    target.copy(direction).multiplyScalar(-2.3);
    cross1.crossVectors(direction, Y_AXIS); cross1.x += 0.001; cross1.normalize();
    cross2.crossVectors(direction, cross1);
    const u = clamp(t, 0, 1), w = Math.sin(u * Math.PI) * 0.35, phi = f.rotation + u * 9;
    return out.copy(a).addScaledVector(direction, R * f.sender.size * 0.9).lerp(target, u)
      .addScaledVector(cross1, Math.cos(phi) * w).addScaledVector(cross2, Math.sin(phi) * w);
  }

  drawMindRays(center, radius, strength) {
    const mesh = this.rays, { position, color } = mesh.geometry.attributes;
    mesh.position.copy(center); mesh.quaternion.copy(this.camera.quaternion);
    let at = 0;
    traceMindRays({ x: 0, y: 0 }, radius, this.view.mindPulse, this.view.viewTime, (a, b, width, light) => {
      const dx = b.x - a.x, dy = b.y - a.y, half = .5 * width / Math.hypot(dx, dy);
      const x = dy * half, y = dx * half, intensity = strength * light;
      position.setXYZ(at, a.x - x, -a.y - y, 0);
      position.setXYZ(at + 1, b.x - x, -b.y - y, 0);
      position.setXYZ(at + 2, b.x + x, -b.y + y, 0);
      position.setXYZ(at + 3, a.x - x, -a.y - y, 0);
      position.setXYZ(at + 4, b.x + x, -b.y + y, 0);
      position.setXYZ(at + 5, a.x + x, -a.y + y, 0);
      for (let k = 0; k < 6; k++) color.setXYZ(at++, intensity, .88 * intensity, .745 * intensity);
    });
    position.needsUpdate = color.needsUpdate = true;
  }

  drawMind() {
    const v = this.view, s = v.mindScale;
    const strength = smooth(clamp((s - .65) / .35, 0, 1))*(1-.88*v.lookBack);
    this.rays.visible = strength > 0;
    if (s <= 0.001) return;
    const t = v.viewTime, radius = v.mainRadius, o = v.wobble[0];
    this.solid.add(o.x, o.y, o.z, radius, c255(255, 243, 220), 1);
    this.atmosphere.glow(this.atmosphere.corona, o, radius * 8, WHITE, 1-.75*v.lookBack, t * Math.PI / 90);
    if (this.rays.visible) this.drawMindRays(o, radius, strength);
    const rings = clamp((v.introTime - v.AWAKEN_AT + 1.5) / 1.5, 0, 1);
    for (let k = 0; k < 3 && rings > 0; k++)
      this.ring(this.additiveLines, o, (3.2 + k * 0.5) * s, c255(255, 238, 210), (110 / 255) * rings*(1-v.lookBack), new THREE.Vector3(k === 1 ? 1 : 0, 1, k === 2 ? 1 : 0), t * (8 + k * 5));
    if (strength > 0) this.drawMindAura(o, s, strength);
    if (v.ballFlash[0] > 0 || v.ballSelection[0]>0) this.ring(this.lines, o, 4.8 + v.ballFlash[0], WHITE, Math.max(80/255*smooth(v.ballSelection[0]),v.ballFlash[0]));
  }

  /** A breathing halo and an occasional soft wave of light. */
  drawMindAura(o, s, strength) {
    const t = this.view.viewTime, g = this.glowSpheres;
    const breath = 0.5 + 0.5 * Math.sin(t * 0.55);
    this.atmosphere.glow(this.atmosphere.corona, o, s * (17 + breath), c255(255, 242, 222), .22 * strength, (37 - t * 1.4) * Math.PI / 180);
    const wave = (t % 7) / 2.8;
    if (wave < 1) g.add(o.x, o.y, o.z, 2 * s * (1.05 + 1.6 * smooth(wave)), c255(255, 242, 220), (22 * strength * (1 - wave) ** 2) / 255);
  }

  drawLightBalls() {
    const v = this.view, t = v.viewTime;
    for (let i = 1; i < v.ballPlace.length; i++) {
      const arrived = v.ballArrival[i];
      if (v.ballArrivalAt[i] > v.introTime) continue;
      const pos = v.ballPos(i), hue = v.community.balls[i].hue, color = hsv(hue, .54, 1);
      const flash = v.ballFlash[i], size = 0.35 + 0.65 * smooth(arrived), seen = clamp((v.introTime - v.ballArrivalAt[i]) / 1.5, 0, 1);
      if (arrived < 1) this.drawArrivalTrail(i, color, seen);
      const phase = t * .68 + i * 2.4, spin = phase * Math.PI / 180;
      const radius = (1.5 + flash * .4) * size * (1 + .035 * Math.sin(phase)) * (1 + v.music.kick * (.03 + .03 * v.music.dance));
      const light = mix(color, WHITE, .78), sky = this.atmosphere;
      this.solid.add(pos.x, pos.y, pos.z, radius * .32, light, seen);
      sky.glow(sky.pearl, pos, radius * 6.4, color, seen, spin * 14);
      sky.glow(sky.corona, pos, radius * 2.6, light, .64 * seen, -spin * 9);
      sky.glow(sky.glass, pos, radius * 3.1, light, .42 * seen, -spin * 17);
      if (flash > 0) sky.glow(sky.glass, pos, radius * 3.1 * (2.1 - flash), color, flash * .7);
      // After the arrival its realities grow out of the mind one by one: each rises softly onto its orbit.
      const system = v.ballMoons[i], moons = arrived >= 1 ? system.moons : [], way = Math.sign(system.speed);
      for (let m = 0; m < moons.length; m++) {
        const moon = moons[m], grow = smooth(moon.grow);
        if (grow <= 0) continue;
        const c = moon.color, l = moon.light;
        const angle = moon.angle - 1.2 * way * (1 - grow), d = moon.radius * (.3 + .7 * grow);
        let { x, y, z } = moonAt(pos, moon, angle, d, MOON);
        this.dots.add(x, y, z, .22 * moon.size * (.4 + .6 * grow), l[0], l[1], l[2], .95 * grow);
        this.additiveDots.add(x, y, z, 1.12 * moon.size * (.6 + .4 * grow), c[0], c[1], c[2], .7 * grow);
        for (let k = 1; k <= 7; k++) {
          const n = moonAt(pos, moon, angle - way * k * .044, d, MOON);
          this.additiveLines.add(x, y, z, n.x, n.y, n.z, c[0], c[1], c[2], .38 * (1 - k / 8) * grow);
          x = n.x; y = n.y; z = n.z;
        }
      }
      if (v.ballSelection[i]>0) this.ring(this.lines, pos, 3.6, WHITE, smooth(v.ballSelection[i]));
    }
    // Interaction in flight: a light thread with a bright head. Missed attempts fade out behind the target.
    for (const f of v.flights) {
      const a = v.ballPos(f.sender), z = v.ballPos(f.target).add(f.deflection);
      const orbit = (u) => { const p = a.clone().lerp(z, u); p.y += Math.sin(u * Math.PI) * 4; return p; };
      const head = smooth(clamp(f.t, 0, 1)), ending = f.interaction.hit ? 1 : 1 - Math.max(0, f.t - 0.7) / 0.3;
      const color = hsv(f.interaction.sender.hue, .55, 1);
      let old = orbit(Math.max(0, head - 0.25));
      for (let s = 1; s <= 12; s++) {
        const u = Math.max(0, head - 0.25) + ((head - Math.max(0, head - 0.25)) * s) / 12, fresh = orbit(u);
        this.additiveLines.add(old.x, old.y, old.z, fresh.x, fresh.y, fresh.z, ...color, ending * s / 12);
        this.additiveDots.add(fresh.x, fresh.y, fresh.z, .3 + 1.15 * s / 12, ...color, ending * s / 22);
        old = fresh;
      }
      const h = orbit(head);
      this.glowSpheres.add(h.x, h.y, h.z, .23, WHITE, ending);
      this.atmosphere.glow(this.atmosphere.pearl, h, 3.7, color, ending);
      this.atmosphere.glow(this.atmosphere.corona, h, 2.1, WHITE, .7 * ending);
    }
  }

  drawArrivalTrail(i, color, seen) {
    const v = this.view, pos = v.ballPos(i);
    if (pos.lengthSq() < 1) return;
    const back = pos.clone().normalize(), length = 30 * (1 - v.ballArrival[i]);
    for (let k = 1; k <= 16; k++) {
      const u = k / 16, p = pos.clone().addScaledVector(back, length * u);
      this.additiveDots.add(p.x, p.y, p.z, (0.9 * (1 - u) + 0.1) * 2, color[0], color[1], color[2], 0.25 * (1 - u) * seen);
    }
  }

  drawSupernova() {
    const v = this.view, c = v.introTime - v.IGNITE_AT;
    if (v.introTime < v.GLIMMER_AT || c > 14) return;
    const ad = this.additiveDots, g = this.glowSpheres;
    const bloom = smooth(clamp((c + 1.8) / 2.15, 0, 1)) * (1 - smooth(clamp((c - .35) / 2, 0, 1)));
    if (bloom > 0) this.atmosphere.glow(this.atmosphere.corona, new THREE.Vector3(), 6 + 20 * bloom, c255(175, 203, 255), bloom * .76);
    if (c < 0) return;
    const rise = smooth(clamp(c / .42, 0, 1));
    const u = clamp(c / 3.5, 0, 1), radius = 1 + 21 * (1 - (1 - u) ** 3), fade = (1 - u) ** 2 * rise;
    if (u < 1) {
      for (let k = 1; k <= 5; k++) g.add(0, 0, 0, radius * 0.1 * k, c255(255, 235 - k * 12, 210 - k * 10), (36 * fade) / 255);
      for (const p of v.shellPoints) ad.add(p.x * radius, p.y * radius, p.z * radius, (0.12 + 0.2 * u) * 2, 150 / 255, 200 / 255, 1, (200 / 255) * fade);
      this.ring(this.additiveLines, new THREE.Vector3(), radius, c255(140, 230, 255), (220 / 255) * fade);
      this.ring(this.additiveLines, new THREE.Vector3(), radius * 0.92, c255(255, 200, 140), (160 / 255) * fade, new THREE.Vector3(1, 0, 1), 70, 0);
    }
    for (const d of v.novaDust) {
      const a = d.life / d.maxLife * rise;
      ad.add(d.pos.x, d.pos.y, d.pos.z, d.size * 2, d.color[0], d.color[1], d.color[2], a);
      ad.add(d.pos.x, d.pos.y, d.pos.z, d.size * 6, d.color[0], d.color[1], d.color[2], 0.12 * a);
    }
    // Split the low intensity between tint and alpha for finer 8-bit fades.
    // Smaller clouds dissipate first so their last visible steps don't coincide.
    const density = .2 * smooth(clamp(c / 1.5, 0, 1));
    for (const cl of v.nebula) {
      const remaining = 14 - c - .35 * (7 - cl.size);
      const opacity = density * smooth(clamp(remaining / 8, 0, 1));
      if (opacity > 0) this.atmosphere.glow(this.atmosphere.mist, cl.pos, 2 * cl.size, hsv(cl.hue, .6, .2), opacity);
    }
  }
}
