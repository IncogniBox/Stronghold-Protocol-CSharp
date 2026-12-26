// tools/dump-catalog.mjs
//
// shared/plugins/catalog.js 的对拍：常量 / compareSemver / isCatalogUrl / readCatalog / entryStatus / annotateCatalog。
// 用法：node tools/dump-catalog.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/catalog.dump.json');
const C = await import('../reference/app/shared/plugins/catalog.js');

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

const SHA = 'a'.repeat(64);
const base = {
  id: 'demo-plugin', name: 'Demo', version: '1.2.3', class: 'lang',
  url: 'https://example.com/demo.zip', sha256: SHA,
};
const entry = (extra) => ({ ...base, ...extra });
const without = (k) => { const o = { ...base }; delete o[k]; return o; };
const catalogOf = (plugins, extra) => ({ catalog: 1, name: 'Test catalogue', plugins, ...(extra || {}) });

// ---- readCatalog 用例 ---------------------------------------------------------------------------------
const BIG_URL = 'https://example.com/' + 'p'.repeat(500 - 'https://example.com/'.length);
const URL_500 = BIG_URL.slice(0, 500);
const URL_501 = URL_500 + 'p';
const E80 = '😀'.repeat(80);
const E81 = '😀'.repeat(81);

const readCases = [
  { name: 'null', raw: null },
  { name: 'array', raw: [] },
  { name: 'string', raw: 'x' },
  { name: 'number', raw: 42 },
  { name: 'boolean', raw: true },
  { name: 'empty object', raw: {} },
  { name: 'minimal', raw: catalogOf([]) },
  { name: 'schema present', raw: catalogOf([], { $schema: 'https://example.com/catalog.schema.json' }) },
  { name: 'schema 200', raw: catalogOf([], { $schema: 's'.repeat(200) }) },
  { name: 'schema 201', raw: catalogOf([], { $schema: 's'.repeat(201) }) },
  { name: 'schema number', raw: catalogOf([], { $schema: 1 }) },
  { name: 'unknown top field', raw: { ...catalogOf([]), extra: 1 } },
  { name: 'catalog string', raw: { ...catalogOf([]), catalog: '1' } },
  { name: 'name empty', raw: catalogOf([], { name: '' }) },
  { name: 'name 80', raw: catalogOf([], { name: 'n'.repeat(80) }) },
  { name: 'name 81', raw: catalogOf([], { name: 'n'.repeat(81) }) },
  { name: 'name 80 emoji', raw: catalogOf([], { name: E80 }) },
  { name: 'name 81 emoji', raw: catalogOf([], { name: E81 }) },
  { name: 'plugins object', raw: { ...catalogOf([]), plugins: {} } },
  { name: 'plugins 501', raw: catalogOf(Array.from({ length: 501 }, (_, i) => entry({ id: 'p' + i }))) },
  { name: 'plugins 500', raw: catalogOf(Array.from({ length: 500 }, (_, i) => entry({ id: 'p' + i }))) },
  { name: 'entry not object', raw: catalogOf([5], { name: 'ok' }) },
  { name: 'entry unknown field', raw: catalogOf([entry({ extra: true })]) },
  { name: 'missing id', raw: catalogOf([without('id')]) },
  { name: 'missing name', raw: catalogOf([without('name')]) },
  { name: 'missing version', raw: catalogOf([without('version')]) },
  { name: 'missing class', raw: catalogOf([without('class')]) },
  { name: 'missing url', raw: catalogOf([without('url')]) },
  { name: 'missing sha256', raw: catalogOf([without('sha256')]) },
  { name: 'bad id', raw: catalogOf([entry({ id: 'Demo' })]) },
  { name: 'id number', raw: catalogOf([entry({ id: 5 })]) },
  { name: 'duplicate id', raw: catalogOf([entry({}), entry({ name: 'Demo 2' })]) },
  { name: 'entry name empty', raw: catalogOf([entry({ name: '' })]) },
  { name: 'entry name 81', raw: catalogOf([entry({ name: 'n'.repeat(81) })]) },
  { name: 'entry name 80 emoji', raw: catalogOf([entry({ name: E80 })]) },
  { name: 'entry name 81 emoji', raw: catalogOf([entry({ name: E81 })]) },
  { name: 'version bad', raw: catalogOf([entry({ version: '1.2' })]) },
  { name: 'version prerelease', raw: catalogOf([entry({ version: '1.2.3-beta.1' })]) },
  { name: 'class unknown', raw: catalogOf([entry({ class: 'nope' })]) },
  { name: 'class number', raw: catalogOf([entry({ class: 5 })]) },
  { name: 'description empty', raw: catalogOf([entry({ description: '' })]) },
  { name: 'description 400', raw: catalogOf([entry({ description: 'd'.repeat(400) })]) },
  { name: 'description 401', raw: catalogOf([entry({ description: 'd'.repeat(401) })]) },
  { name: 'url http', raw: catalogOf([entry({ url: 'http://example.com/x.zip' })]) },
  { name: 'url user', raw: catalogOf([entry({ url: 'https://user:pass@example.com/x.zip' })]) },
  { name: 'url localhost', raw: catalogOf([entry({ url: 'https://localhost/x.zip' })]) },
  { name: 'url port', raw: catalogOf([entry({ url: 'https://example.com:8443/x.zip' })]) },
  { name: 'url 501', raw: catalogOf([entry({ url: URL_501 })]) },
  { name: 'sha uppercase', raw: catalogOf([entry({ sha256: 'A'.repeat(64) })]) },
  { name: 'sha 63', raw: catalogOf([entry({ sha256: 'a'.repeat(63) })]) },
  { name: 'bytes negative', raw: catalogOf([entry({ bytes: -1 })]) },
  { name: 'bytes fraction', raw: catalogOf([entry({ bytes: 1.5 })]) },
  { name: 'bytes max', raw: catalogOf([entry({ bytes: 200 * 1024 * 1024 })]) },
  { name: 'bytes too big', raw: catalogOf([entry({ bytes: 200 * 1024 * 1024 + 1 })]) },
  { name: 'bytes string', raw: catalogOf([entry({ bytes: '10' })]) },
  { name: 'homepage bad', raw: catalogOf([entry({ homepage: 'ftp://example.com' })]) },
  { name: 'license empty', raw: catalogOf([entry({ license: '' })]) },
  { name: 'license 81', raw: catalogOf([entry({ license: 'l'.repeat(81) })]) },
  { name: 'authors string', raw: catalogOf([entry({ authors: 'Bob' })]) },
  { name: 'authors empty list', raw: catalogOf([entry({ authors: [] })]) },
  { name: 'authors 17', raw: catalogOf([entry({ authors: Array.from({ length: 17 }, (_, i) => 'a' + i) })]) },
  { name: 'authors 16', raw: catalogOf([entry({ authors: Array.from({ length: 16 }, (_, i) => 'a' + i) })]) },
  { name: 'authors blank', raw: catalogOf([entry({ authors: [''] })]) },
  { name: 'authors number', raw: catalogOf([entry({ authors: [1] })]) },
  { name: 'authors object', raw: catalogOf([entry({ authors: { a: 1 } })]) },
  { name: 'app missing', raw: catalogOf([entry({})]) },
  { name: 'app empty', raw: catalogOf([entry({ app: '' })]) },
  { name: 'app blank', raw: catalogOf([entry({ app: '   ' })]) },
  { name: 'app nope', raw: catalogOf([entry({ app: 'nope' })]) },
  { name: 'app range', raw: catalogOf([entry({ app: '>=0.3.0 <0.4.0' })]) },
  { name: 'app star', raw: catalogOf([entry({ app: '*' })]) },
  { name: 'app x', raw: catalogOf([entry({ app: 'x' })]) },
  { name: 'app hyphen range', raw: catalogOf([entry({ app: '1.2.3 - 2.0.0' })]) },
  { name: 'app 81', raw: catalogOf([entry({ app: '^' + '1'.repeat(79) })]) },
  { name: 'app number', raw: catalogOf([entry({ app: 5 })]) },
  { name: 'mixed entries', raw: catalogOf([entry({}), entry({ id: 'bad', name: '' }), entry({ id: 'other-plugin' })]) },
  {
    name: 'one entry many problems',
    raw: catalogOf([{ id: 'Bad', name: '', version: '1', class: 'x', url: 'http://a', sha256: 'z', bytes: -2, authors: [] }]),
  },
];

