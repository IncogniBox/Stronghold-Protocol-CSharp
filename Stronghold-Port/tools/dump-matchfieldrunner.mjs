// tools/dump-matchfieldrunner.mjs
//
// server/match/fields.js 的实时节拍（FieldRunner / HeadlessPacer）对拍（第 583 批）。
// 调度器是假的：`setInterval` 只记回调，用例按脚本推进时钟再点拍。
// 用法：node tools/dump-matchfieldrunner.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchfieldrunner.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const F = await import('../reference/app/server/match/fields.js');
const C = await import('../reference/app/server/sim/constants.js');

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
  constructor({ fieldId = 'f', kind = 'normal', finishAt = 5, crashAt = null } = {}) {
    this.fieldId = fieldId; this.kind = kind; this.finishAt = finishAt; this.crashAt = crashAt;
    this.time = 0; this.tickCount = 0; this.finished = false; this.steps = 0; this.drained = 0;
  }
  step() {
    this.steps++;
    if (this.crashAt != null && this.steps >= this.crashAt) throw new Error('boom');
    this.tickCount = this.steps;
    this.time = this.steps / 30;
    if (this.steps >= this.finishAt) this.finished = true;
  }
  forceEnd() { this.finished = true; }
  result() { return { time: this.time, perPlayer: { p0: { killed: this.steps, total: 10 } } }; }
  snapshot() { return { fieldId: this.fieldId, t: this.time, units: [], dp: 0, killed: this.steps, total: 10, resolved: this.steps }; }
  drainEvents() { this.drained++; return []; }
}

const mkHost = ({ instant = false, watchers = {} } = {}) => {
  const log = [];
  const timers = [];
  let seq = 0;
  const clk = { v: 0 };
  const m = {
    clk,
    sched: {
      now: () => clk.v, instant,
      setInterval(fn, ms) { const id = 'i' + (++seq); timers.push({ id, ms, fn, kind: 'interval' }); return id; },
      clearInterval(id) { log.push(['clearInterval', id]); },
    },
    guard(fn) { fn(); },
    paused: false, gameSpeed: 2,
    reportError(label, e) { log.push(['reportError', label, String(e && e.message)]); },
    markPublic() { log.push(['markPublic']); },
    later(delay, fn) { const id = 't' + (++seq); timers.push({ id, delay, fn, kind: 'later' }); return id; },
    watchersOf(fid) { return watchers[fid] || []; },
    sendTo(pid, msg) { log.push(['send', pid, msg.t, msg.fieldId]); },
  };
  return { m, log, timers, clk };
};

const runnerSum = (r) => ({ ticks: r.ticks, done: r.done, stopped: r.stopped, crashes: r.crashes, time: r.time,
  live: r.fields.map((f) => !!f.live) });

// ---- FieldRunner 瞬时 -----------------------------------------------------------------------------------------------
{
  const { m, log, timers } = mkHost({ instant: true });
  const f1 = { fieldId: 'f1', kind: 'normal', players: ['p0'], battle: new FakeBattle({ finishAt: 5 }) };
  let doneLog = null;
  const r = new F.FieldRunner(m, [f1], { onDone: (rr) => { doneLog = runnerSum(rr); } });
  r.start();
  timers[0].fn();
  put('runner.instant', { sum: runnerSum(r), doneLog, log, drained: f1.battle.drained });
  probes.push({ name: 'runner.instant' });
}

// ---- FieldRunner 实时节拍 / 暂停 / 结束回调 -------------------------------------------------------------------------
{
  const { m, log, timers, clk } = mkHost();
  const f1 = { fieldId: 'f1', kind: 'normal', players: ['p0'], battle: new FakeBattle({ finishAt: 500 }) };
  const f2 = { fieldId: 'f2', kind: 'normal', players: ['p1'], battle: new FakeBattle({ finishAt: 500 }) };
  const r = new F.FieldRunner(m, [f1, f2], { onDone: () => log.push(['onDone']) });
  r.start();
  clk.v = 50; timers[0].fn();
  const afterFirst = runnerSum(r);
  m.paused = true;
  clk.v = 100; timers[0].fn();
  const afterPause = runnerSum(r);
  m.paused = false;
  clk.v = 150; timers[0].fn();
  const afterResume = runnerSum(r);
  put('runner.pump', { afterFirst, afterPause, afterResume, log });
  probes.push({ name: 'runner.pump' });
}

