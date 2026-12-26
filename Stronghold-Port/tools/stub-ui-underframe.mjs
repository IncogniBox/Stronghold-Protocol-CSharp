// tools/stub-ui-underframe.mjs
//
// ui/underframe.js 在 Node 侧只取纯几何（underframeRect / tempRowFrame / tempRowRule），
// 但其顶层 import 了 UI 层（Preact 组件、素材清单）。这里给出同名空实现，
// 让 dump 能原样加载该模块而不必带上浏览器/素材树。
export const html = () => null;
export const HexBadge = () => null;
export const Icon = () => null;
export const GIcon = () => null;
export const useTileScreen = () => null;
export const hotkeyLabelOf = (k) => String(k);
export const localAsset = () => null;