// ---- compareSemver -------------------------------------------------------------------------------------
const semverPairs = [
  ['1.2.3', '1.2.4'], ['1.2.4', '1.2.3'], ['1.2.3', '1.2.3'],
  ['1.0.0-beta', '1.0.0'], ['v2.0.0', '1.9.9'], [' 1.2.3 ', '1.2.3'],
  ['abc', '1.0.0'], [null, '1.0.0'], [2, '1.0.0'], ['1.2.3.4', '1.2.3'],
  ['999999999999999999999.0.0', '1.0.0'], ['1.2', '1.2.0'],
  ['1.10.0', '1.9.0'], ['0.3.1', '0.3.0'],
];

// ---- isCatalogUrl --------------------------------------------------------------------------------------
const urlCases = [
  'https://example.com/x.zip', 'https://example.com', 'https://example.com:8443/x',
  'https://user:pass@example.com/x', 'https://localhost/x', 'http://example.com/x',
  'https://127.0.0.1/x', 'https://example.com/x\n', 'https://example.com/',
  'https://example.com/x?q=1#frag', "https://example.com/x[a]@!'()*+,;=%",
  URL_500, URL_501, 'https://-bad.com/x', 'https://bad-.com/x', 'https://a.b.c/x',
  'https://example.com:123456/x', 'https://example.com:00000/x', 'https://example.com./x',
  'https://EXAMPLE.com/X.ZIP', 'https://example.com:8443', 'https://example.com?q',
  5, null, true,
];

