// tools/dump-scriptload.mjs
//
// shared/plugins/scriptLoad.js 的纯逻辑面对拍：scriptExecution / browserScriptSources / scriptUrl / verifyScripts。
// 用法：node tools/dump-scriptload.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'scriptload.dump.json');
const L = await import('../reference/app/shared/plugins/scriptLoad.js');
const { sha256Hex } = await import('../reference/app/shared/sha256.js');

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
const attempt = (fn) => {
  try { const v = fn(); return { ok: v === undefined ? null : v }; } catch (e) { return { err: e.message }; }
};

// ---- scriptExecution -----------------------------------------------------------------------------------
const execCases = [
  { name: 'empty', scripts: [] },
  { name: 'trusted', scripts: [{ execution: 'trusted' }] },
  { name: 'default', scripts: [{}] },
  { name: 'null execution', scripts: [{ execution: null }] },
  { name: 'sandbox', scripts: [{ execution: 'sandbox', class: 'script' }] },
  { name: 'sandbox two', scripts: [{ execution: 'sandbox', class: 'script' }, { execution: 'sandbox', class: 'script' }] },
  { name: 'sandbox wrong class', scripts: [{ execution: 'sandbox', class: 'trusted' }] },
  { name: 'mixed', scripts: [{ execution: 'sandbox', class: 'script' }, { execution: 'trusted' }] },
  { name: 'unknown mode', scripts: [{ execution: 'native' }] },
  { name: 'second default', scripts: [{ execution: 'trusted' }, {}] },
];

// ---- browserScriptSources / scriptUrl ------------------------------------------------------------------
const SOURCE_SDK = "import kit from 'sp:sdk@1';\nconst x = 1;";
const bsCases = [
  {
    name: 'sim entry',
    p: {
      manifestSource: JSON.stringify({ class: 'script', id: 'demo-plugin', entry: { sim: 'main.js' } }),
      sources: { 'main.js': SOURCE_SDK, 'other.js': 'const a = 1;' },
    },
  },
  {
    name: 'meta entry',
    p: {
      manifestSource: JSON.stringify({ class: 'script', id: 'demo-plugin', entry: { meta: 'meta.js' } }),
      sources: { 'meta.js': SOURCE_SDK },
    },
  },
  {
    name: 'no entry',
    p: { manifestSource: JSON.stringify({ class: 'script', id: 'demo-plugin' }), sources: { 'main.js': SOURCE_SDK } },
  },
  {
    name: 'shared entry',
    p: {
      manifestSource: JSON.stringify({ entry: { sim: 'main.js', meta: 'main.js' } }),
      sources: { 'main.js': SOURCE_SDK },
    },
  },
  {
    name: 'multi import',
    p: {
      manifestSource: JSON.stringify({ entry: { sim: 'main.js' } }),
      sources: { 'main.js': "import a from 'sp:sdk@1';\nimport b from 'sp:sdk@1';" },
    },
  },
];
const urlCases = [
  { cs: 'a'.repeat(64), id: 'demo-plugin', rel: 'main.js' },
  { cs: 'abc', id: 'demo-plugin', rel: 'a/b.js' },
  { cs: 5, id: 'demo-plugin', rel: 'main.js' },
  { cs: null, id: 'x', rel: 'y.js' },
  { cs: '0123456789abcdefXYZ', id: 'x', rel: 'y.js' },
];

