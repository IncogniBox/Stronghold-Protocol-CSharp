// tools/dump-vfx-geom.mjs
//
// public/js/render/vfx/geom.js 的基线：粒子四边形 / 网格实例、mesh 实例、ribbon / trail、蒙皮网格、LineRenderer 的
// 顶点与索引缓冲（FrameData，Float32Array 语义）。
// 用法：node tools/dump-vfx-geom.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxgeom.dump.json');

const M = await import('../reference/app/public/js/render/vfx/geom.js');
const P = await import('../reference/app/public/js/render/vfx/psys.js');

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

const GRAD = { mode: 'blend', color: [[0, 1, 0.5, 0.2], [1, 0.2, 0.8, 1]], alpha: [[0, 1], [1, 0]] };

const PS_G = {
  lengthInSec: 2, looping: true, startDelay: 0, simulationSpeed: 1, moveWithTransform: 0, scalingMode: 1,
  autoRandomSeed: false, randomSeed: 909,
  InitialModule: {
    maxNumParticles: 40, startLifetime: { min: 0.5, max: 0.8 }, startSpeed: { min: 0.4, max: 1.2 },
    size3D: true, startSize: { min: 0.2, max: 0.5 }, startSizeY: { min: 0.3, max: 0.7 }, startSizeZ: 0.4,
    rotation3D: true, startRotation: { min: -1, max: 1 }, startRotationX: { min: -0.3, max: 0.3 }, startRotationY: 0.5,
    startColor: { gradient: GRAD }, gravityModifier: { min: 0, max: 0.2 },
  },
  ShapeModule: { type: 2, radius: { value: 0.3 } },
  EmissionModule: { rateOverTime: 12, rateOverDistance: 0, m_Bursts: [{ time: 0.1, countCurve: 2, cycleCount: 1 }] },
  SizeModule: { separateAxes: true, curve: { scalar: 1, curve: [[0, 1], [1, 0.3]] }, y: 0.8, z: { min: 0.5, max: 1 } },
  RotationModule: { separateAxes: false, curve: { min: -0.5, max: 0.5 } },
  ColorModule: { gradient: GRAD },
  VelocityModule: { x: { min: -0.2, max: 0.2 }, y: { min: 0, max: 0.4 }, z: 0, inWorldSpace: false },
  SizeBySpeedModule: { separateAxes: true, curve: { min: 0.6, max: 1 }, y: { min: 0.5, max: 1.2 }, z: 1, range: [0, 2] },
  ColorBySpeedModule: { gradient: GRAD, range: [0, 1.5] },
  UVModule: {
    tilesX: 4, tilesY: 2, animationType: 0, frameOverTime: { scalar: 1, curve: [[0, 0], [1, 0.99]] },
    startFrame: { min: 0, max: 0.5 }, cycles: 2, flipU: 0.4, flipV: 0.3, rowMode: 1,
  },
  TrailModule: {
    mode: 0, ratio: 0.8, lifetime: { min: 0.2, max: 0.5 }, minVertexDistance: 0.02,
    dieWithParticles: false, worldSpace: false, sizeAffectsWidth: true, widthOverTrail: { min: 0.05, max: 0.15 },
    inheritParticleColor: true, colorOverLifetime: [1, 1, 1, 1], colorOverTrail: { min: [1, 1, 1, 1], max: [0.5, 0.2, 0.1, 0.5] },
    textureMode: 1,
  },
  CustomDataModule: { mode0: 1, vectorComponentCount0: 3, vector0_0: { min: 0, max: 1 }, vector0_1: 0.5, vector0_2: { scalar: 1, curve: [[0, 0], [1, 1]] } },
};
const PSR_G = { m_UseCustomVertexStreams: true, vertexStreams: ['Position', 'UV', 'Custom1XYZ', 'AgePercent', 'StableRandomXY', 'VaryingRandomX', 'Speed', 'Velocity', 'Center', 'Rotation', 'AnimFrame', 'InvStartLifetime'] };

