// tools/dump-fxlocks.mjs
//
// public/js/render/fx/locks.js 的数值基线：准星跟随/留在最后位置、LOCK_T 超时、射击者消失、
// held lock 在技能期间不老化、开火/炮弹落地释放、最近锁选择与 48 个上限。
// 用法：node tools/dump-fxlocks.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/fxlocks.dump.json');

const origError = console.error;
console.error = () => {};
const C = await import('../reference/app/public/js/render/projection.js');
const LK = await import('../reference/app/public/js/render/fx/locks.js');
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

const proto = LK.FxLocks.prototype;
const camSpec = { tx: 5, ty: 10, tz: 0, tilt: 30, dist: 16, scale: 64, cx: 960, cy: 540 };
const cam = new C.Camera(camSpec);

const mkSprite = () => ({
  position: { x: 0, y: 0, set(x, y) { this.x = x; this.y = y; } },
  scale: { x: 0, y: 0, set(x, y) { this.x = x; this.y = y; } },
  anchor: { set() {} }, rotation: 0, alpha: 0, tint: 0, visible: false, texture: null, blendMode: 0,
  destroy() {},
});
class FakeSprite { constructor(tex) { Object.assign(this, mkSprite()); this.texture = tex; } }

function mkFx() {
  const fake = Object.create(proto);
  Object.assign(fake, {
    ctx: { cam: () => cam, view: () => null },
    P: { Sprite: FakeSprite, BLEND_MODES: { ADD: 1 } },
    tex: { reticle: { name: 'reticle' }, glow: { name: 'glow' } },
    projLayer: { addChild() {} },
    locks: [], lockFree: [], views: new Map(),
    _p: { x: 0, y: 0, s: 0, depth: 0 },
    _ts() { return 2; },
    _viewOf(id) { return this.views.get(id) || null; },
    _freeLock(L) { L.ring.visible = L.core.visible = false; L.view = null; this.lockFree.push(L); },
  });
  return fake;
}

const view = (id, x, y, head = 1.2, flags = 0) => ({
  id, x, y, z: 0, hover: 0, _headTiles: head, destroyed: false, alive: true, flags,
});
const snap = (L) => ({
  id: L.id, t: L.t, idle: L.idle, max: L.max, out: L.out, x: L.x, y: L.y, z: L.z,
  ring: [L.ring.position.x, L.ring.position.y, L.ring.rotation, L.ring.scale.x, L.ring.alpha],
  core: [L.core.position.x, L.core.position.y, L.core.scale.x, L.core.alpha],
});

const frames = [];
const misc = {};

{
  const fx = mkFx();
  const v = view(2, 5, 10, 1.2);
  const s = view(1, 3, 8, 1.5);
  fx.views.set(1, s);
  proto._lock.call(fx, v, s.id, 5, 10, 0, false);
  for (let f = 0; f < 12; f++) {
    if (f === 4) { v.x = 6; v.y = 11; }
    proto._updateLocks.call(fx, 0.05);
    frames.push({ follow: fx.locks.map(snap), count: fx.locks.length });
  }
}
{
  const fx = mkFx();
  const v = view(2, 5, 10, 1.2);
  const s = view(1, 3, 8, 1.5);
  fx.views.set(1, s);
  proto._lock.call(fx, v, s.id, 5, 10, 0, false);
  for (let f = 0; f < 20; f++) {
    if (f === 2) fx.views.delete(1);
    proto._updateLocks.call(fx, 0.05);
    frames.push({ lost: fx.locks.map(snap), count: fx.locks.length });
  }
}
{
  const fx = mkFx();
  const v = view(2, 5, 10, 1.2);
  const s = view(1, 3, 8, 1.5, 16);
  fx.views.set(1, s);
  proto._lock.call(fx, v, s.id, 5, 10, 0, true);
  for (let f = 0; f < 18; f++) {
    if (f === 8) s.flags = 0;
    proto._updateLocks.call(fx, 0.05);
    frames.push({ hold: fx.locks.map(snap), count: fx.locks.length });
  }
}
{
  const fx = mkFx();
  const s = view(1, 3, 8, 1.5);
  fx.views.set(1, s);
  const A = proto._lock.call(fx, null, s.id, 5, 5, 0, false);
  const B = proto._lock.call(fx, null, s.id, 7, 5, 0, false);
  B.shell = true;
  const near = proto._nearestLock.call(fx, s.id, 6.2, 5, 3, false);
  const nearFree = proto._nearestLock.call(fx, s.id, 6.2, 5, 3, true);
  proto._releaseLock.call(fx, A);
  const afterRelease = proto._nearestLock.call(fx, s.id, 5, 5, 3, false);
  misc.nearest = {
    near: near ? [near.x, near.y] : null,
    nearFree: nearFree ? [nearFree.x, nearFree.y] : null,
    afterRelease: afterRelease ? [afterRelease.x, afterRelease.y] : null,
    aOut: A.out, bOut: B.out,
  };
  proto._touchLocks.call(fx, s.id);
  misc.touchedIdle = fx.locks.map((L) => L.idle);
  for (let i = 0; i < 50; i++) proto._lock.call(fx, null, s.id, i, 1, 0, false);
  proto._updateLocks.call(fx, 0.02);
  misc.capCount = fx.locks.length;
  misc.freeCount = fx.lockFree.length;
}

add('fxlocks.update', { cam: camSpec, frames, misc }, { cam: camSpec });

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
