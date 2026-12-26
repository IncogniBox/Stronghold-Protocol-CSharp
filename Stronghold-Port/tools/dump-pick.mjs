// tools/dump-pick.mjs
//
// public/js/render/pick.js 的逐位基线：命中矩形/格、按格选人、战斗拾取（身体线 / 巨型矩形 / 同距规则）。
// C# 用同一份 spec 复算，必须选出同一个单位（按 id 比较）。
// 用法：node tools/dump-pick.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/pick.dump.json');

const origError = console.error;
console.error = () => {};
const P = await import('../reference/app/public/js/render/pick.js');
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

const rectCases = [
  { x: 9, y: 10, a: { w: 5, h: 3 } },
  { x: 9, y: 10, a: { w: 5, h: 3, dx: 1, dy: -0.5 } },
  { x: 9, y: 10, a: { w: 0, h: 3 } },
  { x: 9, y: 10, a: { w: 5, h: -1 } },
  { x: NaN, y: 10, a: { w: 5, h: 3 } },
  { x: 4.5, y: 3.5, a: null },
];
const tileCases = [
  { x: 9.4, y: 10.2, a: null, rows: 19, cols: 21 },
  { x: 9.4, y: 10.2, a: { w: 5, h: 3 }, rows: 19, cols: 21 },
  { x: 0.2, y: 0.2, a: { w: 3, h: 3, dx: -2, dy: -2 }, rows: 19, cols: 21 },
  { x: 50, y: 50, a: null, rows: 19, cols: 21 },
  { x: NaN, y: 3, a: null, rows: 19, cols: 21 },
];

const units = [
  { id: 'allyA', tile: { row: 10, col: 4 }, x: 4.2, y: 10.1, depth: 3 },
  { id: 'allyA2', tile: { row: 10, col: 4 }, x: 4.6, y: 10.4, depth: 5 },
  { id: 'allyB', tile: { row: 9, col: 6 }, x: 6, y: 9, depth: 2 },
  { id: 'enemyNear', tile: null, x: 5.4, y: 10.2, body: { x: 540, top: 300, feet: 330, s: 40 }, depth: 1 },
  { id: 'enemyWalk', tile: null, x: 7.6, y: 9.2, body: { x: 760, top: 290, feet: 320, s: 40 }, depth: 4 },
  { id: 'enemyFly', tile: null, fly: true, x: 4.2, y: 10.1, body: { x: 420, top: 240, feet: 300, s: 40 }, depth: 6 },
  { id: 'boss', tile: null, x: 12, y: 5, body: { x: 1200, top: 260, feet: 340, s: 40, hw: 2.5 }, depth: 2, area: { x0: 9.5, x1: 14.5, y0: 3.5, y1: 6.5 } },
];

const grounds = [
  { row: 10, col: 4, x: 4.2, y: 10.1 },
  { row: 10, col: 4, x: 4.5, y: 10.5 },
  { row: 9, col: 6, x: 6, y: 9 },
  { row: 5, col: 12, x: 12, y: 5 },
  { row: 2, col: 2, x: 2, y: 2 },
  null,
];
const pointers = [
  { px: 540, py: 320 },
  { px: 10, py: 10 },
  { px: 1200, py: 300 },
  { px: 300, py: 250 },
];

function runPickOnTile() {
  return grounds.map((g) => {
    const u = P.pickOnTile(units, g);
    return u ? u.id : null;
  });
}
function runPickBattle() {
  const out = [];
  for (const g of grounds) for (const pt of pointers) {
    const u = P.pickBattle(units, g, pt.px, pt.py);
    out.push({ g: g ? g.row + ',' + g.col : null, px: pt.px, py: pt.py, id: u ? u.id : null });
  }
  return out;
}

const spec = { units, grounds, pointers, rectCases, tileCases };

add('pick.rect', rectCases.map((c) => {
  const R = P.hitRectAt(c.x, c.y, c.a);
  return R ? { x0: R.x0, x1: R.x1, y0: R.y0, y1: R.y1 } : null;
}), spec);
add('pick.tiles', tileCases.map((c) => P.hitTiles(c.x, c.y, c.a, c.rows, c.cols)), spec);
add('pick.onTile', runPickOnTile(), spec);
add('pick.battle', runPickBattle(), spec);

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
