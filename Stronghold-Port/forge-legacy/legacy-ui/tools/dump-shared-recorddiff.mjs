// tools/dump-shared-recorddiff.mjs
//
// shared/recordDiff.js 的纯逻辑对拍。
// 用法：node tools/dump-shared-recorddiff.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/sharedrecorddiff.dump.json');
const R = await import('../reference/app/shared/recordDiff.js');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (v instanceof Map) return canon([...v.entries()]);
  if (v instanceof Set) return canon([...v]);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const FLAT = [
  null, 5, 'x', [], {}, [1, [2, 3]], { a: { b: 1 }, c: [], d: [{}], e: null },
  { z: { y: { x: [0, { w: 'v' }] } } }, [[1], [2, 3]],
];
const SHORTS = [
  { kind: 'value', v: 'hello' }, { kind: 'value', v: null }, { kind: 'undefined' },
  { kind: 'value', v: { a: 1, b: [2, 3] } }, { kind: 'value', v: [1, 'x'] },
  { kind: 'value', v: 12.5 }, { kind: 'value', v: true },
  { kind: 'value', v: 'a'.repeat(70) }, { kind: 'value', v: '中文"引号\n换行' },
];
const DIFFS = [
  [
    { id: 'a', stats: { atk: 10, hp: 100 }, bonds: ['x'], traits: null },
    { id: 'a', stats: { atk: 12, hp: 100 }, bonds: [], traits: null },
  ],
  [
    { id: 'b', talents: [{ desc: 'x' }] },
    { id: 'b', talents: [{ desc: 'x' }, { desc: 'y' }] },
  ],
  [ { a: 1 }, { a: 1 } ],
  [ {}, null ],
];
const LIMITS = [200, 1, 0, -1];

const sh = (c) => (c.kind === 'undefined' ? R.shortValue(undefined) : R.shortValue(c.v));
const outs = {
  flat: FLAT.map((v) => [...R.flattenRecord(v).entries()]),
  short: SHORTS.map(sh),
  diffs: DIFFS.map(([a, b]) => R.diffRecords(a, b)),
  limited: LIMITS.map((l) => R.diffRecords(DIFFS[0][0], DIFFS[0][1], { limit: l })),
};
const checks = [{
  name: 'sharedrecorddiff', out: canon(outs),
  spec: { flat: FLAT, shorts: SHORTS, diffs: DIFFS, limits: LIMITS },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
