// tools/dump-matchpause.mjs
//
// server/match/match/pause.js（MatchPause）的对拍：单人暂停的冻结 / 恢复（时钟整体后移）/ 结束丢弃 /
// 各种拒绝分支 / 场地时钟的 now。桩对局带假时钟 + 假定时器 + 可控场地表。
// 用法：node tools/dump-matchpause.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchpause.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const { MatchPause } = await import('../reference/app/server/match/match/pause.js');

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

function runScenario(sc) {
  const log = [];
  let clock = 0;
  let timerSeq = 0;
  const timers = [];

  const fields = (sc.fields || []).map((f) => ({
    cc: f.cc !== false, live: !!f.live, done: !!f.done, mode: f.mode || 'client',
    startAt: f.startAt ?? 0, lastProgressAt: f.lastProgressAt ?? 0,
    deadlineTimer: null, doneTimer: null, rearmDeadline: false, rearmRelease: false,
  }));

  const m = Object.assign(Object.create(MatchPause.prototype), {
    isSolo: sc.isSolo !== false,
    phase: sc.phase || 'COMBAT',
    paused: false, _pausedAt: 0, pausedMs: 0,
    _finalEnding: !!sc.finalEnding,
    fields,
    deadline: sc.deadline ?? 0, overtimeAt: sc.overtimeAt ?? 0,
    _bossStartAt: sc.bossStartAt === undefined ? null : sc.bossStartAt,
    _bossClock: null, _bossClockOn: !!sc.bossClockOn,
    sched: { now: () => clock },
    later(ms, fn) { const hh = { id: ++timerSeq, due: clock + ms, fn }; timers.push(hh); log.push(['later', hh.id, ms]); return hh; },
    cancel(hh) { if (!hh) return; log.push(['cancel', hh.id]); const i = timers.indexOf(hh); if (i >= 0) timers.splice(i, 1); },
    markPublic() { log.push(['public']); },
    _armDeadline(f) {
      log.push(['armDeadline', fields.indexOf(f)]);
      f.deadlineTimer = this.later(50, () => { f.deadlineTimer = null; log.push(['deadlineFire']); });
    },
    _armRelease(f) {
      log.push(['armRelease', fields.indexOf(f)]);
      f.doneTimer = this.later(60, () => { f.doneTimer = null; log.push(['releaseFire']); });
    },
    _bossClockTick() { log.push(['bossTick']); },
  });

  const snap = () => ({
    paused: m.paused, pausedAt: m._pausedAt, pausedMs: m.pausedMs,
    deadline: m.deadline, overtimeAt: m.overtimeAt,
    bossStartAt: m._bossStartAt, bossClock: m._bossClock ? m._bossClock.id : null,
    timers: timers.map((t) => t.id),
    fields: fields.map((f) => ({
      cc: f.cc, live: f.live, done: f.done, mode: f.mode,
      startAt: f.startAt, lastProgressAt: f.lastProgressAt,
      deadlineTimer: f.deadlineTimer ? f.deadlineTimer.id : null,
      doneTimer: f.doneTimer ? f.doneTimer.id : null,
      rearmDeadline: f.rearmDeadline, rearmRelease: f.rearmRelease,
    })),
  });

  for (const op of sc.ops || []) {
    switch (op.op) {
      case 'set': m[op.key] = op.value; break;
      case 'setFinal': m._finalEnding = op.value; break;
      case 'tick': clock += op.ms; break;
      case 'pause': log.push(['pause', op.on, m.setPause(null, op.on)]); break;
      case 'clear': m._clearPause(); log.push(['clear']); break;
      case 'now': log.push(['now', m._clockNow()]); break;
      case 'bossClock': m._bossClock = m.later(op.ms, () => { m._bossClock = null; log.push(['bossFire']); }); break;
      case 'fieldTimer': {
        const f = fields[op.idx];
        if (op.which === 'deadline') f.deadlineTimer = m.later(op.ms, () => { f.deadlineTimer = null; log.push(['deadlineFire', op.idx]); });
        else f.doneTimer = m.later(op.ms, () => { f.doneTimer = null; log.push(['releaseFire', op.idx]); });
        break;
      }
      case 'field': fields[op.idx][op.key] = op.value; break;
      case 'fire': {
        let guard = 0;
        for (;;) {
          const i = timers.findIndex((x) => x.due <= clock);
          if (i < 0 || guard++ > 500) break;
          const [hh] = timers.splice(i, 1);
          log.push(['fire', hh.id]);
          hh.fn();
        }
        break;
      }
      case 'state': log.push(['state', snap()]); break;
      default: throw new Error('unknown op ' + op.op);
    }
  }
  return { log, final: snap() };
}

const scenarios = [];
const add = (name, sc) => scenarios.push({ name, ...sc });

