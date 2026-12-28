import { clamp, smooth, hsv } from './gfx.js';
import { picture } from './dreams.js';
import { Kind } from './model.js';
import { plain } from './gift.js';
import motifs from '../dreams.json' with { type: 'json' };

const ramp=x=>smooth(clamp(x,0,1)), tau=2*Math.PI;
const generic=new Set([motifs.moon,motifs.storm,motifs.star]);

// Compare at event time only, excluding premonitions and their existing quantum links.
export function rememberSimilarity(v,b,e) {
  if (b.reality.alien || e.text.en.includes(' (') || b.size<.8) return;
  // (The symbol as it is, not as the hand of the reality's age draws it: two realities are compared by what they mean.)
  const good=e.kind===Kind.Good, shape=picture({alien:false},{text:e.text,good});
  b.recent={text:e.text.en,good,shape,time:v.viewTime};
  if (v.viewTime<v.nextKinship || v.theses || v.proof) return;
  for (const other of v.bubbles.values()) {
    const r=other.recent;
    if (other===b || other.returning || !r || v.viewTime-r.time>7 || r.good!==good) continue;
    if (r.text!==e.text.en && (generic.has(shape) || r.shape!==shape)) continue;
    v.kinship={a:other,b,start:v.viewTime};
    v.scout.life('bond.kin',b.reality,plain(e.text));
    v.nextKinship=v.viewTime+12;
    break;
  }
}

export function updateResonance(v) {
  const pair=v.kinship;
  if (pair && (v.viewTime-pair.start>4.8 || pair.a.returning || pair.b.returning)) v.kinship=null;
  const offset=(v.viewTime+150)%300-150;
  v.unison=v.viewTime<294 || v.reducedTour ? 0 : ramp((6-Math.abs(offset))/3.5);
  // Only three or more realities breathe together; one born or gone during a breath does not cut it short.
  if (v.unison<=0) v.together=null;
  else if (!(v.together??=[...v.bubbles.values()].filter(b=>!b.returning).length>=3)) v.unison=0;
  v.heartbeat=v.unison*(.5+.5*Math.cos(offset*tau/4.5));
  v.mindPulse=Math.max(v.mindPulse,.52*v.heartbeat);
}

export function drawKinship(scene) {
  const v=scene.view,pair=v.kinship;
  if (!pair || v.remote>120 || v.reducedTour) return;
  const u=(v.viewTime-pair.start)/4.8, a=ramp(u*4)*ramp((1-u)*3)*ramp((120-v.remote)/50);
  if(a<.01)return;
  const from=pair.a.position,to=pair.b.position;
  const tint=b=>hsv(b.reality.physics.hue,.32,1);
  const c=tint(pair.b),color=tint(pair.a).map((x,i)=>(x+c[i])*.5);
  const prev=from.clone(),p=from.clone();
  for(let j=1;j<=32;j++){
    const s=j/32;
    p.copy(from).lerp(to,s);
    p.y+=Math.sin(Math.PI*s)*(1.15+.19*Math.sin(tau*u+4*s));
    const shine=Math.max(0,1-Math.abs(Math.abs(2*s-1)-(1-ramp(u*1.35)))*6);
    scene.additiveLines.add(prev.x,prev.y,prev.z,p.x,p.y,p.z,...color,a*(.19+.42*shine));
    if(shine>0 || j%4===0)scene.additiveDots.add(p.x,p.y,p.z,.12+.21*shine,...color,a*(.27+.6*shine));
    prev.copy(p);
  }
}
