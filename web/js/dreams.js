import motifs from '../dreams.json' with { type: 'json' };
import { THREE, clamp, smooth } from './gfx.js';
import { State, MAX_POINTS } from './model.js';

const IVORY = [.92, .92, .96];
import { cryptic } from './lang.js';
import { madePaths, pointsOf } from './abilities.js';
import { draft } from './gallery.js';

const reduced = matchMedia('(prefers-reduced-motion: reduce)');

// Use the same language-independent source in both renderers. More specific
// phrases win, e.g. "love letter" before "letter". The echo is not the event.
const cues = Object.values(motifs).flatMap(shape => [
  ...shape.words, ...(shape.glyphs ?? []).map(cryptic)
].map(word => ({ token: ' ' + word + ' ', shape }))).sort((a, b) => b.token.length - a.token.length);
const pictures = new Map();

/** The symbol that belongs to a line: the one it names, or the one its words point to. Undefined if it has none of its own. */
// Abilities of the Mind (see abilities.js): pictures imagined from two symbols, and figures of a new kind.
const composedShapes = new Map();
function composed(id) {
  if (composedShapes.has(id)) return composedShapes.get(id);
  let shape = null;
  const plus = id.indexOf('+'), a = plus > 0 ? motifs[id.slice(0, plus)] : null, b = plus > 0 ? motifs[id.slice(plus + 1)] : null;
  if (a && b) {
    // Both symbols, smaller, leaning on each other: the first up on the left, the second down on the right.
    const place = (p, dx, dy) => p.map((c, k) => Math.round(c * .62) + (k % 2 === 0 ? dx : dy));
    const thin = (p) => { const q = []; for (let k = 0; k < p.length / 2 && q.length < 36; k += 2) q.push(p[k * 2], p[k * 2 + 1]); return q; };
    shape = { words: [], paths: [...a.paths.map((p) => place(p, -3, 3)), ...b.paths.map((p) => place(p, 3, -3))],
      points: [...thin(place(a.points, -3, 3)), ...thin(place(b.points, 3, -3))] };
  } else if (id.startsWith('made:') && /^\d+$/.test(id.slice(5))) {
    const paths = madePaths(Number(id.slice(5)));
    shape = { words: [], paths, points: pointsOf(paths) };
  }
  composedShapes.set(id, shape);
  return shape;
}

function symbol(reality, event) {
  if (event.text.motif && motifs[event.text.motif]) return motifs[event.text.motif];
  if (event.text.motif && (event.text.motif.includes('+') || event.text.motif.startsWith('made:'))) { const joined = composed(event.text.motif); if (joined) return joined; }
  const text = event.text.en;
  if (!pictures.has(text)) {
    const outcome = reality.alien ? text : text.split(' (', 1)[0].toLowerCase();
    const line = ' ' + outcome + ' ';
    pictures.set(text, cues.find(cue => line.includes(cue.token))?.shape);
  }
  return pictures.get(text);
}

// A symbol as the hand of an age draws it (see ages.js): made once for every life and step of its hand.
const HAND_STEPS = 12;
const agedShapes = new Map();

/**
 * A picture as a life of this age shows it: a baby only scribbles (the longest strokes, off their place and
 * wobbly), a child draws clumsily, in youth the hand is nearly sure, and from adulthood on the picture is as it
 * is. The hand is the one of the gallery (see draft in gallery.js), and every life has its own.
 */
function aged(shape, hand, life) {
  const step = Math.round(clamp(hand, 0, 1) * HAND_STEPS);
  if (step >= HAND_STEPS) return shape;
  let own = agedShapes.get(shape);
  if (!own) agedShapes.set(shape, own = new Map());
  const key = life + '#' + step;
  if (own.has(key)) return own.get(key);
  if (own.size > 400) own.clear();
  const paths = [];
  for (const { points, ink } of draft(shape.paths, symbolNames.get(shape) ?? '', life, step / HAND_STEPS)) {
    if (ink < .5) continue;
    const stroke = [];
    for (let j = 0; j + 1 < points.length; j += 2) {
      const x = Math.round(clamp(points[j], -9, 9)), y = Math.round(clamp(points[j + 1], -9, 9));
      if (stroke.length >= 2 && stroke[stroke.length - 2] === x && stroke[stroke.length - 1] === y) continue;
      stroke.push(x, y);
    }
    paths.push(stroke);
  }
  // The points of light sit where an unpractised hand puts them: on the corners and the middles of long lines.
  const made = { ...shape, paths, points: pointsOf(paths) };
  own.set(key, made);
  return made;
}

/**
 * The picture of a moment. A living reality shows it with the hand of its age (see aged); the Afterglow and the
 * book, which know no age, show it as it is.
 */
export function picture(reality, event) {
  const shape = symbol(reality, event) ?? (reality.alien ? motifs.alien : event.good ? motifs.bloom : motifs.moon);
  const hand = reality.alien ? 1 : reality.drawingHand ?? 1;
  return hand < 1 ? aged(shape, hand, reality.lifeId ?? 0) : shape;
}

