// tools/dump-vfx-math.mjs
//
// public/js/render/vfx/math.js 的基线：坐标系换算、四元数、列主序 4×4 矩阵、向量。
// 输入写在 spec 里，C# 按同一份输入复算。矩阵按 Float32Array 语义（每次写入舍入到 32 位）。
// 用法：node tools/dump-vfx-math.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxmath.dump.json');

const origError = console.error;
console.error = () => {};
const M = await import('../reference/app/public/js/render/vfx/math.js');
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

const arr = (m) => Array.from(m, (x) => Number(x));   // Float32Array → 普通数组

// ---- 输入 ----
const convs = [[0, 0, 0], [10, 9, 0], [3.25, -4.5, 1.75], [-1, 2, -3]];
const q1 = [0.1, -0.2, 0.3, 0.9273618495495703];
const q2 = M.quatEuler(30, -45, 60);
const q3 = M.quatAxis(0, 1, 0, 1.234);
const v1 = [1.5, -2, 0.25], v2 = [-3, 0.5, 2];
const p1 = [1, 2, 3], s1 = [2, 0.5, -1.5];

const mats = {};
mats.identity = arr(M.mat4());
mats.trs = arr(M.mat4Trs(p1, q2, s1));
mats.mul = arr(M.mat4Mul(M.mat4Trs(p1, q1, s1), M.mat4Trs(v1, q3, [1, 2, 3])));
const aAlias = M.mat4Trs(p1, q1, [1, 1, 1]);
mats.mulAlias = arr(M.mat4Mul(aAlias, M.mat4Trs([-2, 0.5, 4], q2, [0.5, 1, 2]), aAlias));
mats.inv = arr(M.mat4InvertAffine(M.mat4Trs(p1, q2, s1)));
mats.invSingular = arr(M.mat4InvertAffine(M.mat4Trs(p1, q2, [0, 1, 1])));
mats.scale = M.mat4Scale(M.mat4Trs(p1, q2, s1));
mats.scaleMirror = M.mat4Scale(M.mat4Trs(p1, q2, [-2, 1, 1]));
mats.rot = M.mat4Rotation(M.mat4Trs(p1, q2, s1));
mats.point = M.mat4Point(M.mat4Trs(p1, q2, s1), 0.75, -1.25, 2.5, [0, 0, 0]);
mats.dir = M.mat4Dir(M.mat4Trs(p1, q2, s1), 0.75, -1.25, 2.5, [0, 0, 0]);

const spec = {
  convs,
  quat: { a: q1, b: q2, axis: q3, v1, v2, p1, s1 },
  mats: { mats, m: arr(M.mat4Trs(p1, q2, s1)) },
};

// ---- 复算 ----
const out = {
  convs: convs.map(([x, y, z]) => [arr(M.unityToBoard(x, y, z)), arr(M.boardToUnity(x, y, z))]),
  quat: {
    mul: arr(M.quatMul(q1, q2)),
    mulRev: arr(M.quatMul(q2, q1)),
    norm: arr(M.quatNormalize([2, -3, 4, -5])),
    normZero: arr(M.quatNormalize([0, 0, 0, 0])),
    eulers: [[0, 0, 0], [90, 0, 0], [0, 90, 0], [0, 0, 90], [45, -30, 60], [17.5, -62.25, 133.75], [-120, 75, -15]]
      .map((e) => arr(M.quatEuler(e[0], e[1], e[2]))),
    axis: arr(M.quatAxis(0.0, -1.0, 0.0, -2.75)),
    rotate: [arr(M.quatRotate(q2, v1)), arr(M.quatRotate(q3, v2)), arr(M.quatRotate(M.quatNormalize([1, 2, 3, 4]), [5, -6, 7]))],
  },
  mats,
  vec: {
    vlen: [M.vlen(3, -4, 12), M.vlen(0.1, 0.2, 0.3)],
    norm: [arr(M.normalize3([3, -4, 12])), arr(M.normalize3([0, 0, 0]))],
    cross: [arr(M.cross3(1, 2, 3, -4, 5, 6, [0, 0, 0])), arr(M.cross3(0.5, 0, -1, 2, 3, 0.25, [0, 0, 0]))],
  },
};

add('vfxmath.run', out, spec);

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
