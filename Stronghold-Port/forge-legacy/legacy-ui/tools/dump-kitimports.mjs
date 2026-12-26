// tools/dump-kitimports.mjs
//
// shared/kitImports.js 的对拍：三张白名单 / 包相对判定 / 注释遮蔽下的声明扫描 / 动态 import 与 require /
// 裁决与拒绝理由 / import map / 服务端窄重写。
// 用法：node tools/dump-kitimports.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'kitimports.dump.json');
const K = await import('../reference/app/shared/kitImports.js');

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

// ---- 白名单与文案 ----
const tables = {
  prefixes: { kit: K.KIT_IMPORT_PREFIXES, battle: K.BATTLE_IMPORT_PREFIXES, room: K.ROOM_IMPORT_PREFIXES },
  relativeText: K.kitImportRelativeText,
  files: {
    kit: K.KIT_IMPORT_FILES.map((e) => [e.specifier, e.file]),
    battle: K.BATTLE_IMPORT_FILES.map((e) => [e.specifier, e.file]),
    room: K.ROOM_IMPORT_FILES.map((e) => [e.specifier, e.file]),
  },
  allowed: { kit: K.KIT_IMPORT_ALLOWED, battle: K.BATTLE_IMPORT_ALLOWED, room: K.ROOM_IMPORT_ALLOWED },
  allowedText: {
    kit: K.kitImportAllowedText(),
    battle: K.battleImportAllowedText(),
    room: K.roomImportAllowedText(),
  },
  targets: {
    kit: [...K.KIT_IMPORT_TARGETS],
    battle: [...K.BATTLE_IMPORT_TARGETS],
    room: [...K.ROOM_IMPORT_TARGETS],
  },
  map: K.kitImportMap(),
};

// ---- 包相对判定 ----
const RELATIVE_CASES = [
  null,
  '',
  './',
  './x.js',
  './lib/util.js',
  './lib/deep/x.js',
  './.js',
  './x',
  './x.mjs',
  './x.cjs',
  './x.css',
  './x.json',
  './lib//x.js',
  './lib/./x.js',
  './lib/../x.js',
  './..x.js',
  './lib/..',
  '../x.js',
  '.hidden.js',
  'x.js',
  '/abs/x.js',
  './lib/%2e%2e/x.js',
  './lib\\x.js',
  './lib/x.js?x=1',
  './lib/x.js#f',
  './lib/x.js\u0000',
  './lib/x.js ',
];

const relative = RELATIVE_CASES.map((s) => ({
  s,
  out: K.isPackRelativeSpecifier(s),
  path: K.packRelativePath(s),
}));

// ---- 声明 / 动态 import / require 扫描 ----
const SOURCE_CASES = [
  '',
  "import { a } from '@kit/tier1.js';",
  "// hello\nimport { a } from '@kit/tier1.js';",
  "/*x*/ import { a } from '@kit/tier1.js';",
  "/* 长一点的块注释 */\nimport { a } from '@kit/tier1.js';\nimport { b } from '@kit/tier2.js';",
  "import {\n  a,\n  b as c,\n} from '@kit/tier1.js';",
  "const u = 'https://x/y.js'; import a from './lib/util.js';",
  "const u = \"it's fine\"; import a from './lib/util.js';",
  'const u = `a ${ x } b`; import a from "./lib/util.js";',
  "import\t{ a }\tfrom\t'@kit/tier1.js';",
  "import './side.js';\nimport x from '@kit/tier1.js';",
  "export * from './lib/util.js';",
  "export { a as b } from '@kit/tier1.js';",
  "const x = \"import y from 'z'\";",
  "obj.import('x'); myimport('y'); import('z'); require('r'); obj.require('q'); myrequire('p');",
  "/* unterminated\nimport a from '@kit/tier1.js';",
  "const s = 'unterminated\nimport a from '@kit/tier1.js';",
  "import a from '@kit/tier1.js'\r\nimport b from '@kit/tier2.js'\r\n",
  "a; } import b from '@kit/tier2.js';",
  "const t = `a \\` b ${ c }`; import a from '@kit/tier1.js';",
  "import a from '@kit/tier1.js'; import b from '@kit/tier1.js';",
  "// import a from '@kit/tier1.js';\nimport b from '@kit/tier2.js';",
  "export{a}from'@kit/tier1.js';\nexport{b}from\"@kit/tier3.js\";",
];

const declarations = SOURCE_CASES.map((src) => ({
  src,
  decls: K.kitImportDeclarations(src).map((d) => ({
    specifier: d.specifier, specStart: d.specStart, quote: d.quote,
    declaration: d.declaration, declStart: d.declStart,
  })),
  dynamic: K.kitDynamicImports(src).map((d) => d.at),
  require: K.kitRequireCalls(src).map((c) => c.at),
}));

// ---- 裁决（kit / battle 两套载荷） ----
const ISSUE_SOURCES = [
  "import { a } from '@kit/tier1.js';",
  "import { a } from '@sim/dir.js';",
  "import { a } from '@ops/op-shwaz.js';",
  "import { a } from '@ops/op-siege.js';",
  "import { a } from './lib/util.js';",
  "import { a } from '../lib/util.js';",
  "import { a } from './lib/%2e%2e/x.js';",
  "import { a } from 'lodash';",
  "import { a } from '@battle/mod.js';",
  "import { a } from '@battle/index.js';",
  "const m = import('x');",
  "const r = require('x');",
  "const m = import('x'); const r = require('x'); import a from 'lodash';",
  "/*x*/ import { a } from '@kit/tier1.js';",
  "import\t{ a }\tfrom\t'@kit/tier1.js';",
  "import './lib/util.js';",
];

