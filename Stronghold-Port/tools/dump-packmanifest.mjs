// tools/dump-packmanifest.mjs
//
// shared/plugins/manifest.js readPackManifest（manifest 1）的对拍。
// 用法：node tools/dump-packmanifest.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/packmanifest.dump.json');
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

const CASES = [
  [false, null, { id: 'p1', type: 'lang', folder: true }],
  [true, null, { id: 'p1', type: 'lang', folder: true }],
  [true, 'x', { id: 'p1' }],
  [true, [], { id: 'p1' }],
  [true, {}, { id: 'p1' }],
  [true, { type: 'lang', lang: 'en', name: 'English', englishName: 'English' }, { id: 'p1', type: 'lang', folder: true }],
  [true, { type: 'lang', lang: 'EN', name: 'E', englishName: 'E' }, { id: 'p1', type: 'lang' }],
  [true, { type: 'lang', lang: 'zh', name: 'Z' }, { id: 'p1', type: 'lang' }],
  [true, { type: 'lang', name: 'N' }, { id: 'p1', type: 'lang' }],
  [true, { type: 'lang', lang: 'bad code', name: 'N' }, { id: 'p1', type: 'lang' }],
  [true, { type: 'lang', lang: 'ja', name: 'J', englishName: 'J', machineTranslated: 5 }, { id: 'p1', type: 'lang' }],
  [true, { type: 'lang', lang: 'en', name: 'N', englishName: 'N', base: 'en', fallback: ['fr'], complete: true,
    numberUnits: ['万', '亿'], files: { ui: 'ui.json', data: 'data.json' } }, { id: 'p1', type: 'lang', folder: true }],
  [true, { type: 'assets' }, { id: 'p1', type: 'assets', folder: true }],
  [true, { type: 'nope' }, { id: 'p1' }],
  [true, { type: 'assets' }, { id: 'p1', type: 'data' }],
  [true, { type: 'lang', name: 'N' }, { id: 'a b', type: 'lang' }],
  [true, { type: 'lang', id: 'other', name: 'N' }, { id: 'p1', type: 'lang' }],
  [true, { type: 'lang', app: 'abc', name: 'N' }, { id: 'p1', type: 'lang' }],
  [true, { type: 'lang', app: '>=9.0.0', name: 'N' }, { id: 'p1', type: 'lang' }],
  [true, { type: 'lang', app: '>=0.2.0', name: 'N' }, { id: 'p1', type: 'lang', app: '0.3.1' }],
  [true, { type: 'lang', name: 'N', files: { data: 'd.json' } }, { id: 'p1', type: 'lang', folder: true }],
  [true, { type: 'lang', name: 'N', files: { ui: 'a/b.json', data: 'x.txt' } }, { id: 'p1', type: 'lang', folder: true }],
  [true, { type: 'lang', name: 'N', files: { ui: 'ui.json', extra: 'e.json' } }, { id: 'p1', type: 'lang', folder: true }],
  [true, { type: 'lang', name: 'N', files: { ui: 'ui.json' } }, { id: 'p1', type: 'lang', folder: false }],
  [true, { type: 'data', name: 'N', files: { ui: 'ui.json' } }, { id: 'p1', type: 'data', folder: true }],
];

const outs = CASES.map(([present, raw, ctx]) => present
  ? M.readPackManifest(raw, ctx)
  : M.readPackManifest(undefined, ctx));

const checks = [{
  name: 'packmanifest', out: canon({ cases: outs }),
  spec: { cases: CASES },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon({ cases: outs }).length);

