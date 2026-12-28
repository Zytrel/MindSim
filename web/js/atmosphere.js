import { THREE, clamp, smooth } from './gfx.js';
import { LOOK, shineOf } from './universe.js';
import { BEHIND } from './universedetails.js';

// The same textures as the desktop renderer. Only the baking pass needs noise.
export class Atmosphere {
  /**
   * source is the shader text; or, for a second canvas, { from, renderer } with an Atmosphere that already
   * baked its pictures: then only the sky and the corona are copied over, which is far quicker than baking again.
   */
  constructor(scene, renderer, source) {
    this.scene = scene;
    this.lights = [];
    if (typeof source === 'string') this.bakeAll(renderer, source);
    else {
      this.sky = source.from.copy(source.renderer, 'sky');
      this.corona = source.from.copy(source.renderer, 'corona');
    }
    this.addBackdrop(scene);
  }

  bakeAll(renderer, source) {
    this.targets = {};
    this.renderer = renderer; this.skyCopies = [];
    const camera = this.bakeCamera = new THREE.OrthographicCamera(-1, 1, 1, -1, 0, 2);
    const eight = (make) => Array.from({ length: 8 }, make);
    const quad = this.quad = new THREE.Mesh(new THREE.PlaneGeometry(2, 2), new THREE.ShaderMaterial({
      // layer says which picture is baked; the rest is the personal universe (see universe.js), plain at first.
      uniforms: { layer: { value: 0 }, depth: { value: 0 }, tintA: { value: new THREE.Vector3() }, tintB: { value: new THREE.Vector3() }, tintC: { value: new THREE.Vector3() },
        tilt: { value: 0 }, width: { value: 0 }, warm: { value: .5 }, cloudAt: { value: eight(() => new THREE.Vector4()) }, cloudTint: { value: eight(() => new THREE.Vector3()) } },
      vertexShader: 'varying vec2 coord; void main(){coord=uv; gl_Position=vec4(position.xy,0.,1.);}',
      fragmentShader: source + '\nvarying vec2 coord; void main(){gl_FragColor=bake(coord);}',
    }));
    const bake = (width, height, layer) => {
      const target = new THREE.WebGLRenderTarget(width, height, { depthBuffer: false });
      quad.material.uniforms.layer.value = layer;
      renderer.setRenderTarget(target);
      renderer.render(quad, camera);
      this.targets[['sky', 'corona', 'glass', 'pearl', 'mist'][layer]] = target;
      return target.texture;
    };
    this.sky = bake(1920, 1080, 0);
    this.corona = bake(768, 768, 1);
    this.glass = bake(512, 512, 2);
    this.pearl = bake(512, 512, 3);
    this.mist = bake(256, 256, 4);
    renderer.setRenderTarget(null);
    // The quad stays: the sky is painted again whenever the history of the Mind has changed it.
  }

