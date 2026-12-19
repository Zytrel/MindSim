import { THREE, clamp, rand, smooth } from './gfx.js';

const ramp=x=>smooth(clamp(x,0,1));
const gold=[1,172/255,54/255], red=[1,56/255,86/255];
const honey=[1,237/255,173/255], peach=[1,141/255,119/255];

export function emitSparks(view,b,radius,good) {
  // A newly born reality can still be inside the Mind.
  if(b.size<=0 || b.position.distanceToSquared(view.wobble[0])<25)return;
  for(let k=0;k<11;k++) {
    const d=new THREE.Vector3(rand(-1,1),rand(-1,1),rand(-1,1)).normalize();
    const turn=k%2===0 ? .86 : -.86;
    view.sparks.push({
      origin:b.position.clone().addScaledVector(d,radius*b.size),
      drift:new THREE.Vector3(-d.z*turn,good ? .46 : -.46,d.x*turn),
      size:.72+.036*(k*7%11), velocity:d.multiplyScalar(rand(1.35,3.5)),
      start:view.viewTime+.011*k, duration:rand(.9,1.42), good
    });
  }
}

// Reuse one vector and the existing light batch. Sampling the path at past
// times keeps the wake smooth even if the frame rate varies.
const p=new THREE.Vector3(), toMind=new THREE.Vector3(), ray=new THREE.Vector3();
function place(f,t) {
  p.copy(f.origin).addScaledVector(f.velocity,t/(1+.85*t)).addScaledVector(f.drift,t*t/(.6+t));
}

export function drawSparks(scene) {
  const {view,camera,additiveDots:lights}=scene;
  const eye=camera.matrixWorldInverse.elements;
  toMind.subVectors(view.wobble[0],camera.position);
  const inner=3.25*view.mindScale;
  for(const f of view.sparks) {
    const t=view.viewTime-f.start;
    if(t<=0)continue;
    const u=t/f.duration;
    place(f,t);
    const depth=-(eye[2]*p.x+eye[6]*p.y+eye[10]*p.z+eye[14]);
    if(depth<=1)continue;
    let light=.77*ramp(t/.13)*ramp((1-u)/.72)*ramp((depth-1)/3);
    // Fade the entire wake as it crosses the Mind, even in the foreground.
    ray.subVectors(p,camera.position);
    const projection=toMind.dot(ray)/ray.lengthSq();
    if(projection>0 && inner>0){
      const offset=ray.multiplyScalar(projection).distanceTo(toMind);
      light*=ramp((offset-inner-.38*projection)/1.2);
    }
    if(light<.006)continue;
    const glint=ramp(1-Math.abs(u-(.24+.9*(f.size-.72)))/.16);
    const size=f.size*(1-.38*u+.13*glint);
    const tint=f.good?gold:red, core=f.good?honey:peach;
    lights.add(p.x,p.y,p.z,.39*size,tint[0],tint[1],tint[2],light*(.17+.07*glint));
    lights.add(p.x,p.y,p.z,.19*size,tint[0],tint[1],tint[2],light*.46);
    lights.add(p.x,p.y,p.z,.101*size,core[0],core[1],core[2],light*(.83+.17*glint));
    const trail=light*ramp((54-depth)/20), detail=ramp((34-depth)/16), span=Math.min(.11,t);
    for(let j=1;j<=7;j++){
      const v=j/8, a=(1-v)*trail*.42*(j%2===0?1:detail);
      if(a<.005)continue;
      place(f,t-span*v);
      lights.add(p.x,p.y,p.z,(.125-.065*v)*size,tint[0],tint[1],tint[2],a);
    }
  }
}
