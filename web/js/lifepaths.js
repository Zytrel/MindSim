// Life paths: every reality lives a life course that develops in stages, from baby to the evening of life.
// Some paths are bright, many are dark, some turn along the way, and about every tenth reality
// is completely alien: there are neither babies nor life evenings, only phases for which we lack the words.
// The data itself lives in data.js (generated from the desktop app).
import { PATHS } from './data.js';
import { txt, pair, both, EMPTY, crypticTxt } from './lang.js';
import { PATH_LEAN } from './stories.js';

export const Setting = { Settled: 'Settled', Street: 'Street', Criminal: 'Criminal', Prison: 'Prison', Addiction: 'Addiction', Power: 'Power', Seclusion: 'Seclusion', Alien: 'Alien' };

export const LIMITS = [0.07, 0.20, 0.32, 0.78];   // at which fraction of the lifespan the next stage begins
const HUMAN_PHASES = [txt('Baby', 'Baby'), txt('Kindheit', 'Childhood'), txt('Jugend', 'Youth'), txt('Erwachsenenalter', 'Adulthood')];
const ALIEN_PHASES = ['Keimung', 'Ausstülpung', 'Resonanz', 'Vielfaltung'].map(crypticTxt);

const settingCode = (c) => ({ S: Setting.Street, K: Setting.Criminal, G: Setting.Prison, U: Setting.Addiction, M: Setting.Power, R: Setting.Seclusion, F: Setting.Alien })[c] ?? Setting.Settled;

export class LifeCourse {
  constructor(name, kind, stages, endings, mood, settings) {
    this.name = name; this.kind = kind; this.stages = stages; this.endings = endings; this.mood = mood; this.settings = settings;
  }
  get alien() { return this.kind === 'alien'; }

  static phaseAt(time, lifespan) {
    const fraction = lifespan <= 0 ? 0 : time / lifespan;
    let p = 0;
    while (p < LIMITS.length && fraction >= LIMITS[p]) p++;
    return p;
  }

  phaseName(p, ending) {
    if (p < 4) return (this.alien ? ALIEN_PHASES : HUMAN_PHASES)[p];
    const e = this.endings[ending];
    if (this.alien) return e.place;
    return e.place.de === 'in Rente' ? txt('Rente', 'Retirement') : both((en) => (en ? `Evening of life ${e.place.en}` : `Lebensabend ${e.place.de}`));
  }

  stage(p, ending) { return p < 4 ? this.stages[p] : this.endings[ending].stage; }

  /** What appears in the log on the transition into phase p. */
  transition(p, ending) {
    if (this.alien) return crypticTxt(`faltet sich in die Phase ${this.phaseName(p, ending).de}: ${this.stage(p, ending).de}`);
    const e = this.endings[ending], stage = this.stage(p, ending);
    const retire = e.place.de === 'in Rente';
    return both((en) => {
      const head = p === 1 ? (en ? 'is now a child' : 'ist jetzt ein Kind')
        : p === 2 ? (en ? 'is now a teenager' : 'ist jetzt jugendlich')
        : p === 3 ? (en ? 'is now an adult' : 'ist jetzt erwachsen')
        : retire ? (en ? 'retires' : 'geht in Rente')
        : en ? `spends the evening of life ${e.place.en}` : `verbringt den Lebensabend ${e.place.de}`;
      return head + ': ' + (en ? stage.en : stage.de);
    });
  }

  /** The setting in phase p (youth and adulthood come from the path, the life evening from the drawn ending). */
  settingAt(p, ending) {
    return this.alien ? Setting.Alien : p < 2 ? Setting.Settled : p < 4 ? this.settings[p - 2] : this.endings[ending].setting;
  }
}

function make(def, kind) {
  const T = (s) => (kind === 'alien' ? crypticTxt(pair(s).de) : pair(s));
  return new LifeCourse(
    T(def.name), kind, def.stages.map(T),
    def.endings.map((s) => { const t = s.split('|'); return { place: T(t[0]), stage: T(t[1]), setting: settingCode(t[2][0]) }; }),
    def.mood, [...def.settings].map(settingCode));
}

const LIGHT = PATHS.light.map((d) => make(d, 'light'));
const DARK = PATHS.dark.map((d) => make(d, 'dark'));
const TURN = PATHS.turn.map((d) => make(d, 'turn'));
const ALIEN = PATHS.alien.map((d) => make(d, 'alien'));

/** Share of dark paths: 40 % without practice, ever fewer with more practice, about 1 % at 100 %. */
export const darkShare = (practice) => 0.01 + 0.39 * (1 - Math.min(1, Math.max(0, practice))) ** 2;

/** Draws a life path: about 10 % alien, 15 % with a turn, 40 % dark (less with practice), the rest bright. */
export function pickCourse(rnd, practice, stories) {
  const w = rnd();
  const pool = w < 0.10 ? ALIEN : w < 0.25 ? TURN : w < 0.25 + darkShare(practice) ? DARK : LIGHT;
  // The wish the Mind carries (see wishes.js) tilts the chances: now and then a bright life takes a path that fits it.
  const wish = stories.wish;
  if (pool === LIGHT && wish?.paths.size && rnd() < PATH_LEAN) {
    const fitting = stories.drawWhere(pool, (c) => wish.paths.has(c.name.en));
    if (fitting) return fitting;
  }
  return stories.draw(pool,rnd);
}

/** Your own reality has no predetermined path and no life phases. */
export const YOU = new LifeCourse(txt('dein Leben', 'your life'), 'light', [EMPTY, EMPTY, EMPTY, EMPTY],
  [{ place: EMPTY, stage: EMPTY, setting: Setting.Settled }], [0, 0, 0, 0, 0], [Setting.Settled, Setting.Settled]);
