// tools/dump-theme.mjs
//
// shared/plugins/theme.js 的纯逻辑对拍（token 表、颜色/时间/缓动文法、声明读取与合成）。
// 用法：node tools/dump-theme.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/theme.dump.json');
const T = await import('../reference/app/shared/plugins/theme.js');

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

const COLOURS = [
  '#fff', '#ffff', '#ffffff', '#ffffffff', '#ff', '#ggg', '#FFF',
  ' rgb(1 2 3) ', 'rgb(1,2,3)', 'rgb(1%,2%,3%)', 'rgb(1%,2,3)', 'rgba(1 2 3 / 0.5)',
  'rgba(1 2 3 / 50%)', 'rgb(1 2 3 / 0.5)', 'rgb(1,2,3,0.5)', 'hsl(120 50% 50%)',
  'hsl(120,50%,50%)', 'hsl(120 50 50)', 'rgb(1 2)', 'rgb(1 2 3 4)', 'rgb(1, 2 3)',
  'RGB(1,2,3)', 'red', '', 'abc', null, 5, 'rgb(1 2 3 / 2.', 'rgb(1 2 3 / 0.5', 'hsl(120 50% 50% / 0.5)',
  ' rgb( 1 , 2 , 3 ) ', 'rgb(1 2 3 /)',
];
const TIMES = ['200ms', '0ms', '2000ms', '2001ms', '2s', '2.5s', '0s', '-1s', '.5s', '1e3ms', '1 s',
  '200MS', 'ms', ' 300ms ', null, 5, ''];
const EASINGS = ['linear', 'ease', 'cubic-bezier(0.1, 0.2, 0.3, 0.4)', 'cubic-bezier(1.1,0,0,0)',
  'cubic-bezier(0,0,0)', 'cubic-bezier(a,0,0,0)', 'cubic-bezier(0,0,0,0,0)', 'EASE', 'step-start',
  ' cubic-bezier(0, 0, 1, 1) ', null, 5];
const VALUES = [
  ['--bg-0', '#fff'], ['--t-fast', '200ms'], ['--ease-out', 'ease'], ['--nope', '#fff'],
  ['--bg-0', 'url(x)'], ['--bg-0', 'var(--x)'], ['--bg-0', 5], ['--bg-0', 'rgb(1 2 3)'],
  ['--bg-0', '#fff;'], ['--t-fast', '3s'], ['--bk-c', '#000'], [null, '#fff'], ['--bg-0', ''],
];
const MANY = Object.fromEntries(Array.from({ length: 65 }, (_, i) => [`--t${i}`, '#fff']));
const DECLS = [
  null, {}, [], { vars: {} }, { vars: [] }, { '--bg-0': '#fff' }, { '--bg-0': '#fff', bad: '#000' },
  { vars: { '--bg-0': '#fff' }, extra: 1 }, { vars: { '--bg-0': '#fff' } }, { vars: { '--nope': '#fff' } },
  { vars: { '--bg-0': 'url(x)' } }, { vars: { '--bg-0': '#fff;' } },
  { vars: { '--bg-0': 'x'.repeat(401) } }, { vars: MANY }, { a: 'url(http://x)' }, ['--bg-0'],
];
const PLUGINS = [
  null, [],
  [{ id: 'pb', vars: { '--bg-0': '#111', '--nope': 'x' } }, { id: 'pa', vars: { '--bg-0': '#222', '--t-fast': '1s' } }],
  [{ id: 'pa', vars: { '--bg-0': 'url(x)' } }, { id: 'pb', vars: 'x' }, { vars: { '--line': '#fff' } }],
  [{ id: 5, vars: { '--line': '#fff' } }],
];
const ENTRIES = [null, {}, { theme: {} }, { theme: { vars: {} } },
  { theme: { vars: { '--bg-0': '#fff', '--nope': 'x' } } }];

const outs = {
  limit: T.THEME_VAR_LIMIT,
  tokens: T.THEME_TOKENS,
  colour: COLOURS.map((x) => T.acceptColour(x)),
  time: TIMES.map((x) => T.acceptTime(x)),
  easing: EASINGS.map((x) => T.acceptEasing(x)),
  value: VALUES.map(([n, v]) => T.acceptThemeValue(n, v)),
  decl: DECLS.map((d) => T.readThemeDeclaration(d)),
  declDrop: DECLS.map((d) => T.readThemeDeclaration(d, { drop: true })),
  resolve: PLUGINS.map((p) => T.resolveThemeVars(p)),
  varsOf: ENTRIES.map((e) => T.themeVarsOf(e)),
};

const checks = [{
  name: 'theme', out: canon(outs),
  spec: { colours: COLOURS, times: TIMES, easings: EASINGS, values: VALUES, decls: DECLS, many: MANY, plugins: PLUGINS, entries: ENTRIES },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
