// tools/dump-compat.mjs
//
// ui/compat.js 的 cloneValue（structuredClone 子集）对拍：纯数据 / 嵌套对象 / 数组 / null。
// 用法：node tools/dump-compat.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/compat.dump.json');
const SRC = readFileSync(resolve(ROOT, 'reference/app/public/js/ui/compat.js'), 'utf8');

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

const cloneValue = new Function(grab('cloneValue') + '\nreturn cloneValue;')();

const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') {
    const buf = new ArrayBuffer(8), f = new Float64Array(buf), u = new BigUint64Array(buf);
    f[0] = v;
    return '0x' + u[0].toString(16).padStart(16, '0');
  }
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (v instanceof Set) return '{"__set":[' + [...v].sort().map((s) => JSON.stringify(s)).join(',') + ']}';
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const CASES = [
  null, 0, 'x', true,
  { a: 1, b: [1, 2, { c: null }] },
  [[1, 2], [], { x: [3, [4]] }],
  { deep: { deeper: { deepest: [{ n: 1.5, s: 'q', b: false }] } } },
  { z: 1, a: 2, m: [null, 'x'] },
];

const checks = [{ name: 'clone', out: canon(CASES.map((v) => cloneValue(v, new Map()))), spec: { cases: CASES } }];
mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', checks[0].out.length);
