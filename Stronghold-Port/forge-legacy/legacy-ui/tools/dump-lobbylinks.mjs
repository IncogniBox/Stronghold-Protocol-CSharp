// tools/dump-lobbylinks.mjs
//
// public/js/screens/lobbyLinks.js 的纯逻辑对拍：DEFAULT_DIFFICULTY 与 parsePlaytestParam 的深链解析。
// 用法：node tools/dump-lobbylinks.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/lobbylinks.dump.json');
const L = await import('../reference/app/public/js/screens/lobbyLinks.js');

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

const SEARCHES = [
  null, undefined, '', '?', '?&', '&&', '?playtest', 'playtest=1', '?playtest=1', '?playtest=',
  '?playtest=0', '?playtest=false', '?playtest=FALSE', '?playtest=%20false%20', '?playtest=true',
  '?playtest=yes', '?playtest=%31', '?playtest=%20', '?playtest=+1+',
  '?playtest=1&difficulty=hard', '?playtest=1&difficulty=ABYSS', '?playtest=1&difficulty=zzz',
  '?playtest=1&difficulty=', '?difficulty=hard', '?playtest=1&playtest=0', '?playtest=0&playtest=1',
  '?playtest=1&difficulty=%68ard', '?playtest=1&difficulty=+hard+', '?playtest=1&difficulty=HaRd',
  '?playtest=1&difficulty=%E7%BB%9D%E5%A2%83', '?playtest=1&difficulty=%E4%BD', '?playtest=%',
  '?playtest=1&difficulty=%zz', '?playtest=1&difficulty=fu%2Bnny',
  '?a=1&playtest=1&difficulty=NORMAL&b=2', '?playtest=1#x', '?playtest=1&difficulty=normal%20',
];

const OUTS = SEARCHES.map((s) => L.parsePlaytestParam(s));

const checks = [{
  name: 'lobbylinks',
  default: L.DEFAULT_DIFFICULTY,
  spec: { searches: SEARCHES.map((s) => (s === undefined ? null : s)) },
  out: canon(OUTS),
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(OUTS).length);
