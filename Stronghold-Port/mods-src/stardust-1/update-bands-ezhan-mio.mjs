// mods-src/stardust-1/update-bands-ezhan-mio.mjs
// 重返星尘策略调整 / 新增：
//   1) 斩业星熊 · 恶斩百业（band_stardust_ezhan）：转为计数型主动策略
//      初始生命值 25；计数≥2 解锁，＜2 锁定（计数上限 = 当前调度中心等级）
//      点击使用（消耗0）：每回合首次出售干员时计数+1；
//      使用后计数-2并获得一名等阶等同于计数的【东】干员，同时指令重置并可再次使用。
//   2) 澪 · 金石冷月（band_stardust_mio，新增）：初始生命值 21；被动：
//      每出售 3 名干员，随机获得 1 名干员（等阶不高于当前调度中心）。
// 玩法实现：StardustBondsMeta.EzhanSold / MioSold / SetEzhanCount，MatchBandCommandEffects.Plan。
// 用法：node mods-src/stardust-1/update-bands-ezhan-mio.mjs
import { readFileSync, writeFileSync, copyFileSync, existsSync, mkdirSync } from 'node:fs';
import { join, resolve } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const BANDS = join(VDIR, 'bands.json');
const EFFECTS = join(VDIR, 'effects.json');
const ASSETS = join(APP, 'data', 'assets.json');
const SRC = resolve(import.meta.dirname, 'band-icons');
const DESTDIR = join(APP, 'public', 'assets', 'band');

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const bands = read(BANDS);
const effects = read(EFFECTS);
const assets = read(ASSETS);
const DUMMY_BUFF = () => [{ key: 'env_gbuff_new_with_verify', countType: 'NONE', bb: {}, bbStr: { key: 'attr_common_global_buff' } }];

// ---- 1) 斩业星熊：计数型主动策略 ----
const EZHAN = 'band_stardust_ezhan';
const EZHAN_EFFECT = 'aceffect_stardust_ezhan';
const EZHAN_USE = 'aceffect_stardust_ezhan_use';
const EZHAN_DESC = '【恶斩百业】\n计数≥2时解锁，＜2时锁定（计数上限等同于当前调度中心）\n点击使用（消耗0）：每回合首次出售干员时计数+1，使用后计数-2并获得一名等阶等同于计数的【东】干员，同时指令重置并可再次使用';
const EZHAN_DESC_RAW = '【恶斩百业】\n<@autochess.dgreen>计数≥2时解锁，＜2时锁定（计数上限等同于当前调度中心）</>\n<@autochess.dgreen>点击使用（消耗0）</>：每回合首次出售干员时计数<@ba.vup>+1</>，使用后计数<@ba.vup>-2</>并获得一名等阶等同于计数的【东】干员，同时指令重置并可再次使用';

bands[EZHAN] = {
  bandId: EZHAN,
  sortId: 9006,
  name: '斩业星熊',
  iconId: EZHAN,
  modeTypeList: null,
  totalHp: 25,
  inactiveModeIds: [],
  effectId: EZHAN_EFFECT,
  effectName: '恶斩百业',
  desc: EZHAN_DESC,
  descRaw: EZHAN_DESC_RAW,
  buffs: DUMMY_BUFF(),
  params: {},
  victorCount: 3,
  rewardModulus: 1,
  unlockDesc: null,
  skills: [{
    effectId: EZHAN_USE,
    type: 'ACTIVE',
    cost: 0,
    availType: 'DEFAULT',
    availCount: 0,
    unlockType: 'stardust_band_ezhan_count',
    unlockParam: [2],
    minorUnlock: false,
    next: null,
    targetType: 'NO_TARGET',
    targetFilterType: null,
    targetTip: null,
    unusableAtSpecialRecruit: false,
    desc: EZHAN_DESC,
    descRaw: EZHAN_DESC_RAW,
    buffs: [{ key: 'stardust_band_ezhan_use', countType: 'NONE', bb: {}, bbStr: {} }],
  }],
  bandType: 'BONDRELEVANT',
  bondIds: ['higashiShip'],
};

effects[EZHAN_EFFECT] = {
  effectId: EZHAN_EFFECT,
  effectType: 'BAND_SKILL',
  name: '恶斩百业',
  desc: EZHAN_DESC,
  descRaw: EZHAN_DESC_RAW,
  counterType: 'NONE',
  continuedRound: -1,
  decoIconId: null,
  enemyPrice: 0,
  buffs: DUMMY_BUFF(),
  params: {},
};
delete effects[EZHAN_USE];

// ---- 2) 澪：新增策略 ----
const MIO = 'band_stardust_mio';
const MIO_EFFECT = 'aceffect_stardust_mio';
const MIO_DESC = '【金石冷月】\n被动效果：每出售3名干员，随机获得1名干员（等阶不高于当前调度中心）';
const MIO_DESC_RAW = '【金石冷月】\n<@autochess.dgreen>被动效果</>：每出售3名干员，随机获得<@ba.vup>1</>名干员（等阶不高于当前调度中心）';

bands[MIO] = {
  bandId: MIO,
  sortId: 9007,
  name: '澪',
  iconId: MIO,
  modeTypeList: null,
  totalHp: 21,
  inactiveModeIds: [],
  effectId: MIO_EFFECT,
  effectName: '金石冷月',
  desc: MIO_DESC,
  descRaw: MIO_DESC_RAW,
  buffs: DUMMY_BUFF(),
  params: {},
  victorCount: 3,
  rewardModulus: 1,
  unlockDesc: null,
  skills: [{
    effectId: MIO_EFFECT,
    type: 'PASSIVE',
    cost: 0,
    availType: 'DEFAULT',
    availCount: 0,
    unlockType: 'band_skill_load',
    unlockParam: [],
    minorUnlock: false,
    next: null,
    targetType: null,
    targetFilterType: null,
    targetTip: null,
    unusableAtSpecialRecruit: false,
    desc: MIO_DESC,
    descRaw: MIO_DESC_RAW,
    buffs: DUMMY_BUFF(),
  }],
  bandType: 'GENERAL',
  bondIds: [],
};

effects[MIO_EFFECT] = {
  effectId: MIO_EFFECT,
  effectType: 'BAND_SKILL',
  name: '金石冷月',
  desc: MIO_DESC,
  descRaw: MIO_DESC_RAW,
  counterType: 'NONE',
  continuedRound: -1,
  decoIconId: null,
  enemyPrice: 0,
  buffs: DUMMY_BUFF(),
  params: {},
};

// ---- 图标 ----
mkdirSync(DESTDIR, { recursive: true });
assets.bands = assets.bands || {};
for (const id of [EZHAN, MIO]) {
  const from = join(SRC, id + '.png');
  if (!existsSync(from)) { console.error(`缺少图标：${from}`); process.exit(1); }
  copyFileSync(from, join(DESTDIR, id + '.png'));
  assets.bands[id] = '/assets/band/' + id + '.png';
}

writeFileSync(BANDS, JSON.stringify(bands));
writeFileSync(EFFECTS, JSON.stringify(effects));
writeFileSync(ASSETS, JSON.stringify(assets));
console.log('~ 斩业星熊 / 恶斩百业：计数型主动策略（HP 25，≥2 解锁）');
console.log('+ 澪 / 金石冷月：被动策略（HP 21，每出售 3 名干员随机获得 1 名干员）');
console.log('done');
