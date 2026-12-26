// mods-src/stardust-1/adjust-ops-bonds.mjs
// 第三批星尘调整：
//   1) 移除酒神（char_1042_phatm2，chess_char_6_07_a/b）及其特质；
//   2) 历阵锐枪芬（char_1036_fang2）移出卡西米尔盟约（保留远见）；
//   3) 白金（chess_x_stardust_204platnm_a/b）新增远见盟约。
// 盟约成员表同步维护（对应干员 / 本局禁用都读它）。
// 用法：node mods-src/stardust-1/adjust-ops-bonds.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const VDIR = 'D:/Stronghold-Protocol/上游/v0.4.2/data/versions/stardust-1';
const CHESS = join(VDIR, 'chess.json');
const BONDS = join(VDIR, 'bonds.json');
const GARRISONS = join(VDIR, 'garrisons.json');

const REMOVE_IDS = ['chess_char_6_07_a', 'chess_char_6_07_b'];
const REMOVE_CHARS = ['char_1042_phatm2'];
const FANG_IDS = ['chess_char_3_20_a', 'chess_char_3_20_b'];
const FANG_DROP = 'kazimierzShip';
const PLAT_IDS = ['chess_x_stardust_204platnm_a', 'chess_x_stardust_204platnm_b'];
const PLAT_ADD = 'visiShip';

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const chess = read(CHESS);
const bonds = read(BONDS);
const garrisons = read(GARRISONS);

// 1) 酒神
const removed = new Set();
for (const id of REMOVE_IDS) {
  const rec = chess[id];
  if (!rec) continue;
  removed.add(id);
  console.log(`- ${id} ${rec.name} 已移除`);
  delete chess[id];
}
for (const [id, rec] of Object.entries(chess)) {
  for (const key of ['standInFor', 'diyFor']) {
    if (REMOVE_CHARS.includes(rec?.[key])) { delete rec[key]; console.log(`~ ${id}.${key}`); }
  }
}
for (const [gid, rec] of Object.entries(garrisons)) {
  const owners = Array.isArray(rec?.owners) ? rec.owners : [];
  if (!owners.some((o) => removed.has(o))) continue;
  const left = owners.filter((o) => !removed.has(o));
  if (left.length === 0) { delete garrisons[gid]; console.log(`- garrison ${gid}`); }
  else { rec.owners = left; console.log(`~ garrison ${gid}.owners`); }
}

// 2) 历阵锐枪芬：去掉卡西米尔
for (const id of FANG_IDS) {
  const rec = chess[id];
  if (!rec) continue;
  rec.bonds = (rec.bonds || []).filter((b) => b !== FANG_DROP);
  console.log(`${id} ${rec.name} bonds ${rec.bonds.join(',')}`);
}
if (bonds[FANG_DROP]?.members) {
  for (const key of ['members', 'visibleMembers'])
    if (Array.isArray(bonds[FANG_DROP][key]))
      bonds[FANG_DROP][key] = bonds[FANG_DROP][key].filter((x) => !FANG_IDS.includes(x));
}

// 3) 白金：加远见
for (const id of PLAT_IDS) {
  const rec = chess[id];
  if (!rec) continue;
  const list = (rec.bonds || []).filter((b) => b !== PLAT_ADD);
  list.push(PLAT_ADD);
  rec.bonds = list;
  console.log(`${id} ${rec.name} bonds ${rec.bonds.join(',')}`);
  const bond = bonds[PLAT_ADD];
  if (bond) for (const key of ['members', 'visibleMembers']) {
    const arr = Array.isArray(bond[key]) ? bond[key] : (bond[key] = []);
    if (!arr.includes(id)) arr.push(id);
  }
}

// 移除掉的干员也从所有盟约成员表里剔除
for (const [bid, rec] of Object.entries(bonds)) {
  for (const key of ['members', 'visibleMembers']) {
    if (Array.isArray(rec?.[key]) && rec[key].some((x) => removed.has(x)))
      rec[key] = rec[key].filter((x) => !removed.has(x));
  }
}

writeFileSync(CHESS, JSON.stringify(chess));
writeFileSync(BONDS, JSON.stringify(bonds));
writeFileSync(GARRISONS, JSON.stringify(garrisons));
console.log('done');
