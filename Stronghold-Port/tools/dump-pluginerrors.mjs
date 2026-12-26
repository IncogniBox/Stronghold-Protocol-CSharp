// tools/dump-pluginerrors.mjs
//
// shared/plugins/errors.js 的校验面对拍（错误码表 / makeIssue / issueList / issuesOf / fillText）。
// 用法：node tools/dump-pluginerrors.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/pluginerrors.dump.json');
const E = await import('../reference/app/shared/plugins/errors.js');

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

const list = (fn) => {
  const l = E.issueList();
  fn(l);
  return { problems: l.problems, warnings: l.warnings, issues: l.issues };
};
const known = (l) => l.problem('PLUGIN_VERSION', 'bad version', { at: ['version'] });

const MAKE = [
  ['problem', 'PLUGIN_VERSION', 'bad version', { at: ['version'], need: 'semver' }],
  ['warning', 'PLUGIN_TEXT', 'text too long', { file: 'plugin.json', max: 200 }],
  ['problem', 'NOPE_CODE', 'unknown', { detail: 'x', at: [] }],
  ['warning', 'PLUGIN_ID', 5, null],
  ['problem', 'PLUGIN_ID', 'x', 'not an object'],
  ['problem', 'PLUGIN_ID', 'x', { at: [5, 'a'], file: '' }],
  ['problem', 'PLUGIN_API', 'api', { at: ['api'] }],
];
const ISSUES_OF = [
  null, { problems: ['a'], warnings: ['b'] }, { problems: ['a'], warnings: [], issues: [{ level: 'problem', code: 'PLUGIN_X', text: 'a' }] },
  { problems: [], warnings: ['b'], issues: [] }, { problems: 'x', issues: 'y' }, { issues: [] },
];
const FILL = [
  ['{a} {b}', { a: 'x', b: 3 }], ['{a} {b}', { a: 'x' }], ['{a}', { a: [1, 'x', [2]] }],
  ['{a}', { a: { k: 1, s: 'v' } }], ['no placeholders', null], ['{n}', { n: true }],
  ['{where}: {need}', { where: 'version', need: 'semver' }], ['{a}', { a: null }],
];
const WHERE = [
  { at: ['a', 'b'] }, { at: [], file: 'f' }, { file: 'f' }, {}, { at: ['x'] }, { at: null, file: 'g' },
];

const outs = {
  codes: Object.keys(E.PLUGIN_ERRORS),
  isCode: ['PLUGIN_VERSION', 'PLUGIN_INVALID', 'NOPE', null, 5, ''].map((c) => E.isPluginErrorCode(c)),
  make: MAKE.map(([level, code, text, extra]) => E.makeIssue(level, code, text, extra)),
  lists: [
    list(() => {}),
    list((l) => l.problem('PLUGIN_VERSION', 'a')),
    list((l) => { l.problem('PLUGIN_VERSION', 'a'); l.warning('PLUGIN_TEXT', 'b'); }),
    list((l) => l.take({ problems: ['p1'], warnings: ['w1'] })),
    list((l) => l.take({ problems: ['p1'], warnings: ['w1'], issues: [
      { level: 'problem', code: 'PLUGIN_X', text: 'p1' }, { level: 'warning', code: 'PLUGIN_Y', text: 'w1' }] })),
    list((l) => l.take(null)),
    list((l) => l.take({ problems: ['p1'], warnings: ['w1'] }, { warningsToo: false })),
    list((l) => { known(l); l.take({ problems: ['p2'], warnings: ['w2'] }); }),
  ],
  issuesOf: ISSUES_OF.map((r) => E.issuesOf(r)),
  errorLang: ['zh', 'zh-TW', 'en', null, 'ZH-cn', 'fr', 5, ''].map((x) => E.errorLang(x)),
  fillText: FILL.map(([t, p]) => E.fillText(t, p)),
  where: WHERE.map((i) => E.issueWhere(i)),
};

const checks = [{
  name: 'pluginerrors', out: canon(outs),
  spec: { make: MAKE, issuesOf: ISSUES_OF, fill: FILL, where: WHERE },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
