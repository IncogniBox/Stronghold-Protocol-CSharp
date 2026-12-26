// tools/dump-vfx-materials.mjs
//
// public/js/render/vfx/materials.js 的基线：着色器家族（含回落）、材质编译（float / 颜色 / 纹理 + _ST / 第一 pass
// 的渲染状态 / 队列 / defs / key）、精简档与 fallbackLog。
// 用法：node tools/dump-vfx-materials.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxmaterials.dump.json');

const origError = console.error;
console.error = () => {};
const M = await import('../reference/app/public/js/render/vfx/materials.js');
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

const FAMILY_NAMES = [
  'Torappu/Particles/Additive', 'Torappu/Particles/Bloom/Opaque', 'Legacy Shaders/Particles/Alpha Blended',
  'Particles/Standard Unlit', 'Torappu/Particles/Dissolve/Dissolve AB Double',
  'Torappu/Particles/Dissolve/Dissolve(CustomData)', 'Torappu/Particles-L2D/Dissolve/Dissolve Add UVTween',
  'Torappu/Particles/Rim/Rim Tint (Add)', 'Torappu/Unknown/Shader', 'My Dissolve Thing', 'Mystery',
  '', null,
];

const MATS = [
  {
    name: 'm1', shader: 'Torappu/Particles/Additive', queue: 'Transparent',
    keywords: ['_WEIGHT_ON'],
    floats: { _Weight: 1, _Opacity: 0.5, _Bad: 'x' },
    colors: { _Color: [1, 0.5, 0.25], _Tint: [0.1, 0.2, 0.3, 0.4], _Odd: [1] },
    textures: { _MainTex: { tex: 'textures/abc', st: [2, 3, 0.5, 0.25] }, _Mask: { tex: 'builtin:white' }, _Disturb: { tex: 'textures/d' } },
    passes: [{ blend: ['One', 'OneMinusSrcAlpha', 'Zero', 'One'], blendOp: 'Add', zTest: 'Always', zWrite: 1, cull: 'Back', colorMask: 7 }],
  },
  {
    name: 'm2', shader: 'Torappu/Particles/Common',
    floats: { _HGCustomVertexStream: 1 },
    keywords: ['_EMISSION', '_HGCUSTOMVERTEXSTREAM_ON'],
    passes: [{ zTest: 'Disabled', zWrite: false, cull: 'Off' }],
  },
  {
    name: 'm3', shader: 'Particles/Standard Unlit', queue: 2500,
    colors: {}, textures: {},
  },
  {
    name: 'm4', shader: 'Torappu/Particles/Rim/Rim Tint (Add)', queue: 'Geometry',
    passes: [{ blend: ['SrcAlpha'], colorMask: 3.9 }],
  },
  {
    name: 'm5', shader: 'Something/Unknown', queue: 'Overlay',
    floats: { _HGCustomVertexStream: 0.6, _Weight: 0.4 },
    passes: [{ zTest: 'Nope', blend: ['Nope', 'One'], blendOp: '' }],
  },
  { name: 'm6' },
  { name: 42, shader: 7 },
  { name: 'm8', shader: 'Torappu/Particles/Additive', queue: 1234.5, passes: [] },
];

const familyOut = FAMILY_NAMES.map((n) => M.familyOf(n));
const matOut = [];
for (const m of MATS) {
  for (const lite of [false, true]) matOut.push({ lite, out: M.compileMaterial(m, { lite }) });
}
const out = { family: familyOut, materials: matOut, fallback: M.fallbackLog() };
const spec = { familyNames: FAMILY_NAMES, mats: MATS.map((m) => ({ m }) ) };
spec.mats = MATS.map((m) => ({ m }));

// lite 组合按 [false,true] 循环，spec 里也给出
spec.lites = [false, true];

add('vfxmaterials.run', out, spec);

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
