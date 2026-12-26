// mods-src/stardust-1/higashi-blade-item.mjs
// 新增装备「东国断打刀」（4 阶，普通/进阶）：
//   基础：生命上限+30%，部署后25秒内使生命值-1%/秒
//   进阶：生命上限+50%，部署后25秒内使生命值-1%/秒
// 与变形同构体同时装备时使携带者获得【东】盟约（giveBondId=higashiShip，canGiveBond=false）。
// 生命上限走数据 buff attr_common_global_buff；部署后 25 秒生命流失走 C# StardustItems.InstallHigashiBlade。
// 用法：node mods-src/stardust-1/higashi-blade-item.mjs
import { readFileSync, writeFileSync, copyFileSync, mkdirSync } from 'node:fs';
import { join, dirname } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const ITEMS = join(VDIR, 'items.json');
const EFFECTS = join(VDIR, 'effects.json');
const ASSETS = join(APP, 'data', 'assets.json');
const ICON_SRC = 'c:/Users/7pro/.trae-cn/attachments/2d1d236f-4da1-4d8e-9977-9c80be20347f_ee2e8b6e-48e7-4a45-9a3e-75d3aca2cc1f_东国断打刀_2.png';
const ICON_ID = 'stardust_higashiblade';
const ICON_DST = join(APP, 'public', 'assets', 'item', ICON_ID + '.png');

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const write = (p, v) => writeFileSync(p, JSON.stringify(v));
const clone = (v) => JSON.parse(JSON.stringify(v));

const items = read(ITEMS);
const effects = read(EFFECTS);
const assets = read(ASSETS);

let maxIdent = 0, maxSort = 0;
for (const v of Object.values(items)) {
  maxIdent = Math.max(maxIdent, Number(v.identifier) || 0);
  maxSort = Math.max(maxSort, Number(v.shopSortId) || 0);
}

const TIER = 4;
const effectId = 'eff_stardust_higashiblade';
const desc = (pct) => `生命上限+${pct}%，部署后25秒内使生命值-1%/秒`;
const descRaw = (pct) => `生命上限<@ba.vup>+${pct}%</>，部署后<@ba.vup>25</>秒内使生命值<@ba.vdown>-1%</>/秒`;

const mk = (golden) => {
  const id = `chess_item_stardust_higashiblade_${golden ? 'b' : 'a'}`;
  const pct = golden ? 50 : 30;
  const bb = { max_hp: pct / 100 };
  const buff = { key: 'env_gbuff_new_with_verify', countType: 'NONE', bb, bbStr: { key: 'attr_common_global_buff' } };
  items[id] = {
    id, baseId: 'chess_item_stardust_higashiblade_a', goldenId: 'chess_item_stardust_higashiblade_b', isGolden: golden,
    trapId: ICON_ID, iconId: ICON_ID, identifier: ++maxIdent, name: '东国断打刀',
    itemType: 'EQUIP', tier: TIER, shopSortId: ++maxSort, price: TIER,
    hideInShop: false, shopExcluded: false, shopExcludedBy: null,
    mergeable: !golden, upgradeNum: golden ? 0 : 2,
    upgradeChessId: golden ? null : 'chess_item_stardust_higashiblade_b',
    duration: -1, giveBondId: 'higashiShip', givePowerId: null, canGiveBond: false, requiresBondId: null,
    effectId, effectName: '东国断打刀',
    desc: desc(pct), descRaw: descRaw(pct),
    buffs: [buff], params: { ...bb },
    category: 'STAT', kind: 'passive', family: null,
    implFormula: null, note: null, rangeGrid: [[0, 0]],
    flavor: '刀身布满缺口，却比任何新刃都更懂如何让人流血。',
  };
};

mk(false);
mk(true);

effects[effectId] = {
  effectId, effectType: 'EQUIP', name: '东国断打刀',
  desc: desc(30), descRaw: descRaw(30),
  counterType: 'NONE', continuedRound: -1, decoIconId: null, enemyPrice: 0,
  buffs: [{ key: 'env_gbuff_new_with_verify', countType: 'NONE', bb: { max_hp: 0.3 }, bbStr: { key: 'attr_common_global_buff' } }],
  params: { max_hp: 0.3 },
};

mkdirSync(dirname(ICON_DST), { recursive: true });
copyFileSync(ICON_SRC, ICON_DST);
assets.items = assets.items || {};
assets.items[ICON_ID] = `/assets/item/${ICON_ID}.png`;

write(ITEMS, items);
write(EFFECTS, effects);
write(ASSETS, assets);
console.log('+ 东国断打刀 a/b（4 阶，giveBondId=higashiShip）；图标 →', ICON_DST);
