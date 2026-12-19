import { THREE, clamp, smooth, hsv } from './gfx.js';
import { thash } from './details.js';

const ramp=x=>smooth(clamp(x,0,1));
const ivory=[.92,.92,.96], gold=[1,.88,.74];
const { sin, cos, min, PI }=Math;

// Same 3.2 s curve as the desktop renderer. All grains and strands share
// existing point/line buffers. Only the rim and the corona need sprites.
export function drawHomecoming(scene,b) {
  const t=b.returnT, sky=scene.atmosphere;
  const tint=hsv(b.reality.physics.hue,.56,1), light=tint.map((c,i)=>c*.48+gold[i]*.52);
  const core=scene.view.wobble[0], axis=b.position.clone().sub(core), length=axis.length();
  if(length<.01)return;
  axis.multiplyScalar(1/length);
  const side=(Math.abs(axis.y)<.95 ? new THREE.Vector3(0,1,0) : new THREE.Vector3(1,0,0)).cross(axis).normalize();
  const lift=new THREE.Vector3().crossVectors(axis,side);
  const bend=lift.clone().multiplyScalar(.8).addScaledVector(side,.45*sin(b.phase)).multiplyScalar(min(3.2,.27*length));
  const end=core.clone().addScaledVector(axis,min(1.6,length*.5));
  const path=(p,u)=>p.copy(b.position).lerp(end,u).addScaledVector(bend,4*u*(1-u));
  const dot=(p,d,c,a)=>scene.additiveDots.add(p.x,p.y,p.z,d,...c,a);
  const gather=ramp(t/.34), flight=clamp((t-.3)/.7,0,1), head=flight*flight*(2-flight);
  const gain=gather*ramp((1-t)/.14);
  const bead=path(new THREE.Vector3(),head), p=new THREE.Vector3();
  if(t<.61) {
    const bloom=gather*ramp((.61-t)/.32);
    sky.glow(sky.glass,b.position,3.8+4.8*ramp(t/.61),tint,.44*bloom);
    for(let j=0;j<18;j++) {
      const a=j*2.4+5*gather, r=(1-gather)*1.5*(.68+.48*thash(j,8));
      p.copy(b.position).addScaledVector(side,r*cos(a)).addScaledVector(lift,r*sin(a)).addScaledVector(axis,r*(thash(j,5)-.5));
      dot(p,.18,light,.68*sin(PI*gather));
    }
  }

  const span=min(head,.54);
  if(span>.001) {
    const old=new THREE.Vector3();
    for(let strand=-1;strand<=1;strand+=2) {
      old.copy(bead);
      const c=strand>0?light:tint;
      for(let j=1;j<=32;j++) {
        const q=j/32,a=5*q+3*flight+b.phase,width=strand*.22*sin(PI*q)*ramp(span/.3);
        path(p,head-q*span).addScaledVector(side,width*cos(a)).addScaledVector(lift,width*sin(a));
        scene.additiveLines.add(old.x,old.y,old.z,p.x,p.y,p.z,...c,.76*gain*(1-q));
        old.copy(p);
      }
    }
    for(let j=1;j<=22;j++) {
      const q=j/22,strength=gain*(1-q)**2*ramp(span/.18);
      path(p,head-q*span);
      dot(p,.44-.28*q,tint,.52*strength);
      if(j%3===0)dot(p,.105,ivory,.64*strength);
    }
  }
  const focus=1+.28*sin(PI*flight);
  dot(bead,2.25*focus,tint,.54*gain);
  dot(bead,.94*focus,light,.86*gain);
  scene.dots.add(bead.x,bead.y,bead.z,.33*gain,...ivory,gain);
  sky.glow(sky.corona,bead,2.8*focus,tint,.66*gain,t*84*PI/180);
}
