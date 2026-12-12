// The 3D view (Three.js): stars, the mind, the minds in the distance, realities, supernova, flows and sparks.
// A port of View.Draw() of the desktop version. Everything is redrawn each frame from the state in main.js.
import { THREE, Dots, Segs, wireSphereGeometry, hsv, smooth, clamp } from './gfx.js';
import { lang } from './lang.js';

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
}

const brighten = ([r, g, b], f) => [Math.min(1, r * f), Math.min(1, g * f), Math.min(1, b * f)];
const mix = (a, b, t) => [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t];
const c255 = (r, g, b) => [r / 255, g / 255, b / 255];
const WHITE = [1, 1, 1];

function mindsetColor(m) {
  const neutral = [150, 150, 175], target = m >= 0 ? [255, 205, 70] : [220, 50, 60], k = Math.abs(m);
  return c255(neutral[0] + (target[0] - neutral[0]) * k, neutral[1] + (target[1] - neutral[1]) * k, neutral[2] + (target[2] - neutral[2]) * k);
}

export class Scene {
  constructor(view) {
    this.view = view;
    this.canvas = document.getElementById('gl');
    this.renderer = new THREE.WebGLRenderer({ canvas: this.canvas, antialias: true, alpha: false, powerPreference: 'high-performance' });
    this.renderer.setClearColor(new THREE.Color(4 / 255, 5 / 255, 14 / 255), 1);
    this.scene = new THREE.Scene();
    this.camera = new THREE.PerspectiveCamera(45, 1, 0.1, 600);

    // Stars: 700 fixed points far away.
    this.stars = new Dots(700);
    this.starData = [];
    for (let k = 0; k < 700; k++) {
      const d = new THREE.Vector3(Math.random() * 2 - 1, Math.random() * 2 - 1, Math.random() * 2 - 1).normalize().multiplyScalar(90 + Math.random() * 70);
      this.starData.push({ d, size: (0.05 + Math.random() * 0.2) * 2 });
    }
    this.solid = new SpherePool(this.scene, { depthWrite: true });            // opaque spheres
    this.dots = new Dots(6000);                                                   // small round things with depth
    this.additiveDots = new Dots(3000, { additive: true, soft: true });
    this.lines = new Segs(6000);
    this.additiveLines = new Segs(1500, { additive: true });
    this.glowSpheres = new SpherePool(this.scene, { additive: true });
    this.shells = new SpherePool(this.scene);                                     // transparent shells
    this.shellWires = new SpherePool(this.scene, { wire: true });
    this.shellGlow = new SpherePool(this.scene, { additive: true });
    for (const o of [this.stars.points, this.dots.points, this.additiveDots.points, this.lines.lines, this.additiveLines.lines]) this.scene.add(o);
    this.stars.points.renderOrder = -10;
    this.dots.points.renderOrder = 5; this.lines.lines.renderOrder = 4;
    this.additiveDots.points.renderOrder = 8; this.additiveLines.lines.renderOrder = 8;
    this.shells.parent = this.scene;
    this.resize();
  }

