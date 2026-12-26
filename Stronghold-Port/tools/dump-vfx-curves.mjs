// tools/dump-vfx-curves.mjs
//
// public/js/render/vfx/curves.js 的基线：AnimationCurve（Hermite / 阶梯 / weighted Bézier / 越界）、
// MinMaxCurve 四种模式、Gradient（blend / fixed）与 MinMaxGradient 五种模式。
// 用法：node tools/dump-vfx-curves.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxcurves.dump.json');

const origError = console.error;
console.error = () => {};
const C = await import('../reference/app/public/js/render/vfx/curves.js');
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
const arr = (m) => Array.from(m, (x) => Number(x));

const TS = [-1, 0, 0.05, 0.25, 0.5, 0.75, 0.999, 1, 2];
const RS = [0, 0.25, 0.5, 0.9, 1];

// ---- AnimationCurve ----
const curveCases = [
  { name: 'linear', keys: [[0, 0, 1, 1], [1, 1, 1, 1]] },
  { name: 'flat', keys: [[0, 0.5, 0, 0], [1, 0.5, 0, 0]] },
  { name: 'hermite', keys: [[0, 0, 0, 2], [0.4, 1, -1, 0], [1, 0.25, 0, 0]] },
  { name: 'stepped', keys: [[0, 0], [0.5, 2], [1, 0.5]] },
  { name: 'weighted', keys: [[0, 0, 0, 1, 3, 0.5, 0.7], [1, 1, 1, 0, 3, 0.4, 0.6]] },
  { name: 'single', keys: [[0, 3, 0, 0]] },
  { name: 'equalTimes', keys: [[0, 0, 0, 0], [0, 5, 0, 0], [1, 1, 0, 0]] },
  { name: 'empty', keys: [] },
];

// ---- MinMaxCurve ----
const mmCases = [
  { name: 'const', v: 5.5 },
  { name: 'twoConst', v: { min: 1, max: 3 } },
  { name: 'curve', v: { scalar: 2, curve: [[0, 1, 0, 0], [1, 0, 0, 0]] } },
  { name: 'twoCurves', v: { scalar: 0.5, minCurve: [[0, 1, 0, 0], [1, 0, 0, 0]], maxCurve: [[0, 0, 0, 1], [1, 2, 0, 0]] } },
  { name: 'empty', v: {} },
  { name: 'curveWins', v: { min: 1, max: 3, curve: [[0, 2, 0, 0], [1, 4, 0, 0]] } },
  { name: 'fallback', v: 'nope', fallback: 0.75 },
];

// ---- Gradient ----
const gBlend = { mode: 'blend', color: [[0, 1, 0, 0], [0.4, 0, 1, 0], [1, 0, 0, 1]], alpha: [[0, 1], [0.5, 0.5], [1, 0]] };
const gFixed = { mode: 'fixed', color: [[0, 1, 0, 0], [0.4, 0, 1, 0], [1, 0, 0, 1]], alpha: [[0, 1], [0.5, 0.5], [1, 0]] };
const gradCases = [
  { name: 'blend', g: gBlend },
  { name: 'fixed', g: gFixed },
  { name: 'empty', g: {} },
  { name: 'single', g: { color: [[0.25, 0.1, 0.2, 0.3]], alpha: [[0.25, 0.6]] } },
  { name: 'zeroDur', g: { color: [[0.5, 1, 1, 1], [0.5, 0, 0, 0]], alpha: [[0.5, 1], [0.5, 0]] } },
];

// ---- MinMaxGradient ----
const mmColorCases = [
  { name: 'color3', v: [1, 0.5, 0.25] },
  { name: 'color4', v: [0.2, 0.3, 0.4, 0.8] },
  { name: 'twoColors', v: { min: [1, 0, 0], max: [0, 0, 1, 0.5] } },
  { name: 'gradient', v: { gradient: gBlend } },
  { name: 'twoGradients', v: { minGradient: gBlend, maxGradient: gFixed } },
  { name: 'random', v: { random: gFixed } },
  { name: 'empty', v: {} },
  { name: 'badColors', v: { min: [1, 0, 0], max: 'x' } },
];

// ---- 复算 ----
const outCurves = curveCases.map((c) => ({
  name: c.name,
  evals: TS.map((t) => C.evalCurve(c.keys, t)),
  bake: arr(C.bakeCurve(c.keys, 16)),
  lut: TS.map((t) => C.lut(C.bakeCurve(c.keys), t)),
}));
const outMm = mmCases.map((c) => {
  const m = new C.MinMax(c.v, c.fallback ?? 0);
  return {
    name: c.name, mode: m.mode, peak: m.peak, constant: m.constant,
    at: TS.flatMap((t) => RS.map((r) => [t, r, m.at(t, r)])),
  };
});
const outGrad = gradCases.map((c) => {
  const lut = new C.GradientLut(c.g);
  return {
    name: c.name,
    evals: TS.map((t) => C.evalGradient(c.g, t, [0, 0, 0, 0])),
    lut: TS.map((t) => lut.at(t, [0, 0, 0, 0])),
  };
});
const outMmColor = mmColorCases.map((c) => {
  const m = new C.MinMaxColor(c.v);
  return {
    name: c.name, mode: m.mode, constant: m.constant,
    at: TS.flatMap((t) => RS.map((r) => [t, r, m.at(t, r, [0, 0, 0, 0])])),
  };
});

const spec = {
  curves: curveCases,
  minmax: mmCases,
  gradients: gradCases,
  mmcolor: mmColorCases,
  ts: TS, rs: RS,
};
add('vfxcurves.run',
  { curves: outCurves, minmax: outMm, gradients: outGrad, mmcolor: outMmColor }, spec);

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
