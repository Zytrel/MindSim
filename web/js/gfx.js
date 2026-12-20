// Small drawing helpers on top of Three.js: dynamic clouds of soft dots, dynamic line segments, glow sprites.
import * as THREE from '../vendor/three.module.min.js';
export { THREE };

// No color conversions anywhere: colors are used exactly as written, like in the desktop version.
THREE.ColorManagement.enabled = false;

export const clamp = (x, a, b) => Math.min(b, Math.max(a, x));
export const smooth = (t) => t * t * (3 - 2 * t);
export const lerp = (a, b, t) => a + (b - a) * t;
export const rand = (a, b) => a + Math.random() * (b - a);

/** HSV (h in degrees, s and v from 0 to 1) to [r, g, b] in 0..1, like raylib's ColorFromHSV. */
export function hsv(h, s, v) {
  h = ((h % 360) + 360) % 360;
  const c = v * s, x = c * (1 - Math.abs(((h / 60) % 2) - 1)), m = v - c, k = Math.floor(h / 60);
  // Sextants 0…5: (c,x,0) (x,c,0) (0,c,x) (0,x,c) (x,0,c) (c,0,x), without a temporary array.
  return [(k === 0 || k === 5 ? c : k === 1 || k === 4 ? x : 0) + m,
          (k === 1 || k === 2 ? c : k === 0 || k === 3 ? x : 0) + m,
          (k === 3 || k === 4 ? c : k === 2 || k === 5 ? x : 0) + m];
}
export const rgbCss = ([r, g, b], a = 1) => `rgba(${Math.round(r * 255)},${Math.round(g * 255)},${Math.round(b * 255)},${a})`;

/** A soft radial glow texture used for halos. */
export function glowTexture() {
  const c = document.createElement('canvas'); c.width = c.height = 128;
  const g = c.getContext('2d');
  const grd = g.createRadialGradient(64, 64, 0, 64, 64, 64);
  grd.addColorStop(0, 'rgba(255,255,255,1)'); grd.addColorStop(0.25, 'rgba(255,255,255,0.45)');
  grd.addColorStop(0.55, 'rgba(255,255,255,0.12)'); grd.addColorStop(1, 'rgba(255,255,255,0)');
  g.fillStyle = grd; g.fillRect(0, 0, 128, 128);
  const t = new THREE.CanvasTexture(c); 
  return t;
}
export const GLOW = glowTexture();

/** A glow sprite (additive, no depth write). Radius in world units. */
export function glowSprite(color = 0xffffff, opacity = 1) {
  const m = new THREE.SpriteMaterial({ map: GLOW, color, transparent: true, opacity, blending: THREE.AdditiveBlending, depthWrite: false });
  return new THREE.Sprite(m);
}
export function setGlow(sprite, radius, [r, g, b], opacity) {
  sprite.scale.set(radius * 2, radius * 2, 1);
  sprite.material.color.setRGB(r, g, b);
  sprite.material.opacity = opacity;
  sprite.visible = opacity > 0.002 && radius > 0;
}

/** Marks the first `count` items of a dynamic attribute for upload: only what was filled this frame travels to the graphics card, not the whole pool. */
function upload(attribute, count) {
  attribute.clearUpdateRanges();
  // A range of length 0 would mean "everything", so at least one item is sent.
  attribute.addUpdateRange(0, Math.max(1, count) * attribute.itemSize);
  attribute.needsUpdate = true;
}

const DOT_VS = `
attribute float size; attribute vec4 col; varying vec4 vCol; uniform float scale;
void main() { vCol = col; vec4 mv = modelViewMatrix * vec4(position, 1.0);
  // A point right at or behind the lens is dropped: its size would explode, and some phone GPUs draw such points
  // even when their centre lies outside the picture.
  if (-mv.z < 0.5) { gl_PointSize = 0.0; gl_Position = vec4(0.0, 0.0, 2.0, 1.0); return; }
  gl_PointSize = max(1.0, size * scale / -mv.z); gl_Position = projectionMatrix * mv; }`;
const DOT_FS = `
varying vec4 vCol; uniform float soft;
void main() { vec2 p = gl_PointCoord - 0.5; float d = length(p) * 2.0;
  float a = soft > 0.5 ? exp(-d * d * 3.5) * (1.0 - smoothstep(0.85, 1.0, d)) : 1.0 - smoothstep(0.82, 1.0, d);
  if (a <= 0.003) discard; gl_FragColor = vec4(vCol.rgb, vCol.a * a); }`;

