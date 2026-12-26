// tools/dump-ui-stats.mjs
//
// public/js/ui/stats.js 的记录侧对拍：内容集、去重 id、单行 / 整条记录的归一化、版本迁移、压缩、
// 存储预算、最高盟约记录，以及聚合要用的取行 / 计入判定 / 房间形态。
// 用法：node tools/dump-ui-stats.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import * as S from '../reference/app/public/js/ui/stats.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/uistats.dump.json');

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

const VS = '0123456789abcdef'.repeat(4);   // 64 位
const VS2 = 'f'.repeat(64);

// ---- contentOf / isModdedRecord ----
const CONTENTS = [
  null, {}, { cs: VS }, { cs: VS, vanilla: true }, { cs: 'x'.repeat(64) }, { cs: VS, plugins: [] },
  { cs: VS, plugins: ['a@1', { id: 'b', version: '2' }, { id: 'c' }, { version: '3' }, 5, null] },
  { cs: VS, plugins: ['x'.repeat(81), 'y'.repeat(80)] },
  { cs: VS, plugins: Array.from({ length: 40 }, (_, i) => `p${i}@1`) },
];
const MODDED = [null, {}, { content: null }, { content: {} }, { content: { cs: VS } }, 'x'];

// ---- recordId ----
const ID_CASES = [
  [{ seed: 1, durationMs: 1000, modeId: 'm', roundsPassed: 3, victory: true }, 'p1'],
  [{ seed: 1, durationMs: 1000, modeId: 'm', roundsPassed: 3, victory: false, test: true }, 'p1'],
  [{}, null],
  [{ seed: 0, durationMs: 0, modeId: '', roundsPassed: 0, victory: 1 }, ''],
  [{ seed: 's', durationMs: '10', modeId: null, roundsPassed: 2.5 }, undefined],
  [null, 'p2'],
];

// ---- normalizeRecord ----
const ROW_FULL = {
  playerId: 'p1', seat: 1, name: '甲'.repeat(30), isBot: true, left: true, alive: false, victory: true,
  roundsPassed: 4, creditedKills: 7, eliminatedRound: 3, lp: 12.5, bandId: 'band_x', title: { id: 't1', text: 'x' },
  trophies: 2, reward: 3,
  lineup: [
    { id: 'op1', golden: true, tier: 2.6, items: ['i1', 'i2', 'i3', 'i4', 'i5'], kind: 'token', standInFor: 'op9' },
    { id: 'op2', tier: 'x', diy: { charId: 'c9', skillIndex: 2, uniEquipId: 'u1' } },
    { id: '', tier: 1 },
    null, 'x',
  ],
  bonds: [{ bondId: 'b1', layers: 3, active: true }, { id: 'b2', layers: 1.4 }, { bondId: '' }, null],
  usedBondIds: ['b1', 'b1', '', 'b3'],
  stats: { gold: 10, kills: 2, bad: 'x', longKey: 1, tooLongKeyxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx: 2 },
};
const RAW_FULL = {
  id: 'r1.abc', t: 1700000000000, end: 'settled', victory: true, roundsPassed: 5, lastRound: 6.5,
  hiddenReached: true, hiddenCleared: false, reason: 'x'.repeat(40), modeId: 'mode_multi_1',
  difficulty: 'NORMAL'.repeat(6), stageId: 's1', bossId: 'b1', hiddenBossId: 'h1',
  seed: 42, durationMs: 123456, teamLp: 3, roomMode: 'coop', selfId: 'p1', vs: VS, content: { cs: VS },
  players: [ROW_FULL],
};
const RAW_CASES = [
  null, {}, { players: [] }, { players: [null] }, RAW_FULL,
  { ...RAW_FULL, id: undefined, players: [ROW_FULL] },
  { ...RAW_FULL, end: 'quit', roundsPassed: null, roomMode: 'x', vs: 'bad', players: [{ playerId: 'p1' }] },
  { ...RAW_FULL, test: true, testActions: 12, compact: true, players: [{ playerId: 'p1' }] },
  { ...RAW_FULL, test: true, testActions: 1e7, players: [{ playerId: 'p1' }] },
  { ...RAW_FULL, players: Array.from({ length: 8 }, (_, i) => ({ playerId: 'p' + i })) },
  { ...RAW_FULL, players: [{ playerId: 'p1', lineup: Array.from({ length: 15 }, (_, i) => ({ id: 'o' + i })) }] },
];

