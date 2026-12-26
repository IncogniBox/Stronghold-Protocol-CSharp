// tools/dump-vfx-yuwall.mjs
//
// public/js/render/vfx/yuwall.js 的纯逻辑基线：火墙控制器识别、有限战场矩形、逐格排布（root / 可见片 / 端头）。
// 用法：node tools/dump-vfx-yuwall.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxyuwall.dump.json');

const Y = await import('../reference/app/public/js/render/vfx/yuwall.js');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (typeof v === 'function') return '"fn"';
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).filter((k) => k !== 'raw' && v[k] !== undefined).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const checks = [];
const add = (name, out, spec) => checks.push({ name, out: canon(out), spec });

add('vfxwall.consts', { source: Y.YU_WALL_SOURCE }, {});

const KEYS = ['yu_skill3_range_01_source', 'YU_SKILL3_RANGE_01_SOURCE', 'yu_skill3_range_01_source_nian_12',
  'yu_skill3_range_01_sourcex', 'yu_skill3_range_01', '', null, 5, 'yu_skill3_range_01_source_'];
// 0.4 的 playOn 只认 `lc(key) === YU_WALL_SOURCE`（没有 isYuWallSource 导出，也没有时装变体）
const isWallSource = (key) => (typeof key === 'string' ? key.toLowerCase() : null) === Y.YU_WALL_SOURCE;
add('vfxwall.source', { cases: KEYS.map((k) => isWallSource(k)) }, { keys: KEYS });

const RECTS = [
  { r0: 2.2, r1: 8.8, c0: 1.1, c1: 12.9 },
  { r0: -3, r1: 30, c0: -1, c1: 40 },
  { r0: 8, r1: 3, c0: 1, c1: 5 },
  { r0: 2, r1: 3, c0: 9, c1: 5 },
  { r0: 2, r1: 3, c0: 9 },
  {},
  null,
];
add('vfxwall.rect', { cases: RECTS.map((r) => Y.wallRect(r)) }, { rects: RECTS });

const CFG = {
  _offset: 0.4, _effectWhenHorizontal: 'YuHoriz', _effectVerticalWhenAtWorldLeft: 'YuVertLeft',
  _effectVerticalWhenAtWorldRight: 'YuVertRight', _effectEdgeWhenHorizontalLeft: 'YuEdgeL',
  _effectEdgeWhenHorizontalRight: 'YuEdgeR', _effectEdgeWhenVerticalWorldLeftDown: 'YuDownL',
  _effectEdgeWhenVerticalWorldLeftUp: 'YuUpL', _effectEdgeWhenVerticalWorldRightDown: 'YuDownR',
  _effectEdgeWhenVerticalWorldRightUp: 'YuUpR',
};
const RECT = { r0: 2, r1: 4, c0: 3, c1: 6 };
const CASES = [
  { label: 'h-right', v: { x: 4, y: 3, dir: 'RIGHT' }, rect: RECT, cfg: CFG, cameraX: 10 },
  { label: 'h-up', v: { x: 4.4, y: 3.6, dir: 'UP' }, rect: RECT, cfg: CFG, cameraX: 10 },
  { label: 'h-down', v: { x: 4, y: 3, dir: 'DOWN' }, rect: RECT, cfg: CFG, cameraX: 10 },
  { label: 'v-left', v: { x: 4, y: 3, dir: 'LEFT' }, rect: RECT, cfg: CFG, cameraX: 10 },
  { label: 'v-right', v: { x: 4, y: 3 }, rect: RECT, cfg: CFG, cameraX: 2 },
  { label: 'outside', v: { x: 12, y: 3, dir: 'UP' }, rect: RECT, cfg: CFG, cameraX: 10 },
  { label: 'no-offset', v: { x: 4, y: 3, dir: 'RIGHT' }, rect: RECT, cfg: { _effectWhenHorizontal: 'h' }, cameraX: 10 },
  { label: 'bad-rect', v: { x: 4, y: 3, dir: 'RIGHT' }, rect: null, cfg: CFG, cameraX: 10 },
];
add('vfxwall.layout', {
  cases: CASES.map((c) => ({ label: c.label, out: Y.yuWallLayout(c.v, c.rect, c.cfg, c.cameraX) })),
}, { cases: CASES });

mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'checks', checks.length);
