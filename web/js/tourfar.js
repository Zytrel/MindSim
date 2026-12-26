// The automatic camera and the unknown expanses (see expanses.js): out in the infinity the camera tour flies
// straight to an expanse that is new, stays with it while it is born, and comes back to where it left. Now and
// then it also visits one that has been there for long. Same course as Gui/TourFar.cs.
//
// Started by hand out in the infinity, the tour is a round over the sights there instead: every expanse that has
// arisen, two of the lights of the spiral that small worlds circle, and at the end the great spiral as a whole. At
// each stop a few quiet words say what it is (see sightview.js).
import { THREE, clamp, smooth } from './gfx.js';
const rnd = Math.random;
import { expanseOf } from './expanses.js';
import { buildCosmos } from './infinity.js';

export const FAR_APPROACH = 10, FAR_STAY = 12, FAR_RETURN = 8, FAR_OUT = 150;
/** On a round over the sights the camera moves on a little sooner. */
export const SIGHT_APPROACH = 9, SIGHT_STAY = 9.5;
const ramp = (x) => smooth(clamp(x, 0, 1)), lerp = THREE.MathUtils.lerp;
const place = (a) => expanseOf(a.id).at;
const away = (p, q) => Math.hypot(p.x - q.x, p.y - q.y, p.z - q.z);

/** Something out in the infinity the camera stops at: an expanse that has arisen ('expanse'), a light of the spiral
 *  with its small worlds ('worlds') or the spiral as a whole ('spiral'). */
export function sightOf(a) {
  const e = expanseOf(a.id);
  const label = e.kind === 'nebula' ? { de: 'Ein Nebel in der Ferne', en: 'A nebula in the distance' }
    : e.kind === 'stars' ? { de: 'Eine Sternformation in der Ferne', en: 'A formation of stars in the distance' } : { de: 'Eine Gruppe von Geistern', en: 'A group of minds' };
  return { kind: 'expanse', at: new THREE.Vector3(e.at.x, e.at.y, e.at.z), size: e.size, near: clamp(e.size * 4.4, 105, 190), label, name: e.name, text: e.text, tint: e.tint, arisen: a };
}

/** The light of this arm of the spiral that three small worlds circle (see distantLives in infinity.js). */
function worldsSight(v, arm) {
  const f = (v.scene.cosmos ??= buildCosmos())[arm * 32 + 11 + arm % 3 * 3];
  return { kind: 'worlds', at: f.p.clone(), size: 9, near: 150, label: { de: 'In der Spirale', en: 'In the spiral' }, name: { de: 'Ferne Realitäten', en: 'Distant realities' },
    text: { de: 'Auch um dieses Licht kreisen Realitäten. Jedes Licht hier draußen ist ein Geist wie deiner.', en: 'Realities circle this light, too. Every light out here is a mind like yours.' }, tint: f.tint, arisen: null };
}

const SPIRAL_SIGHT = { kind: 'spiral', at: new THREE.Vector3(), size: 70, near: 390, label: { de: 'Die Unendlichkeit', en: 'The infinity' }, name: { de: 'Die große Spirale', en: 'The great spiral' },
  text: { de: 'Dein Geist und all seine Realitäten sind von hier aus ein einziger Punkt in ihrer Mitte.', en: 'From here your Mind and all its realities are a single point at its centre.' }, tint: [.63, .78, 1], arisen: null };

/** The round over the sights of the infinity: the nearest first, each one from the last, the whole spiral at the end. */
export function startSights(v) {
  const open = v.book.far.arisen.filter((a) => expanseOf(a.id)).map(sightOf);
  const eye = v.scene.camera.position;
  let near = 0;
  for (let arm = 1; arm < 6; arm++) if (away(worldsSight(v, arm).at, eye) < away(worldsSight(v, near).at, eye)) near = arm;
  open.push(worldsSight(v, near), worldsSight(v, (near + 3) % 6));
  const stops = [];
  let from = eye;
  while (open.length) {
    let next = open[0];
    for (const s of open) if (away(s.at, from) < away(next.at, from)) next = s;
    open.splice(open.indexOf(next), 1); stops.push(next); from = next.at;
  }
  stops.push(SPIRAL_SIGHT);
  v.farRound = stops;
  v.manualTour = true; v.idle = 14;
  beginFar(v, v.farRound.shift());
}

/** The round is over: the camera stays where the last stop left it, in the wide view. */
function endSights(v) {
  v.zoomTarget = v.far.near;
  v.far = null; v.farRound = null; v.focusFar = null;
  v.idle = v.tourTime = 0;
  v.manualTour = false;
  document.body.classList.remove('touring');
  v.panels.tourLabel();
}

/** New for the tour: not watched yet, or born while this page is open, and not flown to. */
export function farNew(v, a) {
  return !!expanseOf(a.id) && !v.farShown.has(a) && (!a.seen || v.expanses.born.has(a));
}

