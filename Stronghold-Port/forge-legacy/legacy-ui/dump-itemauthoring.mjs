// tools/dump-itemauthoring.mjs
//
// shared/itemAuthoring.js 的对拍：词表 / id 推导 / 黑板扁平化 / mergeable / 派生 base+golden / 校验 / 一行读数。
// 用法：node tools/dump-itemauthoring.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'itemauthoring.dump.json');
const I = await import('../reference/app/shared/itemAuthoring.js');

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
  if (v instanceof Set) return '{' + JSON.stringify('__set') + ':[' + [...v].sort().map(canon).join(',') + ']}';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const jsonSafe = (v) => (v === undefined ? v : JSON.parse(JSON.stringify(v)));

const constants = {
  ITEM_TYPES: I.ITEM_TYPES,
  ITEM_CATEGORIES: I.ITEM_CATEGORIES,
  COUNT_TYPES: I.COUNT_TYPES,
  ITEM_DURATIONS: I.ITEM_DURATIONS,
  UPGRADE_NUMS: I.UPGRADE_NUMS,
};

const ids = [null, '', '  Frost Charm ', 'chess_item_ws_abc_a', 'chess_item_ws_abc_b', 'chess_item_abc_a',
  'CHESS_ITEM_ABC_B', '___', 'a-b.c!', '123', 42, 'x_a_b']
  .map((v) => ({ v, out: I.itemIds(v) }));

const PARAM_CASES = [
  null, [], 'x',
  [{ bb: { a: 1, b: 2 } }],
  [{ bb: { a: 1 }, bbStr: { a: 'x', c: 3 } }],
  [{ bb: { a: 1 } }, { bb: { a: 2, d: 4 } }],
  [null, 'x', { bb: null }, { bbStr: { e: 5 } }],
  [{ bb: { z: 1 }, bbStr: { y: 2 } }],
];
const params = PARAM_CASES.map((buffs) => ({ buffs, out: I.effectParams(buffs) }));

const merge = [
  [false, 2, 'g'], [true, 2, 'g'], [false, 0, 'g'], [false, 2, ''], [false, 2, null],
  [false, 100, 'g'], [false, 1, 'g'], ['x', 2, 'g'], [false, '2', 'g'],
].map(([g, n, id]) => ({ g, n, id, out: I.isMergeable(g, n, id) }));

const MIN_SPEC = { id: 'frost_charm', name: '霜符', desc: 'd', tier: 3, price: 100 };
const DERIVE_CASES = [
  { name: 'min', spec: MIN_SPEC },
  { name: 'full', spec: {
    ...MIN_SPEC, itemType: 'MAGIC', category: 'STAT', kind: 'k', family: 'f', upgradeNum: 0, golden: false,
    trapId: 'trap_1', identifier: 7, duration: 0, giveBondId: 'b', givePowerId: 'p', canGiveBond: true,
    requiresBondId: 'r', shopExcludedBy: 'x', hideInShop: true, effectId: 'e', effectName: 'en', descRaw: 'raw',
    buffs: [{ key: 'b1', countType: 'COUNTING', bb: { atk: 0.1 }, bbStr: { atk: '10%' } }, { key: 'b2', bb: { def: 2 } }],
    rangeGrid: [[0, 0], [1, 2]], note: 'n', implFormula: 'i', flavor: 'fl', shopSortId: 5,
  } },
  { name: 'golden-default', spec: { ...MIN_SPEC, upgradeNum: 2 } },
  { name: 'golden-100', spec: { ...MIN_SPEC, upgradeNum: 100 } },
  { name: 'golden-false', spec: { ...MIN_SPEC, upgradeNum: 0 } },
  { name: 'not-object', spec: 'x' },
  { name: 'bad-id', spec: { ...MIN_SPEC, id: '' } },
  { name: 'no-name', spec: { ...MIN_SPEC, name: ' ' } },
  { name: 'bad-enums', spec: { ...MIN_SPEC, itemType: 'X', category: 'X', duration: 5, upgradeNum: -1 } },
  { name: 'bad-tier-price', spec: { ...MIN_SPEC, tier: 0, price: -1 } },
  { name: 'bad-range', spec: { ...MIN_SPEC, rangeGrid: [[0]] } },
  { name: 'bad-buffs', spec: { ...MIN_SPEC, buffs: 'x' } },
  { name: 'buff-errors', spec: { ...MIN_SPEC, buffs: [null, {}, { key: 'k', countType: 'X', bb: 5 }] } },
  { name: 'empty-buffs', spec: { ...MIN_SPEC, buffs: [] } },
  { name: 'no-trap', spec: MIN_SPEC },
  { name: 'null-category', spec: { ...MIN_SPEC, category: null } },
];

