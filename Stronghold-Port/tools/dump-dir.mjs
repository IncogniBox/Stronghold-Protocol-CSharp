// dir.js 的对拍基线：覆盖合法/非法朝向、大小写、旧版标量朝向、偏移旋转、局部序与比较。
// 用法：node tools/dump-dir.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import * as D from '../reference/app/server/sim/dir.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/dir.dump.json');

const rawDirs = ['UP', 'RIGHT', 'DOWN', 'LEFT', 'up', ' Right ', 'LEFT ', 'junk', '', null, undefined,
  'RIGHT', 'UP', 'DOWN', 'LEFT'];
const fallbacks = ['RIGHT', 'UP', 'junk', null];

const dirs = ['UP', 'RIGHT', 'DOWN', 'LEFT', 'up', ' left ', 'junk', null, undefined];

const cells = [];
for (let dr = -3; dr <= 3; dr++) for (let dc = -3; dc <= 3; dc++) cells.push([dr, dc]);

const dirDump = {
  DIRS: D.DIRS,
  DEFAULT_DIR: D.DEFAULT_DIR,
  isDir: rawDirs.map((d) => ({ d, out: D.isDir(d) })),
  normDir: rawDirs.map((d) => ({ d, fallback: 'RIGHT', out: D.normDir(d) })),
  normDirFallback: fallbacks.map((f) => ({ f, out: D.normDir('junk', f) })),
  normDirNum: [-3, -1, -0.5, 0, 0.5, 1, 3, NaN, Infinity, -Infinity].map((n) => ({ n: String(n), out: D.normDir(n) })),
  dirVec: dirs.map((d) => ({ d, out: D.dirVec(d) })),
  rotate: dirs.flatMap((d) => cells.map(([dr, dc]) => ({ d, dr, dc, out: D.rotateOffset(dr, dc, d) }))),
  toLocal: dirs.flatMap((d) => cells.map(([ar, ac]) => ({ d, ar, ac, out: D.toLocal(ar, ac, d) }))),
  hSign: dirs.map((d) => ({ d, out: D.hSign(d) })),
  mirror: dirs.map((d) => ({ d, out: D.mirrorDir(d) })),
  opposite: dirs.map((d) => ({ d, out: D.oppositeDir(d) })),
  perpendicular: dirs.flatMap((a) => dirs.map((b) => ({ a, b, out: D.perpendicular(a, b) }))),
  fromDelta: cells.map(([r, c]) => ({ r, c, out: D.dirFromDelta(r, c) })),
  fromDeltaFallback: cells.map(([r, c]) => ({ r, c, out: D.dirFromDelta(r * 0, c * 0, 'UP') })),
  offsetTile: dirs.flatMap((d) => cells.map(([dr, dc]) => ({ d, dr, dc, out: D.offsetTile(5, 7, dr, dc, d) }))),
  frontOf: dirs.flatMap((d) => [-2, -1, 0, 1, 2].map((k) => ({ d, k, out: D.frontOf(5, 7, d, k) }))),
  localOrder: dirs.flatMap((d) => cells.map(([r, c]) => ({ d, r, c, out: D.localOrder(r, c, d) }))),
  localBefore: [
    { a: [0, 0], b: [0, 1], out: D.localBefore([0, 0], [0, 1]) },
    { a: [0, 1], b: [0, 0], out: D.localBefore([0, 1], [0, 0]) },
    { a: [1, 0], b: [0, 9], out: D.localBefore([1, 0], [0, 9]) },
    { a: [-1, 5], b: [-1, 5], out: D.localBefore([-1, 5], [-1, 5]) },
    { a: [3, 3], b: null, out: D.localBefore([3, 3], null) },
  ],
};

// undefined / NaN 不能直接进 JSON：把特殊值转成可比较的字符串标记
function sanitize(v) {
  if (v === undefined) return '__undef';
  if (typeof v === 'number' && Number.isNaN(v)) return '__nan';
  if (typeof v === 'number' && !Number.isFinite(v)) return v > 0 ? '__inf' : '__ninf';
  if (Array.isArray(v)) return v.map(sanitize);
  if (v && typeof v === 'object') { const o = {}; for (const k of Object.keys(v)) o[k] = sanitize(v[k]); return o; }
  return v;
}

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify(sanitize(dirDump)), 'utf8');
console.log('wrote', OUT);
