// tools/dump-paneldispose.mjs
//
// ui/extensions.js `dispose()` 后半段（2278–2339 行）的对拍：收挂载 / 清屏之后的收回次序与守卫。
// extensions.js 不能 import，判据按源码逐字抄一份；退订 / 提供者 / 改写链 / store / DOM 观察者都是假宿主。
// 用法：node tools/dump-paneldispose.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/paneldispose.dump.json');

// ---- 抄自 extensions.js `dispose()` 的后半段 ----------------------------------------------------------------

function runCase(spec) {
  const ops = [];
  const errors = [];
  const disposed = { value: spec.disposed === true };
  const state = {
    mounted: new Map(),
    screens: [...(spec.screens || [])],
    hosts: [...(spec.hosts || [])],
    themePrevious: new Map(spec.theme || []),
    channelOffs: (spec.channels || []).map((kind) => {
      if (kind === 'ok') return () => ops.push('channel');
      if (kind === 'throw') return () => { ops.push('channel'); throw new Error('boom'); };
      return 'not-a-function';
    }),
    styleEls: [...(spec.styles || [])],
  };

  for (const m of spec.mounted || []) {
    const key = m.key;
    if (m.kind === 'ok') state.mounted.set(key, { unmount: () => ops.push('unmount:' + key) });
    else if (m.kind === 'throw') state.mounted.set(key, { unmount: () => { ops.push('unmount:' + key); throw new Error('boom'); } });
    else if (m.kind === 'delete') state.mounted.set(key, { unmount: () => { ops.push('unmount:' + key); state.mounted.delete(m.target); } });
    else state.mounted.set(key, {});
  }

  let called = 0;

  // ---- dispose() ----
  if (!disposed.value) {
    disposed.value = true;
    for (const [key, entry] of state.mounted) {
      if (typeof entry.unmount !== 'function') continue;
      try { entry.unmount(); called++; }
      catch (err) { errors.push(key); ops.push('log:' + key); }
    }
    state.mounted.clear();
    state.screens.length = 0;
    if (spec.tail !== false) {
      ops.push('subs');
      ops.push('appearance');
      ops.push('sources');
      for (const el of state.hosts) ops.push('remove:' + el);
      state.hosts.length = 0;
      const root = spec.themeRoot === false ? null : { style: {} };
      for (const [name, before] of state.themePrevious) {
        if (!root || !root.style) break;
        ops.push('theme:' + name + '=' + before);
      }
      state.themePrevious.clear();
      for (const off of state.channelOffs) {
        if (typeof off !== 'function') continue;
        try { off(); } catch (err) { ops.push('log:channel'); }
      }
      state.channelOffs.length = 0;
      ops.push('welcome');
      for (const el of state.styleEls) ops.push('remove:' + el);
      state.styleEls.length = 0;
      ops.push('wraps');
      ops.push('store');
      ops.push('dom');
    }
  }

  return {
    disposed: disposed.value,
    mounted: [...state.mounted.keys()].sort(),
    screens: [...state.screens],
    called,
    theme: [...state.themePrevious.keys()].sort(),
    channels: state.channelOffs.length,
    styles: [...state.styleEls],
    ops,
    errors: errors.sort(),
  };
}

// ---- 用例 ---------------------------------------------------------------------------------------------------------

const CASES = [
  {
    name: 'full',
    mounted: [{ key: 'k1', kind: 'ok' }, { key: 'k2', kind: 'ok' }],
    screens: ['s/a', 's/b'],
    hosts: ['h1', 'h2'],
    theme: [['--accent', '#fff']],
    channels: ['ok', 'throw', 'junk'],
    styles: ['s1'],
  },
  { name: 'already-disposed', disposed: true, mounted: [{ key: 'k1', kind: 'ok' }], screens: ['s/a'] },
  { name: 'no-unmount', mounted: [{ key: 'k1', kind: 'none' }] },
  {
    name: 'unmount-throws',
    mounted: [{ key: 'k1', kind: 'throw' }, { key: 'k2', kind: 'ok' }],
  },
  {
    name: 'unmount-deletes-later',
    mounted: [{ key: 'k1', kind: 'delete', target: 'k2' }, { key: 'k2', kind: 'ok' }, { key: 'k3', kind: 'ok' }],
  },
  { name: 'theme-no-host', theme: [['--accent', '#fff']], themeRoot: false },
  { name: 'theme-remove', theme: [['--accent', '']] },
  { name: 'empty' },
  { name: 'no-tail', mounted: [{ key: 'k1', kind: 'ok' }], tail: false },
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

const out = CASES.map(runCase);
const checks = [{ name: 'paneldispose', spec: { cases: CASES }, out: canon(out) }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
