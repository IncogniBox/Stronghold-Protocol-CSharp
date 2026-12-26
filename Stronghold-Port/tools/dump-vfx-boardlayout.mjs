// tools/dump-vfx-boardlayout.mjs
//
// public/js/render/board3d/layout.js 的纯几何：areaFor / unionAreas / classifyStage / heightOf / buildBoard /
// tube / stageDevices / objToBoard / boxProjectUV。
// 用法：node tools/dump-vfx-boardlayout.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { createHash } from 'node:crypto';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxboardlayout.dump.json');
const L3 = await import('../reference/app/public/js/render/board3d/layout.js');
const A = await import('../reference/app/public/js/render/board3d/atlas.js');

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
const sha = (arr) => createHash('sha256').update(Buffer.from(arr.buffer, arr.byteOffset, arr.byteLength)).digest('hex');
const meshOut = (m) => ({
  vc: m.vertexCount, tc: m.triangleCount, i32: m.index instanceof Uint32Array,
  pos: m.position.length, nrm: m.normal.length, uv: m.uv.length, col: m.color.length, idx: m.index.length,
  dpos: sha(m.position), dnrm: sha(m.normal), duv: sha(m.uv), dcol: sha(m.color), didx: sha(m.index),
});

// ---- 合成关卡（19×21）：覆盖全部字形 / 图例回退 / 围栏 / 高台连通 / 装置 ----
const W = 21, H = 19;
const g = Array.from({ length: H }, () => Array.from({ length: W }, () => '.'));
const put = (r, c, ch) => { if (r >= 0 && r < H && c >= 0 && c < W) g[r][c] = ch; };
const rowStr = (r, ch, c0, c1) => { for (let c = c0; c <= c1; c++) put(r, c, ch); };
// 普通带：道路 / 条纹 / 地板 / 预览 / 栅栏 / 门 / 升降台 / 地形
rowStr(9, 'r', 2, 10);
rowStr(10, 'R', 2, 6);
rowStr(10, 'f', 7, 8);
rowStr(10, 'p', 9, 10);
rowStr(11, 'b', 2, 4);
put(11, 5, 'S'); put(11, 6, 'E');
put(11, 7, 'I'); put(11, 8, 'O');
put(11, 9, 'm'); put(11, 10, 'g');
rowStr(12, 'i', 2, 4);
put(12, 5, 'd'); put(12, 6, 'd');
rowStr(12, 7, 8, 'r');
// 整备行（7/8）与 boss 整备（0/1）
rowStr(7, 'a', 0, 9);
rowStr(8, 'A', 4, 8);
rowStr(0, 'a', 0, 4);
rowStr(1, 'A', 5, 8);
// 高台 h：横条（L/M/R）、竖条、单块
rowStr(3, 'h', 2, 4);
put(4, 2, 'h'); put(5, 2, 'h');
put(4, 6, 'h');
// 禁行 / 分隔 / 经验图例回退
rowStr(2, '#', 0, 3);
put(2, 12, 'X'); put(2, 17, 'X');
put(13, 6, 'X');
put(9, 13, 'z');           // legend: tile_road
put(9, 14, 'w');           // legend: height HIGH
put(9, 15, 'q');           // legend: {} → R
// 预览 pen 区（14..18 × 6..14）
for (let r = 14; r <= 18; r++) for (let c = 6; c <= 14; c++) put(r, c, (r + c) % 3 === 0 ? 'p' : 'f');
const rows = g.map((row) => row.join(''));

