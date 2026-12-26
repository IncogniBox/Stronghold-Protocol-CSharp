// tools/dump-rules.mjs
//
// shared/plugins/rules.js 的纯逻辑对拍（规则开关表 / 声明读取 / Forge 导入 / 合成 / 变形配对策略）。
// 用法：node tools/dump-rules.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/rules.dump.json');
const R = await import('../reference/app/shared/plugins/rules.js');
const E = await import('../reference/app/shared/plugins/errors.js');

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

const RULE_CASES = [null, {}, { shopBias: 'bondBias' }, { shopBias: 'bogus' }, { shopBias: 5 },
  { prepLoadout: 'prep', unequip: 'allow' }, { morphPairing: 'plus', shopBias: 'bondBias' },
  { prepLoadout: 'locked' }];
const NAMES = ['shopBias', 'prepLoadout', 'morphPairing', 'unequip', 'nope'];
const DECLARED = [
  [null, true, 'content'], [{}, true, 'content'], [{ shopBias: 'bondBias' }, true, 'content'],
  [{ shopBias: 'official', unequip: 'allow' }, true, 'script'], [{ shopBias: 'bondBias' }, true, 'cosmetic'],
  [{ nope: 'x' }, true, 'content'], [{ shopBias: 'bogus' }, true, 'content'], [{ shopBias: 'bondBias' }, true, 'trusted'],
  [{ ['x'.repeat(45)]: 'y' }, true, 'content'], [{ shopBias: 'bondBias' }, false, 'content'],
];
const FORGE = [
  null, {}, 'x', [null, 5], [{ switch: 'shopBias' }], [{ switch: 'shopBias', option: 'bondBias' }],
  [{ switch: 'shopBias', option: 'bogus' }], [{ switch: 'nope' }], [{ switch: 5 }],
  [{ switch: 'shopBias', option: 'bondBias' }, { switch: 'shopBias', option: 'official' }],
  [{ switch: 'shopBias', option: 'bondBias' }, { switch: 'shopBias', option: 'bondBias' }],
  [{ switch: 'unequip' }, { switch: 'morphPairing', option: 'plus' }], [{ switch: 'x'.repeat(45) }],
];
const ENTRIES = [
  null, [], [{ id: 'a', rules: { shopBias: 'bondBias' } }],
  [{ id: 'a', rules: { shopBias: 'bondBias' } }, { id: 'b', rules: { shopBias: 'bondBias' } }],
  [{ id: 'a', rules: { shopBias: 'bondBias' } }, { id: 'b', rules: { shopBias: 'official' } }],
  [{ id: 'a', rules: null }, { id: 'b' }, { id: 'c', rules: { unequip: 'bogus', prepLoadout: 'prep' } }],
];
const ITEMS = {
  m: { canGiveBond: true },
  a: { giveBondId: 'bondA' },
  b: { giveBondId: 'bondB' },
  c: { giveBondId: '' },
  d: {},
};
const getItem = (id) => ITEMS[id] || null;
const ITEM_LISTS = [
  null, [], ['a', 'b'], ['m', 'a'], ['a'], ['m', 'a', 'b', 'c'], ['a', 'a'], [{ id: 'a' }, 'b'], [5, null],
  ['m', 'm', 'a'], ['d', 'a'],
];
const POLICY_ITEMS = [[], ['a'], ['a', 'b'], ['m'], ['m', 'a'], ['m', 'a', 'b'], [{ uid: 'u1', canGiveBond: true }, 'a']];
const isMorphPlus = (it) => !!(it && it.canGiveBond || it === 'm');

const declaredOut = DECLARED.map(([raw, present, cls]) => {
  const l = E.issueList();
  const r = present ? R.readDeclaredRules(raw, l, cls) : R.readDeclaredRules(undefined, l, cls);
  return { r, problems: l.problems, issues: l.issues };
});

const official = R.OFFICIAL_SLOT_POLICY;
const plus = R.morphSlotPolicy('plus', isMorphPlus);
const officialOut = {
  slotsUsed: POLICY_ITEMS.map((i) => official.slotsUsed(i)),
  slotCap: [1, 2, 3].map((c) => official.slotCap(c)),
  occupies: ['a', 'm', null].map((x) => official.occupies(x)),
  accepts: POLICY_ITEMS.map((i) => official.accepts(i, 'm')),
  replacedIndex: [null, ['a'], ['a', 'b'], ['a', { uid: 'u2' }], ['a', 'b']].map((items, k) =>
    official.replacedIndex(items, k === 2 ? 'nope' : k === 3 ? 'u2' : null)),
};
const plusOut = {
  slotsUsed: POLICY_ITEMS.map((i) => plus.slotsUsed(i)),
  slotCap: [1, 2].map((c) => plus.slotCap(c)),
  occupies: ['a', 'm', null, { canGiveBond: true }].map((x) => plus.occupies(x)),
  accepts: POLICY_ITEMS.map((i) => plus.accepts(i, 'm')),
  acceptsReal: POLICY_ITEMS.map((i) => plus.accepts(i, { uid: 'z' })),
  replacedIndex: [null, ['a'], ['m', 'a'], ['a', 'b'], ['m', 'a', 'b'], [{ uid: 'u1' }, { uid: 'u2' }]]
    .map((items, k) => plus.replacedIndex(items, k === 4 ? 'u9' : k === 5 ? 'u2' : null)),
};

const outs = {
  switches: Object.fromEntries(Object.entries(R.RULE_SWITCHES).map(([k, v]) => [k, { options: v.options, phrase: v.phrase }])),
  names: R.RULE_NAMES, gameplay: R.GAMEPLAY_RULE_CLASSES,
  option: RULE_CASES.map((r) => NAMES.map((n) => R.ruleOption(r, n))),
  phrases: RULE_CASES.map((r) => R.rulePhrases(r)),
  declared: declaredOut,
  forge: FORGE.map((x) => R.readForgeBehaviour(x)),
  compose: ENTRIES.map((e) => R.composeRules(e)),
  bonds: ITEM_LISTS.map((l) => [
    R.grantedBondsByMorph(l, getItem),
    R.grantedBondsByMorph(l, getItem, { mode: 'plus' }),
    R.grantedBondsByMorph(l, getItem, { bondOk: (id) => id !== 'bondB' }),
  ]),
  official: officialOut, plus: plusOut,
  morphOpt: [null, {}, { morphPairing: 'plus' }, { morphPairing: 'official' }].map((r) => R.morphBattleOpt(r)),
};

const checks = [{
  name: 'rules', out: canon(outs),
  spec: { ruleCases: RULE_CASES, names: NAMES, declared: DECLARED, forge: FORGE, entries: ENTRIES,
    itemLists: ITEM_LISTS, policyItems: POLICY_ITEMS },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
