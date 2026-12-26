// tools/dump-panelstyles.mjs
//
// ui/extensions.js 的样式注入 / 撤回对拍：injectStyles / injectStylesOnce / installScreenBaseStyle / removeStyleList。
// extensions.js 不能 import，判据按源码逐字抄一份；DOM 用会记录属性的假元素。
// 用法：node tools/dump-panelstyles.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/panelstyles.dump.json');

// ---- 抄自 extensions.js 的判据 ------------------------------------------------------------------------------------

const SCREEN_BASE_STYLE = 'html[data-mod-screen-active="true"] .app-root > .screen:not(.crash) { display: none !important; }';

function injectStyles(refused, rec, styleHost, createElement, styleEls) {
  if (!rec.styles.length) return true;
  const parent = styleHost();
  if (!parent || typeof parent.appendChild !== 'function') {
    refused.push({ code: 'CLIENT_PANEL_NO_STYLE_HOST', detail: `panel "${rec.key}" declares ${rec.styles.length} stylesheet(s) but this page has no <head> to inject them into` });
    return false;
  }
  for (const style of rec.styles) {
    const el = createElement('link');
    if (!el) {
      refused.push({ code: 'CLIENT_PANEL_STYLE_FAILED', detail: `panel "${rec.key}": could not create the element for stylesheet ${style.url}` });
      return false;
    }
    el.rel = 'stylesheet';
    el.href = style.url;
    if (typeof el.setAttribute === 'function') el.setAttribute('data-mod-style', `${rec.key}:${style.path}`);
    parent.appendChild(el);
    styleEls.push(el);
  }
  return true;
}

function injectStylesOnce(refused, rec, styleHost, createElement, styleEls, styled) {
  if (styled.has(rec.key)) return true;
  if (!injectStyles(refused, rec, styleHost, createElement, styleEls)) return false;
  styled.add(rec.key);
  return true;
}

function installScreenBaseStyle(styleHost, createElement, current) {
  if (current) return current;
  const parent = styleHost();
  if (!parent || typeof parent.appendChild !== 'function') return null;
  const el = createElement('style');
  if (!el) return null;
  el.setAttribute?.('data-mod-screen-compat', 'true');
  el.textContent = SCREEN_BASE_STYLE;
  parent.appendChild(el);
  return el;
}

function removeStyleList(els, styleEls) {
  for (const el of els || []) {
    if (el && typeof el.remove === 'function') {
      try { el.remove(); } catch { /* best effort */ }
    }
    const at = styleEls.indexOf(el);
    if (at >= 0) styleEls.splice(at, 1);
  }
}

// ---- 用例 ---------------------------------------------------------------------------------------------------------

const fakeEl = (tag) => ({
  tag, rel: null, href: null, attrs: {}, textContent: null, removed: false,
  setAttribute(name, value) { this.attrs[name] = value; },
  remove() { this.removed = true; },
});

const HOSTS = { ok: () => ({ appendChild: () => {} }), null: () => null, noappend: () => ({}) };

const STYLE_CASES = [
  { key: 'p/a', styles: [], host: 'ok', createNullAt: -1 },
  { key: 'p/a', styles: [{ url: '/w/a.css', path: 'a.css' }], host: 'ok', createNullAt: -1 },
  { key: 'p/a', styles: [{ url: '/w/a.css', path: 'a.css' }, { url: '/w/b.css', path: 'b.css' }], host: 'ok', createNullAt: -1 },
  { key: 'p/a', styles: [{ url: '/w/a.css', path: 'a.css' }], host: 'null', createNullAt: -1 },
  { key: 'p/a', styles: [{ url: '/w/a.css', path: 'a.css' }], host: 'noappend', createNullAt: -1 },
  { key: 'p/a', styles: [{ url: '/w/a.css', path: 'a.css' }, { url: '/w/b.css', path: 'b.css' }], host: 'ok', createNullAt: 1 },
  { key: 'p/a', styles: [{ url: '/w/a.css', path: 'a.css' }], host: 'ok', createNullAt: 0 },
];

const INSTALL_CASES = [
  { current: false, host: 'ok', createNull: false },
  { current: false, host: 'null', createNull: false },
  { current: false, host: 'noappend', createNull: false },
  { current: false, host: 'ok', createNull: true },
  { current: true, host: 'null', createNull: false },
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

const shape = (el) => ({ tag: el.tag, rel: el.rel, href: el.href, attrs: el.attrs, text: el.textContent, removed: el.removed });

const styleOut = STYLE_CASES.map((c) => {
  const refused = [];
  const styleEls = [];
  let n = 0;
  const createElement = (tag) => (n++ === c.createNullAt ? null : fakeEl(tag));
  const ok = injectStyles(refused, c, HOSTS[c.host], createElement, styleEls);
  return { ok, refused, els: styleEls.map(shape) };
});

const onceOut = (() => {
  const refused = [];
  const styleEls = [];
  const styled = new Set();
  const host = HOSTS.ok;
  const create = (tag) => fakeEl(tag);
  const first = injectStylesOnce(refused, { key: 'p/a', styles: [{ url: '/w/a.css', path: 'a.css' }] }, host, create, styleEls, styled);
  const second = injectStylesOnce(refused, { key: 'p/a', styles: [{ url: '/w/a.css', path: 'a.css' }] }, host, create, styleEls, styled);
  const third = injectStylesOnce(refused, { key: 'p/b', styles: [{ url: '/w/b.css', path: 'b.css' }] }, host, create, styleEls, styled);
  return { first, second, third, refused, els: styleEls.map(shape), styled: [...styled] };
})();

const installOut = INSTALL_CASES.map((c) => {
  let n = 0;
  const createElement = (tag) => { n++; return c.createNull ? null : fakeEl(tag); };
  const current = c.current ? fakeEl('style') : null;
  const el = installScreenBaseStyle(HOSTS[c.host], createElement, current);
  return { el: el ? shape(el) : null, reused: !!(el && el === current) };
});

const REMOVE_CASES = [
  [1, [0]],
  [2, [0, 1]],
  [2, [1]],
  [3, []],
];
const removeOut = REMOVE_CASES.map(([count, styleIdx]) => {
  const els = Array.from({ length: count }, (_, i) => fakeEl(`e${i}`));
  const styleEls = styleIdx.map((i) => els[i]);
  removeStyleList(els, styleEls);
  return { els: els.map(shape), styleEls: styleEls.map((e) => e.tag) };
});

const out = { styles: styleOut, once: onceOut, install: installOut, remove: removeOut };
const spec = {
  styleCases: STYLE_CASES,
  installCases: INSTALL_CASES,
  removeCases: REMOVE_CASES,
};
const checks = [{ name: 'panelstyles', spec, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
