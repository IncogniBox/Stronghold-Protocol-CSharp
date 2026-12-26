// mods-src/stardust-1/add-batch3.mjs
// 第三批：源石辅助仪 / 沙盘·α / 沙盘·β；混沌本质 / 无忧梦呓（改）/ 蕈菇幻觉 / 美梦成真；
// 两名新干员（晓歌 / 九色鹿）与既有干员的盟约/阶级修正。
// 用法：node mods-src/stardust-1/add-batch3.mjs
import { readFileSync, writeFileSync, mkdirSync, existsSync, copyFileSync } from 'node:fs';
import { join, dirname } from 'node:path';
import { fileURLToPath } from 'node:url';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const ITEMS = join(VDIR, 'items.json');
const EFFECTS = join(VDIR, 'effects.json');
const BANDS = join(VDIR, 'bands.json');
const CHESS = join(VDIR, 'chess.json');
const CONFIG = join(VDIR, 'config.json');
const ASSETS = join(APP, 'data', 'assets.json');
const ROOT_CHESS = join(APP, 'data', 'chess.json');
const TABLE = join(process.env.TEMP, 'ak-character-table.json');
const PUBLIC = join(APP, 'public');
const MIRROR = 'https://gh-proxy.com/https://raw.githubusercontent.com/Aceship/Arknight-Images/main';
const SKILL_TABLE_URL = 'https://gh-proxy.com/https://raw.githubusercontent.com/Kengxxiao/ArknightsGameData/master/zh_CN/gamedata/excel/skill_table.json';

const items = JSON.parse(readFileSync(ITEMS, 'utf8'));
const effects = JSON.parse(readFileSync(EFFECTS, 'utf8'));
const bands = JSON.parse(readFileSync(BANDS, 'utf8'));
const chess = JSON.parse(readFileSync(CHESS, 'utf8'));
const config = JSON.parse(readFileSync(CONFIG, 'utf8'));
const assets = JSON.parse(readFileSync(ASSETS, 'utf8'));
const rootChess = JSON.parse(readFileSync(ROOT_CHESS, 'utf8'));
const table = JSON.parse(readFileSync(TABLE, 'utf8'));
const clone = (v) => JSON.parse(JSON.stringify(v));

const HARMLESS = (key) => [{ key: 'env_gbuff_new_with_verify', countType: 'NONE', bb: {}, bbStr: { key } }];
const DUMMY = () => [{ key: 'env_gbuff_new_with_verify', countType: 'NONE', bb: {}, bbStr: { key: 'attr_common_global_buff' } }];

let maxIdent = 0, maxSort = 0;
for (const v of Object.values(items)) {
  maxIdent = Math.max(maxIdent, Number(v.identifier) || 0);
  maxSort = Math.max(maxSort, Number(v.shopSortId) || 0);
}

