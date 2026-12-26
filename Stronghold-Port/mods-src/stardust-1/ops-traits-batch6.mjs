// mods-src/stardust-1/ops-traits-batch6.mjs
// 重返星尘：琳琅诗怀雅、冻河调整（2026-12-23）
//   琳琅诗怀雅：4 阶，炎/投资人；<获得时>获得 1/2 件“盟约之币”；<休整期结束时>下个休整期额外获得 1/2 资金
//   冻河：5 阶，乌萨斯/精准；攻击范围内每有一名敌人被击倒【乌萨斯】+1/+2（每场至多 16/32），【精准】+1/+2（每场至多 8/16）
// 用法：node mods-src/stardust-1/ops-traits-batch6.mjs
import { readFileSync, writeFileSync, copyFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const BONDS = join(VDIR, 'bonds.json');
const GARRISONS = join(VDIR, 'garrisons.json');

for (const [src, name] of [[CHESS, 'chess'], [BONDS, 'bonds'], [GARRISONS, 'garrisons']]) {
  copyFileSync(src, join(process.env.TEMP, `before-ops-traits6-${name}.json`));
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

// ---- 1) 琳琅诗怀雅 ----
for (const [gid, coin, funds] of [
  ['garrison_x_stardust_1033swire2_a', '一件', 1],
  ['garrison_x_stardust_1033swire2_b', '两件', 2],
]) {
  setGarrison(gid, {
    desc: `<获得时>获得${coin}“盟约之币”；\n<休整期结束时>使下个休整期额外获得${funds}资金（此特质在整备区也生效）`,
    descRaw: `<获得时>获得${coin}“盟约之币”；\n<休整期结束时>使下个休整期额外获得${up(String(funds))}资金（此特质在整备区也生效）`,
  });
}

// ---- 2) 冻河 ----
setBonds('chess_char_5_25', ['ursusShip', 'preciShip']);
for (const [gid, n, cap] of [['garrison_190_a', 1, 16], ['garrison_190_b', 2, 32]]) {
  setGarrison(gid, {
    desc: `<战斗中>攻击范围内每有一名敌人被击倒使已激活的【乌萨斯】层数+${n}（每场战斗至多叠加${cap}层）`,
    descRaw: `<战斗中>攻击范围内每有一名敌人被击倒使已激活的【乌萨斯】层数${up(`+${n}`)}（每场战斗至多叠加${cap}层）`,
    bb: { bond_add_count: n, max_add_count_per_battle: cap, kill_count: 1, at_root: 1 },
  });
}
for (const [gid, n, cap] of [['garrison_246_a', 1, 8], ['garrison_246_b', 2, 16]]) {
  const g = garrisons[gid];
  setGarrison(gid, {
    desc: `<战斗中>攻击范围内每有一名敌人被击倒使已激活的【精准】层数+${n}（每场战斗至多叠加${cap}层）`,
    descRaw: `<战斗中>攻击范围内每有一名敌人被击倒使已激活的【精准】层数${up(`+${n}`)}（每场战斗至多叠加${cap}层）`,
    bb: { bond_add_count: n, max_add_count_per_battle: cap, kill_count: 1, at_root: 1 },
    bbStr: { ...(g.bbStr || {}), bond_id: 'preciShip' },
  });
}

// ---- 盟约成员同步 ----
const AFFECTED_BONDS = ['yanShip', 'investShip', 'ursusShip', 'swiftShip', 'preciShip'];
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