// ---- migrateStats ----
const MIG_INPUTS = [
  null, {}, { records: [] }, { v: 3, records: [{ id: 'x' }] }, { v: '3', records: [] },
  { v: 1, records: [{ id: 'a', t: 5, players: [{ playerId: 'p1' }] }] },
  { v: 0, records: [
    { id: 'a', t: 5, players: [{ playerId: 'p1' }] },
    { id: 'a', t: 5, players: [{ playerId: 'p1' }] },
    { id: 'b', t: 9, players: [{ playerId: 'p2' }] },
    null, { id: 'c', t: 1 },
    { id: 'd', t: 7, test: true, players: [{ playerId: 'p3' }] },
  ] },
];

// ---- compactRecord / fitToBudget / highestBondRecord ----
const compactCases = RAW_CASES.map((raw) => S.normalizeRecord(raw)).filter(Boolean).map((rec) => S.compactRecord(rec));

const STATS_GEN = (n) => Array.from({ length: n }, (_, i) => S.normalizeRecord({
  id: 'g' + i, t: 100 + i, end: 'settled', victory: i % 2 === 0, roundsPassed: i % 5, selfId: 'p1',
  roomMode: i % 2 ? 'coop' : 'solo', durationMs: 1000 + i,
  players: [
    { playerId: 'p1', seat: 0, name: '甲', roundsPassed: i % 5, victory: i % 2 === 0,
      stats: { gold: i, kills: i % 3 }, bonds: [{ bondId: 'b' + (i % 3), layers: i % 7, active: true }] },
    { playerId: 'p2', seat: 1, name: '乙', roundsPassed: 3, victory: true, bonds: [{ bondId: 'bz', layers: 99, active: true }] },
  ],
}));
const GEN = STATS_GEN(35);
const BOND_CASES = [
  [],
  [GEN[1]],
  [GEN[2], GEN[3]],
  [S.normalizeRecord({ id: 'q', end: 'quit', t: 1, players: [{ playerId: 'p1' }] }), GEN[4]],
  [S.normalizeRecord({ id: 'c', compact: true, t: 1, players: [{ playerId: 'p1' }] }), GEN[5]],
];

const makeRec = (id, t, players, extra = {}) => ({ id, t, end: 'settled', roundsPassed: 1, selfId: 'p1', players, ...extra });

// ---- selfRowOf / roundsOf / countsTowardStats ----
const ROW_CASES = [
  null, {}, { players: [{ playerId: 'p1' }] },
  { selfId: 'p2', players: [{ playerId: 'p1' }, { playerId: 'p2' }] },
  { players: [{ playerId: 'b', isBot: true }, { playerId: 'p' }, { playerId: 'q', isBot: false }] },
  { players: [{ isBot: true }, { playerId: 'p' }] },
];
const ROUND_CASES = [
  null, {}, { roundsPassed: 4 }, { roundsPassed: 4, players: [{ playerId: 'p1', roundsPassed: 7 }] },
  { selfId: 'p1', roundsPassed: 'x', players: [{ playerId: 'p1', roundsPassed: 'x' }] },
];

// ---- roomModeOf ----
const MODE_CASES = [
  ['mode_multi_1', null], ['mode_single_2', undefined], ['m', 'coop'], ['m', 'solo'],
  ['m', 'x'], [null, null], ['x_multi_y', 'solo'], [5, null],
];

const COUNT_CASES = [
  null, { end: 'settled' }, { end: 'quit' }, { test: true, end: 'settled' },
  { end: 'quit', selfId: 'p1', players: [{ playerId: 'p1', roundsPassed: 1 }] },
  { end: 'quit', selfId: 'p1', players: [{ playerId: 'p1', roundsPassed: 0, alive: false }] },
  { end: 'quit', selfId: 'p1', players: [{ playerId: 'p1', roundsPassed: 0 }] },
  { end: 'quit', selfId: 'p1', players: [] },
];

// ==== 存储 / 记录流程 / 聚合 ============================================================

const nrec = (raw) => S.normalizeRecord(raw);
const FULL = 'sp.pref.stats';
const DAMAGED = 'sp.pref.stats.damaged';

