// mods-src/stardust-1/adjust-kinetic-accelerator.mjs
// 动能加速器：阶级 6 → 5，叠加上限 60 → 20 层（数据 bb.layer_max，C# KineticAccelerator 读该参数）。
// 用法：node mods-src/stardust-1/adjust-kinetic-accelerator.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const VDIR = 'D:/Stronghold-Protocol/上游/v0.4.2/data/versions/stardust-1';
const ITEMS = join(VDIR, 'items.json');
const EFFECTS = join(VDIR, 'effects.json');

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const items = read(ITEMS);
const effects = read(EFFECTS);

const it = items['chess_item_6_07_e_a'];
if (!it) throw new Error('missing 动能加速器');
it.tier = 5;
it.desc = '每次攻击或治疗时攻击速度+2（最高20层）；若与“动能单手弩”同时持有则组合为“动能轰击弩”';
it.descRaw = '每次攻击或治疗时攻击速度<@ba.vup>+2</>（最高<@ba.vup>20</>层）；<@ba.rem>若与“动能单手弩”同时持有则组合为“动能轰击弩”</>';
it.buffs[0].bb.layer_max = 20;
it.params.layer_max = 20;

const ef = effects[it.effectId];
if (ef) {
  ef.desc = it.desc;
  ef.descRaw = it.descRaw;
  ef.buffs[0].bb.layer_max = 20;
  ef.params.layer_max = 20;
}

writeFileSync(ITEMS, JSON.stringify(items));
writeFileSync(EFFECTS, JSON.stringify(effects));
console.log('动能加速器：阶级 5，叠加上限 20 层');
