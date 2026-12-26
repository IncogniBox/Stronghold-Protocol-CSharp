// mods-src/stardust-1/add-items-round2.mjs
// 新增 7 件 5 阶装备（单件不可合成，售价 3）：
//   红松林竞技票券 / 梦城堡仙女赠礼 / 整合运动立牌柜 / 乌萨斯学生绸缎带 /
//   塔拉歌谣集 / “莱茵生命流” / 深海猎人模型
// 全部 giveBondId=对应盟约、canGiveBond=false：与变形同构体同时携带时由变形同构体授予该盟约。
// 战斗行为在 C# StardustItems.cs；红松林竞技票券的备战特质在 C# StardustBondsMeta.cs。
// 图标暂复用同类官方装备图标（占位，可后续替换）。
// 用法：node mods-src/stardust-1/add-items-round2.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const ITEMS = join(VDIR, 'items.json');
const EFFECTS = join(VDIR, 'effects.json');

const items = JSON.parse(readFileSync(ITEMS, 'utf8').replace(/^\uFEFF/, ''));
const effects = JSON.parse(readFileSync(EFFECTS, 'utf8').replace(/^\uFEFF/, ''));

const HARMLESS = (key) => [{ key: 'env_gbuff_new_with_verify', countType: 'NONE', bb: {}, bbStr: { key } }];

const SPECS = [
  {
    key: 'pineticket', name: '红松林竞技票券', icon: 'trap_1130_acarm130', give: 'pineShip',
    desc: '装备者携带时获得特质“<进入休整期时>获得一名【红松林】干员”',
    descRaw: '装备者携带时获得特质“<进入休整期时>获得一名【红松林】干员”',
  },
  {
    key: 'dreamgift', name: '梦城堡仙女赠礼', icon: 'trap_1158_acarm158', give: 'dreamCastleShip',
    desc: '造成伤害时有20%概率对目标施加0.8秒的沉睡并使本次伤害+50%',
    descRaw: '造成伤害时有<@ba.vup>20%</>概率对目标施加<@ba.vup>0.8</>秒的沉睡并使本次伤害<@ba.vup>+50%</>',
  },
  {
    key: 'reunionstand', name: '整合运动立牌柜', icon: 'trap_1142_acarm142', give: 'reunionShip',
    desc: '战斗开始时使自身已激活的盟约临时层数+20，每击倒一名敌人使自身已激活盟约的临时层数转化2层为固定层数',
    descRaw: '战斗开始时使自身已激活的盟约临时层数<@ba.vup>+20</>，每击倒一名敌人使自身已激活盟约的临时层数转化<@ba.vup>2</>层为固定层数',
  },
  {
    key: 'ursusribbon', name: '乌萨斯学生绸缎带', icon: 'trap_1141_acarm141', give: 'ursusStudentShip',
    desc: '场上每有一名同盟约的其他干员，技能开启期间每次攻击时额外造成一次自身攻击力36%的物理伤害',
    descRaw: '场上每有一名同盟约的其他干员，技能开启期间每次攻击时额外造成一次自身攻击力<@ba.vup>36%</>的物理伤害',
  },
  {
    key: 'taraballad', name: '塔拉歌谣集', icon: 'trap_1147_acarm147', give: 'taraShip',
    desc: '自身及周围八格干员每秒额外获得1点技力，技能开启期间造成的伤害+30%',
    descRaw: '自身及周围八格干员每秒额外获得<@ba.vup>1</>点技力，技能开启期间造成的伤害<@ba.vup>+30%</>',
  },
  {
    key: 'rhineflow', name: '“莱茵生命流”', icon: 'trap_1152_acarm152', give: 'rhineShip',
    desc: '自身受到的伤害-24%，对其他干员造成的治疗效果+50%',
    descRaw: '自身受到的伤害<@ba.vdown>-24%</>，对其他干员造成的治疗效果<@ba.vup>+50%</>',
  },
  {
    key: 'deepseamodel', name: '深海猎人模型', icon: 'trap_1149_acarm149', give: 'deepseaShip',
    desc: '每次部署后的30秒内，自身及周围4格的【深海猎人】干员攻击速度+80',
    descRaw: '每次部署后的<@ba.vup>30</>秒内，自身及周围<@ba.vup>4</>格的【深海猎人】干员攻击速度<@ba.vup>+80</>',
  },
];

let maxIdent = 0, maxSort = 0;
for (const v of Object.values(items)) {
  maxIdent = Math.max(maxIdent, Number(v.identifier) || 0);
  maxSort = Math.max(maxSort, Number(v.shopSortId) || 0);
}

const added = [];
for (const s of SPECS) {
  const id = `chess_item_stardust_${s.key}_a`;
  if (items[id]) { console.log('skip', s.name); continue; }
  const effectId = `eff_stardust_${s.key}`;
  const buffs = HARMLESS('attr_common_global_buff');
  effects[effectId] = {
    effectId, effectType: 'EQUIP', name: s.name,
    desc: s.desc, descRaw: s.descRaw,
    counterType: 'NONE', continuedRound: -1, decoIconId: null, enemyPrice: 0,
    buffs, params: {},
  };
  items[id] = {
    id, baseId: id, goldenId: null, isGolden: false,
    trapId: s.icon, iconId: s.icon, identifier: ++maxIdent, name: s.name,
    itemType: 'EQUIP', tier: 5, shopSortId: ++maxSort, price: 3,
    hideInShop: false, shopExcluded: false, shopExcludedBy: null,
    mergeable: false, upgradeNum: 0, upgradeChessId: null,
    duration: -1, giveBondId: s.give, givePowerId: null, canGiveBond: false,
    requiresBondId: null, effectId, effectName: s.name,
    desc: s.desc, descRaw: s.descRaw,
    buffs, params: {}, category: 'STAT', kind: 'passive', family: null,
    implFormula: null, note: null, rangeGrid: [[0, 0]], flavor: null,
  };
  added.push(`${id} ${s.name} give=${s.give}`);
}

writeFileSync(ITEMS, JSON.stringify(items));
writeFileSync(EFFECTS, JSON.stringify(effects));
console.log(added.join('\n'));
console.log(`added ${added.length} items`);
