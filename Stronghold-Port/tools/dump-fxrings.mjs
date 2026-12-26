// tools/dump-fxrings.mjs
//
// public/js/render/fx/rings.js 的数值基线：地面环（普通 / in / pulse）的半径、缩放、透明度与寿命，
// 80 个上限，以及技能光环的淡入淡出与地面压扁尺寸、六边形旋转。只替换 PIXI 精灵，驱动真实原型方法。
// 用法：node tools/dump-fxrings.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/fxrings.dump.json');

const origError = console.error;
console.error = () => {};
const C = await import('../reference/app/public/js/render/projection.js');
const RG = await import('../reference/app/public/js/render/fx/rings.js');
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

const proto = RG.FxRings.prototype;
const camSpec = { tx: 5, ty: 10, tz: 0, tilt: 30, dist: 16, scale: 64, cx: 960, cy: 540 };
const cam = new C.Camera(camSpec);

const mkSprite = () => ({
  position: { x: 0, y: 0, set(x, y) { this.x = x; this.y = y; } },
  scale: { x: 0, y: 0, set(x, y) { this.x = x; this.y = y; } },
  anchor: { set() {} }, rotation: 0, alpha: 0, tint: 0, visible: false, texture: null, blendMode: 0,
  destroy() {},
});
const mkContainer = () => ({
  alpha: 0, position: { x: 0, y: 0, set(x, y) { this.x = x; this.y = y; } },
  scale: { x: 0, y: 0, set(x, y) { this.x = x; this.y = y; } },
  addChild() {}, destroy() {},
});
class FakeSprite { constructor(tex) { Object.assign(this, mkSprite()); this.texture = tex; } }

function mkFx() {
  const fake = Object.create(proto);
  Object.assign(fake, {
    ctx: { cam: () => cam, layers: { groundFx: { addChild() {} } } },
    P: { Sprite: FakeSprite, Container: function () { return mkContainer(); }, BLEND_MODES: { ADD: 1 } },
    tex: { ring: { name: 'ring' }, hex: { name: 'hex' }, soft: { name: 'soft' } },
    rings: [], ringFree: [], auras: new Map(),
    _p: { x: 0, y: 0, s: 0, depth: 0 }, _q: { x: 0, y: 0, s: 0, depth: 0 }, _g: { x: 0, y: 0, s: 0, depth: 0 },
    rich: false,
    _onGround() {},
    particle() {}, burst() {},
    _room() { return false; }, _o() { return {}; },
  });
  return fake;
}

const ringFrames = [];
const auraFrames = [];

{
  const fx = mkFx();
  proto.ring.call(fx, 5, 10, 0, 0.2, 1.5, 0xff0000, 0.4, 'ring', null);
  proto.ring.call(fx, 6, 11, 0.2, 0.1, 1.1, 0xff00ff, 0.3, 'ring', 'in');
  proto.ring.call(fx, 4, 9, 0, 0.4, 1.0, 0x00ff00, 0.5, 'ring', 'pulse');
  for (let f = 0; f < 14; f++) {
    proto._updateRings.call(fx, 0.05);
    ringFrames.push({
      rings: fx.rings.map((r) => ({
        x: r.sp.position.x, y: r.sp.position.y, sx: r.sp.scale.x, sy: r.sp.scale.y,
        a: r.sp.alpha, vis: r.sp.visible, t: r.t, dur: r.dur, mode: r.mode,
      })),
      count: fx.rings.length,
    });
  }
}

{
  // 80 个上限
  const fx = mkFx();
  for (let i = 0; i < 85; i++) proto.ring.call(fx, 1, 1, 0, 0, 1, 0xffffff, 99, 'ring', null);
  proto._updateRings.call(fx, 0.05);
  ringFrames.push({ overflow: fx.rings.length, maxRingCount: 85 });
}

{
  // 光环：开启 → 淡入 → 关闭 → 淡出
  const fx = mkFx();
  const v = { id: 7, x: 5, y: 10, z: 0, hover: 0, _headTiles: 1.2, destroyed: false, alive: true };
  proto._aura.call(fx, v, true);
  for (let f = 0; f < 15; f++) {
    proto._updateAuras.call(fx, 0.05);
    const a = fx.auras.get(7);
    auraFrames.push(a ? {
      t: a.t, alpha: a.sp.alpha, x: a.sp.position.x, y: a.sp.position.y,
      sx: a.sp.scale.x, sy: a.sp.scale.y, rot: a.hex.rotation, ha: a.hex.alpha, da: a.disc.alpha,
    } : null);
  }
  proto._aura.call(fx, v, false);
  for (let f = 0; f < 6; f++) {
    proto._updateAuras.call(fx, 0.05);
    const a = fx.auras.get(7);
    auraFrames.push(a ? {
      t: a.t, alpha: a.sp.alpha, x: a.sp.position.x, y: a.sp.position.y,
      sx: a.sp.scale.x, sy: a.sp.scale.y, rot: a.hex.rotation, ha: a.hex.alpha, da: a.disc.alpha,
    } : null);
  }
  // 弹药技能没有常驻光环
  const ammo = { id: 8, x: 3, y: 3, z: 0, hover: 0, _headTiles: 1.2, info: { ammoSkill: true } };
  proto._aura.call(fx, ammo, true);
  proto._updateAuras.call(fx, 0.05);
  auraFrames.push({ ammoAuras: fx.auras.size });
}

add('fxrings.update', { cam: camSpec, ringFrames, auraFrames }, { cam: camSpec });

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
