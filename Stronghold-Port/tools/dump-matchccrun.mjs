// tools/dump-matchccrun.mjs
//
// server/match/match/clientCombat.js 的 `_specBattle` / `_sendStart` / `_runOnServer` 对拍（第 585 批）。
// 用法：node tools/dump-matchccrun.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchccrun.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const CC = await import('../reference/app/server/match/match/clientCombat.js');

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
  constructor(opts = {}) {
    this.fieldId = opts.fieldId ?? 'f'; this.kind = opts.kind ?? 'normal';
    this.finishAt = opts.finishAt ?? 3; this.time = 0; this.tickCount = 0; this.finished = false;
  }
  step() { this.tickCount++; this.time = this.tickCount / 30; if (this.tickCount >= this.finishAt) this.finished = true; }
  forceEnd() { this.finished = true; }
  result() { return { time: this.time, perPlayer: { p0: { killed: this.tickCount, total: 10 } } }; }
  snapshot() { return { fieldId: this.fieldId, t: this.time, units: [], dp: 0, killed: this.tickCount, total: 10, resolved: this.tickCount }; }
  drainEvents() { return []; }
}

const mkPs = (id, over = {}) => ({ playerId: id, seat: 0, isBot: false, left: false, connected: true, ...over });
const mkField = (id, over = {}) => ({
  cc: true, fieldId: id, kind: 'normal', players: ['p0'], battleId: 'b.' + id,
  done: false, mode: 'client', authority: 'p0', spec: { fieldId: id, kind: 'normal', timeLimit: 60 },
  startAt: 0, endGt: null, result: null, resultSource: null, timeline: null,
  job: null, sliceTimer: null, deadlineTimer: null, doneTimer: null, waitTimer: null, verifyJob: null,
  progress: { gt: 0, killed: 0, total: 3, leaks: 0, resolved: null },
  ...over,
});

const mkHost = (opts = {}) => {
  const log = [];
  const timers = [];
  let seq = 0;
  const m = Object.assign(Object.create(CC.MatchClientCombat.prototype), {
    ds: 'DS', battleContent: 'kits', log: { info: (msg) => log.push(['info', msg]), warn: () => {} },
    workshopKits: null, bossHitLimit: undefined, morphPairing: 'official',
    players: new Map((opts.players ?? []).map((p) => [p.playerId, p])),
    spectators: new Map((opts.spectators ?? []).map((p) => [p.playerId, p])),
    roomCode: 'R1', round: 3, verifyStats: { takeovers: 0 },
    sched: { now: () => 1000, instant: !!opts.instant },
    gameSpeed: 2, paused: false, phase: 'COMBAT', fields: opts.fields ?? [],
    watchers: new Map(),
    headlessSliceMs: opts.slice ?? Infinity,
    reportError(label, e) { log.push(['reportError', label, String(e && e.message)]); },
    markPublic() { log.push(['markPublic']); },
    sendTo(pid, msg) { log.push(['send', pid, msg.t, msg.fieldId ?? null, msg.reason ?? null]); return true; },
    later(delay, fn) { const id = 't' + (++seq); timers.push({ id, delay, fn }); return id; },
    guard(fn) { fn(); },
    watchersOf() { return []; },
    _bossServerRun(f) { log.push(['bossServerRun', f.fieldId]); },
    _spectatorSpec(f) { return f.spec; },
    _fieldElapsed() { return 1; },
  });
  if (opts.specBattle) m._specBattle = opts.specBattle;
  return { m, log, timers };
};

const fieldSum = (f) => ({
  mode: f.mode, authority: f.authority, resultSource: f.resultSource,
  endGt: f.endGt ?? null, timelineLen: Array.isArray(f.timeline) ? f.timeline.length : null,
  result: f.result ? { time: f.result.time, perPlayer: Object.keys(f.result.perPlayer || {}).sort() } : null,
  hasJob: !!f.job, doneTimer: f.doneTimer ?? null, sliceTimer: f.sliceTimer ?? null,
});

// ---- _specBattle 构造失败 → DeadBattle ------------------------------------------------------------------------------
{
  const { m, log } = mkHost();
  const b = CC.MatchClientCombat.prototype._specBattle.call(m, null);
  put('spec.err', { isDead: b.finished === true && b.errorCount === 1, reason: b.result().reason,
    fieldId: b.fieldId, kind: b.kind, log });
  probes.push({ name: 'spec.err' });
}

// ---- _sendStart ----------------------------------------------------------------------------------------------------
{
  const players = [mkPs('p0'), mkPs('p1', { isBot: true }), mkPs('p2', { left: true }), mkPs('p3', { connected: false })];
  const spectators = [mkPs('p4')];
  const { m, log } = mkHost({ players, spectators });
  const f = mkField('n:p0');
  put('send', {
    p0: m._sendStart('p0', f),
    p1: m._sendStart('p1', f),
    p2: m._sendStart('p2', f),
    p3: m._sendStart('p3', f),
    p4watch: m._sendStart('p4', f, { watch: true }),
    p9: m._sendStart('p9', f),
    log,
  });
  probes.push({ name: 'send' });
}

// ---- _runOnServer（一口气） -----------------------------------------------------------------------------------------
{
  const f = mkField('n:p0');
  const { m, log, timers } = mkHost({
    fields: [f], specBattle: (spec) => new FakeBattle({ fieldId: spec.fieldId, kind: 'normal', finishAt: 3 }),
  });
  m._runOnServer(f, 'timeout');
  put('run', {
    f: fieldSum(f), takeovers: m.verifyStats.takeovers, log,
    timers: timers.map((t) => ({ id: t.id, delay: t.delay })),
    progressTimer: m._progressTimer ?? null,
  });
  probes.push({ name: 'run' });
}

// ---- _runOnServer（Boss 分支） -------------------------------------------------------------------------------------
{
  const f = mkField('b1', { kind: 'boss' });
  const { m, log } = mkHost();
  m._runOnServer(f, 'left');
  put('run.boss', { log, f: fieldSum(f) });
  probes.push({ name: 'run.boss' });
}

// ---- _runOnServer（分片） ------------------------------------------------------------------------------------------
{
  const f = mkField('n:p0');
  const { m, log, timers } = mkHost({
    slice: 8, specBattle: (spec) => new FakeBattle({ fieldId: spec.fieldId, finishAt: 40 }),
  });
  m.test = true; m._testSliceBudget = 16; m._testSliceCount = 0;
  m._runOnServer(f, 'no-human');
  const fires = [];
  for (let i = 0; i < 8; i++) {
    const idx = timers.findIndex((x) => x.delay === 0);
    if (idx < 0) break;
    const [t] = timers.splice(idx, 1);
    t.fn();
    fires.push({ id: t.id, delay: t.delay, timelineLen: f.timeline ? f.timeline.length : null, hasJob: !!f.job });
  }
  put('run.slice', { f: fieldSum(f), fires, takeovers: m.verifyStats.takeovers, log: log.filter((x) => x[0] !== 'markPublic') });
  probes.push({ name: 'run.slice' });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchccrun: ' + items.length + ' items -> ' + OUT);