/** The next expanse to fly to: a new one first (the nearest to where the camera is), otherwise, if asked, one that was not visited for longest. */
export function nextFar(v, known) {
  const from = v.far ? v.far.at : v.scene.camera.position;
  const fresh = v.book.far.arisen.filter((a) => farNew(v, a)).sort((a, b) => away(place(a), from) - away(place(b), from))[0];
  if (fresh || !known) return fresh ?? null;
  const old = v.book.far.arisen.filter((a) => expanseOf(a.id));
  if (!old.length) return null;
  if (old.every((a) => v.farShown.has(a))) v.farShown.clear();
  const open = old.filter((a) => !v.farShown.has(a));
  return open[Math.floor(rnd() * open.length)];
}

/** A flight begins from the pose the camera has now. The first one of a row remembers where to come back to. */
export function beginFar(v, to) {
  // What is flown to: a sight, or an expanse that has arisen.
  const s = to.kind ? to : sightOf(to), a = s.arisen, before = v.far, touring = v.tourTime > 0, round = !!v.farRound, spiral = s.kind === 'spiral';
  const far = {
    sight: s, visit: a, at: s.at, time: 0,
    fromTarget: before ? before.at.clone() : (touring ? v.tourGoal() : v.camTarget).clone(),
    fromZoom: before ? before.near : touring ? v.zoomTarget : v.distance,
    fromPitch: v.pitchGoal, fromYaw: v.yawGoal,
    near: s.near,
    approach: round && !spiral ? SIGHT_APPROACH : FAR_APPROACH, stay: round && !spiral ? SIGHT_STAY : FAR_STAY,
    // The spiral as a whole is seen from a little higher up, after a slow quarter turn.
    pitch: spiral ? .6 : .24,
    spin: before ? before.spin : rnd() < .5 ? 1 : -1,
  };
  far.homeTarget = before ? before.homeTarget : far.fromTarget.clone();
  far.homeZoom = before ? before.homeZoom : far.fromZoom;
  far.homePitch = before ? before.homePitch : far.fromPitch;
  if (!before) {
    v.zoomSpeed = v.yawSpeed = v.pitchSpeed = 0;
    v.zoomByHand = false;
  }
  if (a) v.farShown.add(a);
  // The camera comes to rest outside, a little beside the line to the Mind, so that the centre does not shine through the expanse.
  const delta = Math.atan2(s.at.x, s.at.z) + .55 * far.spin - far.fromYaw;
  far.turn = spiral ? .8 * far.spin : Math.atan2(Math.sin(delta), Math.cos(delta));
  v.far = far;
}

/** True while the tour is on its way to an expanse or with it (it is born only when the camera has nearly arrived). */
export function farAwaited(v, a) {
  return v.touring && !a.seen && !v.expanses.born.has(a) && !(v.far?.visit === a && v.far.time >= v.far.approach * .6);
}

/** One step of the running flight. False once the camera is back and the tour goes on from where it left. */
export function updateFar(v, dt) {
  let far = v.far;
  far.time += dt;
  if (far.time >= far.approach + far.stay && far.time - dt < far.approach + far.stay) {
    // A round over the sights goes on to its next stop and ends with the last one.
    if (v.farRound?.length) { beginFar(v, v.farRound.shift()); far = v.far; }
    else if (v.farRound) { endSights(v); return true; }
    else {
      // Otherwise the camera goes on to the next new expanse, if there is one, and only then back.
      const next = nextFar(v, false);
      if (next) { beginFar(v, next); far = v.far; }
    }
  }
  const there = ramp(far.time / far.approach), back = ramp((far.time - far.approach - far.stay) / FAR_RETURN);
  const zoom = lerp(Math.log(far.fromZoom), Math.log(far.near), there);
  v.zoomTarget = Math.exp(lerp(zoom, Math.log(far.homeZoom), back));
  v.yawGoal = far.fromYaw + far.turn * there + far.spin * .013 * far.time;
  v.pitchGoal = lerp(lerp(far.fromPitch, far.pitch, there), far.homePitch, back);
  if (far.time < far.approach + far.stay + FAR_RETURN) return true;
  // The tour goes on from where it left, turned the way the camera has turned meanwhile.
  v.initialYaw += v.yawGoal - far.fromYaw;
  v.far = null;
  return false;
}

/** Where the running flight goes. */
export function farPlace(v) {
  return v.far.at.clone();
}

export function farTarget(v) {
  const far = v.far, there = ramp(far.time / far.approach), back = ramp((far.time - far.approach - far.stay) / FAR_RETURN);
  return (v.tourTarget ??= new THREE.Vector3()).copy(far.fromTarget).lerp(far.at, there).lerp(far.homeTarget, back);
}