const symbolNames = new Map(Object.entries(motifs).map(([name, shape]) => [shape, name]));
/** The name of the symbol a line shows, for the book of discoveries. Null where the line has no symbol of its own (it then shows a bloom or a moon). */
export const symbolOf = (reality, event) => {
  const shape = symbol(reality, event);
  if (!shape) return null;
  if (symbolNames.has(shape)) return symbolNames.get(shape);
  // A picture imagined from two symbols counts as its first (the one the moment itself had); a figure of a new kind has no name.
  const id = event.text.motif ?? '', plus = id.indexOf('+');
  return plus > 0 && motifs[id.slice(0, plus)] ? id.slice(0, plus) : null;
};
/** The strokes of a symbol by its name (a 20 by 20 sheet, y pointing up), or null. */
export const symbolPaths = (name) => motifs[name]?.paths ?? null;

// One short gesture for a strong new event, even when several arrive in a single frame.
export function updateFigure(b, dt) {
  const life = b.reality, events = life.moments;
  b.figureAge += dt;
  if (b.figureAge >= 4.4) b.figureFade = 0;
  if (life.state !== State.Awake) b.figureFade = Math.max(0, b.figureFade - dt * 2);
  if (b.seenMoments === events.length) return;
  let strongest = events[b.seenMoments];
  for (let j = b.seenMoments + 1; j < events.length; j++)
    if (events[j].strength > strongest.strength) strongest = events[j];
  b.seenMoments = events.length;
  if (life.state !== State.Awake || b.figureAge < 12 || strongest.strength < .73 || reduced.matches) return;
  b.figure = picture(life, strongest).points;
  b.figureAge = 0;
  b.figureFade = 1;
}

// Camera basis columns orient the shallow curve of the motif. The particle physics keeps running.
const point = new THREE.Vector3(), target = new THREE.Vector3();
export function drawParticles(scene, b) {
  const i = b.reality, P = b.position, age = b.figureAge;
  const dot = i.hasPhases && i.phase === 0 ? .09 : .12;
  const active = age < 4.4 && b.figureFade > 0;
  // Briefly reprise the departing life’s silhouette as the new orbit clears the Mind.
  const inherited = !b.returning && b.heirloom && b.rebirth > 4 && !reduced.matches;
  const last = inherited ? picture(i,b.heirloom) :
    b.returning && !b.bluescreen && i.moments.length ? picture(i,i.moments[i.peak]) : null;
  const gather = inherited ? smooth(clamp((b.rebirth-4)/.94,0,1))*smooth(clamp((7-b.rebirth)/1.28,0,1)) :
    last ? smooth(clamp(b.returnT/.17,0,1)) : 0;
  if (last && gather>.5) {
    const at=(p,x,y)=>p.set(.118*x,.118*y,.34).applyQuaternion(scene.camera.quaternion).multiplyScalar(b.size).add(P);
    for(const path of last.paths) {
      at(point,path[0],path[1]);
      for(let j=2;j<path.length;j+=2) {
        at(target,path[j],path[j+1]);
        scene.additiveLines.add(point.x,point.y,point.z,target.x,target.y,target.z,.92,.92,.96,.48*(2*gather-1)*b.size);
        point.copy(target);
      }
    }
  }
  // A shared sway keeps the silhouette intact. A smaller wave travels across it.
  const beat = active ? age * 2.85 + b.phase : 0;
  const angle = .12 * Math.sin(beat);
  const c = Math.cos(angle), s = Math.sin(angle);
  const drift = .085 * Math.sin(beat * .75);
  const lift = .24 + .06 * Math.cos(beat * 1.5);
  const spacing = .088 + .003 * Math.sin(beat);
  for (let k = 0; k < MAX_POINTS; k++) {
    let scale = clamp(b.grown - k, 0, 1);
    if (scale <= .02) continue;
    const tint = scene.particleColor(b, k);
    if (scale < 1) for (let c = 0; c < 3; c++) tint[c] += (IVORY[c] - tint[c]) * .6 * (1 - scale);   // a point that is just appearing glows pale
    point.fromArray(b.particles, k * 3);
    if (active && k * 2 < b.figure.length) {
      const t = age - .045 * (k % 5);
      const blend = smooth(clamp(t / 1.08, 0, 1)) * smooth(clamp((4.2 - t) / 1.28, 0, 1)) * b.figureFade;
      const x = spacing * b.figure[k*2], y = spacing * b.figure[k*2+1];
      const wave = beat * 1.55 - 3.1*x + .75*y;
      const z = .34 - .22*(x*x+y*y) + .09*Math.cos(wave);
      target.set(drift + c*x - s*y, lift + s*x + c*y + .058*Math.sin(wave), z).applyQuaternion(scene.camera.quaternion);
      point.lerp(target, blend);
      for (let channel = 0; channel < 3; channel++) tint[channel] += (.95 - tint[channel]) * .28 * blend * b.light;
    }
    if (last) {
      if (k*2 < last.points.length) {
        target.set(.118*last.points[2*k],.118*last.points[2*k+1],.34).applyQuaternion(scene.camera.quaternion);
        point.lerp(target,gather);
        for(let c=0;c<3;c++) tint[c]+=((1-.13*c)-tint[c])*.68*gather;
        scale*=1+.28*gather;
      } else scale*=1-gather;
    }
    if(scale<=.02)continue;
    point.multiplyScalar(b.size).add(P);
    drawParticle(scene, b, k, point, dot * b.size * scale, tint, active && k * 2 < b.figure.length, gather);
  }
}

