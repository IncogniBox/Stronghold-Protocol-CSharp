// tools/dump-vfx-system.mjs
//
// public/js/render/vfx/system.js 的基线：boardViewProj / unityViewProj / heightfield 三个纯几何工具、
// byUnityOrder 排序，以及 OfficialFx 的脚本化回放（spawn / 延迟装载 / 上限 / 池化 / PauseAnotherEffect /
// 档位切换 / clear / 预热队列 / prepare 合批）。
// 用法：node tools/dump-vfx-system.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxsystem.dump.json');

const M = await import('../reference/app/public/js/render/vfx/effect.js');
const S = await import('../reference/app/public/js/render/vfx/system.js');
const G = await import('../reference/app/public/js/render/vfx/geom.js');
const P = await import('../reference/app/public/js/render/projection.js');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (typeof v === 'function') return '"fn"';
  if (v instanceof Map) return canon({ __map: [...v.entries()] });
  if (v instanceof Set) return canon({ __set: [...v.values()] });
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).filter((k) => k !== 'raw' && v[k] !== undefined).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const checks = [];
const add = (name, out, spec) => checks.push({ name, out: canon(out), spec });

const GRAD = { mode: 'blend', color: [[0, 1, 0.6, 0.2], [1, 0.3, 0.9, 1]], alpha: [[0, 1], [1, 0]] };
const PS_SMALL = {
  lengthInSec: 1.2, looping: false, startDelay: 0, simulationSpeed: 1, moveWithTransform: 0, scalingMode: 1,
  autoRandomSeed: false, randomSeed: 808,
  InitialModule: {
    maxNumParticles: 6, startLifetime: { min: 0.2, max: 0.4 }, startSpeed: { min: 0.2, max: 1 },
    startSize: { min: 0.1, max: 0.3 }, startRotation: { min: -0.5, max: 0.5 },
    startColor: { gradient: GRAD }, gravityModifier: { min: 0, max: 0.3 },
  },
  ShapeModule: { type: 2, radius: { value: 0.25 } },
  EmissionModule: { rateOverTime: 5, rateOverDistance: 0, m_Bursts: [{ time: 0, countCurve: 2, cycleCount: 1 }] },
  ColorModule: { gradient: GRAD },
};
const MAT0 = { name: 'm0', shader: 'Torappu/Particles/Additive', queue: 'Transparent',
  floats: { _Weight: 1 }, colors: { _Color: [1, 0.5, 0.25, 1] }, textures: { _MainTex: { tex: 'textures/a', st: [1, 1, 0, 0] } } };

// ---- 1. 视投影 / 高度场 / 排序 -------------------------------------------------------------------------
const CAMS = [
  { tx: 5, ty: 10, tz: 0, tilt: 30, dist: 16, scale: 64, cx: 0, cy: 0, W: 1280, H: 720, near: 0.5, far: 76 },
  { tx: 6.5, ty: 11.25, tz: -1, tilt: 17.5, dist: 23, scale: 78.5, cx: 40, cy: -25, W: 960, H: 540, near: 0.5, far: 83 },
  { tx: 0, ty: 0, tz: 0, tilt: 0, dist: 20, scale: 50, cx: -10, cy: 30, W: 800, H: 600, near: 0.1, far: 90 },
];
{
  const cases = CAMS.map((c) => {
    const cam = new P.Camera(c);
    return {
      cam: c,
      board: Array.from(S.boardViewProj(cam, c.W, c.H, c.near, c.far)),
      unity: Array.from(S.unityViewProj(cam, c.W, c.H, c.near, c.far)),
    };
  });
  add('vfxsystem.math', { cases }, { cases });
}

{
  const grids = [
    { rows: 4, cols: 5, bias: 0.02, heights: [[0, 0.5, 1, 0.25, 0], [0, 0, 0.8, 0, 0], [0.3, 0, 0, 0, 0], [0, 0, 0, 0.6, 0]] },
    { rows: 19, cols: 21, bias: 0.05, heights: Array.from({ length: 19 }, (_, r) => Array.from({ length: 21 }, (_, c) => ((r * 7 + c * 3) % 5 === 0 ? 0.4 : 0))) },
    { rows: 3, cols: 3, bias: 0, heights: Array.from({ length: 3 }, () => Array.from({ length: 3 }, () => Number.NaN)) },
  ];
  const cases = grids.map((g, i) => {
    const h = (r, c) => g.heights[r][c];
    return { index: i, out: Array.from(S.heightfield(h, g.rows, g.cols, g.bias)) };
  });
  add('vfxsystem.heightfield', { cases }, { grids });
}

