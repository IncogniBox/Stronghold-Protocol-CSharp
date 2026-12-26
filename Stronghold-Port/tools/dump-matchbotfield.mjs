// tools/dump-matchbotfield.mjs
//
// server/match/bot.js 的战场路线模型对拍（第 605 批）：fieldModel / airflowOf。
// 用法：node tools/dump-matchbotfield.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchbotfield.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const B = await import('../reference/app/server/match/bot.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const gd = new GameData({
  enemies: read('enemies.json'), stages: read('stages.json'), waves: read('waves.json'),
  factions: read('factions.json'), config: read('config.json'), bosses: read('bosses.json'),
  bands: read('bands.json'), bonds: read('bonds.json'), chess: read('chess.json'),
  items: read('items.json'), tokens: read('tokens.json'),
}, 'mode_multi_hard');

const GROUND = 'enemy_1000_gopro_2';
const FLY = 'enemy_1005_yokai';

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

const mkHost = (opts = {}) => ({
  gd, wave: opts.wave ?? null, stage: opts.stage ?? null, round: opts.round ?? 7,
  stageId: 's_test', _botPath: null,
  bossGroupOf() { return opts.boss ?? null; },
  normalSideOf() { return opts.side ?? null; },
  deployFieldOf() { return opts.field ?? null; },
});

const state = (m, model) => ({
  key: model.key ?? null,
  routes: model.routes.map((r) => ({
    n: r.n, fly: r.fly, tiles: r.tiles, tileTime: r.tileTime, hp: r.hp, dwell: r.dwell,
  })),
  index: Object.fromEntries(model.index || []),
  ground: Object.fromEntries(model.ground || []),
  flyTotal: model.flyTotal,
  airflow: Object.fromEntries(model.airflow || []),
  armor: model.armor,
  cachedKey: m._botPath ? m._botPath.key : null,
});

const gpaths = {
  '12,5->9,5': [[12, 5], [11, 5], [10, 5], [9, 5]],
  '12,7->9,7': [[12, 7], [11, 7], [10, 7], [9, 7]],
};

const normalWave = {
  templateId: 'w_test',
  routes: [
    { start: [12, 5], end: [9, 5], checkpoints: [], motion: 'WALK' },
    { start: [12, 7], end: [9, 7], checkpoints: [], motion: 'FLY' },
  ],
  spawns: [
    { enemyKey: GROUND, count: 2, routeIndex: 0, tag: null, actionIndex: 0, mods: { hpMul: 1.5 } },
    { enemyKey: FLY, count: 3, routeIndex: 1, tag: null, actionIndex: 0, mods: {} },
    { enemyKey: GROUND, count: 9, routeIndex: 0, tag: 'part', actionIndex: 0, mods: {} },
  ],
};

// ---- normal：地面 + 飞行路线、护甲份额、索引与流向 ---------------------------------------------------
{
  const m = mkHost({ wave: normalWave, stage: { groundPaths: gpaths, devices: [] } });
  const model = B.fieldModel(m, null);
  put('normal', state(m, model));
  probes.push({ name: 'normal' });
}

// ---- cache：同一回合复用缓存 -------------------------------------------------------------------------
{
  const m = mkHost({ wave: normalWave, stage: { groundPaths: gpaths, devices: [] } });
  const first = B.fieldModel(m, null);
  const second = B.fieldModel(m, null);
  put('cache', {
    firstKey: first.key, cachedKey: m._botPath.key, sameCount: first.routes.length === second.routes.length,
    routesAfter: m._botPath.routes.length,
  });
  probes.push({ name: 'cache' });
}

// ---- bossL / bossR：首领场模板映射到自家棋盘 --------------------------------------------------------
{
  const bossWave = {
    templateId: 'w_boss',
    routes: [{ start: [5, 5], end: [2, 5], checkpoints: [], motion: 'WALK' }],
    spawns: [{ enemyKey: GROUND, count: 1, routeIndex: 0, tag: 'boss', actionIndex: 0, mods: {} }],
  };
  const m = mkHost({ boss: { wave: bossWave, side: 'L' }, stage: { devices: [] } });
  put('bossL', state(m, B.fieldModel(m, null)));
  probes.push({ name: 'bossL' });
}
{
  const bossWave = {
    templateId: 'w_boss',
    routes: [{ start: [5, 15], end: [2, 15], checkpoints: [], motion: 'WALK' }],
    spawns: [{ enemyKey: GROUND, count: 1, routeIndex: 0, tag: 'boss', actionIndex: 0, mods: {} }],
  };
  const m = mkHost({ boss: { wave: bossWave, side: 'R' }, stage: { devices: [] } });
  put('bossR', state(m, B.fieldModel(m, null)));
  probes.push({ name: 'bossR' });
}

// ---- fallback：没有可用的地面路线时退回地图地面路径 ------------------------------------------------
{
  const wave = {
    templateId: 'w_off',
    routes: [
      { start: [20, 30], end: [20, 31], checkpoints: [], motion: 'WALK' },
      { start: [20, 31], end: [20, 32], checkpoints: [], motion: 'FLY' },
    ],
    spawns: [
      { enemyKey: GROUND, count: 1, routeIndex: 0, tag: null, actionIndex: 0, mods: {} },
      { enemyKey: FLY, count: 1, routeIndex: 1, tag: null, actionIndex: 0, mods: {} },
    ],
  };
  const m = mkHost({ wave, stage: { groundPaths: gpaths, devices: [] } });
  put('fallback', state(m, B.fieldModel(m, null)));
  probes.push({ name: 'fallback' });
}

// ---- airflow：吹风装置覆盖的格与朝向 ---------------------------------------------------------------
{
  const stage = {
    groundPaths: gpaths,
    devices: [
      { role: 'blower', active: true, dir: 'RIGHT', skill: { bb: { 'blower_s_character[equal].atk': 0.2 } }, rangeTiles: [[11, 5], [12, 6]] },
      { role: 'blower', active: false, dir: 'UP', skill: { bb: {} }, rangeTiles: [[10, 5]] },
      { role: 'crate', active: true, dir: 'UP', rangeTiles: [[9, 5]] },
    ],
  };
  const m = mkHost({ wave: normalWave, stage });
  put('airflow', state(m, B.fieldModel(m, null)));
  probes.push({ name: 'airflow' });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchbotfield: ' + items.length + ' items -> ' + OUT);
