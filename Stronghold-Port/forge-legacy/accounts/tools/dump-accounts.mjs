// tools/dump-accounts.mjs
//
// ui/accounts.js 的 viewOf / storeRows 对拍。
// 用法：node tools/dump-accounts.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/accounts.dump.json');
const AC = readFileSync(resolve(ROOT, 'reference/app/public/js/ui/accounts.js'), 'utf8');
const NC = readFileSync(resolve(ROOT, 'reference/app/shared/namecards.js'), 'utf8');

const grab = (src, name) => {
  const key = 'function ' + name + '(';
  const at = src.indexOf(key);
  if (at < 0) throw new Error('missing ' + name);
  let i = at + key.length - 1, depth = 0;
  for (; i < src.length; i++) {
    if (src[i] === '(') depth++;
    else if (src[i] === ')' && --depth === 0) { i++; break; }
  }
  const open = src.indexOf('{', i);
  let d2 = 0;
  for (let j = open; j < src.length; j++) {
    if (src[j] === '{') d2++;
    else if (src[j] === '}' && --d2 === 0) return src.slice(at, j + 1);
  }
  throw new Error('unbalanced ' + name);
};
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
const line = (src, prefix) => src.split('\n').find((l) => l.startsWith(prefix));

const NAMECARDS_SRC = [
  grabConst(NC, 'NAMECARDS'),
  line(NC, 'export const NAMECARD_IDS').replace('export ', ''),
  'return NAMECARD_IDS;',
].join('\n');
const NAMECARD_IDS = new Function('N_', NAMECARDS_SRC)((s) => s);

const ACX = new Function('NAMECARD_IDS', 'cache', 'notify', [
  grabConst(AC, 'viewOf'), grab(AC, 'storeRows'),
  'return { viewOf, storeRows };',
].join('\n'))(NAMECARD_IDS, null, null);
const makeStore = () => {
  const cache = new Map();
  const noticed = [];
  const fns = new Function('NAMECARD_IDS', 'cache', 'notify', [
    grabConst(AC, 'viewOf'), grab(AC, 'storeRows'),
    'return { viewOf, storeRows };',
  ].join('\n'))(NAMECARD_IDS, cache, (id) => noticed.push(id));
  return { cache, noticed, fns };
};

// ui/accounts.js 的 viewOf / storeRows 对拍。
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

const VIEWS = [
  null, {}, { name: 'A' }, { name: 'A', accountId: 'id1', tag: 3, avatar: 'a.png', namecard: 'nc05' },
  { name: 'A', tag: 1.5 }, { name: 'A', tag: -3, namecard: 'bogus' }, { name: '' }, { name: 5 }, 'x',
  { name: 'A', tag: 12 }, { name: 'A', avatar: '', namecard: 'nc03' }, { name: 'A', tag: '3' },
];
const STORE = [
  { ops: [{ ids: ['p1'], rows: [{ playerId: 'p1', name: 'A', tag: 1 }] }, { ids: ['p1'], rows: [{ playerId: 'p1', name: 'A', tag: 1 }] }] },
  { ops: [{ ids: ['p1', 'p2'], rows: [{ playerId: 'p1', name: 'A' }] }, { ids: ['p1', 'p2'], rows: [{ playerId: 'p1', name: 'A' }, { playerId: 'p2', name: 'B' }] }] },
  { ops: [{ ids: ['p1'], rows: 'x' }, { ids: ['p1'], rows: [] }] },
  { ops: [{ ids: ['p1'], rows: [{ playerId: 'p1', name: 'A' }, { playerId: 'p1', name: 'B' }] }] },
  { ops: [{ ids: ['p1'], rows: [{ playerId: 'p1', name: 'A' }] }, { ids: ['p1'], rows: [] }] },
  { ops: [{ ids: ['p1'], rows: [{ playerId: 3, name: 'C' }] }] },
];
const storeOut = STORE.map((c) => {
  const st = makeStore();
  return c.ops.map((op) => { st.fns.storeRows(op.ids, op.rows); return st.noticed.splice(0); });
});

const checks = [
  { name: 'view', out: canon(VIEWS.map(ACX.viewOf)), spec: { cases: VIEWS } },
  { name: 'store', out: canon(storeOut), spec: { cases: STORE } },
];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks.reduce((n, c) => n + c.out.length, 0));
