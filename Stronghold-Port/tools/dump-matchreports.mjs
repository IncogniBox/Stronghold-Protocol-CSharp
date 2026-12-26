// tools/dump-matchreports.mjs
//
// server/match/match/reports.js 的 `_onProgress`（b.progress 的钳制与分流）与 `_bossResultDamage` 对拍（第 578 批）。
// `_onResult` / `_verifyResult` 依赖复算作业与接管，留待下一批。
// 用法：node tools/dump-matchreports.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchreports.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const R = await import('../reference/app/server/match/match/reports.js');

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

const mkPs = (id, seat = 0) => ({ playerId: id, seat, isBot: false, left: false, connected: true });

const mkField = (id, kind, players, over = {}) => ({
  cc: true, fieldId: id, kind, players, battleId: 'b.' + id,
  battle: null, live: true, done: false, mode: 'client', authority: players[0] ?? null,
  startAt: 0, result: null, resultSource: null, timeline: null, endGt: null,
  progress: { gt: 0, killed: 0, total: 3, leaks: 0, resolved: null },
  lastProgressAt: 0, bossAcked: 0, bossBy: {}, lpAcked: 0, lpCum: 0,
  deadlineTimer: null, doneTimer: null, waitTimer: null,
  spec: { timeLimit: 90, spawns: [{}, {}] },
  ...over,
});

const progressOf = (f) => {
  const p = f.progress;
  return {
    gt: p.gt, killed: p.killed, total: p.total, leaks: p.leaks,
    resolved: p.resolved === undefined ? null : p.resolved,
    left: p.left === undefined ? null : p.left,
    lastProgressAt: f.lastProgressAt,
  };
};

const mkMatch = (fields, { clientCombat = true, now = 7000 } = {}) => {
  const log = [];
  const m = Object.assign(Object.create(R.MatchReports.prototype), {
    clientCombat, fields, sched: { now: () => now },
    _creditBoss(f, cum, by) { log.push(['creditBoss', f.fieldId, cum ?? null, by ?? null]); },
    _creditLp(f, amount, cumulative) { log.push(['creditLp', f.fieldId, amount ?? null, !!cumulative]); },
    _noteLeaksBy(f, by) { log.push(['noteLeaksBy', f.fieldId, by ?? null]); },
    _checkFinalEnd() { log.push(['checkFinalEnd']); },
    _broadcastPool(force) { log.push(['broadcastPool', !!force]); },
    _bossPublic() { log.push(['bossPublic']); },
    markPublic() { log.push(['markPublic']); },
  });
  return { m, log };
};

const CASES = [
  { name: 'serverRun', clientCombat: false, field: mkField('n1', 'normal', ['p0']), msg: { battleId: 'b.n1', gt: 3 } },
  { name: 'missing', field: null, msg: { battleId: 'b.zz', gt: 3 } },
  { name: 'staleBattle', field: mkField('n1', 'normal', ['p0']), msg: { battleId: 'b.other', gt: 3 } },
  { name: 'done', field: mkField('n1', 'normal', ['p0'], { done: true }), msg: { battleId: 'b.n1', gt: 3, total: 9 } },
  { name: 'serverMode', field: mkField('n1', 'normal', ['p0'], { mode: 'server' }), msg: { battleId: 'b.n1', gt: 3 } },
  { name: 'notAuthority', field: mkField('n1', 'normal', ['p0'], { authority: 'p1' }), msg: { battleId: 'b.n1', gt: 3 } },
  {
    name: 'normal', field: mkField('n1', 'normal', ['p0']),
    msg: { battleId: 'b.n1', gt: 12.5, total: 50, killed: 20, resolved: 7, leaks: 2 },
  },
  {
    name: 'clamp', field: mkField('n2', 'normal', ['p0'], { progress: { gt: 3700, killed: 5, total: 800, leaks: 0, resolved: null } }),
    msg: { battleId: 'b.n2', gt: 99999, total: 9999, killed: 5000, leaks: 1 },
  },
  {
    name: 'resolvedFloor', field: mkField('n3', 'normal', ['p0']),
    msg: { battleId: 'b.n3', gt: 1, total: 3, killed: 1, resolved: -5 },
  },
  {
    name: 'resolvedCeil', field: mkField('n4', 'normal', ['p0']),
    msg: { battleId: 'b.n4', gt: 1, total: 3, killed: 1, resolved: 200000 },
  },
  {
    name: 'resolvedFraction', field: mkField('n5', 'normal', ['p0']),
    msg: { battleId: 'b.n5', gt: 1, total: 3, killed: 1, resolved: 2.5 },
  },
  {
    name: 'uniteLeft', field: mkField('u1', 'unite', ['p0']),
    msg: { battleId: 'b.u1', gt: 4, total: 6, killed: 2, leaks: 3, left: { p0: 3, p1: 0 } },
  },
  {
    name: 'uniteNullLeft', field: mkField('u2', 'unite', ['p0'], { progress: { gt: 0, killed: 0, total: 3, leaks: 0, resolved: null, left: { p0: 2 } } }),
    msg: { battleId: 'b.u2', gt: 2, total: 3, killed: 1, left: null },
  },
  {
    name: 'boss', field: mkField('b1', 'boss', ['p0'], { bossBy: { p0: 4 } }),
    msg: { battleId: 'b.b1', gt: 30, total: 12, killed: 6, leaks: 5, bossDmg: 120, by: { p0: 120 }, leaksBy: { p1: 2 } },
  },
  {
    name: 'hidden', field: mkField('h1', 'hidden', ['p0']),
    msg: { battleId: 'b.h1', gt: 8, total: 9, killed: 1 },
  },
];

CASES.forEach((c, i) => {
  const fields = c.field ? [c.field] : [];
  const { m, log } = mkMatch(fields, { clientCombat: c.clientCombat === undefined ? true : c.clientCombat });
  const ps = mkPs('p0');
  const ret = m._onProgress(ps, c.msg);
  put('progress.' + i, {
    ret, log,
    progress: c.field ? progressOf(c.field) : null,
  });
  probes.push({ name: c.name, msg: c.msg, clientCombat: c.clientCombat === undefined ? true : c.clientCombat });
});

// ---- _bossResultDamage ---------------------------------------------------------------------------------------------
const DMG = [
  { players: ['p0', 'p1'], bossBy: { p0: 30, p1: 0 }, perPlayer: { p0: { bossDamage: 10 }, p1: { bossDamage: 7 } } },
  { players: ['p0', 'p1'], bossBy: { p0: 30 }, perPlayer: { p0: {}, p1: {} } },
  { players: ['p0'], bossBy: { p0: 12 }, perPlayer: {} },
];
DMG.forEach((c, i) => {
  const f = mkField('b' + i, 'boss', c.players, { bossBy: c.bossBy });
  const result = { perPlayer: JSON.parse(JSON.stringify(c.perPlayer)) };
  R.MatchReports.prototype._bossResultDamage.call({}, f, result);
  put('bossDamage.' + i, result.perPlayer);
  probes.push({ name: 'bossDamage.' + i, players: c.players, bossBy: c.bossBy, perPlayer: c.perPlayer });
});

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchreports: ' + items.length + ' items -> ' + OUT);