/** A pool of round dots with their own size and color. Size is in world units (diameter). */
export class Dots {
  constructor(capacity, { additive = false, soft = false, depthTest = true } = {}) {
    this.capacity = capacity; this.n = 0;
    this.pos = new Float32Array(capacity * 3); this.size = new Float32Array(capacity); this.col = new Float32Array(capacity * 4);
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.BufferAttribute(this.pos, 3).setUsage(THREE.DynamicDrawUsage));
    g.setAttribute('size', new THREE.BufferAttribute(this.size, 1).setUsage(THREE.DynamicDrawUsage));
    g.setAttribute('col', new THREE.BufferAttribute(this.col, 4).setUsage(THREE.DynamicDrawUsage));
    this.uniforms = { scale: { value: 500 }, soft: { value: soft ? 1 : 0 } };
    this.material = new THREE.ShaderMaterial({ vertexShader: DOT_VS, fragmentShader: DOT_FS, uniforms: this.uniforms, transparent: true, depthWrite: false, depthTest,
      blending: additive ? THREE.AdditiveBlending : THREE.NormalBlending });
    this.points = new THREE.Points(g, this.material); this.points.frustumCulled = false;
    this.geometry = g;
  }
  begin() { this.n = 0; }
  /** x, y, z, diameter, r, g, b (0..1), alpha */
  add(x, y, z, size, r, g, b, a) {
    if (this.n >= this.capacity || a <= 0.002) return;
    const i = this.n++;
    this.pos[i * 3] = x; this.pos[i * 3 + 1] = y; this.pos[i * 3 + 2] = z; this.size[i] = size;
    this.col[i * 4] = r; this.col[i * 4 + 1] = g; this.col[i * 4 + 2] = b; this.col[i * 4 + 3] = a;
  }
  end() {
    const a = this.geometry.attributes;
    upload(a.position, this.n); upload(a.size, this.n); upload(a.col, this.n);
    this.geometry.setDrawRange(0, this.n);
  }
}

/** A pool of line segments with a color (and alpha) per vertex. */
export class Segs {
  constructor(capacity, { additive = false } = {}) {
    this.capacity = capacity; this.n = 0;
    this.pos = new Float32Array(capacity * 6); this.col = new Float32Array(capacity * 8);
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.BufferAttribute(this.pos, 3).setUsage(THREE.DynamicDrawUsage));
    g.setAttribute('color', new THREE.BufferAttribute(this.col, 4).setUsage(THREE.DynamicDrawUsage));
    this.material = new THREE.LineBasicMaterial({ vertexColors: true, transparent: true, depthWrite: false, blending: additive ? THREE.AdditiveBlending : THREE.NormalBlending });
    this.lines = new THREE.LineSegments(g, this.material); this.lines.frustumCulled = false;
    this.geometry = g;
  }
  begin() { this.n = 0; }
  /** two points, one color for both ends: r, g, b, a */
  add(x0, y0, z0, x1, y1, z1, r, g, b, a, a1 = a) {
    if (this.n >= this.capacity || (a <= 0.002 && a1 <= 0.002)) return;
    const i = this.n++, p = i * 6, c = i * 8;
    this.pos[p] = x0; this.pos[p + 1] = y0; this.pos[p + 2] = z0; this.pos[p + 3] = x1; this.pos[p + 4] = y1; this.pos[p + 5] = z1;
    this.col[c] = r; this.col[c + 1] = g; this.col[c + 2] = b; this.col[c + 3] = a;
    this.col[c + 4] = r; this.col[c + 5] = g; this.col[c + 6] = b; this.col[c + 7] = a1;
  }
  end() {
    const a = this.geometry.attributes;
    upload(a.position, this.n * 2); upload(a.color, this.n * 2);
    this.geometry.setDrawRange(0, this.n * 2);
  }
}

/** Latitude and longitude lines of a sphere of radius 1 (like raylib's DrawSphereWires). */
export function wireSphereGeometry(rings = 8, slices = 12, seg = 24) {
  const pts = [];
  const P = (th, ph) => [Math.cos(th) * Math.sin(ph), Math.cos(ph), Math.sin(th) * Math.sin(ph)];
  for (let r = 1; r < rings; r++) {
    const ph = (Math.PI * r) / rings;
    for (let k = 0; k < seg; k++) pts.push(...P((k / seg) * Math.PI * 2, ph), ...P(((k + 1) / seg) * Math.PI * 2, ph));
  }
  for (let s = 0; s < slices; s++) {
    const th = (s / slices) * Math.PI * 2;
    for (let k = 0; k < seg / 2; k++) pts.push(...P(th, (k / (seg / 2)) * Math.PI), ...P(th, ((k + 1) / (seg / 2)) * Math.PI));
  }
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.Float32BufferAttribute(pts, 3));
  return g;
}

/** A circle of radius 1 in the horizontal plane. */
export function circleGeometry(seg = 96) {
  const pts = [];
  for (let k = 0; k < seg; k++) pts.push(Math.cos((k / seg) * Math.PI * 2), 0, Math.sin((k / seg) * Math.PI * 2));
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.Float32BufferAttribute(pts, 3));
  return g;
}
