// tools/dump-panelscreenteardown.mjs
//
// ui/extensions.js 的 unmountScreenEntry 对拍：关闭 / cleanup / 渲染清理 / 退订 / 属性恢复 / 撤样式 /
// mounted 表 / active 与基线样式。
// extensions.js 不能 import，判据按源码逐字抄一份；注册点状态用普通对象模拟。
// 用法：node tools/dump-panelscreenteardown.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/panelscreenteardown.dump.json');

// ---- 抄自 extensions.js 的判据 ------------------------------------------------------------------------------------

const ATTR_ACTIVE = 'data-mod-screen-active';
const ATTR_ROUTE = 'data-mod-screen-route';

function restoreRootAttr(root, name, before) {
  if (!root || typeof root.setAttribute !== 'function') return;
  if (before === null || before === undefined) {
    if (typeof root.removeAttribute === 'function') root.removeAttribute(name);
    else root.setAttribute(name, '');
  } else root.setAttribute(name, before);
}

function makeRoot(attrs = {}) {
  const root = { attrs: { ...attrs } };
  root.setAttribute = (n, v) => { root.attrs[n] = v; };
  root.getAttribute = (n) => (n in root.attrs ? root.attrs[n] : null);
  root.removeAttribute = (n) => { delete root.attrs[n]; };
  return root;
}

function unmountScreenEntry(state, entry) {
  if (!entry || entry.closed) return;
  entry.closed = true;
  const ownsActive = state.activeScreen === entry;
  if (typeof entry.cleanup === 'function' && !entry.cleanupCalled) {
    entry.cleanupCalled = true;
    try { entry.cleanup(); } catch (err) { state.log.push(['error', entry.rec.key, err.message]); }
  }
  if (entry.host) {
    try { state.render(null, entry.host); } catch (err) { state.log.push(['warn', entry.rec.key, err.message]); }
  }
  const subscriptions = state.screenSubscriptions.get(entry.rec.key);
  if (subscriptions) for (const off of [...subscriptions]) off();
  state.screenSubscriptions.delete(entry.rec.key);
  if (entry.hidden) {
    const root = entry.root;
    const stillOwnsAttrs = root && typeof root.getAttribute === 'function'
      && root.getAttribute(ATTR_ACTIVE) === 'true'
      && root.getAttribute(ATTR_ROUTE) === entry.rec.screenRoute;
    if (stillOwnsAttrs) {
      restoreRootAttr(root, ATTR_ACTIVE, entry.rootBeforeActive);
      restoreRootAttr(root, ATTR_ROUTE, entry.rootBeforeRoute);
    }
  }
  if (entry.host && typeof entry.host.remove === 'function') {
    try { entry.host.remove(); } catch { /* best effort */ }
  }
  for (const el of entry.styleEls || []) {
    if (el && typeof el.remove === 'function') { try { el.remove(); } catch { /* best effort */ } }
    const at = state.styleEls.indexOf(el);
    if (at >= 0) state.styleEls.splice(at, 1);
  }
  state.styled.delete(entry.rec.key);
  const current = state.mounted.get(entry.rec.key);
  if (current && current.screenEntry === entry) state.mounted.delete(entry.rec.key);
  if (ownsActive) {
    state.activeScreen = null;
    if (state.screenBaseStyleEl && typeof state.screenBaseStyleEl.remove === 'function') {
      try { state.screenBaseStyleEl.remove(); } catch { /* best effort */ }
    }
    state.screenBaseStyleEl = null;
  }
}

// ---- 用例 ---------------------------------------------------------------------------------------------------------

