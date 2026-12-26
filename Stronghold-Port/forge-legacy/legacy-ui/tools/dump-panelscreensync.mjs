// tools/dump-panelscreensync.mjs
//
// ui/extensions.js `syncActiveScreen()` 整屏路由对账的装配链对拍。
// extensions.js 不能 import，判据按源码逐字抄一份；import / mountScreen / DOM / 收屏都是假宿主。
//
// 注：源码 1818 行写的是 `desired.rec.key` / `desired.rec.url`，而 `desired` 就是 `screens` 里那一条 rec
// （`desired.rec` 是 undefined，这一支在真实运行时是一个潜在 TypeError）。移植与既有 `PanelMountPlan.ScreenNeedsRemount`
// 一致按 `desired.key` / `desired.url` 判（第 453 批已按同一口径修过 `desired.rec.key`）。
// 用法：node tools/dump-panelscreensync.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/panelscreensync.dump.json');

// ---- 用例 ---------------------------------------------------------------------------------------------------------

const S = (key, screenRoute, styles = []) => ({ key, url: '/' + key + '.js', screenRoute, pack: 'p', id: key, styles });

const CASES = [
  { name: 'idle', screens: [], route: 'lobby' },
  { name: 'no-host-parent', screens: [S('s/a', 'game')], route: 'game', hostParent: false },
  { name: 'no-root', screens: [S('s/a', 'game')], route: 'game', root: false },
  { name: 'styles-fail', screens: [S('s/a', 'game', [{ url: '/a.css' }])], route: 'game', stylesFail: true },
  { name: 'base-style-fail', screens: [S('s/a', 'game')], route: 'game', baseStyleFail: true },
  { name: 'create-fail', screens: [S('s/a', 'game')], route: 'game', createFail: true },
  { name: 'import-fail', screens: [S('s/a', 'game')], route: 'game', importFail: true, importError: 'nope' },
  { name: 'no-mount-export', screens: [S('s/a', 'game')], route: 'game', exports: 'none' },
  { name: 'mount-throws', screens: [S('s/a', 'game')], route: 'game', exports: 'mountScreen', mountThrows: true, mountError: 'kaput' },
  { name: 'ok-function', screens: [S('s/a', 'game', [{ url: '/a.css' }, { url: '/b.css' }])], route: 'game', exports: 'mountScreen', result: 'function' },
  { name: 'ok-default', screens: [S('s/a', 'game')], route: 'game', exports: 'default', result: 'unmount' },
  { name: 'ok-no-cleanup', screens: [S('s/a', 'game')], route: 'game', exports: 'mountScreen', result: 'none' },
  { name: 'stale-disposed', screens: [S('s/a', 'game')], route: 'game', exports: 'mountScreen', result: 'function', disposeOnMount: true },
  { name: 'stale-route', screens: [S('s/a', 'game')], route: 'game', exports: 'mountScreen', result: 'function', routeAfterMount: 'lobby' },
  {
    name: 'keep-active', screens: [S('s/a', 'game')], route: 'game',
    active: { key: 's/a', url: '/s/a.js', screenRoute: 'game' }, exports: 'mountScreen', result: 'function',
  },
  {
    name: 'swap-screen', screens: [S('s/new', 'game')], route: 'game',
    active: { key: 's/old', url: '/s/old.js', screenRoute: 'game' }, exports: 'mountScreen', result: 'function',
  },
  {
    name: 'desired-null', screens: [], route: 'game',
    active: { key: 's/old', url: '/s/old.js', screenRoute: 'game' },
  },
  {
    name: 'blocked-desired', screens: [S('s/a', 'game')], route: 'game', blockedPanels: ['s/a'],
    active: { key: 's/old', url: '/s/old.js', screenRoute: 'game' },
  },
  {
    name: 'route-changed', screens: [S('s/a', 'game')], route: 'game',
    active: { key: 's/old', url: '/s/old.js', screenRoute: 'lobby' }, exports: 'mountScreen', result: 'function',
  },
  { name: 'new-screen-blocked', screens: [S('s/a', 'game')], route: 'game', blockedPanels: ['s/a'] },
];

// ---- 假宿主 + 判据 ------------------------------------------------------------------------------------------------

