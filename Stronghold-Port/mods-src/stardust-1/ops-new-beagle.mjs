// mods-src/stardust-1/ops-new-beagle.mjs
// 重返星尘：新增 米格鲁 char_122_beagle 1阶 坚守（无特质）
// 用法：node mods-src/stardust-1/ops-new-beagle.mjs
// 之后运行：node mods-src/stardust-1/align-official-operators.mjs --extra=chess_x_stardust_122beagle_a,chess_x_stardust_122beagle_b
import { readFileSync, writeFileSync, copyFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const BONDS = join(VDIR, 'bonds.json');
const CONFIG = join(VDIR, 'config.json');

for (const [src, name] of [[CHESS, 'chess'], [BONDS, 'bonds']]) {
  copyFileSync(src, join(process.env.TEMP, `before-beagle-${name}.json`));
}

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const write = (p, v) => writeFileSync(p, JSON.stringify(v));
const clone = (v) => JSON.parse(JSON.stringify(v));
const chess = read(CHESS);
const bonds = read(BONDS);
const config = read(CONFIG);

const priceOf = (tier, golden) =>
  (config.economy.chessPrice[String(tier)] || {})[golden ? 'golden' : 'normal'] ?? 3;
const sellOf = (tier, golden) =>
  (config.economy.chessSell[String(tier)] || {})[golden ? 'golden' : 'normal'] ?? 1;
const statusOf = (tier, golden) => {
  const s = config.economy.chessStatus[String(tier)][golden ? 'golden' : 'normal'];
  return { phase: s.phase, level: s.level, skillLevel: s.skillLevel, equipLevel: s.equipLevel };
};

const charId = 'char_122_beagle';
const tier = 1;
for (const [id, rec] of Object.entries(chess)) {
  if (rec && rec.charId === charId && id.startsWith('chess_x_stardust_')) {
    delete chess[id];
    console.log(`- 清理旧记录 ${id}`);
  }
}

let maxIdent = 0, maxSort = 0;
for (const v of Object.values(chess)) {
  maxIdent = Math.max(maxIdent, Number(v.identifier) || 0);
  maxSort = Math.max(maxSort, Number(v.shopSortId) || 0);
}

const idA = 'chess_x_stardust_122beagle_a', idB = 'chess_x_stardust_122beagle_b';
const tplA = chess['chess_char_1_06_a'], tplB = chess['chess_char_1_06_b'];
if (!tplA || !tplB) throw new Error('模板缺失');
const mk = (tpl, golden, id) => {
  const v = clone(tpl);
  Object.assign(v, {
    chessId: id, baseId: idA, goldenId: idB, isGolden: golden,
    tier, visible: true, isHidden: false, isDiy: false, chessType: 'NORMAL',
    identifier: ++maxIdent, shopSortId: ++maxSort,
    charId, name: '米格鲁',
    bonds: ['steadShip'],
    garrisonIds: [],
    price: priceOf(tier, golden), sellPrice: sellOf(tier, golden),
    upgradeNum: golden ? 0 : (config.economy.mergeCount ?? 3),
    upgradeChessId: golden ? null : idB,
    status: statusOf(tier, golden),
    backup: { charId, tmplId: null, skillIndex: 0, uniEquipId: null, potRank: 0 },
    skill: null, skills: [], talents: [], tokens: [], module: null,
  });
  delete v.standInFor; delete v.diyFor;
  return v;
};
chess[idA] = mk(tplA, false, idA);
chess[idB] = mk(tplB, true, idB);
console.log(`+ 米格鲁 (${charId}) tier ${tier} → ${idA} / ${idB}`);

// 盟约成员同步（只记基础形态 _a）
const bondId = 'steadShip';
const bond = bonds[bondId];
const members = [];
for (const rec of Object.values(chess)) {
  if (!rec || rec.isGolden || rec.visible === false || rec.isHidden) continue;
  if (Array.isArray(rec.bonds) && rec.bonds.includes(bondId)) members.push(rec.chessId);
}
bond.members = members;
bond.visibleMembers = members.slice();
console.log(`~ ${bondId} members=${members.length}`);

write(CHESS, chess);
write(BONDS, bonds);
console.log('done');
