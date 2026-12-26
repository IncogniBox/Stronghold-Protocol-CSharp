// tools/dump-fallbacklayout.mjs
//
// ui/fallbackField.js 的简化视图几何对拍：layout / tilePos / benchShape / handPos / tempPos / penView 的摆法与
// penCell 样式 / 预览偏移 / unitArt 的解析链选择。这些是 createFallbackView 里的内部函数，这里按源码原样抄出。
// 用法：node tools/dump-fallbacklayout.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { GEO } from '../reference/app/shared/constants.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/fallbacklayout.dump.json');

const benchShape = (g) => {
  const rows = Array.isArray(g?.HAND_ROWS) && g.HAND_ROWS.length ? g.HAND_ROWS.length : 1;
  return { rows, cols: Number.isInteger(g?.HAND_COLS) && g.HAND_COLS > 0 ? g.HAND_COLS : (g?.HAND_SIZE || GEO.HAND_SIZE) };
};

const layout = ({ w, h, rem, r0, r1, c0, c1, prep, hasTemp, geo }) => {
  const cols = c1 - c0 + 1;
  const bench = benchShape(geo);
  const rows = r1 - r0 + 1 + (prep ? 0.6 + bench.rows * 1.12 + (hasTemp ? 1.3 : 0) : 0);
  const top0 = rem * 2.0;
  const bottom0 = h - rem * (prep ? 3.3 : 1.1);
  const availW = w * (prep ? 0.58 : 0.8);
  const availH = Math.max(rem, bottom0 - top0);
  const tile = Math.max(24, Math.floor(Math.min(availW / cols, availH / rows)));
  const bw = tile * cols;
  const bh = tile * rows;
  const left = Math.round(w * (prep ? 0.44 : 0.5) - bw / 2);
  const top = Math.round(top0 + (availH - bh) / 2);
  return { tile, left, top, cols, rows: r1 - r0 + 1, bw, bh };
};

const tilePos = (L, r1, c0, row, col) => ({ x: (col - c0) * L.tile, y: (r1 - row) * L.tile });
const handPos = (L, boardRows, idx, geo) => {
  const { rows, cols } = benchShape(geo);
  const r = Math.min(rows - 1, Math.floor(idx / cols));
  return { x: (idx % cols) * L.tile, y: (boardRows + 0.6 + r * 1.12) * L.tile };
};
const tempPos = (L, boardRows, idx, geo) => {
  const { rows } = benchShape(geo);
  return { x: idx * L.tile, y: (boardRows + 0.6 + rows * 1.12 + 0.5) * L.tile };
};
const penLayout = ({ w, h, rem, r0, r1, c0, c1 }) => {
  const cols = c1 - c0 + 1;
  const rows = r1 - r0 + 1;
  const top0 = rem * 1.3;
  const tile = Math.max(28, Math.floor(Math.min((w * 0.62) / cols, (h - top0 - rem * 0.5) / rows)));
  const bw = tile * cols;
  const left = Math.round(w / 2 - bw / 2);
  const top = Math.round(top0 + (h - top0 - rem * 0.5 - tile * rows) / 2);
  return { tile, left, top, bw, cols, rows, height: tile * rows };
};
const penCell = (r0, r1, c0, r, c) => {
  const gate = c === c0 && (r === r1 || r === r0 + 1);
  return gate ? 'gate' : r === r0 + 2 ? 'void' : 'floor';
};
const penOffset = (slot) => {
  const off = [[0, 0], [-0.22, 0.14], [0.22, 0.14], [-0.2, -0.16], [0.2, -0.16]];
  const o = off[slot % off.length];
  return { x: o[0], y: o[1] };
};
const unitArtKind = (hasAssets, info) => {
  const id = info?.avatar || info?.defId;
  if (!hasAssets || !id) return null;
  if (info.side === 'enemy' || String(id).startsWith('enemy_')) return 'enemy';
  if (String(id).startsWith('token_')) return 'token';
  return 'avatar';
};

const GEO_DEFAULT = {};
const GEO_TWO = { HAND_ROWS: [7, 8], HAND_COLS: 8, HAND_SIZE: 16 };
const GEO_SIZE_ONLY = { HAND_SIZE: 12 };

