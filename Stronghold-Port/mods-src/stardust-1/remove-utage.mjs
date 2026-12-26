// mods-src/stardust-1/remove-utage.mjs
// 重返星尘版本移除干员：宴（char_337_utage，chess_char_2_16_a / _b）。
//   * chess.json：删掉普通 / 精锐两条记录；
//   * bonds.json：从各盟约的 members / visibleMembers 里剔除；
//   * garrisons.json：删掉她独占的特质记录（获得时/休整期结束售出价格），并清理 owners / 引用。
// 用法：node mods-src/stardust-1/remove-utage.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const VDIR = 'D:/Stronghold-Protocol/上游/v0.4.2/data/versions/stardust-1';
const CHESS = join(VDIR, 'chess.json');
const BONDS = join(VDIR, 'bonds.json');
const GARRISONS = join(VDIR, 'garrisons.json');

const CHESS_IDS = ['chess_char_2_16_a', 'chess_char_2_16_b'];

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

// 其它棋子若把这些棋子当作替身 / 自选来源，一并清掉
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

// 特质：删掉她独占的记录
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
