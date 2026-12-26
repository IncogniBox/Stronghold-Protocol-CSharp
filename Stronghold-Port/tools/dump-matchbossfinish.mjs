// tools/dump-matchbossfinish.mjs
//
// server/match/match/bossRounds.js 的 `_finishFinal` / `_finalDone` 对拍（第 590 批）。
// 用法：node tools/dump-matchbossfinish.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchbossfinish.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const B = await import('../reference/app/server/match/match/bossRounds.js');
const FA = await import('../reference/app/server/match/finalAssault.js');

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
const items = [];
const probes = [];
const put = (name, value) => items.push({ name, want: canon(value) });

const mkPs = (id, over = {}) => ({
  playerId: id, name: 'N' + id, board: new Map(),
  stats: { dmgDealt: 1, kills: 0, fundsGained: 0 },
  creditedKills: 0, pendingFunds: 0, bounties: [], dirtied: 0,
  dirty() { this.dirtied++; },
  // 0.4.1 bossRounds 的 _finishFinal 会在结算前重算一次（bonds / 手牌归位）；夹具没有这些状态。
  recompute() {},
  ...over,
});

const mkField = (over = {}) => ({
  cc: false, fieldId: 'f1', kind: 'boss', players: ['p0'], done: false, live: true,
  bossAcked: 0, bossBy: {}, result: null, resultSource: null, ...over,
});

const mkHost = (opts = {}) => {
  const log = [];
  const timers = [];
  const players = new Map();
  for (const ps of opts.players ?? []) players.set(ps.playerId, ps);
  const m = Object.assign(Object.create(B.MatchBoss.prototype), {
    phase: opts.phase ?? 'FINAL_ASSAULT',
    fields: opts.fields ?? [],
    bossPool: opts.poolHp === undefined ? null : Object.assign(new FA.SharedBossPool(1000), { hp: opts.poolHp }),
    _finalEnding: opts.finalEnding ?? null,
    teamLp: opts.teamLp === undefined ? 100 : opts.teamLp,
    players,
    lastResults: new Map(),
    hiddenBossId: opts.hiddenBossId ?? null,
    hiddenLayerSum: 0,
    hiddenReached: false,
    dev: !!opts.dev,
    bossWaves: ['w'],
    bossPairs: [['p0']],
    round: 3,
    deadline: 123,
    overtimeAt: 456,
    runner: 'old',
    sched: { now: () => 1000, virtual: false },
    gameSpeed: 2,
    gd: { hiddenRound: 9 },
    scaled: (ms) => Math.round(ms / 2),
    later: (ms, fn) => { const h = 't' + ms; timers.push({ h, ms, fn }); return h; },
    markPublic: () => log.push(['markPublic']),
    alivePlayers: () => [],
    _stopClientCombat: () => log.push(['stopClientCombat']),
    _collectSimErrors: (f, res) => log.push(['collectSimErrors', f.fieldId, !!res]),
    _charDamageTickers: (ps, pp) => log.push(['charDamage', ps.playerId, pp.killed ?? null]),
    dispatch: (ps, hook, ev) => log.push(['dispatch', ps.playerId, hook, ev.perfect, ev.boss, ev.lpLoss]),
    finish: (r) => log.push(['finish', r.victory, r.hiddenCleared ?? null, r.reason]),
    startRound: (r) => log.push(['startRound', r]),
    tickerText: (t, p) => log.push(['ticker', t, p]),
  });
  return { m, log, timers };
};

const ppOf = (over = {}) => ({
  damageDealt: 12.5, killed: 3, creditedKills: 2, perfect: true, leaked: [], synthetic: false,
  coins: 4, ...over,
});

const finishState = (m, log, timers, ps) => ({
  log,
  timers: timers.map((t) => [t.h, t.ms]),
  deadline: m.deadline, overtimeAt: m.overtimeAt, runner: m.runner === null ? 'null' : m.runner,
  lastResults: [...m.lastResults.keys()].sort(),
  ps: ps ? {
    dmgDealt: ps.stats.dmgDealt, kills: ps.stats.kills, creditedKills: ps.creditedKills,
    pendingFunds: ps.pendingFunds, fundsGained: ps.stats.fundsGained, dirtied: ps.dirtied,
    bounties: ps.bounties.length,
  } : null,
});

// ---- _finishFinal：胜利 --------------------------------------------------------------------------------------------
{
  const ps = mkPs('p0', {
    bounties: [{ card: { payout: 'perfect', coin: 5 }, roundsLeft: 2 }],
  });
  const field = mkField({ fieldId: 'b1', players: ['p0', 'p1'] });
  const { m, log, timers } = mkHost({ players: [ps], fields: [field], poolHp: 0 });
  m._finishFinal(false, (f) => ({ perPlayer: { p0: ppOf(), p1: ppOf({ perfect: false }) }, synthetic: false }));
  timers[0].fn();
  put('finish.victory', finishState(m, log, timers, ps));
  probes.push({ name: 'finish.victory' });
}

// ---- _finishFinal：隐秘核心（胜 / 败） ----------------------------------------------------------------------------
{
  const ps = mkPs('p0');
  const { m, log, timers } = mkHost({ players: [ps], fields: [mkField()], phase: 'HIDDEN_CORE', poolHp: 0 });
  m._finishFinal(true, () => ({ perPlayer: { p0: ppOf() }, synthetic: false }));
  timers[0].fn();
  put('finish.hiddenWin', finishState(m, log, timers, ps));

  const q = mkPs('p0');
  const b = mkHost({ players: [q], fields: [mkField()], phase: 'HIDDEN_CORE', poolHp: 50 });
  b.m._finishFinal(true, () => ({ perPlayer: { p0: ppOf() }, synthetic: false }));
  b.timers[0].fn();
  put('finish.hiddenLose', finishState(b.m, b.log, b.timers, q));
  probes.push({ name: 'finish.hidden' });
}

// ---- _finishFinal：阶段不对 ----------------------------------------------------------------------------------------
{
  const { m, log, timers } = mkHost({ fields: [mkField()], phase: 'COMBAT', poolHp: 0 });
  m._finishFinal(false, () => ({ perPlayer: {}, synthetic: false }));
  put('finish.wrongPhase', { log, timers: timers.length });
  probes.push({ name: 'finish.wrongPhase' });
}

// ---- _finishFinal：战果是替身 / 有计数的漏怪 ⇒ 不完美赏金 ---------------------------------------------------------
{
  const a = mkPs('p0', { bounties: [{ card: { payout: 'perfect', coin: 5 }, roundsLeft: 2 }] });
  const { m, log, timers } = mkHost({ players: [a], fields: [mkField()], poolHp: 0 });
  m._finishFinal(false, () => ({ perPlayer: { p0: ppOf({ synthetic: true }) }, synthetic: true }));
  timers[0].fn();
  put('finish.synthetic', finishState(m, log, timers, a));

  const b = mkPs('p0', { bounties: [{ card: { payout: 'perfect', coin: 5 }, roundsLeft: 2 }] });
  const h = mkHost({ players: [b], fields: [mkField()], poolHp: 0 });
  h.m._finishFinal(false, () => ({ perPlayer: { p0: ppOf({ perfect: true, leaked: [{ counted: true }] }) }, synthetic: false }));
  h.timers[0].fn();
  put('finish.leaked', finishState(h.m, h.log, h.timers, b));
  probes.push({ name: 'finish.perfect' });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchbossfinish: ' + items.length + ' items -> ' + OUT);