const PS_R = {
  lengthInSec: 2, looping: true, startDelay: 0, simulationSpeed: 1, moveWithTransform: 0, scalingMode: 1,
  autoRandomSeed: false, randomSeed: 55,
  InitialModule: { maxNumParticles: 20, startLifetime: { min: 0.6, max: 1 }, startSpeed: 0.5, startSize: 0.3, startColor: [1, 0.8, 0.4, 1], gravityModifier: 0 },
  ShapeModule: { type: 10, radius: { value: 0.2 } },
  EmissionModule: { rateOverTime: 30, rateOverDistance: 0, m_Bursts: [] },
  TrailModule: {
    mode: 1, lifetime: 0.5, minVertexDistance: 0.01, dieWithParticles: true, worldSpace: false,
    sizeAffectsWidth: true, widthOverTrail: { min: 0.1, max: 0.3 }, inheritParticleColor: true,
    colorOverTrail: { min: [1, 1, 1, 1], max: [1, 1, 1, 0.2] }, textureMode: 0,
  },
};
const PSR_R = null;

const PS_U1 = JSON.parse(JSON.stringify(PS_G));
PS_U1.autoRandomSeed = false; PS_U1.randomSeed = 31;
PS_U1.UVModule = { ...PS_U1.UVModule, timeMode: 1, speedRange: [0.2, 1.2] };
const PS_U2 = JSON.parse(JSON.stringify(PS_G));
PS_U2.autoRandomSeed = false; PS_U2.randomSeed = 32;
PS_U2.UVModule = { ...PS_U2.UVModule, animationType: 1, rowMode: 0, rowIndex: 1, timeMode: 2, fps: 12, flipU: 0, flipV: 0.5 };

const SYSTEMS = [
  {
    name: 'g', ps: PS_G, psr: PSR_G, seed: 2024, emission: 1, overrides: [],
    frames: [FR(10, 9, 0), FR(10.1, 9, 0.05), FR(10.2, 9.05, 0.1), FR(10.2, 9.05, 0.1, 1.3, 1.3, 1.3),
      FR(10.3, 9.1, 0.15, 1, 0.6, 1.5), FR(10.3, 9.1, 0.15, 1, 0.6, 1.5), FR(10.3, 9.1, 0.15, 1, 0.6, 1.5),
      FR(10.3, 9.1, 0.15, 1, 0.6, 1.5)],
    dts: [0.05, 0.1, 0.0334, 0.1, 0.2, 0.1, 0.05],
  },
  {
    name: 'r', ps: PS_R, psr: PSR_R, seed: 77, emission: 1, overrides: [],
    frames: [FR(10, 9, 0), FR(10, 9, 0), FR(10, 9, 0), FR(10, 9, 0), FR(10, 9, 0), FR(10, 9, 0)],
    dts: [0.05, 0.1, 0.1, 0.1, 0.1],
  },
  {
    name: 'u1', ps: PS_U1, psr: PSR_G, seed: 11, emission: 1, overrides: [],
    frames: [FR(10, 9, 0), FR(10, 9, 0), FR(10, 9, 0), FR(10, 9, 0), FR(10, 9, 0)],
    dts: [0.05, 0.1, 0.1, 0.1],
  },
  {
    name: 'u2', ps: PS_U2, psr: PSR_G, seed: 12, emission: 1, overrides: [],
    frames: [FR(10, 9, 0), FR(10, 9, 0), FR(10, 9, 0), FR(10, 9, 0), FR(10, 9, 0)],
    dts: [0.05, 0.1, 0.1, 0.1],
  },
];

const CAM = { tilt: 30, pos: [10, 9, 0], viewportH: 720, fovY: 0.6 };

const runSys = (s) => {
  const def = P.compileSystem(s.ps, s.psr, {});
  const ps = new P.PSys(def, { seed: s.seed, emission: s.emission });
  for (const [p, v] of s.overrides) ps.overrideField(p, v);
  ps.play(s.frames[0]);
  for (let i = 1; i < s.frames.length; i++) ps.update(s.dts[i - 1], s.frames[i]);
  return ps;
};
const sysBy = {};
for (const s of SYSTEMS) sysBy[s.name] = runSys(s);
const cam = M.cameraBasis(CAM.tilt, CAM.pos, CAM.viewportH, CAM.fovY);

const fdOut = (fd, ret) => ({
  ret,
  nq: fd.nq, nm: fd.nm, ns: fd.ns, ni: fd.ni,
  quad: Array.from(fd.quad.subarray(0, fd.nq * 27)),
  mesh: Array.from(fd.mesh.subarray(0, fd.nm * 30)),
  strip: Array.from(fd.strip.subarray(0, fd.ns * 12)),
  index: Array.from(fd.index.subarray(0, fd.ni)),
});

