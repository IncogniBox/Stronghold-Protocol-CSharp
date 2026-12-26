// tools/dump-ui-diymodel.mjs
//
// public/js/ui/diyModel.js 的纯逻辑对拍。
// 用法：node tools/dump-ui-diymodel.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/uidiymodel.dump.json');
const M = await import('../reference/app/public/js/ui/diyModel.js');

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

const S5 = { phase: 2, level: 1, skillLevel: 4, equipLevel: 0 };
const E5 = { phase: 2, level: 60, skillLevel: 7, equipLevel: 1 };
const E6 = { phase: 2, level: 60, skillLevel: 7, equipLevel: 3 };
const STATS = { maxHp: 1000, atk: 100, def: 50, res: 0, cost: 10, blockCnt: 1, bat: 1.05, aspd: 100, moveSpeed: 1 };
const sk = (index) => ({ skillId: 'sk_' + index, iconId: 'ic_' + index, name: '技能' + index, level: 4, index });
const md = (uniEquipId, typeName) => ({ uniEquipId, typeName: typeName ?? '', name: '模组' + uniEquipId, level: 1 });
const form = (status, skills, modules) => ({
  status, stats: STATS, immunities: { stun: false }, rangeId: '1-1', rangeGrid: [[0, 0]], dmgType: 'phys',
  attackKind: 'melee', projectile: 'none', canHitFly: false, targetPriority: null,
  trait: { desc: '特性', descRaw: '特性', bb: {}, bbStr: {}, rangeGrid: null },
  skills, modules, talents: [], tokens: [], displayTokens: [],
});
const forms = (skills, modules) => ({
  '2/1/4/0': form(S5, skills, []),
  '2/60/7/1': form(E5, skills, modules),
  '2/60/7/3': form(E6, skills, modules),
});

const BACKUPS = {
  units: {
    owned1: {
      charId: 'owned1', name: '自持一', rarity: 6, profession: 'PIONEER', subProfessionId: 'pioneer',
      subProfessionName: '先锋', position: 'MELEE', nationId: 'rhodes', assets: { avatar: 'a1', portrait: 'p1' },
      moduleNames: { ue_a: { name: '模组甲', typeName: '' } },
      forms: forms([sk(0), sk(1), sk(2)], [md('ue_a'), md('ue_isw', 'ISW-A'), md('ue_b')]),
    },
    owned2: { charId: 'owned2', name: '自持二', rarity: 6, profession: 'CASTER', forms: forms([sk(0), sk(1)], []) },
    nomod: { charId: 'nomod', name: '无模组', rarity: 6, profession: 'MEDIC', forms: forms([sk(0)], []) },
    proto: { charId: 'proto', name: '原型', rarity: 4, profession: 'WARRIOR', forms: forms([sk(0), sk(1), sk(2)], [md('ue_p'), md('ue_p6'), md('ue_so', 'SO-A')]) },
    locked: { charId: 'locked', name: '锁定', rarity: 4, profession: 'SNIPER', forms: forms([sk(0), sk(1), sk(2)], [md('ue_x')]) },
    noform: { charId: 'noform', name: '缺形态', rarity: 6, forms: { '2/1/4/0': form(S5, [sk(0)], []) } },
    // 没有 2/60/7/1 的形态：原型在 5 档拿不到精英形态
    halfproto: { charId: 'halfproto', name: '半形态', rarity: 4, forms: { '2/1/4/0': form(S5, [sk(0)], []), '2/60/7/3': form(E6, [sk(0)], []) } },
  },
  diy: {
    slots: {
      chess_5a: { tier: 5, goldenId: 'chess_5b', shopLevel: 5 },
      chess_5x: { tier: 5, goldenId: 'chess_5xb' },
      chess_6a: { tier: 6, goldenId: 'chess_6b', shopLevel: 6 },
    },
    prototypes: { 5: ['proto', 'locked', 'halfproto'], 6: ['proto'] },
    locked: {
      5: { proto: { skillIndex: 2, uniEquipId: null }, locked: { skillIndex: 1, uniEquipId: 'ue_x' }, halfproto: { skillIndex: 0, uniEquipId: null } },
      6: { proto: { skillIndex: 2, uniEquipId: 'ue_p6' } },
    },
    ownedPool: ['owned1', 'owned2', 'nomod', 'noform', 'proto', 'bad id'],
    operators: { owned1: { bonds: ['b1', 'b2'] }, proto: { bonds: ['p'] }, locked: { bonds: [] } },
  },
};

