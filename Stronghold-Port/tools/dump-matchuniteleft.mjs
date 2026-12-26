// tools/dump-matchuniteleft.mjs
//
// server/match/match/unitePhase.js 的 `_uniteLeft`（+ `_unitePlanFor` / `_uniteFieldFor`）对拍：
// 一位漏怪者还站在联防场地上的敌人数（结果 / 合成结果 / 进度 left / 时间线 / 服务端战斗 / 100 席变体）。
// 计费的边界（uniteBillBounds）由夹具直接给，对拍只锁 `_uniteLeft` 自己的判断。
// 用法：node tools/dump-matchuniteleft.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchuniteleft.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const U = await import('../reference/app/server/match/match/unitePhase.js');
const SU = await import('../reference/app/server/sim/spec.js');
const FL = await import('../reference/app/server/match/fields.js');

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

const LEAKED = [
  { enemyKey: 'enemy_1422_lrsldr', count: 2, sourcePlayerId: 'p0' },
  { enemyKey: 'enemy_1005_yokai', count: 1, sourcePlayerId: 'p1' },
];
const cases = [
  // 只在本回合的联防里
  { phase: 'PREP', target: 'p0', plans: [{ leakers: ['p0'] }], fields: [{ cc: true }] },
  { target: 'p0', plans: [], fields: [{ cc: true }] },
  { target: 'p0', plans: [{ leakers: ['p1'] }], fields: [{ cc: true }] },
  // 已结束的结果：存活（按来源）+ 没再入场的
  {
    target: 'p0', plans: [{ leakers: ['p0'], notReentered: { p0: 1 }, leaked: LEAKED }],
    fields: [{
      cc: true, done: true,
      result: {
        perPlayer: {
          p0: { leaked: [{ sourcePlayerId: 'p0' }, { sourcePlayerId: 'p1' }, { sourcePlayerId: 'p0', uniteRuntime: true }] },
          p1: { leaked: [] },
        },
      },
    }],
  },
  // 合成结果：只扣它自己报的漏怪
  {
    target: 'p0', plans: [{ leakers: ['p0'], leaked: LEAKED }],
    fields: [{ cc: true, done: true, result: { synthetic: true } }],
    lastResults: { p0: { leaked: [{}, { counted: false }, {}] } },
  },
  {
    target: 'p0', plans: [{ leakers: ['p0'] }],
    fields: [{ cc: true, done: true, result: { synthetic: true } }],
  },
  // 客户端跑的进度 left（夹到计费边界）
  {
    target: 'p0', plans: [{ leakers: ['p0'], leaked: LEAKED }],
    fields: [{ cc: true, done: false, progress: { left: { p0: 3 } } }],
    bounds: { p0: 2 },
  },
  {
    target: 'p0', plans: [{ leakers: ['p0'], leaked: LEAKED }],
    fields: [{ cc: true, done: false, progress: { left: { p0: 9 } } }],
  },
  {
    target: 'p0', plans: [{ leakers: ['p0'], leaked: LEAKED }],
    fields: [{ cc: true, done: false }],
  },
  {
    target: 'p0', plans: [{ leakers: ['p0'], leaked: LEAKED, notReentered: { p0: 2 } }],
    fields: [{ cc: true, done: false, progress: { left: { p0: 2.9 } } }],
    bounds: { p0: 5 },
  },
  // 服务端时间线：第 5 项是 left
  {
    target: 'p0', plans: [{ leakers: ['p0'], leaked: LEAKED }],
    fields: [{ cc: true, mode: 'server', timeline: [[0, 1, 10, 0, { p0: 4, p1: 1 }], [5, 2, 10, 1, { p0: 1 }]] }],
    bounds: { p0: 3 }, elapsed: 0,
  },
  {
    target: 'p0', plans: [{ leakers: ['p0'], leaked: LEAKED }],
    fields: [{ cc: true, mode: 'server', timeline: [[0, 1, 10, 0]] }],
  },
  // 服务端战斗：已结束读 result()
  {
    target: 'p0', plans: [{ leakers: ['p0'], leaked: LEAKED }],
    fields: [{ cc: false, battle: { finished: true, result: { perPlayer: { p0: { leaked: [{ sourcePlayerId: 'p0' }, { sourcePlayerId: 'p0' }] } } } } }],
  },
  // 服务端战斗：还在打，读 uniteLeft(battle)
  {
    target: 'p0', plans: [{ leakers: ['p0'], leaked: LEAKED }],
    fields: [{
      cc: false,
      battle: {
        finished: false,
        perPlayer: { p0: { leaked: [{ sourcePlayerId: 'p0' }] } },
        pending: [{ sourcePlayerId: 'p0' }],
        enemies: [{ alive: true, counted: true, sourcePlayerId: 'p0' }, { alive: false, counted: true, sourcePlayerId: 'p0' }],
      },
    }],
    bounds: { p0: 10 },
  },
  // 100 席变体：按下标找它那一块场地
  {
    target: 'p2', variant: true,
    plans: [
      { leakers: ['p0'], leaked: LEAKED },
      { leakers: ['p2'], leaked: [{ enemyKey: 'enemy_1422_lrsldr', count: 1, sourcePlayerId: 'p2' }] },
    ],
    fields: [
      { cc: true, done: true, result: { perPlayer: { p0: { leaked: [{ sourcePlayerId: 'p0' }] } } } },
      { cc: true, done: true, result: { perPlayer: { p2: { leaked: [{ sourcePlayerId: 'p2' }, { sourcePlayerId: 'p2' }] } } } },
    ],
  },
];

