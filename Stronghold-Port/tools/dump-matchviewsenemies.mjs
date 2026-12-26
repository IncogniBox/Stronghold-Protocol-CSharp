// tools/dump-matchviewsenemies.mjs
//
// server/match/match/infra.js 的 bossGroupOf 与 views.js 的 nextEnemiesFor 对拍（0.4：bossAreaOf /
// bossAreaRectOf / bossAreaMidOf / normalSideOf / dualNormal 随 shared/layout.js 一起退场）。
// 用法：node tools/dump-matchviewsenemies.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchviewsenemies.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const V = await import('../reference/app/server/match/match/views.js');
const I = await import('../reference/app/server/match/match/infra.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');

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
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

// ---- 夹具地图（与 MatchViewEnemiesParity.cs 的常量逐项一致）--------------------------------------------------------
const OWN_STAGE = {
  id: 'stage_fixture', size: [45, 60],
  routes: [
    { motion: 'WALK', start: [40, 3], end: [35, 3], checkpoints: [] },
    { motion: 'WALK', start: [30, 5], end: [35, 5], checkpoints: [] },
    { motion: 'WALK', start: [44, 30], end: [35, 30], checkpoints: [] },
    { motion: 'WALK', start: [38, 40], end: [35, 40], checkpoints: [] },
    { motion: 'FLY', start: [42, 8], end: [35, 8], checkpoints: [[42, 7], [36, 7]] },
    { motion: 'WALK', start: [3, 12], end: [3, 12], checkpoints: [] },
    { motion: 'WALK', start: [4, 50], end: [4, 50], checkpoints: [] },
    { motion: 'E_NUM', start: [41, 2], end: [35, 2], checkpoints: [] },
  ],
};
const DUAL_STAGE = {
  id: 'stage_dual', size: [19, 21],
  layout: {
    deployRects: {
      bossLeft: [1, 5, 2, 10], bossRight: [1, 5, 10, 18],
      normalLeft: [2, 10, 2, 10], normalRight: [2, 10, 10, 18],
    },
  },
};
const AREA_STAGE = {
  id: 'stage_areas', size: [45, 60],
  routes: [
    { motion: 'WALK', start: [10, 3], end: [10, 8], checkpoints: [] },
    { motion: 'WALK', start: [25, 3], end: [25, 8], checkpoints: [] },
    { motion: 'WALK', start: [40, 30], end: [35, 30], checkpoints: [] },
  ],
  layout: {
    bossAreas: [
      { battle: [6, 15, 0, 20], prep: [5, 15, 0, 20], deploy: [[7, 14, 1, 9], [7, 14, 11, 19]] },
      { battle: [20, 29, 0, 20], prep: [19, 29, 0, 20], deploy: [[21, 28, 1, 9], [21, 28, 11, 19]] },
    ],
  },
};

const stages = { ...read('stages.json'), [OWN_STAGE.id]: OWN_STAGE, [DUAL_STAGE.id]: DUAL_STAGE, [AREA_STAGE.id]: AREA_STAGE };
const data = {
  enemies: read('enemies.json'), stages, waves: read('waves.json'),
  factions: read('factions.json'), config: read('config.json'), bosses: read('bosses.json'),
};
const gd = new GameData(data, 'mode_multi_hard');

const mkWave = (spawns) => ({
  templateId: null, spawns, routes: [], extraRoutes: [], timeLimit: 120, overrides: {}, pick: null, entries: null, actions: [],
});
const mkWaves = (groups) => (groups || []).map((g) => ({ wave: mkWave(g.spawns), players: g.players }));

/** 把 infra.js（Match.prototype）的分场助手接到这个只带 MatchViews.prototype 的假对局上。 */
function mkM(c) {
  const stage = stages[c.stageId];
  const m = Object.assign(Object.create(V.MatchViews.prototype), {
    gd, stageId: c.stageId, stage,
    isSolo: !!c.isSolo, round: c.round === undefined ? 5 : c.round,
    bossWaves: c.bossWaves === undefined ? null : mkWaves(c.bossWaves),
    wave: c.spawns === undefined || c.spawns === null ? null : mkWave(c.spawns),
    devExtraEnemies: c.dev || [],
    fields: [],
    alivePlayers() {
      return (c.players || []).filter((p) => p.alive !== false)
        .map((p) => ({ playerId: p.playerId, seat: p.seat, alive: true, bounties: p.bounties || [] }));
    },
  });
  const P = I.MatchInfra.prototype;
  m.bossGroupOf = (ps) => P.bossGroupOf.call(m, ps);
  return m;
}

