// tools/dump-vfx-tiles.mjs
//
// public/js/render/tiles.js 的纯逻辑切片：parseStage / gridSize / penRects / 深度键 / stripeSegments /
// deviceBoxOf / splitQuadGroups / sortQuadOrder / mixColor。
// 用法：node tools/dump-vfx-tiles.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxtiles.dump.json');
const T = await import('../reference/app/public/js/render/tiles.js');
const { PEN_RECT, parsePenRect } = await import('../reference/app/public/js/render/pen.js');
const penOf = (s) => [parsePenRect(s?.config?.enemy_place_rect) || { ...PEN_RECT }];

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

const mkRows = () => {
  const rows = [];
  for (let r = 0; r < 19; r++) {
    const a = Array(21).fill('#');
    for (let c = 2; c <= 17; c++) a[c] = 'r';
    if (r >= 14) for (let c = 7; c <= 13; c++) a[c] = 'f';
    rows.push(a);
  }
  // 高台簇 + 单个高台
  for (let r = 2; r <= 4; r++) for (let c = 2; c <= 4; c++) rows[r][c] = 'h';
  rows[8][9] = 'h'; rows[9][9] = 'h';
  rows[10][3] = 'X';
  rows[13][3] = 'a'; rows[13][4] = 'a'; rows[13][6] = 'b';
  rows[10][15] = 'i';
  rows[11][4] = 'z'; rows[11][6] = 'q'; rows[11][8] = 'w'; rows[11][10] = 'u';
  return rows.map((a) => a.join(''));
};

const ROWS = mkRows();
const LEGEND = {
  z: { tileKey: 'tile_grass' },
  q: { height: 'HIGH' },
  w: { tileKey: 'tile_mire' },
};
const STAGE1 = { rows: ROWS, tiles: LEGEND };
const ROWS2 = ROWS.slice();
ROWS2[1] = ROWS2[1].substring(0, 1) + 'ffff' + ROWS2[1].substring(5);
ROWS2[2] = ROWS2[2].substring(0, 1) + 'ffff' + ROWS2[2].substring(5);
ROWS2[3] = ROWS2[3].substring(0, 1) + 'ffff' + ROWS2[3].substring(5);
const STAGE2 = { rows: ROWS2, tiles: LEGEND, config: { enemy_place_rect: '((1,1),(3,4))' } };
const STAGE3 = { rows: ROWS, tiles: LEGEND, config: { enemy_place_rect: 'garbage' } };

const g1 = T.parseStage(STAGE1);
const g1b = T.parseStage(STAGE1, [4, 12], [0, 13]);
const g2 = T.parseStage(STAGE2);
const g3 = T.parseStage(STAGE3);

const QUADS = [
  { kind: 'block', row: 3, col: 2, order: 0 }, { kind: 'block', row: 3, col: 2, order: 1 },
  { kind: 'block', row: 3, col: 4, order: 0 }, { kind: 'block', row: 5, col: 1, order: 0 },
  { kind: 'low', row: 4, col: 3, order: 0 }, { kind: 'low', row: 2, col: 1, order: 0 },
  { kind: 'cliff', row: 2, col: 5, order: 0 }, { kind: 'cliff', row: 2, col: 2, order: 0 },
  { kind: 'plane', row: 0, col: 0, order: 0 },
];

const DEVICE_IDS = ['enemy_x_accrate_1', 'aclasert', 'achplat', 'blower', 'crate', 'plain', null, 0];

// 小型岛屿：只用于网格构建/投影（避免 dump 过大）
const ROWS_M = [];
for (let r = 0; r < 19; r++) {
  const a = Array(21).fill('#');
  if (r >= 4 && r <= 7) for (let c = 2; c <= 5; c++) a[c] = 'r';
  ROWS_M.push(a.join(''));
}
const STAGE_M = { rows: ROWS_M, tiles: {} };
const UV = {
  blank: [0.1, 0.2, 0.3, 0.4],
  road: [0.01, 0.02, 0.11, 0.12], road2: [0.13, 0.02, 0.23, 0.12], road3: [0.25, 0.02, 0.35, 0.12],
  roadN: [0.37, 0.02, 0.47, 0.12], roadN2: [0.49, 0.02, 0.59, 0.12],
  lowSide: [0.01, 0.5, 0.2, 0.6], cliff: [0.21, 0.5, 0.4, 0.6], margin: [0.41, 0.5, 0.6, 0.6],
  forbid: [0.61, 0.02, 0.71, 0.12], forbid2: [0.73, 0.02, 0.83, 0.12], forbidSide: [0.61, 0.5, 0.8, 0.6],
};

