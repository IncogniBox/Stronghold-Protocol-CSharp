// tools/dump-fxbeams.mjs
//
// public/js/render/fx/beams.js 的逐位基线：光束三层描边的折线/宽度/透明度（中段 seed 抖动）、
// 40 条上限，以及炎佑喷火的燃烧圆盘 + 三层锥形火舌几何与寿命。
// 做法：Graphics 桩记录 lineStyle/moveTo/lineTo，精灵桩记录位置/缩放/透明度。
// 用法：node tools/dump-fxbeams.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/fxbeams.dump.json');

const origError = console.error;
console.error = () => {};
const C = await import('../reference/app/public/js/render/projection.js');
const BM = await import('../reference/app/public/js/render/fx/beams.js');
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

const proto = BM.FxBeams.prototype;
const camSpec = { tx: 5, ty: 10, tz: 0, tilt: 30, dist: 16, scale: 64, cx: 960, cy: 540 };
const cam = new C.Camera(camSpec);

const mkSprite = () => ({
  position: { x: 0, y: 0, set(x, y) { this.x = x; this.y = y; } },
  scale: { x: 0, y: 0, set(x, y) { this.x = x; this.y = y; } },
  anchor: { set() {} }, rotation: 0, alpha: 0, tint: 0, visible: false, texture: null, blendMode: 0,
  destroy() {},
});
class FakeSprite { constructor(tex) { Object.assign(this, mkSprite()); this.texture = tex; } }

function mkGraphics() {
  return {
    ops: [], cur: null,
    clear() { this.ops = []; this.cur = null; },
    lineStyle(width, color, alpha) { this.cur = { width, color, alpha, pts: [] }; this.ops.push(this.cur); },
    moveTo(x, y) { if (this.cur) this.cur.pts.push(x, y); },
    lineTo(x, y) { if (this.cur) this.cur.pts.push(x, y); },
    beginFill() {}, endFill() {}, drawPolygon() {},
  };
}

function mkFx() {
  const fake = Object.create(proto);
  Object.assign(fake, {
    ctx: { cam: () => cam, view: () => null, layers: { groundFx: { addChild() {} } }, heightAt: () => 0 },
    P: { Sprite: FakeSprite, BLEND_MODES: { ADD: 1 } },
    tex: { soft: { name: 'soft' }, ring: { name: 'ring' } },
    beams: mkGraphics(), beamList: [], flames: [],
    _p: { x: 0, y: 0, s: 0, depth: 0 }, _q: { x: 0, y: 0, s: 0, depth: 0 }, _g: { x: 0, y: 0, s: 0, depth: 0 },
    quality: 'high', rich: false,
    views: new Map(),
    _viewOf(id) { return this.views.get(id) || null; },
    _proj(x, y, z, out) { return this.ctx.cam().project(x, y, z, out); },
    _bodyPt(v, frac, out = this._p) {
      const p = this._proj(v.x, v.y, (v.z || 0) + (v.hover || 0), out);
      p.y -= (v._headTiles || 1.2) * frac * p.s;
      return p;
    },
    _chest(v, out = this._p) {
      const z = (v.z || 0) + (v.hover || 0) + (v._headTiles ? v._headTiles * 0.45 : 0.5);
      return this._proj(v.x, v.y, z, out);
    },
    _groundZ(x, y) { return this.ctx.heightAt ? this.ctx.heightAt(Math.round(y), Math.round(x)) || 0 : 0; },
    _onGround() {},
    particle() {},
    _o() { return {}; },
    _room() { return false; },
  });
  return fake;
}

const view = (id, x, y, z = 0, head = 1.4) => ({ id, x, y, z, hover: 0, _headTiles: head, destroyed: false, alive: true });

Math.random = () => 0.25;
const beamFrames = [];
const flameFrames = [];

{
  const fx = mkFx();
  const a = view(1, 3, 8), b = view(2, 9, 12, 0, 1.2);
  proto._beam.call(fx, a, b, 0xff00ff, 0.22, 1, false);
  for (let f = 0; f < 6; f++) {
    proto._updateBeams.call(fx, 0.05);
    beamFrames.push({ ops: fx.beams.ops.map((o) => ({ w: o.width, c: o.color, a: o.alpha, pts: o.pts })) });
  }
}
{
  const fx = mkFx();
  const a = view(1, 3, 8, 0.2), b = view(2, 9, 12, 0, 1.2);
  proto._beam.call(fx, a, b, 0x00ffcc, 0.3, 0.5, true);
  for (let f = 0; f < 8; f++) {
    proto._updateBeams.call(fx, 0.05);
    beamFrames.push({ ops: fx.beams.ops.map((o) => ({ w: o.width, c: o.color, a: o.alpha, pts: o.pts })) });
  }
}
{
  const fx = mkFx();
  const a = view(1, 3, 8);
  // 端点消失的光束（直接塞进队列，_beam 本身不接受 null 端点）
  fx.beamList.push({ a, b: null, color: 0xffffff, t: 0, dur: 0.2, jitter: 1, chain: false, seed: 0 });
  for (let f = 0; f < 3; f++) {
    proto._updateBeams.call(fx, 0.05);
    beamFrames.push({ ops: fx.beams.ops.map((o) => ({ w: o.width, c: o.color, a: o.alpha, pts: o.pts })), n: fx.beamList.length });
  }
}
{
  // 火舌：跟着目标、到期回收
  const fx = mkFx();
  const s = view(1, 3, 8, 0, 1.5), t = view(2, 8, 10, 0.2, 1.2);
  fx.views.set(1, s); fx.views.set(2, t);
  proto._flame.call(fx, 1, 2, 8, 10, 1.2, 0xff6a2a, 0.3);
  for (let f = 0; f < 12; f++) {
    fx.beams.clear();
    proto._updateFlames.call(fx, 0.05);
    flameFrames.push({
      flames: fx.flames.map((F) => ({
        t: F.t, end: F.end, x: F.x, y: F.y,
        disc: [F.disc.position.x, F.disc.position.y, F.disc.scale.x, F.disc.scale.y, F.disc.alpha],
        edge: [F.edge.position.x, F.edge.position.y, F.edge.scale.x, F.edge.scale.y, F.edge.alpha],
        jet: fx.beams.ops.map((o) => ({ w: o.width, c: o.color, a: o.alpha, pts: o.pts })),
      })),
      count: fx.flames.length,
    });
  }
}
{
  // 无目标：火舌指向圆盘中心上方
  const fx = mkFx();
  const s = view(1, 3, 8, 0, 1.5);
  fx.views.set(1, s);
  proto._flame.call(fx, 1, null, 6, 9, 0.9, 0x62f08a, 0.5);
  for (let f = 0; f < 6; f++) {
    fx.beams.clear();
    proto._updateFlames.call(fx, 0.05);
    flameFrames.push({
      flames: fx.flames.map((F) => ({
        t: F.t, end: F.end, x: F.x, y: F.y,
        disc: [F.disc.position.x, F.disc.position.y, F.disc.scale.x, F.disc.scale.y, F.disc.alpha],
        edge: [F.edge.position.x, F.edge.position.y, F.edge.scale.x, F.edge.scale.y, F.edge.alpha],
        jet: fx.beams.ops.map((o) => ({ w: o.width, c: o.color, a: o.alpha, pts: o.pts })),
      })),
      count: fx.flames.length,
    });
  }
}

add('fxbeams.update', { cam: camSpec, beamFrames, flameFrames }, { cam: camSpec });

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