add('pause-resume', {
  fields: [{ live: true, mode: 'client', startAt: 100, lastProgressAt: 120 }],
  deadline: 10000, overtimeAt: 0, bossStartAt: 0,
  ops: [
    { op: 'fieldTimer', idx: 0, which: 'deadline', ms: 3000 },
    { op: 'fieldTimer', idx: 0, which: 'done', ms: 4000 },
    { op: 'pause', on: true },
    { op: 'state' },
    { op: 'now' },
    { op: 'tick', ms: 2000 },
    { op: 'now' },
    { op: 'pause', on: true },
    { op: 'state' },
    { op: 'pause', on: false },
    { op: 'state' },
    { op: 'now' },
    { op: 'fire' },
    { op: 'state' },
  ],
});

add('co-op', {
  isSolo: false,
  fields: [{ live: true }],
  ops: [
    { op: 'pause', on: true },
    { op: 'state' },
    { op: 'pause', on: false },
    { op: 'state' },
  ],
});

add('wrong-phase', {
  phase: 'PREP',
  fields: [{ live: true }],
  ops: [
    { op: 'pause', on: true },
    { op: 'state' },
  ],
});

add('no-battle', {
  fields: [{ live: false }, { live: true, done: true }],
  ops: [
    { op: 'pause', on: true },
    { op: 'state' },
  ],
});

add('final-ending', {
  finalEnding: true,
  fields: [{ live: true }],
  ops: [
    { op: 'pause', on: true },
    { op: 'state' },
  ],
});

add('clear', {
  fields: [{ live: true }],
  deadline: 5000,
  ops: [
    { op: 'pause', on: true },
    { op: 'tick', ms: 1500 },
    { op: 'clear' },
    { op: 'state' },
    { op: 'clear' },
    { op: 'state' },
  ],
});

add('boss-clock', {
  phase: 'FINAL_ASSAULT',
  bossClockOn: true,
  bossStartAt: 500,
  overtimeAt: 900,
  deadline: 800,
  fields: [{ live: true, mode: 'server', startAt: 200, lastProgressAt: 210 }],
  ops: [
    { op: 'bossClock', ms: 250 },
    { op: 'fieldTimer', idx: 0, which: 'done', ms: 1000 },
    { op: 'pause', on: true },
    { op: 'state' },
    { op: 'tick', ms: 700 },
    { op: 'pause', on: false },
    { op: 'state' },
    { op: 'fire' },
  ],
});

add('gates', {
  fields: [
    { cc: false, live: true, mode: 'client', startAt: 10, lastProgressAt: 20 },
    { live: true, done: true, mode: 'server', startAt: 30, lastProgressAt: 40 },
    { live: true, mode: 'client', startAt: 50, lastProgressAt: 60 },
  ],
  deadline: 1000, overtimeAt: 2000, bossStartAt: 3000,
  ops: [
    { op: 'fieldTimer', idx: 0, which: 'deadline', ms: 400 },
    { op: 'fieldTimer', idx: 1, which: 'done', ms: 800 },
    { op: 'fieldTimer', idx: 2, which: 'deadline', ms: 900 },
    { op: 'pause', on: true },
    { op: 'state' },
    { op: 'tick', ms: 500 },
    { op: 'pause', on: false },
    { op: 'state' },
    { op: 'fire' },
    { op: 'state' },
  ],
});

add('clock-now', {
  fields: [{ live: true }],
  ops: [
    { op: 'tick', ms: 42 },
    { op: 'now' },
    { op: 'pause', on: true },
    { op: 'tick', ms: 999 },
    { op: 'now' },
    { op: 'clear' },
    { op: 'now' },
  ],
});

add('rearm-flags', {
  fields: [{ live: true, mode: 'server', startAt: 70, lastProgressAt: 80 }],
  ops: [
    { op: 'pause', on: true },
    { op: 'field', idx: 0, key: 'rearmDeadline', value: true },
    { op: 'field', idx: 0, key: 'rearmRelease', value: true },
    { op: 'tick', ms: 100 },
    { op: 'pause', on: false },
    { op: 'state' },
  ],
});

const items = [];
const probes = { scenarios: [] };
for (const sc of scenarios) {
  items.push({ name: 'scenario.' + sc.name, want: canon(runScenario(sc)) });
  probes.scenarios.push({
    name: sc.name, isSolo: sc.isSolo !== false, phase: sc.phase || 'COMBAT',
    finalEnding: !!sc.finalEnding, deadline: sc.deadline ?? 0, overtimeAt: sc.overtimeAt ?? 0,
    bossStartAt: sc.bossStartAt === undefined ? null : sc.bossStartAt,
    bossClockOn: !!sc.bossClockOn, fields: sc.fields || [], ops: sc.ops || [],
  });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchpause: ' + items.length + ' items -> ' + OUT);
