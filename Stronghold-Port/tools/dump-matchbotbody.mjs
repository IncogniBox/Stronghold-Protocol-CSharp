// tools/dump-matchbotbody.mjs
//
// 上游 0.4 `server/match/bot.js` §37.61 / §37.64 身体模型对拍：`fieldModel(m, ps, true)` 的 lead 身体格与十字打击范围。
// 自缚首领站在出生格，不走路线（不需要 stage 地形）。
// 用法：node tools/dump-matchbotbody.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchbotbody.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const UP = resolve(ROOT, '..', '..', '上游', 'v0.4.2');
const B = await import(`file:///${UP.replace(/\\/g, '/')}/server/match/bot.js`);
const { GameData } = await import(`file:///${UP.replace(/\\/g, '/')}/server/match/gamedata.js`);

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const gd = new GameData({
  enemies: read('enemies.json'), stages: read('stages.json'), waves: read('waves.json'),
  factions: read('factions.json'), config: read('config.json'), bosses: read('bosses.json'),
  bands: read('bands.json'), bonds: read('bonds.json'), chess: read('chess.json'),
  items: read('items.json'), tokens: read('tokens.json'), garrisons: read('garrisons.json'),
}, 'mode_multi_hard');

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
const put = (name, value) => items.push({ name, want: canon(value) });

const mkHost = (boss) => ({
  gd, wave: null, stage: { devices: [] }, round: gd.bossRound, stageId: 's_test',
  _botPath: null, _botPathBody: null,
  bossGroupOf() { return boss; },
  normalSideOf() { return null; },
  deployFieldOf() { return null; },
});

const bossWave = (enemyKey) => ({
  templateId: 'w_boss',
  routes: [{ start: [5, 5], end: [2, 5], checkpoints: [], motion: 'WALK' }],
  spawns: [{ enemyKey, count: 1, routeIndex: 0, tag: 'boss', actionIndex: 0, mods: {} }],
});

const report = (name, boss) => {
  const m = mkHost(boss);
  const model = B.fieldModel(m, {}, true);
  put(name, {
    tiles: model.lead ? [...model.lead.tiles].sort() : null,
    strike: model.lead && model.lead.strike ? [...model.lead.strike].sort() : null,
    routes: model.routes.map((r) => ({ n: r.n, fly: r.fly, tiles: r.tiles, dwell: r.dwell, lead: !!r.lead })),
    flyTotal: model.flyTotal,
  });
};

report('left', { wave: bossWave('enemy_9013_acstmk'), side: 'L' });
report('strike', { wave: bossWave('enemy_9032_aclionk'), side: 'L' });
report('rightStrike', { wave: bossWave('enemy_9032_aclionk'), side: 'R' });
report('normalLeader', { wave: bossWave('enemy_1000_gopro_2'), side: 'L' });

writeFileSync(OUT, JSON.stringify({ items, probes: [] }, null, 1));
console.log('matchbotbody: ' + items.length + ' items -> ' + OUT);
