// mods-src/stardust-1/adjust-items-doc.mjs
// 按「装备修改」文档调整 22 件装备（阶级 / 售价 / 描述 / 数值）：
//   1 卫戍推荐信 2 不屈弹射器 3 突袭手雷 4 崩解源石 5 迅捷作战粮 6 叙拉古正装 7 蜂鸣器
//   8 卡西米尔竞技旗 9 断裂东国打刀（改名） 10 歌利亚头盔 11 佣兵名牌 12 信标 13 天马之盔 14 天马之枪
//   15 莱塔尼亚小鼓 16 谢拉格不融冰 17 不退者之盾 18 可靠怀表 19 哥伦比亚木雕 20 多功能补剂
//   21 汲取者之心 22 投机骰子
// 官方装备的进阶（_b）售价保持官方口径 5；星尘自建装备（崩解源石 / 断裂东国打刀 / 哥伦比亚木雕）a/b 同价。
// 战斗行为：崩解源石数值在 C# StardustItems.cs（30/50）、哥伦比亚木雕穿甲/穿抗在 StardustItems.InstallCompanion；
// 其余读 bb 参数，改数据即可。
// 用法：node mods-src/stardust-1/adjust-items-doc.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const VDIR = 'D:/Stronghold-Protocol/上游/v0.4.2/data/versions/stardust-1';
const ITEMS = join(VDIR, 'items.json');
const EFFECTS = join(VDIR, 'effects.json');

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const write = (p, v) => writeFileSync(p, JSON.stringify(v));
const clone = (v) => JSON.parse(JSON.stringify(v));

const items = read(ITEMS);
const effects = read(EFFECTS);

/** 改一条装备记录；bbPatch / paramsPatch 合并进第一条 buff 的 bb 与 params。 */
function patchItem(id, p) {
  const it = items[id];
  if (!it) throw new Error('missing item ' + id);
  if (p.name != null) { it.name = p.name; it.effectName = p.name; }
  if (p.tier != null) it.tier = p.tier;
  if (p.price != null) it.price = p.price;
  if (p.desc != null) it.desc = p.desc;
  if (p.descRaw != null) it.descRaw = p.descRaw;
  if (p.bbPatch) {
    const b = it.buffs[0];
    b.bb = { ...(b.bb || {}), ...p.bbPatch };
  }
  if (p.paramsPatch) it.params = { ...(it.params || {}), ...p.paramsPatch };
  return it;
}

// 1. 卫戍推荐信：阶级 1，售价 1（描述不变）
patchItem('chess_item_2_08_e_a', { tier: 1, price: 1 });
patchItem('chess_item_2_08_e_b', { tier: 1 });

// 2. 不屈弹射器：阶级 1，售价 1（描述不变）
patchItem('chess_item_2_01_e_a', { tier: 1, price: 1 });
patchItem('chess_item_2_01_e_b', { tier: 1 });

// 3. 突袭手雷：阶级 1，售价 1（描述不变）
patchItem('chess_item_3_10_e_a', { tier: 1, price: 1 });
patchItem('chess_item_3_10_e_b', { tier: 1 });

// 4. 崩解源石：阶级 2，售价 2；防御削减 40/60 → 30/50
const oreDesc = (n) => `造成伤害时使目标防御力-${n}，至多5层`;
const oreRaw = (n) => `造成伤害时使目标防御力<@ba.vup>-${n}</>，至多<@autochess.dgreen>5</>层`;
patchItem('chess_item_stardust_quassusore_a', { tier: 2, price: 2, desc: oreDesc(30), descRaw: oreRaw(30) });
patchItem('chess_item_stardust_quassusore_b', { tier: 2, price: 2, desc: oreDesc(50), descRaw: oreRaw(50) });

// 5. 迅捷作战粮：阶级 2，售价 2（描述不变）
patchItem('chess_item_3_04_e_a', { tier: 2, price: 2 });
patchItem('chess_item_3_04_e_b', { tier: 2 });

// 6. 叙拉古正装：阶级 2，售价 2（描述不变）
patchItem('chess_item_3_01_e_a', { tier: 2, price: 2 });
patchItem('chess_item_3_01_e_b', { tier: 2 });

// 7. 蜂鸣器：阶级 3，售价 1（描述不变）
patchItem('chess_item_4_02_e_a', { tier: 3, price: 1 });
patchItem('chess_item_4_02_e_b', { tier: 3 });

// 8. 卡西米尔竞技旗：阶级 3，售价 2；进阶 160% → 200%
patchItem('chess_item_4_04_e_a', { tier: 3, price: 2 });
patchItem('chess_item_4_04_e_b', {
  tier: 3,
  desc: '部署后15秒内造成的伤害提升至200%，随后逐渐衰减',
  descRaw: '部署后<@ba.vup>15</>秒内造成的伤害提升至<@ba.vup>200%</>，随后逐渐衰减',
  bbPatch: { damage_scale: 2.0 },
  paramsPatch: { damage_scale: 2.0 },
});

