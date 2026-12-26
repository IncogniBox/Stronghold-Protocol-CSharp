// tools/dump-panelmounts.mjs
//
// ui/extensions.js 的挂载元素生命周期对拍：ensureHost / unmountMount / 宿主脱离与换身份的判定。
// extensions.js 不能 import，判据按源码逐字抄一份；DOM 用记录属性的假元素。
// 用法：node tools/dump-panelmounts.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/panelmounts.dump.json');

// ---- 抄自 extensions.js 的判据 ------------------------------------------------------------------------------------

function ensureHost(rec, container, mk, createElement, hosts) {
  const had = hosts.get(mk);
  if (had) return had;
  const el = createElement('div');
  if (!el) return null;
  el.className = 'mod-panel';
  if (typeof el.setAttribute === 'function') el.setAttribute('data-mod-panel', mk);
  container.appendChild(el);
  hosts.set(mk, el);
  return el;
}

function unmountMount(mk, entry, hosts, mounted, logError) {
  try { if (typeof entry?.unmount === 'function') entry.unmount(); }
  catch (err) { logError(mk, err); }
  const el = entry && entry.host;
  if (el) { if (typeof el.remove === 'function') el.remove(); else el.parentNode?.removeChild?.(el); }
  hosts.delete(mk);
  mounted.delete(mk);
}

function decideHost(had, el, repeatable, key) {
  if (!had) return 'Mount';
  const hostGone = !had.host || had.host.isConnected === false
    || (el.isConnected === true && had.host.parentNode !== el);
  if (hostGone) return 'Unmount';
  if (repeatable || had.key === key) return 'Keep';
  return 'Unmount';
}

// ---- 用例 ---------------------------------------------------------------------------------------------------------

const fakeEl = (tag, opts = {}) => {
  const el = { tag, attrs: {}, className: null, removed: false, isConnected: opts.connected };
  if (opts.withRemove) el.remove = function () { this.removed = true; };
  if (opts.parentNode !== undefined) el.parentNode = opts.parentNode;
  el.setAttribute = function (n, v) { this.attrs[n] = v; };
  return el;
};

const ENSURE_CASES = [
  { exists: false, createNull: false },
  { exists: false, createNull: true },
  { exists: true, createNull: false },
];

const UNMOUNT_CASES = [
  { unmount: 'ok', withRemove: true, hasParent: false },
  { unmount: 'throw', withRemove: true, hasParent: false },
  { unmount: 'none', withRemove: false, hasParent: true },
  { unmount: 'none', withRemove: false, hasParent: false },
  { unmount: 'none', hasHost: false },
];

const DECIDE_CASES = [
  { had: false },
  { had: true, connected: 'true', elConnected: 'true', parent: 'same', repeatable: false, entryKey: 'k', key: 'k' },
  { had: true, connected: 'false', elConnected: 'true', parent: 'same', repeatable: false, entryKey: 'k', key: 'k' },
  { had: true, connected: 'absent', elConnected: 'true', parent: 'same', repeatable: false, entryKey: 'k', key: 'k' },
  { had: true, connected: 'absent', elConnected: 'true', parent: 'other', repeatable: false, entryKey: 'k', key: 'k' },
  { had: true, connected: 'true', elConnected: 'absent', parent: 'same', repeatable: false, entryKey: 'k', key: 'k' },
  { had: true, connected: 'true', elConnected: 'absent', parent: 'same', repeatable: true, entryKey: 'k', key: 'other' },
  { had: true, connected: 'true', elConnected: 'absent', parent: 'same', repeatable: false, entryKey: 'k', key: 'other' },
  { had: true, hostNull: true },
  { had: true, connected: 'absent', elConnected: 'true', parent: 'same', repeatable: false, entryKey: 5, key: 5 },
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

const ensureOut = ENSURE_CASES.map((c) => {
  const hosts = new Map();
  const existing = fakeEl('old');
  if (c.exists) hosts.set('p/a', existing);
  const container = { appendChild: () => {} };
  let created = 0;
  const createElement = (tag) => { created++; return c.createNull ? null : fakeEl(tag); };
  const el = ensureHost({ key: 'p/a' }, container, 'p/a', createElement, hosts);
  return { reused: !!el && el === existing, created, el: el ? { tag: el.tag, className: el.className, attrs: el.attrs } : null,
    hosts: [...hosts.keys()] };
});

const unmountOut = UNMOUNT_CASES.map((c) => {
  const parent = { removeChild: (el) => { el.removed = 'child'; } };
  const el = fakeEl('h', { withRemove: c.withRemove, parentNode: c.hasParent ? parent : undefined });
  const entry = { host: c.hasHost === false ? null : el, unmount: null };
  if (c.unmount === 'ok') entry.unmount = () => { entry.called = true; };
  if (c.unmount === 'throw') entry.unmount = () => { throw new Error('boom'); };
  const hosts = new Map([['p/a', el]]);
  const mounted = new Map([['p/a', entry]]);
  const logged = [];
  unmountMount('p/a', entry, hosts, mounted, (mk, err) => logged.push([mk, 'boom']));
  return {
    called: !!entry.called, removed: el.removed, logged,
    hosts: [...hosts.keys()], mounted: [...mounted.keys()],
  };
});

const decideOut = DECIDE_CASES.map((c) => {
  if (!c.had) return decideHost(null, fakeEl('n'), false, 'k');
  const el = fakeEl('n', { connected: c.elConnected === 'true' ? true : c.elConnected === 'false' ? false : undefined });
  const host = c.hostNull ? null : fakeEl('h', {
    connected: c.connected === 'true' ? true : c.connected === 'false' ? false : undefined,
  });
  if (host && c.parent === 'same') host.parentNode = el;
  if (host && c.parent === 'other') host.parentNode = fakeEl('x');
  return decideHost({ host, key: c.entryKey }, el, c.repeatable, c.key);
});

const out = { ensure: ensureOut, unmount: unmountOut, decide: decideOut };
const spec = { ensureCases: ENSURE_CASES, unmountCases: UNMOUNT_CASES, decideCases: DECIDE_CASES };
const checks = [{ name: 'panelmounts', spec, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