// ---- FieldRunner 崩溃 → 替身 ----------------------------------------------------------------------------------------
{
  const { m, log, timers, clk } = mkHost();
  const f1 = { fieldId: 'f1', kind: 'normal', players: ['p0'], battle: new FakeBattle({ finishAt: 500, crashAt: 2 }) };
  const r = new F.FieldRunner(m, [f1], { onDone: () => log.push(['onDone']) });
  r.start();
  clk.v = 100; timers[0].fn();
  put('runner.crash', { sum: runnerSum(r), log, dead: f1.battle instanceof F.DeadBattle,
    result: r.resultOf(f1) });
  probes.push({ name: 'runner.crash' });
}

// ---- FieldRunner 观战者广播 -----------------------------------------------------------------------------------------
{
  const { m, log, timers, clk } = mkHost({ watchers: { f1: ['p0'] } });
  const f1 = { fieldId: 'f1', kind: 'normal', players: ['p0'], battle: new FakeBattle({ finishAt: 4 }) };
  const r = new F.FieldRunner(m, [f1], {});
  r.start();
  clk.v = 50; timers[0].fn();
  put('runner.emit', { sum: runnerSum(r), log, drained: f1.battle.drained });
  probes.push({ name: 'runner.emit' });
}

// ---- FieldRunner 开跑即全死 ----------------------------------------------------------------------------------------
{
  const { m, log } = mkHost();
  const dead = new FakeBattle({ finishAt: 0 });
  dead.finished = true;
  let done = 0;
  new F.FieldRunner(m, [{ fieldId: 'f1', kind: 'normal', players: [], battle: dead }], { onDone: () => done++ }).start();
  put('runner.dead', { done, log });
  probes.push({ name: 'runner.dead' });
}

// ---- HeadlessPacer -------------------------------------------------------------------------------------------------
{
  const { m, log, timers, clk } = mkHost();
  const p = new F.HeadlessPacer(m);
  const done = [];
  const e1 = p.add({ battle: new FakeBattle({ fieldId: 'b1', finishAt: 100 }), onDone: (e) => done.push(['done', e.battle.fieldId]) });
  clk.v = 50; timers[0].fn();
  put('pacer.pump', { steps: e1.battle.steps, ticks: e1.battle.tickCount, done: !!e1.done, log });
  probes.push({ name: 'pacer.pump' });
}

{
  const { m, log, timers } = mkHost();
  const p = new F.HeadlessPacer(m);
  const done = [];
  const e1 = p.add({ battle: new FakeBattle({ fieldId: 'b1', finishAt: 20 }), onDone: (e) => done.push(['done', e.battle.fieldId]) });
  p.skipTo(e1, 1);
  put('pacer.skip', { steps: e1.battle.steps, ticks: e1.battle.tickCount, done: e1.done, doneLog: done, log, entries: p.entries.size });
  probes.push({ name: 'pacer.skip' });
}

{
  const { m, log, timers, clk } = mkHost();
  const p = new F.HeadlessPacer(m);
  const e1 = p.add({ battle: new FakeBattle({ fieldId: 'b1', finishAt: 5000 }), onTick: () => log.push(['onTick']) });
  p.skipTo(e1, 1, { budgetTicks: 2 });
  const armed = { skipTicks: e1.skipTicks, budget: e1.skipBudget, skipped: e1.skipped };
  clk.v = 50; timers[0].fn();
  put('pacer.budget', { armed, after: { skipTicks: e1.skipTicks, skipped: e1.skipped, steps: e1.battle.steps }, log });
  probes.push({ name: 'pacer.budget' });
}

{
  const { m, log, timers } = mkHost();
  const p = new F.HeadlessPacer(m);
  const e1 = p.add({ battle: new FakeBattle({ finishAt: 5000 }) });
  p.remove(e1);
  put('pacer.remove', { entries: p.entries.size, log });
  const p2 = new F.HeadlessPacer(m);
  p2.add({ battle: new FakeBattle({ finishAt: 5000 }) });
  p2.stop();
  put('pacer.stop', { entries: p2.entries.size, stopped: p2.stopped, log });
  probes.push({ name: 'pacer.stop' });
}

{
  const { m, log, timers } = mkHost();
  const p = new F.HeadlessPacer(m);
  const e1 = p.add({ battle: new FakeBattle({ fieldId: 'b1', finishAt: 5000, crashAt: 3 }), onDone: () => log.push(['done', 'b1']) });
  p.skipTo(e1, 1);
  put('pacer.crash', { steps: e1.battle.steps, finished: e1.battle.finished, done: e1.done, log });
  probes.push({ name: 'pacer.crash' });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchfieldrunner: ' + items.length + ' items -> ' + OUT);


