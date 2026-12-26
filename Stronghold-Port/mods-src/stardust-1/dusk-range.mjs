// mods-src/stardust-1/dusk-range.mjs
// 重返星尘 · 夕（chess_char_6_17_a / _b）的基础攻击范围改成与死芒（char_450_necras）一致：
// 死芒在 backups 里的形态是 rangeId 3-1、10 格（中线 4 格、两侧各 3 格）。只改基础范围，
// 技能范围（泼墨淋漓 4/5/4、写意胜形 3/4/4/4/3）不动。
// 用法：node mods-src/stardust-1/dusk-range.mjs [--dry]
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const read = (n) => JSON.parse(readFileSync(join(VDIR, n + '.json'), 'utf8').replace(/^\uFEFF/, ''));
const DRY = process.argv.includes('--dry');

const backups = read('backups');
const chess = read('chess');

const necras = backups.units.char_450_necras.forms['2/60/7/3'];
const rangeId = necras.rangeId;
const rangeGrid = JSON.parse(JSON.stringify(necras.rangeGrid));
console.log(`死芒范围：${rangeId}（${rangeGrid.length} 格）`);

let changed = 0;
for (const id of ['chess_char_6_17_a', 'chess_char_6_17_b']) {
  const rec = chess[id];
  if (!rec) {
    console.error(`! 找不到 ${id}`);
    continue;
  }
  const before = `${rec.rangeId}（${(rec.rangeGrid || []).length} 格）`;
  if (rec.rangeId === rangeId && JSON.stringify(rec.rangeGrid) === JSON.stringify(rangeGrid)) {
    console.log(`  ${id}: 已是 ${before}`);
    continue;
  }
  rec.rangeId = rangeId;
  rec.rangeGrid = JSON.parse(JSON.stringify(rangeGrid));
  changed++;
  console.log(`  ${id} ${rec.name}: ${before} → ${rangeId}（${rangeGrid.length} 格）`);
}

if (!DRY && changed) {
  writeFileSync(join(VDIR, 'chess.json'), JSON.stringify(chess));
  console.log(`写入 ${changed} 条`);
} else {
  console.log(DRY ? '(dry run，未写入)' : '无需修改');
}
