// tools/dump-order.mjs
//
// shared/plugins/order.js resolvePluginOrder 的对拍。
// 用法：node tools/dump-order.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/order.dump.json');
const M = await import('../reference/app/shared/plugins/order.js');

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

const E = (id, extra = {}) => ({
  id, version: '1.0.0', requires: {}, optional: {}, conflicts: {}, loadAfter: [], loadBefore: [], priority: 0,
  ...extra,
});

const TABLE = {
  a: E('a'),
  b: E('b'),
  c: E('c'),
  chain1: E('chain1', { requires: { chain2: '^1.0.0' } }),
  chain2: E('chain2', { requires: { chain3: '*' } }),
  chain3: E('chain3', { version: '1.4.0' }),
  need: E('need', { requires: { b: '>=2.0.0' } }),
  missing: E('missing', { requires: { ghost: '*' } }),
  x: E('x', { conflicts: { y: '*' } }),
  y: E('y'),
  z: E('z', { conflicts: { y: '>=2.0.0' } }),
  ord: E('ord', { optional: { b: '*' }, loadAfter: ['c'] }),
  lb: E('lb', { loadBefore: ['b'] }),
  p1: E('p1', { priority: -1 }),
  p2: E('p2', { priority: 2 }),
  p3: E('p3', { priority: 2 }),
  cyc1: E('cyc1', { requires: { cyc2: '*' } }),
  cyc2: E('cyc2', { requires: { cyc1: '*' } }),
  self: E('self', { requires: { self: '*' } }),
  nolist: E('nolist', { loadAfter: null, loadBefore: null, optional: null }),
};

const CASES = [
  { wanted: [] },
  { wanted: ['a'] },
  { wanted: ['a', 'a'] },
  { wanted: ['ghost'] },
  { wanted: ['chain1'] },
  { wanted: ['chain1', 'chain2', 'chain3'] },
  { wanted: ['need'] },
  { wanted: ['missing'] },
  { wanted: ['x'] },
  { wanted: ['y'] },
  { wanted: ['y', 'x'] },
  { wanted: ['z', 'y'] },
  { wanted: ['ord'] },
  { wanted: ['ord', 'b', 'c'] },
  { wanted: ['lb', 'b'] },
  { wanted: ['p1', 'p2', 'p3'] },
  { wanted: ['cyc1'] },
  { wanted: ['self'] },
  { wanted: ['nolist'] },
];

const outs = CASES.map(({ wanted }) => M.resolvePluginOrder(wanted, (id) => TABLE[id] ?? null));

const checks = [{ name: 'order', out: canon({ cases: outs }), spec: { table: TABLE, cases: CASES } }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon({ cases: outs }).length);