{
  const items = [
    { node: 1, layer: 0, order: 2, queue: 3000, dist: 5, seq: 0 },
    { node: 2, layer: 0, order: 2, queue: 3000, dist: 9, seq: 1 },
    { node: 3, layer: 0, order: 1, queue: 3000, dist: 5, seq: 2 },
    { node: 4, layer: 1, order: 0, queue: 3000, dist: 5, seq: 3 },
    { node: 5, layer: 0, order: 2, queue: 2900, dist: 5, seq: 4 },
    { node: 6, layer: 0, order: 2, queue: 3000, dist: 5, seq: 5 },
  ];
  const sorted = [...items].sort((a, b) => (a.layer - b.layer) || (a.order - b.order) || (a.queue - b.queue) || (b.dist - a.dist) || (a.seq - b.seq));
  add('vfxsystem.order', { order: sorted.map((x) => x.node) }, { items });
}

// ---- 2. OfficialFx 脚本回放 ----------------------------------------------------------------------------
const prefab = (key, o = {}) => ({
  key, textures: [], meshes: [], refs: [], stats: { duration: 0.4 },
  nodes: [
    { parent: null, pos: [0, 0, 0], rot: [0, 0, 0, 1], scale: [1, 1, 1], name: 'root',
      behaviours: [
        { class: 'ParticleEffect', fields: { _delayToPlay: o.delayToPlay ?? 0, _randomPlayDelay: 0, _delayToFinish: 0, _maxLifetime: -1, _isLoop: !!o.loop } },
        ...(o.pauseKey ? [{ class: 'PauseAnotherEffect', fields: { _effect: o.pauseKey, _preDelay: o.pauseDelay ?? 0 } }] : []),
      ] },
    { parent: 0, pos: [0, 0.2, 0], rot: [0, 0, 0, 1], scale: [1, 1, 1], name: 'ps',
      particleSystem: { ...PS_SMALL },
      particleSystemRenderer: { m_Enabled: true, m_RenderMode: 0, m_SortingOrder: 0, m_SortingLayer: 0, materials: [0] } },
  ],
  materials: [MAT0],
  ...(o.over || {}),
});

const PREFABS = {
  a: prefab('a'),
  loo: prefab('loo', { loop: true }),
  child: prefab('child'),
  b: prefab('b'),
  b2: prefab('b2'),
  pa: prefab('pa', { pauseKey: 'child', pauseDelay: 0.3 }),
  'plugin:p1': prefab('plugin:p1'),
};

class Lib {
  constructor(keys, have) {
    this.available = true;
    this.map = new Map(Object.entries(keys));
    this.defs = new Set(have);
    this.loaders = new Map();
  }
  has(k) { return this.defs.has(k); }
  def(k) { return this.map.has(k) ? this.map.get(k) : (this.defs.has(k) ? null : undefined); }
  load(k) {
    return { then: (ok) => { if (!this.loaders.has(k)) this.loaders.set(k, []); this.loaders.get(k).push(ok); } };
  }
  resolve(k) {
    if (!PREFABS[k]) return;
    const def = M.compileEffect(PREFABS[k], {});
    this.map.set(k, def);
    for (const ok of this.loaders.get(k) || []) ok(def);
    this.loaders.delete(k);
  }
  mesh() { return null; }
  dropImages() {}
}

const descentDefs = {};
for (const [k, d] of Object.entries(PREFABS)) descentDefs[k] = M.compileEffect(d, {});

const makeCtx = (tier, camSpec) => {
  const cam = new P.Camera(camSpec || CAMS[0]);
  const lib = new Lib(descentDefs, Object.keys(PREFABS));
  // 'b'/'b2' 尚未装载：从 map 里拿掉（defs 里仍登记 → 走 pending）
  lib.map.delete('b'); lib.map.delete('b2');
  const Px = { Container: class { destroy() {} } };
  return {
    ctx: { P: Px, renderer: {}, lib, cam: () => cam, tier },
    lib, cam,
  };
};