// ---- entryStatus ---------------------------------------------------------------------------------------
const statusCases = [];
const apps = [undefined, null, '', '   ', 'nope', '>=0.3.0 <0.4.0', '>=0.4.0', '*', '1.2.3 - 2.0.0'];
const installs = [{ present: false }, { present: true, value: null }, { present: true, value: '1.2.2' },
  { present: true, value: '1.2.3' }, { present: true, value: '1.3.0' }, { present: true, value: '1.2.3-beta' }];
for (const app of apps) {
  for (const inst of installs) {
    const e = app === undefined ? entry({}) : entry({ app });
    const installed = inst.present ? inst.value : undefined;
    statusCases.push({
      entry: e,
      hasInstalled: inst.present,
      installed: inst.present ? inst.value : null,
      hasApp: app !== undefined,
      app: app === undefined ? null : app,
      out: canon(C.entryStatus(e, installed)),
    });
  }
}
// appVersion 显式给出
statusCases.push({
  entry: entry({ app: '>=0.4.0' }), hasInstalled: false, installed: null,
  hasApp: true, app: '>=0.4.0', hasVersion: true, version: '0.4.0',
  out: canon(C.entryStatus(entry({ app: '>=0.4.0' }), undefined, '0.4.0')),
});
statusCases.push({
  entry: entry({ app: null }), hasInstalled: true, installed: '1.2.2',
  hasApp: true, app: null,
  out: canon(C.entryStatus(entry({ app: null }), '1.2.2')),
});

// ---- annotateCatalog -----------------------------------------------------------------------------------
const annotateCatalogDoc = catalogOf([
  entry({}),
  entry({ id: 'newer-plugin', name: 'Newer', version: '2.0.0' }),
  entry({ id: 'old-plugin', name: 'Old', version: '0.9.0', app: '>=0.4.0' }),
]);
const installedMap = { 'demo-plugin': '1.2.2', 'newer-plugin': null, 'old-plugin': '0.9.0' };
const annotateOut = C.annotateCatalog(annotateCatalogDoc, (id) => installedMap[id]);

const annotateCases = [{
  catalog: annotateCatalogDoc,
  installed: installedMap,
  out: canon(annotateOut),
}];

const out = {
  constants: canon({
    limits: C.CATALOG_LIMITS,
    fetchMaxBytes: C.CATALOG_FETCH_MAX_BYTES,
    fields: C.CATALOG_FIELDS,
    entryFields: C.CATALOG_ENTRY_FIELDS,
    entryRequired: C.CATALOG_ENTRY_REQUIRED,
    httpsUrlSource: C.HTTPS_URL_SOURCE,
    appRangePattern: C.APP_RANGE_PATTERN,
  }),
  semver: semverPairs.map(([a, b]) => ({ a: a ?? null, b: b ?? null, out: canon(C.compareSemver(a, b)) })),
  urls: urlCases.map((value) => ({ value: value ?? null, out: canon(C.isCatalogUrl(value)) })),
  reads: readCases.map((c) => ({ name: c.name, raw: c.raw ?? null, out: canon(C.readCatalog(c.raw)) })),
  status: statusCases,
  annotate: annotateCases,
};

const checks = [{ name: 'catalog', out: canon(out), spec: out }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(out).length);
