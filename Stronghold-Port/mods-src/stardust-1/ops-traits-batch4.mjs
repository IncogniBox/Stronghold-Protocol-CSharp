// mods-src/stardust-1/ops-traits-batch4.mjs
// 重返星尘：哥伦比亚 8 名干员调整（2026-12-23）
//   刻刀：1 阶，哥伦比亚/迅捷；<战斗中>每次开启技能使【哥伦比亚】【迅捷】+1/+2（每回合至多 2/4）
//   云迹：2 阶，哥伦比亚/灵巧/奇迹；<开启技能时>自身及身前一名干员已激活盟约 +2/+4（每回合至多 6/12）
//   星源：2 阶，莱茵生命/哥伦比亚/助力；休整期结束自身及层数最多盟约 +2/+4（整备区也生效）；两名即可合成精锐
//   霍尔海雅：5 阶，哥伦比亚/精准；<进入休整期时>获得 1/2 件与自身携带装备最高阶级相同的装备
//   罗比菈塔：3 阶，哥伦比亚/坚守/协防干员；休整期结束同一行每有 1 名干员使同一行干员已激活盟约 +1/+2；进入休整期时随机获得一件阶级=同行干员数的装备（普通不高于调度中心等级）
//   锡兰：3 阶，哥伦比亚/聚合；<战斗中>【哥伦比亚】每 6/3 层，自身及身前一格干员攻击力 +2%
//   涤火杰西卡：4 阶，哥伦比亚/维多利亚/坚守；休整期结束每有一名携带装备干员使【哥伦比亚】【维多利亚】【坚守】+2/+4
//   溯光星源：文案标点对齐
// 用法：node mods-src/stardust-1/ops-traits-batch4.mjs
import { readFileSync, writeFileSync, copyFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const BONDS = join(VDIR, 'bonds.json');
const GARRISONS = join(VDIR, 'garrisons.json');
const CONFIG = join(VDIR, 'config.json');

for (const [src, name] of [[CHESS, 'chess'], [BONDS, 'bonds'], [GARRISONS, 'garrisons']]) {
  copyFileSync(src, join(process.env.TEMP, `before-ops-traits4-${name}.json`));
}

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const write = (p, v) => writeFileSync(p, JSON.stringify(v));
const chess = read(CHESS);
const bonds = read(BONDS);
const garrisons = read(GARRISONS);
const config = read(CONFIG);
const up = (s) => `<@ba.vup>${s}</>`;

function setBonds(base, list) {
  for (const s of ['a', 'b']) {
    const rec = chess[`${base}_${s}`];
    if (!rec) { console.log(`! 缺棋子 ${base}_${s}`); continue; }
    rec.bonds = list.slice();
  }
  console.log(`~ ${base} bonds=${list.join(',')}`);
}
function applyTier(rec, tier, golden) {
  const st = config.economy.chessStatus[String(tier)][golden ? 'golden' : 'normal'];
  rec.tier = tier;
  rec.price = (config.economy.chessPrice[String(tier)] || {})[golden ? 'golden' : 'normal'] ?? rec.price;
  rec.sellPrice = (config.economy.chessSell[String(tier)] || {})[golden ? 'golden' : 'normal'] ?? rec.sellPrice;
  rec.status = { phase: st.phase, level: st.level, skillLevel: st.skillLevel, equipLevel: st.equipLevel };
}
function setGarrison(gid, patch) {
  const g = garrisons[gid];
  if (!g) { console.log(`! 缺 garrison ${gid}`); return; }
  Object.assign(g, patch);
  console.log(`~ ${gid}`);
}

// ---- 1) 刻刀 ----
setBonds('chess_x_stardust_301cutter', ['columbiaShip', 'swiftShip']);
for (const [gid, n, cap] of [['garrison_x_stardust_301cutter_a', 1, 2], ['garrison_x_stardust_301cutter_b', 2, 4]]) {
  setGarrison(gid, {
    desc: `<战斗中>每次开启技能时使已激活的【哥伦比亚】【迅捷】层数+${n}（每回合至多叠加${cap}层）`,
    descRaw: `<战斗中>每次开启技能时使已激活的【哥伦比亚】【迅捷】层数${up(`+${n}`)}（每回合至多叠加${cap}层）`,
    eventType: 'IN_BATTLE', eventTypeDesc: '持续叠加', eventTypeIcon: 'icon_bond',
    effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT', battleRuneKey: null,
    bb: {}, bbStr: { garrison_key: gid },
  });
}

// ---- 2) 云迹 ----
setBonds('chess_char_2_11', ['columbiaShip', 'skillfulShip', 'miraShip']);
for (const [gid, n, cap] of [['garrison_104_a', 2, 6], ['garrison_104_b', 4, 12]]) {
  setGarrison(gid, {
    desc: `<开启技能时>使自身及身前一名干员已激活的盟约层数+${n}（每回合至多叠加${cap}层）`,
    descRaw: `<开启技能时>使自身及身前一名干员已激活的盟约层数${up(`+${n}`)}（每回合至多叠加${cap}层）`,
    eventType: 'IN_BATTLE', eventTypeDesc: '持续叠加', eventTypeIcon: 'icon_bond',
    effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT', battleRuneKey: null,
    bb: {}, bbStr: { garrison_key: gid },
  });
}

// ---- 3) 星源 ----
setBonds('chess_char_2_22', ['rhineShip', 'columbiaShip', 'deputShip']);
if (chess['chess_char_2_22_a']) chess['chess_char_2_22_a'].upgradeNum = 2;
for (const [gid, n] of [['garrison_x_stardust_135halo_a', 2], ['garrison_x_stardust_135halo_b', 4]]) {
  setGarrison(gid, {
    desc: `<休整期结束时>使自身及当前已激活且层数最多的盟约层数+${n}（此干员在整备区也生效）；只需两名干员即可合成精锐`,
    descRaw: `<休整期结束时>使自身及当前已激活且层数最多的盟约层数${up(`+${n}`)}（此干员在整备区也生效）；只需两名干员即可合成精锐`,
  });
}

// ---- 4) 霍尔海雅 ----
setBonds('chess_char_4_18', ['columbiaShip', 'preciShip']);
for (const s of ['a', 'b']) {
  const rec = chess[`chess_char_4_18_${s}`];
  if (rec) applyTier(rec, 5, s === 'b');
}
for (const [gid, txt] of [['garrison_x_stardust_4027heyak_a', '一件'], ['garrison_x_stardust_4027heyak_b', '两件']]) {
  setGarrison(gid, {
    desc: `<进入休整期时>获得${txt}与自身携带装备最高阶级相同的装备`,
    descRaw: `<进入休整期时>获得${txt}与自身携带装备最高阶级相同的装备`,
    eventType: 'SERVER_PREP_START', eventTypeDesc: '整备能力', eventTypeIcon: 'icon_gold',
    effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT', battleRuneKey: null,
    bb: {}, bbStr: { garrison_key: gid },
  });
}

// ---- 5) 罗比菈塔 ----
setBonds('chess_char_3_19', ['columbiaShip', 'steadShip', 'emptyShip']);
for (const [gid, n, elite] of [['garrison_110_a', 1, false], ['garrison_110_b', 2, true]]) {
  const tail = elite ? '' : '（不高于当前调度中心等级）';
  setGarrison(gid, {
    desc: `<休整期结束时>同一行每有1名干员，使同一行干员已激活的盟约层数+${n}；<进入休整期时>随机获得一件阶级等同于同一行干员数量的装备${tail}`,
    descRaw: `<休整期结束时>同一行每有1名干员，使同一行干员已激活的盟约层数${up(`+${n}`)}；<进入休整期时>随机获得一件阶级等同于同一行干员数量的装备${tail}`,
    effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT',
    bb: {}, bbStr: { garrison_key: gid },
  });
}

// ---- 6) 锡兰 ----
for (const [gid, step] of [['garrison_x_stardust_348ceylon_a', 6], ['garrison_x_stardust_348ceylon_b', 3]]) {
  setGarrison(gid, {
    desc: `<战斗中>【哥伦比亚】每叠加${step}层，自身及身前一格干员的攻击力+2%`,
    descRaw: `<战斗中>【哥伦比亚】每叠加${step}层，自身及身前一格干员的攻击力${up('+2%')}`,
  });
}

// ---- 7) 涤火杰西卡 ----
setBonds('chess_char_4_14', ['columbiaShip', 'victoriaShip', 'steadShip']);
for (const [gid, n] of [['garrison_x_stardust_1034jesca2_a', 2], ['garrison_x_stardust_1034jesca2_b', 4]]) {
  setGarrison(gid, {
    desc: `<休整期结束时>场上每有一名携带装备的干员，使已激活的【哥伦比亚】【维多利亚】【坚守】层数+${n}`,
    descRaw: `<休整期结束时>场上每有一名携带装备的干员，使已激活的【哥伦比亚】【维多利亚】【坚守】层数${up(`+${n}`)}`,
  });
}

// ---- 8) 溯光星源：标点对齐 ----
for (const [gid, n1, cap1, n2, cap2] of [
  ['garrison_x_stardust_1047halo2_a', 2, 16, 3, 12],
  ['garrison_x_stardust_1047halo2_b', 4, 32, 6, 24],
]) {
  setGarrison(gid, {
    desc: `<休整期结束时>本回合每消耗3资金，使已激活的【莱茵生命】【奥术】层数+${n1}（每回合至多叠加${cap1}层），本回合每获得过一件装备，使已激活的【哥伦比亚】层数+${n2}（每回合至多叠加${cap2}层）`,
    descRaw: `<休整期结束时>本回合每消耗3资金，使已激活的【莱茵生命】【奥术】层数${up(`+${n1}`)}（每回合至多叠加${cap1}层），本回合每获得过一件装备，使已激活的【哥伦比亚】层数${up(`+${n2}`)}（每回合至多叠加${cap2}层）`,
  });
}

// ---- 盟约成员同步 ----
const AFFECTED_BONDS = [
  'columbiaShip', 'swiftShip', 'quassusShip', 'skillfulShip', 'miraShip', 'rhineShip',
  'deputShip', 'preciShip', 'arcaneShip', 'steadShip', 'emptyShip', 'victoriaShip',
  'blacksteelShip', 'docShip',
];
for (const bondId of AFFECTED_BONDS) {
  const bond = bonds[bondId];
  if (!bond) { console.log(`! 缺盟约 ${bondId}`); continue; }
  const members = [];
  for (const rec of Object.values(chess)) {
    if (!rec || rec.isGolden || rec.visible === false || rec.isHidden) continue;
    if (Array.isArray(rec.bonds) && rec.bonds.includes(bondId)) members.push(rec.chessId);
  }
  bond.members = members;
  bond.visibleMembers = members.slice();
  console.log(`~ ${bondId} members=${members.length}`);
}

write(CHESS, chess);
write(BONDS, bonds);
write(GARRISONS, garrisons);
console.log('done');
