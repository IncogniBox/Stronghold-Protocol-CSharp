// tools/dump-pluginmanifest.mjs
//
// shared/plugins/manifest.js readPluginManifest（manifest 2）的对拍。
// 用法：node tools/dump-pluginmanifest.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/pluginmanifest.dump.json');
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
  const keys = Object.keys(v).filter((k) => v[k] !== undefined).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const base = { name: 'C', version: '1.0.0', app: '*', api: 1 };
const content = (extra) => ({ manifest: 2, class: 'content', ...base, ...extra });

const CASES = [
  // 形状 / 版本
  [null, { id: 'p-one' }],
  [{}, { id: 'p-one' }],
  [{ manifest: 1 }, { id: 'p-one' }],
  [{ manifest: 2 }, { id: 'p-one' }],
  [{ manifest: 2, class: 'nope' }, { id: 'p-one' }],
  [{ manifest: 2, class: 5 }, { id: 'p-one' }],
  [{ manifest: 2, class: 'content', name: 'C', version: '1.0.0', app: '*', api: 1 }, {}],
  [{ manifest: 2, class: 'content', name: 'C', version: '1.0.0', app: '*', api: 1, id: 'other', foo: 1 }, { id: 'p-one' }],

  // lang 类
  [{ manifest: 2, class: 'lang', name: '日本語', englishName: 'Japanese', version: '1.0.0', lang: 'ja' }, { id: 'lang-ja' }],
  [{ manifest: 2, class: 'lang', name: 'N', version: '1.0.0', lang: 'zh' }, { id: 'lang-zh' }],
  [{ manifest: 2, class: 'lang', name: 'N', version: '1.0.0' }, { id: 'lang-n' }],
  [{ manifest: 2, class: 'lang', name: 'N', englishName: 'J', version: '1.0.0', lang: 'ja', files: { ui: 'ui.json', data: 'd.json' } }, { id: 'lang-ja' }],
  [{ manifest: 2, class: 'lang', name: 'N', englishName: 'J', version: '1.0.0', lang: 'ja', files: { nope: 'x.json' } }, { id: 'lang-ja' }],
  [{ manifest: 2, class: 'lang', name: 'N', englishName: 'J', version: '1.0.0', lang: 'ja', files: { ui: '../ui.json' } }, { id: 'lang-ja' }],
  [{ manifest: 2, class: 'lang', name: 'N', version: '1.0.0', lang: 'ja', englishName: 'J' }, { id: 'lang-ja' }],

  // 名称 / 描述 / sourceLang
  [content({ name: { en: 'C', ja: 'シー', 'bad code': 'x' }, description: 'd', sourceLang: 'en' }), { id: 'cont' }],
  [content({ name: { en: 'C' }, sourceLang: 'bad code' }), { id: 'cont' }],
  [content({ name: 5, description: ['x'] }), { id: 'cont' }],

  // 版本 / app / api
  [{ manifest: 2, class: 'content', name: 'C', version: '1.0', app: 'abc', api: 1.5 }, { id: 'cont' }],
  [content({ version: '0.2.1-beta.1', app: '>=9.0.0', api: 0 }), { id: 'cont' }],
  [{ manifest: 2, class: 'content', name: 'C', version: '1.0.0', app: '>=0.3.0 <0.4.0', api: 2 }, { id: 'cont', app: '0.3.1' }],
  [{ manifest: 2, class: 'content', name: 'C', version: '1.0.0', app: '>=0.3.0', api: 2, offers: {} }, { id: 'cont' }],
  [{ manifest: 2, class: 'content', name: 'C', version: '1.0.0', app: '>=0.3.0', api: 2, offers: {} }, { id: 'cont', api: { min: 1, current: 1 } }],

  // scope / homepage
  [content({ scope: ['server'] }), { id: 'cont' }],
  [content({ scope: [] }), { id: 'cont' }],
  [content({ scope: ['room', 'room'] }), { id: 'cont' }],
  [content({ scope: 'room' }), { id: 'cont' }],
  [content({ homepage: 'https://example.com/x' }), { id: 'cont' }],
  [content({ homepage: 'ftp://example.com' }), { id: 'cont' }],

  // 依赖 / 顺序 / 优先级
  [content({ requires: { 'other-p': '>=1.0.0', 'bad id': '*', cont: '1.0.0', 'z-p': '' }, optional: { x: 1 }, conflicts: { 'other-p': '>=2.0.0' }, loadAfter: ['a', 'cont', 'a'], loadBefore: ['a'], priority: 1.5 }), { id: 'cont' }],
  [content({ requires: { 'other-p': '^1.2.0' }, optional: {}, conflicts: {}, loadAfter: [], loadBefore: [], priority: -20 }), { id: 'cont' }],
  [content({ requires: null, loadAfter: 'a', priority: 'x' }), { id: 'cont' }],

  // settings
  [content({ settings: {
    flag: { type: 'boolean' },
    flag2: { type: 'boolean', default: false },
    badflag: { type: 'boolean', default: 1 },
    count: { type: 'integer', min: 0, max: 10, step: 2, default: 4 },
    ratio: { type: 'number', min: 0.5, max: 2, default: 1 },
    mode: { type: 'enum', options: ['a', 'b'], default: 'b' },
    badenum: { type: 'enum', options: [] },
    badrange: { type: 'integer', min: 10, max: 1 },
    offgrid: { type: 'integer', min: 1, max: 10, step: 3, default: 2 },
    notype: { default: 1 },
    '9x': { type: 'boolean' },
    labelled: { type: 'boolean', label: { en: 'L' }, extra: 1 },
  } }), { id: 'cont' }],
  [content({ settings: [] }), { id: 'cont' }],

  // parts
  [content({ data: 'data/a.json', permissions: ['data.add'] }), { id: 'cont' }],
  [content({ data: ['a.json', 'b.json', 'a.json'], permissions: ['data.patch'] }), { id: 'cont' }],
  [content({ data: [], permissions: [] }), { id: 'cont' }],
  [content({ data: 'a.txt', i18n: { ja: 'i18n/ja.json', 'xx-YY_zz': 'nope.json' } }), { id: 'cont' }],
  [content({ i18n: 'x.json' }), { id: 'cont' }],
  [{ manifest: 2, class: 'cosmetic', name: 'A', version: '1.0.0', app: '*', api: 1, assets: { images: { a: 'img/a.png' }, ref: 'x/y.json' }, permissions: ['assets.add'] }, { id: 'cos' }],
  [{ manifest: 2, class: 'cosmetic', name: 'A', version: '1.0.0', app: '*', api: 1, assets: { bad: '../a.png', txt: 'a.txt', ok: ['b.ogg', 3] }, permissions: ['assets.override'] }, { id: 'cos' }],
  [{ manifest: 2, class: 'cosmetic', name: 'A', version: '1.0.0', app: '*', api: 1, theme: { vars: { '--bg-0': '#101010' } }, permissions: ['theme'] }, { id: 'cos' }],
  [{ manifest: 2, class: 'cosmetic', name: 'A', version: '1.0.0', app: '*', api: 1, theme: { '--bg-0': '#101010', '--nope': '1' }, permissions: ['theme'] }, { id: 'cos' }],
  [content({ assets: 'x.json' }), { id: 'cont' }],
  [content({ theme: { vars: {} }, permissions: [] }), { id: 'cont' }],

  // entry / slots
  [{ manifest: 2, class: 'ui', name: 'U', version: '1.0.0', app: '*', api: 1, entry: { client: 'frame/index.html' }, slots: ['hud.right'], permissions: ['ui.frame'] }, { id: 'ui-one' }],
  [{ manifest: 2, class: 'ui', name: 'U', version: '1.0.0', app: '*', api: 1, entry: { client: 'frame/index.html' }, permissions: ['ui.frame'] }, { id: 'ui-one' }],
  [{ manifest: 2, class: 'ui', name: 'U', version: '1.0.0', app: '*', api: 1, entry: { client: 'index.html' }, slots: ['hud.right', 'hud.right'], permissions: ['ui.frame'] }, { id: 'ui-one' }],
  [{ manifest: 2, class: 'ui', name: 'U', version: '1.0.0', app: '*', api: 1, slots: ['hud.right'], permissions: [] }, { id: 'ui-one' }],
  [content({ entry: { client: 'x.html' } }), { id: 'cont' }],
  [content({ entry: { nope: 'x.js' } }), { id: 'cont' }],
  [content({ entry: 'x.js' }), { id: 'cont' }],
  [{ manifest: 2, class: 'script', name: 'S', version: '1.0.0', app: '*', api: 2, entry: { sim: 'sim.js', meta: 'meta.js' }, permissions: ['sim.code', 'meta.code', 'mode.code'], overrides: ['kit_1', 'kit-2'] }, { id: 'scr' }],
  [{ manifest: 2, class: 'script', name: 'S', version: '1.0.0', app: '*', api: 2, entry: { sim: 'sim.ts' }, permissions: ['sim.code'], overrides: ['bad id'] }, { id: 'scr' }],
  [{ manifest: 2, class: 'trusted', name: 'T', version: '1.0.0', app: '*', api: 1, entry: { client: 'ui.js', server: 'srv.js' }, permissions: ['trusted.page', 'trusted.server'] }, { id: 'tr' }],
  [content({ overrides: ['kit'] }), { id: 'cont' }],

  // 权限
  [content({ data: 'a.json', permissions: ['nope', 5, 'dsl'] }), { id: 'cont' }],
  [content({ data: 'a.json', permissions: ['ui.frame'] }), { id: 'cont' }],
  [content({ permissions: ['data.add', 'data.add'] }), { id: 'cont' }],
  [content({ permissions: 'data.add' }), { id: 'cont' }],

  // lang 专属字段
  [content({ lang: 'ja', base: 'en', fallback: ['fr'], complete: true, machineTranslated: 'yes', numberUnits: ['万', '亿'] }), { id: 'cont' }],

  // notices / rules
  [content({ notices: [{ id: 'n-1', title: 'T', body: 'B' }, { id: 'bad id' }] }), { id: 'cont' }],
  [content({ notices: 'x' }), { id: 'cont' }],
  [content({ rules: { shopBias: 'bondBias' } }), { id: 'cont' }],
  [content({ rules: { nope: 'x' } }), { id: 'cont' }],
  [content({ rules: {} }), { id: 'cont' }],
  [{ manifest: 2, class: 'lang', name: 'N', englishName: 'J', version: '1.0.0', lang: 'ja', rules: { unequip: 'allow' } }, { id: 'lang-ja' }],
];

const outs = CASES.map(([raw, ctx]) => M.readPluginManifest(raw, ctx));

const checks = [{
  name: 'pluginmanifest', out: canon({ cases: outs }),
  spec: { cases: CASES },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon({ cases: outs }).length);
