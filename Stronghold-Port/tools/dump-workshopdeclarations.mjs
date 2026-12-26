// tools/dump-workshopdeclarations.mjs
//
// server/workshop.js 的声明装配面对拍：loadWorkshopPanels / workshopThemeFor / modDeclarationsFor /
// dropUnavailablePreDispatchPacks。
// workshop.js 顶层要建目录，不能 import；判据按源码逐字抄一份（含 panelModuleIssues 的复判）。
// 用法：node tools/dump-workshopdeclarations.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import path from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/workshopdeclarations.dump.json');

const WORKSHOP_DIR = '/w';
const WORKSHOP_PANEL_PREFIX = '/workshop-panels/';
const byPackId = (a, b) => (a.id < b.id ? -1 : a.id > b.id ? 1 : 0);

// ---- 抄自 server/workshop.js --------------------------------------------------------------------------------------

function panelModuleIssues(pack, packDir, fs) {
  const out = [];
  const client = pack && pack.client;
  const panels = client && Array.isArray(client.panels) ? client.panels : [];
  const screens = client && Array.isArray(client.screens) ? client.screens : [];
  if ((!panels.length && !screens.length) || typeof packDir !== 'string' || !packDir) return out;
  const dir = path.posix.resolve(packDir);
  const fileIssue = (entry, kind, field, rel, ext, what) => {
    const segments = String(rel).split('/');
    const abs = path.posix.join(dir, ...segments);
    const bad = !rel || path.posix.isAbsolute(rel) || !String(rel).endsWith(ext)
      || segments.some((s) => !s || s === '..' || s === '.' || s.startsWith('.'))
      || (abs !== dir && !abs.startsWith(dir + '/'));
    const prefix = kind === 'screen' ? 'client.screens' : 'client.panels';
    const code = kind === 'screen'
      ? (field === 'module' ? 'CLIENT_BAD_SCREEN_MODULE' : 'CLIENT_BAD_SCREEN_STYLE')
      : (field === 'module' ? 'CLIENT_BAD_PANEL_MODULE' : 'CLIENT_BAD_PANEL_STYLE');
    if (bad) {
      return { id: entry.id, code, reason: `${prefix}["${entry.id}"].${field} "${rel}" is not a pack-relative ${ext} file inside the pack (this channel serves ${what}, and only the pack's own)` };
    }
    let isFile = false;
    try { isFile = fs.statSync(abs).isFile(); } catch { /* stays false */ }
    if (!isFile) {
      return { id: entry.id, code, reason: `${prefix}["${entry.id}"].${field} "${rel}" is declared in pack.json but is not a readable file inside the pack` };
    }
    return null;
  };
  const declarations = [
    ...panels.map((entry) => ({ entry, kind: 'panel' })),
    ...screens.map((entry) => ({ entry, kind: 'screen' })),
  ];
  for (const { entry, kind } of declarations) {
    const issue = fileIssue(entry, kind, 'module', entry && typeof entry.module === 'string' ? entry.module : '', '.js', 'code');
    if (issue) { out.push(issue); continue; }
    const styles = entry && Array.isArray(entry.styles) ? entry.styles : [];
    for (const style of styles) {
      const styleIssue = fileIssue(entry, kind, 'styles', typeof style === 'string' ? style : '', '.css', 'a stylesheet');
      if (styleIssue) { out.push(styleIssue); break; }
    }
  }
  return out;
}

function loadWorkshopPanels(loaded, fs, { baseUrl = WORKSHOP_PANEL_PREFIX } = {}) {
  const panels = [];
  const errors = [];
  const base = String(baseUrl).replace(/\/+$/, '');
  for (const pack of ((loaded && loaded.packs) || []).slice().sort(byPackId)) {
    const decl = pack && pack.client;
    const declaredPanels = decl && Array.isArray(decl.panels) ? decl.panels : [];
    const declaredScreens = decl && Array.isArray(decl.screens) ? decl.screens : [];
    const list = [
      ...declaredPanels.map((entry) => ({ entry, kind: 'panel' })),
      ...declaredScreens.map((entry) => ({ entry, kind: 'screen' })),
    ];
    if (!list.length) continue;
    const dir = path.posix.resolve(pack.dir || path.posix.join(WORKSHOP_DIR, pack.id));
    const issues = panelModuleIssues(pack, dir, fs);
    if (issues.length) {
      errors.push({ pack: pack.id, id: issues[0].id, code: issues[0].code, reason: issues[0].reason });
      continue;
    }
    const requires = Object.freeze(Array.isArray(decl.requires) ? [...decl.requires] : []);
    const hash = typeof pack.hash === 'string' ? pack.hash : '';
    for (const { entry: panel, kind } of list) {
      const fileUrl = (rel) => `${base}/${encodeURIComponent(pack.id)}/${rel.split('/').map(encodeURIComponent).join('/')}?v=${hash.slice(0, 12)}`;
      const url = fileUrl(panel.module);
      const styles = (Array.isArray(panel.styles) ? panel.styles : [])
        .map((rel) => ({ path: rel, url: fileUrl(rel) }));
      panels.push({
        id: panel.id, pack: pack.id,
        ...(kind === 'screen' ? { kind: 'screen', route: panel.route, slot: 'root.overlays' } : { slot: panel.slot }),
        module: panel.module,
        order: Number.isInteger(panel.order) ? panel.order : 0,
        gate: typeof panel.gate === 'string' && panel.gate ? panel.gate : null,
        url, hash, requires,
        ...(styles.length ? { styles } : {}),
        ...(Array.isArray(panel.data) && panel.data.length ? { data: [...panel.data] } : {}),
        ...(Array.isArray(panel.messages) && panel.messages.length ? { messages: [...panel.messages] } : {}),
        ...(panel.scope === 'lobby' ? { scope: 'lobby' } : {}),
        ...(Array.isArray(panel.wraps) && panel.wraps.length
          ? { wraps: panel.wraps.map((w) => ({ component: w.component, mode: w.mode })) }
          : {}),
      });
    }
  }
  panels.sort((a, b) => (a.order - b.order)
    || (a.pack < b.pack ? -1 : a.pack > b.pack ? 1 : 0)
    || (a.id < b.id ? -1 : a.id > b.id ? 1 : 0));
  return { panels, errors };
}

