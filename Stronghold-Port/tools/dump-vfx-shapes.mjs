// tools/dump-vfx-shapes.mjs
//
// public/js/render/vfx/shapes.js 的基线：ShapeModule 的几何（球 / 半球 / 锥 / 立方体 / 圆 / 圆环 / 矩形 / 边 /
// mesh，含 shell、自身变换、随机方向 / 球面方向 / 随机位置、MultiMode 的 Loop/PingPong/BurstSpread）。
// 每个用例用固定的 Rng 种子采样若干次。用法：node tools/dump-vfx-shapes.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxshapes.dump.json');

const origError = console.error;
console.error = () => {};
const S = await import('../reference/app/public/js/render/vfx/shapes.js');
const R = await import('../reference/app/public/js/render/vfx/rng.js');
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

const mesh = {
  positions: [0, 0, 0, 1, 0, 0, 0, 1, 0, 1, 1, 0.5, 0.5, 0.25, 1],
  normals: [0, 0, 1, 0, 0, 1, 0, 0, 1, 0.7071, 0, 0.7071, 0, 0.6, 0.8],
  submeshes: [[0, 1, 2, 1, 3, 4]],
};
const meshData = { m1: mesh, m2: { positions: mesh.positions, normals: null, submeshes: mesh.submeshes } };

const CASES = [
  { name: 'sphere', m: { type: 0, radius: 2 } },
  { name: 'sphereShell', m: { type: 1, radius: 2 } },
  { name: 'hemisphere', m: { type: 2, radius: 1.5, radiusThickness: 0.4 } },
  { name: 'cone', m: { type: 4, radius: 1.25, angle: 30, length: 3 } },
  { name: 'coneVolume', m: { type: 8, radius: 1, angle: 45, length: 2 } },
  { name: 'box', m: { type: 5 } },
  { name: 'boxShell', m: { type: 15, boxThickness: [0.2, 0.4, 0.1] } },
  { name: 'boxEdge', m: { type: 16 } },
  { name: 'circle', m: { type: 10, radius: 1.2, radiusThickness: 0.5 } },
  { name: 'donut', m: { type: 17, radius: 1, donutRadius: 0.3, arc: 180 } },
  { name: 'rectangle', m: { type: 18 } },
  { name: 'edge', m: { type: 12, radius: 0.75 } },
  { name: 'typeName', m: { type: 99, typeName: 'circle', radius: 0.6 } },
  { name: 'none', m: {} },
  { name: 'sprite', m: { type: 19 } },
  { name: 'meshVertex', m: { type: 6, m_Mesh: { mesh: 'm1' }, placementMode: 0 } },
  { name: 'meshEdge', m: { type: 6, m_Mesh: { mesh: 'm1' }, placementMode: 1 } },
  { name: 'meshTri', m: { type: 6, m_Mesh: { mesh: 'm1' }, placementMode: 2, m_MeshNormalOffset: 0.25 } },
  { name: 'meshTriNoNormals', m: { type: 6, m_Mesh: { mesh: 'm2' }, placementMode: 2 } },
  { name: 'meshRenderer', m: { type: 13, m_MeshRenderer: { node: 3 } }, meshOf: true },
  { name: 'transform', m: { type: 10, radius: 1, m_Position: [1, 2, 3], m_Rotation: [20, -40, 15], m_Scale: [2, 0.5, 1.5] } },
  { name: 'randomDir', m: { type: 10, radius: 1, randomDirectionAmount: 0.7 } },
  { name: 'spherical', m: { type: 4, radius: 1, angle: 25, sphericalDirectionAmount: 0.65 } },
  { name: 'randomPos', m: { type: 0, radius: 1, randomPositionAmount: 0.4 } },
  { name: 'loopArc', m: { type: 10, radius: 1, arc: { value: 270, mode: 1, speed: 2 } } },
  { name: 'pingpongArc', m: { type: 10, radius: 1, arc: { value: 360, mode: 2, speed: 0.5 } } },
  { name: 'burstSpread', m: { type: 10, radius: 1, radius: { value: 2, mode: 3, spread: 0.25 } } },
];

const ctx = { time: 1.3, tau: 0.4, index: 3, count: 7 };
const res = {
  mesh: (k) => meshData[k] || null,
  meshOf: () => ({ data: mesh, matrix: MM.mat4Trs([0.5, -1, 2], MM.quatEuler(10, 20, 30), [1, 2, 0.5]) }),
};
const meshMatrix = Array.from(res.meshOf().matrix, (x) => Number(x));
const SEEDS = [1, 7];
const SAMPLES = 5;

const outCases = [];
const specCases = [];
for (const c of CASES) {
  const sh = new S.Shape(c.m, res);
  const rows = [];
  for (const seed of SEEDS) {
    const rng = new R.Rng(seed);
    const vals = [];
    for (let i = 0; i < SAMPLES; i++) {
      const o = sh.sample(rng, ctx, { px: 0, py: 0, pz: 0, dx: 0, dy: 0, dz: 0 });
      vals.push([o.px, o.py, o.pz, o.dx, o.dy, o.dz]);
    }
    rows.push({ seed, vals });
  }
  outCases.push({ name: c.name, rows });
  specCases.push({ name: c.name, m: c.m, meshOf: !!c.meshOf });
}

add('vfxshapes.run', { cases: outCases },
  { cases: specCases, ctx, seeds: SEEDS, samples: SAMPLES, mesh, meshData, meshMatrix });

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
