// tools/dump-style.mjs
//
// public/js/render/style.js 的常量基线：地形高度、字形材质、调色板、品质/框色、命中染色、
// 投射物表现、状态图标、伤害字体、活性源石线性色、单位尺寸。
// C# 侧的 Style 表必须逐项一致。
// 用法：node tools/dump-style.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/style.dump.json');

const origError = console.error;
console.error = () => {};
const S = await import('../reference/app/public/js/render/style.js');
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

add('style.tables', {
  TILE_H: S.TILE_H,
  GLYPH: S.GLYPH,
  TILEKEY_GLYPH: S.TILEKEY_GLYPH,
  COLORS: S.COLORS,
  TIER_COLORS: S.TIER_COLORS,
  ENEMY_FRAME: S.ENEMY_FRAME,
  HIT_TINT: S.HIT_TINT,
}, {});

const projCase = S.PROJ;
add('style.proj', projCase, projCase);

const statusCase = {
  table: S.STATUS_ICON,
  keys: [
    'stun', 'freeze', 'cold', 'stealth', 'shield', 'fragile', 'artsFragile', 'sleep', 'invulnerable', 'silence',
    'slow', 'sluggish', 'bind', 'groundbind', 'fear', 'tremble', 'weaken', 'levitate', 'taunt', 'defDown',
    'resDown', 'aspdDown', 'disarm', 'burn', 'burnBurst', 'neural', 'neuralBurst', 'necrosis', 'apoptosis',
    'substitute', 'healFree', 'refraction',
    'ab:frost', 'reed2:scorch', 'skill:shotst_shred', 'ab:refraction', 'foo:bar:baz', 'weird:down', 'weird:downX',
    'x:sleepy', 'y:invulnerable', 'z:levitating', 'q:electrified', '',
  ].map((k) => [k, S.statusIconKey(k)]),
  suppressed: [
    ['ab:refraction', ['silence'], S.statusIconSuppressed('ab:refraction', ['silence'])],
    ['ab:refraction', ['stun'], S.statusIconSuppressed('ab:refraction', ['stun'])],
    ['refraction', ['silence', 'stun'], S.statusIconSuppressed('refraction', ['silence', 'stun'])],
    ['ab:refraction', null, S.statusIconSuppressed('ab:refraction', null)],
    ['stun', ['silence'], S.statusIconSuppressed('stun', ['silence'])],
  ],
};
add('style.status', statusCase, statusCase);

const dmgCase = {
  table: S.DMG_STYLE,
  keys: ['phys', 'arts', 'true', 'heal', 'burn', 'neural', 'necrosis', 'apoptosis', 'erosion', 'element', 'other', '']
    .map((t) => [t, S.dmgStyleKey(t)]),
};
add('style.dmg', dmgCase, dmgCase);

const srgbIn = [0, 0.0031308, 0.0031309, 0.05, 0.1, 0.3, 0.46, 0.5, 0.78, 1, 1.2, -0.1];
const originiumCase = {
  table: S.ORIGINIUM,
  srgb: srgbIn.map((v) => S.linearToSrgb255(v)),
  hex: [S.linearToHex(S.ORIGINIUM.base), S.linearToHex(S.ORIGINIUM.crust), S.linearToHex(S.ORIGINIUM.vein),
    S.linearToHex(S.ORIGINIUM.spec)],
};
add('style.originium', originiumCase, { srgbIn });

const unitCase = S.UNIT;
add('style.unit', unitCase, unitCase);

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