const legend = {
  z: { tileKey: 'tile_road' },
  w: { height: 'HIGH' },
  q: {},
};
const devices = [
  { role: 'crate', pos: [9, 2], key: 'k1', alias: 'a1', dir: 'LEFT', rangeTiles: [[9, 3], [9, 4]] },
  { role: 'platform', pos: [10, 4], dir: 'UP' },
  { role: 'mound', pos: [11, 3], dir: 'bogus' },
  { role: 'blower', pos: [12, 2], dir: 'DOWN', active: false },
  { role: 'turret', pos: [12, 3], hidden: true },
  { role: 'waterPlatform', pos: [12, 4], active: true },
  { role: 'bush', pos: [9, 6] },
  { role: 'sealedFloor', pos: [9, 7], key: '' },
  { role: 'nope', pos: [9, 8] },
  { role: 'crate', pos: [30, 2] },
  { role: 'crate', pos: [9.5, 2] },
  { role: 'crate' },
  null,
  { role: 'crate', pos: [2, 12] },   // X 墙（不 drawn）→ 掉
];

const stage = { rows, tiles: legend, devices };
const KINDS = ['normal', 'unite', 'boss', 'bossPrep', 'hidden', 'all'];

const AREAS = Object.fromEntries(KINDS.map((k) => [k, L3.areaFor(k).map((r) => ({ r0: r.r0, r1: r.r1, c0: r.c0, c1: r.c1 }))]));
const AREA_OBJ = Object.fromEntries(KINDS.map((k) => [k, L3.areaFor(k)]));

const areaNormal = L3.areaFor('normal');
const areaAll = L3.areaFor('all');
const UNIONS = [
  L3.unionAreas(areaNormal, areaAll),
  L3.unionAreas(areaAll, null, L3.areaFor('boss')),
  L3.unionAreas(),
].map((s) => s.map((r) => ({ r0: r.r0, r1: r.r1, c0: r.c0, c1: r.c1 })));

// ---- classifyStage ----
const tileOut = (t) => {
  const o = {
    r: t.r, c: t.c, glyph: t.glyph, content: t.content, inArea: t.inArea, drawn: t.drawn,
    h: t.h, raised: t.raised, tint: t.tint, surf: t.surf, rot: t.rot, flipX: t.flipX,
  };
  if (t.glass !== undefined) o.glass = t.glass;
  if (t.side !== undefined) o.side = t.side;
  if (t.sideTint !== undefined) o.sideTint = t.sideTint;
  if (t.panels !== undefined) o.panels = t.panels;
  return o;
};
const CLASS_CASES = [
  { stage, area: null },
  { stage, area: areaNormal },
  { stage, area: areaAll },
];
const CLASS_OUT = CLASS_CASES.map((c) => {
  const grid = L3.classifyStage(c.stage, c.area);
  return grid.map((row) => row.map(tileOut));
});
const HEIGHT_OUT = CLASS_CASES.map((c) => {
  const grid = L3.classifyStage(c.stage, c.area);
  const out = [];
  for (const [r, k] of [[-1, 0], [0, 0], [2, 12], [3, 3], [9, 2], [14, 6], [18, 20], [19, 0]]) out.push(L3.heightOf(grid, r, k));
  return out;
});

// ---- buildBoard ----
const woodUv = A.resolveUvTable(null).concrete;
const BUILD_CASES = [
  { stage, opts: {} },
  { stage, opts: { area: L3.areaFor('normal') } },
  { stage, opts: { devices: false } },
  { stage, opts: { platformMesh: true } },
  { stage, opts: { area: L3.areaFor('all') } },
];
const BUILD_OUT = BUILD_CASES.map((c) => {
  const b = L3.buildBoard(c.stage, c.opts);
  const opts = {};
  if (c.opts.area) opts.area = c.opts.area.map((r) => ({ r0: r.r0, r1: r.r1, c0: r.c0, c1: r.c1 }));
  if (c.opts.devices === false) opts.devices = false;
  if (c.opts.platformMesh) opts.platformMesh = true;
  return {
    opts,
    gates: b.gates.map((x) => ({ r: x.r, c: x.c, kind: x.kind, z: x.z })),
    devices: b.devices.map((d) => ({ kind: d.kind, r: d.r, c: d.c, dir: d.dir, z0: d.z0, key: d.key, alias: d.alias, rangeTiles: d.rangeTiles })),
    terrain: b.terrain,
    edges: b.edges.map((e) => ({ r: e.r, c: e.c, dir: e.dir, z: e.z })),
    buckets: Object.fromEntries(Object.entries(b.buckets).map(([k, m]) => [k, meshOut(m)])),
    bounds: b.bounds,
    stats: b.stats,
    gridSig: b.grid.map((row) => row.map((t) => `${t.r},${t.c},${t.glyph},${t.drawn ? 1 : 0},${bits(t.h)},${t.surf},${t.rot},${t.flipX ? 1 : 0},${t.side || ''}`).join('|')).join(';'),
  };
});