  /**
   * Paints a sky into a picture of any size (the sky behind the world, if none is given): the nebula by the shared
   * shader, then the stars of the discoveries, quiet stars among the others, joined by lines one hardly sees.
   */
  paintSky(u, target = this.targets.sky) {
    const renderer = this.renderer, un = this.quad.material.uniforms, { width, height } = target, k = width / 1920, shine = shineOf(u.depth);
    un.layer.value = 0; un.depth.value = u.depth; un.tilt.value = u.tilt; un.width.value = u.width; un.warm.value = u.warm;
    un.tintA.value.set(...u.tintA); un.tintB.value.set(...u.tintB); un.tintC.value.set(...u.tintC);
    for (let i = 0; i < 8; i++) {
      const c = u.clouds[i];
      un.cloudAt.value[i].set(...(c ? [...c.at, c.radius, c.strength] : [0, 0, 0, 0]));
      un.cloudTint.value[i].set(...(c ? c.tint : [0, 0, 0]));
    }
    renderer.setRenderTarget(target);
    renderer.render(this.quad, this.bakeCamera);

    const scene = new THREE.Scene(), made = [];
    const add = (object) => { object.frustumCulled = false; scene.add(object); made.push(object.geometry, object.material); };
    const basis = { depthTest: false, depthWrite: false, transparent: true, blending: THREE.AdditiveBlending };
    const at = (s) => [s.at[0] * 2 - 1, 1 - s.at[1] * 2, 0];

    // What the history has put into the sky (universedetails.js): fainter behind the world, in full in a picture.
    const strength = target === this.targets.sky ? BEHIND : 1;
    if (u.dots.length) {
      const place = new Float32Array(u.dots.length * 18), corner = new Float32Array(u.dots.length * 12), tint = new Float32Array(u.dots.length * 24);
      u.dots.forEach(([x, y, r, red, green, blue, a], i) => {
        [-1, -1, 1, -1, -1, 1, -1, 1, 1, -1, 1, 1].forEach((v, j) => {
          corner[i * 12 + j] = v;
          if (j & 1) return;
          const n = i * 6 + j / 2, next = [-1, -1, 1, -1, -1, 1, -1, 1, 1, -1, 1, 1];
          place.set([x * 2 - 1 + next[j] * r * k * 2 / width, 1 - y * 2 + next[j + 1] * r * k * 2 / height, 0], n * 3);
          tint.set([red, green, blue, a * strength], n * 4);
        });
      });
      const geometry = new THREE.BufferGeometry();
      geometry.setAttribute('position', new THREE.BufferAttribute(place, 3));
      geometry.setAttribute('corner', new THREE.BufferAttribute(corner, 2));
      geometry.setAttribute('tint', new THREE.BufferAttribute(tint, 4));
      add(new THREE.Mesh(geometry, new THREE.ShaderMaterial({ ...basis, side: THREE.DoubleSide,
        vertexShader: 'attribute vec2 corner; attribute vec4 tint; varying vec2 d; varying vec4 light; void main(){d=corner; light=tint; gl_Position=vec4(position.xy,0.,1.);}',
        fragmentShader: `varying vec2 d; varying vec4 light; void main(){ float r=length(d), edge=clamp((r-.85)/.15,0.,1.);
          gl_FragColor=vec4(light.rgb,light.a*exp(-r*r*3.5)*(1.-edge*edge*(3.-2.*edge))); }` })));
    }
    if (u.threads.length) {
      const place = [], tint = [], wide = Math.max(1, 1.5 * k);
      for (const [x1, y1, x2, y2, r, g, b, a] of u.threads) {
        const dx = (x2 - x1) * width, dy = (y2 - y1) * height, long = Math.hypot(dx, dy);
        if (long < .01) continue;
        const nx = -dy / long * wide / width, ny = -dx / long * wide / height;
        const p = [x1 * 2 - 1, 1 - y1 * 2], q = [x2 * 2 - 1, 1 - y2 * 2];
        for (const [from, side] of [[p, 1], [q, 1], [p, -1], [p, -1], [q, 1], [q, -1]]) {
          place.push(from[0] + nx * side, from[1] + ny * side, 0);
          tint.push(r, g, b, a * strength);
        }
      }
      const geometry = new THREE.BufferGeometry();
      geometry.setAttribute('position', new THREE.Float32BufferAttribute(place, 3));
      geometry.setAttribute('tint', new THREE.Float32BufferAttribute(tint, 4));
      add(new THREE.Mesh(geometry, new THREE.ShaderMaterial({ ...basis, side: THREE.DoubleSide,
        vertexShader: 'attribute vec4 tint; varying vec4 light; void main(){light=tint; gl_Position=vec4(position.xy,0.,1.);}',
        fragmentShader: 'varying vec4 light; void main(){gl_FragColor=light;}' })));
    }
    const line = [], lineTint = [];
    for (const [from, to] of u.lines) {
      const a = u.stars[from], b = u.stars[to];
      const dx = (b.at[0] - a.at[0]) * width, dy = (b.at[1] - a.at[1]) * height, away = Math.hypot(dx, dy);
      if (away < 9 * k) continue;
      const cut = 4 * k / away;   // a line ends a little before its stars
      line.push(...at({ at: [a.at[0] + (b.at[0] - a.at[0]) * cut, a.at[1] + (b.at[1] - a.at[1]) * cut] }), ...at({ at: [b.at[0] - (b.at[0] - a.at[0]) * cut, b.at[1] - (b.at[1] - a.at[1]) * cut] }));
      lineTint.push(...a.tint, ...a.tint);
    }
    if (line.length) {
      const geometry = new THREE.BufferGeometry();
      geometry.setAttribute('position', new THREE.Float32BufferAttribute(line, 3));
      geometry.setAttribute('tint', new THREE.Float32BufferAttribute(lineTint, 3));
      add(new THREE.LineSegments(geometry, new THREE.ShaderMaterial({ ...basis,
        vertexShader: 'attribute vec3 tint; varying vec3 light; void main(){light=tint; gl_Position=vec4(position.xy,0.,1.);}',
        fragmentShader: `varying vec3 light; void main(){gl_FragColor=vec4(light*${(LOOK.line * shine).toFixed(4)},1.);}` })));
    }
    if (u.stars.length) {
      const geometry = new THREE.BufferGeometry();
      geometry.setAttribute('position', new THREE.Float32BufferAttribute(u.stars.flatMap(at), 3));
      geometry.setAttribute('tint', new THREE.Float32BufferAttribute(u.stars.flatMap((s) => s.tint), 3));
      geometry.setAttribute('size', new THREE.Float32BufferAttribute(u.stars.map((s) => 2 * LOOK.glow * s.size * k), 1));
      // One point holds the soft glow and, at a third of its width, the bright core (as the Windows version draws them).
      const core = 3.5 * (LOOK.glow / LOOK.core) ** 2;
      add(new THREE.Points(geometry, new THREE.ShaderMaterial({ ...basis,
        vertexShader: 'attribute vec3 tint; attribute float size; varying vec3 light; void main(){light=tint; gl_PointSize=size; gl_Position=vec4(position.xy,0.,1.);}',
        fragmentShader: `varying vec3 light; void main(){ vec2 d=gl_PointCoord*2.-1.; float r=dot(d,d), edge=clamp((sqrt(r)-.85)/.15,0.,1.);
          gl_FragColor=vec4((light*${LOOK.glowLight.toFixed(3)}*exp(-r*3.5)*(1.-edge*edge*(3.-2.*edge))+mix(light,vec3(1.),.5)*${LOOK.coreLight.toFixed(3)}*exp(-r*${core.toFixed(2)}))*${shine.toFixed(4)},1.); }` })));
    }
    const clear = renderer.autoClear;
    renderer.autoClear = false;
    renderer.render(scene, this.bakeCamera);
    renderer.autoClear = clear;
    for (const thing of made) thing.dispose();
    // A second canvas that shows this sky too (the Afterglow) gets the new picture when it is next opened (refreshCopies).
    if (target === this.targets.sky) this.stale = this.skyCopies.length > 0;
    renderer.setRenderTarget(null);
    if (target === this.targets.sky) this.painted = (this.painted ?? 0) + 1;
  }

