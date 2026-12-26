// tools/dump-paneltheme.mjs
//
// ui/extensions.js 的主题变量对拍：applyTheme（加法写入 / 原值记录）与 dispose 里的按名恢复。
// extensions.js 不能 import，判据按源码逐字抄一份；主题宿主用带 style 的假元素。
// 用法：node tools/dump-paneltheme.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/paneltheme.dump.json');

// ---- 抄自 extensions.js 的判据 ------------------------------------------------------------------------------------

const THEME_VAR_RE = /^--[A-Za-z0-9_-]{1,64}$/;
const isPlainObj = (v) => !!v && typeof v === 'object' && !Array.isArray(v);

function applyTheme(state, theme) {
  const { disposed, themePrevious, themeHost, log } = state;
  if (disposed) return { applied: 0 };
  const vars = theme && isPlainObj(theme.vars) ? theme.vars : null;
  if (!vars) return { applied: 0 };
  const root = themeHost();
  if (!root || !root.style || typeof root.style.setProperty !== 'function') return { applied: 0 };
  let applied = 0;
  for (const [name, value] of Object.entries(vars)) {
    if (!THEME_VAR_RE.test(name) || typeof value !== 'string' || !value) continue;
    if (!themePrevious.has(name)) themePrevious.set(name, root.style.getPropertyValue(name) || '');
    root.style.setProperty(name, value);
    applied++;
  }
  return { applied };
}

function restoreTheme(state) {
  const { themePrevious, themeHost, log } = state;
  const root = themeHost();
  for (const [name, before] of themePrevious) {
    if (!root || !root.style) break;
    try {
      if (before) root.style.setProperty(name, before);
      else if (typeof root.style.removeProperty === 'function') root.style.removeProperty(name);
    } catch (err) { log.push(`${name}:${err.message}`); }
  }
  themePrevious.clear();
}

// ---- 用例 ---------------------------------------------------------------------------------------------------------

const makeRoot = (initial = {}) => {
  const vars = { ...initial };
  return { style: {
    getPropertyValue: (n) => vars[n] ?? '',
    setProperty: (n, v) => { vars[n] = v; },
    removeProperty: (n) => { delete vars[n]; },
  }, vars };
};

const APPLY_CASES = [
  { disposed: false, theme: null },
  { disposed: false, theme: {} },
  { disposed: false, theme: { vars: null } },
  { disposed: false, theme: { vars: [] } },
  { disposed: false, theme: { vars: {} } },
  { disposed: true, theme: { vars: { '--a': '1' } } },
  { disposed: false, theme: { vars: { '--a': '1' } } },
  { disposed: false, theme: { vars: { '--a': '1', bad: '2', '--b': '', '--c': 5 } } },
  { disposed: false, theme: { vars: { '--a': '1', '--a-x': '2' } } },
  { disposed: true, theme: undefined },
];

const RESTORE_CASES = [
  { previous: [['--a', '1'], ['--b', '']] },
  { previous: [['--a', ''], ['--b', '']] },
  { previous: [] },
  { previous: [['--a', 'old']] },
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

const applyOut = APPLY_CASES.map((c) => {
  const root = makeRoot({ '--a': 'old', '--keep': 'k' });
  const state = { disposed: c.disposed, themePrevious: new Map(), themeHost: () => root, log: [] };
  const res = applyTheme(state, c.theme);
  const previous = {};
  for (const [k, v] of state.themePrevious) previous[k] = v;
  return { applied: res.applied, vars: { ...root.vars }, previous };
});

const restoreOut = RESTORE_CASES.map((c) => {
  const root = makeRoot({ '--a': 'now', '--b': 'now' });
  const state = { themePrevious: new Map(c.previous), themeHost: () => root, log: [] };
  restoreTheme(state);
  return { vars: { ...root.vars }, previous: [...state.themePrevious.keys()], log: state.log };
});

const restoreNoHost = (() => {
  const state = { themePrevious: new Map([['--a', '1']]), themeHost: () => null, log: [] };
  restoreTheme(state);
  return { previous: [...state.themePrevious.keys()], log: state.log };
})();

const out = { apply: applyOut, restore: restoreOut, restoreNoHost };
const spec = { applyCases: APPLY_CASES, restoreCases: RESTORE_CASES };
const checks = [{ name: 'paneltheme', spec, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
