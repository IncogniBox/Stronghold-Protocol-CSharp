// tools/dump-ui-underframe.mjs
//
// public/js/ui/underframe.js 的纯几何基线：underframeRect（选中菱形矩形）、tempRowFrame（临时整备区屏幕框）、
// tempRowRule（结束处置说明）。
// 用法：node tools/dump-ui-underframe.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/ui-underframe.dump.json');

const origError = console.error;
console.error = () => {};
const U = await import('../reference/app/public/js/ui/underframe.js');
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

// ---- underframeRect ----
const rectCases = [
  { g: { x: 300, y: 200, s: 40 }, rem: 100 },
  { g: { x: 300, y: 200, s: 0 }, rem: 100 },
  { g: { x: 300, y: 200, s: -5 }, rem: 100 },
  { g: { x: 300, y: 200, s: 40 }, rem: 50 },
  { g: { x: 120.5, y: 88.25, s: 61.5 }, rem: 100 },
  { g: { x: NaN, y: 200, s: 40 }, rem: 100 },
  { g: { x: 300, y: Infinity, s: 40 }, rem: 100 },
  { g: null, rem: 100 },
  { g: { x: 300, y: 200 }, rem: 100 },
];
add('underframe.rect', rectCases.map((c) => U.underframeRect(c.g, c.rem)), { rectCases });

// ---- tempRowFrame ----
const P = (x0, y0) => [[x0, y0], [x0 + 40, y0], [x0 + 50, y0 + 30], [x0 - 10, y0 + 30]];
const frameCases = [
  { a: { poly: P(100, 200) }, b: { poly: P(180, 200) }, opts: {} },
  { a: { poly: P(400, 200) }, b: { poly: P(480, 200) }, opts: { labelW: 200, gap: 10, vw: 700 } },
  { a: { poly: P(400, 200) }, b: { poly: P(480, 200) }, opts: { labelW: 40, gap: 8, vw: 700 } },
  { a: { poly: P(400, 200) }, b: { poly: P(480, 200) }, opts: { labelW: 300, gap: 8, vw: 300 } },
  // 镜像（Final Assault 的左半场）：x 从大到小
  { a: { poly: [[500, 200], [460, 200], [450, 230], [510, 230]] }, b: { poly: [[420, 200], [380, 200], [370, 230], [430, 230]] }, opts: {} },
  { a: { poly: P(100, 200) }, b: { poly: [[180, 200], [220, 200], [230, 230]] }, opts: {} },
  { a: { poly: P(100, 200) }, b: { poly: [[180, 200], [220, NaN], [230, 230], [190, 230]] }, opts: {} },
  { a: null, b: { poly: P(180, 200) }, opts: {} },
  { a: { poly: P(100, 200) }, b: { poly: P(180, 200) }, opts: { labelW: 0, gap: 0, vw: Infinity } },
];
add('underframe.tempFrame', frameCases.map((c) => {
  const { labelW = 0, gap = 8, vw = Infinity } = c.opts || {};
  return U.tempRowFrame(c.a, c.b, { labelW, gap, vw });
}), { frameCases });

// ---- tempRowRule ----
add('underframe.tempRule', [true, false].map((r) => U.tempRowRule(r)), { flags: [true, false] });

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
