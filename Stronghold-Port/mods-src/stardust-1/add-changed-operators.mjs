// mods-src/stardust-1/add-changed-operators.mjs
// 第五批：把「更改干员」里星尘版本基座中没有的 4 人从根数据复制进来，并按文档追加盟约。
//   寒芒克洛丝 / 莱恩哈特 / 断崖 → 追加雷姆必拓
//   松果 → 追加哥伦比亚
// 星尘基座把同名 chessId 分给了别的干员，所以这里统一用 chess_x_stardust_<short>_a/_b 新 id，
// 并在 C# Kits 里把新 id 指回同名官方 kit。
// 用法：node mods-src/stardust-1/add-changed-operators.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const CONFIG = join(VDIR, 'config.json');
const ROOT = join(APP, 'data', 'chess.json');

const chess = JSON.parse(readFileSync(CHESS, 'utf8'));
const config = JSON.parse(readFileSync(CONFIG, 'utf8'));
const root = JSON.parse(readFileSync(ROOT, 'utf8'));
const clone = (v) => JSON.parse(JSON.stringify(v));
const shortId = (c) => c.replace(/^char_/, '').replace(/_/g, '');

const SPECS = [
  { charId: 'char_1021_kroos2', tier: 3, bonds: ['rimbillitonShip', 'preciShip'], replaceBonds: true },
  { charId: 'char_373_lionhd', bond: 'rimbillitonShip' },
  { charId: 'char_294_ayer', bond: 'rimbillitonShip' },
  { charId: 'char_440_pinecn', bond: 'columbiaShip' },
];

let maxIdentifier = 0, maxSort = 0;
for (const v of Object.values(chess)) {
  maxIdentifier = Math.max(maxIdentifier, Number(v.identifier) || 0);
  maxSort = Math.max(maxSort, Number(v.shopSortId) || 0);
}

const added = [];
for (const spec of SPECS) {
  const normal = Object.values(root).find((v) => v && v.charId === spec.charId && !v.isGolden);
  const golden = Object.values(root).find((v) => v && v.charId === spec.charId && v.isGolden);
  if (!normal || !golden) { console.log('source missing', spec.charId); continue; }
  const idA = `chess_x_stardust_${shortId(spec.charId)}_a`;
  const idB = `chess_x_stardust_${shortId(spec.charId)}_b`;
  if (chess[idA] || chess[idB]) { console.log('exists', spec.charId); continue; }

  for (const [src, id, isGold] of [[normal, idA, false], [golden, idB, true]]) {
    const v = clone(src);
    v.chessId = id;
    v.baseId = idA;
    v.goldenId = idB;
    v.isGolden = isGold;
    v.upgradeChessId = isGold ? null : idB;
    if (spec.tier) {
      v.tier = spec.tier;
      const price = config.economy?.chessPrice?.[String(spec.tier)];
      const sell = config.economy?.chessSell?.[String(spec.tier)];
      if (price) v.price = price[isGold ? 'golden' : 'normal'];
      if (sell) v.sellPrice = sell[isGold ? 'golden' : 'normal'];
    }
    if (spec.replaceBonds) v.bonds = spec.bonds.slice();
    else {
      v.bonds = Array.isArray(v.bonds) ? v.bonds : [];
      if (!v.bonds.includes(spec.bond)) v.bonds.push(spec.bond);
    }
    v.visible = true;
    v.isHidden = false;
    v.identifier = ++maxIdentifier;
    v.shopSortId = ++maxSort;
    chess[id] = v;
    added.push(`${id} ${v.name} +${spec.bond}`);
  }
}

writeFileSync(CHESS, JSON.stringify(chess));
console.log(added.join('\n'));
console.log(`added ${added.length} records`);
