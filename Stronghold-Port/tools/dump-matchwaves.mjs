// tools/dump-matchwaves.mjs
//
// server/match/waves.js 的对拍基线（0.4：shared/layout.js 退场，自绘地图路线 / 预览坑位缩放 / 联防路线规划
// / stageBossIdsFor 都已移除）。真实 data/*.json 上的 GameData + 一份手写路线表。
// 用法：node tools/dump-matchwaves.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchwaves.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const W = await import('../reference/app/server/match/waves.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');
const { createRng } = await import('../reference/app/server/sim/rng.js');

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (typeof v === 'function') return '"fn"';
  if (v instanceof Set) return canon([...v].sort());
  if (v instanceof Map) return canon([...v.entries()].sort((a, b) => (a[0] < b[0] ? -1 : a[0] > b[0] ? 1 : 0)));
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const got = {};
const put = (name, value) => { got[name] = canon(value); };

// 手写路线表（只用于 routeByMotion；0.4 不再从地图自绘路线取）
const ownRoutes = [
  { motion: 'WALK', start: [40, 3], end: [35, 3], checkpoints: [] },
  { motion: 'WALK', start: [30, 5], end: [35, 5], checkpoints: [] },
  { motion: 'WALK', start: [44, 30], end: [35, 30], checkpoints: [] },
  { motion: 'WALK', start: [38, 40], end: [35, 40], checkpoints: [] },
  { motion: 'FLY', start: [42, 8], end: [35, 8], checkpoints: [[42, 7], [36, 7]] },
  { motion: 'WALK', start: [3, 12], end: [3, 12], checkpoints: [] },
  { motion: 'WALK', start: [4, 50], end: [4, 50], checkpoints: [] },
  { motion: 'E_NUM', start: [41, 2], end: [35, 2], checkpoints: [] },
];

const enemies = read('enemies.json');
const data = {
  enemies, stages: read('stages.json'), waves: read('waves.json'), factions: read('factions.json'),
  config: read('config.json'), bosses: read('bosses.json'),
};
const gd = new GameData(data, 'mode_multi_hard');

// ---- 纯函数 -------------------------------------------------------------------------------------------------------
put('roundHalfEven', [-2.5, -1.5, -0.5, 0.5, 1.5, 2.5, 3.4999, 1.2, 0, 10].map(W.roundHalfEven));
{
  const rng = createRng(1234);
  const pairs = [['a', 3], ['b', 1], ['c', '2'], ['d', 0], ['e', -1], ['f', 4]];
  put('weightedPick', [
    W.weightedPick(rng, pairs), W.weightedPick(rng, pairs), W.weightedPick(rng, pairs),
    W.weightedPick(rng, []), W.weightedPick(rng, [['z', 0]]), W.weightedPick(rng, [['y', null], ['x', 1]]),
  ]);
}

// ---- 敌方属性 -----------------------------------------------------------------------------------------------------
const KEYS = [
  'enemy_1422_lrsldr', 'enemy_1427_lrnazg', 'enemy_1425_lrcmra', 'enemy_1005_yokai',
  'enemy_1042_frostd', 'enemy_1040_bombd', 'enemy_1000_gopro_2', 'enemy_1041_lazerd',
  'enemy_1069_icebrk_2', 'enemy_1269_nhfly', 'enemy_1001_bigbo', 'enemy_9012_acloon', 'nope',
];
put('isFlyKey', KEYS.map((k) => [k, W.isFlyKey(gd, k)]));
put('attrPower', KEYS.map((k) => [k, W.attrPower(gd, k)]));
put('classOf', KEYS.map((k) => [k, W.classOf(gd, k)]));
put('replacedCount', [
  ['N->NF', W.replacedCount(gd, 'enemy_1422_lrsldr', 5, 'enemy_1005_yokai')],
  ['N->E', W.replacedCount(gd, 'enemy_1422_lrsldr', 5, 'enemy_1427_lrnazg')],
  ['NF->N', W.replacedCount(gd, 'enemy_1005_yokai', 5, 'enemy_1422_lrsldr')],
  ['NF->EF', W.replacedCount(gd, 'enemy_1005_yokai', 5, 'enemy_1042_frostd')],
  ['E->boss', W.replacedCount(gd, 'enemy_1427_lrnazg', 3, 'enemy_1001_bigbo')],
  ['tok', W.replacedCount(gd, 'enemy_1069_icebrk_2', 5, 'enemy_1269_nhfly')],
  ['missing', W.replacedCount(gd, 'enemy_1422_lrsldr', 5, 'nope')],
]);

