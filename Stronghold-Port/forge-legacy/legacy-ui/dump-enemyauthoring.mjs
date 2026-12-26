// tools/dump-enemyauthoring.mjs
//
// shared/enemyAuthoring.js 的对拍：词表 / 属性战力（float32）/ 战斗效能 / key 推导 / 派生整条记录 / 反推 spec /
// 校验 / 一行读数。
// 用法：node tools/dump-enemyauthoring.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'enemyauthoring.dump.json');
const E = await import('../reference/app/shared/enemyAuthoring.js');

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
  ENEMY_RANKS: E.ENEMY_RANKS,
  ENEMY_MOTIONS: E.ENEMY_MOTIONS,
  ENEMY_DMG_TYPES: E.ENEMY_DMG_TYPES,
  ENEMY_APPLY_WAYS: E.ENEMY_APPLY_WAYS,
  ENEMY_AC_TYPES: E.ENEMY_AC_TYPES,
  ENEMY_IMMUNITIES: E.ENEMY_IMMUNITIES,
  ENEMY_STAT_DEFAULTS: E.ENEMY_STAT_DEFAULTS,
  POWER_FACTORS: E.POWER_FACTORS,
};

const STAT_CASES = [
  null, {}, { maxHp: 1000, atk: 10, def: 5, res: 0 },
  { maxHp: 1e9, atk: 999, def: 500, res: 80 },
  { maxHp: 0.1, atk: 0.1, def: 0.1, res: 0.1 },
  { maxHp: '100', atk: null, def: NaN, res: Infinity },
  { maxHp: 12345.678, atk: 543.21, def: 12.34, res: 56.78 },
  { maxHp: 1, atk: 1, def: 1, res: 1 },
  { maxHp: 16777217, atk: 16777217, def: 3, res: 0 },
];
const attrPower = STAT_CASES.map((stats0) => {
  const stats = jsonSafe(stats0);
  return { stats, out: E.attrPowerOf(stats) };
});

const BE_CASES = [
  [null, undefined], [{ maxHp: 1000, atk: 10, def: 5, res: 0 }, undefined],
  [{ maxHp: 1000, atk: 10, def: 5, res: 0 }, 1], [{ maxHp: 1000, atk: 10, def: 5, res: 0 }, 7],
  [{ maxHp: 1000, atk: 10, def: 5, res: 0 }, 0], [{ maxHp: 1000, atk: 10, def: 5, res: 0 }, -2],
  [{ maxHp: 1000, atk: 10, def: 5, res: 0 }, NaN], [{ maxHp: 1000, atk: 10, def: 5, res: 0 }, '3'],
  [{ maxHp: 1000, atk: 10, def: 5, res: 0 }, null],
  [{ maxHp: 3, atk: 0, def: 0, res: 0 }, 2], [{ maxHp: 1, atk: 0, def: 0, res: 0 }, 2],
  [{ maxHp: 1.5, atk: 0, def: 0, res: 0 }, 1], [{ maxHp: 2.5, atk: 0, def: 0, res: 0 }, 1],
  [{ maxHp: -1, atk: 0, def: 0, res: 0 }, 1],
];
const be = BE_CASES.map(([stats0, f0]) => {
  const stats = jsonSafe(stats0), f = jsonSafe(f0);
  return { stats, f, out: E.battleEffectivenessOf(stats, f) };
});

const keys = [null, '', '  Frost Hound ', 'enemy_ws_abc', 'ENEMY_WS_ABC', '___', 'A-B.C!', '123', 42, 'enemy_ws_']
  .map((v) => ({ v, out: E.enemyKey(v) }));

const overrides = [null, [], {}, { key: '' }, { key: 'enemy_x' }, { key: 5 }, 'x']
  .map((v) => ({ v, out: E.overrideEnemyKey(v) }));

