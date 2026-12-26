// mods-src/stardust-1/set-pine-first.mjs
// 重返星尘：将野鬃、远牙、焰尾（普通/精锐）的【红松骑士团】（pineShip）调整为第一盟约（bonds[0]）。
// 用法：node mods-src/stardust-1/set-pine-first.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const CHESS = join('D:/Stronghold-Protocol/上游/v0.4.2/data/versions/stardust-1', 'chess.json');
const chess = JSON.parse(readFileSync(CHESS, 'utf8').replace(/^\uFEFF/, ''));
const CHARS = new Set(['char_496_wildmn', 'char_430_fartth', 'char_420_flamtl']);
let changed = 0;
for (const [id, rec] of Object.entries(chess)) {
  if (!rec || !CHARS.has(rec.charId) || !Array.isArray(rec.bonds)) continue;
  const i = rec.bonds.indexOf('pineShip');
  if (i <= 0) continue;
  const before = rec.bonds.slice();
  rec.bonds = ['pineShip', ...before.filter((b) => b !== 'pineShip')];
  console.log(`~ ${id} ${rec.name}: [${before.join(', ')}] → [${rec.bonds.join(', ')}]`);
  changed++;
}
if (changed) writeFileSync(CHESS, JSON.stringify(chess));
console.log(changed ? `已调整 ${changed} 条干员记录` : '已是目标顺序，无需修改');
