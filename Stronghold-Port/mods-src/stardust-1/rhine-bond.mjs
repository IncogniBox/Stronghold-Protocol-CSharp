// mods-src/stardust-1/rhine-bond.mjs
// 新增联合盟约「莱茵生命」（rhineShip）：
//   2 人：【莱茵生命】干员及周围四格干员受到的伤害-(10+0.1×层数)%
//   3 人：<在场3名不同【莱茵生命】干员>【莱茵生命】干员造成伤害与治疗时记录该数值的(5+0.1×层数)%，
//         每25秒对全场敌人造成一次等同于记录数值的真实伤害并重置记录数值
// 成员：塞雷娅 / 淬羽赫默 / 缪尔赛思 / 霍尔海雅 / 娜斯提（只记基础形态 _a）。
// 用法：node mods-src/stardust-1/rhine-bond.mjs
import { readFileSync, writeFileSync, copyFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const BONDS = join(VDIR, 'bonds.json');
const EFFECTS = join(VDIR, 'effects.json');
const ASSETS = join(APP, 'data', 'assets.json');
const MOD_BOND = join('D:/Stronghold-Protocol/工作区/Stronghold-Port', 'mods-src', 'stardust-1', 'bonds', 'rhine.json');
const CHESS = join(VDIR, 'chess.json');
const ICON_SRC = 'c:/Users/7pro/.trae-cn/attachments/bf95897d-557b-4785-b1b1-4e85aa873667_bda799b8-0133-4bcd-be53-022a172aab25_rhine.png';
const ICON_DST = join(APP, 'public', 'assets', 'bond', 'rhine.png');

const ID = 'rhineShip';
const MEMBERS = [
  'chess_char_5_17_a', // 塞雷娅
  'chess_char_4_20_a', // 淬羽赫默
  'chess_char_6_19_a', // 缪尔赛思
  'chess_char_4_18_a', // 霍尔海雅
  'chess_x_stardust_4212nasti_a', // 娜斯提
];

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const write = (p, v) => writeFileSync(p, JSON.stringify(v));

const BB = {
  dr_base: 0.1,
  dr_per_stack: 0.001,
  record_base: 0.05,
  record_per_stack: 0.001,
  range_min_cnt: 3,
  burst_every: 25,
};

const DESC = '【莱茵生命】干员及周围四格干员受到的伤害-(10+0.1×层数)%\n<在场3名不同【莱茵生命】干员>【莱茵生命】干员造成伤害与治疗时记录该数值的(5+0.1×层数)%，每25秒对全场敌人造成一次等同于记录数值的真实伤害并重置记录数值';
const DESC_RAW = '【莱茵生命】干员及周围四格干员受到的伤害<@ba.vup>-{0:0.#%}</>\n<在场<@ba.vup>3</>名不同【莱茵生命】干员>【莱茵生命】干员造成伤害与治疗时记录该数值的<@ba.vup>{1:0.#%}</>，每<@ba.vup>25</>秒对全场敌人造成一次等同于记录数值的<@ba.kw>真实伤害</>并重置记录数值';

const bond = {
  bondId: ID,
  name: '莱茵生命',
  identifier: 38,
  isCore: true,
  bondCategory: 'UNION',
  bondType: 'SEASON',
  bondOrder: 2,
  powerIdList: ['rhine'],
  iconId: 'icon_rhineShip',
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
  effectId: 'bondeffect_rhineship',
  effectName: '莱茵生命',
  effectDesc: DESC,
  effectDescRaw: DESC_RAW,
  effectDescParams: [
    { index: 0, format: '0.#%', base: 'dr_base', perStack: 'dr_per_stack' },
    { index: 1, format: '0.#%', base: 'record_base', perStack: 'record_per_stack' },
  ],
  bb: { ...BB },
  bbStr: { key: 'stardust_bond_eff_rhineship' },
  buffs: [{ key: 'env_gbuff_new', bb: { ...BB }, bbStr: { key: 'stardust_bond_eff_rhineship' } }],
  baseParams: [],
  perStackParams: [],
  members: MEMBERS.slice(),
  visibleMembers: MEMBERS.slice(),
};

const effect = {
  effectId: 'bondeffect_rhineship',
  effectType: 'BOND',
  name: '莱茵生命',
  desc: DESC,
  descRaw: DESC_RAW,
  phaseType: 'PEOPLE_COUNT',
  phaseCounts: [2, 3],
  counterType: 'NONE',
  continuedRound: -1,
  decoIconId: null,
  enemyPrice: 0,
  buffs: [{ key: 'env_gbuff_new', countType: 'NONE', bb: { ...BB }, bbStr: { key: 'stardust_bond_eff_rhineship' } }],
  params: { ...BB },
};

const bonds = read(BONDS);
bonds[ID] = bond;

const effects = read(EFFECTS);
effects.bondeffect_rhineship = effect;

const assets = read(ASSETS);
assets.bonds = assets.bonds || {};
assets.bonds[ID] = '/assets/bond/rhine.png';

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
write(MOD_BOND, { id: ID, iconFile: 'rhine.png', members: { mode: 'explicit', ids: MEMBERS }, bond, effect });
console.log(`${ID} → UNION，成员 ${MEMBERS.length} 人；icon → ${ICON_DST}`);