const issueModes = {
  kit: (src) => K.kitImportIssues(src),
  battle: (src) => K.kitImportIssues(src, null, {
    targets: K.BATTLE_IMPORT_TARGETS,
    allowedText: K.battleImportAllowedText,
    allowRelative: false,
  }),
  room: (src) => K.kitImportIssues(src, null, {
    targets: K.ROOM_IMPORT_TARGETS,
    allowedText: K.roomImportAllowedText,
  }),
};
const issues = [];
for (const mode of Object.keys(issueModes)) {
  for (const src of ISSUE_SOURCES) issues.push({ mode, src, out: issueModes[mode](src) });
}

// ---- 拒绝理由（直接调用，两个 allowRelative 变体） ----
const REASON_SPECS = [
  null, '', '@kit/tier1.js', '@kit/op-siege.js', '@ops/op-siege.js', '@sim/extra.js', '@battle/x.js',
  '@foo/x.js', '@foo', '@', '@@', 'lodash', 'x/y', '/abs/x.js', '.hidden', '.', '..', '../x.js',
  './lib/util.js', './lib/../x.js', './../x.js', './..x.js', './lib/%2e%2e/x.js', './lib\\x.js',
  './lib/x.js?x=1', './lib/x.js#f', './lib/x.mjs', './lib/x.cjs', './lib/x.css', './lib/x.json',
  './lib/x', './lib//x.js', './', './.js', './lib/x.js',
];
const reasons = [];
for (const allowRelative of [true, false]) {
  for (const spec of REASON_SPECS) {
    reasons.push({ spec, allowRelative, out: K.kitImportUnavailableReason(spec, { allowRelative }) });
  }
}

// ---- target / browser url ----
const TARGET_SPECS = ['@kit/tier1.js', '@sim/body.js', '@battle/mod.js', '@ops/op-lin.js', '@ops/op-siege.js', 'lodash', '', null];
const targets = TARGET_SPECS.map((s) => ({ s, out: K.kitImportTarget(s) }));

const URL_CASES = [
  'server/sim/constants.js',
  'server/sim/content/kits/shared/tier1.js',
  'server/sim/content/support/mod.js',
  'server/x/y.js',
  'sim/a.js',
  '',
  'server/sim/',
];
const browserUrl = URL_CASES.map((f) => ({ f, out: K.kitImportBrowserUrl(f) }));

// ---- 重写 ----
const REWRITE_CASES = [
  ["import { a } from '@kit/tier1.js';", 'plain', 'none'],
  ["import { a } from '@kit/tier1.js';\nexport * from './lib/util.js';", 'plain', 'plain'],
  ["/*x*/ import { a } from '@kit/tier1.js';", 'plain', 'none'],
  ["// c\nimport { a } from '@kit/tier1.js';", 'plain', 'none'],
  ["import { a } from 'lodash';", 'plain', 'none'],
  ["import { a } from './lib/util.js';", 'plain', 'plain'],
  ["import { a } from './lib/util.js';", 'plain', 'nullUtil'],
  ["import { a } from './lib/util.js';", 'plain', 'none'],
  ["import { a } from '@kit/tier1.js'; import { b } from '@kit/tier2.js';", 'emptyTier1', 'none'],
  ["import\t{ a }\tfrom\t'@kit/tier1.js';", 'plain', 'none'],
  ["import './side.js'; import a from '@kit/tier1.js';", 'plain', 'none'],
  ["const x = \"import y from 'z'\"; import a from '@sim/dir.js';", 'plain', 'plain'],
  ["import a from '@ops/op-siege.js'; import b from '@ops/op-lin.js';", 'plain', 'none'],
  ["import A from '@battle/mod.js';\nexport { B } from '@battle/index.js';", 'plain', 'none'],
  ["import a from './lib/x.js'; import b from '../lib/y.js';", 'plain', 'plain'],
];

const urlModes = {
  plain: (f) => 'file:///repo/' + f,
  emptyTier1: (f) => (f.indexOf('tier1') >= 0 ? '' : 'file:///repo/' + f),
};
const relModes = {
  none: null,
  plain: (s) => 'file:///pack/kits/' + s.slice(2),
  nullUtil: (s) => (s.endsWith('util.js') ? null : 'file:///pack/kits/' + s.slice(2)),
};
const rewrites = REWRITE_CASES.map(([src, urlMode, relMode]) => ({
  src, urlMode, relMode,
  out: K.rewriteKitImports(src, urlModes[urlMode], {
    targets: K.KIT_IMPORT_TARGETS,
    ...(relModes[relMode] ? { resolveRelative: relModes[relMode] } : {}),
  }),
}));

const spec = { tables, relative, declarations, issues, reasons, targets, browserUrl, rewrites };
const outs = {
  tables: canon(tables),
  relative: canon(relative),
  declarations: canon(declarations),
  issues: canon(issues),
  reasons: canon(reasons),
  targets: canon(targets),
  browserUrl: canon(browserUrl),
  rewrites: canon(rewrites),
};
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: [{ name: 'kitimports', spec, outs }] }, null, 1));
console.log('wrote', OUT,
  'relative', relative.length, 'decls', declarations.length, 'issues', issues.length,
  'reasons', reasons.length, 'rewrites', rewrites.length);
