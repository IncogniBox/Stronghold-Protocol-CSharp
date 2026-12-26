// tools/dump-vfx-prep.mjs
//
// public/js/render/promote.js + boardArt.js 的纯逻辑：promotionsOf / SOURCE_URL / BOARD_GROUP。
// 用法：node tools/dump-vfx-prep.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/vfxprep.dump.json');
const { promotionsOf } = await import('../reference/app/public/js/render/promote.js');
const { sourceUrl, BOARD_GROUP } = await import('../reference/app/public/js/render/boardArt.js');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (v instanceof Map) return canon([...v.entries()]);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const CHESS = {
  c1: { baseId: 'b1' }, c2: { baseId: 'b1' }, elite: { baseId: 'b1', isGolden: true },
  o1: { baseId: 'b2' }, o2: { baseId: 'b2' }, e2: { baseId: 'b2', isGolden: true },
};
const chessOf = (id) => CHESS[id] || null;

const e = (uid, area, kind, id, extra = {}) => ({ uid, area, piece: { kind, id, ...extra } });
const PREV = [
  e(1, 'board', 'chess', 'c1'), e(2, 'hand', 'chess', 'c2'), e(3, 'board', 'chess', 'o1'),
  e(4, 'hand', 'item', 'x'), e(5, 'hand', 'chess', 'elite'),
];
const NEXT = [
  e(10, 'board', 'chess', 'elite'), e(11, 'hand', 'chess', 'e2'), e(2, 'hand', 'chess', 'c2'),
];
const PREV2 = [e(1, 'hand', 'chess', 'c1'), e(2, 'hand', 'chess', 'c2')];
const NEXT2 = [e(7, 'hand', 'chess', 'c9', { golden: true })];
const PREV3 = [e(1, 'hand', 'chess', 'zz')];
const NEXT3 = [e(8, 'hand', 'chess', 'elite')];

const PROMOS = [
  { prev: PREV, next: NEXT },
  { prev: [], next: NEXT },
  { prev: PREV2, next: NEXT2 },
  { prev: PREV3, next: NEXT3 },
  { prev: PREV, next: null },
];

const CALLS = [];
const SEEN = new Set(['c', 'noext', '.hidden']);
const assets = {
  localUrl: (group, name) => {
    CALLS.push([group, name]);
    if (name === 'empty') return '';
    if (name === 'nonstr') return 5;
    if (name === 'nil') return null;
    return SEEN.has(name) ? `local/${group}/${name}.png` : undefined;
  },
};
const PATHS = ['a/b/c.png', 'c.jpg', 'noext', '.png', 'dir/.hidden.png', 'empty.png', 'nonstr.png', 'nil.png', 'x/y/zz.pcx'];
const URLS = PATHS.map((p) => sourceUrl(assets, p));
const URLS_NULL = PATHS.slice(0, 3).map((p) => sourceUrl(null, p));

const outs = {
  BOARD_GROUP,
  promos: PROMOS.map((c) => {
    const m = promotionsOf(c.prev, c.next, chessOf);
    return [...m.entries()];
  }),
  urls: URLS,
  urlsNull: URLS_NULL,
  calls: CALLS,
};

const checks = [{
  name: 'vxprep', out: canon(outs),
  spec: { prev: PREV, next: NEXT, prev2: PREV2, next2: NEXT2, prev3: PREV3, next3: NEXT3, paths: PATHS, chess: CHESS },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
