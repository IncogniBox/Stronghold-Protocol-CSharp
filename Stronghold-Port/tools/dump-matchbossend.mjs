// tools/dump-matchbossend.mjs
//
// server/match/match/bossRounds.js 的 `_bossClockTick` / `_checkFinalEnd` / `_endFinal` / `_broadcastPool`
// 对拍（第 588 批）。
// 用法：node tools/dump-matchbossend.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchbossend.dump.json');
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

class FakeBattle {
  constructor(opts = {}) { this.withResult = opts.withResult !== false; this.resultValue = opts.result; this.hooks = []; this.forced = 0; }
  forceEnd(reason) { this.forced++; this.forceReason = reason; }
  result() { return this.withResult ? (this.resultValue ?? { time: 0.1, perPlayer: { p0: { killed: 1 } } }) : {}; }
  on(name) { this.hooks.push(name); }
}

const mkField = (over = {}) => ({
  cc: true, fieldId: 'c2', kind: 'boss', players: ['p0'], battleId: 'b.c2',
  done: false, mode: 'client', authority: 'p0', demoted: new Set(),
  bossAcked: 0, bossBy: {}, bossReported: null, lpAcked: 0, lpCum: 0, lpReported: 0, leaksBy: null,
  heldResult: null, result: null, resultSource: null, battle: null, credit: null,
  spec: { fieldId: 'c2', kind: 'boss' }, startAt: 0, endGt: null, lastProgressAt: 0,
  ...over,
});

const mkHost = (opts = {}) => {
  const log = [];
  const timers = [];
  const m = Object.assign(Object.create(B.MatchBoss.prototype), {
    phase: opts.phase ?? 'FINAL_ASSAULT',
    paused: !!opts.paused,
    bossPool: opts.poolMax === null ? null : new FA.SharedBossPool(opts.poolMax ?? 1000),
    teamLp: opts.teamLp === undefined ? 100 : opts.teamLp,
    fields: opts.fields ?? [],
    finalEnding: null,
    _finalEnding: opts.finalEnding ?? null,
    sched: { now: () => m.nowVal, virtual: false },
    nowVal: opts.now ?? 1000,
    gameSpeed: opts.gameSpeed ?? 2,
    gd: { bossOvertimeDue: (gt, after) => { log.push(['overtime', gt, after ?? null]); return 0; } },
    bossOvertimeStartReal: 150,
    overtimeApplied: 0,
    _bossStartAt: opts.startAt ?? 0,
    _bossPubAt: 0,
    _bossPubTimer: null,
    ended: false,
    _bossClock: 'old',
    _bossClockOn: true,
    _lastPoolAt: opts.lastPoolAt ?? 0,
    _poolTimer: null,
    _lastPoolKey: opts.lastPoolKey ?? null,
    disposed: !!opts.disposed,
    pacer: opts.pacer ?? null,
    roomCode: 'R1',
    clientCombat: false,
    alivePlayers: () => [],
    markPublic: () => log.push(['markPublic']),
    log: { info: (msg) => log.push(['info', msg]) },
    reportError: (label, e) => log.push(['reportError', label, String(e && e.message)]),
    broadcast: (msg) => log.push(['broadcast', msg]),
    sendTo: (pid, msg) => log.push(['send', pid, msg]),
    later: (ms, fn) => { const h = 't' + ms; timers.push({ h, ms, fn }); return h; },
    scaled: (ms) => Math.round(ms / 2),
    // 其余模块的方法：打桩（各自有自己的对拍）
    _fieldElapsed: () => opts.elapsed ?? 0,
    _bossHandover: (f, why) => log.push(['handover', f.fieldId, why]),
    _humansShowing: (f) => f.shown ?? ['p0'],
    _bossResultDamage: (f, res) => {
      const pp = res.perPlayer || {};
      for (const pid of f.players) {
        if (!pp[pid]) continue;
        pp[pid].bossDamage = Math.max(Number(pp[pid].bossDamage) || 0, Number((f.bossBy || {})[pid]) || 0);
      }
    },
    _fieldDone: (f) => { f.done = true; log.push(['fieldDone', f.fieldId]); },
  });
  if (opts.poolHp !== undefined && m.bossPool) m.bossPool.hp = opts.poolHp;
  return { m, log, timers };
};

