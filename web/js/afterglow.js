import {THREE as T, Dots, Segs, hsv, smooth, clamp, glowSprite, setGlow} from './gfx.js';
import {L,str} from './lang.js';
import {Atmosphere} from './atmosphere.js';
import {traceMindRays} from './thesisscenes.js';
import {Sfx} from './audio.js';
import {Constellation} from './constellation.js';
import {picture} from './dreams.js';
import {hueStep, thash} from './details.js';
import {AFTERGLOW_LIVES, CHILDHOOD_LIVES} from './model.js';
import {FIRST_WORDS} from './ages.js';
import {day} from './bookview.js';
import {isStation} from './heirlooms.js';
import {DARK, pitchOf, tonesOf, moodOf} from './symphony.js';
import {chordAt} from './synth.js';
import { withGuests, rareOf } from './rare.js';
import { choiceOf, decided, turnOf, partnerOf } from './wings.js';

const TAU=Math.PI*2;
const rand=Math.random, bell=()=>rand()+rand()+rand()+rand()-2;
const reduced=matchMedia('(prefers-reduced-motion: reduce)').matches;
const gold=[1,.77,.48], white=[1,.97,.92], ice=[.36,.77,1];
const blend=(a,b,t)=>a.map((v,k)=>v+(b[k]-v)*t);
const css=c=>'rgb('+c.map(x=>Math.round(x*255)).join(',')+')';

