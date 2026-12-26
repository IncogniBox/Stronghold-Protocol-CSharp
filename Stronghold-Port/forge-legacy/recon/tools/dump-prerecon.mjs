// tools/dump-prerecon.mjs
//
// screens/preRecon.js 的纯逻辑对拍：activeLoadOpts / reconProtocolRows / normalizeChoice / choiceNames。
// 用法：node tools/dump-prerecon.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/prerecon.dump.json');
const SRC = readFileSync(resolve(ROOT, 'reference/app/public/js/screens/preRecon.js'), 'utf8');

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

const t = (id, prms) => String(id).replace(/\{(\w+)\}/g, (m, k) => (prms && k in prms ? String(prms[k]) : m));
const API = new Function('t', 'N_', [
  grabConst('ASSIST_OPTS'), grabConst('LOAD_OPTS'), grab('activeLoadOpts'),
  grab('reconProtocolRows'), grab('normalizeChoice'), grab('choiceNames'),
  'return { ASSIST_OPTS, LOAD_OPTS, activeLoadOpts, reconProtocolRows, normalizeChoice, choiceNames };',
].join('\n'))(t, (s) => s);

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

const LOADS = ['recon_load_bond', 'recon_load_data', 'x', null, 5];
const ROWS = [
  { choices: { p1: { assist: 'recon_assist_data', load: 'recon_load_equip' } }, selfId: 'p1' },
  { choices: { p1: { assist: 'recon_assist_data', load: 'recon_load_equip' } }, selfId: null },
  { choices: null, selfId: 'p1' },
  { choices: { p1: null }, selfId: 'p1' },
  { choices: { p1: { assist: 'nope', load: 'nope' } }, selfId: 'p1' },
];
const NORM = [
  null, {},
  { major: ['a', 1, 'b'], minor: 'x', story: 5, bosses: { '4': 'k', x: 'y', 5: 'z' }, assist: 1, load: 'l', ban: '' },
  { bosses: [] },
  { major: 'a', bosses: { '0': 7 } },
];
const NAMES = [
  { choices: [{ id: 'c1', keys: ['k1', 'k2'] }, { id: 'c2', keys: [] }], id: 'c1' },
  { choices: [{ id: 'c1', keys: ['k1', 'k3'] }], id: 'c1' },
  { choices: [{ id: 'c1', keys: ['k1'] }], id: 'zzz' },
  { choices: null, id: 'c1' },
];
const ENEMY = { k1: { name: 'A' }, k2: { name: '' }, k3: {} };
const enemyOf = (k) => ENEMY[k] || null;

const loadOut = LOADS.map((l) => API.activeLoadOpts(l).map((o) => o.id));
const rowOut = ROWS.map((c) => API.reconProtocolRows(c.choices, c.selfId));
const normOut = NORM.map((c) => API.normalizeChoice(c));
const nameOut = NAMES.map((c) => API.choiceNames(c.choices, c.id, enemyOf));

const checks = [
  { name: 'loads', out: canon(loadOut), spec: { cases: LOADS } },
  { name: 'rows', out: canon(rowOut), spec: { cases: ROWS } },
  { name: 'norm', out: canon(normOut), spec: { cases: NORM } },
  { name: 'names', out: canon(nameOut), spec: { cases: NAMES, enemy: ENEMY } },
];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks.reduce((n, c) => n + c.out.length, 0));
