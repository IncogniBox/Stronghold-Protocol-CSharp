// tools/dump-vfx-effect.mjs
//
// public/js/render/vfx/effect.js 的基线：prefab 描述符编译（节点 / 父级 / TRS / 粒子系统 / 渲染器 / 剪辑 / 行为）、
// 实例的放置与逐帧更新（层级激活、剪辑 sink、UV 补间/旋转、世界矩阵、系统帧、TrailRenderer 点历史、生命周期）、
// gather + build 出来的绘制条目与几何缓冲。
// 用法：node tools/dump-vfx-effect.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxeffect.dump.json');

const M = await import('../reference/app/public/js/render/vfx/effect.js');
const G = await import('../reference/app/public/js/render/vfx/geom.js');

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
  lengthInSec: 1.2, looping: true, startDelay: 0, simulationSpeed: 1, moveWithTransform: 0, scalingMode: 1,
  autoRandomSeed: false, randomSeed: 808,
  InitialModule: {
    maxNumParticles: 8, startLifetime: { min: 0.3, max: 0.6 }, startSpeed: { min: 0.2, max: 1 },
    size3D: true, startSize: { min: 0.1, max: 0.3 }, startSizeY: 0.2, startSizeZ: { min: 0.1, max: 0.4 },
    startRotation: { min: -0.5, max: 0.5 }, startColor: { gradient: GRAD }, gravityModifier: { min: 0, max: 0.3 },
  },
  ShapeModule: { type: 2, radius: { value: 0.25 } },
  EmissionModule: { rateOverTime: 5, rateOverDistance: 0, m_Bursts: [{ time: 0, countCurve: 2, cycleCount: 1 }] },
  ColorModule: { gradient: GRAD },
  UVModule: { tilesX: 2, tilesY: 1, frameOverTime: { scalar: 1, curve: [[0, 0], [1, 0.9]] }, cycles: 1 },
  TrailModule: {
    mode: 0, lifetime: 0.3, minVertexDistance: 0.02, dieWithParticles: false, worldSpace: false,
    sizeAffectsWidth: true, widthOverTrail: { min: 0.02, max: 0.06 }, textureMode: 0,
  },
};

const MAT0 = { name: 'm0', shader: 'Torappu/Particles/Additive', queue: 'Transparent', keywords: ['_WEIGHT_ON'],
  floats: { _Weight: 1 }, colors: { _Color: [1, 0.5, 0.25, 1] }, textures: { _MainTex: { tex: 'textures/a', st: [1, 1, 0, 0] } } };
const MAT1 = { name: 'm1', shader: 'Legacy Shaders/Particles/Alpha Blended', colors: { _TintColor: [0.2, 0.4, 0.8, 1] } };
const MAT2 = { name: 'm2', shader: 'Torappu/Particles/AlphaBlend', colors: { _Color: [1, 1, 1, 0.7] } };
const MAT3 = { name: 'm3', shader: 'Something/Unknown', colors: { _BaseColor: [0.9, 0.9, 0.1, 1] } };

const CLIPS = [
  {
    name: 'c0', length: 0.5, wrapMode: 0, loop: false, legacy: true,
    curves: [
      { node: 4, type: 'Transform', property: 'localPosition.x', keys: [[0, 0, 0, 0], [0.5, 0.4, 0, 0]] },
      { node: 4, type: 'Transform', property: 'localEulerAnglesRaw.z', keys: [[0, 0, 0, 0], [0.5, 30, 0, 0]] },
      { node: 10, type: 'GameObject', property: 'm_IsActive', keys: [[0, 0, 0, 0], [0.2, 1, 0, 0]] },
      { node: 4, type: 'ParticleSystem', property: 'EmissionModule.rateOverTime.scalar', keys: [[0, 9, 0, 0], [0.5, 2, 0, 0]] },
      { node: 8, type: 'TrailRenderer', property: 'm_Parameters.widthMultiplier', keys: [[0, 1, 0, 0], [0.5, 2.5, 0, 0]] },
      { node: 4, type: 'MeshRenderer', property: 'material._Color.r', keys: [[0, 1, 0, 0], [0.5, 0.25, 0, 0]] },
      { node: 4, type: 'MeshRenderer', property: 'material._Gloss', keys: [[0, 0, 0, 0], [0.5, 1, 0, 0]] },
      { node: null, type: 'Transform', property: 'localPosition.y', keys: [[0, 5, 0, 0]] },
    ],
  },
  {
    name: 'c1', length: 1, wrapMode: 0, loop: true,
    curves: [{ node: 3, type: 'Transform', property: 'localScale.x', keys: [[0, 1, 0, 0], [1, 2, 0, 0]] }],
  },
];

