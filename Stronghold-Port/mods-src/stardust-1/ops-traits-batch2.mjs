// mods-src/stardust-1/ops-traits-batch2.mjs
// 重返星尘：5 名干员调整（2026-12-22）
//   泥岩：3 阶，整合运动/不屈/独行；获得或消耗护盾时【不屈】+4（每回合至多 16）；开技能时【整合运动】+3（每回合至多 12）
//   塔露拉：6 阶，整合运动/乌萨斯/奥术；乌萨斯强化不变；每有一名敌人触发元素损伤时【整合运动】+2/+4（每回合至多 18/36）
//   弑君者：4 阶，整合运动/乌萨斯/突袭；攻击范围内敌人陷入眩晕时自身已激活盟约 +3/+6（每场 12/24）
//   焰影苇草：5 阶，塔拉/维多利亚/精准；塔拉干员击倒敌人使其已激活盟约 +4/+8（每名塔拉干员每回合至多 8/16）
//   溯光星源：5 阶，莱茵生命/哥伦比亚/奥术；每消耗 3 资金使莱茵生命+奥术 +2/+4（至多 16/32）；每获得一件装备使哥伦比亚 +3/+6（至多 12/24）
// 用法：node mods-src/stardust-1/ops-traits-batch2.mjs
import { readFileSync, writeFileSync, copyFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const BONDS = join(VDIR, 'bonds.json');
const GARRISONS = join(VDIR, 'garrisons.json');
const CONFIG = join(VDIR, 'config.json');

for (const [src, name] of [[CHESS, 'chess'], [BONDS, 'bonds'], [GARRISONS, 'garrisons']]) {
  copyFileSync(src, join(process.env.TEMP, `before-ops-traits2-${name}.json`));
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

// ---- 1) 泥岩 ----
setBonds('chess_x_stardust_311mudrok', ['reunionShip', 'indomShip', 'soloShip']);
for (const s of ['a', 'b']) {
  const rec = chess[`chess_x_stardust_311mudrok_${s}`];
  if (rec) applyTier(rec, 3, s === 'b');
}
{
  const desc = '<战斗中>获得或消耗护盾被时使已激活的【不屈】层数+4（每回合至多叠加16层）；<开启技能时>使已激活的【整合运动】层数+3（每回合至多叠加12层）';
  const descRaw = `<战斗中>获得或消耗护盾被时使已激活的【不屈】层数${up('+4')}（每回合至多叠加16层）；<开启技能时>使已激活的【整合运动】层数${up('+3')}（每回合至多叠加12层）`;
  for (const gid of ['garrison_x_stardust_311mudrok_a', 'garrison_x_stardust_311mudrok_b']) {
    setGarrison(gid, { desc, descRaw, bb: {}, bbStr: { garrison_key: gid } });
  }
}

// ---- 2) 塔露拉 ----
setBonds('chess_char_6_16', ['reunionShip', 'ursusShip', 'arcaneShip']);
for (const [gid, n, cap] of [['garrison_23_a', 2, 18], ['garrison_23_b', 4, 36]]) {
  const g = garrisons[gid];
  const base = (g.desc || '').replace(/；<战斗中>每有一名敌人触发元素损伤时[\s\S]*$/, '');
  const baseRaw = (g.descRaw || '').replace(/；<战斗中>每有一名敌人触发元素损伤时[\s\S]*$/, '');
  setGarrison(gid, {
    desc: `${base}；<战斗中>每有一名敌人触发元素损伤时使已激活的【整合运动】层数+${n}（每回合至多叠加${cap}层）`,
    descRaw: `${baseRaw}；<战斗中>每有一名敌人触发元素损伤时使已激活的【整合运动】层数${up(`+${n}`)}（每回合至多叠加${cap}层）`,
  });
}

// ---- 3) 弑君者 ----
setBonds('chess_x_stardust_1502crosly', ['reunionShip', 'ursusShip', 'raidShip']);
for (const [gid, n, cap] of [['garrison_x_stardust_1502crosly_a', 3, 12], ['garrison_x_stardust_1502crosly_b', 6, 24]]) {
  setGarrison(gid, {
    desc: `<战斗中>攻击范围内敌人陷入眩晕时使自身已激活的盟约层数+${n}（每场战斗至多叠加${cap}层）`,
    descRaw: `<战斗中>攻击范围内敌人陷入眩晕时使自身已激活的盟约层数${up(`+${n}`)}（每场战斗至多叠加${cap}层）`,
    bb: { bond_add_count: n, max_add_count_per_battle: cap },
  });
}

// ---- 4) 焰影苇草 ----
for (const [gid, n, cap] of [['garrison_x_stardust_1020reed2_a', 4, 8], ['garrison_x_stardust_1020reed2_b', 8, 16]]) {
  setGarrison(gid, {
    desc: `【塔拉】干员每击倒一名敌人使其已激活的盟约层数+${n}（每名【塔拉】干员每回合至多叠加${cap}层）`,
    descRaw: `【塔拉】干员每击倒一名敌人使其已激活的盟约层数${up(`+${n}`)}（每名【塔拉】干员每回合至多叠加${cap}层）`,
    bb: { layers: n, max_layers: cap },
  });
}

// ---- 5) 溯光星源 ----
setBonds('chess_char_5_18', ['rhineShip', 'columbiaShip', 'arcaneShip']);
for (const [gid, n1, cap1, n2, cap2] of [
  ['garrison_x_stardust_1047halo2_a', 2, 16, 3, 12],
  ['garrison_x_stardust_1047halo2_b', 4, 32, 6, 24],
]) {
  setGarrison(gid, {
    desc: `<休整期结束时>本回合每消耗3资金，使已激活的【莱茵生命】【奥术】层数+${n1}（每回合至多叠加${cap1}层）；<休整期结束时>本回合每获得过一件装备，使已激活的【哥伦比亚】层数+${n2}（每回合至多叠加${cap2}层）`,
    descRaw: `<休整期结束时>本回合每消耗3资金，使已激活的【莱茵生命】【奥术】层数${up(`+${n1}`)}（每回合至多叠加${cap1}层）；<休整期结束时>本回合每获得过一件装备，使已激活的【哥伦比亚】层数${up(`+${n2}`)}（每回合至多叠加${cap2}层）`,
  });
}

// ---- 盟约成员同步 ----
const AFFECTED_BONDS = [
  'quassusShip', 'indomShip', 'soloShip', 'reunionShip', 'ursusShip', 'siracusaShip', 'raidShip',
  'taraShip', 'victoriaShip', 'preciShip', 'rhineShip', 'columbiaShip', 'arcaneShip', 'swiftShip',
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
