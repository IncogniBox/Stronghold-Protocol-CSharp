// tools/dump-panelmount.mjs
//
// ui/extensions.js 的挂载计划纯层对拍：hostTargets / mountKeyOf / 选屏 / 换屏判定。
// extensions.js 不能 import，判据按源码逐字抄一份；宿主用带 appendChild 的假元素（tag + key）表示。
// 用法：node tools/dump-panelmount.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/panelmount.dump.json');

// ---- 抄自 extensions.js 的判据 ------------------------------------------------------------------------------------

const MOD_PANEL_CREATED = ['root.overlays', 'root.guide', 'screen.game.aside', 'screen.result.footer'];
const MOD_PANEL_REPEATABLE = ['screen.game.shopCard', 'screen.diy.card'];
const SLOT_KEY_ATTR = 'data-mod-slot-key';

const hostKeyOf = (el) => {
  if (!el || typeof el.getAttribute !== 'function') return null;
  const k = el.getAttribute(SLOT_KEY_ATTR);
  return typeof k === 'string' && k ? k : null;
};

function hostTargets(rec, slotHosts, slotHost) {
  const found = (typeof slotHosts === 'function' ? slotHosts(rec.slot) : null) || [];
  const list = (Array.isArray(found) ? found : []).filter((el) => el && typeof el.appendChild === 'function');
  if (list.length) return list.map((el) => ({ el, key: hostKeyOf(el) }));
  if (!MOD_PANEL_CREATED.includes(rec.slot)) return [];
  const el = slotHost(rec.slot);
  return el && typeof el.appendChild === 'function' ? [{ el, key: null }] : [];
}

function mountKeyOf(rec, key) {
  if (!MOD_PANEL_REPEATABLE.includes(rec.slot)) return rec.key;
  return key === null || key === undefined ? rec.key : `${rec.key}#${key}`;
}

const desiredScreen = (screens, route, blocked) =>
  screens.find((rec) => rec.screenRoute === route && !blocked.has(rec.key)) || null;

const screenNeedsRemount = (activeScreen, desired, route) =>
  !!(activeScreen && (!desired || activeScreen.rec.key !== desired.key || activeScreen.rec.url !== desired.url
    || activeScreen.rec.screenRoute !== route));

// ---- 用例 ---------------------------------------------------------------------------------------------------------

const el = (tag, key, append = true) => ({ tag, key: key === undefined ? null : key,
  getAttribute: (n) => (n === SLOT_KEY_ATTR ? (key === undefined ? null : key) : undefined),
  appendChild: append ? () => {} : undefined });

const HOST_CASES = [
  { slot: 'root.overlays', found: [el('h1', 'k1'), el('h2', null)], created: el('c1', null) },
  { slot: 'root.overlays', found: [], created: el('c1', null) },
  { slot: 'root.overlays', found: [], created: el('c1', null, false) },
  { slot: 'root.overlays', found: [], created: null },
  { slot: 'screen.game.shopCard', found: [el('h1', 'card_1'), el('h2', 'card_2')], created: null },
  { slot: 'screen.game.shopCard', found: [el('h1', 'x', false)], created: null },
  { slot: 'screen.game.hud', found: [], created: el('c1', null) },
  { slot: 'screen.game.hud', found: [el('h1', 'hud')], created: null },
];

const MOUNT_KEY_CASES = [
  ['screen.game.shopCard', 'card_1'], ['screen.game.shopCard', null], ['screen.diy.card', ''],
  ['screen.game.shopCard', 5], ['screen.game.hud', 'card_1'], ['root.overlays', null],
];

const SCREENS = [
  { key: 'p/title', screenRoute: 'title', url: '/w/t.js', id: 'title' },
  { key: 'p/room1', screenRoute: 'room', url: '/w/r1.js', id: 'room1' },
  { key: 'p/room2', screenRoute: 'room', url: '/w/r2.js', id: 'room2' },
  { key: 'p/game', screenRoute: 'game', url: '/w/g.js', id: 'game' },
];

const SCREEN_CASES = [
  { route: 'title', blocked: [], active: null },
  { route: 'room', blocked: [], active: null },
  { route: 'room', blocked: ['p/room1'], active: null },
  { route: 'room', blocked: ['p/room1', 'p/room2'], active: null },
  { route: 'stats', blocked: [], active: null },
  { route: 'room', blocked: [], active: { key: 'p/room1', url: '/w/r1.js', screenRoute: 'room' } },
  { route: 'room', blocked: [], active: { key: 'p/room1', url: '/w/r1-old.js', screenRoute: 'room' } },
  { route: 'game', blocked: [], active: { key: 'p/room1', url: '/w/r1.js', screenRoute: 'room' } },
  { route: 'room', blocked: [], active: { key: 'p/room2', url: '/w/r2.js', screenRoute: 'room' } },
  { route: 'room', blocked: ['p/room1', 'p/room2'], active: { key: 'p/room1', url: '/w/r1.js', screenRoute: 'room' } },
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

const hostOut = HOST_CASES.map((c) => hostTargets({ slot: c.slot },
  () => c.found, () => c.created).map((t) => ({ tag: t.el.tag, key: t.key })));

const mountOut = MOUNT_KEY_CASES.map(([slot, key]) => mountKeyOf({ key: 'p/a', slot }, key));

const screenOut = SCREEN_CASES.map((c) => {
  const desired = desiredScreen(SCREENS, c.route, new Set(c.blocked));
  const active = c.active ? { rec: c.active } : null;
  return {
    desired: desired ? desired.id : null,
    remount: screenNeedsRemount(active, desired, c.route),
  };
});

const out = { hosts: hostOut, mountKeys: mountOut, screens: screenOut };
const spec = {
  hostCases: HOST_CASES.map((c) => ({ slot: c.slot,
    found: c.found.map((e) => ({ tag: e.tag, key: e.key, append: typeof e.appendChild === 'function' })),
    created: c.created ? { tag: c.created.tag, key: c.created.key, append: typeof c.created.appendChild === 'function' } : null })),
  mountKeyCases: MOUNT_KEY_CASES,
  screens: SCREENS,
  screenCases: SCREEN_CASES,
};
const checks = [{ name: 'panelmount', spec, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