// `uniteLeft(battle)` 已经由 spec.js 的移植对拍锁过；这里把它算成固定值塞进探针。
const leftOf = (b) => {
  const battle = {
    finished: !!b.finished,
    result: () => b.result,
    _perPlayer: b.perPlayer || null,
    _pending: b.pending || [],
    enemies: b.enemies || [],
  };
  return SU.uniteLeft(battle);
};

const items = [];
const probes = { cases: [] };
cases.forEach((c, i) => {
  const psById = new Map();
  const mkPs = (id) => {
    if (!psById.has(id)) psById.set(id, { playerId: id, alive: true });
    return psById.get(id);
  };
  const plans = (c.plans || []).map((p) => ({
    leakers: (p.leakers || []).map(mkPs),
    leaked: p.leaked || [],
    notReentered: new Map(Object.entries(p.notReentered || {})),
  }));
  const fields = (c.fields || []).map((f, k) => ({
    fieldId: 'f' + k, kind: f.kind || 'unite', cc: !!f.cc, done: !!f.done,
    result: f.result === undefined ? null : f.result,
    mode: f.mode, timeline: f.timeline, progress: f.progress,
    battle: f.battle ? {
      finished: !!f.battle.finished,
      result() { return f.battle.result; },
      _perPlayer: f.battle.perPlayer || null,
      _pending: f.battle.pending || [],
      enemies: f.battle.enemies || [],
    } : null,
  }));
  const plan = plans.length ? plans[0] : null;
  const ps = mkPs(c.target);
  // 计费边界：夹具没给就用真实的 uniteBillBounds 算（两侧读同一份）
  const usedPlan = (c.variant ? plans.find((p) => p.leakers.includes(ps)) : plan) || null;
  const boundsMap = c.bounds
    ? new Map(Object.entries(c.bounds))
    : FL.uniteBillBounds(usedPlan ? usedPlan.leaked : [], null);
  const m = Object.assign(Object.create(U.MatchUnite.prototype), {
    phase: c.phase || 'UNITE',
    gd: null,
    unitePlan: c.variant ? null : plan,
    unitePlans: c.variant ? plans : null,
    fields,
    lastResults: new Map(Object.entries(c.lastResults || {})),
    _uniteBounds: usedPlan ? { plan: usedPlan, bounds: boundsMap } : null,
    _fieldElapsed() { return c.elapsed || 0; },
  });
  items.push({ name: 'uniteLeft.' + i, want: canon(m._uniteLeft(ps)) });

  const plain = JSON.parse(JSON.stringify({
    phase: c.phase || 'UNITE', target: c.target, variant: !!c.variant,
    plans: (c.plans || []).map((p) => ({
      leakers: p.leakers || [],
      leaked: (p.leaked || []).map((l) => ({ enemyKey: l.enemyKey, count: l.count, sourcePlayerId: l.sourcePlayerId })),
      notReentered: p.notReentered || {},
    })),
    fields: (c.fields || []).map((f) => ({
      kind: f.kind || 'unite', cc: !!f.cc, done: !!f.done,
      result: f.result === undefined ? null : f.result,
      mode: f.mode || null, timeline: f.timeline || null, progress: f.progress || null,
      battle: f.battle ? {
        finished: !!f.battle.finished, result: f.battle.result || null, perPlayer: f.battle.perPlayer || null,
        pending: f.battle.pending || [], enemies: f.battle.enemies || [], left: leftOf(f.battle),
      } : null,
    })),
    bounds: Object.fromEntries(boundsMap),
    lastResults: c.lastResults || null,
    elapsed: c.elapsed || 0,
  }));
  probes.cases.push(plain);
});

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchuniteleft: ' + items.length + ' items -> ' + OUT);
