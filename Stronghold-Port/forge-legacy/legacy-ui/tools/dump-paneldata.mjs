// tools/dump-paneldata.mjs
//
// ui/extensions.js 的 `ctx.data` / `ctx.cloud` 两格门面对拍：表声明的点名拒绝与快照缓存、
// 云配置面的四个出口。extensions.js 不能 import，判据按源码逐字抄一份，数据层与云面以闭包注入。
// 用法：node tools/dump-paneldata.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/paneldata.dump.json');

const CLIENT_CLOUD_UNAVAILABLE = 'CLIENT_CLOUD_UNAVAILABLE';

const readonlySnapshot = (value) => {
  if (value === null || typeof value !== 'object') return value;
  const copy = Array.isArray(value) ? [] : {};
  if (Array.isArray(value)) for (const item of value) copy.push(readonlySnapshot(item));
  else for (const [k, v] of Object.entries(value)) copy[k] = readonlySnapshot(v);
  return Object.freeze(copy);
};

function makeData(refused, rec, dataApi, declarationPath) {
  const dataSnapshots = new Map();
  return {
    get(name) {
      if (typeof name !== 'string' || !name) return null;
      if (!rec.data.includes(name)) {
        refused.push({ code: 'CLIENT_DATA_UNDECLARED', detail: `panel "${rec.key}" reads the data table "${name}" without declaring it — add it to ${declarationPath}["${rec.id}"].data (declared: ${rec.data.join(', ') || 'none'})` });
        return null;
      }
      if (!dataSnapshots.has(name)) {
        let raw = null;
        try { raw = dataApi && typeof dataApi.get === 'function' ? dataApi.get(name) : null; } catch { raw = null; }
        dataSnapshots.set(name, raw === undefined || raw === null ? null : readonlySnapshot(raw));
      }
      return dataSnapshots.get(name);
    },
    tables: () => [...rec.data],
  };
}

function makeCloud(refused, rec, cloudApi) {
  return {
    read() {
      if (!cloudApi || typeof cloudApi.read !== 'function') {
        refused.push({ code: CLIENT_CLOUD_UNAVAILABLE, detail: `panel "${rec.key}" cloud.read() — this page injected no cloud preference surface, so the reading is null instead of invented (main.js passes \`cloud: { read, apply }\`; a Node harness or a minimal host passes nothing)` });
        return null;
      }
      let snap;
      try { snap = cloudApi.read(); } catch (err) {
        refused.push({ code: CLIENT_CLOUD_UNAVAILABLE, detail: `panel "${rec.key}" cloud.read() — the injected cloud preference surface threw: ${err && err.message ? err.message : String(err)} (nothing is invented here)` });
        return null;
      }
      return snap && typeof snap === 'object' ? snap : null;
    },
    apply(patch) {
      if (!cloudApi || typeof cloudApi.apply !== 'function') {
        refused.push({ code: CLIENT_CLOUD_UNAVAILABLE, detail: `panel "${rec.key}" cloud.apply(...) — this page injected no cloud preference surface, so the write is refused by name instead of silently doing nothing` });
        return false;
      }
      try { return cloudApi.apply(patch, { refuse: (code, detail) => refused.push({ code, detail }) }); } catch (err) {
        refused.push({ code: CLIENT_CLOUD_UNAVAILABLE, detail: `panel "${rec.key}" cloud.apply(...) — the injected cloud preference surface threw: ${err && err.message ? err.message : String(err)} (nothing was written by this cell)` });
        return false;
      }
    },
  };
}

// ---- 用例 ---------------------------------------------------------------------------------------------------------

const REC = { key: 'p/a', pack: 'p', id: 'a' };
const DATA_CASES = [
  { declared: [], kind: 'dict', names: ['chess', '', null, 5] },
  { declared: ['chess'], kind: 'dict', names: ['chess', 'chess', 'bond'] },
  { declared: ['chess'], kind: 'null', names: ['chess'] },
  { declared: ['chess'], kind: 'undef', names: ['chess'] },
  { declared: ['chess'], kind: 'throw', names: ['chess'] },
  { declared: ['chess'], kind: 'scalar', names: ['chess'] },
  { declared: ['chess', 'bond'], kind: 'list', names: ['chess', 'bond'] },
  { declared: ['chess'], kind: 'dict', names: ['chess'], screen: true },
];

const READ_CASES = ['ok', 'absent', 'throw', 'null', 'scalar', 'array', 'string'];
const APPLY_CASES = ['ok', 'absent', 'throw', 'false', 'null', 'scalar'];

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

const SHARED = { tables: { chess: { a: 1 } } };
const dataOut = DATA_CASES.map((c) => {
  const refused = [];
  const rec = { ...REC, data: c.declared };
  let api = null;
  if (c.kind !== 'absent') {
    api = { get: () => {
      if (c.kind === 'dict') return { a: 1, nested: { b: [1, 2] } };
      if (c.kind === 'list') return [1, { c: 2 }];
      if (c.kind === 'null') return null;
      if (c.kind === 'undef') return undefined;
      if (c.kind === 'throw') throw new Error('boom');
      return 5;
    } };
  }
  const facade = makeData(refused, rec, api, c.screen ? 'client.screens' : 'client.panels');
  const results = c.names.map((n) => facade.get(n));
  return { results, refused, tables: facade.tables() };
});

const cloudOut = {
  reads: READ_CASES.map((mode) => {
    const refused = [];
    let api = null;
    if (mode !== 'absent') {
      api = { read: () => {
        if (mode === 'ok') return { settings: { a: 1 } };
        if (mode === 'throw') throw new Error('boom');
        if (mode === 'null') return null;
        if (mode === 'scalar') return 5;
        if (mode === 'array') return [1, 2];
        return 'x';
      } };
    }
    const facade = makeCloud(refused, REC, api);
    return { value: facade.read(), refused };
  }),
  applies: APPLY_CASES.map((mode) => {
    const refused = [];
    let api = null;
    if (mode !== 'absent') {
      api = { apply: (patch, deps) => {
        if (mode === 'throw') throw new Error('boom');
        if (mode === 'false') return false;
        if (mode === 'null') return null;
        if (mode === 'scalar') return 5;
        deps.refuse('FROM_APPLY', 'rejected inside');
        return { applied: ['settings'], reload: true, patch };
      } };
    }
    const facade = makeCloud(refused, REC, api);
    return { value: facade.apply({ settings: { a: 1 } }), refused };
  }),
};

const out = { data: dataOut, cloud: cloudOut };
const spec = { dataCases: DATA_CASES, readCases: READ_CASES, applyCases: APPLY_CASES, shared: SHARED };
const checks = [{ name: 'paneldata', spec, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
