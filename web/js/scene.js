// The 3D view: the Mind in the middle, the realities as bubbles around it, the minds in the distance,
// and everything that flows between them. Reads the state of the View and draws it with Three.js.
import { THREE, Dots, Segs, glowSprite, setGlow, wireSphereGeometry, circleGeometry, hsv, clamp, smooth, lerp } from './gfx.js';
import { State } from './model.js';
import { mindsetColor } from './ui.js';

const R = 1.5, FOV = 45;
const V = (x, y, z) => new THREE.Vector3(x, y, z);
const bright = ([r, g, b], f) => [Math.min(1, r * f), Math.min(1, g * f), Math.min(1, b * f)];
const c255 = (r, g, b) => [r / 255, g / 255, b / 255];
const mix = (a, b, t) => a.map((x, i) => x + (b[i] - x) * t);
const BLUE = c255(0, 90, 200);
const SPHERE = new THREE.SphereGeometry(1, 28, 18), WIRE = wireSphereGeometry(8, 12, 24), CIRCLE = circleGeometry(96);

function ring(color = 0xffffff) {
  const m = new THREE.LineLoop(CIRCLE, new THREE.LineBasicMaterial({ color, transparent: true, depthWrite: false }));
  m.visible = false; return m;
}
function ball(color = 0xffffff) {
  const m = new THREE.Mesh(SPHERE, new THREE.MeshBasicMaterial({ color, transparent: true, depthWrite: true }));
  m.visible = false; return m;
}

export class Scene {
  constructor(view) {
    this.view = view;
    this.canvas = document.getElementById('gl');
    this.renderer = new THREE.WebGLRenderer({ canvas: this.canvas, antialias: true, alpha: false, powerPreference: 'high-performance' });
    this.renderer.outputColorSpace = THREE.LinearSRGBColorSpace;
    this.renderer.setClearColor(0x04050e, 1);
    this.scene = new THREE.Scene();
    this.camera = new THREE.PerspectiveCamera(FOV, 1, 0.1, 500);

    this.starDots = new Dots(800); this.solid = new Dots(4000); this.glow = new Dots(6000, { additive: true, soft: true }); this.lines = new Segs(9000);
    for (const o of [this.starDots.points, this.lines.lines, this.solid.points, this.glow.points]) this.scene.add(o);
    this.stars = Array.from({ length: 700 }, () => { const d = V(Math.random() * 2 - 1, Math.random() * 2 - 1, Math.random() * 2 - 1).normalize(); return { p: d.multiplyScalar(90 + Math.random() * 70), s: 0.05 + Math.random() * 0.2 }; });

    // The Mind
    this.core = ball(0xfff5e1); this.core.visible = false;
    this.mindHalo = glowSprite(); this.auraA = glowSprite(); this.auraB = glowSprite(); this.auraWave = glowSprite();
    this.mindRings = [0, 1, 2].map(() => ring(0xffdcaa));
    this.mindFlash = ring(0xffffff);
    this.scene.add(this.core, this.mindHalo, this.auraA, this.auraB, this.auraWave, this.mindFlash, ...this.mindRings);

    // The minds in the distance
    this.balls = this.view.community.balls.map((b, i) => {
      if (i === 0) return null;
      const o = { core: ball(), glows: [glowSprite(), glowSprite(), glowSprite()], ring: ring() };
      this.scene.add(o.core, ...o.glows, o.ring); return o;
    });

    // The supernova
    this.fire = Array.from({ length: 5 }, () => glowSprite()); this.nebulaSprites = Array.from({ length: 20 }, () => glowSprite());
    this.shellRings = [ring(0x8ce6ff), ring(0xffc88c)];
    this.shellRings[1].rotation.set(0, 0, 0);
    this.scene.add(...this.fire, ...this.nebulaSprites, ...this.shellRings);

    this.bubbleObjs = new Map();
    this.resize();
  }

