// tools/dump-fxnumbers.mjs
//
// public/js/render/fx/numbers.js 的逐位基线（排版部分）：合并 running total、每单位上限、
// 车道堆叠（_numSlotPx）、拥挤缩短寿命、封顶丢弃、上下限、淡出、官方红字抖动与浮动标签。
// 做法：最小假 FxSystem（相机 + BitmapText 替身）驱动真实原型方法；场景数据写进 spec，C# 读同一份数据执行。
// 用法：node tools/dump-fxnumbers.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/fxnumbers.dump.json');

const origError = console.error;
console.error = () => {};
const C = await import('../reference/app/public/js/render/projection.js');
const NM = await import('../reference/app/public/js/render/fx/numbers.js');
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

const proto = NM.FxNumbers.prototype;
const camSpec = { tx: 5, ty: 10, tz: 0, tilt: 30, dist: 16, scale: 64, cx: 960, cy: 540 };
const cam = new C.Camera(camSpec);
const unitSpecs = [
  { x: 5, y: 10, z: 0, hover: 0, headTiles: 1.2 },
  { x: 5.35, y: 10, z: 0.2, hover: 0, headTiles: 2 },
];
const viewOf = (u) => ({
  id: u + 1, x: u.x, y: u.y, z: u.z, hover: u.hover, _headTiles: u.headTiles,
  destroyed: false, alive: true, maxHp: 1000,
});

const mkText = () => ({
  text: '', visible: false, alpha: 1,
  scale: { x: 1, y: 1, set(x, y) { this.x = x; this.y = y; } },
  position: { x: 0, y: 0, set(x, y) { this.x = x; this.y = y; } },
  anchor: { set() {} },
  destroy() {},
});

class FakeText {
  constructor(text) { Object.assign(this, mkText()); this.text = String(text); }
}

function mkFx(load) {
  const fake = Object.create(proto);
  Object.assign(fake, {
    ctx: { cam: () => cam, settings: {}, loadLevel: () => load, layers: { text: { addChild() {} } } },
    nums: [], labels: [], time: 0, load, P: { BitmapText: FakeText },
    _p: { x: 0, y: 0, s: 0, depth: 0 }, _q: { x: 0, y: 0, s: 0, depth: 0 },
    _takeNum(style) { return { text: mkText(), font: style }; },
    _releaseNum(t) { t.text.visible = false; t.unit = null; },
  });
  return fake;
}

const frameOf = (fake) => ({
  time: fake.time,
  nums: fake.nums.map((t) => ({
    v: t.value, st: t.style, life: t.life, end: t.end, pop: t.pop, big: t.big, fading: t.fading,
    x: t._x, y: t._y, w: t._w, h: t._h, sc: t._sc, ox: t.ox, oy: t.oy, rp: t.risePx,
    tx: t.text.text, a: t.text.alpha, sx: t.text.scale.x,
  })),
});

// ---- 场景数据（C# 读同一份执行） ----
const cases = [];

{
  const actions = [];
  for (let f = 0; f < 12; f++) actions.push([{ t: 'hit', u: 0, a: 100, s: 'phys', b: false }]);
  cases.push({ name: 'merge', load: 0, dt: 0.05, frames: 40, actions });
}
{
  const actions = [];
  for (let f = 0; f < 16; f++) actions.push([{ t: 'hit', u: f % 2, a: f % 3 === 0 ? 130 : 55, s: f % 2 ? 'arts' : 'phys', b: false }]);
  cases.push({ name: 'lanes', load: 0, dt: 0.05, frames: 40, actions });
}
{
  const actions = [
    [{ t: 'hit', u: 0, a: 300, s: 'heal', b: false }],
    [{ t: 'hit', u: 0, a: 120, s: 'heal', b: false }],
    [{ t: 'hit', u: 0, a: 999, s: 'phys', b: true }],
  ];
  for (let f = 3; f < 21; f++) actions.push([{ t: 'hit', u: 0, a: 40, s: 'arts', b: false }]);
  cases.push({ name: 'healbig', load: 0, dt: 0.05, frames: 45, actions });
}
{
  const actions = [];
  for (let f = 0; f < 60; f++) actions.push([{ t: 'hit', u: 0, a: 25, s: 'phys', b: false }]);
  cases.push({ name: 'crowd', load: 2, dt: 0.05, frames: 60, actions });
}
{
  const actions = [
    [{ t: 'hit', u: 0, a: 77, s: 'phys', b: false }, { t: 'hit', u: 1, a: 88, s: 'arts', b: false }],
    [{ t: 'hit', u: 1, a: 66, s: 'phys', b: false }],
    [{ t: 'hit', u: 0, a: 55, s: 'true', b: false }],
  ];
  cases.push({ name: 'expire', load: 0, dt: 0.05, frames: 80, actions });
}
{
  const actions = [
    [{ t: 'off', u: 0, a: 123, s: 'crit' }],
    [{ t: 'off', u: 0, a: 0, s: 'crit' }],
    [{ t: 'off', u: 1, a: 42, s: 'miss' }],
    [{ t: 'off', u: 0, a: -5, s: 'crit' }],
  ];
  cases.push({ name: 'official', load: 0, dt: 0.05, frames: 30, actions });
}

// ---- 执行 ----
Math.random = () => 0.42;
const results = [];
for (const cs of cases) {
  const fake = mkFx(cs.load);
  const views = unitSpecs.map(viewOf);
  const frames = [];
  for (let f = 0; f < cs.frames; f++) {
    for (const a of (cs.actions[f] || [])) {
      const v = views[a.u];
      if (a.t === 'hit') proto.number.call(fake, v, a.a, a.s, a.b);
      else proto.officialNumber.call(fake, v, a.a, a.s);
    }
    fake.time += cs.dt;
    proto._updateNums.call(fake, cs.dt);
    frames.push(frameOf(fake));
  }
  // 标签通道
  const labelsBefore = fake.labels.length;
  proto.numberAt.call(fake, 100, 200, '!', 0xffc600, 0.5);
  proto.numberAt.call(fake, 140, 260, '+10', 0xffffff, 0.5);
  const labelFrames = [];
  for (let f = 0; f < 12; f++) {
    proto._updateLabels.call(fake, 0.05);
    labelFrames.push({
      labels: fake.labels.map((l) => ({ tx: l.t.text, y: l.t.position.y, a: l.t.alpha, sx: l.t.scale.x, life: l.life, tint: l.t.tint })),
    });
  }
  results.push({ name: cs.name, frames, labelsBefore, labelFrames });
}

const spec = { cam: camSpec, units: unitSpecs, cases };
add('fxnumbers.layout', { results }, spec);

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