const NODES = [
  { parent: null, pos: [3.5, 2.25, 0], rot: [0, 0, 0, 1], scale: [1, 1, 1], name: 'root',
    behaviours: [
      { class: 'ParticleEffect', fields: {
        _delayToPlay: 0.05, _randomPlayDelay: 0, _delayToFinish: 0.2, _maxLifetime: -1, _isLoop: false,
        _spawnLocation: 5, _holdByOwner: true, _rotateType: 2, _leftIsDefault: true,
        _rotationY: { node: 2 }, _rotationZ: { node: 1 }, _inactiveOnFinish: [{ node: 4 }],
        _mainDir: 1, _useBodyRotation: true,
      } },
      { class: 'FxUVTweener', fields: { xspeed: 0.5, yspeed: -0.25, useSecondMap: true, secondMapName: 'Mask', secondXSpeed: 0.1, secondYSpeed: 0.2, keepInitOffset: 1,
        extraMapSettings: [{ name: 'Extra', xspeed: 0.3, yspeed: 0.4 }] } },
      { class: 'FxUVRotation', fields: { _rotateTex1: 1, _rotateTex2: 0, angle1: 45, _angle2: 90 } },
      { class: 'ColorModifier', fields: { _color: [1, 0.8, 0.6, 0.9] } },
      { class: 'FollowMountPoint', fields: { _mountPointType: 2, _keepOriginRotation: true, _followScale: false } },
      { class: 'FollowDirection', fields: { _useFourDir: 1, _leftIsDefault: 1, _reverseWhenFaceToBack: 0 } },
      { class: 'OnPlayEmitter', fields: { _effects: ['FX_A', 'fx_b'], _preDelay: 0.1 } },
      { class: 'OnPlayEmitterIf', fields: { _effects: ['fx_c'], _preDelay: 0, _checkAbnormalFlag: 1 } },
      { class: 'OnFinishEmitter', fields: { _effects: ['FX_D'] } },
      { class: 'SwitchableBackEffect', fields: { _backEffect: 'FX_BACK' } },
      { class: 'SwitchableRightEffect', fields: { _rightEffect: 'FX_RIGHT', _reverseLeftRight: 1 } },
      { class: 'SwitchableEffectByFaceDirection', fields: { _upEffect: 'FX_UP', _downEffect: 'FX_DOWN', _leftEffect: 'FX_LEFT' } },
      { class: 'PauseAnotherEffect', fields: { _effect: 'FX_PAUSE', _preDelay: 0.3 } },
      { class: 'PauseEffectIf', fields: {
        _checkAbnormalFlag: 1, _pauseWhenAbnormalFlag: 2, _pauseWhenAbnormalFlags: [3, 4],
        _checkNotInAbnormalFlag: 2, _pauseWhenNotInAbnormalFlag: 7,
        _checkAbnormalCombo: 1, _pauseWhenAbnormalCombo: 5,
        _checkFaceToBack: 2, _checkFaceToRight: 1, _checkState: 1, _requireAllConditions: 1,
      } },
    ] },
  { parent: 0, pos: [0, 0, 0], rot: [0, 0, 0.3826834, 0.9238795], scale: [1, 1, 1], name: '_rotationZ' },
  { parent: 0, pos: [0, 0.1, 0], rot: [0, 0, 0, 1], scale: [1, 1, 1], name: '_rotationY' },
  { parent: 0, pos: [0, 0, 0.4], rot: [0, 0, 0, 1], scale: [1, 1, 1], name: 'static_offset' },
  { parent: 0, pos: [0.2, 0.1, -0.05], rot: [0, 0, 0, 1], scale: [1, 1, 1], name: 'ps',
    particleSystem: PS_SMALL, particleSystemRenderer: {
      m_Enabled: true, m_RenderMode: 0, m_RenderAlignment: 0, m_SortMode: 1, m_SortingOrder: 1, m_SortingLayer: 0,
      m_Pivot: [0.25, -0.5], m_Flip: [0.5, 0], m_LengthScale: 2, m_VelocityScale: 0, m_MinParticleSize: 0.01,
      m_MaxParticleSize: 0.4, materials: [0], m_UseCustomVertexStreams: true, vertexStreams: ['UV', 'AgePercent', 'Custom1XY'],
    },
    animator: { enabled: true, default: 0 } },
  { parent: 0, pos: [-0.3, 0.2, 0], rot: [0, 0, 0, 1], scale: [1, 0.5, 2], name: 'psmesh',
    particleSystem: { ...PS_SMALL, autoRandomSeed: false, randomSeed: 909, InitialModule: { ...PS_SMALL.InitialModule, maxNumParticles: 4 } },
    particleSystemRenderer: { m_Enabled: true, renderMode: 'mesh', renderAlignment: 'local', m_SortMode: 2, materials: [1], m_Mesh: { builtin: 'Quad' } } },
  { parent: 0, pos: [0, 0.3, 0], rot: [0, 0, 0, 1], scale: [1, 1, 1], name: 'mesh',
    meshRenderer: { m_Enabled: true, m_SortingOrder: 2, m_SortingLayer: 0, materials: [2] }, meshFilter: { mesh: 'mesh:box' } },
  { parent: 0, pos: [0, 0, 0], rot: [0, 0, 0, 1], scale: [1, 1, 1], name: 'skinned',
    skinnedMeshRenderer: { m_Enabled: true, m_Mesh: 'mesh:skin', m_Bones: [{ node: 0 }, { node: 2 }], m_SortingOrder: 3, materials: [3] } },
  { parent: 0, pos: [0.4, 0, 0], rot: [0, 0, 0, 1], scale: [1, 1, 1], name: 'trail',
    trailRenderer: { m_Enabled: true, m_Time: 0.4, m_MinVertexDistance: 0.05, m_Emitting: true,
      m_Parameters: { widthMultiplier: 1.5, widthCurve: [[0, 1, 0, 0], [1, 0.2, 0, 0]], colorGradient: GRAD, alignment: 1, textureMode: 1 },
      m_SortingOrder: 4, materials: [2] } },
  { parent: 0, pos: [0, 0, 0], rot: [0, 0, 0, 1], scale: [1, 1, 1], name: 'line',
    lineRenderer: { m_Enabled: true, m_Positions: [[0, 0, 0], [1, 0, 0], [1, 1, 0]], m_UseWorldSpace: 1, m_Loop: 1,
      m_Parameters: { widthMultiplier: 0.8, widthCurve: [[0, 1, 0, 0], [1, 1, 0, 0]], colorGradient: GRAD, alignment: 0, textureMode: 0 },
      m_SortingOrder: 0, materials: [2] } },
  { parent: 0, pos: [0.1, -0.2, 0], rot: [0, 0, 0, 1], scale: [1, 1, 1], name: 'delayed',
    behaviours: [{ class: 'FxDelay', fields: { _delayTime: 0.15 } }],
    particleSystem: { ...PS_SMALL, autoRandomSeed: false, randomSeed: 1234, InitialModule: { ...PS_SMALL.InitialModule, maxNumParticles: 3 } },
    particleSystemRenderer: { m_Enabled: true, m_RenderMode: 0, materials: [0], m_SortingOrder: -2 } },
  { parent: 0, pos: [0, 0, 0], rot: [0, 0, 0, 1], scale: [1, 1, 1], name: 'lod', active: false,
    meshRenderer: { m_Enabled: true, materials: [2] }, meshFilter: { mesh: 'mesh:box' } },
];

