import {THREE as T, Dots, Segs, hsv, smooth, clamp, glowSprite, setGlow} from './gfx.js';
import {L,str} from './lang.js';
import {Atmosphere} from './atmosphere.js';
import {traceMindRays} from './thesisscenes.js';
import {Sfx} from './audio.js';
import {Constellation} from './constellation.js';
import {picture} from './dreams.js';
import {hueStep, thash} from './details.js';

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
const dots=new Dots(1500,{additive:true,soft:true}),rays=new Segs(1250,{additive:true});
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
 lanes.push({group,path,R,tint});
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
function makeNode(life,i){
 const lane=i<6?0:i<14?1:2, index=i-[0,6,14][lane],count=6+lane*2;
 const angle=TAU*index/count+[.2,.39,.14][lane];
 const color=blend(lanes[lane].tint,hsv(life.hue,.59,1),.53);
 const pos=lanes[lane].path(angle), p=new T.Vector3(), btn=document.createElement('button');
 btn.className='star';btn.style.setProperty('--c',css(color));btn.setAttribute('aria-label',str(life.reality)+' · '+str(life.lifePath));
 const tip=document.createElement('span');tip.textContent=str(life.lifePath);btn.append(tip);$('stars').append(btn);
 btn.onclick=()=>choose(i);
 const glow=glowSprite();world.add(glow);
 return {lane,pos,p,btn,glow,color,size:.12+.08*clamp(life.insight/42,0,1)};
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
 for(const f of fogs)f.uniforms.scale.value=unit*dpr*40/HAZE;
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
let playing=false, elapsed=0;
function playMemories(on){
 playing=on;
 const key=$('playMemories'), label=playing?L('Wiedergabe pausieren','Pause memories'):L('Erinnerungen abspielen','Play memories');
 key.title=label;key.setAttribute('aria-label',label);
 key.querySelector('path').setAttribute('d',playing?'M7 5h3v14H7zM14 5h3v14h-3z':'M7 5L18 12 7 19Z');
}
function advance(dt){
 if(!playing || $('guide').open || document.hidden)return;
 elapsed+=dt;
 if(elapsed<clamp(str(archive[selected].events[eventIndex].text).length*.068,4.8,9))return;
 const end=archive[selected].events.length-1;
 if(eventIndex<end)moment(eventIndex+1);
 if(eventIndex===end)playMemories(false);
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
  const keys=changing?['who','words','ticks','mark','cycle']:['words','cycle'];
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
  for(const life of archive)for(const e of life.events){
    const text=L('„','“')+str(e.text)+L('“','”');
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

function moment(j,animate=true,switching=false){
 clearTimeout(restTimer);restTimer=0;
 const finish=switching?null:beginChange(selected,j);
 const life=archive[selected];if(!life)return;
 const newQuote=opening || switching || eventIndex!==j;
 eventIndex=j;
 const event=life.events[j],text=str(event.text);
 const words=$('words');
 const quote=L('„','“')+text+L('“','”');
 if(newQuote){words.classList.toggle('long',isLong(quote));writeQuote(words,quote);}
 $('cycle').textContent=L('Zyklus ','Cycle ')+event.time+L(' von ',' of ')+life.subjectiveTime;
 elapsed=0;
 $('strongest').classList.toggle('current',j===life.peak);
 $('seek').value=j;$('seek').setAttribute('aria-valuetext',L('Zyklus ','Cycle ')+event.time+' · '+text);
 markGoal=j/Math.max(1,life.events.length-1);
 if(switching||opening||reduced){markAt=markGoal;markVelocity=0;glideMark(0)}
 for(const [k,tick] of Array.from($('ticks').children).entries())tick.classList.toggle('now',k===j);
 age=animate?0:1;
 finish?.();
 if(animate)note();
}
function choose(index){
 hidePreview();
 if(!nodes.length)return;
 playMemories(false);
 const destination=(index+nodes.length)%nodes.length;
 const switching=destination!==selected;
 const finish=switching?beginChange(destination,archive[destination].peak):null;
 $('track').classList.add('switching');
 selected=destination;
 const life=archive[selected];
 nodes.forEach(({btn},k)=>{btn.classList.toggle('chosen',k===selected);btn.setAttribute('aria-pressed',String(k===selected));});
 host.style.setProperty('--accent',css(blend(nodes[selected].color,white,.33)));
 $('who').textContent=str(life.reality)+'  ·  '+str(life.lifePath);
 $('ticks').replaceChildren();$('seek').max=life.events.length-1;
 life.events.forEach((e,j)=>{
  const tick=document.createElement('i');
  tick.style.height=(j===life.peak?23:2+15*e.strength)+'px';
  if(j===life.peak)tick.className='peak';
  $('ticks').append(tick);
 });
 // The cycle counter keeps the width of its longest value, so the buttons beside it stand still.
 const cycle=$('cycle');cycle.style.minWidth='';
 cycle.textContent=L('Zyklus ','Cycle ')+life.subjectiveTime+L(' von ',' of ')+life.subjectiveTime;
 cycle.style.minWidth=Math.ceil(cycle.getBoundingClientRect().width+1)+'px';
 moment(life.peak,true,switching);
 finish?.();
 $('track').classList.remove('switching');
 audio.signature(life.voice,0,true);
}
// One small cached canvas per track. Hovering never seeks or sounds a note.
const preview=$('preview'), footer=preview.closest('footer'), seek=$('seek');
const constellation=new Constellation(preview,reduced);
let previewIndex=-1;
function hidePreview(){
  footer.classList.remove('preview');
  if(reduced)constellation.visible=false;
  previewIndex=-1;
}
preview.ontransitionend=e=>{
  if(e.propertyName==='opacity' && previewIndex<0)constellation.visible=false;
};
function previewAt(e){
  const life=archive[selected];
  if(!life)return;
  const rect=$('track').getBoundingClientRect(), end=life.events.length-1;
  const j=Math.round(clamp((e.clientX-rect.left)/rect.width,0,1)*end);
  if(j===previewIndex)return;
  previewIndex=j;
  constellation.target(picture(life,life.events[j]),j/Math.max(1,end),css(blend(nodes[selected].color,white,.43)));
  footer.classList.add('preview');
}
// A finger shows the preview (and lifts the caption) only once it slides: a tap moves nothing.
let touchFrom=null;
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
$('playMemories').onclick=()=>{
 const life=archive[selected];if(!life)return;
 if(!playing && eventIndex===life.events.length-1)moment(0);
 playMemories(!playing && life.events.length>1);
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
 p[0].textContent=L('Hier leuchten die letzten abgeschlossenen Realitäten dieser Sitzung, bis zu 24.','Here you see up to 24 recently completed realities from this session.');
 p[1].textContent=L('Wähle einen Stern oder wechsle mit den Pfeilknöpfen die Realität. Ziehe am Himmel, um ihn zu drehen.','Choose a star or use the arrow buttons to change realities. Drag the sky to turn it.');
 p[2].textContent=L('Ziehe über die Spur oder starte unten die Wiedergabe. Hohe Striche stehen für tiefe Eindrücke. Der goldene Stern führt zum prägendsten Moment.','Drag along the track or press play below it. Taller marks show stronger impressions. The gold star takes you to the strongest memory.');
 guide.querySelector('button').textContent=L('Zurück zu den Sternen','Back to the stars');
}
function updatePause(){
 const label=stopped?L('Bewegung fortsetzen','Resume motion'):L('Bewegung anhalten','Pause motion');
 $('pause').title=label;$('pause').setAttribute('aria-label',label);
 $('pause').querySelector('path').setAttribute('d',stopped?'M7 5L18 12 7 19Z':'M8 5V19M16 5V19');
}
$('pause').onclick=()=>{stopped=!stopped;updatePause()};
gl.onpointerdown=e=>{drag=[e.clientX,e.clientY];gl.setPointerCapture(e.pointerId);gl.style.cursor='grabbing';};
gl.onpointermove=e=>{if(!drag)return;spin+=(e.clientX-drag[0])*.005;tilt=clamp(tilt+(e.clientY-drag[1])*.0016,-.17,.23);drag=[e.clientX,e.clientY];};
gl.onlostpointercapture=()=>{drag=null;gl.style.cursor='grab'};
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
   dots.add(p.x,p.y,p.z,.046+.074*event.strength+v*.19,...c,weight*(.68+.28*v));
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
 const hit=stopped||!nodes.length?0:Math.exp(-((age-1.68)**2)*7), size=.91+.033*Math.sin(t*1.1)+.09*hit;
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
   n.btn.firstElementChild.style.left= x < 128 ? '2px' : '';
   n.btn.firstElementChild.style.right= x > w-128 ? '2px' : '';
   n.btn.style.transform='translate('+x+'px,'+y+'px)';
   const active=i===selected,hover=n.btn.matches(':hover')||n.btn.matches(':focus-visible');
   const focus=active?(switching?blendIn:1):switching && i===previous.star?1-blendIn:0;
   n.hover=reduced?Number(hover):T.MathUtils.lerp(n.hover??0,Number(hover),1-Math.exp(-14*dt));
   const power=(.78+Math.max(.36*focus,.31*n.hover))*(.94+.09*Math.sin(t*1.7+i*2.7));
   const r=Math.min(Math.max(n.size,3.8/unit)*power,(10-focus)/unit);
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
   archive=view.mind.archive;
   for(const node of nodes){world.remove(node.glow);node.glow.material.dispose();}
   $('stars').replaceChildren();
   nodes=archive.map(makeNode);
   starfield.points.visible=nodes.length>0;
   labels();syncSound();updatePause();
   clearTimeout(fadeTimer);
   if(!dialog.open)dialog.showModal();
   resize();last=performance.now();
   void dialog.offsetWidth;dialog.style.opacity='1';
   previous=null;mix=1;opening=true;
   if(nodes.length)choose(0);
   opening=false;
   frame(last);
 },
 frame
};
}
