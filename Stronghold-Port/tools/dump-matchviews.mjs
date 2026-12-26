// tools/dump-matchviews.mjs
//
// server/match/match/views.js 的纯前置（auditClock / finiteOrNull / cultivationInfo / statusOf / fieldOf）
// + server/match/fields.js 的 timelineAt 对拍。
// 注意：前三个是 views.js 的模块私有函数（未导出），dump 侧按源码逐字照抄同样三行；statusOf / fieldOf 走原类。
// 用法：node tools/dump-matchviews.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchviews.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const V = await import('../reference/app/server/match/match/views.js');
const F = await import('../reference/app/server/match/fields.js');
const { bondList, offBondCounts } = await import('../reference/app/server/match/bondsMeta.js');
const { commandBondOverrides } = await import('../reference/app/server/match/bandCommands.js');
// 0.4 publicView 把玩家视图内联了（publicPlayerView 已移除）：按 views.js 的同一段组合
const inlinePlayerView = (m, ps) => ({
  playerId: ps.playerId,
  seat: ps.seat,
  name: ps.name,
  isBot: ps.isBot,
  ...(Number.isInteger(ps.aiTakeoverRound) ? { aiTakeoverRound: ps.aiTakeoverRound } : {}),
  connected: ps.isBot || (ps.connected && !ps.left),
  alive: ps.alive,
  lp: Math.max(0, ps.lp),
  bandId: ps.bandId,
  shopLevel: ps.shop.level,
  boardCount: ps.deployCount,
  ready: m.phase === 'INFO_CHECK' ? ps.infoReady : m.phase === 'CUSTOM_CHECK' ? ps.diyBring != null : ps.ready,
  bonds: ps.alive ? bondList(m.gd, ps.bondsView(), { off: offBondCounts(ps.gd || m.gd, ps), effectOverrides: commandBondOverrides(ps) }) : [],
  fieldId: m.fieldOf(ps),
  status: m.statusOf(ps),
  autoplay: ps.autoplay,
  ...(Object.keys(ps.skins).length ? { skins: ps.skins } : {}),
  ...m._pendingLpView(ps),
  ...m._avatarView(ps),
});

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

// ---- views.js 的三个模块私有助手（逐字照抄）---------------------------------------------------------------------
function auditClock(at, startedAt) {
  const stamp = Number(at);
  const start = Number(startedAt);
  if (!Number.isFinite(stamp) || !Number.isFinite(start)) return 0;
  return Math.max(0, stamp - start);
}
const finiteOrNull = (v, cap = Infinity) => {
  if (v == null) return null;
  const n = Number(v);
  if (!Number.isFinite(n)) return null;
  return Math.max(0, Math.min(Number.isFinite(cap) ? cap : Infinity, Math.trunc(n)));
};
function cultivationInfo(lo) {
  const out = {};
  if (lo && Number.isInteger(lo.potential) && lo.potential < 6) out.potential = lo.potential;
  if (lo && Number.isInteger(lo.cultivate)) out.cultivate = lo.cultivate;
  return out;
}

const items = [];
const probes = { status: [], timeline: [], fieldProgress: [], lp: [], playerView: [] };

// ---- auditClock / finiteOrNull / cultivationInfo ----------------------------------------------------------------
const clocks = [
  [1000, 400], [400, 1000], [null, 500], [1000, null], ['700', 200], [{}, 5], [NaN, 10], [Infinity, 0],
];
clocks.forEach(([at, start], i) => {
  items.push({ name: 'clock.' + i, want: canon(auditClock(at, start)) });
  probes.clock = probes.clock || [];
  probes.clock.push({ at: Number.isNaN(at) ? 'NaN' : at, start: Number.isNaN(start) ? 'NaN' : start });
});

const finites = [
  [null, Infinity], [undefined, Infinity], [12.9, Infinity], [-3, Infinity], [5, 3], [5, 9], ['7', 8], ['x', 8], [NaN, 8], [1e9, 100],
];
finites.forEach(([v, cap], i) => {
  items.push({ name: 'finite.' + i, want: canon(finiteOrNull(v, cap)) });
  probes.finite = probes.finite || [];
  probes.finite.push({ v: v === undefined ? 'undef' : (Number.isNaN(v) ? 'NaN' : v), cap: cap === Infinity ? 'inf' : cap });
});