const lsOf = (spec) => {
  if (!spec) return null;
  const map = new Map(Object.entries(spec.data ?? {}));
  let left = spec.throwTimes ?? 0;
  return {
    map,
    getItem: (k) => { if (spec.throwGet) throw new Error('get'); return map.has(k) ? map.get(k) : null; },
    setItem: (k, v) => {
      if (spec.throwSet) throw new Error('set');
      if (left > 0) { left--; throw new Error('set'); }
      map.set(k, v);
    },
    removeItem: (k) => { map.delete(k); },
  };
};
const withLS = (spec, fn) => {
  const prev = globalThis.localStorage;
  const ls = lsOf(spec);
  if (ls) globalThis.localStorage = ls; else delete globalThis.localStorage;
  try {
    const out = fn(ls);
    return { out, stored: ls ? Object.fromEntries(ls.map.entries()) : null };
  } finally {
    if (prev === undefined) delete globalThis.localStorage; else globalThis.localStorage = prev;
  }
};

const A_REC = { id: 'a', t: 3, players: [{ playerId: 'p1' }] };
const B_REC = { id: 'b', t: 9, players: [{ playerId: 'p1' }] };
const LS_SPECS = [
  null,
  { data: {} },
  { data: { [FULL]: JSON.stringify({ v: 2, records: [nrec(A_REC)] }) } },
  { data: { [FULL]: 'bad' } },
  { data: { [FULL]: JSON.stringify({ v: 3, records: [] }) } },
  { data: { [FULL]: JSON.stringify({ v: 1, records: [A_REC] }) } },
  { data: { [FULL]: JSON.stringify({ v: 2, records: [nrec(A_REC), nrec(A_REC), nrec(B_REC), null] }) } },
  { data: { [FULL]: 'bad' }, throwSet: true },
  { data: { [FULL]: JSON.stringify({ v: 2, records: [] }) }, throwGet: true },
];
const LOAD = LS_SPECS.map((spec) => {
  const r = withLS(spec, () => S.loadStats());
  return { res: r.out, stored: r.stored };
});

const saveGen = (n) => Array.from({ length: n }, (_, i) => nrec({
  id: 's' + i, t: i, players: [{ playerId: 'p1', roundsPassed: i }],
}));
const SAVE_SPECS = [
  { gen: 3, newer: false, storage: { data: {} } },
  { gen: 3, newer: true, storage: { data: {} } },
  { gen: 2, newer: false, storage: null },
  { gen: 10, newer: false, storage: { data: {}, throwTimes: 1 } },
  { gen: 12, newer: false, storage: { data: {}, throwSet: true } },
];
const SAVE = SAVE_SPECS.map((c) => {
  const stats = { v: 2, records: saveGen(c.gen) };
  if (c.newer) stats.newer = true;
  const r = withLS(c.storage, () => S.saveStats(stats));
  return { ok: r.out, stored: r.stored };
});

const BUILD_RES = {
  seed: 7, durationMs: 9000, modeId: 'mode_multi_1', roundsPassed: 4, victory: true, lastRound: 5,
  hiddenReached: true, hiddenCleared: false, reason: 'complete', difficulty: 'HARD', stageId: 'st', bossId: 'boss',
  hiddenBossId: 'hb', teamLp: 2,
  players: [
    { playerId: 'p2', seat: 1, name: '乙', isBot: true, victory: true, roundsPassed: 4 },
    { playerId: 'p1', seat: 0, name: '甲', victory: true, roundsPassed: 4, lineup: [{ id: 'op1', tier: 2 }], stats: { gold: 5 } },
  ],
};
const BUILD_CASES = [
  { res: BUILD_RES, ctx: { myId: 'p1', roomMode: 'coop', vs: VS, content: { cs: VS }, now: 1700000000000 } },
  { res: BUILD_RES, ctx: { myId: 'p1', now: 5 } },
  { res: BUILD_RES, ctx: { myId: 'nope', now: 5 } },
  { res: { ...BUILD_RES, test: true }, ctx: { myId: 'p1', now: 5 } },
  { res: { ...BUILD_RES, players: [] }, ctx: { myId: 'p1', now: 5 } },
  { res: null, ctx: { myId: 'p1' } },
];

