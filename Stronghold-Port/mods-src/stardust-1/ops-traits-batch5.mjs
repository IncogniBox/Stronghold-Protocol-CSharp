// mods-src/stardust-1/ops-traits-batch5.mjs
// 重返星尘：东 7 名干员调整（2026-12-23）
//   吉星：3 阶，东/调度员/奇迹；售出时免费特殊招募 I/V 阶
//   风丸：3 阶，东/不屈；自身被击倒或与傀儡替换时【东】【不屈】+2/+4（每回合至多 10/20）
//   嵯峨：4 阶，东/迅捷；休整期结束本回合每售出一名干员【东】【迅捷】层数 +3/+6（每回合至多 12/24）
//   水月：4 阶，阿戈尔/东；自身及身前一格受击时【阿戈尔】【东】层数 +2/+4（每场至多 12/24）
//   斩业星熊：5 阶，东/炎/坚守；首次被击倒立刻再部署；每名东/炎干员首次受击使自身已激活盟约 +3/+6（每回合至多 18/36）
//   遥：6 阶，东/聚合/奇迹；攻击范围内每有敌人被击倒【东】【聚合】+4/+8（16/32），【奇迹】+2/+4（12/24）
//   麒麟R夜刀：文案对齐
// 用法：node mods-src/stardust-1/ops-traits-batch5.mjs
import { readFileSync, writeFileSync, copyFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const BONDS = join(VDIR, 'bonds.json');
const GARRISONS = join(VDIR, 'garrisons.json');

for (const [src, name] of [[CHESS, 'chess'], [BONDS, 'bonds'], [GARRISONS, 'garrisons']]) {
  copyFileSync(src, join(process.env.TEMP, `before-ops-traits5-${name}.json`));
}

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const write = (p, v) => writeFileSync(p, JSON.stringify(v));
const chess = read(CHESS);
const bonds = read(BONDS);
const garrisons = read(GARRISONS);
const up = (s) => `<@ba.vup>${s}</>`;

function setBonds(base, list) {
  for (const s of ['a', 'b']) {
    const rec = chess[`${base}_${s}`];
    if (!rec) { console.log(`! 缺棋子 ${base}_${s}`); continue; }
    rec.bonds = list.slice();
  }
  console.log(`~ ${base} bonds=${list.join(',')}`);
}
function setGarrison(gid, patch) {
  const g = garrisons[gid];
  if (!g) { console.log(`! 缺 garrison ${gid}`); return; }
  Object.assign(g, patch);
  console.log(`~ ${gid}`);
}

// ---- 1) 吉星 ----
setBonds('chess_char_3_17', ['higashiShip', 'traderShip', 'miraShip']);
setGarrison('garrison_98_a', {
  desc: '<售出时>进行一次Ⅰ阶干员的免费特殊招募\n本干员合成为精锐状态后，上述特殊招募变为Ⅴ阶干员',
  descRaw: '<售出时>进行一次Ⅰ阶干员的免费特殊招募\n本干员合成为精锐状态后，上述特殊招募变为Ⅴ阶干员',
});
setGarrison('garrison_98_b', {
  desc: '<售出时>进行一次Ⅴ阶干员的免费特殊招募',
  descRaw: '<售出时>进行一次Ⅴ阶干员的免费特殊招募',
});

// ---- 2) 风丸 ----
for (const [gid, n, cap] of [['garrison_124_a', 2, 10], ['garrison_124_b', 4, 20]]) {
  const g = garrisons[gid];
  setGarrison(gid, {
    desc: `<战斗中>自身被击倒或与傀儡发生替换时使已激活的【东】【不屈】层数+${n}（每回合至多叠加${cap}层）`,
    descRaw: `<战斗中>自身被击倒或与傀儡发生替换时使已激活的【东】【不屈】层数${up(`+${n}`)}（每回合至多叠加${cap}层）`,
    bb: { bond_add_count: n, max_add_count_per_battle: cap },
    bbStr: { ...(g.bbStr || {}), bond_id: 'higashiShip,indomShip' },
  });
}

// ---- 3) 嵯峨 ----
for (const [gid, n, cap] of [['garrison_x_stardust_362saga_a', 3, 12], ['garrison_x_stardust_362saga_b', 6, 24]]) {
  setGarrison(gid, {
    desc: `<休整期结束时>本回合每售出一名干员，使已激活的【东】【迅捷】盟约层数+${n}（每回合至多叠加${cap}层）`,
    descRaw: `<休整期结束时>本回合每售出一名干员，使已激活的【东】【迅捷】盟约层数${up(`+${n}`)}（每回合至多叠加${cap}层）`,
  });
}

// ---- 4) 水月 ----
setBonds('chess_char_4_11', ['egirShip', 'higashiShip']);
for (const [gid, n, cap] of [['garrison_59_a', 2, 12], ['garrison_59_b', 4, 24]]) {
  setGarrison(gid, {
    desc: `<战斗中>自身及身前一格干员受到伤害时使已激活的【阿戈尔】【东】盟约层数+${n}（每场战斗至多叠加${cap}层）`,
    descRaw: `<战斗中>自身及身前一格干员受到伤害时使已激活的【阿戈尔】【东】盟约层数${up(`+${n}`)}（每场战斗至多叠加${cap}层）`,
    bb: { bond_add_count: n, max_add_count_per_battle: cap },
  });
}

// ---- 5) 斩业星熊 ----
setBonds('chess_x_stardust_1044hsgma2', ['higashiShip', 'yanShip', 'steadShip']);
for (const [gid, n, cap] of [['garrison_x_stardust_1044hsgma2_a', 3, 18], ['garrison_x_stardust_1044hsgma2_b', 6, 36]]) {
  setGarrison(gid, {
    desc: `<战斗中>首次被击倒时立刻重新部署；场上每名【东】【炎】干员首次受到攻击时使自身已激活的盟约层数+${n}（每回合至多叠加${cap}层）`,
    descRaw: `<战斗中>首次被击倒时立刻重新部署；场上每名【东】【炎】干员首次受到攻击时使自身已激活的盟约层数${up(`+${n}`)}（每回合至多叠加${cap}层）`,
  });
}

// ---- 6) 遥 ----
for (const [gid, n1, cap1, n2, cap2] of [
  ['garrison_113_a', 4, 16, 2, 12],
  ['garrison_113_b', 8, 32, 4, 24],
]) {
  setGarrison(gid, {
    desc: `<战斗中>攻击范围内每有1名敌人被击倒使已激活的【东】【聚合】层数+${n1}（每回合至多叠加${cap1}层），【奇迹】层数+${n2}（每回合至多叠加${cap2}层）`,
    descRaw: `<战斗中>攻击范围内每有1名敌人被击倒使已激活的【东】【聚合】层数${up(`+${n1}`)}（每回合至多叠加${cap1}层），【奇迹】层数${up(`+${n2}`)}（每回合至多叠加${cap2}层）`,
    effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT', battleRuneKey: null,
    bb: {}, bbStr: { garrison_key: gid },
  });
}

// ---- 7) 麒麟R夜刀：文案对齐 ----
for (const [gid, pct] of [['garrison_x_stardust_1029yato2_a', 1], ['garrison_x_stardust_1029yato2_b', 2]]) {
  setGarrison(gid, {
    desc: `<战斗中>攻击命中时使自身当前生命值-${pct}%，通过该方式减少的生命值达到100%时立刻重新部署`,
    descRaw: `<战斗中>攻击命中时使自身当前生命值${up(`-${pct}%`)}，通过该方式减少的生命值达到100%时立刻重新部署`,
  });
}

// ---- 盟约成员同步 ----
const AFFECTED_BONDS = [
  'higashiShip', 'traderShip', 'miraShip', 'indomShip', 'swiftShip',
  'egirShip', 'skillfulShip', 'yanShip', 'steadShip', 'docShip',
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
