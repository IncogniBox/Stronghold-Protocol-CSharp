// tools/dump-ui-loadoutmodel.mjs
//
// public/js/ui/loadoutModel.js 的纯逻辑对拍（干员调配：存储、潜能/练度、导入导出、选项、筛选、显示助手）。
// 用法：node tools/dump-ui-loadoutmodel.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/uiloadoutmodel.dump.json');
const L = await import('../reference/app/public/js/ui/loadoutModel.js');
const P = await import('../reference/app/shared/protocol.js');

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

const IS_OP = (id) => ['u_a', 'u_b', 'u_c'].includes(id);
const CHANGES = (id) => id !== 'u_c';
const GET_BOND = (id) => (id === 'b1' ? { name: '盟约甲' } : id === 'b2' ? { name: '盟约乙' } : null);

const SK0 = { index: 0, name: '技能一', skillType: 'MANUAL', spType: 'INCREASE_WITH_TIME', durationType: 'NONE', duration: -1, spCost: 20, initSp: 5, maxChargeTime: 1 };
const SK1 = { index: 1, name: '技能二', skillType: 'MANUAL', spType: 'INCREASE_WHEN_ATTACK', duration: 8, spCost: 30, initSp: 0, maxChargeTime: 2 };
const GSK0 = { index: 0, name: '技能一·精锐', skillType: 'MANUAL', spType: 'INCREASE_WITH_TIME', duration: 10, spCost: 18, initSp: 4, maxChargeTime: 1 };
const GSK1 = { index: 1, name: '技能二·精锐', skillType: 'MANUAL', spType: 'INCREASE_WHEN_ATTACK', duration: 12, spCost: 26, initSp: 0, maxChargeTime: 3 };
const M1 = { uniEquipId: 'm1', typeName: 'MAR-X', isDefault: true, attr: { atk: 5, res: 0.25, respawnTime: -5 }, traitOverride: { descRaw: '模组特性' }, talentChanges: [] };
const M2 = { uniEquipId: 'm2', typeName: 'ISW-α', attr: { blockCnt: 1 }, talentChanges: [] };

const CHESS = {
  c_a: {
    chessId: 'c_a', baseId: 'c_a', goldenId: 'c_ab', isGolden: false, tier: 1, shopSortId: 2, visible: true,
    charId: 'u_a', profession: 'PIONEER', name: '甲', appellation: '阿甲', subProfessionName: '尖兵', bonds: ['b1', 'b2'],
    skills: [SK0, SK1], skill: SK0,
  },
  c_ab: {
    chessId: 'c_ab', baseId: 'c_a', goldenId: 'c_ab', isGolden: true, tier: 1, shopSortId: 2, visible: true,
    charId: 'u_a', profession: 'PIONEER', name: '甲', skills: [GSK0, GSK1], modules: [M1, M2], module: { id: 'm1', active: true, type: 'MAR-X', name: '模组甲' },
  },
  c_b: { chessId: 'c_b', tier: 2, shopSortId: 1, visible: true, charId: 'u_b', profession: 'CUSTOM', professionName: '自定义职业', name: '乙', skills: [{ index: 0 }], skill: { index: 0 } },
  c_c: { chessId: 'c_c', baseId: 'c_c', goldenId: 'c_cb', tier: 2, shopSortId: 0, visible: true, charId: 'u_c', profession: 'SNIPER', name: '丙', skills: [], skill: { index: 0 } },
  c_cb: { chessId: 'c_cb', baseId: 'c_c', isGolden: true, tier: 2, visible: true, charId: 'u_c', skills: [{ index: 0 }], modules: [] },
  c_d: { chessId: 'c_d', baseId: 'c_d', goldenId: 'c_db', tier: 3, shopSortId: 3, visible: true, charId: 'u_d', profession: '', name: '丁', skills: [SK0], skill: SK0 },
  c_db: { chessId: 'c_db', baseId: 'c_d', isGolden: true, tier: 3, visible: true, charId: 'u_d', skills: [GSK0], module: { id: 'mg', active: true, type: 'MAR-Y', name: '模组乙' } },
  c_e: { chessId: 'c_e', baseId: 'c_e', goldenId: 'c_eb', tier: 3, shopSortId: 4, charId: 'u_e', skills: [{ index: 0 }] },
  c_eb: { chessId: 'c_eb', baseId: 'c_e', isGolden: true, tier: 3, charId: 'u_e', skills: [{ index: 0 }], module: { id: 'mi', active: false } },
  c_hidden: { chessId: 'c_hidden', tier: 1, visible: true, isHidden: true, charId: 'u_f', skills: [{ index: 0 }] },
  c_invis: { chessId: 'c_invis', tier: 1, visible: false, charId: 'u_g', skills: [{ index: 0 }] },
  c_diy: { chessId: 'c_diy', tier: 1, visible: true, isDiy: true, charId: 'u_h' },
  c_gold: { chessId: 'c_gold', isGolden: true, tier: 1, charId: 'u_i' },
  c_mis: { chessId: 'c_mis', baseId: 'zzz', tier: 1, visible: true, charId: 'u_j' },
};
const LIST = Object.values(CHESS);
const getChess = (id) => CHESS[id] || null;

