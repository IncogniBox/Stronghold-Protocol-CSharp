// server/sim/content/index.js 的结构层（isStandInDef / isDiyDef / kitKeyOf / syncUnitLoadout）+
// server/sim/simdata.js 的 withUnitLoadouts 的对拍基线。真实 data/*.json。
// 用法：node tools/dump-content.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';
import * as S from '../reference/app/server/sim/simdata.js';

// content/index.js 在 import 期会动态加载全部 kits / 领域模块；reference 副本缺 server/data.js 等，safeImport 会
// 逐条打日志但照常继续。这里把那段日志静音，只看结构层的对拍结果。
const origError = console.error;
console.error = () => {};
const CI = await import('../reference/app/server/sim/content/index.js');
console.error = origError;
const { isStandInDef, isDiyDef, officialKitKey, syncUnitLoadout } = CI;

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/content.dump.json');
const dir = resolve(ROOT, 'reference/app/data');
const read = (f) => JSON.parse(readFileSync(resolve(dir, f), 'utf8'));
const data = {
  chess: read('chess.json'), enemies: read('enemies.json'), tokens: read('tokens.json'),
  stages: read('stages.json'), waves: read('waves.json'), backups: read('backups.json'),
  effects: read('effects.json'),
};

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
  const keys = Object.keys(v).filter((k) => k !== 'raw' && v[k] !== undefined).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const ds = new S.DataSource(data, null);
const checks = [];
const add = (name, out, spec) => checks.push({ name, out: canon(out), spec });

// ---- 谓词 / 键 ----
const defs = [
  { id: 'chess_x_a', baseId: 'chess_x_a', charId: 'char_x' },
  { id: 'chess_x_a', baseId: 'chess_x_a', charId: 'char_y', standInFor: 'char_x' },
  { id: 'chess_x_a', baseId: 'chess_x_a', charId: 'char_y', diyFor: 'chess_x_a' },
  { id: 'chess_x_b', charId: 'char_x' },
  { id: 'chess_x', baseId: undefined, charId: 'char_x' },
  { id: 'chess_x_c', baseId: 'chess_x_c' },
  null,
];
const regs = [
  { chess_x_a: 1, char_x: 2 },
  { chess_x_a: 1, char_x: 2, chess_x: 3 },
  { char_x: 2 },
  {},
];
add('predicates', {
  standIn: defs.map((d) => isStandInDef(d)),
  diy: defs.map((d) => isDiyDef(d)),
  keys: defs.map((d) => regs.map((r) => officialKitKey(d, undefined, { kits: r }))),
}, { defs, regs });

// ---- withUnitLoadouts ----
const pickChess = (n) => Object.keys(data.chess).filter((id) => {
  const c = data.chess[id];
  return !id.startsWith('recon_') && c && Array.isArray(c.skills) && c.skills.length >= n;
}).sort();
const three = pickChess(3);
const two = pickChess(2);
const chessA = three[0], chessB = three[1] || three[0];
const modId = (data.chess[chessA].modules && data.chess[chessA].modules[0] && data.chess[chessA].modules[0].uniEquipId) || 'none';

const players = [
  { units: [
    { chessId: chessA, skillIndex: 2 },
    { chessId: chessB, moduleId: modId },
    { chessId: chessA, kind: 'token', tokenId: 'x' },
  ] },
  { units: [
    { chessId: chessA, skillIndex: 1 },
    { chessId: chessB, standIn: true },
    { chessId: chessB, potential: 3 },
  ] },
];
const view = S.withUnitLoadouts(ds, players);
const viewIds = [chessA, chessB];
const sig = (def) => def == null ? null : {
  id: def.id ?? null, skill: def.skill?.id ?? null,
  loadout: def.loadout ? { skillIsDefault: def.loadout.skillIsDefault, moduleId: def.loadout.moduleId } : null,
};
add('withUnitLoadouts', {
  isView: view !== ds,
  loadoutConflicts: view.loadoutConflicts ?? null,
  view: viewIds.map((id) => sig(view.getChess(id))),
  plain: viewIds.map((id) => sig(ds.getChess(id))),
}, { players, ids: viewIds });

