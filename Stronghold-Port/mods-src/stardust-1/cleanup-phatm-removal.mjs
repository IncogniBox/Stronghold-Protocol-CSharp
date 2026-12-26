// mods-src/stardust-1/cleanup-phatm-removal.mjs
// 酒神移除后的收尾：
//   * backups.json：替补列表 / 自选锁定来源里指向 chess_char_6_07_a/b 的项去掉；
//   * tokens.json：她专属的两个召唤物（owners 只剩已删棋子）一并删除；
//   * bonds.json：远见成员表只保留基础形态（去掉误加的 _b）。
// 用法：node mods-src/stardust-1/cleanup-phatm-removal.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const VDIR = 'D:/Stronghold-Protocol/上游/v0.4.2/data/versions/stardust-1';
const DEAD = new Set(['chess_char_6_07_a', 'chess_char_6_07_b']);
const DEAD_TOKENS = ['token_10054_phatm2_encdool', 'token_10055_phatm2_mndclv'];

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));

// backups
const backups = read(join(VDIR, 'backups.json'));
let cleaned = 0;
for (const unit of Object.values(backups.units || {})) {
  if (!Array.isArray(unit?.standsIn)) continue;
  const before = unit.standsIn.length;
  unit.standsIn = unit.standsIn.filter((x) => !DEAD.has(x));
  cleaned += before - unit.standsIn.length;
}
for (const tier of Object.values(backups.diy?.locked || {})) {
  for (const slot of Object.values(tier || {})) {
    if (!Array.isArray(slot?.from)) continue;
    const before = slot.from.length;
    slot.from = slot.from.filter((x) => !DEAD.has(x));
    cleaned += before - slot.from.length;
  }
}
writeFileSync(join(VDIR, 'backups.json'), JSON.stringify(backups));
console.log(`backups: 清掉 ${cleaned} 处指向已删棋子的引用`);

// tokens
const tokens = read(join(VDIR, 'tokens.json'));
for (const tid of DEAD_TOKENS) {
  if (tokens[tid]) { delete tokens[tid]; console.log(`- token ${tid}`); }
}
writeFileSync(join(VDIR, 'tokens.json'), JSON.stringify(tokens));

// bonds：远见只留基础形态
const bonds = read(join(VDIR, 'bonds.json'));
const visi = bonds.visiShip;
if (visi) {
  for (const key of ['members', 'visibleMembers']) {
    if (!Array.isArray(visi[key])) continue;
    const before = visi[key].length;
    visi[key] = [...new Set(visi[key])].filter((x) => !String(x).endsWith('_b'));
    console.log(`~ visiShip.${key}: ${before} → ${visi[key].length}`);
  }
}
writeFileSync(join(VDIR, 'bonds.json'), JSON.stringify(bonds));
console.log('done');
