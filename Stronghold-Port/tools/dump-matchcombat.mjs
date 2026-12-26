// tools/dump-matchcombat.mjs
//
// server/match/match/combat.js 的**选项装配**对拍（第 569 批）：
//   _sanitizeSpawns / _normalOpts；以及 _collectSimErrors / _finishCombat / _afterCombat。
// 0.4：大战场（shared/layout.js、双人半场 _normalPairOpts、_normalFieldId / dualColOffset）退场，
//      一位棋手一块普通场地，普通带恒 GEO.NORMAL_RECT。
// 用法：node tools/dump-matchcombat.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchcombat.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const S = await import('../reference/app/server/match/match/combat.js');
const W = await import('../reference/app/server/match/waves.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');
const { createRng } = await import('../reference/app/server/sim/rng.js');

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));

// ---- 自绘地图夹具（与 MatchWavesParity.cs / dump-matchwaves.mjs 的同名常量逐项一致）----------------------------------
const OWN_STAGE = {
  id: 'stage_fixture',
  size: [45, 60],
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

const data = {
  enemies: read('enemies.json'),
  stages: { ...read('stages.json'), [OWN_STAGE.id]: OWN_STAGE },
  waves: read('waves.json'),
  factions: read('factions.json'),
  config: read('config.json'),
  bosses: read('bosses.json'),
};
const gd = new GameData(data, 'mode_multi_hard');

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

const OFFICIAL_STAGE = 'act1autochess_m01';

const FACTIONS = ['FLY', 'TIMES', 'ELEMENT'];
const waveOfficial = W.buildNormalWave(gd, createRng(77), FACTIONS, 4, OFFICIAL_STAGE);
const wavePlain = W.buildNormalWave(gd, createRng(77), FACTIONS, 4, null);
const waveOverrides = { ...wavePlain, overrides: { hpMul: 1.5, atkMul: 0.8 } };

const BOUNTIES = [
  {
    id: 'bounty:1', roundsLeft: 1,
    card: {
      effectId: 'eff_a', name: '悬赏A', desc: '描述', tier: 2, coin: 3, payout: 'kill', rounds: 1,
      multiRound: false, enemyKey: 'enemy_1422_lrsldr', count: 2,
    },
  },
];

const items = [];
const probes = { sanitize: [], single: [], finish: [] };
const put = (name, value) => items.push({ name, want: canon(value) });

// 假棋手：battleInput 只回一个可比的形状（C# 侧由宿主给同样一份）。
const mkPs = (id, seat, bounties = []) => ({
  playerId: id,
  seat,
  bounties,
  battleInput({ side, colOffset }) {
    return { units: [], side, colOffset, player: id };
  },
});

const mkMatch = (c) => Object.assign(Object.create(S.MatchCombat.prototype), {
  gd,
  stageId: c.stageId,
  modeId: 'mode_multi_hard',
  round: c.round,
  seed: c.seed,
  wave: c.wave,
  dispatch(ps, hook, ev) {
    if (!c.mutate) return;
    // 钩子改 input / 就地追加一只敌人：两条都要落到选项里
    ev.input = { ...ev.input, touched: true };
    ev.spawns.push({ enemyKey: 'enemy_1427_lrnazg', time: 99, count: 1, interval: 0, routeIndex: 0 });
  },
});

// ---- _sanitizeSpawns ----------------------------------------------------------------------------------------------
const SANITIZE = [
  [
    { enemyKey: 'enemy_1422_lrsldr', time: 1, mods: { slot: 'N' }, bounty: { coins: 3.7 } },
    { enemyKey: 'nope' },
    null,
    'str',
    { enemyKey: 'enemy_1422_lrsldr', mods: null, bounty: { coins: -2 } },
    { enemyKey: 'enemy_1422_lrsldr', mods: { bountyId: 'b1' }, bounty: { coins: 5 } },
    { enemyKey: 'enemy_1422_lrsldr', mods: { bountyCoins: 2 }, bounty: { coins: 5 } },
    { enemyKey: 'enemy_1422_lrsldr', ownerPlayerId: 'p9', bounty: { coins: '4.9' } },
    { enemyKey: 'enemy_1005_yokai', bounty: { coins: 0 } },
  ],
  [],
];
SANITIZE.forEach((list, i) => {
  put('sanitize.' + i + '.owner', S.MatchCombat.prototype._sanitizeSpawns.call({ gd }, list, 'p1'));
  put('sanitize.' + i + '.none', S.MatchCombat.prototype._sanitizeSpawns.call({ gd }, list));
  probes.sanitize.push({ list, ownerPlayerId: 'p1' });
});

// ---- _normalOpts --------------------------------------------------------------------------------------------------
const SINGLE = [
  { stageId: OFFICIAL_STAGE, round: 4, seed: 12345, wave: waveOfficial },
  { stageId: OFFICIAL_STAGE, round: 4, seed: 12345, wave: waveOverrides, mutate: true },
  { stageId: OFFICIAL_STAGE, round: 4, seed: 12345, wave: wavePlain, bounties: BOUNTIES },
];

SINGLE.forEach((c, i) => {
  const m = mkMatch(c);
  const ps = mkPs('p0', 2, c.bounties ? JSON.parse(JSON.stringify(c.bounties)) : []);
  put('single.' + i, m._normalOpts(ps));
  probes.single.push({
    case: i, stageId: c.stageId, round: c.round, seed: c.seed,
    waveKey: c.wave === waveOverrides ? 'overrides' : c.wave === waveOfficial ? 'official' : 'plain',
    bounties: c.bounties || null, mutate: !!c.mutate,
  });
});

// ---- _collectSimErrors / _finishCombat / _afterCombat -------------------------------------------------------------
const mkFinish = (c) => {
  const log = [];
  const players = new Map();
  for (const p of c.players || []) {
    players.set(p.id, {
      playerId: p.id, seat: p.seat || 0, board: new Map(), bonds: {}, layers: {},
      deployCount: p.units || 0, marks: p.marks === undefined ? null : p.marks, pendingLayerGains: null,
      dirty() { log.push(['dirty', this.playerId]); },
    });
  }
  const fields = (c.fields || []).map((f) => ({
    fieldId: f.fieldId, kind: f.kind || 'normal', players: f.players.slice(),
    battle: { errors: (f.errors || []).map((e) => e) }, live: true,
  }));
  const m = Object.assign(Object.create(S.MatchCombat.prototype), {
    gd, phase: c.phase, fields, players, lastResults: new Map(), simErrors: 0, simErrorLog: new Map(),
    deadline: c.deadline === undefined ? 1234 : c.deadline,
    isSolo: !!c.isSolo, variant: !!c.variant,
    _stopClientCombat() { log.push(['stopClient']); },
    markPublic() { log.push(['markPublic']); },
    scaled(ms) { return ms * (c.timerScale || 1); },
    later(ms, fn) { log.push(['later', ms]); if (c.runLater) fn(); },
    alivePlayers() { return (c.alive || []).map((id) => players.get(id)).filter(Boolean); },
    startUnite(plan) { log.push(['startUnite', !!plan]); },
    settle(boss, extra) { log.push(['settle', boss, extra]); },
  });
  return { m, log, players };
};

const FINISH_CASES = [
  { phase: 'PREP', fields: [{ fieldId: 'n:p0', players: ['p0'] }], results: { 'n:p0': { errors: 1, perPlayer: {} } }, players: [{ id: 'p0' }] },
  {
    method: 'collect', phase: 'COMBAT', players: [{ id: 'p0' }],
    fields: [{
      fieldId: 'n:p0', players: ['p0'],
      errors: [
        { label: 'damage', who: 'p1', message: 'boom' },
        { label: 'damage', who: 'p1', message: 'boom' },
        { label: 'skill', who: null, message: 'nope', stack: 'at x' },
        { label: 'skill', who: '', message: 'nope' },
        null, 'str',
      ],
    }],
    results: { 'n:p0': { errors: 3 } },
  },
  {
    phase: 'COMBAT', timerScale: 1.5, players: [{ id: 'p0' }],
    fields: [{ fieldId: 'n:p0', players: ['p0'], errors: [{ label: 'damage', who: 'p0', message: 'boom' }] }],
    results: {
      'n:p0': {
        errors: 2,
        perPlayer: { p0: { killed: 3, total: 5, perfect: false, layerGains: { bond_a: 2 }, marks: { taunt: 1 } } },
      },
    },
  },
  {
    phase: 'COMBAT', runLater: true, isSolo: true, players: [{ id: 'p0' }],
    fields: [{ fieldId: 'n:p0', players: ['p0'] }],
    results: { 'n:p0': { perPlayer: { p0: { killed: 1, total: 1 } } } },
  },
  {
    phase: 'COMBAT', runLater: true, alive: ['p0', 'p1'],
    players: [{ id: 'p0', seat: 1 }, { id: 'p1', seat: 2 }],
    fields: [{ fieldId: 'n:p0+n:p1', players: ['p0', 'p1'] }],
    results: {
      'n:p0+n:p1': {
        perPlayer: {
          p0: { leaked: [{ enemyKey: 'enemy_1422_lrsldr' }], perfect: false },
          p1: { leaked: [], perfect: true },
        },
      },
    },
  },
  {
    phase: 'COMBAT', runLater: true, alive: ['p0', 'p1'],
    players: [{ id: 'p0', seat: 1 }, { id: 'p1', seat: 2 }],
    fields: [{ fieldId: 'n:p0+n:p1', players: ['p0', 'p1'] }],
    results: { 'n:p0+n:p1': { perPlayer: { p0: { leaked: [], perfect: false }, p1: { leaked: [], perfect: true } } } },
  },
  {
    phase: 'COMBAT', players: [{ id: 'p0', marks: { old: 1 } }],
    fields: [{ fieldId: 'n:p0', players: ['p0'] }],
    results: { 'n:p0': { perPlayer: { p0: { killed: 0, total: 0 } } } },
  },
  {
    phase: 'COMBAT', players: [{ id: 'p0' }],
    fields: [{ fieldId: 'n:p0', players: ['p0', 'p1'] }],
    results: { 'n:p0': { perPlayer: { p0: { killed: 2, total: 2 } } } },
  },
];

FINISH_CASES.forEach((c, i) => {
  const { m, log, players } = mkFinish(c);
  const resultOf = (f) => (c.results && c.results[f.fieldId]) || null;
  if (c.method === 'collect') {
    for (const f of m.fields) m._collectSimErrors(f, resultOf(f));
  } else if (c.method === 'done') {
    m.combatDone({ resultOf });
  } else {
    m._finishCombat(resultOf);
  }
  const state = {
    lastResults: [...m.lastResults.entries()].sort((a, b) => (a[0] < b[0] ? -1 : a[0] > b[0] ? 1 : 0)),
    players: (c.players || []).map((p) => [p.id, {
      pendingLayerGains: players.get(p.id).pendingLayerGains,
      marks: players.get(p.id).marks,
    }]),
    log,
    deadline: m.deadline,
    simErrors: m.simErrors,
    simErrorLog: [...m.simErrorLog.entries()].sort((a, b) => (a[0] < b[0] ? -1 : a[0] > b[0] ? 1 : 0)),
  };
  put('finish.' + i, state);
  probes.finish.push({
    case: i, method: c.method || 'finish', phase: c.phase, timerScale: c.timerScale || 1,
    runLater: !!c.runLater, isSolo: !!c.isSolo, variant: !!c.variant,
    deadline: c.deadline === undefined ? null : c.deadline,
    alive: c.alive || [], players: c.players || null, fields: c.fields || null,
    results: c.results || null,
  });
});

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchcombat: ' + items.length + ' items -> ' + OUT);
