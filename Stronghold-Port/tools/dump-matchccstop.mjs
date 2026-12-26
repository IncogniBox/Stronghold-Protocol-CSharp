// tools/dump-matchccstop.mjs
//
// server/match/match/clientCombat.js 的 `_stopClientCombat` / `_armProgressTicker` / `_authorityLost` 对拍（第 580 批）。
// 用法：node tools/dump-matchccstop.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchccstop.dump.json');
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

const mkField = (id, over = {}) => ({
  cc: true, fieldId: id, kind: 'normal', players: ['p0'], battleId: 'b.' + id,
  done: false, mode: 'client', authority: 'p0', verifyJob: null,
  deadlineTimer: null, doneTimer: null, waitTimer: null, sliceTimer: null, verifyTimer: null,
  job: null, timeline: null,
  progress: { gt: 0, killed: 0, total: 3, leaks: 0, resolved: null },
  ...over,
});

const fieldSum = (f) => ({
  deadline: f.deadlineTimer ?? null, done: f.doneTimer ?? null, wait: f.waitTimer ?? null,
  slice: f.sliceTimer ?? null, verify: f.verifyTimer ?? null,
  job: f.job === undefined ? null : f.job,
  verifyJob: f.verifyJob === undefined ? null : f.verifyJob,
});

const mkMatch = (opts = {}) => {
  const log = [];
  const timers = [];
  let seq = 0;
  const m = Object.assign(Object.create(CC.MatchClientCombat.prototype), {
    sched: { now: () => opts.now || 0, instant: !!opts.instant },
    fields: opts.fields || [],
    _progressTimer: opts.progress ?? null,
    _bossClock: opts.bossClock ?? null,
    _bossClockOn: !!opts.bossClockOn,
    _bossPubTimer: opts.bossPub ?? null,
    _poolTimer: opts.pool ?? null,
    pacer: opts.pacer === false ? null : { stop() { log.push(['pacerStop']); } },
    cancel(t) { log.push(['cancel', t]); },
    later(delay, fn) { const id = 't' + (++seq); timers.push({ id, delay, fn }); return id; },
    markPublic() { log.push(['markPublic']); },
    _syncTeamLp() { log.push(['syncTeamLp']); },
    _clearPause() { log.push(['clearPause']); },
    _runOnServer(f, why) { log.push(['runOnServer', f.fieldId, why]); },
    _bossHandover(f, why) { log.push(['bossHandover', f.fieldId, why]); },
  });
  return { m, log, timers };
};

const state = (m, fields) => ({
  progress: m._progressTimer ?? null, bossClock: m._bossClock ?? null, bossClockOn: m._bossClockOn,
  bossPub: m._bossPubTimer ?? null, pool: m._poolTimer ?? null,
  fields: fields.map(fieldSum),
});

// ---- _stopClientCombat ---------------------------------------------------------------------------------------------
{
  const fields = [
    mkField('n1', { deadlineTimer: 'd1', doneTimer: 'd2' }),
    mkField('u1', { waitTimer: 'w1', sliceTimer: 's1', verifyTimer: 'v1', job: {}, verifyJob: {} }),
  ];
  const { m, log } = mkMatch({
    progress: 'p1', bossClock: 'c1', bossClockOn: true, bossPub: 'b1', pool: 'q1', fields,
  });
  m._stopClientCombat();
  put('stop.log', log);
  put('stop.state', state(m, fields));
  probes.push({ name: 'stop' });
}

{
  const fields = [mkField('n2')];
  const { m, log } = mkMatch({ fields, pacer: false });
  m._stopClientCombat();
  put('stop.empty', { log: log, state: state(m, fields) });
  probes.push({ name: 'stop.empty' });
}

// ---- _armProgressTicker --------------------------------------------------------------------------------------------
{
  const fields = [mkField('n3', { mode: 'server', timeline: [{ gt: 1 }] })];
  const { m, log, timers } = mkMatch({ fields });
  m._armProgressTicker();
  put('ticker.arm', { log, timers: timers.map((t) => ({ id: t.id, delay: t.delay })), state: state(m, fields) });
  timers[0].fn();
  put('ticker.tick', { log, timers: timers.map((t) => ({ id: t.id, delay: t.delay })), state: state(m, fields) });
  probes.push({ name: 'ticker' });
}

{
  const fields = [mkField('n4')];
  const { m, log, timers } = mkMatch({ fields });
  m._armProgressTicker();
  timers[0].fn();
  put('ticker.idle', { log, timers: timers.map((t) => ({ id: t.id, delay: t.delay })), state: state(m, fields) });
  probes.push({ name: 'ticker.idle' });
}

{
  const fields = [mkField('n5', { mode: 'server', timeline: [{}] })];
  const { m, log, timers } = mkMatch({ fields, instant: true });
  m._armProgressTicker();
  put('ticker.instant', { log, timers: timers.length, state: state(m, fields) });
  probes.push({ name: 'ticker.instant' });
}

{
  const fields = [mkField('n6', { mode: 'server', timeline: [{}] })];
  const { m, log, timers } = mkMatch({ fields, progress: 'p9' });
  m._armProgressTicker();
  put('ticker.armed', { log, timers: timers.length, state: state(m, fields) });
  probes.push({ name: 'ticker.armed' });
}

// ---- _authorityLost ------------------------------------------------------------------------------------------------
{
  const fields = [
    mkField('n7'),
    mkField('b7', { kind: 'boss' }),
    mkField('h7', { kind: 'hidden' }),
    mkField('n8', { done: true }),
    mkField('n9', { authority: 'p1' }),
    mkField('n10', { mode: 'server' }),
    mkField('n11', { verifyJob: {} }),
    { ...mkField('x12'), cc: false },
  ];
  const { m, log } = mkMatch({ fields });
  m._authorityLost({ playerId: 'p0' }, 'left');
  put('lost.log', log);
  probes.push({ name: 'lost', fields: fields.map((f) => ({ fieldId: f.fieldId, kind: f.kind, cc: !!f.cc, done: !!f.done, mode: f.mode, authority: f.authority, verifyJob: !!f.verifyJob })) });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchccstop: ' + items.length + ' items -> ' + OUT);
