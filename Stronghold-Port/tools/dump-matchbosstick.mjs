// tools/dump-matchbosstick.mjs
//
// server/match/match/bossRounds.js 的 `_openTeamLp` / `_settleBossBounties` / `_bossTick` 对拍（第 589 批）。
// 用法：node tools/dump-matchbosstick.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchbosstick.dump.json');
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

const mkHost = (opts = {}) => {
  const log = [];
  const timers = [];
  const alive = opts.alive ?? [];
  const m = Object.assign(Object.create(B.MatchBoss.prototype), {
    alivePlayers: () => alive,
    teamLp: opts.teamLp === undefined ? 100 : opts.teamLp,
    bossPool: opts.poolHp === undefined ? null : new FA.SharedBossPool(opts.poolMax ?? 1000),
    fields: opts.fields ?? [],
    sched: { now: () => m.nowVal, virtual: false },
    nowVal: opts.now ?? 1000,
    gameSpeed: 2,
    gd: { bossOvertimeDue: (gt, after) => { log.push(['overtime', gt, after ?? null]); return opts.due ?? 0; } },
    bossOvertimeStartReal: 150,
    overtimeApplied: 0,
    _bossPubAt: 0,
    _bossPubTimer: null,
    ended: false,
    disposed: false,
    _lastPoolAt: 0,
    _poolTimer: null,
    _lastPoolKey: null,
    clientCombat: false,
    markPublic: () => log.push(['markPublic']),
    flush: () => log.push(['flush']),
    broadcast: (msg) => log.push(['broadcast', msg]),
    later: (ms, fn) => { const h = 't' + ms; timers.push({ h, ms, fn }); return h; },
  });
  if (opts.poolHp !== undefined) m.bossPool.hp = opts.poolHp;
  return { m, log, timers };
};

const mkRunner = (time, ticks) => ({
  time, ticks, forced: [],
  forceAll(reason) { this.forced.push(reason); },
});

// ---- _openTeamLp ---------------------------------------------------------------------------------------------------
{
  const players = [{ lp: 3, lpAtFinal: null }, { lp: 5.7, lpAtFinal: null }, { lp: -2, lpAtFinal: null }];
  const { m } = mkHost({ alive: players });
  m._openTeamLp();
  put('openTeamLp', { teamLp: m.teamLp, at: players.map((p) => p.lpAtFinal) });
  probes.push({ name: 'openTeamLp' });
}

// ---- _settleBossBounties -------------------------------------------------------------------------------------------
const mkPs = (bounties, funds = 0) => ({
  bounties: bounties.map((b) => ({ card: b.card, roundsLeft: b.roundsLeft })),
  pendingFunds: 0,
  stats: { fundsGained: funds },
  dirtied: 0,
  dirty() { this.dirtied++; },
});
const stats = (ps) => ({
  pendingFunds: ps.pendingFunds, fundsGained: ps.stats.fundsGained, dirtied: ps.dirtied,
  bounties: ps.bounties.map((b) => ({ card: b.card, roundsLeft: b.roundsLeft })),
});
{
  const { m } = mkHost({});
  const ps = mkPs([
    { card: { payout: 'perfect', coin: 5 }, roundsLeft: 2 },
    { card: { payout: 'perfect', coin: 7 }, roundsLeft: 1 },
    { card: { payout: 'normal', coin: 9 }, roundsLeft: 3 },
  ], 4);
  m._settleBossBounties(ps, { coins: 12.7 }, true);
  put('bounties.perfect', stats(ps));
  probes.push({ name: 'bounties.perfect' });
}
{
  const { m } = mkHost({});
  const ps = mkPs([{ card: { payout: 'perfect', coin: 5 }, roundsLeft: 2 }]);
  m._settleBossBounties(ps, { coins: 3 }, false);
  put('bounties.plain', stats(ps));
  probes.push({ name: 'bounties.plain' });
}
{
  const { m } = mkHost({});
  const ps = mkPs([], 4);
  m._settleBossBounties(ps, {}, true);
  put('bounties.none', stats(ps));
  probes.push({ name: 'bounties.none' });
}
{
  const { m } = mkHost({});
  const ps = mkPs([{ card: { payout: 'normal', coin: 9 }, roundsLeft: 1 }]);
  m._settleBossBounties(ps, { coins: 0 }, false);
  put('bounties.zero', stats(ps));
  probes.push({ name: 'bounties.zero' });
}

// ---- _bossTick -----------------------------------------------------------------------------------------------------
{
  const { m, log, timers } = mkHost({ teamLp: 0, poolHp: 500, fields: [{ cc: true }] });
  const runner = mkRunner(2, 30);
  m._bossTick(runner);
  put('tick.force', {
    log, forced: runner.forced,
    timers: timers.map((t) => [t.h, t.ms]), pubTimer: m._bossPubTimer ?? null,
  });
  probes.push({ name: 'tick.force' });
}
{
  const { m, log, timers } = mkHost({ teamLp: 100, poolHp: 500, fields: [{ cc: true }] });
  const runner = mkRunner(1, 5);
  m._bossTick(runner);
  put('tick.cc', {
    log, forced: runner.forced,
    timers: timers.map((t) => [t.h, t.ms]), pubTimer: m._bossPubTimer ?? null,
  });
  probes.push({ name: 'tick.cc' });
}
{
  const { m, log } = mkHost({ teamLp: 100, poolHp: 500, fields: [{ cc: false }] });
  const runner = mkRunner(1, 6);
  m._bossTick(runner);
  put('tick.markPublic', { log, forced: runner.forced });
  probes.push({ name: 'tick.markPublic' });
}
{
  const { m, log } = mkHost({ teamLp: 100, poolHp: 500, fields: [{ cc: false }] });
  const runner = mkRunner(1, 30);
  m._bossTick(runner);
  put('tick.flush30', { log, forced: runner.forced });
  probes.push({ name: 'tick.flush30' });
}
{
  const { m, log, timers } = mkHost({ teamLp: null, poolHp: 500, fields: [{ cc: true }] });
  const runner = mkRunner(0, 30);
  m._bossTick(runner);
  put('tick.nullLp', {
    log, forced: runner.forced,
    timers: timers.map((t) => [t.h, t.ms]), pubTimer: m._bossPubTimer ?? null,
  });
  probes.push({ name: 'tick.nullLp' });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchbosstick: ' + items.length + ' items -> ' + OUT);
