// tools/dump-vfx-prepfield.mjs
//
// public/js/render/prepfield.js 的纯逻辑：bossPrepField / mirrorDir / tilesToDisp / leaderStand / 常量。
// 0.4：普通整备是 IDENTITY，boss 场固定 row − 7、R 侧 col → 20 − col，不再有布局参数。
// 用法：node tools/dump-vfx-prepfield.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxprepfield.dump.json');
const P = await import('../reference/app/public/js/render/prepfield.js');
const { hitTiles } = await import('../reference/app/public/js/render/pick.js');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (v instanceof Map) return canon([...v.entries()]);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const uniqSorted = (xs) => [...new Set(xs)].sort((a, b) => a - b);
const range = (a, b) => Array.from({ length: b - a + 1 }, (_, i) => a + i);

const pairs = (rows, cols) => {
  const out = [];
  for (const r of rows) for (const c of cols) out.push([r, c]);
  return out;
};
const PROBES = {
  disp: pairs(uniqSorted(range(-1, 13)), uniqSorted(range(-1, 22))),
  board: pairs(uniqSorted(range(-1, 13)), uniqSorted(range(-1, 22))),
};

const DIRS = ['LEFT', 'RIGHT', 'UP', 'DOWN', 'left', 'Up', 'LEFTDOWN', '', null, 7];

const CASES = [];
for (const kind of ['boss', 'normal']) {
  for (const side of ['L', 'R']) {
    CASES.push({ kind, side });
  }
}

const xfOf = (c) => (c.kind === 'boss' ? P.bossPrepField(c.side) : P.IDENTITY);

const CASE_OUT = CASES.map((c) => {
  const xf = xfOf(c);
  return {
    kind: xf.kind,
    side: xf.side,
    mirror: xf.mirror,
    disp: PROBES.disp.map(([r, k]) => { const d = xf.toDisp(r, k); return [d.row, d.col]; }),
    board: PROBES.board.map(([r, k]) => { const d = xf.toBoard(r, k); return d ? [d.row, d.col] : null; }),
    dirs: DIRS.map((d) => [xf.dirToDisp(d), xf.dirToBoard(d)]),
  };
});

// ---- tilesToDisp ----
const TILES = [
  [6, 0], [7, 0], [7, 3], [7, 9], [8, 4], [9, 0], [12, 10], [13, 0], [14, 0],
  [5, 20], [0, 0], { row: 7, col: 3 }, { row: 6, col: 1 }, [7.5, 0], ['a', 1], [1],
];
const TILE_CASES = [
  { kind: 'boss', side: 'L', tiles: TILES },
  { kind: 'boss', side: 'R', tiles: TILES },
  { kind: 'normal', side: 'L', tiles: TILES },
  { kind: 'normal', side: 'R', tiles: TILES },
  { kind: 'boss', side: 'L', tiles: null },
];
const TILE_OUT = TILE_CASES.map((c) => {
  const xf = xfOf(c);
  return P.tilesToDisp(xf, c.tiles).map(([r, k]) => [r, k]);
});

// ---- leaderStand ----
const AREAS = { big: { w: 3, h: 2 }, wide: { w: 60, h: 1, dx: 0, dy: 0 }, pt: null };
const hitAreaOf = (k) => {
  if (k === 'throws') throw new Error('unknown enemy');
  return AREAS[k] ?? null;
};
const hitTilesOf = (x, y, a) => hitTiles(x, y, a);

const LEADER_CASES = [
  {
    list: [
      null,
      { enemyKey: 'a' },
      { boss: false, enemyKey: 'a', start: [1, 1] },
      { boss: true, enemyKey: 'a', start: [9, 1] },
      { boss: true, enemyKey: 'pt', start: [2, 3] },
    ],
  },
  {
    list: [
      { boss: true, enemyKey: 'big', start: [1, 2] },
      { boss: true, enemyKey: 'pt', start: [3, 4] },
    ],
  },
  {
    list: [{ boss: true, enemyKey: 'wide', start: [6, 20] }],
  },
  {
    list: [{ boss: 1, enemyKey: 'throws', start: [0, 0] }],
  },
  {
    list: [
      { boss: true, enemyKey: 'big', start: [8, 3] },
      { boss: true, enemyKey: 'big', start: [2, 3] },
    ],
  },
  { list: [] },
  { list: null },
  {
    list: [
      { boss: true, enemyKey: 7, start: [1, 1] },
      { boss: true, enemyKey: 'pt', start: [1.5, 1] },
      { boss: true, enemyKey: 'pt', start: [1] },
      { boss: true, enemyKey: 'pt', start: [-1, 0] },
      { boss: true, enemyKey: 'pt', start: [0, 21] },
      { boss: true, enemyKey: 'pt', start: [0, 20] },
    ],
  },
];
const LEADER_OUT = LEADER_CASES.map((c) => {
  const r = P.leaderStand(c.list, hitAreaOf, hitTilesOf);
  return r === null ? null : { entry: r.entry, row: r.row, col: r.col, tiles: r.tiles };
});

const outs = {
  BOSS_ROW_SHIFT: P.BOSS_ROW_SHIFT,
  MAX_COL: P.MAX_COL,
  BOSS_DISP_MAX_ROW: P.BOSS_DISP_MAX_ROW,
  IDENTITY: { kind: P.IDENTITY.kind, side: P.IDENTITY.side, mirror: P.IDENTITY.mirror },
  cases: CASE_OUT,
  tiles: TILE_OUT,
  leaders: LEADER_OUT,
};

const checks = [{
  name: 'vxprepfield', out: canon(outs),
  spec: { probes: PROBES, dirs: DIRS, cases: CASES, tileCases: TILE_CASES, areas: AREAS, leaderCases: LEADER_CASES },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
