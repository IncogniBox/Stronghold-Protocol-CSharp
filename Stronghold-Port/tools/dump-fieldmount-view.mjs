// tools/dump-fieldmount-view.mjs
//
// ui/fieldHost.js 的 mountFieldView 编排对拍：用 fieldmount-loader.mjs 把它的导入换成可控替身，按场景注入
// 资源模块 / 引擎模块 / 回退视图，并接管全局 setTimeout 以触发 12s 超时。
// 用法：node --experimental-loader ./tools/fieldmount-loader.mjs tools/dump-fieldmount-view.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, join } from 'node:path';
import { pathToFileURL } from 'node:url';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/fieldmount-view.dump.json');
const FIELD_HOST = pathToFileURL(join(process.env.SP_UPSTREAM_040 || resolve(ROOT, 'reference/app'), 'public/js/ui/fieldHost.js')).href;
const SRC = readFileSync(join(process.env.SP_UPSTREAM_040 || resolve(ROOT, 'reference/app'), 'public/js/ui/fieldHost.js'), 'utf8');

const grabConst = (src, name) => {
  const at = src.indexOf('const ' + name + ' =');
  if (at < 0) throw new Error('missing ' + name);
  let i = at + ('const ' + name + ' =').length, depth = 0;
  for (; i < src.length; i++) {
    const ch = src[i];
    if (ch === '(' || ch === '{' || ch === '[') depth++;
    else if (ch === ')' || ch === '}' || ch === ']') depth--;
    else if (ch === ';' && depth === 0) break;
  }
  return src.slice(at, i + 1);
};
const METHODS = new Function(grabConst(SRC, 'METHODS') + '\nreturn METHODS;')();
const OPTIONAL = new Function(grabConst(SRC, 'OPTIONAL') + '\nreturn OPTIONAL;')();

const realSetTimeout = globalThis.setTimeout;

const CASES = [
  { name: 'prefFallback', pref: 'fallback' },
  { name: 'engineOk', assets: true, raw: { assets: 'A' }, dataAssets: 'D' },
  { name: 'engineImportFails', assets: true, raw: { assets: 'A' }, engineMode: 'throw' },
  { name: 'viewMissingMethod', create: 'missing' },
  { name: 'factoryThrows', create: 'throw' },
  { name: 'factoryTimesOut', create: 'never' },
  { name: 'preAborted', abortBefore: true },
  { name: 'assetsImportFails', assetsMode: 'throw', assets: true, raw: { assets: 'A' } },
  { name: 'assetsNotReady', assets: false, raw: { assets: 'A' } },
  { name: 'abortDuringEngineImport', engineMode: 'never', abortDuring: true },
  { name: 'noCreateFieldView', create: 'absent' },
];

const makeView = (kind, missing, disposed) => {
  const v = {};
  for (const m of [...METHODS, ...OPTIONAL]) v[m] = () => m;
  for (const m of missing) delete v[m];
  v.destroy = () => { disposed.push(kind); };
  return v;
};

const runCase = async (c, i) => {
  const warns = [];
  const seeded = [];
  const disposed = [];
  const engineSeesAssets = [];
  const fallbackSeesAssets = [];
  const timers = [];
  let timerId = 0;

  globalThis.__FM__ = {
    caseId: i,
    assetsValue: c.assets === undefined ? null : (c.assets ? {
      ready: () => true,
      seed: (m) => seeded.push(['assets', m]),
      seedLocal: (m) => seeded.push(['local', m]),
    } : {}),
    createValue: c.create === 'absent' ? null : (host, opts) => {
      engineSeesAssets.push(Object.prototype.hasOwnProperty.call(opts, 'assets'));
      if (c.create === 'throw') throw new Error('factory boom');
      if (c.create === 'never') return new Promise(() => {});
      return makeView('engine', c.create === 'missing' ? ['setStage'] : [], disposed);
    },
    createFallback: (host, opts) => {
      fallbackSeesAssets.push(Object.prototype.hasOwnProperty.call(opts, 'assets'));
      return makeView('fallback', [], disposed);
    },
    dataGet: (k) => (k === 'assets' ? (c.dataAssets ?? null) : null),
    dataGetRaw: (k) => (c.raw && c.raw[k]) ?? null,
    dataLoad: (k) => Promise.resolve((c.raw && c.raw[k]) ?? null),
    assetsMode: c.assetsMode,
    engineMode: c.engineMode,
  };
  globalThis.__SP_RENDER__ = c.pref === 'fallback' ? 'fallback' : undefined;
  globalThis.setTimeout = (fn, ms) => { const id = ++timerId; timers.push({ id, fn, ms }); return id; };
  globalThis.clearTimeout = (id) => { const at = timers.findIndex((t) => t.id === id); if (at >= 0) timers.splice(at, 1); };
  const origWarn = console.warn;
  console.warn = (...a) => warns.push(a.map(String).join(' '));

  let out;
  try {
    const mod = await import(FIELD_HOST + '?case=' + i);
    const ac = new AbortController();
    if (c.abortBefore) ac.abort();
    const p = mod.mountFieldView({ id: 'host' }, { signal: ac.signal });
    if (c.abortDuring) {
      await new Promise((r) => realSetTimeout(r, 5));
      ac.abort();
    } else if (c.create === 'never') {
      await new Promise((r) => realSetTimeout(r, 5));
      const t = timers.find((x) => x.ms === 12000);
      if (t) t.fn();
    }
    try {
      const view = await p;
      out = {
        ok: true, kind: view.kind, warns, seeded, disposed,
        engineSeesAssets, fallbackSeesAssets, error: null,
      };
    } catch (err) {
      const code = err?.name ?? null;
      out = {
        ok: false, kind: null, warns, seeded, disposed,
        engineSeesAssets, fallbackSeesAssets,
        error: { code, message: code === 'AbortError' ? null : (err?.message ?? null) },
      };
    }
  } finally {
    console.warn = origWarn;
    globalThis.setTimeout = realSetTimeout;
    delete globalThis.clearTimeout;
    delete globalThis.__SP_RENDER__;
    delete globalThis.__FM__;
  }
  return out;
};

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

const OUTS = [];
for (let i = 0; i < CASES.length; i++) OUTS.push(await runCase(CASES[i], i));

const checks = [{
  name: 'fieldmount-view',
  spec: { cases: CASES },
  out: canon(OUTS),
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(OUTS).length);