const los = [
  null, {}, { potential: 3, cultivate: 2 }, { potential: 6, cultivate: 0 }, { potential: 2.5, cultivate: 1.5 },
  { potential: 0 }, { cultivate: 4 },
];
los.forEach((lo, i) => {
  items.push({ name: 'cult.' + i, want: canon(cultivationInfo(lo)) });
  probes.cult = probes.cult || [];
  probes.cult.push({ lo });
});

// ---- statusOf / fieldOf ------------------------------------------------------------------------------------------
const mk = (state) => Object.assign(Object.create(V.MatchViews.prototype), {
  phase: state.phase,
  draft: state.draft === undefined ? null : state.draft,
  sp: state.sp === undefined ? null : state.sp,
  fields: (state.fields || []).map((f) => ({ fieldId: f.fieldId, players: f.players, live: !!f.live })),
  unitePlan: state.unitePlan === undefined ? null : state.unitePlan,
  draftTurn() { return state.draftTurn || null; },
  spTurn() { return state.spTurn || null; },
});

const statusCases = [
  { phase: 'INFO_CHECK', ps: { playerId: 'p0', infoReady: false } },
  { phase: 'INFO_CHECK', ps: { playerId: 'p0', infoReady: true } },
  { phase: 'BAND_DRAFT', draft: { picks: { p0: 'b1' } }, draftTurn: 'p1', ps: { playerId: 'p0' } },
  { phase: 'BAND_DRAFT', draft: { picks: {} }, draftTurn: 'p0', ps: { playerId: 'p0' } },
  { phase: 'BAND_DRAFT', draft: { picks: {} }, draftTurn: 'p1', ps: { playerId: 'p0' } },
  { phase: 'BAND_DRAFT', draft: null, ps: { playerId: 'p0' } },
  { phase: 'SP_DRAFT', sp: { picks: { p0: null } }, spTurn: 'p0', ps: { playerId: 'p0' } },
  { phase: 'SP_DRAFT', sp: { picks: { p0: 'c1' } }, spTurn: 'p1', ps: { playerId: 'p0' } },
  { phase: 'SP_DRAFT', sp: null, ps: { playerId: 'p0' } },
  { phase: 'PREP', ps: { playerId: 'p0', ready: true } },
  { phase: 'PREP', ps: { playerId: 'p0', ready: false } },
  { phase: 'COMBAT', fields: [{ fieldId: 'f1', players: ['p0'], live: true }], ps: { playerId: 'p0' } },
  { phase: 'COMBAT', fields: [{ fieldId: 'f1', players: ['p0'], live: false }], ps: { playerId: 'p0' } },
  { phase: 'COMBAT', fields: [{ fieldId: 'f1', players: ['p1'], live: true }], ps: { playerId: 'p0' } },
  { phase: 'FINAL_ASSAULT', fields: [{ fieldId: 'b1', players: ['p0'], live: true }], ps: { playerId: 'p0' } },
  { phase: 'HIDDEN_CORE', fields: [{ fieldId: 'h1', players: ['p0'], live: true }], ps: { playerId: 'p0' } },
  { phase: 'UNITE', unitePlan: { helpers: [] }, ps: { playerId: 'p0' } },
  { phase: 'ROUND_START', ps: { playerId: 'p0' } },
  { phase: 'SETTLE', ps: { playerId: 'p0' } },
  { phase: 'RESULT', ps: { playerId: 'p0' } },
  { phase: 'PREP', ps: { playerId: 'p0', left: true } },
  { phase: 'PREP', ps: { playerId: 'p0', alive: false } },
];
statusCases.forEach((c, i) => {
  const ps = {
    playerId: c.ps.playerId, left: !!c.ps.left, alive: c.ps.alive !== false,
    infoReady: !!c.ps.infoReady, ready: !!c.ps.ready,
  };
  const m = mk(c);
  const unite = c.phase === 'UNITE' && c.unitePlan ? { helpers: [ps] } : c.unitePlan;
  if (c.phase === 'UNITE') m.unitePlan = unite;
  items.push({ name: 'status.' + i, want: canon(m.statusOf(ps)) });
  items.push({ name: 'fieldof.' + i, want: canon(m.fieldOf(ps)) });
  probes.status.push({
    phase: c.phase, draft: c.draft === undefined ? null : c.draft, sp: c.sp === undefined ? null : c.sp,
    draftTurn: c.draftTurn || null, spTurn: c.spTurn || null,
    fields: c.fields || [], uniteHelper: c.phase === 'UNITE',
    ps,
  });
});