  resize() {
    const w = innerWidth, h = innerHeight, pr = Math.min(devicePixelRatio || 1, 2);
    this.renderer.setPixelRatio(pr); this.renderer.setSize(w, h, false);
    this.camera.aspect = w / h; this.camera.updateProjectionMatrix();
    this.scale = (h * pr) / (2 * Math.tan((FOV * Math.PI) / 360));
    for (const d of [this.starDots, this.solid, this.glow]) d.uniforms.scale.value = this.scale;
  }

  objFor(b) {
    let o = this.bubbleObjs.get(b);
    if (!o) {
      o = {
        shell: new THREE.Mesh(SPHERE, new THREE.MeshBasicMaterial({ transparent: true, depthWrite: false })),
        wire: new THREE.LineSegments(WIRE, new THREE.LineBasicMaterial({ transparent: true, depthWrite: false })),
        halo: glowSprite(), night: glowSprite(), sel: ring(0xffffff), you: ring(0x78c8ff), result: ball(0xffffff), flash: glowSprite(), resultGlow: glowSprite(),
      };
      this.scene.add(o.shell, o.wire, o.halo, o.night, o.sel, o.you, o.result, o.flash, o.resultGlow);
      this.bubbleObjs.set(b, o);
    }
    return o;
  }
  dropObj(b, o) { for (const k of Object.values(o)) { this.scene.remove(k); k.material?.dispose(); } this.bubbleObjs.delete(b); }

  draw() {
    const v = this.view, t = v.viewTime;
    this.starDots.begin(); this.solid.begin(); this.glow.begin(); this.lines.begin();
    const starLight = clamp(v.introTime / 1.2, 0, 1);
    for (const s of this.stars) this.starDots.add(s.p.x, s.p.y, s.p.z, s.s * 2.2, 180 / 255, 190 / 255, 230 / 255, (200 / 255) * starLight);

    this.drawLightBalls(); this.drawMind(); this.drawSupernova();
    this.drawBubbles();

    // Light pulses from the Mind to the realities.
    for (const p of v.pulses) if (!p.target.returning) { const q = p.target.position.clone().multiplyScalar(p.t); this.solid.add(q.x, q.y, q.z, 0.24, 220 / 255, 235 / 255, 1, 230 / 255); }
    // Feedback stream before falling asleep: light points in the color of the reality, with a short tail.
    for (const f of v.returnFlows) {
      if (f.sender.returning) continue;
      const pos = this.flowPlace(f, f.t), vis = Math.min(1, Math.min(f.t * 8, (1 - f.t) * 6)), col = hsv(f.hue, 0.35, 1), tail = this.flowPlace(f, f.t - 0.05);
      this.lines.add(tail.x, tail.y, tail.z, pos.x, pos.y, pos.z, ...col, 0.25 * vis);
      this.solid.add(pos.x, pos.y, pos.z, 0.12, ...col, 0.65 * vis);
      this.glow.add(pos.x, pos.y, pos.z, 0.5, ...col, 0.3 * vis);
    }
    // Quantum echoes: entangled wavy line between two realities ("possibly").
    for (const q of v.quantum) {
      const a = q.sender.position, z = q.target.position;
      const cross = new THREE.Vector3().subVectors(z, a).cross(V(0, 1, 0)).add(V(0.001, 0, 0)).normalize();
      let old = a.clone();
      for (let s = 1; s <= 40; s++) {
        const u = s / 40, sn = Math.sin(u * Math.PI);
        const p = a.clone().lerp(z, u).addScaledVector(cross, Math.sin(u * 30 - t * 10) * 0.35 * sn).add(V(0, sn * 2.5, 0));
        const br = Math.max(0, 1 - Math.abs(u - q.t) * 4);
        this.lines.add(old.x, old.y, old.z, p.x, p.y, p.z, 80 / 255, 240 / 255, 1, (40 + 215 * br) / 255);
        old = p;
      }
    }
    for (const f of v.sparks) this.solid.add(f.pos.x, f.pos.y, f.pos.z, 0.14, ...f.color, clamp(f.life, 0, 1));

    this.starDots.end(); this.solid.end(); this.glow.end(); this.lines.end();
    this.renderer.render(this.scene, this.camera);
  }

