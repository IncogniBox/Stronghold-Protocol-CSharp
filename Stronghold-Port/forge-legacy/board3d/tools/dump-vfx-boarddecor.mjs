// tools/dump-vfx-boarddecor.mjs
//
// public/js/render/board3d/decor.js 的纯几何对拍：buildDecor / blockHeight / DECOR_KINDS。
// 用法：node tools/dump-vfx-boarddecor.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { createHash } from 'node:crypto';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxboarddecor.dump.json');
const D = await import('../reference/app/public/js/render/board3d/decor.js');
const L3 = await import('../reference/app/public/js/render/board3d/layout.js');
const A = await import('../reference/app/public/js/render/board3d/atlas.js');
const O = await import('../reference/app/public/js/render/board3d/obj.js');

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
const sha = (arr) => createHash('sha256').update(Buffer.from(arr.buffer, arr.byteOffset, arr.byteLength)).digest('hex');
const meshOut = (m) => (m === null ? null : {
  vc: m.position.length / 3, tc: m.index.length / 3, i32: m.index instanceof Uint32Array,
  hasUv: !!m.uv,
  dpos: sha(m.position), dnrm: sha(m.normal), duv: m.uv ? sha(m.uv) : null,
  dcol: sha(m.color), didx: sha(m.index),
});

// ---- 合成关卡：道路 / 整备 / 高台 / 分隔 ----
const W = 21, H = 19;
const g = Array.from({ length: H }, () => Array.from({ length: W }, () => '#'));
const put = (r, c, ch) => { g[r][c] = ch; };
for (let r = 9; r <= 12; r++) for (let c = 2; c <= 10; c++) put(r, c, 'r');
for (let c = 0; c <= 9; c++) put(7, c, 'a');
for (let c = 4; c <= 8; c++) put(8, c, 'A');
put(3, 3, 'h'); put(4, 3, 'h'); put(3, 4, 'h');
put(6, 10, 'X');
const rows = g.map((row) => row.join(''));

const decor = [
  { kind: 'block', r: 9, c: 2 }, { kind: 'block', r: 9, c: 3 }, { kind: 'block', r: 10, c: 4 },
  { kind: 'mark', r: 9, c: 2 }, { kind: 'mark', r: 10, c: 5 },
  { kind: 'lantern', r: 9, c: 4 }, { kind: 'crate', r: 10, c: 6 },
  { kind: 'hatch', r: 10, c: 7 }, { kind: 'stand', r: 11, c: 2 },
  { kind: 'edging', r: 12, c: 2 },
  { kind: 'fence', r: 11, c: 8 }, { kind: 'fence', r: 11, c: 9 }, { kind: 'fence', r: 10, c: 9 },
  { kind: 'prop', r: 9, c: 5, v: 'p1' }, { kind: 'prop', r: 9, c: 6, v: 'missing' },
  { kind: 'prop', r: 9, c: 7 },
  { kind: 'nope', r: 9, c: 8 },
  { kind: 'block', r: -1, c: 0 }, { kind: 'block', r: 9.5, c: 2 }, { kind: 'block' },
  { r: 9, c: 2 },
  { kind: 'block', r: 18, c: 20 },
  { kind: 'block', r: 7, c: 0 },
];
const stage = { rows, decor };

const propText = `v 0 0 0
v 2 0 0
v 2 2 0
v 0 2 0
v 1 1 3
f 1 2 5
f 2 3 5
f 3 4 5
f 4 1 5
f 4 3 2 1`;
const PROPS = { p1: O.parseObj(propText) };

const MINI = [9, 10, 11, 12, 7, 8, 3, 0, 18];
const HEIGHTS = MINI.map((r) => MINI.map((c) => D.blockHeight(r, c)));

const uvTable = A.resolveUvTable(null);
const grid = L3.classifyStage(stage);
const BUILD = D.buildDecor(stage, grid, uvTable, PROPS);
const BUILD_NOGRID = D.buildDecor(stage, null, uvTable, PROPS);
const BUILD_NOUV = D.buildDecor(stage, grid, null, PROPS);
const BUILD_NODECOR = D.buildDecor({ rows }, grid, uvTable, PROPS);

const caseOut = (b) => (b === null ? null : {
  board: meshOut(b.board), wood: meshOut(b.wood), glow: meshOut(b.glow), mark: meshOut(b.mark),
});

const outs = {
  DECOR_KINDS: D.DECOR_KINDS,
  heights: HEIGHTS,
  builds: [caseOut(BUILD), caseOut(BUILD_NOGRID), caseOut(BUILD_NOUV), caseOut(BUILD_NODECOR)],
};

const checks = [{
  name: 'vxboarddecor', out: canon(outs),
  spec: { stage, propText, minis: MINI },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
