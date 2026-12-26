// tools/dump-ui-combatmetrics.mjs
//
// public/js/ui/combatMetricsLayout.js 的纯逻辑对拍。
// 用法：node tools/dump-ui-combatmetrics.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/uicombatmetrics.dump.json');
const M = await import('../reference/app/public/js/ui/combatMetricsLayout.js');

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
  { cornerTop: 400, cornerBottom: 444, viewportHeight: 900 },
  { cornerTop: 100, cornerBottom: 144, viewportHeight: 900 },
  { cornerTop: 300, cornerBottom: 344, viewportHeight: 900, rem: 80 },
  { cornerTop: 300, cornerBottom: 900, viewportHeight: 900 },
  { cornerTop: 300, cornerBottom: 344, viewportHeight: 900, viewportTop: 50, safeTop: 30, safeBottom: 20 },
  { cornerTop: 50, cornerBottom: 94, viewportHeight: 900, rem: 0 },
  { cornerTop: 300, cornerBottom: 344, viewportHeight: 200, viewportTop: 100, safeTop: 100, safeBottom: 50 },
];
const outs = { cases: CASES.map((c) => M.combatMetricsLayout(c)) };
const checks = [{ name: 'uicombatmetrics', out: canon(outs), spec: { cases: CASES } }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
