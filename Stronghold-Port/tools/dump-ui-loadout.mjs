// tools/dump-ui-loadout.mjs
//
// public/js/ui/gameLogic/loadout.js + shared/protocol.js 中与配置相关的纯逻辑对拍。
// 用法：node tools/dump-ui-loadout.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/uiloadout.dump.json');
const P = await import('../reference/app/shared/protocol.js');
const L = await import('../reference/app/public/js/ui/gameLogic/loadout.js');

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

const EFFECTS = {
  aceffect_char_2: { buffs: [{ key: 'char_attribute_mul', bb: { atk: 1.1, def: 1.05, max_hp: 1.2 } }] },
  aceffect_char_1: { buffs: [{ key: 'char_attribute_mul', bb: { atk: 2, def: 2, max_hp: 2 } }] },
};

const CHESS = {
  n1: {
    chessId: 'n1', baseId: 'n1', charId: 'char_n1', goldenId: 'g1',
    skill: { index: 0, name: 'S0' },
    skills: [{ index: 0, name: 'S0', isDefault: true }, { index: 1, name: 'S1' }],
    stats: { atk: 100, def: 50, maxHp: 1000 },
  },
  g1: {
    chessId: 'g1', baseId: 'n1', charId: 'char_n1', isGolden: true,
    skills: [{ index: 0, name: 'S0', isDefault: true }, { index: 2, name: 'S2' }],
    modules: [
      { uniEquipId: 'm1', isDefault: true, name: 'M1', typeName: 'T1' },
      { uniEquipId: 'm2', name: 'M2', typeName: 'T2' },
    ],
    module: { active: true, id: 'm1' },
    statsBase: { atk: 200, def: 80, maxHp: 2000 },
    modulesAttr: { m2: { atk: 30 } },
  },
  n2: { chessId: 'n2', baseId: 'n2', charId: 'char_n2', skill: { index: 2, name: 'S2' } },
  g2: { chessId: 'g2', baseId: 'n2', isGolden: true, module: { active: true, id: 'x1', name: 'X1', type: 'TX' } },
  g3: { chessId: 'g3', baseId: 'n3', isGolden: true },
  n4: { chessId: 'n4', baseId: 'n4', skills: [] },
};
const getChess = (id) => CHESS[id] ?? null;

const OPT_CASES = [
  ['n1', 'g1'], ['n2', null], ['n1', 'g3'], [null, null], ['n1', 'g2'], ['n4', null],
];
const OPT_OUT = OPT_CASES.map(([b, g]) => P.loadoutOptions(b ? CHESS[b] : null, g ? CHESS[g] : null));

const RES_CASES = [
  { lo: { n1: { skill: 1, module: 'm2' } }, id: 'n1' },
  { lo: { n1: { skill: 1, module: 'm2' } }, id: 'g1' },
  { lo: { n1: { skill: 9, module: 'zzz' } }, id: 'g1' },
  { lo: null, id: 'g2' },
  { lo: { n2: { module: 'x1' } }, id: 'g2' },
  { lo: { n1: { module: 'none' } }, id: 'g3' },
  { lo: {}, id: 'n2' },
  { lo: { n1: { skill: '1' } }, id: 'n1' },
];
const RES_OUT = RES_CASES.map((c) => P.resolveLoadout(c.lo, CHESS[c.id], getChess));

const LOADOUT_CASES = [
  { id: 'n1', lo: null, opts: null },
  { id: 'n1', lo: { n1: { skill: 1 } }, opts: null },
  { id: 'g1', lo: { n1: { skill: 2, module: 'm2' } }, opts: null },
  { id: 'g1', lo: { n1: { module: 'none' } }, opts: null },
  { id: 'g1', lo: null, opts: null },
  { id: 'g3', lo: null, opts: null },
  { id: 'n1', lo: null, opts: { ops: { char_n1: { potential: 3, cultivate: 2 } }, effects: EFFECTS } },
  { id: 'n1', lo: null, opts: { cultivation: { potential: 4, cultivate: 1 }, effects: EFFECTS } },
  { id: 'g1', lo: null, opts: { cultivation: null } },
  { id: 'n2', lo: null, opts: null },
  { id: 'n4', lo: null, opts: null },
  { id: null, lo: null, opts: null },
];
const LOADOUT_OUT = LOADOUT_CASES.map((c) => L.chessLoadout(c.id ? CHESS[c.id] : null, c.lo, getChess, c.opts ?? {}));

const UNIT_CULT_CASES = [
  null, {}, { potential: 3 }, { cultivate: 2 }, { potential: 6, cultivate: 3 }, { potential: 3, cultivate: 2 },
  { potential: 9, cultivate: 9 },
];
const UNIT_LO_CASES = [
  { id: 'n1', unit: { skillIndex: 1, moduleId: 'm2' } },
  { id: 'g1', unit: { skillIndex: 1, moduleId: 'm2' } },
  { id: 'n1', unit: { skillIndex: -1, moduleId: 'm2' } },
  { id: 'n1', unit: { skillIndex: 1.5 } },
  { id: 'n1', unit: {} },
  { id: 'n4', unit: { skillIndex: 0 } },
  { id: null, unit: { skillIndex: 0 } },
  { id: 'n1', unit: null },
];
const UNIT_LO_OUT = UNIT_LO_CASES.map((c) => L.unitLoadout(c.id ? CHESS[c.id] : null, c.unit));

const TOKEN_CASES = [
  { token: { variants: { x_a: 'VA', b: 'VB' } }, owner: 'x_b' },
  { token: { variants: { x_a: 'VA', b: 'VB' } }, owner: 'b' },
  { token: { variants: { x_a: 'VA', b: 'VB' } }, owner: 'zzz' },
  { token: { variants: { x_a: 'VA' } }, owner: null },
  { token: { variants: {} }, owner: 'a' },
  { token: null, owner: 'a' },
  { token: {}, owner: 'a' },
];
const TOKEN_OUT = TOKEN_CASES.map((c) => L.tokenVariantFor(c.token, c.owner));

const outs = {
  MODULE_NONE: P.MODULE_NONE,
  options: OPT_OUT,
  resolve: RES_OUT,
  loadouts: LOADOUT_OUT,
  unitCult: UNIT_CULT_CASES.map((u) => L.unitCultivation(u)),
  unitLoadout: UNIT_LO_OUT,
  tokens: TOKEN_OUT,
};

const checks = [{
  name: 'uiloadout', out: canon(outs),
  spec: {
    chess: CHESS, effects: EFFECTS,
    optCases: OPT_CASES, resCases: RES_CASES, loadoutCases: LOADOUT_CASES,
    unitCultCases: UNIT_CULT_CASES, unitLoCases: UNIT_LO_CASES, tokenCases: TOKEN_CASES,
  },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
