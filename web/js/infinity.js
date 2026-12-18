import { THREE, clamp, smooth } from './gfx.js';
import { thash } from './details.js';

// Same geometry as Gui/Infinity.cs. The outer lights are scenery, independent of the model.
function buildCosmos() {
  const fibers = [];
  for (let arm = 0; arm < 6; arm++) {
    let prev = new THREE.Vector3();
    for (let j = 0; j < 32; j++) {
      const id = arm*32+j, r = 43+6.6*j, a = arm*Math.PI/3 + r*.013 + .12*Math.sin(j*.37+arm);
      const scatter = n => thash(id,n)-.5;
      const p = new THREE.Vector3(r*Math.cos(a)+14*scatter(1), r*(.14*Math.sin(a*2+arm*.4)-.13*Math.sin(a)-.05*Math.cos(a))+14*scatter(2),r*Math.sin(a)+14*scatter(3));
      const tone = .5+.48*Math.sin(a*2+arm);
      const tint = thash(id,4)>.82 ? [1,.84,.60] : [.44+.45*tone,.74-.15*tone,1];
      const dust = [];
      for (let k=0;k<36;k++) {
        const spread = (9+52*thash(id,5+k)**3)*(.65+r/260);
        dust.push(prev.clone().lerp(p,thash(id,50+k)).addScaledVector(new THREE.Vector3(scatter(100+k),scatter(150+k),scatter(200+k)),spread));
      }
      fibers.push({prev,p,tint,dust,r,size:.62+1.6*thash(id,6)**3});
      prev=p;
    }
  }
  return fibers;
}

export function drawInfinity(scene) {
  const {distance,viewTime:t} = scene.view;
  if (distance<=96) return;
  const sky=scene.atmosphere, dots=scene.additiveDots;
  scene.cosmos ??= buildCosmos();
  for (const [id,f] of scene.cosmos.entries()) {
    const fade=smooth(clamp((distance-70-f.r*.8)/106,0,1));
    if (fade<.01) continue;
    const pulse=(.5+.5*Math.cos((t*.11-id*.073)*2*Math.PI))**8;
    const light=fade*(.69+.14*Math.sin(t*.72+id*3.1)+.16*pulse);
    const {prev,p,tint,size}=f;
    scene.additiveLines.add(prev.x,prev.y,prev.z,p.x,p.y,p.z,...tint,fade*(.135+.21*pulse));
    for (const q of f.dust) dots.add(q.x,q.y,q.z,.65,...tint,.56*fade);
    if (size>1.3) sky.glow(sky.mist,p,52,tint,.06*fade);
    sky.glow(sky.corona,p,8.6*size,tint,light,(id*33+t)*Math.PI/180);
    dots.add(p.x,p.y,p.z,5.7*size,...tint,light);
    dots.add(p.x,p.y,p.z,2*size,1,.97,.94,light);
  }
}