// 9. 东国断打刀 → 断裂东国打刀：阶级 3，售价 2
const bladeName = '断裂东国打刀';
patchItem('chess_item_stardust_higashiblade_a', { name: bladeName, tier: 3, price: 2 });
patchItem('chess_item_stardust_higashiblade_b', { name: bladeName, tier: 3, price: 2 });

// 10. 歌利亚头盔：阶级 2，售价 1；生命上限 25/15 → 20/10，45/25 → 30/15
const helmDesc = (a, b) => `生命上限+${a}%；部署时若身前一格没有其他干员，生命上限额外+${b}%`;
const helmRaw = (a, b) => `生命上限<@ba.vup>+${a}%</>；部署时若身前一格没有其他干员，生命上限额外<@ba.vup>+${b}%</>`;
patchItem('chess_item_3_05_e_a', {
  tier: 2, price: 1, desc: helmDesc(20, 10), descRaw: helmRaw(20, 10),
  bbPatch: { init_max_hp: 0.20, ex_max_hp: 0.10 },
  paramsPatch: { init_max_hp: 0.20, ex_max_hp: 0.10 },
});
patchItem('chess_item_3_05_e_b', {
  tier: 2, desc: helmDesc(30, 15), descRaw: helmRaw(30, 15),
  bbPatch: { init_max_hp: 0.30, ex_max_hp: 0.15 },
  paramsPatch: { init_max_hp: 0.30, ex_max_hp: 0.15 },
});

// 11. 佣兵名牌：阶级 4，售价 2；基础 6%/6% 最多 6 层，进阶 10%/10% 最多 8 层
const mercDesc = (p, n) => `每有一种激活的盟约，使携带者攻击力+${p}%、生命上限+${p}%（最多叠加${n}次）`;
const mercRaw = (p, n) => `每有一种激活的盟约，使携带者攻击力<@ba.vup>+${p}%</>、生命上限<@ba.vup>+${p}%</>（最多叠加<@ba.vup>${n}</>次）`;
patchItem('chess_item_5_08_e_a', {
  tier: 4, price: 2, desc: mercDesc(6, 6), descRaw: mercRaw(6, 6),
  bbPatch: { max_layer: 6 }, paramsPatch: { max_layer: 6 },
});
patchItem('chess_item_5_08_e_b', {
  tier: 4, desc: mercDesc(10, 8), descRaw: mercRaw(10, 8),
  bbPatch: { atk: 0.10, hp: 0.10 }, paramsPatch: { atk: 0.10, hp: 0.10 },
});

// 12. 信标：阶级 4（售价 3 不变）
patchItem('chess_item_5_02_e_a', { tier: 4 });

// 13. 天马之盔：阶级 4，售价 2
patchItem('chess_item_5_05_e_a', { tier: 4, price: 2 });

// 14. 天马之枪：阶级 5，售价 3
patchItem('chess_item_6_01_e_a', { tier: 5, price: 3 });

// 15. 莱塔尼亚小鼓：阶级 3，售价 2；进阶回复 4 → 3 技力
patchItem('chess_item_4_09_e_a', { tier: 3, price: 2 });
patchItem('chess_item_4_09_e_b', {
  tier: 3,
  desc: '携带者攻击范围内每次有单位被击倒时回复3技力',
  descRaw: '携带者攻击范围内每次有单位被击倒时回复<@ba.vup>3</>技力',
  bbPatch: { sp: 3 },
  paramsPatch: { sp: 3 },
});

// 16. 谢拉格不融冰：阶级 3，售价 2；寒冷时长 1.5 → 1.2 秒
const iceDesc = (p) => `造成伤害时有${p}%概率对目标施加1.2秒的寒冷`;
const iceRaw = (p) => `造成伤害时有<@ba.vup>${p}%</>概率对目标施加<@ba.vup>1.2</>秒的<$ba.cold>寒冷</>`;
patchItem('chess_item_4_10_e_a', {
  tier: 3, price: 2, desc: iceDesc(12), descRaw: iceRaw(12),
  bbPatch: { cold: 1.2 }, paramsPatch: { cold: 1.2 },
});
patchItem('chess_item_4_10_e_b', {
  tier: 3, desc: iceDesc(20), descRaw: iceRaw(20),
  bbPatch: { cold: 1.2 }, paramsPatch: { cold: 1.2 },
});

// 17. 不退者之盾：阶级 4，售价 2（描述不变）
patchItem('chess_item_3_16_e_a', { tier: 4, price: 2 });

// 18. 可靠怀表：阶级 4，售价 2；技能消耗 -25% / -40%，技能期间攻速 -20%
const watchDesc = (c) => `携带者技能开启所需技力-${c}%，但技能期间攻击速度-20%`;
const watchRaw = (c) => `携带者技能开启所需技力<@ba.vup>-${c}%</>，但技能期间攻击速度<@ba.vdown>-20%</>`;
patchItem('chess_item_4_11_e_a', {
  tier: 4, price: 2, desc: watchDesc(25), descRaw: watchRaw(25),
  bbPatch: { sp_cost_scale: 0.75, attack_speed: -0.20 },
  paramsPatch: { sp_cost_scale: 0.75, attack_speed: -0.20 },
});
patchItem('chess_item_4_11_e_b', {
  tier: 4, desc: watchDesc(40), descRaw: watchRaw(40),
  bbPatch: { attack_speed: -0.20 },
  paramsPatch: { attack_speed: -0.20 },
});

