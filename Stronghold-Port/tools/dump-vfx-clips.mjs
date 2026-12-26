// tools/dump-vfx-clips.mjs
//
// public/js/render/vfx/clips.js 的基线：曲线归组、剪辑时间（loop / pingPong / hold）、逐 target 的求值输出、
// 四元数 → 欧拉角。
// 用法：node tools/dump-vfx-clips.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxclips.dump.json');

const origError = console.error;
console.error = () => {};
const C = await import('../reference/app/public/js/render/vfx/clips.js');
const MM = await import('../reference/app/public/js/render/vfx/math.js');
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

const K = (t, v) => [t, v, 0, 0];

const clipA = {
  name: 'A', length: 1.5, wrapMode: 2, loop: false, legacy: false,
  curves: [
    { node: 1, type: 'Transform', property: 'localPosition.x', keys: [K(0, 0), K(1, 2)] },
    { node: 1, type: 'Transform', property: 'localPosition.z', keys: [K(0, 1), K(0.5, 3), K(1, -1)] },
    { node: 1, type: 'Transform', property: 'localScale.y', keys: [K(0, 1), K(1, 0.5)] },
    { node: 1, type: 'Transform', property: 'localRotation.w', keys: [K(0, 1), K(1, 0.5)] },
    { node: 1, type: 'Transform', property: 'localRotation.x', keys: [K(0, 0), K(1, 0.2)] },
    { node: 'n2', type: 'Transform', property: 'localEulerAnglesRaw.z', keys: [K(0, 0), K(1, 90)] },
    { node: 'n2', type: 'Transform', property: 'localPosition.q', keys: [K(0, 0)] },
    { node: null, type: 'Transform', property: 'localPosition.x', keys: [K(0, 5)] },
    { node: 1, type: 'GameObject', property: 'm_IsActive', keys: [K(0, 0), K(0.5, 1)] },
    { node: 2, type: 'MeshRenderer', property: 'material._Color.r', keys: [K(0, 1), K(1, 0)] },
    { node: 2, type: 'MeshRenderer', property: 'material._MainTex', keys: [K(0, 0.25)] },
    { node: 2, type: 'MeshRenderer', property: 'material.a.b', keys: [K(0, 1)] },
    { node: 2, type: 'TrailRenderer', property: 'm_Parameters.widthMultiplier', keys: [K(0, 1), K(1, 2)] },
    { node: 3, type: 'ParticleSystem', property: 'EmissionModule.rateOverTime.scalar', keys: [K(0, 10), K(1, 20)] },
    { node: 3, type: 'MyScript', property: 'speed', keys: [K(0, 1)] },
    { node: 3, type: 'Transform', property: 'localPosition.x', keys: [] },
  ],
};

const clipB = {
  name: 'B', length: 2, wrapMode: 4,
  curves: [{ node: 1, type: 'Transform', property: 'localPosition.y', keys: [K(0, -1), K(2, 1)] }],
};

const clipC = {
  name: 'C', length: 0, wrapMode: 0,
  curves: [{ node: 7, type: 'Transform', property: 'localScale.x', keys: [K(0, 1), K(3, 4)] }],
};

const clipD = {
  length: 3, legacy: true, wrapMode: 0, loop: true,
  curves: [{ node: 9, type: 'GameObject', property: 'm_IsActive', keys: [K(0, 1), K(2, 0)] }],
};

// 四元数 → 欧拉角
const quats = [
  [0, 0, 0, 1],
  MM.quatEuler(30, -45, 60),
  MM.quatEuler(90, 30, 45),
  MM.quatEuler(-90, 120, -10),
  MM.quatEuler(89.9999, 10, 20),
  MM.quatNormalize([0.2, -0.4, 0.1, 0.9]),
  [0, 0.7071067811865475, 0, 0.7071067811865476],
];

const TIMES = [-1, 0, 0.3, 0.75, 1.5, 2.4, 5];

const sinkCalls = (c, t) => {
  const calls = [];
  const sink = {
    // 注意：sampleClip 复用模块级暂存数组，这里必须拷贝，否则所有帧都会指向最后一次的同一份内容
    transform: (node, pos, rot, scale, euler) =>
      calls.push(['transform', node, pos && [...pos], rot && [...rot], scale && [...scale], euler && [...euler]]),
    active: (node, on) => calls.push(['active', node, on]),
    material: (node, type, prop, comp, v) => calls.push(['material', node, type, prop, comp, v]),
    renderer: (node, type, path, v) => calls.push(['renderer', node, type, path, v]),
    system: (node, path, v) => calls.push(['system', node, path, v]),
  };
  C.sampleClip(c, t, sink);
  return calls;
};

const clipOut = (clip) => {
  const c = C.compileClip(clip);
  return {
    meta: {
      name: c.name, length: c.length, loop: c.loop, pingPong: c.pingPong, legacy: c.legacy,
      nodes: c.nodes.size, active: c.active.length, material: c.material.length,
      renderer: c.renderer.length, system: c.system.length,
    },
    frames: TIMES.map((t) => ({ t, ct: C.clipTime(c, t), calls: sinkCalls(c, t) })),
  };
};

const out = {
  clips: { A: clipOut(clipA), B: clipOut(clipB), C: clipOut(clipC), D: clipOut(clipD) },
  eulers: quats.map((q) => C.quatToEuler(q, [0, 0, 0])),
};

add('vfxclips.run', out, { clips: { A: clipA, B: clipB, C: clipC, D: clipD }, times: TIMES, quats });

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