const DESC = {
  key: 'fx:test', root: 0, nodes: NODES, clips: CLIPS, materials: [MAT0, MAT1, MAT2, MAT3],
  textures: ['textures/a'], meshes: ['mesh:box', 'mesh:skin'], refs: ['fx:ref1'],
  stats: { duration: 0.8 },
};

const MESHES = {
  'builtin:Quad': {
    positions: [-0.5, -0.5, 0, 0.5, -0.5, 0, -0.5, 0.5, 0, 0.5, 0.5, 0],
    normals: [0, 0, -1, 0, 0, -1, 0, 0, -1, 0, 0, -1], uv0: [0, 0, 1, 0, 0, 1, 1, 1], submeshes: [[0, 3, 1, 3, 0, 2]],
  },
  'mesh:box': {
    positions: [-0.5, -0.5, 0, 0.5, -0.5, 0, 0.5, 0.5, 0, -0.5, 0.5, 0],
    normals: [0, 0, 1, 0, 0, 1, 0, 0, 1, 0, 0, 1], uv0: [0, 0, 1, 0, 1, 1, 0, 1], colors: [255, 255, 255, 255],
    submeshes: [[0, 1, 2, 2, 3, 0]],
  },
  'mesh:skin': {
    positions: [0, 0, 0, 1, 0, 0, 1, 1, 0], normals: [0, 0, 1, 0, 0, 1, 0, 0, 1], uv0: [0, 0, 1, 0, 1, 1],
    colors: [255, 0, 0, 255, 0, 255, 0, 255, 0, 0, 255, 255],
    boneWeights: [1, 0, 1, 0, 1, 0], boneIndices: [0, 1, 0, 1, 0, 1],
    bindPoses: [[1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1], [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1]],
    submeshes: [[0, 1, 2]],
  },
};
const lib = { mesh: (k) => MESHES[k] ?? null };

