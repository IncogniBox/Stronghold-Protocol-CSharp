// mods-src/stardust-1/sync-bond-members.mjs
// 盟约的 members / visibleMembers 是数据里的静态名单（盟约报告的「对应干员」读它）。
// 给棋子新增 / 修改羁绊后跑一遍，把这名干员的「基础形态」补进每条羁绊的名单里。
// 用法：node mods-src/stardust-1/sync-bond-members.mjs [chessId ...]
//   不带参数 = 只同步塔拉相关的那几名干员。
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const VDIR = 'D:/Stronghold-Protocol/上游/v0.4.2/data/versions/stardust-1';
const CHESS = join(VDIR, 'chess.json');
const BONDS = join(VDIR, 'bonds.json');

const DEFAULT_IDS = [
  'chess_x_stardust_261sddrag_a', 'chess_x_stardust_297hamoni_a',
  'chess_x_stardust_1020reed2_a', 'chess_x_stardust_450necras_a',
  'chess_char_3_15_a',
];

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const chess = read(CHESS);
const bonds = read(BONDS);
const ids = process.argv.slice(2).filter((x) => x && !x.startsWith('-'));

for (const id of ids.length ? ids : DEFAULT_IDS) {
  const rec = chess[id];
  if (!rec) { console.log(`! ${id} 不存在，跳过`); continue; }
  for (const bondId of rec.bonds || []) {
    const bond = bonds[bondId];
    if (!bond) { console.log(`! ${bondId}（${id}）没有盟约记录，跳过`); continue; }
    for (const key of ['members', 'visibleMembers']) {
      const list = Array.isArray(bond[key]) ? bond[key] : (bond[key] = []);
      if (!list.includes(id)) { list.push(id); console.log(`+ ${bondId}.${key} ← ${rec.name}(${id})`); }
    }
  }
}

writeFileSync(BONDS, JSON.stringify(bonds));
console.log('done');
