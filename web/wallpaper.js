// The moving background of a personal universe (MindSim). This script is put into one file together with SHADER
// (the shader of the sky, web/atmosphere.glsl) and UNIVERSE (what this sky is made of: see Gui/Universe.cs and
// web/js/universe.js). It paints the sky once, then lets it drift very slowly while the stars of the discoveries
// twinkle. It needs nothing from the net.
(() => {
  const canvas = document.getElementById('sky');
  const gl = canvas.getContext('webgl', { antialias: false, alpha: false, powerPreference: 'low-power' });
  if (!gl) return;
  const U = UNIVERSE, ROOM = 1.1;   // the picture is a little larger than the screen, so there is room to drift
  const build = (vs, fs) => {
    const program = gl.createProgram();
    for (const [type, text] of [[gl.VERTEX_SHADER, vs], [gl.FRAGMENT_SHADER, fs]]) {
      const shader = gl.createShader(type);
      gl.shaderSource(shader, text); gl.compileShader(shader);
      if (!gl.getShaderParameter(shader, gl.COMPILE_STATUS)) console.error(gl.getShaderInfoLog(shader));
      gl.attachShader(program, shader);
    }
    gl.linkProgram(program);
    return program;
  };
  const paint = build('attribute vec2 at; varying vec2 coord; void main(){coord=at*.5+.5; gl_Position=vec4(at,0.,1.);}',
    'precision highp float;\n' + SHADER + '\nvarying vec2 coord; void main(){gl_FragColor=bake(coord);}');
  const show = build('attribute vec2 at; uniform vec4 crop; varying vec2 coord; void main(){coord=crop.xy+(at*.5+.5)*crop.zw; gl_Position=vec4(at,0.,1.);}',
    'precision mediump float; varying vec2 coord; uniform sampler2D sky; void main(){gl_FragColor=vec4(texture2D(sky,coord).rgb,1.);}');
  // A star: its place in the picture (from the upper left), its size, and a number of its own for its twinkling.
  const dots = build(`attribute vec4 star; attribute vec3 tint; uniform vec4 crop; uniform float time, scale, shine; varying vec4 light;
    void main(){ vec2 uv=(vec2(star.x,1.-star.y)-crop.xy)/crop.zw; gl_Position=vec4(uv*2.-1.,0.,1.);
      float beat=.74+.26*sin(time*(.3+.5*star.w)+star.w*40.); gl_PointSize=13.*star.z*scale; light=vec4(tint,beat*shine); }`,
    `precision mediump float; varying vec4 light;
    void main(){ vec2 d=gl_PointCoord*2.-1.; float r=dot(d,d);
      gl_FragColor=vec4((light.rgb*.34*exp(-r*3.5)+mix(light.rgb,vec3(1.),.5)*.95*exp(-r*33.5))*light.a*(1.-smoothstep(.72,1.,r)),1.); }`);
  const threads = build('attribute vec2 at; attribute vec3 tint; uniform vec4 crop; varying vec3 light; void main(){ vec2 uv=(vec2(at.x,1.-at.y)-crop.xy)/crop.zw; gl_Position=vec4(uv*2.-1.,0.,1.); light=tint; }',
    'precision mediump float; varying vec3 light; uniform float shine; void main(){gl_FragColor=vec4(light*.11*shine,1.);}');

  const buffer = (data) => { const b = gl.createBuffer(); gl.bindBuffer(gl.ARRAY_BUFFER, b); gl.bufferData(gl.ARRAY_BUFFER, new Float32Array(data), gl.STATIC_DRAW); return b; };
  const quad = buffer([-1, -1, 1, -1, -1, 1, 1, 1]);
  const stars = buffer(U.stars.flatMap(([x, y, size, r, g, b], k) => [x, y, size, (k * .6180339887) % 1, r, g, b]));
  const joins = buffer(U.lines.flatMap(([a, b]) => [a, b].flatMap((k) => { const [x, y, , r, g, bl] = U.stars[k]; return [x, y, r, g, bl]; })));
  const point = (program, name, buf, size, stride, offset) => {
    const at = gl.getAttribLocation(program, name);
    if (at < 0) return;
    gl.bindBuffer(gl.ARRAY_BUFFER, buf); gl.enableVertexAttribArray(at); gl.vertexAttribPointer(at, size, gl.FLOAT, false, stride * 4, offset * 4);
  };

  const picture = gl.createTexture(), frame = gl.createFramebuffer();
  let wide = 0, high = 0;
  /** Paints the sky into the picture, at the size of the screen. */
  function bake() {
    const dpr = Math.min(window.devicePixelRatio || 1, 2), most = gl.getParameter(gl.MAX_TEXTURE_SIZE);
    canvas.width = Math.max(2, Math.round(canvas.clientWidth * dpr)); canvas.height = Math.max(2, Math.round(canvas.clientHeight * dpr));
    wide = Math.min(most, Math.round(canvas.width * ROOM)); high = Math.min(most, Math.round(canvas.height * ROOM));
    gl.bindTexture(gl.TEXTURE_2D, picture);
    gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, wide, high, 0, gl.RGBA, gl.UNSIGNED_BYTE, null);
    for (const [name, value] of [[gl.TEXTURE_MIN_FILTER, gl.LINEAR], [gl.TEXTURE_MAG_FILTER, gl.LINEAR], [gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE], [gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE]])
      gl.texParameteri(gl.TEXTURE_2D, name, value);
    gl.bindFramebuffer(gl.FRAMEBUFFER, frame);
    gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.TEXTURE_2D, picture, 0);
    gl.viewport(0, 0, wide, high);
    gl.disable(gl.BLEND);
    gl.useProgram(paint);
    const set = (name, f) => { const at = gl.getUniformLocation(paint, name); if (at) f(at); };
    set('layer', (at) => gl.uniform1f(at, 0));
    for (const name of ['depth', 'tilt', 'width', 'warm']) set(name, (at) => gl.uniform1f(at, U[name]));
    for (const name of ['tintA', 'tintB', 'tintC']) set(name, (at) => gl.uniform3fv(at, U[name]));
    const at = new Float32Array(32), tint = new Float32Array(24);
    U.clouds.slice(0, 8).forEach(([x, y, radius, strength, r, g, b], k) => { at.set([x, y, radius, strength], k * 4); tint.set([r, g, b], k * 3); });
    set('cloudAt', (loc) => gl.uniform4fv(loc, at));
    set('cloudTint', (loc) => gl.uniform3fv(loc, tint));
    point(paint, 'at', quad, 2, 2, 0);
    gl.drawArrays(gl.TRIANGLE_STRIP, 0, 4);
    gl.bindFramebuffer(gl.FRAMEBUFFER, null);
  }

  let last = -1;
  function draw(now) {
    requestAnimationFrame(draw);
    if (document.hidden || now - last < 45) return;   // slow things need few pictures
    last = now;
    if (canvas.width !== Math.round(canvas.clientWidth * Math.min(window.devicePixelRatio || 1, 2))) bake();
    const t = now / 1000, part = 1 / ROOM;
    const crop = [(1 - part) * (.5 + .5 * Math.sin(t / 97)), (1 - part) * (.5 + .5 * Math.sin(t / 131 + 1)), part, part];
    gl.viewport(0, 0, canvas.width, canvas.height);
    gl.disable(gl.BLEND);
    gl.useProgram(show);
    gl.uniform4fv(gl.getUniformLocation(show, 'crop'), crop);
    gl.bindTexture(gl.TEXTURE_2D, picture);
    point(show, 'at', quad, 2, 2, 0);
    gl.drawArrays(gl.TRIANGLE_STRIP, 0, 4);
    gl.enable(gl.BLEND); gl.blendFunc(gl.ONE, gl.ONE);
    if (U.lines.length) {
      gl.useProgram(threads);
      gl.uniform4fv(gl.getUniformLocation(threads, 'crop'), crop);
      gl.uniform1f(gl.getUniformLocation(threads, 'shine'), U.shine ?? 1);
      point(threads, 'at', joins, 2, 5, 0); point(threads, 'tint', joins, 3, 5, 2);
      gl.drawArrays(gl.LINES, 0, U.lines.length * 2);
    }
    if (U.stars.length) {
      gl.useProgram(dots);
      gl.uniform4fv(gl.getUniformLocation(dots, 'crop'), crop);
      gl.uniform1f(gl.getUniformLocation(dots, 'time'), t);
      gl.uniform1f(gl.getUniformLocation(dots, 'shine'), U.shine ?? 1);
      gl.uniform1f(gl.getUniformLocation(dots, 'scale'), canvas.width / 1920 * ROOM);
      point(dots, 'star', stars, 4, 7, 0); point(dots, 'tint', stars, 3, 7, 4);
      gl.drawArrays(gl.POINTS, 0, U.stars.length);
    }
  }
  bake();
  requestAnimationFrame(draw);
})();
