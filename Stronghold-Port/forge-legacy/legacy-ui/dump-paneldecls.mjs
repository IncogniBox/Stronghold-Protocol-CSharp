// tools/dump-paneldecls.mjs
//
// ui/extensions.js 的声明与门禁纯层对拍：挂载点闭集 / 槽位选择器 / 宿主键 / 只读快照（含整屏快照剥私钥）/
// 头像与昵称清洗 / 能力缺口 / 门禁路径读取 / 挂载排序 / 面板 id 形状。
// extensions.js 本身 import 了 vendor preact 与 store/net，Node 里起不来，所以这里的判据按源码逐字抄一份；
// 它读到的两样真值（APPEARANCE_LIMITS / AVATAR_*_RE / NAME_MAX_LEN）直接从 shared 模块 import。
// 用法：node tools/dump-paneldecls.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { APPEARANCE_LIMITS, AVATAR_DATA_RE, AVATAR_PATH_RE } from '../reference/app/shared/protocol.js';
import { NAME_MAX_LEN } from '../reference/app/shared/constants.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/paneldecls.dump.json');

// ---- 抄自 extensions.js 的常量（与 shared/workshop.js 那几张表逐字相同） -------------------------------------------

const MOD_PANEL_SLOTS = [
  'root.overlays', 'root.guide', 'screen.game.aside', 'screen.result.footer',
  'screen.game.shopCard', 'screen.game.bondStrip', 'screen.game.hud', 'screen.game.overlay',
  'screen.loadout.detail', 'screen.loadout.card', 'screen.diy.card', 'screen.room.aside',
  'screen.lobby.aside', 'screen.room.chat', 'screen.title.entry', 'screen.stats.profile',
];
const MOD_PANEL_REPEATABLE = ['screen.game.shopCard', 'screen.diy.card'];
const MOD_SCREEN_ROUTES = ['title', 'lobby', 'room', 'game'];
const MOD_PANEL_PREFIX = '/workshop-panels/';
const MOD_PANEL_REQUIRES = ['serviceWorker', 'cacheStorage', 'webCrypto'];
const MOD_PANEL_CREATED = ['root.overlays', 'root.guide', 'screen.game.aside', 'screen.result.footer'];
const PREFS_MAX_KEY = 64;
const PREFS_MAX_VALUE = 512;
const PANEL_SEND_TYPES = ['room.appearance', 'room.mods', 'room.chat'];
const SLOT_KEY_ATTR = 'data-mod-slot-key';
const THEME_VAR_RE = /^--[A-Za-z0-9_-]{1,64}$/;
const VOICE_CHAR_ID_RE = /^char_[A-Za-z0-9_]{1,64}$/;
const CLIENT_CODES = {
  CLIENT_SESSION_BAD_NAME: 'CLIENT_SESSION_BAD_NAME',
  CLIENT_SESSION_NAME_UNAVAILABLE: 'CLIENT_SESSION_NAME_UNAVAILABLE',
  CLIENT_CLOUD_UNAVAILABLE: 'CLIENT_CLOUD_UNAVAILABLE',
  CLIENT_SESSION_BAD_AVATAR: 'CLIENT_SESSION_BAD_AVATAR',
  CLIENT_SESSION_AVATAR_UNAVAILABLE: 'CLIENT_SESSION_AVATAR_UNAVAILABLE',
};

const slotSelector = (slot) => `[data-mod-slot="${slot}"]`;
const hostKeyOf = (el) => {
  if (!el || typeof el.getAttribute !== 'function') return null;
  const k = el.getAttribute(SLOT_KEY_ATTR);
  return typeof k === 'string' && k ? k : null;
};

