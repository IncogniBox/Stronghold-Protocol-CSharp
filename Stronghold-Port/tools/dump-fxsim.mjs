// tools/dump-fxsim.mjs
//
// public/js/render/fx/simfx.js 的端到端基线：把 FxSystem 的各原型方法拼成一个假系统，驱动真实 simFx，
// 再逐帧记录所有通道（粒子/环/区域/锁/数字/投射物/火舌/地块闪烁/标签/弹出/屏幕清洗）。
// 脚本写在 spec 里，C# 执行同一份脚本（固定随机序列）。
// 用法：node tools/dump-fxsim.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/fxsim.dump.json');

const origError = console.error;
console.error = () => {};
const C = await import('../reference/app/public/js/render/projection.js');
const PT = await import('../reference/app/public/js/render/fx/particles.js');
const PJ = await import('../reference/app/public/js/render/fx/projectiles.js');
const BM = await import('../reference/app/public/js/render/fx/beams.js');
const LK = await import('../reference/app/public/js/render/fx/locks.js');
const NM = await import('../reference/app/public/js/render/fx/numbers.js');
const RG = await import('../reference/app/public/js/render/fx/rings.js');
const AR = await import('../reference/app/public/js/render/fx/arrivals.js');
const SM = await import('../reference/app/public/js/render/fx/simfx.js');
const ZN = await import('../reference/app/public/js/render/fx/zones.js');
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

const mix = {};
for (const M of [PT.FxParticles, PJ.FxProjectiles, BM.FxBeams, LK.FxLocks, NM.FxNumbers, RG.FxRings, AR.FxArrivals, SM.FxSim, ZN.FxZones]) {
  for (const k of Object.getOwnPropertyNames(M.prototype)) {
    if (k === 'constructor') continue;
    Object.defineProperty(mix, k, Object.getOwnPropertyDescriptor(M.prototype, k));
  }
}

const camSpec = { tx: 5, ty: 10, tz: 0, tilt: 30, dist: 16, scale: 64, cx: 960, cy: 540 };
const cam = new C.Camera(camSpec);
const RANDOMS = [0.1, 0.9, 0.35, 0.7, 0.55, 0.2, 0.85, 0.42];
let ri = 0;
Math.random = () => RANDOMS[ri++ % RANDOMS.length];

const mkSprite = () => ({
  position: { x: 0, y: 0, set(x, y) { this.x = x; this.y = y; } },
  scale: { x: 0, y: 0, set(x, y) { this.x = x; this.y = y; } },
  anchor: { set() {} }, rotation: 0, alpha: 0, tint: 0, visible: false, texture: null, blendMode: 0,
  destroy() {},
});
class FakeSprite { constructor(tex) { Object.assign(this, mkSprite()); this.texture = tex; } }
const mkText = () => ({
  text: '', visible: false, alpha: 1, tint: 0,
  scale: { x: 1, y: 1, set(x, y) { this.x = x; this.y = y; } },
  position: { x: 0, y: 0, set(x, y) { this.x = x; this.y = y; } },
  anchor: { set() {} }, destroy() {},
});
class FakeText { constructor(t) { Object.assign(this, mkText()); this.text = String(t); } }
const mkContainer = () => ({
  alpha: 1, visible: true,
  position: { x: 0, y: 0, set(x, y) { this.x = x; this.y = y; } },
  scale: { x: 1, y: 1, set(x, y) { this.x = x; this.y = y; } },
  addChild() {}, destroy() {},
});
const mkGfx = () => ({
  ops: [], cur: null,
  clear() { this.ops = []; this.cur = null; },
  lineStyle(w, c, a) { this.cur = { w, c, a, fill: null, pts: [] }; this.ops.push(this.cur); },
  beginFill(c, a) { if (this.cur) this.cur.fill = [c, a]; },
  drawPolygon(pts) { if (this.cur) this.cur.pts = pts.slice(); },
  endFill() {}, moveTo(x, y) { if (this.cur) this.cur.pts.push(x, y); }, lineTo(x, y) { if (this.cur) this.cur.pts.push(x, y); },
});
const layer = { addChild() {} };
const views = new Map();
const view = (id, x, y, head = 1.2, flags = 0, maxHp = 0) => ({
  id, x, y, z: 0, hover: 0, _headTiles: head, destroyed: false, alive: true, flags, dir: 'RIGHT', isEnemy: id >= 3, maxHp,
});

