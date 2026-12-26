// tools/dump-panelnormalize.mjs
//
// ui/extensions.js 的面板声明复判（`createPanelRegistry` 内的 `normalize`）对拍：每条声明要么规范化成一条记录，
// 要么一条具名拒绝（code + detail）。extensions.js 本身 import 了 vendor preact / store / net，Node 里起不来，
// 所以判据按源码逐字抄一份（与 dump-paneldecls.mjs 同一做法），常量表也逐字抄。
// 用法：node tools/dump-panelnormalize.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/panelnormalize.dump.json');

// ---- 抄自 extensions.js / modComponents.js 的常量 ---------------------------------------------------------------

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

// ---- 抄自 extensions.js 的 normalize --------------------------------------------------------------------------

const rejected = [];
function refuse(code, detail) {
  rejected.push({ code, detail });
}

function normalize(raw) {
  if (!isPlainObj(raw)) { refuse('CLIENT_BAD_PANEL', `panel declaration is not an object: ${JSON.stringify(raw)}`); return null; }
  const id = raw.id;
  const pack = raw.pack;
  if (!isPanelId(id)) { refuse('CLIENT_BAD_PANEL_ID', `panel id ${JSON.stringify(id)} is not a usable id`); return null; }
  if (typeof pack !== 'string' || !pack) { refuse('CLIENT_BAD_PANEL_ID', `panel "${id}" has no pack id`); return null; }
  const key = `${pack}/${id}`;
  const isScreen = raw.kind === 'screen';
  if (raw.kind !== undefined && !isScreen) {
    refuse('CLIENT_BAD_DECL_KIND', `declaration "${key}" has unknown kind ${JSON.stringify(raw.kind)}`);
    return null;
  }
  if (isScreen) {
    if (!MOD_SCREEN_ROUTES.includes(raw.route)) {
      refuse('CLIENT_BAD_SCREEN_ROUTE', `screen "${key}" declares route ${JSON.stringify(raw.route)} — not one of ${MOD_SCREEN_ROUTES.join(', ')}`);
      return null;
    }
  } else if (!MOD_PANEL_SLOTS.includes(raw.slot)) {
    refuse('CLIENT_BAD_PANEL_SLOT', `panel "${key}" declares slot ${JSON.stringify(raw.slot)} — not one of ${MOD_PANEL_SLOTS.join(', ')}`);
    return null;
  }
  const url = typeof raw.url === 'string' ? raw.url : '';
  if (!url.startsWith(MOD_PANEL_PREFIX) || !url.split('?')[0].endsWith('.js')) {
    refuse('CLIENT_BAD_PANEL_MODULE', `panel "${key}" declares ${JSON.stringify(raw.url)} — only ${MOD_PANEL_PREFIX}<pack>/<module>.js is importable`);
    return null;
  }
  if (raw.order !== undefined && !Number.isInteger(raw.order)) {
    refuse('CLIENT_BAD_PANEL_ORDER', `panel "${key}" declares order ${JSON.stringify(raw.order)} — an integer or nothing`);
    return null;
  }
  if (raw.gate !== undefined && raw.gate !== null && (typeof raw.gate !== 'string' || !raw.gate)) {
    refuse('CLIENT_BAD_PANEL_GATE', `panel "${key}" declares gate ${JSON.stringify(raw.gate)} — a store path or nothing`);
    return null;
  }
  if (raw.requires !== undefined && !Array.isArray(raw.requires)) {
    refuse('CLIENT_UNKNOWN_REQUIRE', `panel "${key}" declares requires ${JSON.stringify(raw.requires)} — a list or nothing`);
    return null;
  }
  /** @type {Array<{ path: string, url: string }>} */
  const styles = [];
  for (const style of Array.isArray(raw.styles) ? raw.styles : []) {
    const url = style && typeof style.url === 'string' ? style.url : '';
    const stylePath = style && typeof style.path === 'string' ? style.path : '';
    if (!url.startsWith(MOD_PANEL_PREFIX) || !url.split('?')[0].endsWith('.css') || !stylePath) {
      refuse('CLIENT_BAD_PANEL_STYLE', `panel "${key}" declares stylesheet ${JSON.stringify(url)} — only ${MOD_PANEL_PREFIX}<pack>/<file>.css is injectable`);
      return null;
    }
    styles.push({ path: stylePath, url });
  }
  /** @type {Array<{ component: string, mode: string }>} */
  const wraps = [];
  if (raw.wraps !== undefined) {
    if (!Array.isArray(raw.wraps) || !raw.wraps.length) {
      refuse('CLIENT_WRAP_BAD_SHAPE', `panel "${key}" declares wraps ${JSON.stringify(raw.wraps)} — a non-empty array of { component, mode }`);
      return null;
    }
    if (raw.wraps.length > MOD_COMPONENT_IDS.length) {
      refuse('CLIENT_WRAP_BAD_SHAPE', `panel "${key}" declares ${raw.wraps.length} wraps — at most ${MOD_COMPONENT_IDS.length} components per panel (one link per component)`);
      return null;
    }
    for (const entry of raw.wraps) {
      if (!isPlainObj(entry) || typeof entry.component !== 'string' || !entry.component) {
        refuse('CLIENT_WRAP_BAD_SHAPE', `panel "${key}" declares the wrap ${JSON.stringify(entry)} — every entry is { component, mode } and component names an engine component`);
        return null;
      }
      if (!MOD_COMPONENT_IDS.includes(entry.component)) {
        refuse('CLIENT_WRAP_UNKNOWN_COMPONENT', `panel "${key}" wraps ${JSON.stringify(entry.component)}, which is not an engine component this build renders — one of ${MOD_COMPONENT_IDS.join(', ')}`);
        return null;
      }
      if (!MOD_WRAP_MODES.includes(entry.mode)) {
        refuse('CLIENT_WRAP_BAD_MODE', `panel "${key}" wraps "${entry.component}" with mode ${JSON.stringify(entry.mode)} — "wrap" (compose with the engine's own component) or "replace" (supply the whole subtree)`);
        return null;
      }
      if (wraps.some((w) => w.component === entry.component)) {
        refuse('CLIENT_WRAP_BAD_SHAPE', `panel "${key}" wraps "${entry.component}" twice — one component, one link (two links would be two wrappers nobody can tell apart)`);
        return null;
      }
      wraps.push({ component: entry.component, mode: entry.mode });
    }
  }
  return {
    key, id, pack, slot: isScreen ? 'root.overlays' : raw.slot, url,
    ...(isScreen ? { kind: 'screen', screenRoute: raw.route } : {}),
    wraps,
    order: Number.isInteger(raw.order) ? raw.order : 0,
    gate: typeof raw.gate === 'string' && raw.gate ? raw.gate : null,
    requires: Array.isArray(raw.requires) ? raw.requires.map(String) : [],
    styles,
    data: Array.isArray(raw.data) ? raw.data.map(String) : [],
    messages: Array.isArray(raw.messages) ? raw.messages.map(String) : [],
  };
}

