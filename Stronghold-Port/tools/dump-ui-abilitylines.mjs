// tools/dump-ui-abilitylines.mjs
//
// public/js/ui/abilityLines.js 的纯逻辑对拍。
// 用法：node tools/dump-ui-abilitylines.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/uiabilitylines.dump.json');
const A = await import('../reference/app/public/js/ui/abilityLines.js');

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

const CASES = [
  null, [], ['a'], [{ textRaw: 'x' }], [{ text: 'y' }], [{ textRaw: '', text: 'y' }],
  [{ textRaw: 'x', format: 'SILENCE' }], [{ text: 'y', format: 'OTHER' }], [null], [5],
  ['a', { textRaw: 'b', format: 'SILENCE' }], [{ format: 'SILENCE' }],
  [{ textRaw: 0, text: 'fallback' }], [''],
];

const outs = { rows: CASES.map((c) => [false, true].map((s) => A.abilityRows(c, s))) };
const checks = [{ name: 'abilitylines', out: canon(outs), spec: { cases: CASES } }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
