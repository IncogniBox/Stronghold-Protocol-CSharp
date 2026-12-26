// tools/dump-fxkinds.mjs
//
// public/js/render/fx/kinds.js 的逐位基线：FX_KINDS 表、fxSpec（含关键字猜测 / 元素与法术配色 / phase 静默）、
// tilesAround、wallTiles（0.4 已删 installSilentPhases，phase 静默固定 bombed/warning）。
// 用法：node tools/dump-fxkinds.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/fxkinds.dump.json');

const origError = console.error;
console.error = () => {};
const F = await import('../reference/app/public/js/render/fx/kinds.js');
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

const specs = [
  ['blast', {}], ['zone', {}], ['heal', {}], ['summon', {}], ['noneKind', {}],
  ['someHealingAura', {}], ['shieldWard', {}], ['summonWave', {}], ['boomNova', {}], ['buffUp', {}],
  ['targetLock', {}], ['teleportSwap', {}], ['stealthHide', {}], ['knockBack', {}], ['sonicRing', {}],
  ['totallyUnknown', {}],
  ['burst', { element: 'burn' }], ['burst', { element: 'neural' }], ['burst', { element: 'apoptosis' }],
  ['zone', { element: 'erosion' }], ['blast', { element: 'necrosis' }], ['heal', { element: 'burn' }],
  ['blast', { dmgType: 'arts' }], ['blast', { kind: 'magicX' }], ['zone', { dmgType: 'arts' }],
  ['phase', { kind: 'bombed' }], ['phase', { kind: 'warning' }], ['phase', { kind: 'other' }],
];

const tileCases = [
  { x: 9.4, y: 10.6, r: 1, tiles: undefined },
  { x: 9.4, y: 10.6, r: 1, tiles: 'box' },
  { x: 0.2, y: 0.2, r: 2.4, tiles: undefined },
  { x: 9, y: 9, r: 99, tiles: 'box' },
  { x: 9, y: 9, r: 0, tiles: undefined },
  { x: 3, y: 4, r: 0, tiles: [[1, 2], [3, 4], [5.5, 6], ['x', 1], [7, 8], null] },
  { x: 3, y: 4, r: 0, tiles: 'disc' },
];
const wallCases = [
  { x: 9.2, y: 10.4, axis: 'row', rect: null },
  { x: 9.2, y: 10.4, axis: 'col', rect: null },
  { x: 9.2, y: 10.4, axis: 'row', rect: { r0: 9, r1: 12, c0: 2, c1: 8 } },
  { x: 9.2, y: 10.4, axis: 'col', rect: { r0: 9, r1: 12, c0: 2, c1: 8 } },
  { x: 30.4, y: 2.2, axis: 'row', rect: null },
  { x: NaN, y: 2, axis: 'row', rect: null },
];

const specsOut = specs.map(([k, extra]) => ({ k, extra, spec: F.fxSpec(k, extra) }));
const tilesOut = tileCases.map((c) => F.tilesAround(c.x, c.y, c.r, c.tiles));
const wallsOut = wallCases.map((c) => F.wallTiles(c.x, c.y, c.axis, c.rect));
// 全表：FX_KINDS 的每个 kind 都过一遍 fxSpec（此前只驱动了 5 个真实 kind）
const allKinds = {};
for (const k of Object.keys(F.FX_KINDS)) allKinds[k] = F.fxSpec(k);

add('fxkinds.table', F.FX_KINDS, {});
add('fxkinds.specs', specsOut, { specs });
add('fxkinds.tiles', tilesOut, { tileCases });
add('fxkinds.all', allKinds, {});
add('fxkinds.walls', wallsOut, { wallCases });

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
