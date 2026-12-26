// tools/dump-datautils.mjs
//
// shared/plugins/dataUtils.js 的对拍：namespace / recordId / 冲突 / jsonProblems / mergeData / RECORD_MAPS。
// 用法：node tools/dump-datautils.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/datautils.dump.json');
const D = await import('../reference/app/shared/plugins/dataUtils.js');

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

const NAMES = ['ab-cd', 'a_b', 'A-B', '--', '', 'ab', 'ab_cd', 'abc', 'ab-'];

const RECORD_CASES = [
  ['chess_ab_cd', 'ab', 'chess'],
  ['chess_ab-cd', 'ab', 'chess'],
  ['chess_ab_cd', 'ab-cd', 'chess'],
  ['chess_ab_cd', 'abc', 'chess'],
  ['chess_x_1', null, 'chess'],
  ['chess_ab_1', null, 'chess'],
  ['chess_AB_1', null, 'chess'],
  ['enemy_x_a', null, 'enemy'],
  ['bad id', 'ab', 'chess'],
  ['chess_x_1', '', 'chess'],
  ['x'.repeat(65), 'ab', 'chess'],
  ['band_x_b1', 'x', 'band'],
];

const COLLIDE_PAIRS = [
  ['ab', 'ab-cd'], ['ab', 'abc'], ['ab-cd', 'ab_cd'], ['a', 'a-'], ['ab', 'ab'], ['', 'x'], ['A-B', 'a_b'],
];

const COLLISION_LISTS = [
  ['ab', 'ab-cd', 'abc', 'ab_cd'],
  ['ab'],
  [],
];

const deep = (n) => {
  let root = { leaf: 1 };
  for (let i = 0; i < n; i++) root = { a: root };
  return root;
};
const proto = { ['__proto__']: 1 };
const many = [];
for (let i = 0; i < 40; i++) many.push(2e9);

const JSON_CASES = [
  [null, '', true],
  [5, '', true],
  ['x', '', true],
  [true, '', true],
  [[], '', true],
  [{}, '', true],
  [{ a: 1e9 }, '', true],
  [{ a: 1e9 + 1 }, '', true],
  [{ a: -1e9 - 1 }, '', true],
  [[1e9 + 1, { b: 2e9 }], '', true],
  [deep(65), '', true],
  [deep(63), '', true],
  [proto, '', true],
  [{ constructor: 1, nested: { prototype: 2 } }, '', true],
  [many, '', true],
  [{ a: 1e9 + 1 }, '', false],
  [{ a: 1e10 }, 'root', false],
];

const MERGE_CASES = [
  [{ a: 1, b: { x: 1, y: 2 } }, { b: { y: 3 }, c: [1] }],
  [{}, { a: { b: 1 } }],
  [null, { a: 1 }],
  [{ a: [1, 2] }, { a: [3] }],
  [{ a: { b: { c: 1 } } }, { a: { b: { d: 2 } } }],
  [{ a: { b: 1 } }, { a: 5 }],
];

const outs = {
  names: NAMES.map((x) => D.namespace(x)),
  records: RECORD_CASES.map(([id, pluginId, prefix]) => D.recordId(id, pluginId, prefix)),
  collides: COLLIDE_PAIRS.map(([a, b]) => D.namespaceCollides(a, b)),
  collisions: COLLISION_LISTS.map((ids) => D.namespaceCollisions(ids)),
  json: JSON_CASES.map(([v, p, bounded]) => D.jsonProblems(v, p, { bounded })),
  merges: MERGE_CASES.map(([base, changes]) => D.mergeData(base, changes)),
  maps: D.RECORD_MAPS,
};

const checks = [{ name: 'datautils', out: canon(outs), spec: {
  names: NAMES, records: RECORD_CASES, collides: COLLIDE_PAIRS, collisions: COLLISION_LISTS,
  json: JSON_CASES, merges: MERGE_CASES, maps: D.RECORD_MAPS,
} }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