// ---------------------------------------------------------------------------------------------------------------
// 1) 装备（新增 + 修正旧装备描述/数值）
// ---------------------------------------------------------------------------------------------------------------
const ITEM_SPECS = [
  {
    key: 'device', name: '源石辅助仪', tier: 6, icon: 'trap_1044_acarm044', give: null, hide: true,
    desc: '干员可携带的装备+1。\n<进入休整期时>干员其余装备的效果和数值继承至该装备上（可叠加），随后销毁（博士投影与变形同构体除外）。\n当前继承效果加成比例：0%（【哥伦比亚】盟约每层使该装备的已继承装备的效果提升0.5%）',
    descRaw: '干员可携带的<@ba.vup>装备+1</>。\n<进入休整期时>干员其余装备的<@ba.vup>效果和数值</>继承至该装备上<@autochess.gray>（可叠加）</>，随后<@ba.vup>销毁</>（<@ba.vup>博士投影</>与<@ba.vup>变形同构体</>除外）。\n当前继承效果加成比例：<@ba.vup>0%</>（【哥伦比亚】盟约每层使该装备的已继承装备的效果提升<@ba.vup>0.5%</>）',
    goldenDesc: '干员可携带的装备+2。\n<进入休整期时>干员其余装备的数值和效果继承到该装备上（可叠加），随后销毁（博士投影与变形同构体除外）。\n当前继承数值加成比例：0%（【哥伦比亚】盟约每层使该装备的已继承装备的数值提升1%）',
    goldenDescRaw: '干员可携带的<@ba.vup>装备+2</>。\n<进入休整期时>干员其余装备的<@ba.vup>数值和效果</>继承到该装备上<@autochess.gray>（可叠加）</>，随后<@ba.vup>销毁</>（<@ba.vup>博士投影</>与<@ba.vup>变形同构体</>除外）。\n当前继承数值加成比例：<@ba.vup>0%</>（【哥伦比亚】盟约每层使该装备的已继承装备的数值提升<@ba.vup>1%</>）',
    bb: { slot_cap: 1, inherit_ratio_per_layer: 0.005, ratio_bond: 'columbiaShip' },
    goldenBb: { slot_cap: 2, inherit_ratio_per_layer: 0.01, ratio_bond: 'columbiaShip' },
    category: 'STAT', kind: 'passive',
    flavor: '来自谬因教授的辅助用具，必要时刻也能用来对敌。',
  },
  {
    key: 'sandboxa', name: '沙盘·α', tier: 3, icon: 'trap_1041_acarm041', give: null, hide: true,
    desc: '装备时销毁，获得1名【哥伦比亚】干员（不高于当前调度中心等级）',
    descRaw: '装备时<@ba.vup>销毁</>，获得<@ba.vup>1</>名【哥伦比亚】干员（不高于当前调度中心等级）',
    goldenDesc: '装备时销毁，获得2名【哥伦比亚】干员（不高于当前调度中心等级）',
    goldenDescRaw: '装备时<@ba.vup>销毁</>，获得<@ba.vup>2</>名【哥伦比亚】干员（不高于当前调度中心等级）',
    bb: { count: 1 }, goldenBb: { count: 2 },
    category: 'RECRUIT', kind: 'consume_on_equip',
    flavor: '谬因教授的推演沙盘，替你把战场的每一种可能都先摆过一遍。',
  },
  {
    key: 'sandboxb', name: '沙盘·β', tier: 3, icon: 'trap_1049_acarm049', give: null, hide: true,
    desc: '装备时销毁，随机获得1件装备（不高于当前调度中心等级）',
    descRaw: '装备时<@ba.vup>销毁</>，随机获得<@ba.vup>1</>件装备（不高于当前调度中心等级）',
    goldenDesc: '装备时销毁，随机获得2件装备（不高于当前调度中心等级）',
    goldenDescRaw: '装备时<@ba.vup>销毁</>，随机获得<@ba.vup>2</>件装备（不高于当前调度中心等级）',
    bb: { count: 1 }, goldenBb: { count: 2 },
    category: 'ECONOMY', kind: 'consume_on_equip',
    flavor: '推演到第三层，胜负就已经写好了。',
  },
];

function addItem(s, gold) {
  const id = `chess_item_stardust_${s.key}_${gold ? 'b' : 'a'}`;
  const effectId = `eff_stardust_${s.key}${gold ? '_b' : ''}`;
  const bb = gold ? s.goldenBb : s.bb;
  const buff = { key: 'env_gbuff_new_with_verify', countType: 'NONE', bb, bbStr: { key: 'stardust_' + s.key } };
  effects[effectId] = {
    effectId, effectType: 'EQUIP', name: s.name,
    desc: gold ? s.goldenDesc : s.desc, descRaw: gold ? s.goldenDescRaw : s.descRaw,
    counterType: 'NONE', continuedRound: -1, decoIconId: null, enemyPrice: 0,
    buffs: [buff], params: bb,
  };
  items[id] = {
    id, baseId: `chess_item_stardust_${s.key}_a`, goldenId: `chess_item_stardust_${s.key}_b`, isGolden: gold,
    trapId: s.icon, iconId: s.icon, identifier: ++maxIdent, name: s.name,
    itemType: 'EQUIP', tier: s.tier, shopSortId: ++maxSort, price: gold ? s.tier + 2 : s.tier,
    hideInShop: s.hide, shopExcluded: false, shopExcludedBy: null,
    mergeable: !gold, upgradeNum: gold ? 0 : 2, upgradeChessId: gold ? null : `chess_item_stardust_${s.key}_b`,
    duration: gold ? 0 : -1, giveBondId: s.give, givePowerId: null, canGiveBond: false,
    requiresBondId: null, effectId, effectName: s.name,
    desc: gold ? s.goldenDesc : s.desc, descRaw: gold ? s.goldenDescRaw : s.descRaw,
    buffs: [buff], params: bb, category: s.category, kind: s.kind, family: null,
    implFormula: null, note: null, rangeGrid: [[0, 0]], flavor: s.flavor,
  };
}

