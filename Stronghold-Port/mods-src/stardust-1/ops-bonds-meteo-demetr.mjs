// mods-src/stardust-1/ops-bonds-meteo-demetr.mjs
// 重返星尘：盟约 / 特质调整（2026-12-24）
//   陨星 char_219_meteo：【灵巧】→【崩解】（盟约与特质 garrison_102 的 bond_id / 文案）
//   贝洛内 char_4037_demetr：特质 garrison_78 的【突袭】→【崩解】（bond_id / 文案）
// 用法：node mods-src/stardust-1/ops-bonds-meteo-demetr.mjs
import { readFileSync, writeFileSync, copyFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const BONDS = join(VDIR, 'bonds.json');
const GARRISONS = join(VDIR, 'garrisons.json');

for (const [src, name] of [[CHESS, 'chess'], [BONDS, 'bonds'], [GARRISONS, 'garrisons']]) {
  copyFileSync(src, join(process.env.TEMP, `before-bonds-meteo-demetr-${name}.json`));
}

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const write = (p, v) => writeFileSync(p, JSON.stringify(v));
const chess = read(CHESS);
const bonds = read(BONDS);
const garrisons = read(GARRISONS);

// ---- 陨星：盟约【灵巧】→【崩解】 ----
for (const id of ['chess_char_1_17_a', 'chess_char_1_17_b']) {
  const rec = chess[id];
  if (!rec) throw new Error(`缺少 ${id}`);
  const i = rec.bonds.indexOf('skillfulShip');
  if (i < 0) throw new Error(`${id} 没有 skillfulShip`);
  rec.bonds[i] = 'quassusShip';
  console.log(`= ${id} ${rec.name} bonds -> ${rec.bonds.join(',')}`);
}

// ---- 陨星特质 garrison_102：文案与 bond_id ----
for (const id of ['garrison_102_a', 'garrison_102_b']) {
  const g = garrisons[id];
  if (!g) throw new Error(`缺少 ${id}`);
  g.desc = g.desc.replace('【灵巧】', '【崩解】');
  g.descRaw = g.descRaw.replace('【灵巧】', '【崩解】');
  if (g.bbStr?.bond_id === 'swiftShip,skillfulShip') g.bbStr.bond_id = 'swiftShip,quassusShip';
  console.log(`~ ${id}: ${g.desc} | bond_id=${g.bbStr?.bond_id}`);
}

// ---- 贝洛内特质 garrison_78：文案与 bond_id ----
for (const id of ['garrison_78_a', 'garrison_78_b']) {
  const g = garrisons[id];
  if (!g) throw new Error(`缺少 ${id}`);
  g.desc = g.desc.replace('【突袭】', '【崩解】');
  g.descRaw = g.descRaw.replace('【突袭】', '【崩解】');
  if (g.bbStr?.bond_id === 'siracusaShip,raidShip') g.bbStr.bond_id = 'siracusaShip,quassusShip';
  console.log(`~ ${id}: ${g.desc} | bond_id=${g.bbStr?.bond_id}`);
}

// ---- 盟约成员同步（只记基础形态 _a） ----
for (const bondId of ['skillfulShip', 'quassusShip']) {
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
write(GARRISONS, garrisons);
console.log('done');
