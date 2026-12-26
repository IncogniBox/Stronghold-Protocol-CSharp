// shared/itemRules.js — item restrictions the official text states and the match enforces.
// Pure ESM: the data build, the server and the browser share one predicate.

/** Official sentences 「无法装备给自编干员」 (later seasons) and 「无法装备给自选干员」 (act1). */
export const NO_DIY_RE = /无法装备给自[编选]干员/;

/**
 * Whether an item's Chinese effect text forbids a 自选 / 自编 carrier.
 * @param {unknown} desc
 * @param {unknown} descRaw
 * @returns {boolean}
 */
export function itemTextForbidsDiy(desc, descRaw) {
  return NO_DIY_RE.test(typeof desc === 'string' ? desc : '') || NO_DIY_RE.test(typeof descRaw === 'string' ? descRaw : '');
}

/**
 * Whether this item must not be equipped on a 自选 operator.
 * `noDiy` is the build-time flag (it survives a locale overlay). The text check covers data built before the flag
 * and a plugin item that copies the official sentence into its Chinese description.
 * @param {any} item
 * @returns {boolean}
 */
export function itemForbidsDiy(item) {
  if (!item || typeof item !== 'object') return false;
  if (item.noDiy === true) return true;
  return itemTextForbidsDiy(item.desc, item.descRaw);
}

/**
 * A chess record that is a 自选 slot or a composed 自选 piece (`diyFor` is the slot).
 * @param {any} rec
 * @returns {boolean}
 */
export function chessIsDiy(rec) {
  return !!(rec && (rec.isDiy === true || typeof rec.diyFor === 'string'));
}

/** Official per-form equipment capacity; ordinary records inherit the mode's default (normally 2). */
export function equipmentCapacity(rec, fallback = 2) {
  const slots = rec?.equipSlotNum;
  if (Number.isInteger(slots) && slots > 0) return slots;
  return Number.isInteger(fallback) && fallback > 0 ? fallback : 2;
}

/**
 * 装备自带的额外装备格（数据 `params.slot_cap`：源石辅助仪「干员可携带的装备 +1 / +2」）。
 * @param {any} rec 装备记录
 */
export function slotCapBonus(rec) {
  const n = rec?.params?.slot_cap;
  return Number.isFinite(n) && n > 0 ? n : 0;
}

/**
 * 携带者的装备格上限：形态自己的格数 + 已装备物品自带的 slot_cap 之和。
 * （服务端 MatchPlayerItems.SlotCapWith 用同一口径，客户端不跟着加就会误弹「替换装备」对话框。）
 * @param {any} rec 干员记录
 * @param {Array<string|{id:string}>} items 已装备的物品
 * @param {(id: string) => any} getItem
 * @param {number} [fallback] 模式默认格数
 */
export function equipmentCapacityWith(rec, items, getItem, fallback = 2) {
  let cap = equipmentCapacity(rec, fallback);
  for (const it of Array.isArray(items) ? items : []) {
    cap += slotCapBonus(getItem?.(typeof it === 'string' ? it : it?.id));
  }
  return cap;
}
