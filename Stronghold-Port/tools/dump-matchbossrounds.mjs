// tools/dump-matchbossrounds.mjs
//
// server/match/match/bossRounds.js 的记账部分（血池上限 / 预算 / 累计记账 / 队伍 LP / 加时 / LP 份额）对拍（第 581 批）。
// 用法：node tools/dump-matchbossrounds.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchbossrounds.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const UP = resolve(ROOT, '..', '..', '上游', 'v0.4.2');
const U = `file:///${UP.replace(/\\/g, '/')}`;
const B = await import(`${U}/server/match/match/bossRounds.js`);
const FA = await import(`${U}/server/match/finalAssault.js`);
const { GameData } = await import(`${U}/server/match/gamedata.js`);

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
  if (v instanceof Map) return canon([...v.entries()].sort((a, b) => (a[0] < b[0] ? -1 : a[0] > b[0] ? 1 : 0)));
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const items = [];
const probes = [];
const put = (name, value) => items.push({ name, want: canon(value) });

const mkPs = (id, seat, over = {}) => ({ playerId: id, seat, lp: 10, lpAtFinal: null, _dirty: 0, dirty() { this._dirty++; }, ...over });
const mkField = (id, over = {}) => ({
  cc: true, fieldId: id, kind: 'boss', players: ['p0', 'p1'], battleId: 'b.' + id,
  done: false, mode: 'client', authority: 'p0', resultSource: null,
  bossAcked: 0, bossBy: {}, bossReported: null, lpAcked: 0, lpCum: 0, lpReported: 0, leaksBy: null,
  ...over,
});
const fSum = (f) => ({
  bossAcked: f.bossAcked, bossBy: f.bossBy, bossReported: f.bossReported,
  lpAcked: f.lpAcked, lpCum: f.lpCum, lpReported: f.lpReported, leaksBy: f.leaksBy,
});

const mkMatch = (opts = {}) => {
  const log = [];
  const timers = [];
  let seq = 0;
  const m = Object.assign(Object.create(B.MatchBoss.prototype), {
    gd: opts.gd ?? gd,
    dev: !!opts.dev, devBossOverrides: opts.devBossOverrides ?? null,
    bossPool: opts.pool ?? null, _finalEnding: opts.finalEnding ?? null,
    teamLp: opts.teamLp === undefined ? null : opts.teamLp,
    clientCombat: !!opts.clientCombat, phase: opts.phase ?? 'COMBAT',
    fields: opts.fields ?? [], disposed: false, ended: false,
    _bossPubTimer: null, _bossPubAt: 0, overtimeApplied: 0,
    bossOvertimeStartReal: opts.overtimeStart === undefined ? 150 : opts.overtimeStart,
    sched: { now: () => (opts.now ?? 0) },
    later(delay, fn) { const id = 't' + (++seq); timers.push({ id, delay, fn }); return id; },
    markPublic() { log.push(['markPublic']); },
    alivePlayers() { return opts.alive ?? []; },
    _fieldElapsed() { return opts.elapsed ?? 0; },
  });
  return { m, log, timers };
};

// ---- bossPoolHp（0.4 已把 _bossPoolHp / _bossEnemyOverrides 移到 finalAssault.js；开发者覆盖已删除） ----------------
{
  const cases = [
    { name: 'official', gd, bossId: 'boss_1', alive: 4 },
  ];
  cases.forEach((c, i) => {
    put('poolHp.' + i, FA.bossPoolHp(c.gd, c.bossId, c.alive));
    probes.push({ name: c.name, bossId: c.bossId, alive: c.alive });
  });
}

// ---- 预算 ----------------------------------------------------------------------------------------------------------
{
  const { m } = mkMatch({ elapsed: 10, pool: new FA.SharedBossPool(1000) });
  put('budget.dmg', m._bossDmgBudget({}));
  put('budget.lp', m._bossLpBudget({}));
  const { m: m0 } = mkMatch({ elapsed: 0, pool: new FA.SharedBossPool(1000) });
  put('budget.zero', [m0._bossDmgBudget({}), m0._bossLpBudget({})]);
  probes.push({ name: 'budget', poolMax: 1000, elapsed: 10 });
}

