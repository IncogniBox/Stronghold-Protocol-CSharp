// mods-src/stardust-1/ops-traits-batch3.mjs
// 重返星尘：雷姆必拓 6 名干员调整（2026-12-22）
//   霜叶：1 阶，雷姆必拓/灵巧；<获得时>【雷姆必拓】【灵巧】+2/+4
//   暴行：3 阶，雷姆必拓/助力；<售出时>场上已激活盟约 +5/+10，获得雷姆必拓罐头，极小概率博士投影
//   蜜莓：2 阶，雷姆必拓/聚合；<休整期结束时>场上每有 1 名不同【雷姆必拓】干员，自身已激活盟约 +3/+4（每回合至多 12/24）
//   寒芒克洛丝：3 阶，雷姆必拓/精准/协防干员；攻击命中同一目标时下一击伤害 +5%（雷姆必拓每 20 层 +1%），至多 10 层，换目标重置
//   黑：4 阶，哥伦比亚/雷姆必拓/崩解；<开启技能时>自身及周围四格干员已激活盟约 +3/+6（每场战斗至多 1 次）
//   珊比：4 阶，哥伦比亚/激发/坚守；<售出时>随机获得一名场上【雷姆必拓】干员（≤调度中心等级，不能是自己）/ 精锐获得一名“开拓心”干员
// 用法：node mods-src/stardust-1/ops-traits-batch3.mjs
import { readFileSync, writeFileSync, copyFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const BONDS = join(VDIR, 'bonds.json');
const GARRISONS = join(VDIR, 'garrisons.json');
const CONFIG = join(VDIR, 'config.json');

for (const [src, name] of [[CHESS, 'chess'], [BONDS, 'bonds'], [GARRISONS, 'garrisons']]) {
  copyFileSync(src, join(process.env.TEMP, `before-ops-traits3-${name}.json`));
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

// ---- 1) 霜叶 ----
for (const [gid, n] of [['garrison_x_stardust_193frostl_a', 2], ['garrison_x_stardust_193frostl_b', 4]]) {
  setGarrison(gid, {
    desc: `<获得时>【雷姆必拓】【灵巧】层数+${n}`,
    descRaw: `<获得时>【雷姆必拓】【灵巧】层数${up(`+${n}`)}`,
  });
}

// ---- 2) 暴行 ----
setBonds('chess_x_stardust_230savage', ['rimbillitonShip', 'deputShip']);
for (const s of ['a', 'b']) {
  const rec = chess[`chess_x_stardust_230savage_${s}`];
  if (rec) applyTier(rec, 3, s === 'b');
}
for (const [gid, n] of [['garrison_x_stardust_230savage_a', 5], ['garrison_x_stardust_230savage_b', 10]]) {
  setGarrison(gid, {
    desc: `<售出时>场上已激活的盟约层数+${n}，获得一件“雷姆必拓罐头”，极小概率获得一件“博士投影”`,
    descRaw: `<售出时>场上已激活的盟约层数${up(`+${n}`)}，获得一件“雷姆必拓罐头”，极小概率获得一件“博士投影”`,
  });
}

// ---- 3) 蜜莓 ----
for (const [gid, n, cap] of [['garrison_x_stardust_449glider_a', 3, 12], ['garrison_x_stardust_449glider_b', 4, 24]]) {
  setGarrison(gid, {
    desc: `<休整期结束时>场上每有1名不同的【雷姆必拓】干员，使自身已激活的盟约层数+${n}（每回合至多叠加${cap}层）`,
    descRaw: `<休整期结束时>场上每有1名不同的【雷姆必拓】干员，使自身已激活的盟约层数${up(`+${n}`)}（每回合至多叠加${cap}层）`,
  });
}

// ---- 4) 寒芒克洛丝 ----
setBonds('chess_x_stardust_1021kroos2', ['rimbillitonShip', 'preciShip', 'emptyShip']);
for (const gid of ['garrison_x_stardust_1021kroos2_a', 'garrison_x_stardust_1021kroos2_b']) {
  setGarrison(gid, {
    desc: '<战斗中>攻击命中同一目标时使下一击造成的伤害提高5%（【雷姆必拓】每叠加20层使该效果+1%）至多叠加10层，攻击目标变更时重置',
    descRaw: `<战斗中>攻击命中同一目标时使下一击造成的伤害提高${up('5%')}（【雷姆必拓】每叠加20层使该效果${up('+1%')}）至多叠加10层，攻击目标变更时重置`,
  });
}

// ---- 5) 黑 ----
for (const [gid, n] of [['garrison_x_stardust_340shwaz_a', 3], ['garrison_x_stardust_340shwaz_b', 6]]) {
  setGarrison(gid, {
    desc: `<开启技能时>自身及周围四格干员已激活的盟约层数+${n}（每场战斗至多触发1次）`,
    descRaw: `<开启技能时>自身及周围四格干员已激活的盟约层数${up(`+${n}`)}（每场战斗至多触发1次）`,
  });
}

// ---- 6) 珊比 ----
setBonds('chess_x_stardust_4235thumpy', ['rimbillitonShip', 'provokeShip', 'steadShip']);
{
  const a = '<售出时>随机获得一名场上的【雷姆必拓】干员（不高于当前调度中心等级；无法获得自身）';
  const b = '<售出时>获得一名“开拓心”干员';
  for (const [gid, desc] of [['garrison_x_stardust_4235thumpy_a', a], ['garrison_x_stardust_4235thumpy_b', b]]) {
    setGarrison(gid, {
      desc, descRaw: desc,
      eventType: 'SERVER_CHESS_SOLD', eventTypeDesc: '整备能力', eventTypeIcon: 'icon_gold',
      effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT', battleRuneKey: null,
      bb: {}, bbStr: { garrison_key: gid },
    });
  }
}

// ---- 盟约成员同步 ----
const AFFECTED_BONDS = [
  'rimbillitonShip', 'skillfulShip', 'deputShip', 'miraShip', 'docShip',
  'preciShip', 'emptyShip', 'columbiaShip', 'quassusShip', 'provokeShip', 'steadShip',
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
