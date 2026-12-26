// mods-src/stardust-1/adjust-bonds-tiers-round3.mjs
// 重返星尘版本调整：
//   风絮  + 萨尔贡
//   森蚺  阶级 4 → 3
//   至简  阶级 3 → 2
// 同时维护 bonds.json 的 members / visibleMembers（只记基础形态 _a）。
// 用法：node mods-src/stardust-1/adjust-bonds-tiers-round3.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const VDIR = 'D:/Stronghold-Protocol/上游/v0.4.2/data/versions/stardust-1';
const CHESS = join(VDIR, 'chess.json');
const BONDS = join(VDIR, 'bonds.json');
const CONFIG = join(VDIR, 'config.json');

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const chess = read(CHESS);
const bonds = read(BONDS);
const config = read(CONFIG);

const ADJUST = [
  { id: 'chess_char_3_06', name: '风絮', add: ['sargonShip'] },
  { id: 'chess_char_4_08', name: '森蚺', tier: 3 },
  { id: 'chess_char_3_24', name: '至简', tier: 2 },
];

const priceOf = (tier, golden) => (config.economy.chessPrice[String(tier)] || {})[golden ? 'golden' : 'normal'];
const sellOf = (tier, golden) => (config.economy.chessSell[String(tier)] || {})[golden ? 'golden' : 'normal'];

for (const a of ADJUST) {
  for (const [id, golden] of [[`${a.id}_a`, false], [`${a.id}_b`, true]]) {
    const rec = chess[id];
    if (!rec) { console.log(`! 缺棋子 ${id}（${a.name}）`); continue; }
    if (a.drop || a.add) {
      let list = Array.isArray(rec.bonds) ? rec.bonds.filter((b) => !(a.drop || []).includes(b)) : [];
      for (const b of a.add || []) if (!list.includes(b)) list.push(b);
      rec.bonds = list;
    }
    if (a.tier != null) {
      rec.tier = a.tier;
      rec.price = priceOf(a.tier, golden);
      rec.sellPrice = sellOf(a.tier, golden);
    }
  }
  const recA = chess[`${a.id}_a`];
  console.log(`${a.name}${recA ? '：' + recA.bonds.join(',') + (a.tier != null ? `（${a.tier} 阶）` : '') : '（缺失）'}`);
}

// 盟约成员表：按调整结果同步
for (const a of ADJUST) {
  const idA = `${a.id}_a`;
  const recA = chess[idA];
  if (!recA) continue;
  for (const b of a.drop || []) {
    const rec = bonds[b];
    if (!rec) continue;
    for (const key of ['members', 'visibleMembers'])
      if (Array.isArray(rec[key])) rec[key] = rec[key].filter((x) => x !== idA);
  }
  for (const b of a.add || []) {
    const rec = bonds[b];
    if (!rec) { console.log(`! 缺盟约 ${b}`); continue; }
    for (const key of ['members', 'visibleMembers']) {
      const list = Array.isArray(rec[key]) ? rec[key] : (rec[key] = []);
      if (!list.includes(idA)) list.push(idA);
    }
  }
}

writeFileSync(CHESS, JSON.stringify(chess));
writeFileSync(BONDS, JSON.stringify(bonds));
console.log('done');
