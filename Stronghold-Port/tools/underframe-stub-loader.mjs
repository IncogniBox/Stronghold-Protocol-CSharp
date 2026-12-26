// tools/underframe-stub-loader.mjs
//
// 让 dump-ui-underframe.mjs 能导入原模块：ui/underframe.js 顶层依赖
// components.js / gameComponents.js / facingWheel.js / settings.js / ../data.js（Preact + 素材清单），
// 把它们映射到 tools/stub-ui-underframe.mjs（不改 reference 树）。
export async function resolve(specifier, context, next) {
  const parent = context.parentURL || '';
  if (!parent.includes('/ui/underframe.js')) return next(specifier, context);
  const stubbed = new Set(['./components.js', './gameComponents.js', './facingWheel.js', './settings.js', '../data.js']);
  if (stubbed.has(specifier)) {
    return { url: new URL('./stub-ui-underframe.mjs', import.meta.url).href, shortCircuit: true };
  }
  return next(specifier, context);
}
