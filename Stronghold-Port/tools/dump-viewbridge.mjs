// tools/dump-viewbridge.mjs
//
// public/js/ui/facingWheel.js 的视图桥对拍：setPieceDir / syncPieceDirs / showRange（+ FACING_STYLE）。
// 用法：node tools/dump-viewbridge.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/viewbridge.dump.json');
const FW = readFileSync(resolve(ROOT, 'reference/app/public/js/ui/facingWheel.js'), 'utf8');
const FJ = readFileSync(resolve(ROOT, 'reference/app/public/js/ui/facing.js'), 'utf8');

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
const line = (src, prefix) => src.split('\n').find((l) => l.startsWith(prefix));
const env = {};
env.DIRS = ['UP', 'RIGHT', 'DOWN', 'LEFT'];
env.DEFAULT_DIR = 'RIGHT';
env.normDir = new Function('DIRS', 'DEFAULT_DIR', grab(FJ, 'normDir') + '\nreturn normDir;')(env.DIRS, env.DEFAULT_DIR);
env.rotateOffset = new Function('DIRS', 'DEFAULT_DIR', 'normDir',
  grab(FJ, 'rotateOffset') + '\nreturn rotateOffset;')(env.DIRS, env.DEFAULT_DIR, env.normDir);
env.rangeTiles = new Function('DIRS', 'DEFAULT_DIR', 'normDir', 'rotateOffset', 'GEO',
  grab(FJ, 'rangeTiles') + '\nreturn rangeTiles;')(env.DIRS, env.DEFAULT_DIR, env.normDir, env.rotateOffset,
  { CANVAS_ROWS: 8, CANVAS_COLS: 12 });
env.FACING_STYLE = new Function(line(FW, 'export const FACING_STYLE').replace('export ', '') + '\nreturn FACING_STYLE;')();
const RE = new Function('normDir', 'rangeTiles', 'DIRS', 'DEFAULT_DIR',
  [line(FW, 'const rawOf ='), line(FW, 'export const FACING_STYLE').replace('export ', ''),
    grab(FW, 'setPieceDir'), grab(FW, 'syncPieceDirs'), grab(FW, 'showRange'),
    'return { setPieceDir, syncPieceDirs, showRange, FACING_STYLE };'].join('\n'))(
  env.normDir, env.rangeTiles, env.DIRS, env.DEFAULT_DIR);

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

// ---- setPieceDir -----------------------------------------------------------------------------------------------------
function dirCase({ view, uid, dir }) {
  const calls = [];
  const raw = {};
  if (view === 'rec') raw.setPieceDir = (id, d) => calls.push([id, d]);
  if (view === 'throw') raw.setPieceDir = () => { throw new Error('x'); };
  if (view === 'views' || view === 'viewNoDir' || view === 'viewsUndef') {
    raw.debug = {
      views: {
        get: (k) => (view === 'viewsUndef' ? undefined
          : { setDir: view === 'views' ? ((d) => calls.push([k, d])) : undefined }),
      },
    };
  }
  const wrapped = { raw: { setPieceDir: (id, d) => calls.push([id, d]) } };
  const v = view === 'null' ? null : view === 'wrapped' ? wrapped : raw;
  const ret = RE.setPieceDir(v, uid, dir);
  return { calls, ret: ret === undefined ? null : ret };
}
const DIR_CASES = [
  { view: 'rec', uid: 7, dir: 'UP' },
  { view: 'rec', uid: 7, dir: 'left' },
  { view: 'rec', uid: 7, dir: null },
  { view: 'throw', uid: 7, dir: 'UP' },
  { view: 'wrapped', uid: 7, dir: 'DOWN' },
  { view: 'views', uid: 7, dir: 'up' },
  { view: 'viewNoDir', uid: 7, dir: 'UP' },
  { view: 'viewsUndef', uid: 7, dir: 'UP' },
  { view: 'rec', uid: '7', dir: 'UP' },
  { view: 'rec', uid: 7.5, dir: 'UP' },
  { view: 'rec', uid: null, dir: 'UP' },
  { view: 'null', uid: 7, dir: 'UP' },
];

// ---- syncPieceDirs ---------------------------------------------------------------------------------------------------
const PRIV = {
  p1: {
    board: [{ uid: 1, dir: 'LEFT' }, { uid: 2 }, { uid: 3, dir: 'UP' }, null, 'x'],
    hand: [{ uid: 4, kind: 'item' }, { uid: 5 }],
    temp: [{ uid: 6, dir: 'UP' }, { uid: '7' }],
  },
  p2: { board: 'x', hand: null, temp: [{ uid: 9, kind: 'item' }] },
  p3: { board: [{ uid: 1, dir: 'DOWN' }] },
};
const SYNC_CASES = [
  { view: 'rec', priv: 'p1', skip: 3 },
  { view: 'rec', priv: 'p1', skip: null },
  { view: 'rec', priv: 'p2', skip: 3 },
  { view: 'rec', priv: 'p3', skip: null },
  { view: 'rec', priv: null, skip: 3 },
  { view: 'null', priv: 'p1', skip: 3 },
];
function syncCase({ view, priv, skip }) {
  const calls = [];
  const raw = { setPieceDir: (id, d) => calls.push([id, d]) };
  RE.syncPieceDirs(view === 'null' ? null : raw, PRIV[priv] ?? null, skip);
  return { calls };
}

// ---- showRange -------------------------------------------------------------------------------------------------------
const GRID = [[0, 0], [0, 1], [1, 0]];
const RANGE_CASES = [
  { view: 'rec', grid: 'g', dir: 'UP', row: 2, col: 3 },
  { view: 'rec', grid: 'g', dir: null, row: 2, col: 3 },
  { view: 'rec', grid: 'g', dir: 'left', row: 1, col: 1 },
  { view: 'rec', grid: null, dir: 'UP', row: 2, col: 3 },
  { view: 'throw', grid: 'g', dir: 'DOWN', row: 0, col: 0 },
  { view: 'noHL', grid: 'g', dir: 'UP', row: 2, col: 3 },
  { view: 'null', grid: 'g', dir: 'UP', row: 2, col: 3 },
  { view: 'wrapped', grid: 'g', dir: 'UP', row: 2, col: 3 },
];
function rangeCase({ view, grid, dir, row, col }) {
  const calls = [];
  const raw = { highlightTiles: (tiles, style) => calls.push([tiles, style]) };
  if (view === 'throw') raw.highlightTiles = () => { throw new Error('x'); };
  const v = view === 'rec' || view === 'throw' ? raw : view === 'wrapped' ? { raw } : view === 'noHL' ? {} : null;
  const ret = RE.showRange(v, grid === 'g' ? GRID : null, row, col, dir);
  return { calls, ret };
}

const checks = [
  { name: 'setpiecedir', out: canon(DIR_CASES.map(dirCase)), spec: { cases: DIR_CASES } },
  { name: 'syncpiecedirs', out: canon(SYNC_CASES.map(syncCase)), spec: { cases: SYNC_CASES, privs: PRIV } },
  { name: 'showrange', out: canon(RANGE_CASES.map(rangeCase)), spec: { cases: RANGE_CASES, grid: GRID } },
];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks.reduce((n, c) => n + c.out.length, 0));
