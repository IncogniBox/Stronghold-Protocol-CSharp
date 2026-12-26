// tools/dump-vfx-tier.mjs
//
// public/js/render/vfx/tier.js 的基线：设置值 × 是否可用 × 触摸设备 → 实际档位。
// 用法：node tools/dump-vfx-tier.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxtier.dump.json');

const origError = console.error;
console.error = () => {};
const T = await import('../reference/app/public/js/render/vfx/tier.js');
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

const cases = [];
for (const value of ['auto', 'off', 'lite', 'full', 'weird', '', null])
  for (const available of [true, false])
    for (const touch of [true, false])
      cases.push({ value, available, touch, out: T.resolveOfficialFx(value, available, touch) });

const checks = [];
checks.push({ name: 'vfxtier.run', out: canon({ cases, list: T.OFFICIAL_FX }), spec: { cases: cases.map((c) => [c.value, c.available, c.touch]) } });

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
