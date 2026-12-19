import { THREE, clamp, smooth } from './gfx.js';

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
    const camera = new THREE.OrthographicCamera(-1, 1, 1, -1, 0, 2);
    const quad = new THREE.Mesh(new THREE.PlaneGeometry(2, 2), new THREE.ShaderMaterial({
      uniforms: { layer: { value: 0 } },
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
    quad.material.dispose(); quad.geometry.dispose();
  }

  /** One baked picture as a texture for another canvas (WebGL textures cannot be shared between canvases). */
  copy(renderer, name) {
    const target = this.targets[name], { width, height } = target;
    const data = new Uint8Array(width * height * 4);
    renderer.readRenderTargetPixels(target, 0, 0, width, height, data);
    const texture = new THREE.DataTexture(data, width, height, THREE.RGBAFormat);
    texture.magFilter = texture.minFilter = THREE.LinearFilter;
    texture.needsUpdate = true;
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
