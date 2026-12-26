// tools/dump-packs.mjs
//
// shared/packs.js 的对拍：packIndexEntry / buildPackIndex / readPackIndex / langMetaOf。
// 用法：node tools/dump-packs.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/packs.dump.json');
const P = await import('../reference/app/shared/packs.js');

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
  const keys = Object.keys(v).filter((k) => v[k] !== undefined).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const L = (extra = {}) => ({
  id: 'ja-pack', type: 'lang', name: '日本語', englishName: 'Japanese', compatible: true,
  authors: [], credits: '', license: '', version: '1.0.0', app: '>=0.2.0', lang: 'ja',
  base: null, fallback: ['en'], complete: false, machineTranslated: false, numberUnits: null, ...extra,
});
const assets = (extra = {}) => ({
  id: 'my.pack', type: 'assets', name: 'A', englishName: 'A', compatible: false,
  authors: [], credits: '', license: '', version: '2.0.0', app: '*', ...extra,
});

const noBase = L();
delete noBase.base;

const ENTRY_CASES = [
  [L(), { files: { ui: '/packs/ja-pack/ui.json' }, strings: 12 }],
  [noBase, { files: { ui: '/p/1', data: '/p/2' } }],
  [L({ version: '', app: '', complete: true, machineTranslated: true, numberUnits: ['万', '亿'],
    base: 'en', authors: ['a', 'b'], credits: 'c', license: 'MIT' }),
  { files: { ui: '/p/1', data: '/p/2' }, strings: 0 }],
  [L({ base: '' }), { files: {} }],
  [assets(), { files: {} }],
  [assets({ version: '', app: '', authors: ['z'] }), { files: { data: '/x' }, strings: 5 }],
];

const buildCases = [
  [[], null],
  [[], {}],
  [[P.packIndexEntry(ENTRY_CASES[2][0], ENTRY_CASES[2][1]),
    P.packIndexEntry(ENTRY_CASES[4][0], ENTRY_CASES[4][1]),
    P.packIndexEntry(ENTRY_CASES[0][0], ENTRY_CASES[0][1])], {}],
  [[P.packIndexEntry(ENTRY_CASES[0][0], ENTRY_CASES[0][1])], { app: '9.9.9' }],
];

const validLang = { id: 'ja', type: 'lang', name: 'N', englishName: 'J', lang: 'ja', files: { ui: '/packs/ja/ui.json', data: '/packs/ja/data.json' } };
const validAssets = { id: 'art', type: 'assets', name: 'A', englishName: 'A', files: { img: '/packs/art/a.png' } };
const READ_CASES = [
  [null, undefined],
  [{}, undefined],
  [{ packs: 'x' }, undefined],
  [{ packs: [validLang, validAssets, { id: 'BAD ID', type: 'lang', lang: 'ja' }, { id: 'x1', type: 'nope' }, 5, null] }, undefined],
  [{ packs: [validLang, validAssets] }, 'lang'],
  [{ packs: [validLang, validAssets] }, 'assets'],
  [{ packs: [validLang] }, 'data'],
  [{ packs: [{ ...validLang, files: { ui: '//host/x' } }] }, undefined],
  [{ packs: [{ ...validLang, files: { ui: '/a b' } }] }, undefined],
  [{ packs: [{ ...validLang, files: { ui: '/a\\b' } }] }, undefined],
  [{ packs: [{ ...validLang, files: { ui: '/' + 'x'.repeat(300) } }] }, undefined],
  [{ packs: [{ ...validLang, files: { ui: '/' } }] }, undefined],
  [{ packs: [{ ...validLang, files: { data: '/d' } }] }, undefined],
  [{ packs: [{ ...validLang, lang: 'zh' }] }, undefined],
  [{ packs: [{ ...validLang, lang: 'xx' }] }, undefined],
  [{ packs: [{ ...validAssets, files: { img: '//h', ok: '/ok' } }] }, undefined],
  [{ packs: [{ ...validAssets, files: 'x' }] }, undefined],
];

const META_CASES = [
  { id: 'ja', type: 'lang', name: '日本語', englishName: 'Japanese', lang: 'ja', version: '1.2.3', app: '>=0.2.0',
    compatible: false, authors: ['a', '', 'b'], strings: 12, base: 'en', fallback: ['fr', 'ja'],
    complete: true, machineTranslated: true, numberUnits: ['万', '亿'],
    files: { ui: '/u', data: '/d', uiOverlay: '/uo', dataOverlay: '/do' } },
  { id: 'fr', type: 'lang', name: 'F', englishName: 'F', lang: 'fr', authors: 'x', files: { dataOverlay: '/do' } },
  { id: 'de', type: 'lang', name: 'D', englishName: 'D', lang: 'de', strings: 'x', compatible: true },
];

const checks = [{
  name: 'packs',
  out: canon({
    entries: ENTRY_CASES.map(([m, extra]) => P.packIndexEntry(m, extra)),
    builds: buildCases.map(([es, opts]) => P.buildPackIndex(es, opts ?? undefined)),
    reads: READ_CASES.map(([json, type]) => P.readPackIndex(json, type)),
    metas: META_CASES.map((e) => P.langMetaOf(e)),
  }),
  spec: { entries: ENTRY_CASES, builds: buildCases, reads: READ_CASES, metas: META_CASES },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', JSON.stringify(checks[0].out).length);
