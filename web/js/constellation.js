// Reuse the same stars when the pointer crosses another event. Match from
// their current positions so reversing halfway never restarts the motion.
const ease=t=>t*t*(3-2*t);
export class Constellation {
  constructor(canvas, reduced) {
    this.canvas=canvas;
    this.ctx=canvas.getContext('2d');
    this.reduced=reduced;
    this.stars=[];
    this.visible=false;
    this.trails=[];
  }

  target(shape, fraction, color) {
    if(!this.visible) {
      this.x=fraction;
      this.stars.length=0;
      this.trails.length=0;
      this.shape=null;
    }
    this.visible=true;
    this.dest=fraction;
    this.color=color;
    this.moving=true;
    if(shape===this.shape)return;
    const points=[];
    for(const path of shape.paths) for(let j=0;j<path.length;j+=2){
      const x=path[j]*2.05,y=-path[j+1]*2.05;
      if(!points.some(p=>p.x===x && p.y===y))points.push({x,y});
    }
    const stars=this.stars;
    for(const s of stars){s.used=false;s.fromX=s.x;s.fromY=s.y;s.initial=s.alpha}
    for(const p of points) {
      let best=null, distance=Infinity;
      for(const s of stars) {
        if(s.used)continue;
        const d=(s.x-p.x)**2+(s.y-p.y)**2;
        if(d<distance){distance=d;best=s}
      }
      if(!best) {
        best={x:this.shape?p.x*.35:p.x,y:this.shape?p.y*.35:p.y,alpha:this.shape?0:1};
        best.fromX=best.x;best.fromY=best.y;best.initial=best.alpha;
        stars.push(best);
      }
      best.used=true;best.tx=p.x;best.ty=p.y;
    }
    if(this.shape && this.ink>.01)this.trails.push({shape:this.shape,ink:this.ink,time:0});
    this.initialInk=this.shape?0:1;
    const i=this.trails.findIndex(t=>t.shape===shape);
    if(i>=0){
      const t=this.trails.splice(i,1)[0];
      this.initialInk=t.ink*(1-ease(t.time/.34));
    }
    this.ink=this.initialInk;
    this.shape=shape;
    this.age=0;
  }

  step(dt) {
    if(!this.moving)return;
    const instant=this.reduced;
    this.age+=dt;
    const done=instant || this.age>=.58;
    this.x=instant?this.dest:this.x+(this.dest-this.x)*(1-Math.exp(-24*dt));
    this.canvas.style.left=this.x*100+'%';
    const g=this.ctx;
    g.setTransform(3,0,0,3,72,72);
    g.clearRect(-24,-24,48,48);
    g.lineWidth=.95;g.strokeStyle=this.color;g.fillStyle='#fffbec';
    g.shadowColor=this.color;g.shadowBlur=6;
    const lines=(shape,alpha)=>{
      if(!shape || alpha<.01)return;
      g.globalAlpha=alpha;
      g.beginPath();
      for(const p of shape.paths){
        g.moveTo(p[0]*2.05,-p[1]*2.05);
        for(let i=2;i<p.length;i+=2)g.lineTo(p[i]*2.05,-p[i+1]*2.05);
      }
      g.stroke();
    };
    for(let i=this.trails.length-1;i>=0;i--){
      const t=this.trails[i];
      t.time+=dt;
      const opacity=t.ink*(1-ease(Math.min(1,t.time/.34)));
      if(instant || opacity<.01){this.trails.splice(i,1);continue}
      lines(t.shape,opacity);
    }
    this.ink=this.initialInk+(1-this.initialInk)*ease(Math.max(0,Math.min(1,(this.age-.05)/.46)));
    lines(this.shape,instant?1:this.ink);
    for(let i=0;i<this.stars.length;i++){
      const s=this.stars[i],dx=s.fromX-s.tx,dy=s.fromY-s.ty;
      const u=instant?1:Math.min(1,this.age/(.46+i%5*.03));
      const turn=(i%2?1:-1)*u*1.15, drag=(1-u)**2;
      const c=drag*Math.cos(turn),sn=drag*Math.sin(turn);
      s.x=s.tx+c*dx-sn*dy;s.y=s.ty+sn*dx+c*dy;
      s.alpha=s.initial+((s.used?1:0)-s.initial)*ease(u);
      if(s.alpha<.01)continue;
      g.globalAlpha=s.alpha;
      g.beginPath();g.arc(s.x,s.y,1.1,0,2*Math.PI);g.fill();
    }
    g.globalAlpha=1;
    if(done && Math.abs(this.x-this.dest)<.0001){
      this.canvas.style.left=this.dest*100+'%';
      this.moving=false;
      this.stars=this.stars.filter(s=>s.used);
    }
  }
}