const LAYOUTS = [
  { w: 1920, h: 1080, rem: 100, r0: 0, r1: 11, c0: 2, c1: 19, prep: false, hasTemp: false, geo: GEO_DEFAULT },
  { w: 1920, h: 1080, rem: 100, r0: 0, r1: 11, c0: 2, c1: 19, prep: true, hasTemp: false, geo: GEO_DEFAULT },
  { w: 1920, h: 1080, rem: 100, r0: 0, r1: 11, c0: 2, c1: 19, prep: true, hasTemp: true, geo: GEO_DEFAULT },
  { w: 1920, h: 1080, rem: 100, r0: 0, r1: 11, c0: 2, c1: 19, prep: true, hasTemp: true, geo: GEO_TWO },
  { w: 1280, h: 720, rem: 80, r0: 0, r1: 11, c0: 2, c1: 19, prep: true, hasTemp: false, geo: GEO_SIZE_ONLY },
  { w: 360, h: 240, rem: 60, r0: 0, r1: 11, c0: 2, c1: 19, prep: true, hasTemp: true, geo: GEO_DEFAULT },
  { w: 1, h: 1, rem: 100, r0: 0, r1: 20, c0: 0, c1: 18, prep: false, hasTemp: false, geo: null },
  { w: 3840, h: 2160, rem: 140, r0: 3, r1: 18, c0: 0, c1: 19, prep: false, hasTemp: false, geo: GEO_TWO },
];
const HAND = [[0, 12, GEO_DEFAULT], [5, 12, GEO_DEFAULT], [9, 12, GEO_DEFAULT], [10, 12, GEO_DEFAULT], [15, 12, GEO_TWO], [16, 12, GEO_TWO], [9, 6, GEO_SIZE_ONLY], [0, 6, GEO_TWO]];
const TEMP = [[0, 12, GEO_DEFAULT], [3, 12, GEO_DEFAULT], [3, 12, GEO_TWO], [9, 6, GEO_TWO]];
const TILEPOS = [[0, 2, 0, 2], [11, 2, 0, 9], [11, 2, 11, 19], [5, 0, 3, 4], [12, 0, 0, 0]];
const PENS = [
  { w: 1920, h: 1080, rem: 100, r0: 14, r1: 18, c0: 7, c1: 13 },
  { w: 1280, h: 720, rem: 80, r0: 14, r1: 18, c0: 7, c1: 13 },
  { w: 360, h: 240, rem: 60, r0: 14, r1: 18, c0: 7, c1: 13 },
  { w: 1920, h: 1080, rem: 100, r0: 0, r1: 3, c0: 0, c1: 2 },
];
const PEN_CELLS = [
  [14, 18, 7, 18, 7], [14, 18, 7, 15, 7], [14, 18, 7, 16, 7], [14, 18, 7, 17, 7],
  [14, 18, 7, 18, 8], [14, 18, 7, 15, 8], [14, 18, 7, 16, 8],
];
const SLOTS = [0, 1, 2, 3, 4, 5, 9, 10];
const UNITS = [
  [true, null], [false, { avatar: 'x' }], [true, {}], [true, { defId: 'enemy_1' }],
  [true, { avatar: 'enemy_2', side: 'ally' }], [true, { side: 'enemy', defId: 'x' }],
  [true, { avatar: 'token_1' }], [true, { avatar: 'char_1' }], [true, { avatar: 5 }],
  [true, { defId: 'token_2' }], [true, { avatar: 'x', defId: 'token_3' }],
];

const L = layout(LAYOUTS[1]);
const outs = {
  layouts: LAYOUTS.map(layout),
  tiles: TILEPOS.map(([r1, c0, row, col]) => tilePos(L, r1, c0, row, col)),
  hands: HAND.map(([idx, boardRows, geo]) => handPos(L, boardRows, idx, geo)),
  temps: TEMP.map(([idx, boardRows, geo]) => tempPos(L, boardRows, idx, geo)),
  pens: PENS.map(penLayout),
  cells: PEN_CELLS.map(([r0, r1, c0, r, c]) => penCell(r0, r1, c0, r, c)),
  offsets: SLOTS.map(penOffset),
  units: UNITS.map(([ok, info]) => unitArtKind(ok, info)),
};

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

const checks = [{
  name: 'fallbacklayout',
  spec: { layouts: LAYOUTS, tiles: TILEPOS, hands: HAND, temps: TEMP, pens: PENS, cells: PEN_CELLS, slots: SLOTS, units: UNITS },
  out: canon(outs),
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
