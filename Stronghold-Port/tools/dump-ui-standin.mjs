// tools/dump-ui-standin.mjs
//
// public/js/ui/gameLogic/standIn.js 的纯逻辑对拍。
// 用法：node tools/dump-ui-standin.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/uistandin.dump.json');
const S = await import('../reference/app/public/js/ui/gameLogic/standIn.js');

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

const CHESS = {
  n1: {
    chessId: 'n1', baseId: 'n1', charId: 'char_n1', goldenId: 'g1',
    skill: { index: 0 }, skills: [{ index: 0, isDefault: true }, { index: 1 }],
  },
  g1: {
    chessId: 'g1', baseId: 'n1', charId: 'char_n1', isGolden: true,
    skills: [{ index: 0, isDefault: true }],
    modules: [{ uniEquipId: 'm1', isDefault: true, name: 'M1' }, { uniEquipId: 'm2', name: 'M2' }],
    module: { active: true, id: 'm1' },
  },
  si: {
    chessId: 'si', baseId: 'n1', charId: 'char_z', standInFor: 'char_z', name: '替补X',
    skill: { index: 0 }, skills: [{ index: 0, isDefault: true }],
    stats: { atk: 1, def: 2, maxHp: 3 },
  },
  plain: { chessId: 'plain', baseId: 'plain', charId: 'char_p', skill: { index: 0 } },
  novisible: { chessId: 1 },
};
const getChess = (id) => CHESS[id] ?? null;

const PRIVS = [
  null,
  {},
  { standIns: 'x' },
  { standIns: ['n1', 5] },
  { standIns: ['plain'], loadout: { plain: { skill: 1 } } },
  { standIns: ['n1'], board: [{ id: 'n1_b', standInFor: 'char_z' }], hand: [], temp: [] },
  { board: [{ id: 'n1_b', standInFor: '' }], hand: [{ id: 'x_b', standInFor: 'char_z' }] },
];

const FIELDS = [];
for (const priv of PRIVS) for (const id of ['n1', 'g1', 'si', 'plain', 'novisible', null]) {
  FIELDS.push({ priv, id });
}
const FIELD_OUT = FIELDS.map((c) => S.fieldsStandIn(c.priv, c.id ? CHESS[c.id] : null));
const IDS_OUT = PRIVS.map((p) => S.standInIds(p));

const BACKUPS = { units: { char_z: { name: 'Z', code: 'cz' } } };
const OF_CASES = [
  { id: 'si', backups: BACKUPS },
  { id: 'si', backups: null },
  { id: 'n1', backups: BACKUPS },
  { id: 'plain', backups: BACKUPS },
  { id: 'n1', backups: null },
  { id: null, backups: BACKUPS },
];
const OF_OUT = OF_CASES.map((c) => S.standInOf(c.id ? CHESS[c.id] : null, c.backups));

const OWN_OUT = PRIVS.map((p) => S.ownStandIn(CHESS.n1, p, BACKUPS));
const CARD_OUT = [
  { id: 'n1', priv: PRIVS[3], unit: null, backups: BACKUPS },
  { id: 'n1', priv: PRIVS[3], unit: { standInFor: 'char_z' }, backups: BACKUPS },
  { id: 'n1', priv: PRIVS[3], unit: { standInFor: '' }, backups: BACKUPS },
  { id: 'si', priv: null, unit: { standInFor: 'char_z' }, backups: BACKUPS },
].map((c) => S.cardStandIn(CHESS[c.id], { priv: c.priv, unit: c.unit, backups: c.backups }));

const MEMBER_OUT = [
  { priv: PRIVS[4], id: 'n1' },
  { priv: PRIVS[5], id: 'n1' },
  { priv: PRIVS[6], id: 'n1' },
  { priv: PRIVS[6], id: 'plain' },
  { priv: null, id: 'n1' },
  { priv: PRIVS[4], id: null },
].map((c) => S.memberStandIn(c.priv, c.id ? CHESS[c.id] : null, BACKUPS, getChess));

