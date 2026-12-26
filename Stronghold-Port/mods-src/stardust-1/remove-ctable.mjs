// mods-src/stardust-1/remove-ctable.mjs
// 2026-12-11：把晓歌（char_497_ctable）从重返星尘版本移除（棋子、特质记录、盟约名单）。
// 用法：node mods-src/stardust-1/remove-ctable.mjs && node mods-src/stardust-1/build.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const VDIR = 'D:/Stronghold-Protocol/上游/v0.4.2/data/versions/stardust-1';
const CHESS = join(VDIR, 'chess.json');
const GARRISONS = join(VDIR, 'garrisons.json');
const BONDS = join(VDIR, 'bonds.json');

const REMOVED = ['chess_x_stardust_497ctable_a', 'chess_x_stardust_497ctable_b'];
const chess = JSON.parse(readFileSync(CHESS, 'utf8'));
const garrisons = JSON.parse(readFileSync(GARRISONS, 'utf8'));
const bonds = JSON.parse(readFileSync(BONDS, 'utf8'));

const report = [];
for (const id of REMOVED) {
  if (chess[id]) { delete chess[id]; report.push('chess -' + id); }
  const gid = 'garrison_x_stardust_' + id.replace('chess_x_stardust_', '');
  if (garrisons[gid]) { delete garrisons[gid]; report.push('garrison -' + gid); }
}

// 盟约成员表里的残留。
for (const [bid, b] of Object.entries(bonds)) {
  if (!b || !Array.isArray(b.members)) continue;
  const before = b.members.length;
  b.members = b.members.filter((x) => !REMOVED.includes(x));
  if (b.members.length !== before) report.push(`${bid} members ${before}→${b.members.length}`);
}

// 其它地方的 owners / 引用。
for (const [gid, g] of Object.entries(garrisons)) {
  if (!g || !Array.isArray(g.owners)) continue;
  const before = g.owners.length;
  g.owners = g.owners.filter((x) => !REMOVED.includes(x));
  if (g.owners.length !== before) report.push(`garrison ${gid} owners 清理`);
}

writeFileSync(CHESS, JSON.stringify(chess));
writeFileSync(GARRISONS, JSON.stringify(garrisons));
writeFileSync(BONDS, JSON.stringify(bonds));
console.log(report.join('\n') || 'nothing to remove');
