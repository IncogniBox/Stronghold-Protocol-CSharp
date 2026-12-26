// mods-src/stardust-1/apply-operator-doc.mjs
// 2026-12-11：按《新增干员》文档统一重返星尘版本的干员阶级、盟约与特质（garrison）。
//   - 特质写进 garrisons.json，并通过 chess.garrisonIds 关联（不是 chess.trait，那是“特性”）。
//   - 行为在 C#（StardustTraits 战斗侧 / StardustBondsMeta 备战侧）按 charId 实现；
//     这里的 garrison 用 effectKey = STARDUST_DOC_TRAIT（未注册 handler），只负责卡面展示，
//     避免和 C# 实现重复结算。
//   - 盟约成员表（bonds.json 的 members）同步增删。
// 用法：node mods-src/stardust-1/apply-operator-doc.mjs && node mods-src/stardust-1/build.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const CONFIG = join(VDIR, 'config.json');
const GARRISONS = join(VDIR, 'garrisons.json');
const BONDS = join(VDIR, 'bonds.json');

const chess = JSON.parse(readFileSync(CHESS, 'utf8'));
const config = JSON.parse(readFileSync(CONFIG, 'utf8'));
const garrisons = JSON.parse(readFileSync(GARRISONS, 'utf8'));
const bonds = JSON.parse(readFileSync(BONDS, 'utf8'));

const EVENT = {
  battle: ['IN_BATTLE', '持续叠加', 'icon_bond'],
  gain: ['SERVER_GAIN', '单次叠加', 'icon_bond'],
  refresh: ['SERVER_REFRESH_SHOP', '持续叠加', 'icon_bond'],
  sold: ['SERVER_CHESS_SOLD', '持续叠加', 'icon_bond'],
  prepStart: ['SERVER_PREP_START', '整备能力', 'icon_gold'],
  prepEnd: ['SERVER_PREP_FIN', '整备能力', 'icon_gold'],
};

