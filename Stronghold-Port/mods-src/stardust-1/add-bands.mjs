// mods-src/stardust-1/add-bands.mjs
// 新增策略：开拓大地（雷姆必拓）/ 无忧梦呓（颂乐人偶）。
// 数据只负责让策略可被抽到与显示；实际效果由 C# 的 StardustBondsMeta 在比赛钩子上立即结算
//（开拓大地：首次激活雷姆必拓立即发放奖励，不延迟到休整期）。
// 图标先复用同风格的通用策略图（band_gain / band_random）。
// 用法：node mods-src/stardust-1/add-bands.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const BANDS = join(VDIR, 'bands.json');
const EFFECTS = join(VDIR, 'effects.json');
const ASSETS = join(APP, 'data', 'assets.json');

const bands = JSON.parse(readFileSync(BANDS, 'utf8'));
const effects = JSON.parse(readFileSync(EFFECTS, 'utf8'));
const assets = JSON.parse(readFileSync(ASSETS, 'utf8'));

const DUMMY = () => [{
  key: 'env_gbuff_new_with_verify', countType: 'NONE', bb: {},
  bbStr: { key: 'attr_common_global_buff' },
}];

const SPECS = [
  {
    bandId: 'band_stardust_kaituo', sortId: 9001, name: '开拓大地', totalHp: 26,
    effectId: 'aceffect_stardust_kaituo', effectName: '开拓大地',
    bond: 'rimbillitonShip', icon: '/assets/band/band_gain.png',
    desc: '【开拓大地】\n当你首次激活【雷姆必拓】盟约时，立即获得1名阶级等于调度中心的精锐化【雷姆必拓】干员\n在【雷姆必拓】部分干员缺席时体验可能不完整',
    descRaw: '【开拓大地】\n当你首次激活【雷姆必拓】盟约时，立即获得<@autochess.dgreen>1</>名阶级等于调度中心的精锐化【雷姆必拓】干员\n<@autochess.gray>在【雷姆必拓】部分干员缺席时体验可能不完整</>',
  },
  {
    bandId: 'band_stardust_wuyou', sortId: 9002, name: '无忧梦呓', totalHp: 21,
    effectId: 'aceffect_stardust_wuyou', effectName: '无忧梦呓',
    bond: 'aveMujica', icon: '/assets/band/band_random.png',
    desc: '【无忧梦呓】\n每回合首次获得【颂乐人偶】干员时，获得1位阶级等于调度中心的随机干员',
    descRaw: '【无忧梦呓】\n每回合首次获得【颂乐人偶】干员时，获得<@autochess.dgreen>1</>位阶级等于调度中心的随机干员',
  },
];

for (const s of SPECS) {
  const skill = {
    effectId: s.effectId, type: 'PASSIVE', cost: 0, availType: 'DEFAULT', availCount: 0,
    unlockType: 'band_skill_load', unlockParam: [], minorUnlock: false, next: null,
    targetType: null, targetFilterType: null, targetTip: null, unusableAtSpecialRecruit: false,
    desc: s.desc, descRaw: s.descRaw, buffs: DUMMY(),
  };
  bands[s.bandId] = {
    bandId: s.bandId, sortId: s.sortId, name: s.name, iconId: s.bandId,
    modeTypeList: null, totalHp: s.totalHp, inactiveModeIds: [],
    effectId: s.effectId, effectName: s.effectName, desc: s.desc, descRaw: s.descRaw,
    buffs: DUMMY(), params: {}, victorCount: 3, rewardModulus: 1, unlockDesc: null,
    skills: [skill], bandType: 'BONDRELEVANT', bondIds: [s.bond],
  };
  effects[s.effectId] = {
    effectId: s.effectId, effectType: 'BAND_SKILL', name: s.effectName, desc: s.desc, descRaw: s.descRaw,
    counterType: 'NONE', continuedRound: -1, decoIconId: null, enemyPrice: 0, buffs: DUMMY(), params: {},
  };
  assets.bands = assets.bands || {};
  assets.bands[s.bandId] = s.icon;
}

writeFileSync(BANDS, JSON.stringify(bands));
writeFileSync(EFFECTS, JSON.stringify(effects));
writeFileSync(ASSETS, JSON.stringify(assets));
console.log('bands added:', SPECS.map((s) => s.bandId).join(', '));