const PUB = (extra) => ({ phase: 'PREP', round: 3, players: [{ playerId: 'p1' }, { playerId: 'p2' }], ...extra });
const OBSERVE_CASES = [
  { live: { active: false, test: false, startedAt: 0, sawStart: false, aliveRound: null },
    state: { match: { public: PUB() }, me: { playerId: 'p1' } }, now: 1000 },
  { live: { active: false, test: false, startedAt: 0, sawStart: false, aliveRound: null },
    state: { match: { public: PUB({ test: true, round: 6 }) }, me: { playerId: 'p1' } }, now: 1000 },
  { live: { active: true, test: false, startedAt: 500, sawStart: true, aliveRound: 2 },
    state: { match: { public: PUB({ round: 4 }) }, me: { playerId: 'p1' } }, now: 2000 },
  { live: { active: true, test: true, startedAt: 500, sawStart: true, aliveRound: 2 },
    state: { match: { public: PUB({ round: 2, players: [{ playerId: 'p1', alive: false }] }) } }, now: 2000 },
  { live: { active: true, test: true, startedAt: 500, sawStart: true, aliveRound: 2 },
    state: { match: { public: { phase: 'RESULT' } } }, now: 2000 },
  { live: { active: true, test: true, startedAt: 500, sawStart: true, aliveRound: 2 },
    state: { match: { public: { phase: 'LOBBY' } }, room: { test: false } }, now: 2000 },
  { live: { active: true, test: false, startedAt: 500, sawStart: true, aliveRound: 1 },
    state: { match: { public: PUB(), result: { x: 1 } } }, now: 2000 },
  { live: { active: false, test: false, startedAt: 0, sawStart: false, aliveRound: null },
    state: { room: { test: true } }, now: 2000 },
  { live: { active: false, test: false, startedAt: 0, sawStart: false, aliveRound: null },
    state: { match: { public: PUB({ round: 'x' }) }, me: { playerId: 'p2' } }, now: 2000 },
];

const QUIT_STATE = {
  me: { playerId: 'p1' },
  room: { code: 'r1', mode: 'coop', content: { cs: VS }, test: false },
  match: { public: PUB({ modeId: 'mode_multi_9', phase: 'PREP', round: 3, lastRound: 2, teamLp: 4,
    stageId: 'st', bossId: 'b', hiddenBossId: 'hb', players: [
      { playerId: 'p1', seat: 0, name: '甲', alive: true, lp: 8, bandId: 'band_a' },
      { playerId: 'p2', seat: 1, name: '乙' },
    ] }) },
};
const QUIT_CASES = [
  { state: QUIT_STATE, live: { active: true, test: false, startedAt: 1000, sawStart: true, aliveRound: 2 }, now: 9000 },
  { state: QUIT_STATE, live: { active: true, test: false, startedAt: 1000, sawStart: false, aliveRound: 2 }, now: 9000 },
  { state: { ...QUIT_STATE, match: { public: PUB({ phase: 'SETTLE', round: 4, players: [{ playerId: 'p1', alive: false }] }) } },
    live: { active: true, test: false, startedAt: 1000, sawStart: true, aliveRound: 3 }, now: 9000 },
  { state: { ...QUIT_STATE, match: { public: PUB({ phase: 'HIDDEN_CORE', round: 5, players: [{ playerId: 'p1' }] }) } },
    live: { active: true, test: false, startedAt: 1000, sawStart: true, aliveRound: null }, now: 9000 },
  { state: { ...QUIT_STATE, match: { public: PUB({ test: true }) } }, live: { active: true, test: false, startedAt: 1, sawStart: true, aliveRound: 1 }, now: 2 },
  { state: QUIT_STATE, live: { active: false, test: false, startedAt: 0, sawStart: false, aliveRound: null }, now: 1 },
  { state: { me: { playerId: 'p2' }, match: { public: PUB({ players: [{ playerId: 'p1' }] }) } },
    live: { active: true, test: false, startedAt: 1, sawStart: true, aliveRound: 1 }, now: 2 },
];

const RESULT_INPUTS = [
  nrec(RAW_FULL),
  nrec({ ...RAW_FULL, end: 'quit', players: [{ playerId: 'p1' }] }),
  nrec({ ...RAW_FULL, compact: true, players: [{ playerId: 'p1' }] }),
  null,
  nrec({ ...RAW_FULL, test: true, testActions: 3, lastRound: null, players: [{ playerId: 'p1' }] }),
];

const APPEND_CASES = [
  { stats: { v: 2, records: [nrec(A_REC)] }, record: nrec({ id: 'n', t: 10, players: [{ playerId: 'p1' }] }) },
  { stats: { v: 2, records: [nrec(A_REC)] }, record: nrec(A_REC) },
  { stats: { v: 2, records: [] }, record: { id: '', t: 1, players: [{ playerId: 'p1' }] } },
  { stats: { v: 2, records: [] }, record: { test: true, id: 'x', players: [{ playerId: 'p1' }] } },
  { stats: { v: 2, records: [] }, record: null },
];

