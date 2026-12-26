// mods-src/stardust-1/tara-brigid.mjs
// 水灯心（char_4177_brigid，chess_char_3_15_a/b）：
//   * 加入塔拉盟约并排在第一盟约位；
//   * 去除灵巧盟约（skillfulShip），并把她从灵巧的成员表里移除。
// 用法：node mods-src/stardust-1/tara-brigid.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const VDIR = 'D:/Stronghold-Protocol/上游/v0.4.2/data/versions/stardust-1';
const CHESS = join(VDIR, 'chess.json');
const BONDS = join(VDIR, 'bonds.json');
const TARA = 'taraShip';
const DROP = 'skillfulShip';
const MEMBER = 'chess_char_3_15_a';

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const chess = read(CHESS);
const bonds = read(BONDS);

for (const id of ['chess_char_3_15_a', 'chess_char_3_15_b']) {
  const rec = chess[id];
  if (!rec) throw new Error(`${id} missing`);
  const rest = (Array.isArray(rec.bonds) ? rec.bonds : []).filter((b) => b !== TARA && b !== DROP);
  rec.bonds = [TARA, ...rest];
  console.log(`${id} ${rec.name} bonds ${rec.bonds.join(',')}`);
}

const tara = bonds[TARA];
if (!tara) throw new Error('taraShip bond missing');
for (const key of ['members', 'visibleMembers']) {
  const list = Array.isArray(tara[key]) ? tara[key].filter((x) => x !== MEMBER) : [];
  list.push(MEMBER);
  tara[key] = list;
}

const skilled = bonds[DROP];
for (const key of ['members', 'visibleMembers']) {
  if (Array.isArray(skilled?.[key])) skilled[key] = skilled[key].filter((x) => x !== MEMBER);
}

writeFileSync(CHESS, JSON.stringify(chess));
writeFileSync(BONDS, JSON.stringify(bonds));
console.log(`塔拉成员 ${tara.members.length}：${tara.members.join(', ')}`);
console.log(`灵巧成员 ${skilled?.members?.length ?? 0}（已移除水灯心）`);
