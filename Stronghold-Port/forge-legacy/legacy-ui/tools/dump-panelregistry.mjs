// tools/dump-panelregistry.mjs
//
// createPanelRegistry 的可移植骨架对拍：apply 结果落盘 / mountedKeys / refusals / dispose（整屏 + 逐个 unmount）。
// extensions.js 不能 import，判据按源码逐字抄一份；registry 状态用普通对象模拟。
// 用法：node tools/dump-panelregistry.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/panelregistry.dump.json');

// ---- 抄自 extensions.js 的 apply / dispose 骨架（normalize 同 dump-panelapply.mjs） -------------------------------

const MOD_PANEL_SLOTS = [
  'root.overlays', 'root.guide', 'screen.game.aside', 'screen.result.footer',
  'screen.game.shopCard', 'screen.game.bondStrip', 'screen.game.hud', 'screen.game.overlay',
  'screen.loadout.detail', 'screen.loadout.card', 'screen.diy.card', 'screen.room.aside',
  'screen.lobby.aside', 'screen.room.chat', 'screen.title.entry', 'screen.stats.profile',
];
const MOD_SCREEN_ROUTES = ['title', 'lobby', 'room', 'game'];
const MOD_PANEL_PREFIX = '/workshop-panels/';
const MOD_COMPONENT_IDS = [
  'game.bondStrip', 'game.hud.topBar', 'game.shopCard', 'loadout.detail',
  'lobby.modPicker', 'lobby.modManager', 'room.modManager',
  'briefing.bonds', 'briefing.banned', 'sweep.bonds',
];
const MOD_WRAP_MODES = ['wrap', 'replace'];
const isPanelId = (v) => typeof v === 'string' && v.length > 0 && v.length <= 64 && !/[\s\u0000-\u001f]/.test(v);
const isPlainObj = (v) => !!v && typeof v === 'object' && !Array.isArray(v);

