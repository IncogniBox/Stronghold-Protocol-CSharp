// tools/dump-manifest.mjs
//
// shared/plugins/manifest.js 的基础面对拍（常量 / id / 路径 / 版本范围 / 声明路径 / 文件规则 / JSON 限制）。
// 用法：node tools/dump-manifest.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/manifest.dump.json');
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

const PACK_IDS = ['a', 'A1', 'a.b_c-d', '-a', '.a', 'a'.repeat(64), 'a'.repeat(65), '', null, 5, '中'];
const PLUGIN_IDS = ['ab', 'a', 'a-b', 'a--b', '-a', 'a_b', 'A', '1'.repeat(32), '1'.repeat(33), null, 5];
const PATHS = ['ui.json', 'img/a.png', 'a/b/c.json', '/a', 'a/', 'a//b', './a', 'a/../b', '.hidden', 'a b/c d.json',
  'a'.repeat(200), 'a'.repeat(201), '', 'a\\b', 'a/./b', 'a/.b', 'a/b.', null, 5];
const EXTS = ['a.json', 'A.JSON', 'a.tar.gz', 'a.', 'json', '.json', 'dir/a.skel', '', null];
const SEMVERS = ['1.2.3', '0.0.0', '1.2.3-dev', '1.2.3+build.1', '01.2.3', '1.2', '1.2.3-', '1.2.3+', 'v1.2.3',
  '1.2.3-alpha.1+b', 'a'.repeat(65), null, 5];
const RANGES = ['', '*', 'x', '>=0.2.0', '>=0.2.0 <0.3.0', '0.2.x', '^0.2.0', '~0.2.1', '0.2', '0.2.0',
  '^0.0.1', '^1.2.3', '~1', '~1.2', '>=1.0.0 <2.0.0 || >=3.0.0', '||', '>=x', 'abc', '>', '>= 1.2.3'];
const MATCHES = [
  ['>=0.2.0', '0.3.1'], ['>=0.2.0 <0.3.0', '0.3.1'], ['0.2.x', '0.2.9'], ['0.2.x', '0.3.0'],
  ['^0.2.0', '0.2.5'], ['^0.2.0', '0.3.0'], ['~0.2.1', '0.2.9'], ['~0.2.1', '0.3.0'],
  ['>=1.0.0 <2.0.0 || >=3.0.0', '3.1.0'], ['', '0.3.1'], ['abc', '0.3.1'], ['>=0.2.0', 'abc'],
  ['0.2.0-dev', '0.2.0'], ['^0.0.1', '0.0.2'], ['^0.0.1', '0.1.0'], ['*', '9.9.9'],
];
const DECLARED = [
  {},
  { files: { ui: 'ui.json', data: 'data.json' }, parts: { assets: { files: ['a.png', 'ui.json'] }, data: { files: ['d.json'] } },
    entry: { client: 'page/index.html', sim: 'sim.js' } },
  { files: null, parts: {}, entry: { a: null } },
];
const FILE_MANIFESTS = [
  { class: 'content', files: {}, parts: {}, entry: {} },
  { class: 'ui', files: {}, parts: {}, entry: { client: 'page/index.html' } },
  { class: 'lang', files: { ui: 'ui.json' }, parts: {}, entry: {} },
];
const FILE_LISTS = [
  [],
  [{ rel: 'a.json', bytes: 10 }],
  [{ rel: 'a.png', bytes: 10 }, { rel: 'plugin.json', bytes: 5 }, { rel: 'README.md', bytes: 5 }, { rel: '.lock', bytes: 1 }],
  [{ rel: 'a.exe', bytes: 1 }],
  [{ rel: 'link', bytes: 1, link: true }],
  [{ rel: 'page/index.html', bytes: 1 }, { rel: 'other/x.js', bytes: 1 }],
  [{ rel: 'ui.json', bytes: 9 * 1024 * 1024 }],
  [{ rel: 'a.json', bytes: 1 }, { rel: 'a.json', bytes: 1 }],
];
const JSONS = [null, 1, 'x', true, [], {}, { a: 1, b: { c: [1, 2] } }, [1, [2, [3]]],
  { 'x.y': { z: 1 } }, { a: 1e9 }, { a: 1e9 + 1 }, { a: -1e9 - 1 }, { a: 1.5e9 }];

const outs = {
  constants: {
    manifestFile: M.PLUGIN_MANIFEST, packManifest: M.PACK_MANIFEST, indexVersion: M.PLUGIN_INDEX_VERSION,
    url: M.PLUGINS_URL, limits: M.PLUGIN_LIMITS, image: M.PLUGIN_IMAGE_EXTS, audio: M.PLUGIN_AUDIO_EXTS,
    assetExt: M.ASSET_EXT, classes: M.PLUGIN_CLASSES, packTypes: M.PACK_TYPES, permissions: M.PERMISSIONS,
    fields: M.MANIFEST_FIELDS, slots: M.UI_SLOT_IDS,
  },
  isPackId: PACK_IDS.map((x) => M.isPackId(x)),
  isPluginId: PLUGIN_IDS.map((x) => M.isPluginId(x)),
  isPackPath: PATHS.map((x) => M.isPackPath(x)),
  ext: EXTS.map((x) => M.extOf(x)),
  semver: SEMVERS.map((x) => M.isSemver(x)),
  isRange: RANGES.map((x) => M.isVersionRange(x)),
  matches: MATCHES.map(([r, v]) => M.appVersionMatches(r, v)),
  matchesDefault: ['>=0.3.0', '>=0.4.0', '*', ''].map((r) => M.appVersionMatches(r)),
  declared: DECLARED.map((m) => M.declaredPaths(m)),
  files: [
    [0, 0], [0, 1], [0, 2], [0, 3], [0, 4], [1, 5], [2, 6], [0, 7], [2, 1],
  ].map(([mi, fi]) => M.checkPluginFiles(FILE_MANIFESTS[mi], FILE_LISTS[fi])),
  limitsJson: JSONS.map((j) => M.checkJsonLimits(j)),
  limitsSafe: JSONS.map((j) => M.checkJsonLimits(j, { numbers: 'safe' })),
  status: ['lang', 'cosmetic', 'content', 'script', 'ui', 'trusted', 'nope', null].map((c) => M.classStatus(c)),
};

const checks = [{
  name: 'manifest', out: canon(outs),
  spec: { packIds: PACK_IDS, pluginIds: PLUGIN_IDS, paths: PATHS, exts: EXTS, semvers: SEMVERS, ranges: RANGES,
    matches: MATCHES, declared: DECLARED, fileManifests: FILE_MANIFESTS, fileLists: FILE_LISTS, jsons: JSONS },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
