// mods-src/stardust-1/remove-ncdeer-nasti.mjs
// 重返星尘版本移除两名干员：九色鹿（chess_x_stardust_4019ncdeer）、娜斯提（chess_x_stardust_4212nasti）。
//   * chess.json：删掉两个形态；
//   * bonds.json：从各盟约的 members / visibleMembers 里剔除；
//   * garrisons.json：删掉他们独占的特质记录。
// 用法：node mods-src/stardust-1/remove-ncdeer-nasti.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const VDIR = 'D:/Stronghold-Protocol/上游/v0.4.2/data/versions/stardust-1';
const CHESS = join(VDIR, 'chess.json');
const BONDS = join(VDIR, 'bonds.json');
const GARRISONS = join(VDIR, 'garrisons.json');

const CHESS_IDS = [
  'chess_x_stardust_4019ncdeer_a', 'chess_x_stardust_4019ncdeer_b',
  'chess_x_stardust_4212nasti_a', 'chess_x_stardust_4212nasti_b',
];

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const chess = read(CHESS);
const bonds = read(BONDS);
const garrisons = read(GARRISONS);

const removedNames = [];
for (const id of CHESS_IDS) {
  const rec = chess[id];
  if (!rec) continue;
  removedNames.push(`${rec.name}(${id})`);
  delete chess[id];
}

// 其它棋子若把这些棋子 id 当作替身 / 自选来源，一并清掉（正常数据里没有）
for (const [id, rec] of Object.entries(chess)) {
  for (const key of ['standInFor', 'diyFor']) {
    if (CHESS_IDS.includes(rec?.[key])) { delete rec[key]; console.log(`- ${id}.${key}`); }
  }
}

// 盟约成员表
const banned = new Set(CHESS_IDS);
for (const [bondId, rec] of Object.entries(bonds)) {
  for (const key of ['members', 'visibleMembers']) {
    if (!Array.isArray(rec?.[key])) continue;
    const before = rec[key].length;
    rec[key] = rec[key].filter((x) => !banned.has(x));
    if (rec[key].length !== before) console.log(`~ ${bondId}.${key}: ${before} → ${rec[key].length}`);
  }
}

// 特质：删掉这些干员独占的记录
for (const [gid, rec] of Object.entries(garrisons)) {
  const owners = Array.isArray(rec?.owners) ? rec.owners : [];
  if (!owners.some((o) => banned.has(o))) continue;
  const left = owners.filter((o) => !banned.has(o));
  if (left.length === 0) { delete garrisons[gid]; console.log(`- garrison ${gid}`); }
  else { rec.owners = left; console.log(`~ garrison ${gid}.owners → ${left.join(',')}`); }
}

writeFileSync(CHESS, JSON.stringify(chess));
writeFileSync(BONDS, JSON.stringify(bonds));
writeFileSync(GARRISONS, JSON.stringify(garrisons));
console.log(`移除 ${removedNames.length} 条棋子记录：${removedNames.join('、')}`);
