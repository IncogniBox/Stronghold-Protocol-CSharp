// tools/dump-vfx-pluginlibrary.mjs
//
// public/js/render/vfx/pluginLibrary.js 的基线：载荷校验（validPluginFx）、fx 写入展开（preparePluginFx）、
// 与官方 index 合并且加命名空间（mergePluginFx）。
// 用法：node tools/dump-vfx-pluginlibrary.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxpluginlibrary.dump.json');

const L = await import('../reference/app/public/js/render/vfx/pluginLibrary.js');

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
  if (v instanceof Set) return canon({ __set: [...v] });
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const checks = [];
const add = (name, out, spec) => checks.push({ name, out: canon(out), spec });

const clone = (v) => JSON.parse(JSON.stringify(v));
const PREFAB = (key) => ({
  format: 'fx-prefab', version: 1, key, root: 0,
  nodes: [{ id: 0, name: 'root', parent: null, active: true }],
  materials: [], textures: [], refs: [], meshes: [], clips: [], stats: {},
});
const HASH = 'a'.repeat(64);
const PAYLOAD = () => ({
  owners: ['my-mod'],
  config: { flipbooks: { run: { image: 'fx/run.png' } }, bind: { char_x_my_mod_1: { s1: { skillStart: 'run' } } }, silentPhases: ['attack'] },
  index: {
    units: { char_x_my_mod_1: { modes: [], abilities: [{ key: 'p1' }] } },
    skills: { sk1: { abilities: [{ mount: 'Muzzle' }] } },
    prefabs: { p_idx: { follow: 2 } },
  },
  prefabs: { p1: PREFAB('p1') },
  textures: { t1: { path: 'fx/run.png' } },
  images: { 'fx/run.png': { url: '/p/my-mod/abcdef12/fx/run.png' } },
});

const VALID_CASES = [];
const pushV = (label, e) => VALID_CASES.push({ label, e });
pushV('good', PAYLOAD());
let e;
e = clone(PAYLOAD()); e.id = 'bad id'; pushV('bad-id-e', e);
e = clone(PAYLOAD()); delete e.owners; pushV('default-owners', e);
e = clone(PAYLOAD()); e.owners = ['other']; pushV('owners-mismatch', e);
e = clone(PAYLOAD()); e.owners = ['my-mod', 'Bad']; pushV('owners-invalid', e);
e = clone(PAYLOAD()); e.config.extra = 1; pushV('config-field', e);
e = clone(PAYLOAD()); e.index.units.char_x_other_1 = {}; pushV('index-unit', e);
e = clone(PAYLOAD()); e.prefabs.p1.key = 'p2'; pushV('prefab-key', e);
e = clone(PAYLOAD()); e.prefabs.p1.nodes = []; pushV('prefab-bad', e);
e = clone(PAYLOAD()); e.prefabs.p1.textures = ['nope']; pushV('prefab-texture', e);
e = clone(PAYLOAD()); e.prefabs = null; pushV('no-prefabs', e);
e = clone(PAYLOAD()); e.index = { units: {} }; pushV('index-empty', e);
add('vxpl.valid2', { valid: VALID_CASES.map((c) => {
  try {
    // validPluginFx 未导出：用 mergePluginFx 的过滤等价验证（合并后是否出现该插件的命名空间键）
    const r = L.mergePluginFx(null, { 'my-mod': c.e });
    return { descriptor: r.descriptors.has('plugin:my-mod:p1'), unit: r.index.pluginUnits.char_x_my_mod_1 ?? null };
  } catch { return null; }
}) }, { cases: VALID_CASES });

const DOC = {
  writes: [
    { id: 'fx1', ops: [
      { effects: PAYLOAD(), at: ['fx', 'fx1'] },
      { effects: PAYLOAD(), at: ['fx', 'fx2'] },
      { other: true, at: ['fx', 'fx1'] },
    ] },
    { id: 'fx2', ops: [] },
  ],
  visual: { vs: 1, overlays: [{ id: 'fx1', files: { 'fx/run.png': HASH, 'fx/bad.png': 'xyz' } }] },
};
const DOC_CASES = [
  { label: 'ok', doc: DOC, check: false },
  { label: 'checked', doc: DOC, check: true },
  { label: 'no-writes', doc: { writes: [], visual: { vs: 1, overlays: [] } }, check: false },
  { label: 'bad-hash', doc: (() => { const d = clone(DOC); d.visual.overlays[0].files['fx/run.png'] = 'nope'; return d; })(), check: false },
  { label: 'no-overlay', doc: (() => { const d = clone(DOC); d.visual.overlays = []; return d; })(), check: false },
];
add('vxpl.prepare', {
  cases: DOC_CASES.map((c) => ({ label: c.label, out: L.preparePluginFx(clone(c.doc), { checkVisualDoc: () => c.check }) })),
}, { cases: DOC_CASES });

const INDEX = {
  format: 'fx-index', version: 3,
  units: { official: { modes: [] } }, skills: { s_official: {} }, prefabs: { p_official: { follow: 1 } },
  skins: { k: {} }, projectiles: { pr: {} }, note: 'keep me',
};
const EFFECTS = { 'my-mod': PAYLOAD(), bad: (() => { const x = clone(PAYLOAD()); x.owners = ['nope']; return x; })() };
{
  const r = L.mergePluginFx(clone(INDEX), clone(EFFECTS));
  add('vxpl.merge', {
    out: {
      index: r.index, descriptors: [...r.descriptors.entries()], textures: r.textures,
      books: [...r.books.entries()], bindings: r.bindings, silent: [...r.silent],
    },
  }, { index: INDEX, effects: EFFECTS });
  const r2 = L.mergePluginFx(null, {});
  add('vxpl.merge-empty', {
    out: { index: r2.index, descriptors: [...r2.descriptors.entries()], textures: r2.textures, books: [...r2.books.entries()], bindings: r2.bindings, silent: [...r2.silent] },
  }, {});
}

mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'checks', checks.length);
