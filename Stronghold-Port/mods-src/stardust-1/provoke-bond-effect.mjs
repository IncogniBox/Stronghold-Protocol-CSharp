// mods-src/stardust-1/provoke-bond-effect.mjs
// 重返星尘：激发（provokeShip）盟约效果更改（2026-12-24）
//   2 人：技能开启时，攻击造成元素损伤时额外造成(50+层数)的对应元素损伤；
//         若攻击没有造成元素损伤则使下次攻击额外造成(50+层数)的狂躁损伤；
//         对处于元素损伤爆发期间的目标造成伤害时，伤害类型变更为元素伤害；
//         <达到40层>每次攻击处于元素损伤爆发期间的目标使自身本场造成的伤害提高(2+0.01×层数)%（至多 20 层）。
// 用法：node mods-src/stardust-1/provoke-bond-effect.mjs
import { readFileSync, writeFileSync, copyFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const BONDS = join(VDIR, 'bonds.json');
const EFFECTS = join(VDIR, 'effects.json');

for (const [src, name] of [[BONDS, 'bonds'], [EFFECTS, 'effects']]) {
  copyFileSync(src, join(process.env.TEMP, `before-provoke-effect-${name}.json`));
}

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const write = (p, v) => writeFileSync(p, JSON.stringify(v));
const bonds = read(BONDS);
const effects = read(EFFECTS);

const DESC = '【激发】干员技能开启时，攻击造成元素损伤时额外造成(50+层数)的对应元素损伤，若攻击没有造成元素损伤则使下次攻击额外造成(50+层数)的狂躁损伤；【激发】干员对处于元素损伤爆发期间的目标造成的伤害时使伤害类型变更为元素伤害\n\n<达到40层>【激发】干员每次攻击处于元素损伤爆发期间的目标都会使自身在本场战斗中造成的伤害提高(2+0.01×层数)%（至多可叠加20层）';
const DESC_RAW = '【激发】干员技能开启时，攻击造成元素损伤时额外造成<@ba.vup>(50+层数)</>的对应元素损伤，若攻击没有造成元素损伤则使下次攻击额外造成<@ba.vup>(50+层数)</>的狂躁损伤；【激发】干员对处于元素损伤爆发期间的目标造成的伤害时使伤害类型变更为<@ba.vup>元素伤害</>\n\n<达到<@autochess.dgreen>40</>层>【激发】干员每次攻击处于元素损伤爆发期间的目标都会使自身在本场战斗中造成的伤害提高<@ba.vup>(2+0.01×层数)%</>（至多可叠加<@autochess.dgreen>20</>层）';

const BB = {
  mania_base: 50,
  mania_per_stack: 1,
  ally_dmg_up_base: 0.02,
  ally_dmg_up_per_stack: 0.0001,
  dmg_stack_max: 20,
  extend_layer: 40,
};

const bond = bonds.provokeShip;
if (!bond) throw new Error('bonds.provokeShip 缺失');
bond.desc = DESC;
bond.descRaw = DESC_RAW;
bond.effectDesc = DESC;
bond.effectDescRaw = DESC_RAW;
bond.effectDescParams = [];
bond.bb = { ...BB };
if (Array.isArray(bond.buffs)) for (const b of bond.buffs) b.bb = { ...BB };
if (bond.spec) {
  bond.spec = {
    ...bond.spec,
    tiers: [
      { need: '2 distinct', effect: 'Skill active: attack elemental damage -> extra same-element (50+layers); non-elemental attack -> next attack extra mania (50+layers); damage to bursting targets becomes elemental' },
      { need: 'L >= 40', effect: 'Each attack on a bursting target: self damage + (2+0.01*layers)%, up to 20 stacks' },
    ],
  };
}

const effect = effects.bondeffect_provoke;
if (!effect) throw new Error('effects.bondeffect_provoke 缺失');
effect.desc = DESC;
effect.descRaw = DESC_RAW;
effect.params = { ...BB };
if (Array.isArray(effect.buffs)) for (const b of effect.buffs) b.bb = { ...BB };

write(BONDS, bonds);
write(EFFECTS, effects);
console.log('provokeShip desc/bb updated');