const GETTER_OUT = ['n1', 'si', 'missing', null].map((id) => {
  const got = S.standInGetter(getChess, BACKUPS)(id);
  return got === null || got === undefined ? null : got;
});

const STANDIN_LOADOUT_OUT = [
  { id: 'si', backups: BACKUPS },
  { id: 'n1', backups: BACKUPS },
  { id: null, backups: BACKUPS },
];
const STANDIN_LOADOUT_IN = STANDIN_LOADOUT_OUT;
const STANDIN_LOADOUT_VALUES = STANDIN_LOADOUT_OUT.map((c) => S.standInLoadout(c.id ? CHESS[c.id] : null, getChess, c.backups));

const DEPLOYED = [
  { id: 'n1', priv: PRIVS[3], backups: BACKUPS },
  { id: 'n1', priv: PRIVS[4], backups: BACKUPS },
  { id: 'si', priv: null, backups: BACKUPS },
  { id: 'plain', priv: PRIVS[4], backups: BACKUPS },
  { id: null, priv: PRIVS[4], backups: BACKUPS },
];
const DEPLOYED_OUT = DEPLOYED.map((c) => S.deployedRecord(c.id ? CHESS[c.id] : null, c.priv, getChess, c.backups));
const MODULE_OUT = [
  { id: 'n1', priv: PRIVS[4], backups: BACKUPS },
  { id: 'g1', priv: PRIVS[3], backups: BACKUPS },
  { id: 'si', priv: null, backups: BACKUPS },
  { id: 'plain', priv: null, backups: BACKUPS },
  { id: null, priv: null, backups: BACKUPS },
].map((c) => S.deployedModuleId(c.id ? CHESS[c.id] : null, c.priv, getChess, c.backups));

const outs = {
  ids: IDS_OUT,
  fields: FIELD_OUT,
  of: OF_OUT,
  own: OWN_OUT,
  card: CARD_OUT,
  member: MEMBER_OUT,
  getter: GETTER_OUT,
  standInLoadout: STANDIN_LOADOUT_VALUES,
  deployed: DEPLOYED_OUT,
  moduleId: MODULE_OUT,
  label: [CHESS.si, CHESS.n1, null].map((r) => S.standInLabel(r)),
  forText: ['银灰', '', null].map((n) => S.standInForText(n)),
  tip: [[CHESS.si, '银灰'], [CHESS.si, null], [CHESS.n1, '银灰'], [null, 'x']].map(([r, n]) => S.standInTip(r, n)),
};

const checks = [{
  name: 'uistandin', out: canon(outs),
  spec: { chess: CHESS, privs: PRIVS, backups: BACKUPS, fields: FIELDS, ofCases: OF_CASES, cardCases: [
    { id: 'n1', priv: 3, unit: null },
    { id: 'n1', priv: 3, unit: { standInFor: 'char_z' } },
    { id: 'n1', priv: 3, unit: { standInFor: '' } },
    { id: 'si', priv: null, unit: { standInFor: 'char_z' } },
  ], memberCases: [
    { priv: 4, id: 'n1' }, { priv: 5, id: 'n1' }, { priv: 6, id: 'n1' },
    { priv: 6, id: 'plain' }, { priv: null, id: 'n1' }, { priv: 4, id: null },
  ], getterIds: ['n1', 'si', 'missing', null], loadoutCases: STANDIN_LOADOUT_IN, deployedCases: DEPLOYED, moduleCases: [
    { id: 'n1', priv: 4 }, { id: 'g1', priv: 3 }, { id: 'si', priv: null },
    { id: 'plain', priv: null }, { id: null, priv: null },
  ], labelIds: ['si', 'n1', null], forNames: ['银灰', '', null], tipCases: [
    { id: 'si', name: '银灰' }, { id: 'si', name: null }, { id: 'n1', name: '银灰' }, { id: null, name: 'x' },
  ] },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
