// tools/cultivation-loader.mjs
//
// 让 dump-cultivation.mjs 能导入 screens/cultivation.js：只替换它顶层缺的 ui/components.js 与 ../data.js。
// shared/*、ui/loadoutModel.js 都是可导入的真模块。
export async function resolve(specifier, context, next) {
  const parent = context.parentURL || '';
  if (parent.includes('/screens/cultivation.js')) {
    const stubbed = new Set(['../ui/components.js', '../data.js']);
    if (stubbed.has(specifier)) {
      return { url: new URL('./stub-cultivation.mjs', import.meta.url).href, shortCircuit: true };
    }
  }
  return next(specifier, context);
}