// 文档条目。bonds 用引擎 id；n/e 为普通 / 精锐化特质文本；ev 见 EVENT。
const DOC = [
  {
    name: '丰川祥子', charId: 'char_4182_oblvns', tier: 6, bonds: ['aveMujica', 'miraShip'], ev: 'battle',
    n: '<战斗中>攻击范围内每有一名敌人被击倒使场上所有【颂乐人偶】干员已激活的盟约层数+1（每回合至多触发4次）',
    e: '<战斗中>攻击范围内每有一名敌人被击倒使场上所有【颂乐人偶】干员已激活的盟约层数+2（每回合至多触发4次）',
  },
  {
    name: '若叶睦', charId: 'char_4183_mortis', tier: 5, bonds: ['aveMujica', 'rimbillitonShip', 'provokeShip'], ev: 'battle',
    n: '<战斗中>受到伤害时使自身已激活的盟约层数+2（每回合至多叠加16层）',
    e: '<战斗中>受到伤害时使自身已激活的盟约层数+4（每回合至多叠加32层）',
  },
  {
    name: '三角初华', charId: 'char_4184_dolris', tier: 4, bonds: ['aveMujica', 'docShip'], ev: 'gain',
    n: '<获得时>下一名干员购买的价格-1',
    e: '<获得时>下一名干员购买的价格-2',
  },
  {
    name: '八幡海铃', charId: 'char_4186_tmoris', tier: 3, bonds: ['aveMujica', 'siracusaShip', 'swiftShip'], ev: 'refresh',
    n: '<刷新时>使自身已激活盟约层数+2（每回合至多叠加4层）',
    e: '<刷新时>使自身已激活盟约层数+4（每回合至多叠加8层）',
  },
  {
    name: '祐天寺若麦', charId: 'char_4185_amoris', tier: 2, bonds: ['aveMujica', 'quassusShip'], ev: 'sold',
    n: '<售出时>获得1次特殊刷新，下次刷新至少出现一名【颂乐人偶】干员',
    e: '<售出时>获得1次特殊刷新，下次刷新至少出现两名【颂乐人偶】干员',
  },
  {
    name: '刻刀', charId: 'char_301_cutter', tier: 1, bonds: ['columbiaShip', 'quassusShip'], ev: 'sold',
    n: '<售出时>【哥伦比亚】【崩解】层数+1（每次触发后升级，至多叠加8层）',
    e: '<售出时>【哥伦比亚】【崩解】层数+1（每次触发后升级，至多叠加8层）',
  },
  {
    name: '火神', charId: 'char_163_hpsts', tier: 2, bonds: ['quassusShip', 'steadShip'], ev: 'prepEnd',
    n: '<休整期结束时>自身及身后一格干员每携带1件装备使【崩解】【坚守】层数+1',
    e: '<休整期结束时>自身及身后一格干员每携带1件装备使【崩解】【坚守】层数+2',
  },
  {
    name: '黑', charId: 'char_340_shwaz', tier: 4, bonds: ['columbiaShip', 'rimbillitonShip', 'quassusShip'], ev: 'battle',
    n: '<战斗中>开启技能时使自身周围四格干员已激活的盟约层数+2（同一盟约每回合至多叠加8层）',
    e: '<战斗中>开启技能时使自身周围四格干员已激活的盟约层数+4（同一盟约每回合至多叠加16层）',
  },
  {
    name: '泥岩', charId: 'char_311_mudrok', tier: 4, bonds: ['quassusShip', 'soloShip'], ev: 'battle',
    n: '<战斗中>【崩解】每叠加3层，本干员生命上限与攻击力+1%',
    e: '<战斗中>【崩解】每叠加3层，本干员生命上限与攻击力+2%',
  },
  {
    name: '刻俄柏', charId: 'char_2013_cerber', tier: 5, bonds: ['quassusShip', 'preciShip'], ev: 'battle',
    n: '<战斗中>每击倒一名敌人使已激活的【崩解】层数+2（每回合至多叠加16层）、【精准】层数+1（每回合至多叠加8层）',
    e: '<战斗中>每击倒一名敌人使已激活的【崩解】层数+4（每回合至多叠加32层）、【精准】层数+2（每回合至多叠加16层）',
  },
  {
    name: '维什戴尔', charId: 'char_1035_wisdel', tier: 6, bonds: ['quassusShip', 'provokeShip'], ev: 'battle',
    n: '<战斗中>获得身前一格干员的第一盟约（不改变当前盟约的激活状态）',
    e: '<战斗中>获得身前一格干员的全部盟约（不改变当前盟约的激活状态）',
  },
  {
    name: '予愿安洁莉娜', charId: 'char_1015_aglna2', tier: 6, bonds: ['siracusaShip', 'rimbillitonShip', 'skillfulShip'], ev: 'battle',
    n: '<战斗中>【叙拉古】【雷姆必拓】每叠加100层，本干员攻击时额外造成1次攻击力50%的伤害',
    e: '<战斗中>【叙拉古】【雷姆必拓】每叠加100层，本干员攻击时额外造成1次攻击力100%的伤害',
  },
  {
    name: '珊比', charId: 'char_4235_thumpy', tier: 5, bonds: ['rimbillitonShip', 'steadShip'], ev: 'prepStart',
    n: '<进入休整期时>触发身后一格的其他干员的“售出时”类效果',
    e: '<进入休整期时>触发身后两格的其他干员的“售出时”类效果',
  },
  {
    name: '莱伊', charId: 'char_4117_ray', tier: 4, bonds: ['rimbillitonShip', 'swiftShip'], ev: 'battle',
    n: '身前一格干员若为“战斗中”特质，本干员的特质与其相同',
    e: '身前一格干员若为“战斗中”特质，本干员的特质与其相同',
  },
  {
    name: '暴行', charId: 'char_230_savage', tier: 2, bonds: ['rimbillitonShip'], ev: 'sold',
    n: '<售出时>已激活的盟约层数+3，获得1件雷姆必拓罐头，极小概率获得1件博士投影',
    e: '<售出时>已激活的盟约层数+6，获得1件雷姆必拓罐头，极小概率获得1件博士投影',
  },
  {
    name: '蜜莓', charId: 'char_449_glider', tier: 2, bonds: ['rimbillitonShip', 'docShip'], ev: 'prepEnd',
    n: '<休整期结束时>场上每有1名不同的【雷姆必拓】干员使自身已激活的盟约层数+2（每回合至多叠加6层）',
    e: '<休整期结束时>场上每有1名不同的【雷姆必拓】干员使自身已激活的盟约层数+4（每回合至多叠加12层）',
  },
  {
    name: '九色鹿', charId: 'char_4019_ncdeer', tier: 4, bonds: ['traderShip', 'yanShip'], ev: 'prepStart',
    n: '<进入休整期时>下一名干员的购买价格-1（此干员在整备区也生效）',
    e: '<进入休整期时>下一名干员的购买价格-2（此干员在整备区也生效）',
  },
  {
    name: '白金', charId: 'char_204_platnm', tier: 3, bonds: ['kazimierzShip', 'traderShip'], ev: 'prepEnd',
    n: '<休整期结束时>获得身前一格【卡西米尔】干员的附加盟约（会改变当前盟约的激活状态）',
    e: '<休整期结束时>获得身前一格【卡西米尔】干员的所有盟约（会改变当前盟约的激活状态）',
  },
  {
    name: '锡兰', charId: 'char_348_ceylon', tier: 3, bonds: ['columbiaShip', 'docShip'], ev: 'battle',
    n: '<战斗中>每次开启技能时使自身及身前一格【哥伦比亚】干员已激活的盟约层数+2（每回合至多叠加4层）',
    e: '<战斗中>每次开启技能时使自身及身前一格【哥伦比亚】干员已激活的盟约层数+4（每回合至多叠加8层）',
  },
  {
    name: '谬因', charId: 'char_4229_aphris', tier: 6, bonds: ['columbiaShip', 'arcaneShip'], ev: 'battle',
    n: '<战斗中>【哥伦比亚】每叠加10层，本干员携带的装备效果+1%',
    e: '<战斗中>【哥伦比亚】每叠加5层，本干员携带的装备效果+1%',
  },
  {
    name: '卡夫卡', charId: 'char_214_kafka', tier: 3, bonds: ['columbiaShip', 'provokeShip'], ev: 'sold',
    n: '<售出时>自身所属盟约层数+6（无需激活盟约）',
    e: '<售出时>自身所属盟约层数+12（无需激活盟约）',
  },
  {
    name: '寒芒克洛丝', charId: 'char_1021_kroos2', tier: 3, bonds: ['rimbillitonShip', 'preciShip'], ev: 'battle',
    n: '造成的伤害变为弱点伤害（根据敌人的防御力与法术抗性变换伤害类型）',
    e: '造成的伤害变为弱点伤害（根据敌人的防御力与法术抗性变换伤害类型）',
  },
  {
    name: '霜叶', charId: 'char_193_frostl', tier: 1, bonds: ['rimbillitonShip', 'skillfulShip'], ev: 'gain',
    n: '<获得时>【哥伦比亚】【灵巧】层数+2',
    e: '<获得时>【哥伦比亚】【灵巧】层数+4',
  },
  {
    name: '阿米娅', charId: 'char_1037_amiya3', tier: 5, bonds: ['rimbillitonShip', 'miraShip'], ev: 'battle',
    n: '<战斗中>身前一格干员提升盟约层数时，每次提升的层数额外+1',
    e: '<战斗中>身前一格干员提升盟约层数时，每次提升的层数额外+2',
  },
  {
    name: '可露希尔', charId: 'char_4228_closur', tier: 5, bonds: ['investShip', 'traderShip'], ev: 'prepEnd',
    n: '<休整期结束时>本回合每获得过一名干员，使已激活的【投资人】【调度员】层数+2（每回合至多叠加16层）',
    e: '<休整期结束时>本回合每获得过一名干员，使已激活的【投资人】【调度员】层数+4（每回合至多叠加32层）',
  },
  {
    name: '星极', charId: 'char_274_astesi', tier: 2, bonds: ['columbiaShip', 'miraShip'], ev: 'battle',
    n: '只需两名本干员即可合成精锐',
    e: '只需两名本干员即可合成精锐',
  },
  {
    name: '星源', charId: 'char_135_halo', tier: 2, bonds: ['columbiaShip', 'deputShip'], ev: 'prepEnd',
    n: '<休整期结束时>使自身及当前已激活且层数最多的盟约层数+2（此干员在整备区也生效）',
    e: '<休整期结束时>使自身及当前已激活且层数最多的盟约层数+4（此干员在整备区也生效）',
  },
  {
    name: '霍尔海雅', charId: 'char_4027_heyak', tier: 4, bonds: ['columbiaShip', 'arcaneShip', 'preciShip'], ev: 'battle',
    n: '<战斗中>每次开启技能时使自身已激活的盟约层数+4（每场战斗至多叠加8层）',
    e: '<战斗中>每次开启技能时使自身已激活的盟约层数+8（每场战斗至多叠加16层）',
  },
  {
    name: '涤火杰西卡', charId: 'char_1034_jesca2', tier: 4, bonds: ['columbiaShip', 'victoriaShip', 'steadShip'], ev: 'prepEnd',
    n: '<休整期结束时>场上每有一名携带装备的干员，使已激活的【维多利亚】【哥伦比亚】中最高的一项及【坚守】层数+2',
    e: '<休整期结束时>场上每有一名携带装备的干员，使已激活的【维多利亚】【哥伦比亚】中最高的一项及【坚守】层数+4',
  },
  {
    name: '溯光星源', charId: 'char_1047_halo2', tier: 5, bonds: ['columbiaShip', 'arcaneShip', 'swiftShip'], ev: 'prepEnd',
    n: '<休整期结束时>本回合每消耗3资金，使已激活的【哥伦比亚】【奥术】层数+2（每回合至多叠加16层）',
    e: '<休整期结束时>本回合每消耗3资金，使已激活的【哥伦比亚】【奥术】层数+4（每回合至多叠加32层）',
  },
];

