// tools/stub-uinames.mjs
//
// dump-uinames.mjs 的替身模块：ui/namecards.js 与 ui/matchmaking.js 顶层依赖的 Preact 组件、账号面与 store。
// 纯逻辑（namecardUrl / namecardOf / MatchmakingCount 的判据）仍取自原文件。
export const useEffect = () => {};
export const useState = (v) => [v, () => {}];
export const useStore = (sel) => (typeof sel === 'function' ? sel({}) : {});
export const html = (strings, ...vals) => ({ strings, vals });
export const Panel = () => null;
export const accountLane = { request: async () => null };
export const readToken = () => null;
export const refreshAccount = () => {};