for (const s of ITEM_SPECS) {
  if (!items[`chess_item_stardust_${s.key}_a`]) { addItem(s, false); addItem(s, true); }
}

// 专属装备图标（mods-src/stardust-1/icons/*.png）
const ICON_DIR = join(dirname(fileURLToPath(import.meta.url)), 'icons');
const ITEM_ICONS = [
  ['device', 'stardust_device'],
  ['sandboxa', 'stardust_sandboxa'],
  ['sandboxb', 'stardust_sandboxb'],
  ['companion', 'stardust_companion'],
  ['greencan', 'stardust_greencan'],
];
assets.items = assets.items || {};
for (const [file, iconId] of ITEM_ICONS) {
  const src = join(ICON_DIR, `${file}.png`);
  if (!existsSync(src)) continue;
  const dest = join(PUBLIC, 'assets', 'item', `${iconId}.png`);
  mkdirFor(dest);
  copyFileSync(src, dest);
  assets.items[iconId] = `/assets/item/${iconId}.png`;
}
for (const [file, iconId] of ITEM_ICONS) {
  for (const suffix of ['a', 'b']) {
    const rec = items[`chess_item_stardust_${file}_${suffix}`];
    if (!rec) continue;
    rec.trapId = iconId;
    rec.iconId = iconId;
  }
}

// 绿叶菜罐头：攻击额外造成 5% / 8% 生命上限的物理伤害（上一版误做成受伤减免）
for (const [gold, pct, desc] of [[false, 5, '攻击额外造成5%生命上限的物理伤害'], [true, 8, '攻击额外造成8%生命上限的物理伤害']]) {
  const id = `chess_item_stardust_greencan_${gold ? 'b' : 'a'}`;
  if (items[id]) {
    items[id].desc = desc;
    items[id].descRaw = `攻击额外造成<@ba.vup>${pct}%</>生命上限的物理伤害`;
    items[id].buffs = [{ key: 'env_gbuff_new_with_verify', countType: 'NONE', bb: { hp_scale: pct / 100 }, bbStr: { key: 'stardust_greencan' } }];
    items[id].params = { hp_scale: pct / 100 };
  }
  const eid = `eff_stardust_greencan${gold ? '_b' : ''}`;
  if (effects[eid]) {
    effects[eid].desc = desc;
    effects[eid].descRaw = `攻击额外造成<@ba.vup>${pct}%</>生命上限的物理伤害`;
    effects[eid].buffs = items[id] ? items[id].buffs : effects[eid].buffs;
    effects[eid].params = items[id] ? items[id].params : effects[eid].params;
  }
}

// 同行者：9% / 15%
for (const [gold, pct] of [[false, 9], [true, 15]]) {
  const id = `chess_item_stardust_companion_${gold ? 'b' : 'a'}`;
  const ratio = pct / 100;
  if (items[id]) {
    items[id].desc = `造成的伤害无视敌人${pct}%的防御力与${pct}%法术抗性`;
    items[id].descRaw = `造成的伤害无视敌人<@ba.vup>${pct}%</>的防御力与<@ba.vup>${pct}%</>法术抗性`;
    items[id].buffs = [{
      key: 'env_gbuff_new_with_verify', countType: 'NONE',
      bb: { def_penetrate: ratio, magic_resist_penetrate: ratio },
      bbStr: { key: 'act3autochess_equip_acarm140_global_buff', big_hammer: 'none' },
    }];
    items[id].params = { def_penetrate: ratio, magic_resist_penetrate: ratio };
  }
  const eid = `eff_stardust_companion${gold ? '_b' : ''}`;
  if (effects[eid]) {
    effects[eid].desc = items[id] ? items[id].desc : effects[eid].desc;
    effects[eid].descRaw = items[id] ? items[id].descRaw : effects[eid].descRaw;
    effects[eid].buffs = items[id] ? items[id].buffs : effects[eid].buffs;
    effects[eid].params = items[id] ? items[id].params : effects[eid].params;
  }
}