  /** Place of a light point in the feedback stream: from the bubble along the life thread to the mind, slightly winding. */
  flowPlace(f, t) {
    const a = f.sender.position;
    if (a.lengthSq() < 0.01) return a.clone();
    const dir = a.clone().negate().normalize(), start = a.clone().addScaledVector(dir, R * f.sender.size * 0.9), target = dir.clone().multiplyScalar(-2.3);
    const c1 = new THREE.Vector3().crossVectors(dir, V(0, 1, 0)).add(V(0.001, 0, 0)).normalize(), c2 = new THREE.Vector3().crossVectors(dir, c1);
    const u = clamp(t, 0, 1), w = Math.sin(u * Math.PI) * 0.35, phi = f.rotation + u * 9;
    return start.lerp(target, u).addScaledVector(c1, Math.cos(phi) * w).addScaledVector(c2, Math.sin(phi) * w);
  }

  drawMind() {
    const v = this.view, s = v.mindScale, t = v.viewTime;
    const show = s > 0.001;
    this.core.visible = show; this.mindHalo.visible = show;
    for (const o of [this.auraA, this.auraB, this.auraWave, this.mindFlash, ...this.mindRings]) o.visible = false;
    if (!show) return;
    const o = v.wobble[0], p = (Math.sin(t * 1.3) * 0.08 + v.mindPulse * 0.35) * s;
    const radius = 2 * s + p;
    this.core.position.copy(o); this.core.scale.setScalar(Math.max(0.001, radius)); this.core.material.color.setRGB(1, 245 / 255, 225 / 255);
    this.mindHalo.position.copy(o); setGlow(this.mindHalo, (2 + 1.4) * s + p + 0.8 * s, c255(255, 190, 120), 0.5);
    const rings = clamp((v.introTime - v.AWAKEN_AT + 1.5) / 1.5, 0, 1);
    this.mindRings.forEach((r, k) => {
      r.visible = rings > 0; r.position.copy(o); r.scale.setScalar((3.2 + k * 0.5) * s);
      r.setRotationFromAxisAngle(V(k === 1 ? 1 : 0, 1, k === 2 ? 1 : 0).normalize(), ((t * (8 + k * 5)) * Math.PI) / 180);
      r.material.opacity = (110 / 255) * rings;
    });
    if (s > 0.9) this.drawMindAura(o, s);
    if (v.ballFlash[0] > 0 || v.selectedBall === 0) {
      const f = v.ballFlash[0]; this.mindFlash.visible = true; this.mindFlash.position.copy(o); this.mindFlash.scale.setScalar(4.8 + f);
      this.mindFlash.material.opacity = (80 + 175 * f) / 255;
    }
  }

  /** A quiet life around the Mind: a halo that breathes slowly, motes of light circling and twinkling, and now and then a soft wave. */
  drawMindAura(o, s) {
    const t = this.view.viewTime, br = 0.5 + 0.5 * Math.sin(t * 0.55);
    for (const g of [this.auraA, this.auraB, this.auraWave]) g.position.copy(o);
    setGlow(this.auraA, 2 * s * (1.5 + 0.12 * br) * 1.4, c255(255, 205, 150), (6 + 8 * br) / 255 * 7);
    setGlow(this.auraB, 2 * s * (1.15 + 0.05 * br) * 1.3, c255(255, 230, 190), (10 + 10 * br) / 255 * 5);
    // A soft wave about every seven seconds.
    const wave = (t % 7) / 2.8;
    setGlow(this.auraWave, 2 * s * (1.05 + 1.6 * smooth(Math.min(1, wave))) * 1.25, c255(255, 225, 185), wave < 1 ? (22 * (1 - wave) ** 2) / 255 * 6 : 0);
    const H = (a, b) => { let h = (Math.imul(a, 73856093) ^ Math.imul(b, 19349663)) >>> 0; h ^= h >>> 13; h = Math.imul(h, 0x5bd1e995) >>> 0; h ^= h >>> 15; return (h & 0xffff) / 65535; };
    for (let k = 0; k < 18; k++) {
      const radius = 2.6 + 1.1 * H(k, 60), speed = (0.18 + 0.25 * H(k, 61)) * (k % 2 === 0 ? 1 : -1), a = t * speed + H(k, 62) * Math.PI * 2;
      const axis = V(H(k, 63) - 0.5, 1, H(k, 64) - 0.5).normalize();
      const flat = V(Math.cos(a), 0, Math.sin(a)).multiplyScalar(radius * s);
      const q = new THREE.Quaternion().setFromUnitVectors(V(0, 1, 0), axis);
      const p = flat.applyQuaternion(q).add(o);
      const tw = 0.35 + 0.65 * Math.max(0, Math.sin(t * (0.7 + H(k, 65)) + k * 1.9));
      this.glow.add(p.x, p.y, p.z, 0.1, 1, 240 / 255, 215 / 255, (200 / 255) * tw);
      this.glow.add(p.x, p.y, p.z, 0.5, 1, 210 / 255, 160 / 255, (30 / 255) * tw * 3);
    }
  }