const cases = [];
const addCase = (name, kind, spec, fn) => {
  const fd = new M.FrameData();
  const ret = fn(fd);
  cases.push({ name, kind, spec, out: fdOut(fd, ret === undefined ? null : ret) });
};

const RENDERERS = [
  {
    mode: 'billboard', align: 'billboard', sortMode: 1, pivot: [0.5, -0.25], flip: [0.5, 0.3], tint: [0.9, 1, 0.8, 1],
    maxSize: 0.6, minSize: 0.02, streams: M.streamLayout(PSR_G),
  },
  { mode: 'billboard', align: 'local', sortMode: 2, pivot: null, flip: null, tint: null, maxSize: 0, minSize: 0 },
  { mode: 'billboard', align: 'world', sortMode: 3, pivot: [0, 0.5], flip: null, tint: [1, 1, 1, 0.5], maxSize: 0, minSize: 0 },
  { mode: 'horizontal', align: 'billboard', sortMode: 0, pivot: null, flip: [1, 0], tint: null, maxSize: 0, minSize: 0 },
  { mode: 'vertical', align: 'billboard', sortMode: 0, pivot: [0.2, 0], flip: [0, 1], tint: null, maxSize: 0, minSize: 0 },
  {
    mode: 'stretch', align: 'billboard', sortMode: 1, pivot: [0.3, 0.2], flip: null, tint: null,
    lengthScale: 2, velocityScale: 0.5, maxSize: 0, minSize: 0,
  },
  { mode: 'mesh', align: 'velocity', sortMode: 3, pivot: [0.1, -0.2, 0.3], flip: [0.5, 0.5], tint: [0.7, 0.7, 1, 1], maxSize: 0, minSize: 0, meshData: {} },
  { mode: 'mesh', align: 'world', sortMode: 2, pivot: null, flip: null, tint: null, maxSize: 0, minSize: 0, meshData: {} },
  { mode: 'mesh', align: 'local', sortMode: 0, pivot: null, flip: null, tint: null, maxSize: 0, minSize: 0, meshData: {} },
  { mode: 'mesh', align: 'facing', sortMode: 0, pivot: null, flip: null, tint: null, maxSize: 0, minSize: 0, meshData: {} },
];

for (let k = 0; k < RENDERERS.length; k++) {
  const r = RENDERERS[k];
  addCase('particles' + k, 'particles', { sys: 'g', r, cam: CAM, frameNo: 3 },
    (fd) => M.buildParticles(sysBy.g, r, cam, fd, 3));
}

addCase('meshInstance', 'meshInstance', { m: [1.2, 0, 0, 0, 0, 0.8, 0, 0, 0, 0, 1, 0, 11, 9.5, 0.2, 1], tint: [0.5, 0.6, 0.7, 1] },
  (fd) => M.buildMeshInstance([1.2, 0, 0, 0, 0, 0.8, 0, 0, 0, 0, 1, 0, 11, 9.5, 0.2, 1], fd, [0.5, 0.6, 0.7, 1]));

addCase('trails', 'trails', { sys: 'g', cam: CAM, tint: [1, 0.9, 0.8, 1] }, (fd) => M.buildParticleTrails(sysBy.g, cam, fd, [1, 0.9, 0.8, 1]));
addCase('trailsRibbon', 'trails', { sys: 'r', cam: CAM, tint: null }, (fd) => M.buildParticleTrails(sysBy.r, cam, fd, null));
addCase('uvSpeed', 'particles', { sys: 'u1', r: { mode: 'billboard', align: 'billboard', sortMode: 0, pivot: null, flip: null, tint: null, maxSize: 0, minSize: 0 }, cam: CAM, frameNo: 2 },
  (fd) => M.buildParticles(sysBy.u1, { mode: 'billboard', align: 'billboard', sortMode: 0, pivot: null, flip: null, tint: null, maxSize: 0, minSize: 0 }, cam, fd, 2));
addCase('uvTime', 'particles', { sys: 'u2', r: { mode: 'billboard', align: 'billboard', sortMode: 0, pivot: null, flip: null, tint: null, maxSize: 0, minSize: 0 }, cam: CAM, frameNo: 2 },
  (fd) => M.buildParticles(sysBy.u2, { mode: 'billboard', align: 'billboard', sortMode: 0, pivot: null, flip: null, tint: null, maxSize: 0, minSize: 0 }, cam, fd, 2));

