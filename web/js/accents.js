import { THREE, clamp, smooth, hsv } from './gfx.js';
import { thash } from './details.js';

const aqua=[.44,.88,.87], gold=[1,.88,.74], violet=[.97,.66,1], ivory=[.92,.92,.96];
const ramp=x=>smooth(clamp(x,0,1));
const {sin,cos,PI}=Math;

// Geometry in the camera plane, using the existing point and line batches.
export function drawAccents(scene) {
  const v=scene.view, t=v.viewTime;
  if (!v.introDone) return;
  if (v.distance>145) {
    for(const b of v.bubbles.values()) b.shadow=0;
    return;
  }
  const cam=scene.camera, core=v.wobble[0], sky=scene.atmosphere;
  const right=new THREE.Vector3().setFromMatrixColumn(cam.matrixWorld,0);
  const up=new THREE.Vector3().setFromMatrixColumn(cam.matrixWorld,1);
  const front=new THREE.Vector3().setFromMatrixColumn(cam.matrixWorld,2);
  const local=p=>p.clone().applyMatrix4(cam.matrixWorldInverse);
  const center=local(core), coreDepth=-center.z, lenses=[];
  const point=(p,size,color,a)=>scene.additiveDots.add(p.x,p.y,p.z,size,...color,a);
  const line=(a,b,color,alpha)=>scene.additiveLines.add(a.x,a.y,a.z,b.x,b.y,b.z,...color,alpha);
  function trailLight(from,to,u,tint) {
    if(u<=0 || u>=1)return;
    const gain=ramp(u*6)*ramp((1-u)*6);
    for(let j=0;j<12;j++) {
      const k=1-j/12, p=from.clone().lerp(to,ramp(u-.009*j));
      point(p,.08+.25*k,tint,gain*k*.7);
      if(!j)point(p,1.3,tint,gain*.46);
    }
  }
  if(v.visitor && !v.visitor.returning)trailLight(v.visitor.position,core,v.homeProgress,ivory);
  const shimmer=t%300-286;
  if(shimmer>0 && v.distance>65)
    sky.glow(sky.corona,core,19+v.distance*.14,aqua,.52*sin(PI*shimmer/14));
  if (v.duet && t-v.duetStart<6) {
    const pulse=(.5-.5*cos((t-v.duetStart)*PI))**2;
    for(const i of v.duet) {
      const p=v.ballPos(i);
      sky.glow(sky.glass,p,(i===0?8:6)+pulse*2,aqua,.52*pulse);
      sky.glow(sky.corona,p,17,aqua,.34*pulse);
    }
  }
  for(const b of v.bubbles.values()) {
    b.shadow=0;
    if(b.bluescreen)continue;
    const p=b.position;
    if(b.returning)continue;
    if(shimmer>0 && b.size>.8)
      trailLight(core,p,(shimmer-b.phase)/7,hsv(b.reality.physics.hue,.4,1));
    if(b.rebirth>=0) {
      const glow=ramp((b.rebirth-2.25)/.85)*ramp((6.8-b.rebirth)/2.5), tint=hsv(b.inherited,.57,1);
      sky.glow(sky.glass,core,6.7,tint,glow);
      sky.glow(sky.corona,core,19,tint,.6*glow);
      point(p,4,tint,.8*glow);
    }
    const r=1.5*b.size, q=local(p), depth=-q.z;
    if(depth<.5 || b.size<.5)continue;
    const at=(a,size)=>p.clone().addScaledVector(right,size*cos(a)).addScaledVector(up,size*sin(a));
    if(b.reality.premonition || b.thoughtFlash>0) {
      const energy=b.reality.premonition ? 1 : b.thoughtFlash;
      const anchor=at(.81*t+b.phase,.95*r).addScaledVector(front,.35*r);
      let prev;
      for(let k=0;k<=32;k++){
        const a=2*PI*k/32, open=(1-energy)*.62;
        const knot=anchor.clone().addScaledVector(right,r*(.135*sin(a)+open*cos(a)))
          .addScaledVector(up,r*(.079*sin(2*a)+open*sin(a)));
        if(k)line(prev,knot,aqua,.85*energy);
        prev=knot;
      }
      point(anchor,.65*r,aqua,.55*energy);
      if(b.thoughtFlash>0)point(p.clone().lerp(anchor,b.thoughtFlash),.62*r,ivory,b.thoughtFlash);
    }
    // A band of angular signs travels across the near face of an alien world.
    const pass=(t+b.phase*10)%68;
    if(b.reality.alien && pass<9) {
      for(let k=0;k<8;k++) {
        const a=k*.29-1+pass*.115-.52;
        const base=p.clone().addScaledVector(right,r*sin(a)).addScaledVector(front,r*cos(a)).addScaledVector(up,r*(.32+.13*sin(a)));
        const axis=right.clone().multiplyScalar(cos(a)).addScaledVector(front,-sin(a));
        const alpha=.81*ramp(pass/2)*ramp((9-pass)/2)*Math.max(0,cos(a)), ink=[.79,.74,1];
        const top=base.clone().addScaledVector(up,.088*r), foot=base.clone().addScaledVector(up,-.088*r);
        line(top,foot,ink,alpha);
        line(foot,base.clone().addScaledVector(axis,r*.07),ink,alpha);
        line(thash(k,9)<.5 ? top : foot,base.clone().addScaledVector(axis,-r*.076),ink,alpha);
      }
    }
    if(coreDepth>depth+2) {
      const d=Math.hypot(q.x-center.x*depth/coreDepth,q.y-center.y*depth/coreDepth);
      b.shadow=.95*ramp((r+2*depth/coreDepth-d)/(1.25*r))*ramp((coreDepth-depth-2)/2);
      if(b.shadow>.01)sky.glow(sky.glass,p,3.16*r,gold,b.shadow);
    }
    // Spectral highlights at the two intersections of projected rims.
    for(const other of lenses) {
      const dx=other.x*depth-q.x,dy=other.y*depth-q.y, d=Math.hypot(dx,dy), radius=other.r*depth;
      if(d>=r+radius || d<=Math.abs(r-radius)+.001)continue;
      const a=Math.atan2(dy,dx), da=Math.acos(clamp((d*d+r*r-radius*radius)/(2*r*d),-1,1));
      const amount=.6*sin(da)*ramp((r+radius-d)/.45);
      for(let sign=-1;sign<=1;sign+=2) {
        const angle=a+sign*da;
        point(at(angle,r*.975),.34,aqua,amount);
        point(at(angle,r*1.03),.27,violet,amount);
      }
    }
    lenses.push({x:q.x/depth,y:q.y/depth,r:r/depth});
  }
}
