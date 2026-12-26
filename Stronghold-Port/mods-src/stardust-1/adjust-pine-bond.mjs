// mods-src/stardust-1/adjust-pine-bond.mjs
// 红松林 → 改名「红松骑士团」，并写入正式效果：
//   2 人：【红松骑士团】干员获得 10% 物理与法术闪避；触发闪避后的下次攻击额外附带自身
//        (20 + 0.15×层数)% 攻击力的真实伤害并造成 0.6 秒晕眩。
//   3 人：在场 3 名不同【红松骑士团】干员时，成员技能开启期间额外获得 (10 + 0.1×层数)% 物理与法术闪避。
// 同步更新红松林竞技票券描述里的【红松林】→【红松骑士团】。
// 用法：node mods-src/stardust-1/adjust-pine-bond.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const BONDS = join(VDIR, 'bonds.json');
const EFFECTS = join(VDIR, 'effects.json');
const ITEMS = join(VDIR, 'items.json');
const MOD_BOND = join('D:/Stronghold-Protocol/工作区/Stronghold-Port', 'mods-src', 'stardust-1', 'bonds', 'pine.json');

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const write = (p, v) => writeFileSync(p, JSON.stringify(v));
const clone = (v) => JSON.parse(JSON.stringify(v));

const ID = 'pineShip';
const NAME = '红松骑士团';
const BB = {
  dodge_base: 0.1,
  true_atk_base: 0.2,
  true_atk_per_stack: 0.0015,
  stun_duration: 0.6,
  dodge3_base: 0.1,
  dodge3_per_stack: 0.001,
  range_min_cnt: 3,
};
const DESC = '【红松骑士团】干员获得10%的物理与法术闪避，触发闪避后的下次攻击会额外附带自身(20+0.15×层数)%攻击力的真实伤害并造成0.6秒晕眩\n<在场3名不同的【红松骑士团】干员>【红松骑士团】技能开启期间额外获得(10+0.1×层数)的物理与法术闪避';
const DESC_RAW = '【红松骑士团】干员获得<@ba.vup>10%</>的物理与法术闪避，触发闪避后的下次攻击会额外附带自身<@ba.vup>{0:0.#%}</>攻击力的<@ba.kw>真实伤害</>并造成<@ba.vup>0.6</>秒<$ba.stun>晕眩</>\n<在场<@ba.vup>3</>名不同的【红松骑士团】干员>【红松骑士团】技能开启期间额外获得<@ba.vup>{1:0.#%}</>的物理与法术闪避';
const PARAMS = [
  { index: 0, format: '0.#%', base: 'true_atk_base', perStack: 'true_atk_per_stack' },
  { index: 1, format: '0.#%', base: 'dodge3_base', perStack: 'dodge3_per_stack' },
];

const bonds = read(BONDS);
const bond = bonds[ID];
if (!bond) throw new Error('missing bond ' + ID);
Object.assign(bond, {
  name: NAME,
  desc: DESC, descRaw: DESC_RAW,
  effectName: NAME,
  effectDesc: DESC, effectDescRaw: DESC_RAW,
  effectDescParams: clone(PARAMS),
  bb: { ...BB },
  bbStr: { key: 'stardust_bond_eff_pineship' },
  buffs: [{ key: 'env_gbuff_new', bb: { ...BB }, bbStr: { key: 'stardust_bond_eff_pineship' } }],
});
bonds[ID] = bond;

const effects = read(EFFECTS);
effects.bondeffect_pineship = {
  effectId: 'bondeffect_pineship',
  effectType: 'BOND',
  name: NAME,
  desc: DESC, descRaw: DESC_RAW,
  phaseType: 'PEOPLE_COUNT',
  phaseCounts: [2, 3],
  counterType: 'NONE',
  continuedRound: -1,
  decoIconId: null,
  enemyPrice: 0,
  buffs: [{ key: 'env_gbuff_new', countType: 'NONE', bb: { ...BB }, bbStr: { key: 'stardust_bond_eff_pineship' } }],
  params: { ...BB },
};

write(BONDS, bonds);
write(EFFECTS, effects);
write(MOD_BOND, {
  id: ID, iconFile: 'pine.png',
  members: { mode: 'explicit', ids: bond.members || [] },
  bond, effect: effects.bondeffect_pineship,
});

// 红松林竞技票券描述里的盟约名同步
const items = read(ITEMS);
for (const [id, it] of Object.entries(items)) {
  if (!it) continue;
  if (typeof it.desc === 'string' && it.desc.includes('【红松林】')) {
    it.desc = it.desc.split('【红松林】').join('【红松骑士团】');
    it.descRaw = it.descRaw.split('【红松林】').join('【红松骑士团】');
    const ef = effects[it.effectId];
    if (ef) { ef.desc = it.desc; ef.descRaw = it.descRaw; }
  }
}
write(ITEMS, items);
console.log('红松林 → 红松骑士团（pineShip）效果已更新');
