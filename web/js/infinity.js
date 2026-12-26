import { THREE, clamp, smooth, hsv } from './gfx.js';
import { thash } from './details.js';

// Same geometry as Gui/Infinity.cs. The outer lights are scenery, independent of the model.
export function buildCosmos() {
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
  const {remote:distance,viewTime:t} = scene.view;
  if (distance<=96) return;
  const sky=scene.atmosphere, dots=scene.additiveDots;
  scene.cosmos ??= buildCosmos();
  if(scene.view.lookBack>.002)drawLookBack(scene);
  // What has arisen far out from the experiences of the Mind (see expanseview.js).
  scene.view.expanses?.draw(scene,new THREE.Vector3().setFromMatrixColumn(scene.camera.matrixWorld,0),new THREE.Vector3().setFromMatrixColumn(scene.camera.matrixWorld,1));
  distantLives(scene,t,smooth(clamp((distance-114)/136,0,1)));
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

// Reuse the real orbital planes. Rotate the last point back a little for each segment.
const axis=new THREE.Vector3(),step=new THREE.Quaternion(),point=new THREE.Vector3();
function drawLookBack(scene){
  const {wobble,bubbles,lookBack,viewTime}=scene.view,sky=scene.atmosphere;
  sky.glow(sky.pearl,wobble[0],11,[1,.79,.53],.82*lookBack,viewTime*Math.PI/90);
  for(const b of bubbles.values()){
    if(b.returning || b.size<=.01)continue;
    const amount=lookBack*b.size*smooth(clamp((b.position.length()-3)/3,0,1));
    const tint=hsv(b.reality.physics.hue,.46,1),s=Math.sin(b.tilt);
    axis.set(s*Math.sin(b.node),Math.cos(b.tilt),s*Math.cos(b.node));
    step.setFromAxisAngle(axis,.044);
    point.copy(b.position);
    sky.glow(sky.pearl,b.position,3.8*b.size,tint,.79*amount);
    for(let k=1;k<=7;k++){
      const {x,y,z}=point;
      point.applyQuaternion(step);
      scene.additiveLines.add(x,y,z,point.x,point.y,point.z,...tint,.42*(1-k/8)*amount);
    }
  }
}

// One 54-second phrase in the distance. Use the existing dust and line batches.
function distantLives(scene,t,fade) {
  if(fade<=0)return;
  const stars=scene.cosmos, sky=scene.atmosphere;
  const right=new THREE.Vector3().setFromMatrixColumn(scene.camera.matrixWorld,0);
  const up=new THREE.Vector3().setFromMatrixColumn(scene.camera.matrixWorld,1);
  const dot=(p,size,c,a)=>scene.additiveDots.add(p.x,p.y,p.z,size,...c,fade*a);
  const line=(p,q,c,a)=>scene.additiveLines.add(p.x,p.y,p.z,q.x,q.y,q.z,...c,fade*a);
  const {sin,cos,PI}=Math, white=[.92,.92,.96], aqua=[.44,.88,.87];
  if(t%300>286)sky.glow(sky.corona,scene.view.wobble[0],scene.view.remote*.28,aqua,.7*fade*sin(PI*(t%300-286)/14));
  for(let arm=0;arm<6;arm++) {
    const f=stars[arm*32+11+arm%3*3];
    for(let j=0;j<3;j++) {
      const a=t*(.44-.092*j)+arm+j*2.1, r=4+j*1.6;
      const at=u=>f.p.clone().addScaledVector(right,r*cos(u)).addScaledVector(up,r*(.46*sin(u)+.35*cos(u+arm)));
      const p=at(a);
      line(at(a-.65),p,f.tint,.38);
      dot(p,2.6,white,.95);
    }
  }
  const epoch=Math.floor(t/54),age=t%54,seed=stars[epoch*37%192];
  if(age<10) {
    const u=age/10, light=smooth(clamp(age/1.6,0,1))*smooth(clamp((10-age)/7,0,1));
    sky.glow(sky.corona,seed.p,14+32*u,[1,.88,.74],fade*light,t*PI/60);
    for(let j=0;j<48;j++){
      const a=j*PI/24,r=(4+17*u**.68)*(.9+.2*thash(j,epoch));
      dot(seed.p.clone().addScaledVector(right,r*cos(a)).addScaledVector(up,r*sin(a)),1.9,seed.tint,.8*light);
    }
  }
  if(age>12 && age<28) {
    const a=stars[(epoch*37+14)%192].p, z=stars[(epoch*37+21)%192].p;
    const u=(age-12)/16, amount=sin(PI*u);
    let prev=a;
    for(let j=1;j<=48;j++){
      const step=j/48,p=a.clone().lerp(z,step).addScaledVector(up,10*sin(PI*step));
      line(prev,p,aqua,.46*amount);
      dot(p,4,white,amount*Math.exp(-(((step-(.5-.5*cos(2*PI*u)))*15)**2)));
      prev=p;
    }
  }
  if(age>30){
    const head=(age-30)*1.5-3;
    for(let n=0;n<3;n++)for(let j=0;j<32;j++) {
      const light=1-Math.abs(j-head+n*1.1)/3;
      if(light>0)dot(stars[(epoch+n)%6*32+j].p,10,aqua,.75*light);
    }
  }
}
