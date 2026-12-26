// tools/dump-kitauthoring.mjs
//
// shared/kitAuthoring.js 的对拍：词表 / stripComments / mentionsIdentifier / 钩子扫描 / nearestEvent /
// validateKit / 一行摘要。
// 用法：node tools/dump-kitauthoring.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'kitauthoring.dump.json');
const K = await import('../reference/app/shared/kitAuthoring.js');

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
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

const constants = {
  HOOK_BUS: K.HOOK_BUS,
  HOOK_EVENTS: K.HOOK_EVENTS,
  KIT_FORBIDDEN_GLOBALS: K.KIT_FORBIDDEN_GLOBALS,
  SERVER_CODE_FORBIDDEN_GLOBALS: K.SERVER_CODE_FORBIDDEN_GLOBALS,
};

const STRIP_CASES = [
  '',
  "// c\nconst a = 1;",
  'const u = "https://x"; // tail',
  "const s = 'it\\'s'; /* block */ const t = 2;",
  'const t = `a // not a comment`;',
  '/* unterminated',
  "const s = 'unterminated\nnext",
  "a/*b*/c//d\ne",
];
const strip = STRIP_CASES.map((src) => ({ src, out: K.stripComments(src) }));

const MENTION_CASES = [
  ['Math.random()', 'Math.random'], ['myMath.random()', 'Math.random'], ['x.Math.random', 'Math.random'],
  ['Math.randomize()', 'Math.random'], ['obj.Math.random()', 'Math.random'], ['', 'x'], ['x', 'x'],
  ['xx', 'x'], ['x.x', 'x'], ['$x', 'x'], ['x$', 'x'], ['a x b', 'x'], ['x', 'longer'],
  ['document.title', 'document'], ['myDocument.title', 'document'], ['battle.setTimeout(1)', 'setTimeout'],
  ['setTimeout(1)', 'setTimeout'], ['process.env', 'process'], ['new Function("x")', 'new Function'],
];
const mentions = MENTION_CASES.map(([code, needle]) => ({ code, needle, out: K.mentionsIdentifier(code, needle) }));

const HOOK_CASES = [
  '',
  "battle.on('tick', fn)",
  'battle.on("beforeAttack", fn); battle.emit("tick")',
  "battle.hasHook('death')",
  'battle.on(name, fn)',
  "battle.on(`tick`, fn)",
  "x.on('a'); y.emit('b'); z.on ( 'c' )",
  "// battle.on('tick')\nbattle.emit('mypack:ready')",
  "battle.on('tick') battle.on('tick')",
  "something.on('tick', fn)",
];
const hooks = HOOK_CASES.map((src) => ({ src, out: K.hookNamesInSource(src) }));

const NEAREST_CASES = [
  ['beforeAttck', undefined], ['tick', undefined], ['tickk', undefined], ['xy', undefined], ['abcdefghij', undefined],
  ['zzzzzzzzzzzz', undefined], ['', undefined], ['abcdefghi', undefined],
  ['alpha', ['alpha', 'beta']], ['alphx', ['alpha', 'beta']], ['zzz', ['alpha']], ['nope', []],
];
const nearest = NEAREST_CASES.map(([name, known]) => ({
  name, known: known ?? null, out: K.nearestEvent(name, known),
}));

const VALID_KIT = [
  "export default function kit(bb, chess, def) {",
  "  battle.on('tick', () => { battle.emit('mypack:ready'); });",
  "  const r = battle.rng();",
  "  return {};",
  "}",
].join('\n');

