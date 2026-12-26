// mods-src/stardust-1/adjust-higashi-operators.mjs
// 重返星尘：遥、吉星、风丸、水月、宴、铃兰 新增核心盟约「东」（higashiShip）
//   遥 / 吉星 / 风丸 / 宴：东 作为第一盟约
//   水月 / 铃兰：东 作为第二盟约
// 同时维护 bonds.json 的 members / visibleMembers（只记基础形态 _a）。
// 用法：node mods-src/stardust-1/adjust-higashi-operators.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const VDIR = 'D:/Stronghold-Protocol/上游/v0.4.2/data/versions/stardust-1';
const CHESS = join(VDIR, 'chess.json');
const BONDS = join(VDIR, 'bonds.json');

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const chess = read(CHESS);
const bonds = read(BONDS);

const BOND = 'higashiShip';
const ADJUST = [
  { id: 'chess_char_6_11', name: '遥', pos: 'first' },
  { id: 'chess_char_3_17', name: '吉星', pos: 'first' },
  { id: 'chess_char_3_23', name: '风丸', pos: 'first' },
  { id: 'chess_char_4_11', name: '水月', pos: 'second' },
  { id: 'chess_char_2_16', name: '宴', pos: 'first' },
  { id: 'chess_char_5_12', name: '铃兰', pos: 'second' },
];

for (const a of ADJUST) {
  for (const suffix of ['a', 'b']) {
    const id = `${a.id}_${suffix}`;
    const rec = chess[id];
    if (!rec) { console.log(`! 缺棋子 ${id}（${a.name}）`); continue; }
    let list = Array.isArray(rec.bonds) ? rec.bonds.filter((b) => b !== BOND) : [];
    if (a.pos === 'second' && list.length >= 1) list.splice(1, 0, BOND);
    else list.unshift(BOND);
    rec.bonds = list;
  }
  const recA = chess[`${a.id}_a`];
  console.log(`${a.name}：${recA ? recA.bonds.join(',') : '（缺失）'}`);
}

const bond = bonds[BOND];
if (!bond) { console.log(`! 缺盟约 ${BOND}`); }
else {
  for (const key of ['members', 'visibleMembers']) {
    const list = Array.isArray(bond[key]) ? bond[key] : (bond[key] = []);
    for (const a of ADJUST) {
      const idA = `${a.id}_a`;
      if (chess[idA] && !list.includes(idA)) list.push(idA);
    }
  }
  console.log(`${BOND} members：${bond.members.join(',')}`);
}

writeFileSync(CHESS, JSON.stringify(chess));
writeFileSync(BONDS, JSON.stringify(bonds));
console.log('done');
