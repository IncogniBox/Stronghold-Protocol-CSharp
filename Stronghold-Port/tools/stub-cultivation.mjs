// tools/stub-cultivation.mjs
//
// dump-cultivation.mjs 的替身模块：ui/components.js 的 html / MicroLabel 与缺失的 data.js。
// 纯逻辑（cultivateName / cultivateDesc / potentialEditable / cultivationView）仍取自原文件。
export const html = (strings, ...vals) => ({ strings, vals });
export const MicroLabel = () => null;
export const tables = {};
export const data = {
  get: (k) => (k in tables ? tables[k] : null),
  lookup: (t, id) => {
    const tab = tables[t];
    return tab && typeof tab === 'object' && id in tab ? tab[id] : null;
  },
};
export function setTables(next) {
  for (const k of Object.keys(tables)) delete tables[k];
  Object.assign(tables, next || {});
}
