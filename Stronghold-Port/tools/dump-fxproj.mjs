// tools/dump-fxproj.mjs
//
// public/js/render/fx/projectiles.js 的逐位基线（只取飞行数值，不取 PIXI 精灵）：
// attack 建记录、_shotPoint、_stepShot（含命中残留 / 炮弹影子）、_stepBoomerang（去程/回程/接住/投掷者消失）、
// _stepMortar + mortar。做法：用最小的假 FxSystem（只有相机/地面高度/精灵替身）驱动真实原型方法。
// 用法：node tools/dump-fxproj.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/fxproj.dump.json');

const origError = console.error;
console.error = () => {};
const C = await import('../reference/app/public/js/render/projection.js');
const PJ = await import('../reference/app/public/js/render/fx/projectiles.js');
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

const proto = PJ.FxProjectiles.prototype;
const heights = (r) => (r === 10 ? 0.42 : 0);
const camSpec = { tx: 9, ty: 10, tz: 0, tilt: 30, dist: 16, scale: 64, cx: 640, cy: 360 };
const cam = new C.Camera(camSpec);

const mkSprite = () => ({
  position: { x: 0, y: 0, set(x, y) { this.x = x; this.y = y; } },
  scale: { x: 0, y: 0, set(x, y) { this.x = x; this.y = y; } },
  rotation: 0, alpha: 0, tint: 0, visible: false, texture: null,
});

function mkFx() {
  const fake = Object.create(proto);
  Object.assign(fake, {
    ctx: {
      cam: () => cam,
      heightAt: (r) => heights(r),
      timeScale: () => 2,
      settings: {},
      layers: {},
    },
    projs: [], projFree: [], tex: {}, P: {}, rich: false, quality: 'high', load: 0,
    _p: { x: 0, y: 0, s: 0, depth: 0 }, _q: { x: 0, y: 0, s: 0, depth: 0 }, _g: { x: 0, y: 0, s: 0, depth: 0 },
    impacts: 0, catches: 0, rings: 0,
    _ts() { return 2; },
    _groundZ(x, y) { return this.ctx.heightAt(Math.round(y), Math.round(x)) || 0; },
    _takeProj() { return { trail: mkSprite(), halo: mkSprite(), core: mkSprite(), shadow: mkSprite() }; },
    _impact() { this.impacts++; },
    _catch() { this.catches++; },
    _nearestLock() { return null; },
    ring() { this.rings++; },
    particle() {},
    burst() {},
  });
  return fake;
}

const frameOf = (pr, boom) => {
  const t = pr.trail, h = pr.halo, c = pr.core, s = pr.shadow;
  const f = {
    t: pr.t, hit: pr.hit, fade: pr.fade, ang: pr.ang,
    tr: [t.position.x, t.position.y, t.rotation, t.scale.x, t.scale.y, t.alpha],
    h: [h.position.x, h.position.y, h.scale.x, h.alpha],
    c: [c.position.x, c.position.y, c.rotation, c.scale.x, c.scale.y, c.alpha],
    sh: [s.position.x, s.position.y, s.scale.x, s.scale.y, s.alpha],
  };
  if (boom) Object.assign(f, { bx: pr.bx, by: pr.by, bz: pr.bz, trav: pr.trav, phase: pr.phase, spin: pr.spin });
  return f;
};

const initOf = (pr) => ({
  x0: pr.x0, y0: pr.y0, z0: pr.z0, tx: pr.tx, ty: pr.ty, tz: pr.tz,
  dur: pr.dur, arc: pr.arc, ang: pr.ang, rise: pr.rise,
  glow: pr.glow, trailTint: pr.trailTint,
});

const srcView = (x, y) => ({ id: 1, x, y, z: 0, hover: 0, _headTiles: 1.5, facing: 1, destroyed: false, alive: true });
const tgtView = (x, y) => ({ id: 2, x, y, z: 0, hover: 0, _headTiles: 1.4, facing: -1, destroyed: false, alive: true });

function runShot(kind) {
  const fx = mkFx();
  const src = srcView(3, 8), tgt = tgtView(9, 12);
  proto.attack.call(fx, src, tgt, kind);
  const pr = fx.projs[0];
  pr.spin = 0;                  // 原实现取随机初相；这里固定，位置/角度不受影响
  pr.emit = 0;
  const boom = kind === 'boomerang';
  const init = initOf(pr);
  const frames = [];
  const deadAfter = boom ? 4 : -1;
  for (let i = 0; i < 80 && fx.projs.length; i++) {
    if (i === deadAfter) src.destroyed = true;
    proto._updateProjs.call(fx, 0.1);
    if (fx.projs.length) frames.push(frameOf(fx.projs[0], boom));
  }
  return { kind, init, frames, impacts: fx.impacts, catches: fx.catches };
}

function runMortar(flight, withSrc) {
  const fx = mkFx();
  const src = withSrc ? srcView(3, 8) : null;
  proto.mortar.call(fx, src, 8, 10, 1.5, flight);
  const pr = fx.projs[0];
  const init = initOf(pr);
  const frames = [];
  for (let i = 0; i < 80 && fx.projs.length; i++) {
    proto._updateProjs.call(fx, 0.1);
    if (fx.projs.length) frames.push(frameOf(fx.projs[0], false));
  }
  return { flight, init, frames };
}

add('fxproj.flight', {
  cam: camSpec,
  shots: ['arrow', 'bolt', 'bomb', 'lob', 'drone', 'enemy', 'boomerang', 'droneBomb'].map(runShot),
  mortars: [runMortar(0.3, true), runMortar(0.6, true), runMortar(0.5, false)],
}, { cam: camSpec, kinds: ['arrow', 'bolt', 'bomb', 'lob', 'drone', 'enemy', 'boomerang', 'droneBomb'], flights: [0.3, 0.6, 0.5] });

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
