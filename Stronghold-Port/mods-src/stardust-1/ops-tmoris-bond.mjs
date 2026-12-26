// mods-src/stardust-1/ops-tmoris-bond.mjs
// 重返星尘：八幡海铃（char_4186_tmoris）的盟约「协防干员」替换为「灵巧」（2026-12-23）
//   协防干员 emptyShip → 灵巧 skillfulShip（保持原位置，其余盟约不变）
// 用法：node mods-src/stardust-1/ops-tmoris-bond.mjs
import { readFileSync, writeFileSync, copyFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const BONDS = join(VDIR, 'bonds.json');

for (const [src, name] of [[CHESS, 'chess'], [BONDS, 'bonds']]) {
  copyFileSync(src, join(process.env.TEMP, `before-tmoris-bond-${name}.json`));
}

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const write = (p, v) => writeFileSync(p, JSON.stringify(v));
const chess = read(CHESS);
const bonds = read(BONDS);

const OLD = 'emptyShip';
const NEW = 'skillfulShip';
const IDS = ['chess_x_stardust_4186tmoris_a', 'chess_x_stardust_4186tmoris_b'];

for (const id of IDS) {
  const rec = chess[id];
  if (!rec) throw new Error(`缺少 ${id}`);
  const i = rec.bonds.indexOf(OLD);
  if (i < 0) throw new Error(`${id} 没有 ${OLD}`);
  rec.bonds[i] = NEW;
  console.log(`= ${id} bonds -> ${rec.bonds.join(',')}`);
}

const base = 'chess_x_stardust_4186tmoris_a';
for (const bondId of [OLD, NEW]) {
  const bond = bonds[bondId];
  if (!bond) throw new Error(`缺少盟约 ${bondId}`);
  const remove = bondId === OLD;
  for (const key of ['members', 'visibleMembers']) {
    if (!Array.isArray(bond[key])) continue;
    const had = bond[key].includes(base);
    if (remove && had) bond[key] = bond[key].filter((x) => x !== base);
    if (!remove && !had) bond[key] = bond[key].concat(base);
  }
  console.log(`~ ${bondId} members=${bond.members.length}`);
}

write(CHESS, chess);
write(BONDS, bonds);
console.log('done');
