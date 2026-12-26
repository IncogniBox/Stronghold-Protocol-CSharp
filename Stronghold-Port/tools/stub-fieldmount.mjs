// tools/stub-fieldmount.mjs
//
// dump-fieldmount-view.mjs 的替身模块：同一文件按 `?role=` 提供 fieldHost.js 顶层与动态 import 需要的导入名。
// 所有行为从 globalThis.__FM__ 读（每个场景用不同的 ?case= 建新模块实例）。
const url = new URL(import.meta.url);
const role = url.searchParams.get('role');
const fm = globalThis.__FM__ || {};

if (role === 'assets' && fm.assetsMode === 'throw') throw new Error('assets import failed');
if (role === 'engine' && fm.engineMode === 'throw') throw new Error('engine import failed');
if (role === 'engine' && fm.engineMode === 'never') await new Promise(() => {});

export const useEffect = () => {};
export const useRef = (v) => ({ current: v ?? null });
export const useState = (v) => [v, () => {}];
export const createFallbackView = (host, opts) => fm.createFallback(host, opts);
export const data = {
  get: (k) => fm.dataGet(k),
  getRaw: (k) => fm.dataGetRaw(k),
  load: (k) => fm.dataLoad(k),
};
export const audio = {};
export const store = { get: () => (fm.storeGet ? fm.storeGet() : null), subscribe: () => () => {} };
export const settingsStore = { get: () => ({}), subscribe: () => () => {} };
export const assets = fm.assetsValue;
export const createFieldView = fm.createValue;
