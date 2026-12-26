// tools/detailpanel-stub-loader.mjs
//
// 让 dump-ui-detailpanel.mjs 能导入原模块：ui/detailPanel.js 与 ui/loadoutStats.js 顶层依赖
// vendor/preact 组件、settings / audio / data 等（仓库里缺 vendor 与 data.js），把它们映射到
// tools/stub-ui-detailpanel.mjs；纯逻辑函数仍取自原文件。
export async function resolve(specifier, context, next) {
  const parent = context.parentURL || '';
  const forDetail = parent.includes('/ui/detailPanel.js') || parent.includes('/ui/loadoutStats.js');
  const forTicker = parent.includes('/ui/ticker.js');
  const forMisc = parent.includes('/ui/screenFit.js') || parent.includes('/ui/trophies.js')
    || parent.includes('/ui/notices.js');
  const forSmall = ['/ui/matchChrome.js', '/ui/matchFlow.js', '/ui/downedPlate.js',
    '/ui/protocolBoot.js', '/ui/offerOverlay.js', '/ui/equipReplace.js', '/ui/connBanner.js',
    '/ui/goalBanner.js', '/ui/effectsList.js', '/ui/lang.js', '/ui/bossPlates.js',
    '/ui/emotes.js', '/ui/matchInfo.js'].some((p) => parent.includes(p));
  const forComponents = parent.endsWith('/ui/components.js') || parent.endsWith('/ui/gameComponents.js');
  if (!forDetail && !forTicker && !forMisc && !forSmall && !forComponents) return next(specifier, context);
  const stubbed = new Set([
    './components.js', './gameComponents.js', './settings.js', './modComponents.js', './gameActions.js',
    '../data.js', '../voiceDubs.js', '../audio.js', '../voicePrefs.js', '../../vendor/hooks.module.js',
    '../../vendor/preact.module.js', '../../vendor/htm.module.js',
    '../store.js', '../net.js', './toasts.js', './guide.js', './testConsole.js', './matchPopups.js',
    './choiceOverlay.js', './device.js', './richText.js', './portraitChain.js',
  ]);
  if (stubbed.has(specifier)) {
    return { url: new URL('./stub-ui-detailpanel.mjs', import.meta.url).href, shortCircuit: true };
  }
  return next(specifier, context);
}