function mkFx(quality) {
  const fake = Object.create(mix);
  const tex = new Proxy({}, { get: (t, k) => ({ name: String(k) }) });
  Object.assign(fake, {
    ctx: {
      cam: () => cam,
      view: (id) => views.get(id) || null,
      heightAt: (r) => (r === 10 ? 0.2 : 0),
      timeScale: () => 2,
      settings: { quality },
      loadLevel: () => 0,
      screenSize: () => ({ width: 1920, height: 1080 }),
      fieldRect: () => null,
      layers: { groundFx: layer, fxAdd: layer, fxNormal: layer, text: layer, screen: layer },
    },
    P: {
      Sprite: FakeSprite, Container: function () { return mkContainer(); }, BitmapText: FakeText,
      BLEND_MODES: { ADD: 1 }, ParticleContainer: function () { return { addChild() {}, destroy() {} }; },
    },
    tex,
    addPc: { addChild() {} }, normPc: { addChild() {} },
    projLayer: { addChild() {} }, shadowLayer: { addChild() {} },
    beams: mkGfx(), tileGfx: mkGfx(), tintSprite: mkSprite(), vignette: mkSprite(),
    parts: [], freeAdd: [], freeNorm: [], projs: [], projFree: [], beamList: [], flames: [],
    locks: [], lockFree: [], nums: [], labels: [], rings: [], ringFree: [], zones: [], auras: new Map(), pops: [], tileFlashes: [],
    _po: {}, time: 0, tintT: 0, tintDur: 1, tintA: 0, vigT: 0, promotions: 0,
    _p: { x: 0, y: 0, s: 0, depth: 0 }, _q: { x: 0, y: 0, s: 0, depth: 0 }, _g: { x: 0, y: 0, s: 0, depth: 0 },
    _onGround() {},
    _takeNum(style) { return { text: mkText(), font: style }; },
    _releaseNum(t) { t.text.visible = false; t.unit = null; },
  });
  return fake;
}

const snap = (fx) => ({
  time: fx.time, tintT: fx.tintT, vigT: fx.vigT, tintAlpha: fx.tintSprite.alpha, vigAlpha: fx.vignette.alpha,
  parts: fx.parts.map((p) => [p.x, p.y, p.sp.scale.x, p.sp.scale.y, p.sp.alpha, p.sp.rotation, p.sp.visible ? 1 : 0, p.sp.texture ? p.sp.texture.name : null, p.sp.tint]),
  rings: fx.rings.map((r) => [r.sp.position.x, r.sp.position.y, r.sp.scale.x, r.sp.scale.y, r.sp.alpha]),
  zones: fx.zones.map((z) => [z.x, z.y, z.r, z.t, z.dur, z.disc.position.x, z.disc.position.y, z.disc.scale.x, z.disc.alpha, z.edge.scale.x, z.edge.alpha]),
  locks: fx.locks.map((L) => [L.id, L.t, L.out, L.ring.position.x, L.ring.position.y, L.ring.scale.x, L.ring.alpha, L.core.scale.x, L.core.alpha]),
  nums: fx.nums.map((t) => [t.value, t.style, t._x, t._y, t._w, t._h, t.text.alpha, t.text.text]),
  projs: fx.projs.map((pr) => [pr.t, pr.tx, pr.ty, pr.tz, pr.hit ? 1 : 0, pr.fade]),
  flames: fx.flames.map((F) => [F.t, F.end, F.x, F.y, F.disc.position.x, F.disc.scale.x, F.disc.alpha, F.edge.scale.x, F.edge.alpha]),
  beams: fx.beamList.length,
  beamOps: fx.beams.ops.map((o) => [o.w, o.c, o.a, o.pts]),
  tiles: fx.tileGfx.ops.map((o) => [o.a, o.fill ? o.fill[1] : 0, o.pts]),
  labels: fx.labels.length, pops: fx.pops.map((p) => [p.c.position.x, p.c.position.y, p.c.alpha, p.c.scale.x]),
  promotions: fx.promotions || 0,
});

// ---- 脚本（C# 读同一份） ----
const script = [];
const fxEv = (kind, x, y, ex = {}) => script.push({ op: 'fx', kind, x, y, ex });
const upd = (n = 2) => { for (let i = 0; i < n; i++) script.push({ op: 'update', dt: 0.05 }); };

