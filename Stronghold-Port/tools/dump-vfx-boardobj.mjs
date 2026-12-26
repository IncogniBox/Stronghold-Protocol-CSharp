// tools/dump-vfx-boardobj.mjs
//
// public/js/render/board3d/obj.js 的纯解析对拍：parseObj / mapMesh。
// 用法：node tools/dump-vfx-boardobj.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxboardobj.dump.json');
const O = await import('../reference/app/public/js/render/board3d/obj.js');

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
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const TEXTS = [
  // 1) 基础：v/vt/vn、四边形、五边形扇形、负索引、g/o/usemtl、注释与空行
  `# comment
v 0 0 0
v 1 0 0
v 1 1 0
v 0 1 0
v 2 0 1
vt 0 0
vt 1 0
vt 1 1
vt 0 1
vn 0 0 1
g quad
usemtl m1
f 1/1/1 2/2/1 3/3/1 4/4/1
o fan
f 2/2/1 3/3/1 5/3/1`,
  // 2) 无法线 / 无 UV：只有 v + f
  `v 0 0 0
v 1 0 0
v 0 1 0
f 1 2 3`,
  // 3) 顶点色（含缺色与非法值）
  `v 0 0 0 1 0.5 0.25
v 1 0 0
v 0 1 0 0.2 x 0.8
f 1 2 3`,
  // 4) 负索引与去重
  `v 0 0 0
v 1 0 0
v 1 1 0
vt 0 0
vn 0 0 1
f -3/-1/-1 -2/-1/-1 -1/-1/-1
f -3/-1/-1 -2/-1/-1 -1/-1/-1`,
  // 5) 错误 / 边界：缺角、0 索引、越界、混合 v//vn、单值 vt
  `v 0 0 0
v 1 0 0
v 1 1 0
vt 0.5
vt 0.5 0.5
vn x 0 1
f 1/2
f 0 1 2
f 9 10 11
f 1//1 2//2 3//3
f 1/1 2/2 3/3
f -3 -2 -1`,
  // 6) 空 / 注释 / 仅顶点
  '',
  '   \n\n# only\n',
  'v 0 0 0\nv 1 0 0\n',
  null,
];

const meshOut = (m) => (m === null ? null : {
  position: Array.from(m.position),
  normal: m.normal ? Array.from(m.normal) : null,
  uv: m.uv ? Array.from(m.uv) : null,
  color: m.color ? Array.from(m.color) : null,
  index: Array.from(m.index),
  i32: m.index instanceof Uint32Array,
  groups: m.groups.map((g) => ({ name: g.name, start: g.start, count: g.count })),
  bounds: { min: m.bounds.min, max: m.bounds.max },
});

const MESHES = TEXTS.map((t) => O.parseObj(t));
const OUTS = MESHES.map(meshOut);

const FNS = {
  shift: (x, y, z) => [x + 1, y * 2, z - 1],
  iden: (x, y, z) => [x, y, z],
};
const MAP_CASES = [
  { i: 0, fn: 'shift', nfn: null },
  { i: 0, fn: 'shift', nfn: 'iden' },
  { i: 1, fn: 'shift', nfn: 'iden' },
  { i: 4, fn: 'shift', nfn: 'iden' },
];
const MAP_OUT = MAP_CASES.map((c) => {
  const m = MESHES[c.i];
  const r = O.mapMesh(m, FNS[c.fn], c.nfn ? FNS[c.nfn] : undefined);
  return { position: Array.from(r.position), normal: r.normal ? Array.from(r.normal) : null };
});

const outs = { meshes: OUTS, maps: MAP_OUT };
const checks = [{
  name: 'vxboardobj', out: canon(outs),
  spec: { texts: TEXTS, mapCases: MAP_CASES },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
