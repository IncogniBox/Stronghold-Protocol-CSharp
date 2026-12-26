// tools/dump-fxzones.mjs
//
// public/js/render/fx/zones.js 的数值基线：zoneAlpha（短/持续/预警 + 重叠 ÷√n）、
// zone 的 key 原地更新与 24 个上限、_updateZones 的生长/脉动/淡出。
// 用法：node tools/dump-fxzones.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/fxzones.dump.json');

const origError = console.error;
console.error = () => {};
const C = await import('../reference/app/public/js/render/projection.js');
const Z = await import('../reference/app/public/js/render/fx/zones.js');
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

const proto = Z.FxZones.prototype;
const camSpec = { tx: 5, ty: 10, tz: 0, tilt: 30, dist: 16, scale: 64, cx: 960, cy: 540 };
const cam = new C.Camera(camSpec);

const mkSprite = () => ({
  position: { x: 0, y: 0, set(x, y) { this.x = x; this.y = y; } },
  scale: { x: 0, y: 0, set(x, y) { this.x = x; this.y = y; } },
  anchor: { set() {} }, rotation: 0, alpha: 0, tint: 0, visible: false, texture: null, blendMode: 0,
  destroy() {},
});
class FakeSprite { constructor(tex) { Object.assign(this, mkSprite()); this.texture = tex; } }

function mkGfx() {
  return {
    ops: [], cur: null,
    clear() { this.ops = []; this.cur = null; },
    lineStyle(w, c, a) { this.cur = { w, c, a, fill: null, pts: [] }; this.ops.push(this.cur); },
    beginFill(c, a) { if (this.cur) this.cur.fill = [c, a]; },
    drawPolygon(pts) { if (this.cur) this.cur.pts = pts.slice(); },
    endFill() {},
  };
}

function mkFx() {
  const fake = Object.create(proto);
  Object.assign(fake, {
    ctx: { cam: () => cam, heightAt: (r) => (r === 9 ? 0.2 : 0), layers: { groundFx: { addChild() {} } } },
    P: { Sprite: FakeSprite, BLEND_MODES: { ADD: 1 } },
    tex: { soft: { name: 'soft' }, ring: { name: 'ring' } },
    zones: [], tileFlashes: [], tileGfx: mkGfx(), domains: new Map(), domainGfx: mkGfx(),
    _p: { x: 0, y: 0, s: 0, depth: 0 }, _q: { x: 0, y: 0, s: 0, depth: 0 },
    _onGround() {},
    _freeZone(zn) { zn.disc.destroy(); zn.edge.destroy(); },
  });
  return fake;
}

const zoneSnapshot = (zn) => ({
  x: zn.x, y: zn.y, z: zn.z, r: zn.r, t: zn.t, dur: zn.dur, warn: zn.warn, key: zn.key,
  disc: [zn.disc.position.x, zn.disc.position.y, zn.disc.scale.x, zn.disc.scale.y, zn.disc.alpha],
  edge: [zn.edge.position.x, zn.edge.position.y, zn.edge.scale.x, zn.edge.scale.y, zn.edge.alpha],
});

// ---- zoneAlpha 直接测试 ----
const mkZn = (x, y, r, dur, warn = false) => ({ x, y, r, dur, warn, tint: 0, z: 0, t: 0 });
const alphaCases = [];
{
  const short = mkZn(0, 0, 1, 1);
  alphaCases.push(Z.zoneAlpha(short, [short]));
  const warn = mkZn(0, 0, 1, 10, true);
  alphaCases.push(Z.zoneAlpha(warn, [warn]));
  const a = mkZn(5, 5, 1, 5), b = mkZn(6.4, 5, 1, 5), c = mkZn(20, 20, 1, 5);
  alphaCases.push(Z.zoneAlpha(a, [a, b, c]));
  const d = mkZn(5, 5, 1, 5), e = mkZn(6.6, 5, 1, 5);
  alphaCases.push(Z.zoneAlpha(d, [d, e]));
  const f = mkZn(5, 5, 1, 5), g = mkZn(5, 5, 1, 1);
  alphaCases.push(Z.zoneAlpha(f, [f, g]));
  const h = mkZn(5, 5, 2, 5), i = mkZn(5, 5, 2, 5), j = mkZn(5, 5, 2, 5);
  alphaCases.push(Z.zoneAlpha(h, [h, i, j]));
}