fxEv('aoe', 5, 10, { r: 1.2 }); upd();
fxEv('zone', 6, 10, { r: 1, dur: 2, key: 'z1' }); upd(1);
fxEv('zone', 6.5, 10, { r: 1.2, dur: 2, key: 'z1' }); upd();
fxEv('telegraph', 7, 9, { r: 1.1, dur: 1 }); upd();
fxEv('telegraph', 7, 9, { r: 14 }); upd(1);
fxEv('heal', 5, 10, { id: 2 }); upd();
fxEv('healAoe', 5, 10, { id: 2, r: 1.5 }); upd();
fxEv('sp', 5, 10, { id: 2 }); upd();
fxEv('shield', 5, 10, { id: 2 }); upd(1);
fxEv('shatter', 5, 10, { id: 2 }); upd();
fxEv('summon', 5, 10, { id: 2 }); upd();
fxEv('vanish', 5, 10, { id: 2 }); upd(1);
fxEv('blink', 5, 10, { id: 2, fx: 3, fy: 8 }); upd();
fxEv('move', 5, 10, { id: 2, fromX: 3, fromY: 8 }); upd();
fxEv('qi', 5, 10, { id: 2, fromX: 4.5, fromY: 10, dr: 0, dc: 1 }); upd();
fxEv('wave', 5, 10, { r: 1, scale: 2 }); upd();
fxEv('lock', 9, 12, { id: 3, src: 1, hold: true }); upd(1);
fxEv('crit', 9, 12, { id: 3, src: 1 }); upd();
fxEv('buff', 5, 10, { id: 2 }); upd();
fxEv('volley', 5, 10, { src: 1, targets: [3, 4] }); upd();
fxEv('beam', 5, 10, { from: 1, to: 3 }); upd();
fxEv('flame', 9, 12, { id: 1, target: 3, dur: 1, r: 0.8 }); upd(2);
fxEv('element', 5, 10, { id: 2, element: 'burn' }); upd();
fxEv('chill', 5, 10, { id: 2 }); upd(1);
fxEv('chill', 5, 10, {}); upd(1);
fxEv('strike', 7, 9, {}); upd();
fxEv('down', 8, 9, {}); upd();
fxEv('coin', 5, 10, { id: 2 }); upd(1);
fxEv('dp', 5, 10, { id: 2, n: 10 }); upd();
fxEv('sleep', 5, 10, { id: 2 }); upd(1);
fxEv('crit', 5, 10, { id: 2 }); upd();
fxEv('dodge', 5, 10, { id: 2 }); upd(1);
fxEv('counter', 5, 10, { id: 2 }); upd();
fxEv('crate', 4, 4, {}); upd();
fxEv('lift', 5, 10, { id: 2 }); upd();
fxEv('shell', 9, 12, { id: 1, t: 0.4, r: 1.2 }); upd(3);
fxEv('overlay', 10, 10, { tiles: [[10, 10], [10, 11]], dur: 1.2, key: 'water' }); upd();
fxEv('wall', 5, 10, { id: 2, axis: 'row', dir: 'LEFT', dur: 2 }); upd(1);
fxEv('hitCap', 5, 10, {}); upd(1);
fxEv('somethingWeird', 5, 10, {}); upd();
script.push({ op: 'atk', src: 1, tgt: 3, kind: 'arrow' }); upd(2);
script.push({ op: 'atk', src: 1, tgt: 3, kind: 'chain' }); upd(1);
script.push({ op: 'atk', src: 3, tgt: 1, kind: 'beam' }); upd(1);
script.push({ op: 'atk', src: 1, tgt: 3, kind: 'none' }); upd(1);
// numbers.js damage()：命中火花 / 近战月牙 / 伤害数字（含 big 与大数字合并）
script.push({ op: 'dmg', id: 3, amt: 120, type: 'phys', src: 1 }); upd();
script.push({ op: 'dmg', id: 3, amt: 2600, type: 'arts', src: 2 }); upd(1);
script.push({ op: 'dmg', id: 2, amt: 80, type: 'true', src: 4 }); upd();
script.push({ op: 'dmg', id: 2, amt: 90, type: 'burn', src: 2 }); upd(1);
script.push({ op: 'dmg', id: 3, amt: 400, type: 'phys', src: 1, mark: 'r' }); upd();
// arrivals.js：部署 / 死亡 的粒子（crateBreak 由上面的 `crate` 覆盖）与屏幕弹出（pop）
script.push({ op: 'deploy', id: 2 }); upd();
script.push({ op: 'death', id: 3 }); upd(2);
script.push({ op: 'pop', label: '+2', tint: 0xffc94a, i: 0 }); upd();
script.push({ op: 'pop', label: '狂怒', tint: 0x5ad1ff, i: 3 }); upd(2);
// promote：从被吞掉的副本拉金光（缺 x/y 的点跳过；缺 z 按 0）
script.push({ op: 'promote', id: 2, from: [{ x: 3, y: 8, z: 0 }, { x: 9, y: 12, z: 0.2 }] }); upd(2);
script.push({ op: 'promote', id: 3, from: [] }); upd();
script.push({ op: 'promote', id: 4, from: [{ x: 1, y: 1 }, { z: 5 }] }); upd(2);
// 此前 dump 没覆盖的 7 个分支：blast / bolt / lp / mark / reticle / official / pillar
fxEv('blast', 5, 10, { r: 1.2, tint: 0xff7b3a, tiles: [[10, 10], [10, 11]], smoke: true }); upd();
fxEv('blast', 5, 10, { r: 14, tint: 0xffcc00 }); upd();
fxEv('bolt', 5, 10, { from: 1, to: 3 }); upd();
fxEv('lp', 5, 10, {}); upd();
fxEv('mark', 9, 12, { id: 3 }); upd();
fxEv('reticle', 9, 12, { id: 3, src: 1 }); upd();
fxEv('official', 5, 10, { key: 'screen_test', id: 2, holdS: 1 }); upd();
fxEv('pillar', 5, 10, {}); upd(2);