// ---------------------------------------------------------------------------------------------------------------
// 2) 策略
// ---------------------------------------------------------------------------------------------------------------
function putBand(s) {
  const skill = s.skill;
  bands[s.bandId] = {
    bandId: s.bandId, sortId: s.sortId, name: s.name, iconId: s.bandId,
    modeTypeList: null, totalHp: s.totalHp, inactiveModeIds: [],
    effectId: s.effectId, effectName: s.name, desc: s.desc, descRaw: s.descRaw,
    buffs: DUMMY(), params: {}, victorCount: 3, rewardModulus: 1, unlockDesc: null,
    skills: [skill], bandType: 'BONDRELEVANT', bondIds: s.bondIds,
  };
  effects[s.effectId] = {
    effectId: s.effectId, effectType: 'BAND_SKILL', name: s.name, desc: s.desc, descRaw: s.descRaw,
    counterType: 'NONE', continuedRound: -1, decoIconId: null, enemyPrice: 0, buffs: DUMMY(), params: {},
  };
  assets.bands = assets.bands || {};
  assets.bands[s.bandId] = s.icon || '/assets/band/band_gain.png';
}

function skillOf(s, extra) {
  return {
    effectId: s.effectId, type: 'ACTIVE', cost: s.cost, availType: s.availType || 'DEFAULT', availCount: s.availCount || 0,
    unlockType: 'band_skill_load', unlockParam: [], minorUnlock: false, next: null,
    targetType: s.targetType || null, targetFilterType: s.targetFilterType || null,
    targetTip: s.targetTip || null, unusableAtSpecialRecruit: false,
    desc: s.skillDesc, descRaw: s.skillDescRaw, buffs: extra,
  };
}

// 混沌本质（谬因）：点击消耗 3，获得 1 件沙盘·α 或 β；购买哥伦比亚干员资金 -1
putBand({
  bandId: 'band_stardust_hundun', sortId: 9003, name: '混沌本质', totalHp: 24,
  effectId: 'aceffect_stardust_hundun', bondIds: ['columbiaShip'], icon: '/assets/band/band_gain.png',
  desc: '【混沌本质】\n点击使用（消耗3）：获得1件<沙盘·α>或<沙盘·β>，每次购买【哥伦比亚】干员时指令消耗资金-1，使用后指令重置并可再次使用',
  descRaw: '【混沌本质】\n点击使用（消耗<@autochess.dgreen>3</>）：获得<@autochess.dgreen>1</>件<沙盘·α>或<沙盘·β>，每次购买【哥伦比亚】干员时指令消耗资金<@ba.vup>-1</>，使用后指令重置并可再次使用',
  skillDesc: '点击使用（消耗3）：获得1件<沙盘·α>或<沙盘·β>',
  skillDescRaw: '点击使用（消耗<@autochess.dgreen>3</>）：获得<@autochess.dgreen>1</>件<沙盘·α>或<沙盘·β>',
  cost: 3, targetType: 'NO_TARGET',
  skill: skillOf({
    effectId: 'aceffect_stardust_hundun_use', cost: 3, targetType: 'NO_TARGET',
    skillDesc: '点击使用（消耗3）：获得1件<沙盘·α>或<沙盘·β>',
    skillDescRaw: '点击使用（消耗<@autochess.dgreen>3</>）：获得<@autochess.dgreen>1</>件<沙盘·α>或<沙盘·β>',
  }, [{ key: 'stardust_band_hundun', countType: 'NONE', bb: { count: 1 }, bbStr: { key: 'stardust_band_hundun' } }]),
});

// 无忧梦呓（丰川祥子）：拖拽出售我方干员，获得 1 名颂乐人偶，冷却 = 获得干员阶级
putBand({
  bandId: 'band_stardust_wuyou', sortId: 9002, name: '无忧梦呓', totalHp: 22,
  effectId: 'aceffect_stardust_wuyou', bondIds: ['aveMujica'], icon: '/assets/band/band_random.png',
  desc: '【无忧梦呓】\n拖拽使用（消耗0）：选择一名我方干员，将其出售并获得1名【颂乐人偶】干员（等阶不高于当前调度中心，冷却回合数等同于获得干员阶级）',
  descRaw: '【无忧梦呓】\n拖拽使用（消耗<@autochess.dgreen>0</>）：选择一名我方干员，将其出售并获得<@autochess.dgreen>1</>名【颂乐人偶】干员（等阶不高于当前调度中心，冷却回合数等同于获得干员阶级）',
  skillDesc: '拖拽使用（消耗0）：出售选择的我方干员，获得1名【颂乐人偶】干员',
  skillDescRaw: '拖拽使用（消耗<@autochess.dgreen>0</>）：出售选择的我方干员，获得<@autochess.dgreen>1</>名【颂乐人偶】干员',
  cost: 0, targetType: 'COMMON_CHESS', targetFilterType: 'CHAR',
  skill: skillOf({
    effectId: 'aceffect_stardust_wuyou_use', cost: 0, targetType: 'COMMON_CHESS', targetFilterType: 'CHAR',
    availType: 'COOLDOWN', availCount: 1,
    skillDesc: '拖拽使用（消耗0）：出售选择的我方干员，获得1名【颂乐人偶】干员',
    skillDescRaw: '拖拽使用（消耗<@autochess.dgreen>0</>）：出售选择的我方干员，获得<@autochess.dgreen>1</>名【颂乐人偶】干员',
  }, [{ key: 'stardust_band_wuyou', countType: 'NONE', bb: { count: 1 }, bbStr: { key: 'stardust_band_wuyou' } }]),
});

