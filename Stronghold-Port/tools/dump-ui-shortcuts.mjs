// tools/dump-ui-shortcuts.mjs
//
// public/js/ui/gameLogic/shortcuts.js 的纯逻辑对拍。
// 用法：node tools/dump-ui-shortcuts.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/uishortcuts.dump.json');
const S = await import('../reference/app/public/js/ui/gameLogic/shortcuts.js');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (v instanceof Map) return canon([...v.entries()]);
  if (v instanceof Set) return canon([...v]);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const SANITIZE = [
  null, {}, { refresh: 'KeyG' }, { buy: 'KeyW', refresh: 'KeyR', freeze: 'KeyF', levelUp: 'KeyD', retreat: 'KeyQ', sell: 'KeyX', ready: 'Space' },
  { refresh: 'KeyW', freeze: 'KeyF', levelUp: 'KeyD', retreat: 'KeyQ', sell: 'KeyX', ready: 'Space' },
  { buy: 'KeyQ', refresh: 'KeyR', freeze: 'KeyF', levelUp: 'KeyD', retreat: 'KeyQ', sell: 'KeyX', ready: 'Space' },
  { buy: 5, refresh: 'Escape', freeze: null }, ['KeyW'], 'x',
  { buy: 'KeyG', refresh: 'KeyG', freeze: 'KeyH', levelUp: 'KeyJ', retreat: 'KeyK', sell: 'KeyL', ready: 'KeyM' },
];
const EVENTS = [
  { key: 'r' }, { key: 'R', code: 'KeyR' }, { key: 'ф', code: 'KeyA' }, { key: '?', code: 'KeyR' }, {},
  { key: 'Space', code: 'Space' }, { code: 'KeyX' }, { key: 'x' }, null,
];
const CAPTURE = [
  { key: 'Escape' }, { key: 'Tab' }, { key: 'Shift', code: 'ShiftLeft' }, { key: 'r', repeat: true },
  { key: 'r', ctrlKey: true }, { key: 'r', code: 'KeyR' }, { key: 'F1', code: 'F1' }, { key: ' ', code: 'Space' },
  { key: 'a', code: 'KeyQ' }, { key: 'ф', code: 'KeyQ' }, { code: 'KeyR' }, null,
];
const SHORTCUT = [
  { key: 'Escape' }, { key: 'r', ctrlKey: true }, { key: 'r', target: { tagName: 'input' } },
  { key: 'r', target: { tagName: 'DIV', isContentEditable: true } }, { key: 'r' }, { key: 'r', repeat: true }, null,
  { key: 'r', target: { tagName: 'BUTTON' } },
];
const ENTER = [
  [{ key: 'Enter', target: { closest: (sel) => (sel === '.fwheel__cancel' ? {} : null) } }, true],
  [{ key: 'Enter', target: { closest: (sel) => (sel === '.fwheel__cancel' ? null : {}) } }, true],
  [{ key: 'Enter', target: { closest: () => null } }, true],
  [{ key: 'Enter', target: { closest: () => null } }, false],
  [{ key: 'Escape' }, true],
  [{ key: 'Enter' }, true],
];
const DETAILS = [{ kind: 'piece' }, { kind: 'unit' }, { kind: 'terrain' }, { kind: 'device' }, { kind: 'shop' }, null, {}];
const SUSPEND = [
  null, {}, { spectator: true }, { alive: false }, { watchingOther: true }, { away: true }, { autoplay: true },
  { spectator: false, alive: true }, { spectator: 1 },
];

const outs = {
  actions: S.HOTKEY_ACTIONS,
  defaults: S.DEFAULT_HOTKEYS,
  labels: ['KeyQ', 'Digit1', 'Comma', 'Space', 'Delete', 'Escape', 'Backquote', 5].map((c) => S.hotkeyLabel(c)),
  bindable: ['KeyQ', 'Escape', 'Cancel', 'Comma', '', 5].map((c) => S.isBindableCode(c)),
  sanitize: SANITIZE.map((r) => S.sanitizeHotkeys(r)),
  isDefault: [null, {}, { refresh: 'KeyG' }].map((k) => S.isDefaultHotkeys(k)),
  rebind: [
    S.rebindHotkey(null, 'refresh', 'KeyG'),
    S.rebindHotkey(null, 'refresh', 'KeyQ'),
    S.rebindHotkey(null, 'buy', 'KeyW'),
    S.rebindHotkey(null, 'nope', 'KeyG'),
    S.rebindHotkey(null, 'refresh', 'Escape'),
  ],
  action: EVENTS.map((e) => S.actionForKey(e)),
  actionCustom: EVENTS.map((e) => S.actionForKey(e, { buy: 'KeyA', refresh: 'KeyG', freeze: 'KeyF', levelUp: 'KeyD', retreat: 'KeyQ', sell: 'KeyX', ready: 'Space' })),
  hotkeyOf: EVENTS.map((e) => S.hotkeyOf(e)),
  capture: CAPTURE.map((e) => S.captureHotkey(e)),
  shortcut: SHORTCUT.map((e) => S.shortcutFor(e)),
  swallow: [{ key: ' ' }, { key: 'r' }, { key: 'z' }].map((e) => S.facingSwallows(e)),
  enter: ENTER.map(([e, chosen]) => S.facingEnter(e, chosen)),
  closes: DETAILS.map((d) => S.closesOnFieldPress(d)),
  blocked: [
    S.shortcutBlocked(null), S.shortcutBlocked('buy'), S.shortcutBlocked('buy', { modal: true }),
    S.shortcutBlocked('escape', { drawer: true }), S.shortcutBlocked('buy', { drawer: true }),
  ],
  suspend: SUSPEND.map((s) => S.prepShortcutsSuspended(s)),
};
const checks = [{
  name: 'uishortcuts', out: canon(outs),
  spec: { sanitize: SANITIZE, events: EVENTS, capture: CAPTURE, shortcut: SHORTCUT, details: DETAILS, suspend: SUSPEND },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
