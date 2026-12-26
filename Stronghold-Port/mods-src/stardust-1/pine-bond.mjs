// mods-src/stardust-1/pine-bond.mjs
// 新增联合盟约「红松林」（pineShip）：
//   2 人：【红松林】干员攻击力 +（15 + 0.5×层数）%
//   3 人：【红松林】干员攻击速度 +（30 + 1×层数），攻击无视目标（20 + 0.5×层数）% 防御力
// 成员：焰尾 / 野鬃 / 远牙（当前版本里存在的红松骑士团成员；基础与精锐形态都打上盟约）。
// 图标暂复用卡西米尔（复制为 pine.png，后续可替换）。
// 用法：node mods-src/stardust-1/pine-bond.mjs
import { readFileSync, writeFileSync, copyFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const BONDS = join(VDIR, 'bonds.json');
const EFFECTS = join(VDIR, 'effects.json');
const ASSETS = join(APP, 'data', 'assets.json');
const CHESS = join(VDIR, 'chess.json');
const MOD_BOND = join('D:/Stronghold-Protocol/工作区/Stronghold-Port', 'mods-src', 'stardust-1', 'bonds', 'pine.json');
const ICON_SRC = join(APP, 'public', 'assets', 'bond', 'kazimierzShip.png');
const ICON_DST = join(APP, 'public', 'assets', 'bond', 'pine.png');

const ID = 'pineShip';
const MEMBERS = [
  'chess_char_5_24_a', // 焰尾
  'chess_char_1_04_a', // 野鬃
  'chess_char_4_12_a', // 远牙
];

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const write = (p, v) => writeFileSync(p, JSON.stringify(v));

const BB = {
  atk_base: 0.15,
  atk_per_stack: 0.005,
  aspd_base: 30,
  aspd_per_stack: 1,
  def_pen_base: 0.2,
  def_pen_per_stack: 0.005,
};

const DESC = '<在场2名不同【红松林】干员>【红松林】干员攻击力+15%\n<在场3名不同【红松林】干员>【红松林】干员攻击速度+30，攻击无视目标20%防御力';
const DESC_RAW = '<在场<@ba.vup>2</>名不同【红松林】干员>【红松林】干员攻击力<@ba.vup>+{0:0.#%}</>\n<在场<@ba.vup>3</>名不同【红松林】干员>【红松林】干员攻击速度<@ba.vup>+{1:0.#}</>，攻击无视目标<@ba.vup>{2:0.#%}</>防御力';

const bond = {
  bondId: ID,
  name: '红松林',
  identifier: 42,
  isCore: true,
  bondCategory: 'UNION',
  bondType: 'SEASON',
  bondOrder: 2,
  powerIdList: ['pine'],
  iconId: 'icon_pineShip',
  activeCount: 2,
  thresholds: [2, 3],
  maxCount: null,
  thresholdTemplate: 'count_threshold_upward',
  countMode: 'BOARD',
  countsHand: false,
  countsGoldenOnly: false,
  activeType: 'BATTLE',
  isActiveInDeck: false,
  noStack: false,
  weight: 10,
  maxInactiveBondCount: -1,
  layerMilestones: [],
  phaseType: 'PEOPLE_COUNT',
  phaseCounts: [2, 3],
  desc: DESC,
  descRaw: DESC_RAW,
  effectId: 'bondeffect_pineship',
  effectName: '红松林',
  effectDesc: DESC,
  effectDescRaw: DESC_RAW,
  effectDescParams: [
    { index: 0, format: '0.#%', base: 'atk_base', perStack: 'atk_per_stack' },
    { index: 1, format: '0.#', base: 'aspd_base', perStack: 'aspd_per_stack' },
    { index: 2, format: '0.#%', base: 'def_pen_base', perStack: 'def_pen_per_stack' },
  ],
  bb: { ...BB },
  bbStr: { key: 'stardust_bond_eff_pineship' },
  buffs: [{ key: 'env_gbuff_new', bb: { ...BB }, bbStr: { key: 'stardust_bond_eff_pineship' } }],
  baseParams: [],
  perStackParams: [],
  members: MEMBERS.slice(),
  visibleMembers: MEMBERS.slice(),
};

const effect = {
  effectId: 'bondeffect_pineship',
  effectType: 'BOND',
  name: '红松林',
  desc: DESC,
  descRaw: DESC_RAW,
  phaseType: 'PEOPLE_COUNT',
  phaseCounts: [2, 3],
  counterType: 'NONE',
  continuedRound: -1,
  decoIconId: null,
  enemyPrice: 0,
  buffs: [{ key: 'env_gbuff_new', countType: 'NONE', bb: { ...BB }, bbStr: { key: 'stardust_bond_eff_pineship' } }],
  params: { ...BB },
};

const bonds = read(BONDS);
bonds[ID] = bond;

const effects = read(EFFECTS);
effects.bondeffect_pineship = effect;

const assets = read(ASSETS);
assets.bonds = assets.bonds || {};
assets.bonds[ID] = '/assets/bond/pine.png';

const chess = read(CHESS);
for (const baseId of MEMBERS) {
  for (const id of [baseId, baseId.replace(/_a$/, '_b')]) {
    const rec = chess[id];
    if (!rec) { console.log(`! 缺棋子 ${id}`); continue; }
    const list = Array.isArray(rec.bonds) ? rec.bonds : (rec.bonds = []);
    if (!list.includes(ID)) list.push(ID);
  }
}

copyFileSync(ICON_SRC, ICON_DST);

write(BONDS, bonds);
write(CHESS, chess);
write(EFFECTS, effects);
write(ASSETS, assets);
write(MOD_BOND, { id: ID, iconFile: 'pine.png', members: { mode: 'explicit', ids: MEMBERS }, bond, effect });
console.log(`${ID} → UNION，成员 ${MEMBERS.length} 人；icon → ${ICON_DST}`);