const MESH_DATA = {
  positions: [0, 0, 0, 1, 0, 0, 1, 1, 0, 0, 1, 0, 2, 0, 0.5, 2, 1, 0.5],
  normals: [0, 0, 1, 0, 0, 1, 0, 0, 1, 0, 0, 1, 0, 1, 0, 0, 1, 0],
  uv0: [0, 0, 1, 0, 1, 1, 0, 1, 0, 0, 1, 1],
  colors: [255, 255, 255, 255, 255, 0, 0, 255, 0, 255, 0, 255, 0, 0, 255, 255, 128, 128, 128, 255, 255, 255, 0, 255],
  boneWeights: [1, 0, 0.7, 0.3, 0.5, 0.5, 0.2, 0.8, 1, 0, 0.4, 0.6],
  boneIndices: [0, 1, 0, 1, 0, 1, 0, 1, 0, 1, 0, 1],
  bindPoses: [
    [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1],
    [1, 0, 0, 0.5, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1],
  ],
  submeshes: [[0, 1, 2, 2, 3, 0], [2, 3, 4]],
};
const BONES = [
  [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 10, 9, 0, 1],
  [0, 1, 0, 0, -1, 0, 0, 0, 0, 0, 1, 0, 10.5, 9.2, 0.1, 1],
];
addCase('skinned1', 'skinned', { meshData: MESH_DATA, bones: BONES, submesh: 0, tint: [1, 0.5, 0.5, 1] },
  (fd) => M.buildSkinned(MESH_DATA, BONES, 0, fd, [1, 0.5, 0.5, 1]));
addCase('skinned2', 'skinned', { meshData: MESH_DATA, bones: [BONES[0], null], submesh: 1, tint: null },
  (fd) => M.buildSkinned(MESH_DATA, [BONES[0], null], 1, fd, null));
addCase('skinnedNoSkin', 'skinned', { meshData: { positions: [0, 0, 0], normals: [0, 0, 1], submeshes: [[]] }, bones: [], submesh: 0, tint: null },
  (fd) => M.buildSkinned({ positions: [0, 0, 0], normals: [0, 0, 1], submeshes: [[]] }, [], 0, fd, null));

const LINES = [[10, 9, 0], [10.5, 9.2, 0.1], [11, 9.1, 0.2], [11.5, 9.5, 0.05], [12, 9.3, 0]];
const LM = [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 10, 9, 0, 1];
addCase('linesWorld', 'lines', { points: LINES, world: true, m: LM, loop: false }, (fd) => {
  const out = new Float32Array(LINES.length * 3);
  return { n: M.linePoints(LINES, true, LM, false, out), pts: Array.from(out) };
});
addCase('linesLocalLoop', 'lines', { points: LINES, world: false, m: LM, loop: true }, (fd) => {
  const out = new Float32Array((LINES.length + 1) * 3);
  return { n: M.linePoints(LINES, false, LM, true, out), pts: Array.from(out) };
});

const STRIDE_INPUTS = [
  MESH_DATA,
  { positions: [0, 0, 0], boneIndices: [0, 1, 0, 1], bindPoses: [[1]] },
  { positions: [0, 0, 0, 1, 1, 1], boneIndices: [0, 1, 2], bindPoses: [[1]] },
  {},
];
const SKIN_STRIDES = STRIDE_INPUTS.map((m) => M.skinStride(m));
const LAYOUTS = [M.streamLayout(PSR_G), M.streamLayout({ m_UseCustomVertexStreams: true, vertexStreams: ['UV', 'UV2', 'Color', 'Normal'] }),
  M.streamLayout({ vertexStreams: ['UV'] }), M.streamLayout(null)];

add('vfxgeom.run', {
  channels: cases.map((c) => ({ name: c.name, out: c.out })),
  strides: SKIN_STRIDES,
  layouts: LAYOUTS,
}, {
  systems: SYSTEMS,
  channels: cases.map((c) => ({ name: c.name, kind: c.kind, spec: c.spec })),
  cam: CAM,
  skin: MESH_DATA,
  strides: STRIDE_INPUTS,
  lines: { points: LINES, m: LM },
  layouts: [PSR_G, { m_UseCustomVertexStreams: true, vertexStreams: ['UV', 'UV2', 'Color', 'Normal'] },
    { vertexStreams: ['UV'] }, null],
});

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length, 'geo', cases.map((c) => c.name + ':' + (c.out.ret ? (c.out.ret.count ?? c.out.ret.n ?? c.out.ret) : 'null')).join(' '));