function makeNormalize(rejected) {
  const refuse = (code, detail) => rejected.push({ code, detail });
  return function normalize(raw) {
    if (!isPlainObj(raw)) { refuse('CLIENT_BAD_PANEL', `panel declaration is not an object: ${JSON.stringify(raw)}`); return null; }
    const id = raw.id, pack = raw.pack;
    if (!isPanelId(id)) { refuse('CLIENT_BAD_PANEL_ID', `panel id ${JSON.stringify(id)} is not a usable id`); return null; }
    if (typeof pack !== 'string' || !pack) { refuse('CLIENT_BAD_PANEL_ID', `panel "${id}" has no pack id`); return null; }
    const key = `${pack}/${id}`;
    const isScreen = raw.kind === 'screen';
    if (raw.kind !== undefined && !isScreen) { refuse('CLIENT_BAD_DECL_KIND', `declaration "${key}" has unknown kind ${JSON.stringify(raw.kind)}`); return null; }
    if (isScreen) {
      if (!MOD_SCREEN_ROUTES.includes(raw.route)) { refuse('CLIENT_BAD_SCREEN_ROUTE', `screen "${key}" declares route ${JSON.stringify(raw.route)} — not one of ${MOD_SCREEN_ROUTES.join(', ')}`); return null; }
    } else if (!MOD_PANEL_SLOTS.includes(raw.slot)) {
      refuse('CLIENT_BAD_PANEL_SLOT', `panel "${key}" declares slot ${JSON.stringify(raw.slot)} — not one of ${MOD_PANEL_SLOTS.join(', ')}`); return null;
    }
    const url = typeof raw.url === 'string' ? raw.url : '';
    if (!url.startsWith(MOD_PANEL_PREFIX) || !url.split('?')[0].endsWith('.js')) { refuse('CLIENT_BAD_PANEL_MODULE', `panel "${key}" declares ${JSON.stringify(raw.url)} — only ${MOD_PANEL_PREFIX}<pack>/<module>.js is importable`); return null; }
    if (raw.order !== undefined && !Number.isInteger(raw.order)) { refuse('CLIENT_BAD_PANEL_ORDER', `panel "${key}" declares order ${JSON.stringify(raw.order)} — an integer or nothing`); return null; }
    if (raw.gate !== undefined && raw.gate !== null && (typeof raw.gate !== 'string' || !raw.gate)) { refuse('CLIENT_BAD_PANEL_GATE', `panel "${key}" declares gate ${JSON.stringify(raw.gate)} — a store path or nothing`); return null; }
    if (raw.requires !== undefined && !Array.isArray(raw.requires)) { refuse('CLIENT_UNKNOWN_REQUIRE', `panel "${key}" declares requires ${JSON.stringify(raw.requires)} — a list or nothing`); return null; }
    const styles = [];
    for (const style of Array.isArray(raw.styles) ? raw.styles : []) {
      const u = style && typeof style.url === 'string' ? style.url : '';
      const p = style && typeof style.path === 'string' ? style.path : '';
      if (!u.startsWith(MOD_PANEL_PREFIX) || !u.split('?')[0].endsWith('.css') || !p) { refuse('CLIENT_BAD_PANEL_STYLE', `panel "${key}" declares stylesheet ${JSON.stringify(u)} — only ${MOD_PANEL_PREFIX}<pack>/<file>.css is injectable`); return null; }
      styles.push({ path: p, url: u });
    }
    const wraps = [];
    if (raw.wraps !== undefined) {
      if (!Array.isArray(raw.wraps) || !raw.wraps.length) { refuse('CLIENT_WRAP_BAD_SHAPE', `panel "${key}" declares wraps ${JSON.stringify(raw.wraps)} — a non-empty array of { component, mode }`); return null; }
      if (raw.wraps.length > MOD_COMPONENT_IDS.length) { refuse('CLIENT_WRAP_BAD_SHAPE', `panel "${key}" declares ${raw.wraps.length} wraps — at most ${MOD_COMPONENT_IDS.length} components per panel (one link per component)`); return null; }
      for (const e of raw.wraps) {
        if (!isPlainObj(e) || typeof e.component !== 'string' || !e.component) { refuse('CLIENT_WRAP_BAD_SHAPE', `panel "${key}" declares the wrap ${JSON.stringify(e)} — every entry is { component, mode } and component names an engine component`); return null; }
        if (!MOD_COMPONENT_IDS.includes(e.component)) { refuse('CLIENT_WRAP_UNKNOWN_COMPONENT', `panel "${key}" wraps ${JSON.stringify(e.component)}, which is not an engine component this build renders — one of ${MOD_COMPONENT_IDS.join(', ')}`); return null; }
        if (!MOD_WRAP_MODES.includes(e.mode)) { refuse('CLIENT_WRAP_BAD_MODE', `panel "${key}" wraps "${e.component}" with mode ${JSON.stringify(e.mode)} — "wrap" (compose with the engine's own component) or "replace" (supply the whole subtree)`); return null; }
        if (wraps.some((w) => w.component === e.component)) { refuse('CLIENT_WRAP_BAD_SHAPE', `panel "${key}" wraps "${e.component}" twice — one component, one link (two links would be two wrappers nobody can tell apart)`); return null; }
        wraps.push({ component: e.component, mode: e.mode });
      }
    }
    return { key, id, pack, slot: isScreen ? 'root.overlays' : raw.slot, url,
      ...(isScreen ? { kind: 'screen', screenRoute: raw.route } : {}),
      wraps, order: Number.isInteger(raw.order) ? raw.order : 0,
      gate: typeof raw.gate === 'string' && raw.gate ? raw.gate : null,
      requires: Array.isArray(raw.requires) ? raw.requires.map(String) : [],
      styles, data: Array.isArray(raw.data) ? raw.data.map(String) : [], messages: Array.isArray(raw.messages) ? raw.messages.map(String) : [] };
  };
}

const comparePanels = (a, b) => {
  if (a.order !== b.order) return a.order - b.order;
  if (a.pack !== b.pack) return a.pack < b.pack ? -1 : 1;
  if (a.id !== b.id) return a.id < b.id ? -1 : 1;
  return 0;
};