async function runCase(spec) {
  const blockedPanels = new Set(spec.blockedPanels || []);
  const refusals = [];
  const ops = [];
  const mounted = new Map();
  const styleEls = [];
  const styled = new Set();
  let disposed = false;
  let visibility = null;
  const route = spec.route;
  const rootAttrs = {
    'data-mod-screen-active': spec.rootActive === undefined ? null : spec.rootActive,
    'data-mod-screen-route': spec.rootRoute === undefined ? null : spec.rootRoute,
  };
  let activeScreen = spec.active ? {
    rec: { key: spec.active.key, url: spec.active.url, screenRoute: spec.active.screenRoute, pack: 'p', id: spec.active.key },
    route: spec.active.screenRoute, host: null, root: null, hidden: spec.active.hidden !== false,
    closed: false, cleanup: null, cleanupCalled: false, styleEls: [],
    rootBeforeActive: null, rootBeforeRoute: null,
  } : null;

  const parent = spec.hostParent === false ? null : { appendChild() {} };
  const root = spec.root === false ? null : {
    getAttribute: (n) => (rootAttrs[n] === undefined ? null : rootAttrs[n]),
    setAttribute: (n, v) => { rootAttrs[n] = String(v); },
    removeAttribute: (n) => { rootAttrs[n] = null; },
  };

  const injectStylesOnce = (rec) => {
    if (styled.has(rec.key)) return true;
    if (spec.stylesFail) return false;
    styled.add(rec.key);
    for (const s of rec.styles || []) styleEls.push({ url: s.url });
    return true;
  };
  const installScreenBaseStyle = () => !spec.baseStyleFail;
  const createElement = () => (spec.createFail ? null : { setAttribute() {}, style: {} });
  const mountScreen = async () => {
    if (spec.mountThrows) throw new Error(spec.mountError || 'boom');
    if (spec.disposeOnMount) disposed = true;
    if (spec.closeOnMount && activeScreen) activeScreen.closed = true;
    if (spec.result === 'function') return () => {};
    if (spec.result === 'unmount') return { unmount() {} };
    return undefined;
  };
  const importModule = async () => {
    if (spec.importFail) throw new Error(spec.importError || 'boom');
    const mod = {};
    if (spec.exports === 'mountScreen' || spec.exports === 'both') mod.mountScreen = mountScreen;
    if (spec.exports === 'default' || spec.exports === 'both') mod.default = mountScreen;
    return mod;
  };
  const panelContext = (rec, host) => ({ id: rec.key });
  // 收屏本体已在 `PanelScreenTeardown` 对拍过：这里只做「谁还占着 active」那一件事。
  const unmountScreenEntry = (entry) => { if (activeScreen === entry) activeScreen = null; };
  const selectRoute = () => (spec.routeAfterMount !== undefined ? spec.routeAfterMount : route);
  const screenFailure = (rec, entry, code, detail) => {
    blockedPanels.add(rec.key);
    refusals.push({ code, detail: `screen "${rec.key}" ${detail}` });
    ops.push('fail:' + code);
    if (entry) unmountScreenEntry(entry);
  };

  // ---- 以下逐行抄自 syncActiveScreen ----------------------------------------------------------------
  if (!disposed) {
    const desired = (spec.screens || []).find((rec) => rec.screenRoute === route && !blockedPanels.has(rec.key)) || null;
    if (activeScreen && (!desired || activeScreen.rec.key !== desired.key || activeScreen.rec.url !== desired.url
      || activeScreen.rec.screenRoute !== route)) {
      ops.push('unmount:' + activeScreen.rec.key);
      unmountScreenEntry(activeScreen);
    }
    if (desired && !activeScreen) {
      const parent2 = parent;
      const root2 = root;
      if (!parent2 || typeof parent2.appendChild !== 'function' || !root2 || typeof root2.setAttribute !== 'function') {
        screenFailure(desired, null, 'CLIENT_SCREEN_NO_HOST', 'cannot replace a route because no screen host/root is available');
      } else {
        const entry = {
          rec: desired, route, host: null, root: root2, hidden: false, closed: false,
          cleanup: null, cleanupCalled: false, styleEls: [],
          rootBeforeActive: typeof root2.getAttribute === 'function' ? root2.getAttribute('data-mod-screen-active') : null,
          rootBeforeRoute: typeof root2.getAttribute === 'function' ? root2.getAttribute('data-mod-screen-route') : null,
        };
        activeScreen = entry;
        const styleStart = styleEls.length;
        if (!injectStylesOnce(desired)) {
          entry.styleEls = styleEls.slice(styleStart);
          screenFailure(desired, entry, 'CLIENT_SCREEN_STYLE_FAILED', 'could not inject its declared stylesheets; native screen remains visible');
        } else {
          entry.styleEls = styleEls.slice(styleStart);
          if (!installScreenBaseStyle()) {
            screenFailure(desired, entry, 'CLIENT_SCREEN_STYLE_HOST', 'cannot install the native-screen fallback style');
          } else {
            const host = createElement('div');
            if (!host) {
              screenFailure(desired, entry, 'CLIENT_SCREEN_NO_HOST', 'could not create the full-screen host; native screen remains visible');
            } else {
              entry.host = host;
              parent2.appendChild(host);
              let module;
              try { module = await importModule(desired.url); }
              catch (err) {
                screenFailure(desired, entry, 'CLIENT_SCREEN_IMPORT_FAILED',
                  `could not import ${desired.url}: ${err && err.message ? err.message : String(err)}; native screen remains visible`);
                module = null;
              }
              if (module) {
                const mount = typeof module.mountScreen === 'function' ? module.mountScreen
                  : (typeof module.default === 'function' ? module.default : null);
                if (!mount) {
                  screenFailure(desired, entry, 'CLIENT_SCREEN_NO_MOUNT',
                    'module must export mountScreen(ctx) or a default function; native screen remains visible');
                } else {
                  let result;
                  let threw = false;
                  try { result = await mount(panelContext(desired, host, null)); } catch (err) {
                    threw = true;
                    screenFailure(desired, entry, 'CLIENT_SCREEN_MOUNT_FAILED',
                      `mountScreen(ctx) threw: ${err && err.message ? err.message : String(err)}; native screen remains visible`);
                  }
                  if (!threw) {
                    entry.cleanup = typeof result === 'function' ? result
                      : result && typeof result.unmount === 'function' ? () => result.unmount() : null;
                    if (entry.closed || disposed || activeScreen !== entry || selectRoute() !== desired.screenRoute) {
                      if (entry.cleanup && !entry.cleanupCalled) {
                        entry.cleanupCalled = true;
                        try { entry.cleanup(); } catch { /* 与源码一致：抛错也算跑过 */ }
                      }
                      unmountScreenEntry(entry);
                      ops.push('stale:' + desired.key);
                    } else {
                      root2.setAttribute('data-mod-screen-active', 'true');
                      root2.setAttribute('data-mod-screen-route', desired.screenRoute);
                      entry.hidden = true;
                      visibility = 'visible';
                      mounted.set(desired.key, { rec: desired, host, unmount: () => unmountScreenEntry(entry), key: null, screenEntry: entry });
                      ops.push('claim:' + desired.key);
                    }
                  }
                }
              }
            }
          }
        }
      }
    }
  }

  return {
    active: activeScreen ? activeScreen.rec.key : null,
    blockedPanels: [...blockedPanels].sort(),
    refusals,
    ops,
    mounted: [...mounted.keys()].sort(),
    rootActive: rootAttrs['data-mod-screen-active'] === undefined ? null : rootAttrs['data-mod-screen-active'],
    rootRoute: rootAttrs['data-mod-screen-route'] === undefined ? null : rootAttrs['data-mod-screen-route'],
    visibility,
    hidden: activeScreen ? activeScreen.hidden : null,
    styleCount: activeScreen ? activeScreen.styleEls.length : 0,
  };
}

// ---- 输出 ---------------------------------------------------------------------------------------------------------

const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') {
    const buf = new ArrayBuffer(8), f = new Float64Array(buf), u = new BigUint64Array(buf);
    f[0] = v;
    return '0x' + u[0].toString(16).padStart(16, '0');
  }
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const out = [];
for (const spec of CASES) out.push(await runCase(spec));

const checks = [{ name: 'panelscreensync', spec: { cases: CASES }, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
