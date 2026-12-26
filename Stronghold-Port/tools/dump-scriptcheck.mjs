// tools/dump-scriptcheck.mjs
//
// shared/plugins/scriptCheck.js 的对拍：scriptTokens / checkScript / linkScript。
// 用法：node tools/dump-scriptcheck.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/scriptcheck.dump.json');
const S = await import('../reference/app/shared/plugins/scriptCheck.js');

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

const SRC_CASES = [
  '',
  "import { kit } from 'sp:sdk@1';\nconst x = obj?.a ?? b;\n",
  '/* eval */ // Function\nconst s = "eval \'x\'";',
  'const t = `a ${ Math.sin(x) } b`;\ny **= 2;',
  'obj["random"]; Math?.cos(1); Math[ "tan" ](2);',
  'import x from "./local.js";\nexport * from "x";\nexport { a };',
  'import.meta.url; import("y");',
  'a ** b; c?.d; e?.[0];',
  '\u00A0x\u3000y\uFEFFz',
];

const CHECK_CASES = [
  "",
  "import { kit, math } from 'sp:sdk@1';",
  'import sp from "sp:sdk@2";',
  'import sp from "sp:sdk@1"; import sp2 from "sp:sdk@1";',
  'const q = require; eval("1"); process.exit();',
  'Math.random(); Math.sin(1); Math["log"](2); Math?.tan(3);',
  'const x = 2 ** 3; y **= 2;',
  'export * from "x"; export { a } from "y";',
  'export { a }; export const b = 1;',
  'import("x"); import.meta.url;',
  'const s = "eval"; // eval\n/* Function */',
  'a.localeCompare(b); globalThis.x = 1;',
  'import {',
  'export',
];

const LINK_CASES = [
  ["import { kit } from 'sp:sdk@1';", '/sp-sdk.js'],
  ['import a from "sp:sdk@1";\nimport b from "sp:sdk@1";', 'https://x/y.js?v=1'],
  ['import { kit } from "sp:sdk@1";\nconst s = "sp:sdk@1";', '/a"b.js'],
  ['eval("x");', '/sp-sdk.js'],
  ['import x from "./x.js";', '/sp-sdk.js'],
];

const linkOut = LINK_CASES.map(([src, url]) => {
  try { return { ok: S.linkScript(src, url) }; }
  catch (e) { return { err: e.code, message: e.message }; }
});

const outs = {
  tokens: SRC_CASES.map((s) => S.scriptTokens(s)),
  checks: CHECK_CASES.map((s) => S.checkScript(s)),
  links: linkOut,
};

const checks = [{ name: 'scriptcheck', out: canon(outs), spec: {
  sources: SRC_CASES, checks: CHECK_CASES, links: LINK_CASES,
} }];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
