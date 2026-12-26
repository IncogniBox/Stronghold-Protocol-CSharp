// mods-src/stardust-1/apply-band-icons.mjs
// 2026-12-11：把 5 个「重返星尘」策略的头像图标装进客户端资源。
//   源图：mods-src/stardust-1/band-icons/<iconId>.png（180×180）
//   目标：public/assets/band/<iconId>.png，并在 data/assets.json 的 bands 里登记。
// 用法：node mods-src/stardust-1/apply-band-icons.mjs
import { readFileSync, writeFileSync, copyFileSync, existsSync } from 'node:fs';
import { join, resolve } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const SRC = join(resolve(import.meta.dirname), 'band-icons');
const DEST = join(APP, 'public', 'assets', 'band');
const ASSETS = join(APP, 'data', 'assets.json');

const BANDS = [
  ['band_stardust_kaituo', '予愿安洁莉娜 · 开拓大地'],
  ['band_stardust_hundun', '谬因 · 混沌本质'],
  ['band_stardust_wuyou', '丰川祥子 · 无忧梦呓'],
  ['band_stardust_mogu', '刻俄柏 · 蕈菇幻觉'],
  ['band_stardust_meimeng', '莫菲斯 · 美梦成真'],
  ['band_stardust_ezhan', '斩业星熊 · 恶斩百业'],
  ['band_stardust_mio', '澪 · 金石冷月'],
];

const assets = JSON.parse(readFileSync(ASSETS, 'utf8'));
assets.bands = assets.bands || {};

const report = [];
for (const [id, label] of BANDS) {
  const from = join(SRC, id + '.png');
  if (!existsSync(from)) { report.push(`MISSING ${from}`); continue; }
  copyFileSync(from, join(DEST, id + '.png'));
  assets.bands[id] = '/assets/band/' + id + '.png';
  report.push(`${id} ← ${label}`);
}

writeFileSync(ASSETS, JSON.stringify(assets));
console.log(report.join('\n'));
