// mods-src/stardust-1/adjust-modules.mjs
// 【已停用 · 2026-12-16】维护者决定「模组等级全部改回官方」，本脚本的「按阶级 +1」口径作废，
// 再用它会把星尘改回旧口径。当前口径由 sync-v311.mjs 维护（普通 0 / 精锐 1，6 阶精锐 3）。
// 历史上它还把 12 个自选位与 config.economy.chessStatus 一起改坏过，见 fix-diy-slots.mjs。
// 
// 按《重构模拟新增盟约干员》的模组等级表调整星尘版本：
//   1–3 阶：普通 0 / 精锐 1
//   4–5 阶：普通 1 / 精锐 2
//   6–7 阶：普通 1 / 精锐 3
// 同时同步每条 chess 记录的 status.equipLevel 与 module.level / module.active。
// 用法：node mods-src/stardust-1/adjust-modules.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

console.log('adjust-modules.mjs 已停用：星尘的模组等级已改回官方口径，请用 sync-v311.mjs。');
process.exit(0);

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const CONFIG = join(VDIR, 'config.json');

const chess = JSON.parse(readFileSync(CHESS, 'utf8'));
const config = JSON.parse(readFileSync(CONFIG, 'utf8'));

function moduleLevel(tier, golden) {
  if (tier >= 6) return golden ? 3 : 1;
  if (tier >= 4) return golden ? 2 : 1;
  return golden ? 1 : 0;
}

for (const [t, st] of Object.entries(config.economy.chessStatus || {})) {
  const tier = Number(t);
  if (!st) continue;
  if (st.normal) st.normal.equipLevel = moduleLevel(tier, false);
  if (st.golden) st.golden.equipLevel = moduleLevel(tier, true);
}

let n = 0;
// 自选位（chess_char_{5,6}_diy{1..6}_{a,b}）不是棋子：它的 status 是「自选编队的形态要求」，
// 必须与 backups 里干员的形态键一一对应（官方 a=2/1/4/0、b=2/60/7/1|3）。改它会让所有自选都非法，
// 所以这里跳过（历史数据由 fix-diy-slots.mjs 恢复）。
const DIY_SLOT = /^chess_char_[56]_diy\d+_[ab]$/;
for (const [id, v] of Object.entries(chess)) {
  if (!v || v.tier == null) continue;
  if (DIY_SLOT.test(id)) continue;
  const lvl = moduleLevel(Number(v.tier) || 1, !!v.isGolden);
  v.status = v.status || {};
  v.status.equipLevel = lvl;
  if (v.module && typeof v.module === 'object') {
    v.module.level = lvl;
    v.module.active = lvl > 0;
  }
  n++;
}

writeFileSync(CHESS, JSON.stringify(chess));
writeFileSync(CONFIG, JSON.stringify(config));
console.log(`modules adjusted: ${n} records`);