// 没有任何 entry 带 loadout ⇒ 原样返回
const plainPlayers = [{ units: [{ chessId: chessA }, { chessId: chessB, kind: 'token' }] }];
const view2 = S.withUnitLoadouts(ds, plainPlayers);
add('withUnitLoadouts.plain', { same: view2 === ds }, { players: plainPlayers });

// ---- syncUnitLoadout ----
const tokenIds = Object.keys(data.tokens).sort();
const tokenId = tokenIds[0];
const mkUnit = (spec) => ({
  kind: spec.kind ?? 'op', deployed: false, uid: spec.uid ?? 'u1',
  def: spec.def, defId: spec.def?.id ?? null, name: spec.def?.name ?? null, rangeGrid: spec.def?.rangeGrid ?? null,
  base: {
    maxHp: 0, atk: 0, def: 0, res: 0, aspd: 0, bat: 0, blockCnt: 0,
    spRecovery: 0, tauntLevel: 0, massLevel: 0, hpRecoveryPerSec: 0, cost: 0, respawnTime: 0,
  },
  hp: 0, _dirty: false, markDirty() { this._dirty = true; },
  get s() { return { maxHp: this.base.maxHp ?? 0, atk: this.base.atk ?? 0 }; },
  player: { input: { units: spec.entries } },
});
const snapUnit = (u, before) => ({
  defId: u.defId, name: u.name, id: u.def?.id ?? null, skill: u.def?.skill?.id ?? null,
  swapped: u.def !== before, hp: u.hp,
  base: {
    maxHp: u.base.maxHp ?? null, atk: u.base.atk ?? null, def: u.base.def ?? null, res: u.base.res ?? null,
    aspd: u.base.aspd ?? null, blockCnt: u.base.blockCnt ?? null, cost: u.base.cost ?? null,
  },
});

const runSync = (name, spec) => {
  const b = { started: false, data: view };
  const def = spec.defFrom === 'plain' ? ds.getChess(spec.chessId) : ds.getChess(spec.chessId, spec.defLoadout ?? null);
  const u = mkUnit({ kind: spec.kind, def, entries: spec.entries });
  const before = u.def;
  syncUnitLoadout(b, u);
  add('sync.' + name, snapUnit(u, before), { kind: spec.kind ?? 'op', chessId: spec.chessId, entries: spec.entries });
};

runSync('op.skill', { chessId: chessA, entries: [{ uid: 'u1', chessId: chessA, skillIndex: 2 }] });
runSync('op.skill1', { chessId: chessA, entries: [{ uid: 'u1', chessId: chessA, skillIndex: 1 }] });
runSync('op.default', { chessId: chessA, entries: [{ uid: 'u1', chessId: chessA }] });
runSync('op.noEntry', { chessId: chessA, entries: [{ uid: 'other', chessId: chessA, skillIndex: 2 }] });
runSync('op.module', { chessId: two[0], entries: [{ uid: 'u1', chessId: two[0], moduleId: modId }] });

// 召唤物跟随主人
const runToken = (name, spec = {}) => {
  const b = { started: false, data: view };
  const ownerChess = spec.ownerChess ?? chessA;
  const ownerDef = spec.ownerLoadout ? ds.getChess(ownerChess, spec.ownerLoadout) : ds.getChess(ownerChess);
  const owner = mkUnit({ def: ownerDef, uid: 'o1', entries: [{ uid: 'o1', chessId: ownerChess, skillIndex: spec.ownerSkill ?? 2 }] });
  const tdef = ds.getToken(spec.tokenId ?? tokenId, ownerChess, spec.tokenLoadout ?? null);
  const u = mkUnit({ kind: 'token', def: tdef, uid: 't1', entries: spec.tokenEntry ? [spec.tokenEntry] : [] });
  u.ownerUnit = owner;
  const before = u.def;
  syncUnitLoadout(b, u);
  add('sync.' + name, { ...snapUnit(u, before), ownerSkill: owner.def?.skill?.id ?? null },
    { ownerChessId: ownerChess, ownerSkill: spec.ownerSkill ?? 2, tokenId: spec.tokenId ?? tokenId, tokenEntry: spec.tokenEntry ?? null });
};
runToken('token.follow');
runToken('token.inlineDef', { tokenEntry: { uid: 't1', kind: 'token', def: { id: 'inline' } } });
runToken('token.variant', {
  ownerChess: 'chess_char_4_05_a', tokenId: 'token_10011_beewax_oblisk', ownerSkill: 1,
});