const def = M.compileEffect(DESC, lib);

const defOut = {
  key: def.key, n: def.n, parent: def.parent, base: Array.from(def.base), activeBase: Array.from(def.activeBase),
  ps: def.ps.map((p) => (p ? { duration: p.duration, looping: p.looping, maxParticles: p.maxParticles, space: p.space,
    scalingMode: p.scalingMode, seed: p.seed, playOnAwake: p.playOnAwake, trail: !!p.trail, sub: p.sub || null } : null)),
  psr: def.psr.map((r) => r ? { enabled: r.enabled, mode: r.mode, align: r.align, sortMode: r.sortMode, fudge: r.fudge,
    order: r.order, layer: r.layer, pivot: r.pivot, flip: r.flip, lengthScale: r.lengthScale, velocityScale: r.velocityScale,
    cameraVelocityScale: r.cameraVelocityScale, minSize: r.minSize, maxSize: r.maxSize, mesh: r.mesh, mats: r.mats,
    streams: r.streams } : null),
  mesh: def.mesh.map((m) => m && { enabled: m.enabled, mesh: m.mesh, order: m.order, layer: m.layer, mats: m.mats }),
  skinned: def.skinned.map((m) => m && { enabled: m.enabled, mesh: m.mesh, bones: m.bones, order: m.order, layer: m.layer, mats: m.mats }),
  trail: def.trail.map((m) => m && { enabled: m.enabled, time: m.time, minDist: m.minDist, emitting: m.emitting,
    width: m.params.width, widthCurve: m.params.widthCurve, alignment: m.params.alignment, textureMode: m.params.textureMode,
    order: m.order, layer: m.layer, mats: m.mats }),
  line: def.line.map((m) => m && { enabled: m.enabled, points: m.points, world: m.world, loop: m.loop,
    width: m.params.width, alignment: m.params.alignment, textureMode: m.params.textureMode, order: m.order, layer: m.layer, mats: m.mats }),
  subNodes: [...def.subNodes].sort((a, b) => a - b), hasPsAncestor: Array.from(def.hasPsAncestor),
  clips: def.clips.map((c) => ({ name: c.name, length: c.length, loop: c.loop, pingPong: c.pingPong, legacy: c.legacy,
    nodes: [...c.nodes.keys()].sort((a, b) => a - b), active: c.active.length, material: c.material.length,
    renderer: c.renderer.length, system: c.system.length })),
  animators: def.animators, pe: def.pe, proj: def.proj,
  fxDelay: [...def.fxDelay.entries()].sort((a, b) => a[0] - b[0]),
  tweeners: def.tweeners, uvRot: def.uvRot,
  lod: def.lod && { disable: [...def.lod.disable].sort((a, b) => a - b), hook: [...def.lod.hook.entries()].sort((a, b) => a[0] - b[0]) },
  follow: def.follow, direction: def.direction, onPlay: def.onPlay, onFinish: def.onFinish,
  switchable: def.switchable, colorMod: def.colorMod, pause: def.pause, pauses: def.pauses,
  rootPos: def.rootPos, delayToPlay: def.delayToPlay, randomDelay: def.randomDelay, delayToFinish: def.delayToFinish,
  maxLifetime: def.maxLifetime, isLoop: def.isLoop, spawn: def.spawn, holdByOwner: def.holdByOwner,
  rotateType: def.rotateType, leftIsDefault: def.leftIsDefault, rotY: def.rotY, rotZ: def.rotZ,
  inactiveOnFinish: def.inactiveOnFinish, inactiveOnHit: def.inactiveOnHit, flipIfLeft: def.flipIfLeft,
  rotate180Y: def.rotate180Y, mainYaw: def.mainYaw, useBodyRotation: def.useBodyRotation, back: def.back, loops: def.loops,
  textures: def.textures, meshes: def.meshes, refs: def.refs, stats: def.stats,
};