// 蕈菇幻觉（刻俄柏）：拖拽触发目标售出时特质
putBand({
  bandId: 'band_stardust_mogu', sortId: 9004, name: '蕈菇幻觉', totalHp: 20,
  effectId: 'aceffect_stardust_mogu', bondIds: [], icon: '/assets/band/band_random.png',
  desc: '【蕈菇幻觉】\n拖拽使用（消耗0）：选择一名我方干员，触发该干员的<售出时>类特质',
  descRaw: '【蕈菇幻觉】\n拖拽使用（消耗<@autochess.dgreen>0</>）：选择一名我方干员，触发该干员的<售出时>类特质',
  skillDesc: '拖拽使用（消耗0）：触发选择干员的<售出时>类特质',
  skillDescRaw: '拖拽使用（消耗<@autochess.dgreen>0</>）：触发选择干员的<售出时>类特质',
  cost: 0, targetType: 'COMMON_CHESS', targetFilterType: 'CHAR',
  skill: skillOf({
    effectId: 'aceffect_stardust_mogu_use', cost: 0, targetType: 'COMMON_CHESS', targetFilterType: 'CHAR',
    skillDesc: '拖拽使用（消耗0）：触发选择干员的<售出时>类特质',
    skillDescRaw: '拖拽使用（消耗<@autochess.dgreen>0</>）：触发选择干员的<售出时>类特质',
  }, [{ key: 'stardust_band_mogu', countType: 'NONE', bb: {}, bbStr: { key: 'stardust_band_mogu' } }]),
});

// 美梦成真（莫菲斯）：拖拽消耗 1，下场战斗攻击溅射身前一格
putBand({
  bandId: 'band_stardust_meimeng', sortId: 9005, name: '美梦成真', totalHp: 24,
  effectId: 'aceffect_stardust_meimeng', bondIds: [], icon: '/assets/band/band_gain.png',
  desc: '【美梦成真】\n拖拽使用（消耗1）：选择一名我方干员，下场战斗中的每次攻击都会同时对身前一格地块的敌方及我方单位造成伤害',
  descRaw: '【美梦成真】\n拖拽使用（消耗<@autochess.dgreen>1</>）：选择一名我方干员，下场战斗中的每次攻击都会同时对身前一格地块的敌方及我方单位造成伤害',
  skillDesc: '拖拽使用（消耗1）：下场战斗中攻击同时伤害身前一格的敌我单位',
  skillDescRaw: '拖拽使用（消耗<@autochess.dgreen>1</>）：下场战斗中攻击同时伤害身前一格的敌我单位',
  cost: 1, targetType: 'COMMON_CHESS', targetFilterType: 'CHAR',
  skill: skillOf({
    effectId: 'aceffect_stardust_meimeng_use', cost: 1, targetType: 'COMMON_CHESS', targetFilterType: 'CHAR',
    skillDesc: '拖拽使用（消耗1）：下场战斗中攻击同时伤害身前一格的敌我单位',
    skillDescRaw: '拖拽使用（消耗<@autochess.dgreen>1</>）：下场战斗中攻击同时伤害身前一格的敌我单位',
  }, [{ key: 'stardust_band_meimeng', countType: 'NONE', bb: {}, bbStr: { key: 'stardust_band_meimeng' } }]),
});

