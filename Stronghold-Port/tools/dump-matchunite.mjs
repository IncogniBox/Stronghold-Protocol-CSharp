// tools/dump-matchunite.mjs
//
// server/match/unite.js（联防规划 / LP 归属）与 server/match/unite100.mjs（100 席按队规划）的对拍。
// 夹具是 7 位合成棋手（两个小队）+ 每位棋手的战果；敌人记录取真实 enemies.json。
// 用法：node tools/dump-matchunite.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchunite.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const U = await import('../reference/app/server/match/unite.js');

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

const enemies = JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data/enemies.json'), 'utf8'));
const gd = { enemy: (k) => enemies[k], unite: { maxHelpers: 2 }, modeId: 'mode_multi_hard' };

const mk = (seat, board, bonds, layers, pending, bounties, alive = true) => ({
  seat, playerId: 'p' + seat, alive,
  board: new Map(board.map((p, i) => ['k' + i, p])),
  bonds, layers: layers || {}, pendingLayerGains: pending || null, bounties: bounties || [],
  get deployCount() { return [...this.board.values()].filter((p) => p.kind === 'chess').length; },
});
const P = [
  mk(0,
    [{ kind: 'chess', uid: 1 }, { kind: 'chess', uid: 2 }, { kind: 'token', uid: 3 }],
    { b1: { active: true, layers: 0 } }, { b1: 0 }, { b1: 2 },
    [{ id: 'c1', card: { enemyKey: 'enemy_1422_lrsldr', coin: 5, payout: 'kill' } }]),
  mk(1, [{ kind: 'chess', uid: 4 }], { b1: { active: true } }, { b1: 1 }, null, []),
  mk(2, [], {}, {}, null, []),
  mk(3, [{ kind: 'chess', uid: 7 }, { kind: 'chess', uid: 8 }, { kind: 'chess', uid: 9 }],
    { b7: { active: true, layers: 2 } }, {}, null, []),
  mk(4, [{ kind: 'chess', uid: 10 }], {}, {}, null, []),
  mk(5, [{ kind: 'chess', uid: 11 }, { kind: 'chess', uid: 12 }], {}, {}, null, []),
  mk(6, [{ kind: 'chess', uid: 13 }], {}, {}, null, []),
];
const RESULTS = new Map([
  ['p0', { leaked: [
    { enemyKey: 'enemy_1422_lrsldr', mods: { bountyId: 'c1' }, lpr: 1, tag: 'bounty' },
    { enemyKey: 'nope' },
    { enemyKey: 'enemy_1005_yokai', counted: false },
  ], perfect: false }],
  ['p1', { leaked: [
    { enemyKey: 'enemy_1005_yokai', mods: { bountyId: 'cX' } },
    { enemyKey: 'enemy_1427_lrnazg', mods: { bountyCoins: 2.7 } },
  ], perfect: false }],
  ['p2', { leaked: [], perfect: true, unitsEnd: [] }],
  ['p3', { leaked: [], perfect: true, unitsEnd: [{ uid: 7, alive: true }, { uid: 8, alive: false }] }],
  ['p4', { leaked: [{ enemyKey: 'enemy_1005_yokai' }], perfect: false }],
  ['p5', { leaked: [], perfect: true, unitsEnd: [] }],
  ['p6', { leaked: [], perfect: true }],
]);
const m = {
  isSolo: false, variant: false, gd, order: P, players: new Map(P.map((p) => [p.playerId, p])),
  alivePlayers: () => P.slice(),
};
const planSummary = (plan) => (plan ? {
  helpers: (plan.helpers || []).map((p) => p.playerId),
  leakers: (plan.leakers || []).map((p) => p.playerId),
  leaked: plan.leaked || [],
  notReentered: [...(plan.notReentered || new Map()).entries()].sort((a, b) => (a[0] < b[0] ? -1 : 1)),
} : null);

