// tools/dump-workshopdecls.mjs
//
// shared/workshop.js 的声明表与记录合并：pack.json 顶层键闭集、各类字段闭枚举/上限、mergeRecord / unknownOverrideKeys /
// stripPackOperators。用法：node tools/dump-workshopdecls.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'workshopdecls.dump.json');
const W = await import('../reference/app/shared/workshop.js');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (v instanceof RegExp) return '{"__re":' + JSON.stringify(v.source) + '}';
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const jsonSafe = (v) => (v === undefined ? undefined : JSON.parse(JSON.stringify(v)));

const constants = {};
for (const k of [
  'PACK_ID_RE', 'PACK_FIELDS', 'PACK_TARGETS', 'STARDUST_TARGET_FIELDS', 'STARDUST_CAPABILITY_FIELDS',
  'OVERRIDE_ENTRY_RE', 'VOICE_CDN_FIELDS', 'VOICE_CDN_AUDIO_EXTS', 'WORKSHOP_PANEL_PREFIX',
  'ASSETS_SERVER_POLICIES', 'ASSETS_VERIFY_ALGORITHMS', 'ASSETS_MIRROR_FIELDS', 'ASSETS_MIRROR_MAX',
  'ASSETS_MIRROR_ID_RE', 'CLIENT_PANEL_SLOTS', 'CLIENT_PANEL_REPEATABLE', 'CLIENT_WRAP_COMPONENTS',
  'CLIENT_WRAP_MODES', 'CLIENT_SCREEN_FIELDS', 'CLIENT_SCREEN_ROUTES', 'CLIENT_PANEL_DATA_TABLES',
  'CLIENT_REQUIRES', 'ROOM_FIELDS', 'SERVER_MODULE_USES', 'MAX_SERVER_MODULES', 'MAX_SERVER_MODULE_CHANNELS',
  'META_KEY_CLASSES', 'ROUTE_CACHE_POLICIES', 'SERVER_MEMBERS', 'TRANSPORT_FIELDS', 'TRANSPORT_BOUNDS',
  'MATCH_KIND_FIELDS', 'MATCH_KIND_ID_RE', 'MAX_PACK_MATCH_KINDS', 'MATCH_KIND_SEATS_MAX',
  'SKIN_FIELDS', 'SKIN_ID_RE', 'ART_TABLES', 'OVERRIDE_REPLACE_KEYS', 'OVERRIDE_KEYED_LISTS',
  'OVERRIDE_UNION_LISTS',
]) constants[k] = W[k];

const MERGES = [
  { base: { a: 1, b: { x: 1, y: 2 } }, patch: { b: { x: 9 }, c: 3 } },
  { base: { skill: { a: 1, b: 2 }, k: 1 }, patch: { skill: { a: 9 } } },
  { base: { list: [{ a: 1 }], n: 0 }, patch: { list: [{ b: 2 }] } },
  { base: { talents: [{ index: 0, name: 'a' }, { index: 1, name: 'b' }] },
    patch: { talents: [{ index: 1, name: 'B' }, { index: 3, name: 'c' }] } },
  { base: { talentsBase: [{ index: 0, potMin: 2, name: 'a' }] }, patch: { talentsBase: [{ index: 0, name: 'A' }] } },
  { base: { talentChanges: [{ talentIndex: -1, name: 'x' }, { talentIndex: -1, name: 'y' }] },
    patch: { talentChanges: [{ talentIndex: -1, name: 'z' }] } },
  { base: { members: ['a', 'b'] }, patch: { members: ['b', 'c', 'c'] } },
  { base: {}, patch: { visibleMembers: ['x', 'x'] } },
  { base: { modules: [{ i: 1 }] }, patch: { modules: [{ i: 2 }] } },
  { base: { talents: [{ index: 0, name: 'a' }] }, patch: { talents: [{ name: 'q' }] } },
  { base: null, patch: { a: 1 } },
  { base: { a: 1 }, patch: null },
  { base: { a: 1 }, patch: [1, 2] },
  { base: [1], patch: { a: 1 } },
  { base: { a: { b: { c: 1, d: 2 } } }, patch: { a: { b: { d: 3 } } } },
  { base: { '0': 'zero' }, patch: { '0': 5 } },
];
const merges = MERGES.map((c) => ({
  base: jsonSafe(c.base), patch: jsonSafe(c.patch), out: jsonSafe(W.mergeRecord(jsonSafe(c.base), jsonSafe(c.patch))),
}));

const UNKNOWN = [
  { base: { a: 1, b: 2 }, patch: { a: 9, c: 3 } },
  { base: { a: 1 }, patch: {} },
  { base: null, patch: { a: 1 } },
  { base: { a: 1 }, patch: null },
  { base: { a: 1 }, patch: [1] },
];
const unknown = UNKNOWN.map((c) => ({
  base: jsonSafe(c.base), patch: jsonSafe(c.patch), out: W.unknownOverrideKeys(jsonSafe(c.base), jsonSafe(c.patch)),
}));

const POOL = ['x', 'keep'];
const STRIP_CASES = [
  {
    apply: false,
    packs: [
      { id: 'p1', files: { chess: { c1: { charId: 'x' }, c2: { charId: 'keep' } } } },
    ],
  },
  {
    apply: true,
    packs: [
      { id: 'p1', files: { chess: { c1: { charId: 'x' } } } },
    ],
  },
  {
    apply: false,
    packs: [
      { id: 'p1', stripDiyOverlaps: true, files: { chess: { c1: { charId: 'x' } } } },
    ],
  },
  {
    apply: false,
    packs: [
      { id: 'p1',
        files: { chess: { c1: { charId: 'x' } } } },
    ],
  },
  {
    apply: false,
    packs: [
      { id: 'p2', operators: { y: {} }, files: { chess: { c1: { charId: 'y' } } } },
      { id: 'p1', operators: { z: {} }, files: { chess: { c1: { charId: 'z' } } } },
    ],
  },
  {
    apply: true,
    packs: [
      { id: 'b', files: { chess: { cb: { charId: 'x' } } } },
      { id: 'a', files: { chess: { ca: { charId: 'x' }, ck: { charId: 'keep' } } } },
    ],
  },
  {
    apply: false,
    packs: [{ id: 'p1', files: { chess: { c1: { charId: 'x' }, c2: { charId: '' }, c3: 'nope' } } }],
  },
  {
    apply: false,
    packs: [{ id: 'p1', files: { chess: { c1: { charId: 'x' } } } }],
    noBackups: true,
  },
];
const strip = STRIP_CASES.map((c) => {
  const data = c.noBackups ? {} : { backups: { units: { a: 1 }, diy: { ownedPool: [...POOL], operators: { x: {} } } } };
  const before = jsonSafe(data);
  const r = W.stripPackOperators(jsonSafe(c.packs), data, { apply: c.apply });
  return {
    packs: jsonSafe(c.packs), apply: c.apply, noBackups: !!c.noBackups, before,
    out: jsonSafe(r), data: jsonSafe(data),
  };
});

const spec = { constants, merges, unknown, strip };
const outs = {
  constants: canon(constants), merges: canon(merges), unknown: canon(unknown), strip: canon(strip),
};
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: [{ name: 'workshopdecls', spec, outs }] }, null, 1));
console.log('wrote', OUT, 'outlen', canon(spec).length);