// ---- timelineAt -------------------------------------------------------------------------------------------------
const timelines = [
  { timeline: null, gt: 3 },
  { timeline: [], gt: 0 },
  { timeline: [[0, 1, 0, null], [2, 3, 4, 'x'], [5, 6, 7, null]], gt: -1 },
  { timeline: [[0, 1, 0, null], [2, 3, 4, 'x'], [5, 6, 7, null]], gt: 2 },
  { timeline: [[0, 1, 0, null], [2, 3, 4, 'x'], [5, 6, 7, null]], gt: 4.5 },
  { timeline: [[0, 1, 0, null], [2, 3, 4, 'x'], [5, 6, 7, null]], gt: 5 },
  { timeline: [[0, 1, 0, null], [2, 3, 4, 'x'], [5, 6, 7, null]], gt: 99 },
  { timeline: [[1, 2, 3, null]], gt: 0 },
];
timelines.forEach((c, i) => {
  items.push({ name: 'timeline.' + i, want: canon(F.timelineAt(c.timeline, c.gt)) });
  probes.timeline.push({ timeline: c.timeline, gt: c.gt });
});

// ---- _fieldProgress / publicFieldView ----------------------------------------------------------------------------
// `_fieldElapsed(f)` 由这一局的时钟决定；对拍只固定它的返回值（elapsed）。
const fieldCases = [
  // 没有战斗（也不带 cc）⇒ null
  { elapsed: 0, f: { fieldId: 'f1', kind: 'normal', players: ['p0', 'p1'], live: true } },
  // 服务端 / 机器人场地：计数器
  { elapsed: 3, f: { fieldId: 'f1', kind: 'normal', players: ['p0'], live: true, battle: { total: 10, killed: 3, resolved: 3 } } },
  // 场地已结束 + 分子超过分母 ⇒ 夹到分母
  { elapsed: 3, f: { fieldId: 'f1', kind: 'normal', players: ['p0'], live: false, battle: { total: 10, killed: 4, resolved: 12 } } },
  // 计数器缺 total ⇒ 分母 0，分子已知仍报（clamp 到 0）
  { elapsed: 0, f: { fieldId: 'f1', kind: 'normal', players: ['p0'], live: true, battle: { killed: 2 } } },
  // 客户端战斗 + 结果：有一名玩家没报 resolved ⇒ 用结果的 resolved
  {
    elapsed: 0, f: {
      fieldId: 'f1', kind: 'normal', players: ['p0', 'p1'], live: false, cc: true, done: true,
      result: { perPlayer: { p0: { killed: 2, total: 5, resolved: 2 }, p1: { killed: 1, total: 5 } }, resolved: 3 },
      progress: { killed: 9, total: 9 },
    },
  },
  // 结果没带场地 resolved，但每人都有 ⇒ min(total, 各自的和)
  {
    elapsed: 0, f: {
      fieldId: 'f1', kind: 'normal', players: ['p0', 'p1'], live: false, cc: true, done: true,
      result: { perPlayer: { p0: { killed: 2, total: 5, resolved: 3 }, p1: { killed: 1, total: 5, resolved: 1 } } },
    },
  },
  // 合成结果 ⇒ 读 f.progress
  {
    elapsed: 0, f: {
      fieldId: 'f1', kind: 'normal', players: ['p0'], live: false, cc: true, done: true,
      result: { perPlayer: { p0: { killed: 2, total: 5, resolved: 3 } }, synthetic: true },
      progress: { killed: 4, total: 8, resolved: 6 },
    },
  },
  // 结果缺 resolved 且有人没报 ⇒ null（不伪造 0）
  {
    elapsed: 0, f: {
      fieldId: 'f1', kind: 'normal', players: ['p0'], live: false, cc: true, done: true,
      result: { perPlayer: { p0: { killed: 2, total: 5, resolved: 'x' } } },
    },
  },
  // 服务端时间线：按 elapsed 取样
  {
    elapsed: 2.5, f: {
      fieldId: 'f1', kind: 'normal', players: ['p0'], live: true, cc: true, mode: 'server',
      timeline: [[0, 1, 10, 0], [2, 3, 10, 1], [5, 6, 10, 2]],
      progress: { killed: 9, total: 9, resolved: 9 },
    },
  },
  // mode server 但没有时间线 ⇒ 落回 progress
  { elapsed: 0, f: { fieldId: 'f1', kind: 'normal', players: ['p0'], live: true, cc: true, mode: 'server', progress: { killed: 9, total: 9, resolved: 9 } } },
  // 客户端跑的进度（小数分子 ⇒ 截断）
  { elapsed: 0, f: { fieldId: 'f1', kind: 'boss', players: ['p0'], live: true, cc: true, progress: { killed: 4, total: 9, resolved: 4.7 } } },
  // 已结束但没有结果 ⇒ 仍走 progress 分支（done: false）
  { elapsed: 0, f: { fieldId: 'f1', kind: 'normal', players: ['p0'], live: true, cc: true, done: true, progress: { killed: 4, total: 9, resolved: 5 } } },
];
fieldCases.forEach((c, i) => {
  const m = Object.assign(Object.create(V.MatchViews.prototype), { _fieldElapsed() { return c.elapsed; } });
  items.push({ name: 'progress.' + i, want: canon(m._fieldProgress(c.f)) });
  // 0.4 publicView 的字段视图是内联的（publicFieldView 已移除）；按同一顺序取字段
  items.push({ name: 'fieldview.' + i, want: canon((() => {
    const f = c.f;
    const v = { fieldId: f.fieldId, kind: f.kind, players: f.players.slice(), live: !!f.live };
    const pr = m._fieldProgress(f);
    if (pr) v.progress = pr;
    return v;
  })()) });
  probes.fieldProgress.push({ f: c.f, elapsed: c.elapsed });
});

