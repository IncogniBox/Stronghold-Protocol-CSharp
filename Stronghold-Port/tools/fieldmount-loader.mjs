// tools/fieldmount-loader.mjs
//
// 只替换 ui/fieldHost.js 的导入（hooks / fallbackField / data / audio / store / settings / 动态的 assets 与
// render/app），并按场景 ?case= 让替身模块重新实例化。
export async function resolve(specifier, context, next) {
  const parent = context.parentURL || '';
  if (parent.includes('/ui/fieldHost.js')) {
    const roles = {
      '../../vendor/hooks.module.js': 'hooks',
      './fallbackField.js': 'fallback',
      '../data.js': 'data',
      '../audio.js': 'audio',
      '../store.js': 'store',
      './settings.js': 'settings',
      '../assets.js': 'assets',
      '../render/app.js': 'engine',
    };
    const role = roles[specifier];
    if (role) {
      // 自定义 loader 在独立 realm 里跑：场景号只能从 parentURL 的 ?case= 取（不能用 globalThis）。
      const caseId = new URL(parent).searchParams.get('case') || 'x';
      return {
        url: new URL('./stub-fieldmount.mjs?role=' + role + '&case=' + caseId, import.meta.url).href,
        shortCircuit: true,
      };
    }
  }
  return next(specifier, context);
}
