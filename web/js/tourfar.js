// The automatic camera and the unknown expanses (see expanses.js): out in the infinity the camera tour flies
// straight to an expanse that is new, stays with it while it is born, and comes back to where it left. Now and
// then it also visits one that has been there for long. Same course as Gui/TourFar.cs.
import { THREE, clamp, smooth } from './gfx.js';
const rnd = Math.random;
import { expanseOf } from './expanses.js';

export const FAR_APPROACH = 10, FAR_STAY = 12, FAR_RETURN = 8, FAR_OUT = 150;
const ramp = (x) => smooth(clamp(x, 0, 1)), lerp = THREE.MathUtils.lerp;
const place = (a) => expanseOf(a.id).at;

/** New for the tour: not watched yet, or born while this page is open, and not flown to. */
export function farNew(v, a) {
  return !!expanseOf(a.id) && !v.farShown.has(a) && (!a.seen || v.expanses.born.has(a));
}

/** The next expanse to fly to: a new one first (the nearest to where the camera is), otherwise, if asked, one that was not visited for longest. */
export function nextFar(v, known) {
  const from = v.far ? place(v.far.visit) : v.scene.camera.position;
  const away = (a) => Math.hypot(place(a).x - from.x, place(a).y - from.y, place(a).z - from.z);
  const fresh = v.book.far.arisen.filter((a) => farNew(v, a)).sort((a, b) => away(a) - away(b))[0];
  if (fresh || !known) return fresh ?? null;
  const old = v.book.far.arisen.filter((a) => expanseOf(a.id));
  if (!old.length) return null;
  if (old.every((a) => v.farShown.has(a))) v.farShown.clear();
  const open = old.filter((a) => !v.farShown.has(a));
  return open[Math.floor(rnd() * open.length)];
}

/** A flight begins from the pose the camera has now. The first one of a row remembers where to come back to. */
export function beginFar(v, a) {
  const e = expanseOf(a.id), before = v.far, touring = v.tourTime > 0;
  const far = {
    visit: a, time: 0,
    fromTarget: before ? new THREE.Vector3(place(before.visit).x, place(before.visit).y, place(before.visit).z) : (touring ? v.tourGoal() : v.camTarget).clone(),
    fromZoom: before ? before.near : touring ? v.zoomTarget : v.distance,
    fromPitch: v.pitchGoal, fromYaw: v.yawGoal,
    near: clamp(e.size * 4.4, 105, 190),
    spin: before ? before.spin : rnd() < .5 ? 1 : -1,
  };
  far.homeTarget = before ? before.homeTarget : far.fromTarget.clone();
  far.homeZoom = before ? before.homeZoom : far.fromZoom;
  far.homePitch = before ? before.homePitch : far.fromPitch;
  if (!before) {
    v.zoomSpeed = v.yawSpeed = v.pitchSpeed = 0;
    v.zoomByHand = false;
  }
  v.farShown.add(a);
  // The camera comes to rest outside, a little beside the line to the Mind, so that the centre does not shine through the expanse.
  const delta = Math.atan2(e.at.x, e.at.z) + .55 * far.spin - far.fromYaw;
  far.turn = Math.atan2(Math.sin(delta), Math.cos(delta));
  v.far = far;
}

/** True while the tour is on its way to an expanse or with it (it is born only when the camera has nearly arrived). */
export function farAwaited(v, a) {
  return v.touring && !a.seen && !v.expanses.born.has(a) && !(v.far?.visit === a && v.far.time >= FAR_APPROACH * .6);
}

export function updateFar(v, dt) {
  let far = v.far;
  far.time += dt;
  // After its stay the camera goes on to the next new expanse, if there is one, and only then back.
  if (far.time >= FAR_APPROACH + FAR_STAY && far.time - dt < FAR_APPROACH + FAR_STAY) {
    const next = nextFar(v, false);
    if (next) { beginFar(v, next); far = v.far; }
  }
  const there = ramp(far.time / FAR_APPROACH), back = ramp((far.time - FAR_APPROACH - FAR_STAY) / FAR_RETURN);
  const zoom = lerp(Math.log(far.fromZoom), Math.log(far.near), there);
  v.zoomTarget = Math.exp(lerp(zoom, Math.log(far.homeZoom), back));
  v.yawGoal = far.fromYaw + far.turn * there + far.spin * .013 * far.time;
  v.pitchGoal = lerp(lerp(far.fromPitch, .24, there), far.homePitch, back);
  if (far.time < FAR_APPROACH + FAR_STAY + FAR_RETURN) return;
  // The tour goes on from where it left, turned the way the camera has turned meanwhile.
  v.initialYaw += v.yawGoal - far.fromYaw;
  v.far = null;
}

/** Where the expanse of the running flight lies. */
export function farPlace(v) {
  const at = place(v.far.visit);
  return new THREE.Vector3(at.x, at.y, at.z);
}

export function farTarget(v) {
  const far = v.far, there = ramp(far.time / FAR_APPROACH), back = ramp((far.time - FAR_APPROACH - FAR_STAY) / FAR_RETURN);
  const at = place(far.visit);
  return (v.tourTarget ??= new THREE.Vector3()).copy(far.fromTarget).lerp(v.farPoint.set(at.x, at.y, at.z), there).lerp(far.homeTarget, back);
}
