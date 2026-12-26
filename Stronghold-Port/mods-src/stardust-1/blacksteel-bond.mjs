// mods-src/stardust-1/blacksteel-bond.mjs
// 新增联合盟约「黑钢国际」（blacksteelShip）：
//   2 人：【黑钢国际】干员的防御力+(12+0.3×层数)%，法术抗性+(5+层数/30)
//   3 人：<在场3名不同【黑钢国际】干员>【黑钢国际】干员开启技能时使攻击范围内的敌人受到(20+0.15×层数)%的脆弱与虚弱
// 成员：涤火杰西卡（当前名单中唯一的黑钢国际干员；凑不满 2 人，weight 暂设 0 不参与联合抽签）。
// 用法：node mods-src/stardust-1/blacksteel-bond.mjs
import { readFileSync, writeFileSync, copyFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const BONDS = join(VDIR, 'bonds.json');
const EFFECTS = join(VDIR, 'effects.json');
const ASSETS = join(APP, 'data', 'assets.json');
const MOD_BOND = join('D:/Stronghold-Protocol/工作区/Stronghold-Port', 'mods-src', 'stardust-1', 'bonds', 'blacksteel.json');
const CHESS = join(VDIR, 'chess.json');
const ICON_SRC = 'c:/Users/7pro/.trae-cn/attachments/4f28d7c0-6802-4646-908f-143c7d6f30f3_294c5059-ac92-478e-b91f-763f6ff61be6_black-steel.png';
const ICON_DST = join(APP, 'public', 'assets', 'bond', 'blacksteel.png');

const ID = 'blacksteelShip';
const MEMBERS = [
  'chess_char_4_14_a', // 涤火杰西卡
];

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const write = (p, v) => writeFileSync(p, JSON.stringify(v));

const BB = {
  def_base: 0.12,
  def_per_stack: 0.003,
  res_base: 5,
  res_per_stack: 0.03333333333333333,
  range_min_cnt: 3,
  skill_vuln_base: 0.2,
  skill_vuln_per_stack: 0.0015,
  skill_debuff_dur: 5,
};

const DESC = '【黑钢国际】干员的防御力+(12+0.3×层数)%，法术抗性+(5+层数/30)\n<在场3名不同【黑钢国际】干员>【黑钢国际】干员开启技能时使攻击范围内的敌人受到(20+0.15×层数)%的脆弱与虚弱';
const DESC_RAW = '【黑钢国际】干员的防御力<@ba.vup>+{0:0.#%}</>，法术抗性<@ba.vup>+{1:0.##}</>\n<在场<@ba.vup>3</>名不同【黑钢国际】干员>【黑钢国际】干员开启技能时使攻击范围内的敌人受到<@ba.vup>{2:0.#%}</>的<@ba.kw>脆弱</>与<@ba.kw>虚弱</>';

const bond = {
  bondId: ID,
  name: '黑钢国际',
  identifier: 37,
  isCore: true,
  bondCategory: 'UNION',
  bondType: 'SEASON',
  bondOrder: 2,
  powerIdList: ['blacksteel'],
  iconId: 'icon_blacksteelShip',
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
  weight: 0,
  maxInactiveBondCount: -1,
  layerMilestones: [],
  phaseType: 'PEOPLE_COUNT',
  phaseCounts: [2, 3],
  desc: DESC,
  descRaw: DESC_RAW,
  effectId: 'bondeffect_blacksteelship',
  effectName: '黑钢国际',
  effectDesc: DESC,
  effectDescRaw: DESC_RAW,
  effectDescParams: [
    { index: 0, format: '0.#%', base: 'def_base', perStack: 'def_per_stack' },
    { index: 1, format: '0.##', base: 'res_base', perStack: 'res_per_stack' },
    { index: 2, format: '0.#%', base: 'skill_vuln_base', perStack: 'skill_vuln_per_stack' },
  ],
  bb: { ...BB },
  bbStr: { key: 'stardust_bond_eff_blacksteelship' },
  buffs: [{ key: 'env_gbuff_new', bb: { ...BB }, bbStr: { key: 'stardust_bond_eff_blacksteelship' } }],
  baseParams: [],
  perStackParams: [],
  members: MEMBERS.slice(),
  visibleMembers: MEMBERS.slice(),
};

const effect = {
  effectId: 'bondeffect_blacksteelship',
  effectType: 'BOND',
  name: '黑钢国际',
  desc: DESC,
  descRaw: DESC_RAW,
  phaseType: 'PEOPLE_COUNT',
  phaseCounts: [2, 3],
  counterType: 'NONE',
  continuedRound: -1,
  decoIconId: null,
  enemyPrice: 0,
  buffs: [{ key: 'env_gbuff_new', countType: 'NONE', bb: { ...BB }, bbStr: { key: 'stardust_bond_eff_blacksteelship' } }],
  params: { ...BB },
};

const bonds = read(BONDS);
bonds[ID] = bond;

const effects = read(EFFECTS);
effects.bondeffect_blacksteelship = effect;

const assets = read(ASSETS);
assets.bonds = assets.bonds || {};
assets.bonds[ID] = '/assets/bond/blacksteel.png';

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
write(MOD_BOND, { id: ID, iconFile: 'blacksteel.png', members: { mode: 'explicit', ids: MEMBERS }, bond, effect });
console.log(`${ID} → UNION，成员 ${MEMBERS.length} 人，weight=${bond.weight}；icon → ${ICON_DST}`);