// 19. 哥伦比亚木雕：阶级 3，售价 2；无视防御/法抗 6% / 9%
const woodDesc = (p) => `攻击无视目标${p}%防御力与法术抗性`;
const woodRaw = (p) => `攻击无视目标<@ba.vup>${p}%</>防御力与法术抗性`;
patchItem('chess_item_stardust_companion_a', {
  tier: 3, price: 2, desc: woodDesc(6), descRaw: woodRaw(6),
  bbPatch: { def_penetrate: 0.06, magic_resist_penetrate: 0.06 },
  paramsPatch: { def_penetrate: 0.06, magic_resist_penetrate: 0.06 },
});
patchItem('chess_item_stardust_companion_b', {
  tier: 3, price: 2, desc: woodDesc(9), descRaw: woodRaw(9),
  bbPatch: { def_penetrate: 0.09, magic_resist_penetrate: 0.09 },
  paramsPatch: { def_penetrate: 0.09, magic_resist_penetrate: 0.09 },
});

// 20. 多功能补剂：阶级 4，售价 2；每次伤害 +2 层 / 至多 20 层，进阶 +3 / 至多 30 层
const suppDesc = (a, n) => `携带者每次造成伤害时，自身所属已激活盟约临时层数+${a}（每场战斗最多叠加${n}层）`;
const suppRaw = (a, n) => `携带者每次造成伤害时，自身所属已激活盟约临时层数<@ba.vup>+${a}</>（每场战斗最多叠加<@ba.vup>${n}</>层）`;
patchItem('chess_item_3_13_e_a', {
  tier: 4, price: 2, desc: suppDesc(2, 20), descRaw: suppRaw(2, 20),
  bbPatch: { temp_stack_count_add: 2, temp_stack_count_max: 20 },
  paramsPatch: { temp_stack_count_add: 2, temp_stack_count_max: 20 },
});
patchItem('chess_item_3_13_e_b', {
  tier: 4, desc: suppDesc(3, 30), descRaw: suppRaw(3, 30),
  bbPatch: { temp_stack_count_add: 3, temp_stack_count_max: 30 },
  paramsPatch: { temp_stack_count_add: 3, temp_stack_count_max: 30 },
});

// 21. 汲取者之心：阶级 5，售价 3（描述不变）
patchItem('chess_item_6_09_e_a', { tier: 5, price: 3 });

// 22. 投机骰子：阶级 6，售价 3（描述不变）
patchItem('chess_item_5_06_e_a', { tier: 6, price: 3 });

// 同步效果记录（同 effectId 的 a/b 共用一个效果时，保留基础版描述）
const targetIds = [
  'chess_item_2_08_e_a', 'chess_item_2_08_e_b', 'chess_item_2_01_e_a', 'chess_item_2_01_e_b',
  'chess_item_3_10_e_a', 'chess_item_3_10_e_b', 'chess_item_stardust_quassusore_a', 'chess_item_stardust_quassusore_b',
  'chess_item_3_04_e_a', 'chess_item_3_04_e_b', 'chess_item_3_01_e_a', 'chess_item_3_01_e_b',
  'chess_item_4_02_e_a', 'chess_item_4_02_e_b', 'chess_item_4_04_e_a', 'chess_item_4_04_e_b',
  'chess_item_stardust_higashiblade_a', 'chess_item_stardust_higashiblade_b',
  'chess_item_3_05_e_a', 'chess_item_3_05_e_b', 'chess_item_5_08_e_a', 'chess_item_5_08_e_b',
  'chess_item_5_02_e_a', 'chess_item_5_05_e_a', 'chess_item_6_01_e_a',
  'chess_item_4_09_e_a', 'chess_item_4_09_e_b', 'chess_item_4_10_e_a', 'chess_item_4_10_e_b',
  'chess_item_3_16_e_a', 'chess_item_4_11_e_a', 'chess_item_4_11_e_b',
  'chess_item_stardust_companion_a', 'chess_item_stardust_companion_b',
  'chess_item_3_13_e_a', 'chess_item_3_13_e_b', 'chess_item_6_09_e_a', 'chess_item_5_06_e_a',
];
const effSource = new Map();
for (const id of targetIds) {
  const it = items[id];
  if (!it) continue;
  const cur = effSource.get(it.effectId);
  if (!cur || it.isGolden === false) effSource.set(it.effectId, it);
}
for (const [effectId, it] of effSource) {
  const ef = effects[effectId];
  if (!ef) continue;
  ef.name = it.name;
  ef.desc = it.desc;
  ef.descRaw = it.descRaw;
  ef.buffs = clone(it.buffs);
  ef.params = clone(it.params || {});
}

write(ITEMS, items);
write(EFFECTS, effects);
console.log('已更新 22 件装备（items/effects）');
