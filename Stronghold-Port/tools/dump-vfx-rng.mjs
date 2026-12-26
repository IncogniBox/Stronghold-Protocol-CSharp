// tools/dump-vfx-rng.mjs
//
// public/js/render/vfx/rng.js 的基线：mulberry32 序列、32 位种子、range、hashRand 与 RF 字段表。
// 用法：node tools/dump-vfx-rng.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxrng.dump.json');

const origError = console.error;
console.error = () => {};
const R = await import('../reference/app/public/js/render/vfx/rng.js');
console.error = origError;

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
  const keys = Object.keys(v).filter((k) => k !== 'raw' && v[k] !== undefined).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const checks = [];
const add = (name, out, spec) => checks.push({ name, out: canon(out), spec });

// ---- 序列 ----
const seqCases = [];
for (const seed of [1, 0, 2, 0x9e3779b9, 0xffffffff, 123456789]) {
  const r = new R.Rng(seed);
  const nexts = [];
  for (let i = 0; i < 24; i++) nexts.push(r.next());
  const seeds = [];
  for (let i = 0; i < 6; i++) seeds.push(r.seed());
  const ranges = [];
  for (let i = 0; i < 5; i++) ranges.push(r.range(-3.5, 7.25));
  seqCases.push({ seed, nexts, seeds, ranges });
}
add('vfxrng.seq', { cases: seqCases }, { seeds: seqCases.map((c) => c.seed) });

// ---- hashRand ----
const hashCases = [];
for (const s of [0, 1, 0xdeadbeef, 0xffffffff, 0x12345678]) {
  for (const f of [0, 1, 2, 8, 13, 28, 51, 52, 99]) hashCases.push([s, f, R.hashRand(s, f)]);
}
add('vfxrng.hash', { cases: hashCases }, { cases: hashCases.map((c) => [c[0], c[1]]) });

// ---- RF 字段表 ----
add('vfxrng.rf', R.RF, {});

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
