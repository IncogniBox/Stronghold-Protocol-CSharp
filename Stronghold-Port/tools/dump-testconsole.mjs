// tools/dump-testconsole.mjs
//
// public/js/ui/testConsole.js 里的三个**私有**助手（num / shopSlots / ownedTokenIds）的对拍。
// 它们没有 export，所以这里按名字从原文里截出函数源码，再用 data 桩求值（纯逻辑仍取自原文件）。
// 用法：node tools/dump-testconsole.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { resolve, dirname } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/testconsole.dump.json');
const SRC = readFileSync(resolve(ROOT, 'reference/app/public/js/ui/testConsole.js'), 'utf8');

const grab = (name) => {
  const key = 'function ' + name + '(';
  const at = SRC.indexOf(key);
  if (at < 0) throw new Error('missing ' + name);
  const open = SRC.indexOf('{', at + key.length);
  let depth = 0;
  for (let i = open; i < SRC.length; i++) {
    if (SRC[i] === '{') depth++;
    else if (SRC[i] === '}' && --depth === 0) return SRC.slice(at, i + 1);
  }
  throw new Error('unbalanced ' + name);
};

const TABLES = {
  chess: {
    A: { tokens: ['t1', 't2', 't3', 7] },
    B: { tokens: ['t2', 't4'] },
    C: {},
    D: { tokens: 'x' },
  },
  tokens: {
    t1: { kind: 'summon', placeable: true },
    t2: { kind: 'summon', placeable: 'yes' },
    t3: { kind: 'trap', placeable: true },
    t4: { kind: 'summon', placeable: true },
    7: { kind: 'summon', placeable: true },
  },
};

const data = { get: (k) => TABLES[k] || {} };
const M = new Function('data',
  [grab('num'), grab('shopSlots'), grab('ownedTokenIds')].join('\n') +
  '\nreturn { num, shopSlots, ownedTokenIds };')(data);

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const NUMS = ['0', '-3', ' 42 ', '', '1.5', 'x', null, 3, true, '-0', '007', '-', '  ', '+5', '  - 5', '9'.repeat(20)];
const SHOPS = ['', ' ', null, 0, false, 'chess:a', 'chess:a, item:b', 'item:c', 'token:a', 'chess:',
  ':a', 'chess:a,,item:b', 'chess : a', 'x:y', 'chess:a: b', 'chess:A,item:B,C'];
const OWNED = [
  [],
  [{ id: 'A' }],
  [{ id: 'A' }, { id: 'B' }, { id: 'A' }],
  [{ id: 'C' }],
  [{ id: 'Z' }],
  [null, { id: 'A' }],
  [{}, { id: 'B' }],
  [{ id: 'D' }, { id: 'A' }],
  [{ id: 'B' }, { id: 'A' }],
];

const outs = {
  num: NUMS.map((v) => M.num(v)),
  shop: SHOPS.map((v) => M.shopSlots(v)),
  owned: OWNED.map((o) => M.ownedTokenIds(o)),
};

const checks = [{
  name: 'testconsole',
  out: canon(outs),
  spec: { nums: NUMS, shops: SHOPS, owned: OWNED, tables: TABLES },
}];

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