function workshopThemeFor(loaded) {
  const errors = [];
  const isPlain = (v) => !!v && typeof v === 'object' && !Array.isArray(v);
  const packs = (loaded && Array.isArray(loaded.packs) ? loaded.packs : [])
    .filter((p) => p && p.client && isPlain(p.client.theme) && isPlain(p.client.theme.vars))
    .slice()
    .sort((a, b) => (String(a.id) < String(b.id) ? -1 : String(a.id) > String(b.id) ? 1 : 0));
  const owners = new Map();
  const vars = {};
  for (const pack of packs) {
    const entries = Object.entries(pack.client.theme.vars).slice().sort(([a], [b]) => (a < b ? -1 : a > b ? 1 : 0));
    for (const [name, value] of entries) {
      const holder = owners.get(name);
      if (holder) {
        errors.push({
          pack: pack.id, name, code: 'CLIENT_THEME_VAR_TAKEN',
          reason: `client.theme.vars["${name}"] is already written by pack "${holder}" — the pack with the smaller id keeps it (DESIGN §28.3); rename the variable, or let "${holder}" drop it`,
        });
        continue;
      }
      owners.set(name, pack.id);
      vars[name] = value;
    }
  }
  return { theme: Object.keys(vars).length ? { vars } : null, errors };
}

const modDeclarationsFor = (loaded, fs, opts) => ({
  panels: loadWorkshopPanels(loaded, fs, opts).panels,
  theme: workshopThemeFor(loaded).theme,
});

function dropUnavailablePreDispatchPacks(loaded, hookErrors) {
  const failing = new Map();
  for (const e of Array.isArray(hookErrors) ? hookErrors : []) {
    if (e && typeof e.pack === 'string' && e.pack && !failing.has(e.pack)) failing.set(e.pack, { code: String(e.code || 'PREDISPATCH_UNAVAILABLE'), reason: String(e.reason || '') });
  }
  const packs = [];
  const removed = [];
  const errors = Array.isArray(loaded && loaded.errors) ? [...loaded.errors] : [];
  for (const p of ((loaded && loaded.packs) || [])) {
    const hit = p && typeof p.id === 'string' ? failing.get(p.id) : null;
    if (!hit) { packs.push(p); continue; }
    removed.push({ pack: p.id, code: hit.code, reason: hit.reason });
    errors.push({ pack: p.id, reason: `${hit.code}: ${hit.reason}` });
  }
  return { packs, removed, errors };
}

// ---- 假文件系统 ----------------------------------------------------------------------------------------------------

const FILES = new Set(['/w/a/mods/a.js', '/w/a/mods/a.css', '/w/b/mods/b.js', '/w/c/custom.js']);
const makeFs = () => ({
  statSync(abs) {
    if (!FILES.has(abs)) throw new Error('ENOENT');
    return { isFile: () => true };
  },
});

// ---- 用例 ---------------------------------------------------------------------------------------------------------

const PACK = (over = {}) => ({ id: 'a', hash: 'abcdef0123456789', client: { panels: [{ id: 'p1', slot: 'root.overlays', module: 'mods/a.js' }] }, ...over });

