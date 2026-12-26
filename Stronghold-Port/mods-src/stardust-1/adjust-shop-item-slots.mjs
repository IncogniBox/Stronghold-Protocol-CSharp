// mods-src/stardust-1/adjust-shop-item-slots.mjs
// 重返星尘：调度中心规则修改 —— 调度中心等阶达到 3 阶后，装备售出格 +1（各模式 shopSlots 的 item 从 1 变 2，
// 即 3~6 阶的装备栏位为 2）。可重复执行。
// 用法：node mods-src/stardust-1/adjust-shop-item-slots.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const VDIR = 'D:/Stronghold-Protocol/上游/v0.4.2/data/versions/stardust-1';
const CONFIG = join(VDIR, 'config.json');
const config = JSON.parse(readFileSync(CONFIG, 'utf8').replace(/^\uFEFF/, ''));

let changed = 0;
for (const [modeId, mode] of Object.entries(config.modes || {})) {
  const ss = mode && mode.shopSlots;
  if (!ss || typeof ss !== 'object' || Array.isArray(ss)) continue;
  for (const [lvl, slot] of Object.entries(ss)) {
    if (!slot || typeof slot !== 'object' || Array.isArray(slot)) continue;
    if (Number(lvl) < 3) continue;
    const before = Number(slot.item) || 0;
    const after = Math.max(2, before);
    if (after !== before) {
      slot.item = after;
      changed++;
      console.log(`~ ${modeId} shopSlots[${lvl}].item: ${before} → ${after}`);
    }
  }
}
if (changed) writeFileSync(CONFIG, JSON.stringify(config));
console.log(changed ? `已更新 ${changed} 个等级档位` : '已是目标规则，无需修改');