// ---------------------------------------------------------------------------------------------------------------
// 3) 既有干员盟约 / 阶级修正
// ---------------------------------------------------------------------------------------------------------------
const BOND_FIXES = {
  chess_x_stardust_4183mortis_a: ['aveMujica', 'rimbillitonShip', 'provokeShip'],   // 若叶睦：激发
  chess_x_stardust_4184dolris_a: ['aveMujica', 'docShip'],                          // 三角初华：聚合
  chess_x_stardust_4186tmoris_a: ['aveMujica', 'siracusaShip', 'swiftShip'],        // 八幡海铃：迅捷
  chess_x_stardust_4185amoris_a: ['aveMujica', 'quassusShip'],                      // 祐天寺若麦：崩解
  chess_x_stardust_301cutter_a: ['columbiaShip', 'quassusShip'],                    // 刻刀：哥伦比亚 + 崩解
  chess_x_stardust_204platnm_a: ['kazimierzShip', 'traderShip'],                    // 白金：卡西米尔 + 调度员
  chess_x_stardust_214kafka_a: ['columbiaShip', 'indomShip'],                       // 卡夫卡：哥伦比亚 + 不屈
};
for (const [baseId, bonds] of Object.entries(BOND_FIXES)) {
  const n = chess[baseId];
  if (!n) continue;
  n.bonds = bonds.slice();
  const g = chess[n.goldenId];
  if (g) g.bonds = bonds.slice();
}
// 卡夫卡：3 阶
if (chess['chess_x_stardust_214kafka_a']) {
  for (const id of ['chess_x_stardust_214kafka_a', 'chess_x_stardust_214kafka_b']) {
    const rec = chess[id];
    if (!rec) continue;
    rec.tier = 3;
    const st = config.economy.chessStatus['3'][rec.isGolden ? 'golden' : 'normal'];
    rec.status = { phase: st.phase, level: st.level, skillLevel: st.skillLevel, equipLevel: st.equipLevel };
    rec.price = (config.economy.chessPrice['3'] || {})[rec.isGolden ? 'golden' : 'normal'] ?? rec.price;
  }
}
// 颂乐人偶成员同步（build.mjs 每次会按 bonds 重建 member 列表，这里只是保持数据一致）
for (const id of Object.keys(chess)) {
  if (!id.startsWith('chess_x_stardust_418') || !chess[id]) continue;
  chess[id].bonds = BOND_FIXES[id.replace(/_(a|b)$/, '_a')] || chess[id].bonds;
}

// ---------------------------------------------------------------------------------------------------------------
// 4) 新干员：晓歌 / 九色鹿
// ---------------------------------------------------------------------------------------------------------------
const shortId = (charId) => charId.replace(/^char_/, '').replace(/_/g, '');

function statsAt(charId, status) {
  const u = table[charId];
  if (!u) throw new Error('no character_table ' + charId);
  const frames = u.phases[status.phase - 1].attributesKeyFrames;
  const level = status.level;
  const pick = (lvl) => frames.find((f) => f.level === lvl);
  let a = frames[0], b = frames[frames.length - 1];
  if (level <= a.level) b = a;
  else if (level >= b.level) a = b;
  else {
    for (let i = 1; i < frames.length; i++) {
      if (frames[i].level >= level) { a = frames[i - 1]; b = frames[i]; break; }
    }
  }
  const t = a === b ? 0 : (level - a.level) / (b.level - a.level);
  const mix = (k) => {
    const va = Number(a.data[k]) || 0, vb = Number(b.data[k]) || 0;
    return va + (vb - va) * t;
  };
  const raw = a.data;
  return {
    stats: {
      maxHp: Math.round(mix('maxHp')), atk: Math.round(mix('atk')), def: Math.round(mix('def')),
      res: mix('magicResistance'), cost: raw.cost, blockCnt: raw.blockCnt, bat: raw.baseAttackTime,
      aspd: raw.attackSpeed, respawnTime: raw.respawnTime, spRecovery: raw.spRecoveryPerSec,
      hpRecoveryPerSec: raw.hpRecoveryPerSec, moveSpeed: raw.moveSpeed, tauntLevel: raw.tauntLevel,
      massLevel: raw.massLevel, deployLimit: raw.maxDeployCount, deckStack: raw.maxDeckStackCnt,
    },
    immunities: {
      stun: !!raw.stunImmune, silence: !!raw.silenceImmune, sleep: !!raw.sleepImmune,
      frozen: !!raw.frozenImmune, levitate: !!raw.levitateImmune,
    },
  };
}

