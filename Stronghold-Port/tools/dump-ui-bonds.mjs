// tools/dump-ui-bonds.mjs
//
// public/js/ui/gameLogic/bonds.js 的纯逻辑对拍（0.4：无全局 morphPairing、无特质授予）。
// 用法：node tools/dump-ui-bonds.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { pathToFileURL } from 'node:url';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/uibonds.dump.json');
const B = await import(pathToFileURL(resolve(ROOT, '..', '..', '上游', 'v0.4.2',
  'public/js/ui/gameLogic/bonds.js')).href);

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (v instanceof Map) return canon([...v.entries()]);
  if (v instanceof Set) return canon([...v]);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const BONDS = [
  { bondId: 'b1', name: '一', isCore: true, visibleMembers: ['a1', 'a1_b', 'h1'] },
  { bondId: 'b2', name: '二', visibleMembers: [] },
  { bondId: 'b3' },
  { bondId: 'b4', name: '' },
];
const CHESS = {
  a1: { name: '一号', tier: 1, bonds: ['b1'], baseId: 'a1' },
  a1_b: { name: '一号·进阶', tier: 2, bonds: ['b1', 'b2'], baseId: 'a1' },
  g1: { name: '授予', tier: 2, bonds: [] },
  h1: { name: '调和', tier: 3, bonds: ['maniShip'] },
  h1_b: { name: '调和·进阶', tier: 4, bonds: ['maniShip'], baseId: 'h1' },
  slotV: { isDiy: true, diyFor: 'slotV', name: '自选甲', tier: 1, bonds: ['b1'], isGolden: false },
  slotEmpty: { isDiy: true, diyFor: 'slotEmpty', name: '自选乙', tier: 2, bonds: ['b2'], isGolden: false },
  goldenSlot: { isDiy: true, diyFor: 'goldenSlot', name: '自选丙', tier: 3, bonds: ['b1'], isGolden: true },
};
const ITEMS = {
  morph: { id: 'morph', canGiveBond: true, name: '变形同构体', tier: 1 },
  giver: { id: 'giver', giveBondId: 'b1', name: '授予件', tier: 2, baseId: 'giverfam' },
  giver2: { id: 'giver2', giveBondId: 'b1', name: '授予件', tier: 1, baseId: 'giverfam' },
  other: { id: 'other', giveBondId: 'b3', name: '别的', tier: 3 },
};
const PRIV = {
  board: [
    { kind: 'chess', id: 'a1' },
    { kind: 'chess', id: 'g1', items: ['morph', 'giver'] },
    { kind: 'chess', id: 'h1' },
    { kind: 'chess', id: 'slotV', diy: { charId: 'op1' } },
    { kind: 'enemy', id: 'zz' },
  ],
  hand: [
    { kind: 'chess', id: 'a1_b' },
    { kind: 'chess', id: 'g1', items: ['morph', 'giver'] },
  ],
  temp: [{ kind: 'chess', id: 'h1_b' }],
  diy: { slotV: { charId: 'op1' }, slotEmpty: { charId: 'op2' } },
  diyBanned: ['slotEmpty'],
};
const getChess = (id) => CHESS[id] || null;
const getItem = (id) => ITEMS[id] || null;
const getBond = (id) => BONDS.find((b) => b.bondId === id) || null;

const SORT = [
  { bondId: 'x1', active: true, layers: 1, count: 2, tier: 1 },
  { bondId: 'x2', layers: 3, count: 1, tier: 2 },
  { bondId: 'x3', active: true, layers: 1, count: 2, tier: 2 },
  { bondId: 'b2', layers: 1, count: 2, tier: 1 },
  { bondId: 'b1', layers: 1, count: 2, tier: 1 },
  { bondId: 'x4', off: true, layers: 9 },
  { bondId: 'x5', count: 'x' },
  { bondId: '' },
  { bondId: 5 },
  null,
];
const TIERS = [
  [0, [1, 2, 3], null], [2, [1, 2, 3], null], [3, [1, 2, 3], null], [4, [1, 2, 3], 2],
  ['x', [1, 2], null], [2, null, null], [2, [1, 2, 3], 'x'],
];
const NEXT = [[0, [1, 2, 3]], [1, [1, 2, 3]], [2, [1, 2, 3]], [4, [1, 2, 3]], [0, null]];