const snapshotCache = new WeakMap();
const readonlySnapshot = (value) => {
  if (value === null || typeof value !== 'object') return value;
  const had = snapshotCache.get(value);
  if (had) return had;
  const copy = Array.isArray(value) ? [] : {};
  snapshotCache.set(value, copy);
  if (Array.isArray(value)) for (const item of value) copy.push(readonlySnapshot(item));
  else for (const [k, v] of Object.entries(value)) copy[k] = readonlySnapshot(v);
  return Object.freeze(copy);
};

const SCREEN_PRIVATE_KEYS = new Set(['token', 'accesstoken', 'refreshtoken', 'sessiontoken', 'playertoken',
  'auth', 'authorization', 'password', 'secret', 'credential', 'credentials', 'csrf', 'csrftoken']);
function screenSafeCopy(value, seen = new WeakSet()) {
  if (value === null || typeof value !== 'object') return value;
  if (seen.has(value)) return null;
  seen.add(value);
  const copy = Array.isArray(value) ? [] : {};
  if (Array.isArray(value)) for (const item of value) copy.push(screenSafeCopy(item, seen));
  else {
    for (const [key, item] of Object.entries(value)) {
      const normalized = key.replace(/[-_]/g, '').toLowerCase();
      if (SCREEN_PRIVATE_KEYS.has(normalized)) continue;
      copy[key] = screenSafeCopy(item, seen);
    }
  }
  seen.delete(value);
  return copy;
}
const screenSnapshot = (value) => (value === undefined ? undefined : readonlySnapshot(screenSafeCopy(value)));

const sanitizeModAvatar = (rawSrc) => {
  if (rawSrc === null || rawSrc === undefined || rawSrc === '') return null;
  if (typeof rawSrc !== 'string') return '';
  const src = rawSrc.trim();
  if (!src) return null;
  if (src.length > APPEARANCE_LIMITS.avatar) return '';
  return AVATAR_DATA_RE.test(src) || AVATAR_PATH_RE.test(src) ? src : '';
};

const sanitizeModName = (rawName) => String(rawName ?? '').replace(/[\u0000-\u001f\u007f-\u009f]/g, '').trim().slice(0, NAME_MAX_LEN);

const capabilityIssues = (requires, env) => {
  const out = [];
  for (const name of Array.isArray(requires) ? requires : []) if (!env || !env[name]) out.push(String(name));
  return out;
};

const readGate = (state, path) => {
  if (typeof path !== 'string' || !path) return { ok: false, value: undefined };
  let cur = state;
  for (const seg of path.split('.')) {
    if (cur === null || typeof cur !== 'object' || !Object.hasOwn(cur, seg)) return { ok: false, value: undefined };
    cur = cur[seg];
  }
  return { ok: true, value: cur };
};

const comparePanels = (a, b) => {
  if (a.order !== b.order) return a.order - b.order;
  if (a.pack !== b.pack) return a.pack < b.pack ? -1 : 1;
  if (a.id !== b.id) return a.id < b.id ? -1 : 1;
  return 0;
};
const isPanelId = (v) => typeof v === 'string' && v.length > 0 && v.length <= 64 && !/[\s\u0000-\u001f]/.test(v);

// ---- 用例 ---------------------------------------------------------------------------------------------------------

const ATTRS = (k) => ({ getAttribute: (name) => (name === SLOT_KEY_ATTR ? k : undefined) });

const CAP_REQUIRES = [[], ['serviceWorker'], ['webCrypto', 'cacheStorage'], ['serviceWorker', 'nope'], null, 'serviceWorker', [5]];
const CAP_ENVS = [
  {},
  { serviceWorker: true, cacheStorage: true, webCrypto: true },
  { serviceWorker: false, cacheStorage: 1, webCrypto: 0 },
  null,
];

const GATE_STATES = [
  { session: { preloadRequired: true }, me: { name: '博士', playerId: 'p1' } },
  { arr: [10, 20, 30] },
  { a: null, b: '' },
  { s: 'str' },
];
const GATE_PATHS = ['session.preloadRequired', 'session.missing', 'me.name', 'me.name.length', 'me.playerId',
  'arr.0', 'arr.length', 'arr.9', 'arr.00', 'a.b', '', 's.x', 'me'];

