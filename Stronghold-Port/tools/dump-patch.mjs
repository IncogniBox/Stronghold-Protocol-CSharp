// tools/dump-patch.mjs
//
// shared/plugins/patch.js 的对拍：PATCH_OPS / normalizeSettings / applyPatches。
// 用法：node tools/dump-patch.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/patch.dump.json');
const P = await import('../reference/app/shared/plugins/patch.js');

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

const DEFS = {
  flag: { type: 'boolean', default: false },
  mode: { type: 'enum', options: ['a', 'b'], default: 'a' },
  count: { type: 'integer', min: 0, max: 10, step: 2, default: 0 },
  ratio: { type: 'number', min: 0.5, max: 2, default: 1 },
};
const SETTING_INPUTS = [
  undefined,
  {},
  { flag: true, mode: 'b', count: 4, ratio: 1.5 },
  { flag: 'yes', mode: 'c', count: 3, ratio: 5 },
  { count: 4.5, ratio: 0.5, mode: 'a' },
];
const SETTING_DEF_CASES = [DEFS, {}, { unknown: { type: 'number' } }];

const base = () => ({
  config: { economy: { rewardOffer: { count: 3 } }, modes: {} },
  chess: { chess_ab_one: { id: 'chess_ab_one', n: 1 } },
  enemies: {}, items: {}, bands: {}, garrisons: {}, effects: {}, waves: {}, stages: {}, tokens: {},
  other: { a: 1, list: [1, 2, 3], nested: { x: 1, s: 'y' } },
});

const PATCH_CASES = [
  ['set', [{ op: 'set', file: 'other', path: ['a'], value: 2 }], {}],
  ['set-wrong-type', [{ op: 'set', file: 'other', path: ['a'], value: 'x' }], {}],
  ['set-null', [{ op: 'set', file: 'other', path: ['a'], value: null }], {}],
  ['set-missing', [{ op: 'set', file: 'other', path: ['zz'], value: 2 }], {}],
  ['merge', [{ op: 'merge', file: 'other', path: ['nested'], value: { x: 2 } }], {}],
  ['merge-wrong', [{ op: 'merge', file: 'other', path: ['nested'], value: { x: 'no' } }], {}],
  ['merge-nonobj', [{ op: 'merge', file: 'other', path: ['nested'], value: 5 }], {}],
  ['append', [{ op: 'append', file: 'other', path: ['list'], value: [4, 5] }], {}],
  ['append-bad', [{ op: 'append', file: 'other', path: ['list'], value: ['x'] }], {}],
  ['remove', [{ op: 'remove', file: 'other', path: ['list'], match: 2 }], {}],
  ['remove-miss', [{ op: 'remove', file: 'other', path: ['list'], match: 9 }], {}],
  ['remove-no-match', [{ op: 'remove', file: 'other', path: ['list'] }], {}],
  ['add', [{ op: 'add', file: 'enemies', id: 'enemy_ab_z', value: { id: 'enemy_ab_z' } }], { pluginId: 'ab' }],
  ['add-dup', [{ op: 'add', file: 'chess', id: 'chess_ab_one', value: { id: 'chess_ab_one' } }], { pluginId: 'ab' }],
  ['add-badns', [{ op: 'add', file: 'enemies', id: 'enemy_cd_z', value: {} }], { pluginId: 'ab' }],
  ['add-path', [{ op: 'add', file: 'enemies', id: 'enemy_ab_z', path: ['deep'], value: {} }], { pluginId: 'ab' }],
  ['add-config-mode', [{ op: 'add', file: 'config', id: 'mode_x_ab_one', path: ['modes'], value: { id: 'mode_x_ab_one' } }], { pluginId: 'ab' }],
  ['add-nonobj', [{ op: 'add', file: 'items', id: 'item_ab_z', value: 5 }], { pluginId: 'ab' }],
  ['unknown-op', [{ op: 'copy', file: 'other', path: ['a'] }], {}],
  ['unknown-file', [{ op: 'set', file: 'nope', path: ['a'], value: 1 }], {}],
  ['bad-path', [{ op: 'set', file: 'other', path: ['__proto__'], value: 1 }], {}],
  ['bad-path-type', [{ op: 'set', file: 'other', path: 'a', value: 1 }], {}],
  ['array-index', [{ op: 'set', file: 'other', path: ['list', 1], value: 9 }], {}],
  ['array-index-bad', [{ op: 'set', file: 'other', path: ['list', 9], value: 9 }], {}],
  ['setting', [{ op: 'set', file: 'other', path: ['a'], value: { $setting: 'count' } }], { settings: { count: 7 } }],
  ['setting-unknown', [{ op: 'set', file: 'other', path: ['a'], value: { $setting: 'nope' } }], { settings: { count: 7 } }],
  ['setting-extra-key', [{ op: 'set', file: 'other', path: ['a'], value: { $setting: 'count', x: 2 } }], { settings: { count: 7 } }],
  ['delete-record', [{ op: 'set', file: 'chess', path: [], value: {} }], {}],
  ['new-record', [{ op: 'set', file: 'chess', path: [], value: { bad: { id: 'bad' } } }], {}],
  ['ops-not-array', 'x', {}],
  ['op-not-object', [5], {}],
  ['multi', [
    { op: 'set', file: 'other', path: ['a'], value: 5 },
    { op: 'set', file: 'other', path: ['a'], value: 'x' },
    { op: 'append', file: 'other', path: ['list'], value: [7] },
  ], {}],
];

const settingsOut = SETTING_DEF_CASES.map((defs) => SETTING_INPUTS.map((input) => P.normalizeSettings(defs, input)));
const patchOut = PATCH_CASES.map(([name, ops, opts]) => P.applyPatches(base(), ops, opts));

const outs = {
  ops: P.PATCH_OPS,
  settings: settingsOut,
  patches: patchOut,
};

const checks = [{ name: 'patch', out: canon(outs), spec: {
  base: base(), defs: SETTING_DEF_CASES, inputs: SETTING_INPUTS, patches: PATCH_CASES,
} }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
