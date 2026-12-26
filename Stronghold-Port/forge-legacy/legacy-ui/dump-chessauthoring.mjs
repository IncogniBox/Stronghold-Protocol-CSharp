// tools/dump-chessauthoring.mjs
//
// shared/chessAuthoring.js 的对拍：词表 / 黑板键 / 分类 / id 对 / spec → base+golden / 记录 → spec / 校验 /
// 一行问题文本（0.4：trait.grantsBonds 随 shared/morph.js 退场）。
// 用法：node tools/dump-chessauthoring.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'chessauthoring.dump.json');
const C = await import('../reference/app/shared/chessAuthoring.js');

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
  if (v instanceof RegExp) return '{' + JSON.stringify('__re') + ':' + canon(v.source + '/' + v.flags) + '}';
  if (v instanceof Set) return '{' + JSON.stringify('__set') + ':[' + [...v].sort().map(canon).join(',') + ']}';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const jsonSafe = (v) => (v === undefined ? v : JSON.parse(JSON.stringify(v)));
const run = (fn) => {
  try { return { ok: true, value: fn() }; }
  catch (e) { return { ok: false, path: e.path ?? null, reason: e.reason ?? null, message: e.message ?? String(e) }; }
};

const constants = {
  PROFESSIONS: C.PROFESSIONS, PROFESSION_NAMES: C.PROFESSION_NAMES, POSITION_NAMES: C.POSITION_NAMES,
  DMG_TYPES: C.DMG_TYPES, ATTACK_KINDS: C.ATTACK_KINDS, PROJECTILES: C.PROJECTILES,
  MODULE_ATTR_KEYS: C.MODULE_ATTR_KEYS, SUBPROF_ATTACK_KIND: C.SUBPROF_ATTACK_KIND, NO_HIT_FLY: C.NO_HIT_FLY,
  GENERIC_BB_KEYS: C.GENERIC_BB_KEYS, BB_ATTACK_ONLY_KEYS: C.BB_ATTACK_ONLY_KEYS, BB_PLAIN_ONLY_KEYS: C.BB_PLAIN_ONLY_KEYS,
  SKILL_TYPES: C.SKILL_TYPES, DURATION_TYPES: C.DURATION_TYPES, SP_TYPES: C.SP_TYPES,
  TRIGGER_RULES: C.TRIGGER_RULES, KNOWN_CUSTOM_TRIGGER_RULES: C.KNOWN_CUSTOM_TRIGGER_RULES,
  TRIGGER_RULE_RE: C.TRIGGER_RULE_RE, DEFAULT_MELEE_RANGE: C.DEFAULT_MELEE_RANGE, DEFAULT_RANGED_RANGE: C.DEFAULT_RANGED_RANGE,
  TIER7: C.TIER7,
};

const BB_KEYS = ['atk', 'attack@range_radius', 'range_radius', 'skill@duration', 'duration', 'aoe_cd',
  'attack@aoe_cd', 'unknown', 'attack@attack@atk', 'skill@atk', 'attack@skill@atk', ''];
const bbKeys = BB_KEYS.map((k) => ({
  k, base: C.bbKeyBase(k), known: C.isKnownBbKey(k), problem: C.bbKeyProblem(k),
}));

const CLASSIFY = [
  {}, { profession: 'MEDIC' }, { profession: 'MEDIC', subProfessionId: 'incantationmedic' },
  { profession: 'CASTER' }, { profession: 'WARRIOR', traitDesc: '造成法术伤害' },
  { profession: 'SNIPER', position: 'RANGED' }, { profession: 'SNIPER', position: 'RANGED', subProfessionId: 'fortress' },
  { profession: 'SUPPORT', subProfessionId: 'bard' }, { profession: 'TANK', position: 'RANGED', subProfessionId: 'lord' },
  { profession: 'PIONEER', position: 'MELEE', subProfessionId: 'phalanx' },
  { profession: 'special', position: 'ranged', subProfessionId: 'agent' },
  { profession: null, position: null, traitDesc: '法术伤害' },
];
const classify = CLASSIFY.map((input) => ({ input, out: C.classify(input) }));

