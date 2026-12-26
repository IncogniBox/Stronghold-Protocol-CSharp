// tools/dump-formnames.mjs
//
// shared/formNames.js 的对拍：第一方形态名快照与 firstPartyFormNames。
// 用法：node tools/dump-formnames.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'formnames.dump.json');
const F = await import('../reference/app/shared/formNames.js');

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
  if (v instanceof Set) return '{' + JSON.stringify('__set') + ':[' + [...v].sort().map(canon).join(',') + ']}';
  if (v instanceof RegExp) return '{' + JSON.stringify('__re') + ':' + canon(v.source + '/' + v.flags) + '}';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const query = [null, '', 'char_1023_ghost2', 'enemy_1116_liprr', 'enemy_1040_bombd', 'nope', 'token_10030_mlyss_wtrman', 5]
  .map((spineId) => ({ spineId, out: F.firstPartyFormNames(spineId) }));

const spec = { FIRST_PARTY_FORM_NAMES: F.FIRST_PARTY_FORM_NAMES, query };
const outs = { FIRST_PARTY_FORM_NAMES: canon(F.FIRST_PARTY_FORM_NAMES), query: canon(query) };
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: [{ name: 'formnames', spec, outs }] }, null, 1));
console.log('wrote', OUT, 'query', query.length, 'outlen', canon(spec).length);
