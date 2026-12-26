// tools/dump-panelflushloop.mjs
//
// ui/extensions.js `flush()` 主循环本体（逐声明：预检 → wraps → hostTargets → 逐宿主挂载）的对拍。
// extensions.js 不能 import，判据按源码逐字抄一份；import / DOM / factory 都是假宿主。
// 用法：node tools/dump-panelflushloop.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/panelflushloop.dump.json');

// ---- 抄自 extensions.js 的判据 ------------------------------------------------------------------------------------

const MOD_PANEL_REPEATABLE = Object.freeze(['screen.game.shopCard', 'screen.diy.card']);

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

const mountKeyOf = (rec, key) => {
  if (!MOD_PANEL_REPEATABLE.includes(rec.slot)) return rec.key;
  return key === null || key === undefined ? rec.key : `${rec.key}#${key}`;
};

const ENV = { serviceWorker: true, cacheStorage: true, webCrypto: false };
const STORE = { session: { preloadRequired: true, preloadReady: false }, me: { name: 'x' } };

// ---- 假宿主 + 循环本体 --------------------------------------------------------------------------------------------

async function runCase(spec) {
  const nodes = new Map();
  const node = (id) => {
    if (!nodes.has(id)) nodes.set(id, { id, isConnected: true, parentNode: null });
    return nodes.get(id);
  };
  const link = (id, connected, parentId) => {
    const n = node(id);
    n.isConnected = connected !== false;
    n.parentNode = parentId ? node(parentId) : null;
    return n;
  };

  const blockedPanels = new Set(spec.blockedPanels || []);
  const blocked = new Set(spec.blocked || []);
  const mounted = new Map();
  for (const m of spec.mounted || []) {
    mounted.set(m.mk, {
      rec: { key: m.rec || m.mk }, host: link(m.host, m.connected, m.parent), unmount: null, key: m.key,
    });
  }
  const styled = new Set();
  const refusals = [];
  const notifies = [];
  const ops = [];
  let disposed = false;
  let mountCount = 0;

  const refuse = (code, detail) => refusals.push({ code, detail });
  const registerWraps = (rec) => {
    if ((spec.registerWrapsFail || []).includes(rec.key)) { blockedPanels.add(rec.key); return false; }
    return true;
  };
  const injectStylesOnce = (rec) => {
    if (styled.has(rec.key)) return true;
    if ((spec.stylesFail || []).includes(rec.key)) return false;
    styled.add(rec.key);
    return true;
  };
  const wrapMounts = new Map((spec.wrapOnly || []).map((k) => [k, false]));
  const hostTargets = (rec) => {
    if ((spec.emptyTargets || []).includes(rec.key)) return [];
    return (spec.targets[rec.key] || []).map((t) => ({
      el: link(t.el, t.connected, t.parent), key: t.key,
    }));
  };
  const unmountMount = (mk) => { mounted.delete(mk); };
  const ensureHost = (rec, el, mk) => ((spec.ensureFail || []).includes(mk) ? null : node('div:' + mk));
  const mountOne = (rec, host, mk, key) => {
    mountCount++;
    const entry = mounted.get(mk);
    if (entry) entry.unmount = null;
    if (spec.disposeOnMount === mountCount) disposed = true;
  };

  const panels = spec.panels || [];
  let aborted = false;

  // ---- 以下循环逐行抄自 extensions.js flush() ----------------------------------------------------------------
  for (const rec of panels) {
    if (disposed) { aborted = true; ops.push('abort'); break; }
    if (blockedPanels.has(rec.key)) continue;
    const missing = capabilityIssues(rec.requires, ENV);
    if (missing.length) {
      blockedPanels.add(rec.key);
      refuse('CLIENT_REQUIRES_UNSUPPORTED',
        `panel "${rec.key}" requires ${missing.join(', ')}, which this browser does not provide`);
      notifies.push('{0} 需要浏览器支持 {1}，当前浏览器不支持 —— 这个包的面板不会挂载'
        .replace('{0}', rec.pack).replace('{1}', missing.join(', ')));
      ops.push('precheck-blocked:' + rec.key);
      continue;
    }
    if (rec.gate) {
      const gate = readGate(STORE, rec.gate);
      if (!gate.ok) {
        blockedPanels.add(rec.key);
        refuse('CLIENT_PANEL_GATE_UNKNOWN',
          `panel "${rec.key}" gates on ${JSON.stringify(rec.gate)}, which is not a path of the client store`);
        ops.push('precheck-blocked:' + rec.key);
        continue;
      }
      if (!gate.value) { ops.push('gate-skip:' + rec.key); continue; }
    }
    if (rec.wraps.length) {
      if (!registerWraps(rec)) { ops.push('wrap-blocked:' + rec.key); continue; }
      if (!injectStylesOnce(rec)) { blockedPanels.add(rec.key); ops.push('wrap-styles-blocked:' + rec.key); continue; }
      if (wrapMounts.get(rec.key) === false) { ops.push('wrap-only:' + rec.key); continue; }
    }
    const targets = hostTargets(rec);
    if (!targets.length) { ops.push('no-targets:' + rec.key); continue; }
    if (!injectStylesOnce(rec)) {
      for (const { key } of targets) blocked.add(mountKeyOf(rec, key));
      ops.push('styles-blocked:' + rec.key);
      continue;
    }
    for (const { el, key } of targets) {
      if (disposed) { aborted = true; ops.push('abort'); break; }
      const mk = mountKeyOf(rec, key);
      const had = mounted.get(mk);
      if (had) {
        const hostGone = !had.host || had.host.isConnected === false
          || (el.isConnected === true && had.host.parentNode !== el);
        if (hostGone) {
          unmountMount(mk, had);
          ops.push('unmount:' + mk);
        } else if (MOD_PANEL_REPEATABLE.includes(rec.slot) || had.key === key) {
          ops.push('keep:' + mk);
          continue;
        } else {
          unmountMount(mk, had);
          ops.push('unmount:' + mk);
        }
      }
      if (blocked.has(mk)) { ops.push('blocked-key:' + mk); continue; }
      const host = ensureHost(rec, el, mk);
      if (!host) { ops.push('no-host:' + mk); continue; }
      mounted.set(mk, { rec, host, unmount: null, key });
      ops.push('mount:' + mk);
      mountOne(rec, host, mk, key);
    }
    if (aborted) break;
  }

  return {
    refusals, notifies, ops, aborted,
    blockedPanels: [...blockedPanels].sort(),
    blocked: [...blocked].sort(),
    mounted: [...mounted.keys()].sort(),
  };
}