// Each particle looks like the ones in the thesis pictures: a pale, bright core, a soft glow in its own color,
// and a short fading trail behind it along its way (no trail while it sleeps or forms a picture).
const pale = [0, 0, 0];
function drawParticle(scene, b, k, p, d, tint, inFigure, gather) {
  const light = b.light, v = b.velocity, s = b.size;
  for (let c = 0; c < 3; c++) pale[c] = tint[c] + (Math.max(tint[0], tint[1], tint[2]) - tint[c]) * .62;
  scene.additiveDots.add(p.x, p.y, p.z, d * 5.5, tint[0], tint[1], tint[2], .3 * (.45 + .55 * light));
  const trail = inFigure || b.returning ? 0 : (1 - b.sleep)*(1-gather);
  if (trail > .05) {
    const vx = v[k * 3], vy = v[k * 3 + 1], vz = v[k * 3 + 2];
    for (let j = 7; j >= 1; j--) {
      const back = j * .022 * s;
      scene.dots.add(p.x - vx * back, p.y - vy * back, p.z - vz * back, d * (1 - j * .09), tint[0], tint[1], tint[2], trail * (.35 - j * .04));
    }
  }
  scene.dots.add(p.x, p.y, p.z, d, pale[0], pale[1], pale[2], 1);
}

// Begin with the strongest impression. Then revisit the recent past in reverse.
function dreamAt(b, step) {
  const { moments, peak, recalled } = b.reality, n = moments.length;
  // Memory, an ability of the Mind: the first dream of this sleep is of an earlier life (see abilities.js).
  if (recalled && (step === 0 || n === 0)) return recalled;
  return moments[step === 0 ? peak : n - 1 - (step - 1) % n];
}

export function updateDream(b, dt) {
  b.dreamTime = b.sleep > 0 ? (b.dreamTime ?? 0) + dt : 0;
  // Match the desktop's five-second dream followed by six quiet seconds.
  const elapsed = b.dreamTime - (.7 + .65 * b.phase);
  const at = elapsed % 11;
  b.dreamLight = smooth(clamp(Math.min(at, 5 - at) / 1.25, 0, 1));
  b.dream = b.dreamLight > 0 && (b.reality.moments.length || b.reality.recalled) ? dreamAt(b, Math.floor(elapsed / 11)) : null;
}

export function drawDream(scene, b, radius) {
  if (!b.dream || scene.view.remote > 90 || b.returning) return;
  const alpha = .46 * b.dreamLight * b.sleep * smooth(clamp((90 - scene.view.remote) / 55, 0, 1));
  if (alpha < .01) return;
  const t = b.dreamTime;
  const axis = i => new THREE.Vector3().setFromMatrixColumn(scene.camera.matrixWorld, i);
  const right = axis(0), up = axis(1);
  const center = b.position.clone().addScaledVector(up, radius * (.21 + .035 * Math.sin(t * 1.3))).addScaledVector(axis(2), radius * .24);
  const event = b.dream, shape = picture(b.reality, event);
  const tint = event.good ? [1,.86,.61] : [.61,.8,1];
  const scale = .76 * radius * (.061 + .009 * event.strength) * (1 + .045 * Math.sin(t + b.phase));
  const p = new THREE.Vector3(), prev = new THREE.Vector3();
  for (const path of shape.paths) {
    for (let j = 0; j < path.length; j += 2) {
      const x = path[j], y = path[j + 1];
      p.copy(center).addScaledVector(right, scale * (x + .24 * Math.sin(.94*t + y*.38))).addScaledVector(up, scale * (y + .22 * Math.cos(t + x*.41)));
      if (j) scene.additiveLines.add(prev.x,prev.y,prev.z,p.x,p.y,p.z,...tint,.88*alpha);
      if (!j || x !== path[0] || y !== path[1]) {
        const size = scale * (1.9 + .48 * Math.sin(2*t+x+y));
        scene.additiveDots.add(p.x,p.y,p.z,size,...tint,alpha);
        scene.additiveDots.add(p.x,p.y,p.z,size*.49,1,1,1,alpha);
      }
      prev.copy(p);
    }
  }
}