const ENTRIES = {
  e1: {}, e2: { c_a: { skill: 1, module: 'm2' } }, e3: { c_a: { skill: 9 } }, e4: { c_a: { module: 'm1' } },
  e5: { c_a: { skill: 1, module: 'm1' } }, e6: { c_b: { module: 'x' } }, e7: { c_hidden: { skill: 0 } },
  e8: { c_a: { skill: 1 }, c_c: { skill: 0 } }, e9: { c_a: { skill: 1.5 } }, e10: { c_a: { extra: 1 } },
};
const OPS = {
  o1: {}, o2: { u_a: { potential: 3 } }, o3: { u_a: { cultivate: 0 } }, o4: { u_a: { potential: 3, cultivate: 0 } },
  o5: { u_b: { potential: 6, cultivate: 3 } }, o6: { u_a: { potential: 0 } }, o7: { u_c: { potential: 2, cultivate: 1 } },
  o8: { 'bad id': { potential: 3 } }, o9: { u_a: 'x' },
};
const STORED = [null, {}, [], 'x', { v: 1, entries: ENTRIES.e2 }, { v: 1 }, { entries: ENTRIES.e2 },
  ENTRIES.e2, { v: 1, entries: { 'bad id': { skill: 0 }, ['__proto__']: { skill: 0 } } },
  { v: 1, entries: { c_a: { skill: 12 }, c_b: { skill: 0, module: 'bad id' } } },
  { v: 1, entries: { c_a: { skill: 1, module: 'm2', extra: 1 } } }];
const STORED_OPS = [null, {}, { v: 1 }, { v: 1, ops: OPS.o2 }, { ops: { u_a: { potential: 6 } } },
  { ops: { u_a: { potential: 3, cultivate: 3 } } }, { ops: { u_a: { potential: 0 } } }, { ops: { u_a: { cultivate: 3 } } },
  { ops: { 'bad id': { potential: 3 } } }, { ops: { u_a: 'x' } }];
const IMPORTS = [
  '{"kind":"stronghold.loadout","v":1,"entries":{"c_a":{"skill":1,"module":"m2"}}}',
  { kind: 'stronghold.loadout', v: 1, entries: ENTRIES.e2, ops: OPS.o2 },
  { v: 1, entries: ENTRIES.e2 },
  ENTRIES.e2,
  { v: 2, entries: {} },
  { kind: 'other', v: 1, entries: {} },
  { v: 1 },
  { v: 1, entries: {} },
  { v: 1, entries: {}, ops: OPS.o3 },
  { v: 1, ops: OPS.o3 },
  '  ', 'not json', 'x'.repeat(300000), null, 5, [],
];
const CHOICES = [
  { entries: null, baseId: 'c_a' }, { entries: ENTRIES.e2, baseId: 'c_a' }, { entries: ENTRIES.e3, baseId: 'c_a' },
  { entries: ENTRIES.e4, baseId: 'c_a' }, { entries: ENTRIES.e2, baseId: 'c_ab' }, { entries: ENTRIES.e2, baseId: 'c_b' },
  { entries: { c_b: { skill: 0 } }, baseId: 'c_b' }, { entries: null, baseId: 'c_c' }, { entries: null, baseId: 'nope' },
];
const SET_CHOICES = [
  { entries: null, baseId: 'c_a', patch: { skill: 1 } },
  { entries: ENTRIES.e2, baseId: 'c_a', patch: { module: 'm1' } },
  { entries: ENTRIES.e2, baseId: 'c_a', patch: { skill: 0, module: 'none' } },
  { entries: ENTRIES.e2, baseId: 'c_a', patch: { skill: 7 } },
  { entries: ENTRIES.e2, baseId: 'c_b', patch: { skill: 0 } },
  { entries: ENTRIES.e2, baseId: 'nope', patch: { skill: 1 } },
  { entries: ENTRIES.e2, baseId: 'c_a', patch: null },
];
const SANITIZE_ENTRIES = [ENTRIES.e1, ENTRIES.e2, ENTRIES.e3, ENTRIES.e5, ENTRIES.e6, ENTRIES.e8, ENTRIES.e9, ENTRIES.e10, null,
  { c_a: { skill: 1, module: 'm2' }, c_b: { skill: 0 }, c_d: { skill: 0, module: 'mg' } }];