// ---- _creditBoss ---------------------------------------------------------------------------------------------------
{
  const run = (opts, field, cum, by) => {
    const pool = opts.pool === null ? null : new FA.SharedBossPool(opts.poolMax ?? 1000);
    const { m, log } = mkMatch({ ...opts, pool });
    m._creditBoss(field, cum, by);
    return { log, f: fSum(field), pool: pool ? { hp: pool.hp, byPlayer: pool.byPlayer } : null };
  };
  put('credit.0', run({ elapsed: 1 }, mkField('b1'), 150, { p0: 100, p1: 50 }));
  const twoStep = mkField('b2');
  const pool = new FA.SharedBossPool(1000);
  const { m } = mkMatch({ elapsed: 1, pool });
  m._creditBoss(twoStep, 150, { p0: 100, p1: 50 });
  m._creditBoss(twoStep, 250, { p0: 200, p1: 50 });
  put('credit.1', { f: fSum(twoStep), pool: { hp: pool.hp, byPlayer: pool.byPlayer } });
  put('credit.2', run({ elapsed: 1 }, mkField('b3'), 150, null));
  put('credit.3', run({ elapsed: 1, finalEnding: 'forced' }, mkField('b4'), 150, { p0: 100 }));
  put('credit.4', run({ elapsed: 1, pool: null }, mkField('b5'), 150, { p0: 100 }));
  put('credit.5', run({ elapsed: 1 }, mkField('b6'), NaN, { p0: 100 }));
  put('credit.6', run({ elapsed: 1 }, mkField('b7', { bossAcked: 500 }), 150, { p0: 100 }));
  probes.push({ name: 'credit', poolMax: 1000 });
}

// ---- _creditLp -----------------------------------------------------------------------------------------------------
{
  const cumField = mkField('l1');
  const { m, log } = mkMatch({ elapsed: 0 });
  m._creditLp(cumField, 40, true);
  m._creditLp(cumField, 40, true);
  put('lp.0', { log, f: fSum(cumField) });
  const cumField2 = mkField('l2');
  const { m: m2, log: log2 } = mkMatch({ elapsed: 5 });
  m2._creditLp(cumField2, 40, true);
  put('lp.1', { log: log2, f: fSum(cumField2) });
  const deltaField = mkField('l3');
  const { m: m3, log: log3 } = mkMatch({});
  m3._creditLp(deltaField, 3);
  m3._creditLp(deltaField, 2);
  put('lp.2', { log: log3, f: fSum(deltaField) });
  const { m: m4, log: log4 } = mkMatch({});
  m4._creditLp(mkField('l4'), -1);
  m4._creditLp(mkField('l5'), NaN);
  put('lp.3', log4);
  probes.push({ name: 'creditLp' });
}

// ---- _noteLeaksBy / _bossLeaksAgree --------------------------------------------------------------------------------
{
  const f = mkField('n1');
  const { m } = mkMatch({});
  m._noteLeaksBy(f, { p0: 2, p1: 1 });
  m._noteLeaksBy(f, { p0: 1, p1: 3 });
  put('leaksBy.0', f.leaksBy);
  const f2 = mkField('n2');
  m._noteLeaksBy(f2, null);
  put('leaksBy.1', f2.leaksBy ?? null);
  const res = { perPlayer: { p0: { leaked: [{ lpr: 1 }, { lpr: 2 }] }, p1: { leaked: [] } } };
  const cases = [
    { f: mkField('a1'), res, pid: 'p0' },
    { f: mkField('a2', { resultSource: 'server' }), res, pid: 'p0' },
    { f: mkField('a3', { lpReported: 5, leaksBy: null }), res, pid: 'p0' },
    { f: mkField('a4', { lpReported: 5, leaksBy: { p0: 3, p1: 0 } }), res, pid: 'p0' },
    { f: mkField('a5', { lpReported: 5, leaksBy: { p0: 4, p1: 0 } }), res, pid: 'p0' },
    { f: mkField('a6', { cc: false, lpReported: 5, leaksBy: null }), res, pid: 'p0' },
    { f: mkField('a7', { lpReported: 5, leaksBy: { p0: 3 } }), res, pid: 'p1' },
  ];
  put('agree', cases.map((c) => m._bossLeaksAgree(c.f, c.res, c.pid)));
  probes.push({ name: 'agree', res });
}