const SNAPS = [
  { a: 1, b: [1, 2, { c: null }] },
  { token: 'x', nested: { authorization: 'y', ok: 1 }, list: [{ password: 'p' }, { csrfToken: 'z' }] },
  { ok: true },
  [1, [2, [3]]],
];

const AVATARS = [null, '', '   ', 'data:image/png;base64,AAAA', 'data:image/svg+xml;base64,AA==',
  'https://example.com/a.png', '/avatars/a.png', '/a b.png', 5, true, undefined, 'x'.repeat(131073)];

const NAMES = [null, undefined, '', '  博士  ', 'a\u0000b', '\ufeff x \ufeff', 'x'.repeat(20), 5, '名字', 'a\u007fb'];

const PANELS = [
  { id: 'b', pack: 'p1', order: 2 },
  { id: 'a', pack: 'p1', order: 2 },
  { id: 'z', pack: 'p0', order: 2 },
  { id: 'q', pack: 'p2', order: 1 },
  { id: 'c', pack: 'p1', order: 10 },
];

const PANEL_IDS = ['abc', 'a', '', 'a b', '中文', 'x'.repeat(65), 5, null, 'a\tb'];

const THEME_VARS = ['--x', '--a-b_1', '', '--', '--' + 'x'.repeat(65), '--a b'];
const VOICE_IDS = ['char_a', 'char_', 'Char_a', 'char_' + 'x'.repeat(65)];

const SELECTORS = ['root.overlays', 'a"b', 'screen.game.shopCard'];
const HOST_KEYS = [null, null, '', 'card_1', '  '];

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

const out = {
  constants: {
    MOD_PANEL_SLOTS, MOD_PANEL_REPEATABLE, MOD_SCREEN_ROUTES, MOD_PANEL_PREFIX, MOD_PANEL_REQUIRES,
    MOD_PANEL_CREATED, PREFS_MAX_KEY, PREFS_MAX_VALUE, PANEL_SEND_TYPES, SLOT_KEY_ATTR,
    CLIENT_CODES,
  },
  selectors: SELECTORS.map(slotSelector),
  hostKeys: HOST_KEYS.map((k) => hostKeyOf(k === null ? null : ATTRS(k))),
  capabilities: CAP_REQUIRES.map((r) => CAP_ENVS.map((e) => capabilityIssues(r, e))),
  gates: GATE_STATES.map((s) => GATE_PATHS.map((p) => readGate(s, p))),
  snapshots: SNAPS.map((s) => screenSnapshot(s)),
  readonly: [SNAPS[0], SNAPS[1]].map((s) => readonlySnapshot(s)),
  avatars: AVATARS.map(sanitizeModAvatar),
  names: NAMES.map(sanitizeModName),
  order: [...PANELS].sort(comparePanels).map((p) => p.id),
  orderPairs: [[PANELS[0], PANELS[1]], [PANELS[0], PANELS[2]], [PANELS[1], PANELS[4]]].map(([a, b]) => comparePanels(a, b)),
  panelIds: PANEL_IDS.map(isPanelId),
  themeVars: THEME_VARS.map((v) => THEME_VAR_RE.test(v)),
  voiceIds: VOICE_IDS.map((v) => VOICE_CHAR_ID_RE.test(v)),
};

const spec = { capRequires: CAP_REQUIRES, capEnvs: CAP_ENVS, gateStates: GATE_STATES, gatePaths: GATE_PATHS,
  snapshots: SNAPS, avatars: AVATARS, names: NAMES, panels: PANELS, panelIds: PANEL_IDS,
  themeVars: THEME_VARS, voiceIds: VOICE_IDS, selectors: SELECTORS, hostKeys: HOST_KEYS };
const checks = [{ name: 'paneldecls', spec, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
