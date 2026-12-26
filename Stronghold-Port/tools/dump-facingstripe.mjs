// tools/dump-facingstripe.mjs
//
// public/js/ui/facingWheel.js 的 stripePolys 对拍：范围格的屏幕多边形 → SVG points（偏移 + 一位小数）。
// 取格几何的 tileScreen 用假函数注入。
// 用法：node tools/dump-facingstripe.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/facingstripe.dump.json');
const SRC = readFileSync(resolve(ROOT, 'reference/app/public/js/ui/facingWheel.js'), 'utf8');

const grab = (name) => {
  const key = 'function ' + name + '(';
  const at = SRC.indexOf(key);
  if (at < 0) throw new Error('missing ' + name);
  let i = at + key.length - 1, depth = 0;
  for (; i < SRC.length; i++) {
    if (SRC[i] === '(') depth++;
    else if (SRC[i] === ')' && --depth === 0) { i++; break; }
  }
  const open = SRC.indexOf('{', i);
  let d2 = 0;
  for (let j = open; j < SRC.length; j++) {
    if (SRC[j] === '{') d2++;
    else if (SRC[j] === '}' && --d2 === 0) return SRC.slice(at, j + 1);
  }
  throw new Error('unbalanced ' + name);
};
const SP = new Function('tileScreen', grab('stripePolys') + '\nreturn stripePolys;')((view, r, c) => view(r, c));

const TILE = (r, c) => {
  if (r === 9 || c === 9) return null;
  if (r === 1 && c === 1) return { x: 0, y: 0, s: 0 };
  const x = c * 10.25, y = r * -7.5;
  return { x, y, s: 10, poly: [[x - 5, y + 5], [x + 5, y + 5], [x + 5, y - 5], [x - 5, y - 5]] };
};
const TILES = [[[0, 0]], [[0, 0], [1, 2]], [[9, 0], [0, 9]], [[1, 1]], [], [[2, 3], [2, 4], [3, 4]]];
const OFFS = [[0, 0], [3.3, -2.7], [-100, 50]];

const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return JSON.stringify(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const outs = [];
for (const t of TILES) for (const [ox, oy] of OFFS) outs.push(SP(TILE, t, ox, oy));

const checks = [{ name: 'facingstripe', out: canon(outs), spec: { tiles: TILES, offs: OFFS,
  tileFn: 'rows 0..3 cols 0..4 → x=c*10.25, y=r*-7.5, poly ±5；9 行 / 9 列没有几何' } }];
mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
