// mods-src/stardust-1/rename-items.mjs
// 装备改名：同行者 → 哥伦比亚木雕；绿叶菜罐头 → 雷姆必拓罐头。
// 只改显示名（items/effects 的 name、effectName）与提到旧名的描述（garrison 的售出特质），
// 装备 id / 图标 / 行为都不动。
// 用法：node mods-src/stardust-1/rename-items.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const VDIR = 'D:/Stronghold-Protocol/上游/v0.4.2/data/versions/stardust-1';
const RENAME = [
  ['同行者', '哥伦比亚木雕'],
  ['绿叶菜罐头', '雷姆必拓罐头'],
];

for (const file of ['items.json', 'effects.json', 'garrisons.json']) {
  const path = join(VDIR, file);
  const raw = readFileSync(path, 'utf8').replace(/^\uFEFF/, '');
  let next = raw;
  for (const [from, to] of RENAME) next = next.split(from).join(to);
  if (next === raw) { console.log(`= ${file} 无需改动`); continue; }
  JSON.parse(next);
  writeFileSync(path, next);
  console.log(`~ ${file} 已更新`);
}
console.log('改名完成：同行者 → 哥伦比亚木雕；绿叶菜罐头 → 雷姆必拓罐头');
