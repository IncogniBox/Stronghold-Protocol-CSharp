// tools/dump-vfx-library.mjs
//
// public/js/render/vfx/library.js 的基线（可搬的纯逻辑）：文件表的来源叠加（包优先）、是否有特效（available）、
// 每键 URL / has、共享表（index.json / textures.json）的深合并与 version 取大、Unity 内置网格、网格颜色归一化。
// 共享表经真实 FxLibrary 走一遍（stub fetch），所以 out 是库自己算出来的结果。
// 用法：node tools/dump-vfx-library.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxlibrary.dump.json');

const origError = console.error;
console.error = () => {};
const M = await import('../reference/app/public/js/render/vfx/library.js');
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

const isObj = (v) => v !== null && typeof v === 'object' && !Array.isArray(v);

// —— 1. 内置网格 ——
const NAMES = ['Quad', 'Plane', 'Cube', 'Sphere', 'Nope', 'quad', '', null, 42, true];
const meshOut = (m) => (m === null || m === undefined ? null : {
  positions: m.positions ?? null, normals: m.normals ?? null, uv0: m.uv0 ?? null,
  colors: m.colors ?? null, submeshes: m.submeshes ?? null,
});
const meshes = NAMES.map((n) => meshOut(M.builtinMesh(n)));

// —— 2. 载入网格的颜色归一化 ——
const NORM = [
  { positions: [1, 2, 3], colors: [255, 0, 128, 255] },
  { positions: [1], colors: [0, 0.5, 1, 1] },
  { positions: [], colors: [] },
  { positions: [1], colors: [1.0001] },
  { positions: [1], colors: [1.0002] },
  { positions: [1, 2] },
  { positions: [1, 2], colors: null },
  { normals: [0, 0, 1] },
  { positions: [1, 2], normals: [0, 0, 1], uv0: [0, 1], submeshes: [[0, 1, 2]], colors: [255, 0] },
  { positions: 'nope' },
  { positions: [], colors: [512] },
];
const normalized = NORM.map((m) => meshOut(M.normalizeMesh(JSON.parse(JSON.stringify(m)))));

// —— 3. 文件表（0.4 单一 list，无 sources 叠加） ——
const LIB_GROUPS = {
  'fx/prefabs': { 'fx/a': { path: 'p/a' }, 'fx/b': { path: 'p/b' }, 'fx/c': { path: 'p/c' } },
  fx: { index: { path: '/index.json' }, textures: { path: '/textures.json' } },
  'fx/tex': { t1: { path: 'p/t1' }, t2: { path: 'p/t2' } },
  'fx/mesh': 'not-an-object',
  'fx/empty': {},
};

const lib = new M.FxLibrary({ list: { groups: LIB_GROUPS } });
const available = await lib.init();
const groups = lib.groups;

const URL_KEYS = [
  ['fx/prefabs', 'fx/a'], ['fx/prefabs', 'fx/b'], ['fx/prefabs', 'fx/c'], ['fx/prefabs', 'nope'],
  ['fx/tex', 't1'], ['fx/tex', 't2'], ['fx', 'index'], ['fx', 'textures'], ['fx/empty', 'x'],
  ['nope', 'x'], ['fx/mesh', 'm1'],
];
const urls = URL_KEYS.map(([g, k]) => ({ g, k, url: lib.url(g, k) }));
const hasKeys = ['fx/a', 'FX/B', 'fx/c', 'nope', ''];
const has = hasKeys.map((k) => ({ k, has: lib.has(k) }));

// —— 4. hasPrefabs / available（单来源的文件表） ——
const PRE = [null, {}, { 'fx/prefabs': null }, { 'fx/prefabs': {} }, { 'fx/prefabs': { a: { path: 'x' } } },
  { 'fx/prefabs': [] }, { 'fx/prefabs': 'x' }, { fx: { a: 1 } }];
const avail = [];
for (const g of PRE) {
  const l = new M.FxLibrary({ list: g === null ? {} : { groups: g } });
  avail.push(await l.init());
}

// —— 5. 共享表（index / textures）：0.4 直接取同一份（不再跨来源深合并 / version 取大） ——
const shared = [];
const sharedSpec = [];
const addShared = async (kind, body) => {
  const l = new M.FxLibrary({
    list: { groups: LIB_GROUPS },
    fetch: async () => (body === undefined
      ? { ok: false, status: 404, json: async () => null }
      : { ok: true, status: 200, json: async () => JSON.parse(JSON.stringify(body)) }),
  });
  shared.push(kind === 'index' ? await l.index() : await l.texInfo());
  sharedSpec.push({ kind, body: body ?? null });
};

await addShared('index', {
  format: 'fx-index', version: 5, units: { official: { name: 'O' } },
  projectiles: { p1: { z: 1 } }, nested: { x: 1, y: 2 },
});
await addShared('index', undefined);
await addShared('textures', { version: 3, textures: { official: { wrap: 'clamp' }, shared: { mips: 4, aniso: 8 } } });
await addShared('textures', undefined);

const out = {
  meshes, normalize: normalized, groups, available,
  urls, has, avail, shared,
};
const spec = {
  names: NAMES, normalize: NORM, listGroups: LIB_GROUPS,
  urls: URL_KEYS, has: hasKeys, preGroups: PRE, shared: sharedSpec,
};

add('vfxlibrary.run', out, spec);

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
