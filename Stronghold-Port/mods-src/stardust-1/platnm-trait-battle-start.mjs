// mods-src/stardust-1/platnm-trait-battle-start.mjs
// 重返星尘：白金（char_204_platnm）特质改为 <战斗开始时>（2026-12-24）
//   原：<休整期结束时>获得身前一格【卡西米尔】干员（精锐任意干员）的附加盟约
//   新：<战斗开始时>获得身前一格【卡西米尔】干员（精锐任意干员）的附加盟约（会改变当前盟约的激活状态）
// 用法：node mods-src/stardust-1/platnm-trait-battle-start.mjs
import { readFileSync, writeFileSync, copyFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const GARRISONS = join(VDIR, 'garrisons.json');

copyFileSync(GARRISONS, join(process.env.TEMP, 'before-platnm-battle-start-garrisons.json'));
const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const garrisons = read(GARRISONS);

const SPECS = {
  garrison_x_stardust_204platnm_a: '<战斗开始时>获得身前一格【卡西米尔】干员的附加盟约（会改变当前盟约的激活状态）',
  garrison_x_stardust_204platnm_b: '<战斗开始时>获得身前一格干员的附加盟约（会改变当前盟约的激活状态）',
};
for (const [id, desc] of Object.entries(SPECS)) {
  const g = garrisons[id];
  if (!g) throw new Error(`缺少 ${id}`);
  g.desc = desc;
  g.descRaw = desc;
  g.eventType = 'IN_BATTLE';
  g.eventTypeDesc = '持续叠加';
  g.eventTypeIcon = 'icon_bond';
  console.log(`= ${id}: ${desc}`);
}

writeFileSync(GARRISONS, JSON.stringify(garrisons));
console.log('done');
