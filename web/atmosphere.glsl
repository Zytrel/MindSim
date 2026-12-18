#ifdef BEAD
// Camera-facing spheres. UV starts at the top left on both renderers.
vec4 bead(vec2 uv, vec3 tint) {
    vec2 p = uv * 2.0 - 1.0;
    float pixel = fwidth(p.x);
    float d2 = dot(p,p);
    if (d2 >= 1.0) discard;
    float z = sqrt(1.0 - d2);
    float light = max(0.0, dot(vec3(p,z), vec3(-.44,-.58,.68)));
    float rim = (1.0-z)*(1.0-z);
    vec2 h = p + vec2(.31,.38);
    float glint = exp(-12.0 * dot(h,h));
    float brightness = max(tint.r, max(tint.g,tint.b));
    // A luminous pearl rather than a lit plastic ball: soft shading, a glowing edge in its own color,
    // a pale inner light and a small glint.
    vec3 pale = mix(tint, vec3(brightness), .55);
    vec3 pearl = tint * (.62 + .26*light) + tint * rim * .9
               + pale * .6 * z * z * z
               + brightness * vec3(.86,.9,.95) * glint * .7;
    // Fade back to solid color near one pixel so moving highlights don't sparkle.
    float detail = 1.0 - smoothstep(.5,1.35,pixel);
    float alpha = (1.0 - smoothstep(1.0-clamp(pixel*.72,.03,.35),1.0,sqrt(d2))) * mix(1.0, .82 + .18*z, detail);
    return vec4(mix(tint,pearl,detail),alpha);
}
#else
// Baked once at startup. Both renderers supply UVs in [0,1] and the layer index.
uniform float layer;

float hash21(vec2 p) {
    vec3 q = fract(vec3(p.xyx) * vec3(.1031, .1030, .0973));
    q += dot(q, q.yzx + 33.33);
    return fract((q.x + q.y) * q.z);
}

float dust(vec2 p) {
    vec2 k = floor(p), f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash21(k), hash21(k + vec2(1,0)), f.x),
               mix(hash21(k + vec2(0,1)), hash21(k + 1.0), f.x), f.y);
}

float clouds(vec2 p) {
    float a = .5, n = 0.0;
    for (int i = 0; i < 7; i++) {
        n += a * dust(p);
        p = mat2(1.61, 1.23, -1.23, 1.61) * p + 15.1;
        a *= .52;
    }
    return n;
}

vec3 sky(vec2 p) {
    p.x *= 1.78;
    float n = clouds(2.4 * p + 7.3);
    float m = clouds(4.0 * p + 2.6 * n + 4.5);
    float y = p.y - .38 * p.x + .50 * (n - .5) + .36 * (m - .5);
    float band = exp(-3.0 * abs(y));
    float gas = band * (.1 + 1.6 * m * m) * smoothstep(.18,.73,n);
    float vein = exp(-11.0 * abs(y + .17)) * pow(m, 3.0);
    vec3 col = vec3(.012,.023,.058) + .026 * vec3(.6,.9,1.9) * n;
    col += mix(vec3(.24,.12,.43), vec3(.035,.38,.53), smoothstep(-1.0,.8,p.x + n - .5)) * gas;
    col += vec3(.21,.33,.51) * vein;
    // Scattered stars. One possible glint at a random location in each cell.
    vec2 st = p * 87.0, cell = floor(st);
    vec2 d = fract(st) - .12 - .76 * vec2(hash21(cell), hash21(cell + 8.0));
    float s = hash21(cell + 19.0);
    float star = exp(-dot(d,d) * 112.0) * pow(s, 13.0);
    col += mix(vec3(.48,.75,1.),vec3(1.,.79,.57),hash21(cell - 9.0)) * star * (.39 + band);
    if (s > .997) {
        float spike = exp(-min(abs(d.x),abs(d.y)) * 65.0 - length(d) * 8.0);
        col += vec3(.41,.64,1.) * (spike + .25 * exp(-length(d) * 7.0));
    }
    return col * (1.0 - .34 * smoothstep(.7,2.,length(p))) + .009 * hash21(gl_FragCoord.xy);
}

vec3 corona(vec2 p) {
    p *= 4.0;
    float r = length(p);
    vec2 dir = p / max(.001,r);
    float stream = clouds(dir * 7.0 + r * .8);
    float filaments = dust(dir * 110.0 + .6 * r);
    float flare = max(0., r - .98);
    float light = exp(-flare * (6.0 - 4.0 * stream));
    float ray = exp(-flare * 2.2) * pow(filaments, 3.0);
    vec3 col = vec3(1.,.74,.46) * (light * (.48 + .39 * stream) + .31 * ray);
    col += vec3(1.,.95,.86) * exp(-flare * 18.0);
    col += vec3(.16,.12,.08) * exp(-flare * 1.25);
    return col * smoothstep(.94,1.0,r) * (1.0 - smoothstep(3.,4.,r));
}

vec3 glass(vec2 p) {
    p *= 1.55;
    float r = length(p);
    float edge = abs(r - 1.0);
    float gleam = pow(max(0., dot(p / max(r,.001), vec2(-.6,.8))), 9.0);
    float reflection = exp(-edge * 16.0) * (.28 + .85 * gleam);
    float rim = exp(-edge * 140.0) * .68;
    float bloom = exp(-edge * 7.0) * .13;
    return vec3(rim + bloom + reflection + .42 * gleam * exp(-abs(r - .93) * 40.0));
}

// A soft luminous mantle and a narrow, uneven rim, tinted per mind.
vec3 pearl(vec2 p) {
    p *= 3.2;
    float r = length(p);
    vec2 dir = p / max(.001, r);
    float edge = abs(r - 1.);
    float streak = clouds(3. * dir + r * 2.);
    float gleam = pow(max(0., dot(dir, vec2(-.6,.8))), 8.);
    float core = .92 * exp(-2.7*r*r) + .32 * exp(-.59*r*r);
    float shell = exp(-edge * 9.) * (.16 + .28*streak + .27*gleam);
    float rim = exp(-edge * 65.) * (.48 + .42*gleam);
    return vec3(core + shell + rim) * (1. - smoothstep(2.6,3.2,r));
}

vec4 bake(vec2 uv) {
    vec2 p = uv * 2.0 - 1.0;
    if (layer < .5) return vec4(sky(p),1.);
    if (layer < 1.5) return vec4(corona(p),1.);
    if (layer < 2.5) return vec4(glass(p),1.);
    if (layer < 3.5) return vec4(pearl(p),1.);
    // Soft density profile of a single cloud in the supernova's afterglow.
    float density = (1. - smoothstep(.16, 1., length(p))) * (.78 + .34 * clouds(p * 3.));
    return vec4(vec3(density),1.);
}
#endif
