// tools/dump-matchreportsresult.mjs
//
// server/match/match/reports.js 的 `_onResult`（b.result 的校验 / 可信度 / 接管分派）对拍（第 579 批）。
// `_verifyResult` 本体属于复算作业管线，这里只验它的调用点。
// 用法：node tools/dump-matchreportsresult.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchreportsresult.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const R = await import('../reference/app/server/match/match/reports.js');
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

const specOf = (kind) => ({
  v: 1, kind, modeId: 'mode_multi_hard', round: 1, timeLimit: 60, seed: 42,
  players: [{ playerId: 'p0', units: [] }], spawns: [], routes: [], flags: { layerGainsEnabled: true },
});
const resultOf = (over = {}) => ({
  time: 10, reason: 'forced',
  perPlayer: { p0: { killed: 0, total: 0, leaked: [], perfect: true, layerGains: {}, coins: 0, bossDamage: 120 } },
  ...over,
});
const invalidResult = () => resultOf({ reason: 'bogus' });

const mkField = (id, kind, over = {}) => ({
  cc: true, fieldId: id, kind, players: ['p0'], battleId: 'b.' + id,
  battle: null, live: true, done: false, mode: 'client', authority: 'p0',
  startAt: 0, result: null, resultSource: null, timeline: null, endGt: null,
  progress: { gt: 0, killed: 0, total: 3, leaks: 0, resolved: null },
  lastProgressAt: 0, bossAcked: 0, bossBy: {}, lpAcked: 0, lpCum: 0,
  heldResult: null, bossReported: null, verifyJob: null,
  deadlineTimer: null, doneTimer: null, waitTimer: null,
  spec: specOf(kind),
  ...over,
});

const resSum = (r) => (r ? {
  keys: Object.keys(r).sort(),
  reason: r.reason, time: r.time,
  perPlayer: Object.fromEntries(Object.entries(r.perPlayer || {}).map(([k, v]) => [k, {
    bossDamage: v.bossDamage === undefined ? null : v.bossDamage, killed: v.killed, total: v.total,
  }])),
} : null);

const mkMatch = (opts) => {
  const log = [];
  const m = Object.assign(Object.create(R.MatchReports.prototype), {
    gd, clientCombat: opts.clientCombat !== false,
    fields: opts.field ? [opts.field] : [],
    requireCs: !!opts.requireCs, cs: opts.cs ?? 'csmatch000',
    roomCode: 'R1', verifyStats: { rejected: 0 },
    _finalEnding: opts.finalEnding ?? null,
    bossPool: opts.pool ?? null,
    log: { warn: (msg) => log.push(['warn', msg]) },
    _creditBoss(f, cum, by) { log.push(['creditBoss', f.fieldId, cum ?? null, by ?? null]); },
    _bossHandover(f, why, o) { log.push(['bossHandover', f.fieldId, why, !!(o && o.demote)]); },
    _runOnServer(f, why) { log.push(['runOnServer', f.fieldId, why]); },
    _verifyResult(f, result, accept) { log.push(['verify', f.fieldId, result.reason]); accept(result); },
    _fieldDone(f) { f.done = true; log.push(['fieldDone', f.fieldId]); },
    _checkFinalEnd() { log.push(['checkFinalEnd']); },
    _broadcastPool(force) { log.push(['broadcastPool', !!force]); },
    markPublic() { log.push(['markPublic']); },
    _fieldElapsed() { return 12.5; },
  });
  return { m, log };
};

const mkPool = (hp) => ({
  hp,
  dmg: [],
  damage(pid, amount) { this.dmg.push([pid, amount]); },
});

const CASES = [
  { name: 'serverRun', clientCombat: false, field: mkField('n1', 'normal'), result: resultOf() },
  { name: 'missing', field: null, result: resultOf() },
  { name: 'done', field: mkField('n1', 'normal', { done: true }), result: resultOf() },
  { name: 'held', field: mkField('n1', 'normal', { heldResult: resultOf() }), result: resultOf() },
  { name: 'serverMode', field: mkField('n1', 'normal', { mode: 'server' }), result: resultOf() },
  { name: 'notAuthority', field: mkField('n1', 'normal', { authority: 'p9' }), result: resultOf() },
  { name: 'csMissing', requireCs: true, field: mkField('n1', 'normal'), result: resultOf() },
  { name: 'csOther', requireCs: true, field: mkField('n1', 'normal'), result: resultOf(), msgCs: 'othercontent1' },
  { name: 'csMatch', requireCs: true, field: mkField('n1', 'normal'), result: resultOf(), msgCs: 'csmatch000' },
  { name: 'invalidNormal', field: mkField('n1', 'normal'), result: invalidResult() },
  { name: 'invalidBoss', field: mkField('b1', 'boss'), result: invalidResult() },
  { name: 'invalidBossFinal', finalEnding: 'forced', field: mkField('b1', 'boss'), result: invalidResult() },
  { name: 'okNormal', field: mkField('n1', 'normal'), result: resultOf() },
  {
    name: 'bossPoolEmpty', field: mkField('b1', 'boss', { bossBy: { p0: 0 } }),
    result: resultOf({ reason: 'cleared' }), pool: mkPool(0),
  },
  {
    name: 'bossDust', finalEnding: 'other', field: mkField('b1', 'boss'),
    result: resultOf({ reason: 'cleared' }), pool: mkPool(0.5),
  },
  {
    name: 'bossHeld', field: mkField('b1', 'boss'),
    result: resultOf({ reason: 'cleared' }), pool: mkPool(100),
  },
  {
    name: 'bossHandover', field: mkField('b1', 'boss'),
    result: resultOf({ reason: 'cleared' }), pool: mkPool(500),
  },
  {
    name: 'bossForced', finalEnding: 'forced', field: mkField('b1', 'boss'),
    result: resultOf({ reason: 'cleared' }), pool: mkPool(500),
  },
];

CASES.forEach((c, i) => {
  const fields = c.field ? [c.field] : [];
  const { m, log } = mkMatch({
    clientCombat: c.clientCombat, field: c.field, requireCs: c.requireCs,
    finalEnding: c.finalEnding, pool: c.pool,
  });
  const msg = { battleId: c.field ? c.field.battleId : 'b.zz', result: c.result };
  if (c.msgCs !== undefined) msg.cs = c.msgCs;
  const ret = m._onResult({ playerId: 'p0' }, msg);
  put('result.' + i, {
    ret, log, rejected: m.verifyStats.rejected,
    done: !!(c.field && c.field.done),
    resultSource: c.field ? (c.field.resultSource ?? null) : null,
    held: !!(c.field && c.field.heldResult),
    result: c.field ? resSum(c.field.result) : null,
    poolDmg: c.pool ? c.pool.dmg : null,
  });
  probes.push({
    name: c.name, clientCombat: c.clientCombat !== false, requireCs: !!c.requireCs,
    msgCs: c.msgCs ?? null, finalEnding: c.finalEnding ?? null,
    poolHp: c.pool === undefined ? null : c.pool, result: c.result,
    field: c.field ? { fieldId: c.field.fieldId, kind: c.field.kind, done: !!c.field.done,
      held: !!c.field.heldResult, mode: c.field.mode, authority: c.field.authority,
      bossBy: c.field.bossBy } : null,
  });
});

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchreportsresult: ' + items.length + ' items -> ' + OUT);

