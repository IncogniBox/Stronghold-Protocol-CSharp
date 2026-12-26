// tools/dump-vfx-psys.mjs
//
// public/js/render/vfx/psys.js 的基线：编译后的粒子系统实例逐帧状态（发射 / 出生 / 力 / 速度 / 限速 / 噪声 /
// 生命周期曲线 / trail / 子发射器触发 / prewarm）。快照含每颗粒子的全部字段（Float32Array 值）、trail 缓冲与
// 孤立 trail。
// 用法：node tools/dump-vfx-psys.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxpsys.dump.json');

const M = await import('../reference/app/public/js/render/vfx/psys.js');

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

const FR = (tx, ty, tz, sx = 1, sy = 1, sz = 1) => ({
  m: [sx, 0, 0, 0, 0, sy, 0, 0, 0, 0, sz, 0, tx, ty, tz, 1],
  scale: [sx, sy, sz],
});

const snap = (ps) => {
  const n = ps.count;
  const f = (a) => Array.from(a.subarray(0, n));
  return {
    count: n, playing: ps.playing, emitting: ps.emitting, time: ps.time, delay: ps.delay, loops: ps.loops,
    acc: ps.acc, accDist: ps.accDist, burstNext: ps.burstNext.slice(), deaths: ps.deaths, started: ps.started,
    orphans: ps.orphans.length, pending: ps.pending.length,
    px: f(ps.px), py: f(ps.py), pz: f(ps.pz), vx: f(ps.vx), vy: f(ps.vy), vz: f(ps.vz),
    tvx: f(ps.tvx), tvy: f(ps.tvy), tvz: f(ps.tvz), age: f(ps.age), life: f(ps.life),
    sx: f(ps.sx), sy: f(ps.sy), sz: f(ps.sz), rx: f(ps.rx), ry: f(ps.ry), rz: f(ps.rz),
    cr: f(ps.cr), cg: f(ps.cg), cb: f(ps.cb), ca: f(ps.ca), subAcc: f(ps.subAcc),
    seed: Array.from(ps.seed.subarray(0, n)),
    trailHead: ps.trailHead ? Array.from(ps.trailHead.subarray(0, n)) : [],
    trailLen: ps.trailLen ? Array.from(ps.trailLen.subarray(0, n)) : [],
    trailBuf: ps.trailBuf ? Array.from(ps.trailBuf.subarray(0, n * 24 * 4)) : [],
    orphansData: ps.orphans.map((o) => ({
      n: o.n, t: o.t, life: o.life, seed: o.seed, sx: o.sx, r: o.r, g: o.g, b: o.b, a: o.a,
      ageAtDeath: o.ageAtDeath, plife: o.plife, pts: Array.from(o.pts),
    })),
  };
};

const GRAD = { mode: 'blend', color: [[0, 1, 0.5, 0.2], [1, 0.2, 0.8, 1]], alpha: [[0, 1], [0.6, 0.8], [1, 0]] };