const MERGE_CASES = [
  { a: { records: [nrec(A_REC)] }, b: { records: [nrec(B_REC)] } },
  { a: { records: [nrec(A_REC)] }, b: { records: [nrec({ ...A_REC, t: 99 })] } },
  { a: null, b: { records: [nrec(A_REC), { test: true, id: 't', players: [{ playerId: 'p1' }] }] } },
  { a: { records: [] }, b: null },
];

const IMPORT_CASES = [
  { raw: { kind: 'local-stats', v: 2, records: [nrec(B_REC)] }, current: { records: [nrec(A_REC)] } },
  { raw: { kind: 'other', records: [] }, current: { records: [] } },
  { raw: { v: 3, records: [] }, current: { records: [] } },
  { raw: { v: 2, records: [nrec(A_REC), nrec(A_REC), null] }, current: { records: [nrec(A_REC)] } },
  { raw: null, current: null },
  { raw: { v: 1, records: [{ id: 'z', t: 4, players: [{ playerId: 'p1', name: ' 甲  ' }] }] }, current: { records: [] } },
];

const EXPORT_CASE = { records: saveGen(3), iso: '2026-01-02T03:04:05.000Z' };
// exportStats 内部取 `new Date().toISOString()`：临时把 Date 钉在固定时刻，导出才可对拍
const RealDate = globalThis.Date;
globalThis.Date = class extends RealDate {
  constructor(...args) { if (args.length) super(...args); else super(EXPORT_CASE.iso); }
};
const exportOut = S.exportStats(EXPORT_CASE);
globalThis.Date = RealDate;

const BANDS = {
  b1: { bandId: 'b1', victorCount: 2, sortId: 2 },
  b2: { bandId: 'b2', victorCount: 1, sortId: 1 },
  b3: { bandId: 'b3', victorCount: 3, sortId: 1 },
  b4: { bandId: 'b4', victorCount: 0, sortId: 0 },
  b5: { bandId: 'b5', victorCount: 'x', sortId: 0 },
};
const BADGE_RECORDS = [
  { id: '1', t: 1, end: 'settled', victory: true, difficulty: 'NORMAL', modeId: 'm', selfId: 'p1', players: [{ playerId: 'p1', bandId: 'b1', victory: true }] },
  { id: '2', t: 2, end: 'settled', victory: true, difficulty: 'NORMAL', modeId: 'm', selfId: 'p1', players: [{ playerId: 'p1', bandId: 'b1', victory: true }] },
  { id: '3', t: 3, end: 'settled', victory: true, difficulty: 'NORMAL', modeId: 'm', selfId: 'p1', players: [{ playerId: 'p1', bandId: 'b2', victory: true }] },
  { id: '4', t: 4, end: 'settled', victory: true, difficulty: 'TRAINING', modeId: 'm', selfId: 'p1', players: [{ playerId: 'p1', bandId: 'b2', victory: true }] },
  { id: '5', t: 5, end: 'quit', victory: true, selfId: 'p1', players: [{ playerId: 'p1', bandId: 'b2', victory: true }] },
  { id: '6', t: 6, test: true, end: 'settled', victory: true, selfId: 'p1', players: [{ playerId: 'p1', bandId: 'b3', victory: true }] },
  { id: '7', t: 7, end: 'settled', victory: false, difficulty: 'NORMAL', modeId: 'm', selfId: 'p1', players: [{ playerId: 'p1', bandId: 'b3', victory: true }] },
].map(nrec);