const mkPs = (p) => ({ playerId: p.playerId, seat: p.seat, alive: p.alive !== false, bounties: p.bounties || [] });

const p0 = (extra = {}) => ({ playerId: 'p0', seat: 0, alive: true, ...extra });
const p1 = (extra = {}) => ({ playerId: 'p1', seat: 1, alive: true, ...extra });
const p2 = (extra = {}) => ({ playerId: 'p2', seat: 2, alive: true, ...extra });
const p3 = (extra = {}) => ({ playerId: 'p3', seat: 3, alive: true, ...extra });

const SPAWNS = [
  { enemyKey: 'enemy_1422_lrsldr', count: 3, time: 2, actionIndex: 0, preview: { start: [40, 3], gate: 'upper', fly: false, elite: false } },
  { enemyKey: 'enemy_1005_yokai', count: 2, time: 1, actionIndex: 1, preview: { start: [42, 8], gate: 'lower', fly: true, elite: true } },
  { enemyKey: 'enemy_1427_lrnazg', count: 1, time: 5 },
];
const BOUNTIES = [{ card: { enemyKey: 'enemy_1422_lrsldr', count: 2 } }];
const DEV = [{ enemyKey: 'enemy_1427_lrnazg', count: 1, time: 9 }];
const TRIALS = [{ enemyKey: 'enemy_1001_bigbo', count: 1, time: 7, tag: 'boss', preview: { start: [10, 5] } }];

const cases = [];
const add = (c) => cases.push(c);

add({ stageId: OWN_STAGE.id, players: [p0()], target: 'p0' });
add({ stageId: DUAL_STAGE.id, players: [p0()], target: 'p0' });
add({ stageId: DUAL_STAGE.id, spawns: SPAWNS, players: [p0()], target: 'p0' });
add({ stageId: OWN_STAGE.id, spawns: SPAWNS, players: [p0()], target: 'p0' });
add({
  stageId: DUAL_STAGE.id, spawns: SPAWNS, isSolo: true, round: 7,
  players: [p0({ bounties: BOUNTIES })], dev: DEV, target: 'p0',
});
add({
  stageId: OWN_STAGE.id, round: 6,
  bossWaves: [{ players: ['p0', 'p1'], spawns: SPAWNS }],
  players: [p0({ bounties: BOUNTIES }), p1()], target: 'p0',
});
add({
  stageId: AREA_STAGE.id, round: 6,
  bossWaves: [
    { players: ['p0', 'p1'], spawns: SPAWNS },
    { players: ['p2', 'p3'], spawns: SPAWNS },
  ],
  players: [p0(), p1(), p2(), p3({ bounties: BOUNTIES })], target: 'p3',
});
add({
  stageId: AREA_STAGE.id, round: 6,
  bossWaves: [{ players: ['p0', 'p1'], spawns: SPAWNS }],
  players: [p2()], target: 'p2',
});
add({ stageId: DUAL_STAGE.id, spawns: SPAWNS, players: [p0(), p1(), p2(), p3()], target: 'p1' });
add({ stageId: DUAL_STAGE.id, spawns: SPAWNS, players: [p0(), p1(), p2(), p3()], target: 'p3' });
add({ stageId: DUAL_STAGE.id, spawns: SPAWNS, players: [p0({ alive: false })], target: 'p0' });

const items = [];
const probes = { cases: [] };
cases.forEach((c, i) => {
  const m = mkM(c);
  const ps = mkPs(c.players.find((p) => p.playerId === c.target));
  // 分场助手：只留 bossGroupOf（0.4 的 bossArea* / normalSideOf 已退场）
  const g = m.bossGroupOf(ps);
  items.push({ name: 'area.' + i + '.group', want: canon(g ? { side: g.side, players: g.players, spawns: g.wave.spawns } : null) });
  items.push({ name: 'next.' + i, want: canon(m.nextEnemiesFor(ps)) });
  probes.cases.push({ ...c });
});

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchviewsenemies: ' + items.length + ' items -> ' + OUT);
