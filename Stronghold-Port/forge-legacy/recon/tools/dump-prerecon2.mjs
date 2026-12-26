// tools/dump-prerecon2.mjs
//
// screens/preRecon.js 的 summaryRows / briefOf 对拍（候选表用 shared/reconModes.js 的源码，gd 用假数据）。
// 用法：node tools/dump-prerecon2.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/prerecon2.dump.json');
const SRC = readFileSync(resolve(ROOT, 'reference/app/public/js/screens/preRecon.js'), 'utf8');
const RECON = readFileSync(resolve(ROOT, 'reference/app/shared/reconModes.js'), 'utf8');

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
const grabConstObject = (src, prefix) => {
  const at = src.indexOf(prefix);
  if (at < 0) throw new Error('missing ' + prefix);
  const open = src.indexOf('{', at);
  let d = 0;
  for (let j = open; j < src.length; j++) {
    if (src[j] === '{') d++;
    else if (src[j] === '}' && --d === 0) {
      const end = src.indexOf(';', j);
      return src.slice(at, end + 1);
    }
  }
  throw new Error('unbalanced ' + prefix);
};
const line = (src, prefix) => src.split('\n').find((l) => l.startsWith(prefix));

const RECON_CONST = new Function([
  grabConstObject(RECON, 'export const RECON_TRIAL_BOSSES').replace('export ', ''),
  line(RECON, 'export const RECON_TRIAL_ROUNDS').replace('export ', ''),
  'return { RECON_TRIAL_BOSSES, RECON_TRIAL_ROUNDS };',
].join('\n'))();

const t = (id, prms) => String(id).replace(/\{(\w+)\}/g, (m, k) => (prms && k in prms ? String(prms[k]) : m));
const API = new Function('t', 'RECON_TRIAL_ROUNDS', 'RECON_TRIAL_BOSSES', 'N_', [
  grabConst('ASSIST_OPTS'), grabConst('LOAD_OPTS'), grab('activeLoadOpts'),
  grab('normalizeChoice'), grab('choiceNames'), grab('summaryRows'), grab('briefOf'),
  'return { summaryRows, briefOf };',
].join('\n'))(t, RECON_CONST.RECON_TRIAL_ROUNDS, RECON_CONST.RECON_TRIAL_BOSSES, (s) => s);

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

const BONDS = { b1: '炎', b2: '雨', b3: '雪', b4: '故事', b5: '禁' };
const ENEMY = {
  enemy_ws_recon_skulsr: { name: '碎骨·重构' },
  enemy_ws_recon_dekght_pair: {},
};
const gd = { bond: (id) => (BONDS[id] ? { name: BONDS[id] } : null), enemy: (k) => ENEMY[k] || null };

const C1 = {
  major: ['b1', 'b2'], minor: ['b3'], story: 'b4',
  bosses: { 4: 'enemy_ws_recon_skulsr', 8: 'enemy_ws_recon_dekght_pair' },
  assist: 'recon_assist_data', load: 'recon_load_equip', ban: 'b5',
};
const CASES = [
  { c: C1, storyVisible: true },
  { c: C1, storyVisible: false },
  { c: {}, storyVisible: true },
  { c: { bosses: { 8: 'x' }, assist: 'nope', load: 'recon_load_data' }, storyVisible: true },
  { c: null, storyVisible: true },
];

const summaryOut = CASES.map((x) => API.summaryRows(x.c, gd, x.storyVisible));
const briefOut = CASES.map((x) => API.briefOf(x.c, gd));

const checks = [
  { name: 'summary', out: canon(summaryOut), spec: { cases: CASES, bonds: BONDS, enemy: ENEMY } },
  { name: 'brief', out: canon(briefOut), spec: { cases: CASES, bonds: BONDS } },
];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks.reduce((n, c) => n + c.out.length, 0));
