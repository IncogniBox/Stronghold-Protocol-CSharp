// mods-src/stardust-1/ops-remove-quercu-deput.mjs
// 重返星尘（2026-12-25）：
//   移除 夏栎（char_492_quercu，chess_char_1_11_a / _b，及其独占特质 garrison_130_a/_b）
//   夜莺（char_179_cgbird）与 褐果（char_4041_chnut）新增【助力】盟约（deputShip）
// 用法：node mods-src/stardust-1/ops-remove-quercu-deput.mjs
import { readFileSync, writeFileSync, copyFileSync } from 'node:fs';
import { join } from 'node:path';

const VDIR = 'D:/Stronghold-Protocol/上游/v0.4.2/data/versions/stardust-1';
const CHESS = join(VDIR, 'chess.json');
const BONDS = join(VDIR, 'bonds.json');
const GARRISONS = join(VDIR, 'garrisons.json');

for (const [src, name] of [[CHESS, 'chess'], [BONDS, 'bonds'], [GARRISONS, 'garrisons']]) {
  copyFileSync(src, join(process.env.TEMP, `before-remove-quercu-deput-${name}.json`));
}

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const write = (p, v) => writeFileSync(p, JSON.stringify(v));
const chess = read(CHESS);
const bonds = read(BONDS);
const garrisons = read(GARRISONS);

// ---- 移除 夏栎 ----
const REMOVE_CHESS = Object.entries(chess)
  .filter(([, r]) => r && r.charId === 'char_492_quercu')
  .map(([id]) => id);
for (const id of REMOVE_CHESS) {
  console.log(`- 移除棋子 ${id} ${chess[id]?.name || ''}`);
  delete chess[id];
}
if (REMOVE_CHESS.length === 0) console.log('! 没有找到夏栎棋子记录');

// 其它棋子若把夏栎当作替身 / 自选来源，一并清掉
const removedSet = new Set(REMOVE_CHESS);
for (const [id, rec] of Object.entries(chess)) {
  for (const key of ['standInFor', 'diyFor']) {
    if (removedSet.has(rec?.[key])) { delete rec[key]; console.log(`- ${id}.${key}`); }
  }
}

// ---- 夜莺 / 褐果 新增助力盟约 ----
const ADD_DEPUT = ['char_179_cgbird', 'char_4041_chnut'];
for (const cid of ADD_DEPUT) {
  let hit = 0;
  for (const [id, rec] of Object.entries(chess)) {
    if (!rec || rec.charId !== cid) continue;
    if (!Array.isArray(rec.bonds)) rec.bonds = [];
    if (!rec.bonds.includes('deputShip')) rec.bonds.push('deputShip');
    console.log(`+ ${id} ${rec.name} bonds=${rec.bonds.join(',')}`);
    hit++;
  }
  if (hit === 0) console.log(`! 没有找到 ${cid} 的棋子记录`);
}

// ---- 盟约成员表 ----
for (const [bondId, rec] of Object.entries(bonds)) {
  if (!rec || typeof rec !== 'object') continue;
  for (const key of ['members', 'visibleMembers']) {
    if (!Array.isArray(rec[key])) continue;
    const before = rec[key].length;
    rec[key] = rec[key].filter((x) => !removedSet.has(x));
    if (rec[key].length !== before) console.log(`~ ${bondId}.${key}: ${before} → ${rec[key].length}`);
  }
}
const deput = bonds.deputShip;
if (deput) {
  const members = [];
  for (const rec of Object.values(chess)) {
    if (!rec || rec.isGolden || rec.visible === false || rec.isHidden) continue;
    if (Array.isArray(rec.bonds) && rec.bonds.includes('deputShip')) members.push(rec.chessId);
  }
  deput.members = members;
  deput.visibleMembers = members.slice();
  console.log(`~ deputShip members=${members.length}`);
}

// ---- 特质：删掉夏栎独占的记录 ----
for (const [gid, rec] of Object.entries(garrisons)) {
  const owners = Array.isArray(rec?.owners) ? rec.owners : [];
  if (!owners.some((o) => removedSet.has(o))) continue;
  const left = owners.filter((o) => !removedSet.has(o));
  if (left.length === 0) { delete garrisons[gid]; console.log(`- garrison ${gid}`); }
  else { rec.owners = left; console.log(`~ garrison ${gid}.owners → ${left.join(',')}`); }
}

write(CHESS, chess);
write(BONDS, bonds);
write(GARRISONS, garrisons);
console.log('done');
