// mods-src/stardust-1/adjust-items-batch3.mjs
// 装备调整（第 3 批）：
//   叙拉古正装：阶级 2→3，售价 2/5
//   精准狙击镜：阶级 3→2，售价 2/5，伤害 30%/50% → 25%/40%，触发条件改为「超过 3 格」
//   奥术法阵：阶级 3→2，售价 1/5，法抗 20/30 → 15/25
//   崩解源石：阶级 2，售价 2/2 → 1/1，减防 30/50 → 20/30（战斗数值在 StardustItems.cs）
//   雷姆必拓罐头：阶级 2→3，售价 2，改为「每 5 秒获得 1 层护盾；持有护盾时攻击额外造成自身生命上限 10%/15% 物理伤害」
//   萨尔贡浓茶：阶级 2→3，售价 2/5
// 用法：node mods-src/stardust-1/adjust-items-batch3.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const VDIR = 'D:/Stronghold-Protocol/上游/v0.4.2/data/versions/stardust-1';
const ITEMS = join(VDIR, 'items.json');
const EFFECTS = join(VDIR, 'effects.json');

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const items = read(ITEMS);
const effects = read(EFFECTS);

const patchBuff = (list, key, bb) => {
  for (const b of list || []) {
    if (b.key !== 'env_gbuff_new_with_verify') continue;
    if (b.bbStr && b.bbStr.key === key) b.bb = { ...(b.bb || {}), ...bb };
  }
};

