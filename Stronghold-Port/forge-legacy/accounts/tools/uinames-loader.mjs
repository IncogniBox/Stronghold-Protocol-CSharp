// tools/uinames-loader.mjs
//
// 让 dump-uinames.mjs 能导入 ui/namecards.js / ui/matchmaking.js：只替换它们顶层缺的 vendor/preact、
// components、accounts、store。shared/namecards.js 与 shared/i18n.js 都是可导入的真模块。
export async function resolve(specifier, context, next) {
  const parent = context.parentURL || '';
  const stub = new URL('./stub-uinames.mjs', import.meta.url).href;
  if (parent.includes('/ui/namecards.js')) {
    const stubbed = new Set(['../../vendor/hooks.module.js', './components.js', './accounts.js', '../store.js']);
    if (stubbed.has(specifier)) return { url: stub, shortCircuit: true };
  }
  if (parent.includes('/ui/matchmaking.js') && specifier === './components.js') {
    return { url: stub, shortCircuit: true };
  }
  return next(specifier, context);
}
