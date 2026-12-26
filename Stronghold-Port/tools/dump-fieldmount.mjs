// tools/dump-fieldmount.mjs
//
// ui/fieldHost.js 的挂载助手对拍：renderPref / seedAssets / guardView（grab 源码，注入 globalThis / data /
// METHODS / OPTIONAL / console）。guardView 的视图用符号化的假对象，调用与结果同时喂给 C# 侧。
// 用法：node tools/dump-fieldmount.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/fieldmount.dump.json');
const SRC = readFileSync(resolve(ROOT, 'reference/app/public/js/ui/fieldHost.js'), 'utf8');

const grab = (name) => {
  const key = 'function ' + name + '(';
  const at = SRC.indexOf(key);
  if (at < 0) throw new Error('missing ' + name);
  let i = at + key.length - 1, depth = 0;
  for (; i < SRC.length; i++) {
    if (SRC[i] === '(') depth++;
    else if (SRC[i] === ')' && --depth === 0) { i++; break; }
  }
  const open = SRC.indexOf('{', i);
  let d2 = 0;
  for (let j = open; j < SRC.length; j++) {
    if (SRC[j] === '{') d2++;
    else if (SRC[j] === '}' && --d2 === 0) return SRC.slice(at, j + 1);
  }
  throw new Error('unbalanced ' + name);
};
const grabConst = (name) => {
  const at = SRC.indexOf('const ' + name + ' =');
  if (at < 0) throw new Error('missing ' + name);
  let i = at + ('const ' + name + ' =').length, depth = 0;
  for (; i < SRC.length; i++) {
    const ch = SRC[i];
    if (ch === '(' || ch === '{' || ch === '[') depth++;
    else if (ch === ')' || ch === '}' || ch === ']') depth--;
    else if (ch === ';' && depth === 0) break;
  }
  return SRC.slice(at, i + 1);
};

const METHODS = new Function(grabConst('METHODS') + '\nreturn METHODS;')();
const OPTIONAL = new Function(grabConst('OPTIONAL') + '\nreturn OPTIONAL;')();

const renderPref = (search, spRender) => {
  const fn = new Function('globalThis', grab('renderPref') + '\nreturn renderPref;')({
    location: search === null ? null : { search },
    __SP_RENDER__: spRender,
  });
  return fn();
};

const seedAssets = (store, data) => new Function('data',
  grab('seedAssets') + '\nreturn seedAssets;')(data)(store);

const guardView = new Function('console', 'METHODS', 'OPTIONAL', [
  grab('guardView'),
  'return guardView;',
].join('\n'))({ warn: (...a) => guardViewWarns.push(String(a[0])) }, METHODS, OPTIONAL);
let guardViewWarns = [];

const tick = () => new Promise((r) => globalThis.setTimeout(r, 0));

// ---- guardView ----
const RENDER_CASES = [
  ['', null], ['?render=engine', null], ['?render=fallback', null], ['?render=engine&a=1', null],
  ['a=1&render=fallback', null], ['?render=x', null], ['?render=x', 'fallback'], ['', 'fallback'],
  [null, 'engine'], ['?render=ENGINE', null], ['?render=engine+', null], ['?render=%65ngine', null],
  ['?render', null], ['?render=engine&render=fallback', null],
];

const GUARD_CALLS = {
  full: [['setStage', [{ id: 1 }]], ['resize', []], ['on', ['evt', 'fn']], ['pieceScreenRect', [7]],
    ['tileScreen', [1, 2]], ['off', ['evt', 'fn']], ['notWrapped', []]],
  empty: [['setStage', []], ['on', ['x']], ['off', ['a', 'b']]],
  throwing: [['setStage', []], ['setStage', []], ['on', ['e', 'f']], ['resize', []]],
  onNull: [['on', ['e1', 'f1']], ['on', ['e2', 'f2']]],
  onNoOff: [['on', ['e', 'f']]],
  async: [['pushEvents', [{ ev: [] }]], ['pushEvents', []], ['resize', []]],
};