const CHESS = {
  chess_5a: { chessId: 'chess_5a', baseId: 'chess_5a', goldenId: 'chess_5b', isGolden: false, tier: 5, isDiy: true, chessType: 'DIY', status: S5, bonds: [], price: 4, sellPrice: 1 },
  chess_5b: { chessId: 'chess_5b', baseId: 'chess_5a', goldenId: 'chess_5b', isGolden: true, tier: 5, isDiy: true, chessType: 'DIY', status: E5, bonds: [], price: 4, sellPrice: 1 },
  chess_5xb: { chessId: 'chess_5xb', baseId: 'chess_5x', goldenId: 'chess_5xb', isGolden: true, tier: 5, isDiy: true, chessType: 'DIY', status: E5, bonds: [] },
  chess_6a: { chessId: 'chess_6a', baseId: 'chess_6a', goldenId: 'chess_6b', isGolden: false, tier: 6, isDiy: true, chessType: 'DIY', status: S5, bonds: [], price: 5, sellPrice: 2 },
  chess_6b: { chessId: 'chess_6b', baseId: 'chess_6a', goldenId: 'chess_6b', isGolden: true, tier: 6, isDiy: true, chessType: 'DIY', status: E6, bonds: [] },
};

const DATA = { chess: CHESS, backups: BACKUPS };
const DATA_NO_DIY = { chess: CHESS, backups: { units: BACKUPS.units } };

const PICK_OWNED = { charId: 'owned1', skillIndex: 2, uniEquipId: 'ue_b' };
const PICK_PROTO = { charId: 'proto', skillIndex: 2, uniEquipId: 'ue_p' };
const PICK_PROTO5 = { charId: 'proto', skillIndex: 2, uniEquipId: null };

const CLEAN = [
  null, [], {}, { chess_5a: PICK_OWNED }, { chess_5a: { charId: 'owned1' } },
  { 'bad id': { charId: 'owned1' }, chess_5a: 'x', chess_6a: { charId: 'bad id' } },
  { chess_5a: { charId: 'owned1', skillIndex: 3.5 } },
  { chess_5a: { charId: 'owned1', skillIndex: -1 } },
  { chess_5a: { charId: 'owned1', skillIndex: 10 } },
  { chess_5a: { charId: 'owned1', skillIndex: 3, uniEquipId: null } },
  { chess_5a: { charId: 'owned1', uniEquipId: 'bad id' } },
  { chess_5a: { charId: '__proto__' }, ['__proto__']: { charId: 'owned1' } },
  Object.fromEntries(Array.from({ length: 10 }, (_, i) => ['slot' + i, { charId: 'c' + i, skillIndex: i % 10 }])),
];
const STORED = [null, {}, { v: 1, picks: { chess_5a: PICK_OWNED } }, { picks: 'x' }, [], { v: 1 }, { v: 1, picks: null }];
const SANITIZE = [
  { picks: { chess_5a: PICK_OWNED, chess_6a: { charId: 'owned1', skillIndex: 1, uniEquipId: null } }, kitted: ['owned1', 'proto'] },
  { picks: { chess_5a: PICK_OWNED, chess_5x: { charId: 'owned2', skillIndex: 0, uniEquipId: null } }, kitted: ['owned1', 'owned2'] },
  { picks: { chess_5a: PICK_PROTO, chess_6a: { charId: 'proto', skillIndex: 2, uniEquipId: 'ue_p6' } }, kitted: ['proto'] },
  { picks: { chess_5a: { charId: 'owned2', skillIndex: 0 }, chess_6a: { charId: 'owned2', skillIndex: 0 } }, kitted: ['owned2'] },
  { picks: { chess_5a: { charId: 'proto', skillIndex: 0 } }, kitted: ['proto'] },
  { picks: { chess_5a: { charId: 'proto', skillIndex: 2 } }, kitted: ['proto'] },
  { picks: { chess_5a: { charId: 'locked', skillIndex: 1, uniEquipId: 'ue_x' } }, kitted: ['locked'] },
  { picks: { chess_5a: { charId: 'owned1', skillIndex: 2, uniEquipId: 'ue_isw' } }, kitted: ['owned1'] },
  { picks: { chess_5a: { charId: 'proto', skillIndex: 2, uniEquipId: null } }, kitted: ['proto'] },
  { picks: { unknown: PICK_OWNED }, kitted: null },
  { picks: { chess_5a: PICK_OWNED }, kitted: [] },
  { picks: { chess_5a: PICK_OWNED }, kitted: null },
];
const CHAR_SLOTS = [['owned1', 'chess_5a'], ['owned1', 'chess_6a'], ['owned2', 'chess_5a'], ['proto', 'chess_5a'], ['proto', 'chess_6a'],
  ['locked', 'chess_5a'], ['locked', 'chess_6a'], ['halfproto', 'chess_5a'], ['noform', 'chess_5a'], ['owned2', 'chess_5x'], ['owned1', 'nope']];