  resize() {
    const dpr = Math.min(window.devicePixelRatio || 1, 2);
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
    const q = new THREE.Quaternion().setFromAxisAngle(new THREE.Vector3(1, 0, 0), (tiltDeg * Math.PI) / 180);
    if (axis) q.premultiply(new THREE.Quaternion().setFromAxisAngle(axis.clone().normalize(), (angle * Math.PI) / 180));
    const N = 64, p = new THREE.Vector3(), o = new THREE.Vector3();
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

    const starLight = clamp(v.introTime / 1.2, 0, 1);
    for (const s of this.starData) this.stars.add(s.d.x, s.d.y, s.d.z, s.size, 180 / 255, 190 / 255, 230 / 255, (200 / 255) * starLight);
    this.drawLightBalls(); this.drawMind(); this.drawSupernova();

    const cv = cam.position;
    for (const b of v.bubbles.values()) {
      if (b.size <= 0.01) continue;
      const i = b.reality, P = b.position, hue = i.physics.hue;
      // Life thread: the mind computes this reality. Torn with a blue screen.
      if (!b.bluescreen) { const c = hsv(hue, 0.4, 0.9); ln.add(0, 0, 0, P.x, P.y, P.z, c[0], c[1], c[2], 0.18 + b.light * 0.15); }
      const tf = brighten(hsv(hue, 0.7, 1), 0.25 + 0.75 * b.light);
      for (let k = 0; k < 36; k++)
        dots.add(P.x + b.particles[k * 3] * b.size, P.y + b.particles[k * 3 + 1] * b.size, P.z + b.particles[k * 3 + 2] * b.size, 0.12 * b.size, tf[0], tf[1], tf[2], 1);
    }
    for (const p of v.pulses) {
      if (p.target.returning) continue;
      const P = p.target.position;
      dots.add(P.x * p.t, P.y * p.t, P.z * p.t, 0.24, 220 / 255, 235 / 255, 1, 0.9);
    }
    // Feedback stream before falling asleep.
    for (const f of v.returnFlows) {
      if (f.sender.returning) continue;
      const pos = this.flowPlace(f, f.t), vis = Math.min(1, Math.min(f.t * 8, (1 - f.t) * 6)), c = hsv(f.hue, 0.5, 1);
      const old = this.flowPlace(f, f.t - 0.05);
      ln.add(old.x, old.y, old.z, pos.x, pos.y, pos.z, c[0], c[1], c[2], 0.25 * vis);
      dots.add(pos.x, pos.y, pos.z, 0.12, c[0], c[1], c[2], 0.65 * vis);
      ad.add(pos.x, pos.y, pos.z, 0.26, c[0], c[1], c[2], 0.5 * vis);
    }
    // Returning results: a flash where the bubble was, then the ball of light on its way to the mind.
    for (const b of v.bubbles.values()) {
      if (!b.returning || b.bluescreen) continue;
      const contracted = clamp(b.returnT / 0.4, 0, 1);
      const flash = contracted < 1 ? contracted * contracted : Math.max(0, 1 - (b.returnT - 0.4) * 4);
      const way = smooth(clamp((b.returnT - 0.35) / 0.65, 0, 1));
      const pos = b.position.clone().multiplyScalar(1 - way);
      const sphere = 0.1 + 0.25 * Math.min(1, contracted * 1.3);
      this.solid.add(pos.x, pos.y, pos.z, sphere, WHITE, 1);
      if (way > 0) ln.add(b.position.x, b.position.y, b.position.z, pos.x, pos.y, pos.z, 1, 1, 1, (120 / 255) * (1 - way));
      this.glowSpheres.add(b.position.x, b.position.y, b.position.z, R * (0.4 + 0.9 * flash), c255(255, 235, 200), (90 / 255) * flash);
      this.glowSpheres.add(pos.x, pos.y, pos.z, sphere * 3, c255(255, 240, 210), 50 / 255);
    }
    // Quantum echoes: entangled wavy line between two realities ("possibly").
    for (const q of v.quantum) {
      const a = q.sender.position, z = q.target.position;
      const cross = new THREE.Vector3().subVectors(z, a).cross(new THREE.Vector3(0, 1, 0)).add(new THREE.Vector3(0.001, 0, 0)).normalize();
      let old = a.clone();
      for (let s = 1; s <= 40; s++) {
        const u = s / 40;
        const fresh = a.clone().lerp(z, u).addScaledVector(cross, Math.sin(u * 30 - t * 10) * 0.35 * Math.sin(u * Math.PI)); fresh.y += Math.sin(u * Math.PI) * 2.5;
        const bright = Math.max(0, 1 - Math.abs(u - q.t) * 4);
        al.add(old.x, old.y, old.z, fresh.x, fresh.y, fresh.z, 80 / 255, 240 / 255, 1, (40 + 215 * bright) / 255);
        old = fresh;
      }
    }
    for (const f of v.sparks) dots.add(f.pos.x, f.pos.y, f.pos.z, 0.14, f.color[0], f.color[1], f.color[2], clamp(f.life, 0, 1));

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
      const breath = v.breath(b) * b.sleep;
      const rad = R * b.size * (1 + b.pulse * 0.04 + breath * 0.05);
      const aura = mix(mindsetColor(i.mindset), c255(120, 140, 255), b.sleep * 0.7);
      this.shells.add(P.x, P.y, P.z, rad, brighten(hsv(i.physics.hue, 0.5, 0.6), b.light), 0.10 + 0.10 * b.light);
      this.shellWires.add(P.x, P.y, P.z, rad * 1.02, brighten(aura, 0.4 + 0.6 * b.light), 0.25 + 0.35 * b.light);
      this.shellGlow.add(P.x, P.y, P.z, rad * 1.25, aura, 0.05 + 0.08 * b.light * Math.abs(i.mindset));
      if (b.sleep > 0.01) this.shellGlow.add(P.x, P.y, P.z, rad * 1.2, c255(110, 130, 255), (0.09 + 0.08 * (v.breath(b) + 1) / 2) * b.sleep);
      if (b === v.selected) this.ring(ln, P, rad * 1.45, WHITE, 1);
      if (i.isThis) this.ring(ln, P, rad * 1.3, c255(120, 200, 255), 200 / 255, null, 0, 90 + t * 20);
    }

