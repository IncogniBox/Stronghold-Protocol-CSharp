// tools/observe-stub-loader.mjs
//
// 让 dump-observe.mjs / dump-ui-skins.mjs 能导入原模块：快照里缺 public/js/data.js 与 public/js/store.js，
// 把它们映射到 tools/stub-data.mjs 与 tools/stub-store.mjs（不改 reference 树）。
export async function resolve(specifier, context, next) {
  const parent = context.parentURL || '';
  if (specifier === '../data.js' && (parent.includes('/battle/observe.js') || parent.includes('/ui/skins.js'))) {
    return { url: new URL('./stub-data.mjs', import.meta.url).href, shortCircuit: true };
  }
  if (specifier === '../store.js' && (parent.includes('/ui/skins.js') || parent.includes('/ui/uiPlugins.js') || parent.includes('/ui/cloudPrefs.js'))) {
    return { url: new URL('./stub-store.mjs', import.meta.url).href, shortCircuit: true };
  }
  return next(specifier, context);
}