  /** A sky as a picture on a canvas of its own: the one behind the world, or (with a universe and a size) a larger one painted for it. */
  picture(u = null, width = 1920, height = 1080) {
    const renderer = this.renderer, most = renderer.capabilities.maxTextureSize;
    if (width > most) { height = Math.round(height * most / width); width = most; }
    const target = u ? new THREE.WebGLRenderTarget(width, height, { depthBuffer: false }) : this.targets.sky;
    if (u) this.paintSky(u, target); else ({ width, height } = target);
    const data = new Uint8Array(width * height * 4);
    renderer.readRenderTargetPixels(target, 0, 0, width, height, data);
    if (u) target.dispose();
    const canvas = document.createElement('canvas');
    canvas.width = width; canvas.height = height;
    const image = new ImageData(width, height), row = width * 4;
    for (let y = 0; y < height; y++) image.data.set(data.subarray((height - 1 - y) * row, (height - y) * row), y * row);   // a baked picture stands on its head
    for (let i = 3; i < image.data.length; i += 4) image.data[i] = 255;
    canvas.getContext('2d').putImageData(image, 0, 0);
    return canvas;
  }

  /**
   * The sky was painted again: its copies on other canvases follow. Reading a picture back from the graphics card
   * takes long enough to be felt, so it is done when the Afterglow opens and not while the world runs.
   */
  refreshCopies() {
    if (!this.stale) return;
    this.stale = false;
    const target = this.targets.sky, { width, height } = target;
    for (const copy of this.skyCopies) { this.renderer.readRenderTargetPixels(target, 0, 0, width, height, copy.image.data); copy.needsUpdate = true; }
  }

