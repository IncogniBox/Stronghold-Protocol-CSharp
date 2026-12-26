// tools/dump-bondauthoring.mjs
//
// shared/bondAuthoring.js 的对拍：词表 / id 判定 / spec → 记录 / 记录 → spec / 校验 / 摘要与裁决文本。
// 用法：node tools/dump-bondauthoring.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'bondauthoring.dump.json');
const B = await import('../reference/app/shared/bondAuthoring.js');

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
  BOND_COUNT_MODES: B.BOND_COUNT_MODES,
  BOND_THRESHOLD_TEMPLATES: B.BOND_THRESHOLD_TEMPLATES,
  BOND_ACTIVE_TYPES: B.BOND_ACTIVE_TYPES,
  BOND_TYPES: B.BOND_TYPES,
  GENERIC_BB_KEYS: B.GENERIC_BB_KEYS,
  OFFICIAL_ONLY_BB_KEYS: B.OFFICIAL_ONLY_BB_KEYS,
};
const looksLike = [null, '', 'yanShip', 'Yan Ship', 'a', '1abc', 'a'.repeat(64), 'a'.repeat(65), 'a-b.c:d', '中文']
  .map((id) => ({ id, out: B.looksLikeBondId(id) }));

const MIN_SPEC = { id: 'myShip', name: '我的盟约', thresholds: [2, 4], desc: 'd' };
const DERIVE_CASES = [
  { name: 'min', spec: MIN_SPEC },
  { name: 'full', spec: {
    ...MIN_SPEC, countMode: 'BOARD_AND_DECK', thresholdTemplate: 'count_threshold_downward', activeType: 'ALL',
    bondType: 'SEASON', weight: 3.7, maxCount: 5, countsHand: true, countsGoldenOnly: true, isActiveInDeck: true,
    noStack: true, maxInactiveBondCount: 2, layerMilestones: [1, 2], iconId: ' icon ', effectId: ' eff ',
    effectName: '效果名', effectDesc: '效果说明', effectDescParams: [1], bb: { base_atk: 0.1, x: 2 },
    bbStr: { base_atk: '10%' }, genericBuffs: true, baseParams: ['a'], perStackParams: ['b'],
    identifier: 3.6, bondOrder: 4.4,
  }, ctx: { memberIds: ['b', 'a', 'b', ''], iconIds: ['other'], effectIds: ['other'] } },
  { name: 'icon-known', spec: MIN_SPEC, ctx: { iconIds: ['myShip'], effectIds: ['eff'] } },
  { name: 'icon-empty-set', spec: MIN_SPEC, ctx: { iconIds: [], effectIds: [] } },
  { name: 'not-object', spec: 'x' },
  { name: 'bad-id', spec: { ...MIN_SPEC, id: '1bad' } },
  { name: 'no-name', spec: { ...MIN_SPEC, name: ' ' } },
  { name: 'bad-enums', spec: { ...MIN_SPEC, countMode: 'X', thresholdTemplate: 'X', activeType: 'X', bondType: 'X' } },
  { name: 'bad-thresholds', spec: { ...MIN_SPEC, thresholds: [0, 2, 2, 'x', 3.5] } },
  { name: 'no-thresholds', spec: { ...MIN_SPEC, thresholds: [] } },
  { name: 'bad-weight', spec: { ...MIN_SPEC, weight: -1 } },
  { name: 'bad-bb', spec: { ...MIN_SPEC, bb: { a: 'x', b: NaN, c: 1 } } },
  { name: 'generic-no-keys', spec: { ...MIN_SPEC, genericBuffs: true, bb: { other: 1 } } },
  { name: 'bb-keys', spec: { ...MIN_SPEC, bb: { base_atk: 1, power_bond_char_cnt: 2, mystery: 3 } } },
  { name: 'no-desc', spec: (() => { const s = { ...MIN_SPEC }; delete s.desc; return s; })() },
  { name: 'ident-only', spec: { ...MIN_SPEC, identifier: 7.5 } },
  { name: 'order-only', spec: { ...MIN_SPEC, bondOrder: 8.5 } },
  { name: 'bad-counters', spec: { ...MIN_SPEC, requirements: [] } },
];
const derive = DERIVE_CASES.map((c) => {
  const spec = jsonSafe(c.spec);
  const ctx = c.ctx ? jsonSafe(c.ctx) : {};
  return { name: c.name, spec, ctx, out: B.deriveBondRecord(spec, ctx) };
});

const REC_CASES = [
  null, 'x', {},
  { name: 'n', isCore: true, bondType: 'SEASON', bondOrder: 3, identifier: 4, weight: 2, iconId: 'i', thresholds: [1, 2], maxCount: 3, thresholdTemplate: 't', countMode: 'c', countsHand: true, countsGoldenOnly: true, activeType: 'a', isActiveInDeck: true, noStack: true, maxInactiveBondCount: 1, layerMilestones: [1], desc: 'd', effectId: 'e', effectName: 'en', effectDesc: 'ed', effectDescParams: [1], bb: { a: 1 }, bbStr: { a: '1' }, baseParams: [1], perStackParams: [2], genericBuffs: true },
  { activeCount: 3, thresholds: [] },
  { activeCount: 4, thresholds: 'x' },
  { identifier: 9.5 },
];
const specFrom = REC_CASES.map((rec0) => {
  const rec = jsonSafe(rec0);
  return { rec, out: B.specFromBondRecord(rec) };
});