// ---- 用例 ---------------------------------------------------------------------------------------------------------

const BASE = { id: 'a', pack: 'p', slot: 'root.overlays', url: '/workshop-panels/p/a.js' };
const CASES = [
  // 非对象
  null, [], 'x', 5, true,
  // id / pack
  {}, { id: '', pack: 'p' }, { id: 'a b', pack: 'p' }, { id: 'a\tb', pack: 'p' },
  { id: 'x'.repeat(65), pack: 'p' }, { id: 5, pack: 'p' }, { id: 'ok', pack: '' }, { id: 'ok' },
  { id: 'a', pack: 5, slot: 'root.overlays', url: '/workshop-panels/p/a.js' },
  // kind
  { ...BASE, kind: 'widget' }, { ...BASE, kind: null }, { ...BASE, kind: 'screen', route: 'stats' },
  // slot
  { id: 'a', pack: 'p', url: '/workshop-panels/p/a.js' },
  { ...BASE, slot: 'nope' }, { ...BASE, slot: 5 },
  // url
  { ...BASE, url: '/x.js' }, { ...BASE, url: '/workshop-panels/p/a.txt' },
  { ...BASE, url: 5 }, { id: 'a', pack: 'p', slot: 'root.overlays' },
  { ...BASE, url: '/workshop-panels/p/a.js?v=1' },
  // order / gate / requires
  { ...BASE, order: 1.5 }, { ...BASE, order: '2' }, { ...BASE, order: null },
  { ...BASE, gate: '' }, { ...BASE, gate: false }, { ...BASE, gate: 0 },
  { ...BASE, requires: 'x' }, { ...BASE, requires: { a: 1 } },
  // styles
  { ...BASE, styles: [{ url: '/x.css', path: 'a' }] },
  { ...BASE, styles: [{ url: '/workshop-panels/p/a.css', path: '' }] },
  { ...BASE, styles: ['x'] },
  { ...BASE, styles: [{ url: '/workshop-panels/p/a.css', path: 'css/a.css' }] },
  // wraps
  { ...BASE, wraps: 'x' }, { ...BASE, wraps: [] },
  { ...BASE, wraps: Array.from({ length: 11 }, () => ({ component: 'game.bondStrip', mode: 'wrap' })) },
  { ...BASE, wraps: [{}] }, { ...BASE, wraps: ['x'] }, { ...BASE, wraps: [null] },
  { ...BASE, wraps: [{ component: 'nope', mode: 'wrap' }] },
  { ...BASE, wraps: [{ component: 'game.bondStrip', mode: 'nope' }] },
  { ...BASE, wraps: [{ component: 'game.bondStrip', mode: 'wrap' }, { component: 'game.bondStrip', mode: 'replace' }] },
  { ...BASE, wraps: [{ component: 'game.bondStrip', mode: 'wrap' }, { component: 'sweep.bonds', mode: 'replace' }] },
  // 成功
  { id: 'a', pack: 'p', slot: 'root.overlays', url: '/workshop-panels/p/a.js' },
  { id: 'a', pack: 'p', slot: 'screen.game.shopCard', url: '/workshop-panels/p/a.js?x=1', order: 3,
    gate: 'session.preloadRequired', requires: ['serviceWorker', 'x'], data: ['chess', 5], messages: ['chat'] },
  { ...BASE, gate: null, order: 0 },
  { id: 'a', pack: 'p', kind: 'screen', route: 'room', url: '/workshop-panels/p/a.js', order: 2 },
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

const results = CASES.map((raw) => {
  rejected.length = 0;
  const rec = normalize(raw);
  return { rec, refusals: rejected.slice() };
});

const checks = [{ name: 'panelnormalize', spec: { cases: CASES }, out: canon(results) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