const ID_CASES = [null, '', '  Abyss Hunter ', 'chess_ws_abc_a', 'chess_ws_abc_b', 'chess_abc_a', '___', 'a-b.c!', 42, 'x_a_b'];
const ids = ID_CASES.map((v) => ({ v, out: C.chessIds(v) }));
const OVERRIDE_CASES = [null, 'x', {}, { chessId: '' }, { chessId: 'c_1' }, { chessId: 'c_1', baseId: 'b_1' },
  { chessId: 'c_1', baseId: 'b_1', goldenId: 'g_1' }, { chessId: 'c_1', goldenId: '' }];
const overrides = OVERRIDE_CASES.map((v) => ({ v, out: C.overrideChessIds(v) }));

const baseStats = () => ({ maxHp: 1500, atk: 500, def: 200, res: 10, bat: 1.2, cost: 18, blockCnt: 2 });
const MIN_SPEC = () => ({
  id: 'abyss_hunter', name: '深渊猎手', tier: 3, profession: 'WARRIOR', position: 'MELEE',
  stats: { normal: baseStats(), golden: { ...baseStats(), maxHp: 2000, atk: 650 } },
});
const FULL_SPEC = () => ({
  ...MIN_SPEC(), appellation: '代号', subProfessionId: 'lord', subProfessionName: '领主',
  traitDesc: '攻击造成法术伤害', traitDescRaw: '攻击造成<@ba.kw>法术伤害</>', traitBb: { x: 1 }, traitBbStr: { x: '一' },
  traitRangeGrid: [[0, 0], [0, 2]], assetsSpine: 'spine_1', assetsAvatar: 'avatar_1',
  price: 7, rarity: 5, directToHand: true, bonds: ['b1', 'b2'],
  skill: {
    name: '技能', desc: '说明', skillType: 'auto', durationType: 'ammo', duration: 10, spType: 'increase_when_attack',
    spCost: 20, initSp: 5, maxChargeTime: 3, triggerRule: 'GDGLOW_SKILL_2',
    bb: { atk: 0.2, 'attack@range_radius': 2, duration: 5, unknown_key: 1, range_radius: 1 },
    rangeGrid: [[0, 0], [1, 1]],
  },
  talents: [
    { name: 't0', desc: 'd0', bb: { a: 1 } },
    { name: 't1', desc: 'd1', index: 3, descRaw: 'r1', bbStr: { s: 1 }, rangeGrid: [[0, 1]], tokenKey: 'tok', hidden: false, potMin: 1, potBelow: { desc: 'old' } },
  ],
  talentsGolden: [{ name: 't0', desc: 'd0g', bb: { a: 2 } }],
  traitGolden: { desc: '精锐特性', bb: { y: 2 } },
  rangeGridGolden: [[0, 0], [0, 3]],
  modules: [
    { id: 'm1', name: '模组一', type: 'ABC-X', typeIcon: 'abc-X', isDefault: true, level: 3,
      attr: { atk: 50, res: 0, hp: 1 }, traitBb: { k: 1 }, moduleDesc: '攻击范围扩大', moduleDescRaw: '攻击范围<@ba.kw>扩大</>',
      talentChanges: [{ talentIndex: 0, name: 'n', desc: 'd', bb: { z: 1 }, skillIndex: 1, potMin: 2, potBelow: { a: 1 }, hidden: false }] },
    { id: 'm2', name: '', type: '', isDefault: false, level: 9, attr: {}, talentChanges: [] },
  ],
});
const DERIVE_CASES = [
  { name: 'min', spec: MIN_SPEC() },
  { name: 'full', spec: FULL_SPEC() },
  { name: 'full-override', spec: FULL_SPEC(), overrideIds: { slug: 'official', base: 'chess_off_a', golden: null } },
  { name: 'override-no-golden', spec: MIN_SPEC(), overrideIds: { slug: 's', base: 'b' } },
  { name: 'override-bad', spec: MIN_SPEC(), overrideIds: { slug: 's' } },
  { name: 'tier7', spec: { ...MIN_SPEC(), tier: 7 } },
  { name: 'not-object', spec: 'x' },
  { name: 'no-id', spec: { ...MIN_SPEC(), id: '' } },
  { name: 'no-name', spec: { ...MIN_SPEC(), name: ' ' } },
  { name: 'bad-tier', spec: { ...MIN_SPEC(), tier: 8 } },
  { name: 'bad-prof', spec: { ...MIN_SPEC(), profession: 'X' } },
  { name: 'bad-position', spec: { ...MIN_SPEC(), position: 'X' } },
  { name: 'no-stats', spec: (() => { const s = MIN_SPEC(); delete s.stats; return s; })() },
  { name: 'missing-golden', spec: (() => { const s = MIN_SPEC(); s.stats = { normal: baseStats() }; return s; })() },
  { name: 'bad-numbers', spec: { ...MIN_SPEC(), stats: { normal: { maxHp: 0, atk: -1, def: 'x', res: 101, bat: 0, cost: -1, blockCnt: 10 }, golden: baseStats() } } },
  { name: 'bad-skill', spec: { ...MIN_SPEC(), skill: { skillType: 'x', spType: 'x', triggerRule: 'bad rule', bb: { unknown: 1, range_radius: 1, 'attack@duration': 1 } } } },
  { name: 'skill-null', spec: { ...MIN_SPEC(), skill: null } },
  { name: 'class-override', spec: { ...MIN_SPEC(), dmgType: 'arts', attackKind: 'none', projectile: 'orb', canHitFly: true } },
  { name: 'class-bad', spec: { ...MIN_SPEC(), dmgType: 'X' } },
  { name: 'class-empty', spec: { ...MIN_SPEC(), dmgType: '', attackKind: null } },
  { name: 'rangeGrid', spec: { ...MIN_SPEC(), rangeGrid: [[0, 0], [0, 5]] } },
  { name: 'rangeGrid-bad', spec: { ...MIN_SPEC(), rangeGrid: [[0]] } },
  { name: 'modules-empty', spec: { ...MIN_SPEC(), modules: [] } },
  { name: 'modules-nondefault', spec: { ...MIN_SPEC(), modules: [{ id: 'm', name: 'n', attr: {} }] } },
  { name: 'talents-golden-diff', spec: { ...MIN_SPEC(), talents: [{ name: 'a', desc: 'b' }], talentsGolden: [{ name: 'a', desc: 'c' }] } },
  { name: 'no-spine', spec: MIN_SPEC() },
];
const derive = DERIVE_CASES.map((c) => {
  const spec = jsonSafe(c.spec);
  const ov = c.overrideIds ? jsonSafe(c.overrideIds) : null;
  return { name: c.name, spec, overrideIds: ov, out: run(() => C.deriveChessRecord(spec, ov ?? undefined)) };
});