const PLAN = [
  // 1. 叙拉古正装：只改阶级/售价
  { ids: ['chess_item_3_01_e_a', 'chess_item_3_01_e_b'], tier: 3, prices: [2, 5] },

  // 2. 精准狙击镜
  {
    ids: ['chess_item_3_02_e_a', 'chess_item_3_02_e_b'], tier: 2, prices: [2, 5],
    descs: ['对距离自身超过3格的目标造成伤害时，伤害提高25%', '对距离自身超过3格的目标造成伤害时，伤害提高40%'],
    raws: ['对距离自身超过3格的目标造成伤害时，伤害提高<@ba.vup>25%</>', '对距离自身超过3格的目标造成伤害时，伤害提高<@ba.vup>40%</>'],
    buffs: [{ key: 'act1autochess_equip_acarm063_global_buff', bb: { radius: 3, damage_scale: 1.25 } },
            { key: 'act1autochess_equip_acarm063_global_buff', bb: { radius: 3, damage_scale: 1.40 } }],
    effs: [
      { effectId: 'eff_acarm063', key: 'act1autochess_equip_acarm063_global_buff', desc: '对距离自身超过3格的目标造成伤害时，伤害提高25%', descRaw: '对距离自身超过3格的目标造成伤害时，伤害提高<@ba.vup>25%</>', bb: { radius: 3, damage_scale: 1.25 } },
      { effectId: 'eff_acgarm063', key: 'act1autochess_equip_acarm063_global_buff', desc: '对距离自身超过3格的目标造成伤害时，伤害提高40%', descRaw: '对距离自身超过3格的目标造成伤害时，伤害提高<@ba.vup>40%</>', bb: { radius: 3, damage_scale: 1.40 } },
    ],
  },

  // 3. 奥术法阵
  {
    ids: ['chess_item_3_07_e_a', 'chess_item_3_07_e_b'], tier: 2, prices: [1, 5],
    descs: ['法术抗性+15，攻击使目标失去特殊能力5秒', '法术抗性+25，攻击使目标失去特殊能力5秒'],
    raws: ['法术抗性<@ba.vup>+15</>，攻击使目标失去特殊能力<@ba.vup>5</>秒', '法术抗性<@ba.vup>+25</>，攻击使目标失去特殊能力<@ba.vup>5</>秒'],
    buffs: [{ key: 'attr_common_global_buff', bb: { magic_resistance: 15 } },
            { key: 'attr_common_global_buff', bb: { magic_resistance: 25 } }],
    effs: [
      { effectId: 'eff_acarm048', key: 'attr_common_global_buff', desc: '法术抗性+15，攻击使目标失去特殊能力5秒', descRaw: '法术抗性<@ba.vup>+15</>，攻击使目标失去特殊能力<@ba.vup>5</>秒', bb: { magic_resistance: 15 } },
      { effectId: 'eff_acgarm048', key: 'attr_common_global_buff', desc: '法术抗性+25，攻击使目标失去特殊能力5秒', descRaw: '法术抗性<@ba.vup>+25</>，攻击使目标失去特殊能力<@ba.vup>5</>秒', bb: { magic_resistance: 25 } },
    ],
  },

  // 4. 崩解源石（战斗数值在 StardustItems.cs）
  {
    ids: ['chess_item_stardust_quassusore_a', 'chess_item_stardust_quassusore_b'], tier: 2, prices: [1, 1],
    descs: ['造成伤害时使目标防御力-20，至多5层', '造成伤害时使目标防御力-30，至多5层'],
    raws: ['造成伤害时使目标防御力<@ba.vup>-20</>，至多<@autochess.dgreen>5</>层', '造成伤害时使目标防御力<@ba.vup>-30</>，至多<@autochess.dgreen>5</>层'],
  },

  // 5. 雷姆必拓罐头
  {
    ids: ['chess_item_stardust_greencan_a', 'chess_item_stardust_greencan_b'], tier: 3, prices: [2, 2],
    descs: ['每5秒获得1层护盾，携带者持有护盾时每次攻击额外造成1次相当于自身生命上限10%的物理伤害',
            '每5秒获得1层护盾，携带者持有护盾时每次攻击额外造成1次相当于自身生命上限15%的物理伤害'],
    raws: ['每<@ba.vup>5</>秒获得<@ba.vup>1</>层护盾，携带者持有护盾时每次攻击额外造成<@ba.vup>1</>次相当于自身生命上限<@ba.vup>10%</>的物理伤害',
           '每<@ba.vup>5</>秒获得<@ba.vup>1</>层护盾，携带者持有护盾时每次攻击额外造成<@ba.vup>1</>次相当于自身生命上限<@ba.vup>15%</>的物理伤害'],
    buffs: [{ key: 'stardust_greencan', bb: { hp_scale: 0.10 } },
            { key: 'stardust_greencan', bb: { hp_scale: 0.15 } }],
    effs: [
      { effectId: 'eff_stardust_greencan', key: 'stardust_greencan',
        desc: '每5秒获得1层护盾，携带者持有护盾时每次攻击额外造成1次相当于自身生命上限10%的物理伤害',
        descRaw: '每<@ba.vup>5</>秒获得<@ba.vup>1</>层护盾，携带者持有护盾时每次攻击额外造成<@ba.vup>1</>次相当于自身生命上限<@ba.vup>10%</>的物理伤害',
        bb: { hp_scale: 0.10 } },
    ],
  },

  // 6. 萨尔贡浓茶：只改阶级/售价
  { ids: ['chess_item_2_04_e_a', 'chess_item_2_04_e_b'], tier: 3, prices: [2, 5] },
];

for (const s of PLAN) {
  s.ids.forEach((id, i) => {
    const it = items[id];
    if (!it) { console.log('! missing', id); return; }
    it.tier = s.tier;
    if (s.prices) it.price = s.prices[i];
    if (s.descs) it.desc = s.descs[i];
    if (s.raws) it.descRaw = s.raws[i];
    if (s.buffs && s.buffs[i]) patchBuff(it.buffs, s.buffs[i].key, s.buffs[i].bb);
    console.log(`~ ${id} ${it.name}: tier=${it.tier} price=${it.price}${s.descs ? ' | ' + it.desc : ''}`);
  });
  for (const e of s.effs || []) {
    const eff = effects[e.effectId];
    if (!eff) { console.log('! missing effect', e.effectId); continue; }
    if (e.desc) eff.desc = e.desc;
    if (e.descRaw) eff.descRaw = e.descRaw;
    if (e.bb) patchBuff(eff.buffs, e.key || (e.buffs && e.buffs[0] && e.buffs[0].key) || null, e.bb);
    console.log(`~ ${e.effectId} effect updated`);
  }
}

writeFileSync(ITEMS, JSON.stringify(items));
writeFileSync(EFFECTS, JSON.stringify(effects));
console.log('done');