const baseBond = () => ({
  bondId: 'myShip', name: 'n', identifier: 50, isCore: false, bondType: 'REGULAR', bondOrder: 50, weight: 10,
  iconId: 'icon_myShip', activeCount: 2, thresholds: [2, 4], maxCount: null,
  thresholdTemplate: 'count_threshold_upward', countMode: 'BOARD', countsHand: false, countsGoldenOnly: false,
  activeType: 'BATTLE', isActiveInDeck: false, noStack: false, maxInactiveBondCount: -1, layerMilestones: [],
  desc: 'd', effectId: 'e', effectName: 'n', effectDesc: 'd', effectDescParams: [], bb: { base_atk: 0.1 },
  bbStr: {}, baseParams: [], perStackParams: [], members: ['a'], visibleMembers: ['a'], buffs: [],
});
const VALIDATE_CASES = [
  { name: 'ok' },
  { name: 'not-object', rec: 'x' },
  { name: 'bad-id', rec: { ...baseBond(), bondId: '1bad' } },
  { name: 'id-mismatch', rec: { ...baseBond(), bondId: 'other' }, opts: { id: 'key' } },
  { name: 'official', rec: { ...baseBond(), bondId: 'off' }, opts: { officialIds: ['off'] } },
  { name: 'official-engine', rec: { ...baseBond(), bondId: 'off', genericBuffs: false }, opts: { officialIds: ['off'], engineIds: ['off'] } },
  { name: 'new-no-generic', rec: { ...baseBond(), bondId: 'new' } },
  { name: 'new-generic', rec: { ...baseBond(), bondId: 'new', genericBuffs: true } },
  { name: 'no-name', rec: { ...baseBond(), name: ' ' } },
  { name: 'enums', rec: { ...baseBond(), countMode: 'X', thresholdTemplate: 'X', activeType: 'X' } },
  { name: 'thresholds-bad', rec: { ...baseBond(), thresholds: [0, 2, 2, 3.5], activeCount: 9 } },
  { name: 'thresholds-empty', rec: { ...baseBond(), thresholds: [], activeCount: 2 } },
  { name: 'weight', rec: { ...baseBond(), weight: 0 } },
  { name: 'weight-bad', rec: { ...baseBond(), weight: -1 } },
  { name: 'members-missing', rec: (() => { const r = { ...baseBond() }; delete r.members; return r; })() },
  { name: 'effect-missing', rec: { ...baseBond(), effectId: null } },
  { name: 'bb-empty', rec: { ...baseBond(), bb: {} } },
  { name: 'generic-no-keys', rec: { ...baseBond(), genericBuffs: true, bb: { x: 1 } } },
];
const validate = VALIDATE_CASES.map((c) => {
  const rec = c.rec === undefined ? baseBond() : jsonSafe(c.rec);
  const opts = c.opts ?? {};
  return { name: c.name, rec, opts, out: B.validateBondRecord(rec, opts) };
});

const errorsCases = [
  [{ severity: 'error' }, { severity: 'warning' }], [], null, 'x',
].map((issues) => ({ issues, out: B.bondErrors(issues) }));

const ISSUE_CASES = [
  [{ severity: 'error', field: 'f', code: 'C', message: 'm' }, { severity: 'warning', field: '', code: 'D', message: 'n', hint: 'h' }],
  [], null, 'x', [{}],
];
const format = ISSUE_CASES.map((issues) => ({ issues, out: B.formatBondIssues(issues) }));

const threshold = [null, [], [0, 2, 4, 'x'], [1], [3.5, 2]].map((input) => ({ input, out: B.thresholdLine(input) }));

const bonus = [
  null, {}, { base_atk: 0.1 }, { atk_per_stack: 0.01 }, { base_atk: 0.1, atk_per_stack: 0.01, base_def: 0.2, def_per_stack: 0.02, base_max_hp: 0.3, max_hp_per_stack: 0.03 },
  { base_atk: -0.05, atk_per_stack: -0.01 }, { base_atk: NaN, atk_per_stack: 1 }, { base_atk: 0.1234 },
].map((bb0) => {
  const bb = jsonSafe(bb0);
  return { bb, out: B.genericBonusLine(bb) };
});

const verdict = [
  [null, {}], [{}, {}], [{}, { isOfficialId: true }],
  [{ genericBuffs: true, bb: { base_atk: 1 } }, {}],
  [{ genericBuffs: false, bb: { base_atk: 1 } }, {}],
  [{ genericBuffs: true, bb: {} }, {}],
].map(([rec, opts]) => ({ rec, opts, out: B.battleEffectVerdict(rec, opts) }));

const spec = {
  constants, looksLike, derive, specFrom, validate, errorsCases, format, threshold, bonus, verdict,
};
const outs = {
  constants: canon(constants), looksLike: canon(looksLike), derive: canon(derive), specFrom: canon(specFrom),
  validate: canon(validate), errorsCases: canon(errorsCases), format: canon(format),
  threshold: canon(threshold), bonus: canon(bonus), verdict: canon(verdict),
};
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: [{ name: 'bondauthoring', spec, outs }] }, null, 1));
console.log('wrote', OUT, 'derive', derive.length, 'validate', validate.length, 'outlen', canon(spec).length);