const outs = {
  sort: B.sortBonds(SORT, getBond).map((b) => b.bondId),
  tiers: TIERS.map(([c, th, mx]) => B.bondTier(c, th, mx)),
  next: NEXT.map(([c, th]) => B.nextThreshold(c, th)),
  grantedDefault: B.grantedBonds(['morph', 'giver', 'other'], getItem),
  grantedPlus: B.grantedBonds(['morph', 'giver', 'giver2'], getItem, 'plus'),
  grantedNull: B.grantedBonds(null, getItem),
  piece: [
    B.pieceBondIds(CHESS.a1, [], getItem),
    B.pieceBondIds(CHESS.g1, ['morph', 'giver'], getItem),
    B.pieceBondIds(CHESS.g1, ['morph', 'giver'], getItem, 'plus'),
    B.pieceBondIds(CHESS.a1, [], getItem, 'plus'),
  ],
  removed: [B.removedBondSet ? B.removedBondSet({ removedBonds: ['b1', 'b2', 'b1', 5, ''] }) : [], []],
  pairings: B.morphPairings(Object.values(ITEMS), BONDS, { off: new Set(['b3']), carried: ['morph', 'giver'] }),
  pairingsBare: B.morphPairings(null, null),
  harmony: [B.harmonyMembers(PRIV, getChess), B.harmonyMembers(null, getChess)],
  members: B.bondMembers(BONDS[0], PRIV, new Set(['h1']), getChess, getItem, null, 'official'),
  membersEmpty: B.bondMembers(BONDS[1], PRIV, [], getChess, getItem, null, 'official'),
  head: [
    B.memberHeadCount(B.bondMembers(BONDS[0], PRIV, [], getChess, getItem)),
    B.memberHeadCount(B.bondMembers(BONDS[0], PRIV, [], getChess, getItem), true),
    B.memberHeadCount(null, true),
  ],
  bannedPer: [...B.bannedPerBond(BONDS, ['a1', 'h1'])],
  disabled: [
    (() => { const r = B.disabledBondSets({ removedBonds: ['b2'], drawnDisabledBonds: ['b1', 'b2', 'b9'] }, ['b3']); return { drawn: [...r.drawn], off: [...r.off] }; })(),
    (() => { const r = B.disabledBondSets({ disabledBonds: ['b1'] }); return { drawn: [...r.drawn], off: [...r.off] }; })(),
    (() => { const r = B.disabledBondSets(null); return { drawn: [...r.drawn], off: [...r.off] }; })(),
  ],
  tips: [
    B.briefingBondTip('甲', 'off', 0), B.briefingBondTip('甲', 'drawn', 0),
    B.briefingBondTip('甲', 'drawn', 2), B.briefingBondTip('甲', null, 1), B.briefingBondTip('甲', null, 0),
    B.briefingBondTip('甲', 'off', 0, true), B.briefingBondTip('甲', 'drawn', 2, true),
  ],
  modeOff: [...B.modeOffBonds({ inactiveBondIds: ['b1', 'b2', 5, ''] })],
  bandOff: [B.bandOffBonds({ bondIds: ['b1', 'b2', 'b3'] }, new Set(['b1', 'b3'])), B.bandOffBonds({ bondIds: ['b1'] }, new Set())],
  bandLine: [B.bandOffLine(['一', '二']), B.bandOffLine(['']), B.bandOffLine(null)],
};
const checks = [{
  name: 'uibonds', out: canon(outs),
  spec: { bonds: BONDS, chess: CHESS, items: ITEMS, priv: PRIV, sort: SORT, tiers: TIERS, next: NEXT },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