const OPS_OF = ['u_a', 'u_b', 'u_c', 'u_z', null, 'bad id'];

const outs = {
  pref: L.LOADOUT_PREF, version: L.LOADOUT_VERSION, kind: L.LOADOUT_EXPORT_KIND, maxBytes: L.LOADOUT_IMPORT_MAX_BYTES,
  moduleNone: L.MODULE_NONE,
  profOrder: L.PROF_ORDER, profName: L.PROF_NAME, spType: L.SP_TYPE, attrLabel: L.ATTR_LABEL,
  parseStored: STORED.map((s) => L.parseStored(s)),
  parseStoredOps: STORED_OPS.map((s) => L.parseStoredOps(s)),
  toStored: [L.toStored(ENTRIES.e2), L.toStored(null), L.toStored(ENTRIES.e2, OPS.o2)],
  opsOf: OPS_OF.map((id) => [OPS.o2, OPS.o5, OPS.o6, OPS.o1, null].map((o) => L.opsOf(o, id))),
  setOps: [
    L.setOps(OPS.o1, 'u_a', { potential: 3 }), L.setOps(OPS.o2, 'u_a', { cultivate: 0 }),
    L.setOps(OPS.o2, 'u_a', { potential: 6 }), L.setOps(OPS.o2, 'u_a', null),
    L.setOps(OPS.o1, '', { potential: 3 }), L.setOps(null, 'u_a', { potential: 2 }),
    L.setOps(OPS.o2, 'u_a', { potential: 0 }), L.setOps(OPS.o2, 'u_a', { cultivate: 3 }),
  ],
  resetOps: [L.resetOps(OPS.o2, 'u_a'), L.resetOps(OPS.o2, 'u_z'), L.resetOps(null, 'u_a'), L.resetOps(OPS.o1, 'u_a')],
  sanitizeOps: [
    L.sanitizeOps(OPS.o2, IS_OP, CHANGES), L.sanitizeOps(OPS.o4, IS_OP, CHANGES), L.sanitizeOps(OPS.o6, IS_OP, CHANGES),
    L.sanitizeOps(OPS.o7, IS_OP, CHANGES), L.sanitizeOps(OPS.o8, IS_OP, CHANGES), L.sanitizeOps(OPS.o9, IS_OP, CHANGES),
    L.sanitizeOps(OPS.o2, IS_OP, null), L.sanitizeOps(null, IS_OP, CHANGES), L.sanitizeOps(OPS.o5, IS_OP, CHANGES),
  ],
  exportPayload: [
    L.exportPayload(ENTRIES.e2, { now: 0 }),
    L.exportPayload(null, { now: 0 }),
    L.exportPayload(ENTRIES.e2, { now: 1700000000123, ops: OPS.o2 }),
    L.exportPayload({ c_a: 'x', c_b: { skill: 0 } }, { now: 0, ops: { u_a: 'x', u_b: { potential: 3 } } }),
  ],
  serialize: [L.serializeExport(ENTRIES.e2, { now: 0 }), L.serializeExport(null, { now: 0, ops: OPS.o2 })],
  parseImport: IMPORTS.map((i) => L.parseImport(i)),
  recordsOf: [L.recordsOf('c_a', getChess).base && L.recordsOf('c_a', getChess).base.chessId,
    L.recordsOf('c_a', getChess).golden && L.recordsOf('c_a', getChess).golden.chessId,
    L.recordsOf('c_b', getChess).golden, L.recordsOf('nope', getChess).base, L.recordsOf('nope', getChess).golden],
  skillRecord: [L.skillRecord(CHESS.c_a, 0), L.skillRecord(CHESS.c_a, 1), L.skillRecord(CHESS.c_a, 2),
    L.skillRecord(CHESS.c_c, 0), L.skillRecord(null, 0)],
  moduleRecord: [L.moduleRecord(CHESS.c_ab, 'm1'), L.moduleRecord(CHESS.c_ab, 'm2'), L.moduleRecord(CHESS.c_ab, 'none'),
    L.moduleRecord(CHESS.c_ab, null), L.moduleRecord(CHESS.c_db, 'mg'), L.moduleRecord(CHESS.c_ab, 'zzz'), L.moduleRecord(null, 'm1')],
  chessOptions: [L.chessOptions(CHESS.c_a, CHESS.c_ab), L.chessOptions(CHESS.c_b, null), L.chessOptions(CHESS.c_c, CHESS.c_cb),
    L.chessOptions(CHESS.c_d, CHESS.c_db), L.chessOptions(null, null)],
  effectiveChoice: CHOICES.map((c) => L.effectiveChoice(c.entries, getChess(c.baseId), getChess(c.baseId)?.goldenId ? getChess(getChess(c.baseId).goldenId) : null)),
  setChoice: SET_CHOICES.map((c) => L.setChoice(c.entries, getChess(c.baseId), getChess(c.baseId)?.goldenId ? getChess(getChess(c.baseId).goldenId) : null, c.patch)),
  resetChoice: [L.resetChoice(ENTRIES.e2, 'c_a'), L.resetChoice(ENTRIES.e2, 'c_b'), L.resetChoice(null, 'c_a'), L.resetChoice(ENTRIES.e1, 'c_a')],
  sanitizeEntries: SANITIZE_ENTRIES.map((e) => L.sanitizeEntries(e, getChess)),
  selectedSkill: [
    L.selectedSkill(null, CHESS.c_a, getChess), L.selectedSkill(ENTRIES.e2, CHESS.c_a, getChess),
    L.selectedSkill(ENTRIES.e2, CHESS.c_ab, getChess), L.selectedSkill(null, CHESS.c_b, getChess),
    L.selectedSkill(null, null, getChess),
  ],
  selectedModule: [
    L.selectedModule(null, CHESS.c_ab, getChess), L.selectedModule(ENTRIES.e2, CHESS.c_ab, getChess),
    L.selectedModule(ENTRIES.e3, CHESS.c_ab, getChess), L.selectedModule(null, CHESS.c_a, getChess),
    L.selectedModule(null, null, getChess),
  ],
  isLoadoutSlot: LIST.map((c) => L.isLoadoutSlot(c)),
  roster: L.rosterOf(LIST).map((c) => c.chessId),
  filter: [
    L.filterRoster(L.rosterOf(LIST), {}, ENTRIES.e2, getChess, GET_BOND, OPS.o2).map((c) => c.chessId),
    L.filterRoster(L.rosterOf(LIST), { tier: 2 }, ENTRIES.e2, getChess, GET_BOND).map((c) => c.chessId),
    L.filterRoster(L.rosterOf(LIST), { prof: 'PIONEER' }, ENTRIES.e2, getChess, GET_BOND).map((c) => c.chessId),
    L.filterRoster(L.rosterOf(LIST), { bond: 'b1' }, ENTRIES.e2, getChess, GET_BOND).map((c) => c.chessId),
    L.filterRoster(L.rosterOf(LIST), { query: ' 甲 ' }, ENTRIES.e2, getChess, GET_BOND).map((c) => c.chessId),
    L.filterRoster(L.rosterOf(LIST), { query: '盟约甲' }, ENTRIES.e2, getChess, GET_BOND).map((c) => c.chessId),
    L.filterRoster(L.rosterOf(LIST), { changedOnly: true }, ENTRIES.e2, getChess, GET_BOND, OPS.o2).map((c) => c.chessId),
    L.filterRoster(L.rosterOf(LIST), { changedOnly: true }, ENTRIES.e1, getChess, GET_BOND, OPS.o2, (id) => id !== 'u_a').map((c) => c.chessId),
    L.filterRoster(L.rosterOf(LIST), { tier: 1, query: '甲' }, ENTRIES.e2, getChess, GET_BOND).map((c) => c.chessId),
  ],
  changedCount: [
    L.changedCount(ENTRIES.e2, getChess), L.changedCount(ENTRIES.e2, getChess, OPS.o2, L.rosterOf(LIST)),
    L.changedCount(ENTRIES.e1, getChess, OPS.o2, L.rosterOf(LIST)), L.changedCount(null, getChess),
    L.changedCount(ENTRIES.e2, getChess, OPS.o2, L.rosterOf(LIST), (id) => id !== 'u_a'),
    L.changedCount(ENTRIES.e1, getChess, OPS.o7, L.rosterOf(LIST)),
  ],
  skillLabel: [0, 1, 9, 1.5, null].map((i) => L.skillLabel(i)),
  moduleBadge: [L.moduleBadge(M1), L.moduleBadge(M2), L.moduleBadge({ type: 'SO-B' }), L.moduleBadge({ typeName: 'abc' }),
    L.moduleBadge(null, 'none'), L.moduleBadge(null, null), L.moduleBadge(null, 'm1')],
  traitLines: [null, {}, { descRaw: '本体', desc: '备用' }, { desc: '本体' }, { descRaw: '', desc: '备用', moduleDesc: '追加' },
    { descRaw: '字', moduleDescRaw: 'R', moduleDesc: 'D' }, { descRaw: '字', moduleDesc: '' }].map((t) => L.traitLines(t)),
  fullTraitText: [null, {}, { descRaw: '本体', moduleDesc: '追加' }, { desc: '只有本体' }, { moduleDescRaw: '只有追加' }]
    .map((t) => L.fullTraitText(t)),
  attrRows: [null, {}, { atk: 5, res: 0.25, respawnTime: -5, blockCnt: 0, cost: -3, baseAttackTime: 0.75, foe: 2, odd: 'x' },
    { atk: -1.5, def: 2.5 }].map((a) => L.attrRows(a)),
  skillTags: [null, SK0, SK1, { spType: 'ON_DEPLOY' }, { spType: 8 }, { spType: 'INCREASE_WHEN_TAKEN_DAMAGE', initSp: 2, spCost: 10 },
    { durationType: 'AMMO', durationType2: 'x' }, { skillType: 'PASSIVE', duration: 3 }, { duration: 5, maxChargeTime: 3 },
    { duration: 0, maxChargeTime: 1 }].map((r) => L.skillTags(r)),
  quickSkillTags: [null, SK0, SK1, { spType: 'ON_DEPLOY' }, { spType: 'ON_DEPLOY', bb: { duration: 4 } },
    { skillType: 'PASSIVE', duration: 0 }, { duration: -1 }, { durationType: 'AMMO' }, { spType: 'INCREASE_WHEN_TAKEN_DAMAGE', duration: 2 }]
    .map((r) => L.quickSkillTags(r)),
  loadoutOptions: [P.loadoutOptions(CHESS.c_a, CHESS.c_ab), P.loadoutOptions(CHESS.c_b, null), P.loadoutOptions(CHESS.c_c, CHESS.c_cb),
    P.loadoutOptions(CHESS.c_d, CHESS.c_db), P.loadoutOptions(CHESS.c_e, CHESS.c_eb)],
  checkLoadout: [
    P.checkLoadout(ENTRIES.e2, getChess), P.checkLoadout(ENTRIES.e1, getChess), P.checkLoadout(ENTRIES.e3, getChess),
    P.checkLoadout(ENTRIES.e5, getChess), P.checkLoadout(ENTRIES.e6, getChess), P.checkLoadout(ENTRIES.e7, getChess),
    P.checkLoadout(ENTRIES.e9, getChess), P.checkLoadout(ENTRIES.e10, getChess), P.checkLoadout({ nope: { skill: 0 } }, getChess),
    P.checkLoadout(null, getChess), P.checkLoadout({ c_d: { skill: 0, module: 'mg' } }, getChess),
    P.checkLoadout({ c_e: { skill: 0, module: 'none' } }, getChess),
  ],
  checkLoadoutOps: [
    P.checkLoadoutOps(null, IS_OP, CHANGES), P.checkLoadoutOps(OPS.o1, IS_OP, CHANGES),
    P.checkLoadoutOps(OPS.o2, IS_OP, CHANGES), P.checkLoadoutOps(OPS.o5, IS_OP, CHANGES),
    P.checkLoadoutOps(OPS.o6, IS_OP, CHANGES), P.checkLoadoutOps(OPS.o7, IS_OP, CHANGES),
    P.checkLoadoutOps(OPS.o8, IS_OP, CHANGES), P.checkLoadoutOps(OPS.o9, IS_OP, CHANGES),
    P.checkLoadoutOps(OPS.o2, IS_OP, null), P.checkLoadoutOps(OPS.o2, null, CHANGES),
    P.checkLoadoutOps({ u_a: { potential: 3, extra: 1 } }, IS_OP, CHANGES),
    P.checkLoadoutOps({ u_c: { potential: 2 } }, IS_OP, CHANGES),
  ],
  limits: P.LOADOUT_LIMITS,
};

const checks = [{
  name: 'loadoutmodel', out: canon(outs),
  spec: {
    chess: CHESS, entries: ENTRIES, ops: OPS, stored: STORED, storedOps: STORED_OPS, imports: IMPORTS,
    choices: CHOICES, setChoices: SET_CHOICES, sanitizeEntries: SANITIZE_ENTRIES, opsOfIds: OPS_OF,
  },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