const makeView = (name, st) => {
  if (name === 'full') {
    const v = {};
    for (const m of [...METHODS, ...OPTIONAL]) v[m] = () => m;
    v.pieceScreenRect = () => ({ x: 1, y: 2 });
    v.on = () => () => { st.subInvokes.push('full'); };
    v.off = (...a) => { st.offCalls.push(a.slice(0, 2)); };
    return v;
  }
  if (name === 'empty') return {};
  if (name === 'throwing') {
    return {
      setStage: () => { throw new Error('stage'); },
      on: () => { throw new Error('on'); },
      off: (...a) => { st.offCalls.push(a.slice(0, 2)); },
      resize: () => 'resize',
    };
  }
  if (name === 'onNull') return { on: () => null, off: (...a) => { st.offCalls.push(a.slice(0, 2)); } };
  if (name === 'onNoOff') return { on: () => null };
  if (name === 'async') {
    return {
      pushEvents: () => Promise.reject(new Error('boom')),
      resize: () => Promise.resolve('ok'),
      on: () => () => { st.subInvokes.push('async'); },
    };
  }
  throw new Error('bad view ' + name);
};

const runGuard = async (name) => {
  guardViewWarns = [];
  const st = { offCalls: [], subInvokes: [] };
  const view = makeView(name, st);
  const safe = guardView(view, 'engine');
  const calls = [];
  for (const [method, args] of GUARD_CALLS[name]) {
    if (typeof safe[method] !== 'function') { calls.push({ method, out: 'absent' }); continue; }
    const out = safe[method](...args);
    let kind;
    if (typeof out === 'function') {
      kind = 'unsub';
      try { out(); } catch { /* ignore */ }
    } else if (out && typeof out.then === 'function') kind = 'task';
    else if (out === null || out === undefined) kind = null;
    else kind = out;
    calls.push({ method, out: kind });
  }
  await tick();
  await tick();
  return { kind: safe.kind, rawSame: safe.raw === view, calls, offCalls: st.offCalls, subInvokes: st.subInvokes, warns: guardViewWarns };
};

// ---- seedAssets ----
const SEED_CASES = [
  { store: true, seed: true, local: true, raw: { assets: 'A', local: 'L' }, load: {} },
  { store: true, seed: true, local: true, raw: {}, load: { assets: 'A2', local: 'L2' } },
  { store: true, seed: true, local: true, raw: { assets: '' }, load: { assets: 'A3', local: null } },
  { store: true, seed: true, local: true, raw: {}, load: { assets: 'reject', local: 'L4' } },
  { store: true, seed: false, local: true, raw: {}, load: { local: 'L5' } },
  { store: false, seed: true, local: true, raw: { assets: 'A' }, load: {} },
  { store: true, seed: true, local: true, raw: { assets: 0, local: false }, load: { assets: 'A6' } },
];

const runSeed = async (c) => {
  const seeds = [];
  const loads = [];
  const store = c.store ? {
    seed: c.seed ? (m) => seeds.push(['assets', m]) : undefined,
    seedLocal: c.local ? (m) => seeds.push(['local', m]) : undefined,
  } : null;
  const data = {
    getRaw: (n) => c.raw[n],
    load: (n) => {
      loads.push(n);
      const r = c.load[n];
      return r === 'reject' ? Promise.reject(new Error('x')) : Promise.resolve(r);
    },
  };
  seedAssets(store, data);
  await tick();
  await tick();
  return { seeds, loads };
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

const OUTS = {
  render: RENDER_CASES.map(([search, sp]) => renderPref(search, sp)),
  guards: [],
  seeds: [],
};
for (const name of Object.keys(GUARD_CALLS)) OUTS.guards.push(await runGuard(name));
for (const c of SEED_CASES) OUTS.seeds.push(await runSeed(c));

const checks = [{
  name: 'fieldmount',
  spec: {
    renderCases: RENDER_CASES, guardCalls: GUARD_CALLS, seedCases: SEED_CASES,
  },
  out: canon(OUTS),
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(OUTS).length);