const STD_ANIMS = {
  idle: 'Idle', deploy: 'Start',
  attack: { begin: null, loop: 'Attack', end: null },
  attackDown: null,
  skill: { begin: null, loop: 'Skill_1', end: null, index: 0, idle: null },
  die: 'Die', move: null, stun: null,
  skills: {
    0: { begin: null, loop: 'Skill_1', end: null, index: 0, idle: null },
    1: { begin: null, loop: 'Skill_2', end: null, index: 1, idle: null },
    2: { begin: null, loop: 'Attack', end: null, via: 'attack', index: 2, idle: null },
  },
};

function mkdirFor(file) { mkdirSync(dirname(file), { recursive: true }); }

async function download(rel, dest) {
  if (existsSync(dest)) return true;
  try {
    const res = await fetch(`${MIRROR}/${rel}`);
    if (!res.ok) return false;
    mkdirFor(dest);
    writeFileSync(dest, Buffer.from(await res.arrayBuffer()));
    return true;
  } catch { return false; }
}

async function remoteArt(charId, icons) {
  const tries = [
    ['avatars/' + charId + '.png', 'assets/char/avatar/' + charId + '.png'],
    ['avatars/' + charId + '_2.png', 'assets/char/avatar/' + charId + '_2.png'],
    ['portraits/' + charId + '_1.png', 'assets/char/portrait/' + charId + '_1.png'],
    ['portraits/' + charId + '_2.png', 'assets/char/portrait/' + charId + '_2.png'],
  ];
  for (const [rel, dest] of tries) await download(rel, join(PUBLIC, dest));
  for (const side of ['front', 'back']) {
    for (const ext of ['skel', 'atlas', 'png']) {
      await download(`spineassets/character/${charId}/${side}/${charId}.${ext}`,
        join(PUBLIC, `assets/spine/op/${charId}/${side}/${charId}.${ext}`));
    }
  }
  for (const icon of icons) await download(`skills/skill_icon_${icon}.png`, join(PUBLIC, `assets/skill/${icon}.png`));
}

function skillBb(entry) {
  const bb = {};
  for (const b of entry.blackboard || []) bb[b.key] = b.value;
  return bb;
}

function mkSkill(entry, skillType, durationType, duration) {
  const bb = skillBb(entry);
  return {
    skillId: entry.skillId, iconId: entry.skillId, name: entry.name, level: 7,
    desc: entry.description, descRaw: entry.description,
    skillType, durationType, duration,
    spType: entry.spData.spType === 8 ? 'INCREASE_WITH_TIME' : entry.spData.spType,
    spCost: entry.spData.spCost, initSp: entry.spData.initSp,
    maxChargeTime: entry.spData.maxChargeTime, increment: entry.spData.increment,
    bb, bbStr: {}, prefabId: entry.prefabId, rangeId: null, rangeGrid: null,
    trigger: { rule: 'DEFAULT', rawRule: 'DEFAULT', customRangeGrid: null },
    index: 0, overrideTokenKey: null,
  };
}