const gM = T.parseStage(STAGE_M);
const tileQuads = T.buildTileQuads(gM, UV);
const boxQuads = [];
T.boxQuads(boxQuads, UV, 3, 4, 0, 0.84, 0.74, 'road', 'lowSide');
T.boxQuads(boxQuads, UV, 2.2, 5.1, 0.3, 0.5, 0.2, 'cliff', 'cliff', { rot: 1, alpha: 0.75, kind: 'device', row: 5, col: 2 });

const meshQuads = tileQuads.concat(boxQuads);
const nq = meshQuads.length;
const mesh = {
  quads: meshQuads,
  pos: new Float32Array(nq * 8), uvq: new Float32Array(nq * 12), col: new Float32Array(nq * 16),
  idx: new Uint16Array(nq * 6), order: new Array(nq).fill(0), noSort: false,
  posBuf: { update() {} }, uvqBuf: { update() {} }, colBuf: { update() {} }, idxBuf: { update() {} },
};
const cam = {
  tx: 4,
  project: (x, y, z, p) => { p.x = x * 100 + y * 3; p.y = -y * 50 - z * 20; p.s = 30 + y; p.depth = 6 + y * 0.2 - z; },
};
const light = { fogNear: 3, fogFar: 12, lcx: 10, lcy: 7, lrx: 12, lry: 9 };
T.projectMesh(cam, mesh, light, { x: 0, y: 0, s: 0, depth: 0 });
const plane = T.buildPlaneQuads(gM, 5);

const outs = {
  stages: [g1, g1b, g2, g3],
  pens: [penOf(STAGE1), penOf(STAGE2), penOf(STAGE3)],
  stripes: [
    T.stripeSegments(2, 3),
    T.stripeSegments(2, 3, 0.1, 0.3),
    T.stripeSegments(0, 0, 0.25, 0.2),
  ],
  depth: [
    T.rowDepthKey({ depthOf: (x, y, z) => y * 0.5 }, 4),
    T.boxDepthKey({ depthOf: (x, y, z) => y * 0.5 }, 4),
    T.ROW_KEY,
  ],
  devices: DEVICE_IDS.map((k) => T.deviceBoxOf(k)),
  deviceBox: T.DEVICE_BOX,
  split: (() => {
    const s = T.splitQuadGroups(QUADS);
    return { ground: s.ground, rows: [...s.rows.entries()] };
  })(),
  sorts: [
    (() => { const o = QUADS.map((_, i) => i); T.sortQuadOrder(o, QUADS, 3); return o; })(),
    (() => { const o = QUADS.map((_, i) => i); T.sortQuadOrder(o, QUADS, -2); return o; })(),
  ],
  mix: [T.mixColor(0x102030, 0xffeedd, 0.5), T.mixColor(0x000000, 0xffffff, 1.5), T.mixColor(0xff0000, 0x00ff00, -1)],
  penRect: [parsePenRect('((1,2),(3,4))'), parsePenRect('x'), parsePenRect('((4,4),(1,1))'), parsePenRect('((1.5,2),(3,4))')],
  mesh: {
    tileQuads,
    boxQuads,
    planeCount: plane.length,
    pos: [...mesh.pos], uvq: [...mesh.uvq], col: [...mesh.col], idx: [...mesh.idx], order: [...mesh.order],
  },
};

const SPEC = {
  stages: [STAGE1, STAGE2, STAGE3],
  quads: QUADS,
  deviceIds: DEVICE_IDS,
  penRectCases: ['((1,2),(3,4))', 'x', '((4,4),(1,1))', '((1.5,2),(3,4))'],
  stageMesh: STAGE_M, uv: UV, light,
};
const checks = [{ name: 'vxtiles', out: canon(outs), spec: SPEC }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
