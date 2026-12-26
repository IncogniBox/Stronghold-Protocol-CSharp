// tools/dump-underframeplates.mjs
//
// ui/underframe.js（0.4）的纯几何对拍：underframeRect / tempRowFrame / tempRowRule。
// 0.4 已删 `warmPlateMasks` / `PLATE_SPRITES`（底板遮罩不再预热），也不再对拍。
// 用法：SP_UPSTREAM_040=D:/Stronghold-Protocol/上游/v0.4.2 node tools/dump-underframeplates.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, join } from 'node:path';
import { pathToFileURL } from 'node:url';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/underframeplates.dump.json');
const UP = process.env.SP_UPSTREAM_040 || resolve(ROOT, 'reference/app');

const SRC = readFileSync(join(UP, 'public/js/ui/underframe.js'), 'utf8');

const grab = (src, name) => {
  const key = 'function ' + name + '(';
  const at = src.indexOf(key);
  if (at < 0) throw new Error('missing ' + name);
  let i = at + key.length - 1, depth = 0;
  for (; i < src.length; i++) {
    if (src[i] === '(') depth++;
    else if (src[i] === ')' && --depth === 0) { i++; break; }
  }
  const open = src.indexOf('{', i);
  let d2 = 0;
  for (let j = open; j < src.length; j++) {
    if (src[j] === '{') d2++;
    else if (src[j] === '}' && --d2 === 0) return src.slice(at, j + 1);
  }
  throw new Error('unbalanced ' + name);
};

const t = (id, prms) => String(id).replace(/\{(\w+)\}/g, (m, k) => (prms && k in prms ? String(prms[k]) : m));
const U = new Function('t', [
  grab(SRC, 'underframeRect'), grab(SRC, 'tempRowFrame'), grab(SRC, 'tempRowRule'),
  'return { underframeRect, tempRowFrame, tempRowRule };',
].join('\n'))(t);

const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') {
    const buf = new ArrayBuffer(8), f = new Float64Array(buf), u = new BigUint64Array(buf);
    f[0] = v;
    return '0x' + u[0].toString(16).padStart(16, '0');
  }
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const RECTS = [
  { g: null },
  { g: { x: 0, y: 0, s: 64 } },
  { g: { x: 100, y: 200, s: 0 } },
  { g: { x: -50, y: 300, s: 80 }, rem: 120 },
  { g: { x: 10, y: 20 }, rem: 80 },
  { g: { x: 'x', y: 20, s: 64 } },
  { g: { x: 1, y: 1, s: 0 }, rem: 0 },
];

const POLY_A = { poly: [[10, 20], [60, 20], [60, 70], [10, 70]] };
const POLY_B = { poly: [[210, 30], [260, 30], [260, 80], [210, 80]] };
const FRAMES = [
  { a: null, b: POLY_B },
  { a: POLY_A, b: null },
  { a: POLY_A, b: POLY_B },
  { a: POLY_A, b: POLY_B, opts: { labelW: 200, gap: 8, vw: 640 } },
  { a: POLY_A, b: POLY_B, opts: { labelW: 0, gap: 0, vw: 0 } },
  { a: { poly: [[0, 0]] }, b: POLY_B },
];

const RULES = [true, false];

const outs = {
  rect: RECTS.map((c) => { const r = U.underframeRect(c.g, c.rem); return r; }),
  frame: FRAMES.map((c) => U.tempRowFrame(c.a, c.b, c.opts)),
  rule: RULES.map((r) => U.tempRowRule(r)),
};

const checks = [{
  name: 'underframeplates',
  spec: { rects: RECTS, frames: FRAMES, rules: RULES },
  out: canon(outs),
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