// ---- verifyScripts -------------------------------------------------------------------------------------
const makeDesc = (id, cls, source, opts = {}) => {
  const manifest = {
    class: opts.manifestClass ?? cls,
    id: opts.manifestId ?? id,
    entry: opts.entry ?? { sim: 'main.js' },
  };
  const p = { id: opts.descId ?? id, class: cls, manifestSource: JSON.stringify(manifest), sources: { 'main.js': source } };
  if (opts.execution !== undefined) p.execution = opts.execution;
  if (opts.browserSources) p.browserSources = opts.browserSources;
  return p;
};
const hashInputFor = (descs) => ({
  plugins: descs.map((p) => ({
    id: p.id,
    files: {
      '@script': sha256Hex(JSON.stringify(p)),
      'plugin.json': sha256Hex(p.manifestSource),
      'main.js': sha256Hex(p.sources['main.js']),
    },
  })),
  settings: {},
});
const SRC = "import kit from 'sp:sdk@1';\nexport default function setup(sp) { return 1; }";
const d1 = makeDesc('demo-plugin', 'script', SRC);
const d2 = makeDesc('other-plugin', 'trusted', "const x = 2;\nexport default function setup() {}");
const hi12 = hashInputFor([d1, d2]);
const tamper = (input, fn) => {
  const copy = JSON.parse(JSON.stringify(input));
  fn(copy);
  return copy;
};
const verifyCases = [
  { name: 'empty', scripts: [], input: { plugins: [], settings: {} } },
  { name: 'ok one', scripts: [d1], input: hashInputFor([d1]) },
  { name: 'ok two', scripts: [d1, d2], input: hi12 },
  { name: 'wrong order', scripts: [d2, d1], input: hi12 },
  { name: 'extra script', scripts: [d1, d2, makeDesc('third-plugin', 'script', SRC)],
    input: hashInputFor([d1, d2, makeDesc('third-plugin', 'script', SRC)]) },
  { name: 'missing script', scripts: [d1], input: hi12 },
  { name: 'descriptor hash', scripts: [d1], input: tamper(hashInputFor([d1]), (h) => { h.plugins[0].files['@script'] = 'b'.repeat(64); }) },
  { name: 'manifest hash', scripts: [d1], input: tamper(hashInputFor([d1]), (h) => { h.plugins[0].files['plugin.json'] = 'b'.repeat(64); }) },
  { name: 'entry hash', scripts: [d1], input: tamper(hashInputFor([d1]), (h) => { h.plugins[0].files['main.js'] = 'b'.repeat(64); }) },
  {
    name: 'class mismatch',
    scripts: [makeDesc('demo-plugin', 'script', SRC, { manifestClass: 'ui' })],
    input: hashInputFor([makeDesc('demo-plugin', 'script', SRC, { manifestClass: 'ui' })]),
  },
  {
    name: 'id mismatch',
    scripts: [makeDesc('demo-plugin', 'script', SRC, { manifestId: 'other-plugin' })],
    input: hashInputFor([makeDesc('demo-plugin', 'script', SRC, { manifestId: 'other-plugin' })]),
  },
  {
    name: 'browser match',
    scripts: [(() => { const p = makeDesc('demo-plugin', 'script', SRC); p.browserSources = L.browserScriptSources(p); return p; })()],
    input: null,
  },
  {
    name: 'browser mismatch',
    scripts: [(() => { const p = makeDesc('demo-plugin', 'script', SRC); p.browserSources = { 'main.js': 'x' }; return p; })()],
    input: null,
  },
  {
    name: 'execution mismatch',
    scripts: [makeDesc('demo-plugin', 'script', SRC, { execution: 'sandbox' }), makeDesc('other-plugin', 'script', SRC, { execution: 'trusted' })],
    input: null,
  },
];
// input 为 null 的用例：按脚本自己算 hashInput（浏览器快照 / 执行模式仍在验证范围内）。
for (const c of verifyCases) if (!c.input) c.input = hashInputFor(c.scripts.filter((p) => p.class === 'script' || p.class === 'trusted'));

const out = {
  execution: execCases.map((c) => ({ name: c.name, scripts: c.scripts, out: canon(attempt(() => L.scriptExecution(c.scripts))) })),
  browser: bsCases.map((c) => ({ name: c.name, p: c.p, out: canon(attempt(() => L.browserScriptSources(c.p))) })),
  urls: urlCases.map((c) => ({ cs: c.cs, id: c.id, rel: c.rel, out: canon(L.scriptUrl(c.cs, c.id, c.rel)) })),
  verify: verifyCases.map((c) => ({ name: c.name, scripts: c.scripts, input: c.input, out: canon(attempt(() => L.verifyScripts(c.scripts, c.input))) })),
};

const checks = [{ name: 'scriptload', out: canon(out), spec: out }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(out).length);