// —— 1. 局部空间：大部分模块 ——
const PS_A = {
  lengthInSec: 2, looping: true, prewarm: false, startDelay: { min: 0, max: 0.3 },
  simulationSpeed: 1.2, moveWithTransform: 0, scalingMode: 1, autoRandomSeed: false, randomSeed: 12345,
  InitialModule: {
    maxNumParticles: 100,
    startLifetime: { scalar: 1, curve: [[0, 0.6], [1, 1.2]] },
    startSpeed: { min: 1, max: 3 },
    size3D: true, startSize: { scalar: 1, curve: [[0, 0.2], [1, 0.5]] },
    startSizeY: { scalar: 1, curve: [[0, 0.4], [1, 0.1]] }, startSizeZ: { min: 0.2, max: 0.6 },
    rotation3D: true, startRotation: { min: -1.2, max: 1.2 }, startRotationX: { min: -0.5, max: 0.5 },
    startRotationY: { scalar: 1, curve: [[0, 0], [1, 2]] }, randomizeRotationDirection: 0.5,
    startColor: { gradient: GRAD }, gravityModifier: { min: 0.05, max: 0.25 },
  },
  ShapeModule: { type: 2, radius: { value: 0.4 }, randomDirectionAmount: 0.2, randomPositionAmount: 0.1 },
  EmissionModule: {
    rateOverTime: { scalar: 1, curve: [[0, 24], [1, 6]] }, rateOverDistance: 0,
    m_Bursts: [
      { time: 0.15, countCurve: { min: 1, max: 3 }, cycleCount: 2, repeatInterval: 0.5, probability: 0.8 },
      { time: 0.4, countCurve: 2, cycleCount: 0, repeatInterval: 0.4, probability: 1 },
    ],
  },
  SizeModule: { separateAxes: false, curve: { scalar: 1, curve: [[0, 1], [1, 0.2]] } },
  RotationModule: { separateAxes: true, x: { min: -1, max: 1 }, y: { min: -2, max: 0 }, curve: { min: 0.5, max: 1.5 } },
  ColorModule: { gradient: GRAD },
  VelocityModule: {
    x: { min: -0.5, max: 0.5 }, y: { min: 0, max: 1 }, z: 0,
    orbitalX: { min: 0.1, max: 0.4 }, orbitalY: 0, orbitalZ: { min: -0.3, max: 0.3 },
    orbitalOffsetX: 0.2, orbitalOffsetY: { min: -0.1, max: 0.1 }, orbitalOffsetZ: 0,
    radial: { min: 0, max: 2 }, speedModifier: { scalar: 1, curve: [[0, 1], [1, 0.8]] }, inWorldSpace: false,
  },
  ClampVelocityModule: {
    separateAxis: false, magnitude: { min: 1, max: 2 }, dampen: 0.5, drag: { min: 0.1, max: 0.2 },
    multiplyDragByParticleSize: false, multiplyDragByParticleVelocity: true, inWorldSpace: false,
  },
  ForceModule: { x: { min: 0, max: 1 }, y: 0, z: { min: -0.5, max: 0 }, inWorldSpace: false, randomizePerFrame: true },
  InheritVelocityModule: { m_Mode: 0, m_Curve: { min: 0.2, max: 0.5 } },
  NoiseModule: {
    strength: { min: 0.1, max: 0.5 }, separateAxes: true, strengthY: { min: 0, max: 0.3 },
    strengthZ: { min: 0.1, max: 0.2 }, frequency: 0.8, scrollSpeed: { min: 0, max: 1 },
    octaves: 2, octaveMultiplier: 0.5, octaveScale: 2, positionAmount: { min: 0.2, max: 1 },
    rotationAmount: { min: 0, max: 0.6 },
  },
  UVModule: {
    tilesX: 2, tilesY: 3, animationType: 0, frameOverTime: { scalar: 1, curve: [[0, 0], [1, 1]] },
    startFrame: { min: 0, max: 1 }, cycles: 1, flipU: 0.1, rowMode: 0,
  },
  TrailModule: {
    mode: 0, ratio: 1, lifetime: { min: 0.5, max: 1 }, minVertexDistance: 0.05,
    dieWithParticles: false, worldSpace: true, sizeAffectsWidth: true, widthOverTrail: { min: 0.1, max: 0.2 },
  },
  SizeBySpeedModule: { separateAxes: false, curve: { min: 0.5, max: 1 }, range: [0, 3] },
  RotationBySpeedModule: { separateAxes: true, x: 1, y: { min: -1, max: 1 }, curve: 2, range: [0, 4] },
  ColorBySpeedModule: { gradient: GRAD, range: [0, 2] },
  LifetimeByEmitterSpeedModule: { m_Curve: { min: 0.5, max: 1.5 }, m_Range: [0, 2] },
  CustomDataModule: {
    mode0: 1, vectorComponentCount0: 2, vector0_0: { min: 0, max: 1 }, vector0_1: 0.5,
    mode1: 2, color1: [1, 1, 1, 1],
  },
  SubModule: { subEmitters: [{ type: 0, properties: 3, emitProbability: 0.5, emitter: { node: 'child' } }] },
};
const PSR_A = { m_UseCustomVertexStreams: true, vertexStreams: ['UV', 'Custom1XY'] };

// —— 2. 世界空间：rate over distance、零缩放的逆、startColor 覆写 ——
const PS_B = {
  lengthInSec: 1.5, looping: false, prewarm: false, startDelay: { min: 0, max: 0 },
  simulationSpeed: 1, moveWithTransform: 1, scalingMode: 1, autoRandomSeed: false, randomSeed: 777,
  InitialModule: {
    maxNumParticles: 60, startLifetime: { min: 0.4, max: 0.9 }, startSpeed: { min: 0.5, max: 2 },
    size3D: false, startSize: { min: 0.1, max: 0.3 },
    startColor: { min: [1, 0.5, 0.25, 1], max: [0.2, 0.4, 1, 0.6] }, gravityModifier: 0,
  },
  ShapeModule: { type: 4, angle: 30, radius: { value: 0.3 } },
  EmissionModule: {
    rateOverTime: 6, rateOverDistance: { min: 1, max: 3 },
    m_Bursts: [{ time: 0, countCurve: { min: 2, max: 4 }, cycleCount: 1, repeatInterval: 0.5, probability: 1 }],
  },
  ForceModule: { x: 0, y: { min: -1, max: 0 }, z: 0, inWorldSpace: true, randomizePerFrame: false },
  InheritVelocityModule: { m_Mode: 1, m_Curve: { min: 0.1, max: 0.3 } },
  TrailModule: { mode: 0, lifetime: 0.4, minVertexDistance: 0.1, dieWithParticles: true, worldSpace: false },
};
const PSR_B = null;