async function importOperator(spec) {
  const { charId, tier } = spec;
  const idA = `chess_x_stardust_${shortId(charId)}_a`;
  const idB = `chess_x_stardust_${shortId(charId)}_b`;
  if (chess[idA] || chess[idB]) { console.log('skip (exists)', charId); return; }
  const normalSrc = rootChess[spec.template];
  const goldenSrc = rootChess[normalSrc.goldenId];
  if (!normalSrc || !goldenSrc) { console.log('template missing', spec.template); return; }

  const u = table[charId];
  const skillTable = await fetch(SKILL_TABLE_URL).then((r) => r.json());
  const rawSkills = (u.skills || []).map((s) => skillTable[s.skillId].levels[0]);
  const mkSkills = spec.skillKinds.map((k, i) => mkSkill(rawSkills[i], k.type, k.durType, k.duration));
  const defaultSkill = mkSkills[0];

  const traitCand = (u.trait?.candidates?.[0]) || (u.talents?.[0]?.candidates?.slice(-1)[0]);
  const trait = {
    desc: spec.traitDesc || traitCand?.overrideDescripton || traitCand?.description || '',
    descRaw: spec.traitDesc || traitCand?.overrideDescripton || traitCand?.description || '',
    bb: Object.fromEntries((traitCand?.blackboard || []).map((b) => [b.key, b.value])),
    bbStr: {}, rangeGrid: null,
  };

  const mk = (src, isGold, id, status) => {
    const v = clone(src);
    const st = statsAt(charId, status);
    v.chessId = id; v.baseId = idA; v.goldenId = idB; v.isGolden = isGold;
    v.name = spec.name; v.appellation = spec.appellation; v.charId = charId;
    v.tier = tier; v.visible = true; v.isHidden = false; v.isDiy = false;
    v.profession = spec.profession; v.subProfessionId = spec.subProfession; v.subProfessionName = spec.subProfessionName;
    v.position = spec.position; v.nationId = spec.nationId;
    v.bonds = spec.bonds.slice(); v.garrisonIds = [];
    v.rangeId = spec.rangeId; v.rangeGrid = clone(normalSrc.rangeGrid || [[0, 0]]);
    v.dmgType = spec.dmgType; v.attackKind = spec.attackKind;
    v.canHitFly = spec.canHitFly; v.projectile = spec.projectile;
    v.price = (config.economy.chessPrice[String(tier)] || {})[isGold ? 'golden' : 'normal'] ?? v.price;
    v.sellPrice = 1;
    v.status = { phase: status.phase, level: status.level, skillLevel: status.skillLevel, equipLevel: status.equipLevel };
    v.stats = st.stats; v.immunities = st.immunities;
    v.trait = trait;
    v.skill = clone(defaultSkill);
    v.skills = clone(mkSkills);
    v.upgradeChessId = isGold ? null : idB;
    v.upgradeNum = isGold ? 0 : (config.economy.mergeCount ?? 3);
    v.identifier = ++maxIdent; v.shopSortId = ++maxSort;
    return v;
  };

  chess[idA] = mk(normalSrc, false, idA, config.economy.chessStatus[String(tier)].normal);
  chess[idB] = mk(goldenSrc, true, idB, config.economy.chessStatus[String(tier)].golden);

  await remoteArt(charId, [...new Set(mkSkills.map((s) => s.iconId))]);
  const spine = {
    front: {
      skel: `/assets/spine/op/${charId}/front/${charId}.skel`,
      atlas: `/assets/spine/op/${charId}/front/${charId}.atlas`,
      textures: [`/assets/spine/op/${charId}/front/${charId}.png`],
      pma: false, anims: clone(STD_ANIMS),
    },
    back: {
      skel: `/assets/spine/op/${charId}/back/${charId}.skel`,
      atlas: `/assets/spine/op/${charId}/back/${charId}.atlas`,
      textures: [`/assets/spine/op/${charId}/back/${charId}.png`],
      pma: false, anims: clone(STD_ANIMS),
    },
  };
  assets.chars = assets.chars || {};
  assets.chars[charId] = {
    avatar: `/assets/char/avatar/${charId}.png`,
    avatarE2: `/assets/char/avatar/${charId}_2.png`,
    portrait: `/assets/char/portrait/${charId}_1.png`,
    portraitE2: `/assets/char/portrait/${charId}_2.png`,
    spine,
  };
  assets.skills = assets.skills || {};
  for (const s of mkSkills) assets.skills[s.iconId] = `/assets/skill/${s.iconId}.png`;
  console.log('imported', charId, spec.name, 'tier', tier);
}

await importOperator({
  charId: 'char_4019_ncdeer', name: '九色鹿', appellation: 'Nine-Colored Deer', tier: 4,
  profession: 'SUPPORT', subProfession: 'blessing', subProfessionName: '护佑者',
  position: 'RANGED', nationId: 'yan', bonds: ['yanShip', 'traderShip'],
  rangeId: 'y-6', dmgType: 'arts', attackKind: 'ranged', canHitFly: false, projectile: 'none',
  template: 'chess_char_3_15_a',
  skillKinds: [{ type: 'MANUAL', durType: 'NONE', duration: 15 }, { type: 'MANUAL', durType: 'NONE', duration: 5 }],
  traitDesc: '攻击造成法术伤害，技能开启后改为治疗友方单位',
});

// 规程模式默认不载入部分盟约；星尘版本里这些盟约都有干员/策略使用，全部启用。
for (const m of Object.values(config.modes || {}))
  if (Array.isArray(m.inactiveBondIds)) m.inactiveBondIds = [];

writeFileSync(ITEMS, JSON.stringify(items));writeFileSync(EFFECTS, JSON.stringify(effects));
writeFileSync(BANDS, JSON.stringify(bands));
writeFileSync(CHESS, JSON.stringify(chess));
writeFileSync(CONFIG, JSON.stringify(config));
writeFileSync(ASSETS, JSON.stringify(assets));
console.log('batch3 done');