const MIN_SPEC = { id: 'frost_hound', name: '霜牙', stats: { maxHp: 1000, atk: 10, def: 5, res: 0, moveSpeed: 1, bat: 1 } };
const DERIVE_CASES = [
  { name: 'min', spec: MIN_SPEC },
  { name: 'full', spec: {
    ...MIN_SPEC, rank: 'ELITE', applyWay: 'RANGED', motion: 'FLY', dmgType: 'arts', desc: '描述',
    stats: { ...MIN_SPEC.stats, aspd: 120, rangeRadius: 2.5, blockCnt: 2, massLevel: 3, lpr: 2, hpRecoveryPerSec: 5, elementRes: 10, elementDmgRes: 20, hitRatePhys: 0.5, hitRateArts: 0.6, tauntLevel: 1, rawRangeRadius: 3 },
    abilities: ['a', { text: 'b' }, { text: 'c', format: 'SPECIAL' }, { text: '', format: '' }, null],
    talents: { bb: { x: 1 } }, skills: [{ prefabKey: 'p', bb: {}, cooldown: 5 }],
    tags: ['a', 1, 'b'], immunities: { stun: true, sleep: 1 }, otherImmunities: ['a', 2],
    isFlyEnemy: true, spine: 'enemy_1', modelScale: 1.5, hitArea: { w: 2, h: 1, dx: 0.5 }, attackAnim: { clip: 'atk', dur: 1, hit: 0.3 },
    beFactor: 2, notCountInTotal: true, acType: 'SPECIAL', acTypes: ['SPECIAL', 'NOPE', 'DOT'],
    sp: { type: 'x', maxSp: 30, initSp: 5, increment: 1 },
    dmgTypes: ['phys', 'arts', 'bad'],
  } },
  { name: 'override', spec: MIN_SPEC, overrideIds: { slug: 'official_key', key: 'official_key' } },
  { name: 'override-bad', spec: MIN_SPEC, overrideIds: { slug: 'only' } },
  { name: 'not-object', spec: 'x' },
  { name: 'no-id', spec: { ...MIN_SPEC, id: '' } },
  { name: 'no-name', spec: { ...MIN_SPEC, name: '  ' } },
  { name: 'bad-enums', spec: { ...MIN_SPEC, rank: 'X', applyWay: 'X', motion: 'X', dmgType: 'X' } },
  { name: 'bad-stats', spec: { id: 'x', name: 'x', stats: { maxHp: 0, atk: -1, def: 'y', res: NaN, moveSpeed: -2, bat: 0, blockCnt: -1 } } },
  { name: 'no-stats', spec: { id: 'x', name: 'x' } },
  { name: 'bad-hitarea', spec: { ...MIN_SPEC, hitArea: { w: 0, h: 1 } } },
  { name: 'bad-arrays', spec: { ...MIN_SPEC, abilities: {}, skills: {} } },
  { name: 'none-dmg', spec: { ...MIN_SPEC, dmgType: 'none', applyWay: 'RANGED' } },
  { name: 'ranged-zero', spec: { ...MIN_SPEC, applyWay: 'RANGED', stats: { ...MIN_SPEC.stats, rangeRadius: 0 } } },
  { name: 'none-apply', spec: { ...MIN_SPEC, applyWay: 'NONE', dmgType: 'phys' } },
  { name: 'sp-partial', spec: { ...MIN_SPEC, sp: {} } },
  { name: 'befactor0', spec: { ...MIN_SPEC, beFactor: 0 } },
  { name: 'isFly-false', spec: { ...MIN_SPEC, motion: 'FLY', isFlyEnemy: false } },
  { name: 'dmgTypes-empty', spec: { ...MIN_SPEC, dmgTypes: [] } },
];
const derive = DERIVE_CASES.map((c) => {
  const spec = jsonSafe(c.spec);
  return { name: c.name, spec, overrideIds: c.overrideIds ?? null, out: E.deriveEnemy(spec, c.overrideIds ?? undefined) };
});

const REC_CASES = [
  null, 'x', {},
  { name: 'n', rank: 'ELITE', applyWay: 'RANGED', desc: 'd', stats: { motion: 'FLY', dmgType: 'arts', maxHp: 100, atk: 5, def: 1, res: 2, bat: 1, moveSpeed: 1, immunities: { stun: true }, otherImmunities: ['a'] }, abilities: [{ text: 'x', format: 'SPECIAL' }], talents: { bb: { a: 1 } }, skills: [{ k: 1 }], tags: ['t'], spine: 's', modelScale: 2, beFactor: 3, hitArea: { w: 1, h: 1 }, attackAnim: { clip: 'c' }, acType: 'DOT', acTypes: ['DOT', 'X'], sp: { maxSp: 10 }, notCountInTotal: true, isFlyEnemy: true },
  { stats: { dmgTypes: ['phys', 'arts'], rawRangeRadius: 4 }, dmgTypes: ['arts'] },
  { stats: { dmgTypes: ['none'], dmgType: 'none' } },
  { stats: { dmgTypes: ['none'], dmgType: 'phys' } },
  { stats: { dmgTypes: 'x' }, motion: 'FLY', dmgType: 'none' },
];
const specFrom = REC_CASES.map((rec0) => {
  const rec = jsonSafe(rec0);
  return { rec, out: E.specFromEnemyRecord(rec) };
});

