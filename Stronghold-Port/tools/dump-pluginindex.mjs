// tools/dump-pluginindex.mjs
//
// shared/plugins/manifest.js pluginIndexEntry / buildPluginIndex 的对拍。
// 用法：node tools/dump-pluginindex.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/pluginindex.dump.json');
const M = await import('../reference/app/shared/plugins/manifest.js');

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

const man = (extra = {}) => ({
  manifest: 2, name: 'N', englishName: 'N', names: {}, description: {}, version: '1.0.0', app: '', compatible: true,
  api: null, scope: ['personal'], authors: [], credits: '', license: '', homepage: '',
  requires: {}, optional: {}, conflicts: {}, loadAfter: [], loadBefore: [], priority: 0,
  settings: {}, permissions: [], ...extra,
});

const ENTRY_CASES = [
  { id: 'lang-ja', class: 'lang', status: 'loaded', source: 'pack', manifest: man({ lang: 'ja' }) },
  { id: 'lang-en', class: 'lang', status: 'loaded', source: 'pack', manifest: man({ lang: 'en', names: { en: 'E' }, description: { en: 'd' } }) },
  { id: 'cos-theme', class: 'cosmetic', status: 'loaded', source: 'plugin', bytes: 100, count: 3,
    manifest: man({ app: '*', api: 1, scope: ['room', 'personal'], themeVars: { '--bg-0': '#000' },
      names: { en: 'A' }, description: { en: 'd' }, authors: ['x', 'y'], credits: 'c', license: 'MIT',
      homepage: 'https://e.x', permissions: ['theme'] }),
    visual: { vs: 'vs1', bytes: 0, ops: [] } },
  { id: 'cos-art', class: 'cosmetic', status: 'loaded', source: 'plugin', bytes: 0, count: 0,
    manifest: man({ app: '*', api: 1 }), visual: { vs: 'vs2', bytes: 500, ops: [{ op: 'a' }] } },
  { id: 'cos-ref', class: 'cosmetic', status: 'loaded', source: 'plugin',
    manifest: man({ app: '*', api: 1, notices: [{ id: 'n-9', title: 'T', body: 'B' }] }),
    visual: { vs: 'vs3', bytes: 0, ops: [{ op: 'ref' }] } },
  { id: 'cont', class: 'content', status: 'planned', source: 'plugin', bytes: 42, count: 2,
    manifest: man({ app: '>=0.3.0', api: 2, requires: { 'a-b': '>=1.0.0' }, conflicts: { 'c-d': '*' },
      loadAfter: ['a-b'], loadBefore: ['e-f'], priority: -5,
      settings: { n: { type: 'integer', default: 1, min: 0, max: 2, label: {} } },
      permissions: ['data.add'], notices: [{ id: 'n-1', title: 'T', body: 'B' }] }) },
  { id: 'ui-one', class: 'ui', status: 'loaded', source: 'plugin', bytes: 7, count: 4,
    manifest: man({ app: '*', api: 1 }),
    ui: { slots: ['hud.right'], entry: 'frame/index.html', vs: 'vs4', bytes: 1234, frameFiles: { 'index.html': 'h1' } } },
  { id: 'ui-two', class: 'ui', status: 'loaded', source: 'plugin',
    manifest: man({ app: '*', api: 1 }), ui: { slots: [], entry: null, vs: null, bytes: 'x' } },
  { id: 'scr', class: 'script', status: 'unsupported', source: 'plugin',
    manifest: man({ app: '*', api: 2 }), script: { sandboxable: true, lockHash: 'h1', execution: 'worker' } },
  { id: 'scr2', class: 'script', status: 'unsupported', source: 'plugin',
    manifest: man({ app: '*', api: 2 }), script: { sandboxable: false, lockHash: null } },
  { id: 'tr', class: 'trusted', status: 'unsupported', source: 'plugin',
    manifest: man({ app: '*', api: 1 }), disabled: { code: 'PLUGIN_TRUST_PIN' } },
  { id: 'odd', class: 'nope', status: 'loaded', source: 'plugin', bytes: 'x', count: 'y',
    manifest: man({ priority: 3, authors: [], credits: '', version: '' }) },
  { id: 'notice-off', class: 'content', status: 'loaded', source: 'plugin',
    manifest: man({ app: '*', api: 1, notices: [{ id: 'n-2', title: 'T', body: 'B' }] }) },
];

const pOf = (spec) => ({ ...spec, manifest: man(spec.manifest || {}) });

const INDEX_CASES = [
  [[], null],
  [[
    pOf({ id: 'z-tr', class: 'trusted', status: 'unsupported', source: 'plugin', manifest: { app: '*', api: 1 } }),
    pOf({ id: 'b-lang', class: 'lang', status: 'loaded', source: 'pack', manifest: { lang: 'ja' } }),
    pOf({ id: 'a-lang', class: 'lang', status: 'loaded', source: 'pack', manifest: { lang: 'en' } }),
    pOf({ id: 'm-ui', class: 'ui', status: 'loaded', source: 'plugin', manifest: { app: '*', api: 1 } }),
    pOf({ id: 'c-cos', class: 'cosmetic', status: 'loaded', source: 'plugin', manifest: { app: '*', api: 1 } }),
    pOf({ id: 'a-scr', class: 'script', status: 'unsupported', source: 'plugin', manifest: { app: '*', api: 2 } }),
  ], {}],
  [[
    pOf({ id: 'n-c', class: 'content', status: 'loaded', source: 'plugin', bytes: 3, count: 1,
      manifest: { app: '*', api: 2, notices: [{ id: 'n-1', title: 'T', body: 'B' }, { id: 'n-2', title: 'T2', body: 'B2' }] } }),
  ], { app: '0.4.0', api: { current: 3, min: 2 }, vanilla: 'vh' }],
  [[
    pOf({ id: 'q1', class: 'content', status: 'planned', source: 'plugin', manifest: { app: '*', api: 2 } }),
  ], { vanilla: '' }],
];

const checks = [{
  name: 'pluginindex',
  out: canon({
    entries: ENTRY_CASES.map((e) => M.pluginIndexEntry(e)),
    indexes: INDEX_CASES.map(([ps, opts]) => M.buildPluginIndex(ps, opts ?? undefined)),
  }),
  spec: { entries: ENTRY_CASES, indexes: INDEX_CASES },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon({
  entries: ENTRY_CASES.map((e) => M.pluginIndexEntry(e)),
  indexes: INDEX_CASES.map(([ps, opts]) => M.buildPluginIndex(ps, opts ?? undefined)),
}).length);