const cam = G.cameraBasis(30, [10, 9, 0], 720, 0.6);

const fdSnapshot = (fd, items) => ({
  nq: fd.nq, nm: fd.nm, ns: fd.ns, ni: fd.ni,
  quad: Array.from(fd.quad.subarray(0, fd.nq * 27)),
  mesh: Array.from(fd.mesh.subarray(0, fd.nm * 30)),
  strip: Array.from(fd.strip.subarray(0, fd.ns * 12)),
  index: Array.from(fd.index.subarray(0, fd.ni)),
  items: items.map((e) => ({ part: e.part, node: e.node, submesh: e.submesh, order: e.order, layer: e.layer,
    dist: e.dist, ground: e.ground, meshKey: e.meshKey, queue: e.queue, kind: e.kind, first: e.first, count: e.count,
    ov: e.ov ? structuredClone(e.ov) : e.ov, mat: e.mat && { name: e.mat.name, key: e.mat.key, family: e.mat.family, queue: e.mat.queue } })),
});

const fx = new M.Effect(def, { seed: 4242, lite: false, emission: 1, lib });
fx.place({ pos: [10.2, 9.1, 0.05], yaw: 0.4, pitch: 0.1, roll: -0.05, mirror: true, flipY: true, groundZ: 0,
  mountRot: [0, 0, 0.1, 0.995], rootRot: null });
fx.linkLines([10, 9, 0], [10.6, 9.4, 0.2]);

