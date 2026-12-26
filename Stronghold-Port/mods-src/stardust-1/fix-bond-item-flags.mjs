// mods-src/stardust-1/fix-bond-item-flags.mjs
// 修正自定义盟约装备被误标为变形同构体（canGiveBond: true）的问题：
//   普通盟约装备的 canGiveBond 必须为 false，giveBondId 仅表示它可以与「变形同构体」配对。
//   受影响：雷姆必拓罐头（rimbillitonShip）、哥伦比亚木雕（columbiaShip）的普通/进阶形态。
// 用法：node mods-src/stardust-1/fix-bond-item-flags.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const ITEMS = join('D:/Stronghold-Protocol/上游/v0.4.2/data/versions/stardust-1', 'items.json');
const items = JSON.parse(readFileSync(ITEMS, 'utf8').replace(/^\uFEFF/, ''));
const TARGETS = [
  'chess_item_stardust_greencan_a', 'chess_item_stardust_greencan_b',
  'chess_item_stardust_companion_a', 'chess_item_stardust_companion_b',
];
let changed = 0;
for (const id of TARGETS) {
  const rec = items[id];
  if (!rec) continue;
  if (rec.canGiveBond !== false) {
    console.log(`~ ${id} ${rec.name}: canGiveBond ${rec.canGiveBond} → false (giveBondId=${rec.giveBondId})`);
    rec.canGiveBond = false;
    changed++;
  }
}
if (changed) writeFileSync(ITEMS, JSON.stringify(items));
console.log(changed ? `已修正 ${changed} 件装备` : '无需修改');
