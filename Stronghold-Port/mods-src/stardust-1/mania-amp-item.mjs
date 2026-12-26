// mods-src/stardust-1/mania-amp-item.mjs
// 新增装备「激发针剂」（4 阶，普通/精锐）：
//   携带者攻击时，使目标额外受到本次伤害 12%（精锐 20%）的狂躁损伤。
// 行为：StardustItems.InstallManiaAmp —— 命中时追加 element/burn 伤害（本作的「狂躁」通道）。
// 用法：node mods-src/stardust-1/mania-amp-item.mjs
import { readFileSync, writeFileSync, copyFileSync, mkdirSync } from 'node:fs';
import { join, dirname } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const ITEMS = join(VDIR, 'items.json');
const EFFECTS = join(VDIR, 'effects.json');
const ASSETS = join(APP, 'data', 'assets.json');
const ICON_SRC = 'c:/Users/7pro/.trae-cn/attachments/6ed6cec4-3c19-4581-a6d9-b1f779b91077_3a96e592-1b0f-4b98-8160-36304b192be9_激发针剂.png';
const ICON_ID = 'stardust_maniaamp';
const ICON_DST = join(APP, 'public', 'assets', 'item', ICON_ID + '.png');

const read = (p) => JSON.parse(readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));
const items = read(ITEMS);
const effects = read(EFFECTS);
const assets = read(ASSETS);

let maxIdent = 0, maxSort = 0;
for (const v of Object.values(items)) {
  maxIdent = Math.max(maxIdent, Number(v.identifier) || 0);
  maxSort = Math.max(maxSort, Number(v.shopSortId) || 0);
}

const TIER = 4;
const effectId = 'eff_stardust_maniaamp';
const desc = (pct) => `携带者攻击时使目标额外受到本次伤害${pct}%的狂躁损伤`;
const descRaw = (pct) => `携带者攻击时使目标额外受到本次伤害<@ba.vup>${pct}%</>的狂躁损伤`;

const mk = (golden) => {
  const id = `chess_item_stardust_maniaamp_${golden ? 'b' : 'a'}`;
  const pct = golden ? 20 : 12;
  const bb = { dmg_scale: pct / 100 };
  const buff = { key: 'env_gbuff_new_with_verify', countType: 'NONE', bb, bbStr: { key: 'stardust_maniaamp' } };
  items[id] = {
    id, baseId: 'chess_item_stardust_maniaamp_a', goldenId: 'chess_item_stardust_maniaamp_b', isGolden: golden,
    trapId: ICON_ID, iconId: ICON_ID, identifier: ++maxIdent, name: '激发针剂',
    itemType: 'EQUIP', tier: TIER, shopSortId: ++maxSort, price: TIER,
    hideInShop: false, shopExcluded: false, shopExcludedBy: null,
    mergeable: !golden, upgradeNum: golden ? 0 : 2,
    upgradeChessId: golden ? null : 'chess_item_stardust_maniaamp_b',
    duration: -1, giveBondId: null, givePowerId: null, canGiveBond: false, requiresBondId: null,
    effectId, effectName: '激发针剂',
    desc: desc(pct), descRaw: descRaw(pct),
    buffs: [buff], params: bb, category: 'ON_HIT', kind: 'passive', family: null,
    implFormula: null, note: null, rangeGrid: [[0, 0]],
    flavor: '注入后心跳会先替你思考三秒。',
  };
};

mk(false);
mk(true);

effects[effectId] = {
  effectId, effectType: 'EQUIP', name: '激发针剂',
  desc: desc(12), descRaw: descRaw(12),
  counterType: 'NONE', continuedRound: -1, decoIconId: null, enemyPrice: 0,
  buffs: [{ key: 'env_gbuff_new_with_verify', countType: 'NONE', bb: { dmg_scale: 0.12 }, bbStr: { key: 'stardust_maniaamp' } }],
  params: { dmg_scale: 0.12 },
};

mkdirSync(dirname(ICON_DST), { recursive: true });
copyFileSync(ICON_SRC, ICON_DST);
assets.items = assets.items || {};
assets.items[ICON_ID] = `/assets/item/${ICON_ID}.png`;

writeFileSync(ITEMS, JSON.stringify(items));
writeFileSync(EFFECTS, JSON.stringify(effects));
writeFileSync(ASSETS, JSON.stringify(assets));
console.log('+ 激发针剂 a/b（4 阶）；图标 →', ICON_DST);