// ---- _pendingLpView ----------------------------------------------------------------------------------------------
const lpCases = [
  // 只在本回合的战斗 / 联防里给键
  { phase: 'PREP', ps: { playerId: 'p0' }, cap: 2 },
  { phase: 'COMBAT', ps: { playerId: 'p0', alive: false }, cap: 2 },
  // 联防：未设上限的 uniteLeft + 封顶的 pendingLp
  { phase: 'UNITE', ps: { playerId: 'p0' }, cap: 2, uniteLeft: { p0: 3 } },
  { phase: 'UNITE', ps: { playerId: 'p0' }, cap: 2, uniteLeft: { p0: -1 } },
  { phase: 'UNITE', ps: { playerId: 'p0' }, cap: 2, uniteLeft: { p0: 0 } },
  { phase: 'UNITE', ps: { playerId: 'p0' }, cap: 2, uniteLeft: { p1: 4 } },
  // lastResults 优先于场地
  { phase: 'COMBAT', ps: { playerId: 'p0' }, cap: 2, lastResults: { p0: { leaked: [{ counted: false }, {}, { counted: true }] } } },
  { phase: 'COMBAT', ps: { playerId: 'p0' }, cap: 2, lastResults: { p0: { leaked: [] } } },
  // 客户端跑的战斗：已结束读 perPlayer 的漏怪，未结束读 progress.leaks
  { phase: 'COMBAT', ps: { playerId: 'p0' }, cap: 2, fields: [{ kind: 'normal', players: ['p0'], cc: true, done: true, result: { perPlayer: { p0: { leaked: [{}, {}, {}] } } } }] },
  { phase: 'COMBAT', ps: { playerId: 'p0' }, cap: 1, fields: [{ kind: 'normal', players: ['p0'], cc: true, done: true, result: { perPlayer: { p0: { leaked: [{}, {}, {}] } } } }] },
  { phase: 'COMBAT', ps: { playerId: 'p0' }, cap: 2, fields: [{ kind: 'normal', players: ['p0'], cc: true, done: true, result: { perPlayer: { p1: { leaked: [{}] } } } }] },
  { phase: 'COMBAT', ps: { playerId: 'p0' }, cap: 2, fields: [{ kind: 'normal', players: ['p0'], cc: true, done: false, progress: { leaks: 2.7 } }] },
  { phase: 'COMBAT', ps: { playerId: 'p0' }, cap: 2, fields: [{ kind: 'normal', players: ['p0'], cc: true, done: false }] },
  // 服务端战斗：battleProgress 抛错 ⇒ 0
  { phase: 'COMBAT', ps: { playerId: 'p0' }, cap: 2, fields: [{ kind: 'normal', players: ['p0'], battle: {} }] },
  // 非普通带 / 不是自己那一块 ⇒ 0
  { phase: 'COMBAT', ps: { playerId: 'p0' }, cap: 2, fields: [{ kind: 'boss', players: ['p0'], cc: true, done: false, progress: { leaks: 5 } }] },
  { phase: 'UNITE', ps: { playerId: 'p0' }, cap: 2 },
];
lpCases.forEach((c, i) => {
  const m = Object.assign(Object.create(V.MatchViews.prototype), {
    phase: c.phase,
    gd: { lpCapPerRound: c.cap },
    lastResults: new Map(Object.entries(c.lastResults || {})),
    fields: (c.fields || []).map((f) => ({ ...f })),
    _uniteLeft(ps) {
      const u = c.uniteLeft || {};
      return Object.prototype.hasOwnProperty.call(u, ps.playerId) ? u[ps.playerId] : null;
    },
  });
  const ps = { playerId: c.ps.playerId, alive: c.ps.alive !== false };
  items.push({ name: 'lp.' + i, want: canon(m._pendingLpView(ps)) });
  probes.lp.push({
    phase: c.phase, ps, cap: c.cap,
    uniteLeft: c.uniteLeft || null, lastResults: c.lastResults || null,
    fields: (c.fields || []).map((f) => ({ ...f, battle: !!f.battle })),
  });
});

