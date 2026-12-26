// mods-src/stardust-1/adjust-kafka-columbia.mjs
// 重返星尘版本调整：
//   移除卡夫卡（chess_x_stardust_214kafka_a / _b，含独占特质）
//   罗比菈塔 增 哥伦比亚（columbiaShip）
//   云迹 新增 哥伦比亚（columbiaShip）
// 同时维护 bonds.json 的 members / visibleMembers（只记基础形态 _a）。
// 用法：node mods-src/stardust-1/adjust-kafka-columbia.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const VDIR = 'D:/Stronghold-Protocol/上游/v0.4.2/data/versions/stardust-1';
const CHESS = join(VDIR, 'chess.json');
const BONDS = join(VDIR, 'bonds.json');
const GARRISONS = join(VDIR, 'garrisons.json');

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const chess = read(CHESS);
const bonds = read(BONDS);
const garrisons = read(GARRISONS);

// ---- 移除卡夫卡 ----
const REMOVE_IDS = ['chess_x_stardust_214kafka_a', 'chess_x_stardust_214kafka_b'];
const removed = new Set();
for (const id of REMOVE_IDS) {
  if (!chess[id]) continue;
  removed.add(id);
  console.log(`- ${id}（${chess[id].name}）`);
  delete chess[id];
}
for (const [bondId, rec] of Object.entries(bonds)) {
  for (const key of ['members', 'visibleMembers']) {
    if (!Array.isArray(rec?.[key])) continue;
    const before = rec[key].length;
    rec[key] = rec[key].filter((x) => !removed.has(x));
    if (rec[key].length !== before) console.log(`~ ${bondId}.${key}: ${before} → ${rec[key].length}`);
  }
}
for (const [gid, rec] of Object.entries(garrisons)) {
  const owners = Array.isArray(rec?.owners) ? rec.owners : [];
  if (!owners.some((o) => removed.has(o))) continue;
  const left = owners.filter((o) => !removed.has(o));
  if (left.length === 0) { delete garrisons[gid]; console.log(`- garrison ${gid}`); }
  else { rec.owners = left; console.log(`~ garrison ${gid}.owners → ${left.join(',')}`); }
}

// ---- 罗比菈塔 / 云迹 增加哥伦比亚 ----
const ADD = [
  { id: 'chess_char_3_19', name: '罗比菈塔', bond: 'columbiaShip' },
  { id: 'chess_char_2_11', name: '云迹', bond: 'columbiaShip' },
];
for (const a of ADD) {
  for (const id of [`${a.id}_a`, `${a.id}_b`]) {
    const rec = chess[id];
    if (!rec) { console.log(`! 缺棋子 ${id}（${a.name}）`); continue; }
    const list = Array.isArray(rec.bonds) ? rec.bonds : (rec.bonds = []);
    if (!list.includes(a.bond)) list.push(a.bond);
    rec.bonds = list;
  }
  const idA = `${a.id}_a`;
  const recA = chess[idA];
  if (!recA) continue;
  const bond = bonds[a.bond];
  if (!bond) { console.log(`! 缺盟约 ${a.bond}`); continue; }
  for (const key of ['members', 'visibleMembers']) {
    const list = Array.isArray(bond[key]) ? bond[key] : (bond[key] = []);
    if (!list.includes(idA)) list.push(idA);
  }
  console.log(`${a.name}：${recA.bonds.join(',')}`);
}

writeFileSync(CHESS, JSON.stringify(chess));
writeFileSync(BONDS, JSON.stringify(bonds));
writeFileSync(GARRISONS, JSON.stringify(garrisons));
console.log('done');
