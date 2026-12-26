// tools/dump-panelwraps.mjs
//
// ui/extensions.js 的组件级改写纯层对拍：是否注册 / registerWraps 判定 / syncWrapChains 建链。
// extensions.js 不能 import，判据按源码逐字抄一份。
// 用法：node tools/dump-panelwraps.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/panelwraps.dump.json');

// ---- 抄自 extensions.js 的判据 ------------------------------------------------------------------------------------

function shouldRegister(rec, alreadyLinked) {
  return rec.wraps.length > 0 && !alreadyLinked;
}

function registerWraps(rec, importFailed, error, hasWrap, hasMount, hasDefault) {
  if (importFailed) {
    return { action: 'RefuseImport', code: 'CLIENT_PANEL_IMPORT_FAILED',
      detail: `panel "${rec.key}" failed to import ${rec.url}: ${error}`, mountExport: false };
  }
  if (!hasWrap) {
    return { action: 'RefuseNoExport', code: 'CLIENT_WRAP_NO_EXPORT',
      detail: `panel "${rec.key}" declares wraps but ${rec.url} exports no wrap(ctx) — a rewrite that cannot be used drops the whole panel (its slot is not mounted either)`,
      mountExport: false };
  }
  return { action: 'Register', code: null, detail: null, mountExport: !!(hasMount || hasDefault) };
}

function syncWrapChains(panels, linksOf) {
  const byComponent = new Map();
  let links = 0;
  for (const rec of panels) {
    for (const link of linksOf(rec) || []) {
      if (!byComponent.has(link.component)) byComponent.set(link.component, []);
      byComponent.get(link.component).push(link);
      links++;
    }
  }
  const shaped = {};
  for (const [comp, list] of byComponent) shaped[comp] = list.map((l) => l.key);
  return { byComponent: shaped, links };
}

// ---- 用例 ---------------------------------------------------------------------------------------------------------

const SHOULD_CASES = [
  { wraps: 0, linked: false },
  { wraps: 1, linked: false },
  { wraps: 2, linked: true },
];

const DECIDE_CASES = [
  { importFailed: false, error: '', wrap: true, mount: true, def: false },
  { importFailed: false, error: '', wrap: true, mount: false, def: true },
  { importFailed: false, error: '', wrap: true, mount: false, def: false },
  { importFailed: false, error: '', wrap: false, mount: true, def: true },
  { importFailed: true, error: 'boom', wrap: true, mount: true, def: false },
];

const CHAIN_CASES = [
  { panels: [{ key: 'p/a' }], links: { 'p/a': [['game.bondStrip', 'a']] } },
  { panels: [{ key: 'p/a' }, { key: 'p/b' }],
    links: { 'p/a': [['game.bondStrip', 'a1'], ['sweep.bonds', 'a2']], 'p/b': [['game.bondStrip', 'b1']] } },
  { panels: [{ key: 'p/a' }, { key: 'p/b' }, { key: 'p/c' }], links: { 'p/b': [['game.hud.topBar', 'b']] } },
  { panels: [{ key: 'p/a' }], links: {} },
  { panels: [], links: { 'p/a': [['game.bondStrip', 'a']] } },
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

const shouldOut = SHOULD_CASES.map((c) => shouldRegister({ wraps: Array(c.wraps).fill({}) }, c.linked));

const decideOut = DECIDE_CASES.map((c) =>
  registerWraps({ key: 'p/a', url: '/w/a.js' }, c.importFailed, c.error, c.wrap, c.mount, c.def));

const chainOut = CHAIN_CASES.map((c) => syncWrapChains(c.panels, (rec) =>
  (c.links[rec.key] || []).map(([component, key]) => ({ component, key }))));

const out = { should: shouldOut, decide: decideOut, chains: chainOut };
const spec = { shouldCases: SHOULD_CASES, decideCases: DECIDE_CASES, chainCases: CHAIN_CASES };
const checks = [{ name: 'panelwraps', spec, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
