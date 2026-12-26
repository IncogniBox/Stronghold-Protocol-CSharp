// tools/dump-shared-statref.mjs
//
// shared/statReference.js 的纯逻辑对拍。
// 用法：node tools/dump-shared-statref.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/sharedstatref.dump.json');
const S = await import('../reference/app/shared/statReference.js');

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

const SUMS = [
  null, [], [1], [1, 2, 3], [3, 1, 2, 4], [0.5, -1], ['x', 'y'], ['1', null, 2], [5, 5, 5],
];
const ITEMS = [
  { cls: 'WARRIOR', hp: 1200, atk: 300 }, { cls: 'WARRIOR', hp: 2600, atk: 450 },
  { cls: 'CASTER', hp: 900, atk: 600 }, { cls: 'CASTER', hp: 1000, atk: 'x' },
  { cls: '', hp: 700, atk: 100 }, { cls: 'SNIPER', hp: null, atk: 200 }, null,
];
const REFS = [
  null, { min: 10, p50: 20, max: 30 }, { min: 10, max: 10 }, { min: 10, max: 20 },
  { min: 'x', max: 20 }, {},
];

const outs = {
  sums: SUMS.map((v) => S.statSummary(v)),
  ref: S.statReference(ITEMS, {
    groupOf: (it) => it && it.cls,
    valueOf: (it, f) => it && it[f],
    fields: ['hp', 'atk'],
  }),
  refOther: S.statReference(ITEMS, {
    groupOf: (it) => it && it.cls,
    valueOf: (it, f) => it && it[f],
    fields: ['hp', 'atk'],
    otherGroup: 'OTHER',
  }),
  pos: [0, 5, 10, 15, 20, 30, 40, 10].map((v, i) => S.statPosition(v, REFS[i % REFS.length])),
  posSimple: [5, 10, 15, 20, 25, 30, 'x'].map((v) => S.statPosition(v, { min: 10, max: 20 })),
  posEqual: [5, 10, 15, null].map((v) => S.statPosition(v, { min: 10, max: 10 })),
};
const checks = [{
  name: 'sharedstatref', out: canon(outs),
  spec: { sums: SUMS, items: ITEMS, refs: REFS },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
