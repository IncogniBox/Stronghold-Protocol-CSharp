// mods-src/stardust-1/reunion-bond.mjs
// 新增联合盟约「整合运动」（reunionShip）：
//   2 人：在场干员每累计造成10次伤害，使自身已激活盟约的临时层数+2
//   3 人：在场干员击倒敌人时，使自身已激活盟约的临时层数转化1层为固定层数
// 成员：塔露拉 / W / 泥岩（只记基础形态 _a）。
// 用法：node mods-src/stardust-1/reunion-bond.mjs
import { readFileSync, writeFileSync, copyFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const BONDS = join(VDIR, 'bonds.json');
const EFFECTS = join(VDIR, 'effects.json');
const ASSETS = join(APP, 'data', 'assets.json');
const MOD_BOND = join('D:/Stronghold-Protocol/工作区/Stronghold-Port', 'mods-src', 'stardust-1', 'bonds', 'reunion.json');
const CHESS = join(VDIR, 'chess.json');
const ICON_SRC = 'c:/Users/7pro/.trae-cn/attachments/23610e4c-a497-43b8-91d5-4a3754eb15eb_7aabb8d4-bab7-44ca-a161-1f570ac36c2e_reunion.png';
const ICON_DST = join(APP, 'public', 'assets', 'bond', 'reunion.png');

const ID = 'reunionShip';
const MEMBERS = [
  'chess_char_6_16_a', // 塔露拉
  'chess_char_4_17_a', // W
  'chess_x_stardust_311mudrok_a', // 泥岩
];

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const write = (p, v) => writeFileSync(p, JSON.stringify(v));

const BB = {
  dmg_hit_cnt: 10,
  temp_stack_add: 2,
  range_min_cnt: 3,
  convert_stack_cnt: 1,
};

const DESC = '在场干员每累计造成10次伤害，使自身已激活盟约的临时层数+2\n<在场3名不同【整合运动】干员>在场干员击倒敌人时，使自身已激活盟约的临时层数转化1层为固定层数';
const DESC_RAW = '在场干员每累计造成<@ba.vup>{0:0.#}</>次伤害，使自身已激活盟约的临时层数<@ba.vup>+{1:0.#}</>\n<在场<@ba.vup>3</>名不同【整合运动】干员>在场干员击倒敌人时，使自身已激活盟约的临时层数转化<@ba.vup>{2:0.#}</>层为固定层数';

const bond = {
  bondId: ID,
  name: '整合运动',
  identifier: 36,
  isCore: true,
  bondCategory: 'UNION',
  bondType: 'SEASON',
  bondOrder: 2,
  powerIdList: ['reunion'],
  iconId: 'icon_reunionShip',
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
  effectId: 'bondeffect_reunionship',
  effectName: '整合运动',
  effectDesc: DESC,
  effectDescRaw: DESC_RAW,
  effectDescParams: [
    { index: 0, format: '0.#', base: 'dmg_hit_cnt' },
    { index: 1, format: '0.#', base: 'temp_stack_add' },
    { index: 2, format: '0.#', base: 'convert_stack_cnt' },
  ],
  bb: { ...BB },
  bbStr: { key: 'stardust_bond_eff_reunionship' },
  buffs: [{ key: 'env_gbuff_new', bb: { ...BB }, bbStr: { key: 'stardust_bond_eff_reunionship' } }],
  baseParams: [],
  perStackParams: [],
  members: MEMBERS.slice(),
  visibleMembers: MEMBERS.slice(),
};

const effect = {
  effectId: 'bondeffect_reunionship',
  effectType: 'BOND',
  name: '整合运动',
  desc: DESC,
  descRaw: DESC_RAW,
  phaseType: 'PEOPLE_COUNT',
  phaseCounts: [2, 3],
  counterType: 'NONE',
  continuedRound: -1,
  decoIconId: null,
  enemyPrice: 0,
  buffs: [{ key: 'env_gbuff_new', countType: 'NONE', bb: { ...BB }, bbStr: { key: 'stardust_bond_eff_reunionship' } }],
  params: { ...BB },
};

const bonds = read(BONDS);
bonds[ID] = bond;

const effects = read(EFFECTS);
effects.bondeffect_reunionship = effect;

const assets = read(ASSETS);
assets.bonds = assets.bonds || {};
assets.bonds[ID] = '/assets/bond/reunion.png';

// 给这些干员的两个形态打上盟约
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
write(MOD_BOND, { id: ID, iconFile: 'reunion.png', members: { mode: 'explicit', ids: MEMBERS }, bond, effect });
console.log(`${ID} → UNION，成员 ${MEMBERS.length} 人；icon → ${ICON_DST}`);
