// mods-src/stardust-1/adjust-items-doc3.mjs
// 按新版「装备修改」文档调整：
//   7 蜂鸣器（阶级 2，生命上限 +30% / +50%）
//   23 激发针剂（阶级 2 售价 2，狂躁损伤 6% / 10%）
//   24 瓶装烈性反应（阶级 6 售价 3，元素爆发增伤 60% / 90%）
//   25 护盾无人机（阶级 2 售价 2，描述数值不变）
//   26 双模机械臂（阶级 4 售价 3，攻击力 +25% / +40%）
// 用法：node mods-src/stardust-1/adjust-items-doc3.mjs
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

function buffOf(it, bbKey) {
  return it.buffs.find((b) => (b.bbStr && b.bbStr.key === bbKey) || b.key === bbKey);
}

function patch(id, p) {
  const it = items[id];
  if (!it) throw new Error('missing ' + id);
  if (p.tier != null) it.tier = p.tier;
  if (p.price != null) it.price = p.price;
  if (p.desc != null) it.desc = p.desc;
  if (p.descRaw != null) it.descRaw = p.descRaw;
  if (p.bbKey) {
    const b = buffOf(it, p.bbKey);
    if (!b) throw new Error(id + ' missing buff ' + p.bbKey);
    b.bb = { ...(b.bb || {}), ...p.bbPatch };
    it.params = { ...(it.params || {}), ...p.paramsPatch };
  }
  return it;
}

// 7. 蜂鸣器：阶级 2，售价 1；生命上限 +30% / +50%
patch('chess_item_4_02_e_a', {
  tier: 2, price: 1, desc: '更容易受到攻击，生命上限+30%',
  descRaw: '更容易受到攻击，生命上限<@ba.vup>+30%</>',
  bbKey: 'attr_common_global_buff', bbPatch: { max_hp: 0.3 }, paramsPatch: { max_hp: 0.3 },
});
patch('chess_item_4_02_e_b', {
  tier: 2, desc: '更容易受到攻击，生命上限+50%',
  descRaw: '更容易受到攻击，生命上限<@ba.vup>+50%</>',
  bbKey: 'attr_common_global_buff', bbPatch: { max_hp: 0.5 }, paramsPatch: { max_hp: 0.5 },
});

// 23. 激发针剂：阶级 2，售价 2；狂躁损伤 6% / 10%
const maniaDesc = (p) => `攻击使目标额外受到本次伤害${p}%的狂躁损伤`;
const maniaRaw = (p) => `攻击使目标额外受到本次伤害<@ba.vup>${p}%</>的狂躁损伤`;
patch('chess_item_stardust_maniaamp_a', {
  tier: 2, price: 2, desc: maniaDesc(6), descRaw: maniaRaw(6),
  bbKey: 'stardust_maniaamp', bbPatch: { dmg_scale: 0.06 }, paramsPatch: { dmg_scale: 0.06 },
});
patch('chess_item_stardust_maniaamp_b', {
  tier: 2, price: 2, desc: maniaDesc(10), descRaw: maniaRaw(10),
  bbKey: 'stardust_maniaamp', bbPatch: { dmg_scale: 0.10 }, paramsPatch: { dmg_scale: 0.10 },
});

// 24. 瓶装烈性反应：阶级 6，售价 3；元素爆发增伤 60% / 90%
const bottleDesc = (p) => `携带者对处于元素爆发状态的敌人造成的伤害额外增加${p}%`;
const bottleRaw = (p) => `携带者对处于元素爆发状态的敌人造成的伤害额外增加<@ba.vup>${p}%</>`;
patch('chess_item_5_10_e_a', {
  tier: 6, price: 3, desc: bottleDesc(60), descRaw: bottleRaw(60),
  bbKey: 'act3autochess_equip_acarm158_global_buff', bbPatch: { damage_scale: 1.6 }, paramsPatch: { damage_scale: 1.6 },
});
patch('chess_item_5_10_e_b', {
  tier: 6, desc: bottleDesc(90), descRaw: bottleRaw(90),
  bbKey: 'act3autochess_equip_acarm158_global_buff', bbPatch: { damage_scale: 1.9 }, paramsPatch: { damage_scale: 1.9 },
});

// 25. 护盾无人机：阶级 2，售价 2（数值不变）
patch('chess_item_4_07_e_a', { tier: 2, price: 2 });
patch('chess_item_4_07_e_b', { tier: 2 });

// 26. 双模机械臂：阶级 4，售价 3；攻击力 +25% / +40%
const armDesc = (p) => `攻击力+${p}%，自身造成物理和法术伤害时，伤害类型转化为弱点伤害`;
const armRaw = (p) => `攻击力<@ba.vup>+${p}%</>，自身造成物理和法术伤害时，伤害类型转化为<$ba.weaknessatk>弱点伤害</>`;
patch('chess_item_5_01_e_a', {
  tier: 4, price: 3, desc: armDesc(25), descRaw: armRaw(25),
  bbKey: 'attr_common_global_buff', bbPatch: { atk: 0.25 }, paramsPatch: { atk: 0.25 },
});
patch('chess_item_5_01_e_b', {
  tier: 4, desc: armDesc(40), descRaw: armRaw(40),
  bbKey: 'attr_common_global_buff', bbPatch: { atk: 0.4 }, paramsPatch: { atk: 0.4 },
});

// 同步效果记录（同 effectId 的 a/b 共用时保留基础版）
const targetIds = [
  'chess_item_4_02_e_a', 'chess_item_4_02_e_b',
  'chess_item_stardust_maniaamp_a', 'chess_item_stardust_maniaamp_b',
  'chess_item_5_10_e_a', 'chess_item_5_10_e_b',
  'chess_item_4_07_e_a', 'chess_item_4_07_e_b',
  'chess_item_5_01_e_a', 'chess_item_5_01_e_b',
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
console.log('已更新 蜂鸣器 / 激发针剂 / 瓶装烈性反应 / 护盾无人机 / 双模机械臂');