const zoneFrames = [];
{
  const fx = mkFx();
  proto.zone.call(fx, 5, 10, 0, 1.2, 0xff0000, 0.5, 'soft', false, null);
  proto.zone.call(fx, 6, 10, 0, 1.0, 0x00ff00, 5, 'soft', false, null);
  proto.zone.call(fx, 7.4, 10, 0, 1.0, 0x0000ff, 5, 'soft', false, null);
  for (let f = 0; f < 14; f++) {
    proto._updateZones.call(fx, 0.05);
    zoneFrames.push({ zones: fx.zones.map(zoneSnapshot), count: fx.zones.length });
  }
}
{
  const fx = mkFx();
  proto.zone.call(fx, 5, 10, 0, 1, 0xffffff, 2, 'soft', false, 'k1');
  for (let f = 0; f < 5; f++) {
    proto._updateZones.call(fx, 0.05);
    zoneFrames.push({ keyed: fx.zones.map(zoneSnapshot), count: fx.zones.length });
  }
  proto.zone.call(fx, 6, 11, 0, 1.5, 0xff00ff, 1, 'soft', false, 'k1');
  for (let f = 0; f < 10; f++) {
    proto._updateZones.call(fx, 0.05);
    zoneFrames.push({ keyed: fx.zones.map(zoneSnapshot), count: fx.zones.length });
  }
}
{
  const fx = mkFx();
  for (let i = 0; i < 26; i++) proto.zone.call(fx, i, 1, 0, 1, 0xffffff, 99, 'soft', false, null);
  proto._updateZones.call(fx, 0.05);
  zoneFrames.push({ overflow: fx.zones.length, firstX: fx.zones[0].x });
}
{
  const fx = mkFx();
  proto.zone.call(fx, 3, 3, 0, 1, 0xffffff, 0.4, 'soft', true, null);
  for (let f = 0; f < 10; f++) {
    proto._updateZones.call(fx, 0.05);
    zoneFrames.push({ warn: fx.zones.map(zoneSnapshot), count: fx.zones.length });
  }
}

add('fxzones.update', { cam: camSpec, alphaCases, zoneFrames }, { cam: camSpec });

// ---- 地块闪烁（tileFlash / _updateTileFlashes） ----
const tileFrames = [];
const flashSnap = (fx) => fx.tileGfx.ops.map((o) => ({
  la: o.a, fa: o.fill ? o.fill[1] : null, pts: o.pts,
}));
{
  const fx = mkFx();
  proto.tileFlash.call(fx, [[9, 10], [9, 11]], 0xff3b30, 0.6, true);
  for (let f = 0; f < 10; f++) {
    proto._updateTileFlashes.call(fx, 0.05);
    tileFrames.push({ warn: flashSnap(fx), count: fx.tileFlashes.length });
  }
}
{
  // 国度（domainField / _updateDomains）：按 key 原地更新，停止重发后淡出。
  const domainSnap = (fx2) => fx2.domainGfx.ops.map((o) => ({
    la: o.a, fa: o.fill ? o.fill[1] : null, lc: o.c, fc: o.fill ? o.fill[0] : null, pts: o.pts,
  }));
  const fx = mkFx();
  proto.domainField.call(fx, 'd1', [[9, 10], [9, 11]], 0x9b59ff, 1.6);
  for (let f = 0; f < 26; f++) {
    if (f === 20) proto.domainField.call(fx, 'd1', [[10, 12]], 0xff0000, 1.6);
    proto._updateDomains.call(fx, 0.05);
    tileFrames.push({ domain: domainSnap(fx), count: fx.domains.size });
  }
  const fade = mkFx();
  proto.domainField.call(fade, 'd1', [[9, 10]], 0x9b59ff, 1.0);
  for (let f = 0; f < 30; f++) {
    proto._updateDomains.call(fade, 0.05);
    tileFrames.push({ domainFade: domainSnap(fade), count: fade.domains.size });
  }
}
{
  const fx = mkFx();
  const owner = { destroyed: false, alive: true, statuses: new Set(['skill', 'stun']) };
  proto.tileFlash.call(fx, [[9, 10], [9, 11], [9, 12]], 0xff6a2a, 2, false, { owner, axis: 'row', dir: 'LEFT' });
  for (let f = 0; f < 5; f++) {
    if (f === 3) owner.statuses.delete('skill');
    proto._updateTileFlashes.call(fx, 0.05);
    tileFrames.push({ wall: flashSnap(fx), count: fx.tileFlashes.length });
  }
}
{
  const fx = mkFx();
  const owner = { destroyed: false, alive: true, statuses: new Set(['skill']) };
  proto.tileFlash.call(fx, [[3, 4]], 0xff6a2a, 2, false, { owner, axis: 'col', dir: 'RIGHT' });
  proto._updateTileFlashes.call(fx, 0.05);
  tileFrames.push({ wallCol: flashSnap(fx), count: fx.tileFlashes.length });
}
{
  const fx = mkFx();
  for (let i = 0; i < 14; i++) proto.tileFlash.call(fx, [[i, 1]], 0xffffff, 9);
  proto._updateTileFlashes.call(fx, 0.05);
  tileFrames.push({ overflow: fx.tileFlashes.length, firstT: fx.tileFlashes[0].t });
}

add('fxzones.tiles', { tileFrames }, { cam: camSpec });

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
