// tools/stub-data.mjs
//
// reference/app/public/js/data.js 在快照里缺失（observe.js 的效果列、skins.js 的资产清单都读它）。
// 对拍时用这个空实现顶替：list() → []，lookup() → null，get('assets') 由 dump 赋值。
export const data = {
  assets: null,
  list: () => [],
  lookup: () => null,
  get(key) { return key === 'assets' ? this.assets : null; },
  load: async () => {},
};
