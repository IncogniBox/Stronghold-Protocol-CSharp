// mods-src/stardust-1/ops-bonds-kichi-mizuki.mjs
// 重返星尘：盟约调整（2026-12-24）
//   吉星 char_4203_kichi：移除【灵巧】skillfulShip
//   水月 char_437_mizuki：新增【灵巧】skillfulShip
// 用法：node mods-src/stardust-1/ops-bonds-kichi-mizuki.mjs
import { readFileSync, writeFileSync, copyFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const BONDS = join(VDIR, 'bonds.json');

for (const [src, name] of [[CHESS, 'chess'], [BONDS, 'bonds']]) {
  copyFileSync(src, join(process.env.TEMP, `before-bonds-kichi-mizuki-${name}.json`));
}

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const write = (p, v) => writeFileSync(p, JSON.stringify(v));
const chess = read(CHESS);
const bonds = read(BONDS);

// ---- 吉星：移除【灵巧】 ----
for (const id of ['chess_char_3_17_a', 'chess_char_3_17_b']) {
  const rec = chess[id];
  if (!rec) throw new Error(`缺少 ${id}`);
  rec.bonds = rec.bonds.filter((b) => b !== 'skillfulShip');
  console.log(`= ${id} ${rec.name} bonds -> ${rec.bonds.join(',')}`);
}

// ---- 水月：新增【灵巧】 ----
for (const id of ['chess_char_4_11_a', 'chess_char_4_11_b']) {
  const rec = chess[id];
  if (!rec) throw new Error(`缺少 ${id}`);
  if (!rec.bonds.includes('skillfulShip')) rec.bonds.push('skillfulShip');
  console.log(`= ${id} ${rec.name} bonds -> ${rec.bonds.join(',')}`);
}

// ---- 盟约成员同步（只记基础形态 _a） ----
for (const bondId of ['skillfulShip']) {
  const bond = bonds[bondId];
  if (!bond) throw new Error(`缺少盟约 ${bondId}`);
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
console.log('done');