const derivedFull = C.deriveChessRecord(FULL_SPEC(), undefined);
const derivedMin = C.deriveChessRecord(MIN_SPEC(), undefined);
const SPECFROM_CASES = [
  { name: 'min', b: derivedMin.base, g: derivedMin.golden },
  { name: 'full', b: derivedFull.base, g: derivedFull.golden },
  { name: 'base-only', b: derivedFull.base, g: null },
  { name: 'not-object', b: 'x', g: null },
  { name: 'empty', b: {}, g: null },
];
const specFrom = SPECFROM_CASES.map((c) => {
  const b = jsonSafe(c.b), g = c.g == null ? null : jsonSafe(c.g);
  return { name: c.name, b, g, out: run(() => C.specFromChessRecord(b, g ?? undefined)) };
});

const baseRec = () => jsonSafe(derivedMin.base);
const goldRec = () => jsonSafe(derivedMin.golden);
const VALIDATE_CASES = [];
const addV = (name, mut, opts = {}) => {
  const rec = baseRec();
  mut(rec);
  VALIDATE_CASES.push({ name, rec, opts });
};
addV('ok', () => {});
addV('not-object', () => {}, {});
VALIDATE_CASES[VALIDATE_CASES.length - 1].rec = 'x';
addV('bad-id', (r) => { r.chessId = 'bad id!'; });
addV('id-mismatch', (r) => { r.chessId = 'other'; }, { id: 'key' });
addV('official', (r) => { r.chessId = 'off'; }, { officialIds: ['off'] });
addV('golden-implied', (r) => { r.chessId = 'x_b'; });
addV('golden-flag', (r) => { r.isGolden = true; });
addV('tier7', (r) => { r.tier = 7; });
addV('rarity', (r) => { r.rarity = 9; });
addV('prof', (r) => { r.profession = 'X'; r.position = 'X'; });
addV('range', (r) => { r.rangeGrid = []; });
addV('visible', (r) => { r.visible = false; });
addV('class', (r) => { r.dmgType = 'X'; r.attackKind = 'X'; r.projectile = 'X'; r.canHitFly = 'x'; });
addV('class-override', (r) => { r.dmgType = 'arts'; });
addV('modules-not-array', (r) => { r.modules = 'x'; });
addV('modules-normal', (r) => { r.modules = [{ uniEquipId: 'm', name: 'n', attr: {} }]; });
addV('modules-errors', (r) => { r.isGolden = true; r.modules = [null, { uniEquipId: '', name: '', isDefault: true, level: 5, attr: { a: 'x' }, traitOverride: 'x', talentChanges: [null, {}] }, { uniEquipId: 'm', isDefault: true, attr: {}, traitOverride: { bb: { unknown: 1 } }, talentChanges: [{ talentIndex: 1 }] }, { uniEquipId: 'm', isDefault: true }]; });
addV('stats', (r) => { r.stats = { maxHp: 0, atk: -1, def: 'x', res: 101, bat: 0, cost: -1 }; });
addV('stats-missing', (r) => { delete r.stats; });
addV('skill-null-with-skills', (r) => { r.skill = null; r.skills = [{}]; });
addV('skill-not-object', (r) => { r.skill = 'x'; });
addV('skill-enums', (r) => { r.skill = { skillType: 'X', spType: 'X', durationType: 'X', spCost: -1, initSp: -1, duration: -2 }; });
addV('skill-trigger', (r) => { r.skill = { ...baseRec().skill, trigger: { rule: 'CUSTOM' } }; });
addV('skill-trigger-null', (r) => { r.skill = { ...baseRec().skill, trigger: null, triggerRule: null }; });
addV('skill-manual', (r) => { r.skill = { ...baseRec().skill, skillType: 'MANUAL', spCost: 0 }; });
addV('skill-init', (r) => { r.skill = { ...baseRec().skill, spCost: 10, initSp: 20 }; });
addV('skill-ammo', (r) => { r.skill = { ...baseRec().skill, durationType: 'AMMO', bb: { atk: 1 } }; });
addV('skill-ammo-empty', (r) => { r.skill = { ...baseRec().skill, durationType: 'AMMO', bb: {} }; });
addV('skill-empty-bb', (r) => { r.skill = { ...baseRec().skill, duration: 3, bb: null }; });
addV('skill-bb-problems', (r) => { r.skill = { ...baseRec().skill, bb: { unknown: 1, range_radius: 1, 'attack@duration': 1 } }; });
addV('talents-bonds', (r) => { r.talents = {}; r.bonds = {}; });
addV('immunities-assets', (r) => { delete r.immunities; delete r.assets; });
addV('baseId', (r) => { r.goldenId = 'g'; r.baseId = 'other'; });
addV('golden-baseId', (r) => { r.isGolden = true; r.chessId = 'x_b'; r.baseId = 'nope'; });
const validate = VALIDATE_CASES.map((c) => {
  const rec = jsonSafe(c.rec);
  const opts = c.opts ?? {};
  return { name: c.name, rec, opts, out: run(() => C.validateChessRecord(rec, opts)) };
});

const errorsCases = [
  [{ severity: 'error' }, { severity: 'warning' }], [], null, 'x',
].map((issues) => ({ issues, out: run(() => C.authoringErrors(issues)) }));

const FORMAT_CASES = [
  [], [{ severity: 'error', field: 'f', code: 'C', message: 'm' }],
  [{ severity: 'warning', field: '', code: 'D', message: 'n', hint: 'h' }],
  null, 'x', [{}],
].map((issues) => ({ issues, out: run(() => C.formatIssues(issues)) }));

const spec = {
  constants, bbKeys, classify, ids, overrides, derive, specFrom, validate, errorsCases, errorsFormat: FORMAT_CASES,
};
const outs = {
  constants: canon(constants), bbKeys: canon(bbKeys), classify: canon(classify), ids: canon(ids),
  overrides: canon(overrides), derive: canon(derive), specFrom: canon(specFrom), validate: canon(validate),
  errorsCases: canon(errorsCases), errorsFormat: canon(FORMAT_CASES.map((c) => c.out)),
};
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: [{ name: 'chessauthoring', spec, outs }] }, null, 1));
console.log('wrote', OUT, 'derive', derive.length, 'validate', validate.length, 'outlen', canon(spec).length);
