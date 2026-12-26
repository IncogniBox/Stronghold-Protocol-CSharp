// tools/dump-panelflush.mjs
//
// ui/extensions.js 的 flush 主循环判据对拍：面板级预检（requires / gate）与 mountOne 的模块 / factory 判定。
// extensions.js 不能 import，判据按源码逐字抄一份；readGate 以假 store 注入。
// 用法：node tools/dump-panelflush.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/panelflush.dump.json');

// ---- 抄自 extensions.js 的判据 ------------------------------------------------------------------------------------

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

const PRECHECK_ENV = { serviceWorker: true, cacheStorage: true, webCrypto: false };
const STORE = { session: { preloadRequired: true, preloadReady: false }, me: { name: 'x' } };

function precheck(rec) {
  const missing = capabilityIssues(rec.requires, PRECHECK_ENV);
  if (missing.length) {
    return { action: 'Blocked', code: 'CLIENT_REQUIRES_UNSUPPORTED',
      detail: `panel "${rec.key}" requires ${missing.join(', ')}, which this browser does not provide`,
      notify: `{0} 需要浏览器支持 {1}，当前浏览器不支持 —— 这个包的面板不会挂载`
        .replace('{0}', rec.pack).replace('{1}', missing.join(', ')) };
  }
  if (rec.gate) {
    const gate = readGate(STORE, rec.gate);
    if (!gate.ok) {
      return { action: 'Blocked', code: 'CLIENT_PANEL_GATE_UNKNOWN',
        detail: `panel "${rec.key}" gates on ${JSON.stringify(rec.gate)}, which is not a path of the client store`,
        notify: null };
    }
    if (!gate.value) return { action: 'SkipForNow', code: null, detail: null, notify: null };
  }
  return { action: 'Proceed', code: null, detail: null, notify: null };
}

function decideMount(rec, importFailed, error, hasMount, hasDefault, appearanceMine, sourcesMine) {
  if (importFailed) {
    return { action: 'RefuseImport', code: 'CLIENT_PANEL_IMPORT_FAILED',
      detail: `panel "${rec.key}" failed to import ${rec.url}: ${error}` };
  }
  const hasFactory = hasMount || hasDefault;
  if (!hasFactory) {
    if (appearanceMine || sourcesMine) return { action: 'SkipNoFactory', code: null, detail: null };
    return { action: 'RefuseNoMount', code: 'CLIENT_PANEL_NO_MOUNT',
      detail: `panel "${rec.key}" (${rec.url}) must export mount(ctx) (or default-export that function)` };
  }
  return { action: 'Mount', code: null, detail: null };
}

// ---- 用例 ---------------------------------------------------------------------------------------------------------

const PRECHECK_CASES = [
  { requires: [], gate: null },
  { requires: ['serviceWorker', 'webCrypto'], gate: null },
  { requires: ['nope', 5], gate: null },
  { requires: 'serviceWorker', gate: null },
  { requires: [], gate: 'session.preloadRequired' },
  { requires: [], gate: 'session.preloadReady' },
  { requires: [], gate: 'session.missing' },
  { requires: [], gate: 5 },
  { requires: [], gate: '' },
  { requires: ['webCrypto'], gate: 'session.missing' },
];

const MOUNT_CASES = [
  { importFailed: false, error: '', mount: true, def: false, appearance: false, sources: false },
  { importFailed: false, error: '', mount: false, def: true, appearance: false, sources: false },
  { importFailed: false, error: '', mount: false, def: false, appearance: true, sources: false },
  { importFailed: false, error: '', mount: false, def: false, appearance: false, sources: true },
  { importFailed: false, error: '', mount: false, def: false, appearance: false, sources: false },
  { importFailed: true, error: 'boom', mount: true, def: false, appearance: false, sources: false },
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

const preOut = PRECHECK_CASES.map((c) => {
  const rec = { key: 'p/a', pack: 'p', requires: c.requires, gate: c.gate };
  return precheck(rec);
});

const mountOut = MOUNT_CASES.map((c) => decideMount({ key: 'p/a', url: '/w/a.js' },
  c.importFailed, c.error, c.mount, c.def, c.appearance, c.sources));

const out = { precheck: preOut, mount: mountOut };
const spec = { precheckCases: PRECHECK_CASES, mountCases: MOUNT_CASES, env: PRECHECK_ENV, store: STORE };
const checks = [{ name: 'panelflush', spec, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
