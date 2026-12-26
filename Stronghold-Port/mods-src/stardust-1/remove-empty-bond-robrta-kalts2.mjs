// mods-src/stardust-1/remove-empty-bond-robrta-kalts2.mjs
// 重返星尘：凯尔希·思衡托（chess_x_stardust_1052kalts2_a/b）与罗比菈塔（chess_char_3_19_a/b）
// 移除【协防干员】（emptyShip）盟约，并同步 emptyShip 的 members / visibleMembers。
// 用法：node mods-src/stardust-1/remove-empty-bond-robrta-kalts2.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const VDIR = 'D:/Stronghold-Protocol/上游/v0.4.2/data/versions/stardust-1';
const CHESS = join(VDIR, 'chess.json');
const BONDS = join(VDIR, 'bonds.json');
const BOND = 'emptyShip';

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const chess = read(CHESS);
const bonds = read(BONDS);

const IDS = [
  'chess_char_3_19_a', 'chess_char_3_19_b',              // 罗比菈塔
  'chess_x_stardust_1052kalts2_a', 'chess_x_stardust_1052kalts2_b', // 凯尔希·思衡托
];
for (const id of IDS) {
  const rec = chess[id];
  if (!rec) { console.log('! missing', id); continue; }
  if (Array.isArray(rec.bonds) && rec.bonds.includes(BOND)) {
    rec.bonds = rec.bonds.filter((b) => b !== BOND);
    console.log(`- ${id} ${rec.name}: 移除 ${BOND} → ${JSON.stringify(rec.bonds)}`);
  }
}

const bond = bonds[BOND];
if (bond) {
  for (const key of ['members', 'visibleMembers']) {
    if (!Array.isArray(bond[key])) continue;
    const before = bond[key].length;
    bond[key] = bond[key].filter((id) => !IDS.includes(id));
    console.log(`~ ${BOND}.${key}: ${before} → ${bond[key].length}`);
  }
}

writeFileSync(CHESS, JSON.stringify(chess));
writeFileSync(BONDS, JSON.stringify(bonds));
console.log('done');