// ---- tube ----
const TUBE_CASES = [
  [[0, 0, 0], [1, 0, 0], 0.05, 8],
  [[0.5, 0.5, 0.2], [0.5, 1.5, 0.2], 0.032, 8],
  [[0, 0, 0], [0.3, 0.4, 0.5], 0.1, 4],
  [[1, 1, 1], [1, 1, 1], 0.2, 8],
];
const TUBE_OUT = TUBE_CASES.map(([a, b, rad, seg]) => {
  const geom = new L3.Geom();
  L3.tube(geom, a, b, rad, seg);
  return meshOut(geom.finish());
});

// ---- stageDevices ----
const grid0 = L3.classifyStage(stage);
const DEVICE_OUT = [
  L3.stageDevices(stage, grid0),
  L3.stageDevices({ devices: 'x' }, grid0),
  L3.stageDevices({}, null),
].map((list) => list.map((d) => ({ kind: d.kind, r: d.r, c: d.c, dir: d.dir, z0: d.z0, key: d.key, alias: d.alias, rangeTiles: d.rangeTiles })));

// ---- objToBoard / boxProjectUV ----
const objPos = new Float32Array([0, 0, 0, 1, 0, 0, 1, 1, 2, 0, 1, 2]);
const objNrm = new Float32Array([0, 0, 1, 0, 0, 1, 1, 0, 0, 1, 0, 0]);
const obj = { position: objPos, normal: objNrm };
const obj2 = L3.objToBoard(obj, 2);
const objPlain = L3.objToBoard({ position: objPos }, 1);
const OBJ_OUT = [obj2, objPlain].map((m) => ({
  pos: sha(m.position), nrm: m.normal ? sha(m.normal) : null,
  plen: m.position.length, nlen: m.normal ? m.normal.length : null,
}));
const uvTable = A.resolveUvTable(null);
const BOX_OUT = [obj2, objPlain].map((m) => {
  const r = L3.boxProjectUV(m, uvTable.concrete, uvTable.graySide);
  return { duv: sha(r.uv), uvc: r.uv.length, bounds: r.bounds };
});

const outs = {
  constants: {
    CLIFF: L3.CLIFF, BEVEL: L3.BEVEL, BASIN: L3.BASIN, RAISED_FOOT: L3.RAISED_FOOT, PANEL: L3.PANEL,
    AREAS: L3.AREAS, DEVICE_H: L3.DEVICE_H,
  },
  areas: [AREAS],
  unions: UNIONS,
  classifies: CLASS_OUT,
  heights: HEIGHT_OUT,
  builds: BUILD_OUT,
  tubes: TUBE_OUT,
  devices: DEVICE_OUT,
  obj: OBJ_OUT,
  box: BOX_OUT,
};

const checks = [{
  name: 'vxboardlayout', out: canon(outs),
  spec: {
    stage,
    classCases: CLASS_CASES.map((c) => ({ area: c.area })),
    buildCases: BUILD_OUT.map((b, i) => ({ opts: b.opts })),
    tubeCases: TUBE_CASES,
    objCases: [{ position: Array.from(objPos), normal: Array.from(objNrm), s: 2 }, { position: Array.from(objPos), normal: null, s: 1 }],
    boxKeys: ['concrete', 'graySide'],
  },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
