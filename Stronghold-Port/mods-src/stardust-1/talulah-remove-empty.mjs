// mods-src/stardust-1/talulah-remove-empty.mjs
// 重返星尘：塔露拉（chess_char_6_16_a / _b）移除【协防干员】盟约（emptyShip）。
//   * chess.json：普通 / 精锐的 bonds 去掉 emptyShip；
//   * bonds.json：从 emptyShip 的 members / visibleMembers 里剔除塔露拉。
// 用法：node mods-src/stardust-1/talulah-remove-empty.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const VDIR = 'D:/Stronghold-Protocol/上游/v0.4.2/data/versions/stardust-1';
const CHESS = join(VDIR, 'chess.json');
const BONDS = join(VDIR, 'bonds.json');

const BOND = 'emptyShip';
const IDS = ['chess_char_6_16_a', 'chess_char_6_16_b'];

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const chess = read(CHESS);
const bonds = read(BONDS);

for (const id of IDS) {
  const rec = chess[id];
  if (!rec) { console.log(`! 缺棋子 ${id}`); continue; }
  const before = (rec.bonds || []).length;
  rec.bonds = (rec.bonds || []).filter((b) => b !== BOND);
  console.log(`~ ${id} ${rec.name} bonds ${before} → ${rec.bonds.length}（${rec.bonds.join(',')}）`);
}

const bond = bonds[BOND];
if (bond) {
  for (const key of ['members', 'visibleMembers']) {
    if (!Array.isArray(bond[key])) continue;
    const before = bond[key].length;
    bond[key] = bond[key].filter((x) => !IDS.includes(x));
    if (bond[key].length !== before) console.log(`~ ${BOND}.${key}: ${before} → ${bond[key].length}`);
  }
}

writeFileSync(CHESS, JSON.stringify(chess));
writeFileSync(BONDS, JSON.stringify(bonds));
console.log('done');
