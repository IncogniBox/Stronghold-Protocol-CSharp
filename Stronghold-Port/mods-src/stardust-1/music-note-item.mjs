// mods-src/stardust-1/music-note-item.mjs
// 新增装备「颂乐音符」（6 阶，消耗型）：
//   装备时销毁，装备干员获得特质「只需两名本干员即可合成精锐」。
//   行为：MatchPlayerItems 装配时在棋子记录上写 mergeNum = 2，合成判定按 2 份算。
// 用法：node mods-src/stardust-1/music-note-item.mjs
import { readFileSync, writeFileSync, copyFileSync, mkdirSync } from 'node:fs';
import { join, dirname } from 'node:path';

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const VDIR = join(APP, 'data', 'versions', 'stardust-1');
const ITEMS = join(VDIR, 'items.json');
const EFFECTS = join(VDIR, 'effects.json');
const ASSETS = join(APP, 'data', 'assets.json');
const ICON_SRC = 'c:/Users/7pro/.trae-cn/attachments/4151b150-f2ff-4faa-8952-7587e778a208_19446e8d-48bd-4955-93c5-e100594d3c22_颂乐音符.png';
const ICON_ID = 'stardust_musicnote';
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

const DESC = '装备时销毁，装备干员获得特质「只需两名本干员即可合成精锐」';
const DESC_RAW = '装备时<@ba.vup>销毁</>，装备干员获得特质「只需<@ba.vup>两名</>本干员即可合成精锐」';
const BB = { merge_num: 2 };

const idA = 'chess_item_stardust_musicnote_a';
const effectId = 'eff_stardust_musicnote';
const buff = { key: 'env_gbuff_new_with_verify', countType: 'NONE', bb: { ...BB }, bbStr: { key: 'stardust_musicnote' } };

items[idA] = {
  id: idA, baseId: idA, goldenId: null, isGolden: false,
  trapId: ICON_ID, iconId: ICON_ID, identifier: ++maxIdent, name: '颂乐音符',
  itemType: 'EQUIP', tier: 6, shopSortId: ++maxSort, price: 6,
  hideInShop: false, shopExcluded: false, shopExcludedBy: null,
  mergeable: false, upgradeNum: 0, upgradeChessId: null,
  duration: -1, giveBondId: null, givePowerId: null, canGiveBond: false, requiresBondId: null,
  effectId, effectName: '颂乐音符',
  desc: DESC, descRaw: DESC_RAW,
  buffs: [buff], params: { ...BB }, category: null, kind: 'consume_on_equip', family: null,
  implFormula: null, note: null, rangeGrid: [[0, 0]],
  flavor: '一段被折进音符里的颂歌：两个人，也足够奏出合鸣。',
};

effects[effectId] = {
  effectId, effectType: 'EQUIP', name: '颂乐音符',
  desc: DESC, descRaw: DESC_RAW,
  counterType: 'NONE', continuedRound: -1, decoIconId: null, enemyPrice: 0,
  buffs: [clone(buff)], params: { ...BB },
};

function clone(v) { return JSON.parse(JSON.stringify(v)); }

mkdirSync(dirname(ICON_DST), { recursive: true });
copyFileSync(ICON_SRC, ICON_DST);
assets.items = assets.items || {};
assets.items[ICON_ID] = `/assets/item/${ICON_ID}.png`;

writeFileSync(ITEMS, JSON.stringify(items));
writeFileSync(EFFECTS, JSON.stringify(effects));
writeFileSync(ASSETS, JSON.stringify(assets));
console.log(`+ ${idA} 颂乐音符 tier 6；图标 → ${ICON_DST}`);