views.set(1, view(1, 3, 8, 1.5));
views.set(2, view(2, 5, 10, 1.2));
views.set(3, view(3, 9, 12, 1.4, 0, 10000));
views.set(4, view(4, 9.6, 12, 1.4));

const fx = mkFx('low');
const frames = [];
for (const op of script) {
  if (op.op === 'fx') {
    mix.simFx.call(fx, op.kind, op.x, op.y, op.ex);
    continue;
  }
  if (op.op === 'atk') {
    mix.attack.call(fx, views.get(op.src), views.get(op.tgt), op.kind);
    continue;
  }
  if (op.op === 'dmg') {
    mix.damage.call(fx, views.get(op.id), op.amt, op.type, op.src != null ? views.get(op.src) : null, op.mark);
    continue;
  }
  if (op.op === 'deploy') { mix.deploy.call(fx, views.get(op.id)); continue; }
  if (op.op === 'death') { mix.death.call(fx, views.get(op.id)); continue; }
  if (op.op === 'pop') { mix.pop.call(fx, null, op.label, op.tint, op.i); continue; }
  if (op.op === 'promote') { mix.promote.call(fx, views.get(op.id), op.from || []); continue; }
  const dt = op.dt;
  fx.time += dt;
  mix._updateParticles.call(fx, dt);
  mix._updateProjs.call(fx, dt);
  mix._updateLocks.call(fx, dt);
  mix._updateBeams.call(fx, dt);
  mix._updateFlames.call(fx, dt);
  mix._updateNums.call(fx, dt);
  mix._updateRings.call(fx, dt);
  mix._updateAuras.call(fx, dt);
  mix._updatePops.call(fx, dt);
  mix._updateZones.call(fx, dt);
  mix._updateLabels.call(fx, dt);
  mix._updateTileFlashes.call(fx, dt);
  if (fx.tintT > 0) {
    fx.tintT = Math.max(0, fx.tintT - dt);
    const size = fx.ctx.screenSize();
    fx.tintSprite.width = size.width; fx.tintSprite.height = size.height;
    fx.tintSprite.alpha = Math.sin((fx.tintT / fx.tintDur) * Math.PI) * fx.tintA * 0.35;
  } else if (fx.tintSprite.alpha) fx.tintSprite.alpha = 0;
  if (fx.vigT > 0) {
    fx.vigT = Math.max(0, fx.vigT - dt);
    const size = fx.ctx.screenSize();
    fx.vignette.width = size.width; fx.vignette.height = size.height;
    fx.vignette.alpha = Math.sin((fx.vigT / 0.9) * Math.PI) * 0.55;
  } else if (fx.vignette.alpha) fx.vignette.alpha = 0;
  frames.push(snap(fx));
}

add('fxsim.run', { frames }, { cam: camSpec, quality: 'low', randoms: RANDOMS, script });

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
