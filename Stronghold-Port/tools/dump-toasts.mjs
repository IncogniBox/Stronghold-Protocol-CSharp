// tools/dump-toasts.mjs
//
// public/js/ui/toasts.js 的提示栈对拍：合并 ×N、栈上限 4、200ms 离开动画、监听器异常吞掉。
// Date / setTimeout / clearTimeout 用可控桩（clock 为脚本推进的毫秒数）。
// 用法：node tools/dump-toasts.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/toasts.dump.json');
const SRC = readFileSync(resolve(ROOT, 'reference/app/public/js/ui/toasts.js'), 'utf8');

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
const line = (prefix) => SRC.split('\n').find((l) => l.startsWith(prefix));

const MODULE = [
  line('export const TOAST_KINDS').replace('export ', ''),
  line('const MAX_TOASTS'),
  line('const DEFAULT_MS'),
  line('const MERGE_WINDOW_MS'),
  'let seq = 0;',
  'let toasts = [];',
  'const listeners = new Set();',
  'const timers = new Map();',
  line('const emit ='), grab('schedule'), grab('toast'), grab('dismissToast'),
  'return { toast, dismissToast, listeners, snapshot: () => toasts.map((t) => ({ ...t })) };',
].join('\n');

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

let clock = 1000;
let nextTok = 1;
const pending = new Map();   // token → { at, cb, order }
let order = 0;
const setT = (cb, ms) => { const tok = nextTok++; pending.set(tok, { at: clock + ms, cb, order: order++ }); return tok; };
const clearT = (tok) => { pending.delete(tok); };
const advance = (ms) => {
  clock += ms;
  const due = [...pending].filter(([, e]) => e.at <= clock).sort((a, b) => a[1].at - b[1].at || a[1].order - b[1].order);
  for (const [tok, e] of due) { if (!pending.has(tok)) continue; pending.delete(tok); e.cb(); }
};

const ops = [
  { op: 'toast', text: 'a' },
  { op: 'clock', ms: 1200 },
  { op: 'toast', text: 'a' },
  { op: 'toast', text: 'b', kind: 'success' },
  { op: 'toast', text: 'a', kind: 'warn' },
  { op: 'toast', text: 'c' },
  { op: 'toast', text: 'd' },
  { op: 'snap' },
  { op: 'toast', text: '   ' },
  { op: 'toast', text: 'x', kind: 'bogus' },
  { op: 'toast', text: 'L'.repeat(250) },
  { op: 'toast', text: 't1', ttl: 500 },
  { op: 'snap' },
  { op: 'dismiss', id: 6 },
  { op: 'dismiss', id: 6 },
  { op: 'snap' },
  { op: 'advance', ms: 200 },
  { op: 'snap' },
  { op: 'advance', ms: 500 },
  { op: 'snap' },
  { op: 'advance', ms: 200 },
  { op: 'snap' },
  { op: 'advance', ms: 10000 },
  { op: 'advance', ms: 200 },
  { op: 'snap' },
];

const T = new Function('Date', 'setTimeout', 'clearTimeout', MODULE)(
  { now: () => clock }, setT, clearT);
const origError = console.error;
console.error = () => { };
let emits = 0;
T.listeners.add(() => { throw new Error('listener boom'); });
T.listeners.add(() => { emits += 1; });

const returns = [];
const snaps = [];
for (const o of ops) {
  if (o.op === 'toast') returns.push(T.toast(o.text, o.kind, o.ttl === undefined ? {} : { ttl: o.ttl }));
  else if (o.op === 'clock') clock = o.ms;
  else if (o.op === 'advance') advance(o.ms);
  else if (o.op === 'dismiss') T.dismissToast(o.id);
  else if (o.op === 'snap') snaps.push({ toasts: T.snapshot(), emits });
}

const checks = [{ name: 'toasts', out: canon({ returns, snaps }), spec: { ops } }];
console.error = origError;
mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