// ---- 用例 ---------------------------------------------------------------------------------------------------------

const PANEL = (over = {}) => ({
  key: 'p/a', pack: 'p', requires: [], gate: null, wraps: [], slot: 'screen.game.hud', ...over,
});

const CASES = [
  { name: 'straight', panels: [PANEL()], targets: { 'p/a': [{ key: 'c1', el: 'e1' }] } },
  { name: 'already-blocked', panels: [PANEL()], blockedPanels: ['p/a'], targets: { 'p/a': [{ key: 'c1', el: 'e1' }] } },
  { name: 'requires-unsupported', panels: [PANEL({ requires: ['webCrypto', 'nope'] })], targets: { 'p/a': [{ key: 'c1', el: 'e1' }] } },
  { name: 'gate-unknown', panels: [PANEL({ gate: 'session.missing' })], targets: { 'p/a': [{ key: 'c1', el: 'e1' }] } },
  { name: 'gate-false', panels: [PANEL({ gate: 'session.preloadReady' })], targets: { 'p/a': [{ key: 'c1', el: 'e1' }] } },
  { name: 'gate-true', panels: [PANEL({ gate: 'me.name' })], targets: { 'p/a': [{ key: 'c1', el: 'e1' }] } },
  { name: 'wrap-fail', panels: [PANEL({ wraps: [{ component: 'x', mode: 'wrap' }] })], targets: { 'p/a': [{ key: 'c1', el: 'e1' }] }, registerWrapsFail: ['p/a'] },
  { name: 'wrap-styles-fail', panels: [PANEL({ wraps: [{ component: 'x', mode: 'wrap' }] })], targets: { 'p/a': [{ key: 'c1', el: 'e1' }] }, stylesFail: ['p/a'] },
  { name: 'wrap-only', panels: [PANEL({ wraps: [{ component: 'x', mode: 'wrap' }] })], targets: { 'p/a': [{ key: 'c1', el: 'e1' }] }, wrapOnly: ['p/a'] },
  { name: 'wrap-proceed', panels: [PANEL({ wraps: [{ component: 'x', mode: 'wrap' }] })], targets: { 'p/a': [{ key: 'c1', el: 'e1' }] } },
  {
    name: 'styles-blocked',
    panels: [PANEL({ slot: 'screen.game.shopCard' })],
    targets: { 'p/a': [{ key: 'c1', el: 'e1' }, { key: 'c2', el: 'e2' }] },
    stylesFail: ['p/a'],
  },
  { name: 'no-targets', panels: [PANEL()], targets: {}, emptyTargets: ['p/a'] },
  {
    name: 'keep',
    panels: [PANEL()],
    targets: { 'p/a': [{ key: 'c1', el: 'e1' }] },
    mounted: [{ mk: 'p/a', key: 'c1', host: 'h1', connected: true, parent: 'e1' }],
  },
  {
    name: 'host-detached',
    panels: [PANEL()],
    targets: { 'p/a': [{ key: 'c1', el: 'e1' }] },
    mounted: [{ mk: 'p/a', key: 'c1', host: 'h1', connected: false, parent: 'e1' }],
  },
  {
    name: 'host-el-swapped',
    panels: [PANEL()],
    targets: { 'p/a': [{ key: 'c1', el: 'e1', connected: true }] },
    mounted: [{ mk: 'p/a', key: 'c1', host: 'h1', connected: true, parent: 'oldContainer' }],
  },
  {
    name: 'host-identity-changed',
    panels: [PANEL()],
    targets: { 'p/a': [{ key: 'c2', el: 'e1' }] },
    mounted: [{ mk: 'p/a', key: 'c1', host: 'h1', connected: true, parent: 'e1' }],
  },
  {
    name: 'mount-key-blocked',
    panels: [PANEL()],
    targets: { 'p/a': [{ key: 'c1', el: 'e1' }] },
    blocked: ['p/a'],
  },
  {
    name: 'ensure-host-fails',
    panels: [PANEL()],
    targets: { 'p/a': [{ key: 'c1', el: 'e1' }] },
    ensureFail: ['p/a'],
  },
  {
    name: 'dispose-between-panels',
    panels: [PANEL(), PANEL({ key: 'p/b' })],
    targets: { 'p/a': [{ key: 'c1', el: 'e1' }], 'p/b': [{ key: 'c1', el: 'e3' }] },
    disposeOnMount: 1,
  },
  {
    name: 'dispose-between-targets',
    panels: [PANEL({ slot: 'screen.game.shopCard' })],
    targets: { 'p/a': [{ key: 'c1', el: 'e1' }, { key: 'c2', el: 'e2' }] },
    disposeOnMount: 1,
  },
  {
    name: 'gate-skips-then-second-panel',
    panels: [PANEL({ gate: 'session.preloadReady' }), PANEL({ key: 'p/b' })],
    targets: { 'p/a': [{ key: 'c1', el: 'e1' }], 'p/b': [{ key: 'c1', el: 'e3' }] },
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

const out = [];
for (const spec of CASES) out.push(await runCase(spec));

const checks = [{ name: 'panelflushloop', spec: { cases: CASES, env: ENV, store: STORE }, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
