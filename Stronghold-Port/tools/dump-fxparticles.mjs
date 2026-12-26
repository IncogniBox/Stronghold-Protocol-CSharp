// tools/dump-fxparticles.mjs
//
// public/js/render/fx/particles.js 的数值基线：粒子物理（阻力/重力/缩放/透明度/淡入/自旋）、
// burst（low 画质减半）、_mote、_puff（余烬/烟交替）、画质×负载的粒子上限与回收。
// Math.random 换成固定序列，C# 用同一序列复算。
// 用法：node tools/dump-fxparticles.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/fxparticles.dump.json');

const origError = console.error;
console.error = () => {};
const PT = await import('../reference/app/public/js/render/fx/particles.js');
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

const proto = PT.FxParticles.prototype;
const RANDOMS = [0.1, 0.9, 0.35, 0.7, 0.55, 0.2, 0.85, 0.42];
let ri = 0;
Math.random = () => RANDOMS[ri++ % RANDOMS.length];

const mkSprite = () => ({
  position: { x: 0, y: 0, set(x, y) { this.x = x; this.y = y; } },
  scale: { x: 0, y: 0, set(x, y) { this.x = x; this.y = y; } },
  anchor: { set() {} }, rotation: 0, alpha: 0, tint: 0, visible: false, texture: null,
});
class FakeSprite { constructor(tex) { Object.assign(this, mkSprite()); this.texture = tex; } }

function mkFx(quality, load) {
  const fake = Object.create(proto);
  Object.assign(fake, {
    ctx: {
      settings: { quality }, loadLevel: () => load, timeScale: () => 2,
      layers: {}, heightAt: () => 0,
    },
    P: { Sprite: FakeSprite },
    tex: { dot: { n: 'dot' }, spark: { n: 'spark' }, smoke: { n: 'smoke' } },
    addPc: { addChild() {} }, normPc: { addChild() {} },
    parts: [], freeAdd: [], freeNorm: [], _po: {},
  });
  return fake;
}

const snap = (p) => ({
  x: p.x, y: p.y, vx: p.vx, vy: p.vy, life: p.life, max: p.max,
  sx: p.sp.scale.x, sy: p.sp.scale.y, a: p.sp.alpha, rot: p.sp.rotation,
  tex: p.sp.texture ? p.sp.texture.n : null, add: p.add,
});

const frames = [];
const misc = {};

{
  const fx = mkFx('high', 0);
  proto.particle.call(fx, 'dot', 100, 200, {
    tint: 0xff0000, vx: 30, vy: -40, g: 120, drag: 1.5, life: 0.6, s0: 0.4, s1: 0.1, sx: 1.5, a0: 1, a1: 0, spin: 4, fadeIn: 0.1,
  });
  for (let f = 0; f < 20; f++) {
    proto._updateParticles.call(fx, 0.05);
    frames.push({ basic: fx.parts.map(snap), count: fx.parts.length });
  }
}
{
  const fx = mkFx('high', 0);
  proto.burst.call(fx, 200, 300, 64, 6, 0xffaa00, { speed: 1.8, up: 0.5, g: 2, life: 0.4, size: 0.6, tex: 'dot' });
  for (let f = 0; f < 12; f++) {
    proto._updateParticles.call(fx, 0.05);
    frames.push({ burst: fx.parts.map(snap), count: fx.parts.length });
  }
}
{
  const fx = mkFx('low', 0);
  proto.burst.call(fx, 50, 60, 32, 5, 0x00ff00, {});
  proto._updateParticles.call(fx, 0.05);
  frames.push({ lowBurst: fx.parts.map(snap), count: fx.parts.length });
}
{
  const fx = mkFx('high', 0);
  for (let i = 0; i < 3; i++) proto._mote.call(fx, 10, 20, 48, 0xabcdef, 0.3);
  for (let i = 0; i < 4; i++) proto._puff.call(fx, 30, 40, 64, 0xff8800, 0x333333, i);
  for (let f = 0; f < 8; f++) {
    proto._updateParticles.call(fx, 0.05);
    frames.push({ trail: fx.parts.map(snap), count: fx.parts.length });
  }
}
{
  const fx = mkFx('low', 3);
  for (let i = 0; i < 150; i++) proto.particle.call(fx, 'dot', i, i, { life: 9 });
  proto._updateParticles.call(fx, 0.01);
  misc.cap = { count: fx.parts.length, max: proto.__lookupGetter__('maxParticles').call(fx), room: proto._room.call(fx) };
}
{
  const caps = [];
  for (const q of ['high', 'medium', 'low', 'bogus']) {
    for (let load = 0; load <= 4; load++) {
      const fx = mkFx(q, load);
      caps.push([q, load, proto.__lookupGetter__('maxParticles').call(fx), proto.__lookupGetter__('rich').call(fx)]);
    }
  }
  misc.caps = caps;
}

add('fxparticles.update', { frames, misc }, { randoms: RANDOMS });

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