const snaps = [];
const DT = 1 / 30;
const record = (tag) => {
  const fd = new G.FrameData();
  const items = [];
  fx.collect(cam, fd, (e) => items.push(e), 3);
  snaps.push({
    tag, state: fx.state, time: fx.time, ct: fx.ctime, linger: fx.linger, fade: fx.fade ?? null, done: fx.done,
    started: fx.started, hidden: fx.hidden, tint: fx._tint() ? [...fx._tint()] : null,
    loc: Array.from(fx.loc), act: Array.from(fx.act), hier: Array.from(fx.hier), actAt: Array.from(fx.actAt),
    forcedOff: Array.from(fx.forcedOff),
    world: fx.world.map((w) => Array.from(w)),
    matOv: [...fx.matOv.entries()].sort((a, b) => a[0] - b[0]).map(([k, v]) => [k, structuredClone(v)]),
    rendOv: [...fx.rendOv.entries()].sort((a, b) => a[0] - b[0]).map(([k, v]) => [k, structuredClone(v)]),
    trails: [...fx.trails.entries()].sort((a, b) => a[0] - b[0]).map(([k, s]) => ({ node: k, n: s.n, head: s.head, emitting: s.emitting,
      pts: Array.from(s.pts.subarray(0, Math.max(0, s.n + 1) * 4)) })),
    sys: fx.sys.map((s) => s && { count: s.count, playing: s.playing, emitting: s.emitting, time: s.time, deaths: s.deaths,
      px: Array.from(s.px.subarray(0, s.count)), py: Array.from(s.py.subarray(0, s.count)), pz: Array.from(s.pz.subarray(0, s.count)),
      age: Array.from(s.age.subarray(0, s.count)), seed: Array.from(s.seed.subarray(0, s.count)) }),
    fd: fdSnapshot(fd, items),
  });
};

record('init');
for (let i = 0; i < 14; i++) { fx.update(DT); record('u' + i); }
fx.stop({ hit: true });
for (let i = 0; i < 8; i++) { fx.update(DT); record('s' + i); }

// lite 档：LOD 关掉节点、细节份额
const fxLite = new M.Effect(def, { seed: 7, lite: true, emission: 1, lib });
fxLite.place({ pos: [10, 9, 0] });
for (let i = 0; i < 4; i++) fxLite.update(DT);
const liteOut = {
  act: Array.from(fxLite.act), forcedOff: Array.from(fxLite.forcedOff),
  sys: fxLite.sys.map((s) => s && { count: s.count, emissionScale: s.emissionScale, playing: s.playing }),
  tint: fxLite._tint(), hier: Array.from(fxLite.hier),
};

// reset 后再跑一遍（池化）
const fxRe = new M.Effect(def, { seed: 9, lib });
fxRe.update(DT);
fxRe.reset(1234);
fxRe.place({ pos: [10, 9, 0], yaw: 1 });
for (let i = 0; i < 3; i++) fxRe.update(DT);
const resetOut = { time: fxRe.time, state: fxRe.state, act: Array.from(fxRe.act), hier: Array.from(fxRe.hier),
  sys: fxRe.sys.map((s) => s && { count: s.count, time: s.time, playing: s.playing }) };

add('vfxeffect.run', { def: defOut, snaps, lite: liteOut, reset: resetOut }, {
  desc: DESC, meshes: MESHES, cam: { pos: cam.pos, tilt: 30, viewportH: 720, fovY: 0.6 },
  place: { pos: [10.2, 9.1, 0.05], yaw: 0.4, pitch: 0.1, roll: -0.05, mirror: true, flipY: true, groundZ: 0,
    mountRot: [0, 0, 0.1, 0.995] },
  lines: [[10, 9, 0], [10.6, 9.4, 0.2]],
  seed: 4242, dt: DT, steps: 14, stopSteps: 8, liteSeed: 7, liteSteps: 4, resetSeed: 9, resetSeed2: 1234, resetSteps: 3,
});

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length, 'out', checks[0].out.length,
  'states', snaps.map((s) => s.state + ':' + s.tint.length + ':' + s.fd.items.length).join(' '),
  'lite', liteOut.sys.map((s) => (s ? s.count : '-')).join('/'), 'reset', resetOut.sys.map((s) => (s ? s.count : '-')).join('/'));