const runScript = (tier, camSpec, ops) => {
  const { ctx, lib } = makeCtx(tier, camSpec);
  const fx = new S.OfficialFx(ctx);
  // 一个不画的 GPU 桩：_prepare 会 upload(fd)，stats 会读计数
  fx.glr = {
    upload() {}, setHeightfield() {}, program() {}, texture() { return true; },
    stats: { draws: 0, tris: 0, programs: 0, textures: 0, texBytes: 0 }, destroy() {},
  };
  const handles = {};
  const out = [];
  let preparedOnce = false;
  const fd = new G.FrameData();

  const placeOf = (o) => (o ? { ...o } : {});
  const snap = (tag) => {
    const geo = preparedOnce ? {
      ground: fx.items.ground.map((e) => ({
        part: e.part, node: e.node, submesh: e.submesh, order: e.order, layer: e.layer, dist: e.dist,
        ground: e.ground, meshKey: e.meshKey, kind: e.kind, first: e.first, count: e.count,
        mat: e.mat && { key: e.mat.key, family: e.mat.family, queue: e.mat.queue },
        ov: e.ov ? Object.keys(e.ov).sort() : null,
      })),
      over: fx.items.over.map((e) => ({
        part: e.part, node: e.node, submesh: e.submesh, order: e.order, layer: e.layer, dist: e.dist,
        ground: e.ground, meshKey: e.meshKey, kind: e.kind, first: e.first, count: e.count,
        mat: e.mat && { key: e.mat.key, family: e.mat.family, queue: e.mat.queue },
        ov: e.ov ? Object.keys(e.ov).sort() : null,
      })),
      vpB: Array.from(fx.vpB), vpU: Array.from(fx.vpU), camU: Array.from(fx.camU),
      fd: [fx.fd.nq, fx.fd.nm, fx.fd.ns, fx.fd.ni],
    } : null;
    return {
      tag, tier: fx.tier, active: fx.active, time: fx.time, frame: fx.frameNo, particles: fx.particles,
      dropped: fx.dropped, effects: fx.effects.length, pending: fx.pending.length, pooled: fx.pooled,
      warm: fx.warmQueue.length, pool: fx.pool.size, needDepth: fx.needDepth,
      warmq: fx.warmQueue.map((w) => ({ id: w.id, kind: w.kind ?? null, tex: w.tex ?? null, tries: w.tries })),
      list: fx.effects.map((e) => ({
        key: e.def.key, state: e.state, time: e.time, ttl: e.ttl, fade: e.fade ?? null, started: e.started,
        paused: e.pausedBy, done: e.done,
      })),
      handles: Object.fromEntries(Object.entries(handles).filter(([, h]) => h).map(([k, h]) => [k, {
        effect: !!h.effect, cancelled: h.cancelled, done: h.done, alive: h.alive,
      }])),
      geo,
    };
  };

  for (const op of ops) {
    switch (op.op) {
      case 'spawn': handles[op.tag] = fx.spawn(op.key, placeOf(op.place), op.opts || {}); break;
      case 'spawnMany': for (let i = 0; i < op.n; i++) fx.spawn(op.key, placeOf(op.place), op.opts || {}); break;
      case 'update': for (let i = 0; i < op.n; i++) fx.update(op.dt); break;
      case 'resolve': lib.resolve(op.key); break;
      case 'stop': handles[op.tag]?.stop(op.hit ? { hit: true } : {}); break;
      case 'kill': handles[op.tag]?.kill(); break;
      case 'place': handles[op.tag]?.place(placeOf(op.place)); break;
      case 'clear': fx.clear(); break;
      case 'tier': fx.setTier(op.value); break;
      case 'warm': fx.warm(op.keys); break;
      case 'prepare': fx._prepare({ screen: { width: op.W, height: op.H } }); preparedOnce = true; break;
      case 'snap': out.push(snap(op.tag)); break;
      case 'stats': out.push({ tag: 'stats', stats: fx.stats() }); break;
      case 'frameStats': fx.frameStats(); out.push({ tag: 'frameStats' }); break;
      default: throw new Error('unknown op ' + op.op);
    }
  }
  return out;
};