// —— 3. prewarm + 不发射的计时父节点 ——
const PS_C = {
  lengthInSec: 0.5, looping: true, prewarm: true, startDelay: { min: 0, max: 0 }, simulationSpeed: 1,
  moveWithTransform: 0, scalingMode: 0, autoRandomSeed: false, randomSeed: 4242,
  InitialModule: {
    maxNumParticles: 40, startLifetime: { min: 0.2, max: 0.4 }, startSpeed: 1, startSize: 0.25,
    startColor: [1, 1, 1, 1], gravityModifier: 0,
  },
  ShapeModule: { type: 10, radius: { value: 0.2 } },
  EmissionModule: { rateOverTime: 20, rateOverDistance: 0, m_Bursts: [{ time: 0, countCurve: 3, cycleCount: 1 }] },
};
const PSR_C = null;

const PS_D = { lengthInSec: 0.3, looping: false, simulationSpeed: 1, moveWithTransform: 0, scalingMode: 1 };
const PSR_D = null;

const SCEN = [
  {
    name: 'local', ps: PS_A, psr: PSR_A, seed: 999, emission: 0.9,
    frames: [
      FR(10, 9, 0), FR(10.1, 9.05, 0.02), FR(10.3, 9.1, 0.05, 1.4, 1.4, 1.4), FR(10.6, 9.2, 0.1, 1, 0.5, 2),
      FR(10.6, 9.2, 0.1, 1, 0.5, 2), FR(10.6, 9.2, 0.1, 1, 0.5, 2), FR(10.6, 9.2, 0.1, 1, 0.5, 2),
      FR(10.6, 9.2, 0.1, 1, 0.5, 2), FR(10.6, 9.2, 0.1, 1, 0.5, 2), FR(10.6, 9.2, 0.1, 1, 0.5, 2),
      FR(10.6, 9.2, 0.1, 1, 0.5, 2), FR(10.6, 9.2, 0.1, 1, 0.5, 2), FR(10.6, 9.2, 0.1, 1, 0.5, 2),
    ],
    dts: [0.016, 0.05, 0.1, 0.0334, 0.2, 0.016, 0.016, 0.5, 0.0334, 0.1, 0.016, 0.016],
    overrides: [['EmissionModule.rateOverTime.scalar', 12], ['SizeModule.curve.scalar', 1.7]],
    trigger: { step: 6, x: 10.2, y: 9.1, z: 0.3 },
  },
  {
    name: 'world', ps: PS_B, psr: PSR_B, seed: 31337, emission: 1,
    frames: [
      FR(10, 9, 0), FR(10.4, 9.05, 0.02), FR(10.9, 9.1, 0.05), FR(11.4, 9.2, 0.1), FR(11.4, 9.2, 0.1, 0, 1, 1),
      FR(11.8, 9.3, 0.15), FR(12.3, 9.4, 0.2), FR(12.9, 9.5, 0.3), FR(13.6, 9.6, 0.4), FR(14.2, 9.7, 0.5),
      FR(14.2, 9.7, 0.5), FR(14.2, 9.7, 0.5),
    ],
    dts: [0.05, 0.05, 0.1, 0.016, 0.05, 0.1, 0.2, 0.3, 0.1, 0.05, 0.05],
    overrides: [['InitialModule.startColor.maxColor.r', 0.9], ['InitialModule.startColor.minColor.b', 0.1]],
  },
  {
    name: 'prewarm', ps: PS_C, psr: PSR_C, seed: 5, emission: 1,
    frames: [FR(10, 9, 0), FR(10, 9, 0), FR(10, 9, 0), FR(10, 9, 0), FR(10, 9, 0), FR(10, 9, 0), FR(10, 9, 0)],
    dts: [0.016, 0.0334, 0.1, 0.2, 0.05, 0.1],
    overrides: [],
  },
  {
    name: 'noemission', ps: PS_D, psr: PSR_D, seed: 1, emission: 1,
    frames: [FR(10, 9, 0), FR(10, 9, 0), FR(10, 9, 0), FR(10, 9, 0), FR(10, 9, 0)],
    dts: [0.1, 0.1, 0.1, 0.1],
    overrides: [],
  },
];

const out = [];
const spec = [];
for (const s of SCEN) {
  const def = M.compileSystem(s.ps, s.psr, {});
  const ps = new M.PSys(def, { seed: s.seed, emission: s.emission });
  for (const [path, v] of s.overrides) ps.overrideField(path, v);
  ps.play(s.frames[0]);
  const snaps = [snap(ps)];
  for (let i = 1; i < s.frames.length; i++) {
    if (s.trigger && s.trigger.step === i - 1) ps.trigger(s.trigger.x, s.trigger.y, s.trigger.z, null);
    ps.update(s.dts[i - 1], s.frames[i]);
    snaps.push(snap(ps));
  }
  out.push({ name: s.name, snaps });
  console.log(s.name, snaps.map((x) => x.count).join(','));

  spec.push({
    name: s.name, ps: s.ps, psr: s.psr, seed: s.seed, emission: s.emission,
    frames: s.frames, dts: s.dts, overrides: s.overrides, trigger: s.trigger || null,
  });
}

add('vfxpsys.run', out, { scenarios: spec });

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
