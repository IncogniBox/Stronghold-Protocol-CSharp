// tools/dump-matcheffecthelpers.mjs
//
// server/match/effectsMeta.js 的纯助手对拍（第 624 批）：investRepeat。
// 用法：node tools/dump-matcheffecthelpers.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matcheffecthelpers.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const { PlayerState } = await import('../reference/app/server/match/PlayerState.js');
const { EffectDispatcher, MetaRegistry } = await import('../reference/app/server/match/effectsMeta.js');
const Board = await import('../reference/app/server/match/board.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const tables = {
  enemies: read('enemies.json'), stages: read('stages.json'), waves: read('waves.json'),
  factions: read('factions.json'), config: read('config.json'), bosses: read('bosses.json'),
  bands: read('bands.json'), bonds: read('bonds.json'), chess: read('chess.json'),
  items: read('items.json'), tokens: read('tokens.json'), garrisons: read('garrisons.json'),
};
const gd = new GameData({ ...tables }, 'mode_multi_hard');

// 注入：投资人改成本 3 / 里程碑 50
const bonds2 = structuredClone(tables.bonds);
bonds2.investShip.bb = { count: 3, layer: 0 };
bonds2.investShip.layerMilestones = [{ layer: 50, mode: 'reach', effect: 'bond_layer_char_garrison_bonus' }];
const gd2 = new GameData({ ...tables, bonds: bonds2 }, 'mode_multi_hard');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  if (v instanceof Map) return canon(Object.fromEntries(v));
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const items = [];
const probes = [];
const put = (name, value) => items.push({ name, want: canon(value) });

const noop = () => {};
const mkM = (gameData) => {
  const m = {
    gd: gameData, round: 7, phase: 'PREP', players: new Map(), nextUid: () => 1,
    deployFieldOf: () => null, bossAreaOf: () => ({ index: -1 }),
    deployMapFor: () => Board.buildDeployMap(null), deployLayoutOf: () => null,
    dispatch: noop, markPrivate: noop, tickerFor: noop, rules: null, behaviour: null, dev: false,
    alivePlayers: () => [], sendTo: noop,
  };
  return m;
};
const mkPs = (m, bonds = {}) => {
  const ps = new PlayerState(m, { seat: 0, playerId: 'p0', name: 'p0', isBot: true, connected: true });
  ps.bonds = bonds;
  return ps;
};

// ---- investRepeat ------------------------------------------------------------------------------
{
  const m = mkM(gd);
  const D = new EffectDispatcher(m, new MetaRegistry());
  const r = (bonds) => D.investRepeat(mkPs(m, bonds));
  const state = (active, layers) => ({ investShip: { active, layers } });
  put('invest', {
    none: r({}),
    inactive: r(state(false, 50)),
    l0: r(state(true, 0)),
    l99: r(state(true, 99)),
    l100: r(state(true, 100)),
    l150: r(state(true, 150)),
  });
  const m2 = mkM(gd2);
  const D2 = new EffectDispatcher(m2, new MetaRegistry());
  put('investCustom', {
    l49: D2.investRepeat(mkPs(m2, state(true, 49))),
    l50: D2.investRepeat(mkPs(m2, state(true, 50))),
  });
  probes.push({ name: 'invest' });
}

// ---- reconTraitExtra：0.4 已随侦察模式整块删除 --------------------------------------------------

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matcheffecthelpers: ' + items.length + ' items -> ' + OUT);