  /** The other minds as bright light balls, each with its own small realities. */
  drawLightBalls() {
    const v = this.view, t = v.viewTime, balls = v.community.balls;
    for (let i = 1; i < balls.length; i++) {
      const o = this.balls[i];
      const hidden = v.ballArrivalAt[i] > v.introTime;
      o.core.visible = !hidden; o.glows.forEach((g) => { g.visible = !hidden; }); o.ring.visible = false;
      if (hidden) continue;
      // Not yet there: the mind is still on its way from the distance.
      const arrived = v.ballArrival[i], pos = v.ballPos(i), color = hsv(balls[i].hue, 0.25, 1);
      const flash = v.ballFlash[i], size = 0.35 + 0.65 * smooth(arrived), seen = clamp((v.introTime - v.ballArrivalAt[i]) / 1.5, 0, 1);
      if (arrived < 1 && pos.lengthSq() > 1) {
        const back = pos.clone().normalize(), length = 30 * (1 - arrived);
        for (let k = 1; k <= 16; k++) { const u = k / 16, p = pos.clone().addScaledVector(back, length * u); this.glow.add(p.x, p.y, p.z, 2.2 * (0.9 * (1 - u) + 0.1) * 2, ...color, 0.5 * (1 - u) * seen); }
      }
      o.core.position.copy(pos); o.core.scale.setScalar((1.5 + flash * 0.4) * size);
      o.core.material.color.setRGB(...bright(color, 1.1)); o.core.material.opacity = seen;
      o.glows.forEach((g, k) => { g.position.copy(pos); setGlow(g, (1.5 + (k + 1) * 0.7 + flash) * size * 1.15, color, ((0.1 + flash * 0.15) / (k + 1)) * seen * 3.2); });
      for (let m = 0; m < v.ballMoons[i] && arrived >= 1; m++) {
        const a = t * (0.1 + m * 0.03) + m * 1.7, rr = 3 + m * 0.6;
        this.solid.add(pos.x + Math.cos(a) * rr, pos.y + Math.sin(a * 0.7 + m), pos.z + Math.sin(a) * rr, 0.36, ...color, 0.6);
      }
      if (v.selectedBall === i) { o.ring.visible = true; o.ring.position.copy(pos); o.ring.scale.setScalar(3.6); o.ring.material.opacity = 1; }
    }
    // Interaction in flight: a light thread with a bright head. Missed attempts fade out behind the target.
    for (const f of v.flights) {
      const a = v.ballPos(f.sender), z = v.ballPos(f.target).add(f.deflection);
      const orbit = (u) => a.clone().lerp(z, u).add(V(0, Math.sin(u * Math.PI) * 4, 0));
      const head = smooth(clamp(f.t, 0, 1)), ending = f.interaction.hit ? 1 : 1 - Math.max(0, f.t - 0.7) / 0.3;
      const color = hsv(f.interaction.sender.hue, 0.3, 1), from = Math.max(0, head - 0.25);
      let old = orbit(from);
      for (let s = 1; s <= 12; s++) {
        const u = from + ((head - from) * s) / 12, p = orbit(u);
        this.lines.add(old.x, old.y, old.z, p.x, p.y, p.z, ...color, (ending * s) / 12);
        this.solid.add(p.x, p.y, p.z, 2 * (0.08 + (0.22 * s) / 12), ...color, (ending * s) / 14);
        old = p;
      }
      const hp = orbit(head);
      this.solid.add(hp.x, hp.y, hp.z, 1.0, 1, 1, 1, ending);
      this.glow.add(hp.x, hp.y, hp.z, 3.2, ...color, 0.6 * ending);
    }
  }