const baseEnemy = () => ({
  key: 'enemy_ws_x', name: 'x', level: 0, rank: 'NORMAL', desc: '', applyWay: 'MELEE',
  stats: { maxHp: 1000, atk: 10, def: 5, res: 0, moveSpeed: 1, bat: 1, aspd: 100, rangeRadius: 0, blockCnt: 1, massLevel: 0, lpr: 1, hpRecoveryPerSec: 0, elementRes: 0, elementDmgRes: 0, hitRatePhys: 0, hitRateArts: 0, tauntLevel: 0, dmgType: 'phys', dmgTypes: ['phys'], motion: 'WALK', immunities: { stun: false } },
  abilities: [], talents: { bb: {} }, skills: [], tags: [], beFactor: 1, be: E.battleEffectivenessOf({ maxHp: 1000, atk: 10, def: 5, res: 0 }, 1),
  attrPower: E.attrPowerOf({ maxHp: 1000, atk: 10, def: 5, res: 0 }), spine: 's', isFlyEnemy: false,
  seasonOverride: [], tokenOnly: false,
});
const VALIDATE_CASES = [
  { name: 'ok' },
  { name: 'not-object', rec: 'x' },
  { name: 'bad-key', rec: { ...baseEnemy(), key: 'bad key!' } },
  { name: 'key-mismatch', rec: { ...baseEnemy(), key: 'other' }, opts: { key: 'map_key' } },
  { name: 'official', rec: { ...baseEnemy(), key: 'off' }, opts: { officialIds: ['off'] } },
  { name: 'official-set', rec: { ...baseEnemy(), key: 'off' }, opts: { officialIds: ['off', 'x'] } },
  { name: 'no-name', rec: { ...baseEnemy(), name: ' ' } },
  { name: 'enums', rec: { ...baseEnemy(), rank: 'X', applyWay: 'X' } },
  { name: 'no-stats', rec: { ...baseEnemy(), stats: null } },
  { name: 'stats-bad', rec: { ...baseEnemy(), stats: { maxHp: 0, atk: -1, def: 'x', res: NaN, moveSpeed: -1, bat: 0, motion: 'X', dmgType: 'X' } } },
  { name: 'stale-be', rec: { ...baseEnemy(), be: 5 } },
  { name: 'missing-be', rec: (() => { const r = { ...baseEnemy() }; delete r.be; delete r.attrPower; return r; })() },
  { name: 'stale-power', rec: { ...baseEnemy(), attrPower: 1 } },
  { name: 'season', rec: { ...baseEnemy(), seasonOverride: [{}], attrPower: 1 } },
  { name: 'season-arr', rec: { ...baseEnemy(), seasonOverride: 'x', attrPower: 1 } },
  { name: 'be-null-factor', rec: (() => { const r = { ...baseEnemy(), beFactor: 0, be: null }; delete r.attrPower; return r; })() },
  { name: 'token', rec: { ...baseEnemy(), tokenOnly: true } },
  { name: 'arrays', rec: { ...baseEnemy(), abilities: {}, skills: {}, tags: {}, talents: {} } },
  { name: 'no-spine', rec: { ...baseEnemy(), spine: '' } },
  { name: 'fly-1', rec: { ...baseEnemy(), isFlyEnemy: true } },
  { name: 'fly-2', rec: { ...baseEnemy(), stats: { ...baseEnemy().stats, motion: 'FLY' }, isFlyEnemy: false } },
  { name: 'stats-flat', rec: { ...baseEnemy(), stats: { maxHp: 1000, atk: 10, def: 5, res: 0, moveSpeed: 1, bat: 1 } } },
];
const validate = VALIDATE_CASES.map((c) => {
  const rec = c.rec === undefined ? baseEnemy() : jsonSafe(c.rec);
  return { name: c.name, rec, opts: c.opts ?? {}, out: E.validateEnemy(rec, c.opts ?? {}) };
});

const errorsCases = [
  [{ severity: 'error' }, { severity: 'warning' }], [], null, 'x',
].map((issues) => ({ issues, out: E.enemyErrors(issues) }));

const powerLines = [
  null, { attrPower: 1, be: 2, beFactor: 3, stats: {} },
  { stats: { maxHp: 100, atk: 1, def: 1, res: 1 }, beFactor: 2 },
  { stats: { maxHp: 100.5, atk: 1.25, def: 1, res: 1 }, beFactor: 0.5 },
].map((rec) => ({ rec, out: E.enemyPowerLine(rec) }));

const spec = {
  constants, attrPower, be, keys, overrides, derive, specFrom, validate, errorsCases, powerLines,
};
const outs = {
  constants: canon(constants), attrPower: canon(attrPower), be: canon(be), keys: canon(keys),
  overrides: canon(overrides), derive: canon(derive), specFrom: canon(specFrom), validate: canon(validate),
  errorsCases: canon(errorsCases), powerLines: canon(powerLines),
};
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: [{ name: 'enemyauthoring', spec, outs }] }, null, 1));
console.log('wrote', OUT, 'derive', derive.length, 'validate', validate.length, 'outlen', canon(spec).length);