const VALIDATE_CASES = [
  { name: 'ok', source: VALID_KIT, opts: { id: 'chess_ws_x_a', ownChessIds: ['chess_ws_x_a'] } },
  { name: 'empty', source: '', opts: { id: 'x' } },
  { name: 'not-string', source: 5, opts: { id: 'x' } },
  { name: 'no-id', source: VALID_KIT, opts: {} },
  { name: 'bad-id', source: VALID_KIT, opts: { id: 'bad id!' } },
  { name: 'no-default', source: 'const x = 1;', opts: { id: 'k', ownChessIds: ['k'] } },
  { name: 'module-exports', source: 'module.exports = kit;', opts: { id: 'k', ownChessIds: ['k'] } },
  { name: 'no-target', source: VALID_KIT, opts: { id: 'k' } },
  { name: 'char-target', source: VALID_KIT, opts: { id: 'k', ownCharIds: ['k'] } },
  { name: 'token-target', source: VALID_KIT, opts: { id: 'k', ownTokenIds: ['k'] } },
  { name: 'override-target', source: VALID_KIT, opts: { id: 'k', overrides: ['chess:k'] } },
  { name: 'override-token', source: VALID_KIT, opts: { id: 'k', overrides: ['tokens:k'] } },
  { name: 'ambiguous', source: VALID_KIT, opts: { id: 'k', ownChessIds: ['k'], ambiguousIds: ['k'] } },
  { name: 'bad-import', source: "import x from './x.js';\nexport default function kit() {}", opts: { id: 'k', ownChessIds: ['k'] } },
  { name: 'good-import', source: "import { tier1 } from '@kit/tier1.js';\nexport default function kit() {}", opts: { id: 'k', ownChessIds: ['k'] } },
  { name: 'dynamic-import', source: "const m = import('x');\nexport default kit;", opts: { id: 'k', ownChessIds: ['k'] } },
  { name: 'require', source: "const m = require('x');\nexport default kit;", opts: { id: 'k', ownChessIds: ['k'] } },
  { name: 'forbidden-code', source: "export default function kit() { Math.random(); Date.now(); document.title; }", opts: { id: 'k', ownChessIds: ['k'] } },
  { name: 'forbidden-string', source: "export default function kit() { const s = 'Math.random'; return s; }", opts: { id: 'k', ownChessIds: ['k'] } },
  { name: 'forbidden-comment', source: "// Math.random()\nexport default function kit() {}", opts: { id: 'k', ownChessIds: ['k'] } },
  { name: 'unknown-hook', source: "export default function kit() { battle.on('beforeAttck', f); }", opts: { id: 'k', ownChessIds: ['k'] } },
  { name: 'emitted-hook', source: "export default function kit() { battle.on('mypack:x', f); battle.emit('mypack:x'); }", opts: { id: 'k', ownChessIds: ['k'] } },
  { name: 'dynamic-hook', source: "export default function kit() { battle.on(name, f); }", opts: { id: 'k', ownChessIds: ['k'] } },
  { name: 'known-events', source: "export default function kit() { battle.on('custom', f); }", opts: { id: 'k', ownChessIds: ['k'], knownEvents: ['custom'] } },
  { name: 'prose-hook', source: "// battle.on('beforeAttck', f)\nexport default function kit() {}", opts: { id: 'k', ownChessIds: ['k'] } },
];
const validate = VALIDATE_CASES.map((c) => ({
  name: c.name, source: c.source, opts: c.opts ?? {}, out: K.validateKit(c.source, c.opts ?? {}),
}));

const errorsCases = [
  [{ severity: 'error' }, { severity: 'warning' }], [], null, 'x',
].map((issues) => ({ issues, out: K.kitErrors(issues) }));

const summary = [
  '', "battle.on('tick', f); battle.on('death', f); battle.on('tick', g)", 'battle.on(name, f)',
].map((source) => ({ source, out: K.kitSummaryLine(source) }));

const spec = { constants, strip, mentions, hooks, nearest, validate, errorsCases, summary };
const outs = {
  constants: canon(constants), strip: canon(strip), mentions: canon(mentions), hooks: canon(hooks),
  nearest: canon(nearest), validate: canon(validate), errorsCases: canon(errorsCases), summary: canon(summary),
};
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks: [{ name: 'kitauthoring', spec, outs }] }, null, 1));
console.log('wrote', OUT, 'validate', validate.length, 'outlen', canon(spec).length);
