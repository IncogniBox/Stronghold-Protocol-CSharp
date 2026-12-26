// tools/dump-matchbosshandover.mjs
//
// server/match/match/bossRounds.js 的 `_bossServerRun` / `_bossHandover` 对拍（第 587 批）。
// 用法：node tools/dump-matchbosshandover.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchbosshandover.dump.json');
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
  constructor(opts = {}) { this.finishAt = opts.finishAt ?? 3; this.steps = 0; this.time = 0; this.finished = false; this.hooks = []; this.withResult = opts.withResult !== false; }
  step() { this.steps++; this.time = this.steps / 30; if (this.steps >= this.finishAt) this.finished = true; }
  forceEnd() { this.finished = true; }
  on(name) { this.hooks.push(name); }
  result() { return this.withResult ? { time: this.time, perPlayer: { p0: { killed: this.steps } } } : {}; }
}

const mkField = (over = {}) => ({
  cc: true, fieldId: 'b1', kind: 'boss', players: ['p0'], battleId: 'b.b1',
  done: false, mode: 'client', authority: 'p0', demoted: new Set(),
  bossAcked: 0, bossBy: {}, bossReported: null, lpAcked: 0, lpCum: 0, lpReported: 0, leaksBy: null,
  heldResult: null, result: null, resultSource: null, battle: null, credit: null,
  spec: { fieldId: 'b1', kind: 'boss' }, startAt: 0, endGt: null, lastProgressAt: 0,
  ...over,
});

const mkHost = (opts = {}) => {
  const log = [];
  const pacerLog = [];
  const pacer = {
    entries: [],
    add(e) { pacerLog.push(['add', e.battle.fieldId ?? null]); this.entries.push(e); return e; },
    skipTo(e, gt, o) { pacerLog.push(['skipTo', gt, o && o.budgetTicks === Infinity ? 'inf' : (o && o.budgetTicks)]); },
    stop() { pacerLog.push(['stop']); },
  };
  const m = Object.assign(Object.create(B.MatchBoss.prototype), {
    bossPool: opts.pool === null ? null : new FA.SharedBossPool(opts.poolMax ?? 1000),
    teamLp: opts.teamLp === undefined ? 100 : opts.teamLp,
    phase: opts.phase ?? 'FINAL_ASSAULT', finalEnding: null, _finalEnding: null,
    pacer: opts.pacer === false ? null : pacer,
    sched: { now: () => 1000, virtual: !!opts.virtual },
    gameSpeed: 2, roomCode: 'R1', fields: [],
    reportError(label, e) { log.push(['reportError', label, String(e && e.message)]); },
    log: { info: (msg) => log.push(['info', msg]) },
    sendTo(pid, msg) { log.push(['send', pid, msg.t, msg.fieldId ?? null, msg.reason ?? null]); },
    _sendStart(pid, f) { log.push(['start', pid, f.fieldId]); },
    _runOnServer(f, why) { log.push(['runOnServer', f.fieldId, why]); },
    _specBattle(spec, o) { return new FakeBattle({ finishAt: opts.finishAt ?? 3, withResult: opts.withResult !== false }); },
    _fieldDone(f) { f.done = true; log.push(['fieldDone', f.fieldId]); },
    _checkFinalEnd() { log.push(['checkFinalEnd']); },
    _fieldElapsed() { return opts.elapsed ?? 0; },
    _authorityFor(f, exclude) { return opts.next ?? null; },
  });
  return { m, log, pacerLog, pacer };
};

// ---- _bossServerRun ------------------------------------------------------------------------------------------------
{
  const { m, log, pacerLog, pacer } = mkHost({ elapsed: 0 });
  const f = mkField({ bossAcked: 5, bossBy: { p0: 5 } });
  m._bossServerRun(f);
  const entry = pacer.entries[0];
  entry.onDone();
  put('server.run', {
    log, pacer: pacerLog,
    hooks: entry.battle.hooks,
    f: { result: f.result, resultSource: f.resultSource, credit: !!f.credit, lpCum: f.lpCum, done: f.done },
  });
  probes.push({ name: 'server.run' });
}

{
  const { m, pacerLog, pacer } = mkHost({ elapsed: 10, virtual: false });
  const f = mkField({});
  m._bossServerRun(f);
  put('server.catchup', { pacer: pacerLog, entries: pacer.entries.length });
  const v = mkHost({ elapsed: 10, virtual: true });
  v.m._bossServerRun(mkField({}));
  put('server.catchupVirtual', { pacer: v.pacerLog });
  probes.push({ name: 'server.catchup' });
}

{
  const { m, log, pacer } = mkHost({ elapsed: 0, withResult: false });
  const f = mkField({});
  m._bossServerRun(f);
  pacer.entries[0].onDone();
  put('server.synthetic', { log, result: f.result });
  probes.push({ name: 'server.synthetic' });
}

// ---- _bossHandover -------------------------------------------------------------------------------------------------
{
  const { m, log } = mkHost({ next: 'p1' });
  const f = mkField();
  m._bossHandover(f, 'left', { demote: true });
  put('handover.partner', { log, authority: f.authority, demoted: [...f.demoted], lastProgressAt: f.lastProgressAt });
  probes.push({ name: 'handover.partner' });
}

{
  const { m, log } = mkHost({ next: null });
  const f = mkField();
  m._bossHandover(f, 'silent', {});
  put('handover.server', { log, authority: f.authority });
  probes.push({ name: 'handover.server' });
}

{
  const { m, log } = mkHost({ next: 'p1' });
  const guards = [
    mkField({ done: true }),
    mkField({ heldResult: { time: 1 } }),
    mkField({ mode: 'server' }),
  ];
  guards.forEach((f) => m._bossHandover(f, 'left', { demote: true }));
  put('handover.guards', { log, authorities: guards.map((f) => f.authority) });
  probes.push({ name: 'handover.guards' });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchbosshandover: ' + items.length + ' items -> ' + OUT);
