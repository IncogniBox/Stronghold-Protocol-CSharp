// tools/stub-turn.mjs
//
// dump-turnprompts.mjs 的替身模块：ui/turnPopup.js 顶层依赖的 useEffect / html / data（仓库里缺 vendor 与 data.js）。
// 组件本身不会在 dump 里渲染，纯逻辑（preloadTurnPopupArt / turnPopupArtReady）仍取自原文件。
export const useEffect = () => {};
export const useRef = (v) => ({ current: v ?? null });
export const useState = (v) => [v, () => {}];
export const html = (strings, ...vals) => ({ strings, vals });
export const tables = {};
export const data = { get: (k) => (k in tables ? tables[k] : null) };
export function setTables(next) {
  for (const k of Object.keys(tables)) delete tables[k];
  Object.assign(tables, next || {});
}