const OPTIONS = [
  { slotId: 'chess_5a', picks: {}, kitted: ['owned1', 'owned2', 'nomod', 'noform', 'proto', 'locked', 'halfproto'] },
  { slotId: 'chess_5a', picks: { chess_5a: PICK_OWNED, chess_6a: { charId: 'owned1', skillIndex: 1, uniEquipId: null } }, kitted: ['owned1', 'owned2', 'proto'] },
  { slotId: 'chess_5a', picks: { chess_6a: { charId: 'owned1', skillIndex: 1, uniEquipId: null } }, kitted: ['owned1', 'owned2', 'proto'] },
  { slotId: 'chess_5a', picks: { chess_5x: { charId: 'proto', skillIndex: 2, uniEquipId: null }, chess_6a: { charId: 'proto', skillIndex: 2, uniEquipId: 'ue_p6' } }, kitted: ['proto'] },
  { slotId: 'chess_6a', picks: {}, kitted: null },
  { slotId: 'nope', picks: {}, kitted: [] },
];
const RECORDS = [
  { slotId: 'chess_5a', pick: PICK_OWNED, elite: false, potential: null },
  { slotId: 'chess_5a', pick: PICK_OWNED, elite: true, potential: null },
  { slotId: 'chess_5b', pick: PICK_OWNED, elite: false, potential: null },
  { slotId: 'chess_6a', pick: PICK_OWNED, elite: false, potential: 3 },
  { slotId: 'chess_6a', pick: PICK_OWNED, elite: false, potential: 6 },
  { slotId: 'chess_5a', pick: PICK_PROTO5, elite: false, potential: null },
  { slotId: 'chess_6a', pick: { charId: 'proto', skillIndex: 2, uniEquipId: 'ue_p6' }, elite: true, potential: null },
  { slotId: 'chess_5a', pick: PICK_PROTO, elite: false, potential: null },
  { slotId: 'chess_5a', pick: { charId: 'owned1', skillIndex: 2, uniEquipId: 'ue_isw' }, elite: false, potential: null },
  { slotId: 'chess_5a', pick: null, elite: false, potential: null },
  { slotId: 'nope', pick: PICK_OWNED, elite: false, potential: null },
];
const SETS = [
  { picks: {}, slotId: 'chess_5a', pick: PICK_OWNED },
  { picks: { chess_5a: PICK_OWNED }, slotId: 'chess_5a', pick: null },
  { picks: { chess_5a: PICK_OWNED }, slotId: 'chess_5a', pick: { charId: 'owned2', skillIndex: 0, uniEquipId: null } },
  { picks: { chess_5a: PICK_OWNED }, slotId: 'bad id', pick: { charId: 'owned1' } },
  { picks: { chess_5a: PICK_OWNED }, slotId: 'chess_6a', pick: { charId: 'bad id' } },
  { picks: null, slotId: 'chess_5a', pick: { charId: 'proto', skillIndex: 2 } },
];
const EXPORTS = [
  { picks: { chess_5a: PICK_OWNED }, now: 0 },
  { picks: { chess_5a: PICK_OWNED, chess_6a: PICK_PROTO }, now: 1700000000123 },
  { picks: null, now: 0 },
];
const IMPORTS = [
  '{"kind":"stronghold.diy","v":1,"picks":{"chess_5a":{"charId":"owned1","skillIndex":2}}}',
  '{"v":1,"picks":{}}',
  { kind: 'stronghold.diy', v: 1, picks: { chess_5a: PICK_OWNED } },
  { v: 2, picks: {} },
  { v: 1.5, picks: {} },
  { kind: 'other', v: 1, picks: {} },
  { kind: '', v: 1, picks: {} },
  { v: 1 },
  { picks: [] },
  '  ',
  'not json',
  'x'.repeat(70000),
  null,
  5,
  [],
];

