// mods-src/stardust-1/update-changed-operators.mjs
// 文档「更改」的 8 名现有干员：按文档补/改羁绊，并给星极加两星合成。
// 用法：node mods-src/stardust-1/update-changed-operators.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const CHESS = join(VDIR, 'chess.json');
const CONFIG = join(VDIR, 'config.json');

const chess = JSON.parse(readFileSync(CHESS, 'utf8'));
const config = JSON.parse(readFileSync(CONFIG, 'utf8'));

// baseId → 文档要求的所有羁绊
const specs = {
  chess_char_1_13_a: ['rimbillitonShip', 'skillfulShip'], // 霜叶
  chess_char_5_26_a: ['rimbillitonShip', 'miraShip'], // 阿米娅
  chess_char_5_21_a: ['investShip', 'traderShip'], // 可露希尔
  chess_char_2_18_a: ['columbiaShip', 'miraShip'], // 星极（0.4.2 轮替后槽位；官方盟约未变）
  chess_char_2_22_a: ['columbiaShip', 'deputShip', 'miraShip'], // 星源（0.4.2：+mira）
  chess_char_4_18_a: ['columbiaShip', 'arcaneShip', 'preciShip'], // 霍尔海雅
  chess_char_4_14_a: ['columbiaShip', 'victoriaShip', 'steadShip'], // 涤火杰西卡
  chess_char_5_18_a: ['columbiaShip', 'arcaneShip', 'swiftShip'], // 溯光星源
};

const changed = [];
for (const [baseId, bonds] of Object.entries(specs)) {
  const n = chess[baseId];
  if (!n) { console.log('missing', baseId); continue; }
  const g = chess[n.goldenId];
  for (const rec of [n, g]) {
    if (!rec) continue;
    rec.bonds = bonds.slice();
  }
  changed.push(`${baseId} ${n.name}: ${bonds.join(',')}`);
}

// 星极：只需两名即可合成精锐
config.economy.mergeCountOverrides = config.economy.mergeCountOverrides || {};
config.economy.mergeCountOverrides['chess_char_2_18_a'] = 2;

writeFileSync(CHESS, JSON.stringify(chess));
writeFileSync(CONFIG, JSON.stringify(config));
console.log(changed.join('\n'));
console.log('star merge override: 2');
