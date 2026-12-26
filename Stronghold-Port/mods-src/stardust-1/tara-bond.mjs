// mods-src/stardust-1/tara-bond.mjs
// 新增联合盟约「塔拉」（taraShip）：
//   2 人：塔拉干员攻击力 +（10 + 0.5×层数）%
//   3 人：塔拉干员及周围 4 格干员 技力自然回复速度 +（0.1 + 0.02×层数）/秒
// 成员暂空（由维护者另行指定），因此 weight = 0：暂不参与联合盟约「≥2 随机保留一条」的抽签，
// 等成员名单确定后把 weight 改回 10。
// 用法：node mods-src/stardust-1/tara-bond.mjs
import { readFileSync, writeFileSync, copyFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..');
const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const BONDS = join(VDIR, 'bonds.json');
const EFFECTS = join(VDIR, 'effects.json');
const ASSETS = join(APP, 'data', 'assets.json');
const MOD_BOND = join(ROOT, 'mods-src', 'stardust-1', 'bonds', 'tara.json');
const ICON_SRC = 'c:/Users/7pro/.trae-cn/attachments/4319dfba-a39d-4994-958e-cf48baba0989_54b9ba68-e067-4f16-b843-33fcb93603b3_tara.png';
const ICON_DST = join(APP, 'public', 'assets', 'bond', 'tara.png');

const readJson = (p) => JSON.parse(readFileSync(p, 'utf8'));
const writeJson = (p, v) => writeFileSync(p, JSON.stringify(v));

const BB = {
  atk_base: 0.1,
  atk_per_stack: 0.005,
  sp_base: 0.1,
  sp_per_stack: 0.02,
};

const DESC = '<在场2名不同【塔拉】干员>【塔拉】干员攻击力+10%\n<在场3名不同【塔拉】干员>【塔拉】干员及周围4格干员技力自然回复速度+0.1/秒';
const DESC_RAW = '<在场<@ba.vup>2</>名不同【塔拉】干员>【塔拉】干员攻击力<@ba.vup>+{0:0.#%}</>\n<在场<@ba.vup>3</>名不同【塔拉】干员>【塔拉】干员及周围<@ba.vup>4</>格干员技力自然回复速度<@ba.vup>+{1:0.##}</>每秒';

const bond = {
  bondId: 'taraShip',
  name: '塔拉',
  identifier: 33,
  isCore: true,
  bondCategory: 'UNION',
  bondType: 'SEASON',
  bondOrder: 2,
  powerIdList: ['tara'],
  iconId: 'icon_tara',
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
  effectId: 'bondeffect_tara',
  effectName: '塔拉',
  effectDesc: DESC,
  effectDescRaw: DESC_RAW,
  effectDescParams: [
    { index: 0, format: '0.#%', base: 'atk_base', perStack: 'atk_per_stack' },
    { index: 1, format: '0.##', base: 'sp_base', perStack: 'sp_per_stack' },
  ],
  bb: { ...BB },
  bbStr: { key: 'stardust_bond_eff_tara' },
  buffs: [{ key: 'env_gbuff_new', bb: { ...BB }, bbStr: { key: 'stardust_bond_eff_tara' } }],
  baseParams: [],
  perStackParams: [],
  members: [],
  visibleMembers: [],
};

const effect = {
  effectId: 'bondeffect_tara',
  effectType: 'BOND',
  name: '塔拉',
  desc: DESC,
  descRaw: DESC_RAW,
  phaseType: 'PEOPLE_COUNT',
  phaseCounts: [2, 3],
  counterType: 'NONE',
  continuedRound: -1,
  decoIconId: null,
  enemyPrice: 0,
  buffs: [{ key: 'env_gbuff_new', countType: 'NONE', bb: { ...BB }, bbStr: { key: 'stardust_bond_eff_tara' } }],
  params: { ...BB },
};

const bonds = readJson(BONDS);
bonds.taraShip = bond;

const effects = readJson(EFFECTS);
effects.bondeffect_tara = effect;

const assets = readJson(ASSETS);
assets.bonds = assets.bonds || {};
assets.bonds.taraShip = '/assets/bond/tara.png';

copyFileSync(ICON_SRC, ICON_DST);

writeJson(BONDS, bonds);
writeJson(EFFECTS, effects);
writeJson(ASSETS, assets);
writeJson(MOD_BOND, { id: 'taraShip', iconFile: 'tara.png', members: { mode: 'explicit', ids: [] }, bond, effect });
console.log('taraShip → UNION (members: none yet); icon →', ICON_DST);
