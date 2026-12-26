// mods-src/stardust-1/dream-castle-bond.mjs
// 新增联合盟约「梦城堡」（dreamCastleShip）：
//   2 人：梦城堡干员可以主动攻击处于沉睡状态的目标；
//        攻击时有（3 + 0.1×层数）% 概率造成敌人生命上限 3% 的真实伤害（最多 100000）并沉睡目标 3 秒。
// 成员暂空（由维护者另行指定），因此 weight = 0：暂不参与联合盟约「≥2 随机保留一条」的抽签，
// 等成员名单确定后把 weight 改回 10（并把成员补进 members / visibleMembers）。
// 用法：node mods-src/stardust-1/dream-castle-bond.mjs
import { readFileSync, writeFileSync, copyFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const BONDS = join(VDIR, 'bonds.json');
const EFFECTS = join(VDIR, 'effects.json');
const ASSETS = join(APP, 'data', 'assets.json');
const MOD_BOND = join('D:/Stronghold-Protocol/工作区/Stronghold-Port', 'mods-src', 'stardust-1', 'bonds', 'dreamCastle.json');
const ICON_SRC = 'c:/Users/7pro/.trae-cn/attachments/96f18015-f915-4f95-88b1-ddf30dddb6cf_dc10405d-c302-403c-8fd5-9db7a1b98cef_dream-castle.png';
const ICON_DST = join(APP, 'public', 'assets', 'bond', 'dreamcastle.png');

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const write = (p, v) => writeFileSync(p, JSON.stringify(v));

const BB = {
  sleep_prob_base: 0.03,
  sleep_prob_per_stack: 0.001,
  true_dmg_ratio: 0.03,
  true_dmg_cap: 100000,
  sleep_duration: 3,
};

const DESC = '【梦城堡】干员可以主动攻击处于沉睡状态的目标\n【梦城堡】干员攻击时有3%概率使造成敌人生命上限3%的真实伤害（最多不超过100000）并沉睡目标3秒';
const DESC_RAW = '【梦城堡】干员可以主动攻击处于沉睡状态的目标\n【梦城堡】干员攻击时有<@ba.vup>{0:0.#%}</>概率使造成敌人生命上限<@ba.vup>3%</>的<@ba.kw>真实伤害</>（最多不超过<@ba.vup>100000</>）并沉睡目标<@ba.vup>3</>秒';

const bond = {
  bondId: 'dreamCastleShip',
  name: '梦城堡',
  identifier: 34,
  isCore: true,
  bondCategory: 'UNION',
  bondType: 'SEASON',
  bondOrder: 2,
  powerIdList: ['dreamcastle'],
  iconId: 'icon_dreamCastleShip',
  activeCount: 2,
  thresholds: [2],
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
  phaseCounts: [2],
  desc: DESC,
  descRaw: DESC_RAW,
  effectId: 'bondeffect_dreamcastleship',
  effectName: '梦城堡',
  effectDesc: DESC,
  effectDescRaw: DESC_RAW,
  effectDescParams: [
    { index: 0, format: '0.#%', base: 'sleep_prob_base', perStack: 'sleep_prob_per_stack' },
  ],
  bb: { ...BB },
  bbStr: { key: 'stardust_bond_eff_dreamcastleship' },
  buffs: [{ key: 'env_gbuff_new', bb: { ...BB }, bbStr: { key: 'stardust_bond_eff_dreamcastleship' } }],
  baseParams: [],
  perStackParams: [],
  members: [],
  visibleMembers: [],
};

const effect = {
  effectId: 'bondeffect_dreamcastleship',
  effectType: 'BOND',
  name: '梦城堡',
  desc: DESC,
  descRaw: DESC_RAW,
  phaseType: 'PEOPLE_COUNT',
  phaseCounts: [2],
  counterType: 'NONE',
  continuedRound: -1,
  decoIconId: null,
  enemyPrice: 0,
  buffs: [{ key: 'env_gbuff_new', countType: 'NONE', bb: { ...BB }, bbStr: { key: 'stardust_bond_eff_dreamcastleship' } }],
  params: { ...BB },
};

const bonds = read(BONDS);
bonds.dreamCastleShip = bond;

const effects = read(EFFECTS);
effects.bondeffect_dreamcastleship = effect;

const assets = read(ASSETS);
assets.bonds = assets.bonds || {};
assets.bonds.dreamCastleShip = '/assets/bond/dreamcastle.png';

copyFileSync(ICON_SRC, ICON_DST);

write(BONDS, bonds);
write(EFFECTS, effects);
write(ASSETS, assets);
write(MOD_BOND, { id: 'dreamCastleShip', iconFile: 'dreamcastle.png', members: { mode: 'explicit', ids: [] }, bond, effect });
console.log('dreamCastleShip → UNION (members: none yet); icon →', ICON_DST);