const PANEL_CASES = [
  { name: 'empty', loaded: {} },
  { name: 'no-client', loaded: { packs: [{ id: 'a' }] } },
  { name: 'minimal', loaded: { packs: [PACK()] } },
  { name: 'screen', loaded: { packs: [{ id: 'a', hash: 'h', client: { screens: [{ id: 's1', route: 'title', module: 'mods/a.js' }] } }] } },
  { name: 'styles', loaded: { packs: [{ id: 'a', hash: 'h', client: { panels: [{ id: 'p1', slot: 'x', module: 'mods/a.js', styles: ['mods/a.css'] }] } }] } },
  {
    name: 'passthrough',
    loaded: { packs: [{ id: 'a', hash: 'h', client: { panels: [{ id: 'p1', slot: 'x', module: 'mods/a.js', data: ['chess'], messages: ['chan'], scope: 'lobby', wraps: [{ component: 'hud', mode: 'wrap' }] }] } }] },
  },
  { name: 'order-and-gate', loaded: { packs: [{ id: 'a', hash: 'h', client: { panels: [{ id: 'p2', slot: 'x', module: 'mods/a.js', order: 2 }, { id: 'p1', slot: 'x', module: 'mods/a.js', order: 1.5, gate: '' }, { id: 'p3', slot: 'x', module: 'mods/a.js', gate: 'session.x' }] } }] } },
  {
    name: 'two-packs-sorted',
    loaded: { packs: [{ id: 'b', hash: 'h', client: { panels: [{ id: 'p', slot: 'x', module: 'mods/b.js', order: 1 }] } }, { id: 'a', hash: 'h', client: { panels: [{ id: 'p', slot: 'x', module: 'mods/a.js', order: 1 }] } }] },
  },
  { name: 'bad-module', loaded: { packs: [{ id: 'a', hash: 'h', client: { panels: [{ id: 'p1', slot: 'x', module: 'mods/nope.js' }] } }] } },
  { name: 'custom-dir', loaded: { packs: [{ id: 'c', dir: '/w/c', hash: 'h', client: { panels: [{ id: 'p1', slot: 'x', module: 'custom.js' }] } }] } },
  { name: 'base-url', loaded: { packs: [PACK()] }, baseUrl: '/p//' },
];

const THEME_CASES = [
  { name: 'none', loaded: {} },
  { name: 'one', loaded: { packs: [{ id: 'a', client: { theme: { vars: { '--a': '#111' } } } }] } },
  {
    name: 'conflict',
    loaded: { packs: [{ id: 'b', client: { theme: { vars: { '--a': '#222' } } } }, { id: 'a', client: { theme: { vars: { '--a': '#111' } } } }] },
  },
  { name: 'empty-vars', loaded: { packs: [{ id: 'a', client: { theme: { vars: {} } } }] } },
  { name: 'bad-theme-shape', loaded: { packs: [{ id: 'a', client: { theme: 'x' } }] } },
  { name: 'vars-not-plain', loaded: { packs: [{ id: 'a', client: { theme: { vars: [] } } }] } },
];

const DROP_CASES = [
  { name: 'no-hooks', loaded: { packs: [{ id: 'a' }, { id: 'b' }] } },
  {
    name: 'removes-one',
    loaded: { packs: [{ id: 'a' }, { id: 'b' }], errors: [{ pack: 'z', reason: 'old' }] },
    hooks: [{ pack: 'b', code: 'PREDISPATCH_BAD_MODULE', reason: 'nope' }],
  },
  {
    name: 'first-code-wins',
    loaded: { packs: [{ id: 'a' }] },
    hooks: [{ pack: 'a', code: 'X', reason: 'first' }, { pack: 'a', code: 'Y', reason: 'second' }],
  },
  {
    name: 'defaults',
    loaded: { packs: [{ id: 'a' }] },
    hooks: [{ pack: 'a' }],
  },
  {
    name: 'ignores-non-string-pack',
    loaded: { packs: [{ id: 'a' }] },
    hooks: [{ pack: 5, code: 'X' }, { pack: '' }],
  },
];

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

const panelsOut = PANEL_CASES.map((c) => loadWorkshopPanels(c.loaded, makeFs(), { baseUrl: c.baseUrl || WORKSHOP_PANEL_PREFIX }));
const themeOut = THEME_CASES.map((c) => workshopThemeFor(c.loaded));
const declsOut = PANEL_CASES.map((c) => modDeclarationsFor(c.loaded, makeFs(), { baseUrl: WORKSHOP_PANEL_PREFIX }));
const dropOut = DROP_CASES.map((c) => dropUnavailablePreDispatchPacks(c.loaded, c.hooks));

mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({
  checks: [
    { name: 'workshoppaneldecls', spec: { cases: PANEL_CASES }, out: canon(panelsOut) },
    { name: 'workshopthemedecls', spec: { cases: THEME_CASES }, out: canon(themeOut) },
    { name: 'workshopmoddecls', spec: { cases: PANEL_CASES }, out: canon(declsOut) },
    { name: 'workshopdropdispatch', spec: { cases: DROP_CASES }, out: canon(dropOut) },
  ],
}, null, 1));
console.log('wrote', OUT);