const makeCase = (opts = {}) => {
  const root = makeRoot(opts.rootAttrs || {});
  const host = { tag: 'host', removed: false, remove() { this.removed = true; } };
  const styleEl = { tag: 'style', removed: false, remove() { this.removed = true; } };
  const baseEl = { tag: 'base', removed: false, remove() { this.removed = true; } };
  const offs = [];
  const subs = new Set();
  const off1 = () => offs.push('off1');
  const off2 = () => offs.push('off2');
  if (opts.subs !== false) { subs.add(off1); subs.add(off2); }
  const entry = {
    rec: { key: 'p/a', screenRoute: opts.route || 'room' },
    host, root, hidden: !!opts.hidden, closed: !!opts.closed,
    cleanup: null, cleanupCalled: false,
    styleEls: opts.styles === false ? [] : [styleEl],
    rootBeforeActive: opts.beforeActive === undefined ? 'oldA' : opts.beforeActive,
    rootBeforeRoute: opts.beforeRoute === undefined ? 'oldR' : opts.beforeRoute,
  };
  if (opts.cleanup === 'ok') entry.cleanup = () => { entry.cleaned = true; };
  if (opts.cleanup === 'throw') entry.cleanup = () => { throw new Error('boom'); };
  const otherEntry = { rec: { key: 'p/a' } };
  const state = {
    activeScreen: opts.active === false ? null : entry,
    mounted: new Map([['p/a', { rec: entry.rec, screenEntry: opts.mountOther ? otherEntry : entry }]]),
    styled: new Set(['p/a']),
    screenSubscriptions: new Map([['p/a', subs]]),
    styleEls: entry.styleEls.slice(),
    screenBaseStyleEl: opts.noBase ? null : baseEl,
    log: [],
    render: (vnode, el) => { if (opts.renderThrows) throw new Error('boom'); },
  };
  return { entry, state, root, host, styleEl, baseEl, offs, otherEntry };
};

const CASES = [
  { name: 'null', run: () => { const c = makeCase(); unmountScreenEntry(c.state, null); return c; } },
  { name: 'closed', run: () => { const c = makeCase({ closed: true }); unmountScreenEntry(c.state, c.entry); return c; } },
  { name: 'basic', run: () => { const c = makeCase({ cleanup: 'ok' }); unmountScreenEntry(c.state, c.entry); return c; } },
  { name: 'cleanupThrows', run: () => { const c = makeCase({ cleanup: 'throw' }); unmountScreenEntry(c.state, c.entry); return c; } },
  { name: 'renderThrows', run: () => { const c = makeCase({ renderThrows: true }); unmountScreenEntry(c.state, c.entry); return c; } },
  { name: 'hiddenOwned', run: () => { const c = makeCase({ hidden: true, rootAttrs: { [ATTR_ACTIVE]: 'true', [ATTR_ROUTE]: 'room' } }); unmountScreenEntry(c.state, c.entry); return c; } },
  { name: 'hiddenNotOwned', run: () => { const c = makeCase({ hidden: true, rootAttrs: { [ATTR_ACTIVE]: 'true', [ATTR_ROUTE]: 'game' } }); unmountScreenEntry(c.state, c.entry); return c; } },
  { name: 'mountedOther', run: () => { const c = makeCase({ mountOther: true }); unmountScreenEntry(c.state, c.entry); return c; } },
  { name: 'inactive', run: () => { const c = makeCase({ active: false, noBase: true }); unmountScreenEntry(c.state, c.entry); return c; } },
  { name: 'noStyleNoSubs', run: () => { const c = makeCase({ styles: false, subs: false }); unmountScreenEntry(c.state, c.entry); return c; } },
];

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

const out = CASES.map((c) => {
  const state = c.run();
  return {
    closed: state.entry.closed, cleanupCalled: state.entry.cleanupCalled, cleaned: !!state.entry.cleaned,
    log: state.state.log, offs: state.offs,
    forgotSubs: !state.state.screenSubscriptions.has('p/a'),
    attrs: state.root.attrs, hostRemoved: !!state.host.removed,
    styleRemovedFlag: !!state.styleEl.removed, styleElsLeft: state.state.styleEls.map((e) => e.tag),
    styledLeft: [...state.state.styled],
    mountedLeft: [...state.state.mounted.keys()],
    activeLeft: state.state.activeScreen ? 'entry' : null,
    baseRemoved: !!state.baseEl.removed, baseLeft: !!state.state.screenBaseStyleEl,
  };
});

const spec = { cases: CASES.map((c) => c.name) };
const checks = [{ name: 'panelscreenteardown', spec, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
