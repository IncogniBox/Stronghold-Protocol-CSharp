// tools/dump-recordsSchema.mjs
//
// shared/plugins/recordsSchema.js 的对拍：四个 schema 常量（纯数据）。
// 用法：node tools/dump-recordsSchema.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/recordsSchema.dump.json');
const R = await import('../reference/app/shared/plugins/recordsSchema.js');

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

const outs = {
  art: R.OPERATOR_ART_SCHEMA,
  origin: R.OPERATOR_ORIGIN_SCHEMA,
  record: R.RECORD_SCHEMA,
  records: R.RECORDS_SCHEMA,
};

const checks = [{ name: 'recordsSchema', out: canon(outs), spec: {} }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
