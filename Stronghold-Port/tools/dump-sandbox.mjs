// tools/dump-sandbox.mjs
//
// shared/plugins/sandbox.js 的纯逻辑面对拍：SANDBOX_LIMITS / localPath / resolveSandboxImport。
// 用法：node tools/dump-sandbox.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'sandbox.dump.json');
const S = await import('../reference/app/shared/plugins/sandbox.js');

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
const attempt = (fn) => {
  try { const v = fn(); return { ok: v === undefined ? null : v }; } catch (e) { return { err: e.message, code: e.code ?? null }; }
};

const constants = canon(S.SANDBOX_LIMITS);

// localPath 没有导出，只能经 resolveSandboxImport 覆盖（下面的用例包含各类非法段与后缀）。
const resolveCases = [
  ['sp:sdk@1', 'plugins/x/main.js'],
  ['sp:sdk@2', 'plugins/x/main.js'],
  ['pkg', 'plugins/x/main.js'],
  ['./b.js', 'a/main.js'],
  ['../b.js', 'a/main.js'],
  ['../../b.js', 'a/main.js'],
  ['./b.js', 'main.js'],
  ['./x/../b.js', 'a/main.js'],
  ['./a/b.js', 'main.js'],
  ['../a.js', 'a/b/main.js'],
  ['.', 'main.js'],
  ['./', 'main.js'],
  ['./b.txt', 'main.js'],
  ['./.b.js', 'main.js'],
  ['./sub/c.mjs', 'main.js'],
  ['/', 'main.js'],
  ['./a/../../b.js', 'a/main.js'],
  ['./' + 'a'.repeat(200) + '.js', 'main.js'],
  ['./b.js', ''],
  ['../b.js', ''],
];
const resolves = resolveCases.map(([specifier, referrer]) => ({
  specifier, referrer, out: canon(attempt(() => S.resolveSandboxImport(specifier, referrer))),
}));

const out = { constants, resolves };
const checks = [{ name: 'sandbox', out: canon(out), spec: out }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(out).length);
