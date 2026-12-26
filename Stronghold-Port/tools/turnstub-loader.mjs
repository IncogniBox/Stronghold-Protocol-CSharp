// tools/turnstub-loader.mjs
//
// 让 dump-turnprompts.mjs 能导入 ui/turnPopup.js：只替换它顶层缺的 vendor/hooks、components、data，
// 纯逻辑仍取自原文件（assetUrls / i18n 都是可导入的）。
export async function resolve(specifier, context, next) {
  const parent = context.parentURL || '';
  if (parent.includes('/ui/turnPopup.js')) {
    const stubbed = new Set(['../../vendor/hooks.module.js', './components.js', '../data.js']);
    if (stubbed.has(specifier)) {
      return { url: new URL('./stub-turn.mjs', import.meta.url).href, shortCircuit: true };
    }
  }
  return next(specifier, context);
}