const LIFE_OPS = [
  { op: 'snap', tag: 'init' },
  { op: 'spawn', tag: 'h1', key: 'a', place: { pos: [10.2, 9.1, 0.05], yaw: 0.4, mirror: true, groundZ: 0 }, opts: { seed: 7 } },
  { op: 'spawn', tag: 'hL', key: 'loo', place: { pos: [10.5, 9.5, 0] }, opts: { loop: true, seed: 9 } },
  { op: 'spawn', tag: 'hB', key: 'b', place: { pos: [10, 9, 0] } },
  { op: 'spawn', tag: 'hAbsent', key: 'c' },
  { op: 'spawn', tag: 'hUnknown', key: 'zzz' },
  { op: 'snap', tag: 's0' },
  { op: 'update', dt: 1 / 30, n: 4 },
  { op: 'snap', tag: 's1' },
  { op: 'resolve', key: 'b' },
  { op: 'snap', tag: 's2' },
  { op: 'stop', tag: 'h1', hit: true },
  { op: 'update', dt: 1 / 30, n: 3 },
  { op: 'snap', tag: 's3' },
  { op: 'update', dt: 1 / 30, n: 30 },
  { op: 'snap', tag: 's4' },
  { op: 'spawn', tag: 'h1b', key: 'a', place: { pos: [10, 9, 0] }, opts: { seed: 8 } },
  { op: 'snap', tag: 's5' },
  { op: 'spawn', tag: 'hPa', key: 'pa', place: { pos: [10, 9, 0] }, opts: { owner: 'u1', seed: 11 } },
  { op: 'spawn', tag: 'hCh', key: 'child', place: { pos: [10, 9, 0] }, opts: { owner: 'u1', seed: 12 } },
  { op: 'update', dt: 0.05, n: 7 },
  { op: 'snap', tag: 's6' },
  { op: 'update', dt: 0.05, n: 10 },
  { op: 'snap', tag: 's7' },
  { op: 'clear' },
  { op: 'snap', tag: 's8' },
  { op: 'tier', value: 'lite' },
  { op: 'spawn', tag: 'hLit', key: 'a', place: { pos: [10, 9, 0] }, opts: { seed: 5 } },
  { op: 'snap', tag: 's9' },
  { op: 'tier', value: 'full' },
  { op: 'snap', tag: 's10' },
  { op: 'warm', keys: ['a', 'child'] },
  { op: 'snap', tag: 's11' },
  { op: 'spawn', tag: 'hLate', key: 'b2', place: { pos: [10, 9, 0] } },
  { op: 'update', dt: 0.1, n: 7 },
  { op: 'resolve', key: 'b2' },
  { op: 'snap', tag: 's12' },
  { op: 'place', tag: 'hL', place: { yaw: 1.25, groundZ: 0.5 } },
  { op: 'snap', tag: 's13' },
  { op: 'stats' },
  { op: 'frameStats' },
];

const CAP_OPS = [
  { op: 'spawn', tag: 'base', key: 'a', place: { pos: [10, 9, 0] }, opts: { important: true, seed: 3 } },
  { op: 'spawnMany', key: 'loo', place: { pos: [10, 9, 0] }, n: 95, opts: { loop: true } },
  { op: 'snap', tag: 'c0' },
  { op: 'spawn', tag: 'over', key: 'a', place: { pos: [10, 9, 0] } },
  { op: 'spawn', tag: 'plug', key: 'plugin:p1', place: { pos: [10, 9, 0] } },
  { op: 'snap', tag: 'c1' },
  { op: 'spawnMany', key: 'loo', place: { pos: [10, 9, 0] }, n: 200, opts: { loop: true } },
  { op: 'snap', tag: 'c2' },
  { op: 'stats' },
];

const PREP_OPS = [
  { op: 'spawn', tag: 'h1', key: 'a', place: { pos: [10.2, 9.1, 0.05], yaw: 0.4, mirror: true, groundZ: 0 }, opts: { seed: 21 } },
  { op: 'spawn', tag: 'h2', key: 'a', place: { pos: [11.4, 9.6, 0] }, opts: { seed: 22 } },
  { op: 'spawn', tag: 'h3', key: 'child', place: { pos: [9.5, 8.4, 0] }, opts: { seed: 23 } },
  { op: 'update', dt: 1 / 30, n: 3 },
  { op: 'prepare', W: 1280, H: 720 },
  { op: 'snap', tag: 'p0' },
  { op: 'update', dt: 1 / 30, n: 2 },
  { op: 'prepare', W: 960, H: 540 },
  { op: 'snap', tag: 'p1' },
  { op: 'stats' },
];

const scripts = [
  { name: 'life', tier: 'full', cam: CAMS[0], ops: LIFE_OPS },
  { name: 'caps', tier: 'lite', cam: CAMS[0], ops: CAP_OPS },
  { name: 'prepare', tier: 'full', cam: CAMS[1], ops: PREP_OPS },
];
for (const s of scripts) {
  const out = runScript(s.tier, s.cam, s.ops);
  add('vfxsystem.script.' + s.name, { name: s.name, out }, { name: s.name, tier: s.tier, cam: s.cam, ops: s.ops, prefabs: PREFABS });
}

mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'checks', checks.length);
