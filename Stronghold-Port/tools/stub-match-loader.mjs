// tools/stub-match-loader.mjs
//
// 让 dump-matchtesttrace.mjs 能导入 server/match/testReplay.js：它顶层依赖 ./Match.js（拉整个服务端），
// 这里把 testReplay.js 的那个导入映射到 tools/stub-match.mjs；decodeTestTrace 仍取自原文件。
export async function resolve(specifier, context, next) {
  const parent = context.parentURL || '';
  if (specifier === './Match.js' && parent.includes('/server/match/testReplay.js')) {
    return { url: new URL('./stub-match.mjs', import.meta.url).href, shortCircuit: true };
  }
  return next(specifier, context);
}
