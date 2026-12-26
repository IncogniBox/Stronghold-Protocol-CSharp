// 为 detmath / rng 生成对拍基线：**输入 + 输出的 64 位位模式**（避免 JSON 浮点文本丢位）。
// 用法：node tools/dump-math.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import * as M from '../reference/app/server/sim/detmath.js';
import { createRng, deriveSeed } from '../reference/app/server/sim/rng.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/math.dump.json');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => { f64[0] = x; return '0x' + u64[0].toString(16).padStart(16, '0'); };

const nums = [];
for (let i = -40; i <= 40; i++) nums.push(i * 0.37, i * 1.25, i * 3.141592653589793);
nums.push(0, -0, 0.5, -0.5, 1.5, -1.5, 2.5, -2.5, 3.5, -3.5, 1e-300, 1e300, 1e-320,
  1e16, -1e16, 1e-16, 0.1, 0.2, 0.3, Math.PI, -Math.PI, Math.PI / 2, -Math.PI / 2 * 3,
  NaN, Infinity, -Infinity, 12345.6789, -98765.4321);

const pairs = [];
for (const a of [0, 1, -1, 0.5, -0.5, 3, -3, 1e300, -1e300, NaN, Infinity, -Infinity, 2.5, -2.5]) {
  for (const b of [0, 1, -1, 0.5, -0.5, 2, -2, 1e300, NaN, Infinity, -Infinity, 7.25]) pairs.push([a, b]);
}

const powiCases = [];
for (const x of [2, -2, 1.5, -1.5, 0, -0, 10, 0.1, 1.0000001, 3, -3]) {
  for (const n of [-3, -2, -1, 0, 1, 2, 3, 7, 10, 63]) powiCases.push([x, n]);
}

const rngCases = [];
for (const seed of [1, 2, 123456, 0, 4294967295]) {
  const r = createRng(seed);
  const seq = [];
  for (let i = 0; i < 8; i++) seq.push(bits(r()));
  rngCases.push({ seed, seq, state: r.state() >>> 0 });
}

const deriveCases = [];
for (const [seed, salt] of [[1, 'field'], [7, 'shop'], [0, ''], [42, 'bandprep'], [123456, 'x']]) {
  deriveCases.push({ seed, salt, out: deriveSeed(seed, salt) >>> 0 });
}

const dump = {
  hypot: pairs.map(([x, y]) => ({ x: bits(x), y: bits(y), out: bits(M.hypot(x, y)) })),
  roundHalfEven: nums.map((x) => ({ x: bits(x), out: bits(M.roundHalfEven(x)) })),
  powi: powiCases.map(([x, n]) => ({ x: bits(x), n, out: bits(M.powi(x, n)) })),
  sin: nums.map((x) => ({ x: bits(x), out: bits(M.sin(x)) })),
  cos: nums.map((x) => ({ x: bits(x), out: bits(M.cos(x)) })),
  atan2: pairs.map(([y, x]) => ({ y: bits(y), x: bits(x), out: bits(M.atan2(y, x)) })),
  rng: rngCases,
  deriveSeed: deriveCases,
};

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify(dump), 'utf8');
console.log('wrote', OUT, JSON.stringify({
  hypot: dump.hypot.length, roundHalfEven: dump.roundHalfEven.length, powi: dump.powi.length,
  sin: dump.sin.length, cos: dump.cos.length, atan2: dump.atan2.length,
  rng: dump.rng.length, deriveSeed: dump.deriveSeed.length,
}));
