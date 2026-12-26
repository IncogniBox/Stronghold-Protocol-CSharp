// mods-src/stardust-1/ops-bonds-talulah-aphris.mjs
// 重返星尘：盟约调整（2026-12-24）
//   塔露拉 char_4247_oxi：【奥术】arcaneShip → 【激发】provokeShip
//   谬因 char_4229_aphris：【奥术】arcaneShip → 【奇迹】miraShip
// 用法：node mods-src/stardust-1/ops-bonds-talulah-aphris.mjs
import { readFileSync, writeFileSync, copyFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const BONDS = join(VDIR, 'bonds.json');

for (const [src, name] of [[CHESS, 'chess'], [BONDS, 'bonds']]) {
  copyFileSync(src, join(process.env.TEMP, `before-bonds-talulah-aphris-${name}.json`));
}

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const write = (p, v) => writeFileSync(p, JSON.stringify(v));
const chess = read(CHESS);
const bonds = read(BONDS);

const REPLACE = [
  [['chess_char_6_16_a', 'chess_char_6_16_b'], 'provokeShip'],
  [['chess_x_stardust_4229aphris_a', 'chess_x_stardust_4229aphris_b'], 'miraShip'],
];
for (const [ids, to] of REPLACE) {
  for (const id of ids) {
    const rec = chess[id];
    if (!rec) throw new Error(`缺少 ${id}`);
    const i = rec.bonds.indexOf('arcaneShip');
    if (i < 0) throw new Error(`${id} 没有 arcaneShip`);
    rec.bonds[i] = to;
    console.log(`= ${id} ${rec.name} bonds -> ${rec.bonds.join(',')}`);
  }
}

for (const bondId of ['arcaneShip', 'provokeShip', 'miraShip']) {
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
