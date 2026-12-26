// mods-src/stardust-1/higashi-bond.mjs
// 完成核心盟约「东」（higashiShip）：
//   3 人：【东】干员在场时使生命值-1%/秒（当前生命值≤生命上限50%时停止）；
//          【东】干员每损失25%生命值都会使攻击速度+(6+0.2×层数)、受到的伤害-(6+0.06×层数)%
//   6 人：【东】干员造成伤害时额外使目标受到一次自身已损失生命值(25+0.1×层数)%的真实伤害，
//          并对目标造成25%虚弱，持续6秒
// 用法：node mods-src/stardust-1/higashi-bond.mjs
import { readFileSync, writeFileSync, copyFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const BONDS = join(VDIR, 'bonds.json');
const EFFECTS = join(VDIR, 'effects.json');
const ASSETS = join(APP, 'data', 'assets.json');
const ICON_SRC = 'c:/Users/7pro/.trae-cn/attachments/b303aa5a-f1a3-4db1-8837-71aa317cc5f7_de19dd73-ea4c-46e6-a87a-e7e155f5743a_dong.png';
const ICON_DST = join(APP, 'public', 'assets', 'bond', 'dong.png');

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const write = (p, v) => writeFileSync(p, JSON.stringify(v));

const ID = 'higashiShip';
const BB = {
  drain_pct: 0.01,
  drain_floor: 0.5,
  hp_step: 0.25,
  aspd_base: 6,
  aspd_per_stack: 0.2,
  dr_base: 0.06,
  dr_per_stack: 0.0006,
  power_bond_char_cnt: 6,
  extra_lost_hp_base: 0.25,
  extra_lost_hp_per_stack: 0.001,
  weaken: 0.25,
  weaken_dur: 6,
};
const DESC = '【东】干员在场时使生命值-1%/秒（当前生命值≤生命上限50%时停止），【东】干员每损失25%生命值都会使攻击速度+(6+0.2×层数)、受到的伤害-(6+0.06×层数)%\n<在场6名不同【东】干员>【东】干员造成伤害时额外使目标受到一次自身已损失生命值(25+0.1×层数)%的真实伤害，并对目标造成25%虚弱，持续6秒';
const DESC_RAW = '【东】干员在场时使生命值<@ba.vup>-1%</>/秒（当前生命值≤生命上限<@ba.vup>50%</>时停止），【东】干员每损失<@ba.vup>25%</>生命值都会使攻击速度<@ba.vup>+{0:0.##}</>、受到的伤害<@ba.vup>-{1:0.##%}</>\n<在场<@ba.vup>6</>名不同【东】干员>【东】干员造成伤害时额外使目标受到一次自身已损失生命值<@ba.vup>{2:0.#%}</>的<@ba.kw>真实伤害</>，并对目标造成<@ba.vup>25%</><@ba.kw>虚弱</>，持续<@ba.vup>6</>秒';

const bonds = read(BONDS);
const bond = bonds[ID];
if (!bond) { console.error('缺少占位盟约 higashiShip'); process.exit(1); }
Object.assign(bond, {
  name: '东',
  identifier: bond.identifier ?? 39,
  isCore: true,
  bondType: 'SEASON',
  bondOrder: 2,
  powerIdList: ['higashi'],
  iconId: 'icon_higashiShip',
  activeCount: 3,
  thresholds: [3, 6],
  phaseCounts: [3, 6],
  weight: 10,
  desc: DESC,
  descRaw: DESC_RAW,
  effectId: 'bondeffect_higashiship',
  effectName: '东',
  effectDesc: DESC,
  effectDescRaw: DESC_RAW,
  effectDescParams: [
    { index: 0, format: '0.##', base: 'aspd_base', perStack: 'aspd_per_stack' },
    { index: 1, format: '0.##%', base: 'dr_base', perStack: 'dr_per_stack' },
    { index: 2, format: '0.#%', base: 'extra_lost_hp_base', perStack: 'extra_lost_hp_per_stack' },
  ],
  bb: { ...BB },
  bbStr: { key: 'stardust_bond_eff_higashiship' },
  buffs: [{ key: 'env_gbuff_new', bb: { ...BB }, bbStr: { key: 'stardust_bond_eff_higashiship' } }],
  baseParams: ['aspd_base', 'dr_base', 'extra_lost_hp_base'],
  perStackParams: ['aspd_per_stack', 'dr_per_stack', 'extra_lost_hp_per_stack'],
});

const effects = read(EFFECTS);
effects.bondeffect_higashiship = {
  effectId: 'bondeffect_higashiship',
  effectType: 'BOND',
  name: '东',
  desc: DESC,
  descRaw: DESC_RAW,
  phaseType: 'PEOPLE_COUNT',
  phaseCounts: [3, 6],
  counterType: 'NONE',
  continuedRound: -1,
  decoIconId: null,
  enemyPrice: 0,
  buffs: [{ key: 'env_gbuff_new', countType: 'NONE', bb: { ...BB }, bbStr: { key: 'stardust_bond_eff_higashiship' } }],
  params: { ...BB },
};

const assets = read(ASSETS);
assets.bonds = assets.bonds || {};
assets.bonds[ID] = '/assets/bond/dong.png';

copyFileSync(ICON_SRC, ICON_DST);

write(BONDS, bonds);
write(EFFECTS, effects);
write(ASSETS, assets);
console.log(`更新核心盟约 东(${ID})，图标 → ${ICON_DST}`);
