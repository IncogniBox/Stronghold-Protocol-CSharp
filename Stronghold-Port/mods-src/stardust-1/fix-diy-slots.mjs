// mods-src/stardust-1/fix-diy-slots.mjs
// 修复「自选编队」的空位状态：adjust-modules.mjs 曾把所有 chess 记录的 equipLevel 按阶级改写，
// 连 12 个自选位（chess_char_{5,6}_diy{1..6}_{a,b}）也一起改了，于是
//   5 阶空位 a 要 2/1/4/1、b 要 2/60/7/2；6 阶空位 a 要 2/1/4/1
// 而 backups 里所有干员的形态只有 2/1/4/0、2/60/7/1、2/60/7/3（shared/standIn.js unitForm 精确匹配），
// 结果任何自选干员都会被 shared/diy.js 判为 "no form for <slot>"，整个自选编队失效。
// 官方第三期下半（v3_1_1）的自选位是 a=2/1/4/0、5 阶 b=2/60/7/1、6 阶 b=2/60/7/3，这里按官方恢复。
// 用法：node mods-src/stardust-1/fix-diy-slots.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const OFFICIAL = join(APP, 'data', 'versions', 'act3autochess-v3_1_1', 'chess.json');
const CHESS = join(APP, 'data', 'versions', 'stardust-1', 'chess.json');
const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));

const official = read(OFFICIAL);
const chess = read(CHESS);
const SLOT = /^chess_char_[56]_diy\d+_[ab]$/;

let fixed = 0;
for (const id of Object.keys(chess)) {
  if (!SLOT.test(id)) continue;
  const src = official[id];
  if (!src || !src.status) {
    console.error(`! 官方没有 ${id} 的 status，跳过`);
    continue;
  }
  const before = JSON.stringify(chess[id].status);
  const after = JSON.stringify(src.status);
  if (before === after) continue;
  chess[id].status = { ...src.status };
  fixed++;
  console.log(`  ${id}: ${before} → ${after}`);
}
if (fixed) {
  writeFileSync(CHESS, JSON.stringify(chess));
  console.log(`自选位状态已按官方恢复：${fixed} 条`);
} else {
  console.log('自选位状态与官方一致，无需修改');
}
