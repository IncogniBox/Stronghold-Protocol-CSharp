// tools/dump-matchtesttrace.mjs
//
// server/match/testTrace.js（常量 / testSlice）与 testReplay.js（decodeTestTrace）的对拍。
// 用法：node tools/dump-matchtesttrace.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/matchtesttrace.json');
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });

const T = await import('../reference/app/server/match/testTrace.js');
const R = await import('../reference/app/server/match/testReplay.js');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (typeof v === 'function') return '"fn"';
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const got = {};
const put = (name, value) => { got[name] = canon(value); };
const tryDecode = (entries) => {
  try { return R.decodeTestTrace(entries); } catch (e) { return 'ERR:' + e.message; }
};

put('consts', {
  methods: T.TEST_INPUT_METHODS,
  cap: T.TEST_JOURNAL_CAP,
});

{
  const m = { test: true, _testSliceBudget: null, _testSliceCount: 0 };
  const s = T.testSlice(m);
  const out = [];
  out.push(s.replaying, s.stop());
  s.note(2);
  out.push(m._testSliceCount, s.stop(), s.wall(10, 5), s.wall(3, 5));
  m._testSliceBudget = 3;
  out.push(s.replaying, s.stop());
  s.note(1);
  out.push(m._testSliceCount, s.stop(), s.wall(0, 99));
  m._testSliceBudget = null;
  m._testSliceCount = 0;
  s.note();
  out.push(m._testSliceCount, s.wall(5, 5), s.wall(NaN, 5), s.wall(4, Infinity));
  put('testSlice', out);
  put('testSlice.null', [T.testSlice(null), T.testSlice({ test: false })]);
}

{
  const payload = JSON.stringify({ kind: 'init', x: 1, text: 'a'.repeat(40) });
  const mid = Math.floor(payload.length / 2);
  put('decode.plain', tryDecode([{ kind: 'init', at: 1 }, { kind: 'call', method: 'start' }]));
  put('decode.chunked', tryDecode([
    { kind: 'chunk', id: 1, part: 0, parts: 2, text: payload.slice(0, mid) },
    { kind: 'chunk', id: 1, part: 1, parts: 2, text: payload.slice(mid) },
    { kind: 'timer', at: 5 },
  ]));
  put('decode.incomplete', tryDecode([{ kind: 'chunk', id: 1, part: 0, parts: 2, text: '{}' }]));
  put('decode.outOfOrder', tryDecode([
    { kind: 'chunk', id: 1, part: 1, parts: 2, text: '{}' },
    { kind: 'chunk', id: 1, part: 0, parts: 2, text: '{}' },
  ]));
  put('decode.badParts', tryDecode([
    { kind: 'chunk', id: 1, part: 0, parts: 0, text: '{}' },
  ]));
  put('decode.hugeParts', tryDecode([
    { kind: 'chunk', id: 1, part: 0, parts: 5000, text: '{}' },
  ]));
  put('decode.longText', tryDecode([
    { kind: 'chunk', id: 1, part: 0, parts: 2, text: 'a'.repeat(513) },
  ]));
  put('decode.pendingThenPlain', tryDecode([
    { kind: 'chunk', id: 1, part: 0, parts: 2, text: '{}' },
    { kind: 'init' },
  ]));
  put('decode.missingPart', tryDecode([
    { kind: 'chunk', id: 1, parts: 1, text: '{}' },
  ]));
}

writeFileSync(OUT, JSON.stringify({ items: Object.entries(got).map(([name, want]) => ({ name, want })) }, null, 1));
console.log('matchtesttrace: ' + Object.keys(got).length + ' items -> ' + OUT);
