// mods-src/stardust-1/ops-bonds-monstr.mjs
// 重返星尘：Mon3tr（char_4179_monstr）移除【激发】provokeShip（2026-12-24）
// 用法：node mods-src/stardust-1/ops-bonds-monstr.mjs
import { readFileSync, writeFileSync, copyFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const BONDS = join(VDIR, 'bonds.json');

for (const [src, name] of [[CHESS, 'chess'], [BONDS, 'bonds']]) {
  copyFileSync(src, join(process.env.TEMP, `before-bonds-monstr-${name}.json`));
}

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const write = (p, v) => writeFileSync(p, JSON.stringify(v));
const chess = read(CHESS);
const bonds = read(BONDS);

for (const id of ['chess_char_5_20_a', 'chess_char_5_20_b']) {
  const rec = chess[id];
  if (!rec) throw new Error(`缺少 ${id}`);
  rec.bonds = rec.bonds.filter((b) => b !== 'provokeShip');
  console.log(`= ${id} ${rec.name} bonds -> ${rec.bonds.join(',')}`);
}

const bond = bonds.provokeShip;
if (!bond) throw new Error('缺少盟约 provokeShip');
const members = [];
for (const rec of Object.values(chess)) {
  if (!rec || rec.isGolden || rec.visible === false || rec.isHidden) continue;
  if (Array.isArray(rec.bonds) && rec.bonds.includes('provokeShip')) members.push(rec.chessId);
}
bond.members = members;
bond.visibleMembers = members.slice();
console.log(`~ provokeShip members=${members.length}`);

write(CHESS, chess);
write(BONDS, bonds);
console.log('done');
