// tools/dump-panelscreenattrs.mjs
//
// ui/extensions.js 的整屏根元素属性对拍：标记激活 / 归属判定 / 按名恢复原值。
// extensions.js 不能 import，判据按源码逐字抄一份；根元素用记录属性的假元素。
// 用法：node tools/dump-panelscreenattrs.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/panelscreenattrs.dump.json');

// ---- 抄自 extensions.js 的判据 ------------------------------------------------------------------------------------

const ATTR_ACTIVE = 'data-mod-screen-active';
const ATTR_ROUTE = 'data-mod-screen-route';

function markActive(root, route) {
  root.setAttribute(ATTR_ACTIVE, 'true');
  root.setAttribute(ATTR_ROUTE, route);
}

function stillOwns(root, route) {
  return !!(root && typeof root.getAttribute === 'function'
    && root.getAttribute(ATTR_ACTIVE) === 'true'
    && root.getAttribute(ATTR_ROUTE) === route);
}

function restoreRootAttr(root, name, before) {
  if (!root || typeof root.setAttribute !== 'function') return;
  if (before === null || before === undefined) {
    if (typeof root.removeAttribute === 'function') root.removeAttribute(name);
    else root.setAttribute(name, '');
  } else root.setAttribute(name, before);
}

// ---- 用例 ---------------------------------------------------------------------------------------------------------

const fakeRoot = (attrs = {}, opts = {}) => {
  const root = { attrs: { ...attrs } };
  root.setAttribute = (n, v) => { root.attrs[n] = v; };
  if (opts.withGet) root.getAttribute = (n) => (n in root.attrs ? root.attrs[n] : null);
  if (opts.withRemove) root.removeAttribute = (n) => { delete root.attrs[n]; };
  return root;
};

const OWN_CASES = [
  { attrs: { [ATTR_ACTIVE]: 'true', [ATTR_ROUTE]: 'room' }, withGet: true, route: 'room' },
  { attrs: { [ATTR_ACTIVE]: 'true', [ATTR_ROUTE]: 'room' }, withGet: true, route: 'game' },
  { attrs: { [ATTR_ACTIVE]: 'false', [ATTR_ROUTE]: 'room' }, withGet: true, route: 'room' },
  { attrs: {}, withGet: true, route: 'room' },
  { attrs: { [ATTR_ACTIVE]: 'true', [ATTR_ROUTE]: 'room' }, withGet: false, route: 'room' },
];

const RESTORE_CASES = [
  { attrs: { [ATTR_ACTIVE]: 'true' }, before: null, withRemove: true },
  { attrs: { [ATTR_ACTIVE]: 'true' }, before: null, withRemove: false },
  { attrs: { [ATTR_ACTIVE]: 'true' }, before: 'old', withRemove: true },
  { attrs: {}, before: '', withRemove: true },
  { attrs: {}, before: '0', withRemove: true },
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

const markOut = (() => {
  const root = fakeRoot({}, { withGet: true });
  markActive(root, 'game');
  return root.attrs;
})();

const ownOut = OWN_CASES.map((c) => stillOwns(fakeRoot(c.attrs, { withGet: c.withGet }), c.route));

const restoreOut = RESTORE_CASES.map((c) => {
  const root = fakeRoot(c.attrs, { withGet: true, withRemove: c.withRemove });
  restoreRootAttr(root, ATTR_ACTIVE, c.before);
  return root.attrs;
});

const out = { mark: markOut, owns: ownOut, restore: restoreOut };
const spec = { ownCases: OWN_CASES, restoreCases: RESTORE_CASES };
const checks = [{ name: 'panelscreenattrs', spec, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