const derive = DERIVE_CASES.map((c) => {
  const spec = jsonSafe(c.spec);
  return { name: c.name, spec, out: I.deriveItem(spec) };
});

const baseRec = () => ({
  id: 'chess_item_ws_x_a', baseId: 'chess_item_ws_x_a', goldenId: 'chess_item_ws_x_b', isGolden: false,
  name: 'x', itemType: 'EQUIP', tier: 3, price: 10, duration: -1, rangeGrid: [[0, 0]],
  buffs: [{ key: 'b', countType: 'NONE', bb: { a: 1 }, bbStr: {} }],
  params: { a: 1 }, mergeable: true, upgradeNum: 2, upgradeChessId: 'chess_item_ws_x_b',
  shopExcludedBy: null, shopExcluded: false, trapId: 't',
});
const VALIDATE_CASES = [
  { name: 'ok' },
  { name: 'not-object', rec: 'x' },
  { name: 'bad-id', rec: { ...baseRec(), id: 'bad id!' } },
  { name: 'id-mismatch', rec: { ...baseRec(), id: 'other' }, opts: { id: 'key' } },
  { name: 'official', rec: { ...baseRec(), id: 'off' }, opts: { officialIds: ['off'] } },
  { name: 'no-name', rec: { ...baseRec(), name: ' ' } },
  { name: 'enums', rec: { ...baseRec(), itemType: 'X', category: 'X', duration: 5 } },
  { name: 'tier-price', rec: { ...baseRec(), tier: 7, price: -1 } },
  { name: 'range', rec: { ...baseRec(), rangeGrid: [] } },
  { name: 'buffs', rec: { ...baseRec(), buffs: 'x' } },
  { name: 'params-missing', rec: (() => { const r = { ...baseRec() }; delete r.params; return r; })() },
  { name: 'params-stale', rec: { ...baseRec(), params: { a: 2 } } },
  { name: 'params-order', rec: { ...baseRec(), buffs: [{ key: 'b', bb: { a: 1, b: 2 } }], params: { b: 2, a: 1 } } },
  { name: 'merge-stale', rec: { ...baseRec(), mergeable: false } },
  { name: 'merge-bad', rec: { ...baseRec(), isGolden: true, goldenId: null, mergeable: true } },
  { name: 'shop-stale', rec: { ...baseRec(), shopExcludedBy: 'x', shopExcluded: false } },
  { name: 'shop-ok', rec: { ...baseRec(), shopExcludedBy: 'x', shopExcluded: true } },
  { name: 'golden-self', rec: { ...baseRec(), isGolden: true, goldenId: 'other', mergeable: false, upgradeChessId: null } },
  { name: 'upgrade-mismatch', rec: { ...baseRec(), upgradeChessId: 'other' } },
  { name: 'pair-missing', rec: { ...baseRec(), goldenId: null, mergeable: true, upgradeChessId: null } },
  { name: 'no-trap', rec: (() => { const r = { ...baseRec() }; delete r.trapId; return r; })() },
];
const validate = VALIDATE_CASES.map((c) => {
  const rec = c.rec === undefined ? baseRec() : jsonSafe(c.rec);
  const opts = c.opts ?? {};
  return { name: c.name, rec, opts, out: I.validateItem(rec, opts) };
});

const errorsCases = [
  [{ severity: 'error' }, { severity: 'warning' }], [], null, 'x',
].map((issues) => ({ issues, out: I.itemErrors(issues) }));

const summary = [
  null, {}, { name: 'n', tier: 1, price: 2, mergeable: true, params: {} },
  { name: 'n', tier: 2, price: 3, mergeable: false, params: { a: 1, b: 'x', c: null, d: true, e: 5 } },
  { params: { a: 1, b: 2, c: 3, d: 4, e: 5 } },
].map((rec) => ({ rec, out: I.itemSummaryLine(rec) }));

const spec = { constants, ids, params, merge, derive, validate, errorsCases, summary };
const outs = {
  constants: canon(constants), ids: canon(ids), params: canon(params), merge: canon(merge), derive: canon(derive),
  validate: canon(validate), errorsCases: canon(errorsCases), summary: canon(summary),
};
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: [{ name: 'itemauthoring', spec, outs }] }, null, 1));
console.log('wrote', OUT, 'derive', derive.length, 'validate', validate.length, 'outlen', canon(spec).length);
