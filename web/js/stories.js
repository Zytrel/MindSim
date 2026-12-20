import catalogue from '../stories.json' with { type: 'json' };
import { txt, crypticTxt } from './lang.js';

// Mirrors Gui/Stories.cs. Regular entries carry a motif and both captions,
// with another triple for each subsequent moment in the same life.
const phases = ['Baby','Child','Youth','Adult','Later'];
const scenes = new Map();
export const ECHOES = [];
for (const [name,rows] of Object.entries(catalogue)) {
  const caption = (motif,de,en) => ({
    ...(name.startsWith('Alien') ? crypticTxt(de) : txt(de,en)), motif
  });
  if (name.startsWith('Echo')) {
    for (const [motif,de,en,a,b] of rows)
      ECHOES.push({thought:txt(de,en), outcome:caption(motif,a,b), good:name.endsWith('+')});
  } else {
    scenes.set(name,rows.map(row => {
      let later=null;
      for(let i=row.length-3;i>=3;i-=3)
        later={text:caption(row[i],row[i+1],row[i+2]),later};
      return {text:caption(row[0],row[1],row[2]),later};
    }));
  }
}

// One order per pool and Mind. After the first shuffle, prefer the oldest
// fifth, looking farther only to avoid repeating an event within one life.
export class Stories {
  constructor() { this.orders = new Map(); }
  draw(pool,rnd,seen) {
    let order = this.orders.get(pool);
    if (!order) {
      order = {queue:pool.slice(),fresh:pool.length};
      this.orders.set(pool,order);
    }
    const {queue,fresh} = order;
    let i = Math.floor(rnd()*(fresh>0 ? fresh : Math.max(1,Math.floor(pool.length/5))));
    if (seen?.has(queue[i])) {
      for (let k=0;k<Math.floor(queue.length/2);k++)
        if (!seen.has(queue[k])) { i=k; break; }
    }
    const value = queue[i];
    queue.copyWithin(i,i+1);
    queue[queue.length-1] = value;
    if (fresh>0) order.fresh--;
    return value;
  }
  signal(name,rnd) { return this.draw(scenes.get(name),rnd).text; }
  event(setting,phase,good,rnd,seen) {
    const group = setting!=='Settled' ? setting
      : phase<0 || (phase>0 && rnd()>=.55) ? 'Everyday' : phases[phase];
    const sign = good ? '+' : '-';
    let scene = this.draw(scenes.get(group+sign),rnd,seen);
    if (phase!==0 && setting!=='Alien' && seen.has(scene))
      scene = this.draw(scenes.get('Quiet'+sign),rnd,seen);
    seen.add(scene);
    return scene;
  }
}
