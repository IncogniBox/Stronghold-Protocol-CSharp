// mods-src/stardust-1/suzuran-trait.mjs
// 重返星尘：叙拉古 铃兰（char_358_lisa，5 阶，叙拉古/东/聚合）
//   特质：<进入休整期时>触发身前一格的其他干员的“获得时”与“售出时”类效果
//   精锐化特质：<进入休整期时>触发身前两格的其他干员的“获得时”与“售出时”类效果
// 用法：node mods-src/stardust-1/suzuran-trait.mjs
import { readFileSync, writeFileSync, copyFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const GARRISONS = join(VDIR, 'garrisons.json');

copyFileSync(GARRISONS, join(process.env.TEMP, 'before-suzuran-garrisons.json'));

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const write = (p, v) => writeFileSync(p, JSON.stringify(v));
const garrisons = read(GARRISONS);

const EVENTS = 'SERVER_GAIN,SERVER_CHESS_SOLD';

const a = garrisons['garrison_77_a'];
const b = garrisons['garrison_77_b'];
if (!a || !b) throw new Error('缺少 garrison_77_a / garrison_77_b');

a.desc = '<进入休整期时>触发身前一格的其他干员的“获得时”与“售出时”类效果';
a.descRaw = a.desc;
a.bbStr = { ...(a.bbStr || {}), scope: 'front', event: EVENTS, conditionkey: 'character_target_inboard' };

b.desc = '<进入休整期时>触发身前两格的其他干员的“获得时”与“售出时”类效果';
b.descRaw = b.desc;
b.bbStr = { ...(b.bbStr || {}), event: EVENTS, conditionkey: 'character_target_inboard' };

write(GARRISONS, garrisons);
console.log('~ 铃兰 garrison_77_a/b 更新为“获得时”与“售出时”触发');
