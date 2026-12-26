// tools/dump-serverdata.mjs
//
// server/data.js 的索引读取面对拍：DATA_FILES / UNLOADED_DATA / INDEXED_FILES / lookup / getConfig / getMode。
// data.js 可以直接 import（顶层只做路径常量），所以判据用**真函数**。
// 用法：node tools/dump-serverdata.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { DATA_FILES, UNLOADED_DATA, INDEXED_FILES, lookup, getConfig, getMode } from '../reference/app/server/data.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'serverdata.dump.json');

const DATA = {
  chess: { a: { id: 'a' }, proto: Object.create({ inherited: 1 }) },
  bonds: { b: { id: 'b' }, bad: 5, nil: null, arr: [1, 2] },
  config: { modes: { mode_multi_hard: { id: 'mode_multi_hard' } } },
  enemies: {},
};

// `Object.create` 的对象 JSON 化不了，所以单独标注「继承来的键」用例
const LOOKUPS = [
  { name: 'hit', file: 'chess', id: 'a' },
  { name: 'missing-id', file: 'chess', id: 'nope' },
  { name: 'missing-file', file: 'waves', id: 'a' },
  { name: 'empty-id', file: 'chess', id: '' },
  { name: 'non-string-id', file: 'chess', id: 5 },
  { name: 'value-number', file: 'bonds', id: 'bad' },
  { name: 'value-null', file: 'bonds', id: 'nil' },
  { name: 'value-array', file: 'bonds', id: 'arr' },
  { name: 'inherited-id', file: 'chess', id: 'toString' },
  { name: 'array-file', file: 'chess', id: 'a', dataOverride: { chess: [] } },
];

const MODE_CASES = [
  { name: 'hit', id: 'mode_multi_hard' },
  { name: 'missing', id: 'mode_nope' },
  { name: 'recon', id: 'mode_recon_abyss' },
  { name: 'number', id: 5 },
];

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

const lookupOut = LOOKUPS.map((c) => lookup(c.file, c.id, c.dataOverride || DATA));
const modeOut = MODE_CASES.map((c) => getMode(c.id, DATA));
const tableOut = {
  dataFiles: DATA_FILES,
  unloaded: UNLOADED_DATA,
  indexed: INDEXED_FILES,
  config: getConfig(DATA),
  configMissing: getConfig({}),
};

mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({
  checks: [
    { name: 'serverdata', spec: { lookups: LOOKUPS, modes: MODE_CASES }, out: canon({ lookup: lookupOut, mode: modeOut, tables: tableOut }) },
  ],
}, null, 1));
console.log('wrote', OUT);
