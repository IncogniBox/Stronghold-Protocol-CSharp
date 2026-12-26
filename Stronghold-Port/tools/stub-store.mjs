// tools/stub-store.mjs
//
// reference/app/public/js/store.js 在快照里缺失（skins.js 等模块 import 它的 createStore / loadPref / savePref）。
// 对拍只读不写：createStore 给出最小实现，存档前缀读成空。
export const createStore = (init) => {
  let state = init;
  const subs = [];
  return {
    get: () => state,
    set: (patch) => { state = { ...state, ...patch }; for (const fn of subs) fn(state); },
    subscribe: (fn) => { subs.push(fn); return () => {}; },
  };
};
export const loadPref = () => null;
export const savePref = () => {};
