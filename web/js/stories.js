import catalogue from '../stories.json' with { type: 'json' };
import { txt, crypticTxt } from './lang.js';

// The lean of a wish (see wishes.js; it lives here because that file needs the symbols, and they need the model):
// with this chance a good event that fits the wish comes in place of the one drawn, and a bright life takes a path that fits.
export const LEAN = .3, PATH_LEAN = .35;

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
  constructor() { this.orders = new Map(); this.wish = null; this.gift = null; }   // the wish the Mind carries (see wishes.js) and the hook for a memory it passes on (see heirlooms.js)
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
  /** Of a pool, the entry that fits and has waited longest (and that this life does not know). Null if none fits. */
  drawWhere(pool,fits,seen) {
    let order = this.orders.get(pool);
    if (!order) {
      order = {queue:pool.slice(),fresh:pool.length};
      this.orders.set(pool,order);
    }
    const {queue} = order;
    for (let i=0;i<queue.length;i++) {
      const value = queue[i];
      if (!fits(value) || seen?.has(value)) continue;
      queue.copyWithin(i,i+1);
      queue[queue.length-1] = value;
      if (i<order.fresh) order.fresh--;
      return value;
    }
    return null;
  }
  signal(name,rnd) { return this.draw(scenes.get(name),rnd).text; }
  event(setting,phase,good,rnd,seen) {
    const group = setting!=='Settled' ? setting
      // What happens fits the age: a baby, a child and a young person live through the things of their own years.
      // The everyday life of grown-ups (the way to work, neighbours, bills) only begins with adulthood.
      : phase<0 || (phase>0 && rnd()>=.55 && phase>=3) ? 'Everyday' : phases[phase];
    const sign = good ? '+' : '-';
    let scene = this.draw(scenes.get(group+sign),rnd,seen);
    if (phase!==0 && setting!=='Alien' && seen.has(scene))
      scene = this.draw(scenes.get('Quiet'+sign),rnd,seen);
    // The wish tilts the chances: now and then a good event that fits it comes in place of the one drawn.
    const wish = this.wish;
    if (good && wish && setting!=='Alien' && !wish.fits(scene.text) && rnd()<LEAN) {
      const wished = this.drawWhere(scenes.get(group+sign),s => wish.fits(s.text),seen);
      if (wished) scene = wished;
    }
    seen.add(scene);
    return scene;
  }
}
