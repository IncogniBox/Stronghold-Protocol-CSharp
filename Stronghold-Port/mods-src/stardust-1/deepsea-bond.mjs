// mods-src/stardust-1/deepsea-bond.mjs
// 新增联合盟约「深海猎人」（deepseaShip）：
//   2 人：【深海猎人】干员对敌人首次造成的伤害时使其成为“猎物”（受到的伤害+(10+0.1×层数)%，持续(10+0.2×层数)秒）
//   3 人：【深海猎人】干员的攻击范围若与其它【深海猎人】干员原本攻击范围重合，则将其视作自身攻击范围的延伸
// 成员：幽灵鲨 / 安哲拉 / 斯卡蒂 / 归溟幽灵鲨 / 歌蕾蒂娅 / 乌尔比安 / 浊心斯卡蒂（只记基础形态 _a）。
// 用法：node mods-src/stardust-1/deepsea-bond.mjs
import { readFileSync, writeFileSync, copyFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const BONDS = join(VDIR, 'bonds.json');
const EFFECTS = join(VDIR, 'effects.json');
const ASSETS = join(APP, 'data', 'assets.json');
const MOD_BOND = join('D:/Stronghold-Protocol/工作区/Stronghold-Port', 'mods-src', 'stardust-1', 'bonds', 'deepsea.json');
const CHESS = join(VDIR, 'chess.json');
const ICON_SRC = 'c:/Users/7pro/.trae-cn/attachments/6571ea2b-1170-46c4-86a0-3570dfb8fa39_1e94fc22-6fd7-4f51-b5b7-0be423512c2b_deepsea-hunter.png';
const ICON_DST = join(APP, 'public', 'assets', 'bond', 'deepsea.png');

const ID = 'deepseaShip';
const MEMBERS = [
  'chess_char_1_03_a', // 幽灵鲨
  'chess_char_2_23_a', // 安哲拉
  'chess_char_3_11_a', // 斯卡蒂
  'chess_char_4_10_a', // 归溟幽灵鲨
  'chess_char_5_09_a', // 歌蕾蒂娅
  'chess_char_5_10_a', // 乌尔比安
  'chess_char_6_03_a', // 浊心斯卡蒂
];

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const write = (p, v) => writeFileSync(p, JSON.stringify(v));

const BB = {
  hunt_dmg_base: 0.1,
  hunt_dmg_per_stack: 0.001,
  hunt_dur_base: 10,
  hunt_dur_per_stack: 0.2,
  range_min_cnt: 3,
};

const DESC = '【深海猎人】干员对敌人首次造成的伤害时使其成为“猎物”（受到的伤害+10%，持续10秒）\n<在场3名不同【深海猎人】干员>【深海猎人】干员的攻击范围若与其它【深海猎人】干员原本攻击范围重合，则将其视作自身攻击范围的延伸';
const DESC_RAW = '【深海猎人】干员对敌人首次造成的伤害时使其成为“猎物”（受到的伤害<@ba.vup>+{0:0.#%}</>，持续<@ba.vup>{1:0.#}</>秒）\n<在场<@ba.vup>3</>名不同【深海猎人】干员>【深海猎人】干员的攻击范围若与其它【深海猎人】干员原本攻击范围重合，则将其视作自身攻击范围的<@ba.vup>延伸</>';

const bond = {
  bondId: ID,
  name: '深海猎人',
  identifier: 35,
  isCore: true,
  bondCategory: 'UNION',
  bondType: 'SEASON',
  bondOrder: 2,
  powerIdList: ['deepsea'],
  iconId: 'icon_deepseaShip',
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
  effectId: 'bondeffect_deepseaship',
  effectName: '深海猎人',
  effectDesc: DESC,
  effectDescRaw: DESC_RAW,
  effectDescParams: [
    { index: 0, format: '0.#%', base: 'hunt_dmg_base', perStack: 'hunt_dmg_per_stack' },
    { index: 1, format: '0.#', base: 'hunt_dur_base', perStack: 'hunt_dur_per_stack' },
  ],
  bb: { ...BB },
  bbStr: { key: 'stardust_bond_eff_deepseaship' },
  buffs: [{ key: 'env_gbuff_new', bb: { ...BB }, bbStr: { key: 'stardust_bond_eff_deepseaship' } }],
  baseParams: [],
  perStackParams: [],
  members: MEMBERS.slice(),
  visibleMembers: MEMBERS.slice(),
};

const effect = {
  effectId: 'bondeffect_deepseaship',
  effectType: 'BOND',
  name: '深海猎人',
  desc: DESC,
  descRaw: DESC_RAW,
  phaseType: 'PEOPLE_COUNT',
  phaseCounts: [2, 3],
  counterType: 'NONE',
  continuedRound: -1,
  decoIconId: null,
  enemyPrice: 0,
  buffs: [{ key: 'env_gbuff_new', countType: 'NONE', bb: { ...BB }, bbStr: { key: 'stardust_bond_eff_deepseaship' } }],
  params: { ...BB },
};

const bonds = read(BONDS);
bonds[ID] = bond;

const effects = read(EFFECTS);
effects.bondeffect_deepseaship = effect;

const assets = read(ASSETS);
assets.bonds = assets.bonds || {};
assets.bonds[ID] = '/assets/bond/deepsea.png';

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
write(MOD_BOND, { id: ID, iconFile: 'deepsea.png', members: { mode: 'explicit', ids: MEMBERS }, bond, effect });
console.log(`${ID} → UNION，成员 ${MEMBERS.length} 人；icon → ${ICON_DST}`);
