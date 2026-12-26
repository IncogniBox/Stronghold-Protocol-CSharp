// mods-src/stardust-1/apply-bond-icons.mjs
// 2026-12-11：把改好的盟约图标覆盖到客户端资源目录。
//   源图：mods-src/stardust-1/bond-icons/<bondId>.png
//   目标：public/assets/bond/<bondId>.png（assets.json 的 bonds 映射已指向这里）
// 用法：node mods-src/stardust-1/apply-bond-icons.mjs
import { readFileSync, writeFileSync, copyFileSync, existsSync } from 'node:fs';
import { join, resolve } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const SRC = join(resolve(import.meta.dirname), 'bond-icons');
const DEST = join(APP, 'public', 'assets', 'bond');
const ASSETS = join(APP, 'data', 'assets.json');

const BONDS = [
  ['traderShip', '调度员'],
  ['columbiaShip', '哥伦比亚'],
];

const assets = JSON.parse(readFileSync(ASSETS, 'utf8'));
assets.bonds = assets.bonds || {};

const report = [];
for (const [id, label] of BONDS) {
  const from = join(SRC, id + '.png');
  if (!existsSync(from)) { report.push(`MISSING ${from}`); continue; }
  copyFileSync(from, join(DEST, id + '.png'));
  assets.bonds[id] = '/assets/bond/' + id + '.png';
  report.push(`${id} ← ${label}`);
}

writeFileSync(ASSETS, JSON.stringify(assets));
console.log(report.join('\n'));