  drawSupernova() {
    const v = this.view, t = v.introTime, c = t - v.IGNITE_AT, G = v.GLIMMER_AT, I = v.IGNITE_AT;
    const off = t < G || c > 14;
    this.fire.forEach((f) => { f.visible = false; }); this.shellRings.forEach((r) => { r.visible = false; });
    this.nebulaSprites.forEach((n, k) => { n.visible = false; });
    if (off) return;
    if (c < 0) {
      // The trembling point of light before the blast, getting brighter.
      const u = (t - G) / (I - G), flicker = 0.7 + 0.3 * Math.sin(t * 37) * Math.sin(t * 13);
      for (let k = 1; k <= 4; k++) { const f = this.fire[k - 1]; f.position.set(0, 0, 0); setGlow(f, (0.2 + k * 0.35) * (0.5 + u) * 1.3, c255(200, 220, 255), (40 * u * flicker) / k / 255 * 3); }
      return;
    }
    // Fireball and shell of light.
    const u = clamp(c / 3.5, 0, 1), radius = 1 + 32 * (1 - (1 - u) ** 3), fade = (1 - u) ** 2;
    if (u < 1) {
      this.fire.forEach((f, k) => { f.position.set(0, 0, 0); setGlow(f, radius * 0.1 * (k + 1) * 1.4, c255(255, 235 - (k + 1) * 12, 210 - (k + 1) * 10), (36 * fade) / 255 * 3); });
      for (const p of v.shellPoints) this.glow.add(p.x * radius, p.y * radius, p.z * radius, 2 * (0.12 + 0.2 * u), 150 / 255, 200 / 255, 1, (200 / 255) * fade);
      const [r1, r2] = this.shellRings;
      r1.visible = r2.visible = true; r1.scale.setScalar(radius); r2.scale.setScalar(radius * 0.92);
      r2.setRotationFromAxisAngle(V(1, 0, 1).normalize(), (70 * Math.PI) / 180);
      r1.material.opacity = (220 / 255) * fade; r2.material.opacity = (160 / 255) * fade;
    }
    // Glowing dust, each grain fading on its own.
    for (const d of v.novaDust) {
      const a = d.life / d.maxLife;
      this.glow.add(d.pos.x, d.pos.y, d.pos.z, d.size, ...d.color, a);
      this.glow.add(d.pos.x, d.pos.y, d.pos.z, d.size * 4, ...d.color, 0.15 * a);
    }
    // The nebula that remains slowly fades away.
    const n = clamp(c / 1.5, 0, 1) * clamp((14 - c) / 8, 0, 1);
    v.nebula.forEach((b, k) => { const s = this.nebulaSprites[k]; s.position.copy(b.pos); setGlow(s, b.size * 1.5, hsv(b.hue, 0.6, 1), 0.14 * n); });
  }