    this.solid.end(); this.glowSpheres.end(); this.shells.end(); this.shellWires.end(); this.shellGlow.end();
    dots.end(); ad.end(); ln.end(); al.end(); this.stars.end();
    // Far shells first (three sorts transparent objects by distance on its own).
    this.renderer.render(this.scene, cam);
  }

  flowPlace(f, t) {
    const a = f.sender.position;
    if (a.lengthSq() < 0.01) return a.clone();
    const direction = a.clone().negate().normalize();
    const start = a.clone().addScaledVector(direction, R * f.sender.size * 0.9);
    const target = direction.clone().multiplyScalar(-2.3);
    const cross1 = new THREE.Vector3().crossVectors(direction, new THREE.Vector3(0, 1, 0)).add(new THREE.Vector3(0.001, 0, 0)).normalize();
    const cross2 = new THREE.Vector3().crossVectors(direction, cross1);
    const u = clamp(t, 0, 1), w = Math.sin(u * Math.PI) * 0.35, phi = f.rotation + u * 9;
    return start.lerp(target, u).addScaledVector(cross1, Math.cos(phi) * w).addScaledVector(cross2, Math.sin(phi) * w);
  }

  drawMind() {
    const v = this.view, s = v.mindScale;
    if (s <= 0.001) return;
    const t = v.viewTime, p = (Math.sin(t * 1.3) * 0.08 + v.mindPulse * 0.35) * s, o = v.wobble[0];
    this.solid.add(o.x, o.y, o.z, 2 * s + p, c255(255, 245, 225), 1);
    for (let k = 1; k <= 4; k++) this.glowSpheres.add(o.x, o.y, o.z, (2 + k * 0.35) * s + p, c255(255, 190, 120), (14 - k * 3) / 255);
    const rings = clamp((v.introTime - v.AWAKEN_AT + 1.5) / 1.5, 0, 1);
    for (let k = 0; k < 3 && rings > 0; k++)
      this.ring(this.additiveLines, o, (3.2 + k * 0.5) * s, c255(255, 220, 170), (110 / 255) * rings, new THREE.Vector3(k === 1 ? 1 : 0, 1, k === 2 ? 1 : 0), t * (8 + k * 5));
    if (s > 0.9) this.drawMindAura(o, s);
    if (v.ballFlash[0] > 0 || v.selectedBall === 0) this.ring(this.lines, o, 4.8 + v.ballFlash[0], WHITE, (80 + 175 * v.ballFlash[0]) / 255);
  }

  /** A quiet life around the Mind: a halo that breathes, motes on tilted orbits, now and then a soft wave of light. */
  drawMindAura(o, s) {
    const t = this.view.viewTime, g = this.glowSpheres, ad = this.additiveDots;
    const breath = 0.5 + 0.5 * Math.sin(t * 0.55);
    g.add(o.x, o.y, o.z, 2 * s * (1.5 + 0.12 * breath), c255(255, 205, 150), (6 + 8 * breath) / 255);
    g.add(o.x, o.y, o.z, 2 * s * (1.15 + 0.05 * breath), c255(255, 230, 190), (10 + 10 * breath) / 255);
    const wave = (t % 7) / 2.8;
    if (wave < 1) g.add(o.x, o.y, o.z, 2 * s * (1.05 + 1.6 * smooth(wave)), c255(255, 225, 185), (22 * (1 - wave) ** 2) / 255);
    for (let k = 0; k < 18; k++) {
      const radius = 2.6 + 1.1 * hash(k, 60), speed = (0.18 + 0.25 * hash(k, 61)) * (k % 2 === 0 ? 1 : -1);
      const a = t * speed + hash(k, 62) * Math.PI * 2;
      const axis = new THREE.Vector3(hash(k, 63) - 0.5, 1, hash(k, 64) - 0.5).normalize();
      const tilt = new THREE.Quaternion().setFromUnitVectors(new THREE.Vector3(0, 1, 0), axis);
      const pos = new THREE.Vector3(Math.cos(a) * radius * s, 0, Math.sin(a) * radius * s).applyQuaternion(tilt).add(o);
      const tw = 0.35 + 0.65 * Math.max(0, Math.sin(t * (0.7 + hash(k, 65)) + k * 1.9));
      this.dots.add(pos.x, pos.y, pos.z, 0.09, 1, 240 / 255, 215 / 255, (200 / 255) * tw);
      ad.add(pos.x, pos.y, pos.z, 0.5, 1, 210 / 255, 160 / 255, (60 / 255) * tw);
    }
  }

  drawLightBalls() {
    const v = this.view, t = v.viewTime;
    for (let i = 1; i < v.ballPlace.length; i++) {
      const arrived = v.ballArrival[i];
      if (v.ballArrivalAt[i] > v.introTime) continue;
      const pos = v.ballPos(i), hue = v.community.balls[i].hue, color = hsv(hue, 0.25, 1);
      const flash = v.ballFlash[i], size = 0.35 + 0.65 * smooth(arrived), seen = clamp((v.introTime - v.ballArrivalAt[i]) / 1.5, 0, 1);
      if (arrived < 1) this.drawArrivalTrail(i, color, seen);
      this.solid.add(pos.x, pos.y, pos.z, (1.5 + flash * 0.4) * size, brighten(color, 1.1), seen);
      for (let k = 1; k <= 3; k++) this.glowSpheres.add(pos.x, pos.y, pos.z, (1.5 + k * 0.7 + flash) * size, color, ((0.10 + flash * 0.15) / k) * seen);
      for (let m = 0; m < v.ballMoons[i] && arrived >= 1; m++) {
        const a = t * (0.1 + m * 0.03) + m * 1.7, d = 3 + m * 0.6;
        this.dots.add(pos.x + Math.cos(a) * d, pos.y + Math.sin(a * 0.7 + m), pos.z + Math.sin(a) * d, 0.36, color[0], color[1], color[2], 0.6);
      }
      if (v.selectedBall === i) this.ring(this.lines, pos, 3.6, WHITE, 1);
    }
    // Interaction in flight: a light thread with a bright head. Missed attempts fade out behind the target.
    for (const f of v.flights) {
      const a = v.ballPos(f.sender), z = v.ballPos(f.target).add(f.deflection);
      const orbit = (u) => { const p = a.clone().lerp(z, u); p.y += Math.sin(u * Math.PI) * 4; return p; };
      const head = smooth(clamp(f.t, 0, 1)), ending = f.interaction.hit ? 1 : 1 - Math.max(0, f.t - 0.7) / 0.3;
      const color = hsv(f.interaction.sender.hue, 0.3, 1);
      let old = orbit(Math.max(0, head - 0.25));
      for (let s = 1; s <= 12; s++) {
        const u = Math.max(0, head - 0.25) + ((head - Math.max(0, head - 0.25)) * s) / 12, fresh = orbit(u);
        this.lines.add(old.x, old.y, old.z, fresh.x, fresh.y, fresh.z, color[0], color[1], color[2], (ending * s) / 12);
        this.dots.add(fresh.x, fresh.y, fresh.z, (0.08 + (0.22 * s) / 12) * 2, color[0], color[1], color[2], (ending * s) / 14);
        old = fresh;
      }
      const h = orbit(head);
      this.solid.add(h.x, h.y, h.z, 0.5, WHITE, ending);
      this.glowSpheres.add(h.x, h.y, h.z, 1.3, color, 0.25 * ending);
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
    if (c < 0) {
      // The trembling point of light before the blast, getting brighter.
      const u = (v.introTime - v.GLIMMER_AT) / (v.IGNITE_AT - v.GLIMMER_AT), flicker = 0.7 + 0.3 * Math.sin(v.introTime * 37) * Math.sin(v.introTime * 13);
      for (let k = 1; k <= 4; k++) g.add(0, 0, 0, (0.2 + k * 0.35) * (0.5 + u), c255(200, 220, 255), (40 * u * flicker / k) / 255);
      return;
    }
    const u = clamp(c / 3.5, 0, 1), radius = 1 + 32 * (1 - (1 - u) ** 3), fade = (1 - u) ** 2;
    if (u < 1) {
      for (let k = 1; k <= 5; k++) g.add(0, 0, 0, radius * 0.1 * k, c255(255, 235 - k * 12, 210 - k * 10), (36 * fade) / 255);
      for (const p of v.shellPoints) ad.add(p.x * radius, p.y * radius, p.z * radius, (0.12 + 0.2 * u) * 2, 150 / 255, 200 / 255, 1, (200 / 255) * fade);
      this.ring(this.additiveLines, new THREE.Vector3(), radius, c255(140, 230, 255), (220 / 255) * fade);
      this.ring(this.additiveLines, new THREE.Vector3(), radius * 0.92, c255(255, 200, 140), (160 / 255) * fade, new THREE.Vector3(1, 0, 1), 70, 0);
    }
    for (const d of v.novaDust) {
      const a = d.life / d.maxLife;
      ad.add(d.pos.x, d.pos.y, d.pos.z, d.size * 2, d.color[0], d.color[1], d.color[2], a);
      ad.add(d.pos.x, d.pos.y, d.pos.z, d.size * 6, d.color[0], d.color[1], d.color[2], 0.12 * a);
    }
    const n = clamp(c / 1.5, 0, 1) * clamp((14 - c) / 8, 0, 1);
    for (const cl of v.nebula) {
      const col = hsv(cl.hue, 0.6, 1);
      for (let k = 0; k < 4; k++) g.add(cl.pos.x, cl.pos.y, cl.pos.z, cl.size * (1 - k * 0.22), col, 0.01 * n);
    }
  }
}
