// mods-src/stardust-1/strip-bonded-diy-pool.mjs
// 重返星尘版本：把已经在棋盘/盟约体系中（chess.json 中存在对应棋子且带盟约关系）的干员
// 从「自选编队」的 ownedPool 中移除，避免同一干员既能作为普通棋子出战、又能走自选槽绕过自身盟约。
// 只改 data/versions/stardust-1/backups.json 的 diy.ownedPool；diy.operators / prototypes 保持原样。
// 用法：node mods-src/stardust-1/strip-bonded-diy-pool.mjs [--dry]
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const BACKUPS = join(VDIR, 'backups.json');
const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const dry = process.argv.includes('--dry');

const chess = read(CHESS);
const backups = read(BACKUPS);
const diy = backups?.diy;
if (!diy || !Array.isArray(diy.ownedPool)) {
  console.error('backups.json 没有 diy.ownedPool');
  process.exit(1);
}

// charId → 该干员的普通棋子记录（非自选位，且带盟约）
const bonded = new Map();
for (const rec of Object.values(chess)) {
  if (!rec || rec.isDiy || !rec.charId || !Array.isArray(rec.bonds) || rec.bonds.length === 0) continue;
  if (!bonded.has(rec.charId)) bonded.set(rec.charId, new Set());
  const set = bonded.get(rec.charId);
  for (const b of rec.bonds) set.add(b);
}

const removed = [];
const kept = [];
for (const charId of diy.ownedPool) {
  const bonds = bonded.get(charId);
  if (bonds) removed.push({ charId, name: diy.operators?.[charId]?.name || backups.units?.[charId]?.name || '', bonds: [...bonds] });
  else kept.push(charId);
}

console.log(`自选池 ${diy.ownedPool.length} 人：移除已有对应盟约关系的干员 ${removed.length} 人，保留 ${kept.length} 人`);
for (const r of removed) console.log(`  - ${r.charId} ${r.name} [${r.bonds.join(', ')}]`);
if (!removed.length) {
  console.log('无需修改');
} else if (dry) {
  console.log('（--dry：未写入）');
} else {
  diy.ownedPool = kept;
  writeFileSync(BACKUPS, JSON.stringify(backups));
  console.log(`已写入 ${BACKUPS}`);
}
