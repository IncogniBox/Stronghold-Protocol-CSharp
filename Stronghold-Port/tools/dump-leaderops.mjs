// tools/dump-leaderops.mjs
//
// 上游 0.4 `shared/leaderOps.js` + `server/match/leaderRank.js` 的纯函数对拍：
//   leaderOpsRows / clientPartsForField / leaderTopRows。
// 用法：node tools/dump-leaderops.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'leaderops.dump.json');
const UP = resolve(ROOT, '..', '..', '上游', 'v0.4.2');
const U = `file:///${UP.replace(/\\/g, '/')}`;
const O = await import(`${U}/shared/leaderOps.js`);
const R = await import(`${U}/server/match/leaderRank.js`);

const buf = new ArrayBuffer(8), f64 = new Float64Array(buf), u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');

const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'string') return JSON.stringify(v);
  if (v instanceof Map) return '{"__map":[' + [...v.entries()].map(([k, x]) => '[' + JSON.stringify(k) + ',' + canon(x) + ']').join(',') + ']}';
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const rowsFor = (n) => Array.from({ length: n }, (_, i) => ({
  uid: i + 1, pid: 'p' + (i % 3), chess: 'chess_' + i, tier: i % 12, dmg: 1000 - i,
}));

const ROW_CASES = [
  ['empty', []],
  ['null', null],
  ['sort-tie', [
    { uid: 2, pid: 'p1', chess: 'c2', tier: 3, dmg: 10 },
    { uid: 1, pid: 'p1', chess: 'c1', tier: 2, dmg: 10 },
    { uid: 3, pid: 'p2', chess: 'c3', tier: 1, dmg: 5 },
  ]],
  ['invalid', [
    { uid: 0, pid: 'p1', chess: 'c', dmg: 1 },
    { uid: 1.5, pid: 'p1', chess: 'c', dmg: 1 },
    { uid: 2, pid: 'p1', chess: 'c', dmg: -1 },
    { uid: 3, pid: 'p1', chess: 'c', dmg: 1e14 },
    { uid: 4, pid: '', chess: 'c', dmg: 1 },
    { uid: 5, pid: 'p1', chess: 'bad chess', dmg: 1 },
    { uid: 6, pid: 'p1', chess: 'c', tier: 99, dmg: 7 },
    { uid: 7, pid: 'p1', chess: 'c', tier: 1.5, dmg: '8' },
  ]],
  ['cap-48', rowsFor(60)],
];

const CLIENT_CASES = [
  ['scaled', { ops: [
    { uid: 1, pid: 'p1', chess: 'c1', tier: 3, dmg: 10 },
    { uid: 2, pid: 'p1', chess: 'c2', tier: 3, dmg: 30 },
    { uid: 3, pid: 'p2', chess: 'c3', tier: 2, dmg: 5 },
  ], players: ['p1', 'p2'], caps: { p1: 10, p2: 100 } }],
  ['no-cap', { ops: [
    { uid: 1, pid: 'p1', chess: 'c1', tier: 1, dmg: 10 },
    { uid: 2, pid: 'p2', chess: 'c2', tier: 1, dmg: 10 },
  ], players: ['p1', 'p2'], caps: { p1: 0, p2: 5 } }],
  ['dupe-uid', { ops: [
    { uid: 1, pid: 'p1', chess: 'c1', tier: 1, dmg: 3 },
    { uid: 1, pid: 'p1', chess: 'c1', tier: 2, dmg: 9 },
  ], players: ['p1'], caps: { p1: 100 } }],
  ['not-allowed', { ops: [
    { uid: 1, pid: 'px', chess: 'c1', tier: 1, dmg: 9 },
  ], players: ['p1'], caps: { p1: 100 } }],
];

const TOP_CASES = [
  ['top3', { ops: [
    { pid: 'p1', uid: 1, chess: 'c1', tier: 1, dmg: 5 },
    { pid: 'p2', uid: 2, chess: 'c2', tier: 2, dmg: 9 },
    { pid: 'p3', uid: 3, chess: 'c3', tier: 3, dmg: 9 },
    { pid: 'p4', uid: 4, chess: 'c4', tier: 4, dmg: 0.0000001 },
    { pid: 'p5', uid: 5, chess: 'c5', tier: 5, dmg: 1.4 },
  ], seats: { p1: 1, p2: 2, p3: 3, p4: 4, p5: 5 } }],
  ['tie-seat', { ops: [
    { pid: 'p2', uid: 2, chess: 'c2', tier: 0, dmg: 7 },
    { pid: 'p1', uid: 1, chess: 'c1', tier: 0, dmg: 7 },
  ], seats: { p1: 3, p2: 1 } }],
  ['empty', { ops: [], seats: {} }],
];

const toPool = (ops, extra = {}) => ({
  ops: new Map(ops.map((r) => ['k' + r.pid + ':' + r.uid, { ...r, client: new Map(), server: 0, ...extra }])),
});

const checks = [];
const add = (name, out, spec) => checks.push({ name, out: canon(out), spec });

add('leaderops.rows', ROW_CASES.map(([n, input]) => [n, O.leaderOpsRows(input)]), ROW_CASES);
add('leaderrank.parts', CLIENT_CASES.map(([n, c]) => [n, R.clientPartsForField(c.ops, c.players, (pid) => c.caps[pid] || 0)]), CLIENT_CASES);
add('leaderrank.top', TOP_CASES.map(([n, c]) => [n, R.leaderTopRows(toPool(c.ops), (pid) => c.seats[pid] ?? 1e9)]), TOP_CASES);

mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'checks', checks.length);