const short = (charId) => charId.replace(/^char_/, '').replace(/_/g, '');

const normals = new Map();
for (const v of Object.values(chess)) {
  if (!v || v.isGolden) continue;
  if (!normals.has(v.name)) normals.set(v.name, v);
}

const report = [];
for (const d of DOC) {
  const n = normals.get(d.name);
  if (!n) { report.push(`MISSING ${d.name}`); continue; }
  const g = chess[n.goldenId];
  if (!g) { report.push(`MISSING GOLDEN ${d.name}`); continue; }
  const oldBonds = Array.isArray(n.bonds) ? n.bonds.slice() : [];

  const [eventType, eventTypeDesc, eventTypeIcon] = EVENT[d.ev];
  const base = `garrison_x_stardust_${short(d.charId)}`;
  const mk = (suffix, desc, chessId) => {
    const id = `${base}_${suffix}`;
    garrisons[id] = {
      garrisonId: id,
      desc,
      descRaw: desc,
      eventType,
      eventTypeDesc,
      eventTypeIcon,
      effectType: 'STARDUST_DOC_TRAIT',
      effectKey: 'STARDUST_DOC_TRAIT',
      battleRuneKey: null,
      charLevel: 0,
      bb: {},
      bbStr: { garrison_key: id },
      owners: [chessId],
    };
    return id;
  };
  const ga = mk('a', d.n, n.chessId);
  const gb = mk('b', d.e, g.chessId);

  for (const [rec, gid] of [[n, ga], [g, gb]]) {
    rec.tier = d.tier;
    const price = config.economy?.chessPrice?.[String(d.tier)];
    const sell = config.economy?.chessSell?.[String(d.tier)];
    if (price) rec.price = price[rec.isGolden ? 'golden' : 'normal'];
    if (sell) rec.sellPrice = sell[rec.isGolden ? 'golden' : 'normal'];
    rec.bonds = d.bonds.slice();
    rec.garrisonIds = [gid];
  }

  // 盟约成员表：加入本条目的盟约，并从“原有但已不属于它”的盟约里移除（只动本棋子 id）。
  for (const bid of d.bonds) {
    const b = bonds[bid];
    if (!b) { report.push(`NO BOND ${bid} (${d.name})`); continue; }
    b.members = Array.isArray(b.members) ? b.members : [];
    if (!b.members.includes(n.chessId)) b.members.push(n.chessId);
  }
  for (const bid of oldBonds) {
    if (d.bonds.includes(bid)) continue;
    const b = bonds[bid];
    if (!b || !Array.isArray(b.members)) continue;
    b.members = b.members.filter((x) => x !== n.chessId);
  }

  report.push(`${d.name} tier=${d.tier} bonds=${d.bonds.join(',')} cfg=${eventType} ${ga}/${gb}`);
}

writeFileSync(CHESS, JSON.stringify(chess));
writeFileSync(GARRISONS, JSON.stringify(garrisons));
writeFileSync(BONDS, JSON.stringify(bonds));
console.log(report.join('\n'));
