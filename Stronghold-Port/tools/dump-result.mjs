// tools/dump-result.mjs
//
// screens/result.js 的纯逻辑对拍：resultBonds / STAT_ROWS / StatRowsOf。
// 用法：node tools/dump-result.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/result.dump.json');
const SRC = readFileSync(resolve(ROOT, 'reference/app/public/js/screens/result.js'), 'utf8');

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
  const key = 'const ' + name + ' =';
  const at = SRC.indexOf(key);
  if (at < 0) throw new Error('missing ' + name);
  let i = at + key.length, depth = 0;
  for (; i < SRC.length; i++) {
    const ch = SRC[i];
    if (ch === '(' || ch === '{' || ch === '[') depth++;
    else if (ch === ')' || ch === '}' || ch === ']') depth--;
    else if (ch === ';' && depth === 0) break;
  }
  return SRC.slice(at, i + 1);
};

const API = new Function('N_', [
  grabConst('STAT_ROWS'), grab('resultBonds'),
  'return { STAT_ROWS, resultBonds };',
].join('\n'))((s) => s);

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

const BONDS_CASES = [
  { bonds: null, recs: {} },
  { bonds: [], recs: {} },
  {
    bonds: [{ bondId: 'a', layers: 3, active: false }, { bondId: 'b', layers: 1, active: true },
      { bondId: 'c', active: true, layers: 0 }, { bondId: 5 }, null, 'x'],
    recs: {},
  },
  { bonds: [{ bondId: 'a', layers: 5, active: false }, { bondId: 'b', layers: 2, active: true }], recs: { a: { noStack: true } } },
  { bonds: [{ bondId: 'a', layers: 5, active: true }, { bondId: 'b', layers: 2, active: true }], recs: { a: { noStack: true } } },
  {
    bonds: [1, 2, 3, 4, 5, 6, 7, 8].map((n) => ({ bondId: 'b' + n, layers: n, active: false })),
    recs: {},
  },
  { bonds: [{ bondId: 'a', layers: 2, active: false }, { bondId: 'b', layers: 2, active: false }], recs: {} },
];
const STAT_CASES = [
  {},
  { dmgDealt: 1, kills: '2', bossDamage: 3 },
  { dmgDealt: 1, kills: 2, bossDamage: 3, activatedLayers: 0, merges: 0, itemsEquipped: 0, gold: 0, perfectRounds: 9 },
  { dmgDealt: 1, kills: 2, bossDamage: 3, activatedLayers: 4, merges: 5, itemsEquipped: 6, gold: 7, perfectRounds: 8, refreshes: 9 },
];

const bondOut = BONDS_CASES.map((c) => API.resultBonds(c.bonds, (id) => c.recs[id] || null));
const statOut = STAT_CASES.map((s) => API.STAT_ROWS.filter(([k]) => Number.isFinite(s[k])).slice(0, 7));

const checks = [
  { name: 'bonds', out: canon(bondOut), spec: { cases: BONDS_CASES } },
  { name: 'statrows', out: canon(statOut), spec: { cases: STAT_CASES, rows: API.STAT_ROWS } },
];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks.reduce((n, c) => n + c.out.length, 0));