  drawBubbles() {
    const v = this.view, t = v.viewTime;
    for (const [b, o] of [...this.bubbleObjs]) if (!v.bubbles.has(b.reality)) this.dropObj(b, o);
    for (const b of v.bubbles.values()) {
      const o = this.objFor(b), i = b.reality, pos = b.position;
      const vis = b.size > 0.01;
      for (const k of [o.shell, o.wire, o.halo, o.night]) k.visible = vis;
      o.sel.visible = o.you.visible = o.result.visible = o.flash.visible = o.resultGlow.visible = false;
      if (!vis) continue;
      const hue = i.physics.hue;
      // Life thread: the mind computes this reality. With a blue screen it is torn.
      if (!b.bluescreen) { const c = hsv(hue, 0.4, 0.9); this.lines.add(0, 0, 0, pos.x, pos.y, pos.z, ...c, 0.18 + b.light * 0.15); }
      // Particles
      const tf = bright(hsv(hue, 0.7, 1), 0.25 + 0.75 * b.light), p = b.particles;
      for (let k = 0; k < 36; k++) this.solid.add(pos.x + p[k * 3] * b.size, pos.y + p[k * 3 + 1] * b.size, pos.z + p[k * 3 + 2] * b.size, 0.12 * b.size, ...tf, 1);

      // Returning results: first a flash where the bubble was, then the ball of light on its way to the mind.
      if (b.returning && !b.bluescreen) {
        const contracted = clamp(b.returnT / 0.4, 0, 1);
        const flash = contracted < 1 ? contracted * contracted : Math.max(0, 1 - (b.returnT - 0.4) * 4);
        const way = smooth(clamp((b.returnT - 0.35) / 0.65, 0, 1)), at = pos.clone().multiplyScalar(1 - way), sphere = 0.1 + 0.25 * Math.min(1, contracted * 1.3);
        o.result.visible = true; o.result.position.copy(at); o.result.scale.setScalar(sphere); o.result.material.opacity = 1;
        if (way > 0) this.lines.add(pos.x, pos.y, pos.z, at.x, at.y, at.z, 1, 1, 1, (120 / 255) * (1 - way));
        o.flash.visible = true; o.flash.position.copy(pos); setGlow(o.flash, R * (0.4 + 0.9 * flash) * 1.3, c255(255, 235, 200), (90 / 255) * flash * 3);
        o.resultGlow.visible = true; o.resultGlow.position.copy(at); setGlow(o.resultGlow, sphere * 4, c255(255, 240, 210), 0.5);
      }

      if (b.bluescreen) {
        // Flicker in the first moments, then a steady blue.
        const flicker = b.returnT < 0.08 && Math.floor(t * 30) % 2 === 0 ? 0.3 : 1, rb = R * b.size;
        o.shell.position.copy(pos); o.shell.scale.setScalar(rb); o.shell.material.color.setRGB(...BLUE); o.shell.material.opacity = 0.55 * flicker;
        o.wire.position.copy(pos); o.wire.scale.setScalar(rb * 1.02); o.wire.material.color.setRGB(150 / 255, 190 / 255, 1); o.wire.material.opacity = 0.5 * flicker;
        o.halo.visible = o.night.visible = false;
        continue;
      }
      // During sleep the shell rises and falls gently with the breath.
      const breath = v.breath(b) * b.sleep, rad = R * b.size * (1 + b.pulse * 0.04 + breath * 0.05);
      const aura = mix(c255(...mindsetColor(i.mindset)), c255(120, 140, 255), b.sleep * 0.7);
      o.shell.position.copy(pos); o.shell.scale.setScalar(rad);
      o.shell.material.color.setRGB(...bright(hsv(hue, 0.5, 0.6), b.light)); o.shell.material.opacity = 0.1 + 0.1 * b.light;
      o.wire.position.copy(pos); o.wire.scale.setScalar(rad * 1.02);
      o.wire.material.color.setRGB(...bright(aura, 0.4 + 0.6 * b.light)); o.wire.material.opacity = 0.25 + 0.35 * b.light;
      o.halo.position.copy(pos); setGlow(o.halo, rad * 1.5, aura, (0.05 + 0.08 * b.light * Math.abs(i.mindset)) * 3.5);
      o.night.position.copy(pos); setGlow(o.night, rad * 1.5, c255(110, 130, 255), b.sleep > 0.01 ? (0.09 + 0.08 * (v.breath(b) + 1) / 2) * b.sleep * 3.5 : 0);
      if (b === v.selected) { o.sel.visible = true; o.sel.position.copy(pos); o.sel.scale.setScalar(rad * 1.45); o.sel.material.opacity = 1; }
      if (i.isThis) { o.you.visible = true; o.you.position.copy(pos); o.you.scale.setScalar(rad * 1.3); o.you.rotation.x = (t * 20 * Math.PI) / 180; o.you.material.opacity = 200 / 255; }
    }
  }
}
