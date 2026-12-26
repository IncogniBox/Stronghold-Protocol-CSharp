// mods-src/stardust-1/fix-trader-assets.mjs
// 2026-12-11：补齐调度员成员的立绘 / 模型 / 技能图标引用。
//   九色鹿（char_4019_ncdeer）：
//     - 资源文件本来就在 public/assets 里，但 data/assets.json 没有 chars 条目；
//     - 棋子 assets 还错误地指向巫恋（char_254_vodfox）的头像/模型。
//   这里把 v0.4.1 的完整 chars 条目并回 assets.json，并把棋子 assets 指回自己。
// 用法：node mods-src/stardust-1/fix-trader-assets.mjs
import { readFileSync, writeFileSync, existsSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const OLD = 'D:/Stronghold-Protocol/上游/v0.4.1/data/assets.json';
const ASSETS = join(APP, 'data', 'assets.json');
const CHESS = join(APP, 'data', 'versions', 'stardust-1', 'chess.json');

const assets = JSON.parse(readFileSync(ASSETS, 'utf8'));
const chess = JSON.parse(readFileSync(CHESS, 'utf8'));
assets.chars = assets.chars || {};

const report = [];

// 1) 九色鹿的 chars 条目（从上一版完整的 manifest 取，路径已核对都存在）。
if (!assets.chars['char_4019_ncdeer']) {
  if (!existsSync(OLD)) throw new Error('缺少 ' + OLD + '，无法取九色鹿的 manifest 条目');
  const old = JSON.parse(readFileSync(OLD, 'utf8'));
  const entry = old.chars && old.chars['char_4019_ncdeer'];
  if (!entry) throw new Error('v0.4.1 manifest 里也没有 char_4019_ncdeer');
  assets.chars['char_4019_ncdeer'] = entry;
  report.push('assets.chars[char_4019_ncdeer] 已补入');
} else {
  report.push('assets.chars[char_4019_ncdeer] 已存在');
}

// 2) 棋子 assets 指回自己（普通 / 精锐）。
const FIX = {
  'char_4019_ncdeer': {
    normal: { avatar: 'char_4019_ncdeer', portrait: 'char_4019_ncdeer_1', spine: 'char_4019_ncdeer', skillIcon: 'skchr_ncdeer_2', subProfIcon: 'sub_blessing_icon' },
    golden: { avatar: 'char_4019_ncdeer_2', portrait: 'char_4019_ncdeer_2', spine: 'char_4019_ncdeer', skillIcon: 'skchr_ncdeer_2', subProfIcon: 'sub_blessing_icon' },
  },
};

for (const rec of Object.values(chess)) {
  if (!rec || !FIX[rec.charId]) continue;
  const f = FIX[rec.charId][rec.isGolden ? 'golden' : 'normal'];
  rec.assets = { ...(rec.assets || {}), ...f };
  report.push(`${rec.chessId} ${rec.name} assets=${JSON.stringify(rec.assets)}`);
}

writeFileSync(ASSETS, JSON.stringify(assets));
writeFileSync(CHESS, JSON.stringify(chess));
console.log(report.join('\n'));
