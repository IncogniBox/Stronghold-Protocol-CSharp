// mods-src/stardust-1/apply-caledo-provoke.mjs
// 2026-12-11：镜匠（char_4169_caledo）新增【激发】盟约。
// 用法：node mods-src/stardust-1/apply-caledo-provoke.mjs && node mods-src/stardust-1/build.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const VDIR = 'D:/Stronghold-Protocol/上游/v0.4.2/data/versions/stardust-1';
const CHESS = join(VDIR, 'chess.json');
const PROVOKE = join(import.meta.dirname, 'bonds', 'provokeShip.json');
const CHAR = 'char_4169_caledo';
const BOND = 'provokeShip';

const chess = JSON.parse(readFileSync(CHESS, 'utf8'));
const report = [];
let normalId = null;

for (const rec of Object.values(chess)) {
  if (!rec || rec.charId !== CHAR) continue;
  rec.bonds = Array.isArray(rec.bonds) ? rec.bonds : [];
  if (!rec.bonds.includes(BOND)) rec.bonds.push(BOND);
  if (!rec.isGolden) normalId = rec.chessId;
  report.push(`${rec.chessId} ${rec.name} bonds=${rec.bonds.join(',')}`);
}
if (!normalId) throw new Error('星尘版本没有镜匠记录 ' + CHAR);

writeFileSync(CHESS, JSON.stringify(chess));

const mod = JSON.parse(readFileSync(PROVOKE, 'utf8'));
mod.members = mod.members || {};
mod.members.ids = mod.members.ids || [];
if (!mod.members.ids.includes(normalId)) mod.members.ids.push(normalId);
writeFileSync(PROVOKE, JSON.stringify(mod, null, 2) + '\n');

console.log(report.join('\n'));
console.log('provokeShip ids: ' + mod.members.ids.join(','));