// ---- _bossClockTick ------------------------------------------------------------------------------------------------
{
  const f1 = mkField({ fieldId: 'b1', bossReported: { cum: 500, by: { p0: 500 } }, bossAcked: 100, lpReported: 20, lpAcked: 5, lastProgressAt: 0 });
  const f2 = mkField({ fieldId: 'b2', done: true });
  const f3 = mkField({ fieldId: 'b3', mode: 'server' });
  const { m, log, timers } = mkHost({ fields: [f1, f2, f3], now: 1000, startAt: 500, gameSpeed: 2, elapsed: 10 });
  m._bossClockTick();
  put('clock.full', {
    log, timers: timers.map((t) => [t.h, t.ms]), clock: m._bossClock, clockOn: m._bossClockOn,
    f1: { bossAcked: f1.bossAcked, bossBy: f1.bossBy, lpAcked: f1.lpAcked, lpReported: f1.lpReported },
    poolHp: m.bossPool.hp, max: m.bossPool.maxHp, teamLp: m.teamLp, pubTimer: m._bossPubTimer ?? null,
  });
  probes.push({ name: 'clock.full' });
}

{
  const { m, log } = mkHost({ fields: [mkField({ fieldId: 'b1' })], phase: 'PREP' });
  m._bossClockTick();
  put('clock.wrongPhase', { log, clock: m._bossClock, clockOn: m._bossClockOn });
  probes.push({ name: 'clock.wrongPhase' });
}

{
  const { m, log } = mkHost({ fields: [mkField({ fieldId: 'b1' })], paused: true });
  m._bossClockTick();
  put('clock.paused', { log, clock: m._bossClock, clockOn: m._bossClockOn });
  probes.push({ name: 'clock.paused' });
}

{
  const silent = mkField({ fieldId: 'b1', lastProgressAt: 1000 - 12001 });
  const held = mkField({ fieldId: 'b2', lastProgressAt: -99999, heldResult: { time: 1 } });
  const done = mkField({ fieldId: 'b3', done: true, lastProgressAt: -99999 });
  const { m, log, timers } = mkHost({ fields: [silent, held, done], now: 1000 });
  m._bossClockTick();
  put('clock.silence', {
    log, timers: timers.map((t) => [t.h, t.ms]), clock: m._bossClock, clockOn: m._bossClockOn,
  });
  probes.push({ name: 'clock.silence' });
}

{
  const f = mkField({ fieldId: 'b1', done: true });
  const { m, log } = mkHost({ fields: [f] });
  m._bossClockOn = true;
  m._bossClockTick();
  put('clock.noRearm', { log, clock: m._bossClock, clockOn: m._bossClockOn });
  probes.push({ name: 'clock.noRearm' });
}

// ---- _checkFinalEnd ------------------------------------------------------------------------------------------------
{
  const end = (over) => {
    const { m, log } = mkHost(over);
    m._checkFinalEnd();
    return { log, finalEnding: m._finalEnding };
  };
  put('endCheck.cleared', end({ poolMax: 1000, fields: [mkField()], poolHp: 0 }));
  put('endCheck.forced', end({ teamLp: 0, fields: [mkField()] }));
  put('endCheck.guards', {
    ending: end({ finalEnding: 'cleared', poolHp: 0, fields: [mkField()] }),
    noPool: end({ poolMax: null, fields: [mkField()] }),
    noCc: end({ fields: [mkField({ cc: false })] }),
    wrongPhase: end({ phase: 'PREP', poolHp: 0, fields: [mkField()] }),
  });
  probes.push({ name: 'endCheck' });
}