const AGG_RECORDS = [
  nrec({ id: 'a1', t: 1, end: 'settled', victory: true, roundsPassed: 5, difficulty: 'HARD', modeId: 'm',
    roomMode: 'coop', durationMs: 1000, hiddenReached: true, hiddenCleared: true, selfId: 'p1', content: { cs: VS },
    players: [{ playerId: 'p1', seat: 0, victory: true, roundsPassed: 5, bandId: 'b1', title: { id: 't1' },
      trophies: 3, stats: { gold: 10, kills: 2, leaks: 1 }, bonds: [{ bondId: 'bo1', layers: 2, active: true }],
      usedBondIds: ['bo1', 'bo2'] }] }),
  nrec({ id: 'a2', t: 2, end: 'settled', victory: false, roundsPassed: 3, difficulty: 'NORMAL', modeId: 'm',
    roomMode: 'solo', durationMs: 2000, hiddenReached: true, hiddenCleared: false, selfId: 'p1',
    players: [{ playerId: 'p1', seat: 0, victory: false, roundsPassed: 3, bandId: 'b1', title: { id: 't2' },
      trophies: 5, creditedKills: 4, stats: { gold: 7, merges: 2 } }] }),
  nrec({ id: 'a3', t: 3, end: 'quit', victory: false, roundsPassed: 1, difficulty: 'NORMAL', modeId: 'm',
    roomMode: 'coop', selfId: 'p1',
    players: [{ playerId: 'p1', seat: 0, alive: false, roundsPassed: 1, bandId: 'b2', trophies: 9,
      stats: { gold: 99 }, bonds: [{ bondId: 'bo1', layers: 1, active: true }] }] }),
  nrec({ id: 'a4', t: 4, end: 'settled', victory: true, roundsPassed: 2, difficulty: 'HARD', modeId: 'm',
    roomMode: 'coop', durationMs: 500, selfId: 'p1', content: { cs: VS },
    players: [{ playerId: 'p1', seat: 0, victory: true, roundsPassed: 2, stats: { dmgDealt: 100, gold: 1, kills: 0 } }] }),
  nrec({ id: 'a5', t: 5, end: 'settled', victory: true, difficulty: 'TRAINING', modeId: 'mode_training_1',
    roomMode: 'solo', selfId: 'p1', players: [{ playerId: 'p1', seat: 0, victory: true, roundsPassed: 1 }] }),
  { id: 't1', t: 6, test: true, end: 'settled', victory: true, players: [{ playerId: 'p1' }] },
];

const TROPHY_CASES = [
  [0, [{ count: 0, id: 'a' }, { count: 0, id: 'b' }]],
  [5, [{ count: 0, id: 'a' }, { count: 10, id: 'b' }, { count: 5, id: 'c' }]],
  [5, [{ count: 5, id: 'a' }, { count: 5, id: 'b' }]],
  [3, [{ count: -1, id: 'a' }, { count: 4, id: 'b' }]],
  [null, null],
  [10, []],
];

const CHESS = [
  { chessId: 'c3', charId: 'a', tier: 2, bonds: ['bo1'], shopSortId: 5 },
  { chessId: 'c1', charId: 'a', tier: 1, bonds: ['bo1'], shopSortId: 9 },
  { chessId: 'c2', charId: 'b', tier: 1, bonds: ['bo1'], shopSortId: 3 },
  { chessId: 'c4', charId: 'b', tier: 1, bonds: ['bo1'], shopSortId: 3 },
  { chessId: 'c5', charId: 'c', tier: 0, bonds: ['bo2'] },
  { chessId: 'c6', charId: 'd', tier: 0, bonds: ['bo1'], isGolden: true },
  { chessId: 'c7', charId: 'e', tier: 0, bonds: ['bo1'], visible: false },
  { chessId: 'c8', charId: 'f', tier: 0, bonds: ['bo1'], isHidden: true },
  { chessId: 'c9', charId: 'g', tier: 0, bonds: ['bo1'], isDiy: true },
];
const BOND_MEMBER_CASES = [[CHESS, 'bo1'], [CHESS, 'bo2'], [CHESS, ''], [null, 'bo1']];

const INSTALL_STATES = [
  { match: { public: PUB({ round: 2 }) }, me: { playerId: 'p1' } },
  { match: { public: PUB({ round: 5, test: true }) }, me: { playerId: 'p1' } },
  { match: { public: { phase: 'RESULT' } } },
  { match: { public: PUB({ round: 6 }) }, me: { playerId: 'p1' } },
];
Object.assign(S.liveMatch, { active: false, test: false, startedAt: 0, sawStart: false, aliveRound: null });
const fakeStore = {
  state: INSTALL_STATES[0], subs: [],
  get() { return this.state; },
  subscribe(fn) { this.subs.push(fn); return () => { this.subs = this.subs.filter((x) => x !== fn); }; },
};
const snap = () => ({
  active: S.liveMatch.active, test: S.liveMatch.test, sawStart: S.liveMatch.sawStart,
  hasStart: S.liveMatch.startedAt > 0, aliveRound: S.liveMatch.aliveRound,
});
const installSteps = [];
const unsub = S.installStatsRecorder(fakeStore);
installSteps.push(snap());
const feed = (st) => { fakeStore.state = st; fakeStore.subs.slice().forEach((fn) => fn(st)); installSteps.push(snap()); };
feed(INSTALL_STATES[1]);
feed(INSTALL_STATES[2]);
unsub();
feed(INSTALL_STATES[3]);

