// tools/dump-i18ndata.mjs
//
// shared/i18nData.js 的对拍：textHash2 / walkOverlay / getPath / buildRecordOverlay /
// applyRecordOverlay / applyFileOverlay。
// 用法：node tools/dump-i18ndata.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'i18ndata.dump.json');
const I = await import('../reference/app/shared/i18nData.js');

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
const jsonSafe = (v) => (v === undefined ? v : JSON.parse(JSON.stringify(v)));

const HASH_CASES = ['', 'a', '攻击力', 'abc', '你好世界', '😀', '\u0000', 'x'.repeat(1000), 123, null, true];
const hashes = HASH_CASES.map((s) => ({ s, out: I.textHash2(s) }));

const OVERLAYS = [
  null, 'x', [], {},
  { a: '甲', b: { c: '乙' }, _h: 'zz' },
  { arr: ['x', null, 'y'], obj: { z: '子' } },
  { '': '空键' },
];
const walk = OVERLAYS.map((ov) => {
  const got = [];
  I.walkOverlay(ov, (path, text) => got.push([path, text]));
  return { ov, out: got };
});

const PATHS = [
  [null, []], [{ a: 1, b: { c: 'x' } }, ['a']], [{ a: 1, b: { c: 'x' } }, ['b', 'c']],
  [{ b: { c: 'x' } }, ['b', 'z']], [[10, 20, 30], [1]], [[10, 20, 30], [5]],
  [[{ x: 'y' }], [0, 'x']], ['str', ['0']], [null, ['a']], [{ a: null }, ['a', 'b']],
  [{ a: { 0: 'z' } }, ['a', 0]],
];
const paths = PATHS.map(([base, path]) => ({
  base, path, out: I.getPath(base, path),
}));

const BUILD_CASES = [
  [],
  [{ path: [], zh: '中文', en: 'English' }],
  [{ path: ['name'], zh: '名字', en: 'Name' }],
  [{ path: ['a'], zh: '甲', en: 'A' }, { path: ['b', 'c'], zh: '乙', en: 'B' }],
  [{ path: ['arr', 1], zh: '一', en: 'one' }, { path: ['arr', 3], zh: '三', en: 'three' }],
  [{ path: ['arr', 0, 'x'], zh: '叉', en: 'x' }],
  [{ path: ['a'], zh: '甲', en: 'A' }, { path: ['a'], zh: '甲2', en: 'A2' }],
  [{ path: [0], zh: '零', en: 'zero' }],
  [{ path: ['deep', 0, 'k'], zh: '深', en: 'deep' }],
];
const builds = BUILD_CASES.map((leaves) => ({ leaves, out: I.buildRecordOverlay(leaves) }));

const BASE_REC = { name: '甲', nested: { x: '乙', y: '丙' }, list: ['一', '二'], keep: '留' };
const OVERLAY_REC = (() => {
  const h = I.textHash2('甲') + I.textHash2('乙') + I.textHash2('一');
  return { name: 'A', nested: { x: 'X' }, list: ['one'], _h: h };
})();
const STALE_REC = (() => {
  const h = 'zz' + I.textHash2('乙');
  return { name: 'A', nested: { x: 'X' }, _h: h };
})();
const APPLY_CASES = [
  { name: 'both', base: BASE_REC, ov: OVERLAY_REC },
  { name: 'stale-first', base: BASE_REC, ov: STALE_REC },
  { name: 's-form', base: '旧', ov: { _s: 'new', _h: I.textHash2('旧') } },
  { name: 's-stale', base: '旧', ov: { _s: 'new', _h: I.textHash2('新') } },
  { name: 's-not-string', base: 5, ov: { _s: 'new', _h: I.textHash2('5') } },
  { name: 'ov-not-object', base: BASE_REC, ov: 'x' },
  { name: 'base-scalar', base: 5, ov: { a: 'b' } },
  { name: 'onto', base: BASE_REC, ov: OVERLAY_REC, onto: { name: '占位', nested: { x: '占' }, list: ['占'], extra: 1 } },
  { name: 'array-ov', base: ['一', '二', '三'], ov: { _h: I.textHash2('一') + I.textHash2('三'), 0: 'one', 2: 'three' } },
  { name: 'array-mismatch', base: { a: '一' }, ov: { 0: 'one', _h: I.textHash2('一') } },
  { name: 'non-numeric-key', base: ['一'], ov: { x: 'X', _h: I.textHash2('一') } },
  { name: 'deep-object-t', base: { a: '一' }, ov: { a: { b: 'x' }, _h: '' }, onto: { a: { b: '占' } } },
];
const apply = APPLY_CASES.map((c) => {
  const base = jsonSafe(c.base), ov = jsonSafe(c.ov), onto = c.onto === undefined ? undefined : jsonSafe(c.onto);
  const r = I.applyRecordOverlay(base, ov, onto);
  return { name: c.name, base, ov, onto: onto === undefined ? null : onto, hasOnto: onto !== undefined,
    applied: r.applied, stale: r.stale, value: r.value };
});

const JSON_FILE = { r1: { name: '甲', v: ['一'] }, r2: { name: '乙' } };
const FILE_OV = (() => ({
  r1: { name: 'A', _h: I.textHash2('甲') },
  r2: { name: 'B', _h: I.textHash2('乙') },
  r3: { name: 'C', _h: 'zz' },
}))();
const FILE_CASES = [
  { name: 'both', json: JSON_FILE, ov: FILE_OV },
  { name: 'onto', json: JSON_FILE, ov: FILE_OV, onto: { r1: { name: '占', v: ['占'] }, r2: { name: '占' }, r9: 1 } },
  { name: 'not-object', json: 'x', ov: FILE_OV },
  { name: 'null-json', json: null, ov: FILE_OV },
];
const fileApply = FILE_CASES.map((c) => {
  const json = jsonSafe(c.json), ov = jsonSafe(c.ov), onto = c.onto === undefined ? undefined : jsonSafe(c.onto);
  const r = I.applyFileOverlay(json, ov, onto);
  return { name: c.name, json, ov, onto: onto === undefined ? null : onto, hasOnto: onto !== undefined,
    applied: r.applied, stale: r.stale, value: r.value };
});

const spec = { OVERLAY_VERSION: I.OVERLAY_VERSION, hashes, walk, paths, builds, apply, fileApply };
const outs = {
  OVERLAY_VERSION: canon(I.OVERLAY_VERSION), hashes: canon(hashes), walk: canon(walk), paths: canon(paths),
  builds: canon(builds), apply: canon(apply), fileApply: canon(fileApply),
};
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: [{ name: 'i18ndata', spec, outs }] }, null, 1));
console.log('wrote', OUT, 'builds', builds.length, 'apply', apply.length, 'outlen', canon(spec).length);
