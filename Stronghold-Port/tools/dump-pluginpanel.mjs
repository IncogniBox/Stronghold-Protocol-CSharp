// tools/dump-pluginpanel.mjs
//
// ui/pluginPanel.js 的 nextChoice / warningText 对拍（t 用简单插值，APP_VERSION 固定）。
// 用法：node tools/dump-pluginpanel.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/pluginpanel.dump.json');
const SRC = readFileSync(resolve(ROOT, 'reference/app/public/js/ui/pluginPanel.js'), 'utf8');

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

const t = (id, prms) => String(id).replace(/\{(\w+)\}/g, (m, k) => (prms && k in prms ? String(prms[k]) : m));
const PP = new Function('t', 'APP_VERSION', [
  grab('nextChoice'), grab('warningText'),
  'return { nextChoice, warningText };',
].join('\n'))(t, '0.4.0');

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

const CHOICES = [
  { chosen: ['a', 'b', 'auto'], id: 'b', on: true, offered: ['a', 'b'] },
  { chosen: ['a', 'b', 'auto'], id: 'b', on: true, offered: null },
  { chosen: ['a', 'b'], id: 'a', on: false, offered: ['a', 'b'] },
  { chosen: [], id: 'x', on: true, offered: [] },
  { chosen: ['a', 'b'], id: 'c', on: true, offered: ['a'] },
  { chosen: [1, 'a', 2], id: 2, on: true, offered: ['a', 2] },
];
const WARN = [
  { code: 'override', params: { plugins: ['p1', 'p2'], path: 'a/b.png' } },
  { code: 'override', params: { plugins: ['p1'] } },
  { code: 'app', params: { id: 'x', app: '>=0.3 <0.4' } },
  { code: 'app', params: { id: 'c1', app: '>=0.3' } },
  { code: 'other', params: {} },
  {},
  { code: 'override', params: { plugins: 'x' } },
  { code: 'app' },
];
const NAMES = { p1: 'N:p1', p2: 'N:p2', c1: 'N:c1', x: 'N:x' };
const CLASSES = { c1: 'content', x: 'cosmetic' };
const nameOf = (id) => (id in NAMES ? NAMES[id] : 'N:' + id);
const classOf = (id) => CLASSES[id] ?? 'cosmetic';

const choiceOut = CHOICES.map((c) => {
  const offered = c.offered === null ? null : new Set(c.offered);
  return PP.nextChoice(c.chosen, c.id, c.on, offered);
});
const warnOut = WARN.map((w) => PP.warningText(w, nameOf, classOf));

const checks = [
  { name: 'choice', out: canon(choiceOut), spec: { cases: CHOICES } },
  { name: 'warn', out: canon(warnOut), spec: { cases: WARN, names: NAMES, classes: CLASSES } },
];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks.reduce((n, c) => n + c.out.length, 0));