const outs = {
  pref: M.DIY_PREF,
  version: M.DIY_VERSION,
  kind: M.DIY_EXPORT_KIND,
  maxBytes: M.DIY_IMPORT_MAX_BYTES,
  clean: CLEAN.map((c) => M.cleanPicks(c)),
  parseStored: STORED.map((s) => M.parseStoredDiy(s)),
  toStored: [M.toStoredDiy({ chess_5a: PICK_OWNED }), M.toStoredDiy(null), M.toStoredDiy({ 'bad id': { charId: 'x' } })],
  count: [M.diyCount({ chess_5a: PICK_OWNED }), M.diyCount(null), M.diyCount(CLEAN[12])],
  sanitize: SANITIZE.map((c) => M.sanitizeDiyPicks(c.picks, DATA, c.kitted)),
  sanitizeNoData: [M.sanitizeDiyPicks({ chess_5a: PICK_OWNED }, null, null), M.sanitizeDiyPicks(null, DATA, null)],
  slotList: [M.diySlotList(DATA), M.diySlotList(DATA_NO_DIY), M.diySlotList(null)],
  choices: CHAR_SLOTS.map(([c, s]) => M.pickChoices(c, s, DATA)).concat([M.pickChoices('owned1', 'chess_5a', null)]),
  defaults: CHAR_SLOTS.map(([c, s]) => M.defaultPick(c, s, DATA)),
  options: OPTIONS.map((o) => M.pickOptions(o.slotId, o.picks, DATA, o.kitted)),
  records: RECORDS.map((r) => M.slotRecord(r.slotId, r.pick, DATA, { elite: r.elite, potential: r.potential })),
  sets: SETS.map((s) => M.setPick(s.picks, s.slotId, s.pick)),
  exports: EXPORTS.map((e) => M.exportDiy(e.picks, { now: e.now })),
  serialize: [M.serializeDiy({ chess_5a: PICK_OWNED }, { now: 0 }), M.serializeDiy(null, { now: 0 })],
  imports: IMPORTS.map((i) => M.parseDiyImport(i)),
};

const checks = [{
  name: 'diymodel', out: canon(outs),
  spec: {
    data: DATA, dataNoDiy: DATA_NO_DIY, clean: CLEAN, stored: STORED, sanitize: SANITIZE,
    charSlots: CHAR_SLOTS, options: OPTIONS, records: RECORDS, sets: SETS, exports: EXPORTS,
    imports: IMPORTS, pickOwned: PICK_OWNED, pickProto: PICK_PROTO, pickProto5: PICK_PROTO5,
  },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