// ---- _bossLeak / _teamLpLoss / _bossPublic -------------------------------------------------------------------------
{
  const { m, log } = mkMatch({ teamLp: 100 });
  m._bossLeak({ lpr: 2 });
  m._bossLeak({});
  m._bossLeak(null);
  put('leak.0', { teamLp: m.teamLp, log });
  const { m: m2, log: log2 } = mkMatch({ teamLp: null });
  m2._bossLeak({ lpr: 2 });
  put('leak.1', { teamLp: m2.teamLp, log: log2 });

  const { m: m3, log: log3 } = mkMatch({ teamLp: 50 });
  m3._teamLpLoss(5);
  m3._teamLpLoss(0);
  m3._teamLpLoss(-3);
  m3._teamLpLoss(NaN);
  m3._teamLpLoss(100);
  put('lpLoss.0', { teamLp: m3.teamLp, log: log3 });
  const { m: m4, log: log4, timers } = mkMatch({ teamLp: 50, clientCombat: true, phase: 'FINAL_ASSAULT', fields: [mkField('c1')] });
  m4._teamLpLoss(5);
  put('lpLoss.1', { teamLp: m4.teamLp, log: log4, timers: timers.map((t) => ({ id: t.id, delay: t.delay })), timer: m4._bossPubTimer });

  const { m: m5, log: log5, timers: timers5 } = mkMatch({ now: 200 });
  m5._bossPubAt = 100;
  m5._bossPublic();
  m5._bossPublic();
  put('public.arm', { log: log5, timers: timers5.map((t) => ({ id: t.id, delay: t.delay })), timer: m5._bossPubTimer });
  timers5[0].fn();
  put('public.fire', { log: log5, timer: m5._bossPubTimer, at: m5._bossPubAt });
  probes.push({ name: 'bossPublic' });
}

// ---- _applyOvertime ------------------------------------------------------------------------------------------------
{
  const { m, log } = mkMatch({ teamLp: 100, overtimeStart: 150 });
  m._applyOvertime(0);
  m._applyOvertime(1000);
  m._applyOvertime(1200);
  put('overtime.0', { teamLp: m.teamLp, applied: m.overtimeApplied, log });
  probes.push({ name: 'overtime', scale: gd.combatTimeScale });
}

// ---- _syncTeamLp ---------------------------------------------------------------------------------------------------
{
  const mk = (seat, lpAtFinal, lp) => mkPs('p' + seat, seat, { lpAtFinal, lp });
  const alive = [mk(0, 10, 10), mk(1, 20, 20), mk(2, 30, 30)];
  const { m } = mkMatch({ teamLp: 25, alive });
  m._syncTeamLp();
  put('sync.0', alive.map((p) => ({ lp: p.lp, dirty: p._dirty })));

  const alive0 = [mk(0, 0, 5), mk(1, 0, 5), mk(2, 0, 5)];
  const { m: m2 } = mkMatch({ teamLp: 25, alive: alive0 });
  m2._syncTeamLp();
  put('sync.1', alive0.map((p) => ({ lp: p.lp, dirty: p._dirty })));

  const aliveNull = [mk(0, null, 3)];
  const { m: m3 } = mkMatch({ teamLp: 25, alive: aliveNull });
  m3._syncTeamLp();
  put('sync.2', { lp: aliveNull[0].lp, dirty: aliveNull[0]._dirty });

  const { m: m4 } = mkMatch({ teamLp: null, alive: [mk(0, 10, 10)] });
  m4._syncTeamLp();
  put('sync.3', { lp: aliveNull[0].lp, dirty: aliveNull[0]._dirty, teamLp: m4.teamLp });
  probes.push({ name: 'sync' });
}

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchbossrounds: ' + items.length + ' items -> ' + OUT);