  /** One baked picture as a texture for another canvas (WebGL textures cannot be shared between canvases). */
  copy(renderer, name) {
    const target = this.targets[name], { width, height } = target;
    const data = new Uint8Array(width * height * 4);
    renderer.readRenderTargetPixels(target, 0, 0, width, height, data);
    const texture = new THREE.DataTexture(data, width, height, THREE.RGBAFormat);
    texture.magFilter = texture.minFilter = THREE.LinearFilter;
    texture.needsUpdate = true;
    if (name === 'sky') this.skyCopies.push(texture);
    return texture;
  }

  addBackdrop(scene) {
    const backdrop = new THREE.Mesh(new THREE.PlaneGeometry(2, 2), new THREE.ShaderMaterial({
      depthTest: false, depthWrite: false,
      uniforms: { sky: { value: this.sky }, crop: { value: new THREE.Vector4() }, fade: { value: 0 } },
      vertexShader: 'varying vec2 coord; void main(){coord=uv; gl_Position=vec4(position.xy,0.,1.);}',
      fragmentShader: `varying vec2 coord; uniform sampler2D sky; uniform vec4 crop; uniform float fade;
        void main(){gl_FragColor=vec4(mix(vec3(.016,.02,.055),texture2D(sky,crop.xy+coord*crop.zw).rgb,fade),1.);}`,
    }));
    this.uniforms = backdrop.material.uniforms;
    this.backdrop = backdrop;
    backdrop.frustumCulled = false; backdrop.renderOrder = -20; scene.add(backdrop);
  }

  begin(v) {
    for (const light of this.lights) light.visible = false;
    this.used = 0;
    const scale = Math.max(innerWidth / 1920, innerHeight / 1080) * 1.08;
    const w = innerWidth / scale / 1920, h = innerHeight / scale / 1080;
    this.uniforms.crop.value.set((1 - w) * (.5 + .46 * Math.sin(v.yaw)), (1 - h) * (.5 + .46 * Math.sin(v.pitch)), w, h);
    this.uniforms.fade.value = smooth(clamp((v.introTime - v.IGNITE_AT) / 4, 0, 1));
  }

  glow(map, position, size, color, opacity, rotation = 0) {
    let light = this.lights[this.used];
    if (!light) {
      light = new THREE.Sprite(new THREE.SpriteMaterial({ map, depthWrite: false, blending: THREE.AdditiveBlending }));
      light.renderOrder = 3;
      this.scene.add(light); this.lights.push(light);
    }
    this.used++;
    light.visible = true; light.position.copy(position); light.scale.setScalar(size);
    light.material.map = map; light.material.color.setRGB(...color); light.material.opacity = opacity; light.material.rotation = rotation % (2 * Math.PI);   // small angles stay exact on phone GPUs
  }
}
