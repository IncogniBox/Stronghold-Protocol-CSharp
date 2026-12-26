// tools/dump-cloudprefs.mjs
//
// public/js/ui/cloudPrefs.js 的 `readCloudPrefs` / `applyCloudPrefs`（闭白名单、危险键、值有界、整次拒绝）。
// 用法：node tools/dump-cloudprefs.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'cloudprefs.dump.json');
const C = await import('../reference/app/public/js/ui/cloudPrefs.js');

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
const jsonSafe = (v) => (v === undefined ? undefined : JSON.parse(JSON.stringify(v)));

const reads = [
  {
    table: {
      settings: { textSize: 'large', fx: 'full' },
      loadout: { ops: { char_1: { skill: 1 } }, entries: [{ id: 'a', skillIndex: 0 }] },
      ownership: ['char_1', 'char_2'],
      diy: { picks: { slot1: { charId: 'char_1', skillIndex: 0 } } },
      conflict: { char_1: 'packA' },
      appearance: { avatarId: 'a1' },
      lang: 'zh',
    },
    throwing: [],
  },
  { table: { settings: { a: 1 } }, throwing: [] },
  { table: { settings: null, lang: 'en' }, throwing: [] },
  { table: { settings: { a: 1 }, loadout: [1, 2], lang: false }, throwing: ['loadout', 'lang'] },
  { table: {}, throwing: ['settings', 'loadout', 'ownership', 'diy', 'conflict', 'appearance', 'lang'] },
];

const loadFor = (c) => (key, fallback) => {
  if (c.throwing.includes(key)) throw new Error('boom ' + key);
  return Object.prototype.hasOwnProperty.call(c.table, key) ? c.table[key] : undefined;
};

const build = (v) => {
  if (Array.isArray(v)) return v.map(build);
  if (v && typeof v === 'object') {
    if (v.$nan === true) return NaN;
    if (v.$inf === 1) return Infinity;
    if (v.$ninf === 1) return -Infinity;
    if (typeof v.$deep === 'number') { let x = 0; for (let i = 0; i < v.$deep; i++) x = { a: x }; return x; }
    if (typeof v.$str === 'number') return 'x'.repeat(v.$str);
    const o = {};
    for (const [k, val] of Object.entries(v)) Object.defineProperty(o, k, { value: build(val), enumerable: true, writable: true, configurable: true });
    return o;
  }
  return v;
};

const applies = [
  { patch: null },
  { patch: [] },
  { patch: 'x' },
  { patch: 42 },
  { patch: true },
  { patch: {} },
  { patch: { settings: { textSize: 'small' } } },
  { patch: { lang: 'en', diy: { picks: {} }, settings: { textSize: 'large', fx: 'lite' } } },
  { patch: { nope: 1 } },
  { patch: { nope: 1, other: 2, settings: { a: 1 } } },
  { patch: JSON.parse('{"__proto__":1}') },
  { patch: JSON.parse('{"settings":{"__proto__":{"a":1}}}') },
  { patch: { settings: { nested: { constructor: 1 } } } },
  { patch: { settings: { $nan: true } } },
  { patch: { settings: { $inf: 1 } } },
  { patch: { loadout: { $ninf: 1 } } },
  { patch: { settings: { $deep: 7 } } },
  { patch: { settings: { $deep: 8 } } },
  { patch: { settings: { $str: 131070 } } },
  { patch: { settings: { $str: 131071 } } },
  { patch: { settings: { a: [1, 'two', false, null, { b: 3 }] }, lang: 'ja' } },
  { patch: { settings: {} }, saveThrows: 'settings' },
  { patch: { settings: {}, lang: 'en' }, reloadThrows: true },
  { patch: { settings: {}, diy: { $nan: true } } },
  { patch: { constructor: 1 } },
];

const readCases = reads.map((c) => ({
  table: jsonSafe(c.table),
  throwing: c.throwing,
  out: jsonSafe(C.readCloudPrefs({ loadPref: loadFor(c) })),
}));

const applyCases = applies.map((c) => {
  const patch = build(c.patch);
  const calls = [];
  const refusals = [];
  let reloads = 0;
  const out = C.applyCloudPrefs(patch, {
    savePref: (k, v) => {
      if (c.saveThrows === k) throw new Error('save failed ' + k);
      calls.push({ key: k, value: v === undefined ? null : v });
      return true;
    },
    reload: () => {
      reloads++;
      if (c.reloadThrows) throw new Error('reload failed');
    },
    refuse: (code, detail) => refusals.push({ code, detail }),
  });
  return {
    saveThrows: c.saveThrows || null,
    reloadThrows: !!c.reloadThrows,
    out: out === false ? false : jsonSafe(out),
    calls: jsonSafe(calls),
    refusals: jsonSafe(refusals),
    reloads,
  };
});

const applyInputs = applies.map((c) => ({
  patch: c.patch,
  saveThrows: c.saveThrows || null,
  reloadThrows: !!c.reloadThrows,
}));

const constants = {
  CLOUD_PREF_KEYS: C.CLOUD_PREF_KEYS,
  CLOUD_PATCH_MAX_BYTES: C.CLOUD_PATCH_MAX_BYTES,
  CLOUD_PATCH_MAX_DEPTH: C.CLOUD_PATCH_MAX_DEPTH,
  CLOUD_BAD_KEYS: C.CLOUD_BAD_KEYS,
  CLIENT_CLOUD_UNKNOWN_CATEGORY: C.CLIENT_CLOUD_UNKNOWN_CATEGORY,
  CLIENT_CLOUD_BAD_KEY: C.CLIENT_CLOUD_BAD_KEY,
  CLIENT_CLOUD_BAD_VALUE: C.CLIENT_CLOUD_BAD_VALUE,
};

const spec = { constants: jsonSafe(constants), reads: readCases, applies: applyInputs };
const expected = { reads: readCases.map((c) => jsonSafe(c.out)), applies: applyCases };
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: [{ name: 'cloudprefs', spec, expected }] }, null, 1));
console.log('wrote', OUT, 'reads', readCases.length, 'applies', applyCases.length, 'canonlen', canon(spec).length);