// Created lazily. Reuse the same graphics context, stardust and controls on each visit.
export function createAfterglow(view,shader){
const dialog=document.createElement('dialog'),host=document.createElement('div');
dialog.style.cssText='padding:0;border:0;width:100%;height:100%;max-width:none;max-height:none;background:#050914;opacity:0;transition:opacity .6s ease';
dialog.append(host);document.body.append(dialog);
const root=host.attachShadow({mode:'open'}),$=id=>root.getElementById(id);
root.append(document.getElementById('memoryLayout').content.cloneNode(true));
let archive=[],nodes=[];

const gl=$('gl'),renderer=new T.WebGLRenderer({canvas:gl,antialias:true,alpha:false});
renderer.outputColorSpace=T.LinearSRGBColorSpace;
// The sky pictures are copied from the main view instead of being baked again: opening is much quicker.
const world=new T.Scene(), sky=new Atmosphere(world,renderer,view.scene?.atmosphere?.targets?{from:view.scene.atmosphere,renderer:view.scene.renderer}:shader);
const camera=new T.OrthographicCamera(-1,1,1,-1,.1,120);
camera.position.z=40;
const disk=new T.Group();world.add(disk);
const phone=matchMedia('(pointer: coarse)').matches;
const zero=new T.Vector3(),core=new T.Mesh(new T.SphereGeometry(1,80,56),new T.MeshBasicMaterial({color:0xfff4db}));
world.add(core);
const halo=glowSprite();world.add(halo);
const dots=new Dots(1500,{additive:true,soft:true}),rays=new Segs(1800,{additive:true});
world.add(dots.points,rays.lines);
const fields=[dots],lanes=[],fogs=[];
// The soft haze along the orbits is large and blurry: it is drawn into a small picture (a quarter of the resolution)
// that is then laid over the sky. Drawn at full size it cost about ten times as much as everything else together.
const HAZE=4,haze=new T.WebGLRenderTarget(1,1,{depthBuffer:false});
const hazeQuad=new T.Mesh(new T.PlaneGeometry(2,2),new T.ShaderMaterial({
 depthTest:false,depthWrite:false,transparent:true,blending:T.AdditiveBlending,uniforms:{map:{value:haze.texture}},
 vertexShader:'varying vec2 coord; void main(){coord=uv; gl_Position=vec4(position.xy,0.,1.);}',
 fragmentShader:'varying vec2 coord; uniform sampler2D map; void main(){gl_FragColor=vec4(texture2D(map,coord).rgb,1.);}'}));
hazeQuad.frustumCulled=false;hazeQuad.renderOrder=-10;world.add(hazeQuad);
const starfield=new Dots(3200,{additive:true});
for(let i=0;i<3200;i++){
 const c=blend(ice,white,rand());
 starfield.add(bell()*22,bell()*14,-17-rand()*12,.015+rand()**7*.071,...c,.2+rand()*.65);
}
starfield.end();fields.push(starfield);world.add(starfield.points);

// Three tilted streams of stardust. Fine strands and a diffuse halo share the same orbits.
const radii=[4.4,7.25,10.25];
for(let k=0;k<3;k++){
 const width=[.46,.63,.94][k], R=radii[k];
 // The haze is drawn at a quarter of the resolution (see hazePass); phones get fewer dust grains, each a little brighter.
 const FOG=2400,DUST=phone?6000:9800,fogLight=1,dustLight=9800/DUST;
 const fog=new Dots(FOG,{additive:true,soft:true}),dust=new Dots(DUST,{additive:true});
 const group=new T.Group();disk.add(group);group.add(fog.points,dust.points);
 fog.points.layers.set(1);
 fields.push(dust);fogs.push(fog);
 const path=(a,r=R,z=0)=>new T.Vector3(r*Math.cos(a),r*Math.sin(a),z+.22*Math.sin(2*a+k)+.12*Math.sin(a*3+2*k));
 const tint=[gold,[.47,.73,1],[.4,.91,.89]][k];
 lanes.push({group,path,R,tint,dust,fog});
 for(let j=0;j<FOG+DUST;j++){
   const gas=j<FOG, strand=j%7, a=rand()*TAU;
   const band=.62*Math.sin(2*a+strand*1.7+k)+.32*Math.sin(4*a+strand*.75);
   const fuzz=gas?.75:(rand()<.25?1.4:.22);
   const pos=path(a,R+width*(band+fuzz*bell()),width*(.28*Math.cos(3*a+strand)+bell()*fuzz*.5));
   const tint2=blend(tint,[.8,.51,1],.5+.47*Math.sin(a*2.0+strand*.41+k));
   const col=blend(tint2,white,rand()*.41);
   const density=.72+.27*Math.cos(3*a+strand*.23);
   if(gas)fog.add(pos.x,pos.y,pos.z,.36+rand()*1.55,...tint2,.012*density*fogLight);
   else dust.add(pos.x,pos.y,pos.z,.008+rand()**5*.052,...col,Math.min(1,(.055+rand()**3*.50)*density*dustLight));
 }
 fog.end();dust.end();
 const orbit=new Segs(320,{additive:true});
 let last=path(0);
 for(let j=1;j<=320;j++){
   const p=path(j*TAU/320);
   orbit.add(last.x,last.y,last.z,p.x,p.y,p.z,...tint,.21+.12*Math.sin(j*TAU/160));
   last=p;
 }
 orbit.end();group.add(orbit.lines);
}
// The places on the three orbits, from the inside out: together AFTERGLOW_LIVES, and about equally far apart
// on every orbit. The newest life stands innermost, the childhood memories at the end of the outer orbit.
const places=[9,15,21];
const childhoodMemory=()=>L('Kindheitserinnerung','Childhood memory');
function makeNode(life,i){
 // (Rare realities the book kept from an earlier visit stand on the outer orbit as well: it makes room for them.)
 const lane=i<places[0]?0:i<places[0]+places[1]?1:2, index=i-[0,places[0],places[0]+places[1]][lane],count=lane<2?places[lane]:Math.max(places[2],archive.length-places[0]-places[1]);
 const angle=TAU*index/count+[.2,.39,.14][lane];
 const color=blend(lanes[lane].tint,hsv(life.hue,.59,1),.53);
 const pos=lanes[lane].path(angle), p=new T.Vector3(), btn=document.createElement('button');
 btn.className='star';btn.style.setProperty('--c',css(color));
 btn.setAttribute('aria-label',(life.childhood?childhoodMemory()+' · ':'')+str(life.reality)+' · '+str(life.lifePath));
 const tip=document.createElement('span');tip.textContent=str(life.lifePath);btn.append(tip);$('stars').append(btn);
 if(life.childhood){
   // A childhood memory lies in a small cradle: a pale crescent below the star.
   const early=document.createElement('small');early.textContent=childhoodMemory();tip.prepend(early);
   const cradle=document.createElement('i');cradle.className='cradle';cradle.setAttribute('aria-hidden','true');
   btn.append(cradle);
 }
 if(life.rare){
   // A rare reality wears two thin rings (see rare.js).
   const kind=document.createElement('small');kind.className='rare-kind';kind.textContent=str(rareOf(life.rare).name);tip.prepend(kind);
   const rings=document.createElement('i');rings.className='rare-rings';rings.setAttribute('aria-hidden','true');
   btn.append(rings);
 }
 if(life.events.some(e=>e.wing?.byHand&&!e.wing.after)){
   // A life you touched: a small butterfly beside its star (see wings.js).
   const mark=document.createElement('i');mark.className='wing-mark';mark.setAttribute('aria-hidden','true');
   btn.append(mark);
 }
 if(life.isThis){
   const orbit=document.createElement('i');orbit.className='own-orbit';orbit.setAttribute('aria-hidden','true');
   btn.append(orbit);
 }
 btn.onclick=()=>{
   const link=links.find(l=>(l.gift||l.hand||l.fade>=.15) && connects(l,selected,eventIndex) && (selected===l.a?l.b:l.a)===i);
   if(link)follow(link);else choose(i);
 };
 const glow=glowSprite();world.add(glow);
 return {lane,pos,p,btn,glow,color,size:.12+.08*clamp(life.insight/42,0,1)};
}

// The sky begins with one orbit, and a further one comes only when the lives no longer fit on those it has.
// A young sky of one or two orbits is seen from nearer, so that what it has fills the picture just the same
// (Gui/MemorySky.cs: FitZoom). The Mind and the stars grow less than the orbits do.
const fitZoom=[12.1/6.25,12.1/9.1,1];
let zoom=1;
function layOrbits(){
 const rings=nodes.length?nodes[nodes.length-1].lane+1:1;
 zoom=fitZoom[rings-1];
 disk.scale.setScalar(zoom);
 lanes.forEach((lane,k)=>{lane.group.visible=k<rings;});
}
let w,h,unit,spin=0,tilt=0,drag=null,stopped=reduced,selected=0,eventIndex=0,age=0,t=0,last=performance.now();
const audio=view.audio;
function resize(){
 w=innerWidth;h=innerHeight;const dpr=Math.min(devicePixelRatio||1,2);
 renderer.setPixelRatio(dpr);renderer.setSize(w,h,false);
 unit=Math.min(w/24.2,h/17.3);
 const mid=h*(w<650?.442:.417);
 camera.left=-w/(2*unit);camera.right=-camera.left;camera.top=mid/unit;camera.bottom=-(h-mid)/unit;
 camera.updateProjectionMatrix();camera.updateMatrixWorld();
 for(const f of fields)f.uniforms.scale.value=unit*dpr*40;
 for(const f of fogs)f.uniforms.scale.value=unit*dpr*40*zoom**.8/HAZE;
 for(const lane of lanes)lane.dust.uniforms.scale.value=unit*dpr*40*Math.sqrt(zoom);
 haze.setSize(Math.ceil(w*dpr/HAZE),Math.ceil(h*dpr/HAZE));
 if(quoteText)$('words').classList.toggle('long',isLong(quoteText));
 fitQuotes();
}
addEventListener('resize',()=>{if(dialog.open)resize()});

function note(){
 if(!audio||audio.muted)return;
 const life=archive[selected], pitch=hueStep(life.hue);
 audio.play(Sfx.Echo,.56+.27*life.events[eventIndex].strength,clamp(nodes[selected].p.x/17,-.55,.55),pitch);
}
// Sky motion and timeline playback are independent.
let playing=false, elapsed=0, playbackStory=null;
function playMemories(on,parts=null){
 playing=on;
 playbackStory=parts; // Retain the list only for an explicit pause of the story.
 const timeline=on && !parts;
 const key=$('playMemories'), label=timeline?L('Wiedergabe pausieren','Pause memories'):L('Erinnerungen abspielen','Play memories');
 key.title=label;key.setAttribute('aria-label',label);
 key.querySelector('path').setAttribute('d',timeline?'M7 5h3v14H7zM14 5h3v14h-3z':'M7 5L18 12 7 19Z');
 syncStoryButton();
}
function advance(dt){
 if(!playing || $('guide').open || document.hidden)return;
 elapsed+=dt;
 const told=archive[selected].events[eventIndex].text,whole=grown(told);
 // First the child's words, then the line they become.
 if(elapsed<clamp(str(whole??told).length*.068,4.8,9)+(whole?GROWN_AT:0))return;
 const last=playbackStory ? playbackStory.at(-1) : archive[selected].events.length-1;
 if(eventIndex<last){
   const next=playbackStory ? playbackStory[playbackStory.indexOf(eventIndex)+1] : eventIndex+1;
   moment(next);
 }
 if(eventIndex===last)playMemories(false);
}
// The incoming selection is interactive immediately. Only the outgoing
// caption and ticks are copied, never controls or their event handlers.
let previous=null, mix=1, duration=.46, opening=false;
const fading=new Map(), transitions=new WeakMap();
const QUOTE_FADE=600;   // like a page turn in the theses: the old text fades out while the new one builds up
// The outgoing copy sits in the same parent at the same layout place, so it follows the lift of the caption.
function fadeAway(id,el,ms,moveRun){
  const parent=el.offsetParent;
  if(!parent)return;
  // Several quick changes in a row: older copies leave faster, so the text never piles up.
  for(const old of fading.get(id)??[])old.updatePlaybackRate(3);
  const alpha=Number(getComputedStyle(el).opacity);
  const copy=el.cloneNode(!moveRun);
  if(moveRun)copy.append(...el.childNodes);
  copy.removeAttribute('id');copy.removeAttribute('aria-live');copy.setAttribute('aria-hidden','true');
  copy.inert=true;
  copy.classList.add('past-'+id);
  Object.assign(copy.style,{position:'absolute',margin:'0',left:el.offsetLeft+'px',top:el.offsetTop+'px',
    width:el.offsetWidth+'px',height:el.offsetHeight+'px',pointerEvents:'none'});
  copy.style.setProperty('--accent',getComputedStyle(el).getPropertyValue('--accent'));
  parent.append(copy);
  const out=copy.animate([{opacity:alpha},{opacity:0}],{duration:ms,easing:'ease-in-out',fill:'forwards'});
  const list=fading.get(id)??[];list.push(out);fading.set(id,list);
  out.onfinish=()=>{copy.remove();list.splice(list.indexOf(out),1)};
}
function beginChange(star,j){
  const changing=selected!==star;
  if(opening || reduced || (!changing && j===eventIndex))return ()=>{};
  duration=changing ? .6 : .44;
  if(!previous || mix>=.5){
    previous={star:selected,index:eventIndex,age:stopped?1:age};
    mix=0;
  }
  if(previous.star===star && previous.index===j){previous=null;mix=1}
  const keys=changing?['who','words','ticks','stories','mark','cycle']:['words','cycle'];
  for(const id of keys)fadeAway(id,$(id),id==='words'?QUOTE_FADE:duration*1000,id==='words');
  return ()=>{
    for(const id of keys){
      if(id==='words')continue;   // the quote builds up letter by letter (see letters below)
      const el=$(id);
      transitions.get(el)?.cancel();
      transitions.set(el,el.animate([{opacity:0},{opacity:1}],{duration:(id==='cycle'&&!changing?.3:duration)*1000,fill:'backwards',easing:'ease-in-out'}));
    }
  };
}

// The quote builds up like the lettering of the theses: every letter comes out of a
// scattered place with two faint ghosts (superposition) and settles. Driven from frame().
let quoteText='', quoteClock=0;
// A child had only a few words for it: while the memory is looked at, they become the whole line. So many seconds they stand alone.
const GROWN_AT=2.6;
const grown=told=>told.early===FIRST_WORDS?told.whole??null:null;
let growing=null;
function growQuote(){
  if(!growing || quoteClock<growing.at)return;
  const words=$('words');
  if(!growing.fading){growing.fading=true;growing.at+=reduced?0:.45;if(!reduced)words.firstElementChild?.classList.add('fading');return}
  const text=growing.text;growing=null;
  words.classList.toggle('long',isLong(text));writeQuote(words,text);
}
const runs=[];
const isLong=text=>text.length>(w<680?44:68);
function writeQuote(words,text) {
  quoteText=text;
  const line=document.createElement('span');line.className='q';
  if(reduced) {
    line.textContent=text;
    words.replaceChildren(line);
    return;
  }
  const letters=[];
  let index=0;
  for(const word of text.split(/(\s+)/)){
    if(!word.trim()){line.append(word);continue}
    const group=document.createElement('span');
    for(const letter of word){
      const ch=document.createElement('span');
      ch.textContent=letter;
      letters.push(ch);
      group.append(ch);
    }
    line.append(group);
  }
  words.replaceChildren(line);
  const run={letters,born:quoteClock,scale:parseFloat(getComputedStyle(words).fontSize)/30};
  runs.push(run);
  shapeLetters(run);
}
function shapeLetters(run){
  const a=quoteClock-run.born, k=run.scale;
  let done=true;
  for(const [g,ch] of run.letters.entries()){
    const start=.12+g*.005;
    const shown=clamp((a-start+.5)/.5,0,1), u=smooth(clamp((a-start)/.9,0,1));
    if(u>=1){
      if(ch.style.transform)ch.style.transform=ch.style.color=ch.style.textShadow='';
      continue;
    }
    done=false;
    const sx=(thash(g,1)-.5)*90*k, sy=(thash(g,2)-.5)*90*k, s2x=(thash(g,3)-.5)*70*k, s2y=(thash(g,4)-.5)*70*k;
    const spread=.55*(1-u);
    const x=sx*spread+Math.sin(quoteClock*5+g)*6*k*(1-u), y=sy*spread+Math.cos(quoteClock*4.3+g*1.7)*6*k*(1-u);
    const ink=(.25+.75*u)*shown, ghosts=.3*shown*(1-u);
    ch.style.transform='translate('+x.toFixed(1)+'px,'+y.toFixed(1)+'px)';
    ch.style.color='rgba(249,245,238,'+ink.toFixed(3)+')';
    ch.style.textShadow=(s2x*spread-x).toFixed(1)+'px '+(s2y*spread-y).toFixed(1)+'px 0 rgba(120,200,255,'+ghosts.toFixed(3)+'),'+
      (-.6*sx*spread-x).toFixed(1)+'px '+(-.6*sy*spread-y).toFixed(1)+'px 0 rgba(200,140,255,'+(ghosts*.8).toFixed(3)+'),'+
      '0 2px 14px rgba(2,5,18,'+ink.toFixed(3)+')';
  }
  return done;
}
// The quote box keeps the height of the longest quote, so sliding along the track never moves the lines.
let measure=null;
function fitQuotes(){
  const words=$('words');
  if(!dialog.open || !archive.length || !words.offsetParent)return;
  measure??=Object.assign(document.createElement('div'),{className:'past-words'});
  measure.style.cssText='position:absolute;visibility:hidden;height:auto;left:0;top:0;margin:0';
  measure.style.width=words.clientWidth+'px';
  const line=document.createElement('span');line.className='q';
  measure.replaceChildren(line);words.offsetParent.append(measure);
  const seen=new Set();let tallest=0;
  for(const life of archive)for(const e of life.events)for(const said of [e.text,grown(e.text)]){
    if(!said)continue;
    const text=L('„','“')+str(said)+L('“','”');
    if(seen.has(text))continue;
    seen.add(text);
    measure.classList.toggle('long',isLong(text));
    line.textContent=text;
    tallest=Math.max(tallest,line.offsetHeight);
  }
  measure.remove();
  words.style.height=Math.ceil(tallest+2)+'px';
}

// The marker on the track glides to its moment like a damped spring, also after a click.
let markAt=0,markVelocity=0,markGoal=0;
function glideMark(dt){
  const x=markAt-markGoal, v=markVelocity, W=17, e=Math.exp(-W*dt), c=v+W*x;
  markAt=markGoal+(x+c*dt)*e;markVelocity=(v-W*c*dt)*e;
  if(Math.abs(markAt-markGoal)<1e-4 && Math.abs(markVelocity)<1e-3){markAt=markGoal;markVelocity=0}
  $('mark').style.left=100*markAt+'%';
}

// Each fulfilled part points to the preceding one on this track.
const storyArcs=[];
let hoveredStory=null;
function buildStories(events){
  const layer=$('stories');
  layer.replaceChildren();
  storyArcs.length=0;
  events.forEach(({storyStart:start},end)=>{
    if(!(start>=0 && start<end))return;
    const arc=document.createElement('button'), step=100/(events.length-1);
    const width=(end-start)*step;
    arc.className='story';
    arc.type='button';
    // Half a tick of extra room on either side keeps adjacent targets separate.
    arc.style.setProperty('--pad','max(-5px,'+(-step/2)+'cqw)');
    arc.style.left=start*step+'%';
    arc.style.width=width+'%';
    arc.style.height='clamp(3px,'+width*.22+'cqw,8px)';
    arc.innerHTML='<span class="hit"></span><svg aria-hidden="true" viewBox="0 0 100 10" preserveAspectRatio="none"><path d="M0 10 Q50 -10 100 10" vector-effect="non-scaling-stroke"/></svg>';
    const previous=storyArcs.at(-1);
    const joined=previous?.end===start;
    const parts=joined ? previous.parts : [start];
    if(joined){
      previous.arc.classList.add('continues');
      arc.classList.add('joined');
    }
    parts.push(end);
    const target=()=>eventIndex===start ? end : start;
    let down=null;
    arc.onpointerenter=e=>{
      if(e.pointerType!=='mouse')return;
      hoveredStory=arc;
      showPreview(target());
    };
    arc.onpointerleave=e=>{if(e.pointerType==='mouse'){down=null;hidePreview()}};
    arc.onpointercancel=()=>{down=null;hidePreview()};
    arc.onpointerdown=e=>{
      if(e.button!==0)return;
      playMemories(false);
      down={x:e.clientX,y:e.clientY};
    };
    arc.onpointermove=arc.onpointerup=e=>{
      if(down && Math.hypot(e.clientX-down.x,e.clientY-down.y)>=6)down=null;
    };
    arc.onclick=e=>{
      if(e.detail && !down)return;
      down=null;
      playMemories(false);
      moment(target());
    };
    layer.append(arc);
    storyArcs.push({start,end,arc,target,parts});
  });
}
function lightStories(){
  const hovered=hoveredStory && storyArcs.find(p=>p.arc===hoveredStory);
  for(const {start,end,arc,parts} of storyArcs){
    const lit=hovered?.parts===parts ? arc===hoveredStory
      : eventIndex===start||eventIndex===end||previewIndex===start||previewIndex===end;
    arc.classList.toggle('lit',lit);
    arc.classList.toggle('related',!lit && (parts.includes(eventIndex)||parts.includes(previewIndex)));
  }
}

function moment(j,animate=true,switching=false){
 clearTimeout(restTimer);restTimer=0;
 const finish=switching?null:beginChange(selected,j);
 const life=archive[selected];if(!life)return;
 const newQuote=opening || switching || eventIndex!==j;
 eventIndex=j;
 const event=life.events[j],text=str(event.text);
 const words=$('words');
 const quote=L('„','“')+text+L('“','”');
 if(newQuote){
  words.classList.toggle('long',isLong(quote));writeQuote(words,quote);
  const whole=grown(event.text);
  growing=whole?{at:quoteClock+GROWN_AT,text:L('„','“')+str(whole)+L('“','”')}:null;
 }
 $('cycle').textContent=L('Zyklus ','Cycle ')+event.time+L(' von ',' of ')+life.subjectiveTime;
 elapsed=0;
 $('strongest').classList.toggle('current',j===life.peak);
 const echo=links.some(l=>!l.gift&&!l.wing&&!l.story&&connects(l,selected,j))?L(' · Quantenecho',' · Quantum echo'):'';
 lightStories();
 syncStoryButton();
 syncGiftButton();
 syncWing();
 let story='';
 for(const {arc,target,parts} of storyArcs){
   const dest=target();
   const partLabel=i=>L('Teil ','Part ')+(parts.indexOf(i)+1)+L(' von ',' of ')+parts.length;
   arc.setAttribute('aria-label',partLabel(dest)+L(', Zyklus ',', cycle ')+life.events[dest].time);
   if(arc===hoveredStory)showPreview(dest);
   if(!story && parts.includes(j)){
     const i=parts.indexOf(j);
     story=' · '+partLabel(j);
     if(i>0)story+=L(' · Zurück zu Zyklus ',' · Back to cycle ')+life.events[parts[i-1]].time;
     if(i+1<parts.length)story+=L(' · Weiter zu Zyklus ',' · Next in cycle ')+life.events[parts[i+1]].time;
   }
 }
 $('seek').value=j;$('seek').setAttribute('aria-valuetext',L('Zyklus ','Cycle ')+event.time+' · '+text+echo+story);
 markGoal=j/Math.max(1,life.events.length-1);
 if(switching||opening||reduced){markAt=markGoal;markVelocity=0;glideMark(0)}
 for(const [k,tick] of Array.from($('ticks').children).entries())tick.classList.toggle('now',k===j);
 age=animate?0:1;
 finish?.();
 if(animate)note();
}
function choose(index,at=null){
 hidePreview();
 if(!nodes.length)return;
 playMemories(false);
 const destination=(index+nodes.length)%nodes.length;
 const switching=destination!==selected;
 const finish=switching?beginChange(destination,at??archive[destination].peak):null;
 $('track').classList.add('switching');
 selected=destination;
 const life=archive[selected];
 nodes.forEach(({btn},k)=>{btn.classList.toggle('chosen',k===selected);btn.setAttribute('aria-pressed',String(k===selected));});
 host.style.setProperty('--accent',life.isThis?'#ffdfaa':css(blend(nodes[selected].color,white,.33)));
 $('who').textContent=(life.childhood?childhoodMemory()+'  ·  ':'')+str(life.reality)+'  ·  '+str(life.lifePath);
 if(life.rare){
   // Above the life of a rare reality stands its name and the sentence that says its rule.
   const kind=rareOf(life.rare),rule=document.createElement('small');
   rule.className='rare-rule';rule.textContent=str(kind.name)+'  ·  '+str(kind.rule);$('who').prepend(rule);
 }
 syncRare();
 $('ticks').replaceChildren();$('seek').max=life.events.length-1;
 life.events.forEach((e,j)=>{
  const tick=document.createElement('i');
  tick.style.height=(j===life.peak?23:2+15*e.strength)+'px';
  tick.style.setProperty('--ink',memoryLight(e.strength));
  if(j===life.peak)tick.className='peak';
  // A small decision and its late effects carry a butterfly where an echo has its dot (see wings.js).
  if(e.wing)tick.classList.add('wing',...(e.wing.byHand?['hand']:[]));
  else if(links.some(l=>!l.gift&&connects(l,selected,j)))tick.classList.add('echo');
  else if(stations.has(selected+':'+j))tick.classList.add('gift');
  $('ticks').append(tick);
 });
 buildStories(life.events);
 // The cycle counter keeps the width of its longest value, so the buttons beside it stand still.
 const cycle=$('cycle');cycle.style.minWidth='';
 cycle.textContent=L('Zyklus ','Cycle ')+life.subjectiveTime+L(' von ',' of ')+life.subjectiveTime;
 cycle.style.minWidth=Math.ceil(cycle.getBoundingClientRect().width+1)+'px';
 moment(at??life.peak,true,switching);
 finish?.();
 $('track').classList.remove('switching');
 audio.signature(life.voice,0,true);
}
// One small cached canvas per track. Hovering never seeks or sounds a note.
const preview=$('preview'), footer=preview.closest('footer'), seek=$('seek');
const constellation=new Constellation(preview,reduced);
let previewIndex=-1;
// The same index drives the constellation and the echo, without seeking or playing a note.
function setPreview(j){
  if(j===previewIndex)return;
  const ticks=$('ticks').children;
  ticks[previewIndex]?.classList.remove('lit');
  previewIndex=j;
  lightStories();
  if(ticks[j]?.classList.contains('echo'))ticks[j].classList.add('lit');
  for(const n of nodes)n.btn.classList.remove('echo-preview');
  if(j>=0)for(const l of links){
    if(connects(l,selected,j))nodes[selected===l.a?l.b:l.a].btn.classList.add('echo-preview');
  }
}
function hidePreview(){
  hoveredStory=null;
  footer.classList.remove('preview');
  if(reduced)constellation.visible=false;
  setPreview(-1);
}
preview.ontransitionend=e=>{
  if(e.propertyName==='opacity' && previewIndex<0)constellation.visible=false;
};
function previewAt(e){
  const life=archive[selected];
  if(!life)return;
  const rect=$('track').getBoundingClientRect(), end=life.events.length-1;
  showPreview(Math.round(clamp((e.clientX-rect.left)/rect.width,0,1)*end));
}
function showPreview(j){
  if(j===previewIndex)return;
  const life=archive[selected],end=life.events.length-1;
  setPreview(j);
  constellation.target(picture(life,life.events[j]),j/Math.max(1,end),css(blend(nodes[selected].color,white,.43)));
  footer.classList.add('preview');
}
// A finger shows the preview (and lifts the caption) only once it slides: a tap moves nothing.
let touchFrom=null;
seek.onpointerenter=e=>{if(e.pointerType==='mouse')previewAt(e)};
seek.onpointermove=e=>{
  if(e.pointerType==='mouse'){previewAt(e);return}
  if(touchFrom===null)return;
  if(Math.abs(e.clientX-touchFrom)>8)touchFrom=-Infinity;
  if(touchFrom===-Infinity)previewAt(e);
};
seek.onpointerleave=seek.onpointercancel=()=>{touchFrom=null;hidePreview()};
seek.onpointerup=e=>{if(e.pointerType!=='mouse'){touchFrom=null;hidePreview()}};
seek.onpointerdown=e=>{
  playMemories(false);
  if(e.pointerType==='mouse')previewAt(e);
  else touchFrom=e.clientX;
};
// While sliding, only the marker and the small preview follow at once. The text changes when the
// pointer rests for a moment (or lets go), so quick slides never pile up letters.
const REST=220;
let restTimer=0;
function settleSeek(){
  clearTimeout(restTimer);restTimer=0;
  const j=+seek.value;
  if(j!==eventIndex)moment(j,false);
}
seek.oninput=()=>{
  playMemories(false);
  const life=archive[selected];if(!life)return;
  markGoal=+seek.value/Math.max(1,life.events.length-1);
  clearTimeout(restTimer);restTimer=setTimeout(settleSeek,REST);
};
seek.onchange=()=>{settleSeek();age=0;note()};
function selectedStory(){
 return storyArcs.find(p=>p.start===eventIndex || p.end===eventIndex)?.parts;
}
// The candle (see heirlooms.js): give the chosen moment to the Mind, take it back while it waits, or go on to the
// next station of its journey.
function giftHere(){
 const life=archive[selected];
 return life&&life.events[eventIndex]?view.book.heirlooms.at(life.lifeId,life.events[eventIndex]):null;
}
/** Where the stations of a journey are in the sky: [star, moment] for each one, or null if that life is not there. */
function stationsOf(h){
 return h.journey.map((s,k)=>{
   for(let a=0;a<archive.length;a++){
     if(archive[a].lifeId!==s.life)continue;
     const j=archive[a].events.findIndex(m=>isStation(s,k,m));
     if(j>=0)return [a,j];
   }
   return null;
 });
}
function syncGiftButton(){
 const key=$('giveMemory'),life=archive[selected],heirlooms=view.book.heirlooms;
 if(!key||!life)return;
 const at=giftHere(),free=!heirlooms.waiting,shown=!life.alien&&life.events.length>0,can=shown&&(!!at||free);
 key.classList.toggle('lit',!!at);
 key.classList.toggle('cannot',!can);
 key.classList.toggle('hidden',!shown);
 let label;
 if(at){
   const journey=at.of.journey,lives=journey.length-1,waiting=lives===0;
   label=at.step>0 ? L(`Vom Geist weitergegeben: Leben ${at.step} von ${lives} seit ${str(journey[0].who)}`,`Passed on by the Mind: life ${at.step} of ${lives} since ${str(journey[0].who)}`)
     : waiting ? L('Dem Geist mitgegeben, noch bei keinem Kind. Klick: zurücknehmen','Given to the Mind, with no child yet. Click: take it back')
     : L(`Dem Geist mitgegeben am ${day(journey[0].at)}, seitdem in ${lives} Leben`,`Given to the Mind on ${day(journey[0].at)}, in ${lives} ${lives===1?'life':'lives'} since`);
   if(!waiting)label+=L(' · Klick: nächste Station',' · Click: next station');
 }
 else label=free ? L('Diese Erinnerung dem Geist mitgeben','Give this memory to the Mind')
   : L('Eine Erinnerung ist noch unterwegs zu ihrem ersten Kind','A memory is still on its way to its first child');
 key.title=label;key.setAttribute('aria-label',label);
}
/** After a memory was given or taken back: the arcs and the marks under the trail follow. */
function giftChanged(){
 indexEchoes();
 [...$('ticks').children].forEach((tick,j)=>tick.classList.toggle('gift',!tick.classList.contains('echo')&&stations.has(selected+':'+j)));
 syncGiftButton();
}
$('giveMemory').onclick=()=>{
 const life=archive[selected],heirlooms=view.book.heirlooms,at=giftHere();
 if(!life||life.alien)return;
 if(at){
   if(at.of.journey.length===1){heirlooms.takeBack();giftChanged();return}
   // On to the next station that is in the sky (after the last one, back to where it began).
   const found=stationsOf(at.of);
   for(let k=1;k<=found.length;k++){
     const next=found[(at.step+k)%found.length];
     if(!next||(next[0]===selected&&next[1]===eventIndex))continue;
     choose(next[0],next[1]);
     return;
   }
   return;
 }
 if(!view.scout.heir.entrust(life,eventIndex))return;
 if(audio&&!audio.muted)audio.play(Sfx.Light,.5,0,1.06);
 giftChanged();
};
// The small decisions (see wings.js): above a moment that belongs to one stands who decided and where it leads or
// comes from; the butterflies of the two moments that belong together light up, and a key leads from one to the other.
function wingLine(life,j){
 const e=life.events[j],wing=e?.wing,choice=wing?choiceOf(wing.choice):null;
 if(!choice)return null;
 const who=wing.byHand?L('Ein Flügelschlag von außen','A wingbeat from outside'):L('Selbst entschieden','Decided by itself');
 if(!wing.after){
   const late=partnerOf(life,j);
   const away=archive.some(o=>o.events.some(m=>m.wing?.after&&m.origin?.lifeId===life.lifeId&&m.origin.cycle===e.time));
   let then=late>=0?L('wirkt in Zyklus '+life.events[late].time+' nach','its effect arrives in cycle '+life.events[late].time):'';
   if(away)then+=(then?L(' und',' and')+' ':'')+L('erreicht eine andere Realität',then?'reaches another reality':'its effect reaches another reality');
   return then?who+'   ·   '+then:who;
 }
 const made=str(decided(choice,wing.option)),hand=wing.byHand?'   ·   '+who:'';
 if(e.origin){
   const source=archive.find(o=>o.lifeId===e.origin.lifeId);
   const where=source?'in '+str(source.reality):L('in einer anderen Realität','in another reality');
   return L('Späte Folge einer Entscheidung '+where+': „'+made+'“','Late effect of a decision '+where+': “'+made+'”')+hand;
 }
 const turn=partnerOf(life,j);
 return L('Späte Folge von „'+made+'“','Late effect of “'+made+'”')+(turn>=0?L(' (Zyklus '+life.events[turn].time+')',' (cycle '+life.events[turn].time+')'):'')+hand;
}
function syncWing(){
 const life=archive[selected];if(!life)return;
 const partner=partnerOf(life,eventIndex),e=life.events[eventIndex];
 $('who').querySelector('.wing-line')?.remove();
 const line=life.rare?null:wingLine(life,eventIndex);
 if(line){
   const way=document.createElement('small');
   way.className='wing-line'+(e.wing.byHand?' hand':'');way.textContent=line;$('who').prepend(way);
 }else if(e?.storyStart===-2&&e.origin){
   // Connectedness, an ability of the Mind: this moment goes on with a story that began in another reality (see abilities.js).
   const source=archive.find(o=>o.lifeId===e.origin.lifeId),way=document.createElement('small');
   way.className='wing-line story';
   way.textContent=source?L('Setzt eine Geschichte fort, die in '+str(source.reality)+' begann','Goes on with a story that began in '+str(source.reality))
     :L('Setzt eine Geschichte fort, die in einer anderen Realität begann','Goes on with a story that began in another reality');
   $('who').prepend(way);
 }
 [...$('ticks').children].forEach((tick,k)=>tick.classList.toggle('near',tick.classList.contains('wing')&&(k===eventIndex||k===partner)));
 const key=$('wingKey'),back=partner>=0&&partner<eventIndex;
 key.disabled=partner<0;
 if(partner<0)return;
 const label=back?L('Zur Entscheidung','To the decision'):L('Zur späten Folge','To the late effect');
 key.title=label;key.setAttribute('aria-label',label+L(', Zyklus ',', cycle ')+life.events[partner].time);
 key.classList.toggle('back',back);key.classList.toggle('hand',!!life.events[partner].wing?.byHand);
}
$('wingKey').onclick=()=>{
 const life=archive[selected],partner=life?partnerOf(life,eventIndex):-1;
 if(partner>=0){playMemories(false);moment(partner)}
};
function syncStoryButton(){
 const key=$('playStory'),parts=selectedStory();
 key.disabled=!parts;
 if(!parts)return;
 const active=playing && !!playbackStory;
 const label=active ? L('Geschichte pausieren','Pause story')
   : playbackStory ? L('Geschichte fortsetzen','Resume story') : L('Geschichte abspielen','Play story');
 key.title=label;
 key.setAttribute('aria-label',label+' · '+L('Teil ','Part ')+(parts.indexOf(eventIndex)+1)+L(' von ',' of ')+parts.length);
 key.classList.toggle('running',active);
 key.querySelector('path').setAttribute('d',active?'M7 5h3v14H7zM14 5h3v14h-3z':'M7 5L18 12 7 19Z');
 const dots=key.querySelector('span');
 if(dots.childElementCount!==parts.length)
   dots.replaceChildren(...parts.map(()=>document.createElement('i')));
 parts.forEach((j,i)=>dots.children[i].classList.toggle('current',j===eventIndex));
}
$('playStory').onclick=()=>{
 const parts=selectedStory();
 if(!parts)return;
 if(playbackStory===parts){playMemories(!playing,parts);return}
 moment(parts[0]);
 playMemories(true,parts);
};
$('playMemories').onclick=()=>{
 const life=archive[selected];if(!life)return;
 const start=(!playing || !!playbackStory) && life.events.length>1;
 if(playbackStory)elapsed=0;
 if(start && eventIndex===life.events.length-1)moment(0);
 playMemories(start);
};
for(const id of ['first','last','strongest'])$(id).onclick=()=>{
 const life=archive[selected];if(!life)return;
 playMemories(false);
 moment(id==='first'?0:id==='last'?life.events.length-1:life.peak);
};
$('prev').onclick=()=>choose(selected-1);$('next').onclick=()=>choose(selected+1);
// Soft fades: the info window and Afterglow itself appear and leave gently, like everything else.
const FADE=600,GUIDE_FADE=450;
let fadeTimer=0,guideTimer=0;
function openGuide(){
 hidePreview();
 const g=$('guide');clearTimeout(guideTimer);
 if(!g.open)g.showModal();
 void g.offsetWidth;g.classList.add('shown');
}
function closeGuide(){
 const g=$('guide');if(!g.open||!g.classList.contains('shown'))return;
 g.classList.remove('shown');clearTimeout(guideTimer);
 guideTimer=setTimeout(()=>{g.close();$('info').focus()},reduced?0:GUIDE_FADE);
}
$('info').onclick=openGuide;
$('guide').querySelector('form button').onclick=e=>{e.preventDefault();closeGuide()};
// No keyboard: Esc does not close the info window or Afterglow. Should the browser close one anyway, tidy up.
$('guide').addEventListener('cancel',e=>e.preventDefault());
$('guide').addEventListener('close',()=>$('guide').classList.remove('shown'));
function hide(){
 hidePreview();
 playMemories(false);
 stopTune();
 if(!dialog.open||dialog.style.opacity==='0')return;
 dialog.style.opacity='0';clearTimeout(fadeTimer);
 fadeTimer=setTimeout(()=>{dialog.close();const g=$('guide');if(g.open){g.classList.remove('shown');g.close();}},reduced?0:FADE);
}
dialog.addEventListener('cancel',e=>e.preventDefault());
dialog.addEventListener('close',()=>{dialog.style.opacity='0'});
function syncSound(){
 $('sound').setAttribute('aria-pressed',String(!audio.muted));
 $('sound').title=audio.muted?L('Klang einschalten','Unmute'):L('Klang ausschalten','Mute');
 $('mute').style.display=audio.muted?'':'none';
}
$('sound').onclick=()=>{view.details.toggleSound();syncSound()};
// The symphony of the Mind (see symphony.js): the round key with the note plays the whole piece, movement by movement.
// Each movement breathes one chord (minor if its lives ended dark) and lets the tones of its lives sound; the star of a
// life that is still in the sky lights up with its tones. A click on a dot of the row goes on from there.
const tune={playing:false,piece:[],at:0,motif:-1,note:0,wait:0,whole:false,star:-1,light:0};
function syncTune(){
 const key=$('tune'),symphony=view.book.symphony;
 key.hidden=!symphony.movements.length&&!(symphony.open?.lives>0);
 key.setAttribute('aria-pressed',String(tune.playing));
 const label=tune.playing?L('Symphonie anhalten','Stop the symphony'):L('Die Symphonie des Geistes anhören','Listen to the Mind’s symphony');
 key.title=label;key.setAttribute('aria-label',label);
 $('tuneCaption').classList.toggle('on',tune.playing);
 if(!tune.playing){for(const n of nodes)n.btn.classList.remove('tune');return}
 $('tuneCaption').querySelector('b').textContent=L('Die Symphonie des Geistes','The Mind’s symphony');
 const row=$('tuneRow');
 if(row.childElementCount!==tune.piece.length)row.replaceChildren(...tune.piece.map((m,k)=>{
   const dot=document.createElement('i');
   dot.title=L('Satz ','Movement ')+(k+1);
   dot.onclick=()=>startTune(k);
   return dot;
 }));
 tune.piece.forEach((m,k)=>{
   const dot=row.children[k];
   dot.className=(k===tune.at?'now ':k<tune.at?'past ':'')+(moodOf(m)<-.1?'minor ':'')+(m===symphony.open?'growing':'');
 });
 const m=tune.piece[tune.at],growing=m===symphony.open;
 const lives=m.lives===1?L('1 Leben','1 life'):m.lives+L(' Leben',' lives');
 const days=day(m.from)===day(m.to)?day(m.from):day(m.from)+L(' bis ',' to ')+day(m.to);
 $('tuneWhich').textContent=L('Satz ','Movement ')+(tune.at+1)+'  ·  '+lives+'  ·  '+(growing?L('wächst noch','still growing'):days);
}
function startTune(from=0){
 tune.piece=view.book.symphony.piece;
 if(!tune.piece.length)return;
 if(audio?.muted){view.details.toggleSound();syncSound()}
 Object.assign(tune,{playing:true,whole:from===0,at:clamp(from,0,tune.piece.length-1),motif:-1,note:0,wait:.35,star:-1,light:0});
 $('tuneWho').classList.remove('lit');
 syncTune();
}
function stopTune(){
 if(!tune.playing)return;
 tune.playing=false;
 syncTune();
}
$('tune').onclick=()=>tune.playing?stopTune():startTune();
// The round key that leads to the next rare reality in the sky (see rare.js).
// While one has come home that you have not visited yet, the key carries the small star and leads to that one first.
function newestRare(){
 const newest=view.book.rare.all[0]?.star;
 return newest?archive.findIndex(s=>s.rare===newest.rare&&s.subjectiveTime===newest.subjectiveTime&&s.events.length===newest.events.length&&s.reality?.de===newest.reality?.de):-1;
}
function syncRare(){
 if(view.book.rare.news&&newestRare()<0)view.book.rare.look();   // nothing to lead to: no star stays lit for it
 const waiting=view.book.rare.news;
 const key=$('rareKey'),label=waiting?L('Zur seltenen Realität, die zuletzt heimkam','To the rare reality that came home last'):L('Zur nächsten seltenen Realität','To the next rare reality');
 key.hidden=!archive.some(s=>s.rare);
 key.setAttribute('aria-pressed',String(!!archive[selected]?.rare));
 key.classList.toggle('news',waiting);
 key.title=label;key.setAttribute('aria-label',label);
}
$('rareKey').onclick=()=>{
 const waiting=view.book.rare.news?newestRare():-1;
 view.book.rare.look();
 if(waiting>=0)choose(waiting,0);
 else for(let k=1;k<=archive.length;k++){
   const next=(selected+k)%archive.length;
   if(archive[next].rare){choose(next,0);break}
 }
 syncRare();
};
/**
 * The Afterglow opens where the news is that its button showed: at the life a memory was last passed on to (as far as
 * that life is in the sky already), or at the rare reality that came home last. Otherwise at the latest life. News it
 * does not open at stays news: the key of the rare realities carries the star then.
 */
function newsInSky(){
 const book=view.book;
 if(book.heirlooms.news){
   const passed=book.heirlooms.all.filter(h=>h.journey.length>1).sort((a,b)=>b.journey.at(-1).at-a.journey.at(-1).at)[0];
   book.heirlooms.look();
   const at=passed&&stationsOf(passed).findLast(Boolean);
   if(at)return at;
 }
 if(book.rare.news){
   const rare=newestRare();
   if(rare>=0){book.rare.look();return [rare,0]}
 }
 return [0];
}
// The piece stands a little above the other quiet sounds (the same in SymphonyView.cs).
const TUNE_PRESENCE=1.6;
function stepTune(dt){
 if(!tune.playing)return;
 if(tune.light>0&&(tune.light-=dt/1.5)<=0){$('tuneWho').classList.remove('lit');for(const n of nodes)n.btn.classList.remove('tune')}
 if(!audio||audio.muted){stopTune();return}
 if((tune.wait-=dt)>0)return;
 const m=tune.piece[tune.at],tones=tonesOf(m);
 if(tune.motif<0){
   // The movement begins with its chord: the same breath as in the simulation, in minor if its lives ended dark.
   const chord=Sfx.PadI+2*chordAt(tune.at)+(moodOf(m)<-.1?1:0);
   if(audio.buffers?.[chord])audio.play(chord,.85*TUNE_PRESENCE);
   tune.motif=0;tune.note=0;tune.wait=1.1;
   syncTune();
   return;
 }
 if(tune.motif>=tones.length){
   if(tune.at+1>=tune.piece.length){
     // The piece has been heard to its end (for now: it keeps growing).
     if(tune.whole)view.scout.note('tune.heard');
     stopTune();
     return;
   }
   tune.at++;tune.motif=-1;tune.wait=1.4;
   return;
 }
 const t=tones[tune.motif],dark=t.mood<DARK;
 if(tune.note===0){
   // The star of the life these tones are of, if it is still in the sky.
   tune.star=archive.findIndex(s=>s.lifeId===t.life&&s.voice===t.voice&&s.subjectiveTime===t.cycles);
   for(const n of nodes)n.btn.classList.remove('tune');
   nodes[tune.star]?.btn.classList.add('tune');
   const who=$('tuneWho');
   who.textContent=(t.who?str(t.who):'')+(t.path?'  ·  '+str(t.path):'');
   who.classList.add('lit');
 }
 const most=Math.max(1,...tones.map(x=>x.insight)),weight=.6+.4*clamp(t.insight/most,0,1);
 const pan=nodes[tune.star]?clamp(nodes[tune.star].p.x/17,-.5,.5):(tune.motif%2===0?-.22:.22);
 audio.play(Sfx.Signature,TUNE_PRESENCE*weight*(1-.14*tune.note),pan,pitchOf(t,tune.note));
 // Harmony, an ability of the Mind: the life before it in the movement sings along, quietly (see abilities.js).
 if(view.book?.abilities.awake('harmony')&&tune.motif>0){
   const own=pitchOf(t,tune.note),other=pitchOf(tones[tune.motif-1],tune.note);
   audio.play(Sfx.Signature,.3*TUNE_PRESENCE*weight*(1-.14*tune.note),-pan*.6,Math.abs(other-own)<.01?other/2:other);
 }
 tune.light=1;
 if(++tune.note<3)tune.wait=dark?.74:.56;
 else{tune.note=0;tune.motif++;tune.wait=dark?1.5:1.25}
}
$('back').onclick=()=>hide();
function labels(){
 const empty=archive.length===0;
 $('heading').textContent=L('Nachklang','Afterglow');
 host.toggleAttribute('empty',empty);
 dialog.setAttribute('aria-label',$('heading').textContent);
 $('subtitle').textContent=empty?L('Noch keine abgeschlossene Realität.','No completed realities yet.'):
 L('Wähle einen Stern und folge seiner Spur.','Choose a star and follow its trail.');
 for(const [id,de,en] of [['gl','Sternenhimmel','Star field'],['stars','Realitäten','Realities'],['sound','Klang','Sound'],
 ['back','Zurück zur Simulation','Return to simulation'],['prev','Vorige Realität','Previous reality'],['next','Nächste Realität','Next reality'],
 ['first','Erster Moment','First memory'],['last','Letzter Moment','Last memory'],['transport','Wiedergabe','Memory playback'],
 ['seek','Erlebnisse durchblättern','Explore memories'],['info','So funktioniert es','How it works'],['strongest','Prägendster Moment','Strongest memory']]){
   const el=$(id);el.setAttribute('aria-label',L(de,en));if(el.tagName==='BUTTON')el.title=L(de,en);
 }
 $('strongest').querySelector('span').textContent=L('Prägendster Moment','Strongest memory');
 const guide=$('guide'),p=guide.querySelectorAll('p');
 guide.querySelector('h2').textContent=L('Was bleibt?','What remains?');
 const latest=AFTERGLOW_LIVES-CHILDHOOD_LIVES;
 p[0].textContent=L('Die letzten '+latest+' abgeschlossenen Leben erscheinen als Sterne, dazu die '+CHILDHOOD_LIVES+' allerersten: Diese Kindheitserinnerungen liegen in einer kleinen Wiege und bleiben für immer. Eine goldene Umlaufbahn kennzeichnet deine eigenen Leben. Ziehe am Himmel, um ihn zu drehen.',
   'Stars show the last '+latest+' completed lives and the very first '+CHILDHOOD_LIVES+': these childhood memories lie in a small cradle and stay for good. A gold orbit marks each of your own lives. Drag the sky to turn it.');
 p[1].textContent=L('Ziehe über die Spur oder starte die Wiedergabe. Helle Striche zeigen intensive Momente, Gold den prägendsten. Lila Bögen verbinden die Teile einer Geschichte. Tippe auf einen Bogen zum Springen oder auf die lila Play-Taste für die ganze Geschichte.','Drag along the track or press play. Brighter marks show stronger moments. Gold marks the strongest. Lilac arcs link parts of a story. Tap an arc to jump between parts or the lilac play button to watch the whole story.');
 p[2].textContent=L('Türkise Bögen führen zu anderen Leben. Der aktuelle Bogen leuchtet auf. Tippe darauf, um ihm zu folgen. Das Netzsymbol zeigt alle Verbindungen oder nur die des gewählten Sterns.','Teal arcs lead to other lives. The current arc lights up. Tap it to follow it. The network button shows all connections or just those of the selected star.');
 guide.querySelector('button').textContent=L('Zurück zu den Sternen','Back to the stars');
}
function updatePause(){
 const label=stopped?L('Bewegung fortsetzen','Resume motion'):L('Bewegung anhalten','Pause motion');
 $('pause').title=label;$('pause').setAttribute('aria-label',label);
 $('pause').querySelector('path').setAttribute('d',stopped?'M7 5L18 12 7 19Z':'M8 5V19M16 5V19');
}
$('pause').onclick=()=>{stopped=!stopped;updatePause()};
const links=[],stations=new Set(),teal=[.45,.89,.87],candle=[1,.77,.48],steps=40,quietSteps=16;
const storyTint=[1,.88,.66];   // a story that goes on in another reality (connectedness, see abilities.js)
const wingTint=[.69,.925,.77],wingGold=[1,.88,.745];   // the pale green of a brimstone butterfly; what a hand decided is golden
const networkKey='mindsim-afterglow-network';
let allEchoes=true,networkFade=0,arcs=null;
try { allEchoes=localStorage.getItem(networkKey)!=='false'; } catch { /* Storage may be blocked. */ }
function setNetwork(on){
 allEchoes=on;
 const button=$('network');
 button.setAttribute('aria-pressed',String(on));
 button.setAttribute('aria-label',L('Alle Verbindungen','All connections'));
 button.title=on?L('Nur Verbindungen der Auswahl','Selected reality’s connections only'):L('Alle Verbindungen anzeigen','Show all connections');
}
$('network').onclick=()=>{
  setNetwork(!allEchoes);
  try { localStorage.setItem(networkKey,String(allEchoes)); } catch { /* Keep the in-session choice. */ }
};
const memoryLight=strength=>.36+.51*smooth(clamp((strength-.2)/.8,0,1));
function indexEchoes(){
 links.length=0;
 const pairs=new Map();
 const lives=new Map(archive.map((life,i)=>[life.lifeId,i]));
 archive.forEach((life,b)=>life.events.forEach(({origin},j)=>{
   if(!origin)return;
   const a=lives.get(origin.lifeId);
   if(a==null || a===b)return;
   // Sending can happen between recorded moments.
   const events=archive[a].events;
   let i=0;
   for(let k=1;k<events.length;k++)
     if(Math.abs(events[k].time-origin.cycle)<=Math.abs(events[i].time-origin.cycle))i=k;
   // The late effect of a small decision starts at the decision itself; the way of one a hand made stays to be seen.
   const wing=life.events[j].wing?.after?life.events[j].wing:null, turn=wing?turnOf(events):-1;
   if(turn>=0)i=turn;
   const link={a,i,b,j,fade:0,hover:0,preview:0,local:0,bend:.63,wing:!!wing,hand:!!wing?.byHand,story:life.events[j].storyStart===-2};
   links.push(link);
   const key=a*archive.length+b;
   if(!pairs.has(key))pairs.set(key,[]);
   pairs.get(key).push(link);
 }));
 // The journeys of the memories the Mind passes on (see heirlooms.js): golden arcs between the stars of the lives that
 // carried one (a life that is not in the sky is passed over).
 stations.clear();
 for(const h of view.book.heirlooms.all){
   let last=null;
   for(const at of stationsOf(h)){
     if(!at)continue;
     stations.add(at[0]+':'+at[1]);
     if(last&&last[0]!==at[0])links.push({a:last[0],i:last[1],b:at[0],j:at[1],fade:0,hover:0,preview:0,local:0,bend:.5,gift:true});
     last=at;
   }
 }
 for(const group of pairs.values()){
   if(group.length<2)continue;
   const spacing=Math.min(.36,.84/(group.length-1));
   group.forEach((l,k)=>l.bend+=spacing*(k-(group.length-1)*.5));
 }
 // A dedicated batch sized for this archive keeps the life thread and rays intact.
 const capacity=Math.max(1,links.length)*steps;
 if(!arcs || arcs.capacity<capacity){
   if(arcs){world.remove(arcs.lines);arcs.geometry.dispose();arcs.material.dispose()}
   arcs=new Segs(capacity,{additive:true});world.add(arcs.lines);
 }
 arcs.begin();arcs.end();
}
function connects(l,s,k){return (s===l.a && k===l.i)||(s===l.b && k===l.j)}
function follow(link){
 if(selected===link.b)choose(link.a,link.i);
 else choose(link.b,link.j);
}
// Orthographic projection. Keep the same side of the chord as the disk turns.
function nearLink(x,y){
 let closest=null,limit=phone?15:9;
 for(const l of links){
   if(!l.gift && !l.hand && ((l.a===selected||l.b===selected) ? l.local<.15 : !allEchoes||networkFade<.15))continue;
   const a=nodes[l.a],b=nodes[l.b],dx=b.x-a.x,dy=b.y-a.y;
   let px=a.x,py=a.y;
   for(let k=1;k<=steps;k++){
     const u=k/steps,f=l.bend*u*(1-u),qx=a.x+dx*u-dy*f,qy=a.y+dy*u+dx*f;
     const vx=qx-px,vy=qy-py;
     const s=clamp(((x-px)*vx+(y-py)*vy)/Math.max(.001,vx*vx+vy*vy),0,1);
     const d=Math.hypot(x-px-s*vx,y-py-s*vy);
     if(d<limit){closest=l;limit=d}
     px=qx;py=qy;
   }
 }
 return closest;
}
let pointer=null,tap=null;
function drawEchoes(dt){
 arcs.begin();
 networkFade=reduced?Number(allEchoes):clamp(networkFade+(allEchoes?dt:-dt)/.55,0,1);
 const field=smooth(networkFade),phase=t*.23%1;
 const hover=pointer&&!drag&&!$('guide').open?nearLink(...pointer):null;
 if(!drag)gl.style.cursor=hover?'pointer':'grab';
 for(const l of links){
   const peek=connects(l,selected,previewIndex);
   const visible=peek||connects(l,selected,eventIndex);
   // One envelope carries the preview into the selection without a dip on click.
   l.fade=reduced?Number(visible):clamp(l.fade+(visible?dt:-dt)/(peek?.31:.46),0,1);
   l.preview=reduced?Number(peek):clamp(l.preview+(peek?dt/.28:-dt/.42),0,1);
   l.hover=reduced?Number(l===hover):T.MathUtils.lerp(l.hover,Number(l===hover),1-Math.exp(-13*dt));
   const related=l.a===selected||l.b===selected;
   l.local=reduced?Number(related):clamp(l.local+(related?dt:-dt)/.5,0,1);
   if(!l.gift&&!l.hand&&!l.fade&&!l.local&&!field&&l.hover<.005)continue;
   const a=nodes[l.a].p,b=nodes[l.b].p,dx=b.x-a.x,dy=b.y-a.y;
   const weight=smooth(l.fade),local=smooth(l.local);
   // A journey stays to be seen, whatever the network shows, in candle gold.
   const base=l.gift?.5:l.hand?.42:T.MathUtils.lerp(.2*field,.4,local);
   const tint=l.gift?blend(candle,white,.4*Math.max(l.hover,weight)):l.wing?blend(l.hand?wingGold:wingTint,white,.3*Math.max(l.hover,weight)):l.story?blend(storyTint,white,.3*Math.max(l.hover,weight)):blend([.54,.71,1],teal,Math.max(local,l.hover,weight));
   const light=T.MathUtils.lerp(base,.81+.13*smooth(l.preview),weight)+.29*l.hover;
   // Only an arc that carries the moving light needs fine steps: the quiet ones of the network look the same with few.
   let px=a.x,py=a.y;
   const fine=weight>0?steps:quietSteps;
   for(let k=1;k<=fine;k++){
     const u=k/fine,f=l.bend*u*(1-u),qx=a.x+dx*u+dy*f,qy=a.y+dy*u-dx*f;
     const pulse=weight>0?.29*weight*Math.exp(-100*(u-phase)**2):0;
     arcs.add(px,py,0,qx,qy,0,...tint,light+pulse);
     px=qx;py=qy;
   }
   if(!weight)continue;
   const f=l.bend*phase*(1-phase),x=a.x+dx*phase+dy*f,y=a.y+dy*phase-dx*f;
   const glow=weight*Math.sin(Math.PI*phase);
   dots.add(x,y,0,13/unit,...(l.gift?candle:l.wing?(l.hand?wingGold:wingTint):l.story?storyTint:teal),.35*glow);
   dots.add(x,y,0,5/unit,...white,glow);
 }
 arcs.end();
}
gl.onpointerdown=e=>{
 if(!e.isPrimary || e.button!==0)return;
 tap=drag=[e.clientX,e.clientY];gl.setPointerCapture(e.pointerId);gl.style.cursor='grabbing';
};
gl.onpointermove=e=>{
 if(!e.isPrimary)return;
 pointer=[e.clientX,e.clientY];
 if(!drag)return;
 if(tap&&Math.hypot(e.clientX-tap[0],e.clientY-tap[1])>=6)tap=null;
 spin+=(e.clientX-drag[0])*.005;
 tilt=clamp(tilt+(e.clientY-drag[1])*.0016,-.17,.23);
 drag=pointer;
};
gl.onpointerleave=()=>{pointer=null};
gl.onpointerup=e=>{
 if(!tap || !e.isPrimary || Math.hypot(e.clientX-tap[0],e.clientY-tap[1])>=6)return;
 const link=nearLink(e.clientX,e.clientY);
 if(link)follow(link);
};
gl.onlostpointercapture=()=>{tap=drag=null;gl.style.cursor='grab'};
gl.style.cursor='grab';

function recollection(n,life,index,elapsed,weight){
 if(elapsed>=4.8)return;
 const shape=picture(life,life.events[index]),s=n.p;
 const scale=clamp(unit*.078,1.5,4.4)/unit, color=blend(n.color,white,.47);
 let x=s.x,y=s.y+Math.sign(s.y||1)*(25/unit+10*scale);
 if(y>camera.top-95/unit-9*scale || y<camera.bottom+205/unit+9*scale){
   x-=Math.sign(x||1)*(26/unit+11*scale);y=s.y;
 }
 const rise=smooth(Math.min(1,elapsed/.78)), fade=smooth(clamp((elapsed-2.6)/2.2,0,1)),a=rise*(1-fade)*weight;
 let k=0;
 for(const path of shape.paths){
   let ox,oy;
   for(let j=0;j<path.length;j+=2,k++){
     const drift=scale*(3+9*thash(k,7))*(rise*(1-rise)+fade);
     const px=s.x+(x+path[j]*scale-s.x)*rise+Math.cos(k*2.4)*drift;
     const py=s.y+(y+path[j+1]*scale-s.y)*rise-Math.sin(k*2.4)*drift;
     if(j)rays.add(ox,oy,0,px,py,0,...color,.57*a*(1-fade));
     dots.add(px,py,0,5/unit,...color,a);
     dots.add(px,py,0,12/unit,...color,.24*a);
     ox=px;oy=py;
   }
 }
}

function drawThread(star,index,clock,weight){
 const n=nodes[star],s=n.p;
 const arc=u=>{
   const a=(1-u)*.74,r=Math.pow(u,.82);
   return new T.Vector3((s.x*Math.cos(a)-s.y*Math.sin(a))*r,(s.x*Math.sin(a)+s.y*Math.cos(a))*r,s.z*u);
 };
 const head=stopped?0:1-smooth(Math.min(1,clock/2));
 // Each bead on the thread is one event, ordered from the star to the Mind.
 const events=archive[star].events;
 for(const [j,event] of events.entries()){
   const u=1-(j+.5)/events.length;
   const p=arc(u), c=blend(n.color,gold,event.strength*.64);
   let v=j===index?1:0;
   if(previous?.star===selected)v=T.MathUtils.lerp(j===previous.index?1:0,v,smooth(mix));
   dots.add(p.x,p.y,p.z,.046+.074*event.strength+v*.19,...c,weight*T.MathUtils.lerp(memoryLight(event.strength),1,v));
 }
 let before=zero;
 for(let j=1;j<=116;j++){
   const u=j/116,point=arc(u),pulse=Math.exp(-((head-u)**2)*188);
   const color=blend(gold,n.color,u);
   rays.add(before.x,before.y,before.z,point.x,point.y,point.z,...color,weight*(.28+.57*pulse));
   dots.add(point.x,point.y,point.z,.13+pulse*.22,...color,weight*(.12+pulse*.39));
   before=point;
 }
 if(head>0){
   const p=arc(head);
   dots.add(p.x,p.y,p.z,.8,...n.color,.85*weight);
   dots.add(p.x,p.y,p.z,.19,...white,weight);
 }
}

function frame(now){
 const dt=clamp((now-last)/1000,0,.09);last=now;
 quoteClock+=dt;
 growQuote();
 stepTune(dt);
 for(let i=runs.length-1;i>=0;i--)if(shapeLetters(runs[i]) || !runs[i].letters[0]?.isConnected)runs.splice(i,1);
 glideMark(dt);
 if(!stopped&&!$('guide').open){t+=dt;age+=dt;}
 advance(dt);
 constellation.step(dt);
 mix=Math.min(1,mix+dt/duration);
 if(mix>=1)previous=null;
 const blendIn=smooth(mix), switching=previous && previous.star!==selected;
 sky.begin({introTime:10,IGNITE_AT:2.6,yaw:spin*.2+t*.008,pitch:Math.sin(t*.035)*.12});
 disk.rotation.order='ZXY';
 const portrait=w/h<.9;
 disk.rotation.set((portrait?-.79:-1.145)+tilt*(portrait?.65:.40)+.028*Math.sin(t*.135),0,.136+.029*Math.cos(.09*t),'ZXY');
 for(let i=0;i<3;i++)lanes[i].group.rotation.z=spin+t*(.036-.0085*i);
 disk.updateMatrixWorld(true);
 dots.begin();rays.begin();
 const hit=stopped||!nodes.length?0:Math.exp(-((age-1.68)**2)*7), size=(.91+.033*Math.sin(t*1.1)+.09*hit)*Math.sqrt(zoom);
 core.scale.setScalar(size);
 sky.glow(sky.corona,zero,size*8,white,.84,t*.045);
 sky.glow(sky.corona,zero,size*9,gold,.52,-t*.023);
 setGlow(halo,size*4.9,gold,.27+.1*hit);
 traceMindRays({x:0,y:0},size,.25+hit,t,(a,b,th,light)=>{
   rays.add(a.x,-a.y,0,b.x,-b.y,0,1,.85,.58,light*1.3);
 });
 for(const [i,n] of nodes.entries()){
   const p=n.p.copy(n.pos).applyMatrix4(lanes[n.lane].group.matrixWorld);
   const screen=p.clone().project(camera),x=(screen.x+1)*w*.5,y=(1-screen.y)*h*.5;
   n.x=x;n.y=y;
   n.btn.firstElementChild.style.left= x < 128 ? '2px' : '';
   n.btn.firstElementChild.style.right= x > w-128 ? '2px' : '';
   n.btn.style.transform='translate('+x+'px,'+y+'px)';
   const active=i===selected,hover=n.btn.matches(':hover')||n.btn.matches(':focus-visible');
   const focus=active?(switching?blendIn:1):switching && i===previous.star?1-blendIn:0;
   n.hover=reduced?Number(hover):T.MathUtils.lerp(n.hover??0,Number(hover),1-Math.exp(-14*dt));
   const power=(.78+Math.max(.36*focus,.31*n.hover))*(.94+.09*Math.sin(t*1.7+i*2.7));
   const r=Math.min(Math.max(n.size,3.8/unit)*power,(10-focus)/unit)*Math.min(1.35,zoom**.55);
   setGlow(n.glow,r*6.8,n.color,.51*power);
   n.glow.position.copy(p);
   sky.glow(sky.corona,p,r*5.7,n.color,.72,t*.18+i);
   dots.add(p.x,p.y,p.z,r*4,...n.color,1);
   dots.add(p.x,p.y,p.z,r*2,...white,1);
   for(let j=0;j<4;j++){
     const a=j*TAU/4+.14;
     rays.add(p.x,p.y,p.z,p.x+r*(j%2?2.45:3.85)*Math.cos(a),p.y+r*(j%2?2.45:3.85)*Math.sin(a),p.z,...n.color,.75,0);
   }
 }
 if(nodes.length){
   drawEchoes(dt);
   if(previous){
     const {star,index,age:clock}=previous;
     if(switching)drawThread(star,index,clock,1-blendIn);
     recollection(nodes[star],archive[star],index,clock,1-blendIn);
   }
   drawThread(selected,eventIndex,age,switching?blendIn:1);
   recollection(nodes[selected],archive[selected],eventIndex,stopped?1:age,blendIn);
 }
 dots.end();rays.end();
 camera.layers.set(1);renderer.setRenderTarget(haze);renderer.render(world,camera);
 camera.layers.set(0);renderer.setRenderTarget(null);renderer.render(world,camera);
}
return {
 get open(){return dialog.open},
 show(){
   archive=withGuests(view.mind.archive,view.book.rare);
   view.scene?.atmosphere?.refreshCopies?.();
   setNetwork(allEchoes);networkFade=Number(allEchoes);
   indexEchoes();
   tune.playing=false;
   for(const node of nodes){world.remove(node.glow);node.glow.material.dispose();}
   $('stars').replaceChildren();
   nodes=archive.map(makeNode);
   layOrbits();
   starfield.points.visible=nodes.length>0;
   labels();syncSound();updatePause();syncTune();syncRare();
   clearTimeout(fadeTimer);
   if(!dialog.open)dialog.showModal();
   resize();last=performance.now();
   void dialog.offsetWidth;dialog.style.opacity='1';
   previous=null;mix=1;opening=true;
   if(nodes.length)choose(...newsInSky());
   syncRare();
   opening=false;
   frame(last);
 },
 frame
};
}