put('helperStats', P.map((ps) => U.helperStats(m, ps, RESULTS)));
put('helperOrder', [
  U.helperOrder(m, [P[2], P[3]], RESULTS).map((p) => p.playerId),
  U.helperOrder(m, [P[5], P[6]], RESULTS).map((p) => p.playerId),
  U.helperOrder(m, [P[2], P[3], P[5]], RESULTS).map((p) => p.playerId),
]);
put('planUnite', planSummary(U.planUnite(m, RESULTS)));
put('planUnite.solo', U.planUnite({ ...m, isSolo: true }, RESULTS));
// ---- 联防战场配置（uniteBattleOpts） ------------------------------------------------------------------------------
{
  const { GameData } = await import('../reference/app/server/match/gamedata.js');
  const waves = JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data/waves.json'), 'utf8'));
  const factions = JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data/factions.json'), 'utf8'));
  const config = JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data/config.json'), 'utf8'));
  const gdu = new GameData({ enemies, waves, factions, config }, 'mode_multi_hard');
  const DUAL_STAGE = {
    id: 'stage_dual', size: [45, 60],
    layout: {
      deployRects: {
        bossLeft: [1, 5, 2, 10], bossRight: [1, 5, 10, 18],
        normalLeft: [35, 38, 2, 10], normalRight: [35, 38, 10, 18],
      },
    },
  };

  const helper = (pid, board, unitsEnd) => {
    const ps = mk(0, board, {}, {}, null, []);
    ps.playerId = pid;
    ps.battleInput = ({ side, colOffset, carry, reached }) => ({ side, colOffset, carry, reached });
    return { ps, r: unitsEnd ? { unitsEnd } : null };
  };
  const h1 = helper('h1',
    [{ kind: 'chess', uid: 1 }, { kind: 'chess', uid: 2 }, { kind: 'token', uid: 3 }],
    [{ uid: 1, alive: true, hpPct: 0.4, sp: 3 }, { uid: 3, alive: true, sp: 2 }, { uid: 2, alive: false }]);
  const h2 = helper('h2', [{ kind: 'chess', uid: 7 }], null);
  const leak1 = { enemyKey: 'enemy_1422_lrsldr', mods: { hpMul: 1.5 }, sourcePlayerId: 'p0' };
  const leak2 = { enemyKey: 'enemy_1005_yokai', mods: null, sourcePlayerId: 'p0' };
  const mkOpts = (plan, lastResults, stageId, round) => {
    const log = [];
    const mm = {
      gd: gdu, stageId, round, lastResults,
      dispatch: (ps, hook, ev) => log.push([ps.playerId, hook, ev.kind, ev.round, ev.spawns.length]),
    };
    const out = U.uniteBattleOpts(mm, plan, 120);
    return {
      wave: { templateId: out.wave.templateId, spawns: out.wave.spawns },
      players: out.players.map((p) => ({ side: p.side, colOffset: p.colOffset, carry: p.carry, reached: p.reached })),
      log,
    };
  };
  const plan2 = { helpers: [h1.ps, h2.ps], leakers: [], leaked: [leak1, leak2], notReentered: new Map() };
  const plan1 = { helpers: [h1.ps], leakers: [], leaked: [leak1, leak2], notReentered: new Map() };
  put('uniteBattleOpts', [
    mkOpts(plan2, new Map([['h1', h1.r]]), null, 5),
    mkOpts(plan2, new Map([['h1', h1.r]]), 'stage_dual', 5),
    mkOpts(plan1, new Map([['h1', h1.r]]), null, 7),
    mkOpts(plan2, new Map(), 'stage_dual', 9),
    mkOpts({ helpers: [], leakers: [], leaked: [], notReentered: new Map() }, new Map(), null, 3),
  ]);
}

writeFileSync(OUT, JSON.stringify({ items: Object.entries(got).map(([name, want]) => ({ name, want })) }, null, 1));
console.log('matchunite: ' + Object.keys(got).length + ' items -> ' + OUT);
