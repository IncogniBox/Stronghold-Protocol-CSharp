// tools/dump-vfx-boardatlas.mjs
//
// public/js/render/board3d/atlas.js 的纯数据与 UV 数学：SOURCES / SURFACES / cleanSurface / resolveUvTable /
// surfaceUV / sideRect / tintRgb。用法：node tools/dump-vfx-boardatlas.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxboardatlas.dump.json');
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

const RAW = {};
for (const [k, v] of Object.entries(A.SURFACES)) RAW[k] = { ...v };

const CLEAN_CASES = [
  null,
  [],
  'x',
  5,
  { src: 'D', rect: [0, 0, 256, 256] },
  { src: 'D', rect: [0, 0, 3, 256] },
  { src: 'D', rect: [0, 0, 256, 256], rot: 90, flipX: 1 },
  { src: 'D', rect: [0, 0, 256, 256], rot: 45, flipX: 0 },
  { src: 'D', rect: [0, 0, 256, 256], rot: '90' },
  { src: 'nope', rect: [0, 0, 256, 256] },
  { src: 'D', rect: [2000, 0, 256, 256] },
  { src: 'D', rect: ['0', '256', '256', '256'] },
  { src: 'D', rect: [0, 0, 256, 256], tint: '#FF8000' },
  { src: 'D', rect: [0, 0, 256, 256], tint: '#ff80' },
  { src: 'D', rect: [0, 0, 256, 256], tint: 5 },
  { src: 'D', rect: [0, 0, 256, 256], flipX: [] },
  { src: 'D', rect: [0, 0, 256, 256], flipX: 0 },
  { src: 'D', rect: ['x', 0, 256, 256] },
  { src: 'common', rect: [1000, 0, 24, 24] },
  { src: 5, rect: [0, 0, 256, 256] },
  { src: 'D', rect: [0, 0, -256, 256] },
  { src: 'D', rect: [0, 0, 256, 256], rot: 270, tint: '#00ff00' },
];
const CLEAN_OUT = CLEAN_CASES.map((v) => A.cleanSurface(v));

const OVERRIDES = {
  concrete: { src: 'D', rect: [0, 0, 512, 512], tint: '#00ff00' },
  bad: { src: 'D', rect: [0, 0, 1, 1] },
  extra: { src: 'common', rect: [2, 2, 100, 100], rot: 180 },
};
const TABLE_CASES = [
  { tiles: null, sources: null },
  { tiles: {}, sources: null },
  { tiles: { board3d: OVERRIDES }, sources: null },
  { tiles: { board3d: { concrete: { src: 'D', rect: [0, 0, 512, 512] } } }, sources: { D: { w: 1024, h: 1024 } } },
  { tiles: { board3d: null }, sources: { D: { w: 4096, h: 4096 } } },
];
const TABLE_OUT = TABLE_CASES.map((c) => A.resolveUvTable(c.tiles, c.sources));

const FLIP_SURFACE = A.cleanSurface({ src: 'D', rect: [256, 512, 256, 256], flipX: true, rot: 270 });
const UV_CASES = [
  ['concrete', null, 2],
  ['concrete', [0, 0, 1, 0.5], 2],
  ['concrete', [0.25, 0.25, 0.75, 0.75], 0],
  ['crateTop', null, 2],
  ['goldSide', null, 1000],
  ['hatch', [0, 0, 1, 1], 2],
  ['flipSurf', null, 2],
  ['flipSurf', [0.1, 0.2, 0.9, 0.6], 8],
];
const UV_OUT = UV_CASES.map(([key, sub, inset]) => {
  const s = key === 'flipSurf' ? FLIP_SURFACE : A.resolveUvTable(null)[key];
  return A.surfaceUV(s, sub, inset);
});

const SIDE_CASES = [
  ['goldSide', 1, 1],
  ['goldSide', 2, 1],
  ['goldSide', 0.5, 2],
  ['graySide', 1, 0.01],
  ['benchRail', 4, 1],
  ['benchRail', 0, 1],
  ['restPanel', 1, 3],
];
const SIDE_OUT = SIDE_CASES.map(([key, w, h]) => A.sideRect(A.resolveUvTable(null)[key], w, h));

const TINT_CASES = ['#ff8000', '#000000', '#FFFFFF', 'red', null, '#ff80', 16777215, '#00ff7f'];
const TINT_OUT = TINT_CASES.map((h) => A.tintRgb(h));

const outs = {
  SOURCES: A.SOURCES,
  SURFACES: RAW,
  cleans: CLEAN_OUT,
  tables: TABLE_OUT,
  uvs: UV_OUT,
  sides: SIDE_OUT,
  tints: TINT_OUT,
};

const checks = [{
  name: 'vxboardatlas', out: canon(outs),
  spec: { cleanCases: CLEAN_CASES, tableCases: TABLE_CASES, uvCases: UV_CASES, flipSurface: { src: 'D', rect: [256, 512, 256, 256], flipX: true, rot: 270 }, sideCases: SIDE_CASES, tintCases: TINT_CASES },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
