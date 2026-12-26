// tools/dump-statedelta.mjs
//
// 上游 0.4 `shared/stateDelta.js` 的纯函数对拍：diffState / applyStatePatch / isStateKind。
// 用法：node tools/dump-statedelta.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { pathToFileURL } from 'node:url';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/statedelta.dump.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
const S = await import(pathToFileURL(resolve(ROOT, '..', '..', '上游', 'v0.4.2',
  'shared/stateDelta.js')).href);

const buf = new ArrayBuffer(8), f64 = new Float64Array(buf), u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'string') return JSON.stringify(v);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const CASES = [
  ['noop', { a: 1, b: [1, 2] }, { a: 1, b: [1, 2] }],
  ['nested', { a: { x: 1, y: 2 }, b: [{ c: 1 }], d: 's' }, { a: { x: 1, y: 3 }, b: [{ c: 2 }], d: 's', e: true }],
  ['array-len', { a: [1, 2, 3] }, { a: [1, 2] }],
  ['type', { a: { x: 1 } }, { a: [1] }],
  ['delete', { a: 1, b: 2 }, { a: 1 }],
  ['add', {}, { k: 'v' }],
  ['unsafe', {}, JSON.parse('{"__proto__":1}')],
  ['deep', { a: { b: { c: [0, { d: 1 }] } } }, { a: { b: { c: [0, { d: 2 }] } } }],
];

const checks = [];
const add = (name, out) => checks.push({ name, out: canon(out) });
add('kinds', ['m.public', 'm.private', 'm.fields', 'b.snap', null].map((k) => S.isStateKind(k)));
add('diff', CASES.map(([n, a, b]) => [n, S.diffState(a, b)]));
add('apply', CASES.map(([n, a, b]) => {
  const ops = S.diffState(a, b);
  if (!ops) return [n, null];
  try { return [n, S.applyStatePatch(a, ops)]; } catch (e) { return [n, { error: e.message }]; }
}));
const BAD = [
  [['t']], [[[]]], [[['a', 'b']]], [{}, 1], [[['x'], 2]],
];
add('applyBad', BAD.map((ops) => {
  try { return { ok: S.applyStatePatch({ a: 1 }, ops) }; } catch (e) { return { error: e.message }; }
}));

writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'checks', checks.length);