function apply(state, list) {
  const normalize = makeNormalize(state.rejected);
  if (state.disposed) return { accepted: 0 };
  const incoming = [];
  for (const raw of Array.isArray(list) ? list : []) {
    const rec = normalize(raw);
    if (rec && !incoming.some((p) => p.key === rec.key)) incoming.push(rec);
  }
  const ordered = incoming.sort(comparePanels);
  const panels = ordered.filter((rec) => rec.kind !== 'screen');
  const screens = [];
  const routeOwners = new Map();
  for (const rec of ordered.filter((item) => item.kind === 'screen')) {
    if (routeOwners.has(rec.screenRoute)) {
      state.rejected.push({ code: 'CLIENT_SCREEN_ROUTE_CONFLICT', detail: `screen route "${rec.screenRoute}" is already owned by "${routeOwners.get(rec.screenRoute).key}"; "${rec.key}" lost the deterministic order/pack-id/id tie-break` });
      continue;
    }
    routeOwners.set(rec.screenRoute, rec);
    screens.push(rec);
  }
  state.panels = panels;
  state.screens = screens;
  return { accepted: panels.length + screens.length };
}

function dispose(state) {
  if (state.disposed) return 0;
  if (state.activeScreen) {
    state.activeScreen.closed = true;
    if (typeof state.activeScreen.cleanup === 'function' && !state.activeScreen.cleanupCalled) {
      state.activeScreen.cleanupCalled = true;
      try { state.activeScreen.cleanup(); } catch (err) { state.log.push(['error', err.message]); }
    }
    state.activeScreen.teardown = true;
    state.activeScreen = null;
  }
  state.disposed = true;
  let called = 0;
  for (const [key, entry] of state.mounted) {
    if (typeof entry.unmount !== 'function') continue;
    try { entry.unmount(); called++; } catch (err) { state.log.push(['error', key, err.message]); }
  }
  state.mounted.clear();
  state.screens = [];
  return called;
}

// ---- 用例 ---------------------------------------------------------------------------------------------------------

const BASE = { id: 'a', pack: 'p', slot: 'root.overlays', url: '/workshop-panels/p/a.js' };
const BASE2 = { id: 'b', pack: 'p', slot: 'screen.game.hud', url: '/workshop-panels/p/b.js' };
const SCREEN = { id: 's', pack: 'p', kind: 'screen', route: 'room', url: '/workshop-panels/p/s.js' };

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

const CASES = [
  { applyList: [BASE], mounted: [], active: false },
  { applyList: [BASE, BASE2], mounted: ['p/a:ok', 'p/b:throw'], active: false },
  { applyList: [BASE, SCREEN], mounted: ['p/a:ok'], active: true },
  { applyList: [BASE], mounted: [], active: false, twice: true },
  { applyList: [BASE], mounted: [], active: false, disposedFirst: true },
  { applyList: [-1, { id: '', pack: 'p' }, BASE], mounted: [], active: false },
];

const results = CASES.map((c) => {
  const state = { panels: [], screens: [], mounted: new Map(), rejected: [], disposed: !!c.disposedFirst, activeScreen: null, log: [] };
  if (c.active) {
    state.activeScreen = { cleanup: null, cleanupCalled: false, closed: false, teardown: false };
  }
  const first = apply(state, c.applyList);
  const accepted = first.accepted;
  for (const spec of c.mounted) {
    const [key, mode] = spec.split(':');
    state.mounted.set(key, { unmount: mode === 'ok' ? () => { state.log.push(['unmount', key]); } : () => { throw new Error('boom'); } });
  }
  const called1 = dispose(state);
  const called2 = c.twice ? dispose(state) : null;
  const afterApply = c.disposedFirst ? apply(state, [BASE2]) : null;
  return {
    accepted, panelKeys: state.panels.map((p) => p.key), screenKeys: state.screens.map((s) => s.key),
    mountedKeys: [...state.mounted.keys()].sort(), disposed: state.disposed,
    called1, called2, afterAccepted: afterApply ? afterApply.accepted : null,
    refusals: state.rejected.length, log: state.log,
    activeLeft: state.activeScreen ? 'entry' : null,
  };
});

const checks = [{ name: 'panelregistry', spec: { cases: CASES }, out: canon(results) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
