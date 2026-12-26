// tools/dump-namecards.mjs
//
// shared/namecards.js 的对拍：34 个名片主题与 id 清单。
// 用法：node tools/dump-namecards.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'namecards.dump.json');
const N = await import('../reference/app/shared/namecards.js');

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

const spec = { NAMECARDS: N.NAMECARDS, NAMECARD_IDS: N.NAMECARD_IDS };
const outs = { all: canon(spec) };
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: [{ name: 'namecards', spec, outs }] }, null, 1));
console.log('wrote', OUT, 'cards', N.NAMECARDS.length);
