// tools/dump-ui-titlehex.mjs
//
// public/js/ui/titleHexagon.js 的纯逻辑对拍（扇区表与裁切多边形）。
// 用法：node tools/dump-ui-titlehex.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/uititlehex.dump.json');
const T = await import('../reference/app/public/js/ui/titleHexagon.js');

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

const COUNTS = [-1, 0, 0.5, 1, 5, 10, 19.9, 20, 40, null, '5', 'abc', true];

const outs = {
  sectors: T.TITLE_HEX_SECTORS,
  clips: COUNTS.map((c) => T.titleSectorClip(c)),
};
const checks = [{ name: 'titlehex', out: canon(outs), spec: { counts: COUNTS } }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