// ---- 预览 ---------------------------------------------------------------------------------------------------------
put('gateOf', [
  [[9, 10], undefined], [[12, 10], undefined], [[3, 10], undefined], [[3, 10], true], [[3, 10], false],
  [[18, 2], undefined], [[20, 2], false], [null, undefined], [[25.5, 1], undefined], [[12, 4], true],
].map(([start, leader]) => W.gateOf(start, leader)));
const routes = gd.wave('act1autochess_escaped_single').routes;

// ---- 路线 ---------------------------------------------------------------------------------------------------------
put('routeByMotion', [
  W.routeByMotion(routes, true), W.routeByMotion(routes, false),
  W.routeByMotion(routes, true, 'L'), W.routeByMotion(routes, false, 'R'),
  W.routeByMotion(ownRoutes, false, 'R'), W.routeByMotion(ownRoutes, true, 'L'),
  W.routeByMotion(ownRoutes, true, 'R'),
  W.routeByMotion([], false),
]);

// ---- 联防出怪 -----------------------------------------------------------------------------------------------------
const LEAKED = [
  { enemyKey: 'enemy_1422_lrsldr', mods: null, sourcePlayerId: 'p1' },
  { enemyKey: 'enemy_1422_lrsldr', mods: { hpMul: 1.2, slot: 'N' }, sourcePlayerId: 'p1' },
  { enemyKey: 'enemy_1422_lrsldr', mods: null, sourcePlayerId: 'p2', bounty: { coins: 3, ownerPlayerId: 'p2' }, tag: 'bounty' },
  { enemyKey: 'enemy_1005_yokai', mods: null, sourcePlayerId: 'p2' },
  { enemyKey: 'enemy_1042_frostd', mods: null, sourcePlayerId: 'p1', isToken: false },
  { enemyKey: 'enemy_1069_icebrk_2', mods: null, sourcePlayerId: 'p1' },
  { enemyKey: 'enemy_1269_nhfly', mods: null, sourcePlayerId: 'p2' },
  { enemyKey: 'enemy_1001_bigbo', mods: null, sourcePlayerId: 'p2' },
  { enemyKey: 'nope', mods: null, sourcePlayerId: 'p1' },
  { enemyKey: 'enemy_9012_acloon', mods: null, sourcePlayerId: 'p1', isToken: true },
];
put('buildUniteWave', [
  W.buildUniteWave(gd, LEAKED, 1, 120),
  W.buildUniteWave(gd, LEAKED, 2, 120),
  W.buildUniteWave(gd, LEAKED, 1, 120),
  W.buildUniteWave(gd, LEAKED, 2, 120),
  W.buildUniteWave(gd, [], 1, 120),
  W.buildUniteWave(gd, LEAKED, 1, 120),
]);

// ---- 预告 ---------------------------------------------------------------------------------------------------------
{
  const built = W.buildUniteWave(gd, LEAKED, 2, 120);
  const spawns = [
    ...built.spawns.slice(0, 8),
    { enemyKey: 'enemy_1001_bigbo', count: 1, time: 0, tag: 'boss', preview: { gate: 'upper', start: [3, 12], fly: false, elite: true, boss: true } },
    { enemyKey: 'enemy_1001_bigbo', count: 2, time: 1, tag: 'part', preview: { gate: 'lower', start: [4, 20], fly: false, elite: true, boss: false } },
    { enemyKey: 'enemy_1422_lrsldr', count: 2.7, time: 0, source: 'bounty', preview: { gate: 'upper', start: [30, 4], fly: false, elite: false, boss: false } },
  ];
  put('previewOf', [W.previewOf(spawns), W.previewOf(spawns), W.previewOf([])]);
}