// ---- kitOf / selectSkillSpec / setupUnitKit ----
const { kitOf, selectSkillSpec, setupUnitKit } = CI;

const fakeDef = (id, extra = {}) => {
  const base = ds.getChess(chessA);
  return { ...base, id, baseId: id, charId: extra.charId ?? id, ...extra };
};
const fn = (bb, chess, def) => ({ skill: { id: 'kit_skill', kind: 'instant' }, talents: [], marker: def.id });
const kindsOf = (k) => k == null ? null : ({
  hasSkill: !!k.skill, skillId: k.skill?.id ?? null, skillKind: k.skill?.kind ?? null,
  skillSource: k.skillSource ?? null, talentCount: (k.talents ?? []).length,
  hasInstall: typeof k.install === 'function', generic: !!k.generic,
});
const defA = fakeDef('chess_test_hit_a');
const defB = fakeDef('chess_test_def_a', { loadout: { skillIsDefault: true } });
const defC = fakeDef('chess_test_gen_a', { loadout: { skillIsDefault: false } });
const defS = fakeDef('chess_test_stand_a', { standInFor: 'char_other', charId: 'char_test_stand' });
const ov = (id, extra = {}) => ({ id, baseId: id, charId: extra.charId ?? id, ...extra });

add('kitOf', {
  hit: typeof kitOf(defA, { chess_test_hit_a: fn }) === 'function',
  hitBase: typeof kitOf({ ...defA, id: 'zzz', baseId: 'chess_test_hit_a' }, { chess_test_hit_a: fn }) === 'function',
  hitBare: typeof kitOf({ id: 'chess_test_hit', charId: 'x' }, { chess_test_hit: fn }) === 'function',
  standIn: typeof kitOf(defS, { char_test_stand: fn }) === 'function',
  standInMiss: kitOf({ ...defS, charId: 'char_none' }, { char_test_stand: fn }) ?? null,
  miss: kitOf(defA, {}) ?? null,
}, { chessId: chessA, defs: [ov('chess_test_hit_a'), ov('chess_test_def_a'), ov('chess_test_gen_a'), ov('chess_test_stand_a', { standInFor: 'char_other', charId: 'char_test_stand' })] });

const specOf = (kitIn, def) => {
  const out = selectSkillSpec(kitIn, def.skill?.bb ?? {}, def.raw ?? def, def);
  return { ...kindsOf(out), same: out === kitIn };
};
add('selectSkillSpec', {
  skillsHit: specOf({ skill: { id: 'default' }, skills: { [defC.skill.id]: { id: 'sel', kind: 'duration' } } }, defC),
  defaultHit: specOf({ skill: { id: 'default' }, skills: {} }, defB),
  genericFallback: specOf({ skill: { id: 'default' }, skills: {}, install() {} }, defC),
  standInGeneric: specOf({ skill: { id: 'default' }, skills: {} }, defS),
}, {
  chessId: chessA,
  defs: {
    B: ov('chess_test_def_a', { loadout: { skillIsDefault: true } }),
    C: ov('chess_test_gen_a', { loadout: { skillIsDefault: false } }),
    S: ov('chess_test_stand_a', { standInFor: 'char_other', charId: 'char_test_stand' }),
  },
  selSkillId: defC.skill.id,
});

const mkBattle = (opts = {}) => ({ started: false, data: view, opts, _handlerError() {} });
const kitOfDef = (mode, def) => {
  const b = mkBattle();
  const u = {
    kind: 'op', deployed: true, def, defId: def.id, name: def.name, uid: 'u1',
    player: { input: { units: [] } }, base: {}, hp: 0, markDirty() { this._dirty = true; },
    get s() { return { maxHp: 0 }; },
  };
  return kindsOf(setupUnitKit(b, u, mode));
};
add('setupUnitKit', {
  full: kitOfDef('full', defA),
  genericMode: kitOfDef('generic', defA),
  none: kitOfDef('none', defA),
  standIn: kitOfDef('full', defS),
}, {
  chessId: chessA,
  defs: {
    hit: ov('chess_test_hit_a'),
    stand: ov('chess_test_stand_a', { standInFor: 'char_other', charId: 'char_test_stand' }),
  },
});

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }), 'utf8');
console.log('wrote', OUT, 'checks', checks.length);
