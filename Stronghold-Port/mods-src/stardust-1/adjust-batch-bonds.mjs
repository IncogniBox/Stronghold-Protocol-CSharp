// mods-src/stardust-1/adjust-batch-bonds.mjs
// 重返星尘 2026-12-18 批量调整：
//   贝洛内   突袭 → 崩解
//   八幡海铃 迅捷 → 协防干员；阶级 3 → 2
//   祐天寺若麦 阶级 2 → 3
//   哈洛德   + 聚合
//   极光     + 崩解
//   初雪     迅捷 → 助力
//   灵知     + 迅捷
//   暴行     + 奇迹
//   诗怀雅   + 远见
//   余       + 激发
//   黍       远见 → 助力
// 同时维护 bonds.json 的 members / visibleMembers（只记基础形态 _a）。
// 用法：node mods-src/stardust-1/adjust-batch-bonds.mjs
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

/** 干员基础 id → 调整项 */
const ADJUST = [
  { id: 'chess_char_5_13', name: '贝洛内', drop: ['raidShip'], add: ['quassusShip'] },
  { id: 'chess_x_stardust_4186tmoris', name: '八幡海铃', drop: ['swiftShip'], add: ['emptyShip'], tier: 2 },
  { id: 'chess_x_stardust_4185amoris', name: '祐天寺若麦', tier: 3 },
  { id: 'chess_char_2_10', name: '哈洛德', add: ['docShip'] },
  { id: 'chess_char_3_07', name: '极光', add: ['quassusShip'] },
  { id: 'chess_char_3_09', name: '初雪', drop: ['swiftShip'], add: ['deputShip'] },
  { id: 'chess_char_4_09', name: '灵知', add: ['swiftShip'] },
  { id: 'chess_x_stardust_230savage', name: '暴行', add: ['miraShip'] },
  { id: 'chess_char_3_27', name: '诗怀雅', add: ['visiShip'] },
  { id: 'chess_char_4_07', name: '余', add: ['provokeShip'] },
  { id: 'chess_char_5_05', name: '黍', drop: ['visiShip'], add: ['deputShip'] },
];

const priceOf = (tier, golden) => (config.economy.chessPrice[String(tier)] || {})[golden ? 'golden' : 'normal'];
const sellOf = (tier, golden) => (config.economy.chessSell[String(tier)] || {})[golden ? 'golden' : 'normal'];

for (const a of ADJUST) {
  const idA = a.id + '_a', idB = a.id + '_b';
  for (const [id, golden] of [[idA, false], [idB, true]]) {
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
  const recA = chess[idA];
  console.log(`${a.name}${recA ? '：' + recA.bonds.join(',') + (a.tier != null ? `（${a.tier} 阶）` : '') : '（缺失）'}`);
}

// 盟约成员表：按调整结果同步
for (const a of ADJUST) {
  const idA = a.id + '_a';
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
