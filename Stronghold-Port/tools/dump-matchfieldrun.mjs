// tools/dump-matchfieldrun.mjs
//
// server/match/fields.js 的无头作业（DeadBattle / timelineSample / timelineAt / HeadlessJob / runHeadless）对拍（第 582 批）。
// 用法：node tools/dump-matchfieldrun.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchfieldrun.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const F = await import('../reference/app/server/match/fields.js');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (v instanceof Map) return canon([...v.entries()].sort());
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const items = [];
const probes = [];
const put = (name, value) => items.push({ name, want: canon(value) });

class FakeBattle {
  constructor(opts = {}) {
    this.kind = opts.kind ?? 'normal';
    this.fieldId = opts.fieldId ?? 'f';
    this.time = 0;
    this.total = opts.total ?? 10;
    this.killed = 0;
    this.resolved = 0;
    this.finished = false;
    this.finishAt = opts.finishAt ?? 3;
    this.crashAt = opts.crashAt ?? null;
    this.noResult = !!opts.noResult;
    this.steps = 0;
  }
  step() {
    this.steps++;
    if (this.crashAt != null && this.steps >= this.crashAt) throw new Error('boom');
    this.time = this.steps / 30;
    this.killed = Math.min(this.total, this.steps);
    this.resolved = this.killed;
    if (this.steps >= this.finishAt) this.finished = true;
  }
  forceEnd() { this.finished = true; }
  result() {
    if (this.noResult) return {};
    return { time: this.time, perPlayer: { p0: { killed: this.killed, total: this.total } } };
  }
  snapshot() { return { fieldId: this.fieldId, t: this.time, units: [], dp: 0, killed: this.killed, total: this.total, resolved: this.resolved }; }
  drainEvents() { return []; }
}

// ---- DeadBattle ----------------------------------------------------------------------------------------------------
{
  const dead = new F.DeadBattle({ fieldId: 'd1', kind: 'unite', rect: { r0: 1, r1: 2, c0: 3, c1: 4 }, stageId: 's1',
    players: [{ playerId: 'p0' }, { playerId: 'p1' }] }, 'timeout');
  put('dead.result', dead.result());
  put('dead.meta', [dead.snapshot(), dead.fieldMeta(), dead.finished, dead.time, dead.tickCount, dead.errorCount]);
  probes.push({ name: 'dead' });
}

// ---- timelineSample / timelineAt -----------------------------------------------------------------------------------
{
  const b = new FakeBattle({ total: 10, finishAt: 100 });
  b.time = 5; b.killed = 4; b.resolved = 6;
  put('sample.0', F.timelineSample(b));
  b.resolved = NaN;
  put('sample.1', F.timelineSample(b));
  b.resolved = 99;
  put('sample.2', F.timelineSample(b));
  const tl = [[0, 0, 0, null], [1, 2, 3, 2], [3, 4, 5, 4]];
  put('at.0', F.timelineAt(tl, 2.5));
  put('at.1', F.timelineAt(tl, 99));
  put('at.2', F.timelineAt([], 5));
  put('at.3', F.timelineAt(tl, 1));
  probes.push({ name: 'timeline' });
}

// ---- HeadlessJob ---------------------------------------------------------------------------------------------------
const jobSum = (job) => {
  const out = job.output();
  const tl = out ? out.timeline : job.timeline;
  return {
    done: job.done, crashed: job.crashed, n: job.n, timelineLen: tl.length,
    last: tl[tl.length - 1],
    result: out ? out.result : null,
    outKeys: out ? Object.keys(out).sort() : null,
  };
};

{
  const job = new F.HeadlessJob(new FakeBattle({ finishAt: 3 }));
  const r = job.run(Infinity);
  put('job.run', { ret: r, ...jobSum(job) });
  probes.push({ name: 'job.run' });
}

{
  const job = new F.HeadlessJob(new FakeBattle({ finishAt: 40 }));
  let clk = 0;
  const now = () => clk;
  const origStep = job.battle.step.bind(job.battle);
  job.battle.step = () => { clk += 1; origStep(); };
  const first = job.run(8, now);
  const second = job.run(8, now);
  put('job.slice', { first, second, ...jobSum(job) });
  probes.push({ name: 'job.slice' });
}

{
  const errs = [];
  const job = new F.HeadlessJob(new FakeBattle({ crashAt: 2, finishAt: 99 }), { onError: (e) => errs.push(String(e && e.message)) });
  job.run(Infinity);
  put('job.crash', { errs, ...jobSum(job) });
  probes.push({ name: 'job.crash' });
}

{
  const job = new F.HeadlessJob(new FakeBattle({ finishAt: 2, noResult: true }), { players: ['p0', 'p1'] });
  job.run(Infinity);
  put('job.noResult', jobSum(job));
  probes.push({ name: 'job.noResult' });
}

{
  const job = new F.HeadlessJob(new FakeBattle({ finishAt: 100 }));
  const r = job.run(Infinity, undefined, { replaying: true, note() {}, stop: () => true });
  put('job.replay', { ret: r, ...jobSum(job) });
  probes.push({ name: 'job.replay' });
}

{
  const out = F.runHeadless(new FakeBattle({ finishAt: 5 }), { players: ['p0'] });
  put('job.headless', { keys: Object.keys(out).sort(), crashed: out.crashed, timelineLen: out.timeline.length,
    last: out.timeline[out.timeline.length - 1], result: out.result });
  probes.push({ name: 'runHeadless' });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchfieldrun: ' + items.length + ' items -> ' + OUT);
