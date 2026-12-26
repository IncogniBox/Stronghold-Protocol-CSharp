// tools/dump-vfx-textures.mjs
//
// public/js/render/textures.js 的纯数据：图集单元/材质顺序、状态键、元素环、HUD 圆盘、环帧索引、重部署标签样式。
// ringArc 依赖 hudRings 的画布，这里按源码公式复算索引。
// 用法：node tools/dump-vfx-textures.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxtextures.dump.json');
const T = await import('../reference/app/public/js/render/textures.js');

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
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const ringIndex = (frac) => {
  const f = frac > 1 ? 1 : frac > 0 ? frac : 0;
  let k = Math.round(f * T.RING_STEPS);
  if (k === 0 && f > 0) k = 1;
  return k;
};
const FRACS = [0, 0.001, 1 / 48, 0.5, 0.51, 0.99, 1, 1.5, -0.2, 0.020833];

const outs = {
  CELL: T.CELL, GUTTER: T.GUTTER,
  materials: T.MATERIALS,
  statusKeys: T.STATUS_KEYS,
  RING_STEPS: T.RING_STEPS,
  elementRing: T.ELEMENT_RING,
  HUD_DISC: T.HUD_DISC,
  downLabelStyle: T.DOWN_LABEL_STYLE,
  ring: FRACS.map(ringIndex),
};

const checks = [{ name: 'vxtextures', out: canon(outs), spec: { fracs: FRACS } }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
