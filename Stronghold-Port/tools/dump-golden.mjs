// tools/dump-golden.mjs — tools/golden.mjs 场景生成的对拍基线（第 677 批）。
//
//   node tools/dump-golden.mjs
//
// 只取工坊试玩用得到的 `scenariosOf(family)`：每族每个场景一条 check（`{ spec: { family, id }, out }`），
// out 是与其它 dump 相同的规范化文本（数字按 IEEE 位、键排序、undefined 丢键）。
// 输出：reference/parity/golden.dump.json。
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve, join } from 'node:path';
import { pathToFileURL } from 'node:url';

const args = process.argv.slice(2);
const argOf = (name) => {
  const i = args.indexOf(name);
  if (i >= 0) return args[i + 1];
  const eq = args.find((a) => a.startsWith(name + '='));
  return eq ? eq.slice(name.length + 1) : null;
};
const appDir = resolve(argOf('--app') || join('..', 'Stronghold-Protocol-Forge-0.19.1-0.3.0-win-x64', 'app'));
const { scenariosOf } = await import(pathToFileURL(join(appDir, 'tools', 'golden.mjs')).href);

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/golden.dump.json');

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

const checks = [];
for (const family of ['roster', 'bonds', 'standins', 'fields', 'diy']) {
  for (const sc of scenariosOf(family)) checks.push({ spec: { family, id: sc.id }, out: canon(sc) });
}
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('golden: ' + checks.length + ' checks -> ' + OUT);