const outs = {
  content: CONTENTS.map((c) => S.contentOf(c)),
  modded: MODDED.map((r) => S.isModdedRecord(r)),
  ids: ID_CASES.map(([res, myId]) => S.recordId(res, myId)),
  norm: RAW_CASES.map((r) => S.normalizeRecord(r)),
  mig: MIG_INPUTS.map((m) => {
    const r = S.migrateStats(m);
    return { stats: r.stats, changed: r.changed, newer: r.newer, dropped: r.dropped };
  }),
  compact: compactCases,
  fit: [S.fitToBudget(GEN), S.fitToBudget(GEN, 2000), S.fitToBudget([])],
  peak: BOND_CASES.map((rs) => {
    const p = S.highestBondRecord(rs);
    return p ? { id: p.record.id, layers: p.bond.layers } : null;
  }),
  self: ROW_CASES.map((r) => S.selfRowOf(r)),
  rounds: ROUND_CASES.map((r) => S.roundsOf(r)),
  counts: COUNT_CASES.map((r) => S.countsTowardStats(r)),
  load: LOAD,
  save: SAVE,
  build: BUILD_CASES.map(({ res, ctx }) => S.buildRecord(res, ctx)),
  observe: OBSERVE_CASES.map(({ live, state, now }) => S.observeMatch({ ...live }, state, now)),
  install: installSteps,
  cleared: [['PREP', 3], ['SETTLE', 3], ['SETTLE', '2'], [null, 5], ['X', 0]].map(([p, r]) => S.clearedRounds(p, r)),
  quit: QUIT_CASES.map(({ state, live, now }) => S.buildQuitRecord(state, { live: { ...live }, now })),
  result: RESULT_INPUTS.map((r) => S.recordToResult(r)),
  appendRes: APPEND_CASES.map(({ stats, record }) => S.appendRecord(stats, record)),
  merge: MERGE_CASES.map(({ a, b }) => S.mergeStats(a, b)),
  importRes: IMPORT_CASES.map(({ raw, current }) => {
    try { return S.importStats(raw, current); } catch (e) { return { error: e.code }; }
  }),
  exportRes: exportOut,
  badges: S.strategyBadgeIds(BADGE_RECORDS, BANDS),
  agg: [S.aggregateStats(AGG_RECORDS), S.aggregateStats(AGG_RECORDS, { modded: true })],
  trophy: TROPHY_CASES.map(([t, m]) => S.trophyMedalOf(t, m)),
  bondMember: BOND_MEMBER_CASES.map(([c, id]) => S.bondMemberChess(c, id)),
  roomMode: MODE_CASES.map(([m, r]) => S.roomModeOf(m, r)),
};

const checks = [{
  name: 'uistats',
  out: canon(outs),
  spec: {
    contents: CONTENTS, modded: MODDED, idCases: ID_CASES, rawCases: RAW_CASES,
    migInputs: MIG_INPUTS, genCount: 35,
    bondCases: [
      { kind: 'empty' }, { gen: [1] }, { gen: [2, 3] },
      { kind: 'quit', gen: [4] }, { kind: 'compact', gen: [5] },
    ],
    rowCases: ROW_CASES, roundCases: ROUND_CASES, countCases: COUNT_CASES, modeCases: MODE_CASES,
    lsSpecs: LS_SPECS, saveSpecs: SAVE_SPECS,
    buildCases: BUILD_CASES, observeCases: OBSERVE_CASES, installStates: INSTALL_STATES,
    clearedCases: [['PREP', 3], ['SETTLE', 3], ['SETTLE', '2'], [null, 5], ['X', 0]],
    quitCases: QUIT_CASES,
    resultInputs: RESULT_INPUTS,
    appendCases: APPEND_CASES,
    mergeCases: MERGE_CASES,
    importCases: IMPORT_CASES,
    exportCase: { gen: 3, iso: EXPORT_CASE.iso },
    bands: BANDS, badgeRecords: BADGE_RECORDS,
    aggRecords: AGG_RECORDS,
    trophyCases: TROPHY_CASES,
    bondMemberCases: BOND_MEMBER_CASES,
  },
}];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
