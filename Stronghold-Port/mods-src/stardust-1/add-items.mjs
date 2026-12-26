// mods-src/stardust-1/add-items.mjs
// 新增装备：绿叶菜罐头 / 同行者 / 崩解源石。
// 数据负责可购买、合成与描述；战斗行为在 C# StardustItems.cs（按 item id 安装）。
// 图标暂复用同类装备的官方图标（图标 id 正确、图案为占位）。
// 用法：node mods-src/stardust-1/add-items.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const ITEMS = join(VDIR, 'items.json');
const EFFECTS = join(VDIR, 'effects.json');

const items = JSON.parse(readFileSync(ITEMS, 'utf8'));
const effects = JSON.parse(readFileSync(EFFECTS, 'utf8'));

const HARMLESS = (key) => [{ key: 'env_gbuff_new_with_verify', countType: 'NONE', bb: {}, bbStr: { key } }];

const SPECS = [
  {
    key: 'greencan', name: '雷姆必拓罐头', tier: 2, icon: 'trap_1044_acarm044', give: 'rimbillitonShip',
    desc: '受到的伤害降低5%',
    descRaw: '受到的伤害<@ba.vup>-5%</>',
    goldenDesc: '受到的伤害降低10%', goldenDescRaw: '受到的伤害<@ba.vup>-10%</>',
    effectKey: 'attr_common_global_buff', buffs: HARMLESS('attr_common_global_buff'),
    flavor: '很多卡特斯相信吃下这盒罐头，他们就会变得力大无穷。',
  },
  {
    key: 'companion', name: '哥伦比亚木雕', tier: 4, icon: 'trap_1041_acarm041', give: 'columbiaShip',
    desc: '造成的伤害无视敌人10%的防御力与10%法术抗性',
    descRaw: '造成的伤害无视敌人<@ba.vup>10%</>的防御力与<@ba.vup>10%</>法术抗性',
    goldenDesc: '造成的伤害无视敌人20%的防御力与20%法术抗性',
    goldenDescRaw: '造成的伤害无视敌人<@ba.vup>20%</>的防御力与<@ba.vup>20%</>法术抗性',
    effectKey: 'act3autochess_equip_acarm140_global_buff',
    buffs: (gold) => [{
      key: 'env_gbuff_new_with_verify', countType: 'NONE',
      bb: { def_penetrate: gold ? 0.2 : 0.1, magic_resist_penetrate: gold ? 0.2 : 0.1 },
      bbStr: { key: 'act3autochess_equip_acarm140_global_buff', big_hammer: 'none' },
    }],
    flavor: '一段同行的路，比终点更值得记住。',
  },
  {
    key: 'quassusore', name: '崩解源石', tier: 3, icon: 'trap_1049_acarm049', give: null,
    desc: '对敌人造成伤害时使其防御力下降40点，至多5层',
    descRaw: '对敌人造成伤害时使其防御力<@ba.vup>-40</>点，至多<@autochess.dgreen>5</>层',
    goldenDesc: '对敌人造成伤害时使其防御力下降60点，至多5层',
    goldenDescRaw: '对敌人造成伤害时使其防御力<@ba.vup>-60</>点，至多<@autochess.dgreen>5</>层',
    effectKey: 'attr_common_global_buff', buffs: HARMLESS('attr_common_global_buff'),
    flavor: '崩解的预兆，从一道裂缝开始。',
  },
];

let maxIdent = 0, maxSort = 0;
for (const v of Object.values(items)) {
  maxIdent = Math.max(maxIdent, Number(v.identifier) || 0);
  maxSort = Math.max(maxSort, Number(v.shopSortId) || 0);
}

const added = [];
for (const s of SPECS) {
  const baseId = `chess_item_stardust_${s.key}_a`;
  const goldId = `chess_item_stardust_${s.key}_b`;
  if (items[baseId]) { console.log('skip', s.name); continue; }
  const effectId = `eff_stardust_${s.key}`;
  const eff = (gold) => ({
    effectId, effectType: 'EQUIP', name: s.name,
    desc: gold ? s.goldenDesc : s.desc, descRaw: gold ? s.goldenDescRaw : s.descRaw,
    counterType: 'NONE', continuedRound: -1, decoIconId: null, enemyPrice: 0,
    buffs: typeof s.buffs === 'function' ? s.buffs(gold) : s.buffs,
    params: {},
  });
  effects[effectId] = eff(false);
  const mk = (gold) => ({
    id: gold ? goldId : baseId, baseId, goldenId: goldId, isGolden: gold,
    trapId: s.icon, iconId: s.icon, identifier: ++maxIdent, name: s.name,
    itemType: 'EQUIP', tier: s.tier, shopSortId: ++maxSort, price: s.tier,
    hideInShop: false, shopExcluded: false, shopExcludedBy: null,
    mergeable: true, upgradeNum: 2, upgradeChessId: gold ? null : goldId,
    duration: -1, giveBondId: s.give, givePowerId: null, canGiveBond: false,
    requiresBondId: null, effectId, effectName: s.name,
    desc: gold ? s.goldenDesc : s.desc, descRaw: gold ? s.goldenDescRaw : s.descRaw,
    buffs: typeof s.buffs === 'function' ? s.buffs(gold) : s.buffs,
    params: {}, category: 'STAT', kind: 'passive', family: null,
    implFormula: null, note: null, rangeGrid: [[0, 0]], flavor: s.flavor,
  });
  items[baseId] = mk(false);
  items[goldId] = mk(true);
  added.push(`${baseId} ${s.name} tier=${s.tier}`);
}

writeFileSync(ITEMS, JSON.stringify(items));
writeFileSync(EFFECTS, JSON.stringify(effects));
console.log(added.join('\n'));
console.log(`added ${added.length} items`);
