// Baked once at startup. Both renderers supply UVs in [0,1] and the layer index.
uniform float layer;
// The personal universe (an idea of Ada's; see Gui/Universe.cs and web/js/universe.js): the sky arises from the
// history of this Mind. depth says how far it has become the Mind's own (0: the plain sky everyone begins with, and
// then every value below is left out). The colours of the nebula come from its experiences, the lie and the width of
// the band and the clouds of light from its life paths. Its discoveries are drawn over the baked picture as stars.
uniform float depth;
uniform vec3 tintA;
uniform vec3 tintB;
uniform vec3 tintC;
uniform float tilt;
uniform float width;
uniform float warm;
uniform vec4 cloudAt[8];     // a cloud of light: x, y, radius, strength
uniform vec3 cloudTint[8];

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
    float y = p.y - (.38 + tilt * depth) * p.x + .50 * (n - .5) + .36 * (m - .5);
    float band = exp(-(3.0 + width * depth) * abs(y));
    float gas = band * (.1 + 1.6 * m * m) * smoothstep(.18,.73,n);
    float vein = exp(-11.0 * abs(y + .17)) * pow(m, 3.0);
    vec3 col = vec3(.012,.023,.058) + .026 * vec3(.6,.9,1.9) * n;
    col += mix(mix(vec3(.24,.12,.43), tintA, depth), mix(vec3(.035,.38,.53), tintB, depth), smoothstep(-1.0,.8,p.x + n - .5)) * gas;
    col += mix(vec3(.21,.33,.51), tintC, depth) * vein;
    // The light of the life paths: soft clouds where the paths this Mind has walked most often have their places.
    for (int i = 0; i < 8; i++) {
        vec2 away = p - cloudAt[i].xy;
        float reach = max(cloudAt[i].z, .01);
        col += cloudTint[i] * cloudAt[i].w * exp(-dot(away, away) / (reach * reach)) * (.22 + 1.5 * m * n);
    }
    // Scattered stars. One possible glint at a random location in each cell.
    vec2 st = p * 87.0, cell = floor(st);
    vec2 d = fract(st) - .12 - .76 * vec2(hash21(cell), hash21(cell + 8.0));
    float s = hash21(cell + 19.0);
    float star = exp(-dot(d,d) * 112.0) * pow(s, 13.0);
    col += mix(vec3(.48,.75,1.),vec3(1.,.79,.57),clamp(hash21(cell - 9.0) + (warm - .5) * depth, 0., 1.)) * star * (.39 + band);
    if (s > .997) {
        float spike = exp(-min(abs(d.x),abs(d.y)) * 65.0 - length(d) * 8.0);
        col += vec3(.41,.64,1.) * (spike + .25 * exp(-length(d) * 7.0));
    }
    // Finer detail: dark lanes of dust through the band, glowing knots beside them, and a second, far finer star field.
    float lane = clouds(5.5 * p + 3.0 * m + 21.7);
    col *= 1.0 - .48 * band * smoothstep(.52,.74,lane);
    col += mix(mix(vec3(.52,.2,.42), tintC * 1.5, depth), mix(vec3(.1,.5,.62), tintB * 1.4, depth), smoothstep(.3,.7,n))
         * pow(max(0.0, 1.0 - lane - .36) * 3.0, 2.0) * band * smoothstep(.35,.6,m) * .5;
    vec2 fine = p * 213.0 + 37.0, at = floor(fine);
    vec2 off = fract(fine) - .15 - .7 * vec2(hash21(at + 3.0), hash21(at + 11.0));
    col += mix(vec3(.6,.75,1.), vec3(1.,.88,.72), hash21(at - 5.0)) * exp(-dot(off,off) * 60.0) * pow(hash21(at + 29.0), 22.0) * (.3 + .8 * band);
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