// ---- publicPlayerView --------------------------------------------------------------------------------------------
const pvStubGd = (cap) => ({
  bondIds: ['bond_a', 'bond_b'], bond: (id) => ({ id }), modeInactiveBonds: new Set(), lpCapPerRound: cap,
  winStreakThresholds: [], bossDamageThresholds: [],
});
const mkPvPs = (s) => ({
  playerId: s.playerId, seat: s.seat || 0, name: s.name === undefined ? s.playerId : s.name,
  isBot: !!s.isBot, connected: s.connected !== false, left: !!s.left,
  alive: s.alive !== false, lp: s.lp === undefined ? 10 : s.lp,
  bandId: s.bandId === undefined ? null : s.bandId,
  autoplay: !!s.autoplay, ready: !!s.ready, infoReady: !!s.infoReady,
  shop: { level: s.shopLevel === undefined ? 1 : s.shopLevel },
  get deployCount() { return s.boardCount || 0; },
  bondsView() { return s.bonds || {}; },
  board: new Map(), hand: [], removedBonds: null, gd: null, skins: {}, stats: {},
});
const pvCases = [
  { phase: 'PREP', ps: { playerId: 'p0' } },
  {
    phase: 'PREP',
    ps: { playerId: 'p0', seat: 2, name: 'Ann', bandId: 'band_x', lp: -3, shopLevel: 4, boardCount: 5, autoplay: true, ready: true },
  },
  { phase: 'INFO_CHECK', ps: { playerId: 'p0', infoReady: true } },
  { phase: 'INFO_CHECK', ps: { playerId: 'p0' } },
  { phase: 'PREP', ps: { playerId: 'p0', isBot: true, connected: false } },
  { phase: 'PREP', ps: { playerId: 'p0', left: true } },
  { phase: 'PREP', ps: { playerId: 'p0', alive: false } },
  {
    phase: 'COMBAT',
    fields: [{ fieldId: 'f1', kind: 'normal', players: ['p0'], live: true, cc: true, done: false, progress: { leaks: 1 } }],
    ps: { playerId: 'p0', bonds: { bond_a: { count: 2, active: true, tier: 1, layers: 1 } } },
    cap: 2,
  },
  {
    phase: 'UNITE', ps: { playerId: 'p0' },
    uniteLeft: { p0: 5 }, cap: 2,
  },
  {
    phase: 'COMBAT',
    fields: [{ fieldId: 'f1', kind: 'normal', players: ['p0'], live: false }],
    ps: { playerId: 'p0' },
    lastResults: { p0: { leaked: [{}, { counted: false }] } }, cap: 2,
  },
];
pvCases.forEach((c, i) => {
  const m = Object.assign(Object.create(V.MatchViews.prototype), {
    phase: c.phase,
    gd: pvStubGd(c.cap === undefined ? 2 : c.cap),
    fields: (c.fields || []).map((f) => ({ ...f })),
    lastResults: new Map(Object.entries(c.lastResults || {})),
    _uniteLeft(ps) {
      const u = c.uniteLeft || {};
      return Object.prototype.hasOwnProperty.call(u, ps.playerId) ? u[ps.playerId] : null;
    },
  });
  const ps = mkPvPs(c.ps);
  items.push({ name: 'playerView.' + i, want: canon(inlinePlayerView(m, ps)) });
  probes.playerView.push({
    phase: c.phase, ps: c.ps, cap: c.cap === undefined ? 2 : c.cap,
    uniteLeft: c.uniteLeft || null, lastResults: c.lastResults || null,
    fields: c.fields || [],
  });
});

writeFileSync(OUT, JSON.stringify({ items, probes }, null, 1));
console.log('matchviews: ' + items.length + ' items -> ' + OUT);
