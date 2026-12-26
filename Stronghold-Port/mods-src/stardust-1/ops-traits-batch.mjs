// mods-src/stardust-1/ops-traits-batch.mjs
// 重返星尘：8 名干员的阶级 / 盟约 / 特质调整（2026-12-22）
//   蕾缪安：6 阶，精准/崩解；每 10/5 层精准+崩解，技力自然回复 +0.1/秒、攻击力 +1%
//   克莱门莎：6 阶，阿戈尔/伊比利亚/激发；战斗开始时阿戈尔+伊比利亚每 20/10 层，敌人侵蚀损伤冷却恢复 +1%
//   维什戴尔：6 阶，崩解/激发；<战斗开始时>获得身前一格干员的第一/全部盟约
//   凯尔希·思衡托：5 阶，调度员/聚合/协防干员；<休整期结束时>复制整备区最左侧一名干员的“进入休整期时”类特质并触发一次（精锐在整备区也生效）
//   Mon3tr：5 阶，激发/协防干员；周围八格干员每场战斗叠层上限 +30%/+60%
//   W：4 阶，整合运动/迅捷；休整期结束迅捷 +12/+24；战斗中开技能整合运动 +4/+8（每回合至多 12/24）
//   淬羽赫默：4 阶，莱茵生命/助力；休整期结束整备区每名干员已激活盟约与【莱茵生命】+1/+2
//   塞雷娅：5 阶，莱茵生命/坚守；身前一格复制“休整期结束时”特质；战斗中治疗干员时莱茵生命 +3/+6（每回合至多 15/30）
// 用法：node mods-src/stardust-1/ops-traits-batch.mjs
import { readFileSync, writeFileSync, copyFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const BONDS = join(VDIR, 'bonds.json');
const GARRISONS = join(VDIR, 'garrisons.json');

for (const [src, name] of [[CHESS, 'chess'], [BONDS, 'bonds'], [GARRISONS, 'garrisons']]) {
  copyFileSync(src, join(process.env.TEMP, `before-ops-traits-${name}.json`));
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

// ---- 1) 蕾缪安 ----
setBonds('chess_char_6_18', ['preciShip', 'quassusShip']);
for (const [gid, step] of [['garrison_234_a', 10], ['garrison_234_b', 5]]) {
  setGarrison(gid, {
    desc: `<战斗中>【精准】【崩解】每叠加${step}层，本干员技力自然回复速度+0.1/秒，攻击力+1%`,
    descRaw: `<战斗中>【精准】【崩解】每叠加${step}层，本干员技力自然回复速度${up('+0.1/秒')}，攻击力${up('+1%')}`,
    bb: { divide_num: step, atk: 0.01, sp_recovery_per_sec: 0.1 },
    bbStr: { key: 'act1autochess_gar_eff_attrByBond', garrison_key: gid, bond_id: 'preciShip,quassusShip' },
  });
}

// ---- 2) 克莱门莎 ----
setBonds('chess_char_6_04', ['egirShip', 'iberiaShip', 'provokeShip']);
for (const [gid, step] of [['garrison_65_a', 20], ['garrison_65_b', 10]]) {
  const g = garrisons[gid];
  setGarrison(gid, {
    desc: `<战斗开始时>【阿戈尔】【伊比利亚】盟约每叠加${step}层，使场上所有敌人侵蚀损伤冷却恢复速度+1%`,
    descRaw: `<战斗开始时>【阿戈尔】【伊比利亚】盟约每叠加${step}层，使场上所有敌人侵蚀损伤冷却恢复速度${up('+1%')}`,
    bbStr: { ...(g.bbStr || {}), bond_id: 'egirShip,iberiaShip' },
  });
}

// ---- 3) 维什戴尔 ----
for (const [gid, which] of [['garrison_x_stardust_1035wisdel_a', '第一'], ['garrison_x_stardust_1035wisdel_b', '全部']]) {
  const desc = `<战斗开始时>获得身前一格干员的${which}盟约（不改变当前盟约的激活状态）`;
  setGarrison(gid, { desc, descRaw: desc });
}

// ---- 4) 凯尔希·思衡托 ----
setBonds('chess_x_stardust_1052kalts2', ['traderShip', 'docShip', 'emptyShip']);
{
  const base = '休整期结束时>复制整备区最左侧一名干员的“进入休整期时”类特质并触发一次';
  const a = `<${base}`;
  const b = `<${base}（此干员在整备区也生效）`;
  for (const [gid, desc] of [['garrison_x_stardust_1052kalts2_a', a], ['garrison_x_stardust_1052kalts2_b', b]]) {
    setGarrison(gid, {
      desc, descRaw: desc,
      eventType: 'SERVER_PREP_FIN', eventTypeDesc: '整备能力', eventTypeIcon: 'icon_gold',
      effectType: 'STARDUST_DOC_TRAIT', effectKey: 'STARDUST_DOC_TRAIT', battleRuneKey: null,
      bb: {}, bbStr: { garrison_key: gid },
    });
  }
}

// ---- 5) Mon3tr ----
setBonds('chess_char_5_20', ['provokeShip', 'emptyShip']);

// ---- 6) W ----
setBonds('chess_char_4_17', ['reunionShip', 'swiftShip']);
for (const [gid, n, m, cap] of [['garrison_245_a', 12, 4, 12], ['garrison_245_b', 24, 8, 24]]) {
  const g = garrisons[gid];
  setGarrison(gid, {
    desc: `<休整期结束时>使已激活的【迅捷】层数+${n}；<战斗中>开启技能时使已激活的【整合运动】层数+${m}（每回合至多叠加${cap}层）`,
    descRaw: `<休整期结束时>使已激活的【迅捷】层数${up(`+${n}`)}；<战斗中>开启技能时使已激活的【整合运动】层数${up(`+${m}`)}（每回合至多叠加${cap}层）`,
    bb: { count: n },
    bbStr: { ...(g.bbStr || {}), bond: 'swiftShip', conditionkey: 'character_target_inboard' },
  });
}

// ---- 7) 淬羽赫默 ----
setBonds('chess_char_4_20', ['rhineShip', 'deputShip']);
for (const [gid, n] of [['garrison_129_a', 1], ['garrison_129_b', 2]]) {
  const g = garrisons[gid];
  setGarrison(gid, {
    desc: `<休整期结束时>使整备区每名干员已激活的盟约与【莱茵生命】层数+${n}`,
    descRaw: `<休整期结束时>使整备区每名干员已激活的盟约与【莱茵生命】层数${up(`+${n}`)}`,
    bbStr: { ...(g.bbStr || {}), conditionkey: 'character_target_inboard', extra_bond: 'rhineShip' },
  });
}

// ---- 8) 塞雷娅 ----
setBonds('chess_char_5_17', ['rhineShip', 'steadShip']);
for (const [gid, n, cap] of [['garrison_112_a', 3, 15], ['garrison_112_b', 6, 30]]) {
  setGarrison(gid, {
    desc: `身前一格干员若为“休整期结束时”特质，本干员的特质与其相同；<战斗中>对干员进行治疗时使已激活的【莱茵生命】层数+${n}（每回合至多叠加${cap}层）`,
    descRaw: `身前一格干员若为“休整期结束时”特质，本干员的特质与其相同；<战斗中>对干员进行治疗时使已激活的【莱茵生命】层数${up(`+${n}`)}（每回合至多叠加${cap}层）`,
  });
}

// ---- 盟约成员同步 ----
const AFFECTED_BONDS = [
  'preciShip', 'quassusShip', 'swiftShip', 'egirShip', 'iberiaShip', 'provokeShip',
  'traderShip', 'docShip', 'emptyShip', 'reunionShip', 'rhineShip', 'deputShip', 'steadShip',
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
