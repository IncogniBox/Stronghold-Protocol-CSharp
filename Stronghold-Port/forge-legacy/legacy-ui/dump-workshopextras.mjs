// tools/dump-workshopextras.mjs
//
// shared/workshop.js 第一组纯函数：素材 URL / 形态死链 / 试玩直送 id / 口径数据文件 / 内容文件 / 可覆盖判定。
// 用法：node tools/dump-workshopextras.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'workshopextras.dump.json');
const W = await import('../reference/app/shared/workshop.js');
const V = await import('../reference/app/shared/variants.js');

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
  if (v instanceof RegExp) return '{' + JSON.stringify('__re') + ':' + canon(v.source + '/' + v.flags) + '}';
  if (v instanceof Set) return '{' + JSON.stringify('__set') + ':[' + [...v].sort().map(canon).join(',') + ']}';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const jsonSafe = (v) => (v === undefined ? v : JSON.parse(JSON.stringify(v)));

const constants = {
  PACK_UNKNOWN_FIELD_CODE: W.PACK_UNKNOWN_FIELD_CODE,
  WORKSHOP_RESOURCE_PREFIX: W.WORKSHOP_RESOURCE_PREFIX,
  WORKSHOP_CONTENT_FILES: W.WORKSHOP_CONTENT_FILES,
  UNIT_REQUIRED_FIELDS: W.UNIT_REQUIRED_FIELDS.map((f) => ({ key: f.key, code: f.code, detail: f.detail })),
  VARIANT_AXIS_NAMES: V.VARIANT_AXIS_NAMES,
  ART_SPINE_URLS: W.ART_SPINE_URLS,
  ART_SPINE_LISTS: W.ART_SPINE_LISTS,
  ART_SPINE_PASSTHROUGH: W.ART_SPINE_PASSTHROUGH,
  ASSETS_FILE_CODES: W.ASSETS_FILE_CODES,
  VOICE_CDN_SHA256_RE: W.VOICE_CDN_SHA256_RE,
  ASSETS_MIRROR_SHA256_RE: W.ASSETS_MIRROR_SHA256_RE,
  PACK_CHANNEL_RE: W.PACK_CHANNEL_RE,
  CLIENT_MAX_PANEL_DATA_TABLES: W.CLIENT_MAX_PANEL_DATA_TABLES,
};

const URL_CASES = [
  ['abc', 'a.png'], ['abc', 'dir/a.png'], ['abc', '中文/图 1.png'], ['a b', 'x'], ['a/b', 'x'],
  ['abc', ''], ['abc', null], [null, 'x'], ['', 'x'], ['abc', 'a%b?c#d'],
];
const assetUrls = URL_CASES.map(([packId, rel]) => ({ packId, rel, out: W.workshopAssetUrl(packId, rel) }));
const assetUrlsPrefix = [
  { packId: 'abc', rel: 'a/b', prefix: '/x/', out: W.workshopAssetUrl('abc', 'a/b', '/x/') },
];

const FORM_CASES = [
  null, 'x', {},
  { t: { spine: { walk: { next: 'run' }, run: {} } } },
  { t: { spine: { walk: { next: 'nope' } } } },
  { t: { enemy_1288_duskls: { husk: { next: 'revived' } } } },
  { t: { enemy_1288_duskls: { husk: { next: 'nope' } } } },
  { t: { spine: { walk: null } } },
  { t: { spine: { walk: { next: 5 } } } },
  { t: { a: { s: { k: { next: 'x' } } }, b: { s2: { k2: { next: 'y' } } } } },
];
const deadLinks = FORM_CASES.map((decl) => ({ decl: jsonSafe(decl), out: W.formNextDeadLink(jsonSafe(decl)) }));

const PLAYTEST_CASES = [
  { declared: ['a', 'b', 'a', '', 1, 'c'], overrides: ['chess:c'], own: ['a'] },
  { declared: null, overrides: null, own: null },
  { declared: ['x'], overrides: [], own: new Set(['y']) },
];
const playtest = PLAYTEST_CASES.map((c) => ({
  declared: jsonSafe(c.declared), overrides: jsonSafe(c.overrides), own: c.own ? [...c.own] : null,
  out: W.playtestUnknownIds(c.declared, c.overrides, c.own ?? []),
}));

const VARIANT_CASES = [
  { axis: 'training', file: 'chess', id: 'c1', patch: { stats: { atk: 1 } } },
  { axis: 'form', file: 'units', id: 'u1', patch: { name: 'x' } },
  { axis: 'deploy', file: 'stages', id: 's1', patch: { rows: [] } },
];
const variantFiles = [
  null, 'x', [], {},
  { training: { chess: { c1: { a: 1 } } } },
  { training: {} },
  { ['x'.repeat(70)]: { chess: { c1: { a: 1 } } } },
  { training: { config: { c1: { a: 1 } } } },
  { training: { variants: { c1: { a: 1 } } } },
  { training: { chess: {} } },
  { training: { chess: { 'bad id': { a: 1 } } } },
  { training: { chess: { c1: {} } } },
  { training: { chess: { c1: 'x' } } },
];
const variantNorm = variantFiles.map((json) => ({ json: jsonSafe(json), out: W.normalizeVariantDataFile(jsonSafe(json)) }));

const CONTENT_CASES = [
  ['chess', { a: { chessId: 'a', name: 'x' } }],
  ['chess', { a: { chessId: 'b' } }],
  ['chess', { a: { chessId: 5 } }],
  ['chess', 'x'],
  ['chess', {}],
  ['chess', { 'bad id': {} }],
  ['chess', { a: 5 }],
  ['items', { i: { id: 'i' } }],
  ['bosses', { b: { bossId: 'b' } }],
  ['variants', { training: { chess: { c: { a: 1 } } } }],
  ['units', { u: { charId: 'u', name: 'n', rarity: 5, profession: 'WARRIOR', subProfessionId: 's', forms: { f: {} } } }],
  ['units', { u: { charId: 'u', name: 'n', rarity: 5, profession: 'WARRIOR', subProfessionId: 's' } }],
  ['units', { u: { charId: 'u', name: 'n', rarity: 5.5, profession: 'WARRIOR', subProfessionId: 's', forms: {} } }],
  ['units', { u: { charId: 'u', name: '', rarity: 5, profession: 'WARRIOR', subProfessionId: 's', forms: { f: {} } } }],
  ['units', { u: { charId: 'u', name: 'n', rarity: 5, profession: '', subProfessionId: 's', forms: { f: {} } } }],
  ['units', { u: { charId: 'u', name: 'n', rarity: 5, profession: 'WARRIOR', subProfessionId: '', forms: { f: {} } } }],
];
const contentNorm = CONTENT_CASES.map(([file, json]) => ({ file, json: jsonSafe(json), out: W.normalizeContentFile(file, jsonSafe(json)) }));

const overridable = [null, '', 'variants', 'config', 'chess', 'units', 'notices', 5].map((f) => ({ f, out: W.isOverridableContentFile(f) }));

const spec = {
  constants, assetUrls, assetUrlsPrefix, deadLinks, playtest, variantNorm, contentNorm, overridable,
};
const outs = {
  constants: canon(constants), assetUrls: canon(assetUrls), assetUrlsPrefix: canon(assetUrlsPrefix),
  deadLinks: canon(deadLinks), playtest: canon(playtest), variantNorm: canon(variantNorm),
  contentNorm: canon(contentNorm), overridable: canon(overridable),
};
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: [{ name: 'workshopextras', spec, outs }] }, null, 1));
console.log('wrote', OUT, 'outlen', canon(spec).length);
