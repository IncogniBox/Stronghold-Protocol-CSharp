// mods-src/stardust-1/add-band-ezhan.mjs
// 重返星尘：新增策略「斩业星熊 · 恶斩百业」（初始生命值 25，被动）。
//   每回合首次出售干员时，使已激活的【东】盟约叠加等同于该干员等阶的层数；
//   每出售 3 名干员，随机获得 1 名【东】干员（等阶不高于当前调度中心）。
// 写入 bands.json / effects.json / data/assets.json，并安装客户端图标（可重复执行）。
// 玩法实现见 Stronghold.Sim/Sim/Content/StardustBonds/StardustBondsMeta.cs（EzhanSold）。
// 用法：node mods-src/stardust-1/add-band-ezhan.mjs
import { readFileSync, writeFileSync, copyFileSync, existsSync, mkdirSync } from 'node:fs';
import { join, resolve } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const BANDS = join(VDIR, 'bands.json');
const EFFECTS = join(VDIR, 'effects.json');
const ASSETS = join(APP, 'data', 'assets.json');
const SRC = join(resolve(import.meta.dirname), 'band-icons', 'band_stardust_ezhan.png');
const DESTDIR = join(APP, 'public', 'assets', 'band');
const DEST = join(DESTDIR, 'band_stardust_ezhan.png');

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const BAND_ID = 'band_stardust_ezhan';
const EFFECT_ID = 'aceffect_stardust_ezhan';
const DESC = '【恶斩百业】\n被动效果：每回合首次出售干员时，使已激活的【东】盟约叠加等同于该干员等阶的层数；每出售3名干员，随机获得1名【东】干员（等阶不高于当前调度中心）';
const DESC_RAW = '【恶斩百业】\n<@autochess.dgreen>被动效果</>：每回合首次出售干员时，使已激活的【东】盟约叠加等同于该干员等阶的层数；每出售3名干员，随机获得<@ba.vup>1</>名【东】干员（等阶不高于当前调度中心）';
const DUMMY_BUFF = () => [{ key: 'env_gbuff_new_with_verify', countType: 'NONE', bb: {}, bbStr: { key: 'attr_common_global_buff' } }];

const bands = read(BANDS);
const effects = read(EFFECTS);
const assets = read(ASSETS);

bands[BAND_ID] = {
  bandId: BAND_ID,
  sortId: 9006,
  name: '斩业星熊',
  iconId: BAND_ID,
  modeTypeList: null,
  totalHp: 25,
  inactiveModeIds: [],
  effectId: EFFECT_ID,
  effectName: '恶斩百业',
  desc: DESC,
  descRaw: DESC_RAW,
  buffs: DUMMY_BUFF(),
  params: {},
  victorCount: 3,
  rewardModulus: 1,
  unlockDesc: null,
  skills: [{
    effectId: EFFECT_ID,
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
    desc: DESC,
    descRaw: DESC_RAW,
    buffs: DUMMY_BUFF(),
  }],
  bandType: 'BONDRELEVANT',
  bondIds: ['higashiShip'],
};

effects[EFFECT_ID] = {
  effectId: EFFECT_ID,
  effectType: 'BAND_SKILL',
  name: '恶斩百业',
  desc: DESC,
  descRaw: DESC_RAW,
  counterType: 'NONE',
  continuedRound: -1,
  decoIconId: null,
  enemyPrice: 0,
  buffs: DUMMY_BUFF(),
  params: {},
};

if (!existsSync(SRC)) {
  console.error(`缺少图标：${SRC}`);
  process.exit(1);
}
mkdirSync(DESTDIR, { recursive: true });
copyFileSync(SRC, DEST);
assets.bands = assets.bands || {};
assets.bands[BAND_ID] = '/assets/band/' + BAND_ID + '.png';

writeFileSync(BANDS, JSON.stringify(bands));
writeFileSync(EFFECTS, JSON.stringify(effects));
writeFileSync(ASSETS, JSON.stringify(assets));
console.log(`+ ${BAND_ID}: 斩业星熊 / 恶斩百业 (HP 25) + icon ${assets.bands[BAND_ID]}`);