// ---- _endFinal -----------------------------------------------------------------------------------------------------
{
  const server = mkField({ fieldId: 's1', mode: 'server', battle: new FakeBattle(), bossBy: { p0: 3 } });
  const held = mkField({ fieldId: 'h1', heldResult: { time: 2, perPlayer: { p0: { leaked: [] } } } });
  const client = mkField({ fieldId: 'c1', bossBy: { p0: 5 } });
  const done = mkField({ fieldId: 'd1', done: true });
  const noCc = mkField({ fieldId: 'n1', cc: false });
  const pacer = { stops: 0, stop() { this.stops++; } };
  const { m, log, timers } = mkHost({ fields: [server, held, client, done, noCc], pacer, stubBroadcast: false, now: 1000 });
  m._endFinal('cleared');
  const state = {
    log, timers: timers.map((t) => [t.h, t.ms]),
    finalEnding: m._finalEnding, pacer: m.pacer === null ? 'null' : pacer.stops,
    fields: [server, held, client, done, noCc].map((f) => ({
      fieldId: f.fieldId, done: !!f.done, result: f.result ?? null, resultSource: f.resultSource ?? null,
      wait: f.waitTimer ?? null, battle: f.battle ? f.battle.forced : null,
    })),
  };
  m._endFinal('forced'); // 守卫：已经在收尾
  put('end.main', state);
  put('end.guard', { log, finalEnding: m._finalEnding });
  probes.push({ name: 'end.main' });
}

{
  const client = mkField({ fieldId: 'c1', bossBy: { p0: 5 } });
  const { m, log, timers } = mkHost({ fields: [client], stubBroadcast: false, now: 1000 });
  m._endFinal('forced');
  timers[0].fn();
  put('end.waitTimer', {
    log, done: !!client.done, result: client.result,
    wait: client.waitTimer ?? null, delay: timers[0].ms,
  });
  probes.push({ name: 'end.waitTimer' });
}

// ---- _broadcastPool ------------------------------------------------------------------------------------------------
{
  const credit = new FA.CreditPool(new FA.SharedBossPool(9999));
  credit.cum = 30;
  const server = mkField({ fieldId: 's1', mode: 'server', bossAcked: 10, credit });
  const clientF = mkField({ fieldId: 'c1', bossAcked: 7 });
  const noCc = mkField({ fieldId: 'n1', cc: false });
  const { m, log } = mkHost({ fields: [server, clientF, noCc], teamLp: 42.6, now: 1000, stubBroadcast: false });
  m.bossPool.hp = 123.5;
  m._broadcastPool(false);
  const first = { log, at: m._lastPoolAt, key: m._lastPoolKey, timer: m._poolTimer ?? null };
  m.nowVal = 1250;
  m._broadcastPool(false); // 同一份内容：去重
  const dedupe = { log, at: m._lastPoolAt };
  m._broadcastPool(true); // force：跳过去重
  put('pool.basic', { first, dedupe, force: { log, at: m._lastPoolAt } });
  probes.push({ name: 'pool.basic' });
}

{
  const { m, log } = mkHost({ fields: [mkField({ fieldId: 'c1', bossAcked: 1 })], now: 1000, lastPoolAt: 900, stubBroadcast: false });
  m.bossPool.hp = 800;
  m._broadcastPool(false);
  const scheduled = { log, timer: m._poolTimer, at: m._lastPoolAt };
  m.nowVal = 1150;
  m._poolTimer = null;
  m._broadcastPool(false);
  put('pool.rateLimit', { scheduled, late: { log, at: m._lastPoolAt } });
  probes.push({ name: 'pool.rateLimit' });
}

{
  const { m, log } = mkHost({ fields: [mkField({ fieldId: 'c1', bossAcked: 2 })], teamLp: null, now: 1000, stubBroadcast: false });
  m.bossPool.hp = 0;
  m._broadcastPool(false);
  const nullLp = { log, key: m._lastPoolKey };
  const n = mkHost({ fields: [mkField({ fieldId: 'c1', bossAcked: 2 })], teamLp: 99, now: 1000, lastPoolKey: 'x', stubBroadcast: false });
  n.m.bossPool.hp = 0;
  n.m._broadcastPool(true);
  put('pool.nullLp', { nullLp, forced: { log: n.log, key: n.m._lastPoolKey } });
  probes.push({ name: 'pool.nullLp' });
}

{
  const { m, log } = mkHost({ fields: [mkField({ fieldId: 'c1', bossAcked: 4 })], disposed: true, stubBroadcast: false });
  m.bossPool.hp = 500;
  m._broadcastPool(true);
  put('pool.disposed', { log, at: m._lastPoolAt });
  probes.push({ name: 'pool.disposed' });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchbossend: ' + items.length + ' items -> ' + OUT);
