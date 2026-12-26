// tools/modcomponents-stub-loader.mjs
//
// 让 dump-modcomponents.mjs 能导入原模块：ui/modComponents.js 顶层依赖 vendor/preact.module.js 的 `h`
// （仓库里缺 vendor 目录），把它映射到 tools/stub-preact-h.mjs；注册表逻辑本身仍从原文件导入。
export async function resolve(specifier, context, next) {
  const parent = context.parentURL || '';
  if (parent.includes('/ui/modComponents.js') && specifier === '../../vendor/preact.module.js') {
    return { url: new URL('./stub-preact-h.mjs', import.meta.url).href, shortCircuit: true };
  }
  return next(specifier, context);
}