// ---- 模式抽取 / 回合表 -------------------------------------------------------------------------------------------
const gdMulti = new GameData(data, 'mode_multi_hard');
const gdSolo = new GameData(data, 'mode_single_funny');
const briefSetup = (s) => ({
  stageId: s.stageId, factions: s.factions, bossId: s.bossId, hiddenBossId: s.hiddenBossId,
  typeSlots: s.typeSlots, picks: s.picks,
});
put('setupMatchWaves', [
  ...[1, 2, 3, 4].map((seed) => briefSetup(W.setupMatchWaves(gdMulti, createRng(seed)))),
  ...[11, 12].map((seed) => briefSetup(W.setupMatchWaves(gdSolo, createRng(seed)))),
]);
{
  const s = W.setupMatchWaves(gdMulti, createRng(11));
  const rng = createRng(99);
  put('pickRoundEntry', [
    ...Array.from({ length: 15 }, (_, i) => W.pickRoundEntry(gdMulti, rng, s.typeSlots[i], i + 1)),
    W.pickRoundEntry(gdMulti, rng, 'NOSUCH', 3),
    W.pickRoundEntry(gdMulti, rng, 'DOT', 20),
  ]);
  put('makeTypeSchedule', [1, 2, 3].map((seed) => W.makeTypeSchedule(gdMulti, createRng(seed), ['FLY', 'TIMES', 'ELEMENT'])));
  put('roundPick.plain', Array.from({ length: 5 }, (_, i) => W.roundPick(gdMulti, createRng(300 + i), ['FLY', 'TIMES', 'ELEMENT'], i + 1)));
  put('roundPick.setup', Array.from({ length: 15 }, (_, i) => W.roundPick(gdMulti, null, s, i + 1)));
  put('scale', [1, 5, 9, 14, 15].map((r) => W.roundMods(W.scaleFor(gdMulti, r))));
}

// ---- 普通 / boss 波次 ---------------------------------------------------------------------------------------------
const sMulti = W.setupMatchWaves(gdMulti, createRng(2));
const sSolo = W.setupMatchWaves(gdSolo, createRng(3));
const normals = (gd, setup, rounds) => rounds.map((r) => W.buildNormalWave(gd, createRng(1000 + r), setup, r));
put('buildNormalWave', [
  ...normals(gdMulti, sMulti, [1, 2, 5, 7, 9, 13, 14, 15]),
  ...normals(gdSolo, sSolo, [1, 5, 9]),
]);
put('buildNormalWave.plain', [W.buildNormalWave(gdMulti, createRng(77), ['FLY', 'TIMES', 'ELEMENT'], 4)]);
put('buildBossWave', [
  W.buildBossWave(gdMulti, createRng(7), sMulti, 14, { bossId: sMulti.bossId, solo: false }),
  W.buildBossWave(gdMulti, createRng(7), sMulti, 14, { bossId: sMulti.bossId, solo: true }),
  W.buildBossWave(gdMulti, createRng(8), sMulti, 15, { bossId: sMulti.hiddenBossId, solo: false }),
  W.buildBossWave(gdMulti, createRng(8), sMulti, 15, { bossId: sMulti.hiddenBossId, solo: true }),
  W.buildBossWave(gdSolo, createRng(9), sSolo, 9, { bossId: sSolo.bossId, solo: true }),
]);
{
  const wave = W.buildNormalWave(gdMulti, createRng(3), sMulti, 5);
  const bounties = [
    { id: 'b1', card: { enemyKey: 'enemy_1422_lrsldr', count: 2, coin: 5 } },
    { id: 'b2', card: { enemyKey: 'enemy_1005_yokai', count: 3, coin: 0, payout: 'perfect' } },
    { id: 'b3', card: { enemyKey: 'enemy_1427_lrnazg', count: 1.5, coin: 2.7 } },
    { id: 'b4', card: { enemyKey: 'nope', count: 1 } },
    { id: 'b5', card: { enemyKey: 'enemy_1069_icebrk_2', count: 1 } },
  ];
  put('bounty', [
    W.bountySpawns(gdMulti, 5, wave, bounties, 'p1'),
    W.bountySpawns(gdMulti, 5, wave, bounties, 'p2', { solo: true, side: 'L' }),
    W.withBounties(gdMulti, 5, wave, bounties, 'p1'),
    W.withBounties(gdMulti, 5, wave, bounties, 'p2', { side: 'R' }),
    W.withBounties(gdMulti, 5, wave, [], 'p1'),
  ]);
}

writeFileSync(OUT, JSON.stringify({ items: Object.entries(got).map(([name, want]) => ({ name, want })) }, null, 1));
console.log('matchwaves: ' + Object.keys(got).length + ' items -> ' + OUT);
