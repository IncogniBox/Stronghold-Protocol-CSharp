// tools/dump-matchccsched.mjs
//
// server/match/match/clientCombat.js 的开场分派与计时器（`_launch` / `_assignClient` / `_armDeadline` /
// `_armRelease` / `_clearFieldTimers` / `_fieldDone` / `_maybeFieldsDone`）对拍（第 577 批）。
// 排期器是假的：`later` 只记 (延迟, 把手)，用例按脚本把把手点掉。
// 用法：node tools/dump-matchccsched.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchccsched.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const CC = await import('../reference/app/server/match/match/clientCombat.js');
const { GameData } = await import('../reference/app/server/match/gamedata.js');

const read = (f) => JSON.parse(readFileSync(resolve(ROOT, 'reference/app/data', f), 'utf8'));
const data = {
  enemies: read('enemies.json'), stages: read('stages.json'), waves: read('waves.json'),
  factions: read('factions.json'), config: read('config.json'), bosses: read('bosses.json'),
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
const items = [];
const probes = [];
const put = (name, value) => items.push({ name, want: canon(value) });

const mkPs = (id, seat, over = {}) => ({
  playerId: id, seat, isBot: false, left: false, connected: true, ...over,
});

const mkField = (id, kind, players, over = {}) => ({
  cc: true, fieldId: id, kind, players, battleId: 'b.' + id,
  battle: null, live: true, done: false, mode: null, authority: null,
  startAt: 0, result: null, resultSource: null, timeline: null, endGt: null,
  progress: { gt: 0, killed: 0, total: 3, leaks: 0, resolved: null, done: false },
  lastProgressAt: 0, bossAcked: 0, bossBy: {}, lpAcked: 0, lpCum: 0,
  deadlineTimer: null, doneTimer: null, waitTimer: null,
  spec: { timeLimit: 90 },
  ...over,
});

const summary = (f) => ({
  mode: f.mode, authority: f.authority, done: !!f.done, live: f.live,
  startAt: f.startAt, lastProgressAt: f.lastProgressAt,
  result: f.result ? {
    keys: Object.keys(f.result).sort(),
    time: f.result.time === undefined ? null : f.result.time,
    perPlayer: Object.keys(f.result.perPlayer || {}).sort(),
  } : null,
  progressDone: !!(f.progress && f.progress.done),
  timers: {
    deadline: f.deadlineTimer ?? null, done: f.doneTimer ?? null, wait: f.waitTimer ?? null,
    slice: f.sliceTimer ?? null, verify: f.verifyTimer ?? null,
  },
  job: f.job === undefined ? null : f.job,
  rearmDeadline: f.rearmDeadline ?? null,
  rearmRelease: f.rearmRelease ?? null,
});

const mkMatch = ({ now, instant = false, paused = false, players, fields = [] }) => {
  const log = [];
  const timers = [];
  let seq = 0;
  const m = Object.assign(Object.create(CC.MatchClientCombat.prototype), {
    gd, sched: { now: () => now(), instant }, paused, gameSpeed: 2,
    players: new Map(players.map((p) => [p.playerId, p])),
    fields,
    later(delay, fn) { const id = 't' + ++seq; timers.push({ id, delay, fn }); return id; },
    cancel(id) { timers.push({ id, delay: 'cancel' }); },
    _runOnServer(f, reason) { log.push(['runOnServer', f.fieldId, reason]); },
    markPublic() { log.push(['markPublic']); },
    _finishCombat(rf) { log.push(['finishCombat', m.fields.map((f) => (rf(f) ? 'y' : 'n'))]); },
    _finishUniteClient() { log.push(['finishUniteClient']); },
    _finishFinal(hidden, rf) { log.push(['finishFinal', !!hidden, m.fields.map((f) => (rf(f) ? 'y' : 'n'))]); },
  });
  return { m, log, timers };
};

// ---- _launch / _assignClient / _armDeadline -----------------------------------------------------------------------
{
  const now = () => 1000;
  const players = [mkPs('p0', 0), mkPs('p1', 1, { isBot: true }), mkPs('p2', 2, { isBot: true }), mkPs('p3', 3)];
  const fields = [
    mkField('n1', 'normal', ['p0', 'p1']),
    mkField('u1', 'unite', ['p2']),
    mkField('b1', 'boss', ['p3'], { spec: { timeLimit: 120 } }),
  ];
  const { m, log, timers } = mkMatch({ now, players, fields });
  m._launch(fields);
  put('launch.fields', fields.map(summary));
  put('launch.timers', timers);
  // 截止到点：客户端场地的 timeout 接管
  const dl = timers.find((t) => t.delay === 60000);
  if (dl) dl.fn();
  put('launch.log', log);
}

// ---- 暂停时的 _assignClient ---------------------------------------------------------------------------------------
{
  const now = () => 2000;
  const players = [mkPs('p0', 0)];
  const fields = [mkField('n2', 'normal', ['p0'])];
  const { m, log, timers } = mkMatch({ now, paused: true, players, fields });
  m._launch(fields);
  put('paused.fields', fields.map(summary));
  put('paused.timers', timers);
  put('paused.log', log);
}

// ---- _armRelease --------------------------------------------------------------------------------------------------
{
  const now = () => 5000;
  const players = [mkPs('p0', 0)];
  const fields = [
    mkField('r1', 'normal', ['p0'], { startAt: 1000, endGt: 12, result: { time: 12, perPlayer: { p0: {} } } }),
    mkField('r2', 'normal', ['p0'], { startAt: 1000, result: null }),
    mkField('r3', 'normal', ['p0'], { startAt: 1000, endGt: 4, result: { time: 4, perPlayer: {} }, done: true }),
  ];
  const { m, timers } = mkMatch({ now, players, fields });
  for (const f of fields) m._armRelease(f);
  put('release.timers', timers);
  put('release.fields', fields.map(summary));
  const t = timers.find((x) => x.delay === 2000);
  if (t) t.fn();
  put('release.after', fields.map(summary));

  const inst = mkMatch({ now: () => 5000, instant: true, players, fields: [fields[0]] });
  inst.m._armRelease(fields[0]);
  put('release.instant', inst.timers);
}

// ---- _fieldDone（缺战果时补合成结果） ------------------------------------------------------------------------------
{
  const now = () => 3000;
  const players = [mkPs('p0', 0)];
  const fields = [mkField('d1', 'normal', ['p0'], { bossBy: { p0: 30 } })];
  const { m, log } = mkMatch({ now, players, fields });
  m._fieldDone(fields[0]);
  put('done.field', summary(fields[0]));
  put('done.log', log);
}

// ---- _maybeFieldsDone 的阶段分派 ----------------------------------------------------------------------------------
const doneField = (id, kind, over = {}) => mkField(id, kind, ['p0'], { done: true, result: { time: 1 }, ...over });
const maybeCases = [
  { phase: 'COMBAT', fields: [doneField('c1', 'normal'), doneField('c2', 'normal')] },
  { phase: 'UNITE', fields: [doneField('u1', 'unite')] },
  { phase: 'FINAL_ASSAULT', fields: [doneField('f1', 'boss')] },
  { phase: 'HIDDEN_CORE', fields: [doneField('h1', 'hidden')] },
  { phase: 'COMBAT', fields: [doneField('c3', 'normal'), mkField('c4', 'normal', ['p0'])] },
  { phase: 'COMBAT', fields: [doneField('c5', 'normal'), { ...doneField('x6', 'normal'), cc: false }] },
  { phase: 'COMBAT', fields: [] },
];
maybeCases.forEach((c, i) => {
  const { m, log } = mkMatch({ now: () => 0, players: [mkPs('p0', 0)], fields: c.fields });
  m.phase = c.phase;
  m._maybeFieldsDone();
  put('maybe.' + i, log);
  probes.push({ phase: c.phase, fields: c.fields.map((f) => ({ fieldId: f.fieldId, cc: !!f.cc, done: !!f.done })) });
});

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchccsched: ' + items.length + ' items -> ' + OUT);
